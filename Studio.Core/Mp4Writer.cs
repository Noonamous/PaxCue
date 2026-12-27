using System.Collections.Concurrent;
using System.Diagnostics;
namespace Studio.Core;
public interface IProgramRecorder:IDisposable{
 int Frames{get;}
 /// <summary>The caller may reuse or mutate the supplied array immediately.</summary>
 void AddFrame(byte[] bgr);
 /// <summary>Submit an immutable captured frame. Do not modify, pool or recycle it afterwards.</summary>
 void SubmitCapturedFrame(byte[] bgr)=>AddFrame(bgr);
 void Finish();
}
// Local app-frame H.264 encoder using the Windows helper and optional explicit PCM.
public sealed class Mp4Writer:IProgramRecorder{
 readonly Process process;readonly BlockingCollection<(byte[] Bgr,byte[]? Audio)> frames;readonly Task worker;readonly Task<string> errors;readonly RecordingDestination destination;readonly string tempPath;readonly int frameBytes,maxFrames,audioBytes;readonly Func<int,byte[]>? audioProvider;bool finished;int submitted;
 // Media Foundation opens plain absolute paths only up to 259 UTF-16 characters
 // on Windows. The app keeps normal paths for display and for same-folder commit.
 static string EncoderPath(string path){
  if(!OperatingSystem.IsWindows()||path.Length<260||path.StartsWith(@"\\?\")||path.StartsWith(@"\\.\"))return path;
  return path.StartsWith(@"\\")?@"\\?\UNC\"+path[2..]:@"\\?\"+path;
 }
 public Mp4Writer(string path,string encoder,int width=640,int height=360,int fps=12,Func<int,byte[]>? audioProvider=null,bool requireNewFile=false)
  :this(new RecordingDestination(path,requireNewFile),encoder,width,height,fps,audioProvider){}
 public Mp4Writer(RecordingDestination selected,string encoder,int width=640,int height=360,int fps=12,Func<int,byte[]>? audioProvider=null){
  if(!File.Exists(encoder))throw new FileNotFoundException("Windows media encoder not installed",encoder);
  if(width<16||height<16||width>1920||height>1080||width%2!=0||height%2!=0||fps is <1 or >60)throw new ArgumentOutOfRangeException();
  destination=selected;destination.Check();tempPath=destination.PartialFile(".partial.mp4");frameBytes=checked(((width*3+3)&~3)*height);maxFrames=fps*3600;this.audioProvider=audioProvider;if(audioProvider!=null&&48000%fps!=0)throw new ArgumentException("Audio mode requires an integer 48kHz block per frame");audioBytes=audioProvider==null?0:48000/fps*4;frames=new(Math.Clamp(32_000_000/(frameBytes+audioBytes),2,8));
  var si=new ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(si,"MediaEncoder");
  foreach(var a in new[]{EncoderPath(tempPath),width.ToString(),height.ToString(),fps.ToString()})si.ArgumentList.Add(a);if(audioProvider!=null)si.ArgumentList.Add("--audio");
  process=Process.Start(si)??throw new IOException("Cannot start media encoder");errors=process.StandardError.ReadToEndAsync();
  worker=FrameWriterWorker.Start(()=>{
   using var stream=process.StandardInput.BaseStream;
   foreach(var (bgr,pcm) in frames.GetConsumingEnumerable()){
    stream.Write(bgr,0,bgr.Length);
    if(pcm!=null)stream.Write(pcm,0,pcm.Length);
   }
   stream.Flush();
  });
 }
 public int Frames=>submitted;
 public void AddFrame(byte[] bgr)=>Submit(bgr,false);
 public void SubmitCapturedFrame(byte[] bgr)=>Submit(bgr,true);
 void Submit(byte[] bgr,bool immutable){
  if(finished||process.HasExited||worker.IsFaulted)throw new IOException("MP4 encoder unavailable");
  if(bgr.Length!=frameBytes)throw new InvalidDataException("Unexpected frame size");
  if(submitted>=maxFrames)throw new IOException("One-hour recording limit");
  // The UI already owns a fresh, never-reused BGR array for each distinct picture.
  // Retain it directly, including when several overdue frame slots share one picture.
  // Keep PCM independent per slot, and preserve the old copy contract for other callers.
  var pcm=audioProvider?.Invoke(audioBytes);
  if(audioProvider!=null&&pcm?.Length!=audioBytes)throw new InvalidDataException("Unexpected PCM packet size");
  if(!frames.TryAdd((immutable?bgr:(byte[])bgr.Clone(),(byte[]?)pcm?.Clone())))
   throw new IOException("Encoder could not keep up; recording stopped before losing additional frames.");
  submitted++;
 }
 public void Finish(){
  if(finished)return;finished=true;frames.CompleteAdding();
  void release(){frames.Dispose();process.Dispose();}
  try{
   try{worker.WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();}
   catch(TimeoutException){throw new IOException("Encoder input flush timed out");}
   if(!process.WaitForExit(20000))throw new IOException("Encoder finalization timed out");
   string diagnostic=errors.GetAwaiter().GetResult();
   if(submitted==0)throw new IOException(RecordingDestination.NoFrames);
   if(process.ExitCode!=0||!File.Exists(tempPath)||new FileInfo(tempPath).Length<100)throw new IOException("MP4 finalization failed: "+diagnostic);
   destination.Commit(tempPath,submitted);
  }catch{try{if(!process.HasExited)process.Kill();}catch{}throw;}
  finally{
   // A blocked pipe write may return after the timeout. Keep its queue and process
   // alive until the consumer actually exits, then observe any pipe exception.
   if(worker.IsCompleted)release();
   else _=worker.ContinueWith(t=>{_ = t.Exception;release();},TaskScheduler.Default);
  }
 }
 public void Dispose(){if(!finished)Finish();}
}
