using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using Studio.Core;
namespace PresenterStudio;
// The Show screen: service on the left, slides in the middle, program and live controls on the
// right, and one transport bar along the bottom that stays reachable while editing.
public partial class MainWindow{
 static readonly Dictionary<string,SolidColorBrush> tones=new(StringComparer.OrdinalIgnoreCase);
 // Frozen and shared: a large service otherwise creates thousands of identical brushes.
 static SolidColorBrush Tone(string hex){if(tones.TryGetValue(hex,out var known))return known;var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;b.Freeze();if(tones.Count<500)tones[hex]=b;return b;}
 static SolidColorBrush ToneOr(string? hex,string fallback){try{return Tone(hex??fallback);}catch(FormatException){return Tone(fallback);}}
 /// <summary>A quiet version of a group color, so many of them together stay calm. The mixture sits on the panel color.</summary>
 static SolidColorBrush Hush(SolidColorBrush c,double share){byte mix(byte a,byte b)=>(byte)Math.Round(a*share+b*(1-share));var p=Ui.Panel.Color;return Tone($"#{mix(c.Color.R,p.R):X2}{mix(c.Color.G,p.G):X2}{mix(c.Color.B,p.B):X2}");}
 static readonly Brush Base=Ui.Ground,Panel=Ui.Panel,Rail=Ui.Lift,Raised=Ui.Control,Divider=Ui.Line,TextMain=Ui.Text,TextMuted=Ui.Soft,Accent=Ui.Live,FocusBlue=Ui.Sky,Good=Tone("#A3D9BE"),Warn=Ui.Live,Bad=Ui.Bad;
 public static string LiveLabel=>T("Live");
 public static string NextLabel=>T("Next");
 static readonly Brush Bench=Ui.Shade;
 static readonly FontFamily IconFont=Ui.Icons;
 readonly TextBlock outputStatus=new(){FontSize=11,Foreground=TextMuted},programStatus=new(){FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=TextMuted,TextTrimming=TextTrimming.CharacterEllipsis},clockLabel=new(){FontSize=20,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center};
 readonly TextBlock nowText=new(){FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=TextMain,TextTrimming=TextTrimming.CharacterEllipsis},nextText=new(){FontSize=12,Foreground=TextMuted,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,2,0,0)},progressText=new(){FontSize=11,Foreground=TextMuted};
 readonly List<(Button B,Plane Plane)> clearLayers=[];
 Grid? workspaceGrid;RowDefinition? mediaRow,mediaSplitter;Border? mediaDrawer;ScrollViewer? cueScroll;Selector? previewSelect;ListBox? viewTabs;
 Button? blackButton,stepBack,stepForward;
 Border? advanceKey;
 ColumnDefinition? leftColumn,rightColumn;FrameworkElement? transportBar,statusBar;StackPanel? emptyService;
 readonly TextBlock serviceCount=new(){FontSize=12,Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,8,0)};
 TextBlock emptyServiceMessage=null!;Button resetServiceFilter=null!,planEmptyService=null!;
 bool mediaVisible,compact;DateTime messageAt=DateTime.MinValue;

 // ---- Small building blocks -------------------------------------------------------------
 new static TextBlock Icon(string glyph,double size=14,Brush? brush=null)=>new(){Text=glyph,FontFamily=IconFont,FontSize=size,Foreground=brush??TextMain,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 static TextBlock Small(string text,int size=11,Brush? brush=null)=>new(){Text=T(text),FontSize=size,Foreground=brush??TextMuted,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 static TextBlock Note(string text)=>new(){Text=T(text),FontSize=13,Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,8)};
 static TextBlock Heading(string text)=>new(){Text=T(text),FontFamily=Ui.Display,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=TextMain,Margin=new Thickness(0,12,0,6),TextTrimming=TextTrimming.CharacterEllipsis};
 Button Tool(string glyph,string label,Action run,bool selected=false){
  var p=new StackPanel{Orientation=Orientation.Horizontal};
  p.Children.Add(Icon(glyph,15,TextMain));p.Children.Add(new TextBlock{Text=T(label),FontSize=13,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,0,0,0)});
  var b=new Button{Content=p,Height=34,Padding=new Thickness(10,0,10,0),Margin=new Thickness(1,0,1,0),Background=selected?Raised:Brushes.Transparent,BorderBrush=Brushes.Transparent,ToolTip=T(label)};
  AutomationProperties.SetName(b,T(label));b.Click+=(_,_)=>Attempt(run);return b;
 }
 Button Mini(string text,Action run,string? tip=null){var b=MiniFace(text,tip);b.Click+=(_,_)=>Attempt(run);return b;}
 Button MiniFace(string text,string? tip=null){var b=new Button{Content=T(text)};b.MinHeight=28;b.Padding=new Thickness(10,4,10,4);b.Margin=new Thickness(0,0,4,4);b.ToolTip=tip==null?null:T(tip);AutomationProperties.SetName(b,T(tip??text));return Ui.Round(b);}
 Button IconButton(string glyph,string tip,Action run,double size=13){var b=Btn("",run);b.Content=Icon(glyph,size);b.Width=28;b.MinHeight=26;b.Padding=new Thickness(0);b.Margin=new Thickness(1,0,1,0);b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.ToolTip=T(tip);AutomationProperties.SetName(b,T(tip));return Ui.Round(b);}
 internal static Button Primary(Button b){
  b.Background=Ui.Text;b.BorderBrush=Brushes.Transparent;b.BorderThickness=new Thickness(0);
  b.Foreground=Ui.Ink;b.FontWeight=FontWeights.SemiBold;
  if(b.Content is TextBlock glyph)glyph.Foreground=Ui.Ink;
  if(b.Content is StackPanel group)foreach(var label in group.Children.OfType<TextBlock>())label.Foreground=Ui.Ink;
  return Ui.Round(b);
 }
 Border Bar(UIElement child,Brush? bg=null)=>new(){Background=bg??Ui.House,Child=child,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1)};
 DockPanel Strip(string label,params Button[] actions){
  var dock=new DockPanel{LastChildFill=true,Margin=new Thickness(10,3,4,3),MinHeight=28};
  var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(right,Dock.Right);dock.Children.Add(right);foreach(var b in actions)right.Children.Add(b);
  var t=Small(label,12,TextMain);t.FontWeight=FontWeights.SemiBold;dock.Children.Add(t);return dock;
 }
 static GridSplitter Splitter(bool vertical)=>new Divide(vertical);
 ListBox Segments(string name,string[] items,int selected,Action<int> changed){
  var l=new ListBox{Style=(Style)this.FindResource("Segments"),ItemsSource=items.Select(T).ToArray(),SelectedIndex=selected,VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(l,name);
  l.SelectionChanged+=(_,_)=>{if(l.SelectedIndex>=0)Attempt(()=>changed(l.SelectedIndex));};return l;
 }
 Button MenuButton(string glyph,string tip,params (string Label,Action? Run)[] items){
  var menu=new ContextMenu();FillMenu(menu,items);Button b=null!;b=IconButton(glyph,tip,()=>{menu.PlacementTarget=b;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;});return b;
 }
 // A null action is a separator, so related commands stay visibly grouped.
 static DataTemplate NamedTemplate(string member){var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(member));label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);return new DataTemplate{VisualTree=label};}
 // ---- Show screen -----------------------------------------------------------------------
 void Build(){
  var bar=new DockPanel();brandSlot=new Border{Background=Ui.House,Child=Ui.Mark(),Width=72,Height=38};
  bar.Children.Add(brandSlot);WindowFrame.Dress(this,bar);WindowFrame.SetBackdrop(this,new Border{Background=Ui.Ground});
  AutomationProperties.SetName(library,"Presentation library");AutomationProperties.SetName(setList,"Service order");AutomationProperties.SetName(playlists,"Playlist selection");AutomationProperties.SetName(searchBox,"Search presentations and lyrics");AutomationProperties.SetName(layouts,"Stage layout");
  var root=new DockPanel{LastChildFill=true};Host.Children.Add(root);BuildMenu(bar);SystemDesk.Menus(this,bar);BuildModeRail(root);BuildToolbar(root);BuildStatus(root);BuildTransport(root);
  workspaceGrid=new Grid();var g=workspaceGrid;root.Children.Add(g);
  leftColumn=new(){Width=new GridLength(256),MinWidth=180};rightColumn=new(){Width=new GridLength(360),MinWidth=280};
  g.ColumnDefinitions.Add(leftColumn);g.ColumnDefinitions.Add(new(){Width=new GridLength(1)});g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star),MinWidth=260});g.ColumnDefinitions.Add(new(){Width=new GridLength(1)});g.ColumnDefinitions.Add(rightColumn);
  g.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star),MinHeight=310});mediaSplitter=new(){Height=new GridLength(0)};g.RowDefinitions.Add(mediaSplitter);mediaRow=new(){Height=new GridLength(0)};g.RowDefinitions.Add(mediaRow);
  void place(UIElement e,int col,int row=0,int cs=1,int rs=1){Grid.SetColumn(e,col);Grid.SetRow(e,row);Grid.SetColumnSpan(e,cs);Grid.SetRowSpan(e,rs);g.Children.Add(e);}
  place(new Border{Child=BuildSidebar(),Background=Ui.Ground},0);place(Splitter(true),1);place(new Border{Child=BuildCenter(),Background=Ui.Deep},2);place(Splitter(true),3,0,1,3);
  mediaDrawer=BuildMediaDrawer();mediaDrawer.Visibility=Visibility.Collapsed;place(mediaDrawer,0,2,3);place(Splitter(false),0,1,3);
  place(new Border{Child=BuildLivePanel(),Background=Ui.Panel,CornerRadius=new CornerRadius(16)},4,0,1,3);SetupShowDrag();
  SizeChanged+=(_,_)=>FitLayout();FitLayout();nextBar=sessionPrefs.NextBar;if(!nextBar&&!sundayView)transportBar!.Visibility=Visibility.Collapsed;FitAdvance();
  bool opened=false;ContentRendered+=(_,_)=>{if(opened)return;opened=true;if(!compact&&!sundayView&&!mediaVisible&&!sessionPrefs.HideMedia&&mediaList.HasItems)ToggleMedia();};
  System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock)).AddValueChanged(state,(_,_)=>{messageAt=DateTime.UtcNow;state.Foreground=TextMain;});
 }
 int widthClass=-1;
 void FitLayout(){
  FitOperatorContent();
  var width=ActualWidth>0?ActualWidth:Width;var height=ActualHeight>0?ActualHeight:Height;
  FitToolbar(width);
  if(leftColumn==null||rightColumn==null||workspaceGrid==null)return;
  compact=width<1250||height<720;
  int category=compact?0:width<1440?1:width<1710?2:3;
  if(widthClass==category){FitOpenMode();return;}
  widthClass=category;
  // A deliberate change of size band resets the split. Within a band, the
  // operator's dragged column widths are preserved on every resize.
  var (left,right,edge,gap)=category switch{
   0=>(188,280,10,10),1=>(226,310,16,14),2=>(258,340,24,20),_=>(282,372,24,24)
  };
  leftColumn.Width=new GridLength(left);rightColumn.Width=new GridLength(right);
  workspaceGrid.Margin=new Thickness(edge,0,edge,compact?5:10);
  foreach(int c in new[]{1,3})workspaceGrid.ColumnDefinitions[c].Width=new GridLength(gap);
  if(sundayView){cardWidth=compact?210:236;ResizeCards();}
  FitOpenMode();
 }
 void BuildMenu(DockPanel root){
  var menu=new Menu{Background=Brushes.Transparent,Foreground=TextMain,Padding=new Thickness(4,0,0,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(menu,Dock.Left);root.Children.Add(FullOnly(menu));titleMenu=menu;titleBar=root;
  PopulateDeskMenu(menu);
 }
 void BuildStatus(DockPanel root){
  var footer=new DockPanel{Margin=new Thickness(17,0,17,0)};
  BuildAutomationStop(footer);
  outputStatus.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(outputStatus,Dock.Right);footer.Children.Add(FullOnly(outputStatus));
#if !MAC
  state.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){Source=state});
#endif
  state.FontSize=12;state.Foreground=TextMuted;state.TextWrapping=TextWrapping.NoWrap;state.TextTrimming=TextTrimming.CharacterEllipsis;state.VerticalAlignment=VerticalAlignment.Center;LiveRegions.Region(state);footer.Children.Add(state);
  var bar=new Border{Background=Tone("#0C0D0F"),Height=24,Child=footer};
#if MAC
  statusBar=bar;
#else
  statusBar=WithDisplayLossNotice(bar);
#endif
  DockPanel.SetDock(statusBar,Dock.Bottom);root.Children.Add(statusBar);statusBar.SizeChanged+=(_,_)=>FitOpenMode();
 }
 readonly Border currentColor=ServiceSwatch(),upcomingColor=ServiceSwatch();
 static Border ServiceSwatch()=>new(){
  Width=10,Height=10,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center,
  Margin=new Thickness(0,1,8,0),Visibility=Visibility.Collapsed
 };
 static void CueSwatch(Border mark,Occurrence? cue){
  mark.Visibility=cue==null?Visibility.Collapsed:Visibility.Visible;
  if(cue!=null){mark.Background=ToneOr(cue.Color,"#808690");mark.ToolTip=cue.Title+" · "+cue.Section;}
 }
 void BuildTransport(DockPanel root){
  var grid=new Grid{Margin=new Thickness(18,9,18,9)};
  foreach(var w in new[]{GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto,GridLength.Auto})grid.ColumnDefinitions.Add(new(){Width=w});
  void put(UIElement e,int c){Grid.SetColumn(e,c);grid.Children.Add(e);}
  Button big(string glyph,string text,Action run,string tip,double width){
   var p=new StackPanel{Orientation=Orientation.Horizontal};
   var symbol=Icon(glyph,15);symbol.ClearValue(TextBlock.ForegroundProperty);p.Children.Add(symbol);
   p.Children.Add(new TextBlock{Text=T(text),Margin=new Thickness(8,0,0,0),FontSize=13,VerticalAlignment=VerticalAlignment.Center});
   var b=Ui.Round(Btn("",run),30);b.Content=p;b.MinWidth=width;b.Height=40;
   b.Padding=new Thickness(14,0,14,0);b.Margin=new Thickness(0,0,7,0);
   b.Background=Brushes.Transparent;b.BorderBrush=Ui.Edge;b.ToolTip=T(tip);
   AutomationProperties.SetName(b,text);AutomationProperties.SetHelpText(b,T(tip));bigTransport.Add(b);return b;
  }
  var go=new StackPanel{Orientation=Orientation.Horizontal};
  var prior=stepBack=big("\uE892","Previous",ManualPrevious,"Take the previous cue (Left, Page Up)",40);
  var previousLabel=(TextBlock)((StackPanel)prior.Content).Children[1];
  go.Children.Add(prior);
  stepForward=Primary(big("\uE893","Next",ManualNext,"Take the next cue (Right, Page Down)",128));
  var advance=(StackPanel)stepForward.Content;
  var nextTitle=(TextBlock)advance.Children[1];nextTitle.FontSize=16;nextTitle.Margin=new Thickness(0);
  advance.Children.RemoveAt(0);
  var arrow=Ui.Glyph("\uE72A",13,Ui.Ink);
  advance.Children.Add(advanceKey=new Border{CornerRadius=new CornerRadius(5),BorderBrush=Tone("#A4A7AC"),BorderThickness=new Thickness(1),
   Width=27,Height=21,Margin=new Thickness(13,0,0,0),VerticalAlignment=VerticalAlignment.Center,Child=arrow,IsHitTestVisible=false});
  go.Children.Add(stepForward);put(go,0);
  var words=new Grid{Margin=new Thickness(14,0,15,0),VerticalAlignment=VerticalAlignment.Center};
  words.ColumnDefinitions.Add(new());words.ColumnDefinitions.Add(new());
  words.RowDefinitions.Add(new(){Height=GridLength.Auto});words.RowDefinitions.Add(new(){Height=GridLength.Auto});
  DockPanel withMark(Border mark,TextBlock text){
   var line=new DockPanel{LastChildFill=true};line.Children.Add(mark);line.Children.Add(text);words.Children.Add(line);return line;
  }
  var current=withMark(currentColor,nowText);var next=withMark(upcomingColor,nextText);
  nowText.FontSize=14;nextText.FontSize=13;nextText.Foreground=Ui.Soft;
  Grid.SetColumnSpan(current,2);Grid.SetColumnSpan(next,2);Grid.SetRow(next,1);
  put(words,1);
  var clears=new StackPanel{Orientation=Orientation.Horizontal};
  var clear=big("\uE894","Clear slide",ManualClear,"Clear the slide layer only (F9)",99);
  blackButton=big("\uE7E8","Black",ManualBlack,"Black out the audience (F8)",92);
  blackLabel=((StackPanel)blackButton.Content).Children.OfType<TextBlock>().Last();
  clearGroupButton=big("\uE74D","Clear all",PerformClearGroup,"Clear all layers, audio and timers",90);
  clearGroupButton.BorderBrush=Brushes.Transparent;clearGroupButton.Foreground=Ui.Soft;
  UpdateClearGroupButton();
  clears.Children.Add(clear);clears.Children.Add(blackButton);clears.Children.Add(FullOnly(clearGroupButton));put(clears,3);
  var item=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,18,0)};
  itemTime.HorizontalAlignment=HorizontalAlignment.Right;itemPlan.HorizontalAlignment=HorizontalAlignment.Right;
  item.Children.Add(itemTime);item.Children.Add(itemPlan);put(item,2);
  var time=new StackPanel{Margin=new Thickness(8,0,0,0),MinWidth=76,VerticalAlignment=VerticalAlignment.Center};
  clockLabel.HorizontalAlignment=HorizontalAlignment.Right;progressText.HorizontalAlignment=HorizontalAlignment.Right;
  time.Children.Add(clockLabel);time.Children.Add(progressText);put(time,4);
  grid.SizeChanged+=(_,e)=>{
   bool dense=e.NewSize.Width<1170;
   bool showLabel=!dense||sundayView;
   previousLabel.Visibility=showLabel?Visibility.Visible:Visibility.Collapsed;
   prior.Padding=showLabel?new Thickness(14,0,14,0):new Thickness(0);
   clockLabel.FontSize=dense?17:20;
   stepForward.MinWidth=dense?108:128;
   foreach(var b in new[]{clear,blackButton,clearGroupButton})b.Padding=new Thickness(dense?8:13,0,dense?8:13,0);
  };
  words.SizeChanged+=(_,e)=>{
   bool spread=e.NewSize.Width>=470;
   Grid.SetColumnSpan(current,spread?1:2);Grid.SetColumnSpan(next,spread?1:2);
   Grid.SetColumn(next,spread?1:0);Grid.SetRow(next,spread?0:1);
   current.Margin=new Thickness(0,0,spread?18:0,0);
   nextText.FontSize=spread?14:12;nextText.Margin=new Thickness(0,spread?0:1,0,0);
  };
  var bar=new Border{Background=Tone("#0C0D0F"),BorderBrush=Ui.Rim,BorderThickness=new Thickness(0,1,0,0),Child=grid};
  transportBar=bar;DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
  bar.SizeChanged+=(_,_)=>FitOpenMode();
 }
 FrameworkElement BuildSidebar(){
  var left=new DockPanel();
  var side=new Grid();left.Children.Add(side);navRow=new(){Height=GridLength.Auto,MaxHeight=250};navSplit=new(){Height=new GridLength(1)};side.RowDefinitions.Add(navRow);side.RowDefinitions.Add(navSplit);side.RowDefinitions.Add(new(){MinHeight=120});
  navContent=BuildNav();side.Children.Add(FullOnly(new Border{Child=navContent}));SetFoldersOpen(false);var split=FullOnly(Splitter(false));split.DragStarted+=(_,_)=>navRow.MaxHeight=double.PositiveInfinity;Grid.SetRow(split,1);side.Children.Add(split);left.SizeChanged+=(_,_)=>{if(mediaNavColumn!=null)mediaNavColumn.Width=new GridLength(left.ActualWidth);};
  var body=new Grid();Grid.SetRow(body,2);side.Children.Add(body);
  var service=new DockPanel();var shelf=new DockPanel{Visibility=Visibility.Collapsed};body.Children.Add(service);body.Children.Add(shelf);
  // Either list can be shown by a command or a shortcut, so the surrounding panel follows it.
  var watch=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty,typeof(ListBox));
  watch.AddValueChanged(library,(_,_)=>{bool on=library.Visibility==Visibility.Visible;shelf.Visibility=on?Visibility.Visible:Visibility.Collapsed;service.Visibility=on?Visibility.Collapsed:Visibility.Visible;SetFoldersOpen(on);SyncNav();SyncRail();});
  // Service
  var pick=sidebarPick;playlists.MinHeight=34;playlists.DropDownClosed+=(_,_)=>{if(sundayView)setList.Focus();};playlists.ItemTemplate=NamedTemplate("Name");playlists.FontWeight=FontWeights.SemiBold;pick.Children.Add(playlists);pick.Visibility=Visibility.Collapsed;DockPanel.SetDock(pick,Dock.Top);service.Children.Add(pick);
  var items=new DockPanel{Margin=new Thickness(0,0,0,3),MinHeight=36};var addItem=MenuButton("\uE710","Add to this service",("Add song",()=>{ShowLibraryDetail();searchBox.Focus();}),("New presentation…",NewPresentation),("Bible passages…",BiblePanel),("",null),("Header…",AddServiceHeader),("Placeholder…",AddPlaceholder),("",null),("Plan this service…",()=>OpenPlanner()));DockPanel.SetDock(addItem,Dock.Right);items.Children.Add(addItem);DockPanel.SetDock(serviceCount,Dock.Right);items.Children.Add(serviceCount);items.Children.Add(ServiceFolders());var itemHead=FullOnly(new Border{Background=Base,Child=items});DockPanel.SetDock(itemHead,Dock.Top);service.Children.Add(itemHead);
  var serviceFootBar=new Border{Child=FilterBox(serviceFilter,"Filter","Filter this service"),Padding=new Thickness(0,7,0,3),BorderBrush=Ui.Line,BorderThickness=new Thickness(0,1,0,0)};serviceFilter.TextChanged+=(_,_)=>FilterService();serviceFilter.KeyDown+=(_,e)=>{if(e.Key==Key.Escape){serviceFilter.Clear();e.Handled=true;}};DockPanel.SetDock(serviceFootBar,Dock.Bottom);service.Children.Add(FullOnly(serviceFootBar));
  setList.Background=Brushes.Transparent;setList.BorderThickness=new Thickness(0);setList.MaxHeight=double.PositiveInfinity;setList.ItemTemplate=(DataTemplate)this.FindResource("ServiceRow");setList.ItemContainerStyle=(Style)this.FindResource("ServiceItem");
  var listHost=new Grid();listHost.Children.Add(setList);emptyService=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20),Visibility=Visibility.Collapsed};
  emptyService.Children.Add(emptyServiceMessage=new TextBlock{FontSize=14,TextWrapping=TextWrapping.Wrap,Foreground=TextMain,Margin=new Thickness(0,0,0,10)});
  emptyService.Children.Add(resetServiceFilter=Mini("Clear filter",()=>{serviceFilter.Clear();serviceFilter.Focus();}));
  emptyService.Children.Add(planEmptyService=Mini("Plan service",()=>OpenPlanner()));emptyService.HorizontalAlignment=HorizontalAlignment.Left;
  listHost.Children.Add(emptyService);service.Children.Add(listHost);
  playlists.SelectionChanged+=(_,_)=>{if(!refreshing&&playlists.SelectedItem is Playlist p){playlist=p.Id;ShowPlaylistDetail();RefreshExtras();}};
  setList.SelectionChanged+=(_,_)=>{if(!refreshing&&setList.SelectedItem is SetRow s){if(browsing)SetlistView();SyncOrderStrip();for(int i=0;i<engine.Sequence.Count&&i<cueCards.Count;i++)if(engine.Sequence[i].Entry==s.Entry.Id){ScrollToBlock(i);break;}}};
  var serviceMenu=new ContextMenu();FillMenu(serviceMenu,[("Edit slides",EditSelectedSlide),("Reflow lyrics",Reflow),("Groups and arrangements…",GroupEditor),("Repeat chorus in this service",RepeatGroup),("Song information…",SongMetadataEditor),("",null),("Move up",()=>MoveSelectedEntry(-1)),("Move down",()=>MoveSelectedEntry(1)),("Duplicate in service",DuplicateSelectedEntry),("Remove from service",RemoveSelectedEntry)]);setList.ContextMenu=serviceMenu;var slotMenu=new ContextMenu();setList.ContextMenuOpening+=(_,e)=>{if(sundayView){e.Handled=true;return;}setList.ContextMenu=serviceMenu;if(setList.SelectedItem is not SlotRow slot)return;e.Handled=true;FillSlotMenu(slotMenu,slot);slotMenu.PlacementTarget=setList;slotMenu.IsOpen=true;};setList.MouseDoubleClick+=(_,_)=>{if(!sundayView&&setList.SelectedItem is SlotRow slot)Attempt(()=>ChooseForPlaceholder(slot));};
  setList.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Delete){Attempt(RemoveSelectedEntry);e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.Alt&&e.SystemKey is Key.Up or Key.Down&&Keyboard.Modifiers==ModifierKeys.Alt){Attempt(()=>MoveSelectedEntry(e.SystemKey==Key.Up?-1:1));e.Handled=true;}};
  // Library
  var shelfHead=new DockPanel{Margin=new Thickness(10,3,4,3)};var fresh=IconButton("\uE710","New presentation",NewPresentation);DockPanel.SetDock(fresh,Dock.Right);shelfHead.Children.Add(fresh);shelfHead.Children.Add(detailTitle);detailTitle.FontSize=12;detailTitle.FontWeight=FontWeights.SemiBold;detailTitle.Foreground=TextMain;detailTitle.VerticalAlignment=VerticalAlignment.Center;detailTitle.TextTrimming=TextTrimming.CharacterEllipsis;var shelfTop=new Border{Background=Bench,Child=shelfHead};DockPanel.SetDock(shelfTop,Dock.Top);shelf.Children.Add(shelfTop);
  searchBox.ToolTip="Words match anywhere in a song. Narrow with title: lyrics: author: ccli: key: section: tag: or quote a \"phrase\".";searchBox.TextChanged+=(_,_)=>{searchDelay.Stop();if(verify)RefreshSearch();else searchDelay.Start();};searchDelay.Tick+=(_,_)=>{searchDelay.Stop();RefreshSearch();};
  searchBox.KeyDown+=(_,e)=>{if(e.Key==Key.Escape&&searchBox.Text.Length>0){searchBox.Clear();e.Handled=true;}else if(e.Key==Key.Down&&library.Items.Count>0){library.Focus();e.Handled=true;}};
  collectionChoice.SelectionChanged+=(_,_)=>{if(!refreshing&&collectionChoice.SelectedItem is CollectionOption c){libraryCollection=c.Id;SelectLibraryCollection();}};
  var shelfFoot=new DockPanel{Margin=new Thickness(4,3,0,3)};var addSet=Mini("Add to service",AddToSet,"Add the chosen song to the open service");addSet.Margin=new Thickness(4,0,4,0);DockPanel.SetDock(addSet,Dock.Right);shelfFoot.Children.Add(addSet);shelfFoot.Children.Add(FilterBox(searchBox,"Search","Search presentations and lyrics"));var shelfFootBar=new Border{Child=shelfFoot};DockPanel.SetDock(shelfFootBar,Dock.Bottom);shelf.Children.Add(shelfFootBar);
  library.Background=Brushes.Transparent;library.BorderThickness=new Thickness(0);library.ItemTemplate=(DataTemplate)this.FindResource("SongRow");shelf.Children.Add(library);library.Visibility=Visibility.Collapsed;
  library.SelectionChanged+=(_,_)=>{if(!refreshing&&library.Visibility==Visibility.Visible&&Selected!=null)Attempt(BrowseSelected);};library.MouseDoubleClick+=(_,_)=>Attempt(BrowseSelected);
  var libraryMenu=new ContextMenu();FillMenu(libraryMenu,[("Add to service",AddToSet),("Add to a collection…",AddSelectedToCollection),("Duplicate presentation",DuplicateSelectedPresentation),("",null),("Reflow lyrics",Reflow),("Add slide",AddSlide),("Groups and arrangements…",GroupEditor),("Presentation destination…",PresentationDestination),("Song information…",SongMetadataEditor),("Transpose chords…",TransposeSong),("",null),("Open in library manager",()=>OpenLibraryManager())]);library.ContextMenu=libraryMenu;
  return left;
 }
 readonly System.Windows.Threading.DispatcherTimer searchDelay=new(){Interval=TimeSpan.FromMilliseconds(120)};
 FrameworkElement BuildCenter(){
  var center=new DockPanel();title.FontSize=17;title.FontFamily=Ui.Display;title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness(2,0,10,0);title.VerticalAlignment=VerticalAlignment.Center;title.TextTrimming=TextTrimming.CharacterEllipsis;
  var heading=new DockPanel{MinHeight=38};var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)};DockPanel.SetDock(tools,Dock.Right);heading.Children.Add(FullOnly(tools));
  tools.Children.Add(BuildOrderToggle());
  tools.Children.Add(MenuButton("\uE712","Presentation actions",("Edit slide",EditSelectedSlide),("Reflow lyrics",Reflow),("Groups and arrangements",GroupEditor),("Repeat chorus in this service",RepeatGroup),("Timeline transport",TimelineTransport),("Song information",SongMetadataEditor),("Presentation destination",PresentationDestination),("",null),("Find and replace text…",()=>TextCorrectionPanel()),("Copy slide appearance…",()=>{if(engine.Sequence.Count>0)SlideStylePanel(engine.Sequence[Math.Max(0,engine.Cursor)]);}),("Transpose chords…",TransposeSong),("Full playlist rundown",ShowRundownOverview)));
