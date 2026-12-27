using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PresenterStudio;
/// <summary>Brushes that fade or carry a picture. Windows and the Mac make them differently, so the screens ask here. The Mac has its own Shade.</summary>
static class Shade{
 /// <summary>From one color to another across whatever is painted. 0 runs left to right, 90 top to bottom.</summary>
 internal static LinearGradientBrush Line(Color from,Color to,double angle)=>new(from,to,angle);
 /// <summary>The same, between two places given as parts of what is painted.</summary>
 internal static LinearGradientBrush Line(Color from,Color to,Point start,Point end)=>new(from,to,start,end);
 /// <summary>Between two exact places on the drawing. Without colors, the caller adds the stops.</summary>
 internal static LinearGradientBrush Exact(Point start,Point end)=>new(){MappingMode=BrushMappingMode.Absolute,StartPoint=start,EndPoint=end};
 internal static LinearGradientBrush Exact(Color from,Color to,Point start,Point end)=>new(from,to,start,end){MappingMode=BrushMappingMode.Absolute};
 /// <summary>A gradient stretched over one exact area, however small the pieces painted with it are.</summary>
 internal static Brush Over(LinearGradientBrush slope,Rect whole)=>new LinearGradientBrush(slope.GradientStops,slope.StartPoint,slope.EndPoint){MappingMode=BrushMappingMode.Absolute,Transform=new MatrixTransform(whole.Width,0,0,whole.Height,whole.X,whole.Y)};
 /// <summary>Clear in the middle, darker to the edges.</summary>
 internal static Brush Edges(Color edge)=>new RadialGradientBrush(new GradientStopCollection{new(Colors.Transparent,0),new(Colors.Transparent,.35),new(edge,1)}){RadiusX=.72,RadiusY=.72};
 /// <summary>A picture that fills whatever is painted, or one exact area.</summary>
 internal static Brush Picture(BitmapSource image,Stretch fit=Stretch.UniformToFill,Rect? area=null,bool fine=false){var b=new ImageBrush(image){Stretch=fit};if(area is Rect r){b.ViewportUnits=BrushMappingMode.Absolute;b.Viewport=r;}if(fine)RenderOptions.SetBitmapScalingMode(b,BitmapScalingMode.HighQuality);return b;}
 /// <summary>A drawing repeated in squares.</summary>
 internal static Brush Tiles(Drawing drawing,Rect one){var b=new DrawingBrush(drawing){TileMode=TileMode.Tile,Viewport=one,ViewportUnits=BrushMappingMode.Absolute};b.Freeze();return b;}
 /// <summary>A drawing laid down exactly where it was drawn.</summary>
 internal static Brush InPlace(Drawing drawing,Rect all)=>new DrawingBrush(drawing){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=all,ViewportUnits=BrushMappingMode.Absolute,Viewport=all};
 /// <summary>What a control looks like now, laid down exactly where it was drawn.</summary>
 internal static Brush Look(Visual of,Rect all)=>new VisualBrush(of){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=all};
 internal static Transform Grow(double x,double y,double aroundX,double aroundY)=>new ScaleTransform(x,y,aroundX,aroundY);
 internal static readonly Point Middle=new(.5,.5);
}
