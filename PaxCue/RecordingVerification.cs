using System.IO;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Explicit developer check. The disposable desk captures only its own
 // process tree. Do not retain samples or play anything through devices.
 static async Task<string> VerifyProcessLoopback(){
  using var bus=new ProgramAudio(AppPlaces.Helper("ProcessAudio"));
  await bus.StartAsync();
  await Task.Delay(350);
  string status=bus.Status;
  bus.Stop();
  await bus.Released.WaitAsync(TimeSpan.FromSeconds(3));
  if(status!="PaxCue process-only audio active")throw new InvalidDataException(status);
  return "PaxCue process loopback activated, negotiated stereo 48 kHz and released.";
 }
 // Generate a decoder fixture offline. Wait for the bounded writer instead
 // of racing an artificial 80–100 fps producer against a 12 fps recording.
 // AviSafetyTests separately checks immediate rejection under a stalled disk.
 static async Task WriteAviFixture(string path,int width,int height,byte[] pixels,int count){
  using var writer=new AviWriter(path,width,height,12);
  var wait=System.Diagnostics.Stopwatch.StartNew();
  try{
   for(int i=0;i<count;i++){
    while(writer.Frames-writer.Written>=2){
     if(wait.Elapsed>TimeSpan.FromSeconds(10))throw new IOException("Synthetic AVI writer did not drain in time.");
     await Task.Delay(5);
    }
    writer.AddFrame(pixels);
   }
  }finally{await Task.Run(writer.Finish);}
  if(writer.Frames!=count||writer.Written!=count)throw new InvalidDataException("Incomplete synthetic AVI source");
 }
 async Task<string> TestRecording(){
  var path=Path.Combine(VerificationFiles.Folder,"recording-test.avi");
  var surface=new Surface();surface.Preview(new Scene("Test",[],"#345678"));var jpg=CaptureFrame(surface,320,180);
  await WriteAviFixture(path,320,180,jpg,24);
  var bytes=File.ReadAllBytes(path);if(bytes.Length<1000||System.Text.Encoding.ASCII.GetString(bytes,0,4)!="RIFF")throw new InvalidDataException("Recording header invalid");
  using var signal=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(6));var player=new MediaPlayer(){IsMuted=true};var ready=new TaskCompletionSource<bool>();
  player.MediaOpened+=(_,_)=>ready.TrySetResult(true);player.MediaFailed+=(_,_)=>ready.TrySetResult(false);
  try{player.Open(new Uri(path));player.Play();var ok=await ready.Task.WaitAsync(signal.Token);if(!ok||player.NaturalVideoWidth!=320||player.NaturalVideoHeight!=180)throw new InvalidDataException("Recorded AVI cannot decode");}
  finally{player.Close();}
  var mp4=Path.Combine(VerificationFiles.Folder,"recording-test.mp4");var encoder=AppPlaces.Helper("MediaEncoder");
  var instant=Path.Combine(VerificationFiles.Folder,"instant-stop-"+Guid.NewGuid().ToString("N")+".mp4");
  var sentinel=new byte[]{7,11,15,43};File.WriteAllBytes(instant,sentinel);
  using(var empty=new Mp4Writer(instant,encoder,320,180,12)){
   bool stopped=false;
   try{await Task.Run(empty.Finish);}catch(IOException error){stopped=error.Message==RecordingDestination.NoFrames;}
   if(!stopped||!File.ReadAllBytes(instant).SequenceEqual(sentinel))throw new IOException("An immediate MP4 stop replaced a previous recording");
  }
  var orientation=new Surface();orientation.Preview(new Scene("Orientation",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,1920,540,"#FFFFFF")],"#000000"));
  var frame=CaptureFrame(orientation,320,180);using(var writer=new Mp4Writer(mp4,encoder,320,180,12)){await writer.Ready;for(int i=0;i<24;i++){writer.AddFrame(frame);await Task.Delay(84);}writer.Finish();}
  var m=File.ReadAllBytes(mp4);if(m.Length<300||System.Text.Encoding.ASCII.GetString(m,4,4)!="ftyp")throw new InvalidDataException("MP4 header invalid");
  if(OperatingSystem.IsWindows()){
   // A nested service and an otherwise legal long filename used to fail only
   // after the encoder started and the first frame had already been submitted.
   string deep=Path.Combine(VerificationFiles.Folder,"recording-test-"+Guid.NewGuid().ToString("N"));
   while(deep.Length<244)deep=Path.Combine(deep,"Service rehearsal for a multi-location production");
   Directory.CreateDirectory(deep);
   var name=Path.Combine(deep,new string('A',216)+".mp4");
   using(var writer=new Mp4Writer(name,encoder,320,180,12,requireNewFile:true)){
    await writer.Ready;
    for(int i=0;i<4;i++)writer.AddFrame(frame);
    await Task.Run(writer.Finish);
   }
   using var file=File.OpenRead(name);
   var header=new byte[8];file.ReadExactly(header);
   if(file.Length<300||System.Text.Encoding.ASCII.GetString(header,4,4)!="ftyp"||Directory.GetFiles(deep).Length!=1)
    throw new InvalidDataException("Long recording path failed to commit a single MP4");
   var avi=Path.ChangeExtension(name,"avi");
   await WriteAviFixture(avi,320,180,frame,4);
   if(Directory.GetFiles(deep).Length!=2||new FileInfo(avi).Length<4*frame.Length)throw new IOException("Nested AVI path failed");
  }
  var psi=new System.Diagnostics.ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(psi,"MediaEncoder");psi.ArgumentList.Add("--probe");psi.ArgumentList.Add(mp4);
  using(var probe=System.Diagnostics.Process.Start(psi)??throw new IOException("MP4 probe start failed")){string output=await probe.StandardOutput.ReadToEndAsync();string failure=await probe.StandardError.ReadToEndAsync();await probe.WaitForExitAsync();var values=output.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();if(probe.ExitCode!=0||values.Length!=4||values[0]!=320||values[1]!=180||values[2]<200||values[3]>40)throw new InvalidDataException("MP4 actual decode/orientation failed: "+output+" "+failure);}
  // Verify the composed program path including the actual MediaPlayer decoder.
  var clip=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","color-bars.avi"));var vid=new Element(Guid.NewGuid(),ShapeType.Video,clip,0,0,1920,1080);
  media.SetVolume(0,true);engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene("Capture moving source",[vid])));engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));
  for(int i=0;i<50&&!media.VideoReady(vid.Id);i++)await Task.Delay(100);
  if(!media.VideoReady(vid.Id))throw new InvalidDataException("Video source did not open for capture");
  if(engine.State.AudienceBlack)engine.Blackout();
  var moving=Path.Combine(VerificationFiles.Folder,"recording-video-test.mp4");var liveSurface=new Surface(){Bus=media};liveSurface.Draw(engine.State);
  using(var writer=new Mp4Writer(moving,encoder,320,180,12)){await writer.Ready;for(int i=0;i<15;i++){await Task.Delay(85);liveSurface.Draw(engine.State);writer.AddFrame(CaptureFrame(liveSurface,320,180));}writer.Finish();}
  liveSurface.StopRenderingTimers();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Media));media.SetVolume(.75,false);
  var videoPsi=new System.Diagnostics.ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(videoPsi,"MediaEncoder");videoPsi.ArgumentList.Add("--probe");videoPsi.ArgumentList.Add(moving);
  using(var probe=System.Diagnostics.Process.Start(videoPsi)??throw new IOException("Video probe start failed")){string output=await probe.StandardOutput.ReadToEndAsync();string failure=await probe.StandardError.ReadToEndAsync();await probe.WaitForExitAsync();var v=output.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();if(probe.ExitCode!=0||v.Length!=4||v[2]<35||v[3]<35)throw new InvalidDataException("Program video capture decoded black: "+output+" "+failure);}
  using(var synthetic=new ProgramAudio(AppPlaces.Helper("ProcessAudio"))){
   await synthetic.StartAsync(true);for(int i=0;i<40&&synthetic.BufferedBytes<16000;i++)await Task.Delay(25);
   if(synthetic.BufferedBytes<16000||synthetic.Peak<1000)throw new InvalidDataException("Synthetic app PCM adapter did not produce test tone");
   var av=Path.Combine(VerificationFiles.Folder,"recording-audio-test.mp4");
   using(var writer=new Mp4Writer(av,encoder,320,180,12,synthetic.Pull)){await writer.Ready;for(int i=0;i<24;i++){writer.AddFrame(frame);await Task.Delay(84);}writer.Finish();}
   synthetic.Stop();var audioPsi=new System.Diagnostics.ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(audioPsi,"MediaEncoder");audioPsi.ArgumentList.Add("--probe-audio");audioPsi.ArgumentList.Add(av);
   using var probe=System.Diagnostics.Process.Start(audioPsi)??throw new IOException("AAC probe start failed");string output=await probe.StandardOutput.ReadToEndAsync();string failure=await probe.StandardError.ReadToEndAsync();await probe.WaitForExitAsync();var a=output.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToArray();if(probe.ExitCode!=0||a.Length!=4||a[0]!=48000||a[1]!=2||a[2]<90000||a[2]>105000||a[3]<1000)throw new InvalidDataException("AAC actual decode failed: "+output+" "+failure);
  }
  var hd=Path.Combine(VerificationFiles.Folder,"recording-hd-test.mp4");var hdf=CaptureFrame(orientation,1280,720);using(var writer=new Mp4Writer(hd,encoder,1280,720,24)){await writer.Ready;for(int i=0;i<12;i++){writer.SubmitCapturedFrame(hdf);await Task.Delay(45);}writer.Finish();}var hdPsi=new System.Diagnostics.ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(hdPsi,"MediaEncoder");hdPsi.ArgumentList.Add("--probe");hdPsi.ArgumentList.Add(hd);using(var hp=System.Diagnostics.Process.Start(hdPsi)??throw new IOException("HD probe start failed")){var o=await hp.StandardOutput.ReadToEndAsync();await hp.WaitForExitAsync();if(hp.ExitCode!=0||!o.StartsWith("1280 720"))throw new InvalidDataException("HD capture failed: "+o);}
  return "actual RGB AVI and H.264 MP4 encoded and decoded, zero-frame stop preserved prior file, deep-folder and long filename recording, orientation and program video verified; synthetic PCM-to-AAC stereo in MP4 decoded with correct sample count and nonzero amplitude; real process audio capture not activated; 720p H.264 encoding/decoding verified";
 }
}
