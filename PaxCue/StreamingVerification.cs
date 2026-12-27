using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyRtmp(){
  string? ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));
  if(ffmpeg==null)return "optional FFmpeg unavailable (RTMP transport not exercised)";
  string ffprobe=Path.Combine(Path.GetDirectoryName(ffmpeg)!,ExternalTool.FileName("ffprobe"));
  if(!File.Exists(ffprobe))return "optional FFprobe unavailable (RTMP transport not exercised)";
  ProcessStartInfo info(string exe,params string[] args){var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};foreach(var a in args)start.ArgumentList.Add(a);return start;}
  async Task<string> run(string exe,params string[] args){
   using var p=Process.Start(info(exe,args))??throw new IOException("Could not start synthetic transport probe");var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
   try{await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));if(p.ExitCode!=0)throw new IOException((await errors).Trim());return await output;}finally{if(!p.HasExited)try{p.Kill(true);}catch{}}
  }
  int port;var reserve=new TcpListener(IPAddress.Loopback,0);reserve.Start();port=((IPEndPoint)reserve.LocalEndpoint).Port;reserve.Stop();
  string url=$"rtmp://127.0.0.1:{port}/live/synthetic-verification";
  var resultPath=Path.Combine(VerificationFiles.Folder,"rtmp-received.flv");
  using var receiver=Process.Start(info(ffmpeg,"-hide_banner","-loglevel","error","-y","-listen","1","-timeout","8","-i",url,"-map","0:v:0","-map","0:a:0","-c","copy","-f","flv",resultPath))??throw new IOException("Cannot start loopback receiver");
  var receiverErr=receiver.StandardError.ReadToEndAsync();var receiverOut=receiver.StandardOutput.ReadToEndAsync();
  try{
   // FFmpeg's documented listen mode uses the host from the RTMP URI as
   // the TCP listen host; explicitly use only 127.0.0.1. Some Windows
   // sandbox profiles deny the OS-wide TCP listener inventory.
   await Task.Delay(500);
   if(receiver.HasExited)throw new IOException("Loopback RTMP receiver failed: "+await receiverErr);
   var settings=new StreamSettings(640,360,15,800);
   using(var sender=new RtmpStream(ffmpeg,url,settings)){
    var red=new Surface();red.Preview(new Scene("Red",[],"#FF0000"));var blue=new Surface();blue.Preview(new Scene("Blue",[],"#0000FF"));
    var first=CaptureFrame(red,640,360);var last=CaptureFrame(blue,640,360);int samples=settings.PcmBytes/4;
    for(int f=0;f<45;f++){
     var audio=new byte[settings.PcmBytes];for(int i=0;i<samples;i++){short value=(short)(2500*Math.Sin(2*Math.PI*330*(f*samples+i)/48000));BitConverter.TryWriteBytes(audio.AsSpan(i*4,2),value);BitConverter.TryWriteBytes(audio.AsSpan(i*4+2,2),value);}
     sender.AddFrame(f<22?first:last,audio);await Task.Delay(67);
    }
    await sender.FinishAsync();if(sender.EncodedFrames<40)throw new InvalidOperationException("RTMP encoder reported insufficient frames");
   }
   await receiver.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12));if(!File.Exists(resultPath)||new FileInfo(resultPath).Length<1000)throw new IOException("RTMP receiver did not retain stream: "+await receiverErr);
   var probe=await run(ffprobe,"-v","error","-show_entries","stream=codec_name,width,height,sample_rate,channels","-of","json",resultPath);
   using var parsed=JsonDocument.Parse(probe);var tracks=parsed.RootElement.GetProperty("streams").EnumerateArray().ToArray();
   if(!tracks.Any(x=>x.GetProperty("codec_name").GetString()=="h264"&&x.GetProperty("width").GetInt32()==640&&x.GetProperty("height").GetInt32()==360)||!tracks.Any(x=>x.GetProperty("codec_name").GetString()=="aac"&&x.GetProperty("channels").GetInt32()==2&&x.GetProperty("sample_rate").GetString()=="48000"))throw new InvalidDataException("RTMP received stream codecs/dimensions invalid");
   var image=Path.Combine(VerificationFiles.Folder,"rtmp-first.rgb");await run(ffmpeg,"-v","error","-y","-i",resultPath,"-map","0:v:0","-frames:v","1","-pix_fmt","rgb24","-f","rawvideo",image);
   var rgb=File.ReadAllBytes(image);int center=(180*640+320)*3;if(rgb.Length<640*360*3||rgb[center]<200||rgb[center+1]>40||rgb[center+2]>40)throw new InvalidDataException("RTMP received first red program frame incorrect");
   var audioPath=Path.Combine(VerificationFiles.Folder,"rtmp-received.pcm");await run(ffmpeg,"-v","error","-y","-i",resultPath,"-map","0:a:0","-c:a","pcm_s16le","-f","s16le",audioPath);
   byte[] pcm=File.ReadAllBytes(audioPath);if(pcm.Length<48000*4*2||!Enumerable.Range(0,pcm.Length/2).Take(48000).Any(i=>Math.Abs((int)BitConverter.ToInt16(pcm,i*2))>100))throw new InvalidDataException("RTMP received AAC audio missing or silent");
   return "actual H.264/AAC RTMP sent to loopback receiver, decoded red program pixels and synthetic stereo PCM verified; no external service contacted";
  }finally{if(!receiver.HasExited)try{receiver.Kill(true);}catch{}}
 }
}
