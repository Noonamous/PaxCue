#if !MAC
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace PresenterStudio;
public partial class MainWindow {
 // Exercise just the menu and its commands, without running media or timing suites.
 async Task<string> VerifySlideCommands(){
  async Task settle(){
   UpdateLayout();await Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);UpdateLayout();
  }
  Must(verify&&outputs.Count==0&&savedWorkspace==null,"requires an isolated rehearsal");
  var sample=SampleService();
  LoadWorkspace(sample,sample.Playlists[0].Id);ShowPlaylistDetail();engine.Take(3);ShowSlide(3);
  await settle();
  var live=engine.State;
  string commands=await VerifySlideMenu(settle);
  var card=(CueCard)cueCards[3];
  var menu=card.ContextMenu??throw new InvalidOperationException("No slide menu");
  FillCardMenu(card,menu);
  var group=menu.Items.OfType<MenuItem>().Single(row=>MenuTitle(row)=="Group");
  var label=menu.Items.OfType<MenuItem>().Single(row=>MenuTitle(row)=="Label color");
  Must(MatchesSwatch(group,card.Cue.Color)&&MatchesSwatch(label,card.Cue.Color)&&
   AutomationProperties.GetItemStatus(group)==card.Cue.Section&&AutomationProperties.GetItemStatus(label)==T("Group")&&
   label.Items.OfType<MenuItem>().Single(row=>row.IsChecked)==label.Items[0],"lost group color, label inheritance or text");
  var multi=new ContextMenu{Resources=Resources,Placement=PlacementMode.Bottom,PlacementTarget=card};
  FillManyMenu(multi,[engine.Sequence[2],engine.Sequence[3]]);
  try{
   multi.IsOpen=true;await settle();
   CheckOperatorPopup(multi,multi,"Multiple slides");
   var paste=multi.Items.OfType<MenuItem>().Single(m=>MenuTitle(m)=="Paste look");
   Must(paste.IsEnabled||paste.ToolTip!=null&&ToolTipService.GetShowOnDisabled(paste),"multiple slides missing Paste look instruction");
   SaveVisual("slide-multiple.png",multi);
   var themes=multi.Items.OfType<MenuItem>().Single(m=>MenuTitle(m)=="Theme");
   SaveVisual("slide-multiple-themes.png",await OpenOperatorSubmenu(themes,settle));
   Must(themes.Items.OfType<MenuItem>().All(m=>m.HasItems),"multi-slide gallery did not split into ranges");
  }finally{multi.IsOpen=false;await settle();}
  Must(outputs.Count==0&&ReferenceEquals(engine.State.Current,live.Current)&&engine.State.TakeSerial==live.TakeSerial&&
   engine.State.Layers.SequenceEqual(live.Layers)&&engine.State.AudienceBlack==live.AudienceBlack,"slide commands altered live output");
  return "PASS "+commands+". Multiple slides and theme ranges fit. No outputs.";
 }

 static void CheckOperatorPopup(FrameworkElement surface,ItemsControl owner,string name){
  surface.UpdateLayout();
  Must(surface.ActualHeight>30&&surface.ActualHeight<=SystemParameters.WorkArea.Height&&surface.ActualWidth<=465,name+" did not fit");
  Must(!Within<ScrollViewer>(surface).Any()&&!Within<ScrollBar>(surface).Any(),name+" introduced a scrolling panel");
  foreach(var row in owner.Items.OfType<MenuItem>()){
   var p=row.TranslatePoint(new Point(),surface);
   Must(row.ActualHeight>=30&&p.Y>=-1&&p.Y+row.ActualHeight<=surface.ActualHeight+1&&
    p.X>=-1&&p.X+row.ActualWidth<=surface.ActualWidth+1,name+" clipped "+MenuTitle(row));
   Must(!row.IsEnabled||row.Focusable,name+" lost keyboard access to "+MenuTitle(row));
  }
 }
 async Task<FrameworkElement> OpenOperatorSubmenu(MenuItem item,Func<Task> settle){
  Must(item.IsEnabled&&item.HasItems,"missing submenu "+MenuTitle(item));
  // Route the key from the highlighted item, just as Down then Right would.
  // A private desktop may place its stationary pointer over the new flyout.
  // Test the closed -> open transition even when hover opened it first.
  FocusManager.SetFocusedElement(FocusManager.GetFocusScope(item),item);
  if(item.IsSubmenuOpen){item.IsSubmenuOpen=false;await settle();}
  item.UpdateLayout();
  var key=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(item),Environment.TickCount,Key.Right){RoutedEvent=Keyboard.KeyDownEvent};
  int opened=0;
  RoutedEventHandler count=(_,e)=>{if(ReferenceEquals(e.OriginalSource,item))opened++;};
  item.SubmenuOpened+=count;
  try{item.RaiseEvent(key);}finally{item.SubmenuOpened-=count;}
  Must(key.Handled&&opened==1,$"Right Arrow did not open {MenuTitle(item)} (role {item.Role}, focus {item.IsFocused}, handled {key.Handled}, opened {opened}, open {item.IsSubmenuOpen})");
  // These extra geometry checks use detached, non-activating popup windows.
  // WPF can retract a flyout when it cannot focus the new HWND. Restore it
  // only here to measure and photograph the rows. Real owner-key navigation
  // is checked independently by --menu-keys and the no-argument launcher.
  var chain=new List<MenuItem>();
  for(var at=item;at!=null;at=at.Parent as MenuItem)chain.Insert(0,at);
  if(chain.Any(i=>!i.IsSubmenuOpen)){
   Must(!chain[0].IsKeyboardFocusWithin,"Right Arrow closed "+MenuTitle(item)+" while the menu had keyboard focus");
   foreach(var at in chain){at.IsSubmenuOpen=true;await settle();}
  }
  await settle();
  var popup=(Popup)item.Template.FindName("PART_Popup",item);
  Must(popup is {IsOpen:true,Child:FrameworkElement},"could not open "+MenuTitle(item));
  var surface=(FrameworkElement)popup.Child;
  CheckOperatorPopup(surface,item,MenuTitle(item));return surface;
 }
 async Task CaptureSlideMenu(ContextMenu menu,Func<Task> settle){
  try{
   menu.IsOpen=true;
   await settle();
   var first=menu.Items.OfType<MenuItem>().First();
   // Verification windows deliberately opt out of system activation. Use the
   // menu's native logical focus scope instead of moving the operator's input.
   FocusManager.SetFocusedElement(menu,first);
   Must(MenuTitle(first)=="Take slide"&&first.IsFocused&&first.Focusable,"Take slide logical focus");
   CheckOperatorPopup(menu,menu,"slide popup");
   Must(menu.ActualHeight<=450,"slide menu exceeds compact work area");
   SaveVisual("slide-menu.png",menu);
   var look=menu.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Appearance");
   SaveVisual("slide-appearance-menu.png",await OpenOperatorSubmenu(look,settle));
   var paste=look.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Paste look");
   Must(paste.IsEnabled||paste.ToolTip!=null&&ToolTipService.GetShowOnDisabled(paste),"unexplained unavailable Paste look");
   var theme=look.Items.OfType<MenuItem>().First();
   var back=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(theme),Environment.TickCount,Key.Left){RoutedEvent=Keyboard.KeyDownEvent};
   Must(look.IsSubmenuOpen,"Appearance closed before Left Arrow");
   theme.RaiseEvent(back);await settle();
   // WPF marks this key handled only when it can also move keyboard focus.
   Must((back.Handled||!menu.IsKeyboardFocusWithin)&&!look.IsSubmenuOpen&&menu.IsOpen,"Left Arrow should return to the slide menu");
   var group=menu.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Group");
   SaveVisual("slide-group-menu.png",await OpenOperatorSubmenu(group,settle));
   group.IsSubmenuOpen=false;await settle();
   var label=menu.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Label color");
   SaveVisual("slide-label-menu.png",await OpenOperatorSubmenu(label,settle));
   Must(label.Items.OfType<MenuItem>().Count(i=>i.IsChecked)==1,"missing or ambiguous active label");
   label.IsSubmenuOpen=false;await settle();
   var motion=menu.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Motion");
   SaveVisual("slide-motion-menu.png",await OpenOperatorSubmenu(motion,settle));
   var transition=motion.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Transition");
   SaveVisual("slide-transition-menu.png",await OpenOperatorSubmenu(transition,settle));
   var shape=transition.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Shape");
   await OpenOperatorSubmenu(shape,settle);
   Must(shape.Items.OfType<MenuItem>().Any(i=>MenuTitle(i)=="Circle open"),"transition family lost commands");
  }finally{menu.IsOpen=false;await settle();}
 }
 static bool MatchesSwatch(MenuItem row,string color)=>row.Icon is Border {Background:SolidColorBrush b}&&b.Color==Tone(color).Color;
 async Task VerifyOperatorPopups(CueCard card,Func<Task> settle){
  var menu=card.ContextMenu??throw new InvalidOperationException("No slide context menu");
  FillCueMenu(menu,card.Cue,card.Index);
  var group=menu.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Group");
  var label=menu.Items.OfType<MenuItem>().Single(i=>MenuTitle(i)=="Label color");
  Must(MatchesSwatch(group,card.Cue.Color)&&MatchesSwatch(label,"#FCE684")&&AutomationProperties.GetItemStatus(group)==card.Cue.Section&&
   AutomationProperties.GetItemStatus(label)=="#FCE684","missing group or label status");
  var current=label.Items.OfType<MenuItem>().Single(i=>i.IsChecked);
  Must(MatchesSwatch(current,"#FCE684")&&MatchesSwatch(label.Items.OfType<MenuItem>().First(),card.Cue.Color),"custom label or inherited preview changed");
  menu.PlacementTarget=card;menu.Placement=PlacementMode.Bottom;
  await CaptureSlideMenu(menu,settle);
  await VerifyMenuRanges(card,settle);
 }
 async Task VerifyMenuRanges(CueCard card,Func<Task> settle){
  await VerifyOperatorMenuEdges(card,settle);
  // Stress arbitrary preset names and multiple tiers with compact 480 DIP bounds.
  var used=-1;
  var choices=Enumerable.Range(0,417).Select(i=>Item("Preset "+(i+1).ToString("D3"),()=>used=i,i==344)).ToArray();
  choices[12].IsEnabled=false;
  var list=Sub("Presets",choices);
  FitMenuChoices(list,480);
  IEnumerable<MenuItem> leaves(ItemsControl host){
   Must(host.Items.Count<=14,"oversized compact submenu");
   foreach(var child in host.Items.OfType<MenuItem>()){
    if(child.HasItems){foreach(var item in leaves(child))yield return item;}
    else yield return child;
   }
  }
  // 13 rows fit the 480 DIP bound on their own, but not with six separators.
  // A range with all 13 children used to subdivide into itself indefinitely.
  var divided=new MenuItem();
  for(int i=0;i<13;i++){
   if(i>0&&i%2==0)divided.Items.Add(new Separator());
   divided.Items.Add(Item($"Command {i}",()=>{}));
  }
  var ordered=divided.Items.OfType<MenuItem>().ToArray();
  FitMenuChoices(divided,480);
  Must(divided.Items.Count==2&&leaves(divided).SequenceEqual(ordered),"separator overflow did not produce two intact ranges");
  Must(leaves(list).SequenceEqual(choices)&&choices[344].IsChecked&&!choices[12].IsEnabled,"lost command order, check or disabled state");
  var popup=new ContextMenu{Resources=Resources,PlacementTarget=card,Placement=PlacementMode.Top};
  var saved=Sub("Saved",Enumerable.Range(1,65).Select(i=>Item("Theme "+i.ToString("D2"),()=>used=i)));
  var longName="Saved theme "+new string('W',105);
  var wide=Sub("Long names",[Item(longName,()=>used=99)]);
  popup.Items.Add(list);popup.Items.Add(saved);popup.Items.Add(wide);
  try{
   popup.IsOpen=true;await settle();
   await OpenOperatorSubmenu(wide,settle);
   var longItem=wide.Items.OfType<MenuItem>().Single();
   Must(Equals(longItem.ToolTip,longName)&&MenuTitle(longItem)==longName,"long item lost its complete name");
   wide.IsSubmenuOpen=false;await settle();
   SaveVisual("slide-saved-menu.png",await OpenOperatorSubmenu(saved,settle));
   Must(saved.Items.Count<=21&&saved.Items.OfType<MenuItem>().All(i=>i.HasItems),"runtime menu did not split the saved list");
   var end=saved.Items.OfType<MenuItem>().Last();
   await OpenOperatorSubmenu(end,settle);
   end.Items.OfType<MenuItem>().Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   Must(used==65,"last menu choice lost its original target");
  }finally{popup.IsOpen=false;await settle();}
 }

 async Task VerifyOperatorMenuEdges(CueCard card,Func<Task> settle){
  var origin=card.PointToScreen(new Point());
  var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)origin.X,(int)origin.Y)).WorkingArea;
  var dpi=VisualTreeHelper.GetDpi(card);
  // Detached PlacementTarget is the pattern toolbar menus use. Also check a
  // caller-imposed 460 DIP cap, as used by the team picker.
  foreach(var (x,y) in new[]{(screen.Left+4,screen.Top+4),(screen.Right-4,screen.Bottom-4)}){
   var menu=new ContextMenu{PlacementTarget=card,Placement=PlacementMode.RelativePoint,
    HorizontalOffset=(x-origin.X)/dpi.DpiScaleX,VerticalOffset=(y-origin.Y)/dpi.DpiScaleY,MaxHeight=460};
   for(int i=0;i<24;i++)menu.Items.Add(Item("Toolbar command "+(i+1),()=>{}));
   try{
    menu.IsOpen=true;await settle();
    CheckOperatorPopup(menu,menu,"edge popup");
    var page=menu.Items.OfType<MenuItem>().First();
    Must(page.HasItems,"anchored menu did not split");
    var flyout=await OpenOperatorSubmenu(page,settle);
    foreach(var box in new FrameworkElement[]{menu,flyout}){
     var a=box.PointToScreen(new Point());var b=box.PointToScreen(new Point(box.ActualWidth,box.ActualHeight));
     Must(a.X>=screen.Left-1&&a.Y>=screen.Top-1&&b.X<=screen.Right+1&&b.Y<=screen.Bottom+1,
      $"edge menu left work area at {x},{y} ({a} to {b}, expected {screen})");
    }
   }finally{menu.IsOpen=false;await settle();}
  }
 }
}
#endif
