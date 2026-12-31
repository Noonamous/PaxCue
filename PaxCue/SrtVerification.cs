using System.IO;
using System.Net;
using System.Net.Sockets;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifySrt(){
  // Explicit synthetic loopback only. Never read a show destination or authorize cues.
  if(!verify||!Environment.GetCommandLineArgs().Contains("--verify-experimental-srt"))throw new InvalidOperationException("Experimental SRT loopback not requested.");
  string? ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")),StreamingEncoder.Local);
  if(ffmpeg==null)throw new FileNotFoundException("Experimental SRT test encoder unavailable");
  int port;using(var reserved=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))port=((IPEndPoint)reserved.Client.LocalEndPoint!).Port;
  const string testKey="synthetic-loopback-only";
  string listener=$"srt://127.0.0.1:{port}?mode=listener&latency=120000&passphrase={testKey}&pbkeylen=16";
  string caller=$"srt://127.0.0.1:{port}?mode=caller&latency=120000&passphrase={testKey}&pbkeylen=16";
  var approval=ExperimentalSrt.Confirmed(NetworkVideoEndpoint.Parse(listener,true),ExperimentalSrt.Operation.Listen,true);
  var prior=engine.State;networkSelected=true;networkVideo.Start(ffmpeg,listener,true,approval);
  try{
   await Task.Delay(500);if(!networkVideo.Running)throw new IOException("Synthetic SRT receiver did not start");
   var settings=new StreamSettings(640,360,15,800);using var publisher=new RtmpStream(ffmpeg,caller,settings);
   var source=new Surface();source.Preview(new Scene("SRT synthetic color",[],"#0066FF"));var pixels=CaptureFrame(source,640,360);var pcm=new byte[settings.PcmBytes];
   for(int i=0;i<100&&networkVideo.Latest==null;i++){publisher.AddFrame(pixels,pcm);await Task.Delay(67);}
   if(networkVideo.Latest==null||engine.State.Revision!=prior.Revision)throw new InvalidOperationException("Encrypted SRT preview failed or changed live");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.State.AudienceBlack)engine.Blackout();TakeLiveInput();
   var surface=new Surface{LiveFrame=CurrentInput};surface.Draw(engine.State);var decoded=CaptureFrame(surface,320,180);int center=(180-1-90)*320*3+160*3;
   if(decoded[center]<200||decoded[center+1]<60||decoded[center+2]>40)throw new InvalidDataException("Encrypted SRT received program color invalid");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Input));publisher.Abort();surface.StopRenderingTimers();if(networkVideo.Running||HasLiveInput(engine.State))throw new InvalidOperationException("SRT source clear failed");
   return "actual encrypted SRT caller/listener MPEG-TS loopback decoded, preview/take/clear and selected program pixels verified; no private LAN or external source";
  }finally{StopLiveInput();}
 }
}
