using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyArrangementStrip(){
  async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);await Task.Delay(125);UpdateLayout();}
  void click(Button b){Must(b.IsEnabled,"enabled button");b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));}
  var sample=SampleService();var song=sample.Library[1];var pl=sample.Playlists[0];var entry=pl.Entries[1];
  var chart=new SongChart("G",2,"104","4/4",2,song.Groups.Select(g=>new ChartPart(g.Id,g.CueIds.Select(id=>"[G]"+song.Cues.Single(c=>c.Id==id).Name).ToArray())).ToArray());
  song=song with{Chart=chart};sample=sample with{Library=sample.Library.Select(p=>p.Id==song.Id?song:p).ToArray()};
  LoadWorkspace(sample,pl.Id);SetlistView();await settle();
  void pick(int i)=>setList.SelectedItem=setList.Items.OfType<SetRow>().Single(r=>r.Entry.Id==pl.Entries[i].Id);
  pick(1);await settle();
  Must(arrangeButton!=null&&orderBar!=null&&orderBar.Shown(),"arrangement control");
  click(arrangeButton);Must(!orderBar.Shown(),"hide strip");click(arrangeButton);await settle();
  StripModel current()=>stripModel??throw new InvalidOperationException("No song order.");
  var written=current().Order;var chorus=written[1];Must(written.Length==6&&written[3]==chorus,"repeated fixture");
  int start=engine.Sequence.ToList().FindIndex(o=>o.Entry==entry.Id&&o.GroupIndex==1);
  ((CueCard)cueCards[start]).ActivateFromKeyboard(ModifierKeys.None,false);await settle();
  var live=engine.State;Must(live.Current?.GroupIndex==1&&live.Current.Entry==entry.Id,"real keyboard take");
  void held(string step)=>Must(ReferenceEquals(live,engine.State)&&engine.State.TakeSerial==live.TakeSerial&&ReferenceEquals(live.Layers,engine.State.Layers),"live snapshot changed at "+step);
  void marker(int at){
   held("marker "+at);
   Must(engine.Cursor>=0&&engine.Sequence[engine.Cursor].GroupIndex==at&&engine.Sequence[engine.Cursor].CueId==live.Current!.CueId,"cursor "+at);
   Must(orderCells.Count(c=>c.Chip.BorderBrush==Accent)==1&&orderCells[at].Chip.BorderBrush==Accent&&cueCards.Count(c=>c.BorderBrush==Accent)==1,"one live marker "+at);
   Must(ReferenceEquals(nextFace.Song,engine.Sequence[engine.NextIndex]),"operator next preview");
  }
  marker(1);SaveWhole("PaxCue-Groups.png");
  SaveOrderName(current(),"Duplicate","Evening");await settle();
  SaveOrderName(current(),"Rename","Evening set");await settle();marker(1);
  var copy=current().Entry.ArrangementId;
  Must(copy!=entry.ArrangementId&&orderPick.SelectedItem is Arrangement {Name:"Evening set"},"duplicate and rename");
  async Task checkEditorTarget(Guid? expected){
   var beforeOpen=doc;
   Choose(orderMenu.ContextMenu,"Groups and arrangements…");await settle();
   var w=arrangementWindow??throw new InvalidOperationException("Arrangement editor did not open");
   Must(Named<ComboBox>(w,"Saved song orders").SelectedItem is Arrangement a&&a.Id==(expected??Guid.Empty),"exact order in the editor");
   Press(w,"Cancel");await settle();held("inspect order");Must(ReferenceEquals(doc,beforeOpen),"cancel arrangement");
  }
  await checkEditorTarget(copy);
  // WPF does not expose the constructor of DragEventArgs. Raise the routed events
  // with an actual DataObject and the on-screen location of the chosen gap.
  async Task drag(int from,int gap,bool cancel=false){
   var m=current();var source=from<0?groupChoices.Children.OfType<Button>().First(b=>((OrderOffer)b.Tag).Group==chorus):orderCells[from].Chip;
   var offer=from<0?(OrderOffer)source.Tag:new OrderOffer(m,m.Order[from],from);
   var target=orderCells[Math.Min(gap,orderCells.Count-1)].Chip;
   target.BringIntoView();await settle();
   var at=target.TranslatePoint(new Point(target.ActualWidth*(gap==orderCells.Count ? .8 : .2),12),orderView);
   var effect=from<0?DragDropEffects.Copy:DragDropEffects.Move;
   DragEventArgs args(RoutedEvent ev){
    var values=new object[]{new DataObject(StripDrag,offer),DragDropKeyStates.LeftMouseButton,effect,orderView,at};
    return new DragEventArgsFactory().Make(values,ev);
   }
   var hover=args(UIElement.PreviewDragOverEvent);orderView.RaiseEvent(hover);
   Must(hover.Handled&&hover.Effects==effect&&DropMark.At!=null,"visible insertion feedback");
   if(cancel){orderView.RaiseEvent(args(UIElement.PreviewDragLeaveEvent));Must(ReferenceEquals(current(),m)&&DropMark.At==null,"cancel drag");return;}
   var drop=args(UIElement.PreviewDropEvent);orderView.RaiseEvent(drop);await settle();
   Must(drop.Handled&&drop.Effects==effect&&DropMark.At==null,"WPF drop");
  }
  await drag(-1,1,true);await drag(-1,1);
  Must(current().Order.SequenceEqual(new[]{written[0],chorus}.Concat(written.Skip(1))),"insert repeat before live");marker(2);
  await drag(2,4);marker(3);Must(current().Order[2]==written[2],"move just one repeated group");
  orderCells[1].Chip.Focus();await settle();click(orderRemove[1]);await settle();marker(2);
  Must(current().Order.SequenceEqual(new[]{written[0],written[2],chorus,chorus,written[4],chorus}),"remove just one");
  orderCells[3].Chip.Focus();await settle();SaveWhole("PaxCue-Reordered.png");
  var saved=current().Order.ToArray();
  click(orderRemove[2]);await settle();held("remove live");
  Must(engine.BetweenGroups&&engine.Cursor==-1&&heldInfo.Shown()&&litCard==null&&orderCells.All(c=>c.Chip.BorderBrush!=Accent),"no false live occurrence");
  Must(engine.Sequence[engine.PreviousIndex].Group==written[2]&&engine.Sequence[engine.NextIndex].Group==chorus,"navigation straddles the gap");
  SaveWhole("PaxCue-Held.png");UndoDraft();await settle();marker(2);RedoDraft();await settle();Must(engine.BetweenGroups,"redo removal");UndoDraft();await settle();marker(2);
  void choose(Guid? id)=>orderPick.SelectedItem=orderPick.Items.OfType<Arrangement>().Single(a=>a.Id==(id??Guid.Empty));
  choose(null);await settle();held("master");Must(current().Order.SequenceEqual(song.Groups.Select(g=>g.Id)),"master order");
  await checkEditorTarget(null);
  choose(entry.ArrangementId);await settle();held("full");Must(current().Order.SequenceEqual(written),"original order survives");
  choose(copy);await settle();held("evening");Must(current().Order.SequenceEqual(saved),"saved sequence");
  var stale=current();var staleMenu=orderMenu.ContextMenu;pick(0);await settle();Must(current().Entry.Id!=entry.Id,"switch song");
  Choose(staleMenu,"Groups and arrangements…");Must(arrangementWindow==null,"stale editor target rejected");
  var before=doc;AcceptOrderDrop(new(stale,chorus,-1),0);Must(ReferenceEquals(before,doc),"stale drag rejected");pick(1);await settle();
  var path=Path.Combine(VerificationFiles.Folder,"Fictional service.presenter.json");doc.Write(path);
  var reopened=Workspace.Read(path);LoadWorkspace(reopened,pl.Id);SetlistView();pick(1);await settle();held("save and reopen");
  Must(current().Entry.ArrangementId==copy&&current().Order.SequenceEqual(saved)&&current().Song.Cues.Select(c=>c.Id).SequenceEqual(song.Cues.Select(c=>c.Id)),"persist and keep cue ids");
  Must(current().Song.Chart?.Parts?.Select(p=>p.Group).SequenceEqual(song.Groups.Select(g=>g.Id))==true&&current().Song.Groups.Select(g=>g.Color).SequenceEqual(song.Groups.Select(g=>g.Color)),"chart links and colors");
  GoTo("Chart");await settle();chartMode!.Open(song.Id,entry.Id);await settle();
  Must(chartMode.Order(chartMode.Now!).SequenceEqual(saved),"Chart sees edited order");GoTo("Show");await settle();pick(1);await settle();held("chart");
  var take=engine.Sequence.ToList().FindIndex(o=>o.Entry==entry.Id&&o.GroupIndex==2);
  ManualTake(take);await settle();click(orderRemove[2]);await settle();
  var next=engine.NextIndex;ManualNext();await settle();Must(next>=0&&engine.Cursor==next&&engine.State.Current?.Group==chorus,"Next takes surviving repeat");
  var back=engine.PreviousIndex;ManualPrevious();await settle();Must(back>=0&&engine.Cursor==back&&engine.State.Current?.Group==written[2],"Previous takes verse");
  SaveOrderName(current(),"New","Short set");await settle();
  while(orderRemove.Count>0){int n=orderRemove.Count;click(orderRemove[^1]);Must(orderRemove.Count==n-1,"shorten");}
  Must(current().Order.Length==0&&current().Song.Groups.Length==song.Groups.Length,"empty order retains source");
  click((Button)groupChoices.Children[0]);await settle();Must(current().Order.Length==1,"append into empty");
  Width=1060;Height=640;await settle();
  for(int i=0;i<10;i++)click((Button)groupChoices.Children[i%groupChoices.Children.Count]);
  await settle();orderView.ScrollToRightEnd();await settle();
  Must(orderView.HorizontalOffset>0,"horizontal overflow");await drag(-1,10);Must(current().Order.Length==12&&current().Order[10]==chorus,"scrolled insert");
  SaveWhole("PaxCue-Compact.png");
  return "PASS: toggle, WPF drag over / cancel / insertion / reorder, X, repeated live mapping, cut, undo, redo, Master, new, duplicate, rename, switching, stale drop, save/reopen, chart linkage, next/previous, empty and scrolled insert. Original audience and stage snapshot held until deliberate take.";
 }
 sealed class DragEventArgsFactory{
  internal DragEventArgs Make(object[] values,RoutedEvent ev){
   var ctor=typeof(DragEventArgs).GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic).Single(c=>c.GetParameters().Length==5);
   var e=(DragEventArgs)ctor.Invoke(values);e.RoutedEvent=ev;return e;
  }
 }
}
