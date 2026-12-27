using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 bool PdfReady(){
  if(!CanImport()||!WorkspaceReady(replacing:true))return false;
  if(outputs.Count>0||liveStream!=null||streamOpening||streamEnding||recorder!=null||recordingOpening||recordingEnding){
   state.Text=T("Finish live output and active automation before PDF conversion.");return false;
  }
  return true;
 }
 sealed record PdfReview(Workspace Show,long Session,OperatorAccount? Account);
 bool PdfCurrent(PdfReview review)=>ReferenceEquals(review.Show,doc)&&ReferenceEquals(review.Account,person)&&review.Session==mediaSession;
 void ImportPdfPages(){
  if(!PdfReady())return;
  var review=new PdfReview(doc,mediaSession,person);
  var file=new OpenFileDialog{Filter=T("PDF document")+"|*.pdf"};if(file.ShowDialog(this)!=true)return;
  string? renderer=PdfPageImport.Find();
  if(renderer==null){
   MessageBox.Show(this,"PDF pages use an installed Poppler renderer. Choose pdftoppm.exe with pdfinfo.exe in the same folder. Nothing will be downloaded.","Optional PDF renderer",MessageBoxButton.OK,MessageBoxImage.Information);
   var exe=new OpenFileDialog{Filter="Poppler renderer|"+ExternalTool.FileName("pdftoppm")};if(exe.ShowDialog(this)!=true)return;renderer=exe.FileName;
  }
  if(!PdfCurrent(review)||!PdfReady())return;
  if(importOperation!=null||packageOperation!=null){state.Text=T("Wait for the current transfer to finish.");return;}
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Import PDF as slides",panel,560,340);
  panel.Children.Add(TransferTitle(Path.GetFileName(file.FileName)));
  panel.Children.Add(Note("Each page becomes a fitted image. Text stays in the image. Live output stays unchanged."));
  var progress=new ProgressBar{IsIndeterminate=true,Height=6,Margin=new Thickness(0,8,0,12),Foreground=Ui.Blue};panel.Children.Add(progress);
  var hint=TransferInfo(T("Preparing PDF."));panel.Children.Add(hint);
  using var cancel=new CancellationTokenSource();bool running=true,failed=false;
  Button stop=null!;
  void abort(){
   if(!running){w.Close();return;}
   if(cancel.IsCancellationRequested)return;
   stop.IsEnabled=false;hint.Text=T("Cancelling conversion.");cancel.Cancel();
  }
  stop=Btn("Cancel",abort);panel.Children.Add(TransferActions(stop));
  w.Closing+=(_,args)=>{if(running){args.Cancel=true;abort();}};
  w.Loaded+=async(_,_)=>{
   try{
    if(!PdfCurrent(review)||!PdfReady()||importOperation!=null||packageOperation!=null)throw new OperationCanceledException();
    importOperation=cancel;
    using var assets=new ImportAssets();
    var imported=await assets.ReadPdf(file.FileName,renderer,cancel.Token);
    cancel.Token.ThrowIfCancellationRequested();
    if(!PdfCurrent(review)||!PdfReady()||!ReferenceEquals(importOperation,cancel))throw new OperationCanceledException();
    Rebase(doc with{Library=[..doc.Library,imported.Presentation]});assets.Accept();
    state.Text=string.Format(T("Imported {0} PDF pages. Live output unchanged."),imported.Presentation.Cues.Length);
   }catch(OperationCanceledException){state.Text=T("PDF import cancelled.");}
   catch(Exception ex){
    // Keep the error with the source name. A second modal hides the original context.
    failed=true;progress.Visibility=Visibility.Collapsed;progress.IsIndeterminate=false;
    hint.Foreground=Bad;hint.Text=T("PDF import failed")+"\n"+T(ex.Message);state.Text=hint.Text.Replace('\n',' ');
    stop.Content=T("Close");stop.IsEnabled=true;stop.Focus();
   }finally{
    if(ReferenceEquals(importOperation,cancel))importOperation=null;
    running=false;if(!failed)w.Close();
   }
  };w.ShowDialog();
 }
 async Task<string> VerifyPdfImport(){
  var renderer=PdfPageImport.Find();if(renderer==null)return "optional PDF renderer unavailable (PDF import not exercised)";
  var output=Path.Combine(VerificationFiles.Folder,"PDF-test-"+Guid.NewGuid().ToString("N"));var live=engine.State;
  var source=Path.Combine(VerificationFiles.Folder,"Review-pack-proof.pdf");
  var original=File.ReadAllBytes(source);
  // Exercise the packaged bridge above the legacy 260-character output limit.
  if(PdfPageImport.UsesWindowsRenderer(renderer))
   while(output.Length<261)output=Path.Combine(output,new string('d',Math.Min(100,261-output.Length)));
  var imported=await PdfPageImport.Read(source,renderer,output);
  if(imported.Presentation.Cues.Length!=3||!imported.Presentation.Cues.Select(c=>c.Name).SequenceEqual(new[]{"Page 1","Page 2","Page 3"})||imported.Presentation.Cues.Any(c=>c.Visual.Elements.Single().Type!=ShapeType.Image||!File.Exists(c.Visual.Elements.Single().Value))||engine.State!=live)throw new InvalidDataException("Actual PDF page import/order/live isolation failed");
  var paths=imported.Presentation.Cues.Select(c=>c.Visual.Elements.Single().Value).ToArray();
  if(paths.Select(p=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p)))).Distinct().Count()!=3||
     imported.Presentation.Cues.Any(c=>c.Visual.Elements.Single().ScaleMode!="Fit"))throw new InvalidDataException("Duplicate or incorrectly scaled PDF pages");
  using(var stop=new CancellationTokenSource()){
   var cancelled=Path.Combine(output,"cancelled");bool stopped=false;stop.Cancel();
   try{await PdfPageImport.Read(source,renderer,cancelled,stop.Token);}catch(OperationCanceledException){stopped=true;}
   if(!stopped||Directory.Exists(cancelled))throw new IOException("Pre-cancelled PDF started extraction");
  }
  var originalRunner=runner;
  try{
   runner=new TimelineRunner(()=>0,_=>throw new InvalidOperationException("Paused timeline fired during PDF import"));
   runner.Start(new("PDF rehearsal",30,false,[new(29,null,[],"Do not fire")]));
   runner.Seek(12.5);
   if(CanImport()||runner.Phase!=RunPhase.Paused||runner.Position!=12.5)throw new InvalidOperationException("Paused timeline could be lost to import");
  }finally{runner=originalRunner;}
  using(var stop=new CancellationTokenSource()){
   var interrupted=Path.Combine(output,"interrupted");bool stopped=false;
   var pending=PdfPageImport.Read(source,renderer,interrupted,stop.Token);
   var sidecar=Path.Combine(interrupted,"keep.txt");
   if(Directory.Exists(interrupted))File.WriteAllText(sidecar,"Unrelated");
   stop.Cancel();
   try{await pending;}catch(OperationCanceledException){stopped=true;}
   if(!stopped||Directory.Exists(interrupted)&&(!File.Exists(sidecar)||File.ReadAllText(sidecar)!="Unrelated"||Directory.GetFiles(interrupted,"page-*.png").Length!=0))
    throw new IOException("Active PDF cancellation left pages or damaged a sidecar");
  }
  var broken=Path.Combine(output,"invalid.pdf");var bad=Path.Combine(output,"broken");
  File.WriteAllText(broken,"Not a PDF");bool rejected=false;
  try{await PdfPageImport.Read(broken,renderer,bad);}catch(InvalidDataException){rejected=true;}
  if(!rejected||Directory.Exists(bad))throw new InvalidDataException("Malformed PDF left an incomplete directory");
  var review=new PdfReview(doc,mediaSession,person);
  if(!PdfCurrent(review)||PdfCurrent(review with{Session=mediaSession+1})||PdfCurrent(review with{Show=doc with{}}))
   throw new InvalidOperationException("Stale PDF accepted");
  string extracted="";
  using(var staged=new ImportAssets()){
   var pending=await staged.ReadPdf(source,renderer,default);
   extracted=Path.GetDirectoryName(pending.Presentation.Cues[0].Visual.Elements[0].Value)!;
   if(!Directory.Exists(extracted))throw new IOException("Missing staged PDF");
   File.WriteAllText(Path.Combine(extracted,"unrelated.txt"),"Keep");
  }
  if(!File.Exists(Path.Combine(extracted,"unrelated.txt"))||Directory.GetFiles(extracted).Length!=1)
   throw new IOException("Discarding a rejected PDF must only remove the pages it created");
  using(var staged=new ImportAssets()){
   var pending=await staged.ReadPdf(source,renderer,default);
   extracted=Path.GetDirectoryName(pending.Presentation.Cues[0].Visual.Elements[0].Value)!;
  }
  if(Directory.Exists(extracted)||engine.State!=live||!File.ReadAllBytes(source).SequenceEqual(original))
   throw new IOException("Discarding PDF pages changed the source or live output or left media behind");
  return (PdfPageImport.UsesWindowsRenderer(renderer)?"Windows.Data.Pdf":"Poppler")+" verified with three distinct ordered pages, Fit, pre-start and active cancellation, invalid input, stale workspace, preserved sidecar and paused timeline, staged cleanup, unchanged source and live state";
 }
}
