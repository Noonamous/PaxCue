using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;

public sealed partial class Surface{
 // Software capture repaints even a stationary title for every recording/stream frame.
 // Keep the transparent ink only. The background, media and other layers still paint live.
 bool DrawStillText(DrawingContext d,Element e,string value,int visible){
#if MAC
  return false;
#else
  if(!CacheableInk(e,value,visible))return false;
  double scale=CaptureScale();if(scale<=0)return false;
  var image=(inkFrames??=new TextFrames()).Get(e,scale);
  if(image==null)return false;
  d.DrawDrawing(image);return true;
#endif
 }

#if !MAC
 // Never force a hardware-accelerated window through CPU rasterization. Offscreen
 // capture surfaces are arranged at their actual pixel dimensions in a 16:9 frame.
 double CaptureScale(){
  if(stage||preview!=null||drawingState==null||OutputStyle!="Program"||nested!=0||
     Calibration!=null||SafeMargin!=0||OutputRotation!=0)return 0;
  double scale=ActualWidth/1920;
  return scale>0&&scale<=1&&Math.Abs(ActualHeight-scale*1080)<=.0001&&PresentationSource.FromVisual(this)==null?scale:0;
 }

 static bool CacheableInk(Element e,string value,int visible)=>
  visible==int.MaxValue&&e.Binding=="None"&&e.TextFill=="Color"&&e.Rotation==0&&e.Loop=="None"&&
  e.W<=1920&&e.H<=1080&&value.Length>0&&value==e.Value&&
  e.Decoration is {Tracking:0,SoftEdge:0} style&&
  (style.ShadowColor!=null||style.OutlineColor!=null&&style.OutlineWidth>0);

 [ThreadStatic] static TextFrames? inkFrames;
 // A small per-render-thread LRU shared by simultaneous captures. A new immutable
 // element with the same Id is an edit, so compare references rather than persisted Ids.
 sealed class TextFrames{
  public const int PixelLimit=4*1024*1024,EntryLimit=8;
  sealed record Frame(Element Source,double Scale,string Language,ImageDrawing Image,int Pixels);
  readonly List<Frame> frames=[];
  public int Pixels{get;private set;}
  public int Count=>frames.Count;
  public ImageDrawing? Get(Element element,double scale){
   var language=CultureInfo.CurrentUICulture.Name;
   for(int i=0;i<frames.Count;i++){
    var f=frames[i];
    if(!ReferenceEquals(f.Source,element)||f.Scale!=scale||f.Language!=language)continue;
    if(i>0){frames.RemoveAt(i);frames.Insert(0,f);}
    return f.Image;
   }
   var e=element;var box=new Rect(e.X,e.Y,e.W,e.H);
   var layer=new DrawingGroup();
   using(var dc=layer.Open())Text(dc,e.Value,box,e.Size,Fill(e),e.Align,true,e.Font,e.Bold,e.Italic,e.Decoration,e.TextStyles,e.Reading);
   if(scale!=1)layer.Transform=new ScaleTransform(scale,scale);
   if(!layer.CanFreeze)return null;
   layer.Freeze();
   // Use the very same pixel-aligned crop as the animated-letter renderer.
   if(Flatten(layer) is not ImageDrawing painted)return null;
   var rect=painted.Rect;
   int pixels=checked((int)rect.Width*(int)rect.Height);
   if(pixels>PixelLimit)return null;
   if(scale!=1){
    painted=new ImageDrawing(painted.ImageSource,new Rect(rect.X/scale,rect.Y/scale,rect.Width/scale,rect.Height/scale));
    painted.Freeze();
   }
   while(frames.Count>=EntryLimit||Pixels+pixels>PixelLimit){
    Pixels-=frames[^1].Pixels;frames.RemoveAt(frames.Count-1);
   }
   frames.Insert(0,new(e,scale,language,painted,pixels));Pixels+=pixels;
   return painted;
  }
 }
#endif
}
