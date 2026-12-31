using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Where a person paints a moving background by hand. Everything they do shows at once, moving, under real words.
/// Four brushes and a few colors are enough to begin. Everything else is one click further in.</summary>
sealed partial class LivingMaker:Window{
 internal LivingDesign Design{get;private set;}
 internal LivingDesign? Result{get;private set;}
 /// <summary>Puts the finished background in the show. If that is refused, the window stays open with the work in it.</summary>
 internal Action<LivingDesign>? Keep;
 internal sealed record Brush_(string Kind,string Name,string Tip,string Move,string Blend="Light",string? Shape=null);
 internal static readonly Brush_[] First=[new("Ribbon","Ribbon of light","Draw a bright line that moves","Sway"),new("Glow","Soft glow","Click for a glow, or draw a wide one","Breathe"),new("Sparks","Sparks","Draw where small lights appear","Still"),new("Smoke","Smoke","Draw drifting smoke","Rise"),new("Fire","Fire","Flames rise from your stroke","Still"),new("Ink","Ink","Ink that bleeds into the picture","Still","Cover")],
  More=[new("Bristle","Paint brush","Thick paint with the marks of the brush in it","Still","Cover"),new("Stream","Running water","Water that runs along your stroke","Still"),new("Strings","Strings","Strings that ring with the beat","Still"),new("Veil","Curtain of light","Light hangs up from your stroke","Sway"),new("Chalk","Chalk","Dry chalk with a rough edge","Still","Cover"),new("Cutout","Cut a shape","Draw around a shape, such as hills, and it fills","Sway","Cover"),new("Stamp","Stamp","Press shapes along your stroke","Breathe",Shape:"Star"),new("Sparks","Petals","Petals drift down from your stroke","Fall",Shape:"Petal")],
  Pushes=[new("Wind","Wind","Whatever is under your stroke streams the way you drew","Still"),new("Ripple","Ripples","Rings spread through the picture","Still"),new("Swirl","Swirl","The picture turns around this point","Still"),new("Shimmer","Heat shimmer","The picture trembles like hot air","Still")];
 static bool deep;static readonly Dictionary<string,BitmapSource> samples=new();
 readonly LivingDesign first;readonly Stack<LivingDesign> undo=new(),redo=new();string? lastTag;DateTime lastAt;
 readonly Surface view=new(){Alive=true,Own=true};readonly Scene words;readonly Occurrence? song;readonly Grid stage=new(){Background=Brushes.Black,ClipToBounds=true};readonly Canvas over=new(){IsHitTestVisible=false};
 readonly TextBox name=new(){MaxLength=80,Width=190},maker=new(){MaxLength=80,Width=150};readonly CheckBox showWords;readonly ComboBox part,ruler,mirror,shape;readonly Slider pace,brush=new(){Minimum=0,Maximum=1,Value=.45};readonly TextBlock said,paceText;
 readonly StackPanel rows=new(),chosen=new();readonly WrapPanel swatches=new();readonly Dictionary<string,Button> tools=new();readonly Button undoKey,redoKey;readonly Border topChip=Chip(),bottomChip=Chip();readonly bool quiet;readonly StackPanel shapeRow;
 string tool="Ribbon of light";string[] colors;int color;Guid? picked;List<(double X,double Y,double W,double At)>? stroke;Point pressed;string? moving;LivingDesign? before;bool pathNext,filling;readonly System.Diagnostics.Stopwatch hand=new();
 static Border Chip()=>new(){Width=22,Height=22,CornerRadius=new CornerRadius(5),BorderBrush=Ui.Edge,BorderThickness=new Thickness(1)};
 static SolidColorBrush Ink(string hex)=>Ui.C(hex);
 static Brush_? Named_(string n)=>First.Concat(More).Concat(Pushes).FirstOrDefault(b=>b.Name==n);
 internal LivingMaker(Window? owner,ResourceDictionary look,LivingDesign start,Scene sample,Occurrence? song=null,bool quiet=false){
  this.quiet=quiet;this.song=song;Design=first=start;words=sample with{Background="#00000000",BackgroundEffect=null};Resources=look;Owner=owner;Title=Ui.T("Living backgrounds · Designer");Width=1400;Height=860;MinWidth=960;MinHeight=560;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;Background=Ui.Ground;Foreground=Ui.Text;FontFamily=Ui.Face;FontSize=13;WindowFrame.Dress(this);
  if(!quiet){Width=Math.Min(Width,SystemParameters.WorkArea.Width-40);Height=Math.Min(Height,SystemParameters.WorkArea.Height-40);}
  colors=start.Layers.Where(l=>!l.Pushing&&l.Picture==null).Select(l=>l.Color).Concat(["#FFD9A0","#F08A5D","#C9647A","#7A6BD6","#3FA7C9","#6FCF97"]).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToArray();
  var root=new DockPanel();Content=root;
  // Name, maker, undo and save.
  var top=new DockPanel{Margin=new Thickness(14,10,14,10)};var bar=new Border{Background=Ui.House,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,0,0,1),Child=top};DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
  var right=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(right,Dock.Right);top.Children.Add(right);right.Children.Add(Key("Cancel",Close));var save=MainWindow.Primary(Key("Save background",Save));save.Padding=new Thickness(15,5,15,5);save.Margin=new Thickness(6,0,0,0);right.Children.Add(save);
  var left=new StackPanel{Orientation=Orientation.Horizontal};top.Children.Add(left);void field(string label,TextBox box,string value){var t=Ui.Words(label,12,Ui.Soft);t.Margin=new Thickness(0,0,7,0);left.Children.Add(t);Ui.Named(box,label);box.Text=value;box.Margin=new Thickness(0,0,16,0);left.Children.Add(box);}
  field("Name",name,start.Name);field("Made by",maker,start.MadeBy);undoKey=Glyph("\uE7A7","Undo (Ctrl+Z)",()=>Step(undo,redo));redoKey=Glyph("\uE7A6","Redo (Ctrl+Y)",()=>Step(redo,undo));left.Children.Add(undoKey);left.Children.Add(redoKey);
  // What to paint with.
  var side=new StackPanel{Margin=new Thickness(14,0,10,14)};
  var brushes=Side(side,Dock.Left,284,new Thickness(0,0,1,0));
  root.Children.Add(brushes);
  PalettePanel(side);side.Children.Add(Head("Brushes"));side.Children.Add(Tiles(First));
  var hands=new UniformGrid{Rows=1,Margin=new Thickness(-2,2,-2,0)};foreach(var (n,tip) in new[]{("Move","Drag something you painted to a new place"),("Rub out","Rub away part of the chosen layer"),("Pick color","Take a color from the picture")}){var b=tools[n]=Key(n,()=>Take(n),tip);b.Margin=new Thickness(2);b.Padding=new Thickness(4);b.Content=new TextBlock{Text=Ui.T(n),TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap};hands.Children.Add(b);}side.Children.Add(hands);
  side.Children.Add(Slid("Brush size",brush,()=>{}));side.Children.Add(Head("Your colors"));side.Children.Add(swatches);
  var ways=new UniformGrid{Columns=2,Margin=new Thickness(-2,0,-2,0)};
  var photoColors=Key("From a photo…",PhotoAsked,"Use the colors of a picture you took");
  photoColors.Margin=new Thickness(2);photoColors.Padding=new Thickness(4,3,4,3);
  ways.Children.Add(photoColors);Button match=null!;match=Key("That go together",()=>{var m=new ContextMenu{PlacementTarget=match,Placement=PlacementMode.Bottom};foreach(var w in LivingHarmony.Names){var i=new MenuItem{Header=Ui.T(w)};i.Click+=(_,_)=>Harmony(w);m.Items.Add(i);}m.IsOpen=true;},"Colors that sit well beside the chosen one");match.Content=Ui.T("Harmony");match.Margin=new Thickness(2);match.Padding=new Thickness(4,3,4,3);ways.Children.Add(match);side.Children.Add(ways);
  side.Children.Add(Head("Fill the whole screen"));side.Children.Add(Tiles(LivingLayer.Textures.Select(k=>new Brush_(k,k,k,"Sway")).ToArray(),true));var photo=Key("A photo of yours…",PictureAsked,"Put your own photo in, then paint wind or ripples to bring it to life");photo.Margin=new Thickness(0,4,0,0);side.Children.Add(photo);
  FrameworkElement ground(string label,Border chip,Func<string> now,Func<string,LivingDesign> set){var p=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(chip);var t=Ui.Words(label);t.Margin=new Thickness(8,0,0,0);p.Children.Add(t);Button b=null!;b=Key("",()=>Pick(b,now(),c=>Change(set(c),label)),label+" color");b.Content=p;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(2);return b;}
  side.Children.Add(Head("Base colors"));var both=new UniformGrid{Columns=2,Margin=new Thickness(-2,0,-2,0)};side.Children.Add(both);both.Children.Add(ground("Top",topChip,()=>Design.Top,c=>Design with{Top=c}));both.Children.Add(ground("Bottom",bottomChip,()=>Design.Bottom,c=>Design with{Bottom=c}));
  // The deeper tools.
  var extra=new StackPanel();var opener=new Expander{Header=Ui.T("More brushes and tools"),Content=extra,IsExpanded=deep||quiet,Margin=new Thickness(0,14,0,0)};opener.Expanded+=(_,_)=>deep=true;opener.Collapsed+=(_,_)=>deep=false;side.Children.Add(opener);
  extra.Children.Add(Tiles(More));extra.Children.Add(Head("Set the picture moving"));extra.Children.Add(Tiles(Pushes));
  ruler=Choice(LivingGuide.Names,0);extra.Children.Add(Labelled("Draw as",ruler));mirror=Choice(MirrorNames,0);extra.Children.Add(Labelled("Mirrors",mirror));mirror.SelectionChanged+=(_,_)=>Lines();shape=Choice(LivingLayer.Shapes,2);shapeRow=Labelled("Shape to stamp",shape);extra.Children.Add(shapeRow);
  // What is in it.
  var list=new StackPanel{Margin=new Thickness(0,0,6,10)};list.Children.Add(chosen);
  var touch=new StackPanel();void last(string label,string tip,Func<LivingTouch,double> get,Func<LivingTouch,double,LivingTouch> set){var s=new Slider{Minimum=0,Maximum=1,Value=get(start.Touch??new())};touches.Add((s,get));var f=Slid(label,s,()=>{if(!filling)Try(()=>{var t=set(Design.Touch??new(),Math.Round(s.Value,3));Change(Design with{Touch=t==new LivingTouch()?null:t},label);});});f.ToolTip=Ui.T(tip);touch.Children.Add(f);}
  last("Soft light","Bright parts spill into what is around them",t=>t.Bloom,(t,v)=>t with{Bloom=v});last("Darker edges","Draws the eye to the middle",t=>t.Edges,(t,v)=>t with{Edges=v});last("Canvas","The weave of a real canvas",t=>t.Canvas,(t,v)=>t with{Canvas=v});last("Slow camera","The whole picture drifts and breathes",t=>t.Camera,(t,v)=>t with{Camera=v});
  list.Children.Add(new Expander{Header=Ui.T("Finishing touches"),Content=touch,IsExpanded=start.Touch!=null,Margin=new Thickness(0,16,0,0)});PlaceLayers(root,brushes,list);
  // The picture, and how it is being tried out.
  var footer=new StackPanel{Margin=new Thickness(16,8,16,10)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  var foot=new WrapPanel();footer.Children.Add(foot);
  showWords=new CheckBox{Content=Ui.T("Show words"),IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,18,0)};
  showWords.Click+=(_,_)=>Draw();foot.Children.Add(showWords);
  StackPanel controls(string label){
   var group=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,2,12,2)};
   var t=Ui.Words(label,12,Ui.Soft);t.Margin=new Thickness(0,0,8,0);group.Children.Add(t);foot.Children.Add(group);return group;
  }
  part=new ComboBox{ItemsSource=Sections.Select(Ui.T).ToArray(),SelectedIndex=0,MinWidth=96};
  Ui.Named(part,"Try it in");part.SelectionChanged+=(_,_)=>Draw();controls("Try it in").Children.Add(part);
  var speed=controls("Song speed");double usual=LivingMood.Tempo(song?.Pace);
  pace=new Slider{Minimum=40,Maximum=180,Value=usual>0?Math.Clamp(usual,40,180):LivingRecipe.UsualTempo,Width=144,VerticalAlignment=VerticalAlignment.Center};
  Ui.Named(pace,"Song speed");paceText=Ui.Words("",12);paceText.Margin=new Thickness(8,0,0,0);paceText.MinWidth=60;speed.Children.Add(pace);speed.Children.Add(paceText);pace.ValueChanged+=(_,_)=>Draw();
  said=Ui.Words("",12,Ui.Soft);said.Margin=new Thickness(0,2,0,0);said.MinHeight=17;VisualEditor.TextTip(said);
  LiveRegions.Region(said);footer.Children.Add(said);
  AutomationProperties.SetHelpText(stage,Ui.T("Draw on the picture. It starts moving when you let go."));
  var room=new Grid{Margin=new Thickness(16,16,16,0)};DesignPreview.Quality(view);stage.Children.Add(view);stage.Children.Add(over);stage.HorizontalAlignment=HorizontalAlignment.Center;stage.VerticalAlignment=VerticalAlignment.Center;AutomationProperties.SetName(stage,"Your background");room.Children.Add(stage);LightBar(room,foot);room.SizeChanged+=(_,_)=>{double w=Math.Max(1,Math.Min(room.ActualWidth,room.ActualHeight*16/9));stage.Width=w;stage.Height=w*9/16;stage.UpdateLayout();Lines();};
  // Input capture may be refused on a remote or inactive desktop. A matching button-up
  // on the canvas still finishes this stroke. Never continue drawing after focus leaves.
  bool pressedHere=false;
  void finishStroke(){if(!pressedHere)return;pressedHere=false;Release();}
  stage.MouseLeftButtonDown+=(_,e)=>{
   finishStroke();stage.CaptureMouse();pressedHere=true;var p=Pen(e);Press(p[^1].At,p[^1].Force);e.Handled=true;
  };
  stage.MouseMove+=(_,e)=>{
   if(pressedHere&&(stage.IsMouseCaptured||e.LeftButton==MouseButtonState.Pressed))
    foreach(var (at,force) in Pen(e))Drag(at,force);
   else Cursor_(e.GetPosition(stage));
  };
  stage.MouseLeave+=(_,_)=>{if(!stage.IsMouseCaptured)finishStroke();Cursor_(null);};
  stage.MouseLeftButtonUp+=(_,e)=>{if(!pressedHere)return;finishStroke();if(stage.IsMouseCaptured)stage.ReleaseMouseCapture();e.Handled=true;};
  stage.LostMouseCapture+=(_,_)=>finishStroke();
  stage.MouseWheel+=(_,e)=>{brush.Value=Math.Clamp(brush.Value+(e.Delta>0?.04:-.04),0,1);Cursor_(e.GetPosition(stage));e.Handled=true;};
  this.PreviewKeyDown+=(_,e)=>{
   bool typing=Keyboard.FocusedElement is TextBox,ctrl=Keyboard.Modifiers==ModifierKeys.Control;if(e.Key==Key_.Escape&&Keyboard.FocusedElement is not ComboBox{IsDropDownOpen:true}){if(sculpt){Take(tool);UpdateLightBar();Lines();}else if(pathNext){pathNext=false;Take(tool);}else Close();e.Handled=true;}
   else if(typing)return;else if(ctrl&&e.Key==Key_.Z){Step(undo,redo);e.Handled=true;}else if(ctrl&&e.Key==Key_.Y){Step(redo,undo);e.Handled=true;}else if(ctrl&&e.Key==Key_.D){Try(Twin);e.Handled=true;}else if(e.Key==Key_.Delete&&picked is Guid id){Remove(id);e.Handled=true;}
   else if(e.Key is Key_.Less or Key_.More){brush.Value=Math.Clamp(brush.Value+(e.Key==Key_.More?.05:-.05),0,1);e.Handled=true;}
  };
  Closing+=(_,e)=>{if(Result==null&&!quiet&&(!ReferenceEquals(Design,first)||undo.Count>0)&&MessageBox.Show(this,Ui.T("Close without saving this background?"),Ui.T("Make a background"),MessageBoxButton.YesNo,MessageBoxImage.None,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;};Closed+=(_,_)=>view.StopRenderingTimers();
  picked=(start.Layers.LastOrDefault(l=>l.Kind=="Strings")??start.Layers.LastOrDefault())?.Id;Take("Ribbon of light");Show_();
 }
 static readonly string[] Sections=["Verse","Chorus","Bridge","Intro"],MirrorNames=["No mirror","Left and right","Top and bottom","Four ways","Kaleidoscope, 6","Kaleidoscope, 8","Kaleidoscope, 12","Kaleidoscope, 16"];readonly List<(Slider,Func<LivingTouch,double>)> touches=[];
 static class Key_{public const Key Escape=KeyCode.Escape,Z=KeyCode.Z,Y=KeyCode.Y,D=KeyCode.D,Delete=KeyCode.Delete,Less=KeyCode.OemOpenBrackets,More=KeyCode.OemCloseBrackets;}
 // ---- Small pieces of the window ----------------------------------------------------------------
 static FrameworkElement Side(Panel inside,Dock dock,double wide,Thickness line){var b=new Border{Width=wide,Background=Ui.Side,BorderBrush=Ui.Line,BorderThickness=line,Child=new ScrollViewer{Content=inside,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false}};DockPanel.SetDock(b,dock);return b;}
 static TextBlock Head(string text){var t=Ui.Words(text,16,Ui.Text,true);t.Margin=new Thickness(0,15,0,8);return t;}
 static TextBlock Note(string text){var t=Ui.Words(text,12,Ui.Soft);t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,0,0,6);return t;}
 static ComboBox Choice(IEnumerable<string> names,int at)=>new(){ItemsSource=names.Select(Ui.T).ToArray(),SelectedIndex=at};
 static StackPanel Labelled(string label,ComboBox box){var p=new StackPanel{Margin=new Thickness(0,10,0,0)};var t=Ui.Words(label,12,Ui.Soft);t.Margin=new Thickness(0,0,0,4);p.Children.Add(t);Ui.Named(box,label);p.Children.Add(box);return p;}
 Button Key(string label,Action run,string? tip=null){var b=new Button{Content=Ui.T(label),Padding=new Thickness(10,4,10,4),MinHeight=30,Margin=new Thickness(0)};Ui.Named(b,label==""?tip!:label,tip);b.Click+=(_,_)=>Try(run);return b;}
 Button Glyph(string code,string label,Action run,double size=13){var b=Key("",run,label);b.Content=Ui.Glyph(code,size);b.Width=28;b.MinHeight=28;b.Padding=new Thickness(0);b.Background=b.BorderBrush=Ui.Clear;return b;}
 FrameworkElement Slid(string label,Slider s,Action change){
  var p=new StackPanel{Margin=new Thickness(0,10,0,0)};var line=new DockPanel();
  string ValueText()=>label switch{"Lines"=>s.Value.ToString("0"),"Scale"=>Math.Pow(2,2*s.Value-1).ToString("P0"),"Rotation"=>$"{(s.Value-.5)*360:0}°","Horizontal" or "Vertical" or "Curvature"=>$"{s.Value-.5:+0%;-0%;0%}",_=>s.Value.ToString("P0")};
  if(s.Maximum==1){s.SmallChange=.01;s.LargeChange=.1;}
  var amount=Ui.Words(ValueText(),12,Ui.Text);DockPanel.SetDock(amount,Dock.Right);line.Children.Add(amount);line.Children.Add(Ui.Words(label,12,Ui.Soft));p.Children.Add(line);
  Ui.Named(s,label);s.Margin=new Thickness(0,3,0,0);p.Children.Add(s);
  s.ValueChanged+=(_,_)=>{amount.Text=ValueText();change();};return p;
 }
 /// <summary>Each brush is shown by what it really paints.</summary>
 UniformGrid Tiles(Brush_[] all,bool fill=false){
  var grid=new UniformGrid{Columns=3,Margin=new Thickness(-2,0,-2,0)};foreach(var b in all){
   var stack=new StackPanel();stack.Children.Add(new Border{Height=47,CornerRadius=new CornerRadius(7,7,0,0),Background=Shade.Picture(Sample(b,fill))});RenderOptions.SetBitmapScalingMode(stack,BitmapScalingMode.HighQuality);var t=Ui.Words(b.Name,12);t.TextWrapping=TextWrapping.Wrap;t.TextAlignment=TextAlignment.Center;t.HorizontalAlignment=HorizontalAlignment.Center;t.Margin=new Thickness(2,3,2,4);t.MinHeight=14;stack.Children.Add(t);
   var key=Key("",()=>{if(fill)Fill(b.Kind);else Take(b.Name);},b.Name);key.ToolTip=Ui.T(b.Tip);key.Content=stack;key.Padding=new Thickness(0);key.Margin=new Thickness(2);key.HorizontalContentAlignment=HorizontalAlignment.Stretch;key.VerticalContentAlignment=VerticalAlignment.Top;if(!fill)tools[b.Name]=key;grid.Children.Add(key);
  }return grid;
 }
 internal static BitmapSource Sample(Brush_ b,bool fill,int wide=160,double beat=40.2){
  if(wide==160&&samples.TryGetValue(b.Name,out var known))return known;const string wave="80,640 200,430 340,390 470,520 600,660 740,620 900,380";LivingLayer l(string kind,string color,string? path,string move="Still",string? second=null,string blend="Light",string? shape=null,double size=.5)=>new(Guid.NewGuid(),kind,color,.95,size,.4,move,path,Color2:second,Blend:blend,Shape:shape);
  bool push=LivingLayer.Pushes.Contains(b.Kind);LivingLayer[] layers=fill?[l(b.Kind,"#8FC7E8",null)]:push?[..Enumerable.Range(0,7).Select(i=>l("Ribbon",i%2==0?"#F3B56B":"#6FB6D9",$"-50,{80+i*140} 1050,{80+i*140}",size:.25)),l(b.Kind,"#FFFFFF",b.Kind=="Wind"?"150,800 400,300 850,250":"500,500",size:.9) with{Amount=1}]:
   b.Kind switch{"Cutout"=>[l("Cutout","#7FA6D9","-50,1050 -50,650 180,480 380,620 600,350 820,560 1050,470 1050,1050",second:"#33507F",blend:"Cover",size:.1)],"Stamp"=>[l("Stamp","#FFD98A","160,560 830,420",shape:"Star",size:.55)],"Glow"=>[l("Glow","#FFC98A","500,500",size:.6)],"Fire"=>[l("Fire","#FFD27A","180,880 820,880",second:"#E0451F",size:.8)],"Veil"=>[l("Veil","#7FE0B4","60,900 350,780 620,880 950,760",second:"#5A6FE0",size:.9)],
   "Ink" or "Chalk" or "Bristle"=>[l(b.Kind,b.Kind=="Ink"?"#6FA3E0":b.Kind=="Chalk"?"#F0E9DA":"#E08A5D",wave,blend:"Cover",size:.8,second:b.Kind=="Bristle"?"#F2C879":null)],"Sparks"=>[l("Sparks","#FFE3A8",wave,shape:b.Shape,size:.9),l("Sparks","#FFFFFF",wave,shape:b.Shape,size:1)],"Strings"=>[l("Strings","#F2D9A6","0,560 1000,440",size:1)],_=>[l(b.Kind,"#F3B56B",wave,second:b.Kind=="Ribbon"?"#E06F8B":null,size:.75)]};
  int tall=wide*9/16;var px=new byte[wide*tall*4];new LivingPainter(wide,tall).Paint(new(new(Guid.NewGuid(),"Sample","","#1B2333","#10151F",layers),LivingMood.AsMade,72,1,0,1),beat,.6,px);var made=BitmapSource.Create(wide,tall,96,96,PixelFormats.Bgr32,null,px,wide*4);made.Freeze();return wide==160?samples[b.Name]=made:made;
 }
 void Try(Action run){try{run();}catch(Exception e){said.Text=Ui.T(e.Message);}}
 void Pick(FrameworkElement at,string now,Action<string> set)=>ColorPicker.Open(at,now,Resources,c=>{if(ColorPicker.Parse(c) is Color k)set($"#{k.R:X2}{k.G:X2}{k.B:X2}");},()=>{});
 // ---- Changing the design -----------------------------------------------------------------------
 /// <summary>One step on the undo list. Changes with the same tag made in quick succession count as one.</summary>
 void Change(LivingDesign next,string? tag=null){
  if(!next.Valid)throw new InvalidDataException(next.Layers.Length>LivingDesign.MostLayers?"This background is full. Remove something first.":"That does not fit in a background.");
  if(tag==null||tag!=lastTag||(DateTime.UtcNow-lastAt).TotalSeconds>1)undo.Push(Design);lastTag=tag;lastAt=DateTime.UtcNow;redo.Clear();
  bool drag=tag!=null&&Mouse.LeftButton==MouseButtonState.Pressed&&Mouse.Captured is Thumb&&
   Design.Layers.Length==next.Layers.Length&&Design.Sky==next.Sky&&Design.Hold==next.Hold;
  Design=next;
  // The thumb already owns its value and readout. Avoid rebuilding the
  // swatches and every layer button for every pointer sample.
  if(drag){undoKey.IsEnabled=true;undoKey.Opacity=1;redoKey.IsEnabled=false;redoKey.Opacity=.35;Draw();Lines();}
  else Show_();
 }
 void Step(Stack<LivingDesign> from,Stack<LivingDesign> to){if(from.Count==0||handle>=0||stroke!=null||moving!=null)return;to.Push(Design);Design=from.Pop();lastTag=null;if(Design.Layers.All(l=>l.Id!=picked))picked=Design.Layers.LastOrDefault()?.Id;Show_();}
 internal void Undo()=>Step(undo,redo);
 LivingDesign With(Guid id,Func<LivingLayer,LivingLayer> f)=>Design with{Layers=Design.Layers.Select(l=>l.Id==id?f(l):l).ToArray()};
 void Add(LivingLayer l){picked=l.Id;Change(Design with{Layers=[..Design.Layers,l]});}
 internal void Fill(string kind)=>Add(new(Guid.NewGuid(),kind,colors[color],.55,.55,.35,Mirror:Mirrored));
 internal void Remove(Guid id){var left=Design.Layers.Where(l=>l.Id!=id).ToArray();if(picked==id)picked=left.LastOrDefault()?.Id;Change(Design with{Layers=left});}
 internal void Set(Func<LivingLayer,LivingLayer> f,string tag){if(picked is Guid id)Change(With(id,f),tag+id);}
 internal LivingLayer? Chosen=>Design.Layers.FirstOrDefault(l=>l.Id==picked);
 void Raise(int by){if(picked is not Guid id)return;var l=Design.Layers.ToList();int i=l.FindIndex(x=>x.Id==id),to=i+by;if(to<0||to>=l.Count)return;(l[i],l[to])=(l[to],l[i]);Change(Design with{Layers=l.ToArray()});}
 void Twin(){if(Chosen is not LivingLayer l)return;var made=l with{Id=Guid.NewGuid(),Path=l.Path==null?null:LivingPath.Shift(l.Path,.03,.04)};var all=Design.Layers.ToList();all.Insert(all.FindIndex(x=>x.Id==l.Id)+1,made);picked=made.Id;Change(Design with{Layers=all.ToArray()});}
 void Reshape(string tag,double scale=1,double turn=0,bool flip=false)=>Set(l=>l.Path==null?l:l with{Path=LivingPath.Shift(l.Path,0,0,scale,turn,flip)},tag);
 int Mirrored=>LivingLayer.Mirrors[Math.Max(0,mirror?.SelectedIndex??0)];
 internal void Take(string name){sculpt=false;tool=name;pathNext=false;foreach(var (k,b) in tools){bool on=k==name;b.Background=on?Ui.Blue:Ui.Control;b.BorderBrush=on?Ui.Sky:Ui.Clear;AutomationProperties.SetItemStatus(b,on?"On":"Off");}stage.Cursor=name=="Move"?Cursors.SizeAll:name=="Pick color"?Cursors.Cross:Cursors.None;var selectedTool=Named_(name);
  if(paceText!=null){UpdateLightBar();Lines();}
  if(shapeRow!=null)shapeRow.Visibility=selectedTool?.Shape!=null?Visibility.Visible:Visibility.Collapsed;
  if(selectedTool?.Shape is string s&&shape!=null)shape.SelectedIndex=Array.IndexOf(LivingLayer.Shapes,s);
  Cursor_(null);if(said!=null)said.Text="";
  AutomationProperties.SetHelpText(stage,Ui.T(selectedTool?.Tip??name));
 }
 internal void Rule(string ruled,int mirrors){ruler.SelectedIndex=Array.IndexOf(LivingGuide.Names,ruled);mirror.SelectedIndex=Array.IndexOf(LivingLayer.Mirrors,mirrors);}
 internal void Harmony(string way){colors=LivingHarmony.From(colors[color],way);color=0;Show_();}
 // ---- Painting ----------------------------------------------------------------------------------
 /// <summary>Every point the hand made since the last time, with how hard a pen pressed. A mouse or finger counts as full.</summary>
 (Point At,double Force)[] Pen(MouseEventArgs e){
  Point at(Point p)=>new(p.X/Math.Max(1,stage.ActualWidth),p.Y/Math.Max(1,stage.ActualHeight));
  if(e.StylusDevice is {TabletDevice.Type:TabletDeviceType.Stylus} pen){var all=pen.GetStylusPoints(stage);if(all.Count>0)return all.Select(p=>(at(new(p.X,p.Y)),Math.Clamp(p.PressureFactor*1.25,.04,1))).ToArray();}return[(at(e.GetPosition(stage)),1)];
 }
 internal void Press(Point p,double force=1){
  stroke=null;moving=null;Cursor_(null);if(TouchHandle(p))return;if(pathNext){stroke=[(p.X,p.Y,1,0)];hand.Restart();return;}
  if(tool=="Pick color"){var c=Under(p);colors[color]=c;Show_();said.Text=c;return;}
  if(tool=="Move"){
   LivingLayer? near=null;double best=.12;foreach(var l in Design.Layers.Where(l=>l.Painted&&!l.Hidden))foreach(var q in Dense(LivingPath.Points(l.Path!))){var at=Position(new(q.X,q.Y),l.Line);double d=Math.Sqrt(Math.Pow((at.X-p.X)*16/9,2)+Math.Pow(at.Y-p.Y,2));if(d<=best){best=d;near=l;}}
   if(near==null){said.Text=Ui.T("Press on something you painted, then drag it.");return;}picked=near.Id;moving=near.Path;before=Design;pressed=p;Show_();return;
  }
  if(tool=="Rub out"){if(Chosen is not {Pushing:false} l){said.Text=Ui.T("Choose what to rub out on the right first.");return;}if((l.Cuts?.Length??0)>=LivingLayer.MostCuts){said.Text=Ui.T("That is all that can be rubbed out of one layer.");return;}}
  else if(Design.Layers.Length>=LivingDesign.MostLayers){said.Text=Ui.T("This background is full. Remove something first.");return;}
  hand.Restart();stroke=[(p.X,p.Y,force,0)];Draw();
 }
 static IEnumerable<(double X,double Y)> Dense((double X,double Y,double W)[] p){for(int i=0;i<p.Length;i++){yield return(p[i].X,p[i].Y);if(i+1<p.Length)for(int k=1;k<8;k++)yield return(p[i].X+(p[i+1].X-p[i].X)*k/8,p[i].Y+(p[i+1].Y-p[i].Y)*k/8);}}
 internal void Drag(Point p,double force=1){
  if(sculpt){DragHandle(p);return;}
  if(moving!=null&&picked is Guid id){
   if(before?.Layers.SingleOrDefault(l=>l.Id==id)?.Line is LightPath original){
    Design=With(id,l=>l with{Line=original with{X=Math.Clamp(original.X+p.X-pressed.X,0,1),Y=Math.Clamp(original.Y+p.Y-pressed.Y,0,1)}});Draw();return;
   }
   var q=LivingPath.Points(moving);double dx=Math.Clamp(p.X-pressed.X,-.19-q.Min(a=>a.X),1.19-q.Max(a=>a.X)),dy=Math.Clamp(p.Y-pressed.Y,-.19-q.Min(a=>a.Y),1.19-q.Max(a=>a.Y));var path=LivingPath.Shift(moving,dx,dy);Design=With(id,l=>l with{Path=path});Draw();return;}
  if(stroke==null)return;var last=stroke[^1];double now=hand.Elapsed.TotalSeconds;if(Math.Abs(last.X-p.X)+Math.Abs(last.Y-p.Y)<.0015)return;stroke.Add((p.X,p.Y,force,now));if(pathNext)Lines();else Draw();
 }
 internal void Release(){
  if(moving!=null||handle>=0){handle=-1;moving=null;if(!ReferenceEquals(before,Design)&&before!=null){undo.Push(before);redo.Clear();lastTag=null;}before=null;Show_();return;}
  if(stroke==null)return;var done=stroke;
  if(pathNext){stroke=null;pathNext=false;Take(tool);Try(()=>{var way=LivingPath.Travel(done.Select((q,i)=>(q.X,q.Y,Math.Max(q.At,i*1e-4))).ToArray());Set(l=>l with{Guide=way},"guide");said.Text=Ui.T("It now moves the way your hand moved.");});Lines();return;}
  if(tool=="Rub out"){var cut=new LivingCut(Drawn(),brush.Value);stroke=null;Try(()=>Set(l=>l with{Cuts=[..l.Cuts??[],cut]},"cut"+Guid.NewGuid()));return;}
  var made=Fresh();stroke=null;Try(()=>{if(made.Kind=="Cutout"&&LivingPath.Points(made.Path!).Length<3)throw new InvalidDataException("Draw all the way around a shape.");Add(made);said.Text="";});Draw();
 }
 string Drawn(){var s=stroke!;string way=LivingGuide.Names[Math.Max(0,ruler.SelectedIndex)];if(way=="Free hand"&&Keyboard.Modifiers==ModifierKeys.Shift)way="Straight line";return LivingPath.From(way=="Free hand"||s.Count<2?s.Select(q=>(q.X,q.Y,q.W)).ToArray():LivingGuide.Draw(way,s[0].X,s[0].Y,s[^1].X,s[^1].Y));}
 /// <summary>A stroke as it is drawn. It holds still until the hand lets go.</summary>
 LivingLayer Fresh(bool still=false){var b=Named_(tool)!;bool push=LivingLayer.Pushes.Contains(b.Kind);return new(still?Guid.Empty:Guid.NewGuid(),b.Kind,push?"#FFFFFF":colors[color],b.Blend=="Cover"?.9:.7,b.Kind=="Cutout"?.12:brush.Value,push||b.Kind is "Fire" or "Stream"?.5:.4,still&&!push?"Still":b.Move,Drawn(),Blend:b.Blend,Mirror:Mirrored,Shape:b.Shape==null?null:LivingLayer.Shapes[Math.Max(0,shape.SelectedIndex)],Beat:b.Kind=="Strings"?.6:0,Color2:b.Kind=="Fire"&&!still?Deeper(colors[color]):null);}
 static string Deeper(string c){var (h,s,l)=LivingColor.Read(c)!.Value.Hsl();return LivingColor.FromHsl(h-.05,Math.Max(s,.7),l*.55).Hex;}
 string Under(Point p){var b=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);var v=new DrawingVisual();using(var d=v.RenderOpen())d.DrawRectangle(new VisualBrush(view),null,new Rect(0,0,320,180));b.Render(v);var px=new byte[4];b.CopyPixels(new Int32Rect((int)Math.Clamp(p.X*320,0,319),(int)Math.Clamp(p.Y*180,0,179),1,1),px,4,0);return$"#{px[2]:X2}{px[1]:X2}{px[0]:X2}";}
 // ---- Showing it --------------------------------------------------------------------------------
 void Draw(){
  if(paceText==null||showWords==null)return;var shown=Design;if(stroke!=null&&!pathNext)shown=tool=="Rub out"?With(picked!.Value,l=>l with{Cuts=[..l.Cuts??[],new(Drawn(),brush.Value)]}):Design with{Layers=[..Design.Layers,Fresh(true)]};double speed=Math.Round(pace.Value);paceText.Text=$"{speed:0} BPM";
  view.Song=new Occurrence(Guid.Empty,Guid.Empty,Guid.Empty,0,0,Guid.Empty,"",Sections[Math.Max(0,part.SelectedIndex)],"#000000",song?.Cue??new Cue(Guid.Empty,"",words,[]),song?.Key??"",0,$"{speed:0} BPM");
  view.Preview((showWords.IsChecked==true?words:words with{Elements=[]}) with{BackgroundEffect=new(Living:new(shown,original.IsChecked==true?LivingMood.AsMade:LivingMood.Follow))});
 }
 readonly Ellipse ring=new(){Stroke=Brushes.White,StrokeThickness=1.4,IsHitTestVisible=false};
 void Cursor_(Point? at){over.Children.Remove(ring);if(sculpt||at is not Point p||tool is "Move" or "Pick color"||pathNext)return;double r=Math.Max(4,stage.ActualHeight*(tool=="Rub out"?.012+.14*brush.Value:Named_(tool)?.Kind switch{"Glow"=>.05+.24*brush.Value,"Smoke"=>.05+.2*brush.Value,"Wind" or "Ripple" or "Swirl" or "Shimmer"=>.06+.36*brush.Value,"Cutout"=>.006,"Stamp"=>.02+.2*brush.Value,"Fire"=>.02+.08*brush.Value,_=>.015+.09*brush.Value}));ring.Width=ring.Height=r*2;Canvas.SetLeft(ring,p.X-r);Canvas.SetTop(ring,p.Y-r);over.Children.Add(ring);}
 /// <summary>Where the mirrors are, and the path a chosen part travels.</summary>
 void Lines(){
  if(over==null||mirror==null)return;over.Children.Clear();double w=stage.ActualWidth,h=stage.ActualHeight;if(w<2)return;Handles(w,h);void line(double x0,double y0,double x1,double y1)=>over.Children.Add(new System.Windows.Shapes.Line{X1=x0,Y1=y0,X2=x1,Y2=y1,Stroke=new SolidColorBrush(Color.FromArgb(90,255,255,255)),StrokeThickness=1,StrokeDashArray=[4,4]});
  int m=Mirrored;if(m is 1 or 4)line(w/2,0,w/2,h);if(m is 2 or 4)line(0,h/2,w,h/2);if(m>4)for(int i=0;i<m/2;i++){double a=Math.PI/2+i*Math.PI*2/m;double x=Math.Cos(a)*w,y=Math.Sin(a)*w;line(w/2-x,h/2-y,w/2+x,h/2+y);}
  void route(IEnumerable<Point> points)=>over.Children.Add(new Polyline{Points=new PointCollection(points),Stroke=Brushes.White,StrokeThickness=2,StrokeDashArray=[1,2],Opacity=.8});if(pathNext&&stroke!=null)route(stroke.Select(p=>new Point(p.X*w,p.Y*h)));else if(Chosen is {Guide:string g})route(LivingPath.Points(g).Select(p=>new Point(p.X*w,p.Y*h)));
 }
 void Show_(){
  topChip.Background=Ink(Design.Top);bottomChip.Background=Ink(Design.Bottom);undoKey.IsEnabled=undo.Count>0;redoKey.IsEnabled=redo.Count>0;undoKey.Opacity=undoKey.IsEnabled?1:.35;redoKey.Opacity=redoKey.IsEnabled?1:.35;
  swatches.Children.Clear();for(int i=0;i<colors.Length;i++){int at=i;Button b=null!;b=Key("",()=>{if(color==at)Pick(b,colors[at],c=>{colors[at]=c;b.Background=Ink(c);});else{color=at;Show_();}},$"Color {i+1}");b.ToolTip=Ui.T("Click to paint with it. Click again to change it.");b.Width=30;b.MinHeight=b.Height=30;b.Padding=new Thickness(0);b.Margin=new Thickness(0,0,4,7);b.Background=Ink(colors[i]);b.BorderBrush=i==color?Brushes.White:Ui.Edge;b.BorderThickness=new Thickness(i==color?2:1);swatches.Children.Add(b);}
  layerCount.Text=Design.Layers.Length.ToString();
  rows.Children.Clear();foreach(var l in Design.Layers.Reverse()){
   var row=new DockPanel{Height=32,LastChildFill=true};var gone=Glyph("\uE74D","Remove "+Name_(l),()=>Remove(l.Id),12);DockPanel.SetDock(gone,Dock.Right);row.Children.Add(gone);var eye=Glyph(l.Hidden?"\uED1A":"\uE7B3",(l.Hidden?"Show ":"Hide ")+Name_(l),()=>Change(With(l.Id,x=>x with{Hidden=!x.Hidden})),12);DockPanel.SetDock(eye,Dock.Right);row.Children.Add(eye);
   var face=new DockPanel();if(l.Pushing||l.Picture!=null)face.Children.Add(new Border{Width=14,Margin=new Thickness(l.Clip?14:2,0,9,0),Child=Ui.Glyph(l.Pushing?"\uE81E":"\uE91B",12,Ui.Soft)});else face.Children.Add(new Border{Width=14,Height=14,CornerRadius=new CornerRadius(4),Background=l.Color2==null?Ink(l.Color):Shade.Line(Ink(l.Color).Color,Ink(l.Color2).Color,0),Margin=new Thickness(l.Clip?14:2,0,9,0)});var t=Ui.Words(Name_(l),13);t.Opacity=l.Hidden?.75:1;face.Children.Add(t);var open=Key("",()=>{picked=l.Id;Show_();},"Choose "+Name_(l));open.ToolTip=Name_(l);open.Content=face;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;AutomationProperties.SetItemStatus(open,Ui.T(l.Id==picked?"On":"Off"));open.Background=l.Id==picked?Ui.Blue:Ui.Clear;open.BorderBrush=Ui.Clear;open.Padding=new Thickness(6,2,6,2);row.Children.Add(open);rows.Children.Add(row);ShowLayer(open,l.Id);
  }
  if(Design.Layers.Length==0)rows.Children.Add(Note("Nothing yet. Draw on the picture, or fill the screen with something."));
  UpdateLightBar();FillChosen();filling=true;foreach(var (s,get) in touches)s.Value=get(Design.Touch??new());filling=false;Draw();Lines();
 }
 static string Name_(LivingLayer l)=>l.Kind==LivingLayer.Photo?Ui.T("Photo"):Ui.T(First.Concat(More).Concat(Pushes).FirstOrDefault(b=>b.Kind==l.Kind&&(b.Shape==null)==(l.Shape==null)&&(l.Shape==null||l.Kind=="Stamp"||l.Shape==b.Shape))?.Name??l.Kind);
 Guid? shownFor;readonly List<Action<LivingLayer>> refresh=[];static bool fine;
 /// <summary>The controls of the chosen part. They are kept while a slider is being dragged.</summary>
 void FillChosen(){
  if(Chosen is not LivingLayer now){chosen.Children.Clear();refresh.Clear();shownFor=layerInView=null;return;}
  if(shownFor!=now.Id){
   chosen.Children.Clear();refresh.Clear();shownFor=now.Id;bool push=now.Pushing,photo=now.Picture!=null;chosen.Children.Add(new Border{Height=1,Background=Ui.Line,Margin=new Thickness(0,12,0,0)});Panel into=chosen;
   Button paint(string label,Func<LivingLayer,string?> get,Func<LivingLayer,string,LivingLayer> set){var chip=Chip();var p=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(chip);var t=Ui.Words(label);t.Margin=new Thickness(8,0,0,0);p.Children.Add(t);Button key=null!;key=Key("",()=>Pick(key,get(Chosen!)??Chosen!.Color,c=>Set(x=>set(x,c),label)),label+" of this part");key.Content=p;key.HorizontalContentAlignment=HorizontalAlignment.Left;key.Margin=new Thickness(2);refresh.Add(l=>chip.Background=get(l) is string c?Ink(c):Ui.Clear);return key;}
   if(!push&&!photo){var two=new UniformGrid{Columns=2,Margin=new Thickness(-2,0,-2,0)};two.Children.Add(paint("Color",l=>l.Color,(l,c)=>l with{Color=c}));two.Children.Add(paint("Into",l=>l.Color2,(l,c)=>l with{Color2=c}));chosen.Children.Add(two);}
   void slide(string label,Func<LivingLayer,double> get,Func<LivingLayer,double,LivingLayer> set){var s=new Slider{Minimum=0,Maximum=1};into.Children.Add(Slid(label,s,()=>{if(!filling)Try(()=>Set(x=>set(x,Math.Round(s.Value,3)),label));}));refresh.Add(l=>s.Value=get(l));}
   ComboBox choose(string label,string[] names,Func<LivingLayer,int> get,Func<LivingLayer,int,LivingLayer> set){var box=Choice(names,-1);into.Children.Add(Labelled(label,box));box.SelectionChanged+=(_,_)=>{if(!filling&&box.SelectedIndex>=0)Try(()=>Set(x=>set(x,box.SelectedIndex),label+Guid.NewGuid()));};refresh.Add(l=>box.SelectedIndex=get(l));return box;}
   WrapPanel keys(params (string Label,string Tip,Action Run)[] all){var w=new WrapPanel{Margin=new Thickness(0,8,0,0)};foreach(var (label,tip,run) in all){var b=Key(label,run,tip);b.Margin=new Thickness(0,4,5,0);b.Padding=new Thickness(8,3,8,3);w.Children.Add(b);}into.Children.Add(w);return w;}
   if(now.Kind=="Strings"){
    var count=new Slider{Minimum=1,Maximum=24,IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=2};
    chosen.Children.Add(Slid("Lines",count,()=>{if(!filling)Set(l=>l with{Line=Settings(l) with{Count=(int)count.Value}},"count");}));
    refresh.Add(l=>count.Value=l.Line?.Count??6);
    void pathControl(string label,Func<LightPath,double> get,Func<LightPath,double,LightPath> set)=>
     slide(label,l=>get(Settings(l)),(l,v)=>l with{Line=set(Settings(l),v)});
    pathControl("Line width",x=>x.Width,(x,v)=>x with{Width=v});
    pathControl("Glow",x=>x.Glow,(x,v)=>x with{Glow=v});
    pathControl("Curvature",x=>x.Bend,(x,v)=>x with{Bend=v});
    pathControl("Ripple",x=>x.Ripple,(x,v)=>x with{Ripple=v});
    var place=new StackPanel();
    chosen.Children.Add(new Expander{Header=Ui.T("Position, scale and taper"),Content=place,Margin=new Thickness(0,10,0,0)});
    into=place;
    pathControl("Horizontal",x=>x.X,(x,v)=>x with{X=v});pathControl("Vertical",x=>x.Y,(x,v)=>x with{Y=v});
    pathControl("Scale",x=>x.Zoom,(x,v)=>x with{Zoom=v});pathControl("Rotation",x=>x.Angle,(x,v)=>x with{Angle=v});
    pathControl("Taper",x=>x.Taper,(x,v)=>x with{Taper=v});
    keys(("Reset geometry","Recenter the path and reset its line controls",()=>Set(l=>l with{Line=new()},"reset")));
    into=chosen;
   }
   if(now.Kind is "Sparks" or "Stars" or "Embers")slide("Particle density",l=>l.Density??(l.Kind=="Stars"?(190-120*l.Size)/420:l.Kind=="Embers"?76d/180:LivingPainter.SparkCount(l)/220d),(l,v)=>l with{Density=v});
   slide(push?"Strength":"Brightness",l=>l.Amount,(l,v)=>l with{Amount=v});slide(now.Kind=="Strings"?"Spread":photo?"Closer":now.Kind=="Cutout"?"Soft edge":"Size",l=>l.Size,(l,v)=>l with{Size=v});slide("Speed",l=>l.Speed,(l,v)=>l with{Speed=v});
   choose("Time direction",["Forward","Reverse"],l=>l.Reverse?1:0,(l,i)=>l with{Reverse=i==1});
   if(now.Painted&&!push||photo){string[] ids=photo?["Still","Sway","Breathe","Circle","Rise"]:["Still","Sway","Flow","Rise","Fall","Breathe","Circle","Draw"];string[] says=ids.Select(m=>m switch{"Still"=>now.Kind=="Strings"?"Anchored":"Holds still","Sway"=>photo?"Drifts":"Sways","Flow"=>"Light runs along it","Rise"=>"Rises","Fall"=>"Falls","Breathe"=>"Breathes","Circle"=>"Circles",_=>"Draws itself"}).ToArray();choose("How it moves",says,l=>Array.IndexOf(ids,l.Move),(l,i)=>l with{Move=ids[i]});}
   var more=new StackPanel();var open=new Expander{Header=Ui.T("More for this part"),Content=more,IsExpanded=fine||quiet,Margin=new Thickness(0,14,0,0)};open.Expanded+=(_,_)=>fine=true;open.Collapsed+=(_,_)=>fine=false;chosen.Children.Add(open);into=more;
   slide("Follows the beat",l=>l.Beat,(l,v)=>l with{Beat=v});choose("Comes in",["All the time","In the choruses","In the quiet parts","As the song grows"],l=>Array.IndexOf(LivingLayer.Whens,l.When),(l,i)=>l with{When=LivingLayer.Whens[i]});
   if(!push)choose("Mixes as",["Light","Solid paint","Shadow","Tint"],l=>Array.IndexOf(LivingLayer.Blends,l.Blend),(l,i)=>l with{Blend=LivingLayer.Blends[i]});choose("Mirrors",MirrorNames,l=>Array.IndexOf(LivingLayer.Mirrors,l.Mirror),(l,i)=>l with{Mirror=LivingLayer.Mirrors[i]});
   if(now.Shape!=null)choose("Shape",LivingLayer.Shapes,l=>Array.IndexOf(LivingLayer.Shapes,l.Shape),(l,i)=>l with{Shape=LivingLayer.Shapes[i]});
   if(!push){var only=new CheckBox{Content=new TextBlock{Text=Ui.T("Only show where the layer below is painted"),TextWrapping=TextWrapping.Wrap,MaxWidth=205},Margin=new Thickness(0,12,0,0)};only.Click+=(_,_)=>Try(()=>Set(l=>l with{Clip=only.IsChecked==true},"clip"));refresh.Add(l=>only.IsChecked=l.Clip);more.Children.Add(only);}
   if(now.Painted&&!push||photo)keys(("Draw its path","Draw where it travels, as fast or slow as you like",()=>{sculpt=false;UpdateLightBar();pathNext=true;stage.Cursor=Cursors.Pen;said.Text=Ui.T("Draw the way it should travel. It keeps your pace.");}),("Clear path","Stop following the path",()=>Set(l=>l with{Guide=null},"unguide")));
   if(now.Painted)keys(("Bigger","Bigger",()=>Reshape("big",1.1)),("Smaller","Smaller",()=>Reshape("small",1/1.1)),("Turn","Turn it a little",()=>Reshape("turn",turn:Math.PI/12)),("Flip","Flip it left to right",()=>Reshape("flip",flip:true)));
   if(!push)keys(("One color","Go back to a single color",()=>Set(l=>l with{Color2=null},"one")),("Undo rubbing out","Bring back everything rubbed out of this part",()=>Set(l=>l with{Cuts=null},"uncut")));
   into=chosen;keys(("Bring forward","Bring forward",()=>Raise(1)),("Send back","Send back",()=>Raise(-1)),("Copy","Make another one (Ctrl+D)",Twin));
  }
  filling=true;try{foreach(var f in refresh)f(now);}finally{filling=false;}
 }
 // ---- Photos and saving -------------------------------------------------------------------------
 string? Asked(){var f=new Microsoft.Win32.OpenFileDialog{Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};return f.ShowDialog(this)==true?f.FileName:null;}
 void PhotoAsked(){if(Asked() is string f)Photo(f);}void PictureAsked(){if(Asked() is string f)Picture(f);}
 /// <summary>A picture file at a useful size, the right way up even when a phone was held sideways.</summary>
 static BitmapSource Open(string path,int wide){
  if(new FileInfo(path).Length>100_000_000)throw new InvalidDataException("That picture is too large.");int turn=0;try{using var s=File.OpenRead(path);if(BitmapDecoder.Create(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0].Metadata is BitmapMetadata m&&m.GetQuery("System.Photo.Orientation") is ushort o)turn=o switch{3=>180,6=>90,8=>270,_=>0};}catch(Exception e) when(e is NotSupportedException or ArgumentException or InvalidOperationException){}
  var b=new BitmapImage();b.BeginInit();b.UriSource=new Uri(path);b.CacheOption=BitmapCacheOption.OnLoad;b.CreateOptions=BitmapCreateOptions.IgnoreImageCache;if(turn is 90 or 270)b.DecodePixelHeight=wide;else b.DecodePixelWidth=wide;b.EndInit();BitmapSource r=turn==0?b:new TransformedBitmap(b,new RotateTransform(turn));r.Freeze();return r;
 }
 internal void Photo(string path){
  var plain=new FormatConvertedBitmap(Open(path,96),PixelFormats.Bgra32,null,0);var px=new byte[plain.PixelWidth*plain.PixelHeight*4];plain.CopyPixels(px,plain.PixelWidth*4,0);
  var found=PhotoColors.Pick(px);if(found.Length==0)throw new InvalidDataException("No colors were found in that picture.");colors=found.Concat(colors).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToArray();color=0;Show_();said.Text=Ui.T("These are the colors of your photo. Paint with them.");
 }
 internal void Picture(string path){
  var whole=Open(path,1100);double need=Math.Min(1,Math.Max(960d/whole.PixelWidth,540d/whole.PixelHeight));BitmapSource b=need<1?new TransformedBitmap(whole,new ScaleTransform(need,need)):whole;b=new FormatConvertedBitmap(b,PixelFormats.Bgr24,null,0);if(b.PixelHeight>1200)b=new CroppedBitmap(b,new Int32Rect(0,(b.PixelHeight-1200)/2,b.PixelWidth,1200));
  foreach(var quality in new[]{88,78,66,50}){var e=new JpegBitmapEncoder{QualityLevel=quality};e.Frames.Add(BitmapFrame.Create(b));using var s=new MemoryStream();e.Save(s);if(s.Length>LivingPictures.MostBytes)continue;LivingFrames.Ready();var id=LivingPictures.Add(s.ToArray());Add(new(Guid.NewGuid(),LivingLayer.Photo,"#FFFFFF",.85,.05,.3,"Sway",Blend:"Cover",Picture:id));said.Text=Ui.T("Now paint wind, ripples or a swirl over it to bring it to life.");return;}
  throw new InvalidDataException("That picture is too large.");
 }
 internal string[] Colors=>colors;internal void Called(string title,string by){name.Text=title;maker.Text=by;}
 internal void Save(){
  if(name.Text.Trim()==""){name.Focus();throw new InvalidDataException("Give your background a name first.");}
  var made=Design with{Name=name.Text.Trim(),MadeBy=maker.Text.Trim()};if(!made.Valid)throw new InvalidDataException("That does not fit in a background.");Keep?.Invoke(made);Result=made;Close();
 }
}
