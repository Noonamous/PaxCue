#if !MAC
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

// What happens at the same moment as a start or a stop of several destinations: a slide, a click, another workspace, an open menu, closing. And what each of them hears.
// The senders and the local input are made up. PaxCue's own sound is the test tone of its helper, which is not played.
public partial class MainWindow{
 async Task VerifyStreamStarts(){
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Stream start check failed. "+what);}
  check(verify&&streamRoutes.Count==0&&!streamOpening&&!streamEnding&&recorder==null&&!recordingOpening&&!recordingEnding&&!audioInput.Running,"an idle verification window is needed");
  var quality=(captureWidth,captureHeight,captureFps);var kept=(lastRecording,lastRecordStop,cueRecording,recordingTarget,recordingKey);var (gain,muted,wait)=(audioInput.Gain,audioInput.Muted,pairedConnect);
  var at=new RouteDesk(this);var (alpha,beta)=(at.Alpha,at.Beta);
  // A destination that connects is looked at every 50 ms. Time for several looks.
  static Task looks()=>Task.Delay(200);
  bool connecting(params StreamDestination[] all)=>all.All(one=>at.State(one.Name)==StreamState.Connecting&&!at.Of(one).Aborted);
  async Task slide(){
   int before=at.Opened.Count;cueStream=at.Permission();engine.Execute(new CueAction(ActionKind.StartStream));
   await at.Until(()=>at.Opened.Count==before+2&&streamRoutes.Count==2&&streamRoutes.All(r=>r.Sender!=null),"a slide starts both");
  }
  async Task ended(){await at.Until(()=>!streamEnding&&!streamOpening,"the end");at.Idle("between two checks");}
  Task rest(){EndStreaming();return ended();}
  async Task both(string what){await at.Answered(alpha,beta);at.Pictures(3);at.Whole(alpha,beta);check(!StreamInterrupted,what);await rest();}
  try{
   if(engine.State.AudienceBlack)engine.Blackout();engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic frame",[],"#205080")));

   // A slide has started both. What takes its permission away from the next start does not end these: the refusal or the loss of one, browsing, an edit, another operator or workspace.
   await slide();at.Of(alpha).Answer(false);await at.Until(()=>at.State("Alpha")==StreamState.Refused,"a refusal");await looks();
   check(cueStream==null&&pendingStream==0&&connecting(beta),"the refusal of one gave up the other one, which was still connecting");
   await at.Answered(beta);at.Pictures(3);at.Whole(beta);await rest();
   await slide();await at.Answered(alpha);at.Of(alpha).Exited=true;at.Pictures(1);await at.Until(()=>at.State("Alpha")==StreamState.Interrupted&&!at.Route("Alpha").Ending,"a loss");await looks();
   check(cueStream==null&&connecting(beta),"the loss of one gave up the other one, which was still connecting");
   await at.Answered(beta);at.Pictures(3);at.Whole(beta);await rest();
   foreach(var (what,act) in new (string,Action)[]{("F10",StopAutomation),("another list",SetlistView),("another operator",ForgetCueCapture),("another workspace",()=>LoadWorkspace(doc,playlist))}){
    await slide();act();await looks();check(connecting(alpha,beta),what+" gave up a stream that was connecting");await both(what);
   }
   await at.Start(at.Run,alpha,beta);LoadWorkspace(doc,playlist);await looks();check(connecting(alpha,beta),"another workspace gave up a stream that was started by hand");await both("started by hand");

   // The operator takes the permission back. That ends what a slide has asked for and what has not begun, and nothing else.
   await slide();await at.Answered(alpha);RevokeStreamPermission();await at.Until(()=>at.State("Beta")==StreamState.Stopped&&at.Of(beta).Aborted,"the end of the connection that a slide had asked for");
   check(cueStream==null,"the permission is revoked");at.Pictures(3);at.Whole(alpha);await rest();
   await at.Start(at.Run,alpha,beta);cueStream=at.Permission();RevokeStreamPermission();await looks();check(connecting(alpha,beta),"revoking the permission of slides ended a stream that was started by hand");await both("after a revoked permission");

   // A slide stops what is still connecting, also before there is an encoder. That is no fault, so the permission stays, and nothing is left as starting.
   await slide();engine.Execute(new CueAction(ActionKind.StopStream));await at.Until(()=>streamRoutes.All(r=>r.State==StreamState.Stopped)&&at.Of(alpha).Aborted&&at.Of(beta).Aborted,"a slide's stop while connecting");at.Idle("after a slide's stop");
   using(var gate=new ManualResetEventSlim()){
    var made=openSender;int before=at.Opened.Count;openSender=(encoder,address,settings)=>{gate.Wait(TimeSpan.FromSeconds(10));return made(encoder,address,settings);};
    try{
     cueStream=at.Permission();engine.Execute(new CueAction(ActionKind.StartStream));await at.Until(()=>streamRoutes.Count==2&&streamRoutes.All(r=>r.Connecting),"both ask for an encoder");
     check(streamRoutes.All(r=>r.Sender==null),"there is no encoder yet");engine.Execute(new CueAction(ActionKind.StopStream));gate.Set();
     await at.Until(()=>at.Opened.Count==before+2&&streamRoutes.All(r=>r.State==StreamState.Stopped)&&at.Of(alpha).Aborted&&at.Of(beta).Aborted,"a slide's stop before there is an encoder");
    }finally{gate.Set();openSender=made;}
   }
   check(cueStream!=null&&!StreamInterrupted,"a slide's stop took the permission away");at.Idle("after a stop before there was an encoder");

   // Stop and start on one slide, or a start while the last stream is still ending. That one ends first, and then the next one begins. A stop after that means the next one too.
   void orders(params ActionKind[] kinds)=>engine.Execute(kinds.Select(kind=>new CueAction(kind)).ToArray());
   async Task<TestSender> slowly(){await slide();await at.Answered(alpha,beta);at.Pictures(3);at.Whole(alpha,beta);var one=at.Of(alpha);one.Hold=new(TaskCreationOptions.RunContinuationsAsynchronously);return one;}
   async Task follows(TestSender ends,int before,string what){
    await at.Until(()=>streamEnding,what+": the end of the stream before");await looks();check(at.Opened.Count==before&&pendingStream>0,what+": the next stream began before the last one had ended");
    ends.Hold!.SetResult();await at.Until(()=>at.Opened.Count==before+2&&streamRoutes.All(r=>r.Sender!=null),what+": the next stream");
    check(!ends.Aborted&&!StreamInterrupted&&streamNote==null&&cueStream!=null,what);
   }
   var ending=await slowly();var sentBefore=streamRun;int opened=at.Opened.Count;orders(ActionKind.StopStream,ActionKind.StartStream);await follows(ending,opened,"stop and start on one slide");check(!ReferenceEquals(streamRun,sentBefore),"it is another stream");await both("stop and start on one slide");
   ending=await slowly();opened=at.Opened.Count;EndStreaming();orders(ActionKind.StartStream);await follows(ending,opened,"a start while the last stream ends");await both("a start while the last stream ends");
   ending=await slowly();opened=at.Opened.Count;orders(ActionKind.StopStream,ActionKind.StartStream);orders(ActionKind.StopStream);ending.Hold!.SetResult();await at.Until(()=>!StreamSending,"a slide's stop after that");await ended();await looks();
   check(at.Opened.Count==opened&&pendingStream==0&&streamNote==null,"stop, start and stop");
   ending=await slowly();opened=at.Opened.Count;orders(ActionKind.StopStream,ActionKind.StartStream);RevokeStreamPermission();ending.Hold!.SetResult();await at.Until(()=>!StreamSending,"the end without a permission");await ended();await looks();check(at.Opened.Count==opened,"a start whose permission is gone");
   // While one is sent, a start asks for nothing.
   await slide();await at.Answered(alpha,beta);opened=at.Opened.Count;long pending=pendingStream;cueStream=null;orders(ActionKind.StartStream);at.Pictures(2);at.Whole(alpha,beta);check(at.Opened.Count==opened&&streamNote==null&&pendingStream==pending,"a start while one is sent");await rest();

   // A slide's start that comes to nothing can still be seen later: on the button until the operator has opened its menu, and in the status window until the next start.
   void told(string why,string what){
    check(streamNote?.Text==why&&state.Text==why&&CaptureLabel()==T("Stream did not start")&&captureToolbarLabel!.EndsWith("    "+why,StringComparison.Ordinal),what+": "+state.Text+", "+captureToolbarLabel);
    HealthItem row()=>HealthRows().Single(r=>r.Name=="Stream");check(row().Value==T("Did not start")&&row().Detail.EndsWith(why,StringComparison.Ordinal)&&row().Ink==Warn,what+", the status window: "+row().Value+", "+row().Detail);
    var menu=new ContextMenu();FillCaptureMenu(menu);
    check(menu.Items[0] is MenuItem{Header:TextBlock words}&&words.Text.StartsWith(T("Stream did not start"),StringComparison.Ordinal)&&words.Text.EndsWith(why,StringComparison.Ordinal)&&CaptureLabel()==T("Capture")&&row().Value==T("Did not start"),what+", the menu");
   }
   string permission=T("This slide asks to start the stream. Allow it first in Media > Recording and streaming from slides.");
   opened=at.Opened.Count;orders(ActionKind.StartStream);told(permission,"a slide without permission");
   cueStream=at.Permission() with{EncoderDigest=new string('0',64)};orders(ActionKind.StartStream);await at.Until(()=>!streamOpening&&streamNote is {New:true},"the refusal of another encoder");told(T(StreamingEncoder.Changed),"a slide with another encoder");
   check(cueStream==null&&at.Opened.Count==opened,"an encoder that nobody has checked was used, or the permission stayed");
   await at.Start(at.Run,alpha);check(streamNote==null,"the next start takes the note away");await at.Answered(alpha);await rest();
   orders(ActionKind.StartStream);check(streamNote is {New:true},"a slide without permission");StartDestination(alpha,at.Route("Alpha"));check(streamNote==null&&CaptureLabel()==T("Starting"),"a start again takes the note away: "+CaptureLabel());
   await at.Until(()=>at.Route("Alpha").Sender!=null,"a start again");await at.Answered(alpha);await rest();

   // Another operator comes in while the encoder is being checked. Nothing starts, and no destination of the one before comes back with its key, also if that start fails anyway.
   foreach(var run in new[]{at.Run,at.Run with{EncoderDigest=new string('0',64)}}){
    await at.Start(at.Run,alpha);await at.Answered(alpha);await rest();check(at.Route("Alpha").To!=null,"an ended destination can be started again");
    int before=at.Opened.Count;StartStreaming(run,[alpha,beta]);check(streamSetup,"the encoder is checked first");ForgetCueCapture();await at.Until(()=>!streamOpening,"the end of that start");
    check(at.Opened.Count==before&&streamRoutes.All(r=>r.To==null),"a destination of another operator started or came back");at.Idle("after a change of the operator");
   }

   // Stopped before the second picture is due: the picture that opened the connection is all there was to send, and that is a whole stream.
   cueStream=at.Permission();await at.Start(at.Run,alpha,beta);await at.Answered(alpha,beta);EndStreaming();await ended();
   check(await streamFinalize&&streamRoutes.All(r=>r is {State:StreamState.Ended,Stop:{End:CaptureEnd.Complete,Due:1,Handed:0}})&&cueStream!=null&&!StreamInterrupted,"a stop within the first picture is called a loss");

   // The Capture menu stays open meanwhile. Its Stop means this stream, also when it has begun since, and never the next one.
   await at.Start(at.Run,alpha,beta);var menu=StreamCommand();check(menu.Label=="Stop streaming","what the menu offers while connecting");
   await at.Answered(alpha);at.Pictures(2);menu.Do!();await at.Until(()=>at.State("Alpha")==StreamState.Ended&&at.State("Beta")==StreamState.Stopped&&at.Of(beta).Aborted,"the stop from a menu that was opened while connecting");
   var idle=StreamCommand();check(idle.Label=="Start streaming…","what the menu offers without a stream");
   await at.Start(at.Run with{},alpha);await at.Answered(alpha);string said=state.Text;menu.Do!();idle.Do!();at.Pictures(3);at.Whole(alpha);check(state.Text==said,"a menu of the stream before reached this one");await rest();
   using(var begins=new CancellationTokenSource()){
    recordingKey=recordingStart=begins;var tape=RecordingCommand();check(tape.Label=="Stop recording","what the menu offers while a recording starts");
    StopRecorder begin(){lastRecording=null;lastRecordStop=null;recordingPath=null;recordSurface=new Surface(false){Bus=media,LiveFrame=CurrentInput};var made=new StopRecorder(8,-1);recorder=made;return made;}
    recordingStart=null;var first=begin();tape.Do!();await recordingFinalize;check(first.Finished&&recorder==null,"the stop from a menu that was opened while the recording started");
    recordingKey=new object();var next=begin();tape.Do!();check(recorder==next&&!next.Finished,"a menu of the recording before reached this one");StopRecording();await recordingFinalize;
   }

   // One that is finishing takes no new order: pictures from before the black can still be on their way to it. The other one does not speak for it.
   await at.Start(at.Run,alpha,beta);await at.Answered(alpha,beta);at.Pictures(3);
   var last=at.Of(beta);last.Blocked=true;last.Hold=new(TaskCreationOptions.RunContinuationsAsynchronously);at.Pictures(2);EndRoute(at.Route("Beta"));engine.Blackout();at.Pictures(2);
   check(ControlStep(at.Route("Alpha"))==ControlSteps[3]&&ControlStep(at.Route("Beta"))==ControlSteps[1]&&LiveControlStatus()==T(ControlSteps[1]),"black at one destination was reported for one that is finishing without it");
   last.Blocked=false;last.Hold.SetResult();await at.Until(()=>!streamEnding,"the end of Beta");engine.Blackout();at.Pictures(1);at.Whole(alpha);await rest();

   // Two with a problem are both named, once if it is the same. A stage picture that is still sent says so beside the fault of the other one.
   await at.Start(at.Run,alpha,beta);at.Of(alpha).Answer(false);at.Of(beta).Answer(false);await at.Until(()=>streamRoutes.All(r=>r.State==StreamState.Refused),"two refusals");
   check(StreamWarning()=="Alpha, Beta: "+T(StreamRoute.NoAnswer),"the warning about two: "+StreamWarning());
   await at.Start(at.Run with{Target=new CaptureChoice(null,true,"Synthetic stage")},alpha,beta);await at.Answered(alpha,beta);at.Pictures(2);at.Of(alpha).Exited=true;at.Pictures(1);await at.Until(()=>!at.Route("Alpha").Ending,"a loss beside a stage picture");
   check(HealthRows().Single(r=>r.Name=="Stream").Detail.EndsWith(T("Includes private stage output"),StringComparison.Ordinal),"a stage picture that is still sent is not marked");await rest();

   // The line at the bottom says that the other one goes on only as long as it does. What has been said there since stays.
   string goes=string.Format(T("{0} is still being sent."),"Beta");
   foreach(bool since in new[]{false,true}){
    await at.Start(at.Run,alpha,beta);await at.Answered(alpha,beta);at.Pictures(2);at.Of(alpha).Exited=true;at.Pictures(1);await at.Until(()=>!at.Route("Alpha").Ending,"a loss");at.Pictures(2);
    check(state.Text.EndsWith(goes,StringComparison.Ordinal),"what is said about the other one: "+state.Text);if(since)state.Text="Another message";
    await rest();check(since?state.Text=="Another message":state.Text==T("Check stream")+". "+StreamWarning()&&!state.Text.Contains(goes),"what is said once the other one has ended: "+state.Text);
   }
   // What an encoder says when it cannot be made can hold the whole address. None of it is shown.
   var usual=openSender;openSender=(_,address,_)=>throw new InvalidOperationException("Cannot send to "+address);
   try{StartStreaming(at.Run,[alpha]);await at.Until(()=>!streamOpening,"an encoder that cannot be made");check(at.Route("Alpha") is {State:StreamState.Refused,Problem:StreamFailed},"what is said about an encoder that cannot be made");}finally{openSender=usual;}
   // The show API tells how long a stream alone has been running, not how long the last recording was.
   var length=recordingBefore;recordingBefore=TimeSpan.FromHours(5);
   try{
    await at.Start(at.Run,alpha);await at.Answered(alpha);at.Pictures(1);string api=$"{ApiRead(["capture","status"],new Dictionary<string,string>())?.Body}";
    check(api.Contains("Streaming",StringComparison.Ordinal)&&api.Contains("00:00:0",StringComparison.Ordinal),"the show API about a stream alone: "+api);await rest();
   }finally{recordingBefore=length;}

   // A recording asked for at the same time waits for a destination only so long. Then it starts alone, on its own clock.
   var folder=Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"starts-"+Guid.NewGuid().ToString("N"))).FullName;(captureWidth,captureHeight,captureFps)=(640,360,12);pairedConnect=TimeSpan.FromMilliseconds(300);
   var together=new CaptureStart();StartStreaming(at.Run,[alpha],together:together);BeginRecording(Path.Combine(folder,"alone.mp4"),false,false,at.Run.Target,together:together);
   await at.Until(()=>recorder!=null,"the recording starts without the destination");check(connecting(alpha)&&together.Moment is {IsCompleted:true,Result:null},"the recording waited for a destination");
   await at.Answered(alpha);check(recordingWatch!.Started!=at.Route("Alpha").Watch!.Started,"each has its own start");
   await at.Until(()=>recorder is {Frames:>1},"pictures of the recording alone");var single=recorder!;EndRecording();check(await recordingFinalize&&LongRecordingChecks.Tracks(Path.Combine(folder,"alone.mp4")) is [{Kind:"vide"} film]&&film.Samples==single.Frames&&Directory.GetFiles(folder).Length==1,"the recording alone: "+state.Text);await rest();pairedConnect=wait;
   // A slide ends one of the two and starts both. What has not to wait for an end begins at once.
   ending=await slowly();cueRecording=new(folder,false,at.Run.Target);opened=at.Opened.Count;orders(ActionKind.StopStream,ActionKind.StartStream,ActionKind.StartRecording);
   await at.Until(()=>recorder is {Frames:>0},"a recording beside a stream that is ending");check(streamEnding&&at.Opened.Count==opened,"the recording waited for the end of the stream");
   await follows(ending,opened,"a stream after the last one, beside a recording");EndRecording();check(await recordingFinalize,"the recording beside it: "+state.Text);await rest();
   using(var closing=new ManualResetEventSlim()){
    var tapes=new StopRecorder(8,-1){Finishing=()=>closing.Wait(TimeSpan.FromSeconds(20))};lastRecording=null;lastRecordStop=null;recordingPath=null;recordingFiles=("",1,1);recordingParts=Task.FromResult(true);recordingKey=new object();
    recordSurface=new Surface(false){Bus=media,LiveFrame=CurrentInput};recorder=tapes;var watch=recordingWatch=new CaptureWatch(captureFps,()=>{});tapes.Offer=watch.Offer; // Without a guard its stop would be a loss, which takes the permission away.
    cueStream=at.Permission();opened=at.Opened.Count;orders(ActionKind.StopRecording,ActionKind.StartRecording,ActionKind.StartStream);
    await at.Until(()=>at.Opened.Count==opened+2,"a stream beside a recording that is ending");check(recordingEnding&&!tapes.Finished&&recorder==null,"the stream waited for the end of the recording");
    closing.Set();await at.Until(()=>recorder is Mp4Writer{Frames:>0},"the next recording");EndRecording();check(await recordingFinalize,"the next recording: "+state.Text);await rest();
   }

