using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PresenterStudio;
/// <summary>A see-through copy of whatever is being dragged. It rides under the pointer, over any window, and never takes the drop itself.</summary>
static class DragGhost{
 const double MostWide=300,MostTall=190,Dimmed=.35;
 internal static Window? Showing{get;private set;}
 /// <summary>Runs one drag. The item stays faintly in place while its copy follows the pointer.</summary>
 internal static DragDropEffects Run(UIElement source,FrameworkElement? look,object data,DragDropEffects allowed,int count=1){
  look??=source as FrameworkElement;var ghost=look==null?null:Make(look,Mouse(look),count);double before=look?.Opacity??1;bool closed=false;
  var follow=SystemDesk.WhileDragging(source,()=>{if(!closed)Follow(ghost);});
  try{if(ghost!=null){Showing=ghost;ghost.Show();SystemDesk.PassThrough(ghost);Follow(ghost);}if(look!=null&&allowed!=DragDropEffects.Copy)look.Opacity=before*Dimmed;return DragDrop.DoDragDrop(source,data,allowed);}
  finally{closed=true;follow.Dispose();if(look!=null&&look.Opacity==before*Dimmed)look.Opacity=before;ghost?.Close();Showing=null;DropMark.Clear();}
 }
 static Point Mouse(FrameworkElement look){var p=System.Windows.Input.Mouse.GetPosition(look);return new(Math.Clamp(p.X,0,Math.Max(1,look.ActualWidth)),Math.Clamp(p.Y,0,Math.Max(1,look.ActualHeight)));}
 /// <summary>Draws the item once, so later changes to the list cannot disturb the copy.</summary>
 internal static BitmapSource? Picture(FrameworkElement look){
  double w=look.ActualWidth,h=look.ActualHeight;if(w<1||h<1)return null;double scale=Math.Min(1,Math.Min(MostWide/w,MostTall/h)),dots=Math.Max(1,VisualTreeHelper.GetDpi(look).DpiScaleX);
  // A wide row keeps its text at full size and loses its empty right end instead of shrinking.
  if(h<=64&&w>MostWide){scale=1;w=MostWide;}
  var v=new DrawingVisual();using(var d=v.RenderOpen()){d.PushTransform(new ScaleTransform(scale,scale));d.DrawRectangle(Shade.Look(look,new Rect(0,0,w,h)),null,new Rect(0,0,w,h));d.Pop();}
  var made=new RenderTargetBitmap((int)Math.Ceiling(w*scale*dots),(int)Math.Ceiling(h*scale*dots),96*dots,96*dots,PixelFormats.Pbgra32);made.Render(v);made.Freeze();return made;
 }
 internal static Window? Make(FrameworkElement look,Point grab,int count){
  var picture=Picture(look);if(picture==null)return null;double part=look.ActualHeight<=64&&look.ActualWidth>MostWide?1:Math.Min(1,Math.Min(MostWide/look.ActualWidth,MostTall/look.ActualHeight));
  var face=new Grid{Margin=new Thickness(14)};
  void sheet(double shift)=>face.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(46,51,58)),BorderBrush=new SolidColorBrush(Color.FromRgb(92,100,112)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),RenderTransform=new TranslateTransform(shift,shift)});
  if(count>1){sheet(8);sheet(4);}
  face.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(38,42,48)),CornerRadius=new CornerRadius(6),BorderBrush=new SolidColorBrush(Color.FromRgb(110,160,255)),BorderThickness=new Thickness(1.5),Child=new Image{Source=picture,Width=picture.Width,Height=picture.Height,Stretch=Stretch.Fill},Effect=new DropShadowEffect{BlurRadius=16,ShadowDepth=5,Opacity=.55}});
  if(count>1)face.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(47,111,235)),CornerRadius=new CornerRadius(10),MinWidth=20,Height=20,Padding=new Thickness(6,0,6,0),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,-8,-8,0),Child=new TextBlock{Text=count.ToString(),Foreground=Brushes.White,FontSize=11,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
  double x=Math.Min(grab.X*part,picture.Width-6)+14,y=Math.Min(grab.Y*part,picture.Height-6)+14;
  return new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,IsHitTestVisible=false,Focusable=false,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,Opacity=.78,Content=face,Tag=new Point(x,y),Left=-20000,Top=-20000};
 }
 static void Follow(Window? w){if(w!=null)SystemDesk.Follow(w,(Point)w.Tag);}
}
enum DropSide{Left,Right,Top,Bottom,Whole}
/// <summary>Shows exactly where a drop will land: a line between two items, or an outline around the item that receives it.</summary>
static class DropMark{
 static Mark? shown;
 internal static (UIElement Over,DropSide Side)? At=>shown==null?null:(shown.AdornedElement,shown.Side);
 internal static void Show(UIElement over,DropSide side){
  if(shown!=null&&ReferenceEquals(shown.AdornedElement,over)&&shown.Side==side)return;Clear();var layer=AdornerLayer.GetAdornerLayer(over);if(layer==null)return;shown=new Mark(over,side);layer.Add(shown);
 }
 internal static void Clear(){if(shown==null)return;AdornerLayer.GetAdornerLayer(shown.AdornedElement)?.Remove(shown);shown=null;}
 /// <summary>Marks the gap a list drop goes into, and scrolls the list when the pointer nears its top or bottom.</summary>
 internal static void Line(ListBox list,int line){
  if(list.Items.Count==0){Show(list,DropSide.Whole);return;}bool end=line>=list.Items.Count;if(list.ItemContainerGenerator.ContainerFromIndex(end?list.Items.Count-1:line) is UIElement row)Show(row,end?DropSide.Bottom:DropSide.Top);
 }
 internal static void Scroll(FrameworkElement area,DragEventArgs e){
  var view=area as ScrollViewer??Inner(area);if(view==null||view.ScrollableHeight<=0)return;double y=e.GetPosition(view).Y;const double edge=26;if(y<edge)view.ScrollToVerticalOffset(view.VerticalOffset-(view.CanContentScroll?1:10));else if(y>view.ActualHeight-edge)view.ScrollToVerticalOffset(view.VerticalOffset+(view.CanContentScroll?1:10));
 }
 static ScrollViewer? Inner(DependencyObject at){for(int i=0;i<VisualTreeHelper.GetChildrenCount(at);i++){var c=VisualTreeHelper.GetChild(at,i);if(c is ScrollViewer s||(s=Inner(c)!)!=null)return s;}return null;}
 sealed class Mark:Adorner{
  internal readonly DropSide Side;static readonly Brush Ink=Fixed(Color.FromRgb(110,160,255)),Wash=Fixed(Color.FromArgb(44,110,160,255));static readonly Pen Edge=Outline();
  internal Mark(UIElement over,DropSide side):base(over){Side=side;IsHitTestVisible=false;}
  static Brush Fixed(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}static Pen Outline(){var p=new Pen(Ink,2);p.Freeze();return p;}
  protected override void OnRender(DrawingContext d){
   var s=AdornedElement.RenderSize;if(Side==DropSide.Whole){d.DrawRoundedRectangle(Wash,Edge,new Rect(1,1,Math.Max(0,s.Width-2),Math.Max(0,s.Height-2)),5,5);return;}
   if(Side is DropSide.Top or DropSide.Bottom){double y=Side==DropSide.Top?0:s.Height;d.DrawRectangle(Ink,null,new Rect(5,y-1.5,Math.Max(0,s.Width-5),3));d.DrawEllipse(Ink,null,new Point(5,y),4.5,4.5);}
   else{double x=Side==DropSide.Left?-2:s.Width+2;d.DrawRoundedRectangle(Ink,null,new Rect(x-2,0,4,s.Height),2,2);}
  }
 }
}
