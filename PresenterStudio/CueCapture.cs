using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

// Approvals are local to this workspace and this exact destination. Never serialize them.
public partial class MainWindow{
 sealed record CaptureChoice(Guid? Id,bool Stage,string Name,DisplayProfile? Approved=null,Scene? ApprovedStage=null);
 sealed record CueRecording(string Folder,bool Audio,CaptureChoice Target);
 sealed record CueStream(string Executable,string Endpoint,CaptureChoice Target,StreamSettings Settings,bool Audio,bool Input,int InputGeneration=0);
 CaptureChoice recordingTarget=new(null,false,"Audience program");
 CueRecording? cueRecording;
 CueStream? cueStream;
 long lastCaptureSerial,pendingRecording,pendingStream;
 readonly HashSet<Window> screensOff=[];

 Scene? CaptureLayout(DisplayProfile? profile)=>profile is {Stage:true,StageLayout:string name}?(doc.StageTemplates??[]).FirstOrDefault(t=>t.Name==name)?.Layout:null;
 CaptureChoice[] CaptureChoices()=>[
  new(null,false,T("Audience program")),new(null,true,T("Stage confidence (may contain private notes)")),
  ..(doc.Displays??[]).Where(d=>d.Enabled).Select(d=>new CaptureChoice(d.Id,d.Stage,d.Stage?MonitorName(d)+" ("+T("Private stage")+")":MonitorName(d),d.Freeze(doc),CaptureLayout(d)))
 ];
 DisplayProfile? ResolveCaptureTarget(CaptureChoice target){
  if(target.Id is not Guid id)return null;
  var profile=(doc.Displays??[]).SingleOrDefault(d=>d.Id==id&&d.Enabled&&d.Stage==target.Stage)?.Freeze(doc);
  if(profile==null||profile!=target.Approved||CaptureLayout(profile)!=target.ApprovedStage)
   throw new InvalidOperationException(T("Output changed. Review the destination before starting capture."));
  return profile;
 }
 void WithdrawChangedApprovals(){
  bool valid(CaptureChoice c){
   try{ResolveCaptureTarget(c);return true;}
   catch(InvalidOperationException){return false;}
  }
  bool changed=false;
  if(cueRecording!=null&&!valid(cueRecording.Target)){cueRecording=null;pendingRecording=0;changed=true;}
  if(cueStream!=null&&!valid(cueStream.Target)){cueStream=null;pendingStream=0;changed=true;}
  if(changed)state.Text=T("Output changed. Review the destination before starting capture.");
 }
 void ForgetCueCapture(){
  audioInput.EndMuteScope();
  cueRecording=null;cueStream=null;pendingRecording=pendingStream=0;
  recordingTarget=new(null,false,T("Audience program"));
 }
 void SyncCaptureRequests(Snapshot s){
  if(s.CaptureSerial<=lastCaptureSerial)return;
  // Engine emits ordered serials. A later stop cancels even a start waiting in the dispatcher.
  foreach(var r in s.CaptureRequests??[]){
   if(r.Serial<=lastCaptureSerial)continue;
   lastCaptureSerial=r.Serial;
   switch(r.Kind){
    case ActionKind.StartRecording:
     if(cueRecording is not CueRecording grant){
      state.Text=T("This slide asks to start recording. Allow it first in Media > Recording and streaming from slides.");
      break;
     }
     if(recorder!=null||recordingOpening||recordingEnding)break;
     pendingRecording=r.Serial;
     bool mayRecord()=>!recordingClosing&&pendingRecording==r.Serial&&ReferenceEquals(cueRecording,grant);
     Dispatcher.BeginInvoke(new Action(()=>{
      if(!mayRecord())return;
      Attempt(()=>BeginRecording(CueRecordingPath(grant.Folder,DateTime.Now),grant.Audio,false,grant.Target,mayRecord));
     }));
     break;
    case ActionKind.StopRecording:
     pendingRecording=0;
     if(recorder is { } writer)Dispatcher.BeginInvoke(new Action(()=>{if(ReferenceEquals(recorder,writer))StopRecording();}));
     break;
    case ActionKind.StartStream:
     if(cueStream is not CueStream stream||stream.Input&&stream.InputGeneration!=audioInput.Generation){
      state.Text=T("This slide asks to start the stream. Allow it first in Media > Recording and streaming from slides.");
      break;
     }
     if(liveStream!=null||streamOpening||streamEnding)break;
     pendingStream=r.Serial;
     bool mayStream()=>!streamShutdown&&pendingStream==r.Serial&&ReferenceEquals(cueStream,stream)
      &&(!stream.Input||stream.InputGeneration==audioInput.Generation);
     Dispatcher.BeginInvoke(new Action(()=>{
      if(mayStream())StartStreaming(stream.Executable,stream.Endpoint,stream.Target,stream.Settings,stream.Audio,stream.Input,mayStream);
     }));
     break;
    case ActionKind.StopStream:
     pendingStream=0;
     if(liveStream is { } sending)Dispatcher.BeginInvoke(new Action(()=>{if(ReferenceEquals(liveStream,sending))StopStreaming();}));
     break;
    // A slide never opens an input device.
    case ActionKind.MuteInput:audioInput.SetSlideMute(true);break;
    case ActionKind.UnmuteInput:audioInput.SetSlideMute(false);break;
   }
  }
 }
 static string CueRecordingPath(string folder,DateTime at){
  if(!Directory.Exists(folder))throw new DirectoryNotFoundException(T("Recording folder is unavailable. Choose it again."));
  var name="Service "+at.ToString("yyyy-MM-dd HH.mm.ss",System.Globalization.CultureInfo.InvariantCulture);
  for(int i=1;i<=1000;i++){
   var path=Path.Combine(folder,name+(i==1?"":" ("+i+")")+".mp4");
   if(!File.Exists(path)&&!Directory.Exists(path))return path;
  }
  throw new IOException(T("Choose a different recording folder."));
 }
 void CueCapturePanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};
  var w=Dialog("Recording and streaming from slides",panel,610,580);
  panel.Children.Add(Note(T("Allow cues to start capture for this workspace only. Revoking permission cancels pending starts. It leaves active sessions running.")));
  panel.Children.Add(Heading("Recording"));
  var target=Note("");panel.Children.Add(target);
  var rec=Note("");panel.Children.Add(rec);
  var audioAvailable=File.Exists(AppPlaces.Helper("ProcessAudio"));
  var sound=ProductionField(new CheckBox{Content=T("Include PaxCue's sound"),IsChecked=cueRecording?.Audio==true,Foreground=TextMain,Margin=new Thickness(0,8,0,8)},"Include PaxCue's sound");
  panel.Children.Add(sound);
  var feedback=ProductionStatus("",Warn);feedback.Visibility=Visibility.Collapsed;
  Action refresh=null!;
  var allow=Primary(ProductionButton("Allow recording…",feedback,()=>{
   feedback.Visibility=Visibility.Visible;
   if(!File.Exists(AppPlaces.Helper("MediaEncoder")))throw new FileNotFoundException("The video encoder is missing from this copy of PaxCue.");
   ResolveCaptureTarget(recordingTarget);var requested=recordingTarget;
   var f=new Microsoft.Win32.OpenFolderDialog{Title=T("Where should recordings go?")};
   if(f.ShowDialog(w)!=true){feedback.Visibility=Visibility.Collapsed;return;}
   if(requested!=recordingTarget)throw new InvalidOperationException(T("Check the recording output again."));
   ResolveCaptureTarget(requested);pendingRecording=0;
   cueRecording=new(f.FolderName,sound.IsChecked==true&&audioAvailable,requested);refresh();
  }));
  var revoke=Btn("Revoke permission",()=>{cueRecording=null;pendingRecording=0;refresh();});
  var settings=Btn("Recording settings…",()=>{w.Close();RecordingSettings();});
  panel.Children.Add(ProductionActions(allow,revoke,settings));panel.Children.Add(feedback);
  panel.Children.Add(Heading("Stream"));var str=Note("");panel.Children.Add(str);
  var connect=Btn("Set up a stream…",()=>{w.Close();StreamingPanel();});
  var unarm=Btn("Revoke permission",()=>{cueStream=null;pendingStream=0;refresh();});
  panel.Children.Add(ProductionActions(connect,unarm));
  void showState(){
   var approved=cueRecording!=null;var source=cueRecording?.Target??recordingTarget;
   target.Text=T("Recording output")+"    "+source.Name;target.Foreground=source.Stage?Warn:TextMuted;
   rec.Text=cueRecording==null?T("Choose a recording folder to allow slides to start recording."):T("Recording allowed")+"\n"+cueRecording.Folder;
   allow.Content=T(approved?"Change folder…":"Allow recording…");ProductionField(allow,approved?"Change folder…":"Allow recording…");
   revoke.Visibility=approved?Visibility.Visible:Visibility.Collapsed;
   settings.IsEnabled=recorder==null&&!recordingOpening&&!recordingEnding;
   sound.IsEnabled=audioAvailable&&!approved;sound.Visibility=audioAvailable||cueRecording?.Audio==true?Visibility.Visible:Visibility.Collapsed;
   feedback.Visibility=Visibility.Collapsed;
   str.Text=cueStream==null?T("To allow streaming, set up a stream and choose Keep ready for slides."):
    cueStream.Target.Name+"  →  "+StreamEndpoint.HostLabel(new Uri(cueStream.Endpoint));
   str.Foreground=cueStream?.Target.Stage==true?Warn:TextMuted;
   unarm.Visibility=cueStream==null?Visibility.Collapsed:Visibility.Visible;
   connect.IsEnabled=liveStream==null&&!streamOpening&&!streamEnding;
   if(!connect.IsEnabled&&cueStream==null)str.Text=T("Stop streaming before changing the connection.");
  }
  refresh=showState;showState();
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("cue-capture.png",w);w.Close();}else w.ShowDialog();
 }
 void ToggleScreen(Window w){
  var s=outputs[w];s.Off=!s.Off;
  if(s.Off)screensOff.Add(w);else screensOff.Remove(w);
  s.InvalidateVisual();RefreshOutputMonitors();
 }
}
