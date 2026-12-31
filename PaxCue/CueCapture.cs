using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

// Approvals are local to this workspace and this exact destination. Never serialize them.
public partial class MainWindow{
 sealed record CaptureChoice(Guid? Id,bool Stage,string Name,DisplayProfile? Approved=null,Scene? ApprovedStage=null);
 sealed record CueRecording(string Folder,bool Audio,CaptureChoice Target,bool Input=false,int InputGeneration=0);
 sealed record CueStream(string Executable,string Endpoint,CaptureChoice Target,StreamSettings Settings,bool Audio,bool Input,int InputGeneration=0,string? EncoderDigest=null,string Name="",StreamDestination? Second=null){
  internal StreamDestination[] To=>[new(Name.Length>0?Name:T("Stream"),Endpoint),..Second==null?Array.Empty<StreamDestination>():[Second]];
  public override string ToString()=>"Slide permission to stream"; // Never the address, which holds the key.
 }
 CaptureChoice recordingTarget=new(null,false,"Audience program");
 CueRecording? cueRecording;
 CueStream? cueStream;
 long lastCaptureSerial,pendingRecording,pendingStream;
 /// <summary>The recording and the stream that a slide has just stopped. The stop itself comes a moment later.</summary>
 object? recordingStopAsked,streamStopAsked;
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
  // Nor does the next workspace or operator start a destination again. One that is being sent goes on.
  foreach(var route in streamRoutes)route.Forget();
  if(streamRoutes.RemoveAll(r=>!r.Busy&&!r.Failed)>0)ShowStreamStatus();
 }
 void SyncCaptureRequests(Snapshot s){
  if(s.CaptureSerial<=lastCaptureSerial)return;
  // Paired stops from this snapshot share the first valid dispatcher stop boundary.
  long? stopAt=null;
  // A recording and a stream that both start from this snapshot begin at one time. Decided when the dispatcher runs them, so after this loop.
  // The last start of each kind counts. One that was replaced says nothing about the other route.
  var both=new CaptureStart();long recordingSerial=0,streamSerial=0;CaptureStart? together()=>recordingSerial!=0&&streamSerial!=0?both:null;
  // Engine emits ordered serials. A later stop cancels even a start waiting in the dispatcher.
  foreach(var r in s.CaptureRequests??[]){
   if(r.Serial<=lastCaptureSerial)continue;
   lastCaptureSerial=r.Serial;
   switch(r.Kind){
    case ActionKind.StartRecording:
     // While one runs there is nothing to ask for. One that is being stopped, by this slide or before, is closed first. So stop and start on one slide close the file and begin a new one.
     var tape=recordingKey;bool runs=recorder!=null||recordingOpening,closes=recordingEnding||runs&&tape!=null&&ReferenceEquals(recordingStopAsked,tape);
     if(runs&&!closes)break;
     if(cueRecording is not CueRecording grant||grant.Input&&grant.InputGeneration!=audioInput.Generation){
      string ask=T("This slide asks to start recording. Allow it first in Media > Recording and streaming from slides.");RecordingRefused(ask,ask);
      break;
     }
     // A stream asked for at the same time does not wait for a file that is being closed.
     pendingRecording=r.Serial;if(!closes)recordingSerial=r.Serial;
     bool mayRecord()=>!recordingClosing&&pendingRecording==r.Serial&&ReferenceEquals(cueRecording,grant)
      &&(!grant.Input||grant.InputGeneration==audioInput.Generation);
     async void begin(){
      bool begun=false;
      try{
       while(closes&&ReferenceEquals(recordingKey,tape)&&(recorder!=null||recordingOpening||recordingEnding)){await Task.Delay(20);if(!mayRecord())return;}
       if(!mayRecord()||recorder!=null||recordingOpening||recordingEnding)return;
       var path=CueRecordingPath(grant.Folder,DateTime.Now);begun=true;BeginRecording(path,grant.Audio,grant.Input,grant.Target,mayRecord,together());
      }catch(Exception e){RecordingRefused(Reason(e));}
      finally{if(!begun&&recordingSerial==r.Serial)both.RecorderGone();}
     }
     Dispatcher.BeginInvoke(new Action(begin));
     break;
    case ActionKind.StopRecording:
     pendingRecording=0;recordingStart?.Cancel();
     // Compared by the recording, not by its file, which can change before the stop comes.
     if(recorder!=null||recordingOpening){
      var asked=recordingStopAsked=recordingKey;
      if(recorder!=null)Dispatcher.BeginInvoke(new Action(()=>{if(recorder!=null&&ReferenceEquals(recordingKey,asked))EndRecording(stopAt??=System.Diagnostics.Stopwatch.GetTimestamp());}));
     }
     break;
    case ActionKind.StartStream:
     if(cueStream is {} priorStream&&!priorStream.To.All(one=>ExperimentalSrt.CueAllowed(one.Address))){
      cueStream=null;pendingStream=0;StreamRefused(T(ExperimentalSrt.ManualOnly));break;
     }
     // As for a recording: one that goes on needs no start. One that is being stopped, by this slide or before, ends first, and then the new one begins.
     var sent=streamRun;bool sends=liveStream!=null||streamOpening,ends=sends?sent!=null&&ReferenceEquals(streamStopAsked,sent):streamEnding;
     if(sends&&!ends)break;
     if(cueStream is not CueStream stream||stream.Input&&stream.InputGeneration!=audioInput.Generation){
      StreamRefused(T("This slide asks to start the stream. Allow it first in Media > Recording and streaming from slides."));
      break;
     }
     // A recording asked for at the same time does not wait for a stream that is ending.
     pendingStream=r.Serial;if(!ends)streamSerial=r.Serial;
     bool mayStream()=>!streamShutdown&&pendingStream==r.Serial&&ReferenceEquals(cueStream,stream)
      &&(!stream.Input||stream.InputGeneration==audioInput.Generation);
     async void open(){
      while(ends&&ReferenceEquals(streamRun,sent)&&(liveStream!=null||streamOpening||streamEnding)){await Task.Delay(20);if(!mayStream())return;}
      if(mayStream()&&liveStream==null&&!streamOpening&&!streamEnding)StartStreaming(new StreamRun(stream.Executable,stream.EncoderDigest,stream.Target,stream.Settings,stream.Audio,stream.Input,audioInput.Generation),stream.To,mayStream,together:together());
      else if(streamSerial==r.Serial)both.StreamGone();
     }
     Dispatcher.BeginInvoke(new Action(open));
     break;
    case ActionKind.StopStream:
     pendingStream=0;streamAttempt++;if(liveStream!=null||streamOpening)streamStopAsked=streamRun;
     // Compared by the stream, not by one of its destinations: if that one is lost meanwhile, the others still have to stop.
     if(streamRun is { } sending&&streamRoutes.Any(route=>route.Sender!=null))Dispatcher.BeginInvoke(new Action(()=>{if(ReferenceEquals(streamRun,sending))EndStreaming(stopAt??=System.Diagnostics.Stopwatch.GetTimestamp());}));
     break;
    // A slide never opens an input device.
    case ActionKind.MuteInput:audioInput.SetSlideMute(true);break;
    case ActionKind.UnmuteInput:audioInput.SetSlideMute(false);break;
   }
  }
 }
 /// <summary>The operator takes the permission back. That also ends what a slide started and what has not begun: a destination still connecting. One that is being sent goes on.</summary>
 void RevokeStreamPermission(){
  cueStream=null;pendingStream=0;
  foreach(var route in streamRoutes.Where(r=>r.Connecting&&r.FromSlide).ToArray())StopRoute(route);
 }
 static string RecordingName(DateTime at)=>"Service "+at.ToString("yyyy-MM-dd HH.mm.ss",System.Globalization.CultureInfo.InvariantCulture);
 static string CueRecordingPath(string folder,DateTime at){
  if(!Directory.Exists(folder))throw new DirectoryNotFoundException(T("Recording folder is unavailable. Choose it again."));
  var name=RecordingName(at);
  for(int i=1;i<=1000;i++){
   var path=Path.Combine(folder,name+(i==1?"":" ("+i+")")+".mp4");
   if(!File.Exists(path)&&!Directory.Exists(path))return path;
  }
  throw new IOException(T("Choose a different recording folder."));
 }
 void CueCapturePanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};
  var w=Dialog("Recording and streaming from slides",panel,610,660);
  panel.Children.Add(Note(T("Allow cues to start capture for this workspace only. Revoking permission cancels pending starts. It leaves active sessions running.")));
  panel.Children.Add(Heading("Recording"));
  var target=Note("");panel.Children.Add(target);
  var rec=Note("");panel.Children.Add(rec);var space=ProductionStatus("",TextMuted);space.Visibility=Visibility.Collapsed;panel.Children.Add(space);
  // Asked away from this window: a folder in the network can take its time.
  async void showSpace(){
   var grant=cueRecording;if(grant==null){space.Visibility=Visibility.Collapsed;return;}
   var ask=askDrive;var drive=await Task.Run(()=>ask(Path.Combine(grant.Folder,"Service.mp4"),null));if(!ReferenceEquals(cueRecording,grant))return;
   (space.Text,bool warns)=FolderRoom(drive);space.Foreground=warns?Warn:TextMuted;space.Visibility=space.Text==""?Visibility.Collapsed:Visibility.Visible;
  }
  panel.Children.Add(Note("A slide with Stop recording and then Start recording closes the file and begins a new one."));
  var audioAvailable=File.Exists(AppPlaces.Helper("ProcessAudio"));
  var sound=ProductionField(new CheckBox{Content=T("Include PaxCue's sound"),IsChecked=cueRecording?.Audio==true,Foreground=TextMain,Margin=new Thickness(0,8,0,8)},"Include PaxCue's sound");
  panel.Children.Add(sound);
  // The input as it is now. Stopping it or choosing another one takes the permission away, as for a stream.
  int reviewed=audioInput.Generation;bool inputReady()=>InputAudioAvailable&&audioInput.Generation==reviewed;
  var input=ProductionField(new CheckBox{Content=T("Include enabled local audio input"),IsChecked=cueRecording?.Input==true,Foreground=TextMain,Margin=new Thickness(0,0,0,8)},"Include enabled local audio input","Preview the input and enable it for capture first.");
  panel.Children.Add(input);var heard=ProductionStatus();panel.Children.Add(heard);
  var feedback=ProductionStatus("",Warn);feedback.Visibility=Visibility.Collapsed;
  Action refresh=null!;
  var allow=Primary(ProductionButton("Allow recording…",feedback,()=>{
   feedback.Visibility=Visibility.Visible;
   if(!File.Exists(AppPlaces.Helper("MediaEncoder")))throw new FileNotFoundException("The video encoder is missing from this copy of PaxCue.");
   ResolveCaptureTarget(recordingTarget);var requested=recordingTarget;
   var f=new Microsoft.Win32.OpenFolderDialog{Title=T("Where should recordings go?")};
   if(f.ShowDialog(w)!=true){feedback.Visibility=Visibility.Collapsed;return;}
   if(requested!=recordingTarget)throw new InvalidOperationException(T("Check the recording output again."));
   if(input.IsChecked==true&&!inputReady())throw new InvalidOperationException(InputGone);
   ResolveCaptureTarget(requested);pendingRecording=0;
   cueRecording=new(f.FolderName,sound.IsChecked==true&&audioAvailable,requested,input.IsChecked==true,reviewed);refresh();
  }));
  var revoke=Btn("Revoke permission",()=>{cueRecording=null;pendingRecording=0;refresh();});
  var settings=Btn("Recording settings…",()=>{w.Close();RecordingSettings();});
  var enable=Btn("Local audio input…",()=>{w.Close();AudioInputPanel();});
  panel.Children.Add(ProductionActions(allow,revoke,enable,settings));panel.Children.Add(feedback);
  void soundState(){
   bool approved=cueRecording!=null,ready=inputReady(),gone=cueRecording is {Input:true}&&!ready;
   if(!approved&&!ready)input.IsChecked=false; // It cannot be cleared by hand while it is off.
   bool none=sound.IsChecked!=true&&input.IsChecked!=true;
   input.IsEnabled=ready&&!approved;enable.Visibility=ready||approved?Visibility.Collapsed:Visibility.Visible;
   heard.Text=gone?T(InputGone):string.Join(" ",new[]{none?T("No audio selected. The recording will be silent."):"",ready||approved?"":T("To record speech, first enable the local audio input.")}.Where(t=>t!=""));
   heard.Foreground=gone||none?Warn:TextMuted;
  }
  foreach(var box in new[]{sound,input}){box.Checked+=(_,_)=>soundState();box.Unchecked+=(_,_)=>soundState();}
  panel.Children.Add(Heading("Stream"));var str=Note("");panel.Children.Add(str);
  var connect=Btn("Set up a stream…",()=>{w.Close();StreamingPanel();});
  var unarm=Btn("Revoke permission",()=>{RevokeStreamPermission();refresh();});
  panel.Children.Add(ProductionActions(connect,unarm));
  void showState(){
   var approved=cueRecording!=null;var source=cueRecording?.Target??recordingTarget;
   target.Text=T("Recording output")+"    "+source.Name;target.Foreground=source.Stage?Warn:TextMuted;
   rec.Text=cueRecording==null?T("Choose a recording folder to allow slides to start recording."):T("Recording allowed")+"\n"+cueRecording.Folder;showSpace();
   allow.Content=T(approved?"Change folder…":"Allow recording…");ProductionField(allow,approved?"Change folder…":"Allow recording…");
   revoke.Visibility=approved?Visibility.Visible:Visibility.Collapsed;
   settings.IsEnabled=recorder==null&&!recordingOpening&&!recordingEnding;
   sound.IsEnabled=audioAvailable&&!approved;sound.Visibility=audioAvailable||cueRecording?.Audio==true?Visibility.Visible:Visibility.Collapsed;
   soundState();
   feedback.Visibility=Visibility.Collapsed;
   str.Text=cueStream==null?T("For RTMP or RTMPS, choose Keep ready for slides."):
    cueStream.Target.Name+string.Concat(cueStream.To.Select(one=>(cueStream.Second==null?"  →  ":"\n→  "+one.Name+"    ")+StreamEndpoint.HostLabel(new Uri(one.Address))));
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
