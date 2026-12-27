using System.Windows;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 string VerifyLargeShow(){
  var original=doc;var originalPlaylist=playlist;var live=engine.State;var stopwatch=System.Diagnostics.Stopwatch.StartNew();
  var songs=Enumerable.Range(1,40).Select(song=>{
   var cues=Enumerable.Range(1,10).Select(i=>new Cue(Guid.NewGuid(),$"Slide {i}",Scene.Text($"Synthetic service item {song}\nLine {i}"),[])).ToArray();
   var groups=Enumerable.Range(0,5).Select(g=>new Group(Guid.NewGuid(),$"Group {g+1}","#3972BD",[cues[g*2].Id,cues[g*2+1].Id])).ToArray();
   return new Presentation(Guid.NewGuid(),$"Synthetic song {song}",cues,groups,[]);
  }).ToArray();var set=new Playlist(Guid.NewGuid(),"Synthetic 400-cue show",songs.Select(s=>new Entry(Guid.NewGuid(),s.Id)).ToArray());
  var extended=original with{Library=[..original.Library,..songs],Playlists=[..original.Playlists,set]};LoadWorkspace(extended,set.Id);UpdateLayout();long build=stopwatch.ElapsedMilliseconds;
  if(cueCards.Count!=400||engine.Sequence.Count!=400||engine.State!=live)throw new InvalidOperationException("Large show load changed live or omitted cues");
  cueCards[^1].BringIntoView();UpdateLayout();var before=engine.State.Revision;engine.Take(399);if(engine.State.Revision!=before+1||engine.Cursor!=399||engine.State.Current?.Title!="Synthetic song 40")throw new InvalidOperationException("Far cue navigation failed");
  string checks;
  try{
   checks=VerifyDeckNavigation(original,songs);
#if !MAC
   checks+="; "+Surface.VerifyStillInk();
#endif
  }finally{LoadWorkspace(original,originalPlaylist);engine.Take(0);UpdateLayout();history.Reset();}
  return $"400-cue synthetic show built and laid out in {build} ms; far-cue take and original restoration verified; "+checks;
 }
}
