using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> TestLiveInput(){
  var before=engine.State;liveInput.Start(null,true);for(int i=0;i<60&&liveInput.Latest==null;i++)await Task.Delay(50);
  if(liveInput.Latest==null||!liveInput.Running||engine.State.Revision!=before.Revision)throw new InvalidOperationException("Synthetic input preview altered live or failed");
  try{
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.State.AudienceBlack)engine.Blackout();TakeLiveInput();
   if(!HasLiveInput(engine.State))throw new InvalidOperationException("Live input not assigned to input layer");
   var surface=new Surface(){LiveFrame=CurrentInput};surface.Draw(engine.State);var pixels=CaptureFrame(surface,320,180);int stride=320*3;int top=(180-1-40)*stride+160*3,bottom=(180-1-140)*stride+160*3;
   if(pixels[top+2]<180||pixels[top]>50||pixels[bottom]<180||pixels[bottom+2]>60)throw new InvalidOperationException("Live input rendered wrong frame/orientation");
   surface.StopRenderingTimers();
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Input));if(liveInput.Running||liveInput.Latest!=null||HasLiveInput(engine.State))throw new InvalidOperationException("Input clear failed to shut down source");
  }finally{StopLiveInput();}
  return "synthetic local video source preview, explicit take, actual program pixels and source shutdown verified; physical camera not activated or tested";
 }
}
