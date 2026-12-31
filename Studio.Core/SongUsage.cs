using System.Text.Json;
namespace Studio.Core;
public sealed record SongUse(DateOnly Day,string Title,string Ccli,string Author);
/// <summary>A local list of which songs were shown on which day, for copyright reporting. Kept on this computer only.</summary>
public static class SongUsage{
 public static SongUse[] Add(SongUse[] list,SongUse use)=>use.Ccli.Trim()==""||list.Any(x=>x.Day==use.Day&&x.Ccli==use.Ccli)?list:[..list.TakeLast(19_999),use];
 /// <summary>For taking in the list of an earlier PaxCue: as much of it as can be read, and it is never written back.</summary>
 public static SongUse[] Read(string path){try{return File.Exists(path)&&new FileInfo(path).Length<8_000_000?(JsonSerializer.Deserialize<SongUse[]>(File.ReadAllBytes(path))??[]).Where(s=>s?.Ccli is not null).ToArray():[];}catch(JsonException){return [];}}
 /// <summary>More than the longest list that Add keeps.</summary>
 public const int Largest=32_000_000;
 /// <summary>For the list in use, which is written back whole. A file that is damaged, too large or cannot be opened is an error and never an empty list, or the next song would replace everything in it. Only a file that is not there starts empty.</summary>
 public static SongUse[] Load(string path){
  byte[] bytes;
  try{
   using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
   if(file.Length>=Largest)throw new InvalidDataException("The song list is too large.");
   bytes=new byte[file.Length];file.ReadExactly(bytes);
  }catch(Exception e) when(e is FileNotFoundException or DirectoryNotFoundException){return [];}
  var list=JsonSerializer.Deserialize<SongUse?[]>(bytes);
  if(list==null||list.Any(s=>s is not {Title:not null,Ccli:not null,Author:not null}||s.Day==default))throw new InvalidDataException("The song list is damaged.");
  return list!;
 }
 public static void Write(string path,SongUse[] list){Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+".writing";File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(list));File.Move(temp,path,true);}
 static string Q(string v)=>"\""+(v.Length>0&&"=+-@\t\r".Contains(v[0])?"'":"")+v.Replace("\"","\"\"")+"\"";
 public static string Report(IEnumerable<SongUse> list,DateOnly from,DateOnly to)=>"CCLI song number,Title,Author,Services,Dates\r\n"+string.Concat(list.Where(x=>x.Day>=from&&x.Day<=to).GroupBy(x=>x.Ccli).OrderBy(g=>g.First().Title).Select(g=>string.Join(",",Q(g.Key),Q(g.Last().Title),Q(g.Last().Author),g.Count(),Q(string.Join("; ",g.Select(x=>x.Day.ToString("yyyy-MM-dd")).Order())))+"\r\n"));
}
/// <summary>Saved: everything shown is on disk. Busy: the disk has not answered yet. Failed: it answered with an error, and nothing is being tried now.</summary>
public enum SongListState{Saved,Busy,Failed}
/// <summary>What is on disk, or null if that is not known, and apart from it what was shown but is not on disk yet.</summary>
public sealed record SongListView(SongListState State,SongUse[]? Saved,SongUse[] Waiting);
/// <summary>The song list on disk. Showing a song only leaves a note here. One other thread does all reading and writing, one thing at a time: the caller's thread also draws the live picture and paces a recording and a stream.</summary>
public sealed class SongUsageLog(string path,Func<string,SongUse[]>? read=null,Action<string,SongUse[]>? write=null){
 sealed record Step(SongUse[] Songs,Func<SongUse[],SongUse[]> Into);
 readonly object gate=new();readonly List<Step> waiting=[];SongUse[]? known;bool running,failed,closed;Task work=Task.CompletedTask;
 public void Add(SongUse use){
  if(use.Ccli.Trim()=="")return;
  bool same(SongUse x)=>x.Day==use.Day&&x.Ccli==use.Ccli;
  lock(gate){
   if(closed||known?.Any(same)==true)return;
   if(!waiting.Any(s=>s.Songs.Any(same)))waiting.Add(new([use],list=>SongUsage.Add(list,use)));
   Start();
  }
 }
 /// <summary>Takes in a whole list from an earlier PaxCue.</summary>
 public void Bring(SongUse[] songs,Func<SongUse[],SongUse[]> into){lock(gate){if(closed)return;waiting.Add(new(songs,into));Start();}}
 // Call with the gate held.
 Task Start(){if(!running){running=true;failed=false;work=Task.Run(Work);}return work;}
 void Work(){
  while(true){
   SongUse[]? list;Step[] next;
   lock(gate){list=known;next=[..waiting];if(list!=null&&next.Length==0){running=false;return;}}
   try{
    if(list==null){list=(read??SongUsage.Load)(path);lock(gate)known=list;} // Read once, also if writing fails.
    var full=next.Aggregate(list,(at,step)=>step.Into(at));
    if(!ReferenceEquals(full,list))(write??SongUsage.Write)(path,full);
    lock(gate){known=full;waiting.RemoveRange(0,next.Length);}
   }catch(Exception){lock(gate){failed=true;running=false;}return;} // What waits stays, for the next song, the next look or the end.
  }
 }
 /// <summary>For the end. Tries again if something still waits, and answers Saved only if nothing does. Never waits longer than this. After Busy the other thread may still write.</summary>
 public SongListState Finish(TimeSpan patience){
  Task current;
  lock(gate){if(waiting.Count==0)return SongListState.Saved;current=Start();}
  current.Wait(patience);
  lock(gate)return waiting.Count==0?SongListState.Saved:running?SongListState.Busy:SongListState.Failed;
 }
 /// <summary>As Finish, and takes nothing more.</summary>
 public SongListState Close(TimeSpan patience){lock(gate)closed=true;return Finish(patience);}
 /// <summary>For the report. Uses the one read that may already be under way, and never holds up the caller.</summary>
 public async Task<SongListView> Look(TimeSpan patience){
  Task current;lock(gate)current=Start();
  await Task.WhenAny(current,Task.Delay(patience)).ConfigureAwait(false);
  lock(gate){
   var there=(known??[]).Select(s=>(s.Day,s.Ccli)).ToHashSet();
   return new(running?SongListState.Busy:failed?SongListState.Failed:SongListState.Saved,known,waiting.SelectMany(s=>s.Songs).Where(s=>there.Add((s.Day,s.Ccli))).ToArray());
  }
 }
}
public static class MediaCleanup{
 public sealed record Unused(string Path,long Bytes);
 /// <summary>Files PaxCue copied in itself that none of these workspaces mention. Files elsewhere are never listed.</summary>
 public static Unused[] Find(string folder,IEnumerable<string> workspaceTexts){
  if(!Directory.Exists(folder))return [];var used=string.Join("\n",workspaceTexts);folder=Path.GetFullPath(folder);
  return Directory.EnumerateFiles(folder,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System}).Take(50_000).Where(f=>{var tail=Path.GetRelativePath(folder,f);var json=JsonSerializer.Serialize(tail).Trim('"');return !used.Contains(json,StringComparison.OrdinalIgnoreCase)&&!used.Contains(tail.Replace('\\','/'),StringComparison.OrdinalIgnoreCase);}).Select(f=>new Unused(f,new FileInfo(f).Length)).OrderByDescending(f=>f.Bytes).ToArray();
 }
}
