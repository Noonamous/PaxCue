using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using Studio.Core;
namespace PresenterStudio;
public sealed partial class Surface:DrawnElement {
 public MediaBus? Bus{get;set;}public Func<BitmapSource?>? LiveFrame{get;set;} public double SafeMargin{get;set;} public int OutputRotation{get;set;} public bool TestPattern{get;set;} public string TestLabel{get;set;}=""; public string OutputStyle{get;set;}="Program";public OutputCalibration? Calibration{get;set;} readonly bool stage; Snapshot? snapshot;Scene? preview; Plane? routeMask; readonly Dictionary<string,BitmapImage?> images=new();
 readonly Func<double> clock;readonly DispatcherTimer animation=new(){Interval=TimeSpan.FromMilliseconds(16)};readonly DispatcherTimer sceneMotion=new(){Interval=TimeSpan.FromMilliseconds(30)};readonly Dictionary<Plane,double> born=new();Plane? oldLookMask;double lookStart,lookLength;Scene? outgoing;double outgoingBorn=double.NegativeInfinity;double animationStart,animationDuration;Snapshot? outgoingState;readonly Dictionary<Plane,(Scene Scene,double Born,double At,Snapshot Source)> leaving=new();static bool Leaves(Element e)=>e.Exit!="None"&&e.Type!=ShapeType.Video;TransitionKind motion;
 public bool IsStage=>stage;public bool Checker{get;set;}
 public Surface(bool stage=false,Func<double>? time=null){this.stage=stage;steady=time!=null;clock=time??(()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency);ClipToBounds=true;animation.Tick+=(_,_)=>{if(Progress>=1)CancelTransition();InvalidateVisual();};sceneMotion.Tick+=(_,_)=>{if(!HasMotion())sceneMotion.Stop();InvalidateVisual();};Unloaded+=(_,_)=>{CancelTransition();sceneMotion.Stop();};}
 double Progress=>animationDuration<=0?1:Math.Clamp((clock()-animationStart)/animationDuration,0,1);
 void CancelTransition(){animation.Stop();outgoing=null;outgoingState=null;outgoingSong=null;animationDuration=0;}public void StopRenderingTimers(){CancelTransition();sceneMotion.Stop();leaving.Clear();oldLookMask=null;routeMask=null;snapshot=null;preview=null;Bus=null;LiveFrame=null;}
 public void Draw(Snapshot s,Plane? route=null){
  var old=snapshot;NoteBuild(old,s);
  if(stage||route!=null||old==null||old.AudienceBlack||s.AudienceBlack)oldLookMask=null;
  else{
   if(old.LookMask!=s.LookMask){oldLookMask=s.LookSeconds>0?old.LookMask:null;lookStart=clock();lookLength=s.LookSeconds;}
   // A simultaneous cue and look change must never fade *new* content out on
   // a destination that just hid that layer. Only unchanged pictures fade out.
   if(oldLookMask is Plane previous){
    foreach(var p in Engine.DrawOrder)if((previous&p)!=0&&(s.LookMask&p)==0&&
     (!s.Layers.TryGetValue(p,out var layer)||!ReferenceEquals(layer,old.Layers.GetValueOrDefault(p))||
      p==Plane.Slide&&(s.BuildStep!=old.BuildStep||s.TakeSerial!=old.TakeSerial)||layer.Elements.Any(e=>e.Show!=null)))previous&=~p;
    oldLookMask=previous;
   }
  }
  var before=old?.Layers.GetValueOrDefault(Plane.Slide);var after=s.Layers.GetValueOrDefault(Plane.Slide);
  if(stage||s.AudienceBlack||after==null||((route??s.LookMask)&Plane.Slide)==0)CancelTransition();
  else if(old!=null&&s.TakeSerial!=old.TakeSerial){
   CancelTransition();
   if(s.Transition!=TransitionKind.Cut&&s.TransitionSeconds>0&&before!=null&&!old.AudienceBlack&&(((route??old.LookMask)&Plane.Slide)!=0)&&!before.Elements.Any(e=>e.Type==ShapeType.Video)&&!after.Elements.Any(e=>e.Type==ShapeType.Video)){
    outgoing=before.Elements.Any(e=>Leaves(e)||e.Show!=null)?before with{Elements=before.Elements.Where(e=>!Leaves(e)&&Shows(e,old)).ToArray()}:before;
    outgoingState=old;outgoingBorn=born.GetValueOrDefault(Plane.Slide,double.NegativeInfinity);outgoingStep=old.BuildStep;outgoingSong=old.Current;animationStart=clock();animationDuration=s.TransitionSeconds;motion=s.Transition;animation.Start();
   }
  }
  if(stage||s.AudienceBlack||old==null||old.AudienceBlack)leaving.Clear();
  else{
   if(leaving.Count>0)foreach(var p in Engine.DrawOrder)if(((route??s.LookMask)&p)==0||leaving.TryGetValue(p,out var prior)&&prior.Scene.Elements.All(e=>clock()-prior.At>=e.ExitSeconds))leaving.Remove(p);
   foreach(var (p,scene) in old.Layers)if(!ReferenceEquals(s.Layers.GetValueOrDefault(p),scene)&&((route??old.LookMask)&(route??s.LookMask)&p)!=0){
    leaving.Remove(p);if(!scene.Elements.Any(Leaves))continue;
    var stay=p==Plane.Slide&&s.TakeSerial!=old.TakeSerial?null:s.Layers.GetValueOrDefault(p)?.Elements.Select(e=>e.Id).ToHashSet();
    var gone=scene.Elements.Where(e=>Leaves(e)&&!e.Hidden&&Shows(e,old)&&stay?.Contains(e.Id)!=true&&(p!=Plane.Slide||Builds.Shown(scene,e,old.BuildStep)>0)).ToArray();
    if(gone.Length>0)leaving[p]=(new Scene(scene.Name,gone),born.GetValueOrDefault(p,double.NegativeInfinity),clock(),old);
   }
  }
  // A corrected slide keeps its age. Its words must not fade or fly in again.
  if(old==null||s.ReviseSerial==old.ReviseSerial)foreach(var p in s.Layers.Keys)if(old==null||!ReferenceEquals(old.Layers.GetValueOrDefault(p),s.Layers[p]))born[p]=clock();
  snapshot=s;preview=null;routeMask=route;sceneMotion.Interval=TimeSpan.FromMilliseconds(s.Layers.Values.Any(l=>l.Elements.Any(e=>Motions.Find(e.Animation)!=null||e.Loop!="None"))||leaving.Count>0?16:s.Layers.Values.Any(l=>l.BackgroundEffect?.Animated==true||l.Elements.Any(e=>e.Type is ShapeType.Web or ShapeType.Video||e.Animation!="None"))?30:200);if(HasMotion())sceneMotion.Start();else sceneMotion.Stop();InvalidateVisual();
 }
 double Age(Plane p)=>born.TryGetValue(p,out var t)?Math.Max(0,clock()-t):double.PositiveInfinity;
 bool HasMotion()=>alive&&preview?.BackgroundEffect?.Living?.Design.Hold==false||!stage&&snapshot!=null&&!snapshot.AudienceBlack&&(oldLookMask.HasValue&&clock()-lookStart<lookLength||leaving.Values.Any(x=>x.Scene.Elements.Any(e=>clock()-x.At<e.ExitSeconds))||snapshot.Layers.Any(pair=>pair.Value.BackgroundEffect?.Animated==true||pair.Value.Elements.Any(e=>e.Type==ShapeType.Web||e.Loop!="None"||e.Animation=="Scroll"||e.Show!=null||MessageFields.Ticks(e)||e.Animation!="None"&&(pair.Key==Plane.Slide?BuildAge(pair.Value,e,Age(pair.Key)):Age(pair.Key))<e.AnimationSeconds)));
 public void Preview(Scene s){CancelTransition();sceneMotion.Stop();preview=s;snapshot=null;Wake();InvalidateVisual();}
 static Brush BrushOf(string? hex){try{return (Brush)new BrushConverter().ConvertFromString(hex??"#00000000")!;}catch{return Brushes.Transparent;}}
 static void Text(DrawingContext d,string value,Rect bounds,double size,Brush ink,string align="Center",bool centerY=true,string font="Segoe UI",bool bold=false,bool italic=false,Decoration? decoration=null,TextStyleSpan[]? spans=null,string reading="Auto",Action<Geometry>? fill=null,int visible=int.MaxValue){
  if(string.IsNullOrEmpty(value)||visible<=0)return;var style=decoration??new Decoration();
  var (t,fitted,origin)=Layout(value,bounds,size,ink,align,centerY,font,bold,italic,style,spans,reading);if(visible<value.Length){double wide=t.MaxTextWidth;t=Format(value[..visible],fitted,size,ink,align,font,bold,italic,style,spans,0,RightToLeft(value,reading));t.MaxTextWidth=wide;}d.PushClip(new RectangleGeometry(bounds));if(fill!=null)fill(t.BuildGeometry(origin));else Ink(d,t,origin,ink,style,spans is {Length:>0});d.Pop();
 }
 static void Ink(DrawingContext d,FormattedText t,Point origin,Brush ink,Decoration style,bool hasRuns){
  if(style.ShadowColor!=null||style.OutlineColor!=null&&style.OutlineWidth>0){
   var g=t.BuildGeometry(origin);ShadowGeometry(d,g,style);
   Pen? pen=style.OutlineColor!=null&&style.OutlineWidth>0?new Pen(BrushOf(style.OutlineColor),style.OutlineWidth):null;
   if(hasRuns){if(pen!=null)d.DrawGeometry(null,pen,g);d.DrawText(t,origin);}else d.DrawGeometry(ink,pen,g);
  }else d.DrawText(t,origin);
 }
 static (FormattedText Text,double Size,Point Origin) Layout(string value,Rect bounds,double size,Brush ink,string align,bool centerY,string font,bool bold,bool italic,Decoration style,TextStyleSpan[]? spans,string reading="Auto"){
  bool rtl=RightToLeft(value,reading);double baseSize=size;var t=Format(value,size,baseSize,ink,align,font,bold,italic,style,spans,0,rtl);t.MaxTextWidth=Math.Max(1,bounds.Width);
  while(style.AutoFit&&t.Height>bounds.Height&&size>10){size*=.88;t.SetFontSize(size);Runs(t,value,size,baseSize,style,spans,0);if(style.LineSpacing>0)t.LineHeight=size*style.LineSpacing;}
  return (t,size,new Point(bounds.X,bounds.Y+(style.Vertical=="Top"||!centerY?0:style.Vertical=="Bottom"?Math.Max(0,bounds.Height-t.Height):Math.Max(0,(bounds.Height-t.Height)/2))));
 }
 // offset is where this piece starts inside the full text the spans were written for.
 /// <summary>The size these words end up at once they are made to fit their box.</summary>
 /// <summary>Where each line of words really stands on the slide, before the object is turned. Empty lines keep a sliver at their place.</summary>
 internal static Rect[] LineBoxes(Element raw){
  var e=Shape(raw);var box=new Rect(e.X,e.Y,e.W,e.H);var text=e.Value.Replace("\r\n","\n");if(text.Length==0)return[box];var (t,size,origin)=Layout(text,box,e.Size,Brushes.White,e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration??new Decoration(),text==e.Value?e.TextStyles:RichText.Remap(e.Value,text,e.TextStyles),e.Reading);
  var all=new List<Rect>();double y=origin.Y;foreach(var (start,length) in WallEdits.Lines(text)){Rect r;if(length>0&&t.BuildHighlightGeometry(origin,start,length) is Geometry g&&!g.Bounds.IsEmpty)r=g.Bounds;else r=new Rect(e.X+e.W/2-4,y,8,size*1.2);all.Add(r);y=r.Bottom;}
  return all.ToArray();
 }
 internal static double FittedSize(Element e)=>e.Value.Length==0?e.Size:Layout(e.Value,new Rect(e.X,e.Y,e.W,e.H),e.Size,Brushes.White,e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration??new Decoration(),e.TextStyles,e.Reading).Size;
 static FormattedText Format(string value,double size,double baseSize,Brush ink,string align,string font,bool bold,bool italic,Decoration style,TextStyleSpan[]? spans,int offset=0,bool rtl=false){
  var t=new FormattedText(value,CultureInfo.CurrentUICulture,rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight,new Typeface(new FontFamily(string.IsNullOrWhiteSpace(font)?"Segoe UI":font),italic?FontStyles.Italic:FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),size,ink,1.0){
   TextAlignment=align==(rtl?"Right":"Left")?TextAlignment.Left:align==(rtl?"Left":"Right")?TextAlignment.Right:TextAlignment.Center,Trimming=TextTrimming.None};
  if(style.LineSpacing>0)t.LineHeight=size*style.LineSpacing;
  if(style.Underline||style.Strike){var lines=new TextDecorationCollection();if(style.Underline)lines.Add(TextDecorations.Underline[0]);if(style.Strike)lines.Add(TextDecorations.Strikethrough[0]);t.SetTextDecorations(lines);}
  Runs(t,value,size,baseSize,style,spans,offset);return t;
 }
 /// <summary>Follows the first letter with a direction, the way documents and phones do, unless the slide says otherwise.</summary>
 internal static bool RightToLeft(string text,string reading="Auto"){
  if(reading!="Auto")return reading=="Right to left";
  foreach(var c in text){if(c is >='\u0590' and <='\u08FF' or >='\uFB1D' and <='\uFDFF' or >='\uFE70' and <='\uFEFC')return !char.IsDigit(c);if(char.IsLetter(c))return false;}return false;
 }
 static void Runs(FormattedText t,string value,double size,double baseSize,Decoration style,TextStyleSpan[]? spans,int offset){
  foreach(var span in spans??[]){
   int start=Math.Max(0,span.Start-offset),length=Math.Min(span.Start+span.Length-offset,value.Length)-start;if(length<=0||!RichText.Boundary(value,start)||!RichText.Boundary(value,start+length))continue;var run=span.Style;
   if(run.Font!=null)t.SetFontFamily(new FontFamily(run.Font),start,length);
   if(run.Size is double runSize)t.SetFontSize(Math.Max(1,runSize*size/baseSize),start,length);
   if(run.Bold is bool b)t.SetFontWeight(b?FontWeights.Bold:FontWeights.Normal,start,length);
   if(run.Italic is bool i)t.SetFontStyle(i?FontStyles.Italic:FontStyles.Normal,start,length);
   if(run.Color!=null)t.SetForegroundBrush(BrushOf(run.Color),start,length);
   if(run.Underline.HasValue||run.Strike.HasValue){var lines=new TextDecorationCollection();if(run.Underline??style.Underline)lines.Add(TextDecorations.Underline[0]);if(run.Strike??style.Strike)lines.Add(TextDecorations.Strikethrough[0]);t.SetTextDecorations(lines,start,length);}
  }
 }
 static void ShadowGeometry(DrawingContext d,Geometry shape,Decoration style){
  if(style.ShadowColor==null)return;var shade=BrushOf(style.ShadowColor);
  if(style.ShadowSoftness>0){const int samples=8;d.PushOpacity(.17);for(int i=0;i<samples;i++){double a=i*Math.PI*2/samples;d.PushTransform(new TranslateTransform(style.ShadowX+Math.Cos(a)*style.ShadowSoftness*.5,style.ShadowY+Math.Sin(a)*style.ShadowSoftness*.5));d.DrawGeometry(shade,null,shape);d.Pop();}d.Pop();}
  d.PushTransform(new TranslateTransform(style.ShadowX,style.ShadowY));d.DrawGeometry(shade,null,shape);d.Pop();
 }
 // Pictures just read are shared, so holding one over many slides reads the file once.
 static readonly Dictionary<string,(DateTime Written,BitmapImage Picture)> decoded=new(StringComparer.OrdinalIgnoreCase);
 BitmapImage? GetImage(string path){
  if(images.TryGetValue(path,out var known))return known;
  try{
   var written=File.GetLastWriteTimeUtc(path);lock(decoded)if(decoded.TryGetValue(path,out var other)&&other.Written==written){if(images.Count>=24)images.Clear();return images[path]=other.Picture;}
   if(new FileInfo(path).Length>100_000_000)return null;
   var dimensions=RasterDimensions.Read(path);if(!dimensions.HasValue||dimensions.Value.W>16384||dimensions.Value.H>16384||(long)dimensions.Value.W*dimensions.Value.H>64_000_000)return null;
   var b=new BitmapImage();b.BeginInit();b.UriSource=new Uri(path);b.CacheOption=BitmapCacheOption.OnLoad;if(dimensions.Value.W>=dimensions.Value.H&&dimensions.Value.W>1920)b.DecodePixelWidth=1920;else if(dimensions.Value.H>1920)b.DecodePixelHeight=1920;b.EndInit();b.Freeze();
   if(images.Count>=24)images.Clear();images[path]=b;lock(decoded){if(decoded.Count>=12)decoded.Clear();decoded[path]=(written,b);}return b;
  }catch{images[path]=null;return null;}
 }
 internal static Rect Fit(Rect r,double w,double h,string mode){if(mode=="Stretch")return r;var factor=mode=="Fill"?Math.Max(r.Width/w,r.Height/h):Math.Min(r.Width/w,r.Height/h);return new Rect(r.X+(r.Width-w*factor)/2,r.Y+(r.Height-h*factor)/2,w*factor,h*factor);}
 static Geometry Graphic(Element e,Rect r,Decoration style){
  if(e.Type==ShapeType.Rectangle)return new RectangleGeometry(r,style.CornerRadius,style.CornerRadius);
  if(e.Type==ShapeType.Ellipse)return new EllipseGeometry(r);
  if(e.Type==ShapeType.Path){
   var drawn=new StreamGeometry();var steps=PathShape.Parse(e.Value);bool filled=steps.Any(s=>s.Verb==PathVerb.Close);Point to(double x,double y)=>new(r.X+r.Width*x,r.Y+r.Height*y);
   using(var ctx=drawn.Open())for(int i=0;i<steps.Length;i++){var s=steps[i];if(s.Verb==PathVerb.Move){int end=Array.FindIndex(steps,i+1,x=>x.Verb is PathVerb.Move or PathVerb.Close);ctx.BeginFigure(to(s.X,s.Y),filled,end>=0&&steps[end].Verb==PathVerb.Close);}else if(s.Verb==PathVerb.Line)ctx.LineTo(to(s.X,s.Y),true,true);else if(s.Verb==PathVerb.Curve)ctx.BezierTo(to(s.X1,s.Y1),to(s.X2,s.Y2),to(s.X,s.Y),true,true);}
   drawn.Freeze();return drawn;
  }
  var points=GraphicShapes.Polygon(e.Type);var geo=new StreamGeometry();
  if(points.Length>0){using(var ctx=geo.Open()){Point p((double X,double Y) u)=>new(r.X+r.Width*u.X,r.Y+r.Height*u.Y);ctx.BeginFigure(p(points[0]),true,true);ctx.PolyLineTo(points.Skip(1).Select(p).ToArray(),true,false);}geo.Freeze();}
  return geo;
 }
 static Brush Fill(Element e){if(e.GradientEnd!=null&&BrushOf(e.Color) is SolidColorBrush a&&BrushOf(e.GradientEnd) is SolidColorBrush b)return Shade.Line(a.Color,b.Color,45);return BrushOf(e.Color);}
 static double Amount(Element e)=>e.EffectAmount>0?e.EffectAmount:.6;static readonly EntranceMotion Still_=new("Still","",MotionUnit.Letter,MotionEffect.Fade);
 void SceneDraw(DrawingContext d,Scene s,Snapshot? bind=null,double age=double.PositiveInfinity,double leave=-1,int step=int.MaxValue,Scene? buildOrder=null){
    var area=new Rect(0,0,1920,1080);var bg=BrushOf(s.Background);var effect=s.BackgroundEffect;
  if(effect?.Living is LivingUse use)d.DrawImage(Living(s,use,bind),area);
  else if(effect?.EndColor!=null&&bg is SolidColorBrush start&&BrushOf(effect.EndColor) is SolidColorBrush end){
   var (angle,stop)=effect.At(age);var gradient=Shade.Line(start.Color,end.Color,angle);gradient.GradientStops[1].Offset=stop;d.DrawRectangle(gradient,null,area);
  }else d.DrawRectangle(bg,null,area);
  if(effect?.Vignette>0){var shading=Shade.Edges(Color.FromArgb((byte)Math.Round(effect.Vignette*255),0,0,0));d.DrawRectangle(shading,null,area);}
  double slideAge=age;foreach(var each in s.Elements){
   int lines=step==int.MaxValue?int.MaxValue:Builds.Shown(buildOrder??s,each,step);if(lines==0||each.Hidden||!Shows(each,bind))continue;age=step==int.MaxValue?slideAge:BuildAge(buildOrder??s,each,slideAge);var e=Shape(each);if(e.Binding=="Named timer"&&(bind?.NamedTimerStates??[]).FirstOrDefault(t=>t.Id==e.TimerId)?.Alert(DateTimeOffset.UtcNow) is string warning)e=e with{Color=warning,GradientEnd=null};
   if(leave>=e.ExitSeconds)continue;var r=new Rect(e.X,e.Y,e.W,e.H);var progress=leave>=0?1-leave/e.ExitSeconds:Math.Clamp(age/e.AnimationSeconds,0,1);var entrance=leave>=0?Motions.FindExit(e.Exit):progress<1?Motions.Find(e.Animation):null;var loop=Motions.Loop(e.Loop,age,e.LoopSeconds);string moving=leave>=0?"None":e.Animation;bool whole=entrance!=null&&(entrance.Unit==MotionUnit.Whole||e.Type!=ShapeType.Text);var arrive=whole?Motions.At(entrance!.Effect,progress,140):(X:0d,Y:0d,Scale:1d,Opacity:1d);d.PushOpacity(e.Opacity*loop.Opacity*(moving=="Fade in"?progress:arrive.Opacity));if(e.Loop!="None"){var sway=Matrix.Identity;sway.ScaleAt(loop.Scale,loop.Scale,r.X+r.Width/2,r.Y+r.Height/2);sway.RotateAt(loop.Angle,r.X+r.Width/2,r.Y+r.Height/2);sway.Translate(0,loop.Y);d.PushTransform(new MatrixTransform(sway));}d.PushTransform(new RotateTransform(e.Rotation,r.X+r.Width/2,r.Y+r.Height/2));if(whole)d.PushTransform(Shift(arrive,r));double soft=e.Decoration?.SoftEdge??0;if(soft>0){d.PushOpacityMask(Edge(r,soft,true));d.PushOpacityMask(Edge(r,soft,false));}
   switch(e.Type){
    case ShapeType.Text when ChartStage.Drawn(e.Binding):if(stage||preview!=null)d.DrawDrawing(Chart(e,bind));break;
    case ShapeType.Text:
     var value=!stage&&e.Binding!="None"&&!Public.Contains(e.Binding)?"":ResolveValue(e,bind);if(e.Binding!="None")value=TextShape.Of(e,value).Text;int visible=lines==int.MaxValue?int.MaxValue:Builds.First(value,lines).Length;
     // Tickers and special text fills bypass the normal clipped text path.
     if(visible!=int.MaxValue&&(e.Loop=="Ticker"||e.TextFill!="Color"||moving is "Slide up" or "Scroll"))value=value[..visible];
     if(e.Loop=="Ticker"){Ticker(d,e,value,r,age);break;}
     if(moving=="Typewriter"&&progress<1){var positions=System.Globalization.StringInfo.ParseCombiningCharacters(value);int total=(int)Math.Floor(positions.Length*progress);value=total>=positions.Length?value:total<=0?"":value[..positions[total]];}
     if(entrance!=null&&!whole&&visible==int.MaxValue&&DrawPieces(d,e,value,r,entrance,progress))break;if((e.Decoration?.Tracking??0)!=0&&visible==int.MaxValue&&!string.IsNullOrWhiteSpace(value)&&DrawPieces(d,e,value,r,Still_,1))break;
     if(e.TextFill is "Blur behind" or "Invert behind"){var back=Beneath(s,e.TextFill=="Invert behind");Text(d,value,r,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.TextStyles,e.Reading,g=>{var style=e.Decoration??new Decoration();ShadowGeometry(d,g,style);d.DrawGeometry(back,style.OutlineColor!=null&&style.OutlineWidth>0?new Pen(BrushOf(style.OutlineColor),style.OutlineWidth):null,g);});}
     else if(e.TextFill!="Color"){Action<Geometry> paint=e.TextFill=="Cut out"?g=>d.DrawGeometry(Fill(e),null,new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(r,e.Decoration?.CornerRadius??0,e.Decoration?.CornerRadius??0),g)):g=>{var style=e.Decoration??new Decoration();ShadowGeometry(d,g,style);Brush ink=GetImage(e.FillPath!) is BitmapImage picture?Shade.Picture(picture,area:r):Fill(e);d.DrawGeometry(ink,style.OutlineColor!=null&&style.OutlineWidth>0?new Pen(BrushOf(style.OutlineColor),style.OutlineWidth):null,g);};Text(d,value,r,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.TextStyles,e.Reading,paint);}
     else if(moving=="Slide up"&&progress<1){d.PushClip(new RectangleGeometry(r));d.PushTransform(new TranslateTransform(0,(1-progress)*Math.Min(160,r.Height)));Text(d,value,r,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.Binding=="None"?e.TextStyles:null,e.Reading);d.Pop();d.Pop();}
     else if(moving=="Scroll"&&double.IsFinite(age)){d.PushClip(new RectangleGeometry(r));var cycle=(age/e.AnimationSeconds)%1;var tall=new Rect(r.X,r.Y+r.Height*(1-2*cycle),r.Width,r.Height);Text(d,value,tall,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.Binding=="None"?e.TextStyles:null,e.Reading);d.Pop();}
     else if(!DrawStillText(d,e,value,visible))Text(d,value,r,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.Binding=="None"?e.TextStyles:null,e.Reading,null,visible);break;
    case ShapeType.SlideView:Picture(d,e,r,bind);break;
    case ShapeType.Rectangle:case ShapeType.Ellipse:case ShapeType.Triangle:case ShapeType.Diamond:case ShapeType.Arrow:case ShapeType.Star:case ShapeType.Path:var style=e.Decoration??new Decoration();var shape=Graphic(e,r,style);ShadowGeometry(d,shape,style);d.DrawGeometry(Fill(e),style.OutlineColor!=null&&style.OutlineWidth>0?new Pen(BrushOf(style.OutlineColor),style.OutlineWidth){LineJoin=e.Type==ShapeType.Path?PenLineJoin.Round:PenLineJoin.Miter,StartLineCap=e.Type==ShapeType.Path?PenLineCap.Round:PenLineCap.Flat,EndLineCap=e.Type==ShapeType.Path?PenLineCap.Round:PenLineCap.Flat}:null,shape);break;
    case ShapeType.Web:d.PushClip(new RectangleGeometry(r));if(WebPages.Shared.Frame(e.Value) is BitmapSource page)d.DrawImage(page,Fit(r,page.PixelWidth,page.PixelHeight,e.ScaleMode));else if(preview!=null){d.DrawRectangle(BrushOf("#FF24303C"),null,r);Text(d,"Web page\n"+WebAddress.Host(e.Value),r,Math.Min(64,r.Height/6),Brushes.White);}d.Pop();break;
    case ShapeType.LiveInput:if(LiveFrame?.Invoke() is BitmapSource live){if(composing>0)LiveComposed=true;d.PushClip(new RectangleGeometry(r));d.DrawImage(live,Fit(r,live.PixelWidth,live.PixelHeight,e.ScaleMode));d.Pop();}break;
    case ShapeType.Video: if(Bus?.Frame(e.Id) is MediaPlayer video){var w=video.NaturalVideoWidth;var h=video.NaturalVideoHeight;if(w>0&&h>0){var clip=Bus.Profile(e.Id);var treat=e.Effect??clip?.Effect;double strength=e.Effect!=null?Amount(e):clip?.EffectAmount??0;bool fh=e.FlipHorizontal^(clip?.FlipHorizontal??false),fv=e.FlipVertical^(clip?.FlipVertical??false);d.PushClip(new RectangleGeometry(r));d.PushOpacity(Bus.Fade(e.Id));if(fh||fv)d.PushTransform(Shade.Grow(fh?-1:1,fv?-1:1,r.X+r.Width/2,r.Y+r.Height/2));var at=Fit(r,w,h,e.ScaleMode);if(treat!=null&&MediaEffects.Pixels.Contains(treat)&&Still(video) is BitmapSource frame)d.DrawImage(Paint(frame,treat,strength),at);else d.DrawVideo(video,at);Over(d,treat,strength,at);if(fh||fv)d.Pop();d.Pop();d.Pop();}}else if(backing)VideoCard(d,e,r);break;
    case ShapeType.Image:
     if(GetImage(e.Value) is BitmapImage b){d.PushClip(new RectangleGeometry(r));d.PushTransform(Shade.Grow(e.FlipHorizontal?-1:1,e.FlipVertical?-1:1,r.X+r.Width/2,r.Y+r.Height/2));Rect framed;if(e.Crop is ImageCrop crop){var source=crop.SourceFrame(r.X,r.Y,r.Width,r.Height);framed=new Rect(source.X,source.Y,source.W,source.H);}else framed=Fit(r,b.PixelWidth,b.PixelHeight,e.ScaleMode);d.DrawImage(Treat(b,e.Effect,Amount(e)),framed);Over(d,e.Effect,Amount(e),framed);d.Pop();d.Pop();}break;
   }if(soft>0){d.Pop();d.Pop();}if(whole)d.Pop();if(e.Loop!="None")d.Pop();d.Pop();d.Pop();
  }
 }
 public static string ResolveValue(Element e,Snapshot? s){if(s==null)return e.Value;if(e.Binding=="None")return MessageFields.Now(e.Value,s,DateTimeOffset.UtcNow);return e.Binding switch{"Slide number"=>s.SlideCount>0?$"{s.SlideNumber} / {s.SlideCount}":"","Slides left"=>s.SlideCount>0?(s.SlideCount-s.SlideNumber).ToString():"","Video time left"=>Left(MediaLeft().Video),"Audio time left"=>Left(MediaLeft().Audio),"Next item"=>s.NextItem,var chart when ChartStage.Bindings.Contains(chart)=>ChartStage.Plain(s,chart),"Text file" or "RSS feed"=>TextFeeds.Shared.Get(e.Binding,e.Source??""),"Current text"=>Content(s.Layers.GetValueOrDefault(Plane.Slide)),"Next text"=>Content(s.Next?.Cue.Visual),"Current chords"=>ChordFormatter.Render(s.Layers.GetValueOrDefault(Plane.Slide)),"Next chords"=>ChordFormatter.Render(s.Next?.Cue.Visual),"Current numbers"=>ChordFormatter.Render(s.Layers.GetValueOrDefault(Plane.Slide),s.Current?.Key,ChordDisplay.Nashville),"Next numbers"=>ChordFormatter.Render(s.Next?.Cue.Visual,s.Next?.Key,ChordDisplay.Nashville),"Current Roman"=>ChordFormatter.Render(s.Layers.GetValueOrDefault(Plane.Slide),s.Current?.Key,ChordDisplay.Roman),"Next Roman"=>ChordFormatter.Render(s.Next?.Cue.Visual,s.Next?.Key,ChordDisplay.Roman),"Current chord-only"=>ChordFormatter.Render(s.Layers.GetValueOrDefault(Plane.Slide),lyrics:false),"Next chord-only"=>ChordFormatter.Render(s.Next?.Cue.Visual,lyrics:false),"Current number-only"=>ChordFormatter.Render(s.Layers.GetValueOrDefault(Plane.Slide),s.Current?.Key,ChordDisplay.Nashville,false),"Next number-only"=>ChordFormatter.Render(s.Next?.Cue.Visual,s.Next?.Key,ChordDisplay.Nashville,false),"Current key"=>s.Current?.Key??"","Next key"=>s.Next?.Key??"","Current group"=>s.Current?.Section??"","Next group"=>s.Next?.Section??"","Presentation"=>s.Current?.Title??"","Notes"=>s.Current?.Cue.Notes??"","Clock"=>DateTime.Now.ToString("h:mm tt"),"Timer"=>s.TimerDeadline is DateTimeOffset end?TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling((end-DateTimeOffset.UtcNow).TotalSeconds))).ToString(@"hh\:mm\:ss"):"","Named timer"=>(s.NamedTimerStates??[]).FirstOrDefault(t=>t.Id==e.TimerId)?.Format(DateTimeOffset.UtcNow)??"","Stage message"=>s.StageMessage,_=>e.Value};}
 static string Content(Scene? s)=>s==null?"":string.Join("\n",s.Elements.Where(e=>e.Type==ShapeType.Text&&!e.Hidden).Select(e=>e.Value));
 // Shows on slide thumbnails that the slide itself has no background, so media will be seen behind it.
 static readonly Brush CheckerBrush=MakeChecker();
 static Brush MakeChecker(){var g=new DrawingGroup();g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(14,14,15)),null,new RectangleGeometry(new Rect(0,0,2,2))));var light=new GeometryGroup();light.Children.Add(new RectangleGeometry(new Rect(0,0,1,1)));light.Children.Add(new RectangleGeometry(new Rect(1,1,1,1)));g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(27,27,29)),null,light));return Shade.Tiles(g,new Rect(0,0,120,120));}
 static void Pattern(DrawingContext d,string label){
  // The guided check: a line on the very edge, a circle that shows stretching, and which screen this is.
  if(label!=""){var line=BrushOf("#E8913A");d.DrawRectangle(BrushOf("#26262A"),null,new Rect(0,0,1920,1080));var bars=new[]{"#FFFFFF","#FFFF00","#00FFFF","#00FF00","#FF00FF","#FF0000","#0000FF"};for(int i=0;i<7;i++)d.DrawRectangle(BrushOf(bars[i]),null,new Rect(260+i*200,880,200,110));d.DrawRectangle(null,new Pen(line,14),new Rect(7,7,1906,1066));d.DrawEllipse(null,new Pen(Brushes.White,6),new Point(960,430),360,360);Text(d,label,new Rect(120,330,1680,200),130,Brushes.White);return;}
  var colors=new[]{"#FFFFFF","#FFFF00","#00FFFF","#00FF00","#FF00FF","#FF0000","#0000FF","#000000"};for(int i=0;i<8;i++)d.DrawRectangle(BrushOf(colors[i]),null,new Rect(i*240,0,240,760));d.DrawRectangle(Brushes.Gray,null,new Rect(0,760,1920,320));var pen=new Pen(Brushes.White,3);d.DrawRectangle(null,pen,new Rect(48,48,1824,984));d.DrawLine(pen,new Point(0,540),new Point(1920,540));d.DrawLine(pen,new Point(960,0),new Point(960,1080));Text(d,"PAXCUE • TEST PATTERN",new Rect(0,825,1920,185),60,Brushes.White);}
 static void DrawCalibration(DrawingContext d,OutputCalibration c){
  double l=c.MaskLeft*1920,t=c.MaskTop*1080,r=c.MaskRight*1920,b=c.MaskBottom*1080;
  void matte(double x,double y,double w,double h){if(w>0&&h>0)d.DrawRectangle(Brushes.Black,null,new Rect(x,y,w,h));}
  matte(0,0,l,1080);matte(1920-r,0,r,1080);matte(l,0,1920-l-r,t);matte(l,1080-b,1920-l-r,b);
  void feather(Rect rect,bool horiz,bool reverse){if(rect.Width<=0||rect.Height<=0)return;var transparentBlack=Color.FromArgb(0,0,0,0);var a=reverse?transparentBlack:Colors.Black;var z=reverse?Colors.Black:transparentBlack;var brush=Shade.Line(a,z,new Point(0,0),horiz?new Point(1,0):new Point(0,1));if(c.HasSpan){brush.GradientStops.Clear();for(int i=0;i<=24;i++)brush.GradientStops.Add(new(Color.FromArgb((byte)Math.Round(255*OutputCalibration.BlendShade(reverse?1-i/24d:i/24d)),0,0,0),i/24d));}d.DrawRectangle(brush,null,rect);}
  feather(new Rect(l,t,c.FeatherLeft*1920,1080-t-b),true,false);
  feather(new Rect(1920-r-c.FeatherRight*1920,t,c.FeatherRight*1920,1080-t-b),true,true);
  feather(new Rect(l,t,1920-l-r,c.FeatherTop*1080),false,false);
  feather(new Rect(l,1080-b-c.FeatherBottom*1080,1920-l-r,c.FeatherBottom*1080),false,true);
  if(c.Brightness<1){var dim=new SolidColorBrush(Color.FromArgb((byte)Math.Round((1-c.Brightness)*255),0,0,0));d.DrawRectangle(dim,null,new Rect(0,0,1920,1080));}
 }
 Plane drawing;Snapshot? drawingState;
 // The bitmap of a live input is changed in place, and what was drawn with it follows by itself. A copy of the picture made for key and fill, corrected colors, bent corners or letters does not.
 int composing;
 /// <summary>The live input is part of such a copy here, so each of its new pictures needs a new drawing.</summary>
 internal bool LiveComposed{get;private set;}
 /// <summary>How often this surface was drawn. For checks.</summary>
 internal int Drawings{get;private set;}
 // What is underneath these words right now, softened or reversed, as a brush for the letters.
 Brush Beneath(Scene own,bool invert){
  composing++;try{return Under(own,invert);}finally{composing--;}
 }
 Brush Under(Scene own,bool invert){
  int w=invert?640:64,h=invert?360:36;var v=new DrawingVisual();using(var dc=v.RenderOpen()){
   dc.PushTransform(new ScaleTransform(w/1920d,h/1080d));dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,1920,1080));
   if(drawingState is Snapshot s){var plane=drawing;var mask=routeMask??s.LookMask;foreach(var p in Engine.DrawOrder){if(p==plane)break;if((mask&p)!=0&&s.Layers.TryGetValue(p,out var layer)){drawing=p;SceneDraw(dc,layer,s,age:Age(p),step:p==Plane.Slide?s.BuildStep:int.MaxValue);}}drawing=plane;}
   dc.DrawRectangle(BrushOf(own.Background),null,new Rect(0,0,1920,1080));dc.Pop();
  }
  var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);b.Render(v);BitmapSource image=b;
  if(invert){var px=new byte[w*h*4];b.CopyPixels(px,w*4,0);for(int i=0;i<px.Length;i+=4){px[i]=(byte)(255-px[i]);px[i+1]=(byte)(255-px[i+1]);px[i+2]=(byte)(255-px[i+2]);px[i+3]=255;}image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,px,w*4);}
  return Shade.Picture(image,Stretch.Fill,new Rect(0,0,1920,1080),true);
 }
 void DrawAudienceLayers(DrawingContext d,Snapshot s){
  drawingState=s;if(s.ScreenMask is Scene cover)d.PushOpacityMask(MaskBrush(cover));
  Plane mask=routeMask??s.LookMask;double fade=oldLookMask.HasValue?Math.Clamp((clock()-lookStart)/lookLength,0,1):1;if(fade>=1)oldLookMask=null;
  foreach(var p in Engine.DrawOrder){drawing=p;bool on=(mask&p)!=0,was=oldLookMask.HasValue&&(oldLookMask.Value&p)!=0;double alpha=oldLookMask.HasValue?(on?(was?1:fade):(was?1-fade:0)):(on?1:0);if(alpha>0&&s.Layers.TryGetValue(p,out var layer)){d.PushOpacity(alpha);if(p==Plane.Slide)DrawSlide(d,layer,s);else SceneDraw(d,layer,s,age:Age(p));d.Pop();}if(alpha>0&&leaving.TryGetValue(p,out var gone)){double since=clock()-gone.At;if(gone.Scene.Elements.All(e=>since>=e.ExitSeconds))leaving.Remove(p);else{d.PushOpacity(alpha);SceneDraw(d,gone.Scene,gone.Source,since+(gone.At-gone.Born),since,p==Plane.Slide?gone.Source.BuildStep:int.MaxValue,gone.Source.Layers.GetValueOrDefault(p));d.Pop();}}}
  drawingState=null;if(s.Drawing is Scene pen&&(mask&Plane.Message)!=0)SceneDraw(d,pen);if(s.ScreenMask!=null)d.Pop();
 }
 // Text-only audiences get the same revealed lines and conditions as the room.
 // They never resolve a stage binding, a hidden box or the generated song credit.
 static IEnumerable<string> LyricLines(Scene slide,Snapshot live){
  foreach(var e in slide.Elements){
   if(e.Type!=ShapeType.Text||e.Binding!="None"||e.Id==live.Current?.CueId||e.Hidden||e.Opacity<=0||!Shows(e,live))continue;
   int lines=Builds.Shown(slide,e,live.BuildStep);if(lines<=0)continue;
   var words=Builds.First(ResolveValue(Shape(e),live),lines);
   if(!string.IsNullOrWhiteSpace(words))yield return words;
  }
 }
 void DrawSoftwareKeyFill(DrawingContext d,bool keyFill=true){
  composing++;try{ComposeSoftwareKeyFill(d,keyFill);}finally{composing--;}
 }
 void ComposeSoftwareKeyFill(DrawingContext d,bool keyFill){
  // Explicitly transparent offscreen canvas; do not include the ordinary black
  // monitor backing. Software outputs are separate unsynchronized display feeds.
  double scale=Math.Min(1,Math.Min(1920/this.ActualWidth,1080/this.ActualHeight));int w=Math.Max(1,(int)Math.Round(this.ActualWidth*scale)),h=Math.Max(1,(int)Math.Round(this.ActualHeight*scale));
  var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){
   if(!keyFill)dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));bool rotated=OutputRotation is 90 or 270;double ratio=Math.Min(w/(rotated?1080d:1920d),h/(rotated?1920d:1080d))*(1-2*Math.Clamp(SafeMargin,0,.2));
   dc.PushTransform(new TranslateTransform(w/2d,h/2d));dc.PushTransform(new RotateTransform(OutputRotation));dc.PushTransform(new ScaleTransform(ratio*(!keyFill&&Calibration?.FlipHorizontal==true?-1:1),ratio*(!keyFill&&Calibration?.FlipVertical==true?-1:1)));dc.PushTransform(new TranslateTransform(-960,-540));dc.PushClip(new RectangleGeometry(new Rect(0,0,1920,1080)));
   dc.PushTransform(Span);if(TestPattern)Pattern(dc,TestLabel);else if(preview is Scene scene){Backing(dc);SceneDraw(dc,scene);}else if(snapshot is Snapshot live&&!live.AudienceBlack)DrawAudienceLayers(dc,live);dc.Pop();if(!keyFill&&Calibration is OutputCalibration cal&&cal.Valid)DrawCalibration(dc,cal);
   dc.Pop();dc.Pop();dc.Pop();dc.Pop();dc.Pop();
  }
  var rendered=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);rendered.Render(visual);byte[] pixels=new byte[w*h*4];rendered.CopyPixels(pixels,w*4,0);if(keyFill)KeyFill.Convert(pixels,OutputStyle);else if(Calibration is OutputCalibration color)OutputColor.Convert(pixels,color);var output=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);output.Freeze();
  d.DrawImage(output,new Rect(0,0,this.ActualWidth,this.ActualHeight));
 }
 /// <summary>The window stays where it is but shows black, so a projector never drops its signal.</summary>
 public bool Off{get;set;}
 protected override void OnRender(DrawingContext d){
  base.OnRender(d);Drawings++;LiveComposed=false;if(Off){d.DrawRectangle(Brushes.Black,null,new Rect(0,0,this.ActualWidth,this.ActualHeight));return;}
  if(Calibration is not OutputCalibration{HasCorners:true,Valid:true} pin||this.ActualWidth<1||this.ActualHeight<1){Paint(d);return;}
  double scale=Math.Min(1,Math.Min(1920/this.ActualWidth,1920/this.ActualHeight));int w=Math.Max(1,(int)Math.Round(this.ActualWidth*scale)),h=Math.Max(1,(int)Math.Round(this.ActualHeight*scale));var flat=new DrawingVisual();composing++;try{using var dc=flat.RenderOpen();dc.PushTransform(new ScaleTransform(w/this.ActualWidth,h/this.ActualHeight));Paint(dc);dc.Pop();}finally{composing--;}
  var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);b.Render(flat);var px=new byte[w*h*4];b.CopyPixels(px,w*4,0);var bent=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,CornerPin.Warp(px,w,h,pin),w*4);bent.Freeze();d.DrawImage(bent,new Rect(0,0,this.ActualWidth,this.ActualHeight));
 }
 Transform Span=>Calibration is OutputCalibration{HasSpan:true,Valid:true} c?new MatrixTransform(new Matrix(1/c.SpanSize,0,0,1/c.SpanSize,-c.SpanX/c.SpanSize*1920,-c.SpanY/c.SpanSize*1080)):Transform.Identity;
 void Paint(DrawingContext d){
  d.DrawRectangle(!stage&&OutputStyle=="Green-key lyrics"&&!TestPattern?Brushes.Lime:Brushes.Black,null,new Rect(0,0,this.ActualWidth,this.ActualHeight));
  if(this.ActualWidth<1||this.ActualHeight<1)return;if(!stage&&!TestPattern&&OutputStyles.SeparateKeyFill(OutputStyle)){DrawSoftwareKeyFill(d);return;}if(!stage&&OutputStyle=="Program"&&Calibration?.HasColor==true){DrawSoftwareKeyFill(d,false);return;}
  var safe=Math.Clamp(SafeMargin,0,.2);var rotated=OutputRotation is 90 or 270;var ratio=Math.Min(this.ActualWidth/(rotated?1080:1920),this.ActualHeight/(rotated?1920:1080))*(1-2*safe);
  d.PushTransform(new TranslateTransform(this.ActualWidth/2,this.ActualHeight/2));d.PushTransform(new RotateTransform(OutputRotation));d.PushTransform(new ScaleTransform(ratio*(Calibration?.FlipHorizontal==true?-1:1),ratio*(Calibration?.FlipVertical==true?-1:1)));d.PushTransform(new TranslateTransform(-960,-540));d.PushClip(new RectangleGeometry(new Rect(0,0,1920,1080)));
  d.PushTransform(Span);if(TestPattern){Pattern(d,TestLabel);}else if(preview!=null){Backing(d);if(Checker&&behind==null&&preview.BackgroundEffect==null&&BrushOf(preview.Background) is SolidColorBrush{Color.A:0})d.DrawRectangle(CheckerBrush,null,new Rect(0,0,1920,1080));SceneDraw(d,preview);}
  else if(snapshot is Snapshot s){
   if(!stage&&OutputStyle!="Program"){
    var lyrics=s.Layers.GetValueOrDefault(Plane.Slide);var selectedMask=routeMask??s.LookMask;
    if(!s.AudienceBlack&&(selectedMask&Plane.Slide)!=0&&lyrics!=null){
     var words=string.Join("\n",LyricLines(lyrics,s));
     if(!string.IsNullOrWhiteSpace(words)){
      if(s.ScreenMask is Scene cover)d.PushOpacityMask(MaskBrush(cover));
      var area=new Rect(100,760,1720,260);
      if(OutputStyle=="Lyric banner")d.DrawRectangle(BrushOf("#CC151C28"),null,area);
      Text(d,words,new Rect(150,775,1620,230),62,Brushes.White,"Center",true,"Segoe UI",true,false);
      if(s.ScreenMask!=null)d.Pop();
     }
    }
   }else if(!stage&&!s.AudienceBlack){DrawAudienceLayers(d,s);}
   if(stage&&(s.StageScene??(ChartStage.Charted(s.StageLayout)?ChartScene(s.StageLayout):null)) is Scene custom){SceneDraw(d,custom,s);}else if(stage){
    var current=s.Layers.GetValueOrDefault(Plane.Slide);
    d.DrawRectangle(BrushOf("#142239"),null,new Rect(0,0,1920,85));
    var heading=s.Current?.Title??MainWindow.T("Standby");
    if(s.Current?.Section is {Length:>0} part&&part!=heading)heading+="    "+part;
    if(StageLayouts.Chords(s.StageLayout)&&!string.IsNullOrEmpty(s.Current?.Key))heading+="    "+MainWindow.T("Key")+" "+s.Current.Key;
    if(s.AudienceBlack)heading=MainWindow.T("Audience blackout")+"    "+heading;
    Text(d,heading,new Rect(45,0,1830,85),38,Brushes.LightSkyBlue,"Left");
        bool chords=StageLayouts.Chords(s.StageLayout);var notation=StageLayouts.Notation(s.StageLayout);bool includeLyrics=StageLayouts.Lyrics(s.StageLayout);
    Text(d,s.StageLayout=="Notes"?s.Current?.Cue.Notes??"":chords?ChordFormatter.Render(current,s.Current?.Key,notation,includeLyrics):Content(current),new Rect(70,110,1780,s.StageLayout=="Current + next"||chords?530:820),chords?56:78,Brushes.White,"Left",true,chords?"Consolas":"Segoe UI");
    if(s.StageLayout=="Current + next"||chords){
     d.DrawRectangle(BrushOf("#18263B"),null,new Rect(0,650,1920,285));
     Text(d,MainWindow.T("Next")+"    "+s.Next?.Section+(chords&&!string.IsNullOrEmpty(s.Next?.Key)?"    "+MainWindow.T("Key")+" "+s.Next.Key:""),new Rect(70,660,1780,50),36,Brushes.LightSkyBlue,"Left");
     Text(d,chords?ChordFormatter.Render(s.Next?.Cue.Visual,s.Next?.Key,notation,includeLyrics):Content(s.Next?.Cue.Visual),new Rect(70,720,1780,200),chords?42:54,Brushes.White,"Left",true,chords?"Consolas":"Segoe UI");
    }
    if(!string.IsNullOrWhiteSpace(s.StageMessage)){d.DrawRectangle(BrushOf("#512A35"),null,new Rect(0,85,1920,90));Text(d,s.StageMessage,new Rect(30,85,1860,90),45,Brushes.White);}
    d.DrawRectangle(BrushOf("#142239"),null,new Rect(0,955,1920,125));
    var count=s.TimerDeadline is DateTimeOffset end?TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling((end-DateTimeOffset.UtcNow).TotalSeconds))).ToString(@"hh\:mm\:ss"):"";
    Text(d,DateTime.Now.ToString("h:mm tt")+"    "+s.TimerName+"   "+count,new Rect(70,955,1780,125),48,Brushes.LightGreen,"Left");
   }
  }
  d.Pop();if(Calibration is OutputCalibration c&&c.Valid&&OutputStyle!="Green-key lyrics")DrawCalibration(d,c);d.Pop();d.Pop();d.Pop();d.Pop();d.Pop();
 }
}
