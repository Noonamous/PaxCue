#if !MAC
using System.IO;
using System.Threading;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow {
 sealed class SafetyClock:TimeProvider {
  long ticks=1_000_000;
  public override long TimestampFrequency=>1_000_000;
  public override long GetTimestamp()=>Interlocked.Read(ref ticks);
  internal void Advance(long us)=>Interlocked.Add(ref ticks,us);
 }

 // Shared --guard cases. No encoder, media file, device or open socket.
 void VerifyCaptureWatch(){
  static void check(bool ok,string message){
   if(!ok)throw new InvalidOperationException("Capture deadline check failed. "+message);
  }
  const CaptureIntent normal=CaptureIntent.Program,black=CaptureIntent.AudienceBlack,
   mute=CaptureIntent.InputMuted,both=black|mute;
  check(!default(CaptureReceipt).Wrote(default),"uninitialized receipt acknowledged a command");
  var format=new StreamSettings(640,360,15,800);
  var video=new byte[format.FrameBytes];video[0]=245;
  var mixed=new byte[format.PcmBytes];mixed[0]=68;
  var app=new byte[format.PcmBytes];app[0]=13;
  static bool zero(byte[] data)=>data.AsSpan().IndexOfAnyExcept((byte)0)<0;
  static void unexpected(byte[] _,byte[] __)=>throw new InvalidOperationException("Unexpected packet");
  static CaptureCommand offer(CaptureWatch watch,CaptureIntent intent){
   var cmd=watch.Observe(intent,true);
   check(watch.Offer(()=>true),"packet refused");
   return cmd;
  }
  CaptureWatch live(SafetyClock clock)=>new(format.Fps,()=>{},()=>false,()=>{},format,clock);

  // Ordinary controls stay independent. A stage route never inherits F8.
  for(int bits=0;bits<16;bits++){
   var requested=CaptureControls((bits&1)!=0,(bits&2)!=0,(bits&4)!=0,(bits&8)!=0);
   check(((requested&black)!=0)==((bits&3)==1)&&((requested&mute)!=0)==((bits&12)==12),"route isolation");
  }
  foreach(var mask in new[]{black,mute,both}){
   var timer=new SafetyClock();var watch=live(timer);
   var old=offer(watch,normal);timer.Advance(1);
   var request=watch.Observe(mask);timer.Advance(1);
   check(request.Session==old.Session&&request.Sequence>old.Sequence&&watch.Observe(mask)==request,"monotone request");
   check(!watch.Receipt.Wrote(request),"request cannot acknowledge itself");
   var current=offer(watch,mask);timer.Advance(1);
   check(current==request&&watch.Receipt.AcceptedSequence==current.Sequence&&!watch.Receipt.Wrote(request),"queue is not a write");
   void verify(byte[] v,byte[] a){
    check(((mask&black)!=0?zero(v):ReferenceEquals(v,video))&&
          ReferenceEquals(a,(mask&mute)!=0?app:mixed),"queued picture and app-only sound");
   }
   check(watch.WriteLive(video,mixed,app,verify)&&!watch.Receipt.Wrote(request),"stale packet acknowledged a newer request");
   check(watch.WriteLive(video,mixed,app,verify)&&watch.Receipt.Wrote(request),"complete program write missing");
   var r=watch.Receipt;
   check(r.RequestedAt<r.AcceptedAt&&r.AcceptedAt<r.WrittenAt&&r.Accepted==2&&r.Written==2,"receipt clock order");
   var released=watch.Observe(normal);check(released.Sequence>request.Sequence&&!watch.Receipt.Wrote(released),"release receipt");
   watch.Finish();watch.ClosePicture(unexpected);watch.Closed();
   check(!watch.Poll()&&!watch.Lost&&!watch.Open,"normal finish");
   var next=live(timer);
   var id=offer(next,normal);
   check(id.Session>request.Session&&!next.Receipt.Wrote(request),"receipt crossed sessions");
   next.Cancel();
  }

  var clock=new SafetyClock();
  var key=new CaptureWatch(format.Fps,()=>{},()=>false,()=>{},format,clock,greenKey:true);
  offer(key,black);
  key.WriteLive(video,mixed,null,(v,a)=>{
   for(int i=0;i<v.Length;i+=3)check(v[i]==0&&v[i+1]==255&&v[i+2]==0,"keyed F8");
   check(a==mixed,"keyed F8 muted audio");
  });
  key.Fail(CaptureLoss.Source);key.ClosePicture((v,a)=>check(zero(v)&&zero(a),"terminal output must use black even on a key route"));
  var rapid=live(clock);
  offer(rapid,normal);rapid.Observe(both);rapid.Observe(normal);
  check(rapid.WriteLive(video,mixed,null,(v,a)=>check(zero(v)&&zero(a),"rapid release uncovered pending packet")),"queued write missing");
  offer(rapid,normal);
  check(rapid.WriteLive(video,mixed,null,(v,a)=>check(v==video&&a==mixed,"new frame stayed covered")),"released write missing");
  var stale=live(clock);stale.Observe(normal,true);stale.Observe(black);
  check(!stale.Offer(()=>throw new InvalidOperationException())&&stale.Receipt.Loss==CaptureLoss.Source,"mid-render override");
  var full=live(clock);full.Observe(normal,true);
  check(!full.Offer(()=>false)&&full.Receipt.Loss==CaptureLoss.QueueFull&&full.Receipt.Accepted==0,"full queue");
  var pending=live(clock);pending.Observe(both);pending.Finish();
  check(pending.Lost&&pending.Receipt.Loss==CaptureLoss.Unconfirmed,"stop hid a missing request");
  var localPending=new CaptureWatch(15,()=>{},time:clock);offer(localPending,normal);
  localPending.Observe(both);localPending.Finish();localPending.ProgramWritten();
  check(localPending.Receipt is {Loss:CaptureLoss.Unconfirmed,Written:1,NeutralPairs:0},"recording concealed a missing control");
  var slow=live(clock);var blocked=offer(slow,both);slow.Finish();
  check(slow.Poll(),"finishing disarmed an unwritten command");
  clock.Advance(333334);
  check(slow.Poll()&&slow.Receipt.Loss==CaptureLoss.Unconfirmed&&!slow.Receipt.Wrote(blocked),"blocked pipe guard");
  var late=live(clock);var lateId=offer(late,mute);
  late.WriteLive(video,mixed,null,(_,_)=>clock.Advance(333334));
  check(late.Lost&&!late.Receipt.Wrote(lateId),"late write acknowledged after its deadline");

  // Reproduce the absolute four/five slot boundary at every supported cadence.
  foreach(int fps in new[]{12,15,24,30}){
   var fake=new SafetyClock();int seals=0;
   var local=new CaptureWatch(fps,()=>seals++,time:fake);
   offer(local,normal);fake.Advance((6_000_000L-1)/fps);
   check(local.Due==5&&local.Poll()&&local.Open,"four due slots");
   fake.Advance(1);check(local.Due==6&&!local.Poll()&&!local.Poll()&&seals==1&&local.Receipt.Loss==CaptureLoss.Late,"fifth due slot");
   local.ProgramWritten();local.Finish();local.Closed();
   check(local.Receipt is {Written:1,NeutralPairs:0,Closed:true}&&!local.Offer(()=>true),"recording must drain only real data");
   var race=new CaptureWatch(fps,()=>{},time:fake);race.Observe(normal,true);
   fake.Advance((5_000_000L+fps-1)/fps);
   check(!race.Offer(()=>true)&&race.Receipt.Loss==CaptureLoss.Late,"producer beat a delayed poll");
  }

  int normalSeals=0;
  var finishing=new CaptureWatch(15,()=>normalSeals++,time:clock);
  offer(finishing,normal);finishing.Finish();
  check(!finishing.Poll()&&!finishing.Poll()&&normalSeals==1&&!finishing.Lost,"finish depended on WPF continuation");
  finishing.ProgramWritten();finishing.Closed();

  foreach(bool isStream in new[]{true,false}){
   var stopClock=new SafetyClock();int stopCount=0;
   var delayed=new CaptureWatch(15,()=>{},()=>false,()=>stopCount++,isStream?format:null,stopClock);
   delayed.Finish();check(delayed.Poll(),"unobserved process exit disarmed the deadline");
   stopClock.Advance((isStream?16_000_000:40_000_000)-1);
   delayed.Finish();check(delayed.Poll()&&stopCount==0,"early stop on ordinary drain");
   stopClock.Advance(1);
   check(!delayed.Poll()&&stopCount==1&&delayed.Receipt is {Loss:CaptureLoss.Writer,CutRequested:true,Closed:false},
     "normal drain depended on a finalizer continuation or repeated finish extended its deadline");
  }
  var ended=new CaptureWatch(15,()=>{},()=>true,()=>throw new InvalidOperationException(),format,clock);
  ended.Finish();check(!ended.Poll()&&!ended.Receipt.Closed,"process exit alone certified successful finalization");
  ended.Fail(CaptureLoss.Writer);check(ended.Lost,"exit failure masked");

  // FIFO already contains stale material. Loss can finish one reserved
  // write only, then the live writer must output four complete neutral pairs.
  int sealsLive=0,cuts=0,pairs=0;bool exited=false;
  var broken=new CaptureWatch(15,()=>sealsLive++,()=>exited,()=>cuts++,format,clock);
  var first=offer(broken,normal);offer(broken,normal);
  broken.WriteLive(video,mixed,null,(_,_)=>{clock.Advance(510000);check(broken.Poll(),"watchdog missing");});
  check(!broken.Receipt.Wrote(first)&&broken.Receipt is {Accepted:2,Written:1,Loss:CaptureLoss.Late},"in-flight receipt");
  check(!broken.WriteLive(video,mixed,null,unexpected)&&!broken.Offer(()=>true),"post-fault program");
  var frozen=broken.Receipt.Command;
  broken.Finish();check(broken.Observe(normal,true)==frozen&&!broken.Open,"resumed producer reopened capture");
  using(var output=new MemoryStream()){
   using var mux=new LiveAviMux(output,format.Width,format.Height,format.Fps);long header=output.Length;
   broken.ClosePicture((v,a)=>{
    check(v.Length==format.FrameBytes&&a.Length==format.PcmBytes&&zero(v)&&zero(a),"protective content");
    mux.Write(v,a);pairs++;
   });
   check(output.Length==header+4L*(format.FrameBytes+format.PcmBytes+16),"interleaved picture and PCM size");
  }
  broken.ClosePicture(unexpected);
  check(pairs==4&&broken.Receipt.NeutralPairs==4&&broken.Receipt.FirstNeutralAt>=broken.Receipt.RequestedAt&&
        broken.Receipt.Written==1&&broken.Receipt.Loss==CaptureLoss.Late,"neutral tail credited as program");
  exited=true;check(!broken.Poll()&&cuts==0&&sealsLive==1&&broken.Receipt.Closed,"healthy emergency drain");

  var stalled=new CaptureWatch(15,()=>{},()=>false,()=>cuts++,format,clock);
  stalled.Fail(CaptureLoss.Source);clock.Advance(749999);
  check(stalled.Poll()&&cuts==0,"premature force stop");
  stalled.ClosePicture((_,_)=>{clock.Advance(1);check(!stalled.Poll(),"overdue child");});
  check(!stalled.Poll()&&cuts==1&&stalled.Receipt is {NeutralPairs:0,CutRequested:true,Closed:false},"timeout credited output");
  var partial=live(clock);partial.Fail(CaptureLoss.Writer);
  try{partial.ClosePicture((_,_)=>throw new IOException("synthetic short write"));}catch(IOException){}
  check(partial.Receipt.NeutralPairs==0,"partial neutral write credited");
  partial.ClosePicture(unexpected);
  var cancelled=live(clock);cancelled.Cancel();cancelled.ClosePicture(unexpected);
  check(!cancelled.Poll()&&cancelled.Receipt is {Loss:CaptureLoss.Aborted,CutRequested:true},"abort resumed");

  // No dispatcher pump and no Task.Delay. The dedicated watcher must still
  // seal the queue and reach a scoped stop request with a blocked child.
  using var sealedQueue=new ManualResetEventSlim();
  using var forced=new ManualResetEventSlim();
  var stuck=new CaptureWatch(15,sealedQueue.Set,()=>false,forced.Set,format,clock);
  try{
   stuck.Start();clock.Advance(510000);
   check(sealedQueue.Wait(2000)&&stuck.Lost,"independent monitor never tripped");
   clock.Advance(750000);check(forced.Wait(2000),"independent monitor never cut");
  }finally{stuck.Cancel();}

  // Exercise the actual status and permission paths, restoring the test desk.
  var before=(recordingWatch,lastRecording,cueStream,cueRecording,pendingStream,pendingRecording);var routes=streamRoutes.ToArray();
  var only=new StreamRoute(new StreamDestination("Fixture","unused"));streamRoutes.Clear();streamRoutes.Add(only);
  try{
   cueStream=new("unused","unused",recordingTarget,format,false,false);pendingStream=9;
   cueRecording=new("unused",false,recordingTarget);pendingRecording=9;
   var liveControl=live(clock);only.Watch=liveControl;
   var request=liveControl.Observe(both);
   check(LiveControlStatus()==T("Waiting for protected frame."),"pending control claimed output");
   offer(liveControl,both);
   check(LiveControlStatus()==T("Protection queued locally."),"queued control claimed output");
   liveControl.WriteLive(video,mixed,null,(v,a)=>check(zero(v)&&zero(a),"protected pair"));
   check(liveControl.Receipt.Wrote(request)&&LiveControlStatus()==T("Control written locally. Check the receiver."),"written control feedback");
   only.Watch=broken;recordingWatch=localPending;
   KeepStreamResult(only);KeepRecordingResult();
   check(cueStream==null&&cueRecording==null&&pendingRecording==0&&pendingStream==0,"fault retained cue approvals");
   check(StreamInterrupted&&RecordingInterrupted&&CaptureAlert&&
         HealthRows().Count(x=>(x.Name=="Stream"||x.Name=="Recording")&&x.Ink==Bad)==2,"missing fault feedback");
   check(StreamWarning()==T("Black and silence written locally. Check picture and sound at the receiver."),"local-only acknowledgement");
   only.Last=broken.Receipt with{NeutralPairs=1};
   check(StreamWarning()==T("Safety output incomplete. Check picture and sound at the receiver."),"short tail showed full delivery");
   only.Watch=stalled;KeepStreamResult(only);
   check(StreamWarning()==T("Encoder stop unconfirmed. Check the destination now."),"unconfirmed stop hidden");
  }finally{
   (recordingWatch,lastRecording,cueStream,cueRecording,pendingStream,pendingRecording)=before;
   streamRoutes.Clear();streamRoutes.AddRange(routes);
  }
 }
}
#endif
