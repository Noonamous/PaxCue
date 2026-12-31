using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Studio.Core;
namespace PresenterStudio;
/// <summary>
/// Movement for the operator's own windows. Everything here is short, starts from something that happened and
/// then stops, because the output windows are drawn by the same threads. Windows' own "animation effects" switch turns it off.
/// </summary>
static class Motion{
 static readonly string[] args=Environment.GetCommandLineArgs();
 internal static readonly bool On=args.Contains("--motion")||SystemParameters.ClientAreaAnimation&&!args.Contains("--verify");
 public static readonly PopupAnimation Menus=On?PopupAnimation.Fade:PopupAnimation.None;
 internal static readonly IEasingFunction Out=Still(new CubicEase{EasingMode=EasingMode.EaseOut});
 static IEasingFunction Still(EasingFunctionBase e){e.Freeze();return e;}
 /// <summary>Moves a value to its new place. The end value is really set, so nothing depends on the movement having run.</summary>
 internal static void To(DependencyObject o,DependencyProperty p,double to,int ms=210,IEasingFunction? ease=null){
  var a=(IAnimatable)o;double from=(double)o.GetValue(p);if(double.IsNaN(from))from=to;o.SetValue(p,to);
  if(!On||Math.Abs(from-to)<.0001){a.BeginAnimation(p,null);return;}
  a.BeginAnimation(p,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){EasingFunction=ease??Out,FillBehavior=FillBehavior.Stop},HandoffBehavior.SnapshotAndReplace);
 }

}
/// <summary>A panel with round corners that also cuts what is inside it.</summary>
sealed class Rounded:Border{
 internal Rounded(UIElement child,Brush? back=null,double corner=10){Child=child;CornerRadius=new CornerRadius(corner);Background=back;BorderBrush=Ui.Rim;BorderThickness=new Thickness(1);}
#if MAC
 protected override void OnInitialized(){base.OnInitialized();ClipToBounds=true;}
#else
 protected override Geometry GetLayoutClip(Size slot){var g=new RectangleGeometry(new Rect(RenderSize),CornerRadius.TopLeft,CornerRadius.TopLeft);g.Freeze();return g;}
#endif
}
/// <summary>A small still picture of a slide, for lists.</summary>
public sealed class Thumb:Border{
 public static readonly DependencyProperty PictureProperty=DependencyProperty.Register(nameof(Picture),typeof(Scene),typeof(Thumb),new PropertyMetadata(null,(o,e)=>((Thumb)o).Show(e.NewValue as Scene)));
 public Scene? Picture{get=>(Scene?)GetValue(PictureProperty);set=>SetValue(PictureProperty,value);}
 public Thumb(){
  Background=Brushes.Black;SnapsToDevicePixels=true;
  SizeChanged+=(_,e)=>{var clip=new RectangleGeometry(new Rect(e.NewSize),6,6);clip.Freeze();Clip=clip;};
 }
 void Show(Scene? s){if(s==null){Child=null;return;}var face=Child as Surface??new Surface();DesignPreview.Quality(face);face.Preview(s.Seen());Child=face;}
}
/// <summary>The thin line between two panels. It is easy to catch, and turns blue while it can be dragged.</summary>
sealed class Divide:GridSplitter{
 internal Divide(bool upright){
  Background=Brushes.Transparent;HorizontalAlignment=HorizontalAlignment.Stretch;VerticalAlignment=VerticalAlignment.Stretch;ResizeDirection=upright?GridResizeDirection.Columns:GridResizeDirection.Rows;ResizeBehavior=GridResizeBehavior.PreviousAndNext;Focusable=false;Template=null;Margin=upright?new Thickness(-3,0,-3,0):new Thickness(0,-3,0,-3);Panel.SetZIndex(this,20);
  var line=new Border{Background=upright?Brushes.Transparent:Ui.Rim,IsHitTestVisible=false};if(upright)line.Width=1;else line.Height=1;var hot=new Border{Background=Ui.Sky,Opacity=0,IsHitTestVisible=false};if(upright)hot.Width=3;else hot.Height=3;
  shown=new Grid{Background=Brushes.Transparent};shown.Children.Add(line);shown.Children.Add(hot);Hold(shown);this.MouseEnter+=(_,_)=>Motion.To(hot,OpacityProperty,1,120);this.MouseLeave+=(_,_)=>Motion.To(hot,OpacityProperty,0);
 }
 readonly Grid shown;
#if MAC
 void Hold(Grid g){LogicalChildren.Add(g);VisualChildren.Add(g);}
#else
 void Hold(Grid g){AddVisualChild(g);AddLogicalChild(g);}protected override int VisualChildrenCount=>1;protected override Visual GetVisualChild(int index)=>shown;
#endif
 protected override Size MeasureOverride(Size s){shown.Measure(s);return default;}protected override Size ArrangeOverride(Size s){shown.Arrange(new Rect(s));return s;}
}
/// <summary>The whole service as one line of color, a mark for every slide. What has been shown is bright, and the light sits on what is live.</summary>
sealed class ServiceLine:Grid{
 internal sealed record Song(string Title,int First,int Count);
 readonly Rectangle all=new(),done=new(){HorizontalAlignment=HorizontalAlignment.Left,Height=1,VerticalAlignment=VerticalAlignment.Bottom};readonly Border head=new(){Width=5,CornerRadius=new CornerRadius(2.5),Background=Ui.Live,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
 readonly TranslateTransform move=new();readonly RectangleGeometry cut=new();Song[] songs=[];int total,at=-1;readonly TextBlock tip=new();readonly ToolTip bubble;IReadOnlyList<Occurrence>? drawn;
 internal event Action<int>? Go;
 internal ServiceLine(){
  Height=22;Background=Brushes.Transparent;Cursor=Cursors.Hand;head.RenderTransform=move;all.Margin=new Thickness(0,7,0,7);done.Margin=new Thickness(0,0,0,4);done.Clip=cut;foreach(UIElement e in new UIElement[]{all,done,head}){e.IsHitTestVisible=false;Children.Add(e);}
  bubble=new ToolTip{Content=tip,Placement=PlacementMode.Relative,PlacementTarget=this};this.ToolTip=bubble;ToolTipService.SetInitialShowDelay(this,60);AutomationProperties.SetName(this,"Service at a glance");
  SizeChanged+=(_,_)=>Place(false);this.MouseMove+=(_,e)=>{if(Hit(e) is not int i)return;tip.Text=Describe(i);bubble.HorizontalOffset=e.GetPosition(this).X+12;bubble.VerticalOffset=20;};
  int? down=null;
  this.MouseLeftButtonDown+=(_,e)=>{down=Hit(e);e.Handled=true;};
  this.MouseLeave+=(_,_)=>down=null;
  this.MouseLeftButtonUp+=(_,e)=>{var selected=down;down=null;if(selected is int i&&Hit(e)==i)Go?.Invoke(i);e.Handled=true;};
 }
 int? Hit(MouseEventArgs e)=>total==0||this.ActualWidth<=0?null:Math.Clamp((int)(e.GetPosition(this).X/this.ActualWidth*total),0,total-1);
 internal string Describe(int i){
  if(i<0||i>=total)return "";
  var s=songs.LastOrDefault(x=>x.First<=i);
  return s==null?"":s.Title+"   "+(i-s.First+1)+" / "+s.Count;
 }
 // Engine.Sequence is immutable until the next draft. Compare actual values on a
 // draft rebind, not a truncated GUID string for every cue on every layout pass.
 bool SameLine(IReadOnlyList<Occurrence> slides){
  if(ReferenceEquals(drawn,slides))return true;
  if(drawn==null||drawn.Count!=slides.Count)return false;
  for(int i=0;i<slides.Count;i++){
   var a=drawn[i];var b=slides[i];
   if(a.Entry!=b.Entry||a.GroupIndex!=b.GroupIndex||a.Color!=b.Color||a.Title!=b.Title)return false;
  }
  return true;
 }
 /// <summary>Draws the marks again only when the slides themselves changed.</summary>
 internal void Show(IReadOnlyList<Occurrence> slides,Func<string,Color> color){
  bool same=SameLine(slides);drawn=slides;if(same)return;
  total=slides.Count;this.Visibility=total>1?Visibility.Visible:Visibility.Collapsed;
  var found=new List<Song>();var g=new DrawingGroup();g.Children.Add(new GeometryDrawing(Brushes.Transparent,null,new RectangleGeometry(new Rect(0,0,Math.Max(1,total),1))));
  for(int i=0;i<total;){
   // Neighbours in the same part of a song share one mark, with a hair of space between parts and more between songs.
   int j=i+1;while(j<total&&slides[j].Entry==slides[i].Entry&&slides[j].GroupIndex==slides[i].GroupIndex)j++;bool ends=j==total||slides[j].Entry!=slides[i].Entry;double gap=Math.Min(.3,total/(ends?170d:600));
   var ink=new SolidColorBrush(color(slides[i].Color));ink.Freeze();g.Children.Add(new GeometryDrawing(ink,null,new RectangleGeometry(new Rect(i,0,Math.Max(.2,j-i-gap),1))));
   if(found.Count==0||slides[found[^1].First].Entry!=slides[i].Entry)found.Add(new(slides[i].Title,i,j-i));else found[^1]=found[^1] with{Count=j-found[^1].First};i=j;
  }
  g.Freeze();songs=[..found];all.Fill=new DrawingBrush(g){Stretch=Stretch.Fill};done.Fill=Ui.Live;at=-2;
 }
 internal void Live(int index){if(index==at)return;bool travel=at>=0&&index>=0;at=index;Place(travel);}
 void Place(bool travel){
  if(total==0||this.ActualWidth<=0)return;done.Width=this.ActualWidth;bool on=at>=0;head.Visibility=on?Visibility.Visible:Visibility.Collapsed;double x=on?(at+.5)/total*this.ActualWidth-2.5:0,h=Math.Max(0,this.ActualHeight);
  double was=cut.Rect.Width;cut.Rect=new Rect(0,0,on?x+2.5:0,h);if(travel){Motion.To(move,TranslateTransform.XProperty,x,320);if(Motion.On)cut.BeginAnimation(RectangleGeometry.RectProperty,new RectAnimation(new Rect(0,0,was,h),new Rect(0,0,x+2.5,h),TimeSpan.FromMilliseconds(320)){EasingFunction=Motion.Out,FillBehavior=FillBehavior.Stop});}
  else{move.BeginAnimation(TranslateTransform.XProperty,null);move.X=x;}
 }
}
public partial class MainWindow{
 readonly ServiceLine serviceLine=new();CueCard? litCard;
 readonly Ellipse liveDot=new(){Width=7,Height=7,Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Center};readonly Border liveTag=new(){CornerRadius=new CornerRadius(4),Padding=new Thickness(7,2,7,3),Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Center};
 readonly StackPanel nothingOn=new(){VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};readonly TextBlock nothingWords=new(){FontSize=13,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(12,8,12,0),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};TextBlock? nothingMark;
 FrameworkElement CueViewport(){var g=new Grid();g.Children.Add(groupStack);return g;}
 Rect? CardPlace(CueCard c){if(c.Parent is not WrapPanel row||!ReferenceEquals(row.Parent,groupStack)||c.ActualWidth<=0)return null;var p=VisualTreeHelper.GetOffset(c)+VisualTreeHelper.GetOffset(row)+VisualTreeHelper.GetOffset(groupStack);return new Rect(p.X,p.Y,c.ActualWidth,c.ActualHeight);}
 /// <summary>Follows the show. Called after every change to what is live, and sets nothing on any output.</summary>
 void SyncLight(Snapshot s){
  bool showing=!s.AudienceBlack&&s.Layers.ContainsKey(Plane.Slide);
  litCard=null;if(showing&&cueCards.Count==engine.Sequence.Count){int c=engine.Cursor;litCard=c>=0&&c<cueCards.Count&&IsLive(((CueCard)cueCards[c]).Cue,c,c,s.Current)?(CueCard)cueCards[c]:cueCards.Cast<CueCard>().FirstOrDefault(x=>IsLive(x.Cue,x.Index,c,s.Current));}
  serviceLine.Live(litCard?.Index??-1);
  bool black=s.AudienceBlack,on=!black&&(s.Layers.Count>0||s.Drawing!=null);liveTag.Background=on?Accent:black?Tone("#A33C32"):Brushes.Transparent;programStatus.Foreground=on?Tone("#1C1206"):black?Brushes.White:TextMuted;if(liveDot.Fill!=programStatus.Foreground)liveDot.Fill=programStatus.Foreground;
  liveDot.Visibility=on?Visibility.Visible:Visibility.Collapsed;
  bool empty=!on&&PreviewProfile==null&&!audiencePreview.Off;
  if(nothingMark!=null){nothingOn.Visibility=empty&&audiencePreview.Shown()?Visibility.Visible:Visibility.Collapsed;nothingMark.Text=black&&s.Current!=null?"\uE7E8":"\uE768";nothingWords.Text=T(black&&s.Current!=null?"Audience preview is black":"Click a slide to begin");nothingMark.Foreground=nothingWords.Foreground=black&&s.Current!=null?Bad:TextMuted;}
 }
}
