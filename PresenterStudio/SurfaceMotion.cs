using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
// Slide transitions and piece-by-piece text entrances. Everything here is drawn from the
// output clock, so the same moment looks the same on every screen, recording and stream.
public sealed partial class Surface{
 static readonly Rect Stage=new(0,0,1920,1080);
 static Transform Shift((double X,double Y,double Scale,double Opacity) at,Rect r)=>Shift(at,new Point(r.X+r.Width/2,r.Y+r.Height/2));
 static Transform Shift((double X,double Y,double Scale,double Opacity) at,Point center){var m=Matrix.Identity;m.ScaleAt(at.Scale,at.Scale,center.X,center.Y);m.Translate(at.X,at.Y);var t=new MatrixTransform(m);t.Freeze();return t;}
 static bool Opaque(Scene s)=>s.BackgroundEffect?.Living!=null||BrushOf(s.Background) is SolidColorBrush b&&b.Color.A==255&&(s.BackgroundEffect?.EndColor==null||BrushOf(s.BackgroundEffect.EndColor) is SolidColorBrush end&&end.Color.A==255);
 void DrawSlide(DrawingContext d,Scene current,Snapshot live){
  double t=Progress,age=Age(Plane.Slide);if(outgoing is not Scene old||t>=1){SceneDraw(d,current,live,age:age,step:live.BuildStep);return;}
  double s=Motions.Smooth(t),oldAge=clock()-outgoingBorn;bool solid=Opaque(current),solidOld=Opaque(old);
  void Old(double opacity=1,Transform? move=null,Geometry? clip=null,Brush? mask=null)=>Layer(old,oldAge,outgoingStep,opacity,move,clip,mask,outgoingState??live);
  void New(double opacity=1,Transform? move=null,Geometry? clip=null,Brush? mask=null)=>Layer(current,age,live.BuildStep,opacity,move,clip,mask,live);
  void Layer(Scene scene,double sceneAge,int step,double opacity,Transform? move,Geometry? clip,Brush? mask,Snapshot state){
   if(opacity<=0)return;int depth=0;if(clip!=null){d.PushClip(clip);depth++;}if(mask!=null){d.PushOpacityMask(mask);depth++;}if(opacity<1){d.PushOpacity(opacity);depth++;}if(move!=null){d.PushTransform(move);depth++;}
   SceneDraw(d,scene,state,age:sceneAge,step:step,buildOrder:state.Layers.GetValueOrDefault(Plane.Slide));while(depth-->0)d.Pop();
  }
  // A see-through slide sits over live video, so the old words must leave the area the new ones take.
  void Uncover(Geometry shape){if(solid)Old();else Old(clip:new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(Stage),shape));New(clip:shape);}
  static Transform Move(double x,double y)=>new TranslateTransform(x,y);static Geometry Box(double x,double y,double w,double h)=>new RectangleGeometry(new Rect(x,y,Math.Max(0,w),Math.Max(0,h)));static Transform Grow(double scale)=>Shade.Grow(scale,scale,960,540);
  switch(motion){
   case TransitionKind.FadeThrough:if(t<.5)Old(1-2*t);else New(2*t-1);break;
   case TransitionKind.WipeLeft:Uncover(Box(0,0,1920*s,1080));break;
   case TransitionKind.WipeRight:Uncover(Box(1920*(1-s),0,1920*s,1080));break;
   case TransitionKind.WipeUp:Uncover(Box(0,1080*(1-s),1920,1080*s));break;
   case TransitionKind.WipeDown:Uncover(Box(0,0,1920,1080*s));break;
   case TransitionKind.SplitOpen:Uncover(Box(960*(1-s),0,1920*s,1080));break;
   case TransitionKind.CircleOpen:Uncover(new EllipseGeometry(new Rect(960-1102*s,540-1102*s,2204*s,2204*s)));break;
   case TransitionKind.Blinds:{var slats=new GeometryGroup();for(int i=0;i<9;i++)slats.Children.Add(Box(0,i*120,1920,120*s));Uncover(slats);break;}
   case TransitionKind.SoftWipe:{
    const double edge=420;double x=-edge+(1920+edge)*s;Brush fade(bool incoming){var b=Shade.Exact(incoming?Colors.White:Colors.Transparent,incoming?Colors.Transparent:Colors.White,new Point(x,0),new Point(x+edge,0));b.Freeze();return b;}
    Old(mask:solid?null:fade(false));New(mask:fade(true));break;}
   case TransitionKind.PushLeft:Old(move:Move(-1920*s,0));New(move:Move(1920*(1-s),0));break;
   case TransitionKind.PushRight:Old(move:Move(1920*s,0));New(move:Move(-1920*(1-s),0));break;
   case TransitionKind.PushUp:Old(move:Move(0,-1080*s));New(move:Move(0,1080*(1-s)));break;
   case TransitionKind.PushDown:Old(move:Move(0,1080*s));New(move:Move(0,-1080*(1-s)));break;
   case TransitionKind.CoverLeft:Old(solid?1:1-s);New(move:Move(1920*(1-s),0));break;
   case TransitionKind.CoverUp:Old(solid?1:1-s);New(move:Move(0,1080*(1-s)));break;
   case TransitionKind.RevealLeft:New(solidOld?1:s);Old(move:Move(-1920*s,0));break;
   case TransitionKind.ZoomIn:Old(solidOld?1:1-t,Grow(1+.35*s));New(t);break;
   case TransitionKind.ZoomOut:Old(solidOld?1:1-t);New(t,Grow(1.35-.35*s));break;
   default:Old(solidOld?1:1-t);New(t);break;
  }
 }
 // Rasterize outlined letters as they become visible. The first frame of a long
 // entrance only needs the first few, and finished letters keep their bitmap.
 sealed class Piece(Drawing original,bool deferred,Point center,int order,int length){
  Drawing picture=original;
  public bool Pending{get;private set;}=deferred;
  public Drawing Picture{get{
   if(Pending){picture=Flatten((DrawingGroup)picture);Pending=false;}
   return picture;
  }}
  public Point Center=>center;
  public int Order=>order;
  public int Length=>length;
 }
 sealed record Pieces(Piece[] Items);
 sealed record PreparedMotion(Element Source,string Text,MotionUnit Unit,string Language,bool Program,Pieces? Content);
 const int MotionLimit=16;
 readonly Dictionary<Element,PreparedMotion> pieces=new(ReferenceEqualityComparer.Instance);
