#if !MAC
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
#if PAX_CLASSIC
 static Brush RecoveryChoice=>Tone("#254B87");
#else
 static Brush RecoveryChoice=>Ui.Blue;
#endif
 // Recovery can be used mid-show. Never block a media or transport tick on
 // the file read, and never replace a draft using a stale selection.
 async Task ReviewSavedDrafts(RecoveryStore store,RecoveryCatalog catalog,bool verification=false){
  if(catalog.Entries.Length==0){
   state.Text=T(catalog.Skipped==0?"No local recovery drafts yet.":"No readable drafts found. The original files are untouched.");
   return;
  }
  var source=doc;var session=recoverySession;
  var body=new StackPanel{Margin=new Thickness(20)};
  var root=new Grid{Background=Panel};root.Children.Add(body);
  var window=Dialog("Review recovery drafts",root,840,544);
  window.ResizeMode=ResizeMode.NoResize;
  window.MaxWidth=Math.Max(300,SystemParameters.WorkArea.Width);
  var intro=Note("Open a separate copy to review it. The original file and the live program stay unchanged.");
  intro.Foreground=TextMain;intro.FontSize=13;intro.Margin=new Thickness(0,0,0,14);body.Children.Add(intro);
  var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.13,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new());body.Children.Add(grid);
  var left=new DockPanel{Margin=new Thickness(0,0,12,0)};
  var caption=Small("Newest drafts first",12,TextMuted);
  caption.Margin=new Thickness(1,0,0,7);DockPanel.SetDock(caption,Dock.Top);left.Children.Add(caption);
  var list=new ListBox{Background=Base,BorderThickness=new Thickness(0),Height=264,HorizontalContentAlignment=HorizontalAlignment.Stretch};
  AutomationProperties.SetName(list,T("Local recovery drafts"));
  ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
  left.Children.Add(list);grid.Children.Add(left);

  // Keep the selected row, checkmark and details synchronized in one frame.
  var rows=new List<(ListBoxItem Item,Border Face,TextBlock Tick)>();
  void populate(){
   var repeated=catalog.Entries.GroupBy(e=>e.Captured.ToUnixTimeSeconds()).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet();
   foreach(var entry in catalog.Entries){
    var words=new StackPanel();
    var name=Small("",13,TextMain);name.Text=entry.Name;name.ToolTip=entry.Name;name.FontWeight=FontWeights.SemiBold;
    var when=Small("",12);when.Margin=new Thickness(0,4,0,0);
    var format=repeated.Contains(entry.Captured.ToUnixTimeSeconds())?"d MMM yyyy    HH:mm:ss.fff":"d MMM yyyy    HH:mm:ss";
    when.Text=entry.Captured.ToLocalTime().ToString(format);
    when.ToolTip=entry.Captured.ToLocalTime().ToString("O");
    words.Children.Add(name);words.Children.Add(when);
    var mark=Icon("\uE73E",13,Brushes.White);mark.Width=21;mark.Visibility=Visibility.Hidden;
    var line=new DockPanel();DockPanel.SetDock(mark,Dock.Right);line.Children.Add(mark);line.Children.Add(words);
    var face=new Border{Padding=new Thickness(12,9,9,9),Child=line};
#if !PAX_CLASSIC
    face.CornerRadius=new CornerRadius(9);face.Margin=new Thickness(3,2,3,2);
    mark.Foreground=Ui.Sky;name.FontSize=14;
#endif
    var item=new ListBoxItem{Style=(Style)FindResource("SlideItem"),Content=face,Tag=entry,HorizontalContentAlignment=HorizontalAlignment.Stretch};
    AutomationProperties.SetName(item,entry.Label+"  "+entry.PlaylistName);
    void paint(){
     face.Background=item.IsSelected?RecoveryChoice:item.IsMouseOver?Rail:Base;
     when.Foreground=item.IsSelected?Tone("#D9E9FF"):TextMuted;
     mark.Visibility=item.IsSelected?Visibility.Visible:Visibility.Hidden;
    }
    item.Selected+=(_,_)=>paint();item.Unselected+=(_,_)=>paint();
    item.MouseEnter+=(_,_)=>paint();item.MouseLeave+=(_,_)=>paint();
    paint();rows.Add((item,face,mark));list.Items.Add(item);
   }
  }
  populate();

  var info=new StackPanel();
  var card=new ScrollViewer{Content=info,Margin=new Thickness(8,20,0,0),MaxHeight=266,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  Grid.SetColumn(card,1);grid.Children.Add(card);
  var prompt=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24)};
  var promptText=Note("Choose a draft to see its playlist and source.");promptText.TextAlignment=TextAlignment.Center;
  promptText.Margin=new Thickness(0,10,0,0);prompt.Children.Add(promptText);
  var empty=new Border{Child=prompt,Visibility=Visibility.Collapsed};
  Grid.SetColumn(empty,1);grid.Children.Add(empty);
  var selected=Small("",17,TextMain);selected.FontWeight=FontWeights.SemiBold;selected.Margin=new Thickness(0,0,0,4);selected.TextWrapping=TextWrapping.Wrap;info.Children.Add(selected);
  var size=Small("",12);info.Children.Add(size);
  TextBlock value(string title){
   var label=Small(title,12);label.Margin=new Thickness(0,13,0,2);info.Children.Add(label);
   var content=Small("",13,TextMain);info.Children.Add(content);return content;
  }
  var service=value("Playlist");service.TextWrapping=TextWrapping.Wrap;var path=value("Original file");
  path.TextWrapping=TextWrapping.Wrap;
  var notice=Note("Save As will ask for a new file name.");notice.Margin=new Thickness(0,10,0,0);info.Children.Add(notice);

  var status=Note("");status.MinHeight=20;status.Margin=new Thickness(0,13,0,6);
  LiveRegions.Region(status);
  body.Children.Add(status);
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
  var controls=new DockPanel();body.Children.Add(controls);
  var refresh=new Button{Content=T("Refresh"),MinWidth=82,MinHeight=30,Margin=new Thickness(0)};
  DockPanel.SetDock(refresh,Dock.Left);controls.Children.Add(refresh);controls.Children.Add(actions);
  Task pending=Task.CompletedTask;bool closed=false,busy=false;
  window.Closed+=(_,_)=>closed=true;
  var cancel=Btn("Cancel",window.Close);cancel.IsCancel=true;cancel.MinWidth=80;cancel.Margin=new Thickness(0);actions.Children.Add(cancel);
  var restore=Primary(new Button{Content=T("Open separate draft")});
  restore.Margin=new Thickness(8,0,0,0);restore.MinHeight=30;cancel.MinHeight=30;
