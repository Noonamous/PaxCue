using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace PresenterStudio;
// The slide canvas: rulers, zoom, floating tools, and the pages a hosting screen can add to the inspector.
public sealed partial class VisualEditor{
 Viewbox fit=null!;ScrollViewer scroller=null!;TabItem presentationTab=null!;FrameworkElement toolStrip=null!,finishBar=null!,historyBar=null!;Action saveNow=()=>{};
 readonly StackPanel build=new(){Margin=new Thickness(14,4,14,14)};readonly ContentControl presentationPage=new(){Focusable=false,Margin=new Thickness(14,4,14,14)},slideExtras=new(){Focusable=false},notes=new(){Focusable=false};readonly TextBlock buildLabel=new(){FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,8,0,2)};
 readonly Slider zoom=new(){Minimum=.5,Maximum=6,Value=1,Width=120,VerticalAlignment=VerticalAlignment.Center,ToolTip="Zoom"};readonly TextBlock spot=new(){Foreground=Muted,VerticalAlignment=VerticalAlignment.Center,MinWidth=86,TextAlignment=TextAlignment.Right,Margin=new Thickness(8,0,12,0)};
 static ScrollViewer Page(FrameworkElement content)=>new(){Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
 internal static void TextTip(TextBlock label){
#if MAC
  label.ToolTip=label.Text;
  label.PropertyChanged+=(_,e)=>{if(e.Property==Avalonia.Controls.TextBlock.TextProperty)label.ToolTip=label.Text;};
#else
  label.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){Source=label});
