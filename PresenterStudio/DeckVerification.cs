using System.IO;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> TestDecks(){
  var original=doc;var paths=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets"));var wav=Path.Combine(paths,"silent.wav");var avi=Path.Combine(paths,"color-bars.avi");var img=Path.Combine(VerificationFiles.Folder,"pptx-proof.png");
  var a=new MediaPlaylist(Guid.NewGuid(),"Synthetic audio",true,false,[new(Guid.NewGuid(),wav),new(Guid.NewGuid(),wav)]);
  var v=new MediaPlaylist(Guid.NewGuid(),"Synthetic visual",false,false,[new(Guid.NewGuid(),img,1),new(Guid.NewGuid(),avi)]);
  var deckDoc=original with{MediaPaths=[wav,avi,img],MediaPlaylists=[a,v],MediaProfiles=[new(wav,.1,.7,false,0,true),new(avi,.1,.9,false,0,true)]};Rebase(deckDoc);media.SetVolume(0,true);
  try{
      var pre=engine.State.Revision;AttachMediaToCue(engine.Sequence[0],img);if(engine.State.Revision!=pre||doc.Library[0].Cues[0].Actions.All(x=>x.Kind!=ActionKind.SetPlane||x.Target!=Plane.Media))throw new InvalidOperationException("Media attach mutated live or omitted cue action");
   AttachMediaToCue(engine.Sequence[0],wav);if(engine.State.Revision!=pre||doc.Library[0].Cues[0].Actions.All(x=>x.Kind!=ActionKind.StartMediaPlaylist))throw new InvalidOperationException("Audio attachment did not create cue action");
   Rebase(deckDoc);
   engine.Execute(new CueAction(ActionKind.StartMediaPlaylist,Argument:a.Id.ToString()),new CueAction(ActionKind.StartMediaPlaylist,Argument:v.Id.ToString()));
   bool started=false,secondAudio=false,secondVisual=false,decodedVideo=false;
   for(int i=0;i<160;i++){
    await Task.Delay(50);if(audioDeck.Running&&visualDeck.Running)started=true;
    if(audioDeck.Index==1)secondAudio=true;
    if(visualDeck.Index==1){secondVisual=true;if(media.VideoReady(visualDeck.Token))decodedVideo=true;}
    if(started&&secondAudio&&secondVisual&&decodedVideo&&!audioDeck.Running&&!visualDeck.Running)break;
   }
   if(!started||!secondAudio||!secondVisual||!decodedVideo||audioDeck.Running||visualDeck.Running)throw new InvalidOperationException($"Media decks actual decode/advance failed: started {started}, audio advanced {secondAudio}, visual advanced {secondVisual}, video decoded {decodedVideo}, final {audioDeck.Index}/{visualDeck.Index}");
   if(!engine.State.Layers.ContainsKey(Plane.Media))throw new InvalidOperationException("Final visual frame unexpectedly cleared");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Media));await Task.Delay(50);
   if(engine.State.Layers.ContainsKey(Plane.Media)||media.VideoCount!=0)throw new InvalidOperationException("Clear after finished media deck");
  }finally{StopDeck(audioDeck,true);StopDeck(visualDeck,true);media.StopAudio();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Media));Rebase(original);media.SetVolume(.75,false);}
  return "two concurrent audio/visual playlists started by ordered cue actions; actual silent clip and still-to-video advancement verified; media drop attachment leaves live unchanged";
 }
}
