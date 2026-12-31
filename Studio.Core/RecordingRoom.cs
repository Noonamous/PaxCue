using System.Runtime.InteropServices;
namespace Studio.Core;

/// <summary>
/// What the drive of a running recording still takes. An MP4 can only be played after it was closed, so a drive that fills up would cost the whole file, not only its end.
/// The desk therefore ends the recording while the file can still be closed. The drive is asked away from the window's thread, one question at a time: one that does not
/// answer delays nothing, and then nothing is known and nothing is ended.
/// </summary>
public sealed class RecordingRoom:IDisposable{
 /// <summary>Stays free: to close the file, and for what other programs write meanwhile.</summary>
 public const long Reserve=300_000_000;
 /// <summary>No file on a FAT32 drive, such as many USB sticks, can be larger.</summary>
 public const long SmallFiles=uint.MaxValue;
 public static readonly TimeSpan Every=TimeSpan.FromSeconds(5);
 /// <param name="Free">Bytes this program may still write.</param>
 /// <param name="Largest">The largest file that this drive takes.</param>
 /// <param name="Length">Bytes in the file so far.</param>
 public readonly record struct Look(long Free,long Largest=long.MaxValue,long Length=0){
  /// <summary>So many more seconds do not fit on the drive if each of them takes as much as it can.</summary>
  /// <param name="rate">The most that the recording takes, in bytes a second.</param>
  public bool Short(double seconds,long rate)=>Free-Reserve<seconds*rate;
  /// <summary>They do not fit into this file, however much room the drive has. The reserve is far more than closing a file takes.</summary>
  public bool FileShort(double seconds,long rate)=>Largest-Length-Reserve<seconds*rate;
 }
 readonly Func<Look?> ask;readonly TimeSpan every;readonly Timer timer;readonly object gate=new();Look? last;bool over;
 readonly TaskCompletionSource first=new(TaskCreationOptions.RunContinuationsAsynchronously);
 /// <summary>Done after the first answer. A start waits for it, but no longer than two seconds.</summary>
 public Task Asked{get;}
 /// <summary>The first question is asked at once.</summary>
 public RecordingRoom(Func<Look?> ask,TimeSpan? every=null){
  this.ask=ask;this.every=every??Every;Asked=Task.WhenAny(first.Task,Task.Delay(2000));timer=new(_=>Ask());timer.Change(TimeSpan.Zero,Timeout.InfiniteTimeSpan);
 }
 void Ask(){
  Look? now=null;try{now=ask();}catch{} // Whatever it was: then nothing new is known.
  lock(gate){if(!over){last=now??last;timer.Change(every,Timeout.InfiniteTimeSpan);}}
  first.TrySetResult();
 }
 /// <summary>The last answer, or null as long as there is none.</summary>
 public Look? Last{get{lock(gate)return last;}}
 public void Dispose(){lock(gate)over=true;timer.Dispose();}

 /// <summary>By the name of the file system: FAT, FAT32 and, on a Mac, msdos. exFAT has no such limit.</summary>
 internal static long LargestFile(string system)=>system.StartsWith("FAT",StringComparison.OrdinalIgnoreCase)||system=="msdos"?SmallFiles:long.MaxValue;
 /// <summary>Asks the drive of a recording. Null if it does not say.</summary>
 /// <param name="path">Where the recording will be. A file that is there now belongs to an older one, so its size says nothing.</param>
 /// <param name="working">The file that is being written, in the same folder. Null before there is one.</param>
 public static Look? Read(string path,string? working=null){
  try{
   string folder=Path.GetDirectoryName(Path.GetFullPath(path))!;long length=working!=null&&new FileInfo(working) is {Exists:true} info?info.Length:0;
   if(!OperatingSystem.IsWindows()){var drive=new DriveInfo(folder);return new(drive.AvailableFreeSpace,LargestFile(drive.DriveFormat),length);}
   folder=Folder(folder);SetThreadErrorMode(1,out uint before); // An empty card reader must not make Windows ask for a disk, on whichever screen.
   try{return GetDiskFreeSpaceExW(folder,out ulong free,0,0)?new((long)Math.Min(free,long.MaxValue),FileSystem(folder) is {} system?LargestFile(system):long.MaxValue,length):null;}
   finally{SetThreadErrorMode(before,out _);}
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return null;}
 }
 /// <summary>What Windows calls the file system below a folder that ends with a slash. Null if it does not say.</summary>
 internal static string? FileSystem(string folder){
  var root=new char[32768];var name=new char[64];
  return GetVolumePathNameW(folder,root,root.Length)&&GetVolumeInformationW(root,0,0,0,0,0,name,name.Length)?new string(name).TrimEnd('\0'):null;
 }
 // Windows takes plain paths up to a length only, and wants a slash at the end of a folder.
 internal static string Folder(string path){
  if(!path.EndsWith('\\'))path+='\\';
  return path.Length<248||path.StartsWith(@"\\?\",StringComparison.Ordinal)?path:path.StartsWith(@"\\",StringComparison.Ordinal)?@"\\?\UNC\"+path[2..]:@"\\?\"+path;
 }
 [DllImport("kernel32.dll")]static extern bool SetThreadErrorMode(uint mode,out uint before);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool GetDiskFreeSpaceExW(string folder,out ulong free,nint total,nint totalFree);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool GetVolumePathNameW(string folder,[Out]char[] root,int length);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool GetVolumeInformationW(char[] root,nint name,int nameLength,nint serial,nint component,nint flags,[Out]char[] system,int systemLength);
}
