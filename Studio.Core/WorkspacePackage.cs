using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
namespace Studio.Core;
public static class WorkspacePackage{
 public sealed record Asset(string File,string Sha256,long Length);
 public sealed record Manifest(int Version,Workspace Workspace,Asset[] Assets);
 public static IEnumerable<Scene> Scenes(Workspace d){
  foreach(var p in d.Library)foreach(var c in p.Cues){yield return c.Visual;foreach(var a in c.Actions)if(a.Scene!=null)yield return a.Scene;}
  foreach(var m in d.Macros)foreach(var a in m.Actions)if(a.Scene!=null)yield return a.Scene;
  foreach(var l in d.StageTemplates??[])yield return l.Layout;foreach(var m in d.Masks??[])yield return m.Layout;
  foreach(var r in d.Looks.SelectMany(l=>l.Routes??[])){if(r.Mask!=null)yield return r.Mask.Layout;foreach(var s in r.Theme?.Slides??[])yield return s.Visual;}foreach(var s in (d.Themes??[]).SelectMany(t=>t.Slides??[]))yield return s.Visual;
  foreach(var t in d.Timelines??[])foreach(var e in t.Events)foreach(var a in e.Actions)if(a.Scene!=null)yield return a.Scene;
  foreach(var o in d.Overlays??[])yield return o.Visual;foreach(var t in d.Stickers??[])yield return t.Artwork;
  foreach(var p in d.MediaProfiles??[])foreach(var m in p.Markers??[])foreach(var a in m.Actions)if(a.Scene!=null)yield return a.Scene;
 }
 public static string[] AssetPaths(Workspace d)=>Scenes(d).SelectMany(s=>s.Elements).Where(e=>e.Type is ShapeType.Image or ShapeType.Video).Select(e=>e.Value).Concat(Scenes(d).SelectMany(s=>s.Elements).Select(e=>e.FillPath).OfType<string>()).Concat(d.MediaPaths??[]).Concat((d.MediaProfiles??[]).Select(p=>p.Path)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 public static Workspace RewriteAssets(Workspace d,Func<string,string> map)=>Rewrite(d,map,false);
 static bool Linked(Element e)=>e.Binding is "Text file" or "RSS feed";
 static Workspace Rewrite(Workspace d,Func<string,string> map,bool disconnect){
  Element element(Element e){
   if(disconnect&&Linked(e))e=e with{Binding="None",Source=null,Hidden=true};
   if(e.Type is ShapeType.Image or ShapeType.Video)e=e with{Value=map(e.Value)};
   if(e.FillPath!=null)e=e with{FillPath=map(e.FillPath)};
   return e;
  }
  Scene rewrite(Scene s)=>s with{Elements=s.Elements.Select(element).ToArray()};
  CueAction[] actions(CueAction[] a)=>a.Select(x=>x.Scene!=null?x with{Scene=rewrite(x.Scene)}:x).ToArray();
  Theme? theme(Theme? t)=>t?.Slides==null?t:t with{Slides=t.Slides.Select(s=>s with{Visual=rewrite(s.Visual)}).ToArray()};
  return d with{Masks=d.Masks?.Select(m=>m with{Layout=rewrite(m.Layout)}).ToArray(),Themes=d.Themes?.Select(t=>theme(t)!).ToArray(),Looks=d.Looks.Select(l=>l.Routes==null?l:l with{Routes=l.Routes.Select(r=>r with{Theme=theme(r.Theme),Mask=r.Mask==null?null:r.Mask with{Layout=rewrite(r.Mask.Layout)}}).ToArray()}).ToArray(),Library=d.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c with{Visual=rewrite(c.Visual),Actions=actions(c.Actions)}).ToArray()}).ToArray(),
   Macros=d.Macros.Select(m=>m with{Actions=actions(m.Actions)}).ToArray(),StageTemplates=(d.StageTemplates??[]).Select(t=>t with{Layout=rewrite(t.Layout)}).ToArray(),
   Timelines=(d.Timelines??[]).Select(t=>t with{Events=t.Events.Select(e=>e with{Actions=actions(e.Actions)}).ToArray()}).ToArray(),MediaPaths=(d.MediaPaths??[]).Select(map).ToArray(),MediaPlaylists=(d.MediaPlaylists??[]).Select(p=>p with{Items=p.Items.Select(i=>i with{Path=map(i.Path)}).ToArray()}).ToArray(),Overlays=(d.Overlays??[]).Select(o=>o with{Visual=rewrite(o.Visual)}).ToArray(),Stickers=(d.Stickers??[]).Select(t=>t with{Artwork=rewrite(t.Artwork)}).ToArray(),MediaProfiles=(d.MediaProfiles??[]).Select(p=>p with{Path=map(p.Path),Markers=(p.Markers??[]).Select(m=>m with{Actions=actions(m.Actions)}).ToArray()}).ToArray()};
 }
 const long MediaLimit=5_000_000_000L;
 const int ManifestLimit=64_000_000,AssetLimit=10000;
 public sealed record PackageSummary(string Label,int Presentations,int Playlists,int Cues,int Assets,long MediaBytes,int DeviceCommands,int AssignedScreens,string ManifestHash,int Disconnected=0,int WebPages=0);
 public sealed record PackageProgress(string Phase,int Done,int Total);
 // Machine-local search paths are always stripped. Hardware destination info and
 // cue-linked commands are optional, deliberately kept only for a same-venue transfer.
 public static Workspace Portable(Workspace d,bool includeHardware){
  d.Validate();if(d.Playlists.Length==0)throw new InvalidDataException("Workspace needs a playlist.");
  if((d.MediaPlaylists??[]).Any(x=>x.Folder!=null)||Scenes(d).SelectMany(s=>s.Elements).Any(Linked))
   throw new InvalidDataException("Review folder playlists and linked text before exporting.");
  if(includeHardware)return d with{SearchFolders=null};
  CueAction[] strip(CueAction[] a)=>a.Where(x=>x.Kind!=ActionKind.SendDevice).ToArray();
  // An event that only sent hardware commands is now a no-op. An event
  // that also took a cue or changed another layer must retain its identity.
  TimelineEvent[] timeline(ShowTimeline t)=>t.Events.Select(e=>e with{Actions=strip(e.Actions)})
   .Where(e=>e.Take!=null||e.Actions.Length!=0).ToArray();
  return d with{SearchFolders=null,DeviceCommands=null,Displays=(d.Displays??[]).Select(p=>p with{Device=""}).ToArray(),
   Library=d.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c with{Actions=strip(c.Actions)}).ToArray()}).ToArray(),
   Macros=d.Macros.Select(m=>m with{Actions=strip(m.Actions)}).ToArray(),
   Timelines=(d.Timelines??[]).Select(t=>t with{Events=timeline(t)}).ToArray(),
   MediaProfiles=(d.MediaProfiles??[]).Select(p=>p with{Markers=(p.Markers??[]).Select(m=>m with{Actions=strip(m.Actions)}).ToArray()}).ToArray()};
 }
 static bool Safe(string? name)=>name!=null&&System.Text.RegularExpressions.Regex.IsMatch(name,@"\Amedia/[a-f0-9]{64}\.(png|jpg|jpeg|bmp|avi|mp4|wmv|mov|wav|mp3|m4a|wma)\z");
 static string Hash(Stream s,CancellationToken cancel){
  using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var buffer=new byte[1024*1024];int n;while((n=s.Read(buffer))>0){cancel.ThrowIfCancellationRequested();sha.AppendData(buffer,0,n);}return Convert.ToHexString(sha.GetHashAndReset());
 }
 static string CopyExact(Stream input,Stream output,long length,CancellationToken cancel){
  using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var buffer=new byte[1024*1024];long remaining=length;
  while(remaining>0){cancel.ThrowIfCancellationRequested();int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));if(n==0)throw new InvalidDataException("Truncated package asset.");output.Write(buffer,0,n);sha.AppendData(buffer,0,n);remaining-=n;}
  cancel.ThrowIfCancellationRequested();if(input.ReadByte()!=-1)throw new InvalidDataException("Package asset exceeds declared length.");
  return Convert.ToHexString(sha.GetHashAndReset());
 }
 static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 public sealed record ExportFile(string Path,Asset Asset);
 // This plan freezes both the exact file list and the manifest presented for
 // approval. The second pass verifies the bytes, without rescanning a folder.
 public sealed class ExportReview{
  internal byte[] ManifestBytes{get;}
  public IReadOnlyList<ExportFile> Files{get;}
  public int Folders{get;}
  public int Disconnected{get;}
  public int WebPages{get;}
  public long MediaBytes{get;}
  internal ExportReview(byte[] manifest,ExportFile[] files,int folders,int disconnected,int pages){
   ManifestBytes=manifest;Files=Array.AsReadOnly(files);Folders=folders;Disconnected=disconnected;WebPages=pages;
   MediaBytes=files.DistinctBy(f=>f.Asset.File).Sum(f=>f.Asset.Length);
  }
 }
 static void CheckFolderSource(string path){
  if(!LocalPath.Here(path)||OperatingSystem.IsWindows()&&new DriveInfo(Path.GetPathRoot(path)!).DriveType==DriveType.Network)
   throw new InvalidDataException("Choose a local media folder on this computer.");
  for(string? part=Path.GetFullPath(path);part!=null;part=Path.GetDirectoryName(part)){
   if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Folder playlists cannot include file links or junctions.");
  }
 }
 public static ExportReview PrepareExport(Workspace d,bool includeHardware=false,CancellationToken cancel=default,IProgress<PackageProgress>? progress=null){
  d.Validate();cancel.ThrowIfCancellationRequested();
  int folders=0;
  var paths=(d.MediaPaths??[]).ToList();var known=new HashSet<string>(paths,StringComparer.OrdinalIgnoreCase);
  var playlists=(d.MediaPlaylists??[]).ToArray();
  for(int i=0;i<playlists.Length;i++){
   var list=playlists[i];if(list.Folder==null)continue;
   cancel.ThrowIfCancellationRequested();CheckFolderSource(list.Folder);
   // Resolve in the same order and with the same limits as live playback.
   // Keep the Shuffle option for playback, without randomizing the snapshot.
   var items=(list with{Shuffle=false}).Resolve().Items;
   foreach(var item in items){
    cancel.ThrowIfCancellationRequested();CheckFolderSource(item.Path);
    if(known.Add(item.Path))paths.Add(item.Path);
    if(known.Count>AssetLimit)throw new InvalidDataException("Too many package media files.");
   }
   playlists[i]=list with{Folder=null,Items=items};folders++;
  }
  if(folders!=0)d=d with{MediaPlaylists=playlists,MediaPaths=paths.ToArray()};
  int disconnected=Scenes(d).Sum(s=>s.Elements.Count(Linked));
  if(disconnected>0)d=Rewrite(d,p=>p,true);
  d=Portable(d,includeHardware);d.Validate();
  var sources=AssetPaths(d);if(sources.Length>AssetLimit)throw new InvalidDataException("Too many package media files.");
  var byPath=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var assets=new Dictionary<string,Asset>(StringComparer.Ordinal);
  var files=new List<ExportFile>();long sum=0;
  foreach(var p in sources){
   cancel.ThrowIfCancellationRequested();if(!Workspace.LocalMedia(p)||!File.Exists(p))throw new IOException("Missing or unsupported media: "+p);
   using var stream=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read);long length=stream.Length;
   if(length<0||length>MediaLimit-sum)throw new IOException("Package media exceeds 5 GB");sum+=length;
   var hash=Hash(stream,cancel);var internalName="media/"+hash.ToLowerInvariant()+Path.GetExtension(p).ToLowerInvariant();
   assets.TryAdd(internalName,new(internalName,hash,length));byPath[p]=internalName;files.Add(new(p,assets[internalName]));
   progress?.Report(new("Checking media",files.Count,sources.Length));
  }
  // The ZIP stores each distinct blob once. Playback settings, including
  // marker actions, belong to a source path, not the bytes. Reserve the plain
  // name for any unprofiled copies. Each independent profile gets its own
  // logical reference so importing a copy can never give it another's actions.
  var profiled=(d.MediaProfiles??[]).Select(p=>p.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
  if(profiled.Count!=0)foreach(var group in files.GroupBy(f=>f.Asset.File,StringComparer.Ordinal)){
   bool reserved=group.Any(f=>!profiled.Contains(f.Path));int number=0;
   foreach(var source in group){
    if(!profiled.Contains(source.Path))continue;
    if(!reserved){reserved=true;continue;}
    string tag="-p"+(++number).ToString(System.Globalization.CultureInfo.InvariantCulture);
    byPath[source.Path]=group.Key.Insert(group.Key.LastIndexOf('.'),tag);
   }
  }
  var m=new Manifest(1,RewriteAssets(d,p=>byPath[p]),assets.Values.ToArray());
  var bytes=JsonSerializer.SerializeToUtf8Bytes(m,WorkspaceJson.Compact);if(bytes.Length>ManifestLimit)throw new InvalidDataException("Workspace manifest exceeds size limit.");
  return new(bytes,files.ToArray(),folders,disconnected,Scenes(d).Sum(s=>s.Elements.Count(e=>e.Type==ShapeType.Web)));
 }
 public static void Export(Workspace d,string file,bool includeHardware=false,CancellationToken cancel=default,IProgress<PackageProgress>? progress=null){
  // Non-interactive callers cannot opt into capturing an entire folder by accident.
  if((d.MediaPlaylists??[]).Any(x=>x.Folder!=null)||Scenes(d).SelectMany(s=>s.Elements).Any(Linked))
   throw new InvalidDataException("Review folder playlists and linked text before exporting.");
  ExportReviewed(PrepareExport(d,includeHardware,cancel,progress),file,cancel,progress);
 }
 public static void ExportReviewed(ExportReview review,string file,CancellationToken cancel=default,IProgress<PackageProgress>? progress=null){
  cancel.ThrowIfCancellationRequested();
  file=Path.GetFullPath(file);if(review.Files.Any(f=>Same(Path.GetFullPath(f.Path),file)))throw new InvalidDataException("Choose a different filename to protect the media.");
  var destination=new FileInfo(file);bool existed=destination.Exists;
  long size=existed?destination.Length:0;var modified=destination.LastWriteTimeUtc;
  var temp=file+"."+Guid.NewGuid().ToString("N")+".writing";
  try{
   var assets=review.Files.DistinctBy(f=>f.Asset.File).ToArray();int done=0;
   using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
    using(var zip=new ZipArchive(output,ZipArchiveMode.Create,leaveOpen:true)){
     foreach(var item in assets){
      cancel.ThrowIfCancellationRequested();var asset=item.Asset;var entry=zip.CreateEntry(asset.File,CompressionLevel.Fastest);
      using var source=new FileStream(item.Path,FileMode.Open,FileAccess.Read,FileShare.Read);if(source.Length!=asset.Length)throw new IOException("Media changed during packaging");
      using(var dest=entry.Open())if(!Same(CopyExact(source,dest,asset.Length,cancel),asset.Sha256))throw new IOException("Media changed during packaging");
      progress?.Report(new("Bundling media",++done,assets.Length));
     }
     using var manifest=zip.CreateEntry("workspace.json",CompressionLevel.Fastest).Open();manifest.Write(review.ManifestBytes);
    }
    output.Flush(true);
   }
   // Check the actual archive with the importer's bounded manifest and model
   // validation before it can replace a previous good export. Media bytes were
   // already verified against the reviewed hashes while they were copied.
   cancel.ThrowIfCancellationRequested();Inspect(temp);
   cancel.ThrowIfCancellationRequested();destination.Refresh();
   if(existed&&(!destination.Exists||destination.Length!=size||destination.LastWriteTimeUtc!=modified))throw new IOException("The destination changed during export. Choose a separate ZIP file.");
   File.Move(temp,file,existed);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 sealed record Parsed(Manifest Manifest,Dictionary<string,ZipArchiveEntry> Entries,Dictionary<string,Asset> Files,PackageSummary Summary);
 // Profile aliases are manifest-only names. ZIP entries must still use the
 // exact hash and original media extension. No arbitrary destination names.
 static bool ProfileAlias(string reference)=>System.Text.RegularExpressions.Regex.IsMatch(reference,@"\Amedia/[a-f0-9]{64}-p[1-9][0-9]{0,3}\.[a-z0-9]{3,4}\z");
 static byte[] ReadBound(ZipArchiveEntry e,int max){
  if(e.Length<1||e.Length>max)throw new InvalidDataException("Invalid package manifest length.");
  var bytes=new byte[checked((int)e.Length)];using var input=e.Open();input.ReadExactly(bytes);if(input.ReadByte()!=-1)throw new InvalidDataException("Manifest exceeds declared length.");return bytes;
 }
 static void UniqueJson(JsonElement element){
  if(element.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in element.EnumerateObject()){if(!names.Add(p.Name))throw new InvalidDataException("Duplicate manifest property.");UniqueJson(p.Value);}}
  else if(element.ValueKind==JsonValueKind.Array)foreach(var child in element.EnumerateArray())UniqueJson(child);
 }
 static Parsed Parse(ZipArchive archive){
  if(archive.Entries.Count<1||archive.Entries.Count>AssetLimit+1)throw new InvalidDataException("Unsupported package entry count.");
  var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.Ordinal);var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var e in archive.Entries){
   if((e.FullName!="workspace.json"&&!Safe(e.FullName))||!names.Add(e.FullName)||((e.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("Unexpected, duplicate or unsafe package entry.");
   entries.Add(e.FullName,e);
  }
  if(!entries.TryGetValue("workspace.json",out var manifestEntry))throw new InvalidDataException("Invalid package manifest.");
  var bytes=ReadBound(manifestEntry,ManifestLimit);using(var json=JsonDocument.Parse(bytes))UniqueJson(json.RootElement);
  var m=JsonSerializer.Deserialize<Manifest>(bytes)??throw new InvalidDataException("Invalid package manifest.");
  if(m.Version!=1||m.Workspace==null||m.Assets==null||m.Assets.Length>AssetLimit||m.Assets.Length+1!=entries.Count)throw new InvalidDataException("Unsupported package manifest.");
  var assets=new Dictionary<string,Asset>(StringComparer.Ordinal);long sum=0;
  foreach(var a in m.Assets){
   if(a==null||!Safe(a.File)||!assets.TryAdd(a.File,a)||a.Sha256==null||a.Sha256.Length!=64||!Same(a.File.Substring(6,64),a.Sha256)||a.Length<0||a.Length>MediaLimit-sum||!entries.TryGetValue(a.File,out var e)||e.Length!=a.Length)throw new InvalidDataException("Invalid package asset entry.");
   sum+=a.Length;
  }
  // Substitute inert synthetic local paths and validate the entire model before
  // creating a single destination file. Every reference must exist, every listed
  // archive asset must be used, no external source is opened.
  try{
   // Old archives recorded the origin folder but never specified its
   // membership. There is no safe way to infer it on another computer.
   if((m.Workspace.MediaPlaylists??[]).Any(p=>p.Folder!=null))
    throw new InvalidDataException("This package follows a folder. Export it again on the source computer and review its media.");
   var dummy=Path.Combine(Path.GetTempPath(),"PresenterPackageValidation");
   var profiles=(m.Workspace.MediaProfiles??[]).Select(p=>p.Path).ToHashSet(StringComparer.Ordinal);
   var files=new Dictionary<string,Asset>(StringComparer.Ordinal);long extracted=0;
   string local(string reference){
    if(string.IsNullOrEmpty(reference))throw new InvalidDataException("Unlisted package asset.");
    if(!files.ContainsKey(reference)){
     if(!assets.TryGetValue(reference,out var asset)){
      if(!profiles.Contains(reference)||!ProfileAlias(reference)||
         !assets.TryGetValue(reference[..("media/".Length+64)]+Path.GetExtension(reference),out asset))
       throw new InvalidDataException("Unlisted package asset.");
     }
     if(files.Count>=AssetLimit||asset.Length>MediaLimit-extracted)throw new InvalidDataException("Too many or oversized package media files.");
     files.Add(reference,asset);extracted+=asset.Length;
    }
    return Path.Combine(dummy,Path.GetFileName(reference));
   }
   var validated=RewriteAssets(m.Workspace with{SearchFolders=null},local);
   validated.Validate();if(validated.Playlists.Length==0||!assets.Keys.All(files.ContainsKey))throw new InvalidDataException("Package has no playlist or contains unreferenced media.");
   int disconnected=Scenes(validated).Sum(s=>s.Elements.Count(Linked));
   int pages=Scenes(validated).Sum(s=>s.Elements.Count(e=>e.Type==ShapeType.Web));
   if(disconnected>0)m=m with{Workspace=Rewrite(m.Workspace,p=>p,true)};
   var summary=new PackageSummary(validated.Name,validated.Library.Length,validated.Playlists.Length,validated.Library.Sum(p=>p.Cues.Length),assets.Count,sum,validated.DeviceCommands?.Length??0,(validated.Displays??[]).Count(d=>!string.IsNullOrWhiteSpace(d.Device)),Convert.ToHexString(SHA256.HashData(bytes)),disconnected,pages);
   return new(m,entries,files,summary);
  }catch(NullReferenceException ex){throw new InvalidDataException("Missing required workspace data.",ex);}
 }
 static ZipArchive OpenPackage(string file){
  var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
  try{if(stream.Length>MediaLimit+ManifestLimit+100_000_000L)throw new InvalidDataException("Archive exceeds size limit.");return new ZipArchive(stream,ZipArchiveMode.Read);}catch{stream.Dispose();throw;}
 }
 public static PackageSummary Inspect(string file){using var archive=OpenPackage(file);return Parse(archive).Summary;}
 public sealed record ImportReceipt(Workspace Document,string Directory); public static Workspace Import(string file,string destination,string? expectedManifestHash=null,CancellationToken cancel=default,IProgress<PackageProgress>? progress=null)=>ImportWithReceipt(file,destination,expectedManifestHash,cancel,progress).Document; public static ImportReceipt ImportWithReceipt(string file,string destination,string? expectedManifestHash=null,CancellationToken cancel=default,IProgress<PackageProgress>? progress=null){
  using var archive=OpenPackage(file);var pack=Parse(archive);var m=pack.Manifest;
  if(expectedManifestHash!=null&&!Same(pack.Summary.ManifestHash,expectedManifestHash))throw new InvalidDataException("Package changed after review. Review the new copy before importing.");
  cancel.ThrowIfCancellationRequested();
  var root=Path.GetFullPath(destination);Directory.CreateDirectory(root);
  var id=Guid.NewGuid().ToString("N");var unique=Path.Combine(root,"Imported-"+id);var staging=Path.Combine(root,".Incoming-"+id);
  if(Directory.Exists(unique)||File.Exists(unique)||Directory.Exists(staging)||File.Exists(staging))throw new IOException("Import destination already exists.");
  var map=pack.Files.Keys.ToDictionary(name=>name,name=>Path.Combine(unique,Path.GetFileName(name)),StringComparer.Ordinal);
  var d=RewriteAssets(m.Workspace with{SearchFolders=null},p=>map.TryGetValue(p,out var target)?target:throw new InvalidDataException("Unlisted package asset"));d.Validate();
  // Commit only after every asset and the rewritten workspace validate. A failed
  // transfer removes only files this invocation created in its unique stage folder.
  Directory.CreateDirectory(staging);var created=new List<string>();
  try{
   int done=0;
   foreach(var (name,a) in pack.Files){
    cancel.ThrowIfCancellationRequested();string target=Path.Combine(staging,Path.GetFileName(name));
    using var input=pack.Entries[a.File].Open();using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created.Add(target);if(!Same(CopyExact(input,output,a.Length,cancel),a.Sha256))throw new InvalidDataException("Asset integrity mismatch: "+a.File);output.Flush(true);
    }progress?.Report(new("Verifying media",++done,pack.Files.Count));
   }
   var workspacePath=Path.Combine(staging,"workspace.presenter.json");WorkspaceFiles.Save(workspacePath,d,null);created.Add(workspacePath);
   cancel.ThrowIfCancellationRequested();Directory.Move(staging,unique);return new(d,unique);
  }finally{
   if(Directory.Exists(staging)){
    foreach(var path in created)if(File.Exists(path)&&Path.GetDirectoryName(path)==staging)File.Delete(path);
    if(!Directory.EnumerateFileSystemEntries(staging).Any())Directory.Delete(staging);
   }
  }
 }
}