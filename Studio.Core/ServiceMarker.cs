using System.Text.Json;
namespace Studio.Core;
/// <summary>
/// A small note of where the service is, kept only while PaxCue is open. Finding one at
/// startup means the program, Windows or the power stopped before a normal close. It holds
/// a place in the show, never slide text, and it can never make anything live by itself.
/// </summary>
public sealed record ServiceMarker(int Version,DateTimeOffset Seen,Guid Playlist,Guid RecoverySession,string? WorkspacePath,string WorkspaceName,bool Unsaved,
 CuePointer? Live,string Title="",string Section="",string StageLayout="",string Look="",int Screens=0,bool Showing=false){
 /// <summary>False when nothing would be gained by coming back to it.</summary>
 public bool Useful=>Version==1&&(Live!=null&&(WorkspacePath!=null||Unsaved)||Unsaved);
 /// <summary>The same place, whatever the time. Only a difference is worth another write.</summary>
 public bool SamePlace(ServiceMarker? other)=>other!=null&&this with{Seen=other.Seen}==other;
}
public sealed class ServiceMarkerStore(string path){
 const int Limit=64_000;
 public ServiceMarker? Read(){
  try{
   var file=new FileInfo(path);if(!file.Exists||file.Length is 0 or >Limit||(file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
   var m=JsonSerializer.Deserialize<ServiceMarker>(File.ReadAllBytes(path));
   if(m is not{Version:1,WorkspaceName:not null,Title:not null,Section:not null,StageLayout:not null,Look:not null}||m.RecoverySession==Guid.Empty)return null;
   return m.WorkspacePath==null||SessionPreferences.Local(m.WorkspacePath)?m:m with{WorkspacePath=null};
  }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){return null;}
 }
 public void Write(ServiceMarker marker){
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);var pending=path+".writing";
  using(var file=new FileStream(pending,FileMode.Create,FileAccess.Write,FileShare.None)){file.Write(JsonSerializer.SerializeToUtf8Bytes(marker));file.Flush(true);}
  File.Move(pending,path,true);
 }
 public void Clear(){try{File.Delete(path);}catch(Exception e) when(e is IOException or UnauthorizedAccessException or DirectoryNotFoundException){}}
}
/// <summary>A bounded local record of unexpected errors. The same fault is written once per run.</summary>
public sealed class FaultLog(string path){
 const int Limit=256_000,PerRun=40;readonly HashSet<string> seen=[];readonly object gate=new();
 public int Count{get;private set;}
 public string Path=>path;
 public void Add(Exception error,string where,string version){
  lock(gate){
   Count++;var key=error.GetType().FullName+"|"+error.StackTrace;if(seen.Count>=PerRun||!seen.Add(key))return;
   try{
    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
    if(File.Exists(path)&&new FileInfo(path).Length>Limit)File.Move(path,path+".old",true);
    File.AppendAllText(path,$"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}  PaxCue {version}  {where}{Environment.NewLine}{error}{Environment.NewLine}{Environment.NewLine}");
   }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
  }
 }
}
/// <summary>Decides whether an unexpected error can be survived. One bad click can. An error repeating without pause cannot.</summary>
public sealed class FaultGuard(Func<double> clock,int calm=3,int storm=120,double window=10){
 readonly Queue<double> recent=new();
 public enum Verdict{Contain,StopAutomation,GiveUp}
 public Verdict Judge(Exception error){
  if(error is OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException or System.Runtime.InteropServices.SEHException)return Verdict.GiveUp;
  double now=clock();while(recent.Count>0&&now-recent.Peek()>window)recent.Dequeue();recent.Enqueue(now);
  return recent.Count>=storm?Verdict.GiveUp:recent.Count>=calm?Verdict.StopAutomation:Verdict.Contain;
 }
}
