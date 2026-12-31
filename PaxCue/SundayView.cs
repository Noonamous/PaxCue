using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Sunday view: the same live screen with everything a volunteer does not need put away.
// The slides, keys and transport are the ones used in the full view, so nothing about the live program differs.
public partial class MainWindow{
 bool sundayView;
 readonly List<FrameworkElement> fullOnly=[];
 readonly List<Button> bigTransport=[];
 Border? sundayBar;
 FrameworkElement? sundaySide;
 Button? sundayScreens;
 TextBlock? sundayScreenText,blackLabel;
 double fullCardWidth;
 int fullCueView;
 readonly Surface sundayNext=new(){SnapsToDevicePixels=true};
 readonly TextBlock sundayTitle=Ui.Words("",28,Ui.Text,true);
 readonly TextBlock sundayNextHead=Ui.Words("Next",16,Ui.Sky,true);
 readonly TextBlock sundayNextName=Ui.Words("",13,Ui.Text,true);
 readonly Border sundayNextGroup=new(){CornerRadius=new CornerRadius(5),Padding=new Thickness(7,2,7,2),
  HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
 readonly TextBlock sundayNote=new(){TextWrapping=TextWrapping.Wrap,Foreground=TextMain,FontSize=15};
 readonly TextBlock sundayNoteHead=Heading("Note for this slide");
 Border sundayPicture=null!;
 readonly DockPanel sidebarPick=new(){Margin=new Thickness(8,0,4,6)};
 T FullOnly<T>(T e) where T:FrameworkElement{fullOnly.Add(e);return e;}

 void BuildSundayBar(DockPanel root){
  var bar=new DockPanel{Margin=new Thickness(18,5,16,10)};
  var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(tools,Dock.Right);bar.Children.Add(tools);
  tools.Children.Add(sundayCapture=SundayCaptureText());
  var locked=Icon("\uE72E",14,Ui.Sky);locked.Margin=new Thickness(12,0,7,0);
  tools.Children.Add(locked);tools.Children.Add(Ui.Words("Sunday view",14,Ui.Text,true));
  var screen=Icon("\uE7F4",15,Ui.Soft);screen.Margin=new Thickness(24,0,7,0);
  tools.Children.Add(screen);
  sundayScreenText=Small("",14);sundayScreenText.Margin=new Thickness(0,0,18,0);
  tools.Children.Add(sundayScreenText);LiveRegions.Region(sundayScreenText);
  sundayScreens=Btn("Turn on screens",TurnOnScreens);
  sundayScreens.MinHeight=36;sundayScreens.Padding=new Thickness(14,0,14,1);
  sundayScreens.Margin=new Thickness(0,0,8,0);sundayScreens.Background=Ui.Control;
  tools.Children.Add(sundayScreens);
  var full=Btn("Full view",()=>SetSundayView(false));
  full.MinHeight=36;full.FontSize=14;full.FontWeight=FontWeights.SemiBold;
  full.Margin=new Thickness(0);full.Padding=new Thickness(16,0,16,1);
  full.Background=Brushes.Transparent;full.BorderBrush=Ui.Edge;
  full.ToolTip=T("Bring back planning, editing and every other tool");
  tools.Children.Add(full);
  sundayTitle.FontFamily=Ui.Display;bar.Children.Add(sundayTitle);
  bar.SizeChanged+=(_,e)=>{sundayTitle.FontSize=e.NewSize.Width<1160?24:30;sundayNarrow=e.NewSize.Width<1160;FitSundayCapture();};
  sundayBar=new Border{Background=Ui.Ground,Child=bar,Visibility=Visibility.Collapsed};
  DockPanel.SetDock(sundayBar,Dock.Top);root.Children.Add(sundayBar);
 }
 FrameworkElement BuildSundaySide(){
  var panel=new StackPanel{Margin=new Thickness(12,8,12,14)};
  var nextHeader=new DockPanel{Margin=new Thickness(0,0,0,8)};
  nextHeader.Children.Add(sundayNextHead);
  sundayNextGroup.Child=sundayNextName;nextHeader.Children.Add(sundayNextGroup);panel.Children.Add(nextHeader);
  var host=PreviewBox();
  DesignPreview.Quality(sundayNext);
  AutomationProperties.SetName(sundayNext,T("Next slide preview"));host.Children.Add(sundayNext);
  sundayPicture=new Rounded(host,Brushes.Black,9){BorderThickness=new Thickness(0)};
  panel.Children.Add(sundayPicture);
  sundayNoteHead.FontSize=15;sundayNoteHead.Foreground=Ui.Soft;
  sundayNoteHead.Margin=new Thickness(0,16,0,5);
  panel.Children.Add(sundayNoteHead);panel.Children.Add(sundayNote);
  return sundaySide=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,Visibility=Visibility.Collapsed};
 }
 void SetSundayView(bool on){
  if(on==sundayView)return;
  if(activeEditorMode!=null)throw new InvalidOperationException(T("Save or cancel the open editor first."));
  if(on){
   CancelPendingWrites();ClearOrderLocation();ResetCueFind();
   fullCueView=viewTabs?.SelectedIndex??0;fullCardWidth=cardWidth;mediaBeforeSunday=mediaVisible;
   ShowPlaylistDetail();PickView(0);sundayView=true;
   if(mediaVisible)ToggleMedia();
   if(serviceFilter.Text.Length>0)serviceFilter.Text="";
   ClearChosen();if(previewSelect!=null)previewSelect.SelectedIndex=0;
   cardWidth=compact?210:236;
  }else{
   sundayView=false;cardWidth=fullCardWidth;
   PickView(fullCueView);
  }
  var full=on?Visibility.Collapsed:Visibility.Visible;
  foreach(var e in fullOnly)e.Visibility=full;
  sundayBar!.Visibility=sundaySide!.Visibility=sidebarPick.Visibility=on?Visibility.Visible:Visibility.Collapsed;
  ShowTransport();navRow!.Height=on?new GridLength(0):GridLength.Auto;navSplit!.Height=new GridLength(on?0:1);
  foreach(var e in songTools)e.Visibility=full;
  if(!on&&mediaBeforeSunday&&!mediaVisible)ToggleMedia();
  foreach(var b in bigTransport)b.Height=on?56:40;
  ResizeCards();sundayNext.Song=null;sundayNext.Behind=null;sundayNext.StopRenderingTimers();
  sidebarPick.Margin=new Thickness(12,on?8:0,on?12:4,8);
  Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
   int live=engine.Cursor;
   if(live>=0&&live<cueCards.Count)SeeCue((CueCard)cueCards[live]);
  }));
  SyncServiceFilter();SyncConsole(engine.State);
  sessionPrefs=sessionPrefs with{SundayView=on};StorePreferences();setList.Focus();
  if(startupIssue==null||IsLoaded)state.Text="";
 }
 void SyncSunday(Snapshot s,Occurrence? next){
  if(blackLabel!=null)blackLabel.Text=T(s.AudienceBlack?"End black":"Black");
  if(!sundayView)return;
  sundayTitle.Text=doc.Name;sundayTitle.ToolTip=doc.Name;
  if(next is {} upcoming){
   if(!ReferenceEquals(next,sundayNext.Song))sundayNext.Preview(upcoming.Cue,upcoming);
   sundayNextHead.Text=T("Next");sundayNextHead.Foreground=Ui.Sky;
   string name=CueName(upcoming);
   var group=ToneOr(upcoming.Color,"#4A4A50");
   sundayNextGroup.Background=group;sundayNextName.Foreground=CueInk(group);
   sundayNextName.Text=upcoming.Entry==s.Current?.Entry?name:upcoming.Title;
   sundayNextName.ToolTip=upcoming.Title+" · "+name;
   sundayNextGroup.Visibility=Visibility.Visible;AutomationProperties.SetName(sundayNextName,(string)sundayNextName.ToolTip);
   sundayPicture.Visibility=Visibility.Visible;
  }else{
   if(sundayNext.Song!=null){sundayNext.Song=null;sundayNext.Behind=null;sundayNext.StopRenderingTimers();}
   sundayNextHead.Text=T("End of service");sundayNextHead.Foreground=Ui.Soft;
   sundayNextName.Text="";sundayNextName.ToolTip=null;sundayNextGroup.Visibility=Visibility.Collapsed;
   AutomationProperties.SetName(sundayNextName,"");
   sundayPicture.Visibility=Visibility.Collapsed;
  }
  var note=s.Current?.Cue.Notes??"";sundayNote.Text=note;
  sundayNoteHead.Visibility=sundayNote.Visibility=string.IsNullOrWhiteSpace(note)?Visibility.Collapsed:Visibility.Visible;
  SyncSundayScreens();
 }
 DisplayProfile[] ServiceScreens=>(doc.Displays??[]).Where(p=>p.Enabled&&p.Device!="").ToArray();
 void SyncSundayScreens(){
  if(!sundayView||sundayScreens==null||sundayScreenText==null)return;
  var wanted=ServiceScreens;
  int on=wanted.Count(p=>profileWindows.Values.Any(x=>x.Id==p.Id));
  int off=outputs.Values.Count(o=>o.Off);
  sundayScreens.Visibility=on<wanted.Length?Visibility.Visible:Visibility.Collapsed;
  sundayScreenText.Text=off>0?T("A screen's picture is turned off"):
    wanted.Length==0?outputs.Count>0?$"{outputs.Count} {T("open")}":T("Screens are not set up"):
    on<wanted.Length?$"{on} {T("of")} {wanted.Length} {T("screens on")}":
    wanted.Length==1?T("Screen on"):$"{T("All")} {wanted.Length} {T("screens on")}";
  sundayScreenText.Foreground=off>0||on<wanted.Length?Warn:wanted.Length>0?Good:Ui.Soft;
 }
 // Opens each saved screen that is connected and still closed. One missing monitor does not hold back the others.
 void TurnOnScreens()=>TurnOnScreens(ServiceScreens);
 void TurnOnScreens(DisplayProfile[] from){
  var wanted=from.Where(p=>!profileWindows.Values.Any(x=>x.Id==p.Id)).ToArray();if(wanted.Length==0)throw new InvalidOperationException("Every saved screen is already on.");var problems=new List<string>();int opened=0;
  foreach(var p in wanted)try{if(!ConnectedScreens.Any(s=>!s.Primary&&string.Equals(s.DeviceName,p.Device,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("is not connected");OpenSavedScreen(p);opened++;}catch(InvalidOperationException e){problems.Add(p.Name+(e.Message=="is not connected"?" is not connected":": "+e.Message));}
  SyncSundayScreens();setList.Focus();if(problems.Count>0)throw new InvalidOperationException(string.Join(". ",problems)+". Check its cable and power, then try again.");state.Text=opened==1?"The screen is on.":$"{opened} screens are on.";
 }
}
