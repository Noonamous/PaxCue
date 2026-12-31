using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;

public partial class MainWindow{
 /// <summary>
 /// The destinations of a stream that is being set up: a service, a name and the key or the address. The keys stay in password boxes, are never saved, and are cleared with the window.
 /// </summary>
 sealed class DestinationList{
  sealed class Row{
   internal readonly ComboBox Service=new(){ItemsSource=StreamService.All.Select(s=>T(s.Name)).ToArray(),SelectedIndex=0};
   internal readonly TextBox Name=new(){MaxLength=StreamDestination.NameLength};
   internal readonly PasswordBox Key=new(){MinHeight=30,ToolTip=T("Endpoint and key are never saved or logged.")};
   internal readonly TextBlock KeyLabel=Label("");
   internal readonly Grid Face=new(){Margin=new Thickness(0,0,0,4)};
   internal Button Remove=null!;
   internal string Suggested="";
   internal StreamService Chosen=>StreamService.All[Math.Max(0,Service.SelectedIndex)];
  }
  readonly MainWindow desk;readonly Window window;readonly List<Row> rows=[];readonly StackPanel list=new();
  readonly Button add;readonly string[] taken;bool srt;
  internal StackPanel Face{get;}=new();
  /// <summary>Something was typed, chosen, added or removed.</summary>
  internal event Action? Changed;
  /// <summary>Where the form says what is wrong with an entry. It says so until such an entry is changed. Nothing is read for that, least of all a key, and every other message stays.</summary>
  internal TextBlock? Feedback;string? wrong;bool wrongName;
  /// <param name="judge">Reads the entries and throws what is wrong with one of them.</param>
  internal TRead Judge<TRead>(Func<TRead> judge){
   wrong=null;
   try{return judge();}catch(Exception e){wrong=T(e.Message);wrongName=e.Message==StreamDestination.NameTwice;throw;}
  }
  void Edited(bool name,bool address){
   if(wrong!=null&&(wrongName?name:address)){if(Feedback?.Text==wrong)Feedback.Text="";wrong=null;}
   Changed?.Invoke();
  }
  internal int Count=>rows.Count;
  internal bool Filled=>rows.All(r=>{using var typed=r.Key.SecurePassword;return typed.Length>0;});
  /// <param name="taken">Names already in use, when this adds to a stream that runs. Then it is for one destination only.</param>
  internal DestinationList(MainWindow desk,Window window,params string[] taken){
   this.desk=desk;this.window=window;this.taken=taken;
   add=ProductionField(desk.Mini("Add destination",()=>{Add();desk.FitDialog(window);rows[^1].Key.Focus();},null),"Add destination");
   add.HorizontalAlignment=HorizontalAlignment.Left;add.Margin=new Thickness(0,4,0,4);
   Face.Children.Add(list);Face.Children.Add(add);Add();
  }
  void Add(){
   var row=new Row();
   foreach(double wide in new[]{200d,12,0,0})row.Face.ColumnDefinitions.Add(new(){Width=wide>0?new GridLength(wide):row.Face.ColumnDefinitions.Count==2?new GridLength(1,GridUnitType.Star):GridLength.Auto});
   for(int i=0;i<3;i++)row.Face.RowDefinitions.Add(new(){Height=GridLength.Auto});
   void put(FrameworkElement part,int line,int column){Grid.SetRow(part,line);Grid.SetColumn(part,column);row.Face.Children.Add(part);}
   put(Label("Streaming service"),0,0);put(Label("Name"),0,2);put(row.Service,1,0);put(row.Name,1,2);
   row.Remove=desk.Mini("Remove",()=>{rows.Remove(row);list.Children.Remove(row.Face);row.Key.Clear();Refresh();desk.FitDialog(window);add.Focus();});
   row.Remove.Margin=new Thickness(8,0,0,0);row.Remove.VerticalAlignment=VerticalAlignment.Center;put(row.Remove,1,3);
   row.KeyLabel.Margin=new Thickness(0,8,0,0);row.KeyLabel.VerticalAlignment=VerticalAlignment.Center;row.Key.Margin=new Thickness(0,8,0,0);
   put(row.KeyLabel,2,0);put(row.Key,2,2);Grid.SetColumnSpan(row.Key,2);
   // The second destination is most often the other service.
   if(rows.Count>0)row.Service.SelectedIndex=Enumerable.Range(1,StreamService.All.Length-1).FirstOrDefault(i=>rows.All(r=>r.Service.SelectedIndex!=i));
   row.Service.SelectionChanged+=(_,_)=>Refresh(nameToo:false);row.Name.TextChanged+=(_,_)=>Edited(true,false);row.Key.PasswordChanged+=(_,_)=>Edited(false,true);
   rows.Add(row);list.Children.Add(row.Face);Refresh();
  }
  void Refresh(bool nameToo=true){
   // A name that nobody has typed follows the service. It is the first free one, in the order of the lines: Stream 1, Stream 2, or YouTube, YouTube 2.
   static bool typed(Row row)=>row.Name.Text.Trim().Length>0&&row.Name.Text!=row.Suggested;
   var names=taken.Concat(rows.Where(typed).Select(r=>r.Name.Text.Trim())).ToList();
   for(int i=0;i<rows.Count;i++){
    var row=rows[i];string before=rows.Count>1?string.Format(T("Destination {0}"),i+1)+", ":"";
    var service=srt?StreamService.Other:row.Chosen;
    string free=Enumerable.Range(1,names.Count+1).Select(n=>service==StreamService.Other?T("Stream")+" "+n:n==1?service.Name:service.Name+" "+n).First(name=>!names.Contains(name,StringComparer.CurrentCultureIgnoreCase));
    if(!typed(row)){row.Name.Text=free;names.Add(free);}row.Suggested=free;
    row.KeyLabel.Text=T(srt?"SRT URL and passphrase (session only)":service==StreamService.Other?"RTMP / RTMPS URL and stream key (session only)":"Stream key (session only)");
    row.Service.IsEnabled=!srt;row.Remove.Visibility=rows.Count>1?Visibility.Visible:Visibility.Collapsed;
    foreach(var (part,name) in new(DependencyObject,string)[]{(row.Service,"Streaming service"),(row.Name,"Name"),(row.Key,service==StreamService.Other?"Publish URL":"Stream key"),(row.Remove,"Remove")})
     AutomationProperties.SetName(part,before+T(name));
    AutomationProperties.SetHelpText(row.Key,T("Endpoint and key are never saved or logged."));
   }
   add.Visibility=taken.Length>0?Visibility.Collapsed:Visibility.Visible;add.IsEnabled=rows.Count<StreamDestination.Most&&!srt;
   Edited(nameToo,true);
  }
  /// <summary>SRT is experimental and has one destination, whose address says it all.</summary>
  internal void UseSrt(bool on){if(srt==on)return;srt=on;Refresh();}
  /// <summary>What was entered, or an error that says what is missing.</summary>
  internal StreamDestination[] Read()=>[..rows.Select((r,i)=>StreamDestination.Read(srt?StreamService.Other:r.Chosen,r.Name.Text,r.Key.Password,taken.Length+i+1))];
  internal void Clear(){foreach(var row in rows)row.Key.Clear();}
 }
 /// <summary>A dialog keeps the height it opened with. With another row it needs more, as far as the screen that it is on allows.</summary>
 void FitDialog(Window w){
  if(!w.IsLoaded)return;
  var area=SystemParameters.WorkArea;
  if(PresentationSource.FromVisual(w)?.CompositionTarget is {} screen){
   var pixels=Forms.Screen.FromHandle(new WindowInteropHelper(w).Handle).WorkingArea;
   area=new(screen.TransformFromDevice.Transform(new Point(pixels.Left,pixels.Top)),screen.TransformFromDevice.Transform(new Point(pixels.Right,pixels.Bottom)));
  }
  w.MaxHeight=area.Height;w.SizeToContent=SizeToContent.Height;w.UpdateLayout();
  double fitted=Math.Min(Math.Ceiling(w.ActualHeight)+1,area.Height);
  w.SizeToContent=SizeToContent.Manual;w.Height=fitted;w.MaxHeight=double.PositiveInfinity;
  if(!verify&&w.Top+fitted>area.Bottom)w.Top=Math.Max(area.Top,area.Bottom-fitted);
 }

