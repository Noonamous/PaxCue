using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
// Choosing, moving, stretching and turning objects on the slide, with lines that show when they line up.
public sealed partial class VisualEditor{
 enum Hold{None,Move,Pull,Turn,Band}
 readonly List<Guid> picks=[];Hold hold;Point origin,panFrom,panAt;Scene before0=null!;int hx,hy;Guid? pressed,hover;bool moved,panning,spaceDown,finishing;CanvasEdits.Guide[] guides=[];string? tag;Rect band;readonly Marks marks;Action<string>? taking;
 bool guidesOn=true,gridOn,safeOn;static Element[] copied=[];static Element? copiedLook;static Guid copyStamp;const string CopyFormat="PresenterStudio/Objects";
 double Scale=>fit is {ActualWidth:>1}?fit.ActualWidth/1920:.4;
 HashSet<Guid> Ids=>picks.ToHashSet();
 internal IReadOnlyList<Guid> Picks=>picks;
 Element[] Chosen(Scene s)=>s.Elements.Where(e=>picks.Contains(e.Id)).ToArray();
 IEnumerable<Guid> Family(Guid id)=>ObjectGroups.Expand(author.Current,[id]).Select(e=>e.Id);
 internal void Pick(IEnumerable<Guid> ids,Guid? first=null){
  if(!TryCommitFields()){SyncList();return;}var next=ids.Distinct().Where(id=>author.Current.Elements.Any(e=>e.Id==id)).ToArray();picks.Clear();picks.AddRange(next);selected=first is Guid f&&picks.Contains(f)?f:picks.Count>0?picks[^1]:null;SyncList();Inspect();Paint();
 }
 Element? Under(Point p,bool locked=false,bool beneath=false){
  var hits=author.Current.Elements.Reverse().Where(e=>!e.Hidden&&(locked||!e.Locked)&&CanvasEdits.Hit(e,p.X,p.Y,e.Type==ShapeType.Path?6/Scale:0)).ToArray();if(!beneath||selected is not Guid now)return hits.FirstOrDefault();int at=Array.FindIndex(hits,e=>e.Id==now);return hits.Length==0?null:hits[(at+1)%hits.Length];
 }
 // Where each handle sits, on the turned outline of one object or the straight outline of several.
 IEnumerable<(int X,int Y,Point At)> Handles(Scene s){
  var chosen=Chosen(s);if(chosen.Length==0||chosen.Any(e=>e.Locked)||words!=null)yield break;double px=1/Scale;double x,y,w,h,a=0;
  if(chosen.Length==1){var e=chosen[0];(x,y,w,h,a)=(e.X,e.Y,e.W,e.H,e.Rotation*Math.PI/180);}else{var b=CanvasEdits.Around(chosen);(x,y,w,h)=(b.Left,b.Top,b.Width,b.Height);}
  Point at(double lx,double ly)=>new(x+w/2+lx*Math.Cos(a)-ly*Math.Sin(a),y+h/2+lx*Math.Sin(a)+ly*Math.Cos(a));
  if(chosen.Length==1)yield return(9,9,at(0,-h/2-26*px));foreach(int j in new[]{-1,0,1})foreach(int i in new[]{-1,0,1}){if(i==0&&j==0||i==0&&w/px<44||j==0&&h/px<44)continue;yield return(i,j,at(i*w/2,j*h/2));}
 }
 (int X,int Y)? HandleAt(Point p){double reach=9/Scale;var near=Handles(author.Current).Select(h=>(h.X,h.Y,Far:(h.At-p).Length)).Where(h=>h.Far<=reach).OrderBy(h=>h.Far).ToArray();return near.Length==0?null:(near[0].X,near[0].Y);}
 Cursor CursorFor(int x,int y){if(x==9)return Cursors.Hand;double turn=picks.Count==1?author.Get(picks[0]).Rotation:0;int step=(int)Math.Round((Math.Atan2(y,x)*180/Math.PI+turn)/45);return(((step%4)+4)%4)switch{0=>Cursors.SizeWE,1=>Cursors.SizeNWSE,2=>Cursors.SizeNS,_=>Cursors.SizeNESW};}
 bool NotTyped(Element e)=>words==null||e.Id!=wordsId;
 void Guarded(Action a){try{a();}catch(Exception e){info.Text=e.Message;}}
 void StartDrag(object sender,MouseButtonEventArgs e){
  var p=e.GetPosition(overlays);if(taking!=null){var use=taking;taking=null;overlays.Cursor=null;Guarded(()=>use(PixelAt(p)));e.Handled=true;return;}
  if(DrawDown(p)){if(drawTool!=null)overlays.CaptureMouse();e.Handled=true;return;}
  CommitWords();e.Handled=true;if(!TryCommitFields())return;canvasHost.Focus();if(spaceDown)return;PressAt(p,(Keyboard.Modifiers&(ModifierKeys.Shift|ModifierKeys.Control))!=0,e.ClickCount==2);if(hold!=Hold.None)overlays.CaptureMouse();
 }
 internal void PressAt(Point p,bool add=false,bool twice=false){
  moved=false;origin=p;before0=author.Current;pressed=null;hold=Hold.None;
  if(twice&&Under(p) is Element d){Pick([d.Id],d.Id);Open(d);return;}
  if(!add&&HandleAt(p) is (int x,int y)){(hx,hy)=(x,y);hold=x==9?Hold.Turn:Hold.Pull;return;}
  if(Under(p) is not Element hit){hold=Hold.Band;band=new Rect(p,p);if(!add)Pick([]);return;}
  var family=Family(hit.Id).ToArray();
  if(add){Pick(picks.Contains(hit.Id)?picks.Except(family).ToArray():[..picks,..family],hit.Id);if(!picks.Contains(hit.Id))return;}
  else if(!picks.Contains(hit.Id))Pick(family,hit.Id);else pressed=hit.Id;
  hold=Hold.Move;
 }
 void Open(Element e){if(e.Type==ShapeType.Text)BeginWords(e.Id,false);else if(e.Type==ShapeType.Image)Guarded(()=>FrameImage());}
 void MoveDrag(object sender,MouseEventArgs e){
  var p=e.GetPosition(overlays);if(drawTool!=null){if(e.LeftButton==MouseButtonState.Pressed)DrawMove(p);return;}if(taking!=null||panning)return;
  if(hold==Hold.None||e.LeftButton!=MouseButtonState.Pressed){
   var handle=HandleAt(p);overlays.Cursor=spaceDown?Cursors.ScrollAll:handle is (int x,int y)?CursorFor(x,y):null;var over=handle==null?Under(p)?.Id:null;if(over!=null&&!spaceDown)overlays.Cursor=Cursors.SizeAll;if(over!=hover){hover=over;marks.InvalidateVisual();}return;
  }
  var keys=Keyboard.Modifiers;Guarded(()=>DragTo(p,(keys&ModifierKeys.Shift)!=0,(keys&ModifierKeys.Alt)!=0,(keys&ModifierKeys.Control)!=0));
 }
 internal void DragTo(Point p,bool shift=false,bool alt=false,bool loose=false){
  if(!moved){if((p-origin).Length*Scale<3)return;moved=true;if(hold is Hold.Move or Hold.Pull or Hold.Turn&&Chosen(before0).Any(e=>e.Locked)){hold=Hold.None;info.Text="Locked object. Unlock it in the object list before editing.";return;}
   if(hold==Hold.Move&&alt){var twins=ObjectGroups.Copy(Chosen(before0));picks.Clear();picks.AddRange(twins.Select(t=>t.Id));selected=twins[^1].Id;pressed=null;before0=before0 with{Elements=[..before0.Elements,..twins]};}}
  double dx=p.X-origin.X,dy=p.Y-origin.Y,reach=7/Scale;guides=[];var ids=Ids;IEnumerable<ObjectPlacement.Bounds> others()=>before0.Elements.Where(x=>!ids.Contains(x.Id)&&!x.Hidden).Select(ObjectPlacement.RenderBounds);static double grid(double v)=>Math.Round(v/16)*16;
  switch(hold){
   case Hold.Move:{
    if(shift){if(Math.Abs(dx)>=Math.Abs(dy))dy=0;else dx=0;}var b=CanvasEdits.Around(Chosen(before0));
    if(gridOn&&!loose){if(dx!=0)dx=grid(b.Left+dx)-b.Left;if(dy!=0)dy=grid(b.Top+dy)-b.Top;}
    else if(guidesOn&&!loose){var s=CanvasEdits.Snap(b with{Left=b.Left+dx,Top=b.Top+dy},others(),reach);if(!shift||dx!=0)dx+=s.Dx;if(!shift||dy!=0)dy+=s.Dy;guides=s.Guides;}
    ghost=CanvasEdits.Shift(before0,ids,dx,dy);var now=CanvasEdits.Around(Chosen(ghost));tag=$"{now.Left:0}, {now.Top:0}";break;}
   case Hold.Pull:{
    var chosen=Chosen(before0);bool one=chosen.Length==1;var e=chosen[0];bool keep=shift!=(one&&hx!=0&&hy!=0&&e.Type is ShapeType.Image or ShapeType.Video or ShapeType.SlideView or ShapeType.Web&&one&&hx!=0&&hy!=0);
    if(!loose&&!keep&&!alt&&(!one||e.Rotation%90==0)&&(!one||e.Rotation==0)){
     var b=CanvasEdits.Around(chosen);double l=b.Left+(hx<0?dx:0),t=b.Top+(hy<0?dy:0);var b2=new ObjectPlacement.Bounds(l,t,Math.Max(1,b.Width+dx*hx),Math.Max(1,b.Height+dy*hy));
     if(gridOn){if(hx!=0)dx=grid((hx<0?b.Left:b.Right)+dx)-(hx<0?b.Left:b.Right);if(hy!=0)dy=grid((hy<0?b.Top:b.Bottom)+dy)-(hy<0?b.Top:b.Bottom);}
     else if(guidesOn){var s=CanvasEdits.Snap(b2,others(),reach,hx,hy==0&&hx==0?1:hy);if(hx!=0)dx+=s.Dx;if(hy!=0)dy+=s.Dy;guides=s.Guides;}
    }
    ghost=one?before0 with{Elements=before0.Elements.Select(x=>x.Id==e.Id?CanvasEdits.Pull(x,hx,hy,dx,dy,keep,alt):x).ToArray()}:CanvasEdits.Stretch(before0,ids,hx,hy,dx,dy,keep);
    var made=Chosen(ghost);var size=one?new ObjectPlacement.Bounds(0,0,made[0].W,made[0].H):CanvasEdits.Around(made);tag=$"{size.Width:0} × {size.Height:0}";break;}
   case Hold.Turn:{var e=Chosen(before0)[0];double turn=CanvasEdits.Turn(e,p.X,p.Y,shift);ghost=before0 with{Elements=before0.Elements.Select(x=>x.Id==e.Id?x with{Rotation=turn}:x).ToArray()};tag=$"{turn:0.#}°";break;}
   case Hold.Band:band=new Rect(origin,p);picks.Clear();picks.AddRange(before0.Elements.Where(x=>!x.Hidden&&!x.Locked&&ObjectPlacement.RenderBounds(x) is var b&&band.IntersectsWith(new Rect(b.Left,b.Top,b.Width,b.Height))).SelectMany(x=>Family(x.Id)).Distinct());selected=picks.Count>0?picks[^1]:null;break;
  }
  Paint();
 }
 void FinishDrag(object sender,MouseButtonEventArgs e){
  if(DrawUp()){overlays.ReleaseMouseCapture();e.Handled=true;return;}if(hold==Hold.None)return;finishing=true;try{overlays.ReleaseMouseCapture();}finally{finishing=false;}Guarded(CommitDrag);e.Handled=true;
 }
 internal void CommitDrag(){
  var was=hold;var made=ghost;hold=Hold.None;ghost=null;guides=[];tag=null;
  if(!moved){if(pressed is Guid only&&picks.Count>1)Pick(Family(only),only);else if(was==Hold.Band&&Under(origin,true) is Element fixedOne)Pick(Family(fixedOne.Id),fixedOne.Id);else Paint();return;}
  if(was==Hold.Band){SyncList();Inspect();Paint();return;}
  if(made!=null&&!ReferenceEquals(made,author.Current)&&!made.Elements.SequenceEqual(author.Current.Elements))author.Commit(made);Refresh();
 }
 void CancelDrag(){if(hold==Hold.None)return;hold=Hold.None;ghost=null;guides=[];tag=null;picks.RemoveAll(id=>author.Current.Elements.All(e=>e.Id!=id));Refresh();}
 string PixelAt(Point p){
  var b=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);b.Render(preview);var one=new byte[4];b.CopyPixels(new Int32Rect(Math.Clamp((int)p.X,0,1919),Math.Clamp((int)p.Y,0,1079),1,1),one,4,0);return $"#{one[2]:X2}{one[1]:X2}{one[0]:X2}";
 }
 // ---- Copying, order and lining up ---------------------------------------------------------
 void CopyPicks(){
  if(picks.Count==0)return;CommitFields();copied=Chosen(author.Current);copyStamp=Guid.NewGuid();var data=new DataObject(CopyFormat,copyStamp.ToString());var text=string.Join("\n",copied.Where(e=>e.Type==ShapeType.Text).Select(e=>e.Value));if(text!="")data.SetText(text);if(!verifying)try{Clipboard.SetDataObject(data,true);}catch(System.Runtime.InteropServices.COMException){info.Text="Copied here. Another program is holding the clipboard.";return;}
  info.Text=copied.Length==1?"Object copied.":$"Copied {copied.Length} objects.";
 }
 bool verifying=>Opacity==0;
 void Paste(){
  CommitFields();IDataObject? data=null;if(!verifying)try{data=Clipboard.GetDataObject();}catch(System.Runtime.InteropServices.COMException){}
  bool ours=verifying||data?.GetData(CopyFormat) as string==copyStamp.ToString();
  if(ours&&copied.Length>0){var twins=ObjectGroups.Copy(copied);if(twins.Any(t=>author.Current.Elements.Any(e=>e.X==t.X&&e.Y==t.Y&&e.W==t.W&&e.Type==t.Type)))twins=twins.Select(t=>t with{X=t.X+32,Y=t.Y+32}).ToArray();copied=twins;AddAll(twins.Select(t=>t with{Id=Guid.NewGuid(),Locked=false}).ToArray());return;}
  if(data?.GetData(DataFormats.FileDrop) is string[] files){AddFiles(files,new Point(960,540));return;}
  if(data?.GetData(DataFormats.UnicodeText) is string words&&words.Trim()!=""){words=words.Replace("\r\n","\n").Trim('\n');if(words.Length>20000)words=words[..20000];AddAll([new Element(Guid.NewGuid(),ShapeType.Text,words,260,300,1400,480)]);}
 }
 void AddAll(Element[] made){if(made.Length==0)return;author.Commit(author.Current with{Elements=[..author.Current.Elements,..made]});picks.Clear();picks.AddRange(made.Select(m=>m.Id));selected=made[^1].Id;Refresh();}
 /// <summary>Pictures and videos keep their own shape and arrive no larger than three quarters of the slide.</summary>
 internal void AddFiles(IEnumerable<string> files,Point at){
  var made=new List<Element>();foreach(var f in files.Where(File.Exists)){
   bool picture=MediaPlaylistRun.IsImage(f);if(!picture&&(stageMode||MediaPlaylistRun.IsAudio(f)||!Workspace.LocalMedia(f)))continue;var size=picture?RasterDimensions.Read(f):null;double w=size?.W??1920,h=size?.H??1080,by=Math.Min(1,Math.Min(1440/w,810/h));w=Math.Max(32,w*by);h=Math.Max(32,h*by);
   made.Add(new Element(Guid.NewGuid(),picture?ShapeType.Image:ShapeType.Video,f,at.X-w/2+made.Count*32,at.Y-h/2+made.Count*32,w,h));
  }
  if(made.Count==0)throw new InvalidDataException(stageMode?"Only pictures can go here.":"Only pictures and videos can go on a slide.");CommitWords();CommitFields();AddAll(made.ToArray());info.Text=made.Count==1?"Added.":$"Added {made.Count} files.";
 }
 void Arrange(Action<HashSet<Guid>> run){if(picks.Count==0)throw new InvalidOperationException("Choose an object first.");CommitWords();CommitFields();run(Ids);Refresh();}
 internal void AlignPicks(ObjectPlacementMode mode)=>Arrange(ids=>{var units=Chosen(author.Current).Select(e=>e.ObjectGroup??e.Id).Distinct().Count();bool gap=mode is ObjectPlacementMode.HorizontalGap or ObjectPlacementMode.VerticalGap;if(gap&&units<3)throw new InvalidOperationException("Choose three or more objects to space them evenly.");author.Commit(ObjectPlacement.Apply(author.Current,ids,mode,units==1));info.Text=units==1?"Lined up with the slide.":gap?"Spaced evenly.":"Lined up with each other.";});
 internal void Stack(int way)=>Arrange(ids=>{
  var all=author.Current.Elements;int low=Array.FindIndex(all,e=>ids.Contains(e.Id)),high=Array.FindLastIndex(all,e=>ids.Contains(e.Id));
  // One step passes the next object, and a group counts as one object.
  int up(int i){if(i>=all.Length)return all.Length;var g=all[i].ObjectGroup;return g==null?i+1:Array.FindLastIndex(all,e=>e.ObjectGroup==g)+1;}int down(int i){if(i<=0)return 0;var g=all[i-1].ObjectGroup;return g==null?i-1:Array.FindIndex(all,e=>e.ObjectGroup==g);}
  author.Commit(CanvasEdits.Restack(author.Current,ids,way switch{2=>all.Length,1=>up(high+1),-1=>down(low),_=>0}));
 });
 internal void MarkPicks(string operation){if(picks.Count==0)throw new InvalidOperationException("Choose an object first.");CommitWords();CommitFields();var first=selected;author.Commit(ObjectGroups.Mark(author.Current,picks,operation));Refresh();}
 void CopyLook(){if(selected is Guid id){CommitFields();copiedLook=author.Get(id);info.Text="Look copied.";}}
 void PasteLook()=>Arrange(ids=>{if(copiedLook is not Element look)throw new InvalidOperationException("Copy the look of an object first.");author.Commit(author.Current with{Elements=author.Current.Elements.Select(e=>ids.Contains(e.Id)&&!e.Locked?CanvasEdits.Paint(look,e):e).ToArray()});});
 void FillObjectMenu(ContextMenu menu){
  menu.Items.Clear();void add(string text,Action run,string key="",bool on=true){var i=new MenuItem{Header=Ui.T(text),InputGestureText=key,IsEnabled=on};System.Windows.Automation.AutomationProperties.SetName(i,text);i.Click+=(_,_)=>Guarded(run);menu.Items.Add(i);}void line()=>menu.Items.Add(new Separator());
  var chosen=Chosen(author.Current);bool any=chosen.Length>0,locked=chosen.Any(e=>e.Locked),free=any&&!locked,grouped=chosen.Any(e=>e.ObjectGroup!=null);
  if(chosen is [{Type:ShapeType.Text,Locked:false} words]){add("Edit words",()=>BeginWords(words.Id,true),"Enter");line();}if(chosen is [{Type:ShapeType.Image,Locked:false}]){add("Crop and flip image…",()=>FrameImage());line();}
  add("Cut",()=>{CopyPicks();DeleteSelected();},"Ctrl+X",free);add("Copy",CopyPicks,"Ctrl+C",any);add("Paste",Paste,"Ctrl+V");add("Duplicate",DuplicateSelected,"Ctrl+D",free);add("Delete",DeleteSelected,"Delete",free);line();
  add("Copy look",CopyLook,"Ctrl+Shift+C",any);add("Paste look",PasteLook,"Ctrl+Shift+V",free&&copiedLook!=null);line();
  add("Bring to front",()=>Stack(2),"Ctrl+Shift+]",free);add("Bring forward",()=>Stack(1),"Ctrl+]",free);add("Send backward",()=>Stack(-1),"Ctrl+[",free);add("Send to back",()=>Stack(-2),"Ctrl+Shift+[",free);line();
  add("Group",()=>MarkPicks("Group"),"Ctrl+G",free&&chosen.Length>1);add("Ungroup",()=>MarkPicks("Ungroup"),"Ctrl+Shift+G",free&&grouped);add(locked?"Unlock":"Lock",()=>MarkPicks(locked?"Unlock":"Lock"),"Ctrl+L",any);add("Hide",()=>Show_(picks.ToArray(),false),"",any);line();add("Exact spacing and offsets…",()=>ArrangeObjects(),"",author.Current.Elements.Length>0);
 }
 void Show_(Guid[] ids,bool on){CommitWords();CommitFields();author.Commit(author.Current with{Elements=author.Current.Elements.Select(e=>ids.Contains(e.Id)?e with{Hidden=!on}:e).ToArray()});Refresh();info.Text=on?"Object visible.":"Object hidden from all screens.";}
 // ---- What is drawn over the slide ---------------------------------------------------------
 sealed class Marks(VisualEditor ed):DrawnElement{
  static readonly Brush Pink=Ui.C("#FF4D8D"),Wash=Ui.C("#222F6FEB");static readonly Typeface Face=new(Ui.Face,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
  protected override void OnRender(DrawingContext d){
   double px=1/ed.Scale;var scene=ed.ghost??ed.author.Current;Pen pen(Brush b,double w)=>new(b,w*px);
   if(ed.gridOn){var g=pen(Ui.C("#33FFFFFF"),.5);for(int x=64;x<1920;x+=64)d.DrawLine(g,new(x,0),new(x,1080));for(int y=64;y<1080;y+=64)d.DrawLine(g,new(0,y),new(1920,y));}
   if(ed.safeOn){var s=pen(Ui.C("#B0FFD479"),1);s.DashStyle=DashStyles.Dash;d.DrawRectangle(null,s,new Rect(96,54,1728,972));d.DrawRectangle(null,s,new Rect(192,108,1536,864));d.DrawLine(s,new(960,0),new(960,1080));d.DrawLine(s,new(0,540),new(1920,540));}
   void outline(Element e,Pen p){d.PushTransform(new RotateTransform(e.Rotation,e.X+e.W/2,e.Y+e.H/2));d.DrawRectangle(null,p,new Rect(e.X,e.Y,e.W,e.H));d.Pop();}
   if(ed.hold==Hold.None&&ed.hover is Guid over&&!ed.picks.Contains(over)&&scene.Elements.FirstOrDefault(e=>e.Id==over) is Element h)outline(h,pen(Ui.Sky,1));
   foreach(var e in scene.Elements)if(e.Type==ShapeType.Text&&e.Binding=="None"&&e.Value.Trim()==""&&!e.Hidden&&ed.NotTyped(e)){var dash=pen(Ui.C("#80A4ABB7"),1);dash.DashStyle=DashStyles.Dash;outline(e,dash);if(e.W>190*px&&e.H>24*px)Label(d,Ui.T("Double-click to type"),new(e.X+e.W/2,e.Y+e.H/2),Ui.C("#90343A44"),px);}
   var chosen=ed.Chosen(scene);foreach(var e in chosen)outline(e,pen(e.Locked?Ui.C("#E9BE5B"):Ui.Sky,chosen.Length>1?1:1.6));
   if(chosen.Length>1){var b=CanvasEdits.Around(chosen);d.DrawRectangle(null,pen(Ui.Sky,1.6),new Rect(b.Left,b.Top,b.Width,b.Height));}
   foreach(var g in ed.guides){d.DrawLine(pen(Pink,1.2),new(g.X1,g.Y1),new(g.X2,g.Y2));if(g.Gap>0)Label(d,$"{g.Gap:0}",new((g.X1+g.X2)/2,(g.Y1+g.Y2)/2),Pink,px);}
   if(ed.hold==Hold.None||!ed.moved){var spots=ed.Handles(scene).ToArray();foreach(var (x,y,at) in spots){
    if(x==9){var top=spots.FirstOrDefault(s=>s.X==0&&s.Y==-1);if(top!=default)d.DrawLine(pen(Ui.Sky,1.2),top.At,at);d.DrawEllipse(Brushes.White,pen(Ui.Blue,1.6),at,5.5*px,5.5*px);}
    else if(x!=0&&y!=0)d.DrawEllipse(Brushes.White,pen(Ui.Blue,1.6),at,5*px,5*px);else{double turn=chosen.Length==1?chosen[0].Rotation:0;d.PushTransform(new RotateTransform(turn,at.X,at.Y));double w=y==0?6:16,t=y==0?16:6;d.DrawRoundedRectangle(Brushes.White,pen(Ui.Blue,1.4),new Rect(at.X-w/2*px,at.Y-t/2*px,w*px,t*px),3*px,3*px);d.Pop();}
   }}
   if(ed.hold==Hold.Band&&ed.moved)d.DrawRectangle(Wash,pen(Ui.Sky,1),ed.band);
   if(ed.tag!=null&&chosen.Length>0){var b=CanvasEdits.Around(chosen);Label(d,ed.tag,new(b.Left+b.Width/2,Math.Min(1080-14*px,b.Bottom+20*px)),Ui.Blue,px);}
  }
  static void Label(DrawingContext d,string text,Point at,Brush fill,double px){var t=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,11.5*px,Brushes.White,1);d.DrawRoundedRectangle(fill,null,new Rect(at.X-t.Width/2-7*px,at.Y-t.Height/2-3*px,t.Width+14*px,t.Height+6*px),5*px,5*px);d.DrawText(t,new Point(at.X-t.Width/2,at.Y-t.Height/2));}
 }
}
