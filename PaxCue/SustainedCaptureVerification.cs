using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // The fixture is 8 kHz mono s16le. Only the scheduled [12,17) mute is exempt.
 // Do not move its edges with a delayed command or round the gap to audio blocks.
 const int SustainedRate=8000;
 static List<(int Start,int End)> UnplannedSilence(byte[] pcm){
  var gaps=new List<(int Start,int End)>();
  int count=pcm.Length/2,start=-1;
  for(int i=0;i<=count;i++){
   if(i<count&&(i<12*SustainedRate||i>=17*SustainedRate)&&
      Math.Abs((int)System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i*2,2)))<=8){
    if(start<0)start=i;
    continue;
   }
   if(start>=0&&i-start>=SustainedRate/2)gaps.Add((start,i));
   start=-1;
  }
  return gaps;
 }
 // Pure boundary cases for --guard. No playback, encoder or clock.
 static void VerifySustainedIntervals(){
  const int mute=12*SustainedRate,release=17*SustainedRate,end=22*SustainedRate,half=SustainedRate/2;
  var pcm=new byte[2*end];
  void gap(int from,int to,short level,params (int Start,int End)[] expected){
   Array.Fill(pcm,(byte)1);
   for(int i=from;i<to;i++)
    System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(2*i,2),level);
   if(!UnplannedSilence(pcm).SequenceEqual(expected))
    throw new InvalidDataException($"Unexpected sustained silence result for [{from},{to}) at {level}");
  }
  gap(mute,release,0);
  gap(0,end,0,(0,mute),(release,end));
  gap(0,half-1,0);
  gap(13,13+half,8,(13,13+half));
  gap(0,half,9);
  gap(0,half,short.MinValue);
  gap(mute-half,release+half,-8,(mute-half,mute),(release,release+half));
  gap(mute-half+1,release+half-1,0);
  gap(end-half,end,0,(end-half,end));
 }
 async Task<string> VerifySustainedCapture(){
#if !MAC
  if(verify){
   var workers=App.CaptureWorkers;
   string receipt=$"Startup floor verified: {workers.Ready}. {workers.Detail}";
   File.WriteAllLines(Path.Combine(VerificationFiles.Folder,"sustained-workers.txt"),
    [receipt,$".NET {Environment.Version}, processors {Environment.ProcessorCount}",Environment.ProcessPath??"",
     typeof(object).Assembly.Location,typeof(System.Windows.Application).Assembly.Location]);
   if(!workers.Ready)throw new InvalidOperationException(receipt);
  }
#endif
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
#if !MAC
  Must(ContentHome!=AppPlaces.Home&&!File.Exists(EncoderFile),"sustained check requires an isolated encoder preference");
  var choice=CurrentEncoder();
  Must(choice.Available&&choice.Digest==null&&choice.Path.Equals(ffmpeg,StringComparison.OrdinalIgnoreCase),
      "external encoder discovery must require an operator check");
  var checkedFile=await StreamingEncoder.CheckAsync(choice,default);
  Must(checkedFile.Outputs.Contains("rtmp"),"external encoder must support RTMP loopback");
  StreamingEncoder.Remember(EncoderFile,checkedFile);
  var saved=CurrentEncoder();
  Must(saved.Digest==checkedFile.Digest&&saved.Source==StreamingEncoder.Saved,"load the checked external encoder");
#endif
  var scratch=Path.Combine(ContentHome,"Sustained-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(scratch);
  var streamFile=Path.Combine(scratch,"sustained-stream.flv");var recordFile=Path.Combine(scratch,"sustained-recording.mp4");
  var oldGain=audioInput.Gain;bool oldMute=audioInput.Muted;
  var oldQuality=(captureWidth,captureHeight,captureFps);
  bool live=Environment.GetCommandLineArgs().Contains("--sustained-live"); // Its first picture can take longer than the receiver would wait otherwise.
  using var receiver=Process.Start(Info(ffmpeg,"-hide_banner","-loglevel","error","-y","-listen","1","-timeout",live?"20":"8","-i",url,"-map","0:v:0","-map","0:a:0","-c","copy","-f","flv",streamFile))??throw new IOException("Sustained loopback receiver did not start");
  var errors=receiver.StandardError.ReadToEndAsync();var output=receiver.StandardOutput.ReadToEndAsync();
  const int seconds=22,fps=15;
  // The stop is planned for one fixed moment. Both routes must then stand between 22 s and the 331st picture, 22 1/15 s, on their own clocks. Later or earlier is a failed run.
  const double planned=seconds+.005;
  void color(string hex)=>engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic sustained frame",[],hex)));
  var timing=new CaptureTiming(this,fps);
  Exception? incident=null;
  rehearsalTiming=timing;var paired=pairedConnect;
  try{
   audioInput.Start(ffmpeg,null,true);audioInputArmed=true;audioInput.Gain=.8;audioInput.Muted=false;
   for(int i=0;i<60&&!audioInput.Ready;i++)await Task.Delay(50);
   if(!InputAudioAvailable)throw new InvalidOperationException("Synthetic input unavailable");
   await Task.Delay(500);if(receiver.HasExited)throw new IOException("Sustained loopback receiver failed");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name));if(engine.State.AudienceBlack)engine.Blackout();color("#FF0000");
#if !MAC
   if(live)await LiveUnderCapture();
#endif
   var target=new CaptureChoice(null,false,"Synthetic loopback program");
   captureWidth=640;captureHeight=360;captureFps=fps;
   lastRecordStop=lastStreamStop=null;
   // Asked for together, as one slide does it: both begin at one time, and only once the recorder's helper has its file open.
   var together=new CaptureStart();pairedConnect=TimeSpan.FromSeconds(15);var opening=Stopwatch.StartNew(); // A slow computer may take longer than an operator should wait for the recording. That limit is tried with made-up senders.
#if MAC
   StartStreaming(ffmpeg,url,target,new StreamSettings(640,360,fps,800),false,true,together:together);
#else
   StartStreaming(saved.Path,url,target,new StreamSettings(640,360,fps,800),false,true,encoderDigest:saved.Digest,together:together);
#endif
   BeginRecording(recordFile,false,true,target,together:together);
   while((streamOpening||recordingOpening)&&opening.Elapsed<CaptureStart.Limit)await Task.Delay(15);
   if(liveStream==null)throw new InvalidOperationException("Synthetic actual streaming start failed.");
   var sender=liveStream;
   if(recorder==null||recordingInputFeed==null||streamInputFeed==null)throw new InvalidOperationException("Capture did not subscribe to both synthetic feeds");
   var writer=recorder;
   long boundary=recordingWatch!.Started;
   if(streamWatch!.Started!=boundary||!together.Moment.IsCompletedSuccessfully||together.Moment.Result!=boundary)throw new InvalidOperationException("The recording and the stream did not start at one time");
   CaptureWatch recordGuard=recordingWatch!,streamGuard=streamWatch!; // Kept, because the desk lets go of them with the route.
   // The check counts from that same time.
   double sinceStart()=>(Stopwatch.GetTimestamp()-boundary)/(double)Stopwatch.Frequency;
   var duration=Stopwatch.StartNew();bool switched=false,blacked=false,restored=false,releaseBlocked=false;
   timing.Schedule=duration;timing.Mark("scheduled");
   while(sinceStart()<planned){
    // Read completion from the existing task at frame boundaries. Adding a
    // separate timer or continuation would change what we are trying to measure.
    var wait=Task.Delay(Math.Clamp((int)Math.Ceiling((planned-sinceStart())*1000),1,100));timing.Waiting=wait;timing.Mark("wait");
    await wait;
    timing.Mark("resume");timing.Waiting=null;
    if(liveStream==null||recorder==null){
     // Which route was lost first, and why: each guard keeps the time and the reason of its first loss. Written before anything is ended or waited for.
     string told(string name,CaptureReceipt r)=>FormattableString.Invariant($"{name}: first loss {r.Loss}{(r.Loss==CaptureLoss.None?"":FormattableString.Invariant($" at {(r.RequestedAt-boundary)/(double)Stopwatch.Frequency:F6} s"))}, {r.Accepted} pictures accepted, {r.Written} written, controls {r.Intent}");
     File.WriteAllLines(Path.Combine(VerificationFiles.Folder,"sustained-first-loss.txt"),[FormattableString.Invariant($"Seen at {sinceStart():F6} s from the common start. Recording {(recorder==null?"ended":"running")}, stream {(liveStream==null?"ended":"running")}"),told("Recording",recordGuard.Receipt),told("Stream",streamGuard.Receipt)]);
     throw new InvalidOperationException("Sustained actual capture stopped early: "+state.Text+" / "+streamStatus.Text);
    }
    double t=sinceStart();
    if(!switched&&t>=6&&t<12){timing.Mark("blue-request");color("#0000FF");timing.Mark("blue-return");switched=true;}
    if(!blacked&&t>=12){
     timing.Mark("protect-request");
     // Flush the input first, before the synchronous blackout draw can fail.
     audioInput.Muted=true;timing.Mark("manual-mute");
     if(!engine.State.AudienceBlack)engine.Blackout();
     timing.Mark("black-return");
     engine.Execute(new CueAction(ActionKind.UnmuteInput));
     if(!audioInput.Muted)throw new InvalidOperationException("Slide lifted a manual input mute");
     timing.Hold.Begin(sinceStart(),switched,engine.State.AudienceBlack,audioInput.OperatorMuted);
     timing.Mark("protected");blacked=true;
    }
    if(!restored&&!releaseBlocked&&t>=17){
     timing.Mark("release-request");
     if(!timing.Hold.TryRelease(sinceStart(),seconds,engine.State.AudienceBlack,audioInput.OperatorMuted)){
      // Stay protected through finalization. Still run the original decoded
      // checks so the fixed-window failure and both clips remain reviewable.
      timing.Mark("release-blocked");releaseBlocked=true;continue;
     }
     // Prepare the next synthetic picture under black. Release input only after
     // the new picture has been selected and the blackout has cleared.
     color("#00FF00");
     if(engine.State.AudienceBlack)engine.Blackout();
     if(engine.State.AudienceBlack)throw new InvalidOperationException("Blackout did not release");
     audioInput.Muted=false;timing.Mark("manual-release");
     timing.Mark("restored");restored=true;
    }
   }
   // Snapshot one stop instant and both pre-stop counts before either route renders.
   long stopAt=Stopwatch.GetTimestamp();double asked=(stopAt-boundary)/(double)Stopwatch.Frequency;
   timing.Mark("stop-request",boundary:stopAt);
   EndRecording(stopAt);EndStreaming(stopAt);
   var localStop=lastRecordStop;var streamStop=lastStreamStop;
   var submittedLocal=writer.Frames;var submittedStream=sender.Frames;
   void keep(int? received=null,int? recorded=null)=>File.WriteAllLines(Path.Combine(VerificationFiles.Folder,"sustained-stop.txt"),
    [FormattableString.Invariant($"Planned stop {planned:F3} s, asked at {asked:F6} s on the clock of the check, boundary {stopAt} at {Stopwatch.Frequency} Hz"),CaptureStopTests.Line("received stream",streamStop,received),CaptureStopTests.Line("recording",localStop,recorded)]);
   keep();
   string beneath="";
#if !MAC
   if(live)beneath=LiveBeneath(); // Here, so that its numbers hold for the capture alone.
#endif
   var finalized=await Task.WhenAll(recordingFinalize,streamFinalize).WaitAsync(TimeSpan.FromSeconds(45));
   timing.Mark("finalized",encoded:sender.EncodedFrames);
   if(finalized.Any(ok=>!ok))throw new IOException("Capture finalization failed. "+state.Text+" / "+streamStatus.Text);
   if(streamEnding||recordingEnding||submittedLocal<seconds*fps-12||submittedStream<seconds*fps-12||!File.Exists(recordFile))throw new InvalidOperationException("Sustained capture frame count/finalization check failed");
   await receiver.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12));if(!File.Exists(streamFile))throw new IOException("Sustained receiver has no recording.");
   int videoCount(string json){using var parsed=JsonDocument.Parse(json);var tracks=parsed.RootElement.GetProperty("streams").EnumerateArray().ToArray();var v=tracks.Single(t=>t.GetProperty("codec_name").GetString()=="h264");if(v.GetProperty("width").GetInt32()!=640||v.GetProperty("height").GetInt32()!=360||!tracks.Any(t=>t.GetProperty("codec_name").GetString()=="aac"))throw new InvalidDataException("Sustained decoded format mismatch");return int.Parse(v.GetProperty("nb_read_frames").GetString()!);}
   int remote=videoCount(await Run(ffprobe,"-v","error","-count_frames","-show_entries","stream=codec_name,width,height,nb_read_frames","-of","json",streamFile));
   int local=videoCount(await Run(ffprobe,"-v","error","-count_frames","-show_entries","stream=codec_name,width,height,nb_read_frames","-of","json",recordFile));
   keep(remote,local);
   if(remote<seconds*fps-12||local<seconds*fps-12||Math.Abs(remote-local)>12)throw new InvalidDataException("Sustained decoded frame count mismatch");
   // Probe the actual audio decoded from both files. An AAC header alone is not proof of audio.
   var measurements=new List<string>();var failures=new List<string>();
   failures.AddRange(CaptureStopTests.Faults("received stream",streamStop,seconds*fps,remote));
   failures.AddRange(CaptureStopTests.Faults("recording",localStop,seconds*fps,local));