   // Closing gives up what is connecting and asks to wait for it. One that is lost at that moment is ended first.
   await at.Start(at.Run,alpha,beta);await at.Answered(alpha);
   bool stays(){var closing=new System.ComponentModel.CancelEventArgs();BeforeClosing(this,closing);return closing.Cancel;}
   check(stays(),"the desk closed over a connection");await at.Until(()=>at.State("Beta")==StreamState.Stopped&&at.Of(beta).Aborted,"the end of the connection");at.Pictures(2);at.Whole(alpha);
   check(!stays()&&at.Route("Alpha").Live,"nothing is left to wait for");at.Route("Alpha").Watch!.Fail(CaptureLoss.Source);check(stays()&&at.Route("Alpha").Sender==null,"a lost destination is ended before the desk closes");await ended();

   // Sound. Each block is one number, so it can be told what a destination got. The picture that opens a connection has none, whatever is heard meanwhile.
   audioInput.Gain=1;audioInput.Muted=false;await Task.Delay(120);var play=audioInput.StartMadeUp();audioInputArmed=true;int beat=0;
   void sound(int count){
    for(;count>0;count--){
     var block=new byte[at.Settings.PcmBytes];beat++;for(int i=0;i<block.Length;i+=2)BinaryPrimitives.WriteInt16LittleEndian(block.AsSpan(i),(short)beat);
     play(block);at.Pictures(1);
    }
   }
   static int number(byte[] block){int first=BitConverter.ToInt16(block,0);for(int i=2;i<block.Length;i+=2)if(BitConverter.ToInt16(block,i)!=first)return -1;return first;}
   // From the first block after its answer on, without a gap, and as if there were no other destination.
   void hears(StreamDestination to,int from){var got=at.Of(to).Sent.Select(p=>number(p.Audio)).ToArray();check(got.Length>1&&got[0]==0&&got.Skip(1).SequenceEqual(Enumerable.Range(from,got.Length-1)),to.Name+" heard "+string.Join(",",got)+" where "+from+" was its first");}
   var loud=at.Run with{Input=true,InputGeneration=audioInput.Generation};sound(2);
   await at.Start(loud,alpha,beta);sound(2);await at.Answered(alpha);int firstAlpha=beat+1;sound(4);hears(alpha,firstAlpha);
   await at.Answered(beta);int firstBeta=beat+1;sound(5);hears(alpha,firstAlpha);hears(beta,firstBeta);at.Whole(alpha,beta);
   audioInput.Muted=true;sound(3);
   check(new[]{alpha,beta}.All(one=>at.Of(one).Sent.TakeLast(3).All(p=>number(p.Audio)==0)&&ControlStep(at.Route(one.Name))==ControlSteps[3]),"mute at both destinations");
   audioInput.Muted=false;await Task.Delay(150);sound(2);check(number(at.Of(alpha).Sent[^1].Audio)==beat&&number(at.Of(beta).Sent[^1].Audio)==beat&&LiveControlStatus()==null,"the sound is back at both");at.Whole(alpha,beta);

