using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Studio.Core;
namespace PresenterStudio;
// The bar above the slide, the object list, and the small controls the inspector is built from.
public sealed partial class VisualEditor{
 static readonly Brush On=Ui.Blue,Nothing=Ui.Clear;
 readonly StackPanel insertTools=new(){Orientation=Orientation.Horizontal},wordTools=new(){Orientation=Orientation.Horizontal},shapeTools=new(){Orientation=Orientation.Horizontal},slideTools=new(){Orientation=Orientation.Horizontal};
 readonly TextBox sizeShown=new(){Width=52,Padding=new Thickness(2,4,2,4),TextAlignment=TextAlignment.Center,Margin=new Thickness(0)};readonly TextBlock fontShown=new(){TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Width=108,TextAlignment=TextAlignment.Left};
 readonly Border inkShown=new(){Height=4,Width=17,CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom},fillShown=new(){Width=18,Height=18,CornerRadius=new CornerRadius(5),BorderBrush=Ui.Edge,BorderThickness=new Thickness(1)},paperShown=new(){Width=18,Height=18,CornerRadius=new CornerRadius(5),BorderBrush=Ui.Edge,BorderThickness=new Thickness(1)};
 Button boldKey=null!,italicKey=null!,underKey=null!,strikeKey=null!,arrangeKey=null!;readonly Dictionary<string,Button> sideKeys=[],heightKeys=[];bool syncing;
 Button Tool(object face,string name,Action run,double wide=32,string? tip=null){
  var b=new Button{Content=face,Width=wide,Height=32,MinHeight=0,Padding=new Thickness(0),Margin=new Thickness(1,0,1,0),Background=Nothing,BorderBrush=Nothing};Ui.Named(b,name,tip);b.Click+=(_,_)=>Guarded(run);return b;
 }
 Button Tool(string glyph,string name,Action run)=>Tool(Ui.Glyph(glyph),name,run);
 static TextBlock Letter(string text,FontWeight? weight=null,FontStyle? slant=null,TextDecorationCollection? line=null)=>new(){Text=text,FontSize=14,FontWeight=weight??FontWeights.Normal,FontStyle=slant??FontStyles.Normal,TextDecorations=line,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 Button Menu(object face,string name,params (string Label,Action Run)[] items){
  Button b=null!;var m=new ContextMenu();foreach(var (label,pick) in items){var i=new MenuItem{Header=Ui.T(label)};i.Click+=(_,_)=>Guarded(pick);m.Items.Add(i);}b=Tool(face,name,()=>{m.PlacementTarget=b;m.Placement=PlacementMode.Bottom;m.IsOpen=true;});return b;
 }
 FrameworkElement ToolRow(){
  void into(Panel p,params UIElement[] all){foreach(var e in all)p.Children.Add(e);}
  into(insertTools,Tool("\uE8D2","Text",()=>Add(ShapeType.Text)),Menu(Ui.Picture("Shapes"),"Shape",GraphicShapes.Types.Select(k=>(Spaced(k),(Action)(()=>Add(k)))).ToArray()),Menu(Ui.Glyph("\uED63"),"Draw",("Pen",()=>Draw("Pen")),("Curves and straight lines",()=>Draw("Curve"))),Tool("\uE91B","Image",()=>AddFile(ShapeType.Image)));
  if(stageMode)into(insertTools,Tool("\uE786","Slide picture",()=>Add(ShapeType.SlideView)));else into(insertTools,Tool("\uE714","Video",()=>AddFile(ShapeType.Video)),Tool("\uE774","Web page",AddWeb));into(insertTools,Tool("\uE735","Graphics",StickerPicker),Ui.Rule());
  // Words.
  var face=new DockPanel{Margin=new Thickness(9,0,8,0)};var down=Ui.Glyph("\uE70D",9,Ui.Soft);DockPanel.SetDock(down,Dock.Right);face.Children.Add(down);face.Children.Add(fontShown);Button fontKey=null!;fontKey=Tool(face,"Font",()=>FontPicker(fontKey),136);fontKey.HorizontalContentAlignment=HorizontalAlignment.Stretch;fontKey.Background=Ui.Field;fontKey.BorderBrush=Ui.Edge;
  Ui.Named(sizeShown,"Text size");void takeSize(){if(!syncing&&double.TryParse(sizeShown.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)&&n>0)Guarded(()=>SetSize(n));SyncBar();}
  sizeShown.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){takeSize();e.Handled=true;}else if(e.Key==Key.Escape){SyncBar();canvasHost.Focus();e.Handled=true;}};sizeShown.LostKeyboardFocus+=(_,_)=>{if(sizeShown.Text!=N(SizeNow()))takeSize();};
  double step(int way){double s=SizeNow();double by=s<24?2:s<60?4:s<140?8:16;return way>0?Math.Floor(s/by)*by+by:Math.Max(1,Math.Ceiling(s/by)*by-by);}
  var ink=new Grid{Width=20,Height=22};ink.Children.Add(new TextBlock{Text="A",FontSize=14,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top});ink.Children.Add(inkShown);Button inkKey=null!;inkKey=Tool(ink,"Text color",()=>PickColor(inkKey,color,true));
  into(wordTools,fontKey,Tool(Ui.Glyph("\uE738",10),"Smaller text",()=>SetSize(step(-1)),24),sizeShown,Tool(Ui.Glyph("\uE710",10),"Larger text",()=>SetSize(step(1)),24),inkKey,Ui.Rule(),
   boldKey=Tool(Letter("B",FontWeights.Bold),"Bold",()=>Flip(bold,"Bold"),30,"Bold (Ctrl+B)"),italicKey=Tool(Letter("I",null,FontStyles.Italic),"Italic",()=>Flip(italic,"Italic"),30,"Italic (Ctrl+I)"),underKey=Tool(Letter("U",null,null,TextDecorations.Underline),"Underline",()=>Flip(underline,"Underline"),30,"Underline (Ctrl+U)"),strikeKey=Tool(Letter("S",null,null,TextDecorations.Strikethrough),"Strikethrough",()=>Flip(strike,"Strike"),30),Ui.Rule());
  foreach(var (way,glyph,name) in new[]{("Left","\uE8E4","Words to the left"),("Center","\uE8E3","Words in the center"),("Right","\uE8E2","Words to the right")}){var b=Tool(glyph,name,()=>Restyle(()=>{align.SelectedItem=way;CommitFields();}));b.Width=30;sideKeys[way]=b;wordTools.Children.Add(b);}
  foreach(var (way,name) in new[]{("Top","Words at the top"),("Center","Words in the middle"),("Bottom","Words at the bottom")}){var b=Tool(Ui.Picture("Words"+way),name,()=>Restyle(()=>{vertical.SelectedItem=way;CommitFields();}),30);heightKeys[way]=b;wordTools.Children.Add(b);}
  Button fillKey=null!;fillKey=Tool(Chip(fillShown,"Fill"),"Fill color",()=>PickColor(fillKey,color,false),70);into(shapeTools,fillKey);
  Button paperKey=null!;paperKey=Tool(Chip(paperShown,"Background"),"Background color",()=>PickColor(paperKey,background,false,ApplyBackground),112);into(slideTools,paperKey,Tool(Ui.Words("Gradient and motion…"),"Gradient and motion…",EditBackgroundEffects,150));if(!stageMode)into(slideTools,Tool(Ui.Words("Living background…"),"Living background…",EditLiving,140));
  var arrangeFace=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};arrangeFace.Children.Add(Ui.Picture("Group"));var label=Ui.Words("Arrange");label.Margin=new Thickness(7,0,0,0);arrangeFace.Children.Add(label);arrangeKey=Tool(arrangeFace,"Arrange objects",()=>ArrangePopup(arrangeKey),88);
  return FormatTools(label,fontKey);
 }
 static StackPanel Chip(Border swatch,string text){var p=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};p.Children.Add(swatch);var t=Ui.Words(text);t.Margin=new Thickness(7,0,0,0);p.Children.Add(t);return p;}
 static string Spaced(ShapeType kind)=>kind==ShapeType.Path?"Drawing":System.Text.RegularExpressions.Regex.Replace(kind.ToString(),"(?<=[a-z])(?=[A-Z])"," ");
 Element? Main=>selected is Guid id?author.Current.Elements.FirstOrDefault(e=>e.Id==id):null;
 double SizeNow()=>HasLetters&&words!.Selection.GetPropertyValue(TextElement.FontSizeProperty) is double s?Math.Round(s/wordsScale,1):Main?.Size??64;
 /// <summary>Makes the bar show the chosen object, or the highlighted letters while typing on the slide.</summary>
 void SyncBar(){
  if(boldKey==null)return;var e=Main;bool text=e?.Type==ShapeType.Text,shape=e!=null&&(GraphicShapes.IsGraphic(e.Type)||e.Type==ShapeType.Path);static Visibility on(bool b)=>b?Visibility.Visible:Visibility.Collapsed;
  wordTools.Visibility=on(text);shapeTools.Visibility=on(shape);slideTools.Visibility=on(e==null);arrangeKey.Visibility=on(e!=null);wordTools.IsEnabled=shapeTools.IsEnabled=e is {Locked:false};
  Brush? look(string? c)=>ColorPicker.Parse(c) is Color k?new SolidColorBrush(k):null;paperShown.Background=look(author.Current.Background);if(e==null)return;fillShown.Background=look(e.Color);if(!text)return;
  var d=e.Decoration??new();bool b=e.Bold,i=e.Italic,u=d.Underline,s=d.Strike;string face=e.Font;Brush? ink=look(e.Color);
  if(HasLetters){var sel=words!.Selection;b=sel.GetPropertyValue(TextElement.FontWeightProperty) is FontWeight w&&w.ToOpenTypeWeight()>=600;i=sel.GetPropertyValue(TextElement.FontStyleProperty) is FontStyle f&&f!=FontStyles.Normal;var lines=sel.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection??[];u=lines.Any(x=>x.Location==TextDecorationLocation.Underline);s=lines.Any(x=>x.Location==TextDecorationLocation.Strikethrough);face=sel.GetPropertyValue(TextElement.FontFamilyProperty) is FontFamily q?q.Source:"Several fonts";ink=sel.GetPropertyValue(TextElement.ForegroundProperty) as SolidColorBrush;}
  void lit(Button k,bool yes){k.Background=yes?On:Nothing;AutomationProperties.SetItemStatus(k,yes?"On":"Off");}lit(boldKey,b);lit(italicKey,i);lit(underKey,u);lit(strikeKey,s);foreach(var (way,k) in sideKeys)lit(k,e.Align==way);foreach(var (way,k) in heightKeys)lit(k,d.Vertical==way);
  fontShown.Text=face;fontShown.ToolTip=face;inkShown.Background=ink;syncing=true;sizeShown.Text=N(SizeNow());syncing=false;
 }
 void PickColor(FrameworkElement at,TextBox box,bool letters,Action? keep=null){
  bool some=letters&&HasLetters;var start=some&&words!.Selection.GetPropertyValue(TextElement.ForegroundProperty) is SolidColorBrush b?b.Color.ToString():ColorPicker.Parse(box.Text)!=null?box.Text:"#FFFFFF";
  void set(string c){if(some&&words!=null)LettersColor(c);else box.Text=c;}void done(){if(!some)Guarded(keep??CommitFields);}
  ColorPicker.Open(at,start,Resources,c=>Guarded(()=>set(c)),done,pop=>{pop.IsOpen=false;taking=c=>{set(c);done();};overlays.Cursor=Cursors.Cross;info.Text="Click a color on the slide.";});
 }
 static string[]? families;
 void FontPicker(FrameworkElement at){
  var available=families??=Fonts.SystemFontFamilies.Select(f=>f.Source).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();var box=new StackPanel{Width=268};var find=new TextBox{Margin=new Thickness(0,0,0,8)};Ui.Named(find,"Find a font");box.Children.Add(find);
  var line=new FrameworkElementFactory(typeof(TextBlock));line.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());line.SetBinding(TextBlock.FontFamilyProperty,new System.Windows.Data.Binding());line.SetValue(TextBlock.FontSizeProperty,15d);line.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
  var used=author.Current.Elements.Where(e=>e.Type==ShapeType.Text).Select(e=>e.Font).Distinct().ToArray();var list=new ListBox{Height=330,Background=Nothing,BorderThickness=new Thickness(0),ItemTemplate=new DataTemplate{VisualTree=line}};AutomationProperties.SetName(list,"Fonts");VirtualizingPanel.SetScrollUnit(list,ScrollUnit.Pixel);box.Children.Add(list);var pop=Ui.Pop(at,box,Resources);bool ready=false;
  void show(){ready=false;list.ItemsSource=find.Text.Trim()==""?used.Concat(available.Except(used)).ToArray():available.Where(f=>f.Contains(find.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToArray();ready=true;}
  void take(string f){pop.IsOpen=false;Guarded(()=>SetFont(f));}list.SelectionChanged+=(_,_)=>{if(ready&&list.SelectedItem is string f&&!list.IsKeyboardFocusWithin)take(f);};list.PreviewMouseLeftButtonUp+=(_,_)=>{if(list.SelectedItem is string f&&pop.IsOpen)take(f);};list.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&list.SelectedItem is string f){take(f);e.Handled=true;}};
  find.TextChanged+=(_,_)=>show();find.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter&&list.Items.Count>0){take((string)list.Items[0]!);e.Handled=true;}else if(e.Key==Key.Down&&list.Items.Count>0){list.Focus();((ListBoxItem?)list.ItemContainerGenerator.ContainerFromIndex(0))?.Focus();e.Handled=true;}};show();pop.IsOpen=true;find.Focus();
 }
 void ArrangePopup(FrameworkElement at){
  var p=new StackPanel{Width=248};Popup pop=null!;
  void grid(string title,params (object Face,string Name,Action Run)[] items){var t=Ui.Words(title,11,Ui.Soft);t.Margin=new Thickness(2,p.Children.Count==0?0:10,0,4);p.Children.Add(t);var g=new UniformGrid{Columns=items.Length<=4?items.Length:6};foreach(var (face,name,run) in items){var b=Tool(face,name,run,double.NaN);b.Click+=(_,_)=>{if(name is "Group" or "Ungroup" or "Lock" or "Unlock")pop.IsOpen=false;};b.Background=Ui.Control;b.Margin=new Thickness(2);g.Children.Add(b);}p.Children.Add(g);}
  (object,string,Action) line(ObjectPlacementMode m,string name)=>(Ui.Picture(m.ToString()),name,()=>AlignPicks(m));
  grid(picks.Count>1?"Line up with each other":"Line up with the slide",line(ObjectPlacementMode.Left,"Align left"),line(ObjectPlacementMode.Center,"Align center"),line(ObjectPlacementMode.Right,"Align right"),line(ObjectPlacementMode.Top,"Align top"),line(ObjectPlacementMode.Middle,"Align middle"),line(ObjectPlacementMode.Bottom,"Align bottom"));
  if(picks.Count>2)grid("Even gaps",line(ObjectPlacementMode.HorizontalGap,"Equal gaps across"),line(ObjectPlacementMode.VerticalGap,"Equal gaps down"));
  grid("Order",(Ui.Words("Front"),"Bring to front",()=>Stack(2)),(Ui.Glyph("\uE74A",13),"Bring forward",()=>Stack(1)),(Ui.Glyph("\uE74B",13),"Send backward",()=>Stack(-1)),(Ui.Words("Back"),"Send to back",()=>Stack(-2)));
  var chosen=Chosen(author.Current);grid("Keep together",(Ui.Words("Group"),"Group",()=>MarkPicks("Group")),(Ui.Words("Ungroup"),"Ungroup",()=>MarkPicks("Ungroup")),chosen.Any(e=>e.Locked)?(Ui.Words("Unlock"),"Unlock",()=>MarkPicks("Unlock")):(Ui.Words("Lock"),"Lock",()=>MarkPicks("Lock")));
  var exact=B("Exact spacing and offsets…",()=>{pop.IsOpen=false;ArrangeObjects();});exact.Margin=new Thickness(2,12,2,0);p.Children.Add(exact);pop=Ui.Pop(at,p,Resources);pop.IsOpen=true;
 }
 // ---- Objects, front one at the top ---------------------------------------------------------
 const string LayerDrag="PresenterStudio/Layer";Point layerPress;Guid? layerHeld;
 static string LayerGlyph(Element e)=>e.Type switch{ShapeType.Text=>"\uE8D2",ShapeType.Image=>"\uE91B",ShapeType.Video=>"\uE714",ShapeType.Web=>"\uE774",ShapeType.LiveInput=>"\uE722",ShapeType.SlideView=>"\uE786",ShapeType.Path=>"\uED63",_=>""};
 internal static string LayerName(Element e){
  if(e.Name!=null)return e.Name;var first=e.Type is ShapeType.Image or ShapeType.Video?System.IO.Path.GetFileName(e.Value):e.Type==ShapeType.Path?"Drawing":e.Type==ShapeType.SlideView?e.Value+" slide":e.Type==ShapeType.Web?WebAddress.Host(e.Value):e.Binding!="None"?e.Binding:e.Value.Trim().Split('\n')[0].Trim();return first==""?Spaced(e.Type):first.Length>60?first[..60]:first;
 }
 readonly Dictionary<Guid,Action<Element>> layerCaptions=[];
 void FillLayers(){
  layerCaptions.Clear();
  objects.Items.Clear();foreach(var e in author.Current.Elements.Reverse()){
   var row=new DockPanel{Height=32};
   Button small(string glyph,string name,bool strong,Action run){
    var b=Tool(Ui.Glyph(glyph,13,strong?Brushes.White:Ui.Text),name,run,26);
    b.Height=26;b.Margin=new Thickness(0);
    return b;
   }
   var name=LayerName(e);var eye=small(e.Hidden?"\uED1A":"\uE7B3",e.Hidden?"Show "+name:"Hide "+name,e.Hidden,()=>Show_([e.Id],e.Hidden));DockPanel.SetDock(eye,Dock.Right);var hold=small(e.Locked?"\uE72E":"\uE785",e.Locked?"Unlock "+name:"Lock "+name,e.Locked,()=>{CommitWords();CommitFields();author.Commit(ObjectGroups.Mark(author.Current,[e.Id],e.Locked?"Unlock":"Lock"));Refresh();});DockPanel.SetDock(hold,Dock.Right);row.Children.Add(eye);row.Children.Add(hold);
   FrameworkElement kind=LayerGlyph(e)==""?new Border{Width=12,Height=12,CornerRadius=new CornerRadius(e.Type==ShapeType.Ellipse?6:3),Background=ColorPicker.Parse(e.Color) is Color c?new SolidColorBrush(c):null,BorderBrush=Ui.Edge,BorderThickness=new Thickness(1)}:Ui.Glyph(LayerGlyph(e),12,Ui.Soft);kind.Width=kind is Border?12:18;kind.Margin=new Thickness((e.ObjectGroup!=null?14:4)+(kind is Border?3:0),0,kind is Border?10:7,0);row.Children.Add(kind);
   var label=new TextBlock{Text=name,FontSize=13,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Opacity=e.Hidden?.75:1,ToolTip=name};row.Children.Add(label);
   var item=new ListBoxItem{Content=row,Tag=e.Id,Padding=new Thickness(2,1,2,1)};AutomationProperties.SetName(item,name);item.PreviewMouseLeftButtonDown+=(_,m)=>{layerPress=m.GetPosition(objects);layerHeld=m.OriginalSource is DependencyObject d&&Above<Button>(d)==null&&Above<TextBox>(d)==null?e.Id:null;};
   layerCaptions[e.Id]=current=>{
    if(!row.Children.Contains(label))return;
    var caption=LayerName(current);
    if(label.Text==caption)return;
    label.Text=caption;
    label.ToolTip=caption;
    AutomationProperties.SetName(item,caption);
    Ui.Named(eye,(current.Hidden?"Show ":"Hide ")+caption);
    Ui.Named(hold,(current.Locked?"Unlock ":"Lock ")+caption);
   };
   item.MouseDoubleClick+=(_,m)=>{if(m.OriginalSource is DependencyObject d&&(Above<Button>(d)!=null||Above<TextBox>(d)!=null))return;RenameLayer(e.Id,row,label);m.Handled=true;};objects.Items.Add(item);
  }
  SyncList();
 }
 static T? Above<T>(DependencyObject? d) where T:DependencyObject{while(d!=null&&d is not T)d=d is Visual?VisualTreeHelper.GetParent(d):LogicalTreeHelper.GetParent(d);return d as T;}
 void RenameLayer(Guid id,DockPanel row,TextBlock label){
  if(!row.Children.Contains(label))return;var box=new TextBox{Text=label.Text,MinHeight=0,Padding=new Thickness(4,1,4,1),MaxLength=100};AutomationProperties.SetName(box,"Object name");row.Children.Remove(label);row.Children.Add(box);bool done=false;
  void end(bool keep){if(done)return;done=true;Guarded(()=>{var e=author.Get(id);var text=box.Text.Trim();if(keep&&text!=LayerName(e))author.Commit(author.Current with{Elements=author.Current.Elements.Select(x=>x.Id==id?x with{Name=text==""?null:text}:x).ToArray()});});Refresh();}
  box.KeyDown+=(_,e)=>{if(e.Key is Key.Enter or Key.Escape){end(e.Key==Key.Enter);e.Handled=true;}};box.LostKeyboardFocus+=(_,_)=>end(true);box.Loaded+=(_,_)=>{box.Focus();box.SelectAll();};
 }
 void SyncList(){refreshing=true;foreach(ListBoxItem i in objects.Items){i.IsSelected=i.Tag is Guid id&&picks.Contains(id);if(i.IsSelected&&(Guid)i.Tag==selected)i.BringIntoView();}refreshing=false;}
 void LayerEvents(){
  objects.SelectionMode=SelectionMode.Extended;objects.AllowDrop=true;objects.SelectionChanged+=(_,e)=>{if(refreshing)return;var ids=objects.SelectedItems.OfType<ListBoxItem>().Select(i=>(Guid)i.Tag).ToArray();var last=e.AddedItems.OfType<ListBoxItem>().LastOrDefault()?.Tag as Guid?;Guarded(()=>{CommitWords();Pick(ids,last);});};
  objects.PreviewMouseLeftButtonUp+=(_,_)=>layerHeld=null;objects.PreviewMouseMove+=(_,e)=>{
   if(layerHeld is not Guid id||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(objects)-layerPress).Length<6)return;layerHeld=null;var ids=picks.Contains(id)?picks.ToArray():[id];var row=objects.Items.OfType<ListBoxItem>().First(i=>(Guid)i.Tag==id);DragGhost.Run(row,row,new DataObject(LayerDrag,string.Join(",",ids)),DragDropEffects.Move,ids.Length);DropMark.Clear();
  };
  (ListBoxItem? Row,bool Over) spot(DragEventArgs e){foreach(ListBoxItem i in objects.Items){var p=e.GetPosition(i);if(p.Y>=0&&p.Y<=i.ActualHeight)return(i,p.Y<i.ActualHeight/2);}return(objects.Items.OfType<ListBoxItem>().LastOrDefault(),false);}
  objects.DragOver+=(_,e)=>{if(!e.Data.GetDataPresent(LayerDrag)){e.Effects=DragDropEffects.None;e.Handled=true;return;}DropMark.Scroll(objects,e);var (row,over)=spot(e);if(row!=null)DropMark.Show(row,over?DropSide.Top:DropSide.Bottom);e.Effects=DragDropEffects.Move;e.Handled=true;};objects.DragLeave+=(_,_)=>DropMark.Clear();
  objects.Drop+=(_,e)=>{DropMark.Clear();if(e.Data.GetData(LayerDrag) is not string text)return;var (row,over)=spot(e);if(row==null)return;var ids=text.Split(',').Select(Guid.Parse).ToHashSet();Guarded(()=>{CommitWords();CommitFields();int at=Array.FindIndex(author.Current.Elements,x=>x.Id==(Guid)row.Tag);author.Commit(CanvasEdits.Restack(author.Current,ids,over?at+1:at));Refresh();});e.Handled=true;};
 }
 // ---- Inspector parts -----------------------------------------------------------------------
 static Expander Section(string title,bool open,params UIElement[] inside){var p=new StackPanel{Margin=new Thickness(0,0,0,12)};foreach(var e in inside)p.Children.Add(e);return new Expander{Header=Ui.T(title),IsExpanded=open,Content=p,FontSize=13,Margin=new Thickness(0,3,0,1)};}
 /// <summary>Drag the label of a number sideways to change it. The slide follows at once.</summary>
 void Scrub(TextBlock label,TextBox box,double step,double low,double high){
  label.Cursor=Cursors.SizeWE;label.Background=Brushes.Transparent;Point? start=null;double was=0;
  label.MouseLeftButtonDown+=(_,e)=>{if(!box.IsEnabled||!double.TryParse(box.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out was))return;start=e.GetPosition(this_());label.CaptureMouse();e.Handled=true;};
  label.MouseMove+=(_,e)=>{if(start is not Point s)return;double by=Math.Round((e.GetPosition(this_()).X-s.X)/2)*step*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:1);box.Text=N(Math.Clamp(was+by,low,high));};
  label.MouseLeftButtonUp+=(_,_)=>{if(start==null)return;start=null;label.ReleaseMouseCapture();CommitFields();};label.LostMouseCapture+=(_,_)=>{if(start!=null){start=null;CommitFields();}};UIElement this_()=>canvasHost;
 }
 FrameworkElement SliderFor(TextBox box,double low,double high,string name){
  var row=new DockPanel();box.Width=54;box.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(box,Dock.Right);row.Children.Add(box);var s=new Slider{Minimum=low,Maximum=high,VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(s,name+" slider");row.Children.Add(s);bool busy=false;
  box.TextChanged+=(_,_)=>{if(busy)return;busy=true;if(double.TryParse(box.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var v))s.Value=v;busy=false;};s.ValueChanged+=(_,_)=>{if(busy)return;busy=true;box.Text=N(s.Value);busy=false;if(!s.IsMouseCaptureWithin)CommitFields();};
  s.LostMouseCapture+=(_,_)=>CommitFields();s.PreviewMouseLeftButtonUp+=(_,_)=>Dispatcher.BeginInvoke(CommitFields);return row;
 }
 FrameworkElement ColorRow(TextBox box,Action? apply=null){
  var row=new DockPanel();var chip=new Border{Width=18,Height=18,CornerRadius=new CornerRadius(5),BorderBrush=Ui.Edge,BorderThickness=new Thickness(1)};Button pick=null!;pick=Tool(chip,"Choose a color",()=>PickColor(pick,box,false,apply));pick.Margin=new Thickness(0,0,6,0);pick.Height=28;pick.Background=Ui.Control;DockPanel.SetDock(pick,Dock.Left);row.Children.Add(pick);row.Children.Add(box);box.ToolTip=Ui.T("A color name or #RRGGBB. Use #AARRGGBB for transparency.");
  box.TextChanged+=(_,_)=>chip.Background=ColorPicker.Parse(box.Text) is Color c?new SolidColorBrush(c):null;return row;
 }
 FrameworkElement ThemeTiles(){
  var wrap=new WrapPanel{Margin=new Thickness(0,0,-8,0)};var saved=(Owner as MainWindow)?.SavedThemes??[];
  foreach(var t in saved.Concat(ThemeCatalog.All.Select(x=>x.Look)).DistinctBy(t=>t.Name)){
   var face=new Border{Height=46,CornerRadius=new CornerRadius(6),Background=ColorPicker.Parse(t.Background) is {A:>0} c?t.BackgroundEffect?.EndColor is string to&&ColorPicker.Parse(to) is Color d?Shade.Line(c,d,t.BackgroundEffect.Angle):new SolidColorBrush(c):Ui.Control,Child=new TextBlock{Text="Aa",FontFamily=new FontFamily(t.Font),FontSize=20,FontWeight=t.Bold?FontWeights.Bold:FontWeights.Normal,FontStyle=t.Italic?FontStyles.Italic:FontStyles.Normal,Foreground=ColorPicker.Parse(t.Color) is Color ink?new SolidColorBrush(ink):Ui.Text,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
   var whole=new StackPanel();whole.Children.Add(face);var name=Ui.Words(t.Name,12,Ui.Soft);name.ToolTip=t.Name;name.Margin=new Thickness(2,3,2,2);whole.Children.Add(name);var b=Tool(whole,"Use the theme "+t.Name,()=>{CommitWords();CommitFields();author.Commit(ThemeLayouts.Apply(author.Current,t));Refresh();info.Text=t.Name+" is on this slide.";},82);b.Height=double.NaN;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Margin=new Thickness(0,0,6,4);wrap.Children.Add(b);
  }
  return wrap;
 }
}
