using System.Security.Cryptography;
using System.Text.Json;
namespace Studio.Core;
public enum ShareStep{Send,Receive,Conflict}
public sealed record ShareRow(Guid Id,string Title,ShareStep Step);
/// <summary>Keeps one song library in a folder several computers can reach, such as a network share or a synced drive. Nothing is ever deleted, and a song changed in two places is never overwritten without a choice.</summary>
public static class SharedLibrary{
 static string Name(Guid id)=>id.ToString("N")+".song.json";
 static byte[] Bytes(Presentation p)=>JsonSerializer.SerializeToUtf8Bytes(p);
 public static string Digest(Presentation p)=>Convert.ToHexString(SHA256.HashData(Bytes(Shareable(p))));
 static void Check(Presentation p){var one=new Workspace(1,"Check",[p with{Cues=p.Cues.Select(c=>c with{Actions=[]}).ToArray()}],[new(Guid.NewGuid(),"Check",[])],[new("All",Plane.All)],[]);one.Validate();}
 public static Dictionary<Guid,Presentation> Read(string folder){
  var found=new Dictionary<Guid,Presentation>();long total=0;foreach(var f in Directory.EnumerateFiles(folder,"*.song.json").Take(20_000)){var n=new FileInfo(f).Length;if(n>8_000_000||(total+=n)>400_000_000)throw new InvalidDataException("The shared folder holds more than PaxCue can read safely.");
   try{var p=JsonSerializer.Deserialize<Presentation>(File.ReadAllBytes(f));if(p==null||Name(p.Id)!=Path.GetFileName(f).ToLowerInvariant())continue;Check(p);found[p.Id]=p;}catch(Exception e) when(e is JsonException or InvalidDataException or ArgumentException or NullReferenceException or InvalidOperationException){throw new InvalidDataException(Path.GetFileName(f)+" in the shared folder is damaged. Nothing was changed.");}}return found;
 }
 /// <summary>baseline holds what each song looked like the last time both sides agreed.</summary>
 public static ShareRow[] Compare(Presentation[] local,IReadOnlyDictionary<Guid,Presentation> shared,IReadOnlyDictionary<Guid,string> baseline){
  var rows=new List<ShareRow>();foreach(var p in local){if(!shared.TryGetValue(p.Id,out var s)){rows.Add(new(p.Id,p.Title,ShareStep.Send));continue;}string a=Digest(p),b=Digest(s);if(a==b)continue;baseline.TryGetValue(p.Id,out var was);rows.Add(new(p.Id,p.Title,was==b?ShareStep.Send:was==a?ShareStep.Receive:ShareStep.Conflict));}
  var mine=local.Select(p=>p.Id).ToHashSet();foreach(var s in shared.Values.Where(s=>!mine.Contains(s.Id)))rows.Add(new(s.Id,s.Title,ShareStep.Receive));return rows.OrderBy(r=>r.Step).ThenBy(r=>r.Title).ToArray();
 }
 // Actions name presets that belong to one workspace, so they stay on the computer that made them.
 public static Workspace Receive(Workspace d,IEnumerable<Presentation> songs){var library=d.Library.ToList();var playlists=d.Playlists;foreach(var s in songs){int i=library.FindIndex(p=>p.Id==s.Id);var old=i<0?null:library[i];var p=s with{Cues=s.Cues.Select(c=>c with{Actions=old?.Cues.FirstOrDefault(x=>x.Id==c.Id)?.Actions??[]}).ToArray()};if(i<0)library.Add(p);else library[i]=p;var orders=p.Arrangements.Select(a=>a.Id).ToHashSet();playlists=playlists.Select(l=>l with{Entries=l.Entries.Select(e=>e.PresentationId==p.Id&&e.ArrangementId is Guid a&&!orders.Contains(a)?e with{ArrangementId=null}:e).ToArray()}).ToArray();}var next=d with{Library=library.ToArray(),Playlists=playlists};next.Validate();return next;}
 public static Presentation Shareable(Presentation p)=>p with{Cues=p.Cues.Select(c=>c with{Actions=[]}).ToArray()};
 public static void Send(string folder,Presentation p,string? expected){
  var path=Path.Combine(folder,Name(p.Id));if(File.Exists(path)){var now=JsonSerializer.Deserialize<Presentation>(File.ReadAllBytes(path));if(now==null||Digest(now)!=expected)throw new IOException(p.Title+" changed in the shared folder a moment ago. Compare again.");}else if(expected!=null)throw new IOException(p.Title+" is no longer in the shared folder. Compare again.");
  var temp=path+"."+Guid.NewGuid().ToString("N")+".writing";try{File.WriteAllBytes(temp,Bytes(Shareable(p)));File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
