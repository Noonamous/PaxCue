using System.Diagnostics;
using System.IO;

namespace PresenterStudio;

public partial class MainWindow{
 // Assigned only by VerifySustainedCapture on its isolated, synthetic desk.
 // Sampling is synchronous on the dispatcher. No per-frame I/O or new timers.
 CaptureTiming? rehearsalTiming;

 sealed class CaptureTiming(MainWindow desk,int fps){
  readonly Stopwatch elapsed=Stopwatch.StartNew();
  readonly record struct Row(long Us,long Scenario,long Record,long Stream,string Step,int Due,int LocalFrames,
   int StreamFrames,int Encoded,long Revision,int Black,long GateRevision,int Manual,int Muted,
   int DelayDone,int Rgb,int Nonzero,long Pending,int Workers);
  readonly List<Row> rows=new(4096);
  internal Stopwatch? Schedule;
  internal Task? Waiting;
  internal readonly CaptureHold Hold=new(fps);
  static long Time(Stopwatch? watch)=>watch is { IsRunning:true }?watch.Elapsed.Ticks/10:-1;
  internal void Mark(string step,int due=-1,int rgb=-1,int nonzero=-1,int? encoded=null,long? boundary=null){
   long us=Time(elapsed),scenario=Time(Schedule),record=Time(desk.captureClock),stream=Time(desk.streamClock);
#if !MAC
   // The request row and both submissions use one QPC sample and the actual guard origins.
   if(boundary is long stop){
    long route(Studio.Core.CaptureWatch? watch)=>watch is null?-1:(long)(((Int128)stop-watch.Started)*1_000_000/Stopwatch.Frequency);
    record=route(desk.recordingWatch);stream=route(desk.streamWatch);
   }
#endif
   int done=Waiting==null?-1:Waiting.IsCompleted?1:0;
   var state=desk.engine.State;
   var gate=desk.audioInput.TimingState;
   bool resumed=step=="resume";
   rows.Add(new(us,scenario,record,stream,step,due,desk.recorder?.Frames??-1,desk.liveStream?.Frames??-1,
    encoded??desk.liveStream?.EncodedFrames??-1,state.Revision,state.AudienceBlack?1:0,gate.Revision,
    gate.Manual?1:0,gate.Muted?1:0,done,rgb,nonzero,resumed?System.Threading.ThreadPool.PendingWorkItemCount:-1,
    resumed?System.Threading.ThreadPool.ThreadCount:-1));
  }
  internal void Frame(bool stream,int due,byte[] bgr){
   // Fixed 640 x 360 synthetic fixture only. Never store images or samples.
   const int center=(180*640+320)*3;
   int rgb=bgr[center]|(bgr[center+1]<<8)|(bgr[center+2]<<16);
   Mark(stream?"stream-frame":"record-frame",due,rgb);
   if(Hold.Holding)Hold.Frame(stream,desk.engine.State.AudienceBlack&&bgr.AsSpan().IndexOfAnyExcept((byte)0)<0);
  }
  internal void Mixed(bool stream,byte[] pcm){
   bool silent=pcm.AsSpan().IndexOfAnyExcept((byte)0)<0;
   Mark(stream?"stream-mix":"record-mix",nonzero:silent?0:1);
   if(Hold.Holding)Hold.Mix(stream,desk.audioInput.OperatorMuted&&silent);
  }
  internal void Accepted(bool stream,int due){
   Mark(stream?"stream-accepted":"record-accepted",due);
   if(Hold.Holding){
    int index=(stream?desk.liveStream!.Frames:desk.recorder!.Frames)-1;
    Hold.Accepted(stream,index);
   }
  }
  internal void Save(string scratch){
   using var file=new FileStream(Path.Combine(scratch,"sustained-timing.tsv"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
   using var writer=new StreamWriter(file);
   writer.WriteLine("us\tscenario_us\trecord_us\tstream_us\tstep\tdue\trecorded\tstreamed\tencoder_progress\tengine_rev\tblack\tgate_rev\tmanual\tmuted\tdelay_done\trgb\tpcm_nonzero\tpool_pending\tpool_threads\tprocessors");
   foreach(var r in rows)
    writer.WriteLine(FormattableString.Invariant($"{r.Us}\t{r.Scenario}\t{r.Record}\t{r.Stream}\t{r.Step}\t{r.Due}\t{r.LocalFrames}\t{r.StreamFrames}\t{r.Encoded}\t{r.Revision}\t{r.Black}\t{r.GateRevision}\t{r.Manual}\t{r.Muted}\t{r.DelayDone}\t{r.Rgb}\t{r.Nonzero}\t{r.Pending}\t{r.Workers}\t{Environment.ProcessorCount}"));
  }
 }
}
