namespace Studio.Core;
// The Save dialog authorizes replacing the selected existing file, not a different file
// that appeared or changed while recording. Keep the completed partial on conflict.
public sealed class RecordingDestination{
 readonly long? length;readonly DateTime modified,created;
 public string Path{get;}
 public RecordingDestination(string path,bool requireNewFile=false){
  Path=System.IO.Path.GetFullPath(path);var info=new FileInfo(Path);
  if(Directory.Exists(Path)||requireNewFile&&info.Exists)throw new IOException("The recording destination is already in use. Choose a new file.");
  if(info.Exists){if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a regular recording file, not a link.");length=info.Length;modified=info.LastWriteTimeUtc;created=info.CreationTimeUtc;}
 }
 // Keep the partial on the target volume even if the selected file name is
 // already close to the file system's per-component limit.
 internal string PartialFile(string extension){
  var suffix="."+Guid.NewGuid().ToString("N")+extension;
  return System.IO.Path.GetFileName(Path).Length+suffix.Length<=255?Path+suffix:
   System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!,"Presenter"+suffix);
 }
 internal void Check(string? partial=null){
  var info=new FileInfo(Path);
  bool changed=length.HasValue?
   !info.Exists||(info.Attributes&FileAttributes.ReparsePoint)!=0||info.Length!=length.Value||info.LastWriteTimeUtc!=modified||info.CreationTimeUtc!=created:
   info.Exists||Directory.Exists(Path);
  if(changed)throw new IOException(partial==null?"The recording destination changed during setup. Choose a different file.":
   (length.HasValue?"Recording destination changed. ":"A file appeared at the recording destination. ")+"The completed recording is at "+partial);
 }
 /// <summary>Takes away our own partial file if no picture ever went into it, so that a start that came to nothing leaves nothing behind. One with pictures always stays.</summary>
 internal static void Discard(string partial){try{File.Delete(partial);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
 internal const string NoFrames="No frames were recorded. The destination was left unchanged.";
 internal void Commit(string partial,int frames){
  // A real header alone is never a successful recording. In particular a stop
  // before the first dispatcher tick must preserve the selected existing video.
  if(frames<=0)throw new IOException(NoFrames);
  Check(partial);
  File.Move(partial,Path,length.HasValue);
 }
}