 // ---- Beside the desk while streaming ----
 Window? streamWindow;
 static string StreamWord(StreamState state)=>T(state switch{
  StreamState.Connecting=>"Connecting",StreamState.Sending=>"Sending",StreamState.Finishing=>"Finishing",StreamState.Ended=>"Ended",
  StreamState.Refused=>"Not connected",StreamState.Interrupted=>"Interrupted",StreamState.Stopped=>"Stopped",_=>"Starting"
 });
 static Brush StreamInk(StreamState state)=>state switch{
  StreamState.Sending=>Good,StreamState.Connecting or StreamState.Finishing or StreamState.Waiting=>Warn,StreamState.Refused or StreamState.Interrupted=>Bad,_=>TextMuted
 };
 /// <summary>How many of the wanted destinations are being sent, for the toolbar. Empty for a single one.</summary>
 string StreamShare(){
  int wanted=streamRoutes.Count(r=>r.Sending||r.Connecting||r.Failed);
  return wanted>1?" "+streamRoutes.Count(r=>r.Sending)+"/"+wanted:"";
 }
 /// <summary>Again, with a new review: the same destination, output, quality and sound as before. SRT is always set up anew.</summary>
 bool MayStartAgain(StreamRoute route)=>!route.Busy&&!route.Srt&&route.To!=null&&streamRun!=null&&!streamSetup&&!streamShutdown;
 bool MayAddDestination=>streamRun!=null&&!streamSetup&&!streamShutdown&&streamRoutes.Count<StreamDestination.Most&&streamRoutes.All(r=>!r.Srt)&&(StreamSending||streamRoutes.Any(r=>r.Connecting));
 /// <summary>The question before every start of a stream. No is the default, and closing it is a no. Only a check puts its own answer here.</summary>
 Func<Window,string,string,string,bool> reviewStream=(from,question,title,yes)=>
  MessageBox.Show(from,question,title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No,yes:yes,no:"Cancel")==MessageBoxResult.Yes;
 void AskToStart(Window from,StreamDestination to,StreamRoute? again){
  if(streamRun is not {} run)return;
  if(run.Outputs?.Contains(to.Uri.Scheme)==false)throw new System.IO.InvalidDataException(CannotSend); // The encoder can be another one by now.
  int input=audioInput.Generation;if(run.Input&&!InputAudioAvailable)throw new InvalidOperationException(InputGone);
  if(!reviewStream(from,StreamQuestion([to],run.Target,run.Audio,run.Input,"Send {0} to:"),"Confirm live stream","Start stream"))return;
  if(!ReferenceEquals(streamRun,run)||(again==null?!MayAddDestination:!streamRoutes.Contains(again)||!MayStartAgain(again)))throw new InvalidOperationException(T("The stream changed. Check the destinations again."));
  if(run.Input)run.InputGeneration=input; // The question was about the local input as it was then. It can have been enabled again since the first review, but not since this question.
  StartDestination(to,again);
 }
 /// <summary>Each destination of the stream with its own state and its own buttons. It stays open beside the desk and takes no part in the stream.</summary>
 void ShowStreamDestinations(bool activate=true){
  if(streamWindow!=null){if(activate)streamWindow.Activate();return;}
  if(streamRoutes.Count==0){StreamingPanel();return;}
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Stream destinations",panel,620,560);streamWindow=w;
  var feedback=ProductionStatus("",Warn);
  var lines=new List<(StackPanel Face,TextBlock Name,TextBlock Host,TextBlock State,TextBlock Count,SoundLine Sound,TextBlock Detail,Button Stop,Button Again,Button Remove)>();
  // A button acts on the destination that its line showed, never on another one that has just taken its place.
  var drawn=new StreamRoute?[StreamDestination.Most];int shown=-1;long settled=0;
  var idle=Note("No destination is left. Choose Start streaming… to set up a stream.");var output=Note("");output.Margin=new Thickness(0,6,0,0);
  var close=Mini("Close",w.Close);var more=ProductionButton("Add destination…",feedback,()=>AddDestinationForm(w));var all=ProductionButton("Stop all",feedback,()=>EndStreaming());
  StreamRoute? at(int i)=>drawn[i] is {} route&&streamRoutes.Contains(route)?route:null;
  for(int n=0;n<StreamDestination.Most;n++){
   int i=n;var face=new StackPanel{Margin=new Thickness(0,0,0,6)};
   if(i>0)face.Children.Add(new Border{Height=1,Background=Ui.Line,Margin=new Thickness(0,6,0,10)});
   var name=StaffText("",15,TextMain,true);var host=StaffText("",12,TextMuted);
   var word=StaffText("",13,TextMain,true);LiveRegions.Region(word);
   var count=StaffText("",13,TextMuted);count.Margin=new Thickness(12,0,0,0);
   // Its line is always there, so that nothing moves under the pointer when something goes wrong.
   var detail=Note("");detail.Margin=new Thickness(0,2,0,0);detail.MinHeight=18;
   var state=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,4,0,0)};state.Children.Add(word);state.Children.Add(count);var sound=new SoundLine();
   // Fixed places: a button never turns into another one under the pointer.
   var stop=ProductionButton("Stop",feedback,()=>{if(at(i) is {} route)EndRoute(route);draw();});
   var again=ProductionButton("Start again…",feedback,()=>{if(at(i) is {To:{} to} route&&MayStartAgain(route))AskToStart(w,to,route);draw();});
   var remove=ProductionButton("Remove",feedback,()=>{
    if(at(i) is not {Busy:false} route||streamSetup||Environment.TickCount64<settled)return;
    // Slides may not send there any more either. What is left of their permission was reviewed as well and stays.
    if(cueStream is {} grant&&grant.To.Any(route.SameAddress)){
     var left=grant.To.FirstOrDefault(one=>!route.SameAddress(one));pendingStream=0;
     cueStream=left==null?null:grant with{Endpoint=left.Address,Name=left.Name,Second=null};
     feedback.Text=left==null?T("Slides may no longer start the stream. Set it up again to allow them."):string.Format(T("Slides can now start the stream to {0} only."),left.Name);
    }
    route.Forget();streamRoutes.Remove(route);ShowStreamStatus();
    // The next line moves up. The second half of a double click must not remove that one too.
    settled=Environment.TickCount64+1000;if(w.IsKeyboardFocusWithin)close.Focus();draw();
   });
   var words=new StackPanel();foreach(var part in new UIElement[]{name,host,state,sound})words.Children.Add(part);
   var line=ProductionLine(words,stop,again,remove);foreach(var button in new[]{stop,again,remove})button.VerticalAlignment=VerticalAlignment.Top;
   face.Children.Add(line);face.Children.Add(detail);panel.Children.Add(face);lines.Add((face,name,host,word,count,sound,detail,stop,again,remove));
  }
  panel.Children.Add(idle);panel.Children.Add(output);
  panel.Children.Add(Note("This is what this computer sends. Check picture and sound at each destination."));panel.Children.Add(feedback);
  panel.Children.Add(ProductionActions(close,more,all));
  // One that can be cut off can be read in full under the pointer.
  static void say(TextBlock block,string text,Brush? ink=null){if(block.Text!=text){block.Text=text;block.ToolTip=text.Length==0||block.TextTrimming==TextTrimming.None?null:text;}if(ink!=null&&block.Foreground!=ink)block.Foreground=ink;}
  void draw(){
   bool sounds=streamRun is {Audio:true} or {Input:true}; // Then each destination has a line for its sound.
   for(int i=0;i<lines.Count;i++){
    var line=lines[i];var route=drawn[i]=i<streamRoutes.Count?streamRoutes[i]:null;line.Face.Visibility=route==null?Visibility.Collapsed:Visibility.Visible;if(route==null)continue;
    var state=route.State;string before=route.Name+", ";
    say(line.Name,route.Name);say(line.Host,(route.Srt?T(ExperimentalSrt.Label)+"    ":"")+route.Host);say(line.State,StreamWord(state),StreamInk(state));
    AutomationProperties.SetName(line.State,before+StreamWord(state));
    // How long, from what the encoder reports. It stands still when the encoder does.
    var sent=TimeSpan.FromSeconds((double)(route.Sender?.EncodedFrames??route.Sent)/(activeStreamSettings?.Fps??15));
    say(line.Count,sent>TimeSpan.Zero?Lasting(sent):"");
    string? about=state is StreamState.Refused or StreamState.Interrupted?RouteWarning(route):state==StreamState.Sending&&ControlStep(route) is {} step?T(step):null;
    var level=state==StreamState.Sending?route.Level:null;line.Sound.Show(level,before,sounds);
    // What the destination does about black or mute comes first. Beside it there is only room for a word about the sound.
    var (brief,full,warns)=SoundNote(level);say(line.Detail,about==null?full:brief==""?about:about+"    "+brief,state==StreamState.Sending&&!warns?TextMuted:Warn);
    line.Stop.IsEnabled=(route.Live||route.Connecting)&&!route.Stopped;line.Again.IsEnabled=MayStartAgain(route);line.Remove.IsEnabled=!route.Busy&&!streamSetup&&Environment.TickCount64>=settled;
    foreach(var (button,text) in new[]{(line.Stop,"Stop"),(line.Again,"Start again…"),(line.Remove,"Remove")})AutomationProperties.SetName(button,before+T(text));
   }
   idle.Visibility=streamRoutes.Count==0?Visibility.Visible:Visibility.Collapsed;
   // The same picture goes to all of them. A private one says so by its name and color.
   output.Visibility=streamRoutes.Count>0&&streamRun!=null?Visibility.Visible:Visibility.Collapsed;
   say(output,streamRun==null?"":T("Output to stream")+"    "+streamRun.Target.Name+(sounds?"":"    "+T("silent")),streamRun?.Target.Stage==true?Warn:TextMuted);
   more.IsEnabled=MayAddDestination;all.IsEnabled=streamOpening||streamRoutes.Any(r=>r.Live);
   int size=2*streamRoutes.Count+(sounds?1:0);if(shown!=size){if(shown>=0)FitDialog(w);shown=size;}
  }
  // A clicker works for the slides also while this window is in front, and after a click in it the keys go back to them. The arrow keys stay with the buttons here.
  w.PreviewKeyDown+=(_,e)=>{if(!e.Handled&&e.Key is Key.PageUp or Key.PageDown)e.Handled=DispatchOperatorKey(e.Key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Show);};
  w.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,_)=>{if(!verify&&w.IsActive&&InputManager.Current.MostRecentInputDevice is not KeyboardDevice)Activate();}));
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};poll.Tick+=(_,_)=>draw();
  w.Closed+=(_,_)=>{poll.Stop();streamWindow=null;};
  draw();
  if(verify){w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;}
  else if(!activate){
   // It came by itself, so it takes neither the keys nor the place of the slides: low at the right. The bar with Black and Clear all stays free, also at its largest size and if it is only shown later.
   const double bar=56+18,gap=12;w.ShowActivated=false;
   w.Loaded+=(_,_)=>{
    if(statusBar is not {IsVisible:true} line||PresentationSource.FromVisual(line)?.CompositionTarget is not {} screen)return;
    var corner=screen.TransformFromDevice.Transform(line.PointToScreen(new Point(line.ActualWidth,0)));
    w.Left=corner.X-w.ActualWidth-gap;w.Top=corner.Y-w.ActualHeight-bar-gap;
   };
  }
  w.Show();poll.Start();
 }
 /// <summary>One more destination while the stream runs, with the picture, quality and sound that were reviewed for the first one.</summary>
 void AddDestinationForm(Window from){
  if(!MayAddDestination||streamRun is not {} run)return;
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Add destination",panel,620,420);w.Owner=from;
  panel.Children.Add(ProductionStatus("The destination may be public. RTMP is unencrypted. Use RTMPS for privacy.",Warn));
  var to=new DestinationList(this,w,[..streamRoutes.Select(r=>r.Name)]);panel.Children.Add(to.Face);
  panel.Children.Add(Note(string.Format(T("Two destinations use two encoders and need about {0} Mbps of upload."),StreamDestination.Upload(run.Settings,StreamDestination.Most).ToString("0.0"))));
  var feedback=ProductionStatus("",Warn);to.Feedback=feedback;
  var start=Primary(ProductionButton("Start stream",feedback,()=>{
   var one=to.Judge(()=>{
    var read=to.Read()[0];
    if(read.Uri.Scheme=="srt")throw new System.IO.InvalidDataException(StreamDestination.OnlyOne);
    if(streamRoutes.Any(r=>r.Name.Equals(read.Name,StringComparison.CurrentCultureIgnoreCase)))throw new System.IO.InvalidDataException(StreamDestination.NameTwice);
    if(streamRoutes.Any(r=>r.SameAddress(read)))throw new System.IO.InvalidDataException(StreamDestination.AddressTwice); // Also after another workspace was opened.
    StreamDestination.Check([..streamRoutes.Select(r=>r.To).OfType<StreamDestination>(),read]);return read;
   });
   AskToStart(w,one,null);if(!streamRoutes.Any(r=>ReferenceEquals(r.To,one)))return;
   to.Clear();w.Close();
  }));
  void enable()=>start.IsEnabled=to.Filled;to.Changed+=enable;enable();
  panel.Children.Add(feedback);panel.Children.Add(ProductionActions(Mini("Cancel",w.Close),start));
  w.Closed+=(_,_)=>to.Clear();Present(w);
 }
}
