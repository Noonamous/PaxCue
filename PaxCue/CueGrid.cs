using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Slide cards. Every cue has a card for navigation and accessibility from the start, but its
// contents are only built when it nears the visible area, and unchanged cards survive an edit.
public partial class MainWindow{
 sealed class CueCard:AccessibleCueCard{
  public Occurrence Cue=null!;
  public int Index,FooterState=-1;
  public bool Realized;
  public Surface? Face;
  public string? Held;
  public Brush Edge=Brushes.Transparent;
  public TextBlock? Tag1,NameLabel,NumberLabel,SelectedMark;
  public Border? GroupLabel;
  public UIElement? ContentPreview;
  public double CaptionHeight;
  public bool Marked;

  // One frame surrounds the picture and its attached section strip.
  // No controls are drawn over the slide.
  protected override void OnRender(DrawingContext dc){
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
   dc.DrawRoundedRectangle(BorderBrush,null,new Rect(RenderSize),3,3);
  }
 }
 readonly record struct CueKey(Guid Entry,Guid Presentation,int Group,int Cue,Guid Id);
 readonly List<Border> cueCards=[];
 readonly HashSet<CueCard> activePreviews=[];
 readonly StackPanel groupStack=new(){Margin=new Thickness(0,0,0,12)};readonly List<FrameworkElement> songTools=[];
 (bool Easy,bool Table) builtView;Guid? followedEntry;int followedCursor=-1;
 static CueKey KeyOf(Occurrence o)=>new(o.Entry,o.Presentation,o.GroupIndex,o.CueIndex,o.CueId);
 // Leave room for the scrollbar even while hidden. A deck must not switch column
 // counts back and forth as a splitter passes a scrollbar threshold.
 const double CardGap=10,CaptionSpace=24,HeaderSpace=42;
 double RowWidth=>Math.Max(148,Math.Floor((cueScroll?.ActualWidth is >0 and var w?w:800)-18-CardGap));
 double CardWidth{
  get{
   if(tableView)return RowWidth-CardGap;
   int maximum=Math.Max(1,(int)(RowWidth/(132+CardGap)));
   int columns=Math.Clamp((int)Math.Round(RowWidth/(cardWidth+CardGap),MidpointRounding.AwayFromZero),1,maximum);
   // On very short desks let a whole cue, including the status, fit above the
   // drawer. A warning or a live revision can consume another row of controls.
   if(cueScroll?.ViewportHeight is >80 and var height){
    double maxWidth=Math.Max(132,(height-CaptionSpace-14)*16/9+4);
    columns=Math.Max(columns,Math.Min(maximum,(int)Math.Ceiling(RowWidth/(maxWidth+CardGap))));
   }
   return Math.Floor(RowWidth/columns)-CardGap;
  }
 }
 double CardHeight=>tableView?62:Math.Round((CardWidth-4)*9/16)+CaptionSpace+4;
 // These labels can change without any slide ID changing. Resolve the affected
 // presentation and service section once per group, independent of card reuse.
 sealed record CueHeading(int Index,TextBlock Detail,TextBlock Route,ColumnDefinition DetailColumn,DockPanel Header);
 readonly List<CueHeading> cueHeadings=[];
 DockPanel? chosenOrderHeading;
 bool followedCut;
 void RefreshCueHeadings(){
  if(cueHeadings.Count==0)return;
  var plan=browsing?null:doc.Playlists.FirstOrDefault(p=>p.Id==playlist);
  var sections=plan?.Sections?.ToDictionary(s=>s.Id)??[];
  var entries=plan?.Entries.ToDictionary(e=>e.Id)??[];
  var songs=doc.Library.ToDictionary(p=>p.Id);
  Guid? previous=null;
  foreach(var h in cueHeadings){
   var occurrence=engine.Sequence[h.Index];var identity=songs.GetValueOrDefault(occurrence.Presentation);
   var sid=entries.GetValueOrDefault(occurrence.Entry)?.Section;
   var section=sid!=previous&&sid.HasValue?sections.GetValueOrDefault(sid.Value)?.Name:null;
   previous=sid;
   string context=section!=null&&section!=occurrence.Title?section:identity?.Metadata?.Author??"";
   if(context==occurrence.Title)context="";
   var detail=h.Detail;
   detail.Text=context;detail.ToolTip=context;detail.Visibility=context.Length==0?Visibility.Collapsed:Visibility.Visible;
   h.DetailColumn.Width=context.Length==0?GridLength.Auto:new GridLength(2,GridUnitType.Star);
   var key=identity?.Metadata?.Key;
   string route=identity?.Destination==Plane.Announcement?T("Announcement layer"):string.IsNullOrWhiteSpace(key)?"":T("Key")+" "+key;
   h.Route.Text=route;h.Route.Visibility=route.Length==0?Visibility.Collapsed:Visibility.Visible;
   h.Route.Foreground=identity?.Destination==Plane.Announcement?Warn:TextMuted;
  }
 }
 void RefreshCues(){
  var sequence=engine.Sequence;bool same=sequence.Count>0&&builtView==(easyView,tableView)&&cueCards.Count==sequence.Count;
  if(same)for(int i=0;i<sequence.Count&&same;i++){var c=(CueCard)cueCards[i];same=KeyOf(c.Cue)==KeyOf(sequence[i])&&c.Cue.Title==sequence[i].Title;}
  if(same)for(int i=0;i<sequence.Count;i++){var c=(CueCard)cueCards[i];var o=sequence[i];if(!Same(c.Cue,o)){Bind(c,o,i);}else c.Cue=o;}
  else{
   var reuse=new Dictionary<CueKey,CueCard>();if(builtView==(easyView,tableView))foreach(CueCard c in cueCards)reuse.TryAdd(KeyOf(c.Cue),c);
   foreach(var panel in groupStack.Children.OfType<WrapPanel>())panel.Children.Clear();groupStack.Children.Clear();cueCards.Clear();songTools.Clear();cueHeadings.Clear();builtView=(easyView,tableView);
   WrapPanel? row=null;Guid lastEntry=Guid.Empty;bool first=true;double width=CardWidth,height=CardHeight;
   for(int i=0;i<sequence.Count;i++){
    var o=sequence[i];
    if(first||o.Entry!=lastEntry){
     first=false;lastEntry=o.Entry;int at=i;
     var head=new DockPanel{Height=HeaderSpace,Margin=new Thickness(CardGap,2,CardGap,0)};
     var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,
       Margin=new Thickness(8,0,0,0),Visibility=sundayView?Visibility.Collapsed:Visibility.Visible};
     DockPanel.SetDock(tools,Dock.Right);head.Children.Add(tools);songTools.Add(tools);
     tools.Children.Add(IconButton("\uE70F",T("Edit")+" "+o.Title,()=>EditVisualCue(((CueCard)cueCards[at]).Cue),14));
     tools.Children.Add(IconButton("\uE8D2",T("Reflow")+" "+o.Title,()=>{RequireEditing();OpenReflowMode(doc.Library.FirstOrDefault(p=>p.Id==o.Presentation));},14));
     var details=new Grid{Margin=new Thickness(2,0,0,0)};
     details.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
     details.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
     details.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
     var name=new TextBlock{Text=o.Title,ToolTip=o.Title,FontWeight=FontWeights.SemiBold,FontSize=18,FontFamily=Ui.Display,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
     details.Children.Add(name);
     var context=new TextBlock{FontSize=13,Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(10,0,0,0)};
     Grid.SetColumn(context,1);details.Children.Add(context);
     var hint=Small("",13);hint.Margin=new Thickness(14,0,0,0);Grid.SetColumn(hint,2);details.Children.Add(hint);
     cueHeadings.Add(new CueHeading(i,context,hint,details.ColumnDefinitions[1],head));
     head.Children.Add(details);groupStack.Children.Add(head);
     row=new WrapPanel{Margin=new Thickness(CardGap,2,0,0)};groupStack.Children.Add(row);
    }
    if(!reuse.Remove(KeyOf(o),out var card)){card=NewCard();Bind(card,o,i);}
    else if(!Same(card.Cue,o)||card.Index!=i)Bind(card,o,i);else card.Cue=o;
    card.Width=width;card.Height=height;row!.Children.Add(card);cueCards.Add(card);
   }
   if(sequence.Count==0)ShowEmptyCues();
  }
  RefreshCueHeadings();FindOrderHeading();
  serviceLine.Show(sequence,c=>ToneOr(c,"#5F7185").Color);QueueRealize();Draw();
 }

