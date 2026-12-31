#if !MAC
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PresenterStudio;

public partial class MainWindow
{
 int orderLocation=-1;
 int LocatedIndex=>FoundIndex>=0?FoundIndex:orderLocation;
 // Locating a visit scrolls and marks the exact occurrence without arming a
 // take. Focus remains in the strip; repeated choruses are distinct targets.
 void LocateOrderCue(CueCard card){
  ResetCueFind();orderLocation=card.Index;RevealCue(card,false);PlaceCueMatch();
 }
 void ClearOrderLocation(){
  if(orderLocation<0)return;
  orderLocation=-1;PlaceCueMatch();
 }

 void VisitKeys(Grid slot,Button chip,StripModel m,int at){
  chip.LostKeyboardFocus+=(_,_)=>ClearOrderLocation();
  slot.PreviewKeyDown+=(_,e)=>{
   var k=e.Key==Key.System?e.SystemKey:e.Key;
   if(k==Key.Escape&&Keyboard.Modifiers==ModifierKeys.None&&orderLocation>=0){
    e.Handled=true;ClearOrderLocation();return;
   }
   if(!m.Locked&&k==Key.Delete&&Keyboard.Modifiers==ModifierKeys.None){
    e.Handled=true;if(!e.IsRepeat)Attempt(()=>EditOrder(m,at,-1));
   }
   if(k is Key.Left or Key.Right or Key.Home or Key.End){
    e.Handled=true;
    int n=k switch{Key.Home=>0,Key.End=>m.Order.Length-1,Key.Left=>at-1,_=>at+1};
    if(n<0||n>=m.Order.Length||n==at)return;
    if(!m.Locked&&Keyboard.Modifiers==ModifierKeys.Alt&&k is Key.Left or Key.Right){
     if(!e.IsRepeat)Attempt(()=>EditOrder(m,at,n<at?at-1:at+2));
    }else if(Keyboard.Modifiers==ModifierKeys.None)orderCells[n].Chip.Focus();
   }
  };
 }
 void GroupKeys(Button b,int sourceIndex){
   b.PreviewKeyDown+=(_,e)=>{
    if(Keyboard.Modifiers!=ModifierKeys.None||e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))return;
    int index=e.Key switch{Key.Home=>0,Key.End=>groupChoices.Children.Count-1,Key.Left=>sourceIndex-1,_=>sourceIndex+1};
    if(index>=0&&index<groupChoices.Children.Count)groupChoices.Children[index].Focus();
    e.Handled=true;
   };
 }
}
#endif
