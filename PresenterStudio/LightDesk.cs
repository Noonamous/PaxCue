using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Studio.Core;
namespace PresenterStudio;

sealed partial class LivingMaker{
 static LightPath Settings(LivingLayer l)=>l.Line??new LightPath(Width:Math.Sqrt((.05*(.03+.13*l.Size)-.00065)/.015),Glow:0,Taper:0,Ripple:.25);
 readonly CheckBox freeze=new(){Content=Ui.T("Save as still"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,18,0)};
 readonly Slider moment=new(){Minimum=0,Maximum=64,Value=37,Width=142,SmallChange=.1,LargeChange=1,ToolTip=Ui.T("Choose the beat to keep as a still image")};
 readonly ComboBox sky=Choice(LightLooks.Skies,0);
 readonly TextBlock pathTitle=Ui.Words("",13,Ui.Text,true);
 readonly UniformGrid pathCards=new(){Columns=6};
 readonly List<Button> palettes=new();
 readonly WrapPanel quick=new();
 readonly Button nodes=new(){Padding=new Thickness(10,4,10,4),MinHeight=30};
 readonly CheckBox original=new(){Content=Ui.T("Original colors"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,18,0)};
 int handle=-1;bool sculpt;Guid? editId;
 internal void ApplyPalette(int i){
  var p=LightLooks.Palettes[i];
  colors=[p.A,p.B,p.Top,p.Bottom,"#FFFFFF","#FFBD8C"];color=0;
  var next=Design.Layers.Select(l=>l.Picture!=null||l.Pushing?l:
    l.Kind is "Sparks" or "Stars" or "Embers"?l with{Color=p.B}:
    l with{Color=p.A,Color2=l.Color2!=null||l.Kind=="Strings"?p.B:null}).ToArray();
  Change(Design with{Top=p.Top,Bottom=p.Bottom,Layers=next});
  said.Text=Ui.T("Palette applied to the whole design. Undo restores your colors.");
 }
 void PalettePanel(StackPanel panel){
  panel.Children.Add(Head("Design palette"));
  var grid=new UniformGrid{Columns=2,Margin=new Thickness(-2,4,-2,0)};panel.Children.Add(grid);
  for(int i=0;i<LightLooks.Palettes.Length;i++){
   int n=i;var p=LightLooks.Palettes[i];
   var button=Key("",()=>ApplyPalette(n),"Apply "+p.Name+" palette");
   button.ToolTip=Ui.T("Recolor the background and all paint layers");
   var line=new StackPanel{Orientation=Orientation.Horizontal};
   foreach(var color in new[]{p.Bottom,p.A,p.B})
    line.Children.Add(new Border{Width=11,Height=16,Margin=new Thickness(0,0,1,0),CornerRadius=new CornerRadius(2),Background=Ink(color)});
   var t=Ui.Words(p.Name,11.5);t.Margin=new Thickness(6,0,0,0);line.Children.Add(t);
   button.Content=line;button.HorizontalContentAlignment=HorizontalAlignment.Left;
   button.Margin=new Thickness(2);button.Padding=new Thickness(6,5,4,5);grid.Children.Add(button);palettes.Add(button);
  }
  panel.Children.Add(Labelled("Gradient",sky));
  sky.SelectionChanged+=(_,_)=>{if(!filling&&sky.SelectedIndex>=0)Try(()=>Change(Design with{Sky=sky.SelectedIndex}));};
 }
 void LightBar(Grid room,WrapPanel footer){
  freeze.ToolTip=Ui.T("Store a fixed frame on every slide using this design");
  freeze.Click+=(_,_)=>Try(()=>Change(Design with{Hold=freeze.IsChecked==true}));
  original.ToolTip=Ui.T("Preview without the song tint. Changes here never affect the live slide.");
  original.Click+=(_,_)=>Draw();footer.Children.Insert(1,original);footer.Children.Insert(2,freeze);
  Ui.Named(moment,"Still frame");footer.Children.Insert(3,moment);
  moment.ValueChanged+=(_,_)=>{if(!filling&&Design.Hold)Try(()=>Change(Design with{Moment=Math.Round(moment.Value,2)},"moment"));};
  var column=new DockPanel{Margin=new Thickness(16,10,16,10)};
  var header=new DockPanel();DockPanel.SetDock(header,Dock.Top);column.Children.Add(header);
  var add=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(add,Dock.Right);header.Children.Add(add);
  var plus=Key("+ Light path",()=>Add(LightLooks.Line(0,0,new()) with{Color=colors[color],Color2=colors[(color+1)%colors.Length]}),"Add a flowing set of lines");
  plus.Background=Ui.Blue;plus.Foreground=Brushes.White;add.Children.Add(plus);
  var dust=Key("+ Particles",()=>Add(LightLooks.Dust(colors[color])),"Add a field of floating points");dust.Margin=new Thickness(6,0,0,0);add.Children.Add(dust);
  var badge=Ui.Words("DESIGN PREVIEW",11.5,Ui.Soft,true);badge.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(badge);
  var strip=new StackPanel{Margin=new Thickness(0,8,0,0)};
  DockPanel.SetDock(strip,Dock.Bottom);column.Children.Add(strip);
  var caption=new DockPanel{Margin=new Thickness(0,0,0,5)};
  DockPanel.SetDock(quick,Dock.Right);caption.Children.Add(quick);
  nodes.Margin=new Thickness(4,0,0,0);nodes.Click+=(_,_)=>{bool next=!sculpt;Take(tool);editId=picked;sculpt=next;UpdateLightBar();Lines();};
  quick.Children.Add(nodes);
  pathTitle.VerticalAlignment=VerticalAlignment.Center;caption.Children.Add(pathTitle);strip.Children.Add(caption);
  strip.Children.Add(pathCards);
  for(int i=0;i<LightLooks.Paths.Length;i++){
   int n=i;var b=Key("",()=>{if(Chosen is {Kind:"Strings"})Set(l=>l with{Path=LightLooks.Routes[n]},"shape"+n);
    else Add(LightLooks.Line(n,0,new()) with{Color=colors[color],Color2=colors[(color+1)%colors.Length]});},"Path "+LightLooks.Paths[n]);
   var art=new StackPanel();var canvas=new Canvas{Width=90,Height=39,ClipToBounds=true};
   for(int k=0;k<3;k++){
    var trail=new Polyline{Stroke=Ink(new[]{"#5CA4DE","#9FDEEF","#F4D6A5"}[k]),StrokeThickness=1.35};
    foreach(var v in LivingPath.Curve(LightLooks.Routes[n])){
     var f=k-1;trail.Points.Add(new Point(45+(v.X-.5)*(n==3?90+9*f:90),18+(v.Y-.5)*(n==3?35+7*f:36)+(n==3?0:f*4)));
    }
    canvas.Children.Add(trail);
   }
   art.Children.Add(new Viewbox{Child=canvas,Height=38,StretchDirection=StretchDirection.DownOnly});
   var text=Ui.Words(LightLooks.Paths[i],11.5);text.HorizontalAlignment=HorizontalAlignment.Center;art.Children.Add(text);
   b.Content=art;b.Padding=new Thickness(1,4,1,5);b.Margin=new Thickness(2);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;pathCards.Children.Add(b);
  }
  room.Margin=new Thickness(0,10,0,0);column.Children.Add(room);((Panel)Content).Children.Add(column);
 }
 void UpdateLightBar(){
  filling=true;sky.SelectedIndex=Design.Sky;freeze.IsChecked=Design.Hold;moment.Visibility=Design.Hold?Visibility.Visible:Visibility.Collapsed;moment.Value=Design.Moment??37;filling=false;
  var line=Chosen is {Kind:"Strings"};
  bool canEdit=Chosen?.Path!=null;
  if(!canEdit||editId!=picked)sculpt=false;
  if(sculpt)stage.Cursor=Cursors.Cross;else if(stage.Cursor==Cursors.Cross&&tool!="Pick color")stage.Cursor=tool=="Move"?Cursors.SizeAll:Cursors.None;
  pathTitle.Text=Ui.T(line?"Path shape":"Add a light path");
  nodes.Visibility=canEdit?Visibility.Visible:Visibility.Collapsed;
  nodes.Content=Ui.T(sculpt?"Done editing":"Edit points");Ui.Named(nodes,sculpt?"Done editing":"Edit points");
  nodes.Background=sculpt?Ui.Blue:Ui.Control;
  for(int i=0;i<palettes.Count;i++){
   var p=LightLooks.Palettes[i];palettes[i].BorderBrush=p.Top==Design.Top&&p.Bottom==Design.Bottom?Ui.Blue:Ui.Edge;
  }
  for(int i=0;i<pathCards.Children.Count;i++){
   bool active=line&&Chosen!.Path==LightLooks.Routes[i];
   var b=(Button)pathCards.Children[i];b.Background=active?Ink("#203B56"):Ui.Control;b.BorderBrush=active?Ink("#6BABDF"):Ui.Edge;
   AutomationProperties.SetItemStatus(b,active?"Selected":"");
  }
  pace.IsEnabled=!Design.Hold;
 }
 // Handles show the editable spine before procedural motion and ripple.
 Point Map(Point p,bool reverse)=>Position(p,Chosen?.Line,reverse);
 static Point Position(Point p,LightPath? line,bool reverse=false){
  if(line==null)return p;
  var l=line;double scale=Math.Pow(2,(l.Zoom-.5)*2);
  double a=(l.Angle-.5)*Math.PI*2,c=Math.Cos(a),s=Math.Sin(a),ar=16d/9;
  double x=(p.X-(reverse?l.X:.5))*ar,y=p.Y-(reverse?l.Y:.5);
  return reverse?new(.5+(x*c+y*s)/scale/ar,.5+(y*c-x*s)/scale):new(l.X+(x*c-y*s)*scale/ar,l.Y+(y*c+x*s)*scale);
 }
 bool TouchHandle(Point p){
  if(!sculpt||Chosen?.Path==null)return false;
  var path=LivingPath.Points(Chosen.Path);
  double best=20;
  for(int i=0;i<path.Length;i++){
   var q=Map(new(path[i].X,path[i].Y),false);
   var delta=new Vector((Math.Clamp(q.X,0,1)-p.X)*stage.ActualWidth,(Math.Clamp(q.Y,0,1)-p.Y)*stage.ActualHeight);
   if(delta.Length<best){best=delta.Length;handle=i;}
  }
  if(handle>=0){before=Design;pressed=p;}
  else said.Text=Ui.T("Drag a point to reshape the path. The guide shows its resting position.");
  return true;
 }
 void DragHandle(Point p){
  if(before==null||handle<0||picked==null)return;
  var original=before.Layers.Single(l=>l.Id==picked);
  var points=LivingPath.Points(original.Path!).ToArray();
  var a=Map(pressed,true);var b=Map(p,true);var v=points[handle];
  bool closed=points.Length>2&&points[0]==points[^1];
  points[handle]=(Math.Clamp(v.X+b.X-a.X,-.2,1.2),Math.Clamp(v.Y+b.Y-a.Y,-.2,1.2),v.W);
  if(closed&&(handle==0||handle==points.Length-1))points[0]=points[^1]=points[handle];
  Design=With(picked.Value,l=>l with{Path=LivingPath.Write(points)});Draw();Lines();
 }
 void Handles(double w,double h){
  if(!sculpt||Chosen?.Path==null)return;
  var curve=new Polyline{Stroke=Brushes.White,StrokeThickness=1,Opacity=.8,StrokeDashArray=[3,3]};
  foreach(var v in LivingPath.Curve(Chosen.Path)){var q=Map(new(v.X,v.Y),false);curve.Points.Add(new Point(q.X*w,q.Y*h));}
  over.Children.Add(curve);
  foreach(var v in LivingPath.Points(Chosen.Path)){
   var q=Map(new(v.X,v.Y),false);
   var dot=new Ellipse{Width=13,Height=13,Stroke=Brushes.White,StrokeThickness=2,Fill=Ui.Blue};
   Canvas.SetLeft(dot,Math.Clamp(q.X*w,7,Math.Max(7,w-7))-6.5);Canvas.SetTop(dot,Math.Clamp(q.Y*h,7,Math.Max(7,h-7))-6.5);over.Children.Add(dot);
  }
 }
}