#if !MAC
  title.SetBinding(ToolTipProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){Source=title});
#endif
  heading.SizeChanged+=(_,e)=>title.MaxWidth=Math.Max(72,e.NewSize.Width*.4);
  DockPanel.SetDock(title,Dock.Left);heading.Children.Add(FullOnly(title));serviceLine.Margin=new Thickness(8,0,10,0);serviceLine.Go+=i=>Attempt(()=>ShowSlide(i));heading.Children.Add(serviceLine);var h=new Border{Background=Base,Child=heading};DockPanel.SetDock(h,Dock.Top);center.Children.Add(h);var strip=BuildOrderStrip();DockPanel.SetDock(strip,Dock.Top);center.Children.Add(strip);
  var foot=new DockPanel{Margin=new Thickness(0,6,2,2),MinHeight=28};var footBar=FullOnly(new Border{Background=Base,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0),Child=foot});DockPanel.SetDock(footBar,Dock.Bottom);center.Children.Add(footBar);var views=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(views,Dock.Right);foot.Children.Add(views);
  viewTabs=new ListBox{Style=(Style)this.FindResource("Segments"),ItemContainerStyle=(Style)this.FindResource("GlyphSegment"),VerticalAlignment=VerticalAlignment.Center,SelectedIndex=0};AutomationProperties.SetName(viewTabs,"Slide view");foreach(var (glyph,name) in new[]{("\uE80A","Slide thumbnails"),("\uE8D2","Large text"),("\uE8FD","Outline")}){var item=new ListBoxItem{Content=glyph,ToolTip=name};AutomationProperties.SetName(item,name);viewTabs.Items.Add(item);}viewTabs.SelectedIndex=0;viewTabs.SelectionChanged+=(_,_)=>{int i=viewTabs.SelectedIndex;if(i>=0)Attempt(()=>ChangeCueView(i>0,i==2));};views.Children.Add(viewTabs);
  var zoom=new Slider{Minimum=130,Maximum=330,Width=110,Value=cardWidth,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0),ToolTip="Slide size"};AutomationProperties.SetName(zoom,"Slide size");zoom.ValueChanged+=(_,_)=>{cardWidth=zoom.Value;ResizeCards();};views.Children.Add(zoom);
  var make=new StackPanel{Orientation=Orientation.Horizontal};foot.Children.Add(make);make.Children.Add(IconButton("\uE710","Add slide",AddSlide));make.Children.Add(IconButton("\uE8AB","Transitions and text animation",MotionForSelected));
  cueScroll=new ScrollViewer{Content=CueViewport(),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};cueScroll.ScrollChanged+=(_,_)=>RealizeVisible();cueScroll.SizeChanged+=(_,e)=>{if(e.WidthChanged)ResizeCards();};center.Children.Add(cueScroll);