#if !MAC
   failures.AddRange(CaptureStopTests.Delivery("received stream",streamStop,lastStream,stopAt,seconds*fps,submittedStream,sender.EncodedFrames));
   failures.AddRange(CaptureStopTests.Delivery("recording",localStop,lastRecording,stopAt,seconds*fps,submittedLocal));
#endif
   foreach(var (file,count) in new[]{(streamFile,remote),(recordFile,local)}){
    string pcm=Path.ChangeExtension(file,"pcm"),name=Path.GetFileName(file);
    try{await Run(ffmpeg,"-v","error","-n","-i",file,"-map","0:a:0","-ar","8000","-ac","1","-f","s16le",pcm);}
    catch(InvalidDataException ex){failures.Add($"{name}: audio probe failed. {ex.Message}");continue;}
    var samples=File.ReadAllBytes(pcm);double decoded=samples.Length/(2d*SustainedRate);
    if(Math.Abs(decoded-(double)count/fps)>.4)failures.Add($"{name}: audio and video lengths diverged ({decoded:F3}s vs {count} frames)");
    foreach(var (start,end) in UnplannedSilence(samples))
     failures.Add(FormattableString.Invariant($"{name}: unplanned silence [{start/(double)SustainedRate:F6},{end/(double)SustainedRate:F6})s, samples [{start},{end}), outside scheduled mute [12,17)s"));
    if(samples.Length%2!=0||decoded<21){
     failures.Add($"{name}: incomplete PCM ({samples.Length} bytes), expected complete samples through 21s");
     continue;
    }
    int peak(int start,int length){
     int value=0;for(int pos=start*16000;pos<(start+length)*16000;pos+=2)value=Math.Max(value,Math.Abs((int)BitConverter.ToInt16(samples,pos)));
     return value;
    }
    int before=peak(5,3),muted=peak(13,3),released=peak(18,3);
    if(before<300||released<300||muted>8)failures.Add($"{name}: PCM peaks [5,8)s={before}, [13,16)s muted={muted}, [18,21)s={released} (require >=300 / <=8 / >=300)");
    measurements.Add($"{Path.GetExtension(file)} {decoded:F3}s, PCM peaks {before}/{muted}/{released}");
   }
   // Probe decoded center pixels in both captures before, during and after blackout.
   foreach(var file in new[]{streamFile,recordFile})foreach(var (at,expected,r,g,b) in new[]{(2,"red",255,0,0),(8,"blue",0,0,255),(14,"black",0,0,0),(19,"green",0,255,0)}){
    string label=$"{Path.GetFileName(file)} at {at}s: expected {expected} RGB({r},{g},{b})";
    var rgb=Path.Combine(scratch,"sustained-sample.rgb");
    try{await Run(ffmpeg,"-v","error","-y","-ss",at.ToString(System.Globalization.CultureInfo.InvariantCulture),"-i",file,"-map","0:v:0","-frames:v","1","-pix_fmt","rgb24","-f","rawvideo",rgb);}
    catch(InvalidDataException ex){failures.Add($"{label}, video probe failed. {ex.Message}");continue;}
    byte[] pixels=File.ReadAllBytes(rgb);int center=(180*640+320)*3;
    if(pixels.Length<640*360*3)failures.Add($"{label}, incomplete frame ({pixels.Length} bytes)");
    else if(Math.Abs(pixels[center]-r)>45||Math.Abs(pixels[center+1]-g)>45||Math.Abs(pixels[center+2]-b)>45)
     failures.Add($"{label}, got RGB({pixels[center]},{pixels[center+1]},{pixels[center+2]})");
   }
   if(!restored){
    failures.Insert(0,"Synthetic release blocked by incomplete protection");
    throw new InvalidOperationException(string.Join(Environment.NewLine,failures));
   }
   if(failures.Count>0)throw new InvalidDataException(string.Join(Environment.NewLine,failures));
   return $"22-second simultaneous WPF program recording and RTMP loopback with an external encoder: {local} decoded local / {remote} decoded received H.264 frames, AAC before/muted/released ({string.Join(", ",measurements)}), red/blue/blackout/green transitions, both finalizations confirmed. No physical audio or external endpoint"+beneath;
  }catch(Exception error){
   incident=error;timing.Mark("failure");throw;
  }finally{
   rehearsalTiming=null;pairedConnect=paired;
   try{
    // Stop both senders before yielding for local file finalization.
    try{AbortStream();}finally{try{StopRecording();}finally{StopAudioInput();}}
    await recordingFinalize;audioInput.Muted=oldMute;audioInput.Gain=oldGain;
    if(!receiver.HasExited)try{receiver.Kill(true);}catch{}
    (captureWidth,captureHeight,captureFps)=oldQuality;engine.Take(0);
   }finally{
    try{timing.Save(scratch);}
    catch(Exception error) when(incident!=null){incident.Data["Capture trace unavailable"]=error.GetType().Name;}
   }
  }
 }
}
