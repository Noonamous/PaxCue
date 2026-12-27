using System.IO.Compression;
namespace Studio.Core;
// Basic editable interchange, not a copy of the vendor's application or assets.
public static class NativeBundle{
 public const int MaxDocuments=40, MaxDocumentBytes=20_000_000, MaxTotalBytes=100_000_000;
 public sealed record Document(string Name,byte[] Bytes);
 public sealed record ExportResult(Document[] Documents,string[] Warnings);
 public static ExportResult Prepare(IEnumerable<Presentation> presentations,bool includeNotes=false){
  var items=presentations.Take(MaxDocuments+1).ToArray();
  if(items.Length<1||items.Length>MaxDocuments)throw new InvalidDataException("Choose 1-40 presentations for a bundle.");
  if(items.Select(p=>p.Id).Distinct().Count()!=items.Length)throw new InvalidDataException("Duplicate presentation selection.");
  var warnings=new HashSet<string>{"This basic bundle contains editable native presentations only, not a playlist link or media/PDF assets. Native vendor application rendering has not been verified."};
  var docs=new List<Document>();long total=0;
  foreach(var p in items){
   if(p.Cues.Length==0||p.Cues.Length>3000)throw new InvalidDataException("Native bundle requires 1-3000 slides per presentation.");
   foreach(var c in p.Cues)Workspace.ValidateScene(c.Visual);
   var title=string.Concat(p.Title.Normalize().Select(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c)?'_':c)).Trim(' ','.');
   if(title.Length>100)title=title[..100];
   if(string.IsNullOrWhiteSpace(title))title="Presentation";
   if(!includeNotes&&p.Cues.Any(c=>c.Notes.Length>0))warnings.Add("Private operator notes omitted.");
   var export=NativeExport.Write(includeNotes?p:p with{Cues=p.Cues.Select(c=>c with{Notes=""}).ToArray()});
   if(export.Bytes.Length>MaxDocumentBytes||(total+=export.Bytes.Length)>MaxTotalBytes)throw new InvalidDataException("Native bundle exceeds size limit.");
   foreach(var warning in export.Warnings)warnings.Add(warning);
   docs.Add(new($"{docs.Count+1:D2}-{title}.pro",export.Bytes));
  }
  return new(docs.ToArray(),warnings.ToArray());
 }
 public static void Write(ExportResult result,string file){
  if(result.Documents.Length<1||result.Documents.Length>MaxDocuments)throw new InvalidDataException("Invalid native bundle.");
  var temp=file+"."+Guid.NewGuid().ToString("N")+".writing";
  try{
   using(var archive=ZipFile.Open(temp,ZipArchiveMode.Create)){
    archive.CreateEntry("Media/");archive.CreateEntry("PDF/");
    long total=0;var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var doc in result.Documents){
     if(doc.Name.Contains('/')||doc.Name.Contains('\\')||!doc.Name.EndsWith(".pro",StringComparison.OrdinalIgnoreCase)||!used.Add(doc.Name)||doc.Bytes.Length>MaxDocumentBytes||(total+=doc.Bytes.Length)>MaxTotalBytes)throw new InvalidDataException("Invalid native bundle entry.");
     using var dest=archive.CreateEntry(doc.Name,CompressionLevel.Fastest).Open();dest.Write(doc.Bytes);
    }
   }
   File.Move(temp,file,true);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static Document[] Read(string path){using var archive=new NativeArchive(path);return Read(archive);}
 // Only documents are read here, into memory. Archive paths are never used as places to write.
 public static Document[] Read(NativeArchive archive,int maxDocuments=MaxDocuments,long maxTotal=MaxTotalBytes,bool allowNone=false){
  var items=archive.Items.Where(e=>e.Name.EndsWith(".pro",StringComparison.OrdinalIgnoreCase)).Take(maxDocuments+1).ToArray();
  if(items.Length>maxDocuments||items.Length<1&&!allowNone)throw new InvalidDataException($"This file needs 1 to {maxDocuments} presentations.");
  if(items.Select(e=>e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Length||items.Select(e=>Path.GetFileName(e.Name)).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Length)throw new InvalidDataException("Duplicate native document names.");
  if(items.Sum(e=>e.Length)>maxTotal)throw new InvalidDataException("Bundle document size limit.");
  return items.Select(e=>new Document(Path.GetFileName(e.Name),archive.Read(e,MaxDocumentBytes))).ToArray();
 }
}
