using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifySustainedCapture(){
  var ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));
  if(ffmpeg==null)return "sustained loopback skipped (optional FFmpeg absent)";
  var ffprobe=Path.Combine(Path.GetDirectoryName(ffmpeg)!,ExternalTool.FileName("ffprobe"));if(!File.Exists(ffprobe))return "sustained loopback skipped (optional FFprobe absent)";
  ProcessStartInfo Info(string executable,params string[] arguments){var si=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var arg in arguments)si.ArgumentList.Add(arg);return si;}
  async Task<string> Run(string executable,params string[] arguments){
   using var child=Process.Start(Info(executable,arguments))??throw new IOException("Synthetic capture probe did not start");
   var stdout=child.StandardOutput.ReadToEndAsync();var stderr=child.StandardError.ReadToEndAsync();
   try{await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));if(child.ExitCode!=0)throw new InvalidDataException(await stderr);return await stdout;}finally{if(!child.HasExited)child.Kill(true);}
  }
  int port;using(var reserve=new TcpListener(IPAddress.Loopback,0)){reserve.Start();port=((IPEndPoint)reserve.LocalEndpoint).Port;reserve.Stop();}
  var url=$"rtmp://127.0.0.1:{port}/live/sustained-synthetic";
  if(!verify||audioInput.Running||recorder!=null||liveStream!=null)throw new InvalidOperationException("Sustained verification requires a fresh rehearsal");
  var scratch=Path.Combine(ContentHome,"Sustained-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(scratch);
  var streamFile=Path.Combine(scratch,"sustained-stream.flv");var recordFile=Path.Combine(scratch,"sustained-recording.mp4");
  var oldGain=audioInput.Gain;bool oldMute=audioInput.Muted;
  var oldQuality=(captureWidth,captureHeight,captureFps);
  using var receiver=Process.Start(Info(ffmpeg,"-hide_banner","-loglevel","error","-y","-listen","1","-timeout","8","-i",url,"-map","0:v:0","-map","0:a:0","-c","copy","-f","flv",streamFile))??throw new IOException("Sustained loopback receiver did not start");
  var errors=receiver.StandardError.ReadToEndAsync();var output=receiver.StandardOutput.ReadToEndAsync();
  const int seconds=22,fps=15;
  void color(string hex)=>engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic sustained frame",[],hex)));
  try{
   audioInput.Start(ffmpeg,null,true);audioInputArmed=true;audioInput.Gain=.8;audioInput.Muted=false;
   for(int i=0;i<60&&!audioInput.Ready;i++)await Task.Delay(50);
   if(!InputAudioAvailable)throw new InvalidOperationException("Synthetic input unavailable");
   await Task.Delay(500);if(receiver.HasExited)throw new IOException("Sustained loopback receiver failed");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name));if(engine.State.AudienceBlack)engine.Blackout();color("#FF0000");
   var target=new CaptureChoice(null,false,"Synthetic loopback program");
   StartStreaming(ffmpeg,url,target,new StreamSettings(640,360,fps,800),false,true);
   if(liveStream==null)throw new InvalidOperationException("Synthetic actual streaming start failed.");
   var sender=liveStream;
   captureWidth=640;captureHeight=360;captureFps=fps;
   BeginRecording(recordFile,false,true,target);
   if(recorder==null||recordingInputFeed==null||streamInputFeed==null)throw new InvalidOperationException("Capture did not subscribe to both synthetic feeds");
   var duration=Stopwatch.StartNew();bool switched=false,blacked=false,restored=false;
   while(duration.Elapsed.TotalSeconds<seconds){
    await Task.Delay(100);
    if(liveStream==null||recorder==null)throw new InvalidOperationException("Sustained actual capture stopped early: "+state.Text+" / "+streamStatus.Text);
    double t=duration.Elapsed.TotalSeconds;
    if(!switched&&t>=6){color("#0000FF");switched=true;}
    if(!blacked&&t>=12){
     engine.Blackout();audioInput.Muted=true;
     engine.Execute(new CueAction(ActionKind.UnmuteInput));
     if(!audioInput.Muted)throw new InvalidOperationException("Slide lifted a manual input mute");
     blacked=true;
    }
    if(!restored&&t>=17){audioInput.Muted=false;engine.Blackout();color("#00FF00");restored=true;}
   }
   var submittedLocal=recorder.Frames;var submittedStream=sender.Frames;
   StopRecording();StopStreaming();
   var finalized=await Task.WhenAll(recordingFinalize,streamFinalize).WaitAsync(TimeSpan.FromSeconds(45));
   if(finalized.Any(ok=>!ok))throw new IOException("Capture finalization failed. "+state.Text+" / "+streamStatus.Text);
   if(streamEnding||recordingEnding||submittedLocal<seconds*fps-12||submittedStream<seconds*fps-12||!File.Exists(recordFile))throw new InvalidOperationException("Sustained capture frame count/finalization check failed");
   await receiver.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12));if(!File.Exists(streamFile))throw new IOException("Sustained receiver has no recording.");
   int videoCount(string json){using var parsed=JsonDocument.Parse(json);var tracks=parsed.RootElement.GetProperty("streams").EnumerateArray().ToArray();var v=tracks.Single(t=>t.GetProperty("codec_name").GetString()=="h264");if(v.GetProperty("width").GetInt32()!=640||v.GetProperty("height").GetInt32()!=360||!tracks.Any(t=>t.GetProperty("codec_name").GetString()=="aac"))throw new InvalidDataException("Sustained decoded format mismatch");return int.Parse(v.GetProperty("nb_read_frames").GetString()!);}
   int remote=videoCount(await Run(ffprobe,"-v","error","-count_frames","-show_entries","stream=codec_name,width,height,nb_read_frames","-of","json",streamFile));
   int local=videoCount(await Run(ffprobe,"-v","error","-count_frames","-show_entries","stream=codec_name,width,height,nb_read_frames","-of","json",recordFile));
   if(remote<seconds*fps-12||local<seconds*fps-12||Math.Abs(remote-local)>12)throw new InvalidDataException("Sustained decoded frame count mismatch");
   // Probe the actual audio decoded from both files. An AAC header alone is not proof of audio.
   var measurements=new List<string>();
   foreach(var (file,count) in new[]{(streamFile,remote),(recordFile,local)}){
    string pcm=Path.ChangeExtension(file,"pcm");
    await Run(ffmpeg,"-v","error","-n","-i",file,"-map","0:a:0","-ar","8000","-ac","1","-f","s16le",pcm);
    var samples=File.ReadAllBytes(pcm);double decoded=samples.Length/16000.0;
    if(Math.Abs(decoded-(double)count/fps)>.4)throw new InvalidDataException($"Audio and video lengths diverged ({decoded:F3}s vs {count} frames)");
    int peak(int start,int length){
     int value=0;for(int pos=start*16000;pos<(start+length)*16000;pos+=2)value=Math.Max(value,Math.Abs((int)BitConverter.ToInt16(samples,pos)));
     return value;
    }
    int before=peak(5,3),muted=peak(13,3),released=peak(18,3);
    if(before<300||released<300||muted>8)throw new InvalidDataException($"Synthetic sound or manual mute failed in {Path.GetExtension(file)} ({before}/{muted}/{released})");
    measurements.Add($"{Path.GetExtension(file)} {decoded:F3}s, PCM peaks {before}/{muted}/{released}");
   }
   // Probe decoded center pixels in both captures before, during and after blackout.
   foreach(var file in new[]{streamFile,recordFile})foreach(var (at,r,g,b) in new[]{(2,255,0,0),(8,0,0,255),(14,0,0,0),(19,0,255,0)}){
    var rgb=Path.Combine(scratch,"sustained-sample.rgb");await Run(ffmpeg,"-v","error","-y","-ss",at.ToString(System.Globalization.CultureInfo.InvariantCulture),"-i",file,"-map","0:v:0","-frames:v","1","-pix_fmt","rgb24","-f","rawvideo",rgb);
    byte[] pixels=File.ReadAllBytes(rgb);int center=(180*640+320)*3;if(pixels.Length<640*360*3||Math.Abs(pixels[center]-r)>45||Math.Abs(pixels[center+1]-g)>45||Math.Abs(pixels[center+2]-b)>45)throw new InvalidDataException("Sustained program frame color incorrect at "+at);
   }
   return $"22-second simultaneous actual WPF program recording and RTMP loopback: {local} decoded local / {remote} decoded received H.264 frames, AAC before/muted/released ({string.Join(", ",measurements)}), red/blue/blackout/green transitions, both finalizations confirmed. No physical audio or external endpoint";
  }finally{
   StopRecording();await recordingFinalize;AbortStream();StopAudioInput();audioInput.Muted=oldMute;audioInput.Gain=oldGain;
   if(!receiver.HasExited)try{receiver.Kill(true);}catch{}
   (captureWidth,captureHeight,captureFps)=oldQuality;engine.Take(0);
  }
 }
}
