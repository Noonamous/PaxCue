#if !MAC
using Studio.Core;
namespace PresenterStudio;

// Shared by Classic and Pax. Only the desk reads WPF state. The watchdog
// and writer never dispatch control callbacks or wait for the operator.
public partial class MainWindow {
 CaptureWatch? recordingWatch;
 CaptureReceipt? lastRecording;

 static CaptureIntent CaptureControls(bool audienceBlack,bool stage,bool inputMuted,bool includeInput)=>
  (audienceBlack&&!stage?CaptureIntent.AudienceBlack:CaptureIntent.Program)|
  (includeInput&&inputMuted?CaptureIntent.InputMuted:CaptureIntent.Program);

 CaptureIntent ControlsFor(Surface surface,PcmFanout.Feed? input)=>
  CaptureControls(engine.State.AudienceBlack,surface.IsStage,audioInput.Muted,input!=null);

 void ObserveCaptureControls(){
  if(streamSurface!=null)foreach(var route in streamRoutes)route.Watch?.Observe(ControlsFor(streamSurface,route.Input));
  if(recordSurface!=null)recordingWatch?.Observe(ControlsFor(recordSurface,recordingInputFeed));
 }
 void ArmRecordingWatch(IProgramRecorder writer,long? started=null){
  recordingWatch=writer switch{
   Mp4Writer mp4=>mp4.ArmSafety(started),
   AviWriter avi=>avi.ArmSafety(started),
   _=>throw new InvalidOperationException("Unknown recording writer")
  };
  lastRecording=null;lastRecordStop=null;ObserveCaptureControls();
 }

 // Copy receipts, never the writer, its queues or endpoint, into desk history.
 void KeepStreamResult(StreamRoute route){
  if(route.Watch==null)return;
  route.KeepResult();
  if(route.Interrupted){cueStream=null;pendingStream=0;}
 }
 void KeepRecordingResult(){
  if(recordingWatch==null)return;
  lastRecording=recordingWatch.Receipt;recordingWatch=null;
  if(RecordingInterrupted){cueRecording=null;pendingRecording=0;}
 }
 // A failed final draw or write uses the existing emergency path. Insufficient
 // room before the draw leaves admitted packets alone and still reports a short stop.
 static void CheckFinalAdmission(CaptureWatch? watch,CaptureStop stop){
  if(stop.End==CaptureEnd.Late)watch?.Fail(CaptureLoss.Late);
  else if(stop.End is CaptureEnd.Failed or CaptureEnd.Closed)watch?.Fail(CaptureLoss.Source);
 }
 /// <summary>At least one destination was lost, or never answered. Others may still be sending.</summary>
 bool StreamInterrupted=>streamRoutes.Any(r=>r.Failed);
 static bool Interrupted(CaptureWatch? active,CaptureReceipt? last,CaptureStop? stop)=>StreamRoute.Lost(active,last,stop);
 bool RecordingInterrupted=>Interrupted(recordingWatch,lastRecording,lastRecordStop);
 bool CaptureAlert=>StreamInterrupted||RecordingInterrupted;
 string CaptureAlertLabel=>T(StreamInterrupted&&RecordingInterrupted?"Check capture":StreamInterrupted?"Check stream":"Check recording");

