#if !MAC
using Studio.Core;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace PresenterStudio;

public partial class MainWindow{
 // Keep the route that was actually closed, even if the draft later changes.
 // A newly connected monitor or a windowed preview is not a reopened route.
 readonly record struct LostRoute(string Device,bool Stage,Guid? Profile);
 readonly Dictionary<LostRoute,string> displayLosses=new();
 sealed record LostOutput(LostScreen Screen,bool Stage,Plane? Mask,DisplayProfile? Profile,bool OwnStage,Scene? StageScene);
 readonly Dictionary<LostRoute,LostOutput> lostOutputs=new();
 readonly Dictionary<Window,string> routeHardware=new();
 Button lossReopenButton=null!;
 // Verification supplies virtual screens and records what would open.
 Func<LostScreen[]> presentScreens=()=>System.Windows.Forms.Screen.AllScreens.Select(s=>new LostScreen(DescribeMonitor(s),SystemDesk.MonitorHardware(s.DeviceName))).ToArray();
 Action<LostOutput>? reopenOutput;
 readonly Border lossStrip=new(){Visibility=Visibility.Collapsed,Background=Tone("#352B19"),Padding=new Thickness(9,4,10,4)};
 readonly TextBlock lossHeading=Small("",13,Warn),lossNames=Small("",13,TextMain);
 Button lossReviewButton=null!;
 Window? lossReview;
 bool reopenCheckQueued;

