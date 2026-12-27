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
  public Occurrence Cue=null!;public int Index;public bool Realized;public TextBlock? Tag1;public Surface? Face;public Border? Foot;public string? Held;public Brush Edge=Brushes.Gray;
  public int FooterState=-1;
 }
 readonly record struct CueKey(Guid Entry,Guid Presentation,int Group,int Cue,Guid Id);
 readonly List<Border> cueCards=[];
 readonly HashSet<CueCard> activePreviews=[];
 readonly StackPanel groupStack=new(){Margin=new Thickness(0,0,0,12)};readonly List<FrameworkElement> songTools=[];
 (bool Easy,bool Table) builtView;Guid? followedEntry;int followedCursor=-1;
 static CueKey KeyOf(Occurrence o)=>new(o.Entry,o.Presentation,o.GroupIndex,o.CueIndex,o.CueId);
 // The slider asks for a size. Slides then share the row evenly, so nothing is left over at its end.
 const double CardGap=8;double RowWidth=>Math.Max(210,(cueScroll?.ActualWidth is >0 and var w?w:800)-18-CardGap);
 double CardWidth{get{if(tableView)return RowWidth-CardGap;int n=Math.Max(1,(int)(RowWidth/(cardWidth+CardGap)));return Math.Max(120,Math.Floor(RowWidth/n*2)/2-CardGap);}}
 double CardHeight=>tableView?66:easyView?Math.Max(96,CardWidth*9/16+24):Math.Round((CardWidth-4)*9/16)+28;
 // These labels can change without any slide ID changing. Resolve the affected
 // presentation and service section once per group, independent of card reuse.
 sealed record CueHeading(int Index,TextBlock Detail,TextBlock Route,ColumnDefinition DetailColumn);
 readonly List<CueHeading> cueHeadings=[];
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
  var sequence=engine.Sequence;bool same=builtView==(easyView,tableView)&&cueCards.Count==sequence.Count;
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
     var head=new DockPanel{Height=36,Background=Ui.Glass};
     var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,6,0),Visibility=sundayView?Visibility.Collapsed:Visibility.Visible};DockPanel.SetDock(tools,Dock.Right);head.Children.Add(tools);songTools.Add(tools);tools.Children.Add(IconButton("\uE70F","Edit "+o.Title,()=>EditVisualCue(((CueCard)cueCards[at]).Cue)));tools.Children.Add(IconButton("\uE8D2","Reflow "+o.Title,()=>{RequireEditing();OpenReflowMode(doc.Library.FirstOrDefault(p=>p.Id==o.Presentation));}));
     var details=new Grid{Margin=new Thickness(10,0,8,0)};
     details.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
     details.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
     details.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
     var name=new TextBlock{Text=o.Title,ToolTip=o.Title,FontWeight=FontWeights.SemiBold,FontSize=15,FontFamily=Ui.Display,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
     details.Children.Add(name);
     var context=new TextBlock{FontSize=12,Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(10,0,0,0)};
     Grid.SetColumn(context,1);details.Children.Add(context);
     var hint=Small("",12);hint.Margin=new Thickness(14,0,0,0);Grid.SetColumn(hint,2);details.Children.Add(hint);
     cueHeadings.Add(new CueHeading(i,context,hint,details.ColumnDefinitions[1]));
     head.Children.Add(details);groupStack.Children.Add(head);
     row=new WrapPanel{Margin=new Thickness(CardGap,CardGap,0,2)};groupStack.Children.Add(row);
    }
    if(!reuse.Remove(KeyOf(o),out var card)){card=NewCard();Bind(card,o,i);}
    else if(!Same(card.Cue,o)||card.Index!=i)Bind(card,o,i);else card.Cue=o;
    card.Width=width;card.Height=height;row!.Children.Add(card);cueCards.Add(card);
   }
   if(sequence.Count==0)groupStack.Children.Add(new TextBlock{Text=browsing?"This presentation has no slides.":"Nothing in this service yet. Add a song from the library to begin.",Foreground=TextMuted,FontSize=14,Margin=new Thickness(8,24,8,0),TextWrapping=TextWrapping.Wrap});
  }
  RefreshCueHeadings();
  serviceLine.Show(sequence,c=>ToneOr(c,"#5F7185").Color);QueueRealize();Draw();
 }
 static double Luminance(Brush b){if(b is not SolidColorBrush{Color:var c})return 0;static double f(byte v){double x=v/255d;return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);}return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
 static bool Same(Occurrence a,Occurrence b)=>ReferenceEquals(a.Cue,b.Cue)&&a.Title==b.Title&&a.Section==b.Section&&a.Color==b.Color&&a.Key==b.Key&&a.Pace==b.Pace&&a.Capo==b.Capo;
 static bool PublicCueWords(Element part)=>part.Type==ShapeType.Text&&!part.Hidden&&part.Opacity>0&&part.Binding is "None" or null;
 bool realizeQueued;
 void QueueRealize(){if(realizeQueued)return;realizeQueued=true;Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{realizeQueued=false;RealizeVisible();}));}
 CueCard NewCard(){
  var card=new CueCard{FocusVisualStyle=(Style)this.FindResource("OperatorFocus"),Background=Ui.Deep,Margin=new Thickness(0,0,CardGap,CardGap),BorderThickness=new Thickness(2),BorderBrush=Brushes.Transparent,Cursor=Cursors.Hand,CornerRadius=new CornerRadius(4)};
  card.Take=()=>Attempt(()=>ManualTake(card.Index));SetupCueDrag(card);
  card.MouseEnter+=(_,_)=>{if(card.Face!=null)card.Face.Alive=true;if(card.BorderBrush==card.Edge)card.BorderBrush=Tone("#C3CAD6");};card.MouseLeave+=(_,_)=>{if(card.Face!=null)card.Face.Alive=false;if(card.Index<cueCards.Count)StyleCard(card,engine.State);};
  // The menu is built when asked for: 400 slides would otherwise carry 400 hidden menus.
  card.ContextMenu=new ContextMenu();card.ContextMenuOpening+=(_,e)=>{if(sundayView){e.Handled=true;return;}
   Attempt(()=>{if(ChosenSlides() is {Length:>1} many&&Chosen(card))FillManyMenu((ContextMenu)card.ContextMenu,many);else FillCueMenu((ContextMenu)card.ContextMenu,card.Cue,card.Index);});
  };return card;
 }
 /// <summary>Brings a slide into view without taking it.</summary>
 void ShowSlide(int index){if(index<0||index>=cueCards.Count)return;ScrollToBlock(index);var card=(CueCard)cueCards[index];Realize(card);groupStack.UpdateLayout();card.BringIntoView(new Rect(0,-30,Math.Max(1,card.ActualWidth),CardHeight*1.9));}
 void Bind(CueCard card,Occurrence o,int index){
  if(card.Realized)ReleasePreview(card);
  card.Cue=o;card.Index=index;card.Tag=index;card.Edge=Brushes.Transparent;
  AutomationProperties.SetName(card,$"Slide {index+1}: {o.Title}, {o.Section}, {o.Cue.Name}{(o.Cue.Disabled?", turned off":"")}");AutomationProperties.SetHelpText(card,"Press Enter or Space to take this slide to its assigned output.");
 }
 // Cue colors belong to the service. Keep bright custom colors readable behind text.
 static SolidColorBrush CueTone(SolidColorBrush color){
  var tint=Hush(color,.46);
  return Luminance(tint)>.145?Hush(color,.28):tint;
 }
 static string CueName(Occurrence o){
  var title=o.Cue.Name.Trim();var section=o.Section.Trim();
  if(title.Length==0)return section;
  if(section.Length==0||title.StartsWith(section,StringComparison.CurrentCultureIgnoreCase))return title;
  if(section.StartsWith(title,StringComparison.CurrentCultureIgnoreCase))return section;
  return section+"   "+title;
 }
 void Realize(CueCard card){
  if(card.Realized)return;card.Realized=true;var o=card.Cue;var color=ToneOr(o.Cue.Color??o.Color,"#4A4A50");var body=new DockPanel();
  // Scripture search results also use CueCard, but live outside the service scroller.
  if(card.Parent is WrapPanel row&&ReferenceEquals(row.Parent,groupStack))activePreviews.Add(card);
  var foot=new DockPanel{Height=24};card.Foot=new Border{Child=foot,Tag=CueTone(color)};
  var number=Small((card.Index+1).ToString(),12,TextMain);number.FontWeight=FontWeights.SemiBold;number.Margin=new Thickness(8,0,10,0);DockPanel.SetDock(number,Dock.Left);foot.Children.Add(number);
  var label=new TextBlock{Text=CueName(o),FontSize=12,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,8,0)};
  foot.Children.Add(label);foot.ToolTip=label.Text;DockPanel.SetDock(card.Foot,Dock.Bottom);body.Children.Add(card.Foot);
  var corner=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,4,4,0)};
  void badge(string glyph,string tip){var i=Icon(glyph,10,TextMain);i.ToolTip=tip;corner.Children.Add(new Border{Background=Tone("#B0202022"),CornerRadius=new CornerRadius(3),Padding=new Thickness(3),Margin=new Thickness(3,0,0,0),Child=i});}
  if(o.Cue.Follow!=null)badge("\uE916",$"Advances after {o.Cue.Follow.Seconds:0.#} seconds when armed");if(o.Cue.Actions.Length>0)badge("\uE945",$"{o.Cue.Actions.Length} cue action(s)");if(!string.IsNullOrWhiteSpace(o.Cue.Notes))badge("\uE70B","Has notes");
  card.Tag1=new TextBlock{FontSize=11,FontWeight=FontWeights.SemiBold,Padding=new Thickness(6,1,6,2),Margin=new Thickness(3,0,0,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};corner.Children.Add(card.Tag1);
  var face=new Grid();FrameworkElement? key=null;if(o.Cue.Hotkey is string hot)key=new Border{Background=Tone("#E6EDF6"),CornerRadius=new CornerRadius(3),Padding=new Thickness(4,0,4,1),Margin=new Thickness(4,4,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,ToolTip="Hot key "+hot,Child=new TextBlock{Text=hot,FontSize=11,Foreground=Brushes.Black}};
  if(easyView)face.Children.Add(new TextBlock{Text=string.Join("\n",o.Cue.Visual.Elements.Where(PublicCueWords).Select(x=>x.Value)),Foreground=TextMain,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=tableView?13:16,TextAlignment=tableView?TextAlignment.Left:TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,3,8,3)});
  else{var surface=card.Face=new Surface{Checker=true};surface.Preview(o.Cue,o);face.Children.Add(surface);}
  if(key!=null)face.Children.Add(key);face.Children.Add(corner);body.Children.Add(face);
  body.SizeChanged+=(_,e)=>body.Clip=new RectangleGeometry(new Rect(e.NewSize),2,2);card.Child=body;StyleCard(card,engine.State);
 }
 void ReleasePreview(CueCard card){
  activePreviews.Remove(card);card.Face?.StopRenderingTimers();card.Child=null;
  card.Face=null;card.Tag1=null;card.Foot=null;card.Held=null;card.Realized=false;card.FooterState=-1;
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
 void ResizeCards(){double w=CardWidth,h=CardHeight;foreach(var c in cueCards){c.Width=w;c.Height=h;}QueueRealize();}
 void ScrollToBlock(int index){
  if(cueScroll==null||index<0||index>=cueCards.Count||cueCards[index].Parent is not WrapPanel panel)return;groupStack.UpdateLayout();
  double y=VisualTreeHelper.GetOffset(panel).Y;cueScroll.ScrollToVerticalOffset(Math.Max(0,y-36));
 }
 bool IsLive(Occurrence o,int index,int cursor,Occurrence? live)=>Destinations.Same(o,engine.Located(live));
 void StyleCard(CueCard card,Snapshot s){
  var o=card.Cue;int i=card.Index,cursor=engine.Cursor;bool visible=!s.AudienceBlack;
  bool main=visible&&s.Layers.ContainsKey(Plane.Slide)&&IsLive(o,i,cursor,s.Current),announce=visible&&s.Layers.ContainsKey(Plane.Announcement)&&IsLive(o,i,cursor,s.AnnouncementCurrent);
  bool next=(cursor>=0||engine.BetweenGroups)&&i==engine.NextIndex;var border=announce?Good:main?Accent:chosenSlides.Count>0&&Chosen(card)?Brushes.White:i==cursor?FocusBlue:card.IsMouseOver?Tone("#C3CAD6"):card.Edge;
  double opacity=o.Cue.Disabled?.42:1;if(card.Opacity!=opacity)card.Opacity=opacity;if(card.BorderBrush!=border)card.BorderBrush=border;
  // Binding a new footer resets its state. For an ordinary take only old/new
  // LIVE and NEXT labels need any text, color or visibility property changes.
  int footer=announce?4:main?3:o.Cue.Disabled?2:next?1:0;
  if(!card.Realized||card.FooterState==footer)return;card.FooterState=footer;
  if(card.Foot is{Child:DockPanel words} foot){bool on=main||announce;foot.Background=on?border:(Brush)foot.Tag;foreach(var w in words.Children.OfType<TextBlock>())w.Foreground=on?Tone("#1C1206"):Brushes.White;}
  if(card.Tag1 is TextBlock t){t.Text=main||announce?LiveLabel:o.Cue.Disabled?T("Off"):next?T("Next"):"";t.Background=announce?Good:main?Accent:Tone("#EA161B22");t.Foreground=main||announce?Brushes.Black:TextMain;t.Visibility=t.Text==""?Visibility.Collapsed:Visibility.Visible;}
 }
 void SyncCueBorders(Snapshot s){
  if(cueCards.Count!=engine.Sequence.Count)return;foreach(CueCard c in cueCards)StyleCard(c,s);SyncOrderStrip();
  // Keep the live slide in view, but only when it moves, so browsing ahead is never interrupted.
  int cursor=engine.Cursor;var entry=s.Current?.Entry;if(cursor!=followedCursor||entry!=followedEntry){bool moved=followedCursor>=0||cursor>=0;followedCursor=cursor;followedEntry=entry;if(moved&&cursor>=0&&cursor<cueCards.Count){var card=cueCards[cursor];Realize((CueCard)card);card.BringIntoView(new Rect(0,-30,Math.Max(1,card.ActualWidth),CardHeight*1.9));}}
 }
}
