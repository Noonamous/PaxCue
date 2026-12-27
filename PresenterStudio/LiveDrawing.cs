using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Studio.Core;
namespace PresenterStudio;
// Pen marks over the live audience picture, for circling a word during a sermon.
// They sit on top of the message layer, are never saved, and go away when this window closes.
public partial class MainWindow{
 Window? drawingWindow;Action<IEnumerable<Point>>? drawStroke;
 void LiveDrawing(){
  if(drawingWindow!=null){drawingWindow.Activate();return;}
  var root=new DockPanel{Margin=new Thickness(12)};var w=new Window{Title="Draw on the live screen",Owner=this,Width=1000,Height=660,MinWidth=560,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Resources=Resources,Content=root};WindowFrame.Dress(w);drawingWindow=w;
  var marks=new List<Element>();string ink="#FFE45C";double width=8;bool highlight=false;var view=new Surface{Bus=media,LiveFrame=CurrentInput};var pad=new Canvas{Background=Brushes.Transparent,Cursor=Cursors.Pen};
  void send(){engine.Annotate(marks.Count==0?null:new Scene("Live drawing",marks.ToArray()));}
  var tools=new WrapPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
  foreach(var (name,color) in new[]{("Yellow","#FFE45C"),("White","#FFFFFF"),("Red","#FF5A4F"),("Green","#66D98A"),("Blue","#5EB3FF"),("Black","#101010")}){var b=new Button{Width=30,Height=28,Background=Tone(color),Margin=new Thickness(0,0,5,0),ToolTip=name};AutomationProperties.SetName(b,name+" pen");b.Click+=(_,_)=>ink=color;tools.Children.Add(b);}
  var size=new ComboBox{ItemsSource=new[]{"Fine","Medium","Thick","Highlighter"},SelectedIndex=1,Width=110,Margin=new Thickness(5,0,8,0)};AutomationProperties.SetName(size,"Pen size");size.SelectionChanged+=(_,_)=>{highlight=size.SelectedIndex==3;width=new[]{4d,8,16,44}[size.SelectedIndex];};tools.Children.Add(size);
  tools.Children.Add(Mini("Undo mark",()=>{if(marks.Count>0){marks.RemoveAt(marks.Count-1);send();}}));tools.Children.Add(Mini("Clear marks",()=>{marks.Clear();send();}));tools.Children.Add(Mini("Done",w.Close));
  var hint=Small("Drag to draw. The audience sees each mark when you let go. Closing this window removes every mark.",12);DockPanel.SetDock(hint,Dock.Bottom);root.Children.Add(hint);
  var stage=new Grid{Width=1920,Height=1080,ClipToBounds=true};stage.Children.Add(view);stage.Children.Add(pad);root.Children.Add(new Viewbox{Child=stage,Margin=new Thickness(0,0,0,8)});
  void add(IEnumerable<Point> points){try{var e=PathShape.Freehand(points.Select(p=>(p.X,p.Y)).ToArray(),ink,width);if(marks.Count>=200)throw new InvalidOperationException("Clear some marks before drawing more.");marks.Add(highlight?e with{Opacity=.4}:e);send();}catch(Exception x){hint.Text=x.Message;}}
  drawStroke=add;Polyline? line=null;
  pad.MouseLeftButtonDown+=(_,e)=>{line=new Polyline{Stroke=Tone(ink),StrokeThickness=width,Opacity=highlight?.4:1,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};line.Points.Add(e.GetPosition(pad));pad.Children.Add(line);pad.CaptureMouse();};
  pad.MouseMove+=(_,e)=>{if(line!=null&&e.LeftButton==MouseButtonState.Pressed)line.Points.Add(e.GetPosition(pad));};
  void finish(){if(line is not Polyline done)return;line=null;pad.Children.Clear();pad.ReleaseMouseCapture();if(done.Points.Count>1)add(done.Points);}
  pad.MouseLeftButtonUp+=(_,_)=>finish();pad.LostMouseCapture+=(_,_)=>finish();
  // Anything that removes the marks from the program, such as Clear all, empties the pad too.
  void changed(Snapshot s){if(s.Drawing==null&&marks.Count>0)marks.Clear();view.Draw(s);}
  engine.Changed+=changed;view.Draw(engine.State);
  w.PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.Escape){if(size.IsDropDownOpen)return;w.Close();e.Handled=true;return;}
   var focus=InputFocus(e.OriginalSource as DependencyObject);
   // A pen button, thickness picker or slider owns its navigation keys and Space.
   e.Handled=DispatchOperatorKey(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers,e.IsRepeat,
    focus==OperatorInputFocus.Show?OperatorInputFocus.Show:OperatorInputFocus.Editing);
  };
  w.Closed+=(_,_)=>{engine.Changed-=changed;view.StopRenderingTimers();drawingWindow=null;drawStroke=null;if(engine.State.Drawing!=null)engine.Annotate(null);};if(verify){w.Opacity=0;w.ShowActivated=false;}w.Show();
 }
}