   // The input is enabled again while they are sent. Neither gets the new one unasked. The operator is told why, and after a yes it is the new one.
   play=audioInput.StartMadeUp();sound(1);await at.Until(()=>streamRoutes.All(r=>r.State==StreamState.Interrupted&&!r.Ending),"the end of the old input");
   StartDestination(alpha,at.Route("Alpha"));await at.Until(()=>!streamOpening,"the refusal of an input that nobody has agreed to");
   check(at.Route("Alpha") is {State:StreamState.Refused,Problem:InputGone}&&StreamWarning() is var why&&why.Contains("Alpha: "+T(InputGone))&&why.Contains("Beta: "),"the reason: "+StreamWarning());
   int asked=at.Asked.Count;at.Yes=false;AskToStart(this,alpha,at.Route("Alpha"));check(at.Asked.Count==asked+1&&!streamOpening,"a no starts nothing");
   at.Yes=true;AskToStart(this,alpha,at.Route("Alpha"));await at.Until(()=>at.Route("Alpha").Sender!=null,"a start with the new input");await at.Answered(alpha);firstAlpha=beat+1;sound(3);hears(alpha,firstAlpha);
   check(ReferenceEquals(streamRun,loud),"it is still the same stream, which a stop that waits compares");await rest();StopAudioInput();

