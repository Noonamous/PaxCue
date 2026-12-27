#if !MAC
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
  DockPanel.SetDock(lossReviewButton,Dock.Right);row.Children.Add(lossReviewButton);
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
  var key=RouteKey(w);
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
  if(displayLosses.Count==0){lossStrip.Visibility=Visibility.Collapsed;return;}
  lossHeading.Text=T("Outputs closed")+" ("+displayLosses.Count+")";
  lossNames.Text=string.Join("      ",displayLosses.Values);
  var detail=lossHeading.Text+"\n"+string.Join("\n",displayLosses.Values)+"\n"+T("Confirm the destinations before reopening these screens.");
  lossStrip.ToolTip=detail;AutomationProperties.SetName(lossNames,detail);
  AutomationProperties.SetHelpText(lossReviewButton,detail);
  lossStrip.Visibility=Visibility.Visible;
  if(lossNames.IsLoaded&&AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
   UIElementAutomationPeer.CreatePeerForElement(lossNames)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
