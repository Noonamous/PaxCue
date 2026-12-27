using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 RtmpStream? liveStream;Surface? streamSurface;DisplayProfile? streamProfile;Scene? streamStage;Plane? streamMask;
 readonly ProgramAudio streamAudio=new(AppPlaces.Helper("ProcessAudio"));
 readonly DispatcherTimer streamTimer=new();readonly Stopwatch streamClock=new();
 readonly TextBlock streamStatus=new(){Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,Text="Streaming off"};
 bool streamOpening,streamEnding,streamShutdown,streamWithAudio;PcmFanout.Feed? streamInputFeed;StreamSettings? activeStreamSettings;
 void InitStreaming(){streamTimer.Tick+=(_,_)=>StreamTick();}
 void StreamingPanel(){
  if(liveStream!=null){state.Text=T("Stop streaming before changing the connection.");return;}if(streamOpening||streamEnding||streamShutdown)return;
  string? executable=FfmpegLocator.Find(AppPlaces.Home);
  if(executable==null){
   MessageBox.Show(this,"Streaming uses a standalone FFmpeg command-line encoder. Choose an installed ffmpeg.exe. Nothing will be downloaded by PaxCue.","Optional encoder",MessageBoxButton.OK,MessageBoxImage.Information);
   var find=new OpenFileDialog{Filter="FFmpeg encoder|"+ExternalTool.FileName("ffmpeg")};if(find.ShowDialog(this)!=true)return;executable=find.FileName;
  }
  ShowStreamSetup(executable);
 }
 void ShowStreamSetup(string executable){
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Live stream",panel,696,590);
  var safety=Note("The destination may be public. RTMP is unencrypted. Use RTMPS or SRT with a passphrase.");
  safety.Foreground=Warn;panel.Children.Add(safety);
  panel.Children.Add(Label("Publish URL, including stream key or SRT query/passphrase (session only)"));
  var address=ProductionField(new PasswordBox{MinHeight=30},"Publish URL","Endpoint and key are never saved or logged.");
  panel.Children.Add(address);
  var quality=new ComboBox{ItemsSource=new[]{"360p  15 fps  (1.0 Mbps)","720p  24 fps  (3.0 Mbps)","1080p  30 fps  (6.0 Mbps)"},SelectedIndex=1};
  var routes=CaptureChoices();
  var route=new ComboBox{ItemsSource=routes,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};
  panel.Children.Add(ProductionPair("Output to stream",route,"Video quality / target bitrate",quality,242));
  var privacy=ProductionStatus("Stage output may include private notes and upcoming slides.",Warn);privacy.Visibility=Visibility.Collapsed;panel.Children.Add(privacy);
  route.SelectionChanged+=(_,_)=>privacy.Visibility=route.SelectedItem is CaptureChoice{Stage:true}?Visibility.Visible:Visibility.Collapsed;
  var reviewedInput=audioInput.Generation;
  bool audioAvailable=File.Exists(AppPlaces.Helper("ProcessAudio"));
  var audio=Heading("Audio");audio.Visibility=audioAvailable||InputAudioAvailable?Visibility.Visible:Visibility.Collapsed;panel.Children.Add(audio);
  var withAudio=new CheckBox{Content=T("Presenter audio only (experimental)"),Foreground=TextMain,IsEnabled=audioAvailable,IsChecked=false};
  var withInput=new CheckBox{Content=T("Include enabled local audio input"),Foreground=TextMain,IsEnabled=InputAudioAvailable,IsChecked=false};
  withAudio.Visibility=audioAvailable?Visibility.Visible:Visibility.Collapsed;withInput.Visibility=InputAudioAvailable?Visibility.Visible:Visibility.Collapsed;
  panel.Children.Add(withAudio);panel.Children.Add(withInput);
  ProductionField(withAudio,"Presenter audio only (experimental)","Excludes microphone and desktop audio.");
  ProductionField(withInput,"Include enabled local audio input","Preview the input and enable it for capture first.");
  var silent=Note("No audio selected. The stream will be silent.");panel.Children.Add(silent);
  void audioState()=>silent.Visibility=withAudio.IsChecked==true||withInput.IsChecked==true?Visibility.Hidden:Visibility.Visible;
  withAudio.Checked+=(_,_)=>audioState();withAudio.Unchecked+=(_,_)=>audioState();withInput.Checked+=(_,_)=>audioState();withInput.Unchecked+=(_,_)=>audioState();
  panel.Children.Add(Note("A capture or encoder failure stops the stream. Reconnect manually."));
  var feedback=ProductionStatus("",Warn);panel.Children.Add(feedback);
  void go(bool keep){
   var uri=StreamEndpoint.Parse(address.Password);var target=(CaptureChoice)route.SelectedItem;bool useAudio=withAudio.IsChecked==true,useInput=withInput.IsChecked==true;
   if(MessageBox.Show(w,(keep?"Let slides and macros send ":"Send ")+target.Name+" to "+StreamEndpoint.HostLabel(uri)+"? "+(target.Stage?"Stage output may expose private notes and upcoming lyrics. ":"")+(uri.Scheme=="rtmp"||uri.Scheme=="srt"&&!SrtEndpoint.HasEncryption(uri)?"This connection is unencrypted. ":"")+(useAudio?"Presenter-only audio capture will be activated. ":"")+(useInput?"Selected local audio input will be mixed into this stream.":!useAudio?"Silent audio track only.":""),"Confirm live stream",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No,yes:keep?"Keep ready for slides":"Start stream",no:"Cancel")!=MessageBoxResult.Yes)return;
   var settings=quality.SelectedIndex switch{0=>new StreamSettings(640,360,15,1000),2=>new StreamSettings(1920,1080,30,6000),_=>new StreamSettings()};
   ResolveCaptureTarget(target);
   if(useInput&&(audioInput.Generation!=reviewedInput||!InputAudioAvailable))throw new InvalidOperationException("Selected audio input is no longer ready.");
   address.Clear();w.Close();if(keep){cueStream=new(executable,uri.AbsoluteUri,target,settings,useAudio,useInput,reviewedInput);state.Text="Slides can now start the stream to "+StreamEndpoint.HostLabel(uri)+" until this workspace is closed.";}else StartStreaming(executable,uri.AbsoluteUri,target,settings,useAudio,useInput);
  }
  var arm=ProductionButton("Keep ready for slides",feedback,()=>go(true));
  var start=Primary(ProductionButton("Start stream",feedback,()=>go(false)));
  panel.Children.Add(ProductionActions(Mini("Cancel",w.Close),arm,start));
#if !MAC
  start.IsEnabled=arm.IsEnabled=false;
  address.PasswordChanged+=(_,_)=>{using var password=address.SecurePassword;start.IsEnabled=arm.IsEnabled=password.Length>0;};
  if(verify){
   w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();
   try{
    Must(!start.IsEnabled&&!arm.IsEnabled,"missing stream endpoint enabled publish");
    route.SelectedIndex=1;w.UpdateLayout();Must(privacy.Shown(),"private stream destination must show warning");
    address.Password="invalid";Must(start.IsEnabled&&arm.IsEnabled,"a paste should enable validation");
    Press(w,"Start stream");w.UpdateLayout();
    Must(!string.IsNullOrWhiteSpace(feedback.Text)&&liveStream==null&&!streamOpening,"invalid URL allowed a stream");
    SaveWindow("stream-correction.png",w);
   }finally{address.Clear();w.Close();}
   return;
  }
#endif
  w.ShowDialog();
 }
 async void StartStreaming(string executable,string endpoint,CaptureChoice target,StreamSettings settings,bool useAudio,bool useInput,Func<bool>? allowed=null){
  if(streamShutdown||allowed?.Invoke()==false)return;
  var session=mediaSession;var inputGeneration=audioInput.Generation;
  if(streamOpening||streamEnding||liveStream!=null)return;streamOpening=true;streamWithAudio=useAudio;
  try{
   streamProfile=ResolveCaptureTarget(target);
   streamStage=target.ApprovedStage;
   streamMask=streamProfile?.Look is string look?doc.Looks.Single(l=>l.Name==look).For(streamProfile.Id):null;
   if(useAudio){streamStatus.Text="Starting explicit Presenter-only audio…";await streamAudio.StartAsync();if(streamShutdown||session!=mediaSession||allowed?.Invoke()==false){streamAudio.Stop();streamWithAudio=false;return;}
    ResolveCaptureTarget(target);}
   if(useInput){if(!InputAudioAvailable||inputGeneration!=audioInput.Generation)throw new InvalidOperationException("Selected audio input is no longer ready.");streamInputFeed=audioInput.Subscribe();}liveStream=new RtmpStream(executable,endpoint,settings);activeStreamSettings=settings;
   streamSurface=new Surface(streamProfile?.Stage??target.Stage){Bus=media,LiveFrame=CurrentInput,SafeMargin=streamProfile?.SafeMargin??0,OutputRotation=streamProfile?.Rotate??0,OutputStyle=streamProfile?.OutputStyle??"Program",Calibration=streamProfile?.Calibration};
   streamSurface.Draw(OutputProjection.Apply(engine.State,streamProfile,streamStage,streamMask));
   streamTimer.Interval=TimeSpan.FromMilliseconds(1000d/settings.Fps);streamClock.Restart();streamTimer.Start();streamStatus.Text="Connecting / waiting for encoder progress";
  }catch(Exception){
   bool changed=false;
   try{ResolveCaptureTarget(target);}catch(InvalidOperationException){changed=true;}
   AbortStream(changed?T("Output changed. Review the destination before starting capture."):"Stream could not start. Check encoder and destination; endpoint not logged.");
   state.Text=streamStatus.Text;
  }
  finally{streamOpening=false;}
 }
 void StreamTick(){
  if(liveStream==null||streamSurface==null||activeStreamSettings is not StreamSettings settings)return;
  try{
   if(!liveStream.Running||streamWithAudio&&!streamAudio.Running)throw new IOException("Encoder or audio source unavailable");
   int due=(int)Math.Min(int.MaxValue,Math.Floor(streamClock.Elapsed.TotalSeconds*settings.Fps));int count=due-liveStream.Frames;if(count<=0)return;
   if(count>4)throw new IOException("Capture could not keep time at this quality");
   streamSurface.Draw(OutputProjection.Apply(engine.State,streamProfile,streamStage,streamMask));var frame=CaptureFrame(streamSurface,settings.Width,settings.Height);
   for(int i=0;i<count;i++)liveStream.AddFrame(frame,CaptureMix(streamWithAudio?streamAudio.Pull(settings.PcmBytes):new byte[settings.PcmBytes],streamInputFeed,settings.PcmBytes));
   streamStatus.Text=liveStream.Status+"    "+liveStream.EncodedFrames.ToString("N0")+" frames"+(streamWithAudio?"    app audio":streamInputFeed==null?"    silent":"")+(streamInputFeed!=null?"    local input":"");
  }catch{AbortStream("Stream stopped: capture/encoder could not keep up or connection failed.");}
 }
 Task<bool> streamFinalize=Task.FromResult(true);
 void StopStreaming(){
  if(liveStream==null||streamEnding)return;streamEnding=true;streamTimer.Stop();streamClock.Stop();var stream=liveStream;liveStream=null;
  streamSurface?.StopRenderingTimers();streamSurface=null;streamInputFeed?.Dispose();streamInputFeed=null;streamAudio.Stop();streamStatus.Text="Finishing live stream…";
  streamFinalize=FinishStreamAsync(stream);
 }
 async Task<bool> FinishStreamAsync(RtmpStream stream){
  try{await stream.FinishAsync();streamStatus.Text="Stream ended    "+stream.EncodedFrames.ToString("N0")+" encoded frames";return true;}
  catch{streamStatus.Text="Stream ended after a connection or encoder error. The address was kept private.";return false;}
  finally{stream.Dispose();streamEnding=false;streamWithAudio=false;}
 }
 void AbortStream(string status="Streaming off"){
  streamTimer.Stop();streamClock.Stop();var stream=liveStream;liveStream=null;stream?.Abort();stream?.Dispose();streamSurface?.StopRenderingTimers();streamSurface=null;streamInputFeed?.Dispose();streamInputFeed=null;streamAudio.Stop();streamStatus.Text=status;streamWithAudio=false;
 }
}
