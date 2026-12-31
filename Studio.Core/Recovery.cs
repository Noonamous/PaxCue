using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Studio.Core;
public sealed record RecoveryContext(Guid Session,Guid Playlist,string? SourcePath=null,string? BaseHash=null);
public sealed record RecoveryDescriptor(string Path,string Hash,string Name,DateTimeOffset Captured,Guid Session,Guid Playlist,string? SourcePath,string? BaseHash,int Presentations,int Slides,bool Legacy){
 // Derived during the checked read. Never modify a saved recovery envelope.
 public string PlaylistName{get;init;}="";
 public string Label=>$"{Captured.ToLocalTime():yyyy-MM-dd HH:mm:ss}  |  {Name}  |  {Slides} slides"+(Legacy?"  (legacy)":"");
}
public sealed record RecoveryCatalog(RecoveryDescriptor[] Entries,int Skipped);
public sealed record RecoveryRead(Workspace Workspace,RecoveryDescriptor Descriptor);
public sealed class RecoveryStore{
 const int WorkspaceLimit=WorkspaceFiles.Limit,EnvelopeLimit=88_000_000,MaxCatalog=64,GlobalRetention=32;
 static readonly Regex LegacyName=new(@"^\d{8}-\d{6}-\d{7}-[0-9a-fA-F-]{36}\.recovery\.json$",RegexOptions.CultureInvariant);
 static readonly Regex NewName=new(@"^\d{8}-\d{6}-\d{7}-[0-9a-fA-F-]{36}-[0-9a-fA-F-]{36}\.recovery2\.json$",RegexOptions.CultureInvariant);
 sealed record Payload(int Version,DateTimeOffset Captured,RecoveryContext Context,byte[] Document);
 sealed record Envelope(Payload Payload,string Hash);
 // Generations this process has already read or written in full. Retention can then
 // count an unchanged file without parsing a large library again after every edit.
 readonly Dictionary<string,(long Length,DateTime Written,Guid Session)> proven=new(StringComparer.OrdinalIgnoreCase);
 readonly string directory;readonly int retain;readonly object gate=new();readonly Guid fallbackSession=Guid.NewGuid();
 public RecoveryStore(string directory,int retain=8){this.directory=Path.GetFullPath(directory);this.retain=Math.Clamp(retain,2,16);}
 static bool ValidDigest(string? hash)=>hash is {Length:64}&&hash.All(Uri.IsHexDigit);
 static string Digest(byte[] data)=>Convert.ToHexString(SHA256.HashData(data));
 static bool Regular(string path)=>(File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))==0;
 void EnsureDirectory(bool create){
  if(create)Directory.CreateDirectory(directory);
  if(Directory.Exists(directory)&&(File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("Recovery directory is a junction or symbolic link.");
 }
 string CheckedPath(string path){
  path=Path.GetFullPath(path);if(!string.Equals(Path.GetDirectoryName(path),directory,StringComparison.OrdinalIgnoreCase)||(!NewName.IsMatch(Path.GetFileName(path))&&!LegacyName.IsMatch(Path.GetFileName(path))))throw new InvalidDataException("Not a recovery generation in this directory.");
  if(!Regular(path))throw new InvalidDataException("Recovery generation is not a regular file.");return path;
 }
 static byte[] ReadBytes(string path,int limit){
  using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(f.Length<=0||f.Length>limit)throw new InvalidDataException("Recovery generation exceeds size limit or is empty.");
  var bytes=new byte[(int)f.Length];f.ReadExactly(bytes);return bytes;
 }
 static void ValidateContext(RecoveryContext c,Workspace doc){
  if(c==null||c.Session==Guid.Empty||!doc.Playlists.Any(p=>p.Id==c.Playlist))throw new InvalidDataException("Invalid recovery session or playlist.");
  if(c.SourcePath!=null&&(!LocalPath.Is(c.SourcePath)||!c.SourcePath.EndsWith(".presenter.json",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Recovery source must be a local workspace.");
  if(c.BaseHash!=null&&(!ValidDigest(c.BaseHash)||c.SourcePath==null))throw new InvalidDataException("Invalid recovery base digest.");
 }
 public string Checkpoint(Workspace workspace,RecoveryContext? context=null){
  lock(gate){
   workspace.Validate();if(workspace.Playlists.Length==0)throw new InvalidDataException("No playlist in recovery.");
   context??=new(fallbackSession,workspace.Playlists[0].Id);ValidateContext(context,workspace);
   var doc=WorkspaceFiles.Encode(workspace);
   var captured=DateTimeOffset.UtcNow;var payload=new Payload(2,captured,context,doc);var data=JsonSerializer.SerializeToUtf8Bytes(new Envelope(payload,Digest(JsonSerializer.SerializeToUtf8Bytes(payload))));
   if(data.Length>EnvelopeLimit)throw new InvalidDataException("Recovery envelope exceeds size limit.");
   EnsureDirectory(true);
   var file=Path.Combine(directory,captured.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+context.Session+"-"+Guid.NewGuid()+".recovery2.json");
   var pending=file+".writing";
   try{using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){output.Write(data);output.Flush(true);}File.Move(pending,file);}
   finally{if(File.Exists(pending))File.Delete(pending);}
   Prove(file,context.Session);
   // Only validated generations in this new format are eligible for rolling retention.
   // Older plain JSON backups and corrupt or unrelated files are never deleted.
   try{Prune(context.Session,file);}catch(IOException){}catch(UnauthorizedAccessException){}
   return file;
  }
 }
 string[] Candidates(){
  EnsureDirectory(false);if(!Directory.Exists(directory))return [];
  return Directory.EnumerateFiles(directory,"*.json",SearchOption.TopDirectoryOnly).Where(p=>NewName.IsMatch(Path.GetFileName(p))||LegacyName.IsMatch(Path.GetFileName(p))).OrderByDescending(Path.GetFileName,StringComparer.Ordinal).Take(MaxCatalog).ToArray();
 }
 RecoveryRead Read(string path,string? expectedHash=null){
  path=CheckedPath(path);bool legacy=LegacyName.IsMatch(Path.GetFileName(path));var data=ReadBytes(path,legacy?WorkspaceLimit:EnvelopeLimit);var hash=Digest(data);
  if(expectedHash!=null&&!string.Equals(hash,expectedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Recovery file changed since review. Refresh the list.");
  Workspace doc;RecoveryContext context;DateTimeOffset time;
  if(legacy){
   var span=data.AsSpan();if(span.StartsWith(new byte[]{0xEF,0xBB,0xBF}))span=span[3..];
   doc=JsonSerializer.Deserialize<Workspace>(span)??throw new InvalidDataException("Empty legacy recovery.");doc.Validate();if(doc.Playlists.Length==0)throw new InvalidDataException("No playlist in recovery.");
   context=new(Guid.Empty,doc.Playlists[0].Id);time=File.GetLastWriteTimeUtc(path);
  }else{
   var env=JsonSerializer.Deserialize<Envelope>(data)??throw new InvalidDataException("Empty recovery.");
   var p=env.Payload;if(p==null||p.Version!=2||p.Document==null||p.Document.Length>WorkspaceLimit||!ValidDigest(env.Hash)||!string.Equals(Digest(JsonSerializer.SerializeToUtf8Bytes(p)),env.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Recovery integrity check failed.");
   doc=JsonSerializer.Deserialize<Workspace>(p.Document)??throw new InvalidDataException("Empty recovery document.");
   doc.Validate();context=p.Context;ValidateContext(context,doc);time=p.Captured;
  }
  var selected=doc.Playlists.First(p=>p.Id==context.Playlist);
  return new(doc,new(path,hash,doc.Name,time,context.Session,context.Playlist,context.SourcePath,context.BaseHash,doc.Library.Length,doc.Library.Sum(p=>p.Cues.Length),legacy){PlaylistName=selected.Name});
 }
 public RecoveryCatalog Catalog(){
  lock(gate){var found=new List<RecoveryDescriptor>();int skipped=0;
   foreach(var path in Candidates()){try{found.Add(Read(path).Descriptor);}catch(Exception){skipped++;}}
   return new(found.OrderByDescending(d=>d.Captured).ToArray(),skipped);
  }
 }
 public RecoveryRead Open(RecoveryDescriptor descriptor){lock(gate){EnsureDirectory(false);return Read(descriptor.Path,descriptor.Hash);}}
 /// <summary>The newest readable checkpoint of one session, without reading any other session's files.</summary>
 public RecoveryRead? Newest(Guid session){
  lock(gate){foreach(var path in Candidates().Where(p=>NewName.IsMatch(Path.GetFileName(p))&&Path.GetFileName(p).Contains("-"+session+"-",StringComparison.OrdinalIgnoreCase)))try{var r=Read(path);if(r.Descriptor.Session==session)return r;}catch(Exception){}return null;}
 }
 public (Workspace Workspace,string Path)? Latest(){
  lock(gate){foreach(var path in Candidates()){try{var r=Read(path);return(r.Workspace,path);}catch(Exception){}}return null;}
 }
 void Prove(string path,Guid session){
  try{var info=new FileInfo(path);if(proven.Count>256)proven.Clear();proven[path]=(info.Length,info.LastWriteTimeUtc,session);}
  catch(Exception e) when(e is IOException or UnauthorizedAccessException){proven.Remove(path);}
 }
 // A null session means the file is not a restorable generation of its named session.
 Guid? SessionOf(string path){
  var info=new FileInfo(path);
  if(proven.TryGetValue(path,out var known)&&known.Length==info.Length&&known.Written==info.LastWriteTimeUtc)return known.Session;
  var descriptor=Read(path).Descriptor;
  if(descriptor.Legacy||!Path.GetFileName(path).Contains("-"+descriptor.Session+"-",StringComparison.OrdinalIgnoreCase))return null;
  Prove(path,descriptor.Session);return descriptor.Session;
 }
 void Prune(Guid session,string written){
  var all=Candidates().Where(p=>NewName.IsMatch(Path.GetFileName(p))).ToArray();
  bool Own(string path)=>Path.GetFileName(path).Contains("-"+session+"-",StringComparison.OrdinalIgnoreCase);
  bool global=all.Length>GlobalRetention;
  if(!global&&all.Count(Own)<=retain)return;
  // Reserve the file just committed even if the system clock went backwards.
  // An unrelated session or an unreadable generation is never a fallback for
  // this session. Only count generations that can actually be restored.
  int kept=1,ours=1;
  foreach(var path in all){
   if(string.Equals(path,written,StringComparison.OrdinalIgnoreCase)||!global&&!Own(path))continue;
   try{
    if(SessionOf(path) is not Guid owner)continue;
    if(owner==session){
     if(ours>=retain){File.Delete(path);proven.Remove(path);continue;}
     ours++;
    }else if(kept>=GlobalRetention){File.Delete(path);proven.Remove(path);continue;}
    kept++;
   }catch(Exception){/* Unreadable, corrupt or in-use generations stay untouched. */}
  }
 }
}
