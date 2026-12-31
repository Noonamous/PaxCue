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
  headerLine=new DockPanel{LastChildFill=true,VerticalAlignment=VerticalAlignment.Center};
  var shell=FullOnly(new Border{Child=headerLine,Background=Ui.Ground,Height=68});
  toolbarShell=shell;DockPanel.SetDock(shell,Dock.Top);root.Children.Add(shell);BuildSundayBar(root);
  headerActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  var right=headerActions;DockPanel.SetDock(right,Dock.Right);headerLine.Children.Add(right);
  var sunday=Tool("\uE740","Sunday view",NavigateTo(()=>SetSundayView(true)));
  Ui.Round(sunday);sunday.BorderBrush=Ui.Edge;
  right.Children.Add(sunday);
  foldAtNarrow.Add(((StackPanel)sunday.Content).Children[1]);
  right.Children.Add(lookTool=MenuTool("\uE7B3","Looks",m=>{foreach(var l in doc.Looks){var i=new MenuItem{Header=l.Name.Replace("_","__"),IsChecked=l.Name==engine.State.Look};i.Click+=(_,_)=>Attempt(()=>engine.Execute(new CueAction(ActionKind.SetLook,Argument:l.Name)));m.Items.Add(i);}m.Items.Add(new Separator());FillMenu(m,[("Looks…",LookEditor)]);}));
  right.Children.Add(liveTool=MenuTool("\uE93E","Capture",FillCaptureMenu));liveTool.ToolTip=T("Recording and streaming");
  foldAtNarrow.Insert(0,((StackPanel)lookTool.Content).Children[1]);
  right.Children.Add(Ui.Rule(18));
  right.Children.Add(Switch("Audience",false,out audienceRing));right.Children.Add(Switch("Stage",true,out stageRing));
  right.Children.Add(healthTool=MenuTool("\uE72E","Status",menu=>FillMenu(menu,[
   ("Output dashboard",ShowOutputDashboard),("Performance and health",ShowHealth),("Preflight check…",Preflight),
   ("",null),("Set up screens…",SetUpScreens),("Multiview",ShowMultiview)
  ])));
  foreach(var b in right.Children.OfType<Button>())Ui.Round(b);
  var document=new DockPanel{HorizontalAlignment=HorizontalAlignment.Left};
  var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(controls,Dock.Right);document.Children.Add(controls);
  saveTool=IconButton("\uE74E","Save workspace (Ctrl+S)",NavigateTo(Save),15);
  undoTool=IconButton("\uE7A7","Undo (Ctrl+Z)",UndoDraft,15);
  redoTool=IconButton("\uE7A6","Redo (Ctrl+Y)",RedoDraft,15);
  foreach(var b in new[]{saveTool,undoTool,redoTool}){
   b.Width=b.Height=32;((TextBlock)b.Content).Foreground=Ui.Soft;controls.Children.Add(b);
  }
  document.Children.Add(workspaceMenu=WorkspaceMenu());
  documentTools=FullOnly(document);AttachToolbarMenu(shell);ArrangeToolbar();
  Loaded+=(_,_)=>{SyncWorkspaceName();FitToolbar(ActualWidth);};
 }
 void FitToolbar(double width){
  if(width<=0||headerActions==null||workspaceName==null||workspaceMenu==null||headerLine==null||toolbarShell==null)return;
  var size=new Size(double.PositiveInfinity,double.PositiveInfinity);
  double actual=width;width=Math.Max(MinimumDeskWidth,width);
  bool small=width<1250||ActualHeight<720;
  int edge=small?10:width<1440?16:24;
  toolbarShell.Height=small?50:ActualHeight<800?56:64;
  headerLine.Margin=new Thickness(edge,0,edge,0);
  workspaceName.FontSize=VerticalToolbar?(small?23:width<1440?27:31):14;
  workspaceMenu.Height=VerticalToolbar?(small?40:46):32;
  // During SizeChanged, a parent can still report its previous arranged
  // width. Measure each caption and glyph directly, including the recording
  // timer. Only optional labels fold, never the status or output switches.
  var actions=headerActions.Children.OfType<Button>().ToArray();
  foreach(var v in foldAtNarrow)v.Visibility=Visibility.Visible;
  double used=0;
  foreach(var part in headerActions.Children.OfType<FrameworkElement>()){
   if(part is Button b&&b.Content is StackPanel content){
    used+=b.Margin.Left+b.Margin.Right;
    foreach(var child in content.Children.OfType<FrameworkElement>()){
     child.Measure(size);used+=Math.Ceiling(child.DesiredSize.Width);
    }
   }else{part.Measure(size);used+=Math.Ceiling(part.DesiredSize.Width);}
  }
  double budget=width-2*edge-(VerticalToolbar?(small?60:72)+120:2);
  int inset=small?6:9;
  double actionsWidth()=>used+actions.Length*2*inset;
  double minimum=VerticalToolbar?204:railCommands.Count*(small?51:56)+16;
  foreach(var v in foldAtNarrow){
   if(budget-actionsWidth()>=minimum)break;
   used-=Math.Ceiling(v.DesiredSize.Width);v.Visibility=Visibility.Collapsed;
  }
  if(!VerticalToolbar&&budget-actionsWidth()<railCommands.Count*47+12)inset=4;
  if(!VerticalToolbar&&(budget-railCommands.Count*44-8)/actionsWidth()<.83)inset=2; // Else the longest words of the Capture button get too small to read.
  foreach(var b in actions)b.Padding=new Thickness(inset,0,inset,0);
  double maxActions=budget-(VerticalToolbar?96:railCommands.Count*44+8);
  double scale=Math.Clamp(maxActions/Math.Max(1,actionsWidth()),.65,1);
  if(scale==1)headerActions.LayoutTransform=Transform.Identity;
  else headerActions.LayoutTransform=new ScaleTransform(scale,scale);
  double remaining=budget-Math.Ceiling(actionsWidth()*scale);
  FitRail(remaining-(remaining>railCommands.Count*50?16:5),width,small);
  titleMenu?.Measure(size);
  // Preserve a usable drag area before the native window controls. Narrow
  // titles elide their text, retaining the complete workspace in the tooltip.
  var captionBudget=actual-54-(titleMenu?.DesiredSize.Width??0)-132-82-124;
  workspaceMenu.MaxWidth=VerticalToolbar?Math.Clamp(remaining,82,580):Math.Clamp(captionBudget,60,360);
 }
 // Show, Edit and Reflow are three views of the same song. Leaving an editor through the toolbar saves it as one undo step.
 readonly Dictionary<string,Button> modeTools=[];FrameworkElement? toolbarShell;Action? modeSave;Guid? modeSong;string modeName="Show";
 void MarkTool(string name){
  modeName=name;SyncRail();
 }
 void GoTo(string name){
  if(activeEditorMode==null){if(name=="Show")ShowPlaylistDetail();else if(name=="Edit")EditSelectedSlide();else if(name=="Bible")BiblePanel();else if(name=="Chart")ChartPanel();else Reflow();return;}
  if(modeSave==null){if(LeaveOpenView())GoTo(name);return;}
  if(name==modeName)return;var song=modeSong??chartMode?.Song;if(!LeaveOpenView()||name=="Show")return;if(name is "Bible" or "Chart"||doc.Library.All(p=>p.Id!=song)){GoTo(name);return;}
  if(name=="Reflow"){OpenReflowMode(doc.Library.FirstOrDefault(p=>p.Id==song));return;}
  var at=engine.Cursor>=0&&engine.Cursor<engine.Sequence.Count&&engine.Sequence[engine.Cursor].Presentation==song?engine.Sequence[engine.Cursor]:engine.Sequence.FirstOrDefault(o=>o.Presentation==song);if(at!=null)EditVisualCue(at);else throw new InvalidOperationException("Add this presentation to the service to edit its slides.");
 }
 Button MenuTool(string glyph,string label,Action<ContextMenu> fill){Button b=null!;b=Tool(glyph,label,()=>{var m=new ContextMenu{PlacementTarget=b,Placement=ToolbarPlacement(b)};fill(m);m.IsOpen=true;});return b;}
 Button Switch(string label,bool stage,out Ellipse ring){
  var b=Tool("",label,()=>SwitchOutputs(stage));var p=(StackPanel)b.Content;p.Children.RemoveAt(0);ring=new Ellipse{Width=12,Height=12,StrokeThickness=2.5,Stroke=Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(2,0,2,0)};p.Children.Insert(0,new Border{Width=30,Height=16,CornerRadius=new CornerRadius(8),Background=Ui.House,BorderBrush=Ui.Edge,BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,Child=ring});b.ToolTip=T(stage?"Turn the stage screens on or off":"Turn the audience screens on or off");return b;
 }
 /// <summary>On opens the saved screens of that kind; off closes every open one. Nothing here runs without a press.</summary>
 void SwitchOutputs(bool stage){
  var open=outputs.Where(o=>o.Value.IsStage==stage).Select(o=>o.Key).ToArray();string kind=stage?"stage":"audience";
  if(open.Length>0){foreach(var w in open)w.Close();state.Text=$"The {kind} screens are off.";return;}
  var saved=ServiceScreens.Where(p=>p.Stage==stage).ToArray();if(saved.Length>0){TurnOnScreens(saved);return;}
  if(!MayEdit)throw new InvalidOperationException($"No {kind} screen has been set up yet.");SetUpScreens();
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
  changed|=SetCaptureStatus(recorder!=null,StreamSending,RecordingTime);
  if(healthTool!=null){
   var signal=DeskSignal();
   var group=(StackPanel)healthTool.Content;
   ((TextBlock)group.Children[0]).Text=signal.Icon;
   ((TextBlock)group.Children[1]).Foreground=signal.Ink;
   say(healthTool,signal.Label,signal.Ink);
   healthTool.ToolTip=signal.Detail;
   AutomationProperties.SetItemStatus(healthTool,signal.Label);
   AutomationProperties.SetHelpText(healthTool,signal.Detail);
  }
  SyncWorkspaceName();if(changed)FitToolbar(this.ActualWidth);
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
   if(n.Kind=="bin")ChooseMediaBin(n.Id);else if(n.Kind=="camera"||n.Kind=="network"){QueueMediaInput(n);return;}else FilterMedia(n.Kind);mediaTitle.Text=n.Name;});};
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
  FitAdvance();SyncRail();SyncWorkspaceName();UpdateStatusLine();
 }
}
