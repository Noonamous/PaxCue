using System.Diagnostics;
using System.IO;
using Studio.Core;
namespace PresenterStudio;

/// <summary>
/// The normal stop of a recording or stream, tried without an encoder, file, device or address. The same file is used by the Windows and the Mac desk.
/// It also holds the rule of the sustained check: exactly the planned number of pictures, or the run fails.
/// </summary>
internal static class CaptureStopTests{
 /// <summary>What is wrong with one route of a sustained run. A stop at the wrong moment is a fault of its own: such a run shows nothing, and is not to be explained away.</summary>
 internal static List<string> Faults(string route,CaptureStop? stop,int expected,int decoded){
  var faults=new List<string>();
  if(decoded!=expected)faults.Add($"{route}: {decoded} decoded pictures, not exactly {expected}");
  if(stop is not {} s){faults.Add($"{route}: no record of its normal stop");return faults;}
  if(s.Due!=expected)faults.Add(FormattableString.Invariant($"{route}: stopped at {s.Clock:F6} s on its own clock, when {s.Due} pictures were due, not {expected}"));
  if(s.End!=CaptureEnd.Complete||s.After!=s.Due)faults.Add($"{route}: the normal stop ended {s.End} with {s.After} of {s.Due} pictures due"+(s.Problem==null?"":" ("+s.Problem+")"));
  if(s.Handed is <0 or >CaptureStop.Most)faults.Add($"{route}: {s.Handed} pictures handed over at the stop");
  if(decoded!=s.After)faults.Add($"{route}: {s.After} pictures handed over, {decoded} decoded");
  return faults;
 }
 internal static string Line(string route,CaptureStop? stop,int? decoded=null)=>stop is not {} s?$"{route}: no record of its normal stop":
  FormattableString.Invariant($"{route}: own clock {s.Clock:F6} s, start {s.Started}, stop {s.At}, {s.Due} due, {s.Before} before, {s.Handed} at the stop, {s.After} in all, {s.End}")+
  (s.Handed>1?$", one render held for {s.Handed} video slots":"")+(s.Problem==null?"":" ("+s.Problem+")")+(decoded is int n?$", {n} decoded":"");
 internal static List<string> Delivery(string route,CaptureStop? stop,CaptureReceipt? receipt,long at,int expected,int submitted,int? encoded=null){
  var faults=new List<string>();
  if(stop is not {} s||s.At!=at||s.Frequency!=Stopwatch.Frequency||s.After!=submitted||submitted!=expected)
   faults.Add($"{route}: request boundary or submission count mismatch ({submitted} submitted)");
  if(receipt is not {Closed:true,Loss:CaptureLoss.None} r||r.Accepted!=expected||r.Written!=expected)
   faults.Add($"{route}: local writer unconfirmed ({receipt?.Accepted} admitted, {receipt?.Written} written)");
  if(encoded is int n&&n!=expected)faults.Add($"{route}: encoder reported {n} frames, expected {expected}");
  return faults;
 }

