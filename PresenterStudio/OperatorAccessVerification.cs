#if !MAC
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // Exercise the real Show controls on an invisible window. Routed release
 // events do not take control of the user's mouse or inject system input.
 async Task<string> VerifyOperatorAccess(){
  if(!verify||activeEditorMode!=null)throw new InvalidOperationException("Operator access check needs an idle verification window.");
  var prior=doc;var pl=playlist;var w=Width;var h=Height;var drawer=mediaVisible;
  var simple=sundayView;var view=viewTabs!.SelectedIndex;
  var interrupted=new LostRoute("SIMULATED-STAGE",true,Guid.NewGuid());
  async Task settle(){
   // A scrollbar and its preview used to fight each other indefinitely
   // in compact Sunday view. Fail the rehearsal instead of spinning.
   using var limit=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(6));
   UpdateLayout();
   try{await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle,limit.Token);}
   catch(OperationCanceledException){throw new InvalidOperationException($"Show layout did not settle at {Width} x {Height}, Sunday mode {sundayView}, closed outputs {displayLosses.Count}.");}
   UpdateLayout();
  }
  static void check(bool ok,string why){if(!ok)throw new InvalidOperationException("Operator access check failed · "+why);}
  static AutomationPeer peer(UIElement control)=>UIElementAutomationPeer.CreatePeerForElement(control)??throw new InvalidOperationException("Missing automation peer.");
  static IInvokeProvider invoke(UIElement control)=>(IInvokeProvider)peer(control).GetPattern(PatternInterface.Invoke)!;
  static void release(CueCard card)=>card.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
  static void previewKey(UIElement target,Key key){
   var source=PresentationSource.FromVisual(target)??throw new InvalidOperationException("The key target is detached.");
   var e=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,key){RoutedEvent=UIElement.PreviewKeyDownEvent};
   target.RaiseEvent(e);
   check(e.Handled,"key escaped the Show preview handler: "+key);
  }
  async Task find(string query){
   cueFind.Text=query;
   check(await Until(()=>!cueFindDelay.IsEnabled,2500),"search did not settle");
   await settle();
  }
  try{
   if(simple)SetSundayView(false);
   Width=1440;Height=860;
   var sample=SampleService() with{Shortcuts=[new("Enter","blackout"),new("Space","next")]};
   LoadWorkspace(sample,sample.Playlists[0].Id);ShowPlaylistDetail();PickView(0);
   if(!mediaVisible)ToggleMedia();
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));engine.Take(3);await settle();
   var live=engine.State;int count=engine.Sequence.Count;
   void same(string at)=>check(ReferenceEquals(engine.State,live)&&engine.Cursor==3,"unexpected take or output change during "+at);
   check(progressText.Text=="4 "+T("of")+" "+count&&cueReturnLabel.Text=="4 / "+count,"current cue counted as next");
   check(KeyboardNavigation.GetTabNavigation(groupStack)==KeyboardNavigationMode.Once&&KeyboardNavigation.GetTabIndex(cueCards[3])==0,"tab traversal through the whole show");
   check(peer(cueFind).GetName()==T("Find a cue")&&peer(cueCards[3]).GetItemStatus()==T("Live"),"missing accessible names or live state");
   check(!DispatchOperatorKey(Key.G,ModifierKeys.Control,false,OperatorInputFocus.Editing),"Ctrl+G stole editing focus");
   check(DispatchOperatorKey(Key.G,ModifierKeys.Control,false,OperatorInputFocus.Show),"Ctrl+G did not open the locator");
   check(!DispatchOperatorKey(Key.Right,ModifierKeys.None,false,InputFocus(cueFind)),"typing in search ran the clicker");
   await find("LIFT voice");
   check(cueResults.SequenceEqual(new[]{4,6,8})&&FoundIndex==4,"repeated song sections did not retain their occurrence numbers");
   check(cueFind.ActualWidth>140&&cueHighlight.Shown()&&cueHighlight.ActualWidth>=cueCards[4].ActualWidth,"wide locator layout");
   SaveVisual("cue-locator.png",Host);
   Press(Host,T("Next match"));await settle();check(FoundIndex==6,"next occurrence button");
   HandleFindKey(Key.Enter,ModifierKeys.Shift,false);check(FoundIndex==4,"reverse match");
   HandleFindKey(Key.Enter,ModifierKeys.None,false);check(FoundIndex==6,"forward match");
   HandleFindKey(Key.Enter,ModifierKeys.None,true);check(FoundIndex==6,"repeat should not skip matches");
   displayLosses[interrupted]="Confidence (Stage, SIMULATED-STAGE)";ShowDisplayLosses();
   Width=1060;Height=640;await settle();
   check(cueFind.ActualWidth>=85&&cueBack.Shown()&&cueForward.Shown()&&cueReturn.Shown(),"compact locator overlaps view controls");
   check(FoundIndex==6&&cueHighlight.Shown()&&CardPlace((CueCard)cueCards[6]) is Rect match&&
    match.Top>=cueScroll!.VerticalOffset&&match.Bottom<=cueScroll.VerticalOffset+cueScroll.ViewportHeight,"compact reflow scrolled the active match out of the viewport");
   SaveVisual("cue-locator-compact.png",Host);
   await find("#"+count);check(FoundIndex==count-1&&cueScroll!.VerticalOffset>0,"jump to the last cue");
   check(HandleFindKey(Key.Tab,ModifierKeys.None,false),"Tab did not reach the match");
   Press(Host,T("Return to the current cue"));await settle();
   check(cueFind.Text==""&&FoundIndex==-1&&!cueHighlight.Shown(),"return to current cue left a stale result");
   await find("#0");check(FoundIndex==-1&&!cueForward.IsEnabled&&!cueBack.IsEnabled,"invalid numeric input chose a cue");
   await find("5");check(FoundIndex==4,"bare cue number");
   var c=(CueCard)cueCards[4];
   var down=new CuePress(c.Cue,c.Index,new Point(8,8),ModifierKeys.None);
   check(down.Matches(c,new Point(8,8),ModifierKeys.None)&&!down.Matches(c,new Point(-1,8),ModifierKeys.None)&&
    !down.Matches(c,new Point(8,8),ModifierKeys.Control)&&!down.Matches(c,new Point(80,80),ModifierKeys.None),"release, drag or modifier guard");
   release(c);release(LooseCard([engine.Sequence[2]],0));same("release without press on normal and loose cards");
   // A one-scrollbar change in available width must not oscillate the
   // preview. Exercise both sides of the compact threshold with a warning.
   var box=(Grid)sundayNext.Parent;int resizes=0;
   void resized(object sender,SizeChangedEventArgs ev)=>resizes++;
   box.SizeChanged+=resized;
   try{
    SetSundayView(true);await settle();
    check(lossStrip.Shown()&&sundayNext.Shown()&&box.ActualHeight>100,"warning or Sunday preview obscured");
    SaveVisual("sunday-warning-compact.png",Host);
    foreach(int height in new[]{644,651,663,640}){
     Height=height;await settle();
     check(Math.Abs(box.ActualHeight-box.ActualWidth*9/16)<1.1&&resizes<24,"unstable preview on scrollbar crossover");
    }
    release((CueCard)cueCards[5]);same("unarmed volunteer click");
   }finally{box.SizeChanged-=resized;}
   SetSundayView(false);await settle();
   engine.Blackout();var dark=engine.State;
   await find("7");Press(Host,T("Return to the current cue"));await settle();
   check(ReferenceEquals(engine.State,dark)&&engine.State.AudienceBlack,"locating a cue ended blackout");
   engine.Blackout();live=engine.State;
   OpenWall(engine.Sequence[3]);await settle();
   var button=Named<Button>(wall!,"Add words");var slider=Named<Slider>(wall!,"Rewind");
   check(button.Focusable&&slider.Focusable&&WallEditor.ToolOwnsKey(button,Key.Enter,false)&&WallEditor.ToolOwnsKey(slider,Key.Right,false)&&
    WallEditor.ToolOwnsKey(wall,Key.Tab,false)&&!WallEditor.ToolOwnsKey(wall,Key.Tab,true),"wall steals tool keys or loses text navigation");
   wall!.Cancel();await settle();same("editor tool navigation");

   // A title edit reuses the same cue object and the same card.
   var original=engine.Sequence[2];var titleCard=cueCards[2];var titlePeer=peer(titleCard);
   Edit(original,p=>p with{Title="Harbor revised"});
   await find("Harbor revised");
   check(FoundIndex==2&&ReferenceEquals(titleCard,cueCards[2])&&ReferenceEquals(original.Cue,engine.Sequence[2].Cue)&&
    titlePeer.GetName().Contains("Harbor revised")&&!titlePeer.GetName().Contains(original.Title)&&
    peer(cueFindCount).GetName().Contains("Harbor revised")&&serviceLine.Describe(2).Contains("Harbor revised"),"title-only edit left a stale card, service tooltip or search announcement");
   same("title-only edit");

   // The same cue can appear under a new heading after an arrangement change.
   // Preview text and the responsive background must follow the occurrence.
   var upcoming=engine.Sequence[4];
   check(engine.NextIndex==4&&ReferenceEquals(nextFace.Song?.Cue,upcoming.Cue),"upcoming fixture did not start on the next slide");
   Edit(upcoming,p=>p with{Groups=p.Groups.Select(g=>g.Id==upcoming.Group?g with{Name="Revised refrain"}:g).ToArray()});
   await settle();
   check(ReferenceEquals(upcoming.Cue,engine.Sequence[4].Cue)&&nextName.Text=="Revised refrain"&&
    nextFace.Song?.Section=="Revised refrain","next preview kept an old section after a draft edit");
   SetSundayView(true);await settle();
   check(ReferenceEquals(sundayNext.Song,engine.Sequence[4]),"Sunday preview retained metadata for the previous occurrence");
   SetSundayView(false);await settle();
   check(FoundIndex<0&&!cueHighlight.Shown()&&!cueFindDelay.IsEnabled&&cueFind.Text.Length==0&&
    cueFindCount.Text.Length==0&&string.IsNullOrEmpty(AutomationProperties.GetName(cueFindCount))&&cueFindCount.ToolTip==null,
    "search reset left a highlighted or announced match from another draft");
   same("next section edit");

   // Rebind the very same card after queuing a real automation Invoke.
   await find("5");c=(CueCard)cueCards[4];var stale=new CuePress(c.Cue,c.Index,new Point(8,8),ModifierKeys.None);
   invoke(c).Invoke();
   var song=doc.Library.Single(p=>p.Id==c.Cue.Presentation);var id=c.Cue.CueId;
   var words=c.Cue.Cue.Visual.Elements.First(PublicCueWords);
   var edit=song with{Cues=song.Cues.Select(x=>x.Id==id?x with{Name="Revised part",Notes="private-marker-notes",Disabled=true,
    Visual=x.Visual with{Elements=[..x.Visual.Elements,words with{Id=Guid.NewGuid(),Value="private-marker-transparent",Opacity=0},
     words with{Id=Guid.NewGuid(),Value="private-marker-hidden",Hidden=true},words with{Id=Guid.NewGuid(),Value="private-marker-bound",Binding="Clock"}]}}:x).ToArray()};
   Rebase(doc with{Library=doc.Library.Select(x=>x.Id==song.Id?edit:x).ToArray()});
   await settle();same("stale automation request");
   var disabled=(CueCard)cueCards[4];
   check(!stale.Matches(disabled,new Point(8,8),ModifierKeys.None)&&FoundIndex<0&&cueFind.Text=="","rebind retained a stale pointer or match");
   check(!peer(disabled).IsEnabled()&&peer(disabled).GetItemStatus()==T("Slide turned off"),"disabled cue still advertised as actionable");
   await find("private-marker");check(FoundIndex<0,"notes, hidden text or binding placeholders exposed to cue search");
   await find("LIFT voice");check(FoundIndex==4&&HandleFindKey(Key.Tab,ModifierKeys.None,false),"cannot inspect a disabled search result");
   previewKey(disabled,Key.Enter);previewKey(disabled,Key.Space);same("disabled card with conflicting clicker shortcuts");
   PickView(1);await settle();Realize((CueCard)cueCards[4]);
   var largeText=string.Join(" ",Within<TextBlock>(cueCards[4]).Select(t=>t.Text));
   ShowNext(engine.Sequence[4]);
   check(!nextWords.Text.Contains("private-marker")&&nextWords.Text.Contains(words.Value.Replace('\n',' ').Replace("\r","")),"next preview included hidden, transparent or bound words");
   SyncConsole(engine.State);
   check(largeText.Contains(words.Value)&&!largeText.Contains("private-marker"),"large text and search disagree about public words");
   PickView(0);await settle();

   // A right-click can outlive a draft update. The old index is still valid
   // and enabled here, but now points at a different cue.
   var menu=new ContextMenu();var first=engine.Sequence[0];FillCueMenu(menu,first,0);
   Edit(first,p=>DraftChange.MoveCue(p,first.Group,0,1));await settle();
   check(first.CueId!=engine.Sequence[0].CueId&&!engine.Sequence[0].Cue.Disabled,"stale menu fixture did not reorder the draft");
   Choose(menu,"Take slide");same("stale open menu after reorder");
   check(state.Text==T("Slides changed. Open the menu again."),"stale menu cancelled without operator feedback");
   await find("#"+count);same("search after draft change");
   invoke(cueCards[count-1]).Invoke();await settle();
   check(engine.Cursor==count-1&&engine.State.TakeSerial==live.TakeSerial+1&&progressText.Text==count+" "+T("of")+" "+count,"explicit automation take or final position");
   foreach(var (key,index) in new[]{(Key.Enter,2),(Key.Space,5)}){
    await find("#"+(index+1));
    check(FoundIndex==index&&HandleFindKey(Key.Tab,ModifierKeys.None,false),"Tab did not reach the requested card");
    var before=engine.State.TakeSerial;
    previewKey(cueCards[index],key);
    check(engine.Cursor==index&&!engine.State.AudienceBlack&&engine.State.TakeSerial==before+1,"mapped "+key+" overrode the focused card");
   }
   FillCueMenu(menu,engine.Sequence[0],0);Choose(menu,"Take slide");check(engine.Cursor==0,"fresh menu did not take its cue");
   previewKey(groupStack,Key.Space);check(engine.Cursor==1,"Space clicker stopped working outside a card");
   previewKey(groupStack,Key.Enter);check(engine.State.AudienceBlack,"Enter clicker stopped working outside a card");
   previewKey(groupStack,Key.Enter);check(!engine.State.AudienceBlack,"Enter clicker did not restore the display");
   return "Cue locator verified in wide and compact Show, reflow, repeated occurrences, public word search, black and volunteer modes, stable preview across scrollbar threshold with a display warning, guarded release, card vs clicker shortcuts, title, section and next preview rebind, cleared accessible hints, stale menus and final cue progress";
  }finally{
   if(displayLosses.Remove(interrupted))ShowDisplayLosses();
   if(activeEditorMode!=null)CloseMode();
   if(sundayView)SetSundayView(false);
   ResetCueFind();Width=w;Height=h;LoadWorkspace(prior,pl);ShowPlaylistDetail();PickView(view);
   if(drawer!=mediaVisible)ToggleMedia();
   if(simple)SetSundayView(true);
   engine.Take(0);await settle();
  }
 }
}
#endif
