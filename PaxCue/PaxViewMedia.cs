#if !MAC
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

// The original item, path and drag source remain intact. Only an item without
// a usable still needs a text label in the picture area.
public sealed class PaxMediaKind:IValueConverter{
 public object Convert(object value,Type type,object parameter,CultureInfo culture)=>
  value is string path?MainWindow.T(MediaPlaylistRun.IsAudio(path)?"Audio":MediaPlaylistRun.IsImage(path)?"Image":"Video"):"";
 public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)=>Binding.DoNothing;
}

public partial class MainWindow{
 MediaShelf? mediaShelf;
 string? mediaBinIssue;
 void ClearMediaBinIssue(){
  if(mediaBinIssue!=null&&state.Text==mediaBinIssue){state.Text="";state.Foreground=TextMuted;}
  mediaBinIssue=null;
 }

 sealed class MediaShelf{
  readonly MainWindow m;
  internal readonly Border Root;
  internal readonly Button Stop;
  readonly Button take,prop,run,import,inspect,relink,playlists;
  readonly Button add,living,input,all,retry,edit;
  readonly TextBlock count=Ui.Words("0",12,Ui.Soft),playing=Ui.Words("",12,Ui.Live,true);
  readonly TextBlock hint=Ui.Words("",13,Ui.Text,true);
  readonly DockPanel header=new(){MinHeight=36,Margin=new Thickness(10,0,6,0)};
  readonly StackPanel empty=new(){Margin=new Thickness(14,0,12,0),VerticalAlignment=VerticalAlignment.Center};
  ListBox Items=>m.mediaList;
  MediaPlaylist? Bin=>(m.doc.MediaPlaylists??[]).FirstOrDefault(p=>p.Id==m.currentMediaBin);
  static Visibility Show(bool on)=>on?Visibility.Visible:Visibility.Collapsed;