 // A desk in numbers: a clock that only moves when told, and a queue that counts.
 sealed class Desk(int fps,long frequency){
  internal readonly long Started=31_536_000L*frequency; // A computer that has been on for a year.
  internal long Now;internal int Frames,Calls,Room=8;internal bool Open=true;internal Action<int>? Draw;
  /// <summary>The first moment at which so many pictures are due.</summary>
  internal long First(long pictures)=>Started+(long)(((Int128)pictures*frequency+fps-1)/fps);
  internal int Due=>CaptureStop.DueAt(Started,Now,frequency,fps);
  internal void Tick(){int count=Due-Frames;if(count is >0 and <=CaptureStop.Most)Frames+=count;}
  internal CaptureStop Stop(long at)=>CaptureStop.Run(Started,at,frequency,fps,()=>Open,()=>Frames,()=>Room,count=>{Calls++;if(Draw!=null)Draw(count);else Frames+=count;});
 }
 internal static void Run(Action<bool,string> check){
  foreach(int fps in new[]{12,15,24,30,60})foreach(long frequency in new[]{1_000_000L,10_000_000L,24_000_000L,1_000_000_000L}){
   Desk desk()=>new(fps,frequency);
   string on=$" at {fps} pictures a second and {frequency} steps";
   var d=desk();
   foreach(int n in new[]{1,2,4,22*fps,3600*fps})
    check(CaptureStop.DueAt(d.Started,d.First(n),frequency,fps)==n&&CaptureStop.DueAt(d.Started,d.First(n)-1,frequency,fps)==n-1,"a picture is due from its exact moment"+on);
   check(CaptureStop.DueAt(d.Started,d.Started,frequency,fps)==0&&CaptureStop.DueAt(d.Started,d.Started-1,frequency,fps)==0&&CaptureStop.DueAt(d.Started,long.MinValue,frequency,fps)==0,"nothing is due before the start"+on);
   check(CaptureStop.DueAt(0,long.MaxValue,frequency,fps)>0,"a very long time stays a count"+on);
   // The picture that opens a stream's connection is handed over before the clock begins. It was due, and what follows counts as always.
   foreach(var (at,due) in new[]{(d.Started-1,1),(d.Started,1),(d.First(1)-1,1),(d.First(1),1),(d.First(3),3)}){
    int frames=1;var end=CaptureStop.Run(d.Started,at,frequency,fps,()=>true,()=>frames,()=>8,count=>frames+=count,opened:1);
    check(end.End==CaptureEnd.Complete&&end.Due==due&&end.Handed==due-1&&frames==due,"a stop soon after the opening picture"+on);
   }
   // Up to four are handed over, all at once. Five are not, and none of them is.
   for(int owed=0;owed<=6;owed++){
    d=desk();d.Frames=100;var s=d.Stop(d.First(100+owed));
    bool may=owed<=CaptureStop.Most;
    check(s.End==(may?CaptureEnd.Complete:CaptureEnd.Late)&&s.Handed==(may?owed:0)&&d.Frames==100+s.Handed&&d.Calls==(owed is >0 and <=CaptureStop.Most?1:0)&&s.Due==100+owed,$"{owed} due at the stop"+on);
   }
   // One clock step decides.
   d=desk();d.Frames=329;var early=d.Stop(d.First(330)-1);
   check(early is {Due:329,Handed:0,End:CaptureEnd.Complete},"a picture not yet due is never handed over"+on);
   var exact=d.Stop(d.First(330));check(exact is {Due:330,Handed:1,End:CaptureEnd.Complete},"a picture due at the stop is not lost"+on);
   // A tick at the same moment, or a stop asked twice, gives no picture twice.
   var again=d.Stop(d.First(330));check(again is {Handed:0,End:CaptureEnd.Complete}&&d.Frames==330,"a second stop"+on);
   d=desk();d.Frames=329;d.Now=d.First(330);d.Tick();check(d.Stop(d.Now) is {Handed:0,After:330,End:CaptureEnd.Complete},"a tick just before the stop"+on);
   check(d.Stop(d.First(330)-1) is {End:CaptureEnd.Failed,Handed:0},"a late tick past the requested boundary cannot be called complete"+on);
   // The arithmetic keeps the original boundary. The active Windows guard separately rejects a slow draw.
   d=desk();d.Frames=328;d.Now=d.First(330);d.Draw=count=>{d.Now=d.First(341);d.Frames+=count;};
   check(d.Stop(d.Now) is {Due:330,After:330,End:CaptureEnd.Complete}&&d.Due==341,"a slow last draw"+on);
  }
  check(CaptureStop.Moment(null,50)==50&&CaptureStop.Moment(40,50)==40&&CaptureStop.Moment(50,50)==50&&CaptureStop.Moment(60,50)==50,"the stop time is never in the future");

  // In the way: nothing is handed over, nothing is tried again, and the stop goes on.
  {
   Desk owing(){var d=new Desk(15,10_000_000);d.Frames=327;return d;}
   var d=owing();d.Open=false;d.Draw=_=>throw new InvalidOperationException();
   check(d.Stop(d.First(330)) is {End:CaptureEnd.Closed,Handed:0,Problem:null}&&d.Calls==0,"a closed route gets nothing more");
   foreach(int room in new[]{0,1,2}){d=owing();d.Room=room;check(d.Stop(d.First(330)) is {End:CaptureEnd.NoRoom,Handed:0}&&d.Calls==0,"a full queue is neither waited for nor half filled");}
   d=owing();d.Room=3;check(d.Stop(d.First(330)) is {End:CaptureEnd.Complete,Handed:3},"just enough room");
   d=owing();d.Draw=_=>{d.Frames++;throw new IOException("rtmp://example.invalid/live/private-key");};
   var s=d.Stop(d.First(330));
   check(s is {End:CaptureEnd.Failed,Handed:1,Problem:nameof(IOException)}&&d.Calls==1&&!s.ToString().Contains("private-key")&&!Line("stream",s).Contains("private-key"),"a failure part way is counted, not repeated, and tells no address");
   d=owing();d.Draw=_=>d.Frames++;check(d.Stop(d.First(330)) is {End:CaptureEnd.Failed,Handed:1},"too few accepted without an error");
   check(CaptureStop.Run(0,220_000_000,10_000_000,15,()=>throw new InvalidOperationException(),()=>327,()=>8,_=>{}) is {End:CaptureEnd.Failed,Handed:0}&&
         CaptureStop.Run(0,220_000_000,10_000_000,15,()=>true,()=>327,()=>throw new ObjectDisposedException("queue"),_=>{}) is {End:CaptureEnd.Failed,Handed:0}&&
         CaptureStop.Run(0,220_000_000,10_000_000,15,()=>true,()=>throw new ObjectDisposedException("queue"),()=>8,_=>{}) is {End:CaptureEnd.Failed,Handed:0},"no error leaves the normal stop");
  }

  // Two routes that began at different moments, one stop time: each counts on its own clock.
  {
   const long q=10_000_000;long stop=100*q;
   CaptureStop route(long started,int before){int n=before;return CaptureStop.Run(started,stop,q,15,()=>true,()=>n,()=>8,count=>n+=count);}
   var saved=route(stop-220_111_910,329);var sent=route(stop-220_226_360,329);
   check(saved.At==sent.At&&saved is {Due:330,After:330,Handed:1}&&sent is {Due:330,After:330,Handed:1}&&saved.Clock==22.011191&&sent.Clock==22.022636,"both routes of the known short run end at 330");
   check(route(stop-220_666_670,330) is {Due:331,After:331}&&route(stop-219_999_999,329) is {Due:329,Handed:0},"another clock may owe another count, and that is never trimmed to 330");
  }

  // Ticks and stops in many orders, the same on every run. The count is always what was due at the stop. Stopping only the timer would have lost some.
  var random=new Random(329);int lost=0;
  for(int run=0;run<2000;run++){
   int fps=new[]{12,15,24,30}[run%4];var d=new Desk(fps,10_000_000);d.Now=d.Started;long slot=10_000_000/fps,stop=d.Started+random.NextInt64(1,60*slot);
   while(true){long next=d.Now+slot+random.NextInt64(0,2*slot);if(next>=stop)break;d.Now=next;d.Tick();check(d.Frames==d.Due,"an earlier tick caught up");}
   int before=d.Frames;d.Now=stop;var s=d.Stop(stop);
   check(s.End==CaptureEnd.Complete&&d.Frames==CaptureStop.DueAt(d.Started,stop,10_000_000,fps)&&s.Handed is >=0 and <=CaptureStop.Most,$"stop {run} hands over exactly what is due");
   if(before<s.Due)lost++;
  }
  check(lost>500,"these orders include the lost last picture");

  // Input muted before the stop: sound already waiting is not in the last pictures. The other sound stays.
  using(var hub=new PcmFanout()){
   var gate=new CaptureInputGate();using var feed=hub.Subscribe();const int block=48000/15*4;
   var loud=new byte[block*4];for(int i=0;i<4;i++)Array.Fill(loud,(byte)(17+i),i*block,block);
   var app=new byte[block];Array.Fill(app,(byte)5);
   var given=new List<byte[]>();
   CaptureStop stop(){int n=given.Count;return CaptureStop.Run(0,(n+2)*1_000_000L,1_000_000,1,()=>true,()=>given.Count,()=>8,count=>{for(int i=0;i<count;i++)given.Add(PcmMix.Combine(app,feed.Pull(block),1,gate.Muted));});}
   hub.Publish(loud);check(stop().Handed==2&&given[0][0]==22&&given[1][0]==23,"the last slots consume consecutive sound blocks");
   gate.SetManual(true,hub);check(stop().Handed==2&&given.Skip(2).All(b=>b.AsSpan().SequenceEqual(app)),"a mute covers the last pictures");
   gate.SetSlide(false,hub);check(stop().Handed==2&&given.Skip(4).All(b=>b.AsSpan().SequenceEqual(app)),"a slide cannot lift it at the stop");
  }

  // The rule of the sustained check: 330, on a clock from 22 s up to the 331st picture.
  {
   CaptureStop at(long us,int before,int after,CaptureEnd end=CaptureEnd.Complete)=>new(0,us,1_000_000,CaptureStop.DueAt(0,us,1_000_000,15),before,after,end);
   int faults(CaptureStop? s,int decoded)=>Faults("recording",s,330,decoded).Count;
   foreach(long us in new[]{22_000_000L,22_005_000,22_066_666})check(faults(at(us,329,330),330)==0,"a good run");
   check(faults(at(21_999_999,329,329),329)==2&&faults(at(22_066_667,330,331),331)==2,"a stop too early or too late");
   check(faults(at(22_011_191,329,329),329)>0&&faults(at(22_022_636,329,330),329)>0&&faults(at(22_005_000,329,330),331)>0,"one picture short or over is a fault");
   check(faults(null,330)==1&&faults(at(22_005_000,329,329,CaptureEnd.NoRoom),329)>0&&faults(at(22_005_000,325,330),330)==1,"no record, no room, or too many at once");
  }
 }
}

