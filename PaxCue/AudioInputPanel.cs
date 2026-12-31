using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly AudioInputBus audioInput=new(){Paced=true};
 bool audioInputArmed;
 bool InputAudioAvailable=>audioInputArmed&&audioInput.Running&&audioInput.Ready;
 void StopAudioInput(){
  // An approval for one input must never transfer to a different device.
  if(cueStream?.Input==true){cueStream=null;pendingStream=0;}
  if(cueRecording?.Input==true){cueRecording=null;pendingRecording=0;}
  audioInputArmed=false;audioInput.Stop();
 }
 bool CapturingInput=>recordingInputFeed!=null||streamRun?.Input==true&&streamRoutes.Any(r=>r.Sender!=null||r.Connecting);
 bool CaptureProtected=>audioInputArmed||CapturingInput||cueStream?.Input==true||cueRecording?.Input==true;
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
 static string? InputMuteOwner(AudioInputBus input)=>input.OperatorMuted?T("Input muted by operator"):input.Muted?T("Muted by slide"):null;
 void UpdateInputStatus(AudioInputBus input,TextBlock status){
  // This describes the local input gate. Previously submitted frames can still
  // be in an encoder or receiver, and program audio is an independent source.
  string message=T(input.Status);
  var owner=InputMuteOwner(input);
  if(owner!=null)message=owner+"    "+message;
  else if(input.Running)message+="    "+T(audioInputArmed?"Enabled for capture":"Preview only");
  status.Foreground=owner==null?TextMain:Warn;
  if(status.Text!=message)status.Text=message;
 }
 CheckBox InputMuteControl(AudioInputBus input,TextBlock status){
  var mute=new CheckBox{Content=T("Keep input muted. Slides cannot unmute it."),IsChecked=input.OperatorMuted,Foreground=TextMain};
  void change(bool on){
   // Refreshing an existing check mark must never transfer mute ownership.
   if(input.OperatorMuted==on)return;
   input.Muted=on;
   UpdateInputStatus(input,status);
  }
  mute.Checked+=(_,_)=>change(true);
  mute.Unchecked+=(_,_)=>change(false);
  return mute;
 }
 void AudioInputPanel(){
  string? ffmpeg=AudioInputBus.Tool();
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Local audio input",panel,650,680);
  audioInput.Delay=sessionPrefs.SoundDelay??0; // An input is only opened from here.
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
   }catch{feedback.Text=T("The audio devices could not be listed.");}
   finally{find.IsEnabled=true;}
  };
  panel.Children.Add(Label("Input device"));panel.Children.Add(ProductionLine(device,find));
  var guidance=ProductionStatus();panel.Children.Add(guidance);
  var status=ProductionStatus(audioInput.Status);panel.Children.Add(status);
  var left=new ProgressBar{Minimum=0,Maximum=32768,Height=12};var right=new ProgressBar{Minimum=0,Maximum=32768,Height=12};
  panel.Children.Add(ProductionPair("Left peak before mute",left,"Right peak before mute",right));
  var preview=ProductionButton("Start selected preview",feedback,()=>{
   if(!session.CanPreview)throw new InvalidOperationException(session.Notice);
   if(device.SelectedItem is not CaptureAudioDevice selected)throw new InvalidOperationException("Select an input device first.");
   if(!chooseTool())return;
   if(MessageBox.Show(w,T("Open this audio input? PaxCue only measures it. Nothing is played, recorded or sent yet. It replaces the input that is open now."),T("Local audio input"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   session.Preview(()=>audioInput.Start(ffmpeg!,selected));
  });
  var synthetic=ProductionButton("Synthetic meter test",feedback,()=>{
   if(!session.CanPreview)throw new InvalidOperationException(session.Notice);
   if(chooseTool())session.Preview(()=>audioInput.Start(ffmpeg!,null,true));
  });
  var stop=ProductionButton("Stop input",feedback,()=>{
   if(!session.CanStop)return;
   if(CapturingInput&&MessageBox.Show(w,T("Stopping this input will interrupt capture. Stop it now?"),T("Stop input"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   bool slides=cueRecording?.Input==true||cueStream?.Input==true;session.Stop();
   if(slides){feedback.Text=T("Slides may no longer record or stream with this input. Allow it again.");feedback.Foreground=Warn;}
  });
  panel.Children.Add(ProductionActions(preview,synthetic,stop));
  var keep=Primary(ProductionButton("Keep enabled for capture",feedback,session.Keep));
  var amount=Ui.Words(audioInput.Gain.ToString("P0"),13,TextMain,true);amount.Width=60;amount.TextAlignment=TextAlignment.Right;
  panel.Children.Add(Label("Capture gain"));
  var gain=ProductionField(new Slider{Minimum=0,Maximum=2,Value=audioInput.Gain},"Capture gain","Capture gain (independent of audience playback)");
  var level=new DockPanel{Margin=new Thickness(0,4,0,7)};DockPanel.SetDock(amount,Dock.Right);level.Children.Add(amount);level.Children.Add(gain);
  panel.Children.Add(level);gain.ValueChanged+=(_,_)=>{audioInput.Gain=gain.Value;amount.Text=gain.Value.ToString("P0");};
  panel.Children.Add(Label("Sound delay"));panel.Children.Add(SoundDelayControl(audioInput));panel.Children.Add(Note(SoundDelayHint));
  var mute=InputMuteControl(audioInput,status);
  panel.Children.Add(mute);
  panel.Children.Add(feedback);panel.Children.Add(ProductionActions(keep,Mini("Close",w.Close)));
  void draw(){
   left.Value=audioInput.PeakLeft;right.Value=audioInput.PeakRight;
   mute.IsChecked=audioInput.OperatorMuted;
   synthetic.IsEnabled=session.CanPreview;
   preview.IsEnabled=synthetic.IsEnabled&&device.SelectedItem is CaptureAudioDevice;
   stop.IsEnabled=session.CanStop;keep.IsEnabled=session.CanKeep;
   guidance.Text=synthetic.IsEnabled?T("Preview is silent. Choose this input separately for each recording or stream."):session.Notice;
   guidance.Foreground=synthetic.IsEnabled?TextMuted:Warn;
   UpdateInputStatus(audioInput,status);
  }
  device.SelectionChanged+=(_,_)=>draw();
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  poll.Tick+=(_,_)=>draw();draw();poll.Start();
  w.Closed+=(_,_)=>{
   poll.Stop();session.Close();
   if(audioInput.Delay!=(sessionPrefs.SoundDelay??0)){sessionPrefs=sessionPrefs with{SoundDelay=audioInput.Delay};KeepPreferences();}
  };
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 const string SoundDelayHint="Raise it if recordings and streams have the sound before the picture.";
 /// <summary>It acts at once, also on what is being recorded or sent. A step makes a short break in the sound.</summary>
 static DockPanel SoundDelayControl(AudioInputBus input){
  string said()=>input.Delay+" ms";
  var amount=Ui.Words(said(),13,TextMain,true);amount.Width=60;amount.TextAlignment=TextAlignment.Right;
  var delay=ProductionField(new Slider{Maximum=SessionPreferences.LongestSoundDelay,SmallChange=AudioInputBus.DelayStep,LargeChange=100,TickFrequency=AudioInputBus.DelayStep,IsSnapToTickEnabled=true,Value=input.Delay},"Sound delay");
  System.Windows.Automation.AutomationProperties.SetHelpText(delay,T(SoundDelayHint));
  delay.ValueChanged+=(_,_)=>{input.Delay=(int)Math.Round(delay.Value);amount.Text=said();};
  var row=new DockPanel{Margin=new Thickness(0,4,0,2)};DockPanel.SetDock(amount,Dock.Right);row.Children.Add(amount);row.Children.Add(delay);return row;
 }
 byte[] CaptureMix(byte[] app,PcmFanout.Feed? feed,int count){
  if(feed==null)return app;if(!audioInput.Running||!feed.Active)throw new IOException("Selected local audio input disconnected");
  var mixed=PcmMix.Combine(app,feed.Pull(count),audioInput.Gain,audioInput.Muted);
  // A rehearsal follows one recording and one stream. The sound of a second destination is not part of it.
  bool stream=ReferenceEquals(feed,streamInputFeed);if(stream||ReferenceEquals(feed,recordingInputFeed))rehearsalTiming?.Mixed(stream,mixed);
  return mixed;
 }
}
