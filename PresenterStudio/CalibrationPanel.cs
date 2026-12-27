using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 OutputCalibration? EditOutputCalibration(OutputCalibration initial){
  OutputCalibration? result=null;
  var dock=new DockPanel{Margin=new Thickness(18,16,18,14)};
  var w=Sheet("Software screen calibration",dock,Math.Min(968,SystemParameters.WorkArea.Width),644);
  var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
  var hint=ProductionStatus("",Warn);
  var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(43,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(57,GridUnitType.Star)});
  dock.Children.Add(grid);
  var left=new StackPanel{Margin=new Thickness(0,0,20,0)};
  var right=new StackPanel();
  void column(StackPanel panel,int index){
   var scroll=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
   Grid.SetColumn(scroll,index);grid.Children.Add(scroll);
  }
  column(left,0);column(right,1);
  var surface=new Surface{TestPattern=true,Calibration=initial,Height=210};left.Children.Add(surface);
  var rows=new (string Name,int Index,int Count)[]{("Whole picture",0,1),("Left of two",0,2),("Right of two",1,2),("Left of three",0,3),("Middle of three",1,3),("Right of three",2,3)};
  var row0=ProductionField(new ComboBox{ItemsSource=rows.Select(r=>T(r.Name)).ToArray(),SelectedIndex=Math.Max(0,Array.FindIndex(rows,r=>{
   var q=new OutputCalibration().InRow(r.Index,r.Count);
   return Math.Abs(q.SpanSize-initial.SpanSize)<1e-6&&Math.Abs(q.SpanX-initial.SpanX)<1e-6;
  }))},"Projector position");
  left.Children.Add(Heading("Projector position"));left.Children.Add(row0);
  // Pair the two controls for each edge or corner. Keep the preview and the save action in view.
  DockPanel line(StackPanel group,string title,double width=108){
   var line=new DockPanel{MinHeight=31};
   var label=Small(title,12,TextMain);label.Width=width;label.ToolTip=T(title);
   DockPanel.SetDock(label,Dock.Left);line.Children.Add(label);group.Children.Add(line);
   return line;
  }
  Slider field(Panel row,string label,double val,double min,double max){
   var field=new DockPanel{Margin=new Thickness(row.Children.Count>0&&row is UniformGrid?20:6,0,0,0)};
   var read=Ui.Words(val.ToString("0.00"),12,TextMain);read.Width=42;read.TextAlignment=TextAlignment.Right;
   DockPanel.SetDock(read,Dock.Right);field.Children.Add(read);
   var slider=ProductionField(new Slider{Minimum=min,Maximum=max,Value=val,TickFrequency=.01,SmallChange=.01,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center},label);
   field.Children.Add(slider);row.Children.Add(field);slider.ValueChanged+=(_,_)=>read.Text=slider.Value.ToString("0.00");
   return slider;
  }
  var bandLine=line(left,"Band position");
  var band=field(bandLine,"Band position",initial.HasSpan?initial.SpanY/(1-initial.SpanSize):.5,0,1);
  var spanHelp=Note("Overlap adjacent projectors by 10%. Keep text inside the visible band.");left.Children.Add(spanHelp);
  var br=field(line(left,"Brightness"),"Brightness",initial.Brightness,.1,1);
  var red=field(line(left,"Red gain"),"Red gain",initial.RedGain,0,1.5);
  var green=field(line(left,"Green gain"),"Green gain",initial.GreenGain,0,1.5);
  var blue=field(line(left,"Blue gain"),"Blue gain",initial.BlueGain,0,1.5);
  var gamma=field(line(left,"Gamma"),"Gamma",initial.Gamma,.5,2.5);
  left.Children.Add(Note("Color and gamma apply only to the audience program in SDR."));
  void headings(string group,string a,string b){
   var row=line(right,group);var labels=new UniformGrid{Rows=1,Columns=2};
   foreach(var text in new[]{a,b}){
    var label=Ui.Words(text,12,TextMuted,true);label.Margin=new Thickness(labels.Children.Count>0?20:6,0,0,0);labels.Children.Add(label);
   }
   row.Children.Add(labels);
  }
  (Slider,Slider) pair(string label,string a,string b,double first,double second,bool corner=false){
   var row=line(right,label);var group=new UniformGrid{Rows=1,Columns=2};
   row.Children.Add(group);double min=corner?-.4:0,max=corner?.4:.35;
   return(field(group,T(label)+", "+T(a),first,min,max),field(group,T(label)+", "+T(b),second,min,max));
  }
  headings("Edge","Mask","Feather");
  var (ml,fl)=pair("Left","Mask","Feather",initial.MaskLeft,initial.FeatherLeft);
  var (mt,ft)=pair("Top","Mask","Feather",initial.MaskTop,initial.FeatherTop);
  var (mr,fr)=pair("Right","Mask","Feather",initial.MaskRight,initial.FeatherRight);
  var (mb,fb)=pair("Bottom","Mask","Feather",initial.MaskBottom,initial.FeatherBottom);
  var note=Note("Masks hide edges. Feathering softens them. Values are fractions of the screen.");
  note.Margin=new Thickness(0,6,0,16);right.Children.Add(note);
  headings("Corners","Horizontal","Vertical");
  var (c1x,c1y)=pair("Top left","Horizontal","Vertical",initial.TopLeftX,initial.TopLeftY,true);
  var (c2x,c2y)=pair("Top right","Horizontal","Vertical",initial.TopRightX,initial.TopRightY,true);
  var (c3x,c3y)=pair("Bottom left","Horizontal","Vertical",initial.BottomLeftX,initial.BottomLeftY,true);
  var (c4x,c4y)=pair("Bottom right","Horizontal","Vertical",initial.BottomRightX,initial.BottomRightY,true);
  var flipX=new CheckBox{Content=T("Mirror horizontally"),IsChecked=initial.FlipHorizontal,Foreground=TextMain,Margin=new Thickness(0,0,18,0)};
  var flipY=new CheckBox{Content=T("Mirror vertically"),IsChecked=initial.FlipVertical,Foreground=TextMain};
  right.Children.Add(new WrapPanel{Margin=new Thickness(0,16,0,0),Children={flipX,flipY}});
  OutputCalibration read(){var r=rows[Math.Max(0,row0.SelectedIndex)];var q=new OutputCalibration().InRow(r.Index,r.Count);return new OutputCalibration(ml.Value,mt.Value,mr.Value,mb.Value,fl.Value,ft.Value,fr.Value,fb.Value,br.Value,flipX.IsChecked==true,flipY.IsChecked==true,red.Value,green.Value,blue.Value,gamma.Value,c1x.Value,c1y.Value,c2x.Value,c2y.Value,c3x.Value,c3y.Value,c4x.Value,c4y.Value,q.SpanX,(1-q.SpanSize)*band.Value,q.SpanSize);}
  var save=Primary(Mini("Save draft calibration",()=>{
   var c=read();if(!c.Valid){hint.Text=T("Bring the edges or corners back first.");return;}result=c;w.Close();
  }));
  var buttons=ProductionActions(Mini("Cancel",w.Close),save);buttons.Margin=new Thickness();
  DockPanel.SetDock(buttons,Dock.Right);footer.Children.Add(buttons);footer.Children.Add(hint);
  void update(){
   var c=read();save.IsEnabled=c.Valid;
   spanHelp.Visibility=bandLine.Visibility=c.HasSpan?Visibility.Visible:Visibility.Collapsed;
   if(c.Valid){surface.Calibration=c;surface.InvalidateVisual();hint.Text="";}
   else hint.Text=T("Bring the edges or corners back first.");
  }
  foreach(var slider in new[]{ml,mt,mr,mb,fl,ft,fr,fb,br,red,green,blue,gamma,c1x,c1y,c2x,c2y,c3x,c3y,c4x,c4y})slider.ValueChanged+=(_,_)=>update();band.ValueChanged+=(_,_)=>update();row0.SelectionChanged+=(_,_)=>{var r=rows[Math.Max(0,row0.SelectedIndex)];var q=new OutputCalibration().InRow(r.Index,r.Count);ml.Value=mr.Value=0;fl.Value=q.FeatherLeft;fr.Value=q.FeatherRight;update();};flipX.Checked+=(_,_)=>update();flipX.Unchecked+=(_,_)=>update();flipY.Checked+=(_,_)=>update();flipY.Unchecked+=(_,_)=>update();update();
  w.Closed+=(_,_)=>surface.StopRenderingTimers();
  if(verify){row0.SelectedIndex=1;w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("projector-row.png",w);result=read();w.Close();}else w.ShowDialog();return result;
 }
}
