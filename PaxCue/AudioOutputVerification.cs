using System.Diagnostics;
using System.IO;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyDirectAudioOutput(){
  var ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));if(ffmpeg==null)return "optional direct audio decoder unavailable";
  var helper=AppPlaces.Helper("RenderAudio");if(!File.Exists(helper))throw new FileNotFoundException("WASAPI helper missing");
  string tone=Path.Combine(VerificationFiles.Folder,"direct-output-tone.wav");
  var si=new ProcessStartInfo(ffmpeg){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var a in new[]{"-hide_banner","-loglevel","error","-y","-f","lavfi","-i","sine=frequency=350:sample_rate=48000:duration=3","-ac","2","-c:a","pcm_s16le",tone})si.ArgumentList.Add(a);
  using(var p=Process.Start(si)??throw new IOException("Synthetic tone generation failed")){var err=p.StandardError.ReadToEndAsync();await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8));if(p.ExitCode!=0)throw new IOException(await err);}
  var route=new DirectRouteSettings(ffmpeg,helper,new RenderEndpoint("Synthetic discard","none"),true);
  using(var test=new DirectAudioRoute()){
   test.Start(route,tone,.5,1.3,.5,false);
   for(int i=0;i<100&&!test.Status.Contains("completed")&&!test.Status.Contains("failed");i++)await Task.Delay(50);
   if(!test.Status.Contains("completed")||test.Frames<37500||test.Frames>39500||test.Peak<400||test.Peak>2200)throw new InvalidDataException("Synthetic routed PCM decode/trim/gain failed: "+test.Status+" frames "+test.Frames+" peak "+test.Peak);
   test.Start(route,tone,0,2,.5,false,2);for(int i=0;i<120&&!test.Status.Contains("completed")&&!test.Status.Contains("failed");i++)await Task.Delay(50);
   if(!test.Status.Contains("completed")||test.Frames<46000||test.Frames>50000||test.Peak<400)throw new InvalidDataException("Double speed on the chosen output: "+test.Status+" frames "+test.Frames+" peak "+test.Peak);
   test.Start(route,tone,0,.25,1,true);for(int i=0;i<100&&!test.Status.Contains("completed")&&!test.Status.Contains("failed");i++)await Task.Delay(50);
   if(test.Frames<11500||test.Peak!=0)throw new InvalidDataException("Actual routed mute not applied to PCM");
  }
  media.ConfigureDirectOutput(route);
  try{
   media.PlayAudio(tone,new MediaProfile(tone,0,2,false,1,false));for(int i=0;i<100&&(!media.AudioReady||media.RouteStats.Packets<2);i++)await Task.Delay(35);
   if(!media.AudioReady||media.ActualGain(true,null)?.Muted!=true||media.RouteStats.Packets<2)throw new InvalidOperationException("Dedicated route did not mute WPF playback or pump packets");
   media.ToggleSingle(true,null);if(media.AudioPlaying||!media.DirectRouteStatus.Contains("idle"))throw new InvalidOperationException("Pause did not stop selected output");
   media.SeekSingle(true,null,.8);if(!media.DirectRouteStatus.Contains("idle"))throw new InvalidOperationException("Paused seek restarted audio");
   media.ToggleSingle(true,null);for(int i=0;i<80&&media.RouteStats.Packets<2;i++)await Task.Delay(35);
   if(!media.AudioPlaying||media.RouteStats.Packets<2||media.ActualGain(true,null)?.Muted!=true)throw new InvalidOperationException("Resume did not restart selected route");
   media.PlayAudio(tone,new MediaProfile(tone,0,3,false,1,false),Guid.NewGuid(),.8);for(int i=0;i<80&&media.RouteStats.Packets<2;i++)await Task.Delay(35);
   if(media.TailCount!=1||media.RouteStats.Packets<2)throw new InvalidOperationException("Crossfade on the chosen output did not keep both songs");for(int i=0;i<80&&media.TailCount>0;i++){media.Tick();await Task.Delay(35);}
   if(media.TailCount!=0||!media.AudioPlaying||!media.DirectRouteStatus.Contains("active"))throw new InvalidOperationException("Crossfade on the chosen output did not finish: "+media.DirectRouteStatus);
  }finally{media.StopAudio();media.ConfigureDirectOutput(null);}
  return "selected direct audio route: actual FFmpeg PCM trim/gain/mute and paced discard sink, WPF duplicate mute pause/seek/resume, double speed and crossfade verified; no physical render endpoint activated";
 }
}