 void ShowEmptyCues(){
  var box=new StackPanel{Margin=new Thickness(12,20,12,8),HorizontalAlignment=HorizontalAlignment.Center};
  var entry=OrderEntry();var song=doc.Library.FirstOrDefault(p=>p.Id==entry?.PresentationId);
  bool emptyOrder=!browsing&&song is {Groups.Length:>0};
  string title=emptyOrder?"Empty arrangement":browsing?"No slides in this presentation":"No slides in this service";
  var label=Ui.Words(title,17,Ui.Text,true);
  label.HorizontalAlignment=HorizontalAlignment.Center;box.Children.Add(label);
  var action=emptyOrder?Mini("Groups and arrangements…",()=>GroupEditor(song!,entry)):
    browsing?Mini("Add slide",AddSlide):
    doc.Library.Length==0?Mini("New presentation…",NewPresentation):Mini("Find a presentation",()=>{ShowLibraryDetail();searchBox.Focus();});
  action.Margin=new Thickness(0,10,0,0);action.MinHeight=32;
  action.Visibility=sundayView?Visibility.Collapsed:Visibility.Visible;songTools.Add(action);
  box.Children.Add(action);groupStack.Children.Add(box);
 }
 static double Luminance(Brush b){if(b is not SolidColorBrush{Color:var c})return 0;static double f(byte v){double x=v/255d;return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);}return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
 static bool Same(Occurrence a,Occurrence b)=>ReferenceEquals(a.Cue,b.Cue)&&a.Title==b.Title&&a.Section==b.Section&&a.Color==b.Color&&a.Key==b.Key&&a.Pace==b.Pace&&a.Capo==b.Capo;
 static bool PublicCueWords(Element part)=>part.Type==ShapeType.Text&&!part.Hidden&&part.Opacity>0&&part.Binding is "None" or null;
 bool realizeQueued;
 void QueueRealize(){if(realizeQueued)return;realizeQueued=true;Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{realizeQueued=false;RealizeVisible();}));}
 CueCard NewCard(){
  var card=new CueCard{FocusVisualStyle=(Style)this.FindResource("OperatorFocus"),Background=Brushes.Transparent,Margin=new Thickness(0,0,CardGap,CardGap),BorderThickness=new Thickness(2),BorderBrush=Brushes.Transparent,Cursor=Cursors.Hand,CornerRadius=new CornerRadius(3),SnapsToDevicePixels=true};
  card.Take=()=>Attempt(()=>ManualTake(card.Index));SetupCueDrag(card);
  card.MouseEnter+=(_,_)=>{if(card.Face!=null)card.Face.Alive=true;if(card.BorderBrush==card.Edge)card.BorderBrush=Ui.Soft;};card.MouseLeave+=(_,_)=>{if(card.Face!=null)card.Face.Alive=false;if(card.Index<cueCards.Count)StyleCard(card,engine.State);};
  // The menu is built when asked for: 400 slides would otherwise carry 400 hidden menus.
  card.ContextMenu=new ContextMenu();card.ContextMenuOpening+=(_,e)=>{if(sundayView){e.Handled=true;return;}
   Attempt(()=>FillCardMenu(card,card.ContextMenu));
  };return card;
 }
 /// <summary>Brings a slide into view without taking it.</summary>
 void ShowSlide(int index){
  if(index<0||index>=cueCards.Count)return;
  ScrollToBlock(index);
  SeeCue((CueCard)cueCards[index]);
 }
 void SeeCue(CueCard card){
  Realize(card);
  double height=card.Height;
  double room=Math.Max(0,(cueScroll?.ViewportHeight??0)-height);
  double above=Math.Min(HeaderSpace+2,room/2);
  double below=Math.Min(height+CardGap,room-above);
  card.BringIntoView(new Rect(0,-above,Math.Max(1,card.Width),height+above+below));
 }
 void Bind(CueCard card,Occurrence o,int index){
  if(card.Realized)ReleasePreview(card);
  card.Cue=o;card.Index=index;card.Tag=index;card.Edge=tableView?Brushes.Transparent:Ui.House;
  card.CaptionHeight=tableView?0:CaptionSpace;
  var help=new List<string>{T(o.Cue.Disabled?"Slide turned off":"Press Enter or Space to take this slide to its assigned output.")};
  if(o.Cue.Follow is {} follow)help.Add($"Advances after {follow.Seconds:0.#} seconds when armed.");
  if(o.Cue.Actions.Length>0)help.Add($"{o.Cue.Actions.Length} cue action(s).");
  if(!string.IsNullOrWhiteSpace(o.Cue.Notes))help.Add(T("Has notes"));
  if(o.Cue.Hotkey is string hot)help.Add(T("Hot key")+" "+hot);
  AutomationProperties.SetName(card,$"{T("Slide")} {index+1}: {o.Title}, {CueName(o)}{(o.Cue.Disabled?", "+T("Slide turned off"):"")}");
  AutomationProperties.SetHelpText(card,string.Join(" ",help));
  AutomationProperties.SetAcceleratorKey(card,o.Cue.Hotkey??"");
 }

 // Group colors carry the arrangement through every view. Keep authored RGB
 // values intact and choose the higher-contrast foreground for each fill.
 internal static SolidColorBrush CueInk(SolidColorBrush color){
  // White wins below the crossover (1.05 / (L + .05) > (L + .05) / .05).
  return Luminance(color)<.17913?Brushes.White:Brushes.Black;
 }

 static string CueName(Occurrence o){
  var title=o.Cue.Name.Trim();var section=o.Section.Trim();
  if(title.Length==0)return section;
  if(section.Length==0||title.StartsWith(section,StringComparison.CurrentCultureIgnoreCase))return title;
  if(section.StartsWith(title,StringComparison.CurrentCultureIgnoreCase))return section;
  return section+" "+title;
 }
 // A single caption layout for slides, large type and the outline. On a small
 // tile, keep the state and key visible and fold extra cues into a details icon.
 FrameworkElement CueCaption(CueCard card,Occurrence o){
  var row=new DockPanel{Height=card.CaptionHeight>0?card.CaptionHeight:26,SnapsToDevicePixels=true};
  var group=ToneOr(o.Color,"#4A4A50");
  var slide=o.Cue.Color==null?group:ToneOr(o.Cue.Color,"#4A4A50");
  var ink=CueInk(group);
  var status=card.Tag1=Small("",12,Ui.Sky);status.FontWeight=FontWeights.SemiBold;
  // Give operational colors a constant background even with bright custom sections.
  // A collapsed status contributes no width, including its text margins.
  status.Visibility=Visibility.Collapsed;status.Margin=new Thickness(5,0,5,0);
  var state=new Border{Background=Ui.House,Child=status};
  DockPanel.SetDock(state,Dock.Right);row.Children.Add(state);
  var chosen=card.SelectedMark=Icon("\uE73E",13,ink);
  chosen.Margin=new Thickness(0,0,5,0);chosen.Visibility=Visibility.Collapsed;
  chosen.ToolTip=T("Selected");DockPanel.SetDock(chosen,Dock.Right);row.Children.Add(chosen);
  if(!string.IsNullOrWhiteSpace(o.Cue.Hotkey)){
   var key=Small("",12,ink);key.Text=o.Cue.Hotkey;key.MaxWidth=32;
   var cap=new Border{BorderBrush=ink,BorderThickness=new Thickness(1),
     Padding=new Thickness(3,0,3,0),Margin=new Thickness(0,0,5,0),Child=key,VerticalAlignment=VerticalAlignment.Center,
     ToolTip=T("Hot key")+" "+o.Cue.Hotkey};
   DockPanel.SetDock(cap,Dock.Right);row.Children.Add(cap);
  }
  var cue=o.Cue;
  if(cue.Follow!=null||cue.Actions.Length>0||!string.IsNullOrWhiteSpace(cue.Notes)){
   var flags=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   void flag(string icon,string tip){
    var mark=Icon(icon,12,ink);mark.ToolTip=tip;mark.Margin=new Thickness(0,0,6,0);flags.Children.Add(mark);
   }
   if(cue.Follow is {} follow)flag("\uE916",$"Advances after {follow.Seconds:0.#} seconds when armed.");
   if(cue.Actions.Length>0)flag("\uE945",$"{cue.Actions.Length} cue action(s).");
   if(!string.IsNullOrWhiteSpace(cue.Notes))flag("\uE70B",T("Has notes"));
   DockPanel.SetDock(flags,Dock.Right);row.Children.Add(flags);
   if(flags.Children.Count==1&&cue.Hotkey!=null){
    void fitSingle(double w)=>flags.Visibility=w>=163?Visibility.Visible:Visibility.Collapsed;
    fitSingle(card.Width);row.SizeChanged+=(_,e)=>fitSingle(e.NewSize.Width);
   }else if(flags.Children.Count>1){
    var summary=Icon("\uE946",13,ink);summary.Margin=new Thickness(0,0,5,0);
    summary.ToolTip=string.Join("\n",flags.Children.OfType<TextBlock>().Select(x=>x.ToolTip));
    DockPanel.SetDock(summary,Dock.Right);row.Children.Add(summary);
    void fit(double w){
     bool tight=w<(cue.Hotkey!=null?164:140)+18*flags.Children.Count;
     flags.Visibility=tight?Visibility.Collapsed:Visibility.Visible;
     summary.Visibility=tight&&w>=(cue.Hotkey==null?135:165)?Visibility.Visible:Visibility.Collapsed;
    }
    fit(card.Width);row.SizeChanged+=(_,e)=>fit(e.NewSize.Width);
   }
  }
  // A per-slide color belongs to its number. Keep the section color behind
  // the name so a custom cue still has an unambiguous home in the arrangement.
  var number=card.NumberLabel=Small((card.Index+1).ToString(),12,CueInk(slide));
  number.FontWeight=FontWeights.SemiBold;number.TextTrimming=TextTrimming.None;
  number.TextAlignment=TextAlignment.Center;number.VerticalAlignment=VerticalAlignment.Center;
  var cell=new Border{Background=slide,Padding=new Thickness(6,0,5,0),Child=number};
  DockPanel.SetDock(cell,Dock.Left);row.Children.Add(cell);
  var label=card.NameLabel=Small("",13,ink);label.Text=CueName(o);
  label.FontWeight=FontWeights.SemiBold;label.Margin=new Thickness(slide.Color==group.Color?2:6,0,5,0);
  row.Children.Add(label);
  row.ToolTip=label.Text+"\n"+AutomationProperties.GetHelpText(card);
  // Full-width, square join with the preview. Only a custom number overrides the section fill.
  return card.GroupLabel=new Border{Background=group,Child=row,SnapsToDevicePixels=true};
 }
 void Realize(CueCard card){
  if(card.Realized)return;
  card.Realized=true;var o=card.Cue;
  // Scripture search results also use CueCard, outside the service scroller.
  bool serviceCard=card.Parent is WrapPanel row&&ReferenceEquals(row.Parent,groupStack);
  if(serviceCard)activePreviews.Add(card);
  bool outline=tableView&&serviceCard;
  card.CaptionHeight=outline?0:serviceCard?CaptionSpace:20;
  var body=new DockPanel();
  var caption=CueCaption(card,o);DockPanel.SetDock(caption,outline?Dock.Top:Dock.Bottom);
  body.Children.Add(caption);
  if(easyView&&serviceCard){
   string words=string.Join("\n",o.Cue.Visual.Elements.Where(PublicCueWords).Select(x=>x.Value));
   var text=new TextBlock{
    Text=outline?words.Replace("\r","").Replace('\n',' '):words,
    Foreground=outline?Ui.Soft:Ui.Text,FontSize=outline?14:18,
    TextWrapping=outline?TextWrapping.NoWrap:TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,
    TextAlignment=outline?TextAlignment.Left:TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
    Margin=outline?new Thickness(8,0,8,3):new Thickness(10,4,10,4)
   };
   card.ContentPreview=text;
   if(outline){
    body.Children.Add(text);
    card.Child=new Rounded(body,Ui.House,2){BorderThickness=new Thickness(0)};
   }else{
    body.Children.Add(new Border{Child=text,Background=Ui.Panel});
    card.Child=new Rounded(body,Ui.Panel,2){BorderThickness=new Thickness(0)};
   }
  }else{
   // Keep the actual vector surface all the way to the monitor's pixel grid.
   var surface=card.Face=new Surface{Checker=true,SnapsToDevicePixels=true};
   DesignPreview.Quality(surface);
   card.ContentPreview=surface;surface.Preview(o.Cue,o);
   body.Children.Add(surface);
   card.Child=new Rounded(body,Brushes.Black,2){BorderThickness=new Thickness(0)};
  }
  if(serviceCard)StyleCard(card,engine.State);
 }
 void ReleasePreview(CueCard card){
  activePreviews.Remove(card);card.Face?.StopRenderingTimers();card.Child=null;
  card.Face=null;card.ContentPreview=null;card.GroupLabel=null;card.Tag1=card.NameLabel=card.NumberLabel=card.SelectedMark=null;
  card.Held=null;card.Realized=false;card.Marked=false;card.FooterState=-1;
 }
 // Keep one viewport of thumbnails ahead. Keep the lightweight focus and automation
 // targets for every slide, but retire old surfaces two viewports away to avoid churn.
 void RealizeVisible(){
  if(cueScroll==null)return;double margin=Math.Max(400,cueScroll.ViewportHeight);double top=cueScroll.VerticalOffset-margin,bottom=cueScroll.VerticalOffset+cueScroll.ViewportHeight+margin;
  foreach(var panel in groupStack.Children.OfType<WrapPanel>()){
   if(!panel.IsMeasureValid||panel.ActualHeight<=0)continue;double y=VisualTreeHelper.GetOffset(panel).Y;if(y+panel.ActualHeight<top)continue;if(y>bottom)break;
   // A single long imported deck can fill hundreds of rows. Its uniformly sized
   // cards are arranged top to bottom, so locate the first candidate by row.
   int lo=0,hi=panel.Children.Count;
   while(lo<hi){
    int mid=(lo+hi)/2;var c=(CueCard)panel.Children[mid];
    if(y+VisualTreeHelper.GetOffset(c).Y+c.ActualHeight<top)lo=mid+1;else hi=mid;
   }
   for(int i=lo;i<panel.Children.Count;i++){
    var c=(CueCard)panel.Children[i];if(y+VisualTreeHelper.GetOffset(c).Y>bottom)break;Realize(c);
   }
  }
  foreach(var c in activePreviews.ToArray()){
   if(c.Parent is not WrapPanel row||!ReferenceEquals(row.Parent,groupStack)){ReleasePreview(c);continue;}
   if(c.Held!=null||c.IsMouseOver||c.IsKeyboardFocused||c.ContextMenu?.IsOpen==true)continue;
   double y=VisualTreeHelper.GetOffset(row).Y+VisualTreeHelper.GetOffset(c).Y;
   if(y+c.ActualHeight<top-margin||y>bottom+margin)ReleasePreview(c);
  }
 }
 void ResizeCards(){
  double w=CardWidth,h=CardHeight;
  foreach(var c in cueCards){if(c.Width!=w)c.Width=w;if(c.Height!=h)c.Height=h;}
  QueueRealize();
 }
 void ScrollToBlock(int index){
  if(cueScroll==null||index<0||index>=cueCards.Count||cueCards[index].Parent is not WrapPanel panel)return;groupStack.UpdateLayout();
  double y=VisualTreeHelper.GetOffset(panel).Y;cueScroll.ScrollToVerticalOffset(Math.Max(0,y-HeaderSpace-2));
 }
 bool IsLive(Occurrence o,int index,int cursor,Occurrence? live)=>Destinations.Same(o,engine.Located(live));
 void StyleCard(CueCard card,Snapshot s){
  var o=card.Cue;int i=card.Index,cursor=engine.Cursor;bool visible=!s.AudienceBlack;
  bool main=visible&&s.Layers.ContainsKey(Plane.Slide)&&IsLive(o,i,cursor,s.Current),announce=visible&&s.Layers.ContainsKey(Plane.Announcement)&&IsLive(o,i,cursor,s.AnnouncementCurrent);
  bool next=(cursor>=0||engine.BetweenGroups||s.Current==null)&&
    (engine.LooseLive?ReferenceEquals(o,s.Next):i==engine.NextIndex);
  bool chosen=chosenSlides.Count>0&&Chosen(card);
  var border=announce?Good:main?Accent:chosen?Brushes.White:i==cursor?FocusBlue:card.IsMouseOver?Ui.Soft:card.Edge;
  double opacity=o.Cue.Disabled&&!main&&!announce ? .58:1;
  // An off cue dims the picture only. Its section code and Off label retain
  // their original color and contrast on the operator desk.
  if(card.ContentPreview is {} preview&&preview.Opacity!=opacity)preview.Opacity=opacity;
  if(card.BorderBrush!=border)card.BorderBrush=border;
  // A draft rebind clears the state. Ordinary takes touch only changed labels.
  int footer=announce?4:main?3:o.Cue.Disabled?2:next?1:0;
  if(!card.Realized||card.FooterState==footer&&card.Marked==chosen)return;
  card.FooterState=footer;card.Marked=chosen;
  Brush ink=announce?Good:main?Accent:next?Ui.Sky:Ui.Soft;
  if(card.SelectedMark!=null)card.SelectedMark.Visibility=chosen?Visibility.Visible:Visibility.Collapsed;
  if(card.Tag1 is TextBlock t){
   t.Text=main||announce?LiveLabel:o.Cue.Disabled?T("Off"):next?T("Next"):"";
   t.Foreground=ink;t.Visibility=t.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
  }
 }
 void SyncCueBorders(Snapshot s){
  if(cueCards.Count!=engine.Sequence.Count)return;foreach(CueCard c in cueCards)StyleCard(c,s);SyncOrderStrip();
  // Follow a take or a cut once. Repainting the output or a timer cannot pull
  // the operator away from a group they deliberately browsed ahead to inspect.
  int cursor=engine.BetweenGroups?engine.NextIndex:engine.Cursor;
  var entry=s.Current?.Entry;
  if(cursor==followedCursor&&entry==followedEntry&&followedCut==engine.BetweenGroups)return;
  followedCursor=cursor;followedEntry=entry;followedCut=engine.BetweenGroups;
  ClearOrderLocation();
  if(cursor>=0&&cursor<cueCards.Count)SeeCue((CueCard)cueCards[cursor]);
 }
}
