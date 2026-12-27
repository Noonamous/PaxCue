using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public sealed partial class VisualEditor:Window{
 SceneAuthor author;readonly bool stageMode;Scene? result;Guid? selected;Scene? ghost;bool refreshing,inspecting;
 static readonly Brush Ground=Ui.Ground,Side=Ui.Panel,Line=Ui.Line,Muted=Ui.Soft,Orange=Ui.Blue;
 readonly Canvas overlays=new(){Background=Brushes.Transparent};readonly Surface preview=new();readonly Grid canvasHost=new(){Focusable=true,FocusVisualStyle=null};
 readonly ListBox objects=new(){Background=Side,BorderThickness=new Thickness(0),MinHeight=56};readonly DockPanel left=new(){Background=Side};readonly ContentControl navigator=new(){Focusable=false};readonly StackPanel props=new(){Margin=new Thickness(14,4,14,16)},none=new(){Margin=new Thickness(14,18,14,14)};
 readonly TextBox value=new(){AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=86,MaxHeight=190,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top},left0=new(),top0=new(),width0=new(),height0=new(),background=new(),color=new(),font=new(),size=new(),rotation=new(),opacity=new(),gradient=new(),animSeconds=new(),strokeColor=new(),strokeWidth=new(),shadowColor=new(),shadowOffset=new(),shadowSoftness=new(),spacing=new(),corner=new();
 readonly ComboBox vertical=new(){ItemsSource=new[]{"Top","Center","Bottom"}};readonly CheckBox autoFit=new(){Content="Fit text to box",IsChecked=true},underline=new(){Content="Underline"},strike=new(){Content="Strikethrough"};readonly ComboBox align=new(){ItemsSource=new[]{"Left","Center","Right"}},binding=new(){ItemsSource=(string[])["None","Current text","Next text","Current group","Next group","Presentation","Notes","Clock","Timer","Named timer","Stage message","Current chords","Next chords","Current numbers","Next numbers","Current Roman","Next Roman","Current chord-only","Next chord-only","Current number-only","Next number-only","Current key","Next key",..ChartStage.Bindings,"Slide number","Slides left","Video time left","Audio time left","Next item","Text file","RSS feed"]};
 readonly ComboBox namedTimer=new();readonly ComboBox animation=new(){ItemsSource=Motions.Names};readonly CheckBox bold=new(){Content="Bold"},italic=new(){Content="Italic"};
 readonly ComboBox exit=new(){ItemsSource=Motions.Exits},loop=new(){ItemsSource=Motions.Loops},reading=new(){ItemsSource=new[]{"Auto","Left to right","Right to left"}},textFill=new(){ItemsSource=new[]{"Color","Image","Cut out","Blur behind","Invert behind"}};readonly TextBox exitSeconds=new(),loopSeconds=new(),fillPath=new(),source=new(),tracking=new(),softEdge=new(),effectAmount=new();
 readonly ComboBox letterCase=new(){ItemsSource=TextShape.Cases},listMark=new(){ItemsSource=TextShape.Lists},treatment=new(){ItemsSource=new[]{"None"}.Concat(MediaEffects.Names).ToArray()},arrives=new(){ItemsSource=new[]{"With the slide"}.Concat(Enumerable.Range(1,20).Select(i=>"On click "+i)).ToArray()},showWhen=new(){ItemsSource=new[]{"Always"}.Concat(Workspace.ShowWhen).ToArray()},shownSlide=new(){ItemsSource=new[]{"Current","Next","Program"}};readonly CheckBox byLine=new(){Content="One line for each click"};readonly StackPanel pictureOnly=new(),slideViewOnly=new(),sourceRow=new(),timerRow=new();
 static readonly string[] Public=["None","Clock","Timer","Named timer","Text file","RSS feed"];
 readonly TextBlock info=new(){TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Muted,Margin=new Thickness(12,5,12,5),VerticalAlignment=VerticalAlignment.Center};readonly StackPanel stageOnly=new();TextBlock? valueLabel;readonly TextBlock kindLabel=new(){FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,8,0,2)};Expander wordSection=null!,lookSection=null!,pictureSection=null!,linkSection=null!,letterSection=null!;Button imageOnly=null!;Button? chordButton,playMotion;Expander placementSection=null!;
 readonly StackPanel dimensions=new(),effectStrength=new(),letterPicture=new(),buildFields=new();
 sealed record Obj(Guid Id,string Label);
 public Scene? Result=>result;
 Window? hostedOwner;Action<Scene?>? hostedComplete;
 internal event Action? Edited;internal SceneAuthor Author=>author;
 public FrameworkElement DetachForHost(Window owner,Action<Scene?> complete){var view=(FrameworkElement)Content;Content=null;hostedOwner=owner;hostedComplete=complete;return view;}
 RowDefinition listRow=null!;internal void SetNavigator(FrameworkElement view){navigator.Content=view;listRow.Height=new GridLength(3,GridUnitType.Star);}
 /// <summary>Shows another slide. Each slide keeps its own undo history while the editor is open.</summary>
 internal void Load(SceneAuthor next){Guarded(CommitWords);CloseWords();CommitFields();CancelDrag();author=next;picks.Clear();selected=next.Current.Elements.LastOrDefault(e=>!e.Hidden)?.Id;if(selected is Guid id)picks.AddRange(Family(id));Refresh();}
 internal void Resume(Action<Scene?> complete){result=null;hostedComplete=complete;}
 void Finish(){if(hostedComplete!=null){var cb=hostedComplete;hostedComplete=null;cb(result);}else Close();}
 /// <summary>Finishes whatever is being typed or dragged, so the slide is complete.</summary>
 internal void Settle(){CancelDrag();CommitWords();CommitFields();}
 void Save(){
  if(NeedsLetterImage){info.Text=Ui.T("Choose file");letterSection.IsExpanded=true;fillPath.BringIntoView();fillPath.Focus();return;}
  CommitWords();Apply(true);result=author.Current;Finish();
 }
 public VisualEditor(Window owner,Scene scene,bool stage=false){
  author=new(scene);stageMode=stage;preview=new Surface(stage){Checker=true,Alive=true};marks=new Marks(this){Width=1920,Height=1080,IsHitTestVisible=false};Owner=owner;Title=stage?"Stage layout designer":"Slide designer";Width=1380;Height=860;MinWidth=1000;MinHeight=620;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=Ground;Foreground=Ui.Text;Resources=owner.Resources;FontFamily=owner.FontFamily;FontSize=12;WindowFrame.Dress(this);
  var dock=new DockPanel{Background=Ground};Content=dock;
  var toolbar=new DockPanel{Margin=new Thickness(8,6,8,6)};var bar=new Border{Background=Ui.Panel,BorderBrush=Line,BorderThickness=new Thickness(0,0,0,1),Child=toolbar};DockPanel.SetDock(bar,Dock.Top);dock.Children.Add(bar);
  toolStrip=bar;var finish=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(finish,Dock.Right);toolbar.Children.Add(finish);var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};toolbar.Children.Add(tools);finishBar=finish;historyBar=tools;
  saveNow=()=>Guarded(Save);var cancel=B("Cancel",()=>{CloseWords();result=null;Finish();});cancel.Margin=new Thickness(0,0,6,0);finish.Children.Add(cancel);var done=B("Save & return to Show",Save);done.Margin=new Thickness(0);finish.Children.Add(Emphasize(done));
  tools.Children.Add(Tool("\uE7A7","Undo (Ctrl+Z)",UndoStep));tools.Children.Add(Tool("\uE7A6","Redo (Ctrl+Y)",RedoStep));
  var format=new Border{Background=Ui.Lift,BorderBrush=Line,BorderThickness=new Thickness(0,0,0,1),Child=ToolRow()};DockPanel.SetDock(format,Dock.Top);dock.Children.Add(format);
  var footer=new Border{Background=Side,BorderBrush=Line,BorderThickness=new Thickness(0,1,0,0),Child=FooterRow()};DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
  var split=new Grid();split.ColumnDefinitions.Add(new(){Width=new GridLength(218)});split.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});split.ColumnDefinitions.Add(new(){Width=new GridLength(300)});dock.Children.Add(split);split.Children.Add(new Border{BorderBrush=Line,BorderThickness=new Thickness(0,0,1,0),Child=left});
  // The slide list and the object list share the left side. Drag the line between them.
  var shelf=new Grid();shelf.RowDefinitions.Add(new(){Height=new GridLength(3,GridUnitType.Star)});shelf.RowDefinitions.Add(new(){Height=GridLength.Auto});shelf.RowDefinitions.Add(new(){Height=new GridLength(2,GridUnitType.Star),MinHeight=110});left.Children.Add(shelf);shelf.Children.Add(navigator);listRow=shelf.RowDefinitions[0];listRow.Height=new GridLength(0);var divide=new GridSplitter{Height=5,HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ground,Focusable=false};Grid.SetRow(divide,1);shelf.Children.Add(divide);
  var layers=new DockPanel{Margin=new Thickness(6,4,6,6)};Grid.SetRow(layers,2);shelf.Children.Add(layers);var layerHead=Ui.Words("Objects",12,Ui.Text,true);layerHead.Margin=new Thickness(6,4,0,6);layerHead.ToolTip=Ui.T("The top one is in front. Drag to change the order, double-click to rename.");DockPanel.SetDock(layerHead,Dock.Top);layers.Children.Add(layerHead);layers.Children.Add(objects);AutomationProperties.SetName(objects,"Objects on the slide");LayerEvents();
  var middle=new DockPanel();Grid.SetColumn(middle,1);split.Children.Add(middle);DockPanel.SetDock(notes,Dock.Bottom);middle.Children.Add(notes);middle.Children.Add(canvasHost);
  canvasHost.Background=Ui.Desk;fit=new Viewbox{Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12)};var surfaceGrid=new Grid{Width=1920,Height=1080,Background=Brushes.Black};fit.Child=surfaceGrid;surfaceGrid.Children.Add(preview);surfaceGrid.Children.Add(overlays);BuildCanvas(surfaceGrid);
  overlays.MouseLeftButtonDown+=StartDrag;overlays.MouseMove+=MoveDrag;overlays.MouseLeftButtonUp+=FinishDrag;overlays.LostMouseCapture+=(_,_)=>{if(!finishing)CancelDrag();};overlays.MouseLeave+=(_,_)=>{if(hover!=null){hover=null;marks.InvalidateVisual();}};
  var menu=new ContextMenu();menu.Opened+=(_,_)=>FillObjectMenu(menu);menu.Items.Add(new MenuItem());overlays.ContextMenu=menu;overlays.MouseRightButtonDown+=(_,e)=>{CommitWords();var hit=Under(e.GetPosition(overlays),true);if(hit!=null&&!picks.Contains(hit.Id))Pick(Family(hit.Id),hit.Id);canvasHost.Focus();};objects.ContextMenu=new ContextMenu();objects.ContextMenu.Items.Add(new MenuItem());objects.ContextMenu.Opened+=(_,_)=>FillObjectMenu((ContextMenu)objects.ContextMenu);
  overlays.AllowDrop=true;overlays.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};overlays.Drop+=(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files)Guarded(()=>AddFiles(files,e.GetPosition(overlays)));e.Handled=true;};
  var slide=new StackPanel{Margin=new Thickness(14,0,14,16)};slide.Children.Add(slideExtras);slide.Children.Add(Label("Slide background"));slide.Children.Add(ColorRow(background,ApplyBackground));AutomationProperties.SetName(background,"Slide background");var effects=B("Gradient and motion…",EditBackgroundEffects);effects.Margin=new Thickness(0,8,0,14);effects.HorizontalAlignment=HorizontalAlignment.Left;slide.Children.Add(effects);if(!stage){var living=B("Living background…",EditLiving);living.Margin=new Thickness(0,-6,0,14);living.HorizontalAlignment=HorizontalAlignment.Left;slide.Children.Add(living);}if(!stage)slide.Children.Add(Section("Themes",true,ThemeTiles()));
  var objectPage=new Grid();objectPage.Children.Add(props);objectPage.Children.Add(none);var how=Ui.Words("Choose something on the slide first.",12,Ui.Soft);how.TextWrapping=TextWrapping.Wrap;none.Children.Add(how);
  var addHere=new WrapPanel{Margin=new Thickness(0,12,0,0)};
  addHere.Children.Add(B("Add words",()=>Add(ShapeType.Text)));
  addHere.Children.Add(B("Add a picture",()=>AddFile(ShapeType.Image)));none.Children.Add(addHere);
  var pages=new TabControl{Background=Side,FontSize=12};presentationTab=new TabItem{Header="Presentation",Content=Page(presentationPage),Visibility=Visibility.Collapsed};pages.Items.Add(presentationTab);pages.Items.Add(new TabItem{Header=stage?"Layout":"Slide",Content=Page(slide)});pages.Items.Add(new TabItem{Header="Object",Content=Page(objectPage),IsSelected=true});pages.Items.Add(new TabItem{Header="Build",Content=Page(build)});
  var scroll=new Border{Background=Side,BorderBrush=Line,BorderThickness=new Thickness(1,0,0,0),Child=pages};Grid.SetColumn(scroll,2);split.Children.Add(scroll);
  void field(Panel to,string label,FrameworkElement f){to.Children.Add(Label(label));AutomationProperties.SetName(f,label);to.Children.Add(f);}
  Grid pair(params (string Label,FrameworkElement Field)[] items){var g=new Grid{Margin=new Thickness(0,0,-8,0)};foreach(var (label,f) in items){var cell=new StackPanel{Margin=new Thickness(0,0,8,0)};field(cell,label,f);Grid.SetColumn(cell,g.ColumnDefinitions.Count);g.ColumnDefinitions.Add(new());g.Children.Add(cell);}return g;}
  Grid numbers(params (string Label,TextBox Field,double Step,double Low,double High)[] items){var g=pair(items.Select(i=>(i.Label,(FrameworkElement)i.Field)).ToArray());for(int i=0;i<items.Length;i++)Scrub((TextBlock)((StackPanel)g.Children[i]).Children[0],items[i].Field,items[i].Step,items[i].Low,items[i].High);return g;}
  Button choose(TextBox box,string filter,Action? then=null){var b=B("Choose…",()=>{var file=new OpenFileDialog{Filter=filter};if(file.ShowDialog(hostedOwner??this)!=true)return;box.Text=file.FileName;then?.Invoke();CommitFields();});b.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(b,Dock.Right);return b;}
  // Object: what it says, where it is, how it looks.
  var heading=new DockPanel{Margin=new Thickness(0,6,0,0)};props.Children.Add(heading);
  if(!stage){
   var chords=B("Chords…",EditChords);chords.Content=Ui.T("Chords")+"…";chords.Margin=new Thickness(4,0,0,0);
   DockPanel.SetDock(chords,Dock.Right);heading.Children.Add(chords);chordButton=chords;
  }
  kindLabel.Margin=new Thickness(0,5,0,5);kindLabel.TextTrimming=TextTrimming.CharacterEllipsis;heading.Children.Add(kindLabel);
  valueLabel=Label("Text or file");value.Margin=new Thickness(0,4,0,0);props.Children.Add(valueLabel);AutomationProperties.SetName(value,"Text or file");props.Children.Add(value);
  var textTools=new WrapPanel{Margin=new Thickness(0,8,0,0)};foreach(var (face,way,name) in new[]{("x²",1,"Raise selection"),("x₂",-1,"Lower selection")}){var shift=B(face,()=>ShiftSelection(way));shift.ToolTip=name;AutomationProperties.SetName(shift,name);textTools.Children.Add(shift);}var plainLetters=B("Clear letter styles",ClearLetters);plainLetters.ToolTip="Letters that were styled one by one go back to the look of the whole object.";textTools.Children.Add(plainLetters);
  autoFit.Margin=new Thickness(0,10,0,0);wordSection=Section("Text style",true,textTools,autoFit,numbers(("Line spacing",spacing,.05,0,5),("Letter spacing",tracking,1,-50,200)),pair(("Capitals",letterCase),("List",listMark)));
  var place=new StackPanel();place.Children.Add(dimensions);dimensions.Children.Add(numbers(("Left",left0,1,-7680,7680),("Top",top0,1,-4320,4320),("Turn",rotation,1,-360,360)));dimensions.Children.Add(numbers(("Width",width0,1,8,7680),("Height",height0,1,8,4320)));var middleKeys=new UniformGrid{Columns=6,Margin=new Thickness(-1,10,-1,0)};foreach(var (mode,name) in new[]{(ObjectPlacementMode.Left,"Align left"),(ObjectPlacementMode.Center,"Align center"),(ObjectPlacementMode.Right,"Align right"),(ObjectPlacementMode.Top,"Align top"),(ObjectPlacementMode.Middle,"Align middle"),(ObjectPlacementMode.Bottom,"Align bottom")}){var b=Tool(Ui.Picture(mode.ToString()),name,()=>AlignPicks(mode),double.NaN);b.Height=28;b.Background=Ui.Control;middleKeys.Children.Add(b);}place.Children.Add(middleKeys);
  field(slideViewOnly,"Slide to show",shownSlide);props.Children.Add(slideViewOnly);props.Children.Add(wordSection);
  imageOnly=B("Crop and flip image…",()=>FrameImage());imageOnly.HorizontalAlignment=HorizontalAlignment.Left;imageOnly.Margin=new Thickness(0,4,0,0);pictureOnly.Children.Add(imageOnly);field(pictureOnly,"Picture effect",treatment);pictureOnly.Children.Add(effectStrength);effectStrength.Children.Add(Label("Strength"));effectStrength.Children.Add(SliderFor(effectAmount,0,1,"Strength"));AutomationProperties.SetName(effectAmount,"Strength 0-1");pictureSection=Section("Picture",true,pictureOnly);props.Children.Add(pictureSection);
  placementSection=Section("Position and size",true,place);props.Children.Add(placementSection);
  var look=new StackPanel();field(look,"Color",ColorRow(color));AutomationProperties.SetName(color,"Color");field(look,"Fade to a second color",ColorRow(gradient));AutomationProperties.SetName(gradient,"Gradient end color");look.Children.Add(Label("Opacity"));look.Children.Add(SliderFor(opacity,0,1,"Opacity"));AutomationProperties.SetName(opacity,"Opacity 0-1");lookSection=Section("Fill",true,look);props.Children.Add(lookSection);
  var edge=new StackPanel();field(edge,"Outline color",ColorRow(strokeColor));AutomationProperties.SetName(strokeColor,"Outline color");edge.Children.Add(numbers(("Outline width",strokeWidth,1,0,100),("Corner radius",corner,1,0,1000),("Soft edge",softEdge,1,0,500)));props.Children.Add(Section("Outline and edges",false,edge));
  var shade=new StackPanel();field(shade,"Shadow color",ColorRow(shadowColor));AutomationProperties.SetName(shadowColor,"Shadow color");shade.Children.Add(pair(("Shadow X, Y",shadowOffset),("Softness 0-24",shadowSoftness)));props.Children.Add(Section("Shadow",false,shade));
  var pictureRow=new DockPanel();pictureRow.Children.Add(choose(fillPath,"Image|*.png;*.jpg;*.jpeg;*.bmp",()=>textFill.SelectedItem="Image"));pictureRow.Children.Add(fillPath);var letters=new StackPanel();letters.Children.Add(pair(("Fill letters with",textFill),("Reading direction",reading)));letters.Children.Add(letterPicture);field(letterPicture,"Picture for the letters",pictureRow);AutomationProperties.SetName(fillPath,"Picture file for the letters");letterSection=Section("Letter fill and direction",false,letters);props.Children.Add(letterSection);
  if(!stage)binding.ItemsSource=Public;namedTimer.ItemTemplate=PlainName();namedTimer.ItemsSource=(owner as MainWindow)?.TimerDefinitions??[];field(stageOnly,"Linked value",binding);field(timerRow,"Named timer",namedTimer);stageOnly.Children.Add(timerRow);
  var sourceLine=new DockPanel();sourceLine.Children.Add(choose(source,"Text|*.txt;*.csv"));sourceLine.Children.Add(source);sourceRow.Children.Add(Label("Text file or feed address"));sourceRow.Children.Add(sourceLine);AutomationProperties.SetName(source,"Text file or feed address");stageOnly.Children.Add(sourceRow);linkSection=Section("Linked text",stage,stageOnly);props.Children.Add(linkSection);
  // Build: when it comes, how it moves, how it goes.
  var buildHead=new DockPanel{Margin=new Thickness(0,6,0,0)};build.Children.Add(buildHead);build.Children.Add(buildFields);
  field(buildFields,"When it arrives",arrives);arrives.ToolTip="Next shows the objects assigned to each click, then advances the slide.";
  byLine.Margin=new Thickness(0,8,0,0);AutomationProperties.SetName(byLine,"One line for each click");buildFields.Children.Add(byLine);
  field(buildFields,"Only show when",showWhen);
  void motion(string label,ComboBox effect,TextBox duration,string seconds){
   // Only active effects have timing. Preserve each duration when toggling an effect off.
   var row=pair((label,effect),(seconds,duration));
   var timing=row.Children[1];
   void showDuration(){
    bool active=effect.SelectedItem is string choice&&choice!="None";
    timing.Visibility=active?Visibility.Visible:Visibility.Collapsed;
    row.ColumnDefinitions[1].Width=new GridLength(active?90:0);
   }
   AutomationProperties.SetHelpText(duration,Ui.T(label));
   effect.SelectionChanged+=(_,_)=>showDuration();showDuration();buildFields.Children.Add(row);
  }
  motion("How it arrives",animation,animSeconds,"Seconds");
  motion("Keep moving",loop,loopSeconds,"Seconds each");
  motion("How it leaves",exit,exitSeconds,"Seconds");
  if(!stage){
   var playText=B("Play animation",()=>{CommitWords();CommitFields();var blank=author.Current with{Elements=[]};preview.Play(blank,new Cue(Guid.NewGuid(),"Preview",author.Current.Seen(),[]));});
   playText.Margin=new Thickness(4,0,0,0);DockPanel.SetDock(playText,Dock.Right);buildHead.Children.Add(playText);playMotion=playText;
  }
  buildLabel.Margin=new Thickness(0,5,0,5);buildHead.Children.Add(buildLabel);
  foreach(var box in new[]{value,left0,top0,width0,height0,color,font,size,rotation,opacity,gradient,animSeconds,strokeColor,strokeWidth,shadowColor,shadowOffset,shadowSoftness,spacing,corner,exitSeconds,loopSeconds,fillPath,source,tracking,softEdge,effectAmount}){box.LostKeyboardFocus+=(_,_)=>CommitFields();box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&!box.AcceptsReturn){CommitFields();box.SelectAll();e.Handled=true;}};box.TextChanged+=(_,_)=>Live();}
  textFill.SelectionChanged+=(_,_)=>{
   if(inspecting||refreshing)return;
   bool picture=Equals(textFill.SelectedItem,"Image");letterPicture.Visibility=picture?Visibility.Visible:Visibility.Collapsed;
   // An image fill is not valid until its file has been supplied. Leave the saved scene untouched.
   if(picture&&string.IsNullOrWhiteSpace(fillPath.Text)){info.Text=Ui.T("Choose file");return;}
   CommitFields();
  };
  foreach(var c in new[]{align,vertical,animation,exit,loop,reading,binding,namedTimer,letterCase,listMark,treatment,arrives,showWhen,shownSlide})c.SelectionChanged+=(_,_)=>{if(c!=align&&c!=vertical)CommitFields();};foreach(var c in new[]{autoFit,byLine})c.Click+=(_,_)=>CommitFields();background.LostKeyboardFocus+=(_,_)=>ApplyBackground();background.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)ApplyBackground();};
  dock.PreviewKeyDown+=Keys;dock.PreviewKeyUp+=(_,e)=>{if(e.Key==Key.Space&&spaceDown){spaceDown=false;overlays.Cursor=null;}};selected=scene.Elements.LastOrDefault(e=>!e.Hidden)?.Id;if(selected is Guid first)picks.AddRange(Family(first));Refresh();AutomationProperties.SetHelpText(overlays,"Double-click words to type on the slide. Right-click for more.");
 }
 static DataTemplate PlainName(){var t=new FrameworkElementFactory(typeof(TextBlock));t.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Name"));return new(){VisualTree=t};}
 static TextBlock Label(string text)=>new(){Text=Ui.T(text),Foreground=Muted,FontSize=11,Margin=new Thickness(0,10,0,4)};
 Button B(string label,Action action){var b=new Button{Content=Ui.T(label),Padding=new Thickness(10,4,10,4),MinHeight=28,Margin=new Thickness(0,0,6,2)};b.Click+=(_,_)=>{try{action();}catch(Exception e){info.Text=e.Message;}};return b;}
 static Button Emphasize(Button button){
  button.Background=button.BorderBrush=Ui.Blue;button.Foreground=Brushes.White;button.FontWeight=FontWeights.SemiBold;return button;
 }
 void UndoStep(){if(words!=null){if(words.CanUndo){words.Undo();return;}CloseWords();}if(!TryCommitFields())return;CancelDrag();author.Undo();Refresh();}
 void RedoStep(){if(words is {CanRedo:true}){words.Redo();return;}CommitWords();if(!TryCommitFields())return;author.Redo();Refresh();}
 void Keys(object sender,KeyEventArgs e){
  if(drawTool!=null&&e.Key is Key.Escape or Key.Enter&&drawTool!=null){if(e.Key==Key.Enter&&drawTool=="Curve")FinishCurve(false);else{CancelDrawing();info.Text="Stopped drawing.";}e.Handled=true;return;}
  var mods=Keyboard.Modifiers;bool ctrl=mods==ModifierKeys.Control,both=mods==(ModifierKeys.Control|ModifierKeys.Shift);if(ctrl&&e.Key==Key.S){Guarded(Save);e.Handled=true;return;}
  bool canvas=canvasHost.IsKeyboardFocusWithin;if(Keyboard.FocusedElement is TextBoxBase||Keyboard.FocusedElement is ComboBox or ComboBoxItem or Slider)return;
  if(e.Key==Key.Escape&&(taking!=null||hold!=Hold.None||canvas&&picks.Count>0)){if(taking!=null){taking=null;overlays.Cursor=null;}else if(hold!=Hold.None){overlays.ReleaseMouseCapture();CancelDrag();}else Pick([]);e.Handled=true;return;}
  if(e.Key==Key.Space&&canvas){if(!spaceDown){spaceDown=true;overlays.Cursor=Cursors.ScrollAll;}e.Handled=true;return;}
  bool text=Main is {Type:ShapeType.Text,Locked:false};Action? run=null;
  if(ctrl)run=e.Key switch{Key.Z=>UndoStep,Key.Y=>RedoStep,Key.D=>DuplicateSelected,Key.C=>CopyPicks,Key.X=>()=>{CopyPicks();DeleteSelected();},Key.V=>Paste,Key.A=>()=>Pick(author.Current.Elements.Where(x=>!x.Locked&&!x.Hidden).Select(x=>x.Id)),Key.G=>()=>MarkPicks("Group"),Key.L=>()=>MarkPicks(Chosen(author.Current).Any(x=>x.Locked)?"Unlock":"Lock"),Key.B when text=>()=>Flip(bold,"Bold"),Key.I when text=>()=>Flip(italic,"Italic"),Key.U when text=>()=>Flip(underline,"Underline"),Key.OemCloseBrackets=>()=>Stack(1),Key.OemOpenBrackets=>()=>Stack(-1),Key.OemPlus or Key.Add=>()=>ZoomBy(1.25),Key.OemMinus or Key.Subtract=>()=>ZoomBy(.8),Key.D0 or Key.NumPad0=>()=>zoom.Value=1,_=>null};
  else if(both)run=e.Key switch{Key.Z=>RedoStep,Key.G=>()=>MarkPicks("Ungroup"),Key.C=>CopyLook,Key.V=>PasteLook,Key.OemCloseBrackets=>()=>Stack(2),Key.OemOpenBrackets=>()=>Stack(-2),_=>null};
  else if(e.Key==Key.Delete||e.Key==Key.Back&&canvas)run=DeleteSelected;
  else if(e.Key is Key.F2 or Key.Enter&&canvas&&Main is {Type:ShapeType.Text} t)run=()=>BeginWords(t.Id,true);
  else if(e.Key==Key.Tab&&canvas&&author.Current.Elements.Length>0)run=()=>{var all=author.Current.Elements.Where(x=>!x.Hidden).ToArray();if(all.Length==0)return;int at=Array.FindIndex(all,x=>x.Id==selected);var next=all[((at+(mods==ModifierKeys.Shift?-1:1))%all.Length+all.Length)%all.Length];Pick(Family(next.Id),next.Id);};
  else if(canvas&&picks.Count>0&&e.Key is Key.Left or Key.Right or Key.Up or Key.Down&&canvas&&picks.Count>0){double by=mods==ModifierKeys.Shift?10:1;var key=e.Key;run=()=>{author.Commit(CanvasEdits.Shift(author.Current,Ids,key==Key.Left?-by:key==Key.Right?by:0,key==Key.Up?-by:key==Key.Down?by:0));Refresh();};}
  if(run!=null){Guarded(run);e.Handled=true;}
 }
 void DuplicateSelected()=>Arrange(ids=>{var chosen=Chosen(author.Current);ObjectGroups.Editable(chosen);var twins=ObjectGroups.Copy(chosen).Select(t=>t with{X=t.X+32,Y=t.Y+32}).ToArray();author.Commit(author.Current with{Elements=[..author.Current.Elements,..twins]});picks.Clear();picks.AddRange(twins.Select(t=>t.Id));selected=twins[^1].Id;});
 void DeleteSelected()=>Arrange(ids=>{var chosen=Chosen(author.Current);ObjectGroups.Editable(chosen);author.Commit(author.Current with{Elements=author.Current.Elements.Where(x=>!ids.Contains(x.Id)).ToArray()});picks.Clear();selected=null;});
 /// <summary>What the slide brings up behind itself, shown on the canvas but not part of the artwork.</summary>
 internal void SetBehind(Scene? scene,Occurrence? song){preview.Song=song;preview.Behind=scene;}
 void ApplyBackground(){if(inspecting||background.Text==author.Current.Background)return;try{CheckBrush(background.Text);author.Commit(author.Current with{Background=background.Text,BackgroundEffect=SlideEdits.Plain(author.Current.BackgroundEffect)});Refresh();}catch(Exception e){info.Text="Background: "+e.Message;}}
 void Add(ShapeType kind){
  CommitWords();if(!TryCommitFields())return;bool text=kind==ShapeType.Text,view=kind==ShapeType.SlideView,wide=text||view;double w=text?1200:view?760:460,h=text?220:view?428:kind==ShapeType.Arrow?230:460;int step=author.Current.Elements.Count(x=>x.Type==kind)%6*32;
  // New words take the look of the words already here.
  var like=author.Current.Elements.LastOrDefault(x=>x.Type==ShapeType.Text&&!x.Hidden);var e=new Element(Guid.NewGuid(),kind,text?"New text":view?"Current":"",960-w/2+step,540-h/2+step,w,h,GraphicShapes.IsGraphic(kind)?"#2F6FEB":"#FFFFFF",64);if(text&&like!=null&&!stageMode)e=e with{Font=like.Font,Color=like.Color,Bold=like.Bold,Italic=like.Italic,Align=like.Align,Decoration=like.Decoration==null?null:like.Decoration with{List=null}};
  AddAll([e]);if(text)BeginWords(e.Id,true);
 }
 void AddFile(ShapeType kind){var file=new OpenFileDialog{Multiselect=true,Filter=kind==ShapeType.Video?"Video|*.mp4;*.avi;*.mov;*.wmv":"Image|*.png;*.jpg;*.jpeg;*.bmp"};if(file.ShowDialog(hostedOwner??this)==true)AddFiles(file.FileNames,new Point(960,540));}
 void ClearLetters()=>Arrange(ids=>author.Commit(author.Current with{Elements=author.Current.Elements.Select(e=>ids.Contains(e.Id)&&!e.Locked&&e.TextStyles!=null?e with{TextStyles=null}:e).ToArray()}));
 string GroupLabel(Element e)=> (e.Locked?"[Locked] ":"")+(e.ObjectGroup is Guid g?"[G"+g.ToString("N")[..4]+"] ":"");
 void Refresh(){
  picks.RemoveAll(id=>author.Current.Elements.All(e=>e.Id!=id));if(selected is Guid now&&author.Current.Elements.All(x=>x.Id!=now))selected=null;if(selected is Guid only&&!picks.Contains(only)){picks.Clear();picks.AddRange(Family(only));}else if(selected==null&&picks.Count>0)selected=picks[^1];
  refreshing=true;FillLayers();refreshing=true;background.Text=author.Current.Background;refreshing=false;Inspect();Paint();Edited?.Invoke();
 }
 static string N(double x)=>x.ToString("0.##",CultureInfo.InvariantCulture);
 void Inspect(){
  if(info.Text==Ui.T("Choose file"))info.Text="";
  buildFields.Visibility=selected!=null?Visibility.Visible:Visibility.Collapsed;if(playMotion!=null)playMotion.Visibility=buildFields.Visibility;props.Visibility=selected!=null?Visibility.Visible:Visibility.Collapsed;none.Visibility=selected==null?Visibility.Visible:Visibility.Collapsed;SyncBar();if(selected is not Guid id){buildLabel.Text=Ui.T("Choose something on the slide first.");buildLabel.TextWrapping=TextWrapping.Wrap;return;}
  inspecting=true;try{
   var e=author.Get(id);bool text=e.Type==ShapeType.Text;kindLabel.Text=picks.Count>1?$"{picks.Count} {Ui.T("Objects").ToLower(System.Globalization.CultureInfo.CurrentUICulture)}":Ui.T(LayerNameKind(e))+(e.Locked?" ("+Ui.T("Locked")+")":"");buildLabel.Text=kindLabel.Text;value.Visibility=valueLabel!.Visibility=e.Type is ShapeType.Text or ShapeType.Image or ShapeType.Video or ShapeType.Web?Visibility.Visible:Visibility.Collapsed;valueLabel.Text=Ui.T(text?"Words":e.Type==ShapeType.Web?"Web address":"File");
   if(text)valueLabel.Visibility=Visibility.Collapsed;
   if(chordButton!=null)chordButton.Visibility=text&&picks.Count==1&&e.Binding=="None"?Visibility.Visible:Visibility.Collapsed;
   dimensions.Visibility=picks.Count==1?Visibility.Visible:Visibility.Collapsed;
   placementSection.Header=Ui.T(picks.Count==1?"Position and size":"Align");
   effectStrength.Visibility=e.Effect is null or "None"?Visibility.Collapsed:Visibility.Visible;
   letterPicture.Visibility=e.TextFill=="Image"?Visibility.Visible:Visibility.Collapsed;
   buildFields.IsEnabled=!e.Locked;
   static void only(FrameworkElement f,bool on)=>f.Visibility=on?Visibility.Visible:Visibility.Collapsed;only(wordSection,text);only(letterSection,text);only(linkSection,text);only(pictureSection,e.Type is ShapeType.Image or ShapeType.Video);only(lookSection,true);foreach(UIElement part in props.Children)if(part!=none)part.IsEnabled=!e.Locked;only(slideViewOnly,e.Type==ShapeType.SlideView);only(byLine,text);only(sourceRow,e.Binding is "Text file" or "RSS feed");only(timerRow,e.Binding=="Named timer");imageOnly.Visibility=e.Type==ShapeType.Image?Visibility.Visible:Visibility.Collapsed;
   value.Text=e.Value;left0.Text=N(e.X);top0.Text=N(e.Y);width0.Text=N(e.W);height0.Text=N(e.H);foreach(var b in new[]{left0,top0,width0,height0})b.IsEnabled=picks.Count==1&&!e.Locked;rotation.IsEnabled=picks.Count==1&&!e.Locked;color.Text=e.Color;gradient.Text=e.GradientEnd??"";animation.SelectedItem=e.Animation;animSeconds.Text=e.AnimationSeconds.ToString(CultureInfo.InvariantCulture);exit.SelectedItem=e.Exit;exitSeconds.Text=N(e.ExitSeconds);loop.SelectedItem=e.Loop;loopSeconds.Text=N(e.LoopSeconds);source.Text=e.Source??"";treatment.SelectedItem=e.Effect??"None";effectAmount.Text=N(e.EffectAmount);arrives.SelectedIndex=Math.Min(20,e.Build);byLine.IsChecked=e.BuildLines;showWhen.SelectedItem=e.Show??"Always";shownSlide.SelectedItem=e.Type==ShapeType.SlideView?e.Value:null;reading.SelectedItem=e.Reading;textFill.SelectedItem=e.TextFill;fillPath.Text=e.FillPath??"";reading.IsEnabled=textFill.IsEnabled=e.Type==ShapeType.Text;font.Text=e.Font;size.Text=e.Size.ToString(CultureInfo.InvariantCulture);rotation.Text=e.Rotation.ToString(CultureInfo.InvariantCulture);opacity.Text=e.Opacity.ToString(CultureInfo.InvariantCulture);align.SelectedItem=e.Align;binding.SelectedItem=e.Binding;namedTimer.SelectedItem=namedTimer.Items.OfType<NamedTimer>().FirstOrDefault(t=>t.Id==e.TimerId);bold.IsChecked=e.Bold;italic.IsChecked=e.Italic;
   var style=e.Decoration??new Decoration();strokeColor.Text=style.OutlineColor??"";strokeWidth.Text=style.OutlineWidth.ToString(CultureInfo.InvariantCulture);shadowColor.Text=style.ShadowColor??"";shadowOffset.Text=style.ShadowX.ToString(CultureInfo.InvariantCulture)+", "+style.ShadowY.ToString(CultureInfo.InvariantCulture);shadowSoftness.Text=style.ShadowSoftness.ToString(CultureInfo.InvariantCulture);vertical.SelectedItem=style.Vertical;spacing.Text=style.LineSpacing.ToString(CultureInfo.InvariantCulture);autoFit.IsChecked=style.AutoFit;underline.IsChecked=style.Underline;strike.IsChecked=style.Strike;corner.Text=style.CornerRadius.ToString(CultureInfo.InvariantCulture);letterCase.SelectedItem=style.Case??TextShape.Cases[0];listMark.SelectedItem=style.List??"None";tracking.Text=N(style.Tracking);softEdge.Text=N(style.SoftEdge);
  }finally{inspecting=false;}
 }
 static string LayerNameKind(Element e)=>e.Type==ShapeType.LiveInput?"Live input":e.Type==ShapeType.SlideView?"Slide picture":e.Type==ShapeType.Web?"Web page":Spaced(e.Type);
 static void CheckBrush(string s){if(new BrushConverter().ConvertFromString(s) is not Brush)throw new InvalidDataException("Invalid color");}
 static double Number(string s)=>double.Parse(s,CultureInfo.InvariantCulture);
 bool NeedsLetterImage=>selected!=null&&Equals(textFill.SelectedItem,"Image")&&string.IsNullOrWhiteSpace(fillPath.Text);
 // Reads the fields into an element, or returns the current one untouched when nothing differs.
 Element ReadFields(Element e){
  double at(TextBox b,double was)=>b.Text==N(was)?was:Number(b.Text);double x=at(left0,e.X),y=at(top0,e.Y),w=at(width0,e.W),h=at(height0,e.H);
  CheckBrush(color.Text);foreach(var b in new[]{gradient,strokeColor,shadowColor})if(b.Text.Length>0)CheckBrush(b.Text);var offset=shadowOffset.Text.Split(',').Select(Number).ToArray();if(offset.Length!=2)throw new InvalidDataException("Enter the shadow as X, Y.");
  string? opt(TextBox b)=>string.IsNullOrWhiteSpace(b.Text)?null:b.Text;var style=new Decoration(opt(strokeColor),Number(strokeWidth.Text),opt(shadowColor),offset[0],offset[1],Number(shadowSoftness.Text),(string?)vertical.SelectedItem??"Center",Number(spacing.Text),underline.IsChecked==true,strike.IsChecked==true,autoFit.IsChecked==true,Number(corner.Text),letterCase.SelectedIndex>0?(string)letterCase.SelectedItem:null,listMark.SelectedIndex>0?(string)listMark.SelectedItem:null,Number(tracking.Text),Number(softEdge.Text));
  string linked=(string?)binding.SelectedItem??e.Binding;bool plain=e.Type==ShapeType.Text;int step=Math.Max(0,arrives.SelectedIndex);if(plain&&byLine.IsChecked==true&&step==0)step=1;
  // The file chooser can be cancelled. Until it supplies a file, keep the object's
  // last valid fill while allowing independent text and formatting changes to commit.
  bool missing=NeedsLetterImage;
  string fill=missing?e.TextFill:(string?)textFill.SelectedItem??"Color";
  string? path=missing?e.FillPath:fill=="Image"?opt(fillPath):null;
  bool text=e.Type!=ShapeType.SlideView&&value.Text!=e.Value;return e with{Build=e.Build>20&&arrives.SelectedIndex==20?e.Build:step,BuildLines=plain&&byLine.IsChecked==true,Show=showWhen.SelectedIndex>0?(string)showWhen.SelectedItem:null,Effect=e.Type is ShapeType.Image or ShapeType.Video&&treatment.SelectedIndex>0?(string)treatment.SelectedItem:null,EffectAmount=at(effectAmount,e.EffectAmount),Source=linked is "Text file" or "RSS feed"?opt(source):null,Decoration=style==(e.Decoration??new Decoration())?e.Decoration:style,Value=e.Type==ShapeType.SlideView?(string?)shownSlide.SelectedItem??e.Value:value.Text,Chords=text?ChordSong.Remap(e.Value,value.Text,e.Chords):e.Chords,TextStyles=text&&e.Type==ShapeType.Text?RichText.Remap(e.Value,value.Text,e.TextStyles):e.TextStyles,X=x,Y=y,W=w,H=h,Size=Number(size.Text),Color=color.Text,GradientEnd=opt(gradient),Animation=(string?)animation.SelectedItem??"None",AnimationSeconds=Number(animSeconds.Text),Exit=(string?)exit.SelectedItem??"None",ExitSeconds=at(exitSeconds,e.ExitSeconds),Loop=(string?)loop.SelectedItem??"None",LoopSeconds=at(loopSeconds,e.LoopSeconds),Reading=(string?)reading.SelectedItem??"Auto",TextFill=fill,FillPath=path,Font=font.Text,Rotation=Number(rotation.Text),Opacity=Number(opacity.Text),Align=(string?)align.SelectedItem??"Center",Binding=linked,TimerId=linked=="Named timer"?(namedTimer.SelectedItem as NamedTimer)?.Id:null,Bold=bold.IsChecked==true,Italic=italic.IsChecked==true};
 }
 // One object takes the fields as they are. Others that are chosen with it take only what was changed.
 Scene Changed(Element e,Element next)=>author.Current with{Elements=author.Current.Elements.Select(x=>x.Id==e.Id?next:picks.Contains(x.Id)&&!x.Locked?CanvasEdits.Follow(e,next,x):x).ToArray()};
 void Apply(bool finishing=false){
  if(selected is not Guid id||inspecting)return;var e=author.Get(id);if(e.Locked){if(finishing)return;Inspect();throw new InvalidOperationException("Unlock the object before editing it.");}
  var next=ReadFields(e);if(next==e)return;
  if(words!=null&&wordsId==id){
   if(next with{Value=e.Value,Chords=e.Chords,TextStyles=e.TextStyles}==e)return;bool typing=words.IsKeyboardFocusWithin;CommitWords();var after=author.Get(id);author.Commit(Changed(after,next with{Value=after.Value,Chords=after.Chords,TextStyles=after.TextStyles}));ghost=null;Refresh();if(typing)BeginWords(id,false);return;
  }
  author.Commit(Changed(e,next));ghost=null;Refresh();
 }
 void CommitFields()=>TryCommitFields();
 internal bool TryCommitFields(){
  if(inspecting||refreshing||selected==null||Main is {Locked:true})return true;
  bool missing=NeedsLetterImage;
  try{
   if(info.Text==Ui.T("Choose file"))info.Text="";
   if(binding.SelectedItem is string b){sourceRow.Visibility=b is "Text file" or "RSS feed"?Visibility.Visible:Visibility.Collapsed;timerRow.Visibility=b=="Named timer"?Visibility.Visible:Visibility.Collapsed;}
   Apply();
   if(missing){
    // Applying a sibling field may refresh the inspector. Keep the picker open on this
    // object, without inserting an invalid image into the scene or undo history.
    inspecting=true;
    try{textFill.SelectedItem="Image";fillPath.Text="";letterPicture.Visibility=Visibility.Visible;}
    finally{inspecting=false;}
    info.Text=Ui.T("Choose file");
   }
   return true;
  }catch(Exception e){ghost=null;Paint();info.Text=e.Message;return false;}
 }
 // Shows typing on the slide at once; the undo step is made when the field is finished.
 void Live(){if(inspecting||refreshing||hold!=Hold.None||selected is not Guid id)return;try{var e=author.Get(id);if(e.Locked)return;var next=ReadFields(e);var scene=Changed(e,next);Workspace.ValidateScene(scene);ghost=scene;Paint();ghost=null;}catch(Exception e) when(e is FormatException or InvalidDataException or NotSupportedException or ArgumentException or OverflowException){ghost=null;}}
 void StickerPicker(){
  var owner=(hostedOwner??Owner) as MainWindow;if(owner==null)return;
  var child=new Window{Owner=hostedOwner??this,Title=Ui.T("Graphics"),Width=580,Height=510,MinWidth=410,MinHeight=380,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Resources=Resources};WindowFrame.Dress(child);
  var panel=new StackPanel{Margin=new Thickness(16,8,16,16)};child.Content=new ScrollViewer{Content=panel,Background=Side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var choice=new ComboBox{DisplayMemberPath="Name"};AutomationProperties.SetName(choice,"Graphics");panel.Children.Add(choice);
  var sample=new Surface{Height=222,Margin=new Thickness(0,10,0,10)};panel.Children.Add(sample);
  var hint=Label("");hint.TextWrapping=TextWrapping.Wrap;AutomationProperties.SetLiveSetting(hint,AutomationLiveSetting.Polite);
  void redraw(){choice.ItemsSource=StickerCatalog.Originals.Concat(owner.SavedStickers).ToArray();choice.SelectedIndex=0;}
  void attempt(Action action){try{action();}catch(Exception err){hint.Text=err.Message;}}
  var actions=new DockPanel();panel.Children.Add(actions);
  var remove=B("Remove",()=>attempt(()=>{
   if(choice.SelectedItem is not StickerTemplate sticker||!owner.SavedStickers.Any(t=>t.Id==sticker.Id))return;
   owner.DeleteStickerDefinition(sticker.Id);redraw();hint.Text="Removed from the library. Existing slides keep their copies.";
  }));
  Ui.Named(remove,"Remove selected saved sticker");remove.HorizontalAlignment=HorizontalAlignment.Left;actions.Children.Add(remove);
  var group=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};actions.Children.Add(group);
  var close=B("Close",child.Close);close.IsCancel=true;group.Children.Add(close);
  var insert=B("Insert into draft slide",()=>attempt(()=>{
   if(choice.SelectedItem is not StickerTemplate t)return;
   var inserted=StickerCatalog.Instantiate(t);author.Commit(author.Current with{Elements=[..author.Current.Elements,..inserted]});selected=inserted.Last().Id;Refresh();child.Close();
  }));group.Children.Add(Emphasize(insert));
  choice.SelectionChanged+=(_,_)=>{
   if(choice.SelectedItem is not StickerTemplate template)return;
   sample.Preview(new("Sticker preview",StickerCatalog.Instantiate(template),"#171C24"));
   remove.Visibility=owner.SavedStickers.Any(t=>t.Id==template.Id)?Visibility.Visible:Visibility.Collapsed;
  };
  if(selected is Guid id&&picks.Count==1){
   var e=author.Get(id);var name=new TextBox{Text=e.Name??"My graphic"};AutomationProperties.SetName(name,"Graphic name");
   var store=new DockPanel();var keep=B("Add to library",()=>attempt(()=>{
    var saved=new StickerTemplate(Guid.NewGuid(),name.Text.Trim(),new("Reusable graphic",[e with{Id=Guid.NewGuid(),X=0,Y=0,ObjectGroup=null,Locked=false}]));
    owner.SaveStickerDefinition(saved);redraw();choice.SelectedItem=saved;hint.Text="Graphic saved.";
   }));
   keep.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(keep,Dock.Right);store.Children.Add(keep);store.Children.Add(name);
   panel.Children.Add(Label("Save selected object as"));panel.Children.Add(store);
  }
  panel.Children.Add(hint);redraw();child.Closed+=(_,_)=>sample.StopRenderingTimers();child.ShowDialog();
 }
 public void VerifyArrangeObjects()=>ArrangeObjects(true);
 void ArrangeObjects(bool verification=false){
  var working=author.Current;var child=new Window{Owner=hostedOwner??this,Title="Arrange slide objects",Width=750,Height=800,MinHeight=620,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Resources=Resources};WindowFrame.Dress(child);
  var stack=new StackPanel{Margin=new Thickness(16)};child.Content=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  stack.Children.Add(Label("Objects"));
  var list=new ListBox{SelectionMode=SelectionMode.Extended,Height=110,DisplayMemberPath="Label"};Ui.Named(list,"Objects","Hold Ctrl or Shift to select several objects. Groups move and align together.");stack.Children.Add(list);
  void refreshList(Guid[] preserve){list.ItemsSource=working.Elements.Select((e,i)=>new Obj(e.Id,$"{i+1}. {GroupLabel(e)}{e.Type}  {e.Value.Split('\n')[0].Take(28).Aggregate("",(a,c)=>a+c)}")).ToArray();foreach(var o in list.Items.OfType<Obj>().Where(o=>preserve.Contains(o.Id)))list.SelectedItems.Add(o);}
  Guid[] ids()=>list.SelectedItems.OfType<Obj>().Select(o=>o.Id).ToArray();
  refreshList(selected is Guid id?[id]:[]);
  var sample=new Surface{Height=237};stack.Children.Add(sample);sample.Preview(working);
  var slide=new CheckBox{Content="Align to the slide",Foreground=Ui.Text,Margin=new Thickness(0,8,0,0)};stack.Children.Add(slide);
  var hint=Label("");hint.TextWrapping=TextWrapping.Wrap;stack.Children.Add(hint);
  void attempt(Action a){try{a();sample.Preview(working);hint.Text="";}catch(Exception e){hint.Text=e.Message;}}
  var actions=new WrapPanel();stack.Children.Add(actions);
  foreach(var mode in Enum.GetValues<ObjectPlacementMode>()){
   string label=mode switch{ObjectPlacementMode.HorizontalGap=>"Equal horizontal gaps",ObjectPlacementMode.VerticalGap=>"Equal vertical gaps",_=>mode.ToString()};
   actions.Children.Add(B(label,()=>attempt(()=>working=ObjectPlacement.Apply(working,ids(),mode,slide.IsChecked==true))));
  }
  var groupRow=new WrapPanel();stack.Children.Add(groupRow);foreach(var operation in new[]{"Group","Ungroup","Lock","Unlock"})groupRow.Children.Add(B(operation,()=>attempt(()=>{var chosen=ObjectGroups.Expand(working,ids()).Select(e=>e.Id).ToArray();working=ObjectGroups.Mark(working,chosen,operation);refreshList(chosen);})));
  var row=new WrapPanel();stack.Children.Add(row);row.Children.Add(Label("Offset X, Y (px)"));var x=new TextBox{Width=65,Text="32",Margin=new Thickness(8,0,4,0)};var y=new TextBox{Width=65,Text="32",Margin=new Thickness(0,0,8,0)};Ui.Named(x,"Horizontal offset");Ui.Named(y,"Vertical offset");row.Children.Add(x);row.Children.Add(y);
  row.Children.Add(B("Move selected",()=>attempt(()=>working=ObjectPlacement.Offset(working,ids(),Number(x.Text),Number(y.Text),false))));
  row.Children.Add(B("Duplicate selected",()=>attempt(()=>{var existing=working.Elements.Select(e=>e.Id).ToHashSet();working=ObjectPlacement.Offset(working,ids(),Number(x.Text),Number(y.Text),true);refreshList(working.Elements.Where(e=>!existing.Contains(e.Id)).Select(e=>e.Id).ToArray());})));
  var buttons=new WrapPanel{Margin=new Thickness(0,12,0,0)};stack.Children.Add(buttons);buttons.Children.Add(B("Reset preview",()=>{working=author.Current;refreshList(ids());sample.Preview(working);}));buttons.Children.Add(Emphasize(B("Apply arrangement",()=>{author.Commit(working);Refresh();child.Close();})));buttons.Children.Add(B("Cancel",child.Close));
  if(verification){
   child.Opacity=0;child.ShowInTaskbar=false;child.Show();child.UpdateLayout();
   list.SelectedItems.Clear();foreach(var obj in list.Items.OfType<Obj>())list.SelectedItems.Add(obj);
   slide.IsChecked=true;var expected=working.Elements.Length;
   var right=actions.Children.OfType<Button>().Single(b=>Equals(b.Content,"Right"));right.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(!working.Elements.All(e=>Math.Abs(ObjectPlacement.RenderBounds(e).Right-1920)<.001)||working.Elements.Length!=expected||author.Current==working)throw new InvalidOperationException("Arrange modal did not preview independent rotated alignment.");
   if(child.Content is FrameworkElement root){root.UpdateLayout();var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(root);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var file=File.Create(System.IO.Path.Combine(VerificationFiles.Folder,"arrange-objects.png"));png.Save(file);}
   var group=groupRow.Children.OfType<Button>().Single(b=>Equals(b.Content,"Group"));group.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(working.Elements.Select(e=>e.ObjectGroup).Distinct().Count()!=1||working.Elements[0].ObjectGroup==null)throw new InvalidOperationException("Group modal failed.");var locked=groupRow.Children.OfType<Button>().Single(b=>Equals(b.Content,"Lock"));locked.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(!working.Elements.All(e=>e.Locked))throw new InvalidOperationException("Lock modal failed.");var prior=working;right.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(working!=prior)throw new InvalidOperationException("Locked group moved.");var unlock=groupRow.Children.OfType<Button>().Single(b=>Equals(b.Content,"Unlock"));unlock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(working.Elements.Any(e=>e.Locked))throw new InvalidOperationException("Unlock modal failed.");
   var apply=buttons.Children.OfType<Button>().Single(b=>Equals(b.Content,"Apply arrangement"));apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(author.Current!=working||child.Shown())throw new InvalidOperationException("Arrange modal failed to commit.");
  }else child.ShowDialog();
 }
 void EditBackgroundEffects(){
  var effect=author.Current.BackgroundEffect??new BackgroundEffect();var child=new Window{Owner=hostedOwner??this,Title="Slide background effects",Width=550,Height=620,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Resources=Resources};WindowFrame.Dress(child);
  var stack=new StackPanel{Margin=new Thickness(16)};child.Content=new ScrollViewer{Content=stack};
  var sample=new Surface{Height=170};stack.Children.Add(sample);
  TextBox field(string label,string v){stack.Children.Add(Label(label));var box=new TextBox{Text=v};stack.Children.Add(box);return box;}
  var start=field("Base color",author.Current.Background);var end=field("Gradient end color (blank = solid)",effect.EndColor??"");
  var angle=field("Gradient angle (degrees)",effect.Angle.ToString(CultureInfo.InvariantCulture));var vignette=field("Vignette strength (0-1)",effect.Vignette.ToString(CultureInfo.InvariantCulture));
  stack.Children.Add(Label("Motion"));var mode=new ComboBox{ItemsSource=Enum.GetValues<BackgroundMotion>(),SelectedItem=effect.Motion};stack.Children.Add(mode);var period=field("Motion loop period in seconds (5-120)",effect.Period.ToString(CultureInfo.InvariantCulture));
  var hint=Label("");hint.TextWrapping=TextWrapping.Wrap;stack.Children.Add(hint);
  Scene read(){CheckBrush(start.Text);string? color=null;if(!string.IsNullOrWhiteSpace(end.Text)){if(new BrushConverter().ConvertFromString(end.Text) is not SolidColorBrush b)throw new InvalidDataException("Choose a solid gradient end color.");color=b.Color.ToString();}
   var style=new BackgroundEffect(color,Number(angle.Text),Number(vignette.Text),(BackgroundMotion)mode.SelectedItem,Number(period.Text));if(!style.Valid)throw new InvalidDataException("Invalid background effect; select an end color for motion.");
   return author.Current with{Background=start.Text,BackgroundEffect=style};
  }
  void redraw(){try{sample.Preview(read());hint.Text=Equals(mode.SelectedItem,BackgroundMotion.Static)?"":"Motion starts when the slide goes live.";}catch(Exception e){hint.Text=e.Message;}}
  foreach(var box in new[]{start,end,angle,vignette,period})box.TextChanged+=(_,_)=>redraw();mode.SelectionChanged+=(_,_)=>redraw();redraw();
  var buttons=new WrapPanel();stack.Children.Add(buttons);buttons.Children.Add(Emphasize(B("Apply to draft",()=>{author.Commit(read());Refresh();child.Close();})));buttons.Children.Add(B("Remove effect",()=>{CheckBrush(start.Text);author.Commit(author.Current with{Background=start.Text,BackgroundEffect=null});Refresh();child.Close();}));buttons.Children.Add(B("Cancel",child.Close));
  child.ShowDialog();
 }
 // Pressing the same button again puts the characters back.
 void ShiftSelection(int direction){
  if(HasLetters){var from=words!.Selection.Text;var to=TextShape.Shift(from,direction)??throw new InvalidOperationException("Only digits, + - = ( ) and most letters can be raised or lowered.");if(to==from)to=TextShape.Shift(from,0)!;wordsTouched=true;words.Selection.Text=to;words.Focus();return;}
  if(selected is not Guid id||author.Get(id) is not Element e||e.Type!=ShapeType.Text||e.Binding!="None")throw new InvalidOperationException("Select an ordinary text box, then highlight characters in the text field.");
  int start=value.SelectionStart,length=value.SelectionLength;if(length==0)throw new InvalidOperationException("Highlight the characters to raise or lower first.");
  var picked=value.Text.Substring(start,length);var made=TextShape.Shift(picked,direction)??throw new InvalidOperationException("Only digits, + - = ( ) and most letters can be raised or lowered.");if(made==picked)made=TextShape.Shift(picked,0)!;
  var text=value.Text[..start]+made+value.Text[(start+length)..];bool same=value.Text==e.Value;
  author.Change(e with{Value=text,Chords=same?e.Chords:null,TextStyles=same?e.TextStyles:RichText.Remap(e.Value,text,e.TextStyles)});Refresh();value.Focus();value.Select(start,length);info.Text=direction>0?"Raised.":"Lowered.";
 }
 void EditChords(){
  CommitWords();if(!TryCommitFields())return;
  if(selected is not Guid id||author.Get(id) is not Element e||e.Type!=ShapeType.Text)throw new InvalidOperationException("Select a text object first.");
  var child=new Window{Owner=hostedOwner??this,Title="Chord authoring",Width=620,Height=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Resources=Resources};WindowFrame.Dress(child);
  var p=new DockPanel{Margin=new Thickness(16)};child.Content=p;var b=new TextBox{Text=ChordSong.FormatInline(e),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var tip=Label("Use [D/F#] before the syllable. Chords stay on stage, not audience.");DockPanel.SetDock(tip,Dock.Top);p.Children.Add(tip);
  var save=B("Apply lyrics and chords",()=>{var parsed=ChordSong.ParseInline(b.Text);author.Change(e with{Value=parsed.Text,Chords=parsed.Marks,TextStyles=RichText.Remap(e.Value,parsed.Text,e.TextStyles)});Refresh();child.Close();});DockPanel.SetDock(save,Dock.Bottom);p.Children.Add(save);p.Children.Add(b);child.ShowDialog();
 }
 void Paint(){
  var scene=ghost??author.Current;var shown=scene.Seen();if(words!=null)shown=shown with{Elements=shown.Elements.Where(e=>e.Id!=wordsId).ToArray()};preview.Preview(shown);
  // The box being typed in stays where it is, so it keeps the caret.
  for(int i=overlays.Children.Count-1;i>=0;i--)if(overlays.Children[i]!=marks&&overlays.Children[i]!=wordsFrame)overlays.Children.RemoveAt(i);
  if(wordsFrame!=null&&!overlays.Children.Contains(wordsFrame))overlays.Children.Add(wordsFrame);if(!overlays.Children.Contains(marks))overlays.Children.Add(marks);marks.InvalidateVisual();
 }
}
