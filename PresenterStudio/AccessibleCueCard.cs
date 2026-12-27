using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
namespace PresenterStudio;
public class AccessibleCueCard:Border{
 public Action? Take{get;set;}
 // A draft can rebind a card between an automation request and dispatcher delivery.
 // Use the immutable occurrence instance, including repeats, as its identity.
 internal Func<object?>? InvocationTarget;
 internal Func<string>? Status;
 object? Target=>InvocationTarget!=null?InvocationTarget():Take;
 public AccessibleCueCard(){Focusable=true;KeyboardNavigation.SetIsTabStop(this,true);}
 internal void ActivateFromKeyboard(ModifierKeys mods,bool repeat){
  if(!repeat&&mods==ModifierKeys.None&&IsEnabled&&Target!=null)Take?.Invoke();
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(this.IsKeyboardFocused&&e.Key is Key.Enter or Key.Space){
   e.Handled=true;
   ActivateFromKeyboard(Keyboard.Modifiers,e.IsRepeat);
   return;
  }
  base.OnKeyDown(e);
 }
 protected override AutomationPeer OnCreateAutomationPeer()=>new CuePeer(this);
 sealed class CuePeer(AccessibleCueCard card):FrameworkElementAutomationPeer(card),IInvokeProvider{
  protected override string GetClassNameCore()=>"SlideCue";
  protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Button;
#if !MAC
  protected override bool IsEnabledCore()=>base.IsEnabledCore()&&card.Target!=null;
  protected override string GetItemStatusCore()=>card.Status?.Invoke()??base.GetItemStatusCore();
#endif
  public override object? GetPattern(PatternInterface patternInterface)=>patternInterface==PatternInterface.Invoke?this:base.GetPattern(patternInterface);
  public void Invoke(){
   if(!card.IsEnabled||card.Target is not object target)throw new ElementNotEnabledException();
   card.Dispatcher.BeginInvoke(new Action(()=>{
    if(card.IsLoaded&&card.Shown()&&card.IsEnabled&&ReferenceEquals(target,card.Target))card.Take?.Invoke();
   }));
  }
 }
}
