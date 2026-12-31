using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
namespace Studio.Core;
public sealed record StreamSettings(int Width=1280,int Height=720,int Fps=24,int VideoKbps=3000){
 public bool Valid=>((Width==640&&Height==360)||(Width==1280&&Height==720)||(Width==1920&&Height==1080))&&Fps is 15 or 24 or 30&&VideoKbps is >=400 and <=12000;
 public int FrameBytes=>checked(Width*Height*3);public int PcmBytes=>48000/Fps*4;
}
public static class StreamEndpoint{
 public static Uri Parse(string endpoint){
  if(string.IsNullOrWhiteSpace(endpoint)||endpoint.Length>2048||endpoint.Any(char.IsControl)||!Uri.TryCreate(endpoint,UriKind.Absolute,out var uri)||uri.Scheme is not ("rtmp" or "rtmps" or "srt")||string.IsNullOrWhiteSpace(uri.Host)||!string.IsNullOrEmpty(uri.UserInfo)||!string.IsNullOrEmpty(uri.Fragment)||uri.Scheme!="srt"&&uri.AbsolutePath.Length<2)throw new InvalidDataException("Choose a valid RTMP/RTMPS (app and key) or SRT endpoint.");
  return uri.Scheme=="srt"?SrtEndpoint.Normalize(uri,false):uri;
 }
 public static string HostLabel(Uri endpoint)=>endpoint.Scheme+"://"+endpoint.IdnHost+(endpoint.IsDefaultPort?"":":"+endpoint.Port);
}
public static class FfmpegLocator{
 public static string? Find(string projectRoot)=>Find(projectRoot,null);
 public static string? Find(string projectRoot,Func<string,bool>? local){
  bool permitted(string path)=>local==null||local(path);
  try{
   var folder=Path.Combine(projectRoot,"Tools","External");
   if(permitted(folder)&&Directory.Exists(folder))foreach(var version in Directory.EnumerateDirectories(folder,"FFmpeg-*").Where(permitted).OrderByDescending(x=>x))foreach(var build in Directory.EnumerateDirectories(version,"ffmpeg-*")){
    var path=Path.Combine(build,"bin",ExternalTool.FileName("ffmpeg"));if(permitted(path)&&File.Exists(path))return path;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  if(local==null)return ExternalTool.Find("ffmpeg");
  foreach(var folder in ExternalTool.Folders()){
   var path=Path.Combine(folder,ExternalTool.FileName("ffmpeg"));
   if(permitted(path)&&File.Exists(path))return path;
  }
  return null;
 }
}
// Separate external CLI process. No credentials are persisted, printed, or
// copied into diagnostics. Bounded queue never blocks the operator thread.
public sealed class RtmpStream:IStreamSender{
 sealed record Packet(byte[] Video,byte[] Audio,byte[]? AppOnly);
 volatile CaptureWatch? watch;
 /// <summary>Before the first picture, or after the one that opened the connection. That one was taken by the encoder before it could report, and it counts as the first.</summary>
 internal CaptureWatch ArmSafety(bool greenKey){
  int opened=Frames;
  if(watch!=null||opened>1||opened==1&&!connected.Task.IsCompleted||!Running)throw new InvalidOperationException("Stream must be armed before capture");
  var guard=new CaptureWatch(settings.Fps,queue.CompleteAdding,()=>process.HasExited,
   ()=>{if(!process.HasExited)process.Kill();},settings,greenKey:greenKey,opened:opened);
  watch=guard;guard.Start();return guard;
 }
 readonly TaskCompletionSource<bool> connected=new(TaskCreationOptions.RunContinuationsAsynchronously);
 internal Task<bool> Connected=>connected.Task;
 Task<bool> IStreamSender.Connected=>Connected;
 int IStreamSender.Room=>Room;
 CaptureWatch IStreamSender.ArmSafety(bool greenKey)=>ArmSafety(greenKey);
 void IStreamSender.AddCapturedFrame(byte[] video,byte[] pcm,byte[]? appOnly)=>AddCapturedFrame(video,pcm,appOnly);
 readonly Process process;readonly BlockingCollection<Packet> queue=new(8);readonly Task worker;readonly Task progressReader;
 readonly StreamSettings settings;int frames,encoded,closing,disposed;string status="Connecting / waiting for encoder progress";
 public RtmpStream(string ffmpeg,string endpoint,StreamSettings settings):this(ffmpeg,endpoint,settings,null){}
 /// <param name="trust">Only for checks: the certificate file of a server on this computer. The encoder examines that server as strictly as any other.</param>
 internal RtmpStream(string ffmpeg,string endpoint,StreamSettings settings,string? trust){
  if(!settings.Valid)throw new ArgumentException("Invalid stream settings");
  var uri=StreamEndpoint.Parse(endpoint);
  if(!ExternalTool.Is(ffmpeg,"ffmpeg")||!File.Exists(ffmpeg))throw new FileNotFoundException("Choose an installed standalone "+ExternalTool.FileName("ffmpeg"));
  this.settings=settings;
  var s=new ProcessStartInfo(Path.GetFullPath(ffmpeg)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};
  // FFREPORT would copy the command line (including the stream key) to disk.
  s.Environment.Remove("FFREPORT");
  string num(int n)=>n.ToString(CultureInfo.InvariantCulture);
  foreach(var arg in new[]{"-hide_banner","-loglevel","error","-nostats","-progress","pipe:2","-fflags","+genpts","-probesize","32768","-analyzeduration","0","-f","avi","-i","pipe:0","-map","0:v:0","-map","0:a:0","-c:v","libx264","-preset","ultrafast","-tune","zerolatency","-pix_fmt","yuv420p","-b:v",num(settings.VideoKbps)+"k","-maxrate",num(settings.VideoKbps)+"k","-bufsize",num(settings.VideoKbps*2)+"k","-g",num(settings.Fps*2),"-keyint_min",num(settings.Fps*2),"-c:a","aac","-b:a","128k","-ar","48000","-ac","2"})s.ArgumentList.Add(arg);if(uri.Scheme=="srt"){foreach(var item in new[]{"-f","mpegts","-mpegts_flags","+resend_headers","-muxdelay","0"})s.ArgumentList.Add(item);}else{foreach(var item in new[]{"-f","flv","-flvflags","no_duration_filesize"})s.ArgumentList.Add(item);}if(uri.Scheme=="rtmps"){s.ArgumentList.Add("-tls_verify");s.ArgumentList.Add("1");if(trust!=null){s.ArgumentList.Add("-cafile");s.ArgumentList.Add(trust);}}s.ArgumentList.Add(uri.AbsoluteUri);
  process=Process.Start(s)??throw new IOException("Could not start independent stream encoder");
  progressReader=Task.Run(async()=>{
   try{while(await process.StandardError.ReadLineAsync() is string line){
    if(line.StartsWith("frame=",StringComparison.Ordinal)&&int.TryParse(line[6..].Trim(),out int n)){Interlocked.Exchange(ref encoded,n);connected.TrySetResult(true);if(n>0)Volatile.Write(ref status,watch==null?"Encoder sending program frames":"Encoder reporting program frames");}
   }}catch{}finally{connected.TrySetResult(false);}
  });
  worker=FrameWriterWorker.Start(()=>{
   try{
    using var stdin=process.StandardInput.BaseStream;using var mux=new LiveAviMux(stdin,settings.Width,settings.Height,settings.Fps);
    Action<byte[],byte[]> write=mux.Write;
    foreach(var p in queue.GetConsumingEnumerable()){
     if(watch is not {} guard)write(p.Video,p.Audio);
     else if(!guard.WriteLive(p.Video,p.Audio,p.AppOnly,write))break;
    }
    watch?.ClosePicture(write);
   }catch{watch?.Fail(CaptureLoss.Writer);throw;}
  });
 }
 /// <summary>Pictures it would take now without refusing one.</summary>
 internal int Room=>queue.BoundedCapacity-queue.Count;
 public int Frames=>Volatile.Read(ref frames);public int EncodedFrames=>Volatile.Read(ref encoded);
 public bool Running=>Volatile.Read(ref closing)==0&&watch?.Open!=false&&!process.HasExited&&!worker.IsFaulted;
 public string Status=>watch?.Lost==true?"Stream interrupted. Check the receiver.":worker.IsFaulted||process.HasExited&&process.ExitCode!=0?"Stream encoder stopped or connection failed; endpoint not logged.":Volatile.Read(ref status);
 public void AddFrame(byte[] video,byte[] pcm)=>AddCapturedFrame(video,pcm,null);
 internal void AddCapturedFrame(byte[] video,byte[] pcm,byte[]? appOnly){
  if(!Running)throw new IOException("Stream encoder is not running");
  if(video.Length!=settings.FrameBytes||pcm.Length!=settings.PcmBytes||appOnly!=null&&appOnly.Length!=settings.PcmBytes)throw new InvalidDataException("Stream frame format mismatch");
  var packet=new Packet(video,pcm,appOnly);
  bool added=watch is {} guard?guard.Offer(()=>queue.TryAdd(packet)):queue.TryAdd(packet);
  if(!added)throw new IOException("Stream could not keep up. Lower quality or check connection.");
  Interlocked.Increment(ref frames);
 }
 public async Task FinishAsync(){
  if(Interlocked.Exchange(ref closing,1)!=0){
   if(watch!=null&&watch.Receipt is not {Closed:true,Loss:CaptureLoss.None})
    throw new IOException("Stream finalization unconfirmed. Check the receiver.");
   return;
  }
  watch?.Finish();queue.CompleteAdding();
  try{
   await worker.WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
   await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
   await progressReader.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
   if(process.ExitCode!=0||EncodedFrames==0)throw new IOException("Stream did not finish successfully; endpoint not logged.");
   watch?.Closed();
   if(watch?.Lost==true)throw new IOException("Stream interrupted. Check the receiver.");
   Volatile.Write(ref status,"Stream ended");
  }catch{watch?.Fail(CaptureLoss.Writer);Abort();throw;}finally{Dispose();}
 }
 public void Abort(){Interlocked.Exchange(ref closing,1);watch?.Cancel();try{queue.CompleteAdding();}catch{}try{if(!process.HasExited)process.Kill(true);}catch{}}
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;Abort();_=Task.WhenAll(worker,progressReader).ContinueWith(_=>{queue.Dispose();process.Dispose();},TaskScheduler.Default);}
}
