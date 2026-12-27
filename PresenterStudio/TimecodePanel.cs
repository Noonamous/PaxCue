using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// Sends the running timeline, or a clock started here, as MIDI timecode so lighting and video can follow the service.
public partial class MainWindow{
 MtcSender? timecode;MidiOutput? timecodePort;string timecodeStatus="Not sending timecode";
 void StopTimecode(){timecode?.Dispose();timecode=null;timecodePort?.Dispose();timecodePort=null;timecodeStatus="Not sending timecode";}
 void StartTimecode(string port,int rate,bool timeline,double start){
  StopTimecode();var p=new MidiOutput(port);timecodePort=p;var clock=System.Diagnostics.Stopwatch.StartNew();
  timecode=new MtcSender(timeline?()=>runner is {Phase:RunPhase.Running} r?r.Position:null:()=>start+clock.Elapsed.TotalSeconds,rate,p.Send);timecodeStatus="Sending to "+port+(timeline?" while a timeline runs":"");
 }
 void TimecodePanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Send timecode",panel,560,430);
  var ports=verify?Array.Empty<string>():MidiOutput.Devices().Select(d=>d.Name).ToArray();
  var port=new ComboBox{ItemsSource=ports,SelectedIndex=ports.Length>0?0:-1,IsEnabled=ports.Length>0};
  var rate=new ComboBox{ItemsSource=new[]{"24","25","30"},SelectedIndex=2};
  var source=new ComboBox{ItemsSource=new[]{T("The running timeline"),T("A clock that starts now")},SelectedIndex=0};
  var start=new TextBox{Text="0",IsEnabled=false};source.SelectionChanged+=(_,_)=>start.IsEnabled=source.SelectedIndex==1;
  panel.Children.Add(ProductionPair("MIDI output",port,"Frames per second",rate,164));
  panel.Children.Add(ProductionPair("Follow",source,"Clock starts at (seconds)",start,164));
  var status=ProductionStatus(timecodeStatus);panel.Children.Add(status);
  if(ports.Length==0)status.Text=T("No MIDI output found. Connect one and reopen this window.");
  var stop=ProductionButton("Stop",status,()=>{StopTimecode();status.Text=T(timecodeStatus);});
  stop.IsEnabled=timecode!=null;stop.Click+=(_,_)=>stop.IsEnabled=timecode!=null;
  var go=Primary(ProductionButton("Start sending",status,()=>{
   double at=0;
   if(start.IsEnabled&&(!double.TryParse(start.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out at)||!double.IsFinite(at)||at<0||at>86399)){
    start.Focus();start.SelectAll();throw new System.IO.InvalidDataException("Enter 0 to 86399 seconds.");
   }
   StartTimecode((string)port.SelectedItem,rate.SelectedIndex switch{0=>0,1=>1,_=>3},source.SelectedIndex==0,at);
   status.Text=timecodeStatus;stop.IsEnabled=timecode!=null;
  }));
  go.IsEnabled=ports.Length>0;panel.Children.Add(ProductionActions(go,stop,Mini("Close",w.Close)));
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("timecode.png",w);w.Close();}else w.ShowDialog();
 }
}
