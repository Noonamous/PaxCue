using System.IO;
using System.Diagnostics;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 static void VerifyCaptureMuteGate(){
  using var output=new PcmFanout();
  using var recording=output.Subscribe();using var streaming=output.Subscribe();
  var gate=new CaptureInputGate();
  static void check(bool ok,string what){if(!ok)throw new InvalidDataException("Input mute safety: "+what);}
  void send(long read)=>gate.Publish(output,read,[1,2,3,4,5,6,7,8]);
  void silent(PcmFanout.Feed feed,int bytes){
   check(feed.Active&&feed.Buffered==bytes&&feed.Pull(bytes).All(sample=>sample==0),"each subscriber receives silence");
  }
  long opened=gate.BeginRead();send(opened);
  check(recording.Pull(4).SequenceEqual(new byte[]{1,2,3,4})&&streaming.Buffered==8,"independent positions before mute");
  gate.SetManual(true,output);
  check(recording.Buffered==0&&streaming.Buffered==0,"mute flushes both a partial read and an untouched packet");
  gate.SetSlide(true,output);gate.SetSlide(false,output);
  check(gate.Manual&&gate.Muted,"slides cannot lift a manual mute");
  long held=gate.BeginRead();send(held);silent(recording,8);silent(streaming,8);
  send(held);gate.SetManual(false,output);
  check(!gate.Muted&&recording.Buffered==0&&streaming.Buffered==0,"unmute discards the prior interval");
  // Simulate reads that began before and during mute and completed after release.
  send(opened);send(held);silent(recording,16);silent(streaming,16);
  gate.SetSlide(true,output);gate.SetSlide(false,output);
  check(!gate.Muted,"slides can release their own mute within one scope");
  gate.SetSlide(true,output);gate.EndScope();gate.SetSlide(false,output);
  check(gate.Muted&&gate.Manual,"a different workspace or input cannot release an inherited mute");
 }
 void VerifyInputMuteFeedback(){
  // No device, stream, adapter, timer or waiting. Drive the same WPF events as the panel.
  using var input=new AudioInputBus();
  var status=ProductionStatus();
  var control=InputMuteControl(input,status);
  input.SetSlideMute(true);
  UpdateInputStatus(input,status);
  Must(status.Text.StartsWith(T("Muted by slide"),StringComparison.Ordinal)&&control.IsChecked==false,"slide mute displayed separately");
  control.IsChecked=true;
  var held=status.Text;
  Must(input.OperatorMuted&&input.Muted&&held.StartsWith(T("Input muted by operator"),StringComparison.Ordinal),"operator mute immediately displayed");
  input.SetSlideMute(false);
  UpdateInputStatus(input,status);
  Must(input.Muted&&control.IsChecked==true&&status.Text==held,"slide cannot clear or obscure manual mute");
  control.IsChecked=false;
  Must(!input.Muted&&!input.OperatorMuted&&!input.Running&&status.Text==T(input.Status),"manual release immediately displayed with input still off");
 }
 async Task<string> VerifyAudioInput(){
  VerifyCaptureMuteGate();
  VerifyInputMuteFeedback();
  string? ffmpeg=AudioInputBus.Tool();if(ffmpeg==null)return "input mute boundaries verified in memory; optional local audio adapter unavailable";
  var originalMute=audioInput.Muted;var originalGain=audioInput.Gain;
  audioInput.Start(ffmpeg,null,true);audioInputArmed=true;audioInput.Gain=.8;audioInput.Muted=false;var prior=engine.State;
  try{
   for(int i=0;i<60&&!audioInput.Ready;i++)await Task.Delay(50);if(!audioInput.Ready||audioInput.PeakLeft<100||audioInput.PeakRight<100)throw new InvalidDataException("Synthetic FFmpeg audio input failed");
   using var recordingFeed=audioInput.Subscribe();using var streamFeed=audioInput.Subscribe();
   using var program=new ProgramAudio(AppPlaces.Helper("ProcessAudio"));await program.StartAsync(true);
   for(int i=0;i<50&&(recordingFeed.Buffered<16000||streamFeed.Buffered<16000||program.BufferedBytes<16000);i++)await Task.Delay(30);
   string path=Path.Combine(VerificationFiles.Folder,"mixed-input-recording.mp4"),encoder=AppPlaces.Helper("MediaEncoder");var surf=new Surface();surf.Preview(new Scene("Mixed synthetic inputs",[],"#143D62"));var frame=CaptureFrame(surf,320,180);
   using(var writer=new Mp4Writer(path,encoder,320,180,12,bytes=>CaptureMix(program.Pull(bytes),recordingFeed,bytes))){
    await writer.Ready;
    for(int i=0;i<15;i++){writer.AddFrame(frame);var other=streamFeed.Pull(16000);if(i==3&&!other.Any(v=>v!=0))throw new InvalidDataException("Independent capture feed was starved");await Task.Delay(84);}
    writer.Finish();
   }
   var info=new ProcessStartInfo(encoder){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(info,"MediaEncoder");info.ArgumentList.Add("--probe-audio");info.ArgumentList.Add(path);
   using var probe=Process.Start(info)??throw new IOException("Synthetic mixed audio probe failed");var report=await probe.StandardOutput.ReadToEndAsync();await probe.WaitForExitAsync();var a=report.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToArray();
   if(probe.ExitCode!=0||a.Length!=4||a[0]!=48000||a[1]!=2||a[2]<50000||a[3]<1000||engine.State!=prior)throw new InvalidDataException("Mixed result did not decode or altered live output");
   async Task waitPackets(){ // Enough for a first picture and its reserve. Otherwise it begins with silence, and that proves nothing.
    for(int i=0;i<80&&(recordingFeed.Buffered<3*3840||streamFeed.Buffered<3*3840);i++)await Task.Delay(25);
    if(recordingFeed.Buffered<3*3840||streamFeed.Buffered<3*3840)throw new InvalidDataException("Synthetic mute test received no PCM");
   }
   audioInput.Muted=true;
   engine.Execute(new CueAction(ActionKind.MuteInput),new CueAction(ActionKind.UnmuteInput));
   await waitPackets();
   if(!audioInput.OperatorMuted||!audioInput.Muted||audioInput.PeakLeft==0||
      recordingFeed.Pull(3840).Any(v=>v!=0)||streamFeed.Pull(3840).Any(v=>v!=0))
    throw new InvalidDataException("A slide released operator mute or a muted input reached a capture queue");
   audioInput.Muted=false;
   engine.Execute(new CueAction(ActionKind.MuteInput));
   if(!audioInput.Muted||audioInput.OperatorMuted)throw new InvalidDataException("Slide should own this mute");
   ForgetCueCapture();engine.Execute(new CueAction(ActionKind.UnmuteInput));
   if(!audioInput.Muted||!audioInput.OperatorMuted)throw new InvalidDataException("A new permission scope released an earlier mute");
   audioInput.Muted=false;
   bool heard=false;
   for(int i=0;i<30&&!heard;i++){
    await waitPackets();
    var a1=recordingFeed.Pull(3840);var a2=streamFeed.Pull(3840);
    heard=a1.Any(v=>v!=0)&&a2.Any(v=>v!=0);
   }
   if(!heard)throw new InvalidDataException("Operator unmute failed to restore input to both feeds");
   StopAudioInput();if(recordingFeed.Active||streamFeed.Active||audioInput.Running)throw new InvalidDataException("Audio input stop did not invalidate capture feeds");
#if !MAC
   program.Stop();var previous=program.Released;
   if(program.Running||program.BufferedBytes!=0||program.Peak!=0)throw new InvalidDataException("Application capture remained attached on stop");
   await program.StartAsync(true);await previous.WaitAsync(TimeSpan.FromSeconds(4));
   for(int i=0;i<40&&program.BufferedBytes<16000;i++)await Task.Delay(25);
   if(!program.Running||program.Peak<=0||!program.Pull(3840).Any(b=>b!=0))throw new InvalidDataException("An earlier capture invalidated the restarted audio stream");
   if(program.BufferedBytes>3*3840)throw new InvalidDataException("PaxCue's own sound from before the first picture was not left out"); // 40 ms stay, and one more packet can have come.
   program.Stop();await program.Released.WaitAsync(TimeSpan.FromSeconds(4));
#endif
   return "synthetic local PCM input, restart, stereo meters, independent recording and stream cursors, manual mute priority, queued and in-flight packet silence, permission reset, saturating mix and AAC decode verified with no physical input";
  }finally{StopAudioInput();audioInput.Muted=originalMute;audioInput.Gain=originalGain;}
 }
}
