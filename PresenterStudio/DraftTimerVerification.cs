using System.Windows;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void VerifyDraftAndTimers(){
  var original=doc;var originalPlaylist=playlist;engine.Take(0);var live=engine.State;
  var current=doc.Playlists.Single(x=>x.Id==playlist);if(current.Entries.Length<2)throw new InvalidOperationException("Synthetic set fixture missing");
  var moved=PlaylistDraft.Move(current,current.Entries[0].Id,current.Entries.Length);
  Rebase(doc with{Playlists=doc.Playlists.Select(p=>p.Id==current.Id?moved:p).ToArray()});
  if(engine.State!=live||!history.CanUndo)throw new InvalidOperationException("Draft reorder took live");
  UndoDraft();if(engine.State!=live||doc.Playlists.Single(p=>p.Id==playlist).Entries[0].Id!=current.Entries[0].Id)throw new InvalidOperationException("Actual undo altered live or did not restore order");
  RedoDraft();if(engine.State!=live||doc.Playlists.Single(p=>p.Id==playlist).Entries[0].Id!=moved.Entries[0].Id)throw new InvalidOperationException("Actual redo altered live or restored wrong order");
  LoadWorkspace(original,originalPlaylist);
  var named=new NamedTimer(Guid.NewGuid(),"Synthetic countdown",NamedTimerMode.Countdown,90);var el=new Element(Guid.NewGuid(),ShapeType.Text,"90",80,80,1760,920,Size:180,Binding:"Named timer",TimerId:named.Id);
  Rebase(doc with{NamedTimers=[named],StageTemplates=[..(doc.StageTemplates??[]),new StageTemplate("Synthetic countdown stage",new Scene("Countdown",[el],"#000000"))]});
  engine.Execute(new CueAction(ActionKind.StartNamedTimer,Argument:named.Id.ToString()),new CueAction(ActionKind.SetStage,Argument:"Synthetic countdown stage"));
  var value=Surface.ResolveValue(el,engine.State);if(value!="00:01:30"&&value!="00:01:29")throw new InvalidOperationException("Actual named timer binding did not resolve");
  UpdateNamedTimers();NamedTimerPanel();
  engine.Execute(new CueAction(ActionKind.StopAllTimers),new CueAction(ActionKind.SetStage,Argument:"Current + next"));LoadWorkspace(original,originalPlaylist);engine.Take(0);StageMessagePanel();LoadWorkspace(original,originalPlaylist);engine.Take(0);
 }
}
