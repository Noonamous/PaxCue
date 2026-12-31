using System.Windows.Controls;

namespace PresenterStudio;

public partial class MainWindow{
 bool mediaInputOpening;

 // An input row is a command, not a new media filter. Let the list finish
 // processing the key or click before opening a modal dispatcher loop.
 void QueueMediaInput(NavItem requested){
  if(mediaInputOpening)return;
  mediaInputOpening=true;
  Dispatcher.BeginInvoke(new Action(()=>{
   try{
    if(!ReferenceEquals(mediaNav.SelectedItem,requested))return;
    Attempt(()=>{
     SyncMediaNav();
     if(!mediaVisible||!mediaNav.IsVisible||!mediaNav.IsEnabled)return;

     // Closing the sheet should return focus to the filter we restored,
     // never to an input command that would open the same sheet again.
     if(mediaNav.IsKeyboardFocusWithin&&mediaNav.SelectedItem is NavItem source){
      mediaNav.ScrollIntoView(source);
      mediaNav.UpdateLayout();
      if(mediaNav.ItemContainerGenerator.ContainerFromItem(source) is ListBoxItem row)row.Focus();
     }
     if(requested.Kind=="network")NetworkVideoPanel();else LiveInputPanel();
    });
   }finally{mediaInputOpening=false;}
  }));
 }
}