#if !PAX_CLASSIC
  foreach(var action in new[]{refresh,cancel,restore}){Ui.Round(action);action.MinHeight=36;action.Padding=new Thickness(15,5,15,5);}
  cancel.Background=Brushes.Transparent;cancel.BorderBrush=Ui.Edge;
#endif
  actions.Children.Add(restore);
  RecoveryDescriptor? chosen()=>(list.SelectedItem as ListBoxItem)?.Tag as RecoveryDescriptor;
  void inspect(){
   var entry=chosen();restore.IsEnabled=!busy&&entry!=null;
   empty.Visibility=entry==null?Visibility.Visible:Visibility.Collapsed;
   if(entry==null){
    AutomationProperties.SetHelpText(restore,"");
    card.Visibility=Visibility.Hidden;
    promptText.Text=T(rows.Count>0?"Choose a draft to see its playlist and source.":"Refresh to look for new drafts.");
    return;
   }
   card.Visibility=Visibility.Visible;
   card.ScrollToTop();
   selected.Text=entry.Name;selected.ToolTip=entry.Name;
   size.Text=TransferCount(entry.Presentations,"presentation","presentations")+"     "+TransferCount(entry.Slides,"slide","slides");
   service.Text=entry.PlaylistName;service.ToolTip=entry.PlaylistName;
   path.Text=entry.SourcePath??T("No original file recorded");path.ToolTip=path.Text;
   status.Foreground=catalog.Skipped>0||entry.Legacy?Warn:TextMuted;
   status.Text=entry.Legacy?T("Earlier format. The first playlist will open."):T("The selected file will be checked again before opening.");
   if(catalog.Skipped>0)status.Text+="  "+catalog.Skipped+" "+T("unreadable drafts left untouched.");
   AutomationProperties.SetHelpText(restore,entry.Name+"  "+service.Text+"  "+entry.Captured.ToLocalTime().ToString("G"));
  }
  async Task reload(){
   if(busy||closed)return;
   var previous=chosen();
   busy=true;list.IsEnabled=restore.IsEnabled=refresh.IsEnabled=false;
   status.Text=T("Checking saved drafts…");status.Foreground=TextMuted;
   try{
    var updated=await Task.Run(store.Catalog);
    if(closed)return;
    catalog=updated;list.Items.Clear();rows.Clear();populate();
    var same=Array.FindIndex(catalog.Entries,x=>previous!=null&&x.Path==previous.Path&&x.Hash==previous.Hash);
    if(same>=0){list.SelectedIndex=same;list.ScrollIntoView(list.SelectedItem);}
    else{
     // Never silently substitute a different version for a file that changed.
     inspect();
     status.Foreground=Warn;
     status.Text=T(rows.Count==0?"No readable drafts found. The original files are untouched.":"Drafts updated. Choose a version to review.");
    }
   }catch(Exception ex){if(!closed){status.Foreground=Bad;status.Text=T(ex.Message);}}
   finally{
    busy=false;
    if(!closed){refresh.IsEnabled=list.IsEnabled=true;restore.IsEnabled=chosen()!=null;}
   }
  }
  async Task open(){
   if(busy||closed||chosen() is not RecoveryDescriptor entry)return;
   busy=true;list.IsEnabled=restore.IsEnabled=refresh.IsEnabled=false;
   status.Text=T("Checking the selected draft…");status.Foreground=TextMuted;
   try{
    var checkedCopy=await Task.Run(()=>store.Open(entry));
    if(closed)return;
    if(!ReferenceEquals(chosen(),entry)||!ReferenceEquals(doc,source)||recoverySession!=session||store!=recovery||activeEditorMode!=null){
     status.Foreground=Warn;status.Text=T("The workspace changed. Close this window and review the drafts again.");return;
    }
    if(!ConfirmLeave()){inspect();return;}
    if(closed||!ReferenceEquals(doc,source))return;
    LoadDetached(checkedCopy.Workspace,checkedCopy.Descriptor.Playlist,requireNewFile:true);
    state.Text=T("Recovered separate draft")+"   "+checkedCopy.Workspace.Name+". "+T("Save As needs a new filename to protect the original.");
    window.Close();
   }catch(Exception ex){
    if(!closed){status.Foreground=Bad;status.Text=T("Could not open this draft.")+" "+T(ex.Message);}
   }finally{
    busy=false;
    if(!closed){refresh.IsEnabled=list.IsEnabled=true;restore.IsEnabled=chosen()!=null;}
   }
  }
  refresh.Click+=(_,_)=>pending=reload();
  restore.Click+=(_,_)=>pending=open();
  list.SelectionChanged+=(_,_)=>inspect();list.SelectedIndex=0;
  window.Loaded+=(_,_)=>{if(rows.Count>0)rows[0].Item.Focus();};
  if(!verification){window.ShowDialog();return;}
  if(!verify)throw new InvalidOperationException("An isolated rehearsal is required.");
  try{
   window.Opacity=0;window.ShowInTaskbar=false;window.ShowActivated=false;window.Show();window.UpdateLayout();
   void click()=>restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   click();await pending;window.UpdateLayout();
   if(closed||status.Foreground!=Bad||!ReferenceEquals(doc,source)||!list.IsEnabled||!restore.IsEnabled)
    throw new InvalidOperationException("Changed recovery file replaced the draft or left review disabled.");
   SaveWindow("recovery-changed.png",window);
   refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await pending;window.UpdateLayout();
   if(closed||chosen()!=null||restore.IsEnabled||!ReferenceEquals(doc,source)||!refresh.IsEnabled)
    throw new InvalidOperationException("Refresh silently substituted a different version of the selected draft.");
   SaveWindow("recovery-refreshed.png",window);
   list.SelectedIndex=catalog.Entries.Length-1;list.ScrollIntoView(list.SelectedItem);window.UpdateLayout();
   var expected=catalog.Entries[^1];
   if(chosen()!=expected||selected.Text!=expected.Name||service.Text!=expected.PlaylistName||
    rows.Count(r=>r.Tick.Visibility==Visibility.Visible)!=1||rows[^1].Tick.Visibility!=Visibility.Visible||
    !ReferenceEquals(rows[^1].Face.Background,RecoveryChoice)||ReferenceEquals(rows[0].Face.Background,rows[^1].Face.Background)||
    !AutomationProperties.GetHelpText(restore).Contains(expected.PlaylistName))
    throw new InvalidOperationException("Highlighted draft, details and selected playlist disagree.");
   SaveWindow("recovery-review.png",window);
   click();await pending;if(!closed)throw new InvalidOperationException("Recovery selection did not open. "+status.Text);
  }finally{if(!closed)window.Close();}
 }
}
#endif
