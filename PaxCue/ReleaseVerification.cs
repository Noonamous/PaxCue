#if !MAC
using System.Diagnostics;
using System.IO;
using System.Windows;
using Studio.Core;

namespace PresenterStudio;

// The installed entry point owns verification too. Run each long check once and flush its
// name, elapsed time and outcome so a later failure never erases earlier evidence.
public partial class MainWindow{
 async void Verify(){
  var quick=QuickMode();
  string output=quick==null?"verification.txt":Environment.GetCommandLineArgs().Contains("--bench")?"benchmark.txt":"quick.txt";
  string report;
  int code=0;
  try{report=quick==null?await VerifyRelease():await quick();}
  catch(Exception ex){report=ex.ToString();code=1;}
  try{File.WriteAllText(Path.Combine(VerificationFiles.Folder,output),report);}
  catch(IOException){code=2;}
  catch(UnauthorizedAccessException){code=2;}
  Application.Current.Shutdown(code);
 }

 async Task<string> VerifyRelease(){
  var lines=new List<string>();
  var clock=Stopwatch.StartNew();
  using var log=new StreamWriter(Path.Combine(VerificationFiles.Folder,"verification-steps.tsv"),false){AutoFlush=true};
  log.WriteLine("Step\tWall ms\tResult");
  void pass(string name,string detail){
   var elapsed=clock.ElapsedMilliseconds;
   lines.Add(detail);
   log.WriteLine($"{name}\t{elapsed}\t{detail.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ')}");
   clock.Restart();
  }
  try{
   pass("Checks",Tests.Run());
   VerifyVisualEditors();
   ExportNativeBundle();
   pass("Editors","Visual editor, arrange, group, lock, crop, flip, draft commit, undo and native bundle review verified");
   pass("Media",await TestMedia());
   pass("Interop",await TestInterop());
   pass("Document transfers",await VerifyDocumentTransfers());
   pass("Decks",await TestDecks());
   pass("Recording",await TestRecording());
   pass("Long recording",await VerifyLongRecording());
   pass("Audio input",await VerifyAudioInput());
   pass("Audio output",await VerifyDirectAudioOutput());
   pass("RTMP",await VerifyRtmp());
   pass("Live input",await TestLiveInput());
   pass("Network video",await VerifyNetworkVideo());
   if(Environment.GetCommandLineArgs().Contains("--verify-experimental-srt"))pass("SRT",await VerifySrt());
   else{
    const string skipped="SKIPPED Experimental SRT loopback. Requires --verify-experimental-srt.";
    lines.Add(skipped);log.WriteLine($"SRT\t{clock.ElapsedMilliseconds}\t{skipped}");clock.Restart();
   }
   if(Environment.GetCommandLineArgs().Contains("--verify-long"))pass("Sustained capture",await VerifySustainedCapture());
   pass("Wall",await VerifyWall());
   pass("Preparation",await VerifyPreparation());
   await VerifyOperatorWorkflows(pass);
   return string.Join(Environment.NewLine,lines);
  }catch(Exception ex){
   log.WriteLine($"FAILED\t{clock.ElapsedMilliseconds}\t{ex.GetType().Name} {ex.Message.Replace('\r',' ').Replace('\n',' ')}");
   throw;
  }
 }

 // Keep the service half available for targeted regressions without rerunning
 // transport and playback probes or maintaining a duplicate list of assertions.
 async Task<string> CheckOperatorWorkflows(){
  var lines=new List<string>();
  await VerifyOperatorWorkflows((name,detail)=>lines.Add(name+"  "+detail));
  return string.Join(Environment.NewLine,lines);
 }
 async Task VerifyOperatorWorkflows(Action<string,string> pass){
   pass("Service",await VerifyFullService());
   pass("Capture protections",await VerifyProductionSafety()+" "+await VerifyInputSafety()+" "+VerifyCaptureInterface()+" "+VerifyStagePanels());
   pass("Live controls",await VerifyAlive());
   ShowMultiview();
   if(multiview?.Shown()!=true)throw new InvalidOperationException("Multiview window did not open");
   multiview.Close();
   OpenOutput(false,null);OpenOutput(true,null);
   if(outputs.Count!=2)throw new InvalidOperationException("Audience and stage output count");
   engine.Take(0);
   foreach(var window in outputs.Keys.ToArray())window.Close();
   pass("Windows","Multiview and two real WPF output windows opened and closed");
   pass("Key and fill",VerifyKeyFillWindows());
   pass("Overviews",VerifyOverviews());
   pass("Rundown",await VerifyRundownWorkflow());
   pass("Interrupted service",await VerifyInterruptedRehearsal());
   VerifyConsole();
   pass("Console",await VerifyInterface()+" "+await VerifyDraftInterface()+" Live versus selection, library browse, media drawer, preview switch, compact layout, embedded Edit and Reflow draft isolation verified");
   pass("Keyboard",VerifyKeyboardSafety()+" "+await VerifyTimerInterface()+" "+VerifyActiveAutomation());
   pass("Cue access",await VerifyOperatorAccess());
   VerifySlideStyleTransfer();VerifyTextCorrection();VerifyReadiness();
   pass("Preparation tools","Reviewed style transfer, text correction and single undo, scoped preflight preview and exact draft isolation verified");
   VerifyDraftAndTimers();
   pass("Draft and timers","Draft undo and redo, named timer stage binding, timer controls and private message management verified");
   pass("Message expiry",await VerifyStageMessageExpiry());
   pass("Workspace",VerifyWorkspaceSession());
   pass("Recovery",await CheckRecovery());
   pass("Portable package",VerifyPortableTransfer());
   pass("Review pack",VerifyReviewPack());
   pass("PDF",await VerifyPdfImport());
   pass("Auto-follow",await VerifyAutoFollow());
   pass("Device output",await VerifyDeviceOutput());
   pass("Large show",VerifyLargeShow());
   OpenThemeGallery();OpenLookMatrix();
   UpdateLayout();SaveVisual("operator.png",Host);
   pass("Layouts","Theme gallery, look matrix and operator console rendered");
 }

 void VerifyVisualEditors(){
  var editor=new VisualEditor(this,Scene.Text("Editor verification")){Opacity=0,ShowInTaskbar=false};
  editor.Show();editor.UpdateLayout();
  if(editor.Content is FrameworkElement visual)SaveVisual("editor.png",visual);
  editor.Close();
  var arranged=new VisualEditor(this,new Scene("Verification arrangement",[
   new(Guid.NewGuid(),ShapeType.Text,"Heading",120,120,700,180),
   new(Guid.NewGuid(),ShapeType.Rectangle,"",800,250,300,100,Rotation:90)])){Opacity=0,ShowInTaskbar=false};
  arranged.Show();arranged.VerifyArrangeObjects();arranged.Close();
  var imageEditor=new VisualEditor(this,new Scene("Image verification",[
   new(Guid.NewGuid(),ShapeType.Image,Path.Combine(VerificationFiles.Folder,"image-framing-proof.png"),150,120,1500,840)])){Opacity=0,ShowInTaskbar=false};
  imageEditor.Show();imageEditor.VerifyImageFraming();imageEditor.Close();
 }
}
#endif
