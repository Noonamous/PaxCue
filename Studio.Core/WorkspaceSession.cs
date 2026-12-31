using System.Security.Cryptography;
using System.Text.Json;
namespace Studio.Core;
public sealed record SavedWorkspace(string Path,Workspace Document,string Hash);
public static class WorkspaceFiles{
 // Twelve-slide songs need about 5 KB each. 3,000 of them, the most the model
 // accepts, leave room for long texts and drawn slides.
 internal const int Limit=64_000_000;
 static readonly JsonSerializerOptions Readable=new(){WriteIndented=true};
 // Recovery and portable imports use compact JSON. Formatting must never make a
 // valid recovered document too large to save. Keep small files human-readable.
 internal static byte[] Encode(Workspace doc,bool readable=false){
  var data=JsonSerializer.SerializeToUtf8Bytes(doc,WorkspaceJson.Compact);
  if(data.Length>Limit)throw new InvalidDataException("Workspace exceeds the 64 MB limit.");
  if(!readable||data.Length>400_000)return data;
  var formatted=JsonSerializer.SerializeToUtf8Bytes(doc,Readable);
  return formatted.Length<=Limit?formatted:data;
 }
 public static string Hash(string path){
  using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(file.Length>Limit)throw new InvalidDataException("Workspace exceeds limit");return Convert.ToHexString(SHA256.HashData(file));
 }
 public static SavedWorkspace Open(string path){
  path=Path.GetFullPath(path);byte[] data;
  using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(input.Length>Limit)throw new InvalidDataException("Workspace exceeds limit");data=new byte[(int)input.Length];input.ReadExactly(data);
  }
  var json=data.AsSpan();if(json.StartsWith(new byte[]{0xEF,0xBB,0xBF}))json=json[3..];var doc=JsonSerializer.Deserialize<Workspace>(json)??throw new InvalidDataException("Empty workspace");doc.Validate();
  if(doc.Playlists.Length==0)throw new InvalidDataException("Workspace has no playlist");
  return new(path,doc,Convert.ToHexString(SHA256.HashData(data)));
 }
 // Save As must not bypass the open document's conflict check. A recovered
 // draft or a conflict copy gets a fresh path, even if a file appears between
 // the picker and the final atomic move.
 public static SavedWorkspace SaveAs(string path,Workspace doc,SavedWorkspace? current,bool requireNewFile){
  path=Path.GetFullPath(path);
  if(requireNewFile){
   if(File.Exists(path))throw new WorkspaceConflictException("Choose a new filename. The existing file was left untouched.");
   return Save(path,doc,null);
  }
  if(current!=null&&string.Equals(path,current.Path,StringComparison.OrdinalIgnoreCase))return Save(path,doc,current.Hash);
  return Save(path,doc,File.Exists(path)?Hash(path):null);
 }
 // The previously loaded digest protects against another editor replacing the open file.
 // A changed or missing destination never silently becomes the target of Ctrl+S.
 public static SavedWorkspace Save(string path,Workspace doc,string? expectedHash,bool overwriteExplicitly=false){
  path=Path.GetFullPath(path);doc.Validate();if(doc.Playlists.Length==0)throw new InvalidDataException("Workspace has no playlist");
  byte[] data=Encode(doc,readable:true);
  string pending=path+"."+Guid.NewGuid().ToString("N")+".writing";
  try{
   using(var file=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(data);file.Flush(true);}
   if(expectedHash!=null){
    if(!File.Exists(path)||!string.Equals(Hash(path),expectedHash,StringComparison.OrdinalIgnoreCase))throw new WorkspaceConflictException("The saved workspace changed outside PaxCue or is missing. Save a separate copy.");
    File.Move(pending,path,true);
   }else File.Move(pending,path,overwriteExplicitly);
   return new(path,doc,Convert.ToHexString(SHA256.HashData(data)));
  }finally{if(File.Exists(pending))File.Delete(pending);}
 }
}
public sealed class WorkspaceConflictException(string message):IOException(message);
public sealed record RecentWorkspace(string Path,Guid Playlist);
/// <summary>Remembered choice to answer ProPresenter network commands. An empty address means this computer only.</summary>
public sealed record NetworkControl(string Address="",int Port=ShowApiServer.DefaultPort,string Only=""){
 static bool Fits(string? a)=>a==""||System.Net.IPAddress.TryParse(a,out var ip)&&RemoteScope.AllowedBind(ip);
 public bool Valid=>Port is >=1024 and <=65535&&Fits(Address)&&Fits(Only);
}
public sealed record SessionPreferences(int Version=1,bool RestoreLast=false,RecentWorkspace[]? Recent=null,bool Buttons=false,OperatorAccount[]? People=null,string Language="",bool HideChurchTools=false,bool SundayView=false,bool HideMedia=false,bool NextBar=false,BibleStyle? Bible=null,NetworkControl? Network=null,LightingInput? Lighting=null,bool ClassicEditor=false,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? SetupComplete=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? RehearsalStage=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ScreenChoice[]? RehearsalScreens=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Theme=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? WorkspaceFolder=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ToolbarPreferences? Toolbar=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ToolbarPreferences? ClassicToolbar=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? SoundDelay=null){
 /// <summary>In milliseconds. It belongs to the camera and the sound card of this computer, not to a show.</summary>
 public const int LongestSoundDelay=1000;
 public static bool LocalFolder(string? path){
  try{return path is {Length:>0 and <=32767}&&!path.Contains('\0')&&LocalPath.Here(path)&&LocalPath.Fixed(path)&&Path.IsPathFullyQualified(path);}catch{return false;}
 }
 public static bool Local(string? path){
  try{return path!=null&&LocalPath.Here(path)&&path.EndsWith(".presenter.json",StringComparison.OrdinalIgnoreCase)&&LocalPath.Fixed(path);}catch{return false;}
 }
 public SessionPreferences Normalize(){
  if(Version!=1)return new();
  return this with{WorkspaceFolder=LocalFolder(WorkspaceFolder)?WorkspaceFolder:null,Toolbar=Toolbar?.Normalize(false),ClassicToolbar=ClassicToolbar?.Normalize(true),
   Theme=Theme is "Pax" or "Classic" ? Theme : null,Recent=(Recent??[]).Where(x=>x!=null&&Local(x.Path)).DistinctBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).Take(12).ToArray(),People=(People??[]).Where(p=>p is {Name.Length:>0,Salt.Length:32,Hash.Length:64}).Take(50).ToArray(),Language=Language??"",Bible=Bible?.Normalize(),Network=Network is {Valid:true}?Network:null,Lighting=Lighting is {Valid:true}?Lighting:null,
   SoundDelay=SoundDelay is >0 and <=LongestSoundDelay?SoundDelay:null};
 }
 public SessionPreferences Touch(string path,Guid playlist){
  if(!Local(path))return this;path=System.IO.Path.GetFullPath(path);
  return this with{Recent=[new(path,playlist),..(Recent??[]).Where(x=>!string.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)).Take(11)]};
 }
 public SessionPreferences Forget(string path)=>this with{Recent=(Recent??[]).Where(x=>!string.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)).ToArray()};
}
public sealed class SessionPreferenceStore(string path){
 public SessionPreferences Read(){
  try{if(!File.Exists(path)||new FileInfo(path).Length>256_000)return new();return (JsonSerializer.Deserialize<SessionPreferences>(File.ReadAllBytes(path))??new()).Normalize();}
  catch{return new();}
 }
 public void Write(SessionPreferences settings){
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
  string temp=path+"."+Guid.NewGuid().ToString("N")+".writing";
  try{File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(settings.Normalize()));File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
