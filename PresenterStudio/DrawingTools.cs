using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Studio.Core;
namespace PresenterStudio;
// Pen and curve tools on the slide canvas. A drawing becomes one ordinary object that can be
// moved, resized, colored, animated and undone like any other.
public sealed partial class VisualEditor{
 string? drawTool;readonly List<Point> stroke=[];readonly List<PathShape.Anchor> anchors=[];bool bending;
 void Draw(string tool){CommitFields();CancelDrawing();drawTool=tool;overlays.Cursor=Cursors.Pen;canvasHost.Focus();info.Text=tool=="Pen"?"Draw on the slide. Press Esc to stop.":"Drag to bend a line. Click the first point to close it or press Enter to finish.";}
 bool CancelDrawing(){if(drawTool==null)return false;drawTool=null;stroke.Clear();anchors.Clear();bending=false;overlays.Cursor=null;overlays.ReleaseMouseCapture();Paint();return true;}
 void Place(Element e){author.Add(e);selected=e.Id;Refresh();}
 internal void FinishCurve(bool closed){
  if(drawTool!="Curve")return;var made=anchors.ToArray();anchors.Clear();bending=false;if(made.Length<2){info.Text="Place at least two points.";Paint();return;}
  Place(PathShape.FromAnchors(made,closed,"#FFFFFF",closed?0:8,closed?"#315F9C":null));CancelDrawing();info.Text="Drawing added.";
 }
 internal bool DrawDown(Point p){
  if(drawTool==null)return false;
  if(drawTool=="Pen"){stroke.Clear();stroke.Add(p);}
  else if(anchors.Count>2&&(p-new Point(anchors[0].X,anchors[0].Y)).Length<28)FinishCurve(true);
  else{anchors.Add(new(p.X,p.Y));bending=true;}
  PaintDrawing();return true;
 }
 internal bool DrawMove(Point p){
  if(drawTool==null)return false;if(drawTool=="Pen"&&stroke.Count>0)stroke.Add(p);else if(bending){var a=anchors[^1];double x=p.X-a.X,y=p.Y-a.Y;anchors[^1]=a with{HandleX=Math.Abs(x)+Math.Abs(y)<10?0:x,HandleY=Math.Abs(x)+Math.Abs(y)<10?0:y};}PaintDrawing();return true;
 }
 internal bool DrawUp(){
  if(drawTool==null)return false;bending=false;if(drawTool=="Pen"&&stroke.Count>1){var points=stroke.Select(p=>(p.X,p.Y)).ToArray();stroke.Clear();try{Place(PathShape.Freehand(points,"#FFFFFF",8));info.Text="Press Esc to stop drawing.";}catch(Exception e){info.Text=e.Message;}}else PaintDrawing();return true;
 }
 void PaintDrawing(){
  Paint();if(stroke.Count>1)overlays.Children.Add(new Polyline{Points=new PointCollection(stroke),Stroke=Brushes.White,StrokeThickness=8,StrokeLineJoin=PenLineJoin.Round});
  if(anchors.Count>1){var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(new Point(anchors[0].X,anchors[0].Y),false,false);for(int i=1;i<anchors.Count;i++){var a=anchors[i-1];var b=anchors[i];c.BezierTo(new Point(a.X+a.HandleX,a.Y+a.HandleY),new Point(b.X-b.HandleX,b.Y-b.HandleY),new Point(b.X,b.Y),true,true);}}overlays.Children.Add(new Path{Data=g,Stroke=Brushes.White,StrokeThickness=8});}
  foreach(var a in anchors){var dot=new Ellipse{Width=22,Height=22,Fill=a==anchors[0]?Brushes.Orange:Brushes.DeepSkyBlue,IsHitTestVisible=false};Canvas.SetLeft(dot,a.X-11);Canvas.SetTop(dot,a.Y-11);overlays.Children.Add(dot);if(a.HandleX!=0||a.HandleY!=0)overlays.Children.Add(new Line{X1=a.X-a.HandleX,Y1=a.Y-a.HandleY,X2=a.X+a.HandleX,Y2=a.Y+a.HandleY,Stroke=Brushes.DeepSkyBlue,StrokeThickness=3});}
 }
 void AddWeb(){
  var child=new Window{Owner=hostedOwner??this,Title=Ui.T("Web page"),Width=520,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Resources=Resources,ShowInTaskbar=false};WindowFrame.Dress(child);var panel=new StackPanel{Margin=new Thickness(16)};child.Content=panel;
  panel.Children.Add(Label("Web address"));var address=new TextBox{Text="https://"};Ui.Named(address,"Web address");panel.Children.Add(address);var note=Label("The page loads muted and signed out when the slide goes live."+(WebPages.Find()==null?" This computer needs Microsoft Edge or Google Chrome for web pages.":""));note.TextWrapping=TextWrapping.Wrap;panel.Children.Add(note);
  var row=new WrapPanel{Margin=new Thickness(0,10,0,0)};panel.Children.Add(row);var add=B("Add page",()=>{try{Place(WebElement(address.Text));child.Close();}catch(Exception e){note.Text=e.Message;}});add.IsDefault=true;var cancel=B("Cancel",child.Close);cancel.IsCancel=true;row.Children.Add(cancel);row.Children.Add(Emphasize(add));address.Loaded+=(_,_)=>{address.Focus();address.CaretIndex=address.Text.Length;};child.ShowDialog();
 }
 internal static Element WebElement(string address)=>new(Guid.NewGuid(),ShapeType.Web,WebAddress.Normalize(address),160,90,1600,900);
}
