using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 IProgramRecorder? recorder;Surface? recordSurface;string? recordingPath;
 readonly DispatcherTimer recordTimer=new(){Interval=TimeSpan.FromMilliseconds(1000d/12)};
 static byte[] CaptureFrame(Surface surface,int width,int height){
  // Verification sometimes captures an attached dashboard tile. Measuring it as a
  // standalone bitmap must never leave its parent with a shifted or shrunken preview.
#if !MAC
  bool attached=PresentationSource.FromVisual(surface)!=null;
  Rect slot=attached?System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(surface):Rect.Empty;
  try{
#endif
   surface.Measure(new Size(width,height));surface.Arrange(new Rect(0,0,width,height));surface.UpdateLayout();
   var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);
   var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgr24,null,0);
   int stride=(width*3+3)&~3;
   var bottom=new byte[stride*height];converted.CopyPixels(bottom,stride,0);
   // In-place vertical flip keeps one full bitmap out of the large object heap per frame.
   var row=System.Buffers.ArrayPool<byte>.Shared.Rent(stride);
   try{
    for(int y=0;y<height/2;y++){
     int first=y*stride,last=(height-1-y)*stride;
     Buffer.BlockCopy(bottom,first,row,0,stride);
     Buffer.BlockCopy(bottom,last,bottom,first,stride);
     Buffer.BlockCopy(row,0,bottom,last,stride);
    }
   }finally{System.Buffers.ArrayPool<byte>.Shared.Return(row,clearArray:true);}
   return bottom;
#if !MAC
  }finally{
   if(attached&&!slot.IsEmpty){
    surface.Measure(slot.Size);surface.Arrange(slot);surface.UpdateLayout();
   }
  }
