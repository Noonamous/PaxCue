using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
namespace PresenterStudio;
/// <summary>The checks' own hand on the mouse and keys. The Mac app has its own version of this file.</summary>
static class TestHand{
 internal static void Mouse(UIElement on,string what){
  MouseEventArgs a=what=="move"?new MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0):new MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,MouseButton.Left);
  a.RoutedEvent=what=="move"?UIElement.MouseMoveEvent:what=="down"?UIElement.MouseLeftButtonDownEvent:UIElement.MouseLeftButtonUpEvent;on.RaiseEvent(a);
 }
 internal static void Press(UIElement on,Key key)=>on.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(on)!,0,key){RoutedEvent=UIElement.KeyDownEvent});
 // Reproduce the WPF preview/bubble pair locally. IsRepeat is read-only on
 // KeyEventArgs. Only the isolated rehearsal sets the native repeat flag.
 internal static void ButtonEnter(System.Windows.Controls.Button target,bool repeat){
  var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(target)!,0,Key.Enter){RoutedEvent=UIElement.PreviewKeyDownEvent};
  if(repeat){
   var mark=typeof(KeyEventArgs).GetMethod("SetRepeat",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
    ??throw new System.InvalidOperationException("This WPF version lacks the key repeat test hook.");
   mark.Invoke(e,[true]);
  }
  target.RaiseEvent(e);
  if(!e.Handled){e.RoutedEvent=UIElement.KeyDownEvent;target.RaiseEvent(e);}
 }
 /// <summary>Highlights the first letters. Two of the steps on Windows are the start of the paragraph and of its first run.</summary>
 internal static void Highlight(System.Windows.Controls.RichTextBox box,int letters){var d=box.Document;box.Selection.Select(d.ContentStart,d.ContentStart.GetPositionAtOffset(letters+2)!);}
 internal static void Dress(FrameworkElement e,ResourceDictionary look)=>e.Resources=look;
 internal static IEnumerable<string> FontNames()=>Fonts.SystemFontFamilies.SelectMany(f=>f.FamilyNames.Values.Append(f.Source));
}