#if !MAC
 // All outputs on one dispatcher can reuse immutable, unbound program lettering.
 // Weak references do not prolong the lifetime of a slide or any of its bitmaps.
 [ThreadStatic] static List<WeakReference<PreparedMotion>>? programMotion;
#endif
 Pieces? PreparePieces(Element e,string value,Rect r,MotionUnit unit){
  string language=System.Globalization.CultureInfo.CurrentUICulture.Name;
  bool program=!stage&&preview==null&&drawingState!=null&&nested==0&&e.Binding=="None"&&value==e.Value;
  bool matches(PreparedMotion p)=>ReferenceEquals(p.Source,e)&&p.Unit==unit&&p.Text==value&&p.Language==language&&p.Program==program;
  if(pieces.TryGetValue(e,out var known)&&matches(known))return known.Content;
  if(pieces.Count>=MotionLimit)pieces.Clear();
#if !MAC
  if(program){
   programMotion??=[];
   for(int i=programMotion.Count-1;i>=0;i--){
    if(!programMotion[i].TryGetTarget(out var shared)){programMotion.RemoveAt(i);continue;}
    if(matches(shared)){pieces[e]=shared;return shared.Content;}
   }
  }
#endif
  var result=pieces[e]=new PreparedMotion(e,value,unit,language,program,Cut(e,value,r,unit));
#if !MAC
  if(program&&result.Content!=null){
   if(programMotion!.Count>=MotionLimit)programMotion.RemoveAt(0);
   programMotion.Add(new(result));
  }
#endif
  return result.Content;
 }
 // Pieces are laid out once from the finished text, so every letter lands exactly where the still slide has it.
 bool DrawPieces(DrawingContext d,Element e,string value,Rect r,EntranceMotion motion,double progress){
  if(string.IsNullOrWhiteSpace(value))return true;double spread=RightToLeft(value,e.Reading)?0:e.Decoration?.Tracking??0;
  var made=PreparePieces(e,value,r,spread!=0?MotionUnit.Letter:motion.Unit);
  if(made==null&&progress>=1)return false;if(made==null){d.PushOpacity(Motions.Smooth(progress));Text(d,value,r,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.TextStyles,e.Reading);d.Pop();return true;}
  double distance=motion.Unit==MotionUnit.Line&&motion.Effect is MotionEffect.FromLeft or MotionEffect.FromRight?260:Math.Clamp(e.Size*.7,24,140);
  // Extra space between letters is added after layout, then the whole block is scaled down if a line no longer fits.
  double anchor=e.Align=="Left"?0:e.Align=="Right"?1:.5;bool fit=false;if(spread!=0&&made.Items.Length>0){var bounds=made.Items.Select(p=>p.Picture.Bounds).Where(b=>!b.IsEmpty).ToArray();double need=bounds.Length==0?0:bounds.Max(b=>b.Right)-bounds.Min(b=>b.Left)+Math.Max(0,spread)*made.Items.Max(p=>p.Length-1);if(need>r.Width){fit=true;double k=r.Width/need;d.PushTransform(Shade.Grow(k,k,r.X+r.Width*anchor,r.Y+r.Height/2));}}
#if !MAC
  bool software=e.Rotation==0&&e.Loop=="None"&&CaptureScale()>0;
#endif
  for(int i=0;i<made.Items.Length;i++){
   var piece=made.Items[i];double p=Motions.Piece(progress,i,made.Items.Length);if(p<=0)break;var at=progress>=1?(X:0,Y:0,Scale:1,Opacity:1):Motions.At(motion.Effect,p,distance);at.X+=spread*(piece.Order-(piece.Length-1)*anchor);
   var image=piece.Picture;
#if !MAC
   // A translucent group otherwise creates a full-frame intermediate for each
   // fading letter in WPF software rendering. Preserve the original transform and
   // opacity, bounding just that group's working area with an antialiasing margin.
   if(software&&at.Opacity==1&&at.X==0&&at.Y==0&&at.Scale==1){d.DrawDrawing(image);continue;}
#endif
   var move=Shift(at,piece.Center);
#if !MAC
   bool clipped=software&&at.Opacity<1&&!image.Bounds.IsEmpty;
   if(clipped){var limit=move.TransformBounds(image.Bounds);limit.Inflate(8,8);d.PushClip(new RectangleGeometry(limit));}
#endif
   d.PushOpacity(at.Opacity);d.PushTransform(move);d.DrawDrawing(image);d.Pop();d.Pop();
#if !MAC
   if(clipped)d.Pop();
#endif
  }
  if(fit)d.Pop();return true;
 }
 static Pieces? Cut(Element e,string value,Rect r,MotionUnit unit){
  var style=e.Decoration??new Decoration();var ink=Fill(e);var spans=e.TextStyles;var (t,size,origin)=Layout(value,r,e.Size,ink,e.Align,true,e.Font,e.Bold,e.Italic,style,spans,e.Reading);bool rtl=RightToLeft(value,e.Reading);if(e.TextFill!="Color")return null;
  FormattedText part(int start,int length)=>Format(value.Substring(start,length),size,e.Size,ink,rtl?"Right":"Left",e.Font,e.Bold,e.Italic,style,spans,start,rtl);
  var words=Motions.Words(value);var lines=new List<(int Start,int End,double Top)>();
  foreach(var (start,length) in words){
   if(t.BuildHighlightGeometry(origin,start,length) is not Geometry g)return null;var box=g.Bounds;if(t.BuildHighlightGeometry(origin,start,1) is not Geometry one||box.Height>one.Bounds.Height*1.5)return null;// one word broken over two lines
   if(lines.Count>0&&Math.Abs(lines[^1].Top-box.Top)<1)lines[^1]=(lines[^1].Start,start+length,box.Top);else lines.Add((start,start+length,box.Top));
  }
  var bases=lines.Select(l=>l.Top+part(l.Start,l.End-l.Start).Baseline).ToArray();
  if(e.GradientEnd!=null&&ink is LinearGradientBrush slope){var whole=t.BuildGeometry(origin).Bounds;if(!whole.IsEmpty&&whole.Width>0&&whole.Height>0){ink=Shade.Over(slope,whole);}}
  var units=unit==MotionUnit.Line?lines.Select(l=>(Start:l.Start,Length:l.End-l.Start)).ToArray():unit==MotionUnit.Word?words:Motions.Letters(value);var items=new List<Piece>();int line=0;
  bool raster=style.ShadowColor!=null||style.OutlineColor!=null;
#if !MAC
  // Bound deferred geometry. Tracking needs every glyph's final width up front.
  bool defer=raster&&unit==MotionUnit.Letter&&units.Length<=384&&style.Tracking==0;
#else
  const bool defer=false;
#endif
  foreach(var (start,length) in units){
   while(line<lines.Count-1&&start>=lines[line].End)line++;if(t.BuildHighlightGeometry(origin,start,length) is not Geometry g)return null;var box=g.Bounds;var f=part(start,length);
   var picture=new DrawingGroup();using(var dc=picture.Open()){dc.PushClip(new RectangleGeometry(r));Ink(dc,f,new Point(rtl?box.Right:box.Left,bases[line]-f.Baseline),ink,style,spans is {Length:>0});dc.Pop();}picture.Freeze();
   items.Add(new(raster&&!defer?Flatten(picture):picture,defer,new Point(box.X+box.Width/2,box.Y+box.Height/2),start-lines[line].Start,lines[line].End-lines[line].Start));
  }
  return new(items.ToArray());
 }
 // Outlines and soft shadows cost many shapes per letter, so they are painted once and then only moved.
 static Drawing Flatten(DrawingGroup picture){
  var b=picture.Bounds;if(b.IsEmpty)return picture;int x=(int)Math.Floor(b.X)-1,y=(int)Math.Floor(b.Y)-1,w=(int)Math.Ceiling(b.Right)+1-x,h=(int)Math.Ceiling(b.Bottom)+1-y;if(w<1||h<1||w>4096||h>4096)return picture;
  var v=new DrawingVisual();using(var dc=v.RenderOpen()){dc.PushTransform(new TranslateTransform(-x,-y));dc.DrawDrawing(picture);dc.Pop();}var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(v);bitmap.Freeze();var image=new ImageDrawing(bitmap,new Rect(x,y,w,h));image.Freeze();return image;
 }
 /// <summary>Plays a change of slide on this surface alone, through a private engine. The live program is not involved.</summary>
 public void Play(Scene before,Cue after){
  static Scene plain(Scene s)=>s with{Elements=s.Elements.Select(e=>e with{Binding="None",TimerId=null}).ToArray()};
  var a=new Cue(Guid.NewGuid(),"Before",plain(before),[]);var b=new Cue(Guid.NewGuid(),"After",plain(after.Visual),[],Transition:after.Transition,TransitionSeconds:after.TransitionSeconds);
  var p=new Presentation(Guid.NewGuid(),"Preview",[a,b],[new(Guid.NewGuid(),"Preview","#4B8C6B",[a.Id,b.Id])],[]);var show=new Engine(new Workspace(1,"Preview",[p],[new(Guid.NewGuid(),"Preview",[new(Guid.NewGuid(),p.Id)])],[new("Preview",Plane.All)],[]));
  snapshot=null;show.Take(0);Draw(show.State);show.Take(1);Draw(show.State);
 }
}
