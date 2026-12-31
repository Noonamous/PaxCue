using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Insertion, contextual tools, previewing a look and inspecting the edit history.
public partial class MainWindow{
 internal sealed partial class WallEditor{
  TextBlock? said;TextBox? tell;TextBlock tellSays=null!;Border? bar_,tray;Canvas? ring;Border? looks;Slider ribbon=null!;Grid historyTrack=null!;TextBlock ribbonSays=null!;bool ribbonBusy,ribbonHeld;Button wallKey=null!,drawKey=null!;ListBox reachPick=null!;Point ringAt;
  static readonly Lazy<string[]> fonts=new(()=>Fonts.SystemFontFamilies.Select(f=>f.Source).Order(StringComparer.CurrentCultureIgnoreCase).ToArray());static readonly string[] favorites=["Segoe UI","Bahnschrift","Georgia","Constantia","Trebuchet MS","Verdana","Impact","Segoe Print","Candara","Consolas"];
  Button Tap(string glyph,string? text,string tip,Action run){
   var p=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
   if(glyph!="")p.Children.Add(Ui.Glyph(glyph,15,Ui.Soft));
   if(text!=null){
    var t=Ui.Words(text,13);t.HorizontalAlignment=HorizontalAlignment.Center;
    if(glyph!="")t.Margin=new Thickness(7,0,0,0);
    p.Children.Add(t);
   }
   var b=Ui.Named(new Button{Content=p,Focusable=true,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Margin=new Thickness(1),Padding=new Thickness(9,4,9,4)},tip);
   b.Click+=(_,_)=>{Hush_();Do(run);};return b;
  }
  void BuildTools(StackPanel tools){
   // How far a change reaches, and leaving.
   reachPick=new ListBox{Style=(Style)m.Resources["Segments"],ItemsSource=new[]{T("This slide"),T("This section"),T("Whole song")},SelectedIndex=0,Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Center,ToolTip=T("How far a change of look reaches. Words only ever change on their own slide.")};AutomationProperties.SetName(reachPick,"How far a change reaches");reachPick.SelectionChanged+=(_,_)=>{if(reachPick.SelectedIndex<0)return;reach=(WallReach)reachPick.SelectedIndex;Edges();if(IsLoaded)Dispatcher.BeginInvoke(()=>{Focus();});};tools.Children.Add(reachPick);
   var classic=m.Mini("Classic editor",()=>{var (song,at)=(opened.Id,cue);Save();if(m.activeEditorMode==null)m.ChooseEditor(true,song,at);},"Save and open the classic editor");classic.Margin=new Thickness(0,0,6,0);classic.Content=T("Classic editor");tools.Children.Add(classic);var cancel=m.Mini("Cancel",Cancel);cancel.Margin=new Thickness(0,0,6,0);tools.Children.Add(cancel);var ok=Primary(m.Mini("Save & return to Show",Save));ok.Margin=new Thickness(0);tools.Children.Add(ok);
   // Along the bottom: play the edits back, ask in words, see the whole wall.
   var foot=new Grid{Height=50,Margin=new Thickness(5,0,4,0)};foot.ColumnDefinitions.Add(new(){Width=new GridLength(290)});foot.ColumnDefinitions.Add(new());foot.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
   var rewind=new DockPanel{Margin=new Thickness(8,0,10,0)};var undo=Tap("\uE7A7",null,"Undo (Ctrl+Z)",()=>Rewind(step-1));var redo=Tap("\uE7A6",null,"Redo (Ctrl+Y)",()=>Rewind(step+1));DockPanel.SetDock(redo,Dock.Right);rewind.Children.Add(undo);rewind.Children.Add(redo);
   ribbon=Ui.Named(new Slider{Minimum=0,Maximum=0,IsMoveToPointEnabled=true,SmallChange=1,LargeChange=1,Focusable=true},"Rewind","Pull to play your edits back and forth");ribbon.Style=(Style)m.Resources["BareSlider"];ribbonSays=Ui.Words("",12,Ui.Soft);VisualEditor.TextTip(ribbonSays);ribbonSays.HorizontalAlignment=HorizontalAlignment.Center;var trackBox=new Grid{VerticalAlignment=VerticalAlignment.Center};trackBox.RowDefinitions.Add(new());trackBox.RowDefinitions.Add(new());historyTrack=new Grid();historyTrack.Children.Add(new Border{Height=4,CornerRadius=new CornerRadius(2),Background=Ui.Edge,Margin=new Thickness(6,0,6,0),VerticalAlignment=VerticalAlignment.Center});historyTrack.Children.Add(ribbon);trackBox.Children.Add(historyTrack);SetRow(ribbonSays,1);trackBox.Children.Add(ribbonSays);rewind.Children.Add(trackBox);foot.Children.Add(rewind);
   ribbon.PreviewMouseLeftButtonDown+=(_,_)=>{Do(()=>{EndWords();Settle();});ribbonHeld=true;};ribbon.PreviewMouseLeftButtonUp+=(_,_)=>{if(!ribbonHeld)return;ribbonHeld=false;Do(()=>Land(ribbon.Value));};ribbon.LostMouseCapture+=(_,_)=>{if(ribbonHeld){ribbonHeld=false;Do(()=>Land(ribbon.Value));}};ribbon.ValueChanged+=(_,_)=>{if(ribbonBusy)return;if(ribbonHeld)Peek(ribbon.Value);else Do(()=>Land(ribbon.Value));};
   // Keep command text and feedback in separate columns, clear of the artwork and slide names.
   tell=Ui.Named(new TextBox{MinHeight=30,FontSize=13,Padding=new Thickness(10,4,8,4),VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center},"Say what to change","Say what to change, like: make the chorus yellow and bigger");
   var hint=Ui.Words("Say what to change (Ctrl+K)",12,Ui.Soft);hint.Margin=new Thickness(12,0,8,0);hint.IsHitTestVisible=false;
   var ask=new Grid();ask.ColumnDefinitions.Add(new());ask.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
   ask.Children.Add(tell);ask.Children.Add(hint);
   tellSays=Ui.Words("",12,Ui.Sky);VisualEditor.TextTip(tellSays);
   said=Ui.Words("",12,Ui.Text);said.Visibility=Visibility.Collapsed;
   var feedback=new Grid{Margin=new Thickness(10,0,0,0)};SetColumn(feedback,1);ask.Children.Add(feedback);
   foreach(var label in new[]{tellSays,said}){
    label.TextWrapping=TextWrapping.Wrap;label.MaxHeight=36;LiveRegions.Region(label);
    feedback.Children.Add(label);
   }
   ask.SizeChanged+=(_,_)=>feedback.MaxWidth=Math.Max(100,ask.ActualWidth*.48);
   SetColumn(ask,1);foot.Children.Add(ask);
   tell.GotKeyboardFocus+=(_,_)=>Do(()=>{EndWords();Settle();CloseFloat();});tell.TextChanged+=(_,_)=>{Tell_("");hint.Visibility=tell.Text==""?Visibility.Visible:Visibility.Collapsed;Do(()=>Hear(tell.Text));};tell.PreviewKeyDown+=(_,e)=>{if(e.Key!=Key_Enter)return;Do(Obey);e.Handled=true;};tell.LostKeyboardFocus+=(_,_)=>{if(tell.Text!=""){tell.Text="";}};
   wallKey=Tap("\uE80A","Whole wall","See every slide (Esc)",()=>{if(wholeWall)Open(cue);else WholeWall();});wallKey.Margin=new Thickness(10,0,8,0);SetColumn(wallKey,2);foot.Children.Add(wallKey);var footBox=new Border{Child=foot,Background=Ui.Ground,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,1,0,0)};SetColumnSpan(footBox,2);SetRow(footBox,2);Children.Add(footBox);
  }
  const Key Key_Enter=Key.Enter;
  Point At(FrameworkElement e)=>e.TranslatePoint(new Point(e.ActualWidth+190,e.ActualHeight/2),view);
  void SyncWallKey(){if(wallKey?.Content is StackPanel p){var t=(TextBlock)p.Children[1];t.Text=T(wholeWall?"Open the slide":"Whole wall");}}
  void Draw_(bool on){drawing=on;drawKey.Background=on?Ui.Blue:Brushes.Transparent;if(on){pick=null;Refresh();if(!Near)Open(cue);DrawTray();Tell_("Draw on the slide. Press Draw again or Esc when you are done.");}else CloseFloat();}
  // ---- The small bar beside what is chosen -----------------------------------------------------
  Guid? barFor;string barKind="";
  void Bar_(){
   var e=Near&&hold is Hold.None or Hold.Move&&!drawing?Near?Picked:null:null;if(e==null){if(bar_!=null)afloat.Children.Remove(bar_);bar_=null;barFor=null;return;}
   string kind=$"{e.Type} {e.Color} {e.Bold} {e.Italic} {e.Locked}";if(bar_==null||barFor!=e.Id||barKind!=kind){
    if(bar_!=null)afloat.Children.Remove(bar_);var row=new StackPanel{Orientation=Orientation.Horizontal};bar_=new Border{Child=row,Background=Ui.Panel,CornerRadius=new CornerRadius(18),Padding=new Thickness(4)};bar_.MouseLeftButtonDown+=(_,x)=>x.Handled=true;afloat.Children.Add(bar_);barFor=e.Id;barKind=kind;bool text=e.Type==ShapeType.Text;
    if(e.Locked)row.Children.Add(Tap("\uE785","Unlock","Unlock",()=>Lock_(false)));else{
     if(text){row.Children.Add(Tap("",  "A−","Smaller words",()=>{Resize_(s=>s/1.1);Settle();}));row.Children.Add(Tap("","A+","Bigger words",()=>{Resize_(s=>s*1.1);Settle();}));}
     if(e.Type is not(ShapeType.Image or ShapeType.Video or ShapeType.Web)){Button color=null!;color=Tap("",null,"Color",()=>ColorTray(Beside()));color.Content=new Border{Width=18,Height=18,CornerRadius=new CornerRadius(9),Background=VisualEditor.Ink(e.Color),BorderBrush=Brushes.White,BorderThickness=new Thickness(1.5)};row.Children.Add(color);}
     if(text){var bold=Tap("","B","Bold (Ctrl+B)",()=>Flip("Bold"));((TextBlock)((StackPanel)bold.Content).Children[0]).FontWeight=FontWeights.Bold;if(e.Bold)bold.Background=Ui.Blue;row.Children.Add(bold);var it=Tap("","I","Italic (Ctrl+I)",()=>Flip("Italic"));((TextBlock)((StackPanel)it.Content).Children[0]).FontStyle=FontStyles.Italic;if(e.Italic)it.Background=Ui.Blue;row.Children.Add(it);row.Children.Add(Tap("\uE8D2",null,"Font",()=>FontTray(Beside())));}
     row.Children.Add(Tap("\uE74D",null,"Remove (Delete)",Delete));var all=Tap("\uE90F","Tools","Every tool (right-click)",()=>RingAt(Beside(),e.Id));all.Background=Ui.Control;row.Children.Add(all);}
   }
   PlaceBar();
  }
  Point Beside(){if(Picked is not Element e)return new(view.ActualWidth/2,view.ActualHeight/2);var q=Screen(Current.At+new Vector(e.X+e.W/2,e.Y+e.H/2));return new(q.X,q.Y);}
  void PlaceBar(){
   if(bar_==null||Picked is not Element e)return;bar_.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));var size=bar_.DesiredSize;
   if(fitted){Canvas.SetLeft(bar_,Math.Max(0,(view.ActualWidth-size.Width)/2));Canvas.SetTop(bar_,5);return;}
   var pts=new[]{(-1,-1),(1,-1),(1,1),(-1,1)}.Select(k=>Screen(Current.At+(Vector)Knob(e,k.Item1,k.Item2))).ToArray();double top=pts.Min(p=>p.Y),bottom=pts.Max(p=>p.Y),x=pts.Average(p=>p.X)-size.Width/2;
   double y=top-size.Height-(words==null?48:10);if(y<6)y=bottom+14+size.Height<view.ActualHeight-40?bottom+14:6;Canvas.SetLeft(bar_,Math.Clamp(x,6,Math.Max(6,view.ActualWidth-size.Width-6)));Canvas.SetTop(bar_,y);
  }
  // ---- The ring --------------------------------------------------------------------------------
  sealed record Petal(string Name,string Glyph,Action Open,Func<Element,Vector,Element>? Pull=null,Func<Element,string>? Says=null);
  static double Turn(double from,double by,double low,double high)=>Math.Clamp(from+by,low,high);
  Petal[] Petals(Element? e){
   var at=ringAt;static string part(double x)=>Math.Round(x*100)+"%";
   if(e==null)return[new("Words","\uE8D2",AddWords),new("Shape","\uE97C",()=>ShapeTray(null)),new("Picture","\uE91B",()=>ChooseFile(false,f=>AddFiles(f,null))),new("Video","\uE714",()=>ChooseFile(true,f=>AddFiles(f,null))),new("Draw","\uE76D",()=>Draw_(true)),new("Background","\uE771",()=>BackTray(at)),new("Looks","\uE790",Looks),new("Paste","\uE77F",Paste),new("New slide","\uE710",AddSlide),new("Slide","\uE70F",()=>SlideTray(at))];
   var fade=new Petal("Fade","\uE7B3",()=>Tray("Fade",at,Slide_("How solid",0,1,x=>x.Opacity,(x,v)=>x with{Opacity=v},part)),(x,v)=>x with{Opacity=Math.Round(Turn(x.Opacity,v.X/260,0,1),2)},x=>part(x.Opacity));
   var shadow=new Petal("Shadow","\uE706",()=>ShadowTray(at),(x,v)=>x with{Decoration=v.Length<8?Deco(x) with{ShadowColor=null}:Deco(x) with{ShadowColor=Deco(x).ShadowColor??"#B0000000",ShadowX=Math.Round(Math.Clamp(v.X/5,-60,60)),ShadowY=Math.Round(Math.Clamp(v.Y/5,-60,60)),ShadowSoftness=Deco(x).ShadowSoftness>0?Deco(x).ShadowSoftness:10}},x=>Deco(x).ShadowColor==null?T("None"):$"{Deco(x).ShadowX:0}, {Deco(x).ShadowY:0}");
   var outline=new Petal("Outline","\uE771",()=>OutlineTray(at),(x,v)=>{double w=Math.Round(Math.Clamp(Deco(x).OutlineWidth+(v.X-v.Y)/8,0,40));return x with{Decoration=Deco(x) with{OutlineColor=w==0?null:Deco(x).OutlineColor??"#000000",OutlineWidth=w}};},x=>$"{Deco(x).OutlineWidth:0}");
   var color=new Petal("Color","\uE790",()=>ColorTray(at),(x,v)=>x with{Color=Hue(x.Color,v),GradientEnd=null,TextStyles=NoColor(x.TextStyles)},x=>x.Color.ToUpperInvariant());var more=new Petal("More","\uE712",()=>MoreTray(at));
   if(e.Type==ShapeType.Text)return[
    new("Size","\uE8E9",()=>SizeTray(at),(x,v)=>{double s=Math.Min(x.Size,Surface.FittedSize(x)+.5);return x with{Size=Math.Clamp(Math.Round(s*Math.Exp((v.X-v.Y)/230)),10,500)};},x=>$"{x.Size:0}"),color,
    new("Font","\uE8D2",()=>FontTray(at),(x,v)=>{int n=(int)Math.Round((v.X-v.Y)/34);return n==0?x:x with{Font=favorites[((Array.IndexOf(favorites,x.Font) is var k&&k>=0?k:0)+n%favorites.Length+favorites.Length)%favorites.Length]};},x=>x.Font),
    new("Spacing","\uE8E4",()=>SpaceTray(at),(x,v)=>x with{Decoration=Deco(x) with{LineSpacing=Math.Abs(v.Y)<6?Deco(x).LineSpacing:Math.Round(Turn(Deco(x).LineSpacing>0?Deco(x).LineSpacing:1.25,v.Y/160,.6,3),2),Tracking=Math.Abs(v.X)<6?Deco(x).Tracking:Math.Round(Turn(Deco(x).Tracking,v.X/6,-20,100))}},x=>$"{(Deco(x).LineSpacing>0?Deco(x).LineSpacing:1.25):0.00} / {Deco(x).Tracking:0}"),
    shadow,outline,fade,new("Align","\uE8E3",()=>AlignTray(at),(x,v)=>v.Length<14?x:Lean(x,v.X<-30?0:v.X>30?2:1,v.Y<-30?0:v.Y>30?2:1),x=>T(x.Align)+", "+T(Deco(x).Vertical=="Center"?"Middle":Deco(x).Vertical)),new("Style","\uE8DD",()=>StyleTray(at)),more];
   var corners=new Petal("Corners","\uE7FB",()=>Tray("Corners",at,Slide_("Round corners",0,500,x=>Deco(x).CornerRadius,(x,v)=>x with{Decoration=Deco(x) with{CornerRadius=v}},v=>$"{v:0}")),(x,v)=>x with{Decoration=Deco(x) with{CornerRadius=Math.Round(Turn(Deco(x).CornerRadius,v.X-v.Y,0,500))}},x=>$"{Deco(x).CornerRadius:0}");
   var soft=new Petal("Soft edge","\uE7F4",()=>Tray("Soft edge",at,Slide_("Soft edge",0,400,x=>Deco(x).SoftEdge,(x,v)=>x with{Decoration=Deco(x) with{SoftEdge=v}},v=>$"{v:0}")),(x,v)=>x with{Decoration=Deco(x) with{SoftEdge=Math.Round(Turn(Deco(x).SoftEdge,v.X-v.Y,0,400))}},x=>$"{Deco(x).SoftEdge:0}");
   var turn=new Petal("Turn","\uE7AD",()=>Tray("Turn",at,Slide_("Turn",-180,180,x=>x.Rotation,(x,v)=>x with{Rotation=v},v=>$"{v:0}°")),(x,v)=>x with{Rotation=Math.Round(Turn(x.Rotation,v.X/2,-180,180))},x=>$"{x.Rotation:0}°");
   return e.Type is ShapeType.Image or ShapeType.Video?[fade,corners,soft,turn,more]:e.Type==ShapeType.Rectangle?[color,fade,corners,turn,shadow,outline,more]:[color,fade,turn,shadow,outline,more];
  }
  static Element Lean(Element x,int across,int down)=>x with{Align=across switch{0=>"Left",2=>"Right",_=>"Center"},Decoration=Deco(x) with{Vertical=down switch{0=>"Top",2=>"Bottom",_=>"Center"}}};
  /// <summary>Sideways goes around the color wheel, up is brighter and down is darker.</summary>
  static string Hue(string from,Vector v){if(v.Length<4)return from;var c=ColorPicker.Parse(from)??Colors.White;double r=c.R/255d,g=c.G/255d,b=c.B/255d,max=Math.Max(r,Math.Max(g,b)),d=max-Math.Min(r,Math.Min(g,b)),h=d==0?45:(max==r?((g-b)/d+6)%6:max==g?(b-r)/d+2:(r-g)/d+4)*60,s=max==0?0:d/max;if(Math.Abs(v.X)>10)s=Math.Max(s,.65);h=((h+v.X*1.1)%360+360)%360;var n=ColorPicker.Rgb(h,s,Math.Clamp(max-v.Y/180,.05,1));return c.A==255?$"#{n.R:X2}{n.G:X2}{n.B:X2}":$"#{c.A:X2}{n.R:X2}{n.G:X2}{n.B:X2}";}
  static readonly ControlTemplate round=Round_();
  static ControlTemplate Round_(){var t=new ControlTemplate(typeof(Button));var b=new FrameworkElementFactory(typeof(Border));b.SetValue(Border.CornerRadiusProperty,new CornerRadius(33));b.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});b.SetValue(Border.BorderThicknessProperty,new Thickness(1));b.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));t.VisualTree=b;return t;}
  internal void RingAt(Point p,Guid? on=null){
   bool letters=Letters_;if(!letters)EndWords();Settle();CloseFloat();if(drawing)Draw_(false);var w=World(p);if(on==null&&!letters){if(CardAt(w) is Card c&&c.Id!=cue)Choose(c.Id);pick=Near&&CardAt(w)==Current?Under_(w-(Vector)Current.At)?.Id:null;Refresh();}
   var e=Picked;if(e?.Locked==true){Bar_();Tell_("This is locked. Press Unlock to change it.");return;}var petals=Petals(e);if(letters)petals=petals.Where(x=>x.Name is "Size" or "Color" or "Font" or "Style").ToArray();
   const double far=116,half=33;
   // The compact taskbar and inspector leave less room than the full ring.
   double fit=Math.Clamp(Math.Min(view.ActualWidth,view.ActualHeight)/(2*(far+half+8)),.1,1);
   double edge=(far+half+8)*fit;
   var mid=new Point(Math.Clamp(p.X,edge,Math.Max(edge,view.ActualWidth-edge)),Math.Clamp(p.Y,edge,Math.Max(edge,view.ActualHeight-edge)));ringAt=mid;petals=letters?petals:Petals(e);ring=new Canvas{RenderTransform=new ScaleTransform(fit,fit,mid.X,mid.Y)};afloat.Children.Add(ring);if(bar_!=null)bar_.Visibility=Visibility.Hidden;
   var disc=new Border{Width=112,Height=112,CornerRadius=new CornerRadius(56),Background=Ui.House,BorderBrush=Ui.Edge,BorderThickness=new Thickness(1)};var name=Ui.Words(e==null?"Add":e.Type==ShapeType.Text?letters?"These letters":"Words":e.Type is ShapeType.Image?"Picture":e.Type==ShapeType.Video?"Video":"Shape",13,null,true);name.HorizontalAlignment=HorizontalAlignment.Center;name.MaxWidth=98;name.TextWrapping=TextWrapping.Wrap;name.TextAlignment=TextAlignment.Center;var value=Ui.Words("",11,Ui.Soft);value.Visibility=Visibility.Collapsed;value.HorizontalAlignment=HorizontalAlignment.Center;value.TextAlignment=TextAlignment.Center;value.MaxWidth=98;value.Margin=new Thickness(0,3,0,0);disc.Child=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,value}};Canvas.SetLeft(disc,mid.X-56);Canvas.SetTop(disc,mid.Y-56);disc.MouseLeftButtonDown+=(_,x)=>{CloseFloat();x.Handled=true;};ring.Children.Add(disc);
   for(int i=0;i<petals.Length;i++){
    var petal=petals[i];double a=-Math.PI/2+i*2*Math.PI/petals.Length;var t=Ui.Words(petal.Name=="Background"?"Backdrop":petal.Name,11.5);t.MaxWidth=62;t.HorizontalAlignment=HorizontalAlignment.Center;t.Margin=new Thickness(0,4,0,0);var b=Ui.Named(new Button{Template=round,Width=half*2,Height=half*2,Margin=new Thickness(0),Focusable=!letters,Background=Ui.Lift,BorderBrush=Ui.Edge,Content=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={Ui.Glyph(petal.Glyph,17),t}}},petal.Name,petal.Pull==null?null:"Press for choices, or pull to change it");
    double x=mid.X+Math.Cos(a)*far-half,y=mid.Y+Math.Sin(a)*far-half;Canvas.SetLeft(b,x);Canvas.SetTop(b,y);ring.Children.Add(b);
    void show(){name.Text=T(petal.Name);value.Text=petal.Says!=null&&Picked is Element now?petal.Says(now):"";value.Visibility=value.Text.Length==0?Visibility.Collapsed:Visibility.Visible;}b.GotKeyboardFocus+=(_,_)=>show();b.MouseEnter+=(_,_)=>{b.Background=Ui.Edge;show();};b.MouseLeave+=(_,_)=>{if(!b.IsMouseCaptured)b.Background=Ui.Lift;};Point start=default;bool pulled=false;
    b.PreviewMouseLeftButtonDown+=(_,q)=>{start=q.GetPosition(view);pulled=false;b.CaptureMouse();q.Handled=true;};b.PreviewMouseMove+=(_,q)=>{if(!b.IsMouseCaptured||petal.Pull==null||letters)return;var by=q.GetPosition(view)-start;if(!pulled&&by.Length<5)return;pulled=true;b.Background=Ui.Blue;Do(()=>PullPetal(petal.Name,by));show();};
    b.PreviewMouseLeftButtonUp+=(_,q)=>{if(!b.IsMouseCaptured)return;b.ReleaseMouseCapture();q.Handled=true;if(pulled){b.Background=Ui.Lift;Do(Settle);if(bar_!=null)bar_.Visibility=Visibility.Hidden;}else{CloseFloat();Do(petal.Open);}};b.Click+=(_,_)=>{CloseFloat();Do(petal.Open);};
   }
  }
  internal void PullPetal(string name,Vector by){if(Picked is not Element e||Petals(e).FirstOrDefault(p=>p.Name==name)?.Pull is not { } pull)return;Shape(x=>pull(x,by),name);}
  /// <summary>Closes whatever floats over the wall, and keeps the change it was showing.</summary>
  internal void CloseFloat(){if(ring!=null)afloat.Children.Remove(ring);ring=null;if(tray!=null){inspection.Content=null;tray=null;if(looks==null)Do(Settle);}if(bar_!=null)bar_.Visibility=Visibility.Visible;}
  // ---- Trays -------------------------------------------------------------------------------------
  void Tray(string title,Point at,params UIElement[] parts){
   if(!Letters_)EndWords();Settle();CloseFloat();var p=new StackPanel{MinWidth=236};var head=new DockPanel{Margin=new Thickness(0,0,0,12)};var x=Tap("\uE711",null,"Close",CloseFloat);x.Padding=new Thickness(5,2,5,2);DockPanel.SetDock(x,Dock.Right);head.Children.Add(x);head.Children.Add(Ui.Words(title,18,null,true));p.Children.Add(head);foreach(var u in parts)p.Children.Add(u);
   var contents=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
   MountInspector(contents);
  }
  UIElement Slide_(string name,double low,double high,Func<Element,double> now,Func<Element,double,Element> set,Func<double,string> says){
   var e=Picked??throw new InvalidOperationException("Choose something on the slide first.");var g=new Grid{Margin=new Thickness(0,0,0,8)};g.RowDefinitions.Add(new());g.RowDefinitions.Add(new());var top=new DockPanel();var v=Ui.Words(says(now(e)),12,Ui.Soft);DockPanel.SetDock(v,Dock.Right);top.Children.Add(v);top.Children.Add(Ui.Words(name));g.Children.Add(top);var s=Ui.Named(new Slider{Minimum=low,Maximum=high,Value=now(e),Style=(Style)m.Resources["BareSlider"]},name);var track=new Border{Height=4,CornerRadius=new CornerRadius(2),Background=Ui.Edge,Margin=new Thickness(6,0,6,0),VerticalAlignment=VerticalAlignment.Center};SetRow(track,1);SetRow(s,1);g.Children.Add(track);g.Children.Add(s);
   s.ValueChanged+=(_,_)=>{double to=high-low>10?Math.Round(s.Value):Math.Round(s.Value,2);v.Text=says(to);Do(()=>Shape(x=>set(x,to),name));};return g;
  }
  WrapPanel Row(params (string Text,Action Run,bool On)[] keys){var w=new WrapPanel{MaxWidth=260,Margin=new Thickness(-1,0,-1,6)};foreach(var (text,run,on) in keys){var b=Tap("",text,text,run);b.Background=on?Ui.Blue:Ui.Control;w.Children.Add(b);}return w;}
  void Once(Func<Element,Element> edit,string say){Settle();Shape(edit,say);Settle();}
  void SizeTray(Point at){if(Letters_){Tray("Size",at,Row(new[]{48d,64,80,96,120,150,200}.Select(n=>($"{n:0}",(Action)(()=>Resize_(_=>n)),false)).ToArray()));return;}Tray("Size",at,Slide_("Size",10,400,x=>x.Size,(x,v)=>x with{Size=v},v=>$"{v:0}"),Row(new[]{48d,64,80,96,120,150,200}.Select(n=>($"{n:0}",(Action)(()=>{Settle();Resize_(_=>n);Settle();}),false)).ToArray()));}
  void ColorTray(Point at){var e=Picked??throw new InvalidOperationException("Choose something on the slide first.");Tray("Color",at,ColorPicker.Bare(e.Color,c=>Do(()=>Paint_(c))).View);}
  void FontTray(Point at){
   var e=Picked??throw new InvalidOperationException("Choose something on the slide first.");var find=Ui.Named(new TextBox{Margin=new Thickness(0,0,0,6)},"Find a font");var list=new ListBox{Height=Math.Min(330,Math.Max(140,view.ActualHeight-130)),Width=250,Background=Brushes.Transparent,BorderThickness=new Thickness(0)};AutomationProperties.SetName(list,"Fonts");var f=new FrameworkElementFactory(typeof(TextBlock));f.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());f.SetBinding(TextBlock.FontFamilyProperty,new System.Windows.Data.Binding());f.SetValue(TextBlock.FontSizeProperty,15d);list.ItemTemplate=new DataTemplate{VisualTree=f};list.ItemContainerStyle=(Style)m.Resources["RowItem"];
   var used=Now.Cues.SelectMany(c=>c.Visual.Elements).Where(x=>x.Type==ShapeType.Text).Select(x=>x.Font).Distinct();string[] order=[..used.Concat(favorites).Where(fonts.Value.Contains).Distinct(),..fonts.Value];list.ItemsSource=order.Distinct().ToArray();find.TextChanged+=(_,_)=>list.ItemsSource=order.Distinct().Where(n=>n.Contains(find.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToArray();list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is string n)Do(()=>Face_(n));};Tray("Font",at,find,list);
  }
  void SpaceTray(Point at)=>Tray("Spacing",at,Slide_("Between lines",.6,3,x=>Deco(x).LineSpacing>0?Deco(x).LineSpacing:1.25,(x,v)=>x with{Decoration=Deco(x) with{LineSpacing=v}},v=>$"{v:0.00}"),Slide_("Between letters",-20,100,x=>Deco(x).Tracking,(x,v)=>x with{Decoration=Deco(x) with{Tracking=v}},v=>$"{v:0}"));
  void ShadowTray(Point at)=>Tray("Shadow",at,Row(("None",()=>Once(x=>x with{Decoration=Deco(x) with{ShadowColor=null}},"Shadow"),false),("Soft",()=>Once(x=>x with{Decoration=Deco(x) with{ShadowColor="#90000000",ShadowX=4,ShadowY=6,ShadowSoftness=12}},"Shadow"),false),("Strong",()=>Once(x=>x with{Decoration=Deco(x) with{ShadowColor="#E0000000",ShadowX=6,ShadowY=8,ShadowSoftness=6}},"Shadow"),false),("Long",()=>Once(x=>x with{Decoration=Deco(x) with{ShadowColor="#A0000000",ShadowX=26,ShadowY=26,ShadowSoftness=0}},"Shadow"),false)),ColorPicker.Bare(Picked is Element e?Deco(e).ShadowColor??"#A0000000":"#A0000000",c=>Do(()=>Shape(x=>x with{Decoration=Deco(x).ShadowColor==null?Deco(x) with{ShadowColor=c,ShadowX=4,ShadowY=6,ShadowSoftness=10}:Deco(x) with{ShadowColor=c}},"Shadow"))).View);
  void OutlineTray(Point at)=>Tray("Outline",at,Slide_("Outline",0,40,x=>Deco(x).OutlineColor==null?0:Deco(x).OutlineWidth,(x,v)=>x with{Decoration=Deco(x) with{OutlineColor=v==0?null:Deco(x).OutlineColor??"#000000",OutlineWidth=v}},v=>$"{v:0}"),ColorPicker.Bare(Picked is Element e?Deco(e).OutlineColor??"#000000":"#000000",c=>Do(()=>Shape(x=>x with{Decoration=Deco(x) with{OutlineColor=c,OutlineWidth=Math.Max(4,Deco(x).OutlineWidth)}},"Outline"))).View);
  void AlignTray(Point at){var g=new UniformGrid{Rows=3,Columns=3,Width=236,Height=150};string[] down=["Top","Middle","Bottom"],across=["Left","Center","Right"];var e=Picked;for(int y=0;y<3;y++)for(int x=0;x<3;x++){int a=x,d=y;var b=Tap("",null,T(down[y])+", "+T(across[x]),()=>{Once(k=>Lean(k,a,d),"Align");AlignTray(at);});bool on=e!=null&&Lean(e,a,d)==e with{Decoration=Deco(e)};b.Background=on?Ui.Blue:Ui.Control;var lines=new StackPanel{HorizontalAlignment=a==0?HorizontalAlignment.Left:a==2?HorizontalAlignment.Right:HorizontalAlignment.Center,VerticalAlignment=d==0?VerticalAlignment.Top:d==2?VerticalAlignment.Bottom:VerticalAlignment.Center};foreach(var w in new[]{24,16})lines.Children.Add(new Border{Width=w,Height=3,Margin=new Thickness(0,1.5,0,1.5),Background=Brushes.White,HorizontalAlignment=lines.HorizontalAlignment});b.Content=new Grid{Width=56,Height=34,Children={lines}};b.Padding=new Thickness(0);g.Children.Add(b);}Tray("Align",at,g);}
  void StyleTray(Point at){
   if(Letters_){Tray("Style",at,Row(("Bold",()=>Flip("Bold"),false),("Italic",()=>Flip("Italic"),false),("Underline",()=>Flip("Underline"),false)));return;}var e=Picked!;void again(Func<Element,Element> f){Once(f,"Style");StyleTray(at);}
   Tray("Style",at,Row(("Bold",()=>again(x=>x with{Bold=!x.Bold}),e.Bold),("Italic",()=>again(x=>x with{Italic=!x.Italic}),e.Italic),("Underline",()=>again(x=>x with{Decoration=Deco(x) with{Underline=!Deco(x).Underline}}),Deco(e).Underline),("Strikethrough",()=>again(x=>x with{Decoration=Deco(x) with{Strike=!Deco(x).Strike}}),Deco(e).Strike)),Ui.Words("Letters",11,Ui.Soft),Row(TextShape.Cases.Select(c=>{var to=c==TextShape.Cases[0]?null:c;return(c,(Action)(()=>again(x=>x with{Decoration=Deco(x) with{Case=to}})),Deco(e).Case==to);}).ToArray()));
  }
  void MoreTray(Point at){
   var e=Picked??throw new InvalidOperationException("Choose something on the slide first.");var enter=Ui.Named(new ComboBox{ItemsSource=Motions.Names,SelectedItem=e.Animation,Margin=new Thickness(0,3,0,8)},"How it arrives");enter.SelectionChanged+=(_,_)=>{if(enter.SelectedItem is string n)Do(()=>Once(x=>x with{Animation=n},"Animation"));};
   void order(bool front){Settle();var id=e.Id;Change(s=>{var x=s.Elements.Single(k=>k.Id==id);var rest=s.Elements.Where(k=>k.Id!=id);return s with{Elements=front?[..rest,x]:[x,..rest]};},front?"To the front":"To the back");Settle();}
   Tray("More",at,Row(("To the front",()=>order(true),false),("To the back",()=>order(false),false),("Center it",()=>Once(x=>x with{X=(SW-x.W)/2,Y=(SH-x.H)/2},"Moved"),false),("Fill the slide",()=>Once(x=>x with{X=0,Y=0,W=SW,H=SH,Rotation=0,ScaleMode=x.Type is ShapeType.Image or ShapeType.Video?"Fill":x.ScaleMode},"Resized"),false),("Duplicate",()=>{CloseFloat();TwinPick();},false),("Lock",()=>{CloseFloat();Lock_(true);},false)),Ui.Words("How it arrives",11,Ui.Soft),enter);
  }
  void Lock_(bool on){Settle();if(Picked is not Element e)return;pending=WallEdits.With(Song,cue,ObjectGroups.Mark(SceneNow,[e.Id],on?"Lock":"Unlock"));pendingSay=on?"Locked":"Unlocked";Settle();}
  void TwinPick(){var e=Picked!;Add(e with{Id=Guid.NewGuid(),X=e.X+40,Y=e.Y+40,ObjectGroup=null,Locked=false},"Duplicated");}
  void ShapeTray(FrameworkElement? from)=>Tray("Shape",from==null?ringAt:At(from),Row(new[]{("Rectangle",ShapeType.Rectangle),("Circle",ShapeType.Ellipse),("Triangle",ShapeType.Triangle),("Diamond",ShapeType.Diamond),("Arrow",ShapeType.Arrow),("Star",ShapeType.Star)}.Select(x=>(x.Item1,(Action)(()=>{CloseFloat();AddShape(x.Item2);}),false)).ToArray()));
  void DrawTray(){var colors=ColorPicker.Bare(drawColor,c=>drawColor=c).View;var wide=Ui.Named(new Slider{Minimum=2,Maximum=60,Value=drawWidth,Style=(Style)m.Resources["BareSlider"],Margin=new Thickness(0,4,0,0)},"Line width");wide.ValueChanged+=(_,_)=>drawWidth=Math.Round(wide.Value);var at=new Point(view.ActualWidth-150,view.ActualHeight/2);Tray("Draw",at,Ui.Words("Line width",11,Ui.Soft),wide,colors);}
  void BackTray(Point at){
   EndWords();Settle();var on=WallEdits.Within(Song,cue,reach);var row=Row(("Picture or video…",()=>{var f=new Microsoft.Win32.OpenFileDialog{Filter="Media|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.avi;*.mov;*.wmv"};if(f.ShowDialog(m)==true)BackPicture(f.FileName);},false),("Take it away",()=>{Settle();Cues(WallEdits.Within(Song,cue,reach),c=>SlidePicture.Clear(c) with{Visual=c.Visual with{Background="#000000",BackgroundEffect=null}},"Background");Settle();},false));
   Tray("Background",at,row,ColorPicker.Bare(SceneNow.Background is{Length:9} b&&b.StartsWith("#00")?"#000000":SceneNow.Background,c=>Do(()=>Cues(WallEdits.Within(Song,cue,reach),x=>SlidePicture.Clear(x) with{Visual=x.Visual with{Background=c,BackgroundEffect=null}},"Background"))).View);
  }
  internal void BackPicture(string file){Settle();bool picture=MediaPlaylistRun.IsImage(file);if(!picture&&!Workspace.LocalMedia(file))throw new System.IO.InvalidDataException("Only pictures and videos can go on a slide.");Cues(WallEdits.Within(Song,cue,reach),c=>SlidePicture.Put(c,new Scene("Background",[new Element(Guid.NewGuid(),picture?ShapeType.Image:ShapeType.Video,file,0,0,SW,SH,ScaleMode:"Fill")])),"Background");Settle();}
  void SlideTray(Point at){
   var c=CueNow;var edits=new Dictionary<string,Func<Cue,Cue>>();TextBox box(string name,string value,double tall,Func<Cue,string,Cue> set){var t=Ui.Named(new TextBox{Text=value,Width=250,Margin=new Thickness(0,3,0,8),MinHeight=tall,AcceptsReturn=tall>40,TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=tall>40?VerticalAlignment.Top:VerticalAlignment.Center},name);t.LostKeyboardFocus+=(_,_)=>keep();t.TextChanged+=(_,_)=>{var now=t.Text;edits[name]=x=>set(x,now);};t.PreviewKeyDown+=(_,e)=>{if(e.Key==Key_Enter&&tall<=40){keep();e.Handled=true;}};return t;}
   void keep(){if(edits.Count==0)return;var all=edits.Values.ToArray();edits.Clear();Do(()=>{Settle();if(Song.Cues.All(x=>x.Id!=c.Id))return;Cues([c.Id],x=>all.Aggregate(x,(k,f)=>f(k)),"Slide details");if(Now.Cues.Single(x=>x.Id==c.Id).Name.Trim()==""){pending=null;Show(Now);throw new InvalidOperationException("Every slide needs a name.");}Settle();Place(false);});}
   var move=Ui.Named(new ComboBox{ItemsSource=TransitionNames,SelectedItem=TransitionName(c),Margin=new Thickness(0,3,0,8)},"Transition");move.SelectionChanged+=(_,_)=>{if(move.SelectedItem is string n)Do(()=>{Settle();Cues(WallEdits.Within(Song,cue,reach),x=>WithTransition(x,n),"Transition");Settle();});};
   Tray("Slide",at,Ui.Words("Slide name",11,Ui.Soft),box("Slide name",c.Name,28,(x,v)=>x with{Name=v}),Ui.Words("Slide notes",11,Ui.Soft),box("Slide notes",c.Notes,64,(x,v)=>x with{Notes=v}),Ui.Words("Transition",11,Ui.Soft),move,Row(("Duplicate",()=>{CloseFloat();TwinSlide();},false),("Remove this slide",()=>{CloseFloat();pick=null;RemoveSlide();},false)));
  }
  // ---- Looks ---------------------------------------------------------------------------------------
  internal void Looks(){
   if(looks!=null){CloseLooks();return;}EndWords();Settle();CloseFloat();var strip=new StackPanel{Orientation=Orientation.Horizontal};var all=ThemeCatalog.All.Select(x=>x.Look).Concat(m.doc.Themes??[]).ToArray();var scene=SceneNow;
   foreach(var look in all){var face=new Surface{Width=192,Height=108};face.Behind=look.ApplyBackground?null:Current.Back;try{face.Preview(ThemeLayouts.Apply(scene,look).Seen());}catch(InvalidOperationException){continue;}var name=Ui.Words(look.Name,13,Ui.Text,true);name.HorizontalAlignment=HorizontalAlignment.Left;name.MaxWidth=190;name.Margin=new Thickness(0,4,0,0);var b=Ui.Named(new Button{Focusable=true,Padding=new Thickness(3),Margin=new Thickness(3,0,3,0),Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Content=new StackPanel{Children={face,name}}},look.Name);
    b.MouseEnter+=(_,_)=>Do(()=>TryLook(look));b.MouseLeave+=(_,_)=>Drop_();b.Click+=(_,_)=>Do(()=>{TryLook(look);Settle();Tell_("Look applied. Ctrl+Z takes it off.");});strip.Children.Add(b);}
   var scroll=new ScrollViewer{Content=strip,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};scroll.PreviewMouseWheel+=(_,e)=>{scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);e.Handled=true;};var x=Tap("\uE711",null,"Close",CloseLooks);DockPanel.SetDock(x,Dock.Right);x.VerticalAlignment=VerticalAlignment.Top;looks=new Border{Child=new DockPanel{Children={x,scroll}},Background=Ui.Ground,Padding=new Thickness(10,8,6,6)};SetColumn(looks,1);SetRow(looks,1);Children.Add(looks);WallHelp("Point at a look to try it. Click to keep it. Choose above how many slides it reaches.");
  }
  void TryLook(Theme look){pending=null;Cues(WallEdits.Within(Song,cue,reach),c=>c with{Visual=ThemeLayouts.Apply(c.Visual,look)},look.Name);}
  void CloseLooks(){if(looks==null)return;Children.Remove(looks);looks=null;Drop_();WallHelp("Click words to change them. Right-click anywhere for tools.");}
  // ---- Playing the edits back ------------------------------------------------------------------------
  void Ribbon(){if(ribbon==null||ribbonHeld)return;ribbonBusy=true;ribbon.Maximum=Math.Max(0,past.Count-1);ribbon.Value=step;ribbon.IsEnabled=past.Count>1;historyTrack.Visibility=ribbon.IsEnabled?Visibility.Visible:Visibility.Collapsed;ribbonBusy=false;ribbonSays.Text=past.Count==1?T("No changes yet"):$"{step}/{past.Count-1}   {T(past[step].Say)}";}
  /// <summary>Between two steps the slides move from one to the other. Nothing changes until the strip is let go.</summary>
  internal void Peek(double at){
   int i=Math.Clamp((int)Math.Floor(at),0,past.Count-1),j=Math.Min(i+1,past.Count-1);double t=at-i;ribbonSays.Text=$"{(int)Math.Round(at)}/{past.Count-1}   {T(past[(int)Math.Round(at)].Say)}";var a=past[i].Song;var b=past[j].Song;bool same=a.Cues.Length==b.Cues.Length&&WallEdits.Order(a).Select(x=>x.Cue.Id).SequenceEqual(WallEdits.Order(b).Select(x=>x.Cue.Id));
   if(!same){pending=t<.5?a:b;Place(true);}else{var from=a.Cues.ToDictionary(c=>c.Id);pending=t==0?a:b with{Cues=b.Cues.Select(c=>ReferenceEquals(from[c.Id].Visual,c.Visual)?c:c with{Visual=WallEdits.Between(from[c.Id].Visual,c.Visual,t)}).ToArray()};}if(pending.Cues.All(c=>c.Id!=cue)){cue=WallEdits.Order(pending).First().Cue.Id;pick=null;}Show(pending);
  }
  internal void Land(double at){pending=null;int to=(int)Math.Round(at);if(to==step){Place(true);Refresh();}else{var here=cue;Rewind(to);if(!Near)return;if(Song.Cues.Any(c=>c.Id==here))Choose(cue);}}
  // ---- Saying it ---------------------------------------------------------------------------------------
  Telling? heard;
  internal void Hear(string text){
   pending=null;heard=Tell.Read(text,Song,cue,fonts.Value,ThemeCatalog.All.Select(x=>x.Look).Concat(m.doc.Themes??[]));tellSays.Text=text.Trim()==""?"":heard==null?T("Keep going…"):heard.Says;if(heard?.Change is { } change)Cues(heard.Cues,c=>{var n=change(c);return n with{Visual=n.Visual with{Elements=n.Visual.Elements.Select(e=>c.Visual.Elements.FirstOrDefault(o=>o.Id==e.Id) is Element was?Grow(was,e):e).ToArray()}};},heard.Says);else{Show(Now);}PlaceBar();
  }
  internal void Obey(){
   var h=heard;if(h==null){Tell_("Try: make the chorus yellow and bigger. Or: black background on every slide. Or: new slide.");return;}var keep=pending;heard=null;pending=null;tell!.Text="";
   if(h.Change!=null){pending=keep;pendingSay=h.Says;Settle();Focus();if(!h.Cues.Contains(cue)&&h.Cues.Length>0){if(h.Cues.Length==1)Open(h.Cues[0]);else WholeWall();}Tell_("Done. Ctrl+Z takes it back.");return;}
   Focus();switch(h.Do){case "undo":Rewind(step-1);break;case "redo":Rewind(step+1);break;case "add":AddSlide();break;case "twin":TwinSlide();break;case "remove":pick=null;RemoveSlide();break;case "words":AddWords();break;case "shape":ringAt=new(view.ActualWidth/2,view.ActualHeight/2);ShapeTray(null);break;case "picture":ChooseFile(false,f=>AddFiles(f,null));break;case "video":ChooseFile(true,f=>AddFiles(f,null));break;case "draw":Draw_(true);break;case "looks":Looks();break;case "save":Save();break;case "wall":WholeWall();break;}
  }
 }
}