#endif
 }
 internal void SetPresentation(FrameworkElement page){presentationPage.Content=page;presentationTab.Visibility=Visibility.Visible;}
 internal void SetSlide(FrameworkElement fields,FrameworkElement notesPane,TextBox note){
  slideExtras.Content=fields;notes.Content=notesPane;
  // Resize the field itself so its border, scrollbar and bottom line remain reachable.
  if(notes.Parent is FrameworkElement host)host.SizeChanged+=(_,_)=>note.Height=host.ActualHeight<430?44:64;
 }
 internal void SaveNow()=>saveNow();
 internal void Say(string text)=>info.Text=text;
 /// <summary>Moves undo, arrange, cancel and save into the hosting screen's title strip, leaving more height for the slide.</summary>
 internal void MoveActions(Panel to){foreach(var e in new[]{historyBar,finishBar}){((Panel)e.Parent).Children.Remove(e);to.Children.Add(e);}toolStrip.Visibility=Visibility.Collapsed;}
 void ZoomBy(double by)=>zoom.Value=Math.Abs(zoom.Value*by-1)<.08?1:Math.Clamp(zoom.Value*by,zoom.Minimum,zoom.Maximum);
 FrameworkElement FooterRow(){
  AutomationProperties.SetName(zoom,"Zoom");var row=new DockPanel{Height=38};var right=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,8,0)};DockPanel.SetDock(right,Dock.Right);row.Children.Add(right);right.Children.Add(spot);
  Button flag(string text,string tip,Func<bool> now,Action flip){Button b=null!;void show(){b.Background=now()?On:Nothing;AutomationProperties.SetItemStatus(b,now()?"On":"Off");}b=Tool(Ui.Words(text),text,()=>{flip();show();marks.InvalidateVisual();},72,tip);b.Height=28;show();return b;}
  right.Children.Add(flag("Guides","Lines that help objects line up while you drag. Hold Ctrl to drag freely.",()=>guidesOn,()=>guidesOn=!guidesOn));right.Children.Add(flag("Grid","A 64 pixel grid. Objects move in steps of 16.",()=>gridOn,()=>gridOn=!gridOn));right.Children.Add(flag("Margins","The area that is safe on every screen, and the middle of the slide.",()=>safeOn,()=>safeOn=!safeOn));right.Children.Add(Ui.Rule(16));
  Button small(string glyph,string name,Action run){var b=Tool(Ui.Glyph(glyph,11),name,run,28);b.Height=28;return b;}right.Children.Add(small("\uE738","Zoom out",()=>ZoomBy(.8)));right.Children.Add(zoom);right.Children.Add(small("\uE710","Zoom in",()=>ZoomBy(1.25)));var percent=Ui.Words("Fit");var whole=Tool(percent,"Show the whole slide",()=>zoom.Value=1,50,"Show the whole slide (Ctrl+0)");whole.Height=28;right.Children.Add(whole);
  VisualEditor.TextTip(info);zoom.ValueChanged+=(_,_)=>{percent.Text=zoom.Value==1?Ui.T("Fit"):$"{zoom.Value*100:0}%";FitCanvas();};row.Children.Add(info);return row;
 }
 void BuildCanvas(FrameworkElement slide){
  canvasHost.ColumnDefinitions.Add(new(){Width=new GridLength(18)});canvasHost.ColumnDefinitions.Add(new());canvasHost.RowDefinitions.Add(new(){Height=new GridLength(18)});canvasHost.RowDefinitions.Add(new());
  scroller=new ScrollViewer{Content=fit,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};Grid.SetColumn(scroller,1);Grid.SetRow(scroller,1);canvasHost.Children.Add(scroller);
  var across=new Ruler(slide,false);Grid.SetColumn(across,1);canvasHost.Children.Add(across);var down=new Ruler(slide,true);Grid.SetRow(down,1);canvasHost.Children.Add(down);canvasHost.Children.Add(new Border{Background=Side});
  scroller.SizeChanged+=(_,_)=>FitCanvas();scroller.ScrollChanged+=(_,_)=>{across.InvalidateVisual();down.InvalidateVisual();marks.InvalidateVisual();};
  // Ctrl and the wheel zoom around the pointer. Space, or the middle button, moves the view.
  scroller.PreviewMouseWheel+=(_,e)=>{if(Keyboard.Modifiers==ModifierKeys.Shift){scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset-e.Delta);e.Handled=true;return;}if(Keyboard.Modifiers!=ModifierKeys.Control)return;var at=e.GetPosition(slide);var was=e.GetPosition(scroller);ZoomBy(e.Delta>0?1.15:1/1.15);scroller.UpdateLayout();var now=slide.TranslatePoint(at,scroller);scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset+now.X-was.X);scroller.ScrollToVerticalOffset(scroller.VerticalOffset+now.Y-was.Y);e.Handled=true;};
  scroller.PreviewMouseDown+=(_,e)=>{if(e.ChangedButton!=MouseButton.Middle&&!(spaceDown&&e.ChangedButton==MouseButton.Left))return;panning=true;panFrom=e.GetPosition(canvasHost);panAt=new(scroller.HorizontalOffset,scroller.VerticalOffset);scroller.CaptureMouse();e.Handled=true;};
  scroller.PreviewMouseMove+=(_,e)=>{if(!panning)return;var p=e.GetPosition(canvasHost);scroller.ScrollToHorizontalOffset(panAt.X+panFrom.X-p.X);scroller.ScrollToVerticalOffset(panAt.Y+panFrom.Y-p.Y);};scroller.PreviewMouseUp+=(_,e)=>{if(!panning)return;panning=false;scroller.ReleaseMouseCapture();e.Handled=true;};scroller.LostMouseCapture+=(_,_)=>panning=false;
  overlays.MouseMove+=(_,e)=>{var p=e.GetPosition(overlays);spot.Text=$"{p.X:0}, {p.Y:0}";};overlays.MouseLeave+=(_,_)=>spot.Text="";
 }
 // The whole slide fits when the zoom is at its middle setting.
 void FitCanvas(){
  if(scroller==null||scroller.ActualWidth<60||scroller.ActualHeight<60)return;
  var bars=zoom.Value>1?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden;
  scroller.VerticalScrollBarVisibility=scroller.HorizontalScrollBarVisibility=bars;
  double side=scroller.ActualHeight<420?15:28;var scale=Math.Max(.05,Math.Min((scroller.ActualWidth-side*2-2)/1920,(scroller.ActualHeight-side*2-2)/1080))*zoom.Value;fit.Margin=new Thickness(side);fit.Width=1920*scale;fit.Height=1080*scale;marks.InvalidateVisual();
 }
 sealed class Ruler(FrameworkElement slide,bool upright):DrawnElement{
  static readonly Pen Tick=Frozen();static readonly Typeface Face=new("Segoe UI");static readonly Brush Back=Ui.Panel;
  static Pen Frozen(){var p=new Pen(Ui.C("#59606C"),1);p.Freeze();return p;}
  protected override void OnRender(DrawingContext d){
   d.DrawRectangle(Back,null,new Rect(this.RenderSize));if(!slide.Shown()||!IsVisible||PresentationSource.FromVisual(slide)==null)return;d.PushClip(new RectangleGeometry(new Rect(this.RenderSize)));
   var map=slide.TransformToVisual(this);var from=map.Transform(new Point());var to=map.Transform(new Point(1920,1080));double start=upright?from.Y:from.X,scale=upright?(to.Y-from.Y)/1080:(to.X-from.X)/1920,length=upright?1080:1920;if(scale<=0)return;
   double step=scale*50>=8?50:100;for(double at=0;at<=length+.5;at+=step){
    double x=Math.Round(start+at*scale)+.5;bool major=at%200==0;double size=major?9:4;if(upright)d.DrawLine(Tick,new Point(18-size,x),new Point(18,x));else d.DrawLine(Tick,new Point(x,18-size),new Point(x,18));
    if(!major)continue;var words=new FormattedText(at.ToString("0",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,9,Muted,1.25);
    if(upright){d.PushTransform(new RotateTransform(-90,1,x-3));d.DrawText(words,new Point(1,x-3));d.Pop();}else d.DrawText(words,new Point(x+3,-1));
   }
   d.Pop();
  }
 }
}
