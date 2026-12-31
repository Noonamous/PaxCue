using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace PresenterStudio;
/// <summary>The colors, icons and small controls every screen is built from. Blue means chosen. Orange is kept for what is live.</summary>
static class Ui{
 internal static SolidColorBrush C(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;b.Freeze();return b;}
 internal static readonly SolidColorBrush
  Ground=C("#070809"), Desk=Ground, Deep=Ground,
  House=C("#101113"), Side=House, Field=House, Glass=House,
  Panel=C("#17181B"), Control=C("#1E2023"), Shade=Control, Lift=C("#222428"),
  Line=C("#292B30"), Rim=Line, Edge=C("#41454B"), Clear=C("#00000000"),
  Ink=C("#101112"), Text=C("#F1F2F3"), Soft=C("#AAAEB5"),
  Blue=C("#25394F"), Sky=C("#ACD0FF"), Live=C("#FFCA98"), Bad=C("#FFA6A1");
 public static readonly DependencyProperty RadiusProperty=DependencyProperty.RegisterAttached(
  "Radius",typeof(CornerRadius),typeof(Ui),new FrameworkPropertyMetadata(new CornerRadius(8)));
 public static CornerRadius GetRadius(DependencyObject target)=>(CornerRadius)target.GetValue(RadiusProperty);
 public static void SetRadius(DependencyObject target,CornerRadius radius)=>target.SetValue(RadiusProperty,radius);
 internal static Button Round(Button b,double radius=20){SetRadius(b,new CornerRadius(radius));return b;}
 internal static readonly FontFamily Icons=new("Segoe Fluent Icons, Segoe MDL2 Assets"),Face=new("Segoe UI Variable Text, Segoe UI"),Display=new("Segoe UI Variable Display, Segoe UI");
 internal static string T(string text)=>MainWindow.T(text);
 internal static TextBlock Glyph(string code,double size=15,Brush? ink=null)=>new(){Text=code,FontFamily=Icons,FontSize=size,Foreground=ink??Text,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 internal static TextBlock Words(string text,double size=12,Brush? ink=null,bool strong=false)=>new(){Text=T(text),FontSize=size,Foreground=ink??Text,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 /// <summary>A small picture drawn from outlines on a 16 by 16 grid: solid parts, then lines.</summary>
 internal static FrameworkElement Art(string solid,string lines="",Brush? ink=null){
  var g=new Grid{Width=16,Height=16};if(solid!="")g.Children.Add(new Path{Data=Geometry.Parse(solid),Fill=ink??Text});if(lines!="")g.Children.Add(new Path{Data=Geometry.Parse(lines),Stroke=ink??Text,StrokeThickness=1.3,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});g.Children.Add(new Rectangle{Width=16,Height=16,Fill=Brushes.Transparent});return g;
 }
 internal static readonly Dictionary<string,(string Solid,string Lines)> Pictures=new(){
  ["Left"]=("M4,3 h9 v4 h-9z M4,9 h5 v4 h-5z","M1.5,1 V15"),["Center"]=("M3,3 h10 v4 h-10z M5,9 h6 v4 h-6z","M8,1 V15"),["Right"]=("M3,3 h9 v4 h-9z M7,9 h5 v4 h-5z","M14.5,1 V15"),
  ["Top"]=("M3,4 v9 h4 v-9z M9,4 v5 h4 v-5z","M1,1.5 H15"),["Middle"]=("M3,3 v10 h4 v-10z M9,5 v6 h4 v-6z","M1,8 H15"),["Bottom"]=("M3,3 v9 h4 v-9z M9,7 v5 h4 v-5z","M1,14.5 H15"),
  ["HorizontalGap"]=("M6,4 h4 v8 h-4z","M1.5,1 V15 M14.5,1 V15"),["VerticalGap"]=("M4,6 v4 h8 v-4z","M1,1.5 H15 M1,14.5 H15"),
  ["WordsTop"]=("","M2,2 H14 M4,5.5 H12 M5,9 H11"),["WordsCenter"]=("","M4,4.5 H12 M2,8 H14 M4,11.5 H12"),["WordsBottom"]=("","M5,7 H11 M4,10.5 H12 M2,14 H14"),
  ["Shapes"]=("","M1.5,1.5 h8 v8 h-8z M14.5,10.5 a4,4 0 1 1 -8,0 a4,4 0 1 1 8,0"),["Group"]=("","M2,2 h7 v7 h-7z M7,7 h7 v7 h-7z"),["Turn"]=("","M13,8 a5,5 0 1 1 -1.5,-3.6 M12,1.5 V4.6 H9"),
  ["Fit"]=("","M1.5,5 V1.5 H5 M11,1.5 H14.5 V5 M14.5,11 V14.5 H11 M5,14.5 H1.5 V11"),["Spacing"]=("","M2,3 H9 M2,8 H9 M2,13 H9 M13,3 V13 M11,5 L13,3 L15,5 M11,11 L13,13 L15,11")
 };
 internal static FrameworkElement Picture(string name)=>Art(Pictures[name].Solid,Pictures[name].Lines);
 // The suite uses the same supplied dove on every title bar. Keep its source resolution at high DPI.
 static readonly System.Windows.Media.Imaging.BitmapImage DoveArt=LoadDove();
 static System.Windows.Media.Imaging.BitmapImage LoadDove(){
  var bitmap=new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/PaxCue;component/Brand/Dove.png"));
  bitmap.Freeze();return bitmap;
 }
 internal static FrameworkElement Mark(double size=26){
  var dove=new Image{Source=DoveArt,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,
   HorizontalAlignment=HorizontalAlignment.Center,Stretch=Stretch.Uniform,IsHitTestVisible=false};
  RenderOptions.SetBitmapScalingMode(dove,BitmapScalingMode.HighQuality);return Named(dove,"PaxCue");
 }
 internal static Border Rule(double tall=22)=>new(){Width=1,Height=tall,Background=Edge,Margin=new Thickness(7,0,7,0),VerticalAlignment=VerticalAlignment.Center};
 internal static TE Named<TE>(TE e,string name,string? tip=null) where TE:FrameworkElement{AutomationProperties.SetName(e,name);e.ToolTip=T(tip??name);return e;}
 internal static Popup Pop(FrameworkElement at,FrameworkElement content,ResourceDictionary look){
  var shell=new Border{Background=Lift,BorderBrush=Edge,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13),Padding=new Thickness(14),Margin=new Thickness(10,3,10,10),Child=content};
  TextElement_(shell);return new Popup{PlacementTarget=at,Placement=PlacementMode.Bottom,HorizontalOffset=-10,StaysOpen=false,AllowsTransparency=true,PopupAnimation=SystemParameters.ClientAreaAnimation?PopupAnimation.Fade:PopupAnimation.None,Resources=look,Child=shell};
 }
 static void TextElement_(Border b){System.Windows.Documents.TextElement.SetFontFamily(b,Face);System.Windows.Documents.TextElement.SetFontSize(b,13);System.Windows.Documents.TextElement.SetForeground(b,Text);}
}
/// <summary>Color by eye, by code, from a palette, or taken from the slide.</summary>
sealed class ColorPicker{
 internal static readonly string[] Palette=["#FFFFFF","#E6E6E6","#BABABF","#4A4A50","#1F1F20","#000000","#FFE08A","#F2B84B","#E8913A","#D9614C","#B0514F","#8C2F39","#A7D8F0","#4B93D1","#315F9C","#1A2433","#8FD6A8","#4B9E6B","#1D3B2A","#C9B6F2","#8067A8","#3A2A55","#F3B6CF","#00000000"];
 static readonly List<string> recent=[];
 const double Wide=236,Tall=140;double hue,sat,val,alpha=1;bool busy;readonly Action<string> change;readonly TextBox code=new();readonly Border square=new(){Width=Wide,Height=Tall,CornerRadius=new CornerRadius(6)};readonly Ellipse dot=new(){Width=14,Height=14,Stroke=Brushes.White,StrokeThickness=2.5,IsHitTestVisible=false};
 readonly Slider hues=new(){Minimum=0,Maximum=360},clear=new(){Minimum=0,Maximum=1};internal readonly StackPanel View=new(){Width=Wide};internal string Now{get;private set;}
 ColorPicker(string start,Action<string> change,Action? fromSlide){
  this.change=change;Now=start;var plane=new Grid{Width=Wide,Height=Tall,Cursor=Cursors.Cross,Background=Brushes.Transparent};plane.Children.Add(square);
  plane.Children.Add(new Border{CornerRadius=new CornerRadius(6),Background=Shade.Line(Colors.White,Color.FromArgb(0,255,255,255),0)});plane.Children.Add(new Border{CornerRadius=new CornerRadius(6),Background=Shade.Line(Color.FromArgb(0,0,0,0),Colors.Black,90)});var over=new Canvas();over.Children.Add(dot);plane.Children.Add(over);View.Children.Add(plane);
  void at(MouseEventArgs e){var p=e.GetPosition(plane);sat=Math.Clamp(p.X/Wide,0,1);val=1-Math.Clamp(p.Y/Tall,0,1);if(alpha==0){alpha=1;clear.Value=1;}Send();}
  plane.MouseLeftButtonDown+=(_,e)=>{plane.CaptureMouse();at(e);e.Handled=true;};plane.MouseMove+=(_,e)=>{if(plane.IsMouseCaptured)at(e);};plane.MouseLeftButtonUp+=(_,e)=>{plane.ReleaseMouseCapture();e.Handled=true;};
  var rainbow=Shade.Line(Colors.Red,Colors.Red,0);rainbow.GradientStops.Clear();for(int i=0;i<=6;i++)rainbow.GradientStops.Add(new(Rgb(i*60,1,1),i/6d));
  FrameworkElement strip(Slider s,Brush under,string name){var g=new Grid{Margin=new Thickness(0,10,0,0)};g.Children.Add(new Border{Height=10,CornerRadius=new CornerRadius(5),Background=under,Margin=new Thickness(4,0,4,0),VerticalAlignment=VerticalAlignment.Center});AutomationProperties.SetName(s,name);s.SetResourceReference(FrameworkElement.StyleProperty,"BareSlider");g.Children.Add(s);return g;}
  View.Children.Add(strip(hues,rainbow,"Hue"));View.Children.Add(strip(clear,Shade.Line(Color.FromArgb(40,255,255,255),Colors.White,0),"Opacity of this color"));hues.ValueChanged+=(_,_)=>{if(busy)return;hue=hues.Value;Send();};clear.ValueChanged+=(_,_)=>{if(busy)return;alpha=clear.Value;Send();};
  var row=new DockPanel{Margin=new Thickness(0,10,0,0)};if(fromSlide!=null){var take=Ui.Named(new Button{Content=Ui.Glyph("\uEF3C",14),Width=32,Margin=new Thickness(6,0,0,0)},"Take a color from the slide");take.Click+=(_,_)=>fromSlide();DockPanel.SetDock(take,Dock.Right);row.Children.Add(take);}
  Ui.Named(code,"Color code","A color name or #RRGGBB. Use #AARRGGBB for transparency.");code.TextChanged+=(_,_)=>{if(!busy&&Parse(code.Text) is Color c){Read(c);Now=code.Text;Show(false);change(Now);}};row.Children.Add(code);View.Children.Add(row);
  WrapPanel chips(IEnumerable<string> colors){var w=new WrapPanel{Margin=new Thickness(-2,8,-6,0)};foreach(var c in colors){var none=Parse(c) is {A:0};var b=Ui.Named(new Button{Width=25,Height=25,MinHeight=0,Padding=new Thickness(0),Margin=new Thickness(2),Background=none?Ui.Field:(Brush)new BrushConverter().ConvertFromString(c)!,BorderBrush=Ui.Edge,Content=none?new Line{X1=0,Y1=14,X2=14,Y2=0,Stroke=Ui.Bad,StrokeThickness=2}:null},none?"Transparent":c);b.Click+=(_,_)=>Set(c);w.Children.Add(b);}return w;}
  View.Children.Add(chips(Palette));if(recent.Count>0){View.Children.Add(Ui.Words("Used lately",11,Ui.Soft));View.Children.Add(chips(recent));}
  if(Parse(start) is Color first)Read(first);Show(true);
 }
 internal void Set(string c){if(Parse(c) is not Color made)return;Read(made);Now=c;Show(true);change(c);}
 internal static Color? Parse(string? text){try{return new BrushConverter().ConvertFromString(text??"") is SolidColorBrush b?b.Color:null;}catch(Exception e) when(e is FormatException or NotSupportedException){return null;}}
 void Send(){var c=Rgb(hue,sat,val);Now=alpha>=.999?$"#{c.R:X2}{c.G:X2}{c.B:X2}":$"#{(byte)Math.Round(alpha*255):X2}{c.R:X2}{c.G:X2}{c.B:X2}";Show(true);change(Now);}
 void Show(bool text){busy=true;square.Background=new SolidColorBrush(Rgb(hue,1,1));Canvas.SetLeft(dot,sat*Wide-7);Canvas.SetTop(dot,(1-val)*Tall-7);hues.Value=hue;clear.Value=alpha;if(text)code.Text=Now;busy=false;}
 void Read(Color c){
  double r=c.R/255d,g=c.G/255d,b=c.B/255d,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),d=max-min;val=max;sat=max==0?0:d/max;alpha=c.A/255d;if(d>0)hue=(max==r?(g-b)/d+(g<b?6:0):max==g?(b-r)/d+2:(r-g)/d+4)*60;
 }
 internal static Color Rgb(double h,double s,double v){double f(double n){double k=(n+h/60)%6;return v-v*s*Math.Max(0,Math.Min(k,Math.Min(4-k,1)));}return Color.FromRgb((byte)Math.Round(f(5)*255),(byte)Math.Round(f(3)*255),(byte)Math.Round(f(1)*255));}
 internal static ColorPicker Bare(string start,Action<string> change)=>new(start,change,null);
 /// <summary>Every change is shown at once. The last one is kept when the picker closes.</summary>
 internal static Popup Open(FrameworkElement at,string start,ResourceDictionary look,Action<string> change,Action done,Action<Popup>? fromSlide=null){
  Popup pop=null!;var made=new ColorPicker(start,change,fromSlide==null?null:()=>{fromSlide(pop);});pop=Ui.Pop(at,made.View,look);
  pop.Closed+=(_,_)=>{if(made.Now!=start&&Parse(made.Now)!=null){recent.Remove(made.Now);recent.Insert(0,made.Now);if(recent.Count>8)recent.RemoveAt(8);}done();};pop.IsOpen=true;return pop;
 }
}
