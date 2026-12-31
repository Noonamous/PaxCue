using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Parts of a song on the left, the order they are sung in on the right. Works on a private copy:
// Cancel leaves the song alone and Save is one undo step.
public partial class MainWindow{
 Window? arrangementWindow,screensWindow;
 static readonly string[] PartColors=["#3F7CAC","#B0514F","#8067A8","#4B8C6B","#C98B3C","#2B9CBA","#B0508F","#6E7278"];
 Window Sheet(string title,UIElement content,double width,double height){
  var w=new Window{Title=T(title),Owner=this,Width=Math.Min(width,SystemParameters.WorkArea.Width),Height=Math.Min(height,SystemParameters.WorkArea.Height),MinWidth=Math.Min(Math.Min(width,680),SystemParameters.WorkArea.Width),MinHeight=Math.Min(440,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=13,ShowInTaskbar=false,UseLayoutRounding=true,Resources=Resources,Content=content};WindowFrame.Dress(w);
  w.PreviewKeyDown+=(_,e)=>{var key=e.Key==Key.System?e.SystemKey:e.Key;if(key is Key.F8 or Key.F9 or Key.F10)e.Handled=DispatchOperatorKey(key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);else if(key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})){w.Close();e.Handled=true;}};return w;
 }
 void Present(Window w){if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();}
 void GroupEditor(){
  if(Selected is not Presentation song){state.Text=T("Choose a presentation first.");return;}
  var entry=!browsing&&library.Visibility!=Visibility.Visible&&OrderEntry() is Entry row&&row.PresentationId==song.Id?row:null;
  GroupEditor(song,entry);
 }
 void GroupEditor(Presentation song,Entry? entry){
  if(arrangementWindow is {} open){open.Activate();return;}
  if(!ReferenceEquals(doc.Library.FirstOrDefault(p=>p.Id==song.Id),song))
   throw new InvalidOperationException(T("This presentation changed. Reopen its arrangement."));
  if(entry!=null&&!doc.Playlists.Any(p=>p.Id==playlist&&p.Entries.Any(e=>e.Id==entry.Id&&e.PresentationId==song.Id)))
   entry=null; // A smart service has no persisted entry to reassign.
  new SongOrderEditor(this,song,entry).Show();
 }
 // Everything about screens in one place: what is open, what is connected, and the saved setups.
 void OpenSavedScreen(DisplayProfile p){
  if(!p.Enabled)throw new InvalidOperationException("Enable the profile before opening");
  var screen=p.Device==""?null:ConnectedScreens.SingleOrDefault(s=>!s.Primary&&s.DeviceName==p.Device);
  if(p.Device!=""&&screen==null)throw new InvalidOperationException("Assigned monitor not available");
  if(screen!=null&&destinations.Values.Contains(screen.DeviceName))throw new InvalidOperationException("Monitor already assigned");
  var mask=p.Look==null?null:(Plane?)doc.Looks.FirstOrDefault(l=>l.Name==p.Look)?.For(p.Id);if(p.Look!=null&&mask==null)throw new InvalidOperationException("Missing look preset");
  OpenOutput(p.Stage,screen,mask,p);
 }
 void ScreensPanel(){
  var dock=new DockPanel{Margin=new Thickness(24,9,16,14)};var w=Sheet("Screens",dock,830,676);screensWindow=w;w.Closed+=(_,_)=>screensWindow=null;
  var status=new TextBlock{Foreground=Warn,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
  LiveRegions.Region(status,System.Windows.Automation.AutomationLiveSetting.Assertive);
  var foot=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(foot,Dock.Bottom);dock.Children.Add(foot);
  var close=Mini("Done",w.Close);close.Padding=new Thickness(22,5,22,5);close.MinHeight=34;close.BorderBrush=Ui.Edge;DockPanel.SetDock(close,Dock.Right);foot.Children.Add(close);foot.Children.Add(status);
  var list=new StackPanel{Margin=new Thickness(0,0,8,0)};
  var statusLine=new DockPanel{Margin=new Thickness(0,0,4,4)};
  var banner=new Border{Child=statusLine,Padding=new Thickness(14,11,12,8),Margin=new Thickness(0,0,8,10),CornerRadius=new CornerRadius(12),Background=Ui.Panel};
  DockPanel.SetDock(banner,Dock.Top);dock.Children.Add(banner);
  dock.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false});
  Button act(string label,Action run,string? tip=null)=>Mini(label,()=>{
   try{run();status.Text="";}catch(Exception e) when(e is InvalidOperationException or InvalidDataException or ArgumentException){status.Text=e.Message;return;}
   if(screensWindow==w)draw();
  },tip);
  void next(Action action){w.Close();action();}
  static string friendly(string device)=>T("Display")+" "+device.Replace(@"\\.\DISPLAY","");
  void heading(string name,params Button[] commands){
   var h=new DockPanel{Margin=new Thickness(0,list.Children.Count==0?0:17,0,8),MinHeight=26};
   var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(tools,Dock.Right);
   foreach(var b in commands){b.Margin=new Thickness(7,0,0,0);b.MinHeight=31;tools.Children.Add(b);}
   h.Children.Add(tools);
   var title=Ui.Words(name,17,Ui.Text,true);title.FontFamily=Ui.Display;
   AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
   h.Children.Add(title);list.Children.Add(h);
  }
  void row(string name,string detail,string state,Brush ink,params Button[] buttons){
   var line=new DockPanel{Margin=new Thickness(12,8,10,8)};
   var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(tools,Dock.Right);
   foreach(var b in buttons){
    b.Margin=new Thickness(0,0,5,0);b.MinHeight=31;b.Background=Brushes.Transparent;b.BorderBrush=Ui.Edge;
    tools.Children.Add(b);
   }
   line.Children.Add(tools);
   if(state.Length>0){
    var signal=SignalLabel(state,ink);
    DockPanel.SetDock(signal,Dock.Right);line.Children.Add(signal);
   }
   var icon=Ui.Glyph("\uE7F4",17,TextMuted);icon.Margin=new Thickness(2,0,14,0);
   DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);
   var words=new StackPanel{Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
   words.Children.Add(new TextBlock{Text=name,ToolTip=name,FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=TextMain,TextTrimming=TextTrimming.CharacterEllipsis});
   if(detail!="")words.Children.Add(new TextBlock{Text=detail,FontSize=12,TextWrapping=TextWrapping.Wrap,Foreground=TextMuted,Margin=new Thickness(0,2,0,0)});
   line.Children.Add(words);
   var shell=new Border{Child=line,Background=Ui.Panel,CornerRadius=new CornerRadius(9),Margin=new Thickness(0,0,0,5)};
   AutomationProperties.SetName(shell,name);
   AutomationProperties.SetItemStatus(shell,T(state));list.Children.Add(shell);
  }
  string previous="",seen="";
  void updateSignal(){
   var signal=DeskSignal();
   var detail=signal.Detail;
   if(outputs.Count>0)detail=string.Format(T("{0} open · {1} on displays · {2} local"),outputs.Count,destinations.Count,outputs.Count-destinations.Count);
   if(previous==signal.Label+detail)return;
   previous=signal.Label+detail;statusLine.Children.Clear();
   var mark=Ui.Glyph(signal.Icon,19,signal.Ink);mark.Margin=new Thickness(0,1,12,0);
   DockPanel.SetDock(mark,Dock.Left);statusLine.Children.Add(mark);
   var label=Ui.Words(signal.Label,16,signal.Ink,true);label.Margin=new Thickness(0,1,16,0);
   DockPanel.SetDock(label,Dock.Left);statusLine.Children.Add(label);
   var description=Ui.Words("",13,TextMuted);description.Text=detail;description.TextWrapping=TextWrapping.Wrap;
   statusLine.Children.Add(description);banner.ToolTip=signal.Detail;
   AutomationProperties.SetName(banner,signal.Label+". "+detail);
  }
  void draw(){
   seen=signature();updateSignal();var saved=doc.Displays??[];list.Children.Clear();
   if(outputs.Count>0){
    var listTools=new List<Button>();
    if(outputs.Count>1){bool all=outputs.Values.All(x=>x.Off);listTools.Add(act(all?"Turn every picture on":"Turn every picture off",()=>{foreach(var o in outputs.Keys.ToArray())if(outputs[o].Off==all)ToggleScreen(o);}));}
    heading("Open now",listTools.ToArray());
    foreach(var o in outputs.Keys.ToArray()){
     bool off=outputs[o].Off;var name=profileWindows.GetValueOrDefault(o)?.Name??o.Title;
     var detail=T(outputs[o].IsStage?"Stage":"Audience")+"   ·   "+
      (destinations.TryGetValue(o,out var device)?friendly(device):T("Window on this computer"));
     var picture=act(off?"Turn picture on":"Turn picture off",()=>ToggleScreen(o),off?"Restore the picture on this screen":"The screen stays black and keeps its signal");
     AutomationProperties.SetName(picture,T(off?"Turn picture on":"Turn picture off")+"    "+name);
     row(name,detail,off?"Picture off":destinations.ContainsKey(o)?"Display open":"Window open",off?Warn:Good,picture,act("Close",o.Close,"Close "+name));
    }
   }
   var screens=ConnectedScreens;
   heading("Connected screens",act("Refresh",()=>{}));
   if(verify)row("Rehearsal display","1920 × 1080","Operator screen",TextMuted);
   foreach(var s in screens){
    var size=$"{s.Bounds.Width} × {s.Bounds.Height}";var name=friendly(s.DeviceName);
    if(s.Primary)row(name,size,"Operator screen",TextMuted);
    else if(destinations.Values.Contains(s.DeviceName))row(name,size,"In use",Good);
    else row(name,size,"",TextMuted,act("Use for audience",()=>OpenOutput(false,s)),act("Use for stage",()=>OpenOutput(true,s)));
   }
   if(screens.Length<2)list.Children.Add(Note("Connect another display, choose Extend in Windows settings, then select Refresh."));
   var savedTools=new List<Button>();
   if(saved.Length==0)savedTools.Add(Primary(act("Set up screens…",()=>next(SetUpScreens))));
   else savedTools.Add(act("Set up screens…",()=>next(SetUpScreens)));
   savedTools.Add(act("Edit saved screens…",()=>next(OutputProfiles)));
   if(saved.Any(p=>p.Enabled&&p.Device!=""))savedTools.Add(Primary(act("Open all assigned…",()=>next(OpenAssignedOutputs))));
   heading("Saved screens",savedTools.ToArray());
   if(saved.Length==0)list.Children.Add(Note("Save a display assignment with its look, layout and margins."));
   foreach(var p in saved){
    bool open=profileWindows.Values.Any(x=>x.Id==p.Id);var role=T(p.Stage?"Stage":"Audience");
    var target=p.Device==""?T("Window"):friendly(p.Device);
    var layout=p.Stage?p.StageLayout??T("Follows the stage layout"):p.Look??T("Follows the live look");
    var detail=role+" ("+target+")    "+layout;
    if(open||!p.Enabled)row(p.Name,detail,open?"Open":"Disabled",open?Good:TextMuted);
    else{
     bool unavailable=p.Device!=""&&!screens.Any(s=>!s.Primary&&s.DeviceName==p.Device);
     bool inUse=p.Device!=""&&destinations.Values.Contains(p.Device,StringComparer.OrdinalIgnoreCase);
     var button=act("Open",()=>OpenSavedScreen(p),"Open "+p.Name);
     if(unavailable||inUse){
      button.IsEnabled=false;
      button.ToolTip=T(unavailable?"Assigned monitor not available":"Monitor already assigned");
     }
     row(p.Name,detail,unavailable?"Screen missing":inUse?"In use":"",unavailable||inUse?Warn:TextMuted,button);
    }
   }
   heading("Rehearse and check");var check=new WrapPanel();list.Children.Add(check);
   check.Children.Add(act("Audience window",()=>OpenOutput(false,null)));check.Children.Add(act("Stage window",()=>OpenOutput(true,null)));
   check.Children.Add(act("Test pattern",()=>{var s=new Surface(){TestPattern=true};var test=new Window{Title=T("Output test pattern"),Width=960,Height=600,Owner=this,Background=Base,Content=s};WindowFrame.Dress(test);test.Show();}));
   check.Children.Add(act("Multiview",ShowMultiview));check.Children.Add(act("Output dashboard",ShowOutputDashboard));check.Children.Add(act("NDI…",()=>next(NdiPanel)));
   list.Children.Add(Note("Disconnected outputs stay closed until you reopen them."));
  }
  // A disconnected display or a window closed from its caption can change
  // independently of this sheet. Rebuild only on an actual topology change.
  string signature()=>string.Join("|",outputs.Select(x=>$"{x.Key.GetHashCode()}:{x.Value.Off}"))+";"+
      string.Join("|",ConnectedScreens.Select(x=>$"{x.DeviceName}:{x.Bounds}:{x.Primary}"));
  var watch=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  watch.Tick+=(_,_)=>{
   if(!w.IsVisible)return;
   var key=signature();
   if(key!=seen){seen=key;draw();}else updateSignal();
  };
  w.Closed+=(_,_)=>watch.Stop();w.Loaded+=(_,_)=>watch.Start();
  draw();Present(w);
 }
}
