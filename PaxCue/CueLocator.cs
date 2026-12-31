#if !MAC
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // The locator is an operator-only overlay. It never selects a playlist, calls
 // ManualTake or changes the engine cursor. Repeated sections stay separate.
 readonly TextBox cueFind=new(){MaxLength=120,MinHeight=30,FontSize=13,Padding=new Thickness(30,2,8,2),VerticalAlignment=VerticalAlignment.Center};
 readonly DispatcherTimer cueFindDelay=new(){Interval=TimeSpan.FromMilliseconds(90)};
 readonly TextBlock cueFindCount=Ui.Words("",12,Ui.Sky,true),cueReturnLabel=Ui.Words("",12,Ui.Text,true);
 readonly TextBlock cueFindHint=Ui.Words("",13);
 readonly Border cueFindShortcut=new(){IsHitTestVisible=false,CornerRadius=new CornerRadius(4),
  BorderBrush=Ui.Edge,BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,
  HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,7,0),Padding=new Thickness(4,0,4,1),Child=Ui.Words("Ctrl+G",11,Ui.Soft)};
 readonly Rectangle cueHighlight=new(){IsHitTestVisible=false,Visibility=Visibility.Collapsed,HorizontalAlignment=HorizontalAlignment.Left,
  VerticalAlignment=VerticalAlignment.Top,RadiusX=12,RadiusY=12,StrokeThickness=1.5,StrokeDashArray=new DoubleCollection{4,2},Stroke=Ui.Sky,RenderTransform=new TranslateTransform()};
 Button cueReturn=null!,cueBack=null!,cueForward=null!,cueReset=null!;
 IReadOnlyList<Occurrence>? locatorSource;
 CueCard? cueTabTarget;
 int[] cueResults=[];
 int cueResult=-1;
 int FoundIndex=>cueResult>=0&&cueResult<cueResults.Length?cueResults[cueResult]:-1;

 void BuildCueLocator(DockPanel foot,StackPanel make,StackPanel views,Slider zoom){
  // One Tab stop for the cue area, including its song headers. Individual
  // cards still expose Invoke to automation and accept direct keyboard focus.
  KeyboardNavigation.SetTabNavigation(groupStack,KeyboardNavigationMode.Once);
  DockPanel.SetDock(make,Dock.Left);
  var row=new DockPanel{Margin=new Thickness(5,0,6,0)};
  foot.Children.Add(row);
  var position=new StackPanel{Orientation=Orientation.Horizontal};
  var target=Icon("\uE81D",13,Ui.Sky);
  target.Margin=new Thickness(0,0,6,0);
  position.Children.Add(target);position.Children.Add(cueReturnLabel);
  cueReturn=Btn("",ReturnToCue);cueReturn.Content=position;
  cueReturn.Background=Brushes.Transparent;cueReturn.BorderBrush=Brushes.Transparent;cueReturn.MinHeight=30;
  cueReturn.Margin=new Thickness(5,0,0,0);cueReturn.Padding=new Thickness(8,0,8,0);
  cueReturn.ToolTip=T("Return to the current cue")+"  (Ctrl+Home)";
  AutomationProperties.SetName(cueReturn,T("Return to the current cue"));
  DockPanel.SetDock(cueReturn,Dock.Right);row.Children.Add(cueReturn);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(4,0,0,0)};
  DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);
  cueFindCount.Margin=new Thickness(3,0,4,0);
  AutomationProperties.SetLiveSetting(cueFindCount,AutomationLiveSetting.Polite);
  actions.Children.Add(cueFindCount);
  cueBack=IconButton("\uE70E",T("Previous match"),()=>MoveMatch(-1),12);
  cueForward=IconButton("\uE70D",T("Next match"),()=>MoveMatch(1),12);
  cueReset=IconButton("\uE711",T("Clear cue search"),()=>{ResetCueFind();cueFind.Focus();},11);
  foreach(var b in new[]{cueBack,cueForward,cueReset}){b.Width=28;b.MinHeight=28;b.Margin=new Thickness(0);actions.Children.Add(b);}

  var field=new Grid();field.Children.Add(cueFind);row.Children.Add(field);
  var lens=Icon("\uE721",14,TextMuted);lens.HorizontalAlignment=HorizontalAlignment.Left;
  lens.Margin=new Thickness(10,0,0,0);lens.IsHitTestVisible=false;field.Children.Add(lens);
  field.Children.Add(cueFindShortcut);cueFind.SizeChanged+=(_,_)=>SyncCueHint();
  cueFindHint.Foreground=TextMuted;
  cueFindHint.IsHitTestVisible=false;field.Children.Add(cueFindHint);
  AutomationProperties.SetName(cueFind,T("Find a cue"));
  cueFind.ToolTip=T("Enter moves between matches. Tab focuses the slide. Esc returns to the current cue.");
  AutomationProperties.SetHelpText(cueFind,(string)cueFind.ToolTip);
  void fit(){
   double w=foot.ActualWidth;
   bool active=cueFind.Text.Length!=0;
   SyncCueHint();
   actions.Visibility=active?Visibility.Visible:Visibility.Collapsed;
   zoom.Visibility=w>=(active?695:536)&&!tableView?Visibility.Visible:Visibility.Collapsed;
   views.Visibility=w>=(active?549:384)?Visibility.Visible:Visibility.Collapsed;
   make.Visibility=w>=(active?408:312)?Visibility.Visible:Visibility.Collapsed;
   cueReturn.Visibility=active&&w<342?Visibility.Collapsed:Visibility.Visible;
  }
  foot.SizeChanged+=(_,_)=>fit();viewTabs!.SelectionChanged+=(_,_)=>fit();fit();
  cueFind.TextChanged+=(_,_)=>{
   ClearOrderLocation();
   fit();cueFindDelay.Stop();cueResults=[];cueResult=-1;PlaceCueMatch();
   cueBack.IsEnabled=cueForward.IsEnabled=false;cueFindCount.Text="";
   cueFindCount.ToolTip=null;AutomationProperties.SetName(cueFindCount,"");
   if(cueFind.Text.Trim().Length!=0)cueFindDelay.Start();
  };
  cueFindDelay.Tick+=(_,_)=>FindCues();
  cueFind.PreviewKeyDown+=(_,e)=>{
   if(HandleFindKey(e.Key,Keyboard.Modifiers,e.IsRepeat))e.Handled=true;
  };

  // Search outlines the entire cue, including its caption. It is deliberately
  // distinct from the solid live frame and cannot intercept a mouse press.
  ((Grid)cueScroll!.Content).Children.Add(cueHighlight);
  groupStack.LayoutUpdated+=(_,_)=>{if(LocatedIndex>=0)PlaceCueMatch();};
  // A shrinking drawer or narrower screen can re-wrap a whole song. Track
  // the cue that was actually visible, so a resize does not undo a deliberate
  // scroll ahead or pull an operator away from a search or a focused cue.
  CueKey? visible=null;
  CueCard? pending=null;
  CueCard? anchor(){
   if(sundayView||browsing||activeEditorMode!=null||LocatedIndex>=0)return null;
   if(Keyboard.FocusedElement is CueCard focus&&CardAtIndex(focus.Index)==focus)return focus;
   if(chosenSlides.Count>0)return CardAtIndex(chosenAnchor);
   return CardAtIndex(engine.BetweenGroups?engine.NextIndex:engine.Cursor);
  }
  cueScroll.ScrollChanged+=(_,e)=>{
   ShowOrderTarget();
   bool resized=e.ViewportWidthChange!=0||e.ViewportHeightChange!=0;
   var card=anchor();
   if(card!=null&&CardPlace(card) is Rect r){
    var key=KeyOf(card.Cue);
    double oldTop=e.VerticalOffset-e.VerticalChange;
    bool wasHere=visible==key||r.Bottom>oldTop&&r.Top<oldTop+e.ViewportHeight-e.ViewportHeightChange;
    visible=r.Bottom>e.VerticalOffset&&r.Top<e.VerticalOffset+e.ViewportHeight?key:null;
    if(mediaVisible&&resized&&wasHere&&pending!=card){
     pending=card;
     Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
      if(pending!=card)return;
      pending=null;
      if(mediaVisible&&anchor()==card&&CardPlace(card) is Rect settled)FitCue(settled);
     }));
    }
   }else visible=null;
   if(!resized&&e.ExtentHeightChange==0){
    if(e.VerticalChange!=0)pending=null;
    return;
   }
   if(e.ViewportHeightChange!=0)ResizeCards();
   if(!sundayView&&CardAtIndex(LocatedIndex) is CueCard match&&CardPlace(match) is Rect bounds)FitCue(bounds);
  };
 }

 // TextBox.Clear can enter the WPF editing pipeline even with an empty value.
 // New sequences arrive on each draft edit, so keep that path free of text edits.
 void ResetCueFind(){
  if(cueFind.Text.Length!=0)cueFind.Text=string.Empty;
 }

 void SyncCueHint(){
  bool plain=cueFind.Text.Length==0;
  bool showKey=plain&&cueFind.ActualWidth>=210&&AutomationProperties.GetAcceleratorKey(cueFind)=="Ctrl+G";
  cueFindShortcut.Visibility=showKey?Visibility.Visible:Visibility.Collapsed;
  cueFindHint.Visibility=plain?Visibility.Visible:Visibility.Collapsed;
  cueFindHint.Text=cueFind.ActualWidth<152?T("Find a cue"):T("Cue # or words");
  cueFindHint.Margin=new Thickness(31,0,showKey?62:7,0);
 }
 void SyncCueLocator(){
  if(cueReturn==null)return;
  var list=engine.Sequence;
  if(!ReferenceEquals(locatorSource,list)){
   locatorSource=list;
   ClearOrderLocation();ResetCueFind();
   bool available=ShortcutRules.Find(doc,"Ctrl+G")==null;
   AutomationProperties.SetAcceleratorKey(cueFind,available?"Ctrl+G":"");
   SyncCueHint();
  }
  int i=engine.Cursor;
  bool found=i>=0&&i<list.Count;
  cueReturn.IsEnabled=found;
  cueReturnLabel.Text=(found?(i+1).ToString():"–")+" / "+list.Count;
  AutomationProperties.SetItemStatus(cueReturn,found?cueReturnLabel.Text+"  "+list[i].Title+"  "+list[i].Cue.Name:cueReturnLabel.Text);
  var target=CardAtIndex(found?i:0);
  if(!ReferenceEquals(cueTabTarget,target)){
   if(cueTabTarget!=null)cueTabTarget.ClearValue(KeyboardNavigation.TabIndexProperty);
   cueTabTarget=target;
   if(target!=null)KeyboardNavigation.SetTabIndex(target,0);
  }
 }

 CueCard? CardAtIndex(int i)=>i>=0&&i<cueCards.Count&&i<engine.Sequence.Count&&cueCards[i] is CueCard c&&
  c.Index==i&&ReferenceEquals(c.Cue,engine.Sequence[i])?c:null;

 // Match public slide words and headings, never private notes, paths or action arguments.
 static int[] FindCueNumbers(IReadOnlyList<Occurrence> slides,string query){
  string text=query.Trim();
  if(text.Length==0)return [];
  if(text[0]=='#'||text.All(char.IsAsciiDigit)){
   var digits=text[0]=='#'?text.AsSpan(1).Trim():text.AsSpan();
   return int.TryParse(digits,out int n)&&n>=1&&n<=slides.Count?[n-1]:[];
  }
  var terms=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
  var matches=new List<int>();
  for(int i=0;i<slides.Count;i++){
   var o=slides[i];bool hit=true;
   foreach(string term in terms){
    if(o.Title.Contains(term,StringComparison.OrdinalIgnoreCase)||o.Section.Contains(term,StringComparison.OrdinalIgnoreCase)||
       o.Cue.Name.Contains(term,StringComparison.OrdinalIgnoreCase))continue;
    bool lyric=false;
    foreach(var part in o.Cue.Visual.Elements)
     if(PublicCueWords(part)&&part.Value.Contains(term,StringComparison.OrdinalIgnoreCase)){lyric=true;break;}
    if(!lyric){hit=false;break;}
   }
   if(hit)matches.Add(i);
  }
  return matches.ToArray();
 }
 void FindCues(){
  cueFindDelay.Stop();
  if(!ReferenceEquals(locatorSource,engine.Sequence))return;
  cueResults=FindCueNumbers(engine.Sequence,cueFind.Text);
  cueResult=cueResults.Length==0?-1:0;
  ShowCueMatch();
 }
 void MoveMatch(int delta){
  if(cueFindDelay.IsEnabled){FindCues();return;}
  if(cueResults.Length==0)return;
  cueResult=(cueResult+delta+cueResults.Length)%cueResults.Length;
  ShowCueMatch();
 }
 void ShowCueMatch(){
  var c=CardAtIndex(FoundIndex);
  cueBack.IsEnabled=cueForward.IsEnabled=cueResults.Length>1;
  cueFindCount.Text=c==null?T("No match"):$"{cueResult+1} / {cueResults.Length}";
  var match=c==null?cueFindCount.Text:cueFindCount.Text+", "+AutomationProperties.GetName(c);
  AutomationProperties.SetName(cueFindCount,match);cueFindCount.ToolTip=match;
  if(c!=null)RevealCue(c,false);
  PlaceCueMatch();
  if(AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
   UIElementAutomationPeer.CreatePeerForElement(cueFindCount)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
 }
 void PlaceCueMatch(){
  if(CardAtIndex(LocatedIndex) is not CueCard c||CardPlace(c) is not Rect at){
   cueHighlight.Visibility=Visibility.Collapsed;return;
  }
  var move=(TranslateTransform)cueHighlight.RenderTransform;
  move.X=at.X-2;move.Y=at.Y-2;
  cueHighlight.Width=at.Width+4;cueHighlight.Height=at.Height+4;cueHighlight.Visibility=Visibility.Visible;
 }
 void RevealCue(CueCard card,bool focus){
  Realize(card);groupStack.UpdateLayout();
  if(CardPlace(card) is Rect r)FitCue(r);
  if(focus)card.Focus();
 }
 void FitCue(Rect r){
  if(cueScroll==null||cueScroll.ViewportHeight<=0)return;
  var top=cueScroll.VerticalOffset;var height=cueScroll.ViewportHeight;
  if(r.Top<top+3||r.Bottom>top+height-3)
   cueScroll.ScrollToVerticalOffset(Math.Max(0,r.Top-Math.Max(3,(height-r.Height)/2)));
 }
 void ReturnToCue(){
  ClearOrderLocation();ResetCueFind();
  if(CardAtIndex(engine.Cursor) is CueCard current)RevealCue(current,true);
  else if(CardAtIndex(0) is CueCard first)RevealCue(first,true);
  else setList.Focus();
 }
 bool HandleFindKey(Key key,ModifierKeys mods,bool repeat){
  if((key==Key.Escape&&mods==ModifierKeys.None)||(key==Key.Home&&mods==ModifierKeys.Control)){
   if(!repeat)ReturnToCue();return true;
  }
  if(key==Key.Tab&&mods==ModifierKeys.None){
   if(cueFindDelay.IsEnabled)FindCues();
   if(CardAtIndex(FoundIndex) is not CueCard match)return false;
   if(!repeat)RevealCue(match,true);return true;
  }
  if((key==Key.Enter&&mods is ModifierKeys.None or ModifierKeys.Shift)||(key is Key.Up or Key.Down&&mods==ModifierKeys.None)){
   if(!repeat)MoveMatch(key==Key.Up||mods==ModifierKeys.Shift?-1:1);return true;
  }
  return false;
 }
 bool TryLocate(Key key,ModifierKeys mods,OperatorInputFocus focus,bool repeat){
  if(mods!=ModifierKeys.Control||sundayView)return false;
  if(key==Key.G&&ShortcutRules.Find(doc,"Ctrl+G")==null){
   if(!repeat){cueFind.Focus();cueFind.SelectAll();}
   return true;
  }
  if(focus!=OperatorInputFocus.Show)return false;
  if(key==Key.Home){if(!repeat)ReturnToCue();return true;}
  if(key is not (Key.Left or Key.Right)||Keyboard.FocusedElement is not CueCard card||CardAtIndex(card.Index)!=card)return false;
  if(CardAtIndex(card.Index+(key==Key.Left?-1:1)) is CueCard next){ResetCueFind();RevealCue(next,true);}
  return true;
 }
}
#endif
