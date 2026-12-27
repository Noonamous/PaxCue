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
 public static string? Find(string projectRoot){
  try{
   var local=Path.Combine(projectRoot,"Tools","External");
   if(Directory.Exists(local))foreach(var version in Directory.EnumerateDirectories(local,"FFmpeg-*").OrderByDescending(x=>x))foreach(var build in Directory.EnumerateDirectories(version,"ffmpeg-*")){
    var path=Path.Combine(build,"bin",ExternalTool.FileName("ffmpeg"));if(File.Exists(path))return path;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return ExternalTool.Find("ffmpeg");
 }
}
// Separate external CLI process. No credentials are persisted, printed, or
// copied into diagnostics. Bounded queue never blocks the operator thread.
public sealed class RtmpStream:IDisposable{
 sealed record Packet(byte[] Video,byte[] Audio);
 readonly Process process;readonly BlockingCollection<Packet> queue=new(8);readonly Task worker;readonly Task progressReader;
 readonly StreamSettings settings;int frames,encoded,closing,disposed;string status="Connecting / waiting for encoder progress";
 public RtmpStream(string ffmpeg,string endpoint,StreamSettings settings){
  if(!settings.Valid)throw new ArgumentException("Invalid stream settings");
  var uri=StreamEndpoint.Parse(endpoint);
  if(!ExternalTool.Is(ffmpeg,"ffmpeg")||!File.Exists(ffmpeg))throw new FileNotFoundException("Choose an installed standalone "+ExternalTool.FileName("ffmpeg"));
  this.settings=settings;
  var s=new ProcessStartInfo(Path.GetFullPath(ffmpeg)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};
  string num(int n)=>n.ToString(CultureInfo.InvariantCulture);
  foreach(var arg in new[]{"-hide_banner","-loglevel","error","-nostats","-progress","pipe:2","-fflags","+genpts","-probesize","32768","-analyzeduration","0","-f","avi","-i","pipe:0","-map","0:v:0","-map","0:a:0","-c:v","libx264","-preset","ultrafast","-tune","zerolatency","-pix_fmt","yuv420p","-b:v",num(settings.VideoKbps)+"k","-maxrate",num(settings.VideoKbps)+"k","-bufsize",num(settings.VideoKbps*2)+"k","-g",num(settings.Fps*2),"-keyint_min",num(settings.Fps*2),"-c:a","aac","-b:a","128k","-ar","48000","-ac","2"})s.ArgumentList.Add(arg);if(uri.Scheme=="srt"){foreach(var item in new[]{"-f","mpegts","-mpegts_flags","+resend_headers","-muxdelay","0"})s.ArgumentList.Add(item);}else{foreach(var item in new[]{"-f","flv","-flvflags","no_duration_filesize"})s.ArgumentList.Add(item);}if(uri.Scheme=="rtmps"){s.ArgumentList.Add("-tls_verify");s.ArgumentList.Add("1");}s.ArgumentList.Add(uri.AbsoluteUri);
  process=Process.Start(s)??throw new IOException("Could not start independent stream encoder");
  progressReader=Task.Run(async()=>{
   try{while(await process.StandardError.ReadLineAsync() is string line){
    if(line.StartsWith("frame=",StringComparison.Ordinal)&&int.TryParse(line[6..].Trim(),out int n)){Interlocked.Exchange(ref encoded,n);if(n>0)Volatile.Write(ref status,"Encoder sending program frames");}
   }}catch{} 
  });
  worker=FrameWriterWorker.Start(()=>{
   using var stdin=process.StandardInput.BaseStream;using var mux=new LiveAviMux(stdin,settings.Width,settings.Height,settings.Fps);
   foreach(var p in queue.GetConsumingEnumerable())mux.Write(p.Video,p.Audio);
  });
 }
 public int Frames=>Volatile.Read(ref frames);public int EncodedFrames=>Volatile.Read(ref encoded);
 public bool Running=>Volatile.Read(ref closing)==0&&!process.HasExited&&!worker.IsFaulted;
 public string Status=>worker.IsFaulted||process.HasExited&&process.ExitCode!=0?"Stream encoder stopped or connection failed; endpoint not logged.":Volatile.Read(ref status);
 public void AddFrame(byte[] video,byte[] pcm){
  if(!Running)throw new IOException("Stream encoder is not running");
  if(video.Length!=settings.FrameBytes||pcm.Length!=settings.PcmBytes)throw new InvalidDataException("Stream frame format mismatch");
  if(!queue.TryAdd(new(video,pcm)))throw new IOException("Stream could not keep up. Lower quality or check connection.");
  Interlocked.Increment(ref frames);
 }
 public async Task FinishAsync(){
  if(Interlocked.Exchange(ref closing,1)!=0)return;queue.CompleteAdding();
  try{
   await worker.WaitAsync(TimeSpan.FromSeconds(8));await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8));await progressReader.WaitAsync(TimeSpan.FromSeconds(2));
   if(process.ExitCode!=0||EncodedFrames==0)throw new IOException("Stream did not finish successfully; endpoint not logged.");
   Volatile.Write(ref status,"Stream ended");
  }catch{Abort();throw;}finally{Dispose();}
 }
 public void Abort(){Interlocked.Exchange(ref closing,1);try{queue.CompleteAdding();}catch{}try{if(!process.HasExited)process.Kill(true);}catch{}}
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;Abort();_=Task.WhenAll(worker,progressReader).ContinueWith(_=>{queue.Dispose();process.Dispose();},TaskScheduler.Default);}
}
