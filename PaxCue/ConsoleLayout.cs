using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Studio.Core;
namespace PresenterStudio;
// The arrangement of the Show screen: toolbar, library and playlist lists, media list and the panel beside the preview.
public partial class MainWindow{
 readonly ListBox navLibrary=new(),navPlaylists=new(),mediaNav=new();readonly TextBlock itemCount=new(){FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center};
 readonly TextBox serviceFilter=new();readonly StackPanel propRows=new();readonly TextBlock mediaTitle=new(){FontSize=12,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center};
 RowDefinition? navRow,navSplit;ColumnDefinition? mediaNavColumn;Button? lookTool,liveTool,healthTool;Ellipse? audienceRing,stageRing;bool navBusy,mediaBeforeSunday,nextBar;
 sealed record NavItem(string Name,string Glyph,Guid? Id=null,string Kind="",bool Header=false){public int Depth{get;init;}public string Path{get;init;}="";public Thickness Indent=>new(Depth*14,0,0,0);public override string ToString()=>Name;}

 // ---- Toolbar ---------------------------------------------------------------------------
 void BuildToolbar(DockPanel root){
  var bar=new Grid{Margin=new Thickness(6,3,6,4)};foreach(var w in new[]{GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})bar.ColumnDefinitions.Add(new(){Width=w});var shell=FullOnly(Bar(bar));toolbarShell=shell;DockPanel.SetDock(shell,Dock.Top);root.Children.Add(shell);BuildSundayBar(root);
  StackPanel zone(int column,double gap){var p=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,gap,0)};Grid.SetColumn(p,column);bar.Children.Add(p);toolbarZones.Add(p);return p;}
  void line(StackPanel p)=>p.Children.Add(new Border{Width=1,Background=Tone("#33373F"),Margin=new Thickness(3,7,3,7)});
  Button quiet(Button b){wideOnly.Add(((StackPanel)b.Content).Children[1]);return b;}var left=zone(0,0);left.Children.Add(quiet(Tool("\uE721","Search",QuickSearch)));left.Children.Add(quiet(Tool("\uE790","Themes",ThemesEditor)));line(left);modeLocked.Add(left);
  var middle=zone(1,0);middle.Children.Add(modeTools["Show"]=Tool("\uE768","Show",()=>GoTo("Show")));middle.Children.Add(modeTools["Edit"]=Tool("\uE70F","Edit",()=>GoTo("Edit")));middle.Children.Add(modeTools["Reflow"]=Tool("\uE8D2","Reflow",()=>GoTo("Reflow")));if(!sessionPrefs.HideChurchTools){middle.Children.Add(modeTools["Bible"]=Tool("\uE82D","Bible",()=>GoTo("Bible")));}middle.Children.Add(modeTools["Chart"]=Tool("\uE8D6","Chart",()=>GoTo("Chart")));line(middle);
  Button more;middle.Children.Add(more=MenuTool("\uE712","More",m=>FillMenu(m,[("Plan this service…\tCtrl+P",()=>OpenPlanner()),("Team and scheduling…",OpenTeam),("Library manager…\tCtrl+L",()=>OpenLibraryManager()),("Sunday view",()=>SetSundayView(true)),("",null),("Preflight check…",Preflight),("Full playlist rundown",ShowRundownOverview),("Multiview",ShowMultiview),("Output dashboard",ShowOutputDashboard),("",null),("Timeline builder…",TimelineEditor),("Calendar…",CalendarEditor),("Announcement deck…",AnnouncementDeck),("Keyboard shortcuts…",()=>ShortcutPanel())])));modeLocked.Add(more);
  var right=zone(3,0);var bin=quiet(Tool("\uE8B9","Media",ToggleMedia));right.Children.Add(bin);modeLocked.Add(bin);
  right.Children.Add(lookTool=MenuTool("\uE7B3","Looks",m=>{foreach(var l in doc.Looks){var i=new MenuItem{Header=l.Name.Replace("_","__"),IsChecked=l.Name==engine.State.Look};i.Click+=(_,_)=>Attempt(()=>engine.Execute(new CueAction(ActionKind.SetLook,Argument:l.Name)));m.Items.Add(i);}m.Items.Add(new Separator());FillMenu(m,[("Looks…",LookEditor)]);}));
  right.Children.Add(liveTool=MenuTool("\uE93E","Capture",m=>{
   var recording=recorder;var streaming=liveStream;
   // A cue can stop or replace a session while this menu is open.
   // A stale Stop action must not affect its replacement.
   void record(){if(!ReferenceEquals(recorder,recording))return;if(recording!=null)StopRecording();else StartRecording();}
   void stream(){if(!ReferenceEquals(liveStream,streaming))return;if(streaming!=null)StopStreaming();else StreamingPanel();}
   FillMenu(m,[(recording!=null?"Stop recording":"Start recording",record),("Recording quality…",RecordingSettings),("",null),
    (streaming!=null?"Stop streaming":"Start streaming…",stream),("Recording and streaming from slides…",CueCapturePanel),("NDI…",NdiPanel)]);
  }));liveTool.ToolTip=T("Recording and streaming");line(right);
  right.Children.Add(Switch("Audience",false,out audienceRing));right.Children.Add(Switch("Stage",true,out stageRing));line(right);right.Children.Add(healthTool=quiet(Tool("\uE9D9","Status",ShowHealth)));MarkTool("Show");
  // Natural text width depends on locale, the active look and capture state.
  // Keep both screen switches readable even at the smallest supported width.
  foreach(var tool in new[]{lookTool,more,modeTools.GetValueOrDefault("Bible"),modeTools["Chart"],modeTools["Reflow"],modeTools["Edit"],modeTools["Show"]})
   if(tool!=null)secondaryLabels.Add(((StackPanel)tool.Content).Children[1]);
  Loaded+=(_,_)=>FitToolbar(this.ActualWidth);
 }
 readonly List<StackPanel> toolbarZones=[];
 readonly List<UIElement> secondaryLabels=[];
 void FitToolbar(double width){
  if(width<=0||toolbarZones.Count!=3)return;
  var buttons=toolbarZones.SelectMany(z=>z.Children.OfType<Button>()).ToArray();
  // Measure each label itself. A WPF toolbar that has overflowed can keep
  // its old desired width even when the containing window gets smaller.
  var size=new Size(double.PositiveInfinity,double.PositiveInfinity);
  double required=24;
  foreach(var zone in toolbarZones)foreach(var part in zone.Children.OfType<FrameworkElement>()){
   if(part is Button b&&b.Content is StackPanel content){
    required+=b.Margin.Left+b.Margin.Right;
    foreach(var child in content.Children.OfType<FrameworkElement>()){
     child.Visibility=Visibility.Visible;child.Measure(size);required+=Math.Ceiling(child.DesiredSize.Width);
    }
   }else{part.Measure(size);required+=part.DesiredSize.Width;}
  }
  int inset=10;
  bool fits()=>required+buttons.Length*2*inset<=width;
  void fold(UIElement label){required-=Math.Ceiling(label.DesiredSize.Width);label.Visibility=Visibility.Collapsed;}
  if(!fits())inset=8;
  if(!fits())foreach(var e in wideOnly)fold(e);
  if(!fits())inset=6;
  if(!fits())foreach(var e in secondaryLabels){fold(e);if(fits())break;}
  foreach(var b in buttons)b.Padding=new Thickness(inset,0,inset,0);
 }
 // Show, Edit and Reflow are three views of the same song. Leaving an editor through the toolbar saves it as one undo step.
 readonly Dictionary<string,Button> modeTools=[];readonly List<UIElement> modeLocked=[];FrameworkElement? toolbarShell;Action? modeSave;Guid? modeSong;string modeName="Show";
 void MarkTool(string name){
  modeName=name;
  foreach(var (key,b) in modeTools){
   bool selected=key==name;AutomationProperties.SetItemStatus(b,selected?T("Selected"):"");
   b.Background=selected?Tone("#264365"):Brushes.Transparent;
   var icon=(TextBlock)((StackPanel)b.Content).Children[0];
   icon.Foreground=selected?Tone("#B6D8FF"):TextMain;
  }
 }
 void GoTo(string name){
  if(activeEditorMode==null){if(name=="Show")ShowPlaylistDetail();else if(name=="Edit")EditSelectedSlide();else if(name=="Bible")BiblePanel();else if(name=="Chart")ChartPanel();else Reflow();return;}
  if(name==modeName||modeSave==null)return;var song=modeSong??chartMode?.Song;modeSave();if(activeEditorMode!=null||name=="Show")return;if(name is "Bible" or "Chart"||doc.Library.All(p=>p.Id!=song)){GoTo(name);return;}
  if(name=="Reflow"){OpenReflowMode(doc.Library.FirstOrDefault(p=>p.Id==song));return;}
  var at=engine.Cursor>=0&&engine.Cursor<engine.Sequence.Count&&engine.Sequence[engine.Cursor].Presentation==song?engine.Sequence[engine.Cursor]:engine.Sequence.FirstOrDefault(o=>o.Presentation==song);if(at!=null)EditVisualCue(at);else throw new InvalidOperationException("Add this presentation to the service to edit its slides.");
 }
 Button MenuTool(string glyph,string label,Action<ContextMenu> fill){Button b=null!;b=Tool(glyph,label,()=>{var m=new ContextMenu{PlacementTarget=b,Placement=PlacementMode.Bottom};fill(m);m.IsOpen=true;});return b;}
 Button Switch(string label,bool stage,out Ellipse ring){
  var b=Tool("",label,()=>SwitchOutputs(stage));var p=(StackPanel)b.Content;p.Children.RemoveAt(0);ring=new Ellipse{Width=12,Height=12,StrokeThickness=2.5,Stroke=Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(2,0,2,0)};p.Children.Insert(0,new Border{Width=30,Height=16,CornerRadius=new CornerRadius(8),Background=Tone("#0D0E10"),BorderBrush=Tone("#434956"),BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,Child=ring});b.ToolTip=T(stage?"Turn the stage screens on or off":"Turn the audience screens on or off");return b;
 }
 /// <summary>On opens the saved screens of that kind; off closes every open one. Nothing here runs without a press.</summary>
 void SwitchOutputs(bool stage){
  var open=outputs.Where(o=>o.Value.IsStage==stage).Select(o=>o.Key).ToArray();string kind=stage?"stage":"audience";
  if(open.Length>0){foreach(var w in open)w.Close();state.Text=$"The {kind} screens are off.";return;}
  var saved=ServiceScreens.Where(p=>p.Stage==stage).ToArray();if(saved.Length>0){TurnOnScreens(saved);return;}
  if(!MayEdit)throw new InvalidOperationException($"No {kind} screen has been set up yet.");SetUpScreens();
 }
 string? captureToolbarLabel;
 bool SetCaptureStatus(bool recording,bool streaming,TimeSpan duration){
  if(liveTool==null)return false;
  string label=recording&&streaming?T("Recording + streaming"):recording?T("Recording"):
   streaming?T("Streaming"):recordingOpening||streamOpening?T("Starting"):
   recordingEnding||streamEnding?T("Finishing"):T("Capture");
  if(recording)label+="  "+(duration.TotalHours>=1?((int)duration.TotalHours)+duration.ToString(@"\:mm\:ss"):duration.ToString(@"m\:ss"));
  var p=(StackPanel)liveTool.Content;var words=(TextBlock)p.Children[1];
  var color=recording||streaming?Bad:TextMain;
  bool resize=words.Text.Length!=label.Length||((TextBlock)p.Children[0]).Foreground!=color;
  if(captureToolbarLabel==label&&!resize)return false;
  captureToolbarLabel=label;
  words.MaxWidth=double.PositiveInfinity;words.TextTrimming=TextTrimming.None;words.Text=label;
  ((TextBlock)p.Children[0]).Foreground=color;
  AutomationProperties.SetItemStatus(liveTool,label);
  liveTool.ToolTip=recording||streaming?label:T("Recording and streaming");
  return resize||!recording;
 }
 void SyncToolbar(){
  if(audienceRing==null||stageRing==null||lookTool==null||liveTool==null)return;
  foreach(var (ring,stage) in new[]{(audienceRing,false),(stageRing,true)}){bool on=outputs.Values.Any(o=>o.IsStage==stage&&!o.Off);var color=on?Tone("#46C267"):Tone("#A1ADBC");
   if(ring.Stroke==color)continue;
   ring.Stroke=color;ring.Fill=on?color:Brushes.Transparent;var track=(Border)ring.Parent;
   track.Background=on?Tone("#1F4A2C"):Ui.Field;
   if(ring.RenderTransform is not TranslateTransform slide)ring.RenderTransform=slide=new TranslateTransform();
   Motion.To(slide,TranslateTransform.XProperty,on?12:0,130);
   if(track.Parent is StackPanel panel&&panel.Parent is Button toggle){
    AutomationProperties.SetItemStatus(toggle,on?T("On"):T("Off"));
    AutomationProperties.SetHelpText(toggle,(string)toggle.ToolTip);
   }
  }
  bool changed=false;
  void say(Button b,string text,Brush color){var p=(StackPanel)b.Content;var words=(TextBlock)p.Children[1];if(words.Text!=text){words.Text=text;changed=true;}words.TextTrimming=TextTrimming.CharacterEllipsis;words.MaxWidth=92;if(((TextBlock)p.Children[0]).Foreground!=color)((TextBlock)p.Children[0]).Foreground=color;}
  say(lookTool,engine.State.Look,TextMain);
  if(changed)lookTool.ToolTip=T("Looks")+"\n"+engine.State.Look;
  changed|=SetCaptureStatus(recorder!=null,liveStream!=null,captureClock.Elapsed);
  if(healthTool!=null){
   bool failed=recoveryFailed||decoderErrors>0;
   var attention=failed?T("Check status"):T("Status");
   say(healthTool,attention,failed?Bad:TextMain);
   AutomationProperties.SetItemStatus(healthTool,attention);
  }
  if(changed)FitToolbar(this.ActualWidth);
 }

 // ---- Library and playlists -------------------------------------------------------------
 DockPanel NavHeader(string text,params Button[] tools){var d=new DockPanel{Margin=new Thickness(10,6,4,2)};var right=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(right,Dock.Right);foreach(var b in tools)right.Children.Add(b);d.Children.Add(right);var t=Small(T(text),12,TextMain);t.FontWeight=FontWeights.SemiBold;d.Children.Add(t);return d;}
 FrameworkElement BuildNav(){
  var stack=new StackPanel{Margin=new Thickness(0,0,0,6)};
  stack.Children.Add(NavHeader("Library",MenuButton("\uE710","Add to the library",("New presentation…",NewPresentation),("Presentations…",ImportPresentations),("",null),("Manage collections…",LibraryCollectionsEditor),("Library manager…",()=>OpenLibraryManager()))));stack.Children.Add(navLibrary);
  stack.Children.Add(NavHeader("Playlists",MenuButton("\uE710","Playlist actions",("New service…",NewPlaylist),("New service from template…",NewFromTemplate),("Copy this service…",CopyPlaylist),("Smart playlist…",SmartPlaylist),("",null),("Plan this service…",()=>OpenPlanner()),("Import service plan…",()=>ImportServicePlan()),("Full playlist rundown",ShowRundownOverview),("",null),("Delete this playlist…",DeletePlaylist))));stack.Children.Add(navPlaylists);
  foreach(var (list,name) in new[]{(navLibrary,"Library collections"),(navPlaylists,"Playlists")}){list.Background=Brushes.Transparent;list.BorderThickness=new Thickness(0);list.ItemTemplate=(DataTemplate)this.FindResource("NavRow");list.ItemContainerStyle=(Style)this.FindResource("NavItem");AutomationProperties.SetName(list,name);list.PreviewMouseWheel+=(_,e)=>{e.Handled=true;stack.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice,e.Timestamp,e.Delta){RoutedEvent=UIElement.MouseWheelEvent});};}
  navLibrary.SelectionChanged+=(_,_)=>{if(navBusy||navLibrary.SelectedItem is not NavItem n)return;Attempt(()=>{var c=collectionChoice.Items.OfType<CollectionOption>().FirstOrDefault(x=>x.Id==n.Id);if(c!=null)collectionChoice.SelectedItem=c;ShowLibraryDetail();SyncNav();});};
  navPlaylists.SelectionChanged+=(_,_)=>{if(navBusy||navPlaylists.SelectedItem is not NavItem n)return;if(n.Kind=="folder"){Dispatcher.BeginInvoke(()=>ToggleFolder(n.Path));return;}Attempt(()=>{if(n.Id==playlist)ShowPlaylistDetail();else playlists.SelectedItem=doc.Playlists.Single(p=>p.Id==n.Id);SyncNav();});};
  // A song dropped on a playlist goes to the end of it, even when another playlist is open.
  NavItem? under(DragEventArgs e)=>(ItemsControl.ContainerFromElement(navPlaylists,e.OriginalSource as DependencyObject) as ListBoxItem)?.DataContext as NavItem;
  navPlaylists.AllowDrop=true;navPlaylists.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(PresentationDrag)&&under(e)?.Id!=null?DragDropEffects.Copy:DragDropEffects.None;if(e.Effects!=DragDropEffects.None&&Row(navPlaylists,e.OriginalSource) is ListBoxItem onto)DropMark.Show(onto,DropSide.Whole);else DropMark.Clear();e.Handled=true;};navPlaylists.DragLeave+=(_,_)=>DropMark.Clear();navPlaylists.Drop+=(_,e)=>{DropMark.Clear();e.Handled=true;if(under(e) is NavItem{Id:not null} n&&e.Data.GetData(PresentationDrag) is string id&&Guid.TryParse(id,out var song))Attempt(()=>AddToPlaylist(n.Id!.Value,song));};
  var navMenu=new ContextMenu();navPlaylists.ContextMenu=navMenu;navPlaylists.ContextMenuOpening+=(_,e)=>{var hit=(ItemsControl.ContainerFromElement(navPlaylists,e.OriginalSource as DependencyObject) as ListBoxItem)?.DataContext as NavItem??navPlaylists.SelectedItem as NavItem;if(hit==null||sundayView){e.Handled=true;return;}FillNavMenu(navMenu,hit);};
  // A right-click opens the menu without also opening the playlist under the pointer.
  navPlaylists.PreviewMouseRightButtonDown+=(_,e)=>e.Handled=true;
  return new Border{Child=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false}};
 }
 void AddToPlaylist(Guid list,Guid song){
  var p=doc.Playlists.Single(x=>x.Id==list);if(!string.IsNullOrWhiteSpace(p.SmartQuery))throw new InvalidOperationException("A smart playlist fills itself. Choose another playlist.");var s=doc.Library.Single(x=>x.Id==song);
  Rebase(ServicePlanner.WithPlaylist(doc,ServicePlanner.Insert(p,[s],ServicePlanner.Lines(p).Count())));state.Text=$"Added {s.Title} to {p.Name}.";
 }
 void SyncNav(){
  bool shelf=library.Visibility==Visibility.Visible;navBusy=true;
  try{
   void fill(ListBox list,NavItem[] items){if(!items.SequenceEqual(list.Items.OfType<NavItem>()))list.ItemsSource=items;}
   fill(navLibrary,[new(T("All presentations"),"\uE8F1"),..(doc.LibraryCollections??[]).Select(c=>new NavItem(c.Name,"\uE8B7",c.Id))]);fill(navPlaylists,PlaylistNav());
   navLibrary.SelectedItem=shelf?navLibrary.Items.OfType<NavItem>().FirstOrDefault(n=>n.Id==libraryCollection):null;navPlaylists.SelectedItem=shelf?null:navPlaylists.Items.OfType<NavItem>().FirstOrDefault(n=>n.Id==playlist);
  }finally{navBusy=false;}
  SyncServiceFilter();
 }
 Grid FilterBox(TextBox box,string hint,string name){hint=T(hint);
  var g=new Grid();box.Margin=new Thickness(0);box.Padding=new Thickness(25,2,6,2);box.MinHeight=25;AutomationProperties.SetName(box,name);g.Children.Add(box);var glass=Icon("\uE71C",11,TextMuted);glass.HorizontalAlignment=HorizontalAlignment.Left;glass.Margin=new Thickness(8,0,0,0);glass.IsHitTestVisible=false;g.Children.Add(glass);var words=Small(hint,12);words.Margin=new Thickness(27,0,0,0);words.IsHitTestVisible=false;g.Children.Add(words);box.TextChanged+=(_,_)=>words.Visibility=box.Text.Length>0?Visibility.Collapsed:Visibility.Visible;return g;
 }
 void FilterService(){var words=serviceFilter.Text.Trim();SystemDesk.Filter(setList,words==""?null:row=>row is SetRow s&&s.Label.Contains(words,StringComparison.CurrentCultureIgnoreCase));SyncServiceFilter();}
 void SyncServiceFilter(){
  if(emptyService==null)return;
  bool filtered=serviceFilter.Text.Trim().Length>0,empty=setList.Items.Count==0;
  int total=setList.ItemsSource?.OfType<SetRow>().Count()??0;
  itemCount.Text=T("Service order");
  serviceCount.Text=filtered?$"{setList.Items.Count} {T("of")} {total}":total.ToString();
  emptyService.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
  if(!empty)return;
  emptyServiceMessage.Text=T(filtered?"No matching service items":"This service is empty");
  resetServiceFilter.Visibility=filtered?Visibility.Visible:Visibility.Collapsed;
  planEmptyService.Visibility=!filtered&&!sundayView&&MayEdit?Visibility.Visible:Visibility.Collapsed;
 }

 // ---- Media -----------------------------------------------------------------------------
 FrameworkElement BuildMediaNav(){
  mediaNav.Background=Brushes.Transparent;mediaNav.BorderThickness=new Thickness(0);mediaNav.ItemTemplate=(DataTemplate)this.FindResource("NavRow");mediaNav.ItemContainerStyle=(Style)this.FindResource("NavItem");AutomationProperties.SetName(mediaNav,"Media lists");
  mediaNav.SelectionChanged+=(_,_)=>{if(navBusy||mediaNav.SelectedItem is not NavItem n||n.Header)return;Attempt(()=>{
   if(n.Kind=="bin")ChooseMediaBin(n.Id);else if(n.Kind=="camera"||n.Kind=="network"){SyncMediaNav();if(n.Kind=="camera")LiveInputPanel();else NetworkVideoPanel();return;}else FilterMedia(n.Kind);mediaTitle.Text=n.Name;});};
  var d=new DockPanel();var head=NavHeader("Media",MenuButton("\uE710","Add media",("Import media…",ImportMedia),("Media playlists…",MediaPlaylistEditor),("Media search folders…",MediaSearchPanel)));DockPanel.SetDock(head,Dock.Top);d.Children.Add(head);d.Children.Add(mediaNav);return d;
 }
 string mediaKind="all";
 void SyncMediaNav(){
  NavItem[] items=[new(T("All media"),"\uE8B9",null,"all"),new(T("Images"),"\uE91B",null,"image"),new(T("Video"),"\uE714",null,"video"),new(T("Audio"),"\uE8D6",null,"audio"),..((doc.MediaPlaylists??[]).Length>0?new[]{new NavItem(T("Playlists"),"",Header:true)}:Array.Empty<NavItem>()),..(doc.MediaPlaylists??[]).Select(p=>new NavItem(p.Name,p.Audio?"\uE8D6":"\uE90B",p.Id,"bin")),new(T("Inputs"),"",Header:true),new(T("Video input…"),"\uE722",null,"camera"),new(T("Network video…"),"\uE774",null,"network")];
  var was=navBusy;navBusy=true;try{if(!items.SequenceEqual(mediaNav.Items.OfType<NavItem>()))mediaNav.ItemsSource=items;mediaNav.SelectedItem=currentMediaBin is Guid id?items.FirstOrDefault(n=>n.Id==id):items.First(n=>n.Kind==mediaKind);mediaTitle.Text=(mediaNav.SelectedItem as NavItem)?.Name??T("All media");}finally{navBusy=was;}
 }
 void SetNextBar(bool on){nextBar=on;sessionPrefs=sessionPrefs with{NextBar=on};StorePreferences();ShowTransport();}
 void ShowTransport(){
  if(transportBar!=null)transportBar.Visibility=nextBar||sundayView||activeEditorMode!=null?Visibility.Visible:Visibility.Collapsed;
  if(stepForward!=null){
   stepForward.Background=activeEditorMode==null?Ui.Blue:Tone("#253953");
   stepForward.BorderBrush=activeEditorMode==null?Ui.Blue:Tone("#476B99");
  }
  UpdateStatusLine();
 }
}