   // PaxCue's own sound. Each destination has a reader of its own.
   await streamAudio.StartAsync(synthetic:true);await at.Start(at.Run with{Audio=true},alpha,beta);check(number(at.Of(alpha).Sent[0].Audio)==0&&number(at.Of(beta).Sent[0].Audio)==0,"the picture that opens a connection has none of PaxCue's sound");
   await at.Answered(alpha,beta);check(at.Route("Alpha").App is {} one&&at.Route("Beta").App is {} two&&!ReferenceEquals(one,two),"a reader for each");at.Pictures(1);
   await at.Until(()=>streamRoutes.All(r=>r.App!.Buffered>=2*at.Settings.PcmBytes),"the test tone");at.Pictures(2);
   check(new[]{alpha,beta}.All(to=>at.Of(to).Sent.TakeLast(2).All(p=>p.Audio.AsSpan().IndexOfAnyExcept((byte)0)>=0)),"PaxCue's sound at both");at.Whole(alpha,beta);await rest();check(!streamAudio.Running,"the sound ends with the last destination");
   check(at.Said.All(t=>!t.Contains("synthetic-key")),"a key was shown");
  }finally{
   pairedConnect=wait;if(recorder!=null)StopRecording();await recordingFinalize;StopAudioInput();(audioInput.Gain,audioInput.Muted)=(gain,muted);
   (captureWidth,captureHeight,captureFps)=quality;(lastRecording,lastRecordStop,cueRecording,recordingTarget,recordingKey)=kept;
   await at.Close();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.Sequence.Count!=0)engine.Take(0);
  }
 }
}
#endif
