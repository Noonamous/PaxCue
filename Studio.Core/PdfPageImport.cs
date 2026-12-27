using System.Diagnostics;
using System.Text.RegularExpressions;
namespace Studio.Core;
// Prefer the packaged Windows PDF bridge even when Explorer does not inherit a shell PATH.
// Other platforms and earlier builds can use a separate, local Poppler installation.
public static class PdfPageImport{
 static string WindowsBridge=>AppPlaces.Helper("PdfPages");
 public static bool UsesWindowsRenderer(string executable)=>OperatingSystem.IsWindows()&&
  Path.GetFullPath(executable).Equals(WindowsBridge,StringComparison.OrdinalIgnoreCase)&&
  File.Exists(WindowsBridge)&&(File.GetAttributes(WindowsBridge)&FileAttributes.ReparsePoint)==0;
 public static string? Find()=>UsesWindowsRenderer(WindowsBridge)?WindowsBridge:ExternalTool.Find("pdftoppm","pdfinfo");
 static int PageCount(string report){
  var match=Regex.Match(report,@"(?m)^Pages:\s*(\d+)\s*$");
  if(!match.Success||!int.TryParse(match.Groups[1].Value,out int pages)||pages is <1 or >200)throw new InvalidDataException("PDF must contain 1-200 pages.");
  return pages;
 }
 static async Task<string> Run(string exe,IEnumerable<string> args,CancellationToken cancel,int seconds){
  cancel.ThrowIfCancellationRequested();
  var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(start,"PdfPages");
  foreach(var arg in args)start.ArgumentList.Add(arg);
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
  using var p=Process.Start(start)??throw new IOException("PDF renderer could not start");
  var stdout=p.StandardOutput.ReadToEndAsync(timeout.Token);var stderr=p.StandardError.ReadToEndAsync(timeout.Token);
  try{await p.WaitForExitAsync(timeout.Token);var report=await stdout;await stderr;if(p.ExitCode==3&&UsesWindowsRenderer(exe))throw new InvalidDataException("PDF must contain 1-200 pages.");if(p.ExitCode!=0)throw new InvalidDataException("PDF renderer rejected this document (encrypted, malformed or unsupported PDF).");return report;}
  catch(Exception error){
   try{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}}catch{}
   if(error is OperationCanceledException&&!cancel.IsCancellationRequested)throw new TimeoutException("The PDF renderer timed out.",error);
   throw;
  }
 }
 public static async Task<ImportResult> Read(string pdf,string executable,string output,CancellationToken cancel=default){
  pdf=Path.GetFullPath(pdf);executable=Path.GetFullPath(executable);output=Path.GetFullPath(output);
  cancel.ThrowIfCancellationRequested();
  if(!Path.GetExtension(pdf).Equals(".pdf",StringComparison.OrdinalIgnoreCase)||(OperatingSystem.IsWindows()&&pdf.StartsWith(@"\\",StringComparison.Ordinal))||
   (File.GetAttributes(pdf)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Choose a local PDF under 100 MB.");
  // Keep the approved pages stable between pdfinfo and rendering on Windows.
  using var source=new FileStream(pdf,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(source.Length is <1 or >100_000_000)throw new InvalidDataException("Choose a local PDF under 100 MB.");
  var modified=File.GetLastWriteTimeUtc(pdf);var length=source.Length;
  if(Directory.Exists(output)||File.Exists(output))throw new IOException("Choose a unique import directory.");
  bool system=UsesWindowsRenderer(executable);
  int pages=0;
  if(!system){
   if(!ExternalTool.Is(executable,"pdftoppm")||!File.Exists(executable))throw new InvalidDataException("Choose an installed "+ExternalTool.FileName("pdftoppm")+" from Poppler.");
   var info=ExternalTool.Beside(executable,"pdfinfo");if(!File.Exists(info))throw new InvalidDataException(ExternalTool.FileName("pdfinfo")+" must be installed beside "+ExternalTool.FileName("pdftoppm")+".");
   pages=PageCount(await Run(info,[pdf],cancel,20));
  }
  cancel.ThrowIfCancellationRequested();
  Directory.CreateDirectory(output);
  if((File.GetAttributes(output)&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a local import folder.");
  try{
   if(system){
    // The worker creates page-N.png exclusively. A nested staging
    // directory can exceed MAX_PATH. Preserve normal paths in the workspace.
    var destination=output;
    if(output.Length+@"\page-200.png".Length>=260&&!output.StartsWith(@"\\?\",StringComparison.Ordinal)&&!output.StartsWith(@"\\.\",StringComparison.Ordinal))
     destination=output.StartsWith(@"\\",StringComparison.Ordinal)?@"\\?\UNC\"+output[2..]:@"\\?\"+output;
    pages=PageCount(await Run(executable,[pdf,destination],cancel,120));
   }
   else await Run(executable,["-q","-f","1","-l",pages.ToString(System.Globalization.CultureInfo.InvariantCulture),"-scale-to","1920","-png",pdf,Path.Combine(output,"page")],cancel,120);
   cancel.ThrowIfCancellationRequested();
   if(File.GetLastWriteTimeUtc(pdf)!=modified||new FileInfo(pdf).Length!=length)throw new IOException("The PDF changed during conversion. Import again.");
   var numbered=Directory.EnumerateFiles(output,"page-*.png").Select(p=>{var number=Regex.Match(Path.GetFileName(p),@"^page-(\d+)\.png$");return(Path:p,Index:number.Success&&int.TryParse(number.Groups[1].Value,out int n)?n:0);}).OrderBy(x=>x.Index).ToArray();
   if(numbered.Length!=pages||!numbered.Select(x=>x.Index).SequenceEqual(Enumerable.Range(1,pages)))throw new InvalidDataException("PDF conversion produced incomplete pages.");
   long bytes=0;var cues=new List<Cue>();
   foreach(var x in numbered){cancel.ThrowIfCancellationRequested();bytes+=new FileInfo(x.Path).Length;if(bytes>500_000_000||(File.GetAttributes(x.Path)&FileAttributes.ReparsePoint)!=0||RasterDimensions.Read(x.Path) is not {W:<=1920,H:<=1920})throw new InvalidDataException("PDF rendered image limit exceeded or invalid PNG.");
    var label="Page "+x.Index;var scene=new Scene(label,[new Element(Guid.NewGuid(),ShapeType.Image,x.Path,0,0,1920,1080,ScaleMode:"Fit")],"#000000");
    Workspace.ValidateScene(scene);cues.Add(new(Guid.NewGuid(),label,scene,[]));}
   var presentation=new Presentation(Guid.NewGuid(),Path.GetFileNameWithoutExtension(pdf),cues.ToArray(),[new Group(Guid.NewGuid(),"PDF pages","#3972BD",cues.Select(c=>c.Id).ToArray())],[]);
   return new(presentation,["PDF pages are imported as fitted static raster artwork, not editable PDF text, animations or embedded media. Original PDF is unchanged."]);
  }catch{
   // Only delete matching generated page files from the new verified folder.
   try{
    if(Directory.Exists(output)&&(File.GetAttributes(output)&FileAttributes.ReparsePoint)==0){
     foreach(var file in Directory.EnumerateFiles(output,"page-*.png"))
      if(Regex.IsMatch(Path.GetFileName(file),@"^page-\d+\.png$")&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)==0)File.Delete(file);
     if(!Directory.EnumerateFileSystemEntries(output).Any())Directory.Delete(output);
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}
   throw;
  }
 }
}
