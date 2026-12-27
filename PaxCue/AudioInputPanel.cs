using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly AudioInputBus audioInput=new();
 bool audioInputArmed;
 bool InputAudioAvailable=>audioInputArmed&&audioInput.Running&&audioInput.Ready;
 void StopAudioInput(){
  // An approval for one input must never transfer to a different device.
  if(cueStream?.Input==true){cueStream=null;pendingStream=0;}
  audioInputArmed=false;audioInput.Stop();
 }
 bool CapturingInput=>recordingInputFeed!=null||streamInputFeed!=null;
 bool CaptureProtected=>audioInputArmed||CapturingInput||cueStream?.Input==true;
 sealed class AudioPreviewSession(MainWindow host){
  int generation=host.audioInput.Generation;
  bool owned;
  bool Current=>generation==host.audioInput.Generation;
  public bool CanPreview=>!host.CaptureProtected&&(Current||!host.audioInput.Running);
  public bool CanStop=>Current&&(host.CaptureProtected||host.audioInput.Running);
  public bool CanKeep=>Current&&!host.CaptureProtected&&host.audioInput.Ready&&host.audioInput.Running;
  public string Notice=>T(host.CapturingInput?"Stopping this input will interrupt capture. End the recording or stream before changing inputs.":
   host.CaptureProtected?"Stop the enabled input before starting another preview or meter test.":"Stop the other audio preview before starting this one.");
  public void Preview(Action start){
   if(!CanPreview)throw new InvalidOperationException(Notice);
   host.StopAudioInput();start();
   generation=host.audioInput.Generation;owned=true;
  }
  public void Keep(){
   if(!CanKeep)throw new InvalidOperationException(T("Preview a ready input first."));
   host.audioInputArmed=true;
  }
  public void Stop(){if(CanStop)host.StopAudioInput();}
  public void Close(){if(owned&&Current&&!host.CaptureProtected)host.StopAudioInput();}
 }
 void AudioInputPanel(){
  string? ffmpeg=AudioInputBus.Tool();
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Local audio input and capture bus",panel,650,586);
  bool chooseTool(){
   if(ffmpeg!=null)return true;
   var pick=new OpenFileDialog{Filter="Standalone FFmpeg|"+ExternalTool.FileName("ffmpeg")};
   if(pick.ShowDialog(w)!=true)return false;
   ffmpeg=pick.FileName;return true;
  }
  var session=new AudioPreviewSession(this);
  var device=ProductionField(new ComboBox{ItemTemplate=NamedTemplate("Name")},"Input device");
  var feedback=ProductionStatus("",Warn);
  var find=ProductionField(new Button{Content=T("Find audio devices")},"Find audio devices");
  find.Click+=async(_,_)=>{
   if(!chooseTool())return;
   find.IsEnabled=false;feedback.Text="";feedback.Foreground=Warn;
   try{
    device.ItemsSource=await AudioInputBus.EnumerateAsync(ffmpeg!);device.SelectedIndex=device.Items.Count>0?0:-1;
    if(device.Items.Count==0)feedback.Text=T("No audio inputs found.");
   }catch{feedback.Text=T("Audio device enumeration unavailable");}
   finally{find.IsEnabled=true;}
  };
  panel.Children.Add(Label("Input device"));panel.Children.Add(ProductionLine(device,find));
  var guidance=ProductionStatus();panel.Children.Add(guidance);
  var status=ProductionStatus(audioInput.Status);panel.Children.Add(status);
  var left=new ProgressBar{Minimum=0,Maximum=32768,Height=12};var right=new ProgressBar{Minimum=0,Maximum=32768,Height=12};
  panel.Children.Add(ProductionPair("Input peak Left",left,"Input peak Right",right));
  var preview=ProductionButton("Start selected preview",feedback,()=>{
   if(!session.CanPreview)throw new InvalidOperationException(session.Notice);
   if(device.SelectedItem is not CaptureAudioDevice selected)throw new InvalidOperationException("Select an input device first.");
   if(!chooseTool())return;
   if(MessageBox.Show(w,"Open the selected audio input? PCM will be read for metering, not sent to speakers or saved. Starting replaces the previous preview.","Explicit audio input activation",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   session.Preview(()=>audioInput.Start(ffmpeg!,selected));
  });
  var synthetic=ProductionButton("Synthetic meter test",feedback,()=>{
   if(!session.CanPreview)throw new InvalidOperationException(session.Notice);
   if(chooseTool())session.Preview(()=>audioInput.Start(ffmpeg!,null,true));
  });
  var stop=ProductionButton("Stop input",feedback,()=>{
   if(!session.CanStop)return;
   if(CapturingInput&&MessageBox.Show(w,T("Stopping this input will interrupt capture. Stop it now?"),T("Stop input"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   session.Stop();
  });
  panel.Children.Add(ProductionActions(preview,synthetic,stop));
  var keep=Primary(ProductionButton("Keep enabled for capture",feedback,session.Keep));
  var amount=Ui.Words(audioInput.Gain.ToString("P0"),13,TextMain,true);amount.Width=60;amount.TextAlignment=TextAlignment.Right;
  panel.Children.Add(Label("Capture gain"));
  var gain=ProductionField(new Slider{Minimum=0,Maximum=2,Value=audioInput.Gain},"Capture gain","Capture gain (independent of audience playback)");
  var level=new DockPanel{Margin=new Thickness(0,4,0,7)};DockPanel.SetDock(amount,Dock.Right);level.Children.Add(amount);level.Children.Add(gain);
  panel.Children.Add(level);gain.ValueChanged+=(_,_)=>{audioInput.Gain=gain.Value;amount.Text=gain.Value.ToString("P0");};
  var mute=new CheckBox{Content=T("Keep input muted. Slides cannot unmute it."),IsChecked=audioInput.OperatorMuted,Foreground=TextMain};
  panel.Children.Add(mute);
  mute.Checked+=(_,_)=>audioInput.Muted=true;
  mute.Unchecked+=(_,_)=>audioInput.Muted=false;
  panel.Children.Add(feedback);panel.Children.Add(ProductionActions(keep,Mini("Close",w.Close)));
  void draw(){
   left.Value=audioInput.PeakLeft;right.Value=audioInput.PeakRight;
   mute.IsChecked=audioInput.OperatorMuted;
   bool running=audioInput.Running;
   synthetic.IsEnabled=session.CanPreview;
   preview.IsEnabled=synthetic.IsEnabled&&device.SelectedItem is CaptureAudioDevice;
   stop.IsEnabled=session.CanStop;keep.IsEnabled=session.CanKeep;
   guidance.Text=synthetic.IsEnabled?T("Preview is silent. Choose this input separately for each recording or stream."):session.Notice;
   guidance.Foreground=synthetic.IsEnabled?TextMuted:Warn;
   string message=audioInput.Status;
   if(running)message+="    "+T(audioInputArmed?"Enabled for capture":"Preview only");
   if(audioInput.Muted&&!audioInput.OperatorMuted)message+="    "+T("Muted by slide");
   if(status.Text!=message)status.Text=message;
  }
  device.SelectionChanged+=(_,_)=>draw();
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  poll.Tick+=(_,_)=>draw();draw();poll.Start();
  w.Closed+=(_,_)=>{poll.Stop();session.Close();};w.ShowDialog();
 }
 byte[] CaptureMix(byte[] app,PcmFanout.Feed? feed,int count){
  if(feed==null)return app;if(!audioInput.Running||!feed.Active)throw new IOException("Selected local audio input disconnected");
  return PcmMix.Combine(app,feed.Pull(count),audioInput.Gain,audioInput.Muted);
 }
}
