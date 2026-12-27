using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 const string EntryDrag="PresenterStudio/PlaylistEntry",PresentationDrag="PresenterStudio/Presentation",CueDrag="PresenterStudio/CueOccurrence";
 DateTime suppressCueClickUntil=DateTime.MinValue;
 static bool DragDistance(Point a,Point b)=>Math.Abs(a.X-b.X)>=SystemParameters.MinimumHorizontalDragDistance||Math.Abs(a.Y-b.Y)>=SystemParameters.MinimumVerticalDragDistance;
 void SetupShowDrag(){
  Point entryPoint=default,libraryPoint=default;Guid? entryId=null,presentationId=null;
  setList.PreviewMouseLeftButtonDown+=(_,e)=>{entryPoint=e.GetPosition(setList);entryId=(ItemsControl.ContainerFromElement(setList,e.OriginalSource as DependencyObject) as ListBoxItem)?.DataContext switch{SetRow s=>s.Entry.Id,SlotRow l=>l.Id,_=>null};};
  setList.PreviewMouseMove+=(_,e)=>{if(sundayView||e.LeftButton!=MouseButtonState.Pressed||entryId==null||!DragDistance(entryPoint,e.GetPosition(setList)))return;var id=entryId.Value;entryId=null;DragGhost.Run(setList,Row(setList,e.OriginalSource),new DataObject(EntryDrag,id.ToString()),DragDropEffects.Move);e.Handled=true;};
  library.PreviewMouseLeftButtonDown+=(_,e)=>{libraryPoint=e.GetPosition(library);presentationId=(ItemsControl.ContainerFromElement(library,e.OriginalSource as DependencyObject) as ListBoxItem)?.DataContext is SongRow p?p.Song.Id:null;};
  library.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||presentationId==null||!DragDistance(libraryPoint,e.GetPosition(library)))return;var id=presentationId.Value;presentationId=null;DragGhost.Run(library,Row(library,e.OriginalSource),new DataObject(PresentationDrag,id.ToString()),DragDropEffects.Copy);e.Handled=true;};
  setList.AllowDrop=true;setList.DragOver+=(_,e)=>{var pl=doc.Playlists.Single(x=>x.Id==playlist);e.Effects=!string.IsNullOrWhiteSpace(pl.SmartQuery)?DragDropEffects.None:e.Data.GetDataPresent(EntryDrag)?DragDropEffects.Move:e.Data.GetDataPresent(PresentationDrag)?DragDropEffects.Copy:DragDropEffects.None;if(e.Effects==DragDropEffects.None)DropMark.Clear();else if(e.Data.GetDataPresent(PresentationDrag)&&Row(setList,e.OriginalSource) is ListBoxItem{DataContext:SlotRow} place)DropMark.Show(place,DropSide.Whole);else DropMark.Line(setList,DropLine(setList,e));DropMark.Scroll(setList,e);e.Handled=true;};setList.DragLeave+=(_,_)=>DropMark.Clear();
  setList.Drop+=(_,e)=>{DropMark.Clear();if(serviceFilter.Text.Trim()!=""){state.Text="Clear the filter before moving items.";e.Handled=true;return;}int line=DropLine(setList,e);if(e.Data.GetData(EntryDrag) is string entry&&Guid.TryParse(entry,out var eid))Attempt(()=>EditCurrentPlaylist(p=>ServicePlanner.Move(p,[eid],line),eid));else if(e.Data.GetData(PresentationDrag) is string pres&&Guid.TryParse(pres,out var pid)){if((ItemsControl.ContainerFromElement(setList,e.OriginalSource as DependencyObject) as ListBoxItem)?.DataContext is SlotRow slot)Attempt(()=>FillPlaceholder(slot.Id,pid));else Attempt(()=>EditCurrentPlaylist(p=>ServicePlanner.Insert(p,[doc.Library.Single(x=>x.Id==pid)],line)));}e.Handled=true;};
 }
 /// <summary>The line a drop lands before, counting section headers as lines.</summary>
 static int DropLine(ListBox list,DragEventArgs e){var hit=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;int index=hit!=null?list.ItemContainerGenerator.IndexFromContainer(hit):list.Items.Count;if(hit!=null&&e.GetPosition(hit).Y>hit.ActualHeight/2)index++;return index;}
 static ListBoxItem? Row(ListBox list,object from)=>from is DependencyObject d?ItemsControl.ContainerFromElement(list,d) as ListBoxItem:null;
 static string DragKey(Occurrence o)=>o.Presentation.ToString()+"|"+o.Group.ToString()+"|"+o.CueIndex;
 static bool CueSource(string? key,Occurrence target,out int index){index=-1;var fields=key?.Split('|')??[];return fields.Length==3&&Guid.TryParse(fields[0],out var p)&&Guid.TryParse(fields[1],out var g)&&p==target.Presentation&&g==target.Group&&int.TryParse(fields[2],out index);}
 /// <summary>The picture, video or sound being dragged, from the media list or straight from a Windows folder.</summary>
 static string? DroppedMedia(IDataObject d)=>d.GetData(MediaDragFormat) as string??(d.GetData(DataFormats.FileDrop) is string[] files?files.FirstOrDefault(Workspace.LocalMedia):null);
 /// <summary>Shows a slide as it will look with the held picture behind it. Null puts it back.</summary>
 static void ShowHeld(CueCard card,string? path){
  if(card.Face==null){card.Held=null;return;}if(card.Held==path)return;card.Held=path;var c=card.Cue.Cue;card.Face.Preview(path==null||MediaPlaylistRun.IsAudio(path)?c:SlidePicture.Put(c,PictureScene(path,"Fit")),card.Cue);
 }
 // Releasing a press that started on a different control must never take a cue.
 // Keep the press, motion, capture and target checks identical for service and loose cards.
 readonly record struct CuePress(Occurrence Occurrence,int Index,Point Origin,ModifierKeys Mods){
  public bool Matches(CueCard card,Point at,ModifierKeys mods)=>
   card.Index==Index&&ReferenceEquals(card.Cue,Occurrence)&&Mods==mods&&
   at.X>=0&&at.Y>=0&&at.X<card.ActualWidth&&at.Y<card.ActualHeight&&!DragDistance(Origin,at);
 }
 void GuardCuePress(CueCard card,bool loose){
  CuePress? pressed=null;
  card.InvocationTarget=()=>card.Cue is {Cue.Disabled:false}&&(loose||card.Index>=0&&card.Index<cueCards.Count&&
   card.Index<engine.Sequence.Count&&ReferenceEquals(cueCards[card.Index],card)&&ReferenceEquals(engine.Sequence[card.Index],card.Cue))?card.Cue:null;
  card.Status=()=>{
   var s=engine.State;
   if(!s.AudienceBlack&&(s.Layers.ContainsKey(Plane.Slide)&&IsLive(card.Cue,card.Index,engine.Cursor,s.Current)||
     s.Layers.ContainsKey(Plane.Announcement)&&IsLive(card.Cue,card.Index,engine.Cursor,s.AnnouncementCurrent)))return T("Live");
   if(card.Cue.Cue.Disabled)return T("Slide turned off");
   if(loose?ReferenceEquals(card.Cue,s.Next):engine.NextIndex==card.Index)return T("Next");
   return "";
  };
  card.PreviewMouseLeftButtonDown+=(_,e)=>{
   pressed=null;
   if(DateTime.UtcNow<suppressCueClickUntil||!card.CaptureMouse())return;
   pressed=new CuePress(card.Cue,card.Index,e.GetPosition(card),Keyboard.Modifiers);
  };
  card.LostMouseCapture+=(_,_)=>pressed=null;
  card.PreviewMouseMove+=(_,e)=>{
   if(pressed is not CuePress down||!DragDistance(down.Origin,e.GetPosition(card)))return;
   pressed=null;card.ReleaseMouseCapture();
   if(loose||sundayView||e.LeftButton!=MouseButtonState.Pressed||!ReferenceEquals(down.Occurrence,card.Cue)||down.Index!=card.Index)return;
   DragGhost.Run(card,card,new DataObject(CueDrag,DragKey(card.Cue)),DragDropEffects.Move);
   suppressCueClickUntil=DateTime.UtcNow.AddMilliseconds(250);e.Handled=true;
  };
  card.MouseLeftButtonUp+=(_,e)=>{
   if(pressed is not CuePress down)return;
   pressed=null;e.Handled=true;
   var point=e.GetPosition(card);bool captured=card.IsMouseCaptured;
   card.ReleaseMouseCapture();
   if(!captured||DateTime.UtcNow<suppressCueClickUntil||!down.Matches(card,point,Keyboard.Modifiers))return;
   if(!loose&&!sundayView&&(down.Mods&(ModifierKeys.Control|ModifierKeys.Shift))!=0){
    card.Focus();ChooseSlide(card.Index,(down.Mods&ModifierKeys.Shift)!=0);return;
   }
   if(down.Mods!=ModifierKeys.None||card.InvocationTarget()==null)return;
   card.Focus();
   if(!loose&&chosenSlides.Count>0)ClearChosen();
   card.Take?.Invoke();
  };
 }
 void SetupCueDrag(CueCard border){
  GuardCuePress(border,false);
  border.AllowDrop=true;border.DragOver+=(_,e)=>{var held_=DroppedMedia(e.Data);e.Effects=held_!=null?e.Data.GetDataPresent(MediaDragFormat)?DragDropEffects.Link:DragDropEffects.Copy:e.Data.GetData(CueDrag) is string k&&CueSource(k,border.Cue,out int ignored)?DragDropEffects.Move:DragDropEffects.None;
   ShowHeld(border,held_);if(held_!=null)DropMark.Show(border,DropSide.Whole);else if(e.Effects==DragDropEffects.Move&&e.Data.GetData(CueDrag) is string held&&CueSource(held,border.Cue,out var began)&&began!=border.Cue.CueIndex)DropMark.Show(border,began<border.Cue.CueIndex?DropSide.Right:DropSide.Left);else DropMark.Clear();if(cueScroll!=null)DropMark.Scroll(cueScroll,e);e.Handled=true;};border.DragLeave+=(_,e)=>{DropMark.Clear();var at=e.GetPosition(border);if(at.X<=1||at.Y<=1||at.X>=border.ActualWidth-1||at.Y>=border.ActualHeight-1||(e.KeyStates&DragDropKeyStates.LeftMouseButton)==0)ShowHeld(border,null);};
  border.Drop+=(_,e)=>{DropMark.Clear();ShowHeld(border,null);suppressCueClickUntil=DateTime.UtcNow.AddMilliseconds(250);var o=border.Cue;
   if(DroppedMedia(e.Data) is string path)Attempt(()=>AttachMediaToCue(o,path,!e.Data.GetDataPresent(MediaDragFormat)));
   else if(e.Data.GetData(CueDrag) is string k&&CueSource(k,o,out var from))Attempt(()=>{var p=doc.Library.Single(x=>x.Id==o.Presentation);Replace(DraftChange.MoveCue(p,o.Group,from,o.CueIndex));});e.Handled=true;
  };
 }
}