#endif
 }
 bool VisibleVideo(Snapshot s,Plane mask)=>!s.AudienceBlack&&s.Layers.Any(p=>(p.Key&mask)!=0&&p.Value.Elements.Any(x=>x.Type==ShapeType.Video));
 readonly ProgramAudio programAudio=new(AppPlaces.Helper("ProcessAudio"));bool recordingOpening,recordingWithAudio,recordingWithAppAudio,recordingClosing,recordingEnding;Task<bool> recordingFinalize=Task.FromResult(true);PcmFanout.Feed? recordingInputFeed;int captureWidth=640,captureHeight=360,captureFps=12;readonly System.Diagnostics.Stopwatch captureClock=new();DisplayProfile? recordingProfile;Scene? recordingStage;Plane? recordingMask;
 void StartRecording(){
  if(recordingOpening||recordingEnding){state.Text="Wait for recording to start or finalize.";return;}if(recorder!=null){state.Text=T("Recording");return;}
  var encoder=AppPlaces.Helper("MediaEncoder");bool mp4Available=File.Exists(encoder);bool audioAvailable=mp4Available&&File.Exists(AppPlaces.Helper("ProcessAudio"));
  var options=new List<(string Label,bool App,bool Input,string Ext)>();
  if(mp4Available){
   options.Add(("H.264 MP4 (silent)",false,false,"mp4"));
   if(audioAvailable)options.Add(("H.264 MP4 + Presenter-only audio (experimental)",true,false,"mp4"));
   if(InputAudioAvailable){options.Add(("H.264 MP4 + enabled local input",false,true,"mp4"));if(audioAvailable)options.Add(("H.264 MP4 + Presenter audio and enabled local input",true,true,"mp4"));}
  }
  options.Add(("RGB AVI (silent, large file)",false,false,"avi"));
  ResolveCaptureTarget(recordingTarget);
  var f=new SaveFileDialog{Title=T("Recording output")+"    "+recordingTarget.Name,Filter=string.Join("|",options.Select(x=>x.Label+"|*."+x.Ext)),FileName=mp4Available?"Presenter-program.mp4":"Presenter-program.avi"};if(f.ShowDialog(this)!=true)return;
  var selected=options[Math.Clamp(f.FilterIndex-1,0,options.Count-1)];if(!Path.GetExtension(f.FileName).Equals("."+selected.Ext,StringComparison.OrdinalIgnoreCase)){state.Text="Choose the file extension matching the selected recording format.";return;}
  BeginRecording(f.FileName,selected.App,selected.Input);
 }
 async void BeginRecording(string path,bool app,bool input,CaptureChoice? target=null,Func<bool>? allowed=null){
  if(recordingClosing||allowed?.Invoke()==false)return;
  target??=recordingTarget;var session=mediaSession;var inputGeneration=audioInput.Generation;
  if(recordingOpening||recordingEnding||recorder!=null)return;var encoder=AppPlaces.Helper("MediaEncoder");
  recordingOpening=true;recordingWithAppAudio=app;recordingWithAudio=app||input;
  try{
   recordingProfile=ResolveCaptureTarget(target);
   // Snapshot a Save dialog selection before the app-audio adapter can yield.
   var destination=Path.GetExtension(path).Equals(".mp4",StringComparison.OrdinalIgnoreCase)?new RecordingDestination(path,requireNewFile:allowed!=null):null;
   recordingStage=target.ApprovedStage;recordingMask=recordingProfile?.Look is string look?doc.Looks.Single(l=>l.Name==look).For(recordingProfile.Id):null;
   if(recordingWithAppAudio){state.Text="Starting explicit Presenter-only audio capture…";await programAudio.StartAsync();if(recordingClosing||session!=mediaSession||allowed?.Invoke()==false){programAudio.Stop();recordingWithAudio=recordingWithAppAudio=false;return;}
    ResolveCaptureTarget(target);}
   if(input){if(!InputAudioAvailable||inputGeneration!=audioInput.Generation)throw new IOException("Selected local input is no longer ready");recordingInputFeed=audioInput.Subscribe();}recorder=destination!=null?new Mp4Writer(destination,encoder,captureWidth,captureHeight,captureFps,audioProvider:recordingWithAudio?bytes=>CaptureMix(recordingWithAppAudio?programAudio.Pull(bytes):new byte[bytes],recordingInputFeed,bytes):null):new AviWriter(path,captureWidth,captureHeight,captureFps);
   recordingPath=path;recordSurface=new Surface(target.Stage){Bus=media,LiveFrame=CurrentInput,SafeMargin=recordingProfile?.SafeMargin??0,OutputRotation=recordingProfile?.Rotate??0,OutputStyle=recordingProfile?.OutputStyle??"Program",Calibration=recordingProfile?.Calibration};recordSurface.Draw(OutputProjection.Apply(engine.State,recordingProfile,recordingStage,recordingMask));recordTimer.Interval=TimeSpan.FromMilliseconds(1000d/captureFps);captureClock.Restart();recordTimer.Start();state.Text=$"Recording app program {captureWidth}x{captureHeight} {captureFps} fps "+(recordingWithAudio?"with selected capture-bus audio":"silent");
  }catch(Exception ex){if(recorder!=null){StopRecording(ex.Message);return;}recordSurface?.StopRenderingTimers();recordSurface=null;recordingProfile=null;recordingInputFeed?.Dispose();recordingInputFeed=null;programAudio.Stop();recordingWithAppAudio=false;recordingWithAudio=false;state.Text="Recording did not start: "+ex.Message;}
  finally{recordingOpening=false;}
 }
 void RecordFrame(){
  if(recorder==null||recordSurface==null)return;
  try{
   if(recordingWithAppAudio&&!programAudio.Running)throw new IOException(programAudio.Status);var s=engine.State;
   int due=(int)Math.Floor(captureClock.Elapsed.TotalSeconds*captureFps);int count=Math.Max(0,due-recorder.Frames);if(count==0)return;if(count>4)throw new IOException("Capture could not keep time at the chosen quality. Use a lower resolution.");recordSurface.Draw(OutputProjection.Apply(s,recordingProfile,recordingStage,recordingMask));var pixels=CaptureFrame(recordSurface,captureWidth,captureHeight);for(int i=0;i<count;i++)recorder.SubmitCapturedFrame(pixels);
  }catch(Exception e){StopRecording(e.Message);}
 }
 void RecordingSettings(){
  if(recorder!=null||recordingOpening||recordingEnding){state.Text="Stop recording and wait for finalization before changing quality.";return;}
  var panel=new StackPanel{Margin=new Thickness(20,8,20,18)};var w=Dialog("Recording quality and output",panel,560,510);
  var choices=new[]{"640 × 360    12 fps","1280 × 720    24 fps","1920 × 1080    30 fps"};
  var combo=ProductionField(new ComboBox{ItemsSource=choices,SelectedIndex=captureHeight==1080?2:captureHeight==720?1:0},"Resolution and frame rate");
  var options=CaptureChoices();
  var route=ProductionField(new ComboBox{ItemsSource=options,ItemTemplate=NamedTemplate("Name"),SelectedItem=options.FirstOrDefault(c=>c.Id==recordingTarget.Id&&c.Stage==recordingTarget.Stage)??options[0]},"Recording output");
  panel.Children.Add(Label("Recording output"));panel.Children.Add(route);
  var privacy=ProductionStatus("Stage output may include private notes and upcoming slides.",Warn);panel.Children.Add(privacy);
  void status()=>privacy.Visibility=route.SelectedItem is CaptureChoice{Stage:true}?Visibility.Visible:Visibility.Collapsed;
  route.SelectionChanged+=(_,_)=>status();status();
  panel.Children.Add(Label("Resolution and frame rate"));panel.Children.Add(combo);
  panel.Children.Add(Note("Choose audio when saving an MP4. Silent AVI recordings stop at 1.8 GB."));
  var feedback=ProductionStatus();panel.Children.Add(feedback);
  var save=Primary(ProductionButton("Apply to next recording",feedback,()=>{
   if(recorder!=null||recordingOpening||recordingEnding)throw new InvalidOperationException(T("Stop recording before changing settings."));
   if(route.SelectedItem is not CaptureChoice c)return;ResolveCaptureTarget(c);
   (captureWidth,captureHeight,captureFps)=combo.SelectedIndex switch{1=>(1280,720,24),2=>(1920,1080,30),_=>(640,360,12)};
   if(c!=recordingTarget){cueRecording=null;pendingRecording=0;}recordingTarget=c;w.Close();
  }));
  panel.Children.Add(ProductionActions(Mini("Cancel",w.Close),save));
#if !MAC
  if(verify){
   w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();
   try{
    route.SelectedItem=options.First(c=>c.Stage);w.UpdateLayout();Must(privacy.Shown(),"private recording destination must show warning");
    SaveWindow("recording-stage.png",w);
    route.SelectedItem=options.First(c=>!c.Stage);w.UpdateLayout();Must(!privacy.Shown(),"recording warning did not follow route");
   }finally{w.Close();}return;
  }
#endif
  w.ShowDialog();
 }
 void StopRecording(string? reason=null){
  recordTimer.Stop();captureClock.Stop();if(recorder==null||recordingEnding)return;
  var writer=recorder;recorder=null;recordSurface?.StopRenderingTimers();recordSurface=null;bool hadAudio=recordingWithAudio;long underruns=programAudio.UnderrunBytes+(recordingInputFeed?.Underrun??0),drops=programAudio.DroppedBytes+(recordingInputFeed?.Dropped??0);
  recordingInputFeed?.Dispose();recordingInputFeed=null;programAudio.Stop();recordingWithAppAudio=false;recordingWithAudio=false;
  string? path=recordingPath;recordingEnding=true;state.Text=(reason==null?"":"Recording stopped: "+reason+". ")+"Finalizing saved frames in the background...";
  recordingFinalize=FinalizeRecording(writer,path,hadAudio,underruns,drops,reason);
 }
 async Task<bool> FinalizeRecording(IProgramRecorder writer,string? path,bool audio,long underruns,long drops,string? reason){
  try{
   await Task.Run(writer.Finish);
   state.Text=(reason==null?"Saved":"Stopped early; recovered")+$" {(audio?"app audio/video":"silent")} recording ({writer.Frames} frames): {path}"+(audio?$"    PCM underflow {underruns/192000.0:0.00}s, dropped {drops/192000.0:0.00}s":"")+(reason==null?"":"    "+reason);
   return reason==null;
  }catch(IOException e)when(e.Message==RecordingDestination.NoFrames){state.Text=T(RecordingDestination.NoFrames);return false;}
  catch(Exception e){state.Text="Recording finalization failed: "+e.Message;return false;}
  finally{recordingEnding=false;}
 }
}