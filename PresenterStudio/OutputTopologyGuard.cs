using System.Windows;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
public partial class MainWindow{
 readonly Dictionary<Window,(MonitorIdentity Monitor,bool Stage)> physicalRoutes=new();
 static MonitorIdentity DescribeMonitor(Forms.Screen screen)=>new(screen.DeviceName,screen.Primary,new(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height));
 // Verification explicitly supplies virtual topology. Never enumerate or open room screens.
 Forms.Screen[] ConnectedScreens=>verify?Array.Empty<Forms.Screen>():Forms.Screen.AllScreens;
 static MonitorIdentity[] CurrentMonitors()=>Forms.Screen.AllScreens.Select(DescribeMonitor).ToArray();
 static RoutePlacement? ObservePlacement(Window window)=>SystemDesk.Placement(window);
 // A pre-change notification is best-effort: Windows may already be moving windows.
 // Close stage outputs proactively, never automatically open or reposition them.
 void DisplayChanging(object? sender,EventArgs e)=>Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(()=>{
  var stage=physicalRoutes.Where(p=>p.Value.Stage).Select(p=>p.Key).ToArray();if(stage.Length==0)return;
  CloseUnsafeDisplays(stage);
 }));
 void CloseUnverifiedDisplays()=>CloseUnsafeDisplays(physicalRoutes.Keys.ToArray());
 void HandleTopologyChange(MonitorIdentity[] topology,Func<Window,RoutePlacement?> observe){
  var affected=physicalRoutes.Where(p=>!OutputTopology.CanRetain(p.Value.Monitor,p.Value.Stage,topology,observe(p.Key),physicalRoutes.Count(other=>string.Equals(other.Value.Monitor.Device,p.Value.Monitor.Device,StringComparison.OrdinalIgnoreCase)))).Select(p=>p.Key).ToArray();
  if(affected.Length==0)return;
  CloseUnsafeDisplays(affected);
 }
 void CloseUnsafeDisplays(Window[] affected){
  StopAutomation();deviceRouter.Disarm();
  // Blank every unsafe window before any removal redraws the live desk.
  foreach(var window in affected)window.Opacity=0;
#if !MAC
  // The Closed handler removes the frozen profile and monitor identity.
  foreach(var window in affected)RememberClosedDisplay(window);
#endif
  foreach(var window in affected)window.Close();
#if !MAC
  if(affected.Length!=0)ShowDisplayLosses();
#else
  if(affected.Length!=0)state.Text=$"Display configuration changed. {affected.Length} output(s) closed. Confirm the destination before reopening.";
#endif
 }
}
