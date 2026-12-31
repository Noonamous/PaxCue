using System.Collections.Concurrent;
using System.Diagnostics;
namespace Studio.Core;
public interface IProgramRecorder:IDisposable{
 int Frames{get;}
 /// <summary>Available slots before a normal stop. An unknown writer cannot promise space.</summary>
 int Room=>0;
 /// <summary>Pictures that still fit before the longest recording or the largest file. An unknown writer has no limit of its own.</summary>
 int Left=>int.MaxValue;
 /// <summary>A longer recording goes on in a new file.</summary>
 bool Splits=>false;
 /// <summary>The file being written, before it gets its name. Null if unknown.</summary>
 string? Working=>null;
 /// <summary>The caller may reuse or mutate the supplied array immediately.</summary>
 void AddFrame(byte[] bgr);
 /// <summary>Submit an immutable captured frame. Do not modify, pool or recycle it afterwards.</summary>
 void SubmitCapturedFrame(byte[] bgr)=>AddFrame(bgr);
 void Finish();
}
// Local app-frame H.264 encoder using the Windows helper and optional explicit PCM.
public sealed class Mp4Writer:IProgramRecorder{
 readonly Process process;readonly BlockingCollection<(byte[] Bgr,byte[]? Audio)> frames;readonly Task worker;readonly Task<string> errors;readonly RecordingDestination destination;readonly string tempPath;readonly int frameBytes,maxFrames,audioBytes;readonly Func<int,byte[]>? audioProvider;bool finished;int submitted;
 // Opening until the helper says that its file is open, see EncoderReady. The first change wins and is final: an answer after a stop, a failure or the time limit changes nothing.
 const int Opening=0,Open=1,Over=2;
 int phase;readonly TaskCompletionSource ready=new(TaskCreationOptions.RunContinuationsAsynchronously);readonly Task listener;readonly Timer limit;
 /// <summary>As long as a helper may take to open its file. Afterwards there is no recording and no second try.</summary>
 public static readonly TimeSpan ReadyLimit=TimeSpan.FromSeconds(10);
 /// <summary>Done when the helper has its file open and pictures are accepted. It fails with a reason to show, and is canceled by Abandon or Finish. No picture is accepted before.</summary>
 public Task Ready=>ready.Task;
 bool Settle(int next,Exception? problem=null){
  if(Interlocked.CompareExchange(ref phase,next,Opening)!=Opening)return false;
  limit.Dispose();
  if(next==Open){ready.TrySetResult();return true;}
  // No picture was accepted, so nothing is lost by ending the helper at once.
  frames.CompleteAdding();try{process.Kill();}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
  if(problem==null)ready.TrySetCanceled();else ready.TrySetException(problem);
  return true;
 }
 // The only reader of the helper's output. It stays until that ends, so that the helper can never block on it.
 void Listen(byte[] expected){
  using var output=process.StandardOutput.BaseStream;var said=new byte[expected.Length];int n=0;
  while(n<said.Length){
   int more=output.Read(said,n,said.Length-n);if(more==0)break;n+=more;
   if(!said.AsSpan(0,n).SequenceEqual(expected.AsSpan(0,n))){Settle(Over,new IOException("The recording helper gave an answer that does not belong to this recording. Reinstall PaxCue."));break;}
  }
  if(n==said.Length)Settle(Open); // Already over if the answer was wrong.
  else if(Volatile.Read(ref phase)==Opening){
   string why="The recording helper ended before its file was open. Try again.";
   if(process.WaitForExit(1000)){
    if(process.ExitCode==2)why="The recording helper does not belong to this version of PaxCue. Reinstall PaxCue.";
    else if(errors.Wait(1000)&&errors.Result.Trim() is {Length:>0} detail)why="The recording helper could not open its file: "+detail;
    else why+=" ("+process.ExitCode+")";
   }
   Settle(Over,new IOException(why));
  }
  while(output.Read(said,0,said.Length)>0){}
 }
 /// <summary>Ends a start that is no longer wanted, at once and without a file at the chosen place. After pictures were accepted, use Finish.</summary>
 public void Abandon(){
  if(finished)return;
  if(!Settle(Over)&&submitted>0)throw new InvalidOperationException("This recording has pictures. Finish it.");
  finished=true;
  if(Volatile.Read(ref phase)==Open){frames.CompleteAdding();try{process.Kill();}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}}
  ReleaseLater();
 }
 // A blocked pipe call may return later. Keep the queue and the process until both consumers have ended, then observe any pipe exception.
 void ReleaseLater()=>_=Task.WhenAll(worker,listener).ContinueWith(t=>{
  _=t.Exception;limit.Dispose();frames.Dispose();
  try{if(submitted==0&&process.WaitForExit(5000))RecordingDestination.Discard(tempPath);}finally{process.Dispose();}
 },TaskScheduler.Default);
 readonly int captureFps;
 volatile CaptureWatch? watch;
 internal CaptureWatch ArmSafety(long? started=null){
  if(Volatile.Read(ref phase)!=Open||watch!=null||submitted!=0||finished||process.HasExited||worker.IsCompleted)throw new InvalidOperationException("Recording must be armed before capture");
  var guard=new CaptureWatch(captureFps,frames.CompleteAdding,()=>process.HasExited,()=>{if(!process.HasExited)process.Kill();},started:started);
  watch=guard;guard.Start();return guard;
 }
 // Media Foundation opens plain absolute paths only up to 259 UTF-16 characters
 // on Windows. The app keeps normal paths for display and for same-folder commit.
 static string EncoderPath(string path){
  if(!OperatingSystem.IsWindows()||path.Length<260||path.StartsWith(@"\\?\")||path.StartsWith(@"\\.\"))return path;
  return path.StartsWith(@"\\")?@"\\?\UNC\"+path[2..]:@"\\?\"+path;
 }
 public Mp4Writer(string path,string encoder,int width=640,int height=360,int fps=12,Func<int,byte[]>? audioProvider=null,bool requireNewFile=false)
  :this(new RecordingDestination(path,requireNewFile),encoder,width,height,fps,audioProvider){}
 /// <param name="longest">Seconds. Shorter only in checks: the helper counts up to the same time by itself.</param>
 public Mp4Writer(RecordingDestination selected,string encoder,int width=640,int height=360,int fps=12,Func<int,byte[]>? audioProvider=null,TimeSpan? readyLimit=null,int longest=EncoderReady.LongestSeconds){
  if(!File.Exists(encoder))throw new FileNotFoundException("Windows media encoder not installed",encoder);
  if(width<16||height<16||width>1920||height>1080||width%2!=0||height%2!=0||fps is <1 or >60||longest is <1 or >EncoderReady.LongestSeconds)throw new ArgumentOutOfRangeException();
  captureFps=fps;destination=selected;destination.Check();tempPath=destination.PartialFile(".partial.mp4");frameBytes=checked(((width*3+3)&~3)*height);maxFrames=EncoderReady.Pictures(fps,longest);this.audioProvider=audioProvider;if(audioProvider!=null&&48000%fps!=0)throw new ArgumentException("Audio mode requires an integer 48kHz block per frame");audioBytes=audioProvider==null?0:48000/fps*4;frames=new(Math.Clamp(32_000_000/(frameBytes+audioBytes),2,8));
  var si=new ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(si,"MediaEncoder");
  foreach(var a in new[]{EncoderPath(tempPath),width.ToString(),height.ToString(),fps.ToString()})si.ArgumentList.Add(a);if(audioProvider!=null)si.ArgumentList.Add("--audio");
  var token=EncoderReady.NewToken();si.ArgumentList.Add(EncoderReady.Option+token);_=ready.Task.ContinueWith(t=>_=t.Exception,TaskContinuationOptions.OnlyOnFaulted);
  process=Process.Start(si)??throw new IOException("Cannot start media encoder");errors=process.StandardError.ReadToEndAsync();
  worker=FrameWriterWorker.Start(()=>{
   try{
    using var stream=process.StandardInput.BaseStream;
    foreach(var (bgr,pcm) in frames.GetConsumingEnumerable()){
     stream.Write(bgr,0,bgr.Length);
     if(pcm!=null)stream.Write(pcm,0,pcm.Length);
     watch?.ProgramWritten();
    }
    stream.Flush();
   }catch{watch?.Fail(CaptureLoss.Writer);throw;}
  });
  // Started last: both use everything above.
  limit=new Timer(_=>Settle(Over,new IOException("The recording helper did not open its file in time. Try again.")));
  listener=FrameWriterWorker.Start(()=>Listen(EncoderReady.Message(token,width,height,fps,audioProvider!=null)));
  try{limit.Change(readyLimit??ReadyLimit,Timeout.InfiniteTimeSpan);}catch(ObjectDisposedException){} // It has answered already.
 }
 public int Frames=>submitted;
 public int Room=>finished||Volatile.Read(ref phase)!=Open?0:Math.Min(frames.BoundedCapacity-frames.Count,maxFrames-submitted);
 public int Left=>maxFrames-submitted;
 public bool Splits=>true;
 public string? Working=>tempPath;
 public void AddFrame(byte[] bgr)=>Submit(bgr,false);
 public void SubmitCapturedFrame(byte[] bgr)=>Submit(bgr,true);
 void Submit(byte[] bgr,bool immutable){
  if(Volatile.Read(ref phase)==Opening)throw new InvalidOperationException("The recording helper is not ready");
  if(finished||Volatile.Read(ref phase)!=Open||process.HasExited||worker.IsFaulted)throw new IOException("MP4 encoder unavailable");
  if(bgr.Length!=frameBytes)throw new InvalidDataException("Unexpected frame size");
  if(submitted>=maxFrames)throw new IOException("The recording limit is reached");
  // The UI already owns a fresh, never-reused BGR array for each distinct picture.
  // Retain it directly, including when several overdue frame slots share one picture.
  // Keep PCM independent per slot, and preserve the old copy contract for other callers.
  var pcm=audioProvider?.Invoke(audioBytes);
  if(audioProvider!=null&&pcm?.Length!=audioBytes)throw new InvalidDataException("Unexpected PCM packet size");
  var packet=(immutable?bgr:(byte[])bgr.Clone(),(byte[]?)pcm?.Clone());
  bool added=watch is {} guard?guard.Offer(()=>frames.TryAdd(packet)):frames.TryAdd(packet);
  if(!added)
   throw new IOException("Encoder could not keep up; recording stopped before losing additional frames.");
  submitted++;
 }
 public void Finish(){
  if(finished)return;
  if(Volatile.Read(ref phase)!=Open){Abandon();throw new IOException(RecordingDestination.NoFrames);}
  finished=true;watch?.Finish();frames.CompleteAdding();
  try{
   try{worker.WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();}
   catch(TimeoutException){throw new IOException("Encoder input flush timed out");}
   if(!process.WaitForExit(20000))throw new IOException("Encoder finalization timed out");
   string diagnostic=errors.GetAwaiter().GetResult();
   if(submitted==0)throw new IOException(RecordingDestination.NoFrames);
   if(process.ExitCode!=0||!File.Exists(tempPath)||new FileInfo(tempPath).Length<100)throw new IOException("MP4 finalization failed: "+diagnostic);
   destination.Commit(tempPath,submitted);watch?.Closed();
  }catch{
   if(submitted>0)watch?.Fail(CaptureLoss.Writer);else watch?.Closed(); // Without a picture nothing is lost. The guard must not look at the helper any more, which is let go below.
   try{if(!process.HasExited)process.Kill();}catch{}throw;
  }
  finally{ReleaseLater();}
 }
 public void Dispose(){if(finished)return;if(Volatile.Read(ref phase)==Open)Finish();else Abandon();}
}
