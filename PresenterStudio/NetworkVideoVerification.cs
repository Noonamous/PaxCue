using System.IO;
using System.Net;
using System.Net.Sockets;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyNetworkVideo(){
  string? ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));if(ffmpeg==null)return "optional network decoder unavailable";
  var reserve=new TcpListener(IPAddress.Loopback,0);reserve.Start();int port=((IPEndPoint)reserve.LocalEndpoint).Port;reserve.Stop();string endpoint=$"rtmp://127.0.0.1:{port}/live/input-proof";
  var previous=engine.State;networkSelected=true;networkVideo.Start(ffmpeg,endpoint,true);
  try{
   await Task.Delay(500);if(!networkVideo.Running)throw new IOException("Loopback video decoder did not listen");
   var settings=new StreamSettings(640,360,15,800);using var sender=new RtmpStream(ffmpeg,endpoint,settings);
   var surface=new Surface();surface.Preview(new Scene("Synthetic incoming video",[],"#EE2200"));var frame=CaptureFrame(surface,640,360);var pcm=new byte[settings.PcmBytes];
   for(int i=0;i<85&&networkVideo.Latest==null;i++){sender.AddFrame(frame,pcm);await Task.Delay(67);}
   if(networkVideo.Latest==null||engine.State.Revision!=previous.Revision)throw new InvalidOperationException("Network video preview did not decode or altered live state");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.State.AudienceBlack)engine.Blackout();TakeLiveInput();
   var program=new Surface{LiveFrame=CurrentInput};program.Draw(engine.State);var pixels=CaptureFrame(program,320,180);int center=(180-1-90)*320*3+160*3;
   if(pixels[center+2]<180||pixels[center+1]>80||pixels[center]>50)throw new InvalidDataException("Network input actual taken pixels invalid");
   if(!HasLiveInput(engine.State))throw new InvalidOperationException("Network input not taken on input plane");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Input));if(networkVideo.Running||networkVideo.Latest!=null||HasLiveInput(engine.State))throw new InvalidOperationException("Clearing input did not shut down network decoder");
   sender.Abort();program.StopRenderingTimers();return "actual incoming loopback RTMP decoded and previewed, explicit take rendered program pixels, clear shut down source; no LAN/external input or audio activated";
  }finally{StopLiveInput();}
 }
}
