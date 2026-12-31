using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// The Wall: every slide of a song on one surface. Fly into a slide to work on it, step back to rearrange the song.
// All edits are on a copy. Saving puts them into the song as one step that can be undone. Nothing here takes or changes a live slide.
public partial class MainWindow{
 WallEditor? wall;bool testWall;
 void OpenWall(Occurrence o){
  if(activeEditorMode!=null)return;var song=doc.Library.Single(p=>p.Id==o.Presentation);var (_,body,tools,where)=OpenMode(song.Title,true);MarkTool("Edit");modeSong=song.Id;wall=new WallEditor(this,song,o.CueId,tools,where);modeSave=wall.Save;body.Children.Add(wall);
 }
 /// <summary>Which slide editor opens. Both edit the same slides.</summary>
 void ChooseEditor(bool classic,Guid song,Guid cue){
  if(!verify){sessionPrefs=sessionPrefs with{ClassicEditor=classic};StorePreferences();}else testWall=!classic;
  var at=engine.Sequence.FirstOrDefault(x=>x.Presentation==song&&x.CueId==cue)??engine.Sequence.FirstOrDefault(x=>x.Presentation==song);if(at!=null)EditVisualCue(at);
 }
 internal sealed partial class WallEditor:Grid{
  const double SW=1920,SH=1080,Gap=130,Under=180,Head=260;
  sealed class Card{public Guid Id;public readonly Canvas Root=new();public readonly Surface Face=new(){Width=SW,Height=SH,Checker=true};public readonly Border Edge=new(){Width=SW+24,Height=SH+24,BorderThickness=new Thickness(12)};public readonly WallCaption Label=new();public Scene? Shown,Back,Thumbnail;public Point At;}
  // A normal text control rounds glyphs to world pixels before the zoom transform.
  // Draw once at the effective label size, as for the section headings.
  sealed class WallCaption:DrawnElement{
   static readonly Typeface captionFace=new(Ui.Face,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
   string text="";double size=78;Brush foreground=TextMuted;
   public WallCaption(){Width=SW;Height=Under+64;}
   public string Text{get=>text;set{if(text!=value){text=value;InvalidateVisual();}}}
   public double CaptionSize{set{if(size!=value){size=value;InvalidateVisual();}}}
   public Brush Ink{set{if(foreground!=value){foreground=value;InvalidateVisual();}}}
   protected override void OnRender(DrawingContext context){
    var label=new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,captionFace,size,foreground,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis,MaxTextWidth=SW};
    context.DrawText(label,new Point(0,size*.08));
   }
  }
  enum Hold{None,Pan,Slide,Move,Pull,Turn,Line,Draw}
  readonly MainWindow m;readonly Presentation opened;readonly TextBlock where;readonly Dictionary<Guid,Card> cards=[];readonly List<(string Name,Brush Tone,Rect Place,Guid First)> parts=[];
  readonly Grid view=new(){ClipToBounds=true,Background=Ui.Ground};readonly Canvas world=new(),afloat=new();readonly ScaleTransform zoom=new(.1,.1);readonly TranslateTransform slide=new();readonly Marks marks;
  double scale=.1;Vector off;Rect aim;bool wholeWall=true;Rect all;
  // Every state the song has been in since the editor opened, and where we are in it.
  readonly List<(Presentation Song,Guid Cue,string Say)> past=[];int step;Presentation? pending;string pendingSay="";Presentation Song=>past[step].Song;Presentation Now=>pending??Song;
  Guid cue;Guid? pick;WallReach reach;Element? copied;
  Hold hold;Point press,last;bool moved;Card? held;Element grip=null!;Scene before=null!;int gx,gy,line;readonly List<(double X,double Y)> stroke=[];List<(bool Upright,double At)> guides=[];(Point From,Point To)? bar;Func<Presentation,(Presentation Song,Guid Go)>? landing;bool drawing;string drawColor="#FFD84A";double drawWidth=12;
  internal bool Near=>!wholeWall&&(fitted||scale*SW>view.ActualWidth*.4);Card Current=>cards[cue];Cue CueNow=>Now.Cues.Single(c=>c.Id==cue);Scene SceneNow=>CueNow.Visual;Element? Picked=>pick is Guid id?SceneNow.Elements.FirstOrDefault(e=>e.Id==id):null;
  internal WallEditor(MainWindow m,Presentation song,Guid start,StackPanel tools,TextBlock where){
   this.m=m;opened=song;this.where=where;past.Add((song,start,"Opened"));cue=song.Cues.Any(c=>c.Id==start)?start:WallEdits.Order(song).First().Cue.Id;marks=new(this);Focusable=true;this.FocusVisualStyle=null;AutomationProperties.SetName(this,"Slide wall");this.PreviewKeyDown+=(_,e)=>PressKey(e);
   var move=new TransformGroup();move.Children.Add(zoom);move.Children.Add(slide);world.RenderTransform=move;world.Children.Add(marks);PanelBase.SetZIndex(marks,50);view.Children.Add(world);view.Children.Add(afloat);
   ColumnDefinitions.Add(new(){Width=GridLength.Auto});ColumnDefinitions.Add(new());RowDefinitions.Add(new());RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new(){Height=GridLength.Auto});MakeDesk();BuildTools(tools);
   view.MouseLeftButtonDown+=(_,e)=>{Focus();view.CaptureMouse();Do(()=>Down(e.GetPosition(view)));e.Handled=true;};view.MouseMove+=(_,e)=>{var p=e.GetPosition(view);if(e.LeftButton==MouseButtonState.Pressed&&view.IsMouseCaptured||e.MiddleButton==MouseButtonState.Pressed&&hold==Hold.Pan)Do(()=>Drag(p,Keyboard.Modifiers));else Over(p);};view.MouseLeftButtonUp+=(_,e)=>{if(!view.IsMouseCaptured)return;var p=e.GetPosition(view);var was=hold;view.ReleaseMouseCapture();hold=was;Do(()=>Up(p));};
   view.LostMouseCapture+=(_,_)=>{if(hold!=Hold.None&&Mouse.LeftButton!=MouseButtonState.Pressed)return;if(hold!=Hold.None)LetGo();};
   view.MouseDown+=(_,e)=>{if(e.ChangedButton!=MouseButton.Middle)return;CloseFloat();hold=Hold.Pan;held=null;moved=true;last=press=e.GetPosition(view);};view.MouseUp+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle)LetGo();};view.MouseRightButtonUp+=(_,e)=>{Focus();Do(()=>RingAt(e.GetPosition(view)));e.Handled=true;};
   view.MouseWheel+=(_,e)=>{Zoom(e.GetPosition(view),Math.Pow(1.0016,e.Delta));e.Handled=true;};view.SizeChanged+=(_,_)=>FitWorkspace();
   view.AllowDrop=true;view.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};view.Drop+=(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files)Do(()=>{var w=World(e.GetPosition(view));if(CardAt(w) is Card c&&c.Id!=cue)Choose(c.Id);AddFiles(files,CardAt(w) is Card at?w-(Vector)at.At:null);});e.Handled=true;};
   Loaded+=(_,_)=>{Focus();if(!m.verify)Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>Open(cue));};Place(false);Refresh();WallHelp("Click words to change them. Right-click anywhere for tools.");
  }
  internal void Do(Action a){try{a();}catch(Exception e) when(e is InvalidOperationException or InvalidDataException or IOException or ArgumentException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException){hold=Hold.None;Tell_(e.Message);}}
  void WallHelp(string text){AutomationProperties.SetHelpText(view,T(text));Tell_("");}
  void Tell_(string text){
   if(said==null)return;
   said.Text=T(text);said.ToolTip=said.Text;
   said.Visibility=text.Length==0?Visibility.Collapsed:Visibility.Visible;
   tellSays.Visibility=text.Length==0?Visibility.Visible:Visibility.Collapsed;
  }
  // ---- The wall ------------------------------------------------------------------------------
  /// <summary>Lays the sections out like shelves, as wide as the window is, so the whole song can be seen at once.</summary>
  void Place(bool travel){
   var order=WallEdits.Order(Now).ToArray();var blocks=new List<(Group? Group,Cue[] Cues)>();foreach(var g in order.GroupBy(x=>x.Group?.Id??Guid.Empty))blocks.Add((g.First().Group,g.Select(x=>x.Cue).ToArray()));
   double vw=Math.Max(300,view.ActualWidth),vh=Math.Max(200,view.ActualHeight);(double Score,int Cols) best=(-1,1);for(int c=1;c<=14;c++){var r=lay(c,null);double s=Math.Min(vw/r.Width,vh/r.Height);if(s>best.Score*1.0001)best=(s,c);}
   Rect lay(int cols,Action<int,Point,int>? put){double x=0,y=0,shelf=0,wide=1;int used=0;for(int i=0;i<blocks.Count;i++){int n=blocks[i].Cues.Length,w=Math.Min(n,cols),h=(n+w-1)/w;if(used>0&&used+w>cols){x=0;used=0;y+=shelf;shelf=0;}put?.Invoke(i,new(x,y),w);x+=w*(SW+Gap)+Gap;used+=w;wide=Math.Max(wide,x-Gap*2);shelf=Math.Max(shelf,Head+h*(SH+Under+Gap)+60);}return new(0,0,wide,y+shelf);}
   var gone=cards.Keys.Except(order.Select(x=>x.Cue.Id)).ToArray();foreach(var id in gone){world.Children.Remove(cards[id].Root);cards.Remove(id);}parts.Clear();int number=0;
   all=lay(best.Cols,(i,at,w)=>{
    var (g,cues)=blocks[i];parts.Add((g?.Name??T("Slides"),ToneOr(g?.Color,"#7C8492"),new Rect(at.X,at.Y,w*(SW+Gap)-Gap,Head+(cues.Length+w-1)/w*(SH+Under+Gap)-Gap),cues[0].Id));
    for(int k=0;k<cues.Length;k++){var c=cues[k];bool made=!cards.TryGetValue(c.Id,out var card);if(made)card=cards[c.Id]=Make(c.Id);card!.At=new(at.X+k%w*(SW+Gap),at.Y+Head+k/w*(SH+Under+Gap));card.Label.Text=$"{++number}   {c.Name}";card.Label.ToolTip=c.Name;AutomationProperties.SetName(card.Face,card.Label.Text);
     if(travel&&!made){Motion.To(card.Root,Canvas.LeftProperty,card.At.X,320);Motion.To(card.Root,Canvas.TopProperty,card.At.Y,320);}else{card.Root.BeginAnimation(Canvas.LeftProperty,null);card.Root.BeginAnimation(Canvas.TopProperty,null);Canvas.SetLeft(card.Root,card.At.X);Canvas.SetTop(card.Root,card.At.Y);}}
   });if(!cards.ContainsKey(cue))cue=order[0].Cue.Id;IndexSlides();Crisp();marks.InvalidateVisual();
  }
  Card Make(Guid id){var c=new Card{Id=id};Edge_(c);Canvas.SetTop(c.Label,SH+16);c.Root.Children.Add(c.Edge);c.Root.Children.Add(c.Face);c.Root.Children.Add(c.Label);DesignPreview.Quality(c.Face);AutomationProperties.SetName(c.Face,"Slide");world.Children.Add(c.Root);return c;}
  /// <summary>Draws a state of the song. Slides that did not change are left alone.</summary>
  void Show(Presentation p){
   var order=WallEdits.Order(p).Select(x=>x.Cue).ToArray();if(order.Length!=cards.Count||order.Any(c=>!cards.ContainsKey(c.Id)))Place(true);Scene? back=null;
   foreach(var c in order){if(c.Actions.Any(a=>a.Kind is ActionKind.SetPlane&&a.Target==Plane.Media||a.Kind==ActionKind.ClearPlanes&&(a.Target&Plane.Media)!=0))back=SlidePicture.Behind(c);var card=cards[c.Id];card.Thumbnail=c.Visual;var scene=words!=null&&c.Id==wordsCue?c.Visual with{Elements=c.Visual.Elements.Where(e=>e.Id!=wordsId).ToArray()}:c.Visual;if(ReferenceEquals(card.Shown,scene)&&ReferenceEquals(card.Back,back))continue;card.Shown=scene;card.Face.Behind=card.Back=back;card.Face.Preview(scene.Seen());}
   UpdateFilm();
   marks.InvalidateVisual();
  }
  /// <summary>A live marker follows the real program. Choosing a draft never moves it.</summary>
  internal void Edges(){
   var s=m.engine.State;
   onScreen=!s.AudienceBlack&&s.Layers.ContainsKey(Plane.Slide)&&s.Current?.Presentation==opened.Id?s.Current.CueId:null;
   var also=WallEdits.Within(Now,cue,reach);
   foreach(var c in cards.Values) {
    bool live=c.Id==onScreen,editing=c.Id==cue,affected=also.Contains(c.Id)&&reach!=WallReach.Slide;
    c.Edge.BorderBrush=fitted?Ui.Line:live?Ui.Live:editing?Ui.Sky:affected?Ui.Edge:Brushes.Transparent;
    c.Label.Ink=live?Ui.Live:editing?Ui.Sky:TextMuted;
    AutomationProperties.SetItemStatus(c.Face,live?LiveLabel:editing?T("Selected"):"");
   }
   liveNotice.Visibility=onScreen==cue&&fitted?Visibility.Visible:Visibility.Collapsed;
   FollowFilm();
   UpdateFilm();
  }
  void Refresh(){Show(Now);Edges();Bar_();int n=WallEdits.Order(Now).Select((x,i)=>(x.Cue.Id,i)).First(x=>x.Id==cue).i+1;int changed=WallEdits.Changes(opened,Now);DraftPosition(where,n,Now.Cues.Length,changed);Ribbon();}
  // ---- The camera ----------------------------------------------------------------------------
  Point World(Point p)=>new((p.X-off.X)/scale,(p.Y-off.Y)/scale);Point Screen(Point w)=>new(w.X*scale+off.X,w.Y*scale+off.Y);
  internal Point OnScreen(Guid id,double x,double y){var a=cards[id].At;return Screen(new(a.X+x,a.Y+y));}
  void Aim(Rect r,int ms){
   aim=r;double vw=view.ActualWidth,vh=view.ActualHeight;if(vw<50||vh<50)return;double pad=wholeWall?20:22;double top=wholeWall?12:54,foot=wholeWall?12:20;scale=Math.Clamp(Math.Min((vw-pad*2)/r.Width,(vh-top-foot)/r.Height),.012,1.6);off=new(vw/2-(r.X+r.Width/2)*scale,top+(vh-top-foot)/2-(r.Y+r.Height/2)*scale);Camera(ms);
  }
  void Camera(int ms){var ease=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};Motion.To(zoom,ScaleTransform.ScaleXProperty,scale,ms,ease);Motion.To(zoom,ScaleTransform.ScaleYProperty,scale,ms,ease);Motion.To(slide,TranslateTransform.XProperty,off.X,ms,ease);Motion.To(slide,TranslateTransform.YProperty,off.Y,ms,ease);marks.InvalidateVisual();double thick=Math.Clamp((fitted?1:2)/scale,1,26),label=Math.Clamp(13/scale,8,150);
   if(Math.Abs(thick-edgeWide)<.3&&Math.Abs(label-wallLabelSize)<.3&&showWallLabels==(scale*label>=9))return;
   edgeWide=thick;wallLabelSize=label;showWallLabels=scale*label>=9;foreach(var c in cards.Values)Edge_(c);}
  double edgeWide=12,wallLabelSize=78;bool showWallLabels=true;void Edge_(Card c){c.Edge.Width=SW+edgeWide*2;c.Edge.Height=SH+edgeWide*2;c.Edge.BorderThickness=new Thickness(edgeWide);Canvas.SetLeft(c.Edge,-edgeWide);Canvas.SetTop(c.Edge,-edgeWide);c.Label.CaptionSize=wallLabelSize;c.Label.Visibility=!fitted&&showWallLabels?Visibility.Visible:Visibility.Collapsed;}
  void Zoom(Point at,double by){CloseFloat();SetFocusPlane(false);var w=World(at);scale=Math.Clamp(scale*by,.012,3);off=new(at.X-w.X*scale,at.Y-w.Y*scale);wholeWall=false;aim=new(World(new()),World(new(view.ActualWidth,view.ActualHeight)));Camera(70);Look_();}
  // After moving about by hand, the slide in the middle of the window is the one being worked on.
  void Look_(){if(!Near&&words!=null)EndWords();if(Near&&words==null){var mid=World(new(view.ActualWidth/2,view.ActualHeight/2));if(CardAt(mid) is Card c&&c.Id!=cue)Choose(c.Id);}Settled();}
  void Settled(){Edges();Bar_();SyncWallKey();}
  internal void WholeWall(){EndWords();Settle();CloseFloat();pick=null;wholeWall=true;SetFocusPlane(false);Aim(all,180);Refresh();Settled();WallHelp("Click a slide to open it, or drag it to another place.");}
  internal void Open(Guid id){bool animate=wholeWall;Choose(id);wholeWall=false;SetFocusPlane(true);Aim(new Rect(cards[id].At,new Size(SW,SH)),animate?180:0);Settled();WallHelp("Click words to change them. Right-click anywhere for tools.");}
  void Choose(Guid id){if(id==cue&&cards.ContainsKey(id)){Refresh();return;}EndWords();Settle();cue=id;pick=null;Crisp();Refresh();}
  void Step(int by){var o=WallEdits.Order(Now).Select(x=>x.Cue.Id).ToArray();int at=Array.IndexOf(o,cue)+by;if(at<0||at>=o.Length)return;if(Near)Open(o[at]);else Choose(o[at]);}
  Card? CardAt(Point w)=>cards.Values.FirstOrDefault(c=>(!fitted||c.Id==cue)&&new Rect(c.At,new Size(SW,SH)).Contains(w));
  Card Nearest(Point w)=>cards.Values.MinBy(c=>(c.At+new Vector(SW/2,SH/2)-w).LengthSquared)!;
  // ---- Changes -------------------------------------------------------------------------------
  /// <summary>Shows a change on every slide it reaches. It is kept when Settle runs, and gone when Drop runs.</summary>
  void Change(Func<Scene,Scene> edit,string say){var was=Song.Cues.Single(c=>c.Id==cue).Visual;var next=edit(was);pending=ReferenceEquals(was,next)?null:WallEdits.Spread(Song,cue,was,next,WallEdits.Within(Song,cue,reach));pendingSay=say;Show(Now);PlaceBar();}
  void Shape(Func<Element,Element> edit,string say){if(pick is not Guid id)throw new InvalidOperationException("Choose something on the slide first.");if(Song.Cues.Single(c=>c.Id==cue).Visual.Elements.FirstOrDefault(e=>e.Id==id)?.Locked==true)throw new InvalidOperationException("Unlock it first.");Change(s=>With(s,id,edit),say);}
  static Scene With(Scene s,Guid id,Func<Element,Element> edit)=>s with{Elements=s.Elements.Select(e=>e.Id==id?Grow(e,edit(e)):e).ToArray()};
  void Cues(IEnumerable<Guid> on,Func<Cue,Cue> edit,string say){var to=on.ToHashSet();pending=Song with{Cues=Song.Cues.Select(c=>to.Contains(c.Id)?edit(c):c).ToArray()};pendingSay=say;Show(Now);}
  void Drop_(){if(pending==null)return;pending=null;Show(Now);PlaceBar();}
  /// <summary>Keeps the change that is showing as one step.</summary>
  internal void Settle(){
   if(pending is not Presentation next)return;var was=Song.Cues.ToDictionary(c=>c.Id);try{foreach(var c in next.Cues)if(!was.TryGetValue(c.Id,out var o)||o.Visual!=c.Visual)Workspace.ValidateScene(c.Visual);}catch{pending=null;Show(Now);throw;}
   pending=null;if(WallEdits.Changes(Song,next)==0){Refresh();return;}past.RemoveRange(step+1,past.Count-step-1);past.Add((next,cue,pendingSay));step++;Refresh();
  }
  void Keep(Presentation next,string say,Guid? go=null){EndWords();Settle();pending=next;pendingSay=say;if(go is Guid id)cue=id;Place(true);Settle();}
  internal void Rewind(int to){
   EndWords();Settle();if(to<0||to>=past.Count||to==step)return;var about=past[Math.Max(to,step)].Cue;bool near=Near;step=to;pick=Picked?.Id;if(Song.Cues.Any(c=>c.Id==about)&&about!=cue)cue=about;else if(Song.Cues.All(c=>c.Id!=cue))cue=past[to].Cue;if(Song.Cues.All(c=>c.Id!=cue))cue=WallEdits.Order(Song).First().Cue.Id;pick=Picked?.Id;Place(true);Refresh();if(near)Open(cue);
  }
  /// <summary>Words that no longer fit get a bigger box first, so making them bigger always does something.</summary>
  static Element Grow(Element was,Element e){
   if(e.Type!=ShapeType.Text||e.Size<=was.Size||e.Rotation!=0||e.Value==""||Surface.FittedSize(e)>=e.Size-.5)return e;for(int i=0;i<14&&Surface.FittedSize(e)<e.Size-.5;i++){double w=Math.Min(Math.Max(e.W,1880),e.W*1.12),h=Math.Min(Math.Max(e.H,1040),e.H*1.12),x=e.X+(e.W-w)/2,y=e.Y+(e.H-h)/2;if(w<=1880)x=Math.Clamp(x,20,1900-w);if(h<=1040)y=Math.Clamp(y,20,1060-h);if(w==e.W&&h==e.H)break;e=e with{X=x,Y=y,W=w,H=h};}return e;
  }
  // ---- Finding things ------------------------------------------------------------------------
  static Point Spin(Point p,Point about,double degrees){if(degrees==0)return p;double r=degrees*Math.PI/180,c=Math.Cos(r),s=Math.Sin(r),x=p.X-about.X,y=p.Y-about.Y;return new(about.X+x*c-y*s,about.Y+x*s+y*c);}
  static Point Mid(Element e)=>new(e.X+e.W/2,e.Y+e.H/2);static Rect Box(Element e)=>new(e.X,e.Y,e.W,e.H);
  /// <summary>Words are found by their letters, not by the empty part of their box, so whatever is under them can be reached.</summary>
  Element? Under_(Point p){
   var s=SceneNow;Element? locked=null;foreach(var e in s.Elements.Reverse()){if(e.Hidden)continue;var q=Spin(p,Mid(e),-e.Rotation);if(!Box(e).Contains(q))continue;if(e.Type==ShapeType.Text&&e.Value.Trim()!=""&&!Surface.LineBoxes(e).Any(b=>{b.Inflate(36,18);return b.Contains(q);}))continue;if(!e.Locked)return e;locked??=e;}
   if(Picked is Element was&&Box(was).Contains(Spin(p,Mid(was),-was.Rotation)))return was;return locked;
  }
  static readonly (int X,int Y)[] Corners=[(-1,-1),(1,-1),(1,1),(-1,1),(0,-1),(1,0),(0,1),(-1,0)];
  static Point Knob(Element e,int x,int y)=>Spin(new(e.X+e.W*(x+1)/2,e.Y+e.H*(y+1)/2),Mid(e),e.Rotation);Point TurnKnob(Element e)=>Spin(new(e.X+e.W/2,e.Y-34/scale),Mid(e),e.Rotation);
  /// <summary>One handle beside each line of words. Pulling it takes the line along, chords and all.</summary>
  (Point At,int Line)[] LineGrips(){if(Picked is not Element e||!WallEdits.Words(e)||words!=null||!Near)return[];var boxes=Surface.LineBoxes(e);if(boxes.Length<2&&WallEdits.Order(Now).Take(2).Count()<2||e.Value.Trim()=="")return[];double left=boxes.Min(b=>b.Left);return boxes.Select((b,i)=>(Spin(new(Math.Abs(left-26/scale-e.X)<16/scale?e.X-24/scale:left-26/scale,b.Y+b.Height/2),Mid(e),e.Rotation),i)).ToArray();}
  // ---- Mouse and pen, in window points ---------------------------------------------------------
  Element? through;
  internal void Down(Point p){
   Tell_("");
   // The first press beside an open tool only puts the tool away.
   if(!drawing&&(ring!=null||tray!=null)){CloseFloat();hold=Hold.None;return;}EndWords();Settle();press=last=p;moved=false;landing=null;var w=World(p);var card=held=CardAt(w);
   if(drawing&&card!=null){if(card.Id!=cue)Choose(card.Id);hold=Hold.Draw;stroke.Clear();var at=w-(Vector)card.At;stroke.Add((at.X,at.Y));return;}
   if(!Near){hold=card==null?Hold.Pan:Hold.Slide;return;}
   var q=w-(Vector)Current.At;before=SceneNow;double reachOf=11/scale;
   if(Picked is Element e&&!e.Locked){grip=e;
    if((TurnKnob(e)-q).Length<reachOf){hold=Hold.Turn;return;}foreach(var (x,y) in Corners)if((Knob(e,x,y)-q).Length<reachOf){hold=Hold.Pull;gx=x;gy=y;return;}
    foreach(var (at,i) in LineGrips())if((at-q).Length<reachOf*1.2){hold=Hold.Line;line=i;return;}}
   if(card==null||card.Id!=cue||Under_(q) is not Element hit){hold=Hold.Pan;return;}
   // What is already chosen can be dragged from behind words. A plain click still reaches the words.
   through=null;if(Picked is Element mine&&mine.Id!=hit.Id&&!mine.Locked&&mine.Type!=ShapeType.Text&&Box(mine).Contains(Spin(q,Mid(mine),-mine.Rotation))){through=hit;hit=mine;}
   if(pick!=hit.Id){pick=hit.Id;Refresh();}grip=hit;hold=Hold.Move;
  }
  internal void Drag(Point p,ModifierKeys keys=ModifierKeys.None){
   if(hold==Hold.None)return;if(!moved&&(p-press).Length<4)return;bool first=!moved;moved=true;var w=World(p);var from=World(press);var q=w-(Vector)Current.At;var by=w-from;guides=[];bar=null;bool shift=(keys&ModifierKeys.Shift)!=0,free=(keys&ModifierKeys.Control)!=0;
   switch(hold){
    case Hold.Pan:SetFocusPlane(false);off+=p-last;last=p;wholeWall=false;aim=new(World(new()),World(new(view.ActualWidth,view.ActualHeight)));Camera(0);PlaceBar();break;
    case Hold.Slide:held!.Root.RenderTransform=new TranslateTransform(by.X,by.Y);PanelBase.SetZIndex(held.Root,40);held.Root.Opacity=.8;var near=cards.Values.Where(c=>c!=held).MinBy(c=>(c.At+new Vector(SW/2,SH/2)-w).LengthSquared);if(near==null)break;bool after=w.X>near.At.X+SW/2;double bx=after?near.At.X+SW+Gap/2:near.At.X-Gap/2;bar=(new(bx,near.At.Y),new(bx,near.At.Y+SH));var id=held.Id;var to=near.Id;landing=s=>(WallEdits.Move(s,id,to,after),id);marks.InvalidateVisual();break;
    case Hold.Move:if(grip.Locked){hold=Hold.Pan;last=p;break;}if(shift){if(Math.Abs(by.X)>Math.Abs(by.Y))by=new(by.X,0);else by=new(0,by.Y);}var d=free||grip.Rotation!=0?by:Snap(by);Change(s=>s with{Elements=s.Elements.Select(e=>e.Id==grip.Id||grip.ObjectGroup!=null&&e.ObjectGroup==grip.ObjectGroup?e with{X=Math.Round(e.X+d.X,1),Y=Math.Round(e.Y+d.Y,1)}:e).ToArray()},"Moved");break;
    case Hold.Turn:var c0=Mid(grip);double a=Math.Atan2(q.Y-c0.Y,q.X-c0.X)*180/Math.PI+90;if(a>180)a-=360;if(!free){double r=Math.Round(a/45)*45;if(Math.Abs(a-r)<4)a=r;}a=Math.Round(a,1);Shape(e=>e with{Rotation=a},"Turned");break;
    case Hold.Pull:Shape(e=>Pull(e,q,shift),"Resized");break;
    case Hold.Draw:stroke.Add((q.X,q.Y));marks.InvalidateVisual();break;
    case Hold.Line:if(first){wholeWall=false;SetFocusPlane(false);var home=parts.First(x=>x.Place.Contains(Current.At+new Vector(9,9)));Aim(home.Place,300);Bar_();w=World(p);carried=WallEdits.Lift(grip,line).Line.Value;}carriedAt=w;LineOver(w);break;
   }
  }
  internal void Up(Point p){
   var was=hold;hold=Hold.None;guides=[];if(held!=null&&was==Hold.Slide){held.Root.RenderTransform=null;held.Root.Opacity=1;PanelBase.SetZIndex(held.Root,0);}bar=null;
   if(was==Hold.Draw){var made=PathShape.Freehand(stroke.ToArray(),drawColor,drawWidth);stroke.Clear();Add(made,"Drew a line");pick=null;Refresh();return;}
   if(!moved){
    if(was==Hold.Move&&through!=null){grip=through;pick=grip.Id;through=null;}
    if(was==Hold.Slide)Open(held!.Id);else if(was==Hold.Pan){if(held==null){if(Near)WholeWall();}else if(held.Id!=cue)Open(held.Id);else{pick=null;Refresh();}}else if(was==Hold.Move&&WallEdits.Words(grip))BeginWords(grip.Id,World(p)-(Vector)Current.At);else{Refresh();if(grip?.Locked==true)Tell_("This is locked. Press Unlock to change it.");}return;
   }
   if(was is Hold.Slide or Hold.Line){marks.InvalidateVisual();if(landing is null){if(was==Hold.Line)Open(cue);return;}Guid go;Presentation next;try{(next,go)=landing(Song);}catch{if(was==Hold.Line)Open(cue);throw;}var kept=pick;Keep(next,was==Hold.Slide?"Moved a slide":"Moved a line");Choose(go);if(was==Hold.Line)Open(go);else Aim(all,320);landing=null;return;}
   if(was==Hold.Pan)Look_();else Settle();marks.InvalidateVisual();
  }
  void LetGo(){hold=Hold.None;if(held!=null){held.Root.RenderTransform=null;held.Root.Opacity=1;PanelBase.SetZIndex(held.Root,0);}guides=[];bar=null;stroke.Clear();landing=null;Drop_();Refresh();}
  Cursor? shownCursor;Guid? hover;
  void Over(Point p){
   var w=World(p);Cursor c=Cursors.Arrow;Guid? over=null;if(drawing)c=Cursors.Pen;else if(!Near)c=CardAt(w)!=null?Cursors.Hand:Cursors.Arrow;else{var q=w-(Vector)Current.At;double r=11/scale;if(Picked is Element e&&!e.Locked&&words==null){if((TurnKnob(e)-q).Length<r)c=Cursors.Hand;else if(Corners.Any(k=>(Knob(e,k.X,k.Y)-q).Length<r))c=Cursors.SizeAll;else if(LineGrips().Any(g=>(g.At-q).Length<r))c=Cursors.SizeNS;}if(c==Cursors.Arrow&&CardAt(w)==Current&&Under_(q) is Element hit){over=hit.Id;c=hit.Type==ShapeType.Text&&!hit.Locked?Cursors.IBeam:Cursors.SizeAll;}else if(CardAt(w) is Card o&&o!=Current)c=Cursors.Hand;}
   if(!ReferenceEquals(c,shownCursor))view.Cursor=shownCursor=c;if(over!=hover){hover=over;marks.InvalidateVisual();}
  }
  Vector Snap(Vector by){
   double near=8/scale;var xs=new List<double>{0,SW/2,SW};var ys=new List<double>{0,SH/2,SH};foreach(var e in before.Elements)if(e.Id!=grip.Id&&!e.Hidden&&(grip.ObjectGroup==null||e.ObjectGroup!=grip.ObjectGroup)){xs.AddRange([e.X,e.X+e.W/2,e.X+e.W]);ys.AddRange([e.Y,e.Y+e.H/2,e.Y+e.H]);}
   double fit(double start,double size,double move,List<double> to,bool upright){double best=near;double add=0,line=double.NaN;foreach(var part in new[]{size/2,0,size})foreach(var t in to){double miss=t-(start+move+part);if(Math.Abs(miss)<best-.01){best=Math.Abs(miss);add=miss;line=t;}}if(!double.IsNaN(line))guides.Add((upright,line));return move+add;}
   return new(fit(grip.X,grip.W,by.X,xs,true),fit(grip.Y,grip.H,by.Y,ys,false));
  }
  // The side or corner across from the one being pulled stays where it is, also when the object is turned.
  Element Pull(Element e,Point q,bool shift){
   var still=Knob(e,-gx,-gy);var at=Spin(q,still,-e.Rotation);double w=gx==0?e.W:Math.Max(24,(at.X-still.X)*gx),h=gy==0?e.H:Math.Max(24,(at.Y-still.Y)*gy);bool corner=gx!=0&&gy!=0;
   if(corner&&(e.Type is ShapeType.Text or ShapeType.Image or ShapeType.Video||shift)){double k=Math.Max(w/e.W,h/e.H);k=Math.Clamp(k,Math.Max(24/e.W,24/e.H),Math.Min(7000/e.W,4000/e.H));if(e.Type==ShapeType.Text)k=Math.Clamp(k,10/e.Size,500/e.Size);w=e.W*k;h=e.H*k;if(e.Type==ShapeType.Text)e=e with{Size=Math.Round(e.Size*k,1),TextStyles=e.TextStyles?.Select(s=>s.Style.Size is double z?s with{Style=s.Style with{Size=Math.Clamp(Math.Round(z*k,1),1,500)}}:s).ToArray()};}
   var mid=Spin(new(still.X+gx*w/2,still.Y+gy*h/2),still,e.Rotation);if(gx==0)mid=Spin(new(still.X,still.Y+gy*h/2),still,e.Rotation);if(gy==0)mid=Spin(new(still.X+gx*w/2,still.Y),still,e.Rotation);return e with{X=Math.Round(mid.X-w/2,1),Y=Math.Round(mid.Y-h/2,1),W=Math.Round(w,1),H=Math.Round(h,1)};
  }
  /// <summary>Where a pulled line would land: between two lines of any slide, or on the bare wall as a slide of its own.</summary>
  string carried="";Point carriedAt;
  void LineOver(Point w){
   var source=cue;var id=grip.Id;int n=line;
   if(CardAt(w) is Card c){
    var scene=Now.Cues.Single(x=>x.Id==c.Id).Visual;var target=scene.Elements.FirstOrDefault(e=>WallEdits.Words(e)&&Box(e).Contains(w-(Vector)c.At))??scene.Elements.FirstOrDefault(WallEdits.Words);if(target==null){landing=null;marks.InvalidateVisual();return;}
    var boxes=Surface.LineBoxes(target);double y=w.Y-c.At.Y;int before_=target.Value==""?0:boxes.Count(b=>b.Y+b.Height/2<y);double at=before_>=boxes.Length?boxes[^1].Bottom+6:boxes[before_].Top-6;double left=boxes.Min(b=>b.Left),right=boxes.Max(b=>b.Right);if(right-left<300){left-=200;right+=200;}bar=(new(c.At.X+left,c.At.Y+at),new(c.At.X+right,c.At.Y+at));var to=c.Id;
    landing=s=>{var from=s.Cues.Single(x=>x.Id==source).Visual;var e=from.Elements.Single(x=>x.Id==id);if(to==source&&target.Id==id)return(WallEdits.With(s,source,With_(from,WallEdits.Reorder(e,n,before_))),source);var (rest,taken)=WallEdits.Lift(e,n);s=WallEdits.With(s,source,With_(from,rest));var there=s.Cues.Single(x=>x.Id==to).Visual;return(WallEdits.With(s,to,With_(there,WallEdits.Drop(there.Elements.Single(x=>x.Id==target.Id),before_,taken))),to);};
   }else{
    var near=Nearest(w);double x=near.At.X+SW+Gap/2;bar=(new(x,near.At.Y),new(x,near.At.Y+SH));
    landing=s=>{var home=s.Cues.Single(c=>c.Id==source);int index=home.Visual.Elements.Where(WallEdits.Words).ToList().FindIndex(e=>e.Id==id);var (rest,taken)=WallEdits.Lift(home.Visual.Elements.Single(e=>e.Id==id),n);s=WallEdits.With(s,source,With_(home.Visual,rest));var made=WallEdits.Twin(home,"New slide",true);var box=made.Visual.Elements.Where(WallEdits.Words).ElementAt(index);made=made with{Visual=With_(made.Visual,WallEdits.Drop(box,0,taken))};return(WallEdits.Insert(s,near.Id,made),made.Id);};
   }
   marks.InvalidateVisual();
  }
  static Scene With_(Scene s,Element made)=>s with{Elements=s.Elements.Select(e=>e.Id==made.Id?made:e).ToArray()};
  // ---- Adding and taking away --------------------------------------------------------------------
  void Add(Element e,string say,bool under=false){EndWords();Settle();Change(s=>{int at=under?Array.FindIndex(s.Elements,x=>x.Type==ShapeType.Text):-1;if(at<0)at=s.Elements.Length;return s with{Elements=[..s.Elements.Take(at),e,..s.Elements.Skip(at)]};},say);Settle();pick=e.Id;Refresh();if(!Near)Open(cue);}
  internal void AddWords(){EndWords();Settle();var like=SceneNow.Elements.FirstOrDefault(WallEdits.Words);var made=like==null?new Element(Guid.NewGuid(),ShapeType.Text,"",260,390,1400,300,Size:96):like with{Id=Guid.NewGuid(),Value="",Chords=null,TextStyles=null,ObjectGroup=null,Build=0,BuildLines=false,X=260,Y=390,W=1400,H=300,Rotation=0};pending=WallEdits.With(Song,cue,SceneNow with{Elements=[..SceneNow.Elements,made]});pendingSay="Added words";Settle();if(!Near)Open(cue);BeginWords(made.Id,null);}
  void AddShape(ShapeType kind)=>Add(new Element(Guid.NewGuid(),kind,"",760,340,400,400,"#3E7BFA"),"Added a shape",true);
  internal void AddFiles(string[] files,Point? at){
   EndWords();Settle();var made=new List<Element>();foreach(var f in files.Where(File.Exists)){bool picture=MediaPlaylistRun.IsImage(f);if(!picture&&(MediaPlaylistRun.IsAudio(f)||!Workspace.LocalMedia(f)))continue;var size=picture?RasterDimensions.Read(f):null;double w=size?.W??SW,h=size?.H??SH,by=Math.Min(1,Math.Min(1440/w,810/h));w=Math.Max(32,w*by);h=Math.Max(32,h*by);var p=at??new Point(SW/2,SH/2);made.Add(new Element(Guid.NewGuid(),picture?ShapeType.Image:ShapeType.Video,f,p.X-w/2+made.Count*32,p.Y-h/2+made.Count*32,w,h));}
   if(made.Count==0)throw new InvalidDataException("Only pictures and videos can go on a slide.");Change(s=>s with{Elements=[..s.Elements,..made]},made.Count==1?"Added a file":"Added files");Settle();pick=made[^1].Id;Refresh();if(!Near)Open(cue);
  }
  void ChooseFile(bool video,Action<string[]> use){var f=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter=video?"Video|*.mp4;*.avi;*.mov;*.wmv":"Image|*.png;*.jpg;*.jpeg;*.bmp"};if(f.ShowDialog(m)==true)use(f.FileNames);}
  internal void AddSlide(){EndWords();Settle();bool near=Near;var made=WallEdits.Twin(CueNow,"New slide",true);Keep(WallEdits.Insert(Song,cue,made),"Added a slide",made.Id);cue=made.Id;pick=null;Crisp();Open(cue);if(SceneNow.Elements.FirstOrDefault(WallEdits.Words) is Element e)BeginWords(e.Id,null);}
  internal void TwinSlide(){EndWords();Settle();bool near=Near;var n=CueNow.Name;var made=WallEdits.Twin(CueNow,n.Length>190?n:n+" copy",false);Keep(WallEdits.Insert(Song,cue,made),"Duplicated a slide",made.Id);pick=null;Crisp();if(near)Open(cue);else{Refresh();Aim(all,320);}}
  void Crisp(){
   // Scale the vector surface directly. A fixed, undersampled bitmap cache
   // made text fuzzy, especially when zooming in on the first slide.
   foreach(var c in cards.Values){
    c.Root.Visibility=fitted&&c.Id!=cue?Visibility.Hidden:Visibility.Visible;
    c.Label.Visibility=!fitted&&showWallLabels?Visibility.Visible:Visibility.Collapsed;
   }
  }
  internal void RemoveSlide(){EndWords();Settle();var o=WallEdits.Order(Song).Select(x=>x.Cue.Id).ToArray();if(o.Length==1)throw new InvalidOperationException("A presentation needs at least one slide.");bool near=Near;int at=Array.IndexOf(o,cue);var next=o[at==o.Length-1?at-1:at+1];var gone=cue;Keep(SlideEdits.Remove(Song,[gone]),"Removed a slide",next);pick=null;Crisp();if(near)Open(cue);else{Refresh();Aim(all,320);}Tell_("Removed the slide. Ctrl+Z puts it back.");}
  internal void Delete(){
   if(Picked is not Element e){RemoveSlide();return;}if(e.Locked)throw new InvalidOperationException("Unlock it first.");EndWords();Settle();Change(s=>s with{Elements=s.Elements.Where(x=>x.Id!=e.Id&&(e.ObjectGroup==null||x.ObjectGroup!=e.ObjectGroup)).ToArray()},"Removed");pick=null;Settle();
  }
  void Copy(bool cut){if(Picked is not Element e)throw new InvalidOperationException("Choose something on the slide first.");copied=e with{ObjectGroup=null,Locked=false};if(cut)Delete();else Tell_("Copied. Go to any slide and paste.");}
  void Paste(){
   if(copied is Element e){var made=e with{Id=Guid.NewGuid()};if(SceneNow.Elements.Any(x=>x.X==e.X&&x.Y==e.Y&&x.Type==e.Type))made=made with{X=e.X+32,Y=e.Y+32};EndWords();Settle();var keep=reach;reach=WallReach.Slide;try{Add(made,"Pasted");}finally{reach=keep;Edges();}return;}
   if(m.verify)return;if(Clipboard.ContainsFileDropList()){AddFiles(Clipboard.GetFileDropList().Cast<string>().ToArray(),null);return;}if(Clipboard.ContainsText())PasteWords(Clipboard.GetText());
  }
  /// <summary>Pasted lyrics become slides: an empty line starts the next one. They take the look of the slide they are pasted beside.</summary>
  internal void PasteWords(string text){
   var verses=System.Text.RegularExpressions.Regex.Split(text.Replace("\r\n","\n").Replace('\r','\n').Trim(),@"\n[ \t]*\n+").Select(v=>v.Trim('\n')).Where(v=>v.Trim()!="").Take(200).ToArray();if(verses.Length==0)return;if(verses.Any(v=>v.Length>20000))throw new InvalidOperationException("These words are too long for one object.");EndWords();Settle();
   var next=Song;var at=cue;int i=0;if(SceneNow.Elements.FirstOrDefault(WallEdits.Words) is Element empty&&empty.Value.Trim()==""){next=WallEdits.With(next,cue,With_(SceneNow,empty with{Value=verses[i++]}));}
   for(;i<verses.Length;i++){var made=WallEdits.Twin(CueNow,"New slide",true);var box=made.Visual.Elements.FirstOrDefault(WallEdits.Words);made=made with{Visual=box==null?made.Visual with{Elements=[..made.Visual.Elements,new Element(Guid.NewGuid(),ShapeType.Text,verses[i],96,108,1728,864)]}:With_(made.Visual,box with{Value=verses[i]})};next=WallEdits.Insert(next,at,made);at=made.Id;}
   Keep(next,verses.Length==1?"Pasted words":"Pasted slides",at);pick=null;Crisp();WholeWall();
  }
  // ---- Leaving -----------------------------------------------------------------------------------
  internal void Save(){
   Hush_();try{EndWords();Settle();}catch(Exception e){Tell_(e.Message);return;}CloseFloat();if(WallEdits.Changes(opened,Song)==0){Leave();return;}
   try{
    var latest=m.doc.Library.FirstOrDefault(p=>p.Id==opened.Id);var made=WallEdits.Merge(opened,Song,latest);foreach(var c in made.Cues){Workspace.ValidateScene(c.Visual);if(string.IsNullOrWhiteSpace(c.Name))throw new InvalidOperationException("Every slide needs a name.");}
    if(opened.Cues.Any(c=>Song.Cues.All(x=>x.Id!=c.Id))&&!m.verify&&m.recovery!=null&&!m.FlushRecovery(true))throw new InvalidOperationException("Could not save a recovery copy before removing slides. Save the workspace and try again.");m.Replace(made);
   }catch(Exception e){Tell_(e.Message);return;}
   int n=WallEdits.Changes(opened,Song);Leave();m.state.Text=n==1?"Saved 1 change to the draft. Take the slide to show it.":$"Saved {n} changes to the draft. Take a slide to show them.";
  }
  void Hush_(){Tell_("");if(tell is{Text.Length:>0})tell.Text="";}
  internal void Cancel(){Hush_();EndWords();Settle();int n=WallEdits.Changes(opened,Song);if(n>0&&!m.Discard(n==1?"this slide":$"{n} slides"))return;Leave();}
  void Leave(){CloseFloat();CloseLooks();m.wall=null;m.CloseMode();}
  // ---- Keys --------------------------------------------------------------------------------------
  internal static bool ToolOwnsKey(DependencyObject? source,Key key,bool typing)=>
   !typing&&(key==Key.Tab||InputFocus(source)==OperatorInputFocus.Navigation&&
    key is Key.Enter or Key.Space or Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End or Key.Delete or Key.Back);
  void PressKey(KeyEventArgs e){
   if(e.Handled)return;bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;bool typing=words!=null&&words.IsKeyboardFocusWithin;
   // A focused tool needs its own keyboard gestures. Only Tab inside the slide
   // text editor should move between text objects.
   if(ToolOwnsKey(e.OriginalSource as DependencyObject,e.Key,typing))return;
   if(!typing&&Keyboard.FocusedElement is TextBoxBase or ComboBox or ListBoxItem&&!(ctrl&&e.Key is Key.S or Key.K)){if(e.Key==Key.Escape){if(tell!=null&&tell.IsKeyboardFocused){tell.Text="";}else CloseFloat();Focus();e.Handled=true;}return;}
   e.Handled=Key_(e.Key,Keyboard.Modifiers,typing);
  }
  internal bool Key_(Key key,ModifierKeys keys,bool typing){
   bool ctrl=keys==ModifierKeys.Control,shift=keys==ModifierKeys.Shift,none=keys==ModifierKeys.None;bool run(Action a){Do(a);return true;}
   if(ctrl&&key==Key.S)return run(Save);if(ctrl&&key==Key.K)return run(()=>{EndWords();tell!.Focus();});
   if(key==Key.Tab&&(none||shift))return run(()=>NextWords(shift?-1:1));
   if(typing){if(key==Key.Escape)return run(()=>{EndWords();Focus();});if(ctrl&&key==Key.Enter)return run(SplitHere);return false;}
   if(key==Key.Escape)return run(()=>{if(hold!=Hold.None)LetGo();else if(ring!=null||tray!=null)CloseFloat();else if(looks!=null)CloseLooks();else if(drawing)Draw_(false);else if(pick!=null){pick=null;Refresh();}else if(Near)WholeWall();});
   if(ctrl)return key switch{Key.Z=>run(()=>Rewind(step-1)),Key.Y=>run(()=>Rewind(step+1)),Key.C=>run(()=>Copy(false)),Key.X=>run(()=>Copy(true)),Key.V=>run(Paste),Key.D=>run(()=>{if(Picked!=null)TwinPick();else TwinSlide();}),Key.B=>run(()=>Flip("Bold")),Key.I=>run(()=>Flip("Italic")),Key.U=>run(()=>Flip("Underline")),Key.D0=>run(WholeWall),Key.OemPlus or Key.Add=>run(()=>Zoom(new(view.ActualWidth/2,view.ActualHeight/2),1.25)),Key.OemMinus or Key.Subtract=>run(()=>Zoom(new(view.ActualWidth/2,view.ActualHeight/2),.8)),_=>false};
   if(keys==(ModifierKeys.Control|ModifierKeys.Shift)&&key==Key.Z)return run(()=>Rewind(step+1));
   if(!none&&!shift)return false;
   if(key==Key.Delete||key==Key.Back)return run(Delete);if(key==Key.Enter)return run(()=>{if(!Near)Open(cue);else if((Picked is Element p&&WallEdits.Words(p)?p:SceneNow.Elements.FirstOrDefault(WallEdits.Words)) is Element e)BeginWords(e.Id,null);});
   if(key is Key.Left or Key.Right or Key.Up or Key.Down){if(Near&&Picked!=null){double by=shift?20:2;double x=key==Key.Left?-by:key==Key.Right?by:0,y=key==Key.Up?-by:key==Key.Down?by:0;return run(()=>{Shape(e=>e with{X=e.X+x,Y=e.Y+y},"Moved");Settle();});}return run(()=>Step(key is Key.Left or Key.Up?-1:1));}
   return key==Key.PageDown?run(()=>Step(1)):key==Key.PageUp?run(()=>Step(-1)):false;
  }
 }
}