  internal MediaShelf(MainWindow host){
   m=host;
   var split=new Grid{Background=Ui.House};
   m.mediaNavColumn=new(){Width=new GridLength(256)};
   split.ColumnDefinitions.Add(m.mediaNavColumn);split.ColumnDefinitions.Add(new(){Width=new GridLength(1)});split.ColumnDefinitions.Add(new());
   split.Children.Add(m.BuildMediaNav());
   var gap=new Border{Background=Ui.Line};Grid.SetColumn(gap,1);split.Children.Add(gap);
   var box=new DockPanel();Grid.SetColumn(box,2);split.Children.Add(box);
   Root=new Border{Child=split};

   var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(actions,Dock.Right);header.Children.Add(actions);
   take=m.Mini("Take",()=>m.TakeMedia(),"Take the chosen item as background or audio");
   take.Background=take.BorderBrush=Ui.Blue;take.Foreground=Ui.Text;
   prop=m.Mini("Take as prop",()=>m.TakeMedia(true),"Show in front of slides");
   run=m.Mini("Run playlist",()=>{
    if(m.currentMediaBin is Guid id)m.engine.Execute(new CueAction(ActionKind.StartMediaPlaylist,Argument:id.ToString()));
   },"Play the chosen media playlist in order");
   Stop=m.Mini("Stop",()=>m.engine.Execute(new CueAction(ActionKind.StopMediaPlaylist)),"Stop media playlists");
   Stop.BorderBrush=Ui.Live;Stop.Foreground=Ui.Live;
   foreach(var button in new[]{take,prop,run,Stop})actions.Children.Add(button);
   relink=m.Mini("Relink",m.RelinkMissingMedia,"Relink missing media");relink.Margin=new Thickness(0,0,4,0);
   import=m.IconButton("\uE710","Import media",m.ImportMedia);
   playlists=m.IconButton("\uE90B","Media playlists",m.MediaPlaylistEditor);
   inspect=m.IconButton("\uE946","Media inspector",m.MediaInspector);
   foreach(var button in new[]{relink,import,playlists,inspect,m.IconButton("\uE711","Hide media",m.ToggleMedia,11)})
    actions.Children.Add(button);

   // Give the transport priority over a long playlist title or file name.
   playing.Margin=new Thickness(0,0,10,0);playing.MaxWidth=194;
   DockPanel.SetDock(playing,Dock.Right);header.Children.Add(playing);
   m.mediaTitle.FontSize=14;m.mediaTitle.FontWeight=FontWeights.SemiBold;
   m.mediaTitle.TextTrimming=TextTrimming.CharacterEllipsis;
   m.mediaTitle.SetBinding(FrameworkElement.ToolTipProperty,new Binding("Text"){Source=m.mediaTitle});
   count.Margin=new Thickness(8,0,0,0);
   var title=new Grid{Margin=new Thickness(0,0,8,0),ClipToBounds=true};
   title.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
   title.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
   Grid.SetColumn(count,1);title.Children.Add(m.mediaTitle);title.Children.Add(count);
   header.Children.Add(title);
   void fitTitle()=>m.mediaTitle.MaxWidth=Math.Max(0,title.ActualWidth-count.DesiredSize.Width-2);
   title.SizeChanged+=(_,_)=>fitTitle();count.SizeChanged+=(_,_)=>fitTitle();
   var headBar=m.Bar(header,Ui.Panel);DockPanel.SetDock(headBar,Dock.Top);box.Children.Add(headBar);
   header.SizeChanged+=(_,e)=>{
    if(!e.WidthChanged)return;
    bool small=e.NewSize.Width<560;
    foreach(var button in new[]{take,prop,run,Stop}){
     button.Padding=small?new Thickness(6,2,6,2):new Thickness(9,2,9,2);
     button.Margin=new Thickness(0,0,small?2:4,0);
    }
    foreach(var button in new[]{playlists,inspect,import})button.Width=small?25:28;
    SyncDeck();
   };

   var content=new Grid{Background=Ui.Ground};
   box.Children.Add(content);content.Children.Add(Items);m.SetupMediaDrag(content);
   Items.Background=Brushes.Transparent;Items.BorderThickness=new Thickness(0);Items.Height=double.NaN;
   AutomationProperties.SetName(Items,T("Media items"));
   Items.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
   ScrollViewer.SetHorizontalScrollBarVisibility(Items,ScrollBarVisibility.Disabled);
   Items.ItemTemplate=(DataTemplate)m.FindResource("MediaTile");
   var item=new Style(typeof(ListBoxItem),(Style)m.FindResource("RowItem"));
   item.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(5,4,5,4)));
   item.Setters.Add(new Setter(AutomationProperties.NameProperty,new Binding("Label")));
   Items.ItemContainerStyle=item;Items.Padding=new Thickness(5,3,5,3);
   Items.MouseDoubleClick+=(_,e)=>{
    // A double click in the free drop area must never send an old selection.
    if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(Items,source) is ListBoxItem{IsSelected:true})
     m.Attempt(()=>m.TakeMedia());
   };

   empty.Children.Add(hint);hint.Margin=new Thickness(0,0,0,7);LiveRegions.Region(hint);
   var choices=new WrapPanel();
   add=m.Mini("Import media",m.ImportMedia);
   add.Background=add.BorderBrush=Ui.Blue;add.Foreground=Ui.Text;
   living=m.Mini("Living backgrounds",m.LivingForSelected);
   input=m.Mini("Video input",m.LiveInputPanel);
   all=m.Mini("All media",()=>{m.FilterMedia("all");m.SyncMediaNav();});
   edit=m.Mini("Edit playlist",m.MediaPlaylistEditor);
   retry=m.Mini("Retry",()=>m.ChooseMediaBin(m.currentMediaBin));
   foreach(var button in new[]{add,living,input,all,edit,retry}){
    button.Margin=new Thickness(0,0,6,0);choices.Children.Add(button);
   }
   empty.Children.Add(choices);content.Children.Add(empty);

   m.mediaBins.SelectionChanged+=(_,_)=>{if(!m.refreshing&&m.mediaBins.SelectedItem is MediaPlaylist p)m.ChooseMediaBin(p.Id);};
   // "All media" and folder imports can choose a source outside the current
   // navigation viewport. Follow the selection once, never on a deck tick.
   m.mediaNav.SelectionChanged+=(_,_)=>{
    if(m.mediaNav.SelectedItem is NavItem{Header:false} selected&&selected.Kind is not ("camera" or "network"))
     m.mediaNav.ScrollIntoView(selected);
   };
   Items.SelectionChanged+=(_,_)=>Sync();
   m.SyncMediaNav();Sync();
  }

  internal void Sync(){
   bool any=Items.HasItems,bin=m.currentMediaBin!=null,filtered=!bin&&m.mediaKind!="all";
   var selected=Items.SelectedItem as MediaItem;
   // Probe one local selection only. A large folder or a hidden media shelf
   // must not require a fresh pass over every file on every transport tick.
   bool missing=selected!=null&&!File.Exists(selected.Path);
   bool audio=selected!=null?MediaPlaylistRun.IsAudio(selected.Path):Bin?.Audio==true||!bin&&m.mediaKind=="audio";
   count.Text=missing?T("Missing"):any?Items.Items.Count.ToString("N0"):"";
   count.Foreground=missing?Ui.Bad:Ui.Soft;count.Visibility=Show(any);
   count.ToolTip=missing?selected!.Path:null;
   take.Visibility=Show(any&&!missing);take.IsEnabled=selected!=null&&!missing;
   prop.Visibility=Show(any&&!audio&&!missing);prop.IsEnabled=take.IsEnabled&&!audio;
   run.Visibility=Show(any&&bin);run.IsEnabled=any&&bin;
   relink.Visibility=Show(missing);
   inspect.Visibility=Show(any);inspect.IsEnabled=selected!=null;
   import.Visibility=Show(any);playlists.Visibility=Show(any||!bin);
   empty.Visibility=Show(!any);
   if(!any){
    var issue=bin?m.mediaBinIssue:null;
    hint.Text=issue??T(bin?"This playlist is empty":m.mediaKind switch{
     "image"=>"No images in this library","video"=>"No videos in this library","audio"=>"No audio in this library",_=>"Drop media here"});
    hint.Foreground=issue==null?Ui.Text:Ui.Bad;hint.ToolTip=issue;
    add.Visibility=Show(issue==null);all.Visibility=Show(filtered||bin);
    living.Visibility=input.Visibility=Show(!filtered&&!bin);
    edit.Visibility=Show(bin);retry.Visibility=Show(issue!=null);
   }
   SyncDeck();
  }

  // Running decks are independent of the browser selection and filter.
  internal void SyncDeck(){
   bool audio=m.audioDeck.Running,visual=m.visualDeck.Running;
   Stop.Visibility=Show(audio||visual);
   if(!audio&&!visual){playing.Visibility=Visibility.Collapsed;return;}
   string label(MediaPlaylistRun deck)=>deck.Playlist!.Name+"   "+(deck.Index+1)+" / "+deck.Playlist.Items.Length;
   var detail=string.Join("\n",new[]{m.visualDeck,m.audioDeck}.Where(deck=>deck.Running).Select(label));
   playing.Text=visual&&audio?T("Two playlists playing"):detail;
   playing.ToolTip=detail;playing.Visibility=Show(header.ActualWidth>=670||!Items.HasItems);
   Stop.ToolTip=T("Stop media playlists")+"\n"+detail;
   AutomationProperties.SetHelpText(Stop,detail);
  }
 }
}
#endif