#if !MAC
  BuildCueLocator(foot,make,views,zoom);
#endif
  return center;
 }
 readonly TextBlock detailTitle=new(){Foreground=TextMuted,FontSize=11};
 void ShowPlaylistDetail(){library.Visibility=Visibility.Collapsed;setList.Visibility=Visibility.Visible;SetlistView();}
 void ShowLibraryDetail(){library.Visibility=Visibility.Visible;setList.Visibility=Visibility.Collapsed;if(Selected!=null)BrowseSelected();}
 void PickView(int index){if(viewTabs!=null)viewTabs.SelectedIndex=index;}
 void ChangeCueView(bool easy,bool outline){easyView=easy;tableView=outline;int index=outline?2:easy?1:0;if(viewTabs!=null&&viewTabs.SelectedIndex!=index)viewTabs.SelectedIndex=index;RefreshCues();}
 void ToggleMedia(){if(mediaRow==null||mediaSplitter==null)return;mediaVisible=!mediaVisible;SyncRail();mediaRow.MinHeight=mediaVisible?120:0;mediaRow.Height=mediaVisible?new GridLength(mediaList.HasItems?compact?150:196:compact?120:138):new GridLength(0);mediaSplitter.Height=new GridLength(mediaVisible?1:0);if(mediaDrawer!=null){mediaDrawer.Visibility=mediaVisible?Visibility.Visible:Visibility.Collapsed;}if(!sundayView&&IsLoaded){sessionPrefs=sessionPrefs with{HideMedia=!mediaVisible};StorePreferences();}}

 // ---- Service rows ----------------------------------------------------------------------
 void EditCurrentPlaylist(Func<Playlist,Playlist> change,Guid? select=null){var p=doc.Playlists.Single(x=>x.Id==playlist);var next=change(p);if(ReferenceEquals(p,next)||p==next)return;Rebase(ServicePlanner.WithPlaylist(doc,next));if(select is Guid id)setList.SelectedItem=setList.Items.OfType<SetRow>().FirstOrDefault(r=>r.Entry.Id==id);}
 void MoveSelectedEntry(int direction){if(setList.SelectedItem is SetRow s)EditCurrentPlaylist(p=>ServicePlanner.Nudge(p,[s.Entry.Id],direction),s.Entry.Id);}
 void DuplicateSelectedEntry(){if(setList.SelectedItem is SetRow s)EditCurrentPlaylist(p=>ServicePlanner.Duplicate(p,[s.Entry.Id]).Playlist,s.Entry.Id);}
 void RemoveSelectedEntry(){if(setList.SelectedItem is SetRow s){EditCurrentPlaylist(p=>ServicePlanner.Remove(p,[s.Entry.Id]));state.Text=$"Removed {s.Label} from this service. The song stays in the library; Ctrl+Z restores it.";}}
 void DeletePlaylist(){
  var p=doc.Playlists.Single(x=>x.Id==playlist);var next=ServicePlanner.RemovePlaylist(doc,p.Id);
  if(MessageBox.Show(this,$"Delete the playlist \"{p.Name}\"? Songs stay in the library, live output does not change, and Undo restores it.","Delete playlist",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  var prior=playlist;playlist=next.Playlists[0].Id;try{Rebase(next);}catch{playlist=prior;throw;}
 }

 // ---- Status ----------------------------------------------------------------------------
 static void MarkLayer(Button b,bool on){
  var fill=on?Tone("#453223"):Brushes.Transparent;
  if(b.Background==fill)return;
  b.Background=fill;b.BorderBrush=Brushes.Transparent;b.Foreground=on?Tone("#FFBF79"):TextMuted;
  AutomationProperties.SetItemStatus(b,on?T("Active"):"");
 }
 void SyncConsole(Snapshot s){
  wall?.Edges();
  SyncCueBorders(s);SyncLight(s);bool black=s.AudienceBlack;
  foreach(var (b,p) in clearLayers){bool on=s.Layers.ContainsKey(p)||p==Plane.Message&&s.Drawing!=null;MarkLayer(b,on);}
  var now=s.Current;bool showing=s.Layers.ContainsKey(Plane.Slide);
  programStatus.Text=black?T("Blackout"):s.Layers.Count>0||s.Drawing!=null?LiveLabel:T("Standby");
  nowText.Text=(black?T("Blackout")+"   ":"")+(now==null?T("Nothing live yet"):!showing?T("Slide cleared")+"   ("+now.Title+")":now.Title+(now.Title==now.Section?"":"    "+now.Section));nowText.Foreground=black?Bad:TextMain;
  int c=engine.NextIndex;var next=engine.LooseLive?s.Next:c>=0?engine.Sequence[c]:null;bibleMode?.Sync();nextText.Text=next==null?T("End of service"):T("Next")+"    "+(now!=null&&next.Entry==now.Entry||next.Title==next.Section?"":next.Title+"    ")+CueName(next);
  nowText.ToolTip=nowText.Text;nextText.ToolTip=nextText.Text;
  CueSwatch(currentColor,!black&&showing?now:null);CueSwatch(upcomingColor,next);
  progressText.Text=browsing?T("Library preview"):engine.Sequence.Count==0?"":$"{Math.Max(0,engine.Cursor+1)} {T("of")} {engine.Sequence.Count}";
#if !MAC
  SyncCueLocator();
#endif
  foreach(var key in new[]{blackButton,monitorBlack})if(key!=null){
   key.Background=black?Tone("#9E3A34"):Brushes.Transparent;
   key.BorderBrush=black?Bad:Tone("#824F4B");key.Foreground=black?Ui.Text:Ui.Bad;
   if(key.Content is TextBlock icon)icon.Foreground=key.Foreground;
   key.ToolTip=T(black?"End audience blackout (F8)":"Black out the audience (F8)");
   AutomationProperties.SetItemStatus(key,T(black?"Blackout active":"Blackout off"));
   AutomationProperties.SetHelpText(key,(string)key.ToolTip);
  }
  foreach(var r in setList.Items.OfType<SetRow>()){r.Live=now?.Entry==r.Entry.Id&&!black&&showing;r.UpNext=next?.Entry==r.Entry.Id&&next.Entry!=now?.Entry&&!r.Live;if(r.Live){int first=-1,all=0;for(int i=0;i<engine.Sequence.Count;i++)if(engine.Sequence[i].Entry==r.Entry.Id){if(first<0)first=i;all++;}r.Share=all==0||first<0?0:Math.Clamp((engine.Cursor-first+1d)/all,0,1);}}ShowNext(next);
  SyncSunday(s,next);SyncLiveControls(s);UpdateStatusLine();
 }
 void UpdateStatusLine(){
  SyncAutomationStatus();
  clockLabel.Text=DateTime.Now.ToString("h:mm tt");UpdateItemClock();SyncSundayScreens();
#if !MAC
  CheckReopenedDisplays();
#endif
  if(state.Text.Length>0&&DateTime.UtcNow-messageAt>TimeSpan.FromSeconds(12)){state.Text="";state.Foreground=TextMuted;}
  SyncToolbar();
  bool transportShown=transportBar?.Visibility==Visibility.Visible;
  bool positionShown=false;
#if !MAC
  positionShown=cueReturn?.Shown()==true&&!sundayView&&activeEditorMode==null&&!browsing;
#endif
  progressText.Visibility=positionShown?Visibility.Collapsed:Visibility.Visible;
  string stage=T("Stage")+"    "+engine.State.StageLayout;
  outputStatus.Text=transportShown?stage:string.Join("       ",new[]{
   itemTime.Text==""?"":(itemTime.Text+"  "+itemPlan.Text).Trim(),positionShown?"":progressText.Text,stage,clockLabel.Text}.Where(x=>x!=""));
 }
 void KeysHelp(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Keys and quick start",panel,560,620);panel.Children.Add(PaxIdentity.Signature(36));
  void keys(string name,params (string,string)[] rows){panel.Children.Add(Heading(name));var g=new Grid();g.ColumnDefinitions.Add(new(){Width=new GridLength(170)});g.ColumnDefinitions.Add(new());foreach(var (k,v) in rows){int r=g.RowDefinitions.Count;g.RowDefinitions.Add(new(){Height=GridLength.Auto});var a=new TextBlock{Text=k,Foreground=Accent,Margin=new Thickness(0,0,0,5)};var b=new TextBlock{Text=v,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,5)};Grid.SetRow(a,r);Grid.SetRow(b,r);Grid.SetColumn(b,1);g.Children.Add(a);g.Children.Add(b);}panel.Children.Add(g);}
  keys("Running the service",("Right, Page Down","Take the next cue"),("Left, Page Up","Take the previous cue"),("Click, Enter or Space","Take the slide you choose"),("Letter or number","Take the slide with that hot key"),("Ctrl+click, Shift+click","Choose several slides without taking them"),("F8","Black out the audience, press again to return"),("F9","Clear the slide layer"),("F10","Stop all automation"));
#if !MAC
  keys("Find a cue",("Ctrl+G",T("Find by number, title or words unless this key has been assigned")),("Enter, Shift+Enter",T("Find next or previous match without taking it")),("Ctrl+Left, Ctrl+Right",T("Browse adjacent cues without taking them")),("Ctrl+Home",T("Return to the current cue")));
#endif
  keys("Preparing",("Ctrl+P","Plan the service"),("Ctrl+L","Manage the library"),("Ctrl+F","Find a presentation"),("Ctrl+E","Correct the words of the live slide"),("Ctrl+Z, Ctrl+Y","Undo and redo draft changes"),("Ctrl+S, Ctrl+O","Save and open a workspace"),("Alt+Up, Alt+Down","Move the chosen service item"));
  panel.Children.Add(Note("F8, F9 and F10 keep working while you plan, edit or reflow. View, Previous and Next bar shows large buttons along the bottom. Nothing you edit reaches an output until you take the slide or choose Update live slide."));panel.Children.Add(Mini("Close",w.Close));w.ShowDialog();
 }
}
