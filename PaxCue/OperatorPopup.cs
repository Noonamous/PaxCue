#if !MAC
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PresenterStudio;

// A popup on a non-activating desktop can be visible without taking Win32
// focus. Mark its current row without requesting focus in a second HWND.
// A failed focus request on a submenu item closes the entire flyout in WPF.
internal static class MenuNavigation {
 public static readonly DependencyProperty OwnerSelectedProperty=DependencyProperty.RegisterAttached(
  "OwnerSelected",typeof(bool),typeof(MenuNavigation),new FrameworkPropertyMetadata(false));
 public static bool GetOwnerSelected(DependencyObject item)=>(bool)item.GetValue(OwnerSelectedProperty);
 public static void SetOwnerSelected(DependencyObject item,bool selected)=>item.SetValue(OwnerSelectedProperty,selected);
}

public partial class MainWindow {
 // The same menu can be opened from an edge toolbar, a card or another popup.
 // Size against its actual monitor (working area is pixels, WPF layout is in DIPs).
 void FitOperatorPopup(object sender,RoutedEventArgs e){
  if(sender is not ItemsControl menu||!ReferenceEquals(e.OriginalSource,menu))return;
  var anchor=(menu as ContextMenu)?.PlacementTarget??menu;
  double height=SystemParameters.WorkArea.Height;
  if(PresentationSource.FromVisual(anchor)!=null){
   var at=anchor.PointToScreen(new Point(0,0));
   var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)at.X,(int)at.Y));
   height=screen.WorkingArea.Height/VisualTreeHelper.GetDpi(anchor).DpiScaleY;
  }
  if(menu is ContextMenu)height=Math.Min(height,menu.MaxHeight+28);
  FitMenuChoices(menu,height);
  if(menu is ContextMenu popup&&anchor is CueCard card&&ReferenceEquals(card.ContextMenu,popup))
   TrackSlidePopup(popup,card);
 }

 ContextMenu? openSlideMenu;
 Action? endSlideMenu;
 void TrackSlidePopup(ContextMenu popup,CueCard card){
  endSlideMenu?.Invoke();
  openSlideMenu=popup;
  var help=AutomationProperties.GetHelpText(card);
  var cue=card.Cue;
  endSlideMenu=finish;
  popup.Closed+=closed;
  popup.PreviewMouseDown+=resumeNative;
  popup.GotKeyboardFocus+=resumeNative;
  void resumeNative(object sender,RoutedEventArgs args)=>clearChoice();
  void clearChoice(){
   if(ownerChoice==null||!ReferenceEquals(openSlideMenu,popup))return;
   if(ReferenceEquals(card.Cue,cue))AutomationProperties.SetHelpText(card,help);
   ownerChoice=null;
  }
  void closed(object sender,RoutedEventArgs args)=>finish();
  void finish(){
   popup.Closed-=closed;
   popup.PreviewMouseDown-=resumeNative;
   popup.GotKeyboardFocus-=resumeNative;
   clearChoice();
   openSlideMenu=null;endSlideMenu=null;
  }
  // Windows can leave focus on the card while its context menu is opening.
  // Wait for the popup source to exist before asking WPF for menu focus.
  if(card.IsKeyboardFocused)Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
   if(popup.IsOpen&&card.IsKeyboardFocused&&!popup.IsKeyboardFocusWithin)popup.Focus();
  }));
 }

 void ShowSlideCommands(CueCard card){
  if(sundayView||activeEditorMode!=null||card.ContextMenu is not {} menu||
     !card.IsVisible||!card.IsEnabled||card.Index<0||card.Index>=cueCards.Count||cueCards[card.Index]!=card)return;
  FillCardMenu(card,menu);
  menu.PlacementTarget=card;
  menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Center;
  menu.Closed+=restore;
  void restore(object sender,RoutedEventArgs e){
   menu.Closed-=restore;
   menu.ClearValue(ContextMenu.PlacementTargetProperty);
   menu.ClearValue(ContextMenu.PlacementProperty);
  }
  menu.IsOpen=true;
 }

 // If the OS keeps focus on the owner, route navigation to the logical menu
 // selection. Do not promote a merely open menu to an implicit "Take slide".
 MenuItem? ownerChoice {
  get;
  set {
   if(field!=null)MenuNavigation.SetOwnerSelected(field,false);
   field=value;
   if(field!=null)MenuNavigation.SetOwnerSelected(field,true);
  }
 }
 void RouteOwnerMenuKey(ContextMenu menu,Key key,bool repeat){
  if(menu.PlacementTarget is not CueCard card)return;
  void dismiss(){
   // Popup.Closed runs after the close animation. Restore the card's help
   // synchronously, before a command can rebind this card or open an editor.
   endSlideMenu?.Invoke();
   menu.IsOpen=false;
  }
  var current=ownerChoice;
  if(current!=null&&!current.IsVisible)current=null;
  ItemsControl level=current?.Parent as ItemsControl??menu;
  var rows=level.Items.OfType<MenuItem>().Where(row=>row.IsEnabled&&row.Visibility==Visibility.Visible&&row.Focusable).ToArray();
  void enter(MenuItem? row){
   if(row==null)return;
   foreach(var sibling in (row.Parent as ItemsControl)?.Items.OfType<MenuItem>()??[]){
    if(!ReferenceEquals(sibling,row)&&sibling.IsSubmenuOpen)sibling.IsSubmenuOpen=false;
   }
   ownerChoice=row;
   if(card.IsKeyboardFocused&&!row.IsKeyboardFocused){
    string name=MenuTitle(row);
    string value=AutomationProperties.GetItemStatus(row);
    if(value.Length>0)name+=" · "+value;
    AutomationProperties.SetHelpText(card,name);
    System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(card)?.RaiseNotificationEvent(
     AutomationNotificationKind.Other,
     AutomationNotificationProcessing.MostRecent,name,"SlideMenu");
   }
  }
  switch(key){
   case Key.Escape:
   case Key.Left:
    if(current?.IsSubmenuOpen==true)current.IsSubmenuOpen=false;
    else if(level is MenuItem parent){parent.IsSubmenuOpen=false;enter(parent);}
    else if(key==Key.Escape)dismiss();
    break;
   case Key.Home:enter(rows.FirstOrDefault());break;
   case Key.End:enter(rows.LastOrDefault());break;
   case Key.Tab:case Key.Up:case Key.Down:
    if(rows.Length==0)break;
    var index=Array.IndexOf(rows,current);
    bool back=key==Key.Up||key==Key.Tab&&Keyboard.Modifiers==ModifierKeys.Shift;
    enter(rows[back?(index<=0?rows.Length-1:index-1):(index+1)%rows.Length]);
    break;
   case Key.Right:case Key.Enter:case Key.Space:
    if(current is not {IsEnabled:true,IsVisible:true}||repeat)break;
    if(current.HasItems){
     current.IsSubmenuOpen=true;
     current.UpdateLayout();
     enter(current.Items.OfType<MenuItem>().FirstOrDefault(row=>row.IsEnabled&&row.Visibility==Visibility.Visible&&row.Focusable));
    }else if(key!=Key.Right){
     dismiss();
     current.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,current));
    }
    break;
  }
 }

 // Keep small lists untouched. User-defined groups, presets, themes and actions
 // can be arbitrarily long. Split them into named ranges, retaining each original
 // MenuItem (including its closures, disabled state, automation name and key).
 static void FitMenuChoices(ItemsControl menu,double height){
  if(menu.ItemsSource!=null)return;
  var rows=menu.Items.OfType<MenuItem>().ToArray();
  foreach(var row in rows){
   var name=MenuTitle(row);
   var status=AutomationProperties.GetItemStatus(row);
   if(row.ToolTip==null&&(name.Length>40||status.Length>15))
    row.ToolTip=status.Length==0?name:name+" · "+status;
  }
  // 31 DIP items, 9 DIP rules, 12 DIP frame. Allow for rounding and taskbar edges.
  var budget=Math.Min(710,height-28);
  if(32*rows.Length+9*(menu.Items.Count-rows.Length)+12<=budget||rows.Length<3)return;
  int limit=Math.Max(3,(int)((budget-12)/32));
  int span=limit;
  while((rows.Length-1)/span>=limit)span*=limit;
  // A few separators can overflow a panel whose rows alone would fit.
  // Always split into at least two smaller ranges before recursing.
  int pages=Math.Max(2,1+(rows.Length-1)/span);
  span=1+(rows.Length-1)/pages;
  var items=menu.Items.Cast<object>().ToArray();
  int index=0;
  for(int start=0;start<rows.Length;start+=span){
   int end=Math.Min(start+span,rows.Length);
   var first=MenuTitle(rows[start]);var last=MenuTitle(rows[end-1]);
   string ordinal=$"{start+1}–{end}";
   string name=first==last?Short(first):Short(first)+" – "+Short(last);
   var page=new MenuItem{Header=name,ToolTip=first+" – "+last};
   AutomationProperties.SetItemStatus(page,ordinal);
   AutomationProperties.SetName(page,name+" ("+ordinal+")");
   // Never clear the parent while it is open. WPF would close the popup.
   menu.Items.Add(page);
   for(;index<items.Length&&(end==rows.Length||items[index]!=rows[end]);index++){
    var item=items[index];menu.Items.RemoveAt(0);
    if(item is Separator&&(page.Items.Count==0||index+1==items.Length||items[index+1]==rows.ElementAtOrDefault(end)))continue;
    if(item is MenuItem {IsChecked:true})page.IsChecked=true;
    page.Items.Add(item);
   }
   FitMenuChoices(page,height);
  }
  static string Short(string s){
   var value=new StringInfo(s.TrimEnd('…'));
   return value.LengthInTextElements>19?value.SubstringByTextElements(0,18)+"…":value.String;
  }
 }

 static string MenuTitle(MenuItem item){
  var name=AutomationProperties.GetName(item);
  return string.IsNullOrEmpty(name)?item.Header switch { TextBlock t=>t.Text,string s=>s,_=>"" }:name;
 }
}
#endif
