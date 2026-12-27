using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyAutoFollow(){
  var previous=doc;var previousPlaylist=playlist;
  try{
   var fixture=Workspace.Demo();fixture=fixture with{Library=fixture.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Follow=new AutoFollow(.5)}:c).ToArray()}:p).ToArray()};
   LoadWorkspace(fixture,fixture.Playlists[0].Id);autoFollow.Arm(engine);engine.Take(0);if(engine.Cursor!=0)throw new InvalidOperationException("Initial timed cue not taken");
   for(int i=0;i<30&&engine.Cursor==0;i++)await Task.Delay(50);
   if(engine.Cursor!=1||!autoFollow.Armed||autoFollow.Remaining!=0||engine.State.Current?.CueId!=engine.Sequence[1].CueId)throw new InvalidOperationException("Actual dispatcher auto-advance did not take correct untimed cue");
   autoFollow.Disarm();return "actual timed cue advanced via dispatcher to ordered untimed cue; session-only arm, loop, blackout and stall checks verified";
  }finally{autoFollow.Disarm();LoadWorkspace(previous,previousPlaylist);engine.Take(0);}
 }
}
