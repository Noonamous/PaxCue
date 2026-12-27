namespace Studio.Core;

// Capture the selected destination before a background write starts. Encode on the same
// volume and replace only after a successful flush and a final check of the original file.
public sealed class ReviewedExport{
 readonly string target;
 readonly (long Length,DateTime Created,DateTime Modified)? reviewed;
 public ReviewedExport(string path,bool mustBeNew=false){
  target=Path.GetFullPath(path);
  reviewed=Inspect();
  if(mustBeNew&&reviewed.HasValue)throw new IOException("The selected export file already exists.");
 }
 (long,DateTime,DateTime)? Inspect(){
  if(Directory.Exists(target))throw new IOException("Choose a file for the export.");
  var file=new FileInfo(target);
  if(!file.Exists)return null;
  if((file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose an ordinary file for the export.");
  return(file.Length,file.CreationTimeUtc,file.LastWriteTimeUtc);
 }
 public void Write(Action<Stream> encode,CancellationToken cancellation=default){
  cancellation.ThrowIfCancellationRequested();
  var temporary=Path.Combine(Path.GetDirectoryName(target)!,"."+Guid.NewGuid().ToString("N")+".writing");
  bool owned=false;
  try{
   using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    owned=true;encode(stream);cancellation.ThrowIfCancellationRequested();stream.Flush(true);
   }
   cancellation.ThrowIfCancellationRequested();
   if(Inspect()!=reviewed)throw new IOException("The destination changed. Choose a separate file.");
   File.Move(temporary,target,reviewed.HasValue);owned=false;
  }finally{if(owned&&File.Exists(temporary))File.Delete(temporary);}
 }
}