public partial class MainWindow{
 // Keeps its pictures in memory. The desk draws, counts and stops as it always does.
 sealed class StopRecorder(int room,int refuse):IProgramRecorder{
  internal readonly List<byte[]> Pictures=[];internal Func<Func<bool>,bool> Offer=add=>add();internal Action Finishing=()=>{};internal volatile bool Finished;
  public int Frames=>Pictures.Count;public int Room=>Math.Min(room-Pictures.Count,Left);internal int Longest=int.MaxValue;public int Left=>Longest-Pictures.Count;internal bool Next;public bool Splits=>Next;
  public void AddFrame(byte[] bgr)=>SubmitCapturedFrame((byte[])bgr.Clone());
  public void SubmitCapturedFrame(byte[] bgr){
   if(Finished||Pictures.Count==refuse)throw new IOException("Fixture refuses");
   if(!Offer(()=>{Pictures.Add(bgr);return true;}))throw new IOException("Fixture guard refuses");
  }
  public void Finish(){if(Finished)return;Finishing();Finished=true;}
  public void Dispose()=>Finish();
 }
 /// <summary>The desk's own normal and emergency stop, with one picture a second so that no computer is too slow for it.</summary>
 async Task VerifyNormalStop(){
  static void check(bool ok,string message){if(!ok)throw new InvalidOperationException("Normal stop check failed. "+message);}
  if(!verify||recorder!=null||recordingOpening||recordingEnding||liveStream!=null)throw new InvalidOperationException("The normal stop check needs an idle verification window.");
  CaptureStopTests.Run(check);
  VerifyStopWatch(check);
  var result=lastRecording;
  var quality=(captureWidth,captureHeight,captureFps);long begun=0;
  void paint(string hex)=>engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic stop frame",[],hex)));
  StopRecorder open(int room=8,int refuse=-1,int age=3){
   var made=new StopRecorder(room,refuse);
   recordingProfile=null;recordingStage=null;recordingMask=null;recordingPath=null;recordingWithAudio=recordingWithAppAudio=false;lastRecordStop=null;ForgetCaptureNotes();
   recordSurface=new Surface(false){Bus=media,LiveFrame=CurrentInput};recordSurface.Draw(OutputProjection.Apply(engine.State,null,null,null));recorder=made;
   begun=Stopwatch.GetTimestamp()-Stopwatch.Frequency*(4*age+1)/4;
   var guard=new CaptureWatch(captureFps,()=>{},time:new Begun(begun));recordingWatch=guard;made.Offer=guard.Offer;ObserveCaptureControls();
   return made;
  }
  long at(double seconds)=>begun+(long)(seconds*Stopwatch.Frequency);
  static bool shows(byte[] bgr,int r,int g,int b){int c=(18*64+32)*3;return Math.Abs(bgr[c]-b)<=45&&Math.Abs(bgr[c+1]-g)<=45&&Math.Abs(bgr[c+2]-r)<=45;}
  async Task<StopRecorder> closed(StopRecorder made,int pictures,string step){
   check(recorder==null&&recordSurface==null,step+": the desk let go at once");
   await recordingFinalize;
   check(made.Finished&&!recordingEnding&&made.Pictures.Count==pictures,$"{step}: {made.Pictures.Count} pictures, not {pictures}");
   RecordFrame();EndRecording(at(3.2));StopRecording();
   check(made.Pictures.Count==pictures,step+": nothing comes after the stop");
   return made;
  }
  try{
   (captureWidth,captureHeight,captureFps)=(64,36,1);
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name));if(engine.State.AudienceBlack)engine.Blackout();paint("#FF0000");
   // The last pictures show the desk at the stop, not the picture before it.
   var kept=open();RecordPictures(1);paint("#0000FF");EndRecording(at(3.2));
   check(lastRecordStop is {Due:3,Before:1,Handed:2,End:CaptureEnd.Complete},"two pictures were due");
   await closed(kept,3,"normal stop");check(await recordingFinalize,"a normal stop is saved");
   check(shows(kept.Pictures[0],255,0,0)&&shows(kept.Pictures[1],0,0,255)&&ReferenceEquals(kept.Pictures[1],kept.Pictures[2])&&!ReferenceEquals(kept.Pictures[0],kept.Pictures[1]),"one new picture for what was due, none sent again");
   foreach(int slots in new[]{2,3,4}){
    kept=open(age:slots);EndRecording(at(slots+.2));await closed(kept,slots,"held video slots");
    check(lastRecordStop is {End:CaptureEnd.Complete} s&&s.Handed==slots&&
      kept.Pictures.All(p=>ReferenceEquals(p,kept.Pictures[0]))&&CaptureStopTests.Line("record",s).Contains("one render"),
      "one fresh render held over "+slots+" slots");
   }
   kept=open();RecordFrame();check(kept.Frames==3,"a tick catches up");EndRecording(at(3.2));
   check(lastRecordStop is {Handed:0,End:CaptureEnd.Complete},"nothing left to hand over");await closed(kept,3,"stop after a tick");
   kept=open();EndRecording(at(.5));check(lastRecordStop is {Due:0,Handed:0,End:CaptureEnd.Complete},"nothing due yet");await closed(kept,0,"stop before the first picture");
   // The longest time. The recording ends by itself after a tick, with every picture that was due, while a stop's last pictures would still fit. So a stop by hand never comes too late for them.
   kept=open();kept.Longest=3+CaptureStop.Most;RecordFrame();check(RecordingLimit==LongestReached&&lastRecordStop==null,"the longest time");await closed(kept,3,"the longest time");check(await recordingFinalize&&state.Text.StartsWith(T("Recording saved"),StringComparison.Ordinal)&&state.Text.EndsWith(T(LongestReached),StringComparison.Ordinal),"the longest recording is saved: "+state.Text);
   // The same without a stream beside it: on the Capture button until its menu was opened, in the status window until the next start.
   check(CaptureLabel()==T("Recording ended")&&HealthRows().Single(r=>r.Name=="Recording") is {} row&&row.Value==T("Ended by itself")&&row.Detail.Contains(T(LongestReached)),"what is left to see of it: "+CaptureLabel());
   FillCaptureMenu(new System.Windows.Controls.ContextMenu());check(CaptureLabel()==T("Capture")&&HealthRows().Single(r=>r.Name=="Recording").Value==T("Ended by itself"),"after the menu was opened: "+CaptureLabel());
   kept=open(age:4);kept.Longest=1+CaptureStop.Most;KeepRecordingLimits();check(recorder==kept&&RecordingLimit==null,"one picture before the longest time");
   EndRecording(at(4.2));check(lastRecordStop is {Handed:CaptureStop.Most,End:CaptureEnd.Complete},"a stop just before the longest time");await closed(kept,4,"a stop just before the longest time");check(!state.Text.Contains(T(LongestReached))&&CaptureLabel()==T("Capture"),"a stop by hand is no limit: "+state.Text);
   // Black asked for just before the stop.
   kept=open();RecordPictures(1);engine.Blackout();EndRecording(at(3.2));check(engine.State.AudienceBlack&&lastRecordStop is {Handed:2,End:CaptureEnd.Complete},"stop under black");
   await closed(kept,3,"stop under black");check(kept.Pictures.Skip(1).All(p=>p.AsSpan().IndexOfAnyExcept((byte)0)<0),"the last pictures are entirely black");
   engine.Blackout();
   // Emergency, failure and closing: at once, and not one picture more.
   foreach(var reason in new[]{null,"Fixture failure"}){kept=open();RecordPictures(1);StopRecording(reason);check(lastRecordStop==null,"an emergency stop takes no last pictures");await closed(kept,1,"emergency stop");}
   kept=open();recordingClosing=true;EndRecording(at(3.2));check(lastRecordStop is {End:CaptureEnd.Closed,Handed:0},"closing");await closed(kept,0,"closing");recordingClosing=false;
   // Trouble at the last moment still ends the recording.
   kept=open(refuse:1);EndRecording(at(3.2));check(lastRecordStop is {End:CaptureEnd.Failed,Handed:1,Problem:nameof(IOException)},"refused part way");await closed(kept,1,"refused part way");
   check(!await recordingFinalize&&RecordingInterrupted&&lastRecording?.Loss==CaptureLoss.Source,"a partial handover cannot report success");
   kept=open(room:2);EndRecording(at(3.2));check(lastRecordStop is {End:CaptureEnd.NoRoom,Handed:0},"no room");await closed(kept,0,"no room");
   check(!await recordingFinalize&&RecordingInterrupted&&lastRecording?.Loss==CaptureLoss.None,"a short stop alerts without inventing a queue refusal");
   kept=open();begun-=3*Stopwatch.Frequency;
   var late=new CaptureWatch(captureFps,()=>{},time:new Begun(begun));recordingWatch=late;kept.Offer=late.Offer;
   EndRecording(at(6.2));check(lastRecordStop is {Due:6,End:CaptureEnd.Closed,Handed:0}&&late.Receipt.Loss==CaptureLoss.Late,"more than four due stays a loss");
   await closed(kept,0,"more than four due");check(!await recordingFinalize,"a recording that fell behind is not called saved");
   lastStreamStop=null;string idle=streamStatus.Text;EndStreaming();check(lastStreamStop==null&&liveStream==null&&!streamEnding&&streamStatus.Text==idle,"no stream to stop");
   check(streamRoutes.Count==0,"a stop without a stream made one");
  }finally{
   if(recorder!=null)StopRecording();await recordingFinalize;recordingClosing=false;lastRecordStop=null;ForgetCaptureNotes();
   lastRecording=result;
   (captureWidth,captureHeight,captureFps)=quality;if(engine.State.AudienceBlack)engine.Blackout();
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.Sequence.Count!=0)engine.Take(0);
  }
 }
 // The real clock, for a guard that began earlier. The guard reads its start once, when it is made.
 sealed class Begun(long start):TimeProvider{
  bool read;
  public override long GetTimestamp(){if(read)return Stopwatch.GetTimestamp();read=true;return start;}
 }
 /// <summary>The Windows guard during the last hand-over. It keeps every limit it has, and a stop gets no extra time: a last draw that takes too long is a loss, as a tick would be.</summary>
 static void VerifyStopWatch(Action<bool,string> check){
  const CaptureIntent normal=CaptureIntent.Program,both=CaptureIntent.AudienceBlack|CaptureIntent.InputMuted;
  var format=new StreamSettings(640,360,15,800);
  // 5 due and 1 accepted is the most a stop may owe. The sixth is due at 400,000 us, and then the guard trips.
  (CaptureWatch Watch,SafetyClock Clock) owing(){
   var clock=new SafetyClock();var watch=new CaptureWatch(15,()=>{},()=>false,()=>{},format,clock);
   watch.Observe(normal,true);check(watch.Offer(()=>true),"first picture");clock.Advance(393_334);check(watch.Due==5&&watch.Open,"four owed");
   return (watch,clock);
  }
  static CaptureStop stop(CaptureWatch watch,SafetyClock clock,CaptureIntent intent,Action<int>? before=null)=>
   CaptureStop.Run(watch.Started,clock.GetTimestamp(),clock.TimestampFrequency,15,()=>watch is {Lost:false,Open:true},()=>watch.Receipt.Accepted,()=>8,count=>{
    watch.Observe(intent,true);
    for(int i=0;i<count;i++){before?.Invoke(i);if(!watch.Offer(()=>true))throw new IOException("Guard refused");}
   });
  var (watch,time)=owing();check(stop(watch,time,normal) is {Due:5,Before:1,Handed:4,End:CaptureEnd.Complete},"four at the stop");
  watch.Finish();check(!watch.Lost&&watch.Receipt is {Accepted:5,Loss:CaptureLoss.None},"a normal end");
  check(stop(watch,time,normal) is {End:CaptureEnd.Closed,Handed:0},"nothing after the end");
  (watch,time)=owing();check(stop(watch,time,normal,_=>time.Advance(6_667)) is {End:CaptureEnd.Failed,Handed:0}&&watch.Receipt.Loss==CaptureLoss.Late,"a last draw past the limit is a loss");
  (watch,time)=owing();time.Advance(6_667);check(stop(watch,time,normal) is {Due:6,End:CaptureEnd.Closed,Handed:0}&&watch.Receipt.Loss==CaptureLoss.Late,"five owed is a loss");
  // An incomplete stop must never become a successful flush. No room is a preflight result.
  (watch,time)=owing();
  var shortStop=CaptureStop.Run(watch.Started,time.GetTimestamp(),time.TimestampFrequency,15,()=>watch.Open,()=>watch.Receipt.Accepted,()=>3,_=>throw new InvalidOperationException());
  CheckFinalAdmission(watch,shortStop);
  check(shortStop.End==CaptureEnd.NoRoom&&Interrupted(watch,null,shortStop)&&!watch.Lost&&watch.Receipt.Accepted==1,"no room must report a short stop without submitting");
  watch.Finish();watch.Closed();check(Interrupted(null,watch.Receipt,shortStop)&&watch.Receipt.Loss==CaptureLoss.None,"short stop survives an otherwise clean flush");
  (watch,time)=owing();CheckFinalAdmission(watch,shortStop with{End=CaptureEnd.Failed});
  check(watch.Receipt.Loss==CaptureLoss.Source&&Interrupted(watch,null,null),"failed draw must interrupt capture");
  (watch,time)=owing();watch.Cancel();CheckFinalAdmission(watch,shortStop with{End=CaptureEnd.Closed});
  check(watch.Receipt.Loss==CaptureLoss.Aborted,"a stopped handover retains the first fault");
  var boundary=new CaptureStop(0,22*Stopwatch.Frequency,Stopwatch.Frequency,330,329,330,CaptureEnd.Complete);
  var delivered=default(CaptureReceipt) with{Accepted=330,Written=330,Closed=true};
  bool deliveredAll(CaptureReceipt? receipt,long at,int submitted,int count)=>CaptureStopTests.Delivery("stream",boundary,receipt,at,330,submitted,count).Count==0;
  check(deliveredAll(delivered,boundary.At,330,330)&&!deliveredAll(null,boundary.At,330,330)&&
   !deliveredAll(delivered,boundary.At+1,330,330)&&!deliveredAll(delivered,boundary.At,329,330)&&
   !deliveredAll(delivered with{Written=329},boundary.At,330,330)&&!deliveredAll(delivered with{Accepted=331},boundary.At,330,330)&&
   !deliveredAll(delivered with{Closed=false},boundary.At,330,330)&&!deliveredAll(delivered with{Loss=CaptureLoss.Writer},boundary.At,330,330)&&
   !deliveredAll(delivered,boundary.At,330,329)&&!deliveredAll(delivered,boundary.At,330,331),"request, producer, writer and encoder must all agree");
  // Black and mute just before the stop: the last pictures carry them. With nothing owed the guard says that they never went out, as before.
  (watch,time)=owing();var asked=watch.Observe(both);check(stop(watch,time,both).End==CaptureEnd.Complete&&watch.Receipt.AcceptedSequence==asked.Sequence,"protection reaches the last pictures");
  watch.Finish();check(!watch.Lost,"a protected end");
  (watch,time)=owing();stop(watch,time,normal);watch.Observe(both);check(stop(watch,time,both) is {Handed:0,End:CaptureEnd.Complete},"nothing owed");
  watch.Finish();check(watch.Receipt.Loss==CaptureLoss.Unconfirmed,"no picture is made up to carry protection");
  // A command between the draw and the hand-over, and an emergency at that moment.
  (watch,time)=owing();check(stop(watch,time,normal,i=>{if(i==1)watch.Observe(both);}) is {End:CaptureEnd.Failed,Handed:1}&&watch.Receipt.Loss==CaptureLoss.Source,"a newer command refuses an older picture");
  (watch,time)=owing();check(stop(watch,time,normal,i=>{if(i==1)watch.Cancel();}) is {End:CaptureEnd.Failed,Handed:1}&&watch.Receipt.Loss==CaptureLoss.Aborted,"an abort during the last hand-over");
  foreach(Action<CaptureWatch> emergency in new Action<CaptureWatch>[]{w=>w.Cancel(),w=>w.Fail(CaptureLoss.Source),w=>w.Fail(CaptureLoss.Writer)}){
   (watch,time)=owing();emergency(watch);check(stop(watch,time,normal) is {End:CaptureEnd.Closed,Handed:0},"nothing after an emergency");
  }
 }
}