 static string FaultLabel(CaptureReceipt? result)=>T(result?.Loss switch{
  CaptureLoss.Late=>"Capture fell behind",
  CaptureLoss.Unconfirmed=>"Protection unconfirmed",
  CaptureLoss.QueueFull=>"Capture queue full",
  CaptureLoss.Source=>"Capture interrupted",
  CaptureLoss.Writer=>"Writer failed",
  _=>"Capture interrupted"
 });
 // From the least to the most that is known about black or mute at one destination.
 static readonly string[] ControlSteps=["Stream interrupted.","Waiting for protected frame.","Protection queued locally.","Control written locally. Check the receiver."];
 /// <summary>How far black or mute has got. Null when neither is on.</summary>
 string? ControlStep(StreamRoute route){
  if(route.Watch==null)return null;
  var r=route.Watch.Receipt;
  if(r.Loss!=CaptureLoss.None)return ControlSteps[0];
  // One that is finishing takes no new order. Pictures from before the black may still be on their way there.
  if(route.Ending&&(CaptureControls(engine.State.AudienceBlack,streamRun?.Target.Stage==true,audioInput.Muted,streamRun?.Input==true)&~r.Intent)!=0)return ControlSteps[1];
  if(r.Intent==CaptureIntent.Program)return null;
  if(r.Wrote(r.Command))return ControlSteps[3];
  return ControlSteps[r.AcceptedSequence==r.Command.Sequence?2:1];
 }
 /// <summary>For the destination where it has got least far, so that one of them never speaks for all.</summary>
 string? LiveControlStatus()=>streamRoutes.Select(ControlStep).OfType<string>().MinBy(step=>Array.IndexOf(ControlSteps,step)) is {} least?T(least):null;
 static string RouteWarning(StreamRoute route){
  if(!route.Interrupted&&route.Problem!=null)return T(route.Problem);
  var report=route.Watch?.Receipt??route.Last;
  if(report is {CutRequested:true,Closed:false})return T("Encoder stop unconfirmed. Check the destination now.");
  if(report is {NeutralPairs:CaptureWatch.TailPairs})return T("Black and silence written locally. Check picture and sound at the receiver.");
  if(report is {NeutralPairs:>0})return T("Safety output incomplete. Check picture and sound at the receiver.");
  return T("Receiver picture and sound unconfirmed. Check the destination now.");
 }
 /// <summary>About every destination with a problem. With two it says which, and whether the other one goes on. Empty when there is none.</summary>
 string StreamWarning(){
  bool several=streamRoutes.Count>1;
  string text=string.Join(" ",streamRoutes.Where(r=>r.Failed).GroupBy(RouteWarning).Select(same=>(several?string.Join(", ",same.Select(r=>r.Name))+": ":"")+same.Key));
  return text.Length==0||streamRoutes.FirstOrDefault(r=>r.Sending) is not {} other?text:text+" "+string.Format(T("{0} is still being sent."),other.Name);
 }
 /// <summary>What the line at the bottom says about a problem, as long as nothing else has been said there. It can name the other destination as still being sent, so it is said anew when one ends.</summary>
 string? streamNotice;
 string StreamNotice()=>streamRoutes.Count<2?streamStatus.Text:T("Check stream")+". "+StreamWarning();
 void ShowStreamWarning(){
  cueStream=null;pendingStream=0;ShowStreamStatus();
  state.Text=streamNotice=StreamNotice();
 }
 /// <summary>One destination in the operator's words.</summary>
 string StreamSentence(StreamRoute route){
  string mark=route.Srt?T(ExperimentalSrt.Label)+"    ":"";
  return route.State switch{
   StreamState.Connecting=>mark+T("Connecting / waiting for encoder progress"),
   StreamState.Sending=>mark+T(ControlStep(route)??route.Sender!.Status)+"    "+route.Sender!.EncodedFrames.ToString("N0")+" "+T("frames")+StreamSound(route),
   StreamState.Finishing=>mark+T("Finishing live stream…"),
   StreamState.Interrupted=>mark+T("Stream interrupted.")+" "+RouteWarning(route),
   StreamState.Refused=>mark+RouteWarning(route),
   StreamState.Ended=>route.Srt?T("SRT stopped locally. Check the receiver."):T("Stream ended")+"    "+route.Sent.ToString("N0")+" "+T("encoded frames"),
   _=>T("Streaming off")
  };
 }
 string StreamSound(StreamRoute route)=>(streamWithAudio?"    "+T("app audio"):route.Input==null?"    "+T("silent"):"")+(route.Input!=null?"    "+(InputMuteOwner(audioInput)??T("Local input")):"");
 /// <param name="picture">Only one more picture was sent. No destination has begun or ended.</param>
 void ShowStreamStatus(bool picture=false){
  streamStatus.Foreground=StreamInterrupted?Bad:TextMuted;
  streamStatus.Text=streamRoutes.Count==1?StreamSentence(streamRoutes[0]):streamRoutes.Count==0?T("Streaming off"):string.Join("\n",streamRoutes.Select(r=>r.Name+"    "+StreamSentence(r)));
  if(picture||streamNotice==null)return;
  if(state.Text!=streamNotice)streamNotice=null;else state.Text=(streamNotice=StreamInterrupted?StreamNotice():null)??"";
 }
}
#endif