 FrameworkElement WithDisplayLossNotice(Border footer){
  var stack=new StackPanel();stack.Children.Add(lossStrip);stack.Children.Add(footer);
  var row=new DockPanel();lossStrip.Child=row;
  lossReviewButton=Btn("Review screens",ReviewDisplayLosses);
  lossReviewButton.Margin=new Thickness(10,0,0,0);lossReviewButton.Padding=new Thickness(12,3,12,3);
  lossReviewButton.MinHeight=28;lossReviewButton.BorderBrush=Warn;
  AutomationProperties.SetName(lossReviewButton,T("Review screens"));
  lossReopenButton=Btn("Reopen",ReopenLostOutputs);lossReopenButton.Margin=new Thickness(10,0,0,0);lossReopenButton.Padding=new Thickness(12,3,12,3);
  lossReopenButton.MinHeight=28;lossReopenButton.Visibility=Visibility.Collapsed;Primary(lossReopenButton);
  DockPanel.SetDock(lossReviewButton,Dock.Right);row.Children.Add(lossReviewButton);DockPanel.SetDock(lossReopenButton,Dock.Right);row.Children.Add(lossReopenButton);
  var icon=Icon("\uE7BA",15,Warn);icon.Margin=new Thickness(0,0,7,0);
  row.Children.Add(icon);lossHeading.FontWeight=FontWeights.SemiBold;lossHeading.Margin=new Thickness(0,0,12,0);
  row.Children.Add(lossHeading);row.Children.Add(lossNames);
  AutomationProperties.SetLiveSetting(lossNames,AutomationLiveSetting.Assertive);
  // A full-screen editor reserves the transport and status heights when it
  // opens. Keep both rows reachable if a display closes during an edit.
  stack.SizeChanged+=(_,e)=>{
   if(!e.HeightChanged||activeEditorMode is not Grid mode||transportBar==null)return;
   var m=mode.Margin;mode.Margin=new Thickness(m.Left,m.Top,m.Right,transportBar.ActualHeight+e.NewSize.Height);
  };
  return stack;
 }
 LostRoute RouteKey(Window w){
  var route=physicalRoutes[w];
  return new(route.Monitor.Device.ToUpperInvariant(),route.Stage,profileWindows.GetValueOrDefault(w)?.Id);
 }
 void RememberClosedDisplay(Window w){
  var key=RouteKey(w);var route=physicalRoutes[w];
  lostOutputs[key]=new(new(route.Monitor,routeHardware.GetValueOrDefault(w,"")),route.Stage,masks.GetValueOrDefault(w),profileWindows.GetValueOrDefault(w),frozenStageScenes.ContainsKey(w),frozenStageScenes.GetValueOrDefault(w));
  const string prefix=@"\\.\DISPLAY";
  var destination=key.Device.StartsWith(prefix,StringComparison.Ordinal)?T("Display")+" "+key.Device[prefix.Length..]:key.Device;
  var name=profileWindows.GetValueOrDefault(w)?.Name?.Replace('\n',' ').Replace('\r',' ').Trim();
  var role=T(key.Stage?"Stage":"Audience");
  displayLosses[key]=string.IsNullOrWhiteSpace(name)||string.Equals(role,name,StringComparison.OrdinalIgnoreCase)
   ?role+" ("+destination+")":name+" ("+role+", "+destination+")";
 }
 void ShowDisplayLosses(){
  // Never let an old acknowledgment dismiss a newer list of closed outputs.
  lossReview?.Close();
  foreach(var gone in lostOutputs.Keys.Except(displayLosses.Keys).ToArray())lostOutputs.Remove(gone);
  if(displayLosses.Count==0){lossStrip.Visibility=Visibility.Collapsed;return;}
  lossHeading.Text=T("Outputs closed")+" ("+displayLosses.Count+")";
  lossNames.Text=string.Join("      ",displayLosses.Values);
  var detail=lossHeading.Text+"\n"+string.Join("\n",displayLosses.Values)+"\n"+T("Confirm the destinations before reopening these screens.");
  lossStrip.ToolTip=detail;AutomationProperties.SetName(lossNames,detail);
  AutomationProperties.SetHelpText(lossReviewButton,detail);
  lossStrip.Visibility=Visibility.Visible;SyncReturnedDisplays();
  if(lossNames.IsLoaded&&AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
   UIElementAutomationPeer.CreatePeerForElement(lossNames)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
 }
 LostOutput[] ReturnedOutputs(){
  var losses=lostOutputs.Where(p=>displayLosses.ContainsKey(p.Key)).Select(p=>p.Value).ToArray();if(losses.Length==0)return [];
  LostScreen[] present;try{present=presentScreens();}catch(System.ComponentModel.Win32Exception){return [];}
  return losses.Where(l=>OutputTopology.Returned(l.Screen,present,destinations.Values)).GroupBy(l=>l.Screen.Monitor.Device,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).Select(g=>g.Single()).ToArray();
 }
 void SyncReturnedDisplays(){
  var back=ReturnedOutputs();lossReopenButton.Visibility=back.Length>0?Visibility.Visible:Visibility.Collapsed;if(back.Length==0)return;
  var names=string.Join(", ",back.Select(b=>displayLosses.GetValueOrDefault(lostOutputs.First(p=>ReferenceEquals(p.Value,b)).Key,"")));
  var help=T("The same monitor is back in the same place. Reopen with the settings it had:")+" "+names;lossReopenButton.ToolTip=help;AutomationProperties.SetName(lossReopenButton,T("Reopen")+" "+names);
 }
 // One deliberate press. Nothing opens because a cable was plugged in, and a different
 // monitor, a moved one or a changed size still goes through Open and close screens.
 void ReopenLostOutputs(){
  var back=ReturnedOutputs();if(back.Length==0){SyncReturnedDisplays();throw new InvalidOperationException(T("The monitor is not back as it was. Use Review screens."));}
  var problems=new List<string>();
  foreach(var lost in back)try{
   if(reopenOutput!=null){reopenOutput(lost);continue;}
   var screen=ConnectedScreens.Single(s=>!s.Primary&&string.Equals(s.DeviceName,lost.Screen.Monitor.Device,StringComparison.OrdinalIgnoreCase));
   OpenOutput(lost.Stage,screen,lost.Mask,lost.Profile);var w=physicalRoutes.Single(r=>string.Equals(r.Value.Monitor.Device,screen.DeviceName,StringComparison.OrdinalIgnoreCase)).Key;
   // Keep what this output was showing, not what the draft says now.
   if(lost.Profile!=null)profileWindows[w]=lost.Profile;if(lost.OwnStage)frozenStageScenes[w]=lost.StageScene;Draw();
  }catch(Exception e) when(e is InvalidOperationException or ArgumentException){problems.Add(e.Message);}
  CheckReopenedDisplays();SyncReturnedDisplays();state.Text=problems.Count>0?string.Join(" ",problems):T("Outputs reopened. Check the picture on each screen.");state.Foreground=problems.Count>0?Warn:TextMain;
 }
 void CheckReopenedDisplays(){
  if(displayLosses.Count==0||reopenCheckQueued||physicalRoutes.Count==0)return;
  bool reopened(Window w)=>w.IsVisible&&(verify||w.Opacity>0)&&displayLosses.ContainsKey(RouteKey(w));
  if(!physicalRoutes.Keys.Any(reopened))return;
  // An open-all command can still roll back in the same dispatcher turn.
  // Observe the completed operation. Do not open or modify any windows here.
  reopenCheckQueued=true;
  Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
   reopenCheckQueued=false;
   bool changed=false;
   foreach(var w in physicalRoutes.Keys)if(reopened(w))changed|=displayLosses.Remove(RouteKey(w));
   if(changed)ShowDisplayLosses();
  }));
 }
 void ReviewDisplayLosses(){
  if(displayLosses.Count==0)return;
  if(lossReview!=null){lossReview.Activate();return;}
  var body=new DockPanel{Margin=new Thickness(18)};
  var review=Sheet("Review screens",body,680,345);review.MinHeight=265;
  lossReview=review;review.Closed+=(_,_)=>lossReview=null;
  var intro=new StackPanel();DockPanel.SetDock(intro,Dock.Top);body.Children.Add(intro);
  var heading=Label("Display configuration changed",17);heading.Foreground=Warn;intro.Children.Add(heading);
  intro.Children.Add(Note("Confirm the destinations before reopening these screens."));
  intro.Children.Add(Note("Choose “Mark reviewed” to hide this warning without changing any output."));
  var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(actions,Dock.Bottom);body.Children.Add(actions);
  if(!sundayView&&MayEdit&&activeEditorMode==null)actions.Children.Add(Mini("Open and close screens…",()=>{
   if(!ReferenceEquals(review,lossReview))return;
   review.Close();if(sundayView||!MayEdit||activeEditorMode!=null)return;
   if(screensWindow!=null)screensWindow.Activate();else ScreensPanel();
  }));
  else intro.Children.Add(Note("Use the Screens menu in Full view after leaving the editor."));
  actions.Children.Add(Mini("Keep warning",review.Close));
  actions.Children.Add(Mini("Mark reviewed",()=>{
   if(!ReferenceEquals(review,lossReview))return;
   displayLosses.Clear();ShowDisplayLosses();
  }));
  var rows=new StackPanel();
  foreach(var text in displayLosses.Values)
   rows.Children.Add(new TextBlock{Text=text,FontSize=14,Foreground=TextMain,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,10,5)});
  body.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  if(verify){review.ShowActivated=false;review.Opacity=0;}
  review.Show();
 }
}
#endif
