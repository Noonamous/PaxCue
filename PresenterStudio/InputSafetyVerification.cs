#if !MAC
using System.IO;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyInputSafety(){
  static void check(bool ok,string issue){
   if(!ok)throw new InvalidDataException("Input safeguards: "+issue);
  }
  static void blocked(Action action){
   try{action();}
   catch(InvalidOperationException){return;}
   throw new InvalidDataException("A protected input action was accepted.");
  }
  static void forbiddenStart()=>throw new InvalidDataException("A blocked preview reached its source.");
  check(verify&&!InputOnAir&&!liveInput.Running&&!networkVideo.Running&&!audioInput.Running&&!CaptureProtected,
   "the fixture must start without active sources or capture approvals");
  var original=engine.State;
  try{
   var stale=new VideoPreviewSession(this,VideoSource.Camera);
   stale.Preview(()=>liveInput.Start(null,true));
   var camera=new VideoPreviewSession(this,VideoSource.Camera);
   camera.Preview(()=>liveInput.Start(null,true));
   stale.Close();stale.Clear();
   for(int i=0;i<80&&camera.Frame==null;i++)await Task.Delay(50);
   check(camera.CanTake&&CurrentInput()==null&&engine.State.Revision==original.Revision,
    "a preview leaked to a rendered surface or a stale dialog stopped the replacement");
   var network=new VideoPreviewSession(this,VideoSource.Network);
   blocked(()=>network.Preview(forbiddenStart));blocked(network.Take);network.Clear();
   check(camera.CanTake&&!network.CanTake&&!network.CanClear,"network controls claimed the camera preview");
   camera.Take();
   var taken=engine.State;var layer=taken.Layers[Plane.Input];
   camera.Close();
   foreach(var kind in Enum.GetValues<VideoSource>()){
    var panel=new VideoPreviewSession(this,kind);
    check(!panel.CanPreview&&!panel.CanTake&&panel.CanClear==(kind==VideoSource.Camera)&&panel.Notice.Length>0,
     "controls for "+kind+" during live camera");
    blocked(()=>panel.Preview(forbiddenStart));blocked(panel.Take);
    if(kind!=VideoSource.Camera)panel.Clear();
    panel.Close();
    check(engine.State.Revision==taken.Revision&&liveInput.Running&&CurrentInput()!=null,
     kind+" interrupted live video");
   }
   camera.Clear();
   check(!InputOnAir&&!liveInput.Running&&CurrentInput()==null,"camera clear failed");
   // Exercise both identities of the shared decoder with a synthetic layer.
   // No receiver, network listener, NDI runtime or real camera is opened.
   foreach(var kind in new[]{VideoSource.Network,VideoSource.Ndi}){
    videoSource=kind;engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Input,layer));
    foreach(var other in Enum.GetValues<VideoSource>().Where(k=>k!=kind)){
     var panel=new VideoPreviewSession(this,other);
     blocked(()=>panel.Preview(forbiddenStart));panel.Clear();panel.Close();
     check(!panel.CanClear&&HasLiveInput(engine.State),other+" cleared "+kind);
    }
    if(kind==VideoSource.Network)new VideoPreviewSession(this,kind).Clear();
    else StopLiveInput(); // Main Input button
    check(!InputOnAir,kind+" could not be cleared intentionally");
   }
  }finally{StopLiveInput();}

  var tool=AudioInputBus.Tool();
  try{
   var audio=new AudioPreviewSession(this);
   if(tool!=null){
    var stale=new AudioPreviewSession(this);
    stale.Preview(()=>audioInput.Start(tool,null,true));
    audio=new AudioPreviewSession(this);audio.Preview(()=>audioInput.Start(tool,null,true));
    stale.Close();stale.Stop();
    for(int i=0;i<80&&!audioInput.Ready;i++)await Task.Delay(50);
    check(audio.CanKeep,"a stale audio panel stopped a replacement preview");
    audio.Keep();
   }else audioInputArmed=true;
   using var feed=tool==null?null:audioInput.Subscribe();
   var generation=audioInput.Generation;
   audio.Close();
   var reopened=new AudioPreviewSession(this);
   check(!reopened.CanPreview&&!reopened.CanKeep&&reopened.CanStop,"armed audio controls");
   blocked(()=>reopened.Preview(forbiddenStart));reopened.Close();
   check(audioInputArmed&&audioInput.Generation==generation&&(feed==null||feed.Active),"capture input interrupted");
   reopened.Stop();
   check(!audioInputArmed&&!audioInput.Running&&feed?.Active!=true,"explicit stop did not release capture");
  }finally{StopAudioInput();}
  return "Synthetic camera preview isolation, live take, stale dialog and cross-source guards, intentional clears, "+
   (tool==null?"armed audio state verified (optional synthetic audio adapter unavailable)":"synthetic audio capture feed protected");
 }
}
#endif
