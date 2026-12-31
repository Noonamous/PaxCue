using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
// Sunday view: the same live screen with everything a volunteer does not need put away.
// The slides, keys and transport are the ones used in the full view, so nothing about the live program differs.
public partial class MainWindow{
 bool sundayView;readonly List<FrameworkElement> fullOnly=[];readonly List<Button> bigTransport=[];Border? sundayBar;FrameworkElement? sundaySide;Button? sundayScreens;TextBlock? sundayScreenText,blackLabel;double fullCardWidth;
 readonly Surface sundayNext=new();readonly TextBlock sundayNote=new(){TextWrapping=TextWrapping.Wrap,Foreground=TextMain,FontSize=14},sundayNoteHead=Heading("Note for this slide");
 readonly DockPanel sidebarPick=new(){Margin=new Thickness(8,0,4,6)};
 T FullOnly<T>(T e) where T:FrameworkElement{fullOnly.Add(e);return e;}
 void BuildSundayBar(DockPanel root){
  var dock=new DockPanel{Margin=new Thickness(12,8,8,8)};var right=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(right,Dock.Right);dock.Children.Add(right);
  right.Children.Add(sundayCapture=SundayCaptureText());FitSundayCapture();
  sundayScreenText=Small("",13);sundayScreenText.Margin=new Thickness(0,0,12,0);right.Children.Add(sundayScreenText);sundayScreens=Btn("Turn on screens",TurnOnScreens);sundayScreens.MinHeight=36;sundayScreens.Margin=new Thickness(0,0,8,0);right.Children.Add(sundayScreens);
  var full=Btn("Full view",()=>SetSundayView(false));full.MinHeight=36;full.Margin=new Thickness(0);full.ToolTip="Bring back planning, editing and every other tool";right.Children.Add(full);
  dock.Children.Add(new TextBlock{Text=T("Sunday view"),FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center});sundayBar=Bar(dock);sundayBar.Visibility=Visibility.Collapsed;DockPanel.SetDock(sundayBar,Dock.Top);root.Children.Add(sundayBar);
 }
 FrameworkElement BuildSundaySide(){
  var p=new StackPanel{Margin=new Thickness(8,10,8,12)};p.Children.Add(Heading("Next"));var host=PreviewBox();AutomationProperties.SetName(sundayNext,"Next slide preview");host.Children.Add(sundayNext);p.Children.Add(host);p.Children.Add(sundayNoteHead);p.Children.Add(sundayNote);
  return sundaySide=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Visibility=Visibility.Collapsed};
 }
 void SetSundayView(bool on){
  if(on==sundayView)return;if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the open editor first.");
  if(on){CancelPendingWrites();ClearOrderLocation();ResetCueFind();ShowPlaylistDetail();PickView(0);mediaBeforeSunday=mediaVisible;sundayView=true;if(mediaVisible)ToggleMedia();if(serviceFilter.Text.Length>0)serviceFilter.Text="";ClearChosen();if(previewSelect!=null)previewSelect.SelectedIndex=0;fullCardWidth=cardWidth;cardWidth=compact?210:236;}else cardWidth=fullCardWidth;
  sundayView=on;foreach(var e in fullOnly)e.Visibility=on?Visibility.Collapsed:Visibility.Visible;sundayBar!.Visibility=sundaySide!.Visibility=sidebarPick.Visibility=on?Visibility.Visible:Visibility.Collapsed;ShowTransport();navRow!.Height=on?new GridLength(0):GridLength.Auto;navSplit!.Height=new GridLength(on?0:1);foreach(var e in songTools)e.Visibility=on?Visibility.Collapsed:Visibility.Visible;if(!on&&mediaBeforeSunday&&!mediaVisible)ToggleMedia();foreach(var b in bigTransport)b.Height=on?56:40;
  ResizeCards();sundayNext.Song=null;sidebarPick.Margin=new Thickness(8,on?8:0,on?8:4,6);Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{int live=engine.Cursor;if(live>=0&&live<cueCards.Count)cueCards[live].BringIntoView(new Rect(0,-30,Math.Max(1,cueCards[live].ActualWidth),CardHeight*1.9));}));SyncServiceFilter();SyncConsole(engine.State);sessionPrefs=sessionPrefs with{SundayView=on};StorePreferences();setList.Focus();
  if(startupIssue==null||IsLoaded)state.Text="";
 }
 void SyncSunday(Snapshot s,Occurrence? next){
  if(blackLabel!=null)blackLabel.Text=T(s.AudienceBlack?"End black":"Black");if(!sundayView)return;
  var cue=next?.Cue;if(!ReferenceEquals(next,sundayNext.Song)||cue==null){if(cue!=null)sundayNext.Preview(cue,next);else{sundayNext.Song=null;sundayNext.Behind=null;sundayNext.Preview(new Scene("End",[],"#000000"));}}
  var note=s.Current?.Cue.Notes??"";sundayNote.Text=note;sundayNoteHead.Visibility=sundayNote.Visibility=string.IsNullOrWhiteSpace(note)?Visibility.Collapsed:Visibility.Visible;SyncSundayScreens();
 }
 DisplayProfile[] ServiceScreens=>(doc.Displays??[]).Where(p=>p.Enabled&&p.Device!="").ToArray();
 void SyncSundayScreens(){
  if(!sundayView||sundayScreens==null||sundayScreenText==null)return;var wanted=ServiceScreens;int on=wanted.Count(p=>profileWindows.Values.Any(x=>x.Id==p.Id));int off=outputs.Values.Count(o=>o.Off);
  sundayScreens.Visibility=on<wanted.Length?Visibility.Visible:Visibility.Collapsed;sundayScreenText.Text=wanted.Length==0?outputs.Count>0?$"{outputs.Count} open":"Screens are not set up":off>0?"A screen's picture is turned off":on<wanted.Length?$"{on} of {wanted.Length} screens on":wanted.Length==1?"Screen on":$"All {wanted.Length} screens on";
  sundayScreenText.Foreground=wanted.Length>0&&on==wanted.Length&&off==0?Good:Warn;
 }
 // Opens each saved screen that is connected and still closed. One missing monitor does not hold back the others.
 void TurnOnScreens()=>TurnOnScreens(ServiceScreens);
 void TurnOnScreens(DisplayProfile[] from){
  var wanted=from.Where(p=>!profileWindows.Values.Any(x=>x.Id==p.Id)).ToArray();if(wanted.Length==0)throw new InvalidOperationException("Every saved screen is already on.");var problems=new List<string>();int opened=0;
  foreach(var p in wanted)try{if(!ConnectedScreens.Any(s=>!s.Primary&&string.Equals(s.DeviceName,p.Device,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("is not connected");OpenSavedScreen(p);opened++;}catch(InvalidOperationException e){problems.Add(p.Name+(e.Message=="is not connected"?" is not connected":": "+e.Message));}
  SyncSundayScreens();setList.Focus();if(problems.Count>0)throw new InvalidOperationException(string.Join(". ",problems)+". Check its cable and power, then try again.");state.Text=opened==1?"The screen is on.":$"{opened} screens are on.";
 }
}
