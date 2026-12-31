using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
namespace PresenterStudio;
/// <summary>
/// WPF does not announce a live region by itself: marking one only says how urgent it is,
/// and the program has to raise the change. Text given to Region is announced whenever it
/// is replaced, including text set long after the window opened.
/// </summary>
static class LiveRegions{
 internal static int Raised{get;private set;}
 static readonly DependencyProperty HeardProperty=DependencyProperty.RegisterAttached("Heard",typeof(string),typeof(LiveRegions),new PropertyMetadata("",(d,e)=>{if(Still((string?)e.NewValue)!=Still((string?)e.OldValue))Say((TextBlock)d,(string?)e.NewValue);}));
 // A measured rate moves all the time. What stands before it is news, and so is that nothing arrives any more.
 static string? Still(string? words){
  int at=words!=null&&words.EndsWith(" fps",StringComparison.Ordinal)&&!words.EndsWith(" 0 fps",StringComparison.Ordinal)?words.LastIndexOf("    ",StringComparison.Ordinal):-1;
  return at<0?words:words![..at];
 }
 internal static void Region(DependencyObject part,AutomationLiveSetting urgency=AutomationLiveSetting.Polite){
  AutomationProperties.SetLiveSetting(part,urgency);
  if(part is TextBlock)BindingOperations.SetBinding(part,HeardProperty,new Binding(nameof(TextBlock.Text)){RelativeSource=RelativeSource.Self,Mode=BindingMode.OneWay});
 }
 static void Say(TextBlock part,string? words){
  if(string.IsNullOrWhiteSpace(words)||!part.IsLoaded)return;Raised++;
#if !MAC
  if(AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))UIElementAutomationPeer.CreatePeerForElement(part)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
#endif
 }
}
