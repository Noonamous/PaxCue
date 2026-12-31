using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 internal static OperatorInputFocus InputFocus(DependencyObject? source){
  var context=OperatorInputFocus.Show;
  for(var p=source;p!=null;p=p is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p)){
   if(p is TextBoxBase or PasswordBox or ComboBox or ComboBoxItem or MenuItem or MenuBase)return OperatorInputFocus.Editing;
   if(p is Selector or ListBoxItem or TreeViewItem or Slider or Thumb or ScrollBar or ButtonBase or TabItem)context=OperatorInputFocus.Navigation;
  }
  return context;
 }
 static string Character(Key key)=>key>=Key.A&&key<=Key.Z?key.ToString():key>=Key.D0&&key<=Key.D9?((int)key-(int)Key.D0).ToString():key>=Key.NumPad0&&key<=Key.NumPad9?((int)key-(int)Key.NumPad0).ToString():"";
 /// <summary>Keys that clickers and foot pedals send. They only work on the Show screen, never while typing or in a list.</summary>
 internal static string? PlainKey(Key key)=>key switch{Key.Space=>"Space",Key.Enter=>"Enter",Key.Up=>"Up",Key.Down=>"Down",Key.Home=>"Home",Key.End=>"End",Key.Back=>"Backspace",Key.OemPeriod=>"Period",Key.OemComma=>"Comma",_=>null};
 internal static string? Gesture(Key key,ModifierKeys mods){
  if((mods&~(ModifierKeys.Control|ModifierKeys.Shift))!=0)return null;
  var name=key>=Key.F1&&key<=Key.F24?key.ToString():Character(key);if(name=="")return null;
  return ShortcutRules.Canonical(((mods&ModifierKeys.Control)!=0?"Ctrl+":"")+((mods&ModifierKeys.Shift)!=0?"Shift+":"")+name);
 }
 bool PreviewOperatorKey(KeyEventArgs e){
  var key=e.Key==Key.System?e.SystemKey:e.Key;
#if !MAC
  // An open slide menu owns navigation. Never fall through to a live cue or
  // a clicker binding just because Windows retained focus on the owner.
  if(openSlideMenu is {IsOpen:true} menu){
   if(Keyboard.Modifiers==ModifierKeys.None&&key is Key.F8 or Key.F9 or Key.F10)
    return DispatchOperatorKey(key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);
   if(!menu.IsKeyboardFocusWithin){
    if(Keyboard.Modifiers==ModifierKeys.None||key==Key.Tab&&Keyboard.Modifiers==ModifierKeys.Shift)
     RouteOwnerMenuKey(menu,key,e.IsRepeat);
    return true;
   }
   return false;
  }
  if(e.OriginalSource is CueCard target&&key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){
   if(!e.IsRepeat)Attempt(()=>ShowSlideCommands(target));
   return true;
  }
#endif
  if((orderBar?.IsKeyboardFocusWithin==true||arrangeButton?.IsKeyboardFocusWithin==true)&&
     (key is Key.Space or Key.Enter or Key.Delete or Key.Left or Key.Right or Key.Home or Key.End or Key.Escape or Key.Up or Key.Down))return false;
#if !MAC
  // A card reached by Tab owns its activation keys. Never let an unavailable
  // card fall through to a clicker mapping for a different slide or blackout.
  if(e.OriginalSource is AccessibleCueCard card&&key is Key.Enter or Key.Space){
   // The Bible is the one editor with takeable slides. A stale search result
   // or a Show card behind another mode must never be activated here.
   bool verse = bibleMode is { Ready: true } bible && card is CueCard item &&
    item.IsVisible && item.Index >= 0 && item.Index < bible.Run.Length &&
    ReferenceEquals(bible.Run[item.Index],item.Cue) && bible.Cards.Contains(item);
   if(activeEditorMode==null||verse)card.ActivateFromKeyboard(Keyboard.Modifiers,e.IsRepeat);
   return true;
  }
#endif
  return DispatchOperatorKey(key,Keyboard.Modifiers,e.IsRepeat,InputFocus(e.OriginalSource as DependencyObject));
 }
 bool DispatchOperatorKey(Key key,ModifierKeys mods,bool repeat,OperatorInputFocus focus){
  bool Run(Action action){if(!repeat)Attempt(action);return true;}
  // The safety keys never type anything, so they work everywhere, including while editing.
  if(mods==ModifierKeys.None){if(key==Key.F8)return Run(ManualBlack);if(key==Key.F9)return Run(ManualClear);if(key==Key.F10)return Run(StopAutomation);}
  if(key==Key.OemComma&&mods==ModifierKeys.Control&&!sundayView)return Run(SessionSettings);
  if(activeEditorMode!=null||focus==OperatorInputFocus.Editing)return false;
#if !MAC
  if(TryLocate(key,mods,focus,repeat))return true;
#endif
  // A clicker has to work wherever the volunteer last clicked, so buttons and the service list do not hold on to the keys.
  if(sundayView){focus=OperatorInputFocus.Show;if(mods is ModifierKeys.Control or (ModifierKeys.Control|ModifierKeys.Shift)&&key is Key.F or Key.O or Key.S or Key.P or Key.Z or Key.Y)return Run(()=>state.Text="That key works in the full view.");}
  // Reserved shortcuts always win over any imported/legacy mapping.
  if(mods==ModifierKeys.Control){
   if(key==Key.F)return Run(QuickSearch);if(key==Key.O)return Run(Open);if(key==Key.S)return Run(Save);
   if(key==Key.P)return Run(()=>OpenPlanner());if(key==Key.Z)return Run(UndoDraft);if(key==Key.Y)return Run(RedoDraft);
  }
  if(mods==(ModifierKeys.Control|ModifierKeys.Shift)&&key==Key.Z)return Run(RedoDraft);
  if(mods==ModifierKeys.None){
   if(focus==OperatorInputFocus.Show){
    if(key==Key.Escape&&chosenSlides.Count>0)return Run(()=>ClearChosen());if(key==Key.Delete&&ChosenSlides() is {Length:>0} picked)return Run(()=>RemoveSlides(picked));
    if(ShortcutRules.Find(doc,PlainKey(key)) is Shortcut plain)return Run(()=>RunShortcut(plain));
    if(key is Key.Right or Key.PageDown)return Run(ManualNext);if(key is Key.Left or Key.PageUp)return Run(ManualPrevious);
    string letter=Character(key);
    if(letter!=""){
     Guid? entry=!browsing&&setList.Visibility==Visibility.Visible&&setList.SelectedItem is SetRow s?s.Entry.Id:null;
     int index=CueHotkeys.Find(engine.Sequence,engine.Cursor,letter,entry);if(index<0)index=CueHotkeys.FindGroup(engine.Sequence,engine.Cursor,letter,doc.GroupPresets,entry);if(index>=0)return Run(()=>ManualTake(index));
    }
   }
  }
  var gesture=Gesture(key,mods);var mapping=ShortcutRules.Find(doc,gesture);
  // Not reserved, so an operator who already mapped Ctrl+L or Ctrl+E keeps that mapping.
  if(mapping==null)return !sundayView&&(gesture=="Ctrl+L"&&Run(()=>OpenLibraryManager())||gesture=="Ctrl+E"&&Run(QuickEditLive));
  return Run(()=>RunShortcut(mapping));
 }
 void RunShortcut(Shortcut mapping){
   switch(mapping.Command){
    case "next":ManualNext();break;case "previous":ManualPrevious();break;
    case "take":int index=ShortcutRules.ResolveTake(mapping,playlist,browsing,engine.Sequence);if(index>=0)ManualTake(index);else state.Text="Shortcut target is not in the active playlist. Open the mapped playlist first.";break;
    case "blackout":ManualBlack();break;case "clear-slide":ManualClear();break;case "stop":StopAutomation();break;
    case "macro":var macro=doc.Macros.Single(m=>m.Name==mapping.Macro);PauseForManual();engine.Execute(macro.Actions);break;
   }
 }
}
