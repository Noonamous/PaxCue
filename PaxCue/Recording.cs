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
 readonly ProgramAudio programAudio=new(AppPlaces.Helper("ProcessAudio"));bool recordingOpening,recordingWithAudio,recordingWithAppAudio,recordingClosing,recordingEnding;Task<bool> recordingFinalize=Task.FromResult(true);PcmFanout.Feed? recordingInputFeed;int captureWidth=640,captureHeight=360,captureFps=12;readonly System.Diagnostics.Stopwatch captureClock=new();CaptureStop? lastRecordStop;DisplayProfile? recordingProfile;Scene? recordingStage;Plane? recordingMask;
 /// <summary>Says so if there is one already, or if the last one is still being closed.</summary>
 bool RecordingBusy(){
  if(recordingEnding)state.Text=T("Wait until the last recording is closed.");else if(recordingOpening||recorder!=null)state.Text=T(recorder!=null?"Recording":"Starting recording…");else return false;
  return true;
 }
 void StartRecording(){
  if(RecordingBusy())return;
  var encoder=AppPlaces.Helper("MediaEncoder");bool mp4Available=File.Exists(encoder);bool audioAvailable=mp4Available&&File.Exists(AppPlaces.Helper("ProcessAudio"));
  var options=new List<(string Label,bool App,bool Input,string Ext)>();
  if(mp4Available){
   options.Add(("MP4 without sound",false,false,"mp4"));
   if(audioAvailable)options.Add(("MP4 with PaxCue's sound (experimental)",true,false,"mp4"));
   if(InputAudioAvailable){options.Add(("MP4 with the local audio input",false,true,"mp4"));if(audioAvailable)options.Add(("MP4 with PaxCue's sound and the local audio input",true,true,"mp4"));}
  }
  options.Add(("AVI without sound (large file)",false,false,"avi"));
  ResolveCaptureTarget(recordingTarget);
  var f=new SaveFileDialog{Title=T("Recording output")+"    "+recordingTarget.Name,Filter=string.Join("|",options.Select(x=>T(x.Label).Replace('|',' ')+"|*."+x.Ext)),FileName=RecordingName(DateTime.Now)+(mp4Available?".mp4":".avi")};if(f.ShowDialog(this)!=true)return;
  var selected=options[Math.Clamp(f.FilterIndex-1,0,options.Count-1)];if(!Path.GetExtension(f.FileName).Equals("."+selected.Ext,StringComparison.OrdinalIgnoreCase)){state.Text=T("Choose the file extension matching the selected recording format.");return;}
  BeginRecording(f.FileName,selected.App,selected.Input);
 }
 /// <summary>Set while a recording is starting and has not begun. Canceling it ends the helper at once, and no recording is made.</summary>
 System.Threading.CancellationTokenSource? recordingStart;
 const string RecordingCanceled="The recording did not start. No recording was made.";
 /// <summary>First the helper opens its file and says so, see EncoderReady. Then sound is taken, the clock starts and pictures count, all at one moment. The desk stays free meanwhile.</summary>
 /// <param name="together">For a stream asked for at the same time: one start time for both.</param>
 async void BeginRecording(string path,bool app,bool input,CaptureChoice? target=null,Func<bool>? allowed=null,CaptureStart? together=null){
  try{await OpenRecording(path,app,input,target,allowed,together);}finally{together?.RecorderGone();}
 }
 async Task OpenRecording(string path,bool app,bool input,CaptureChoice? target,Func<bool>? allowed,CaptureStart? together){
  if(recordingClosing||allowed?.Invoke()==false)return;
  target??=recordingTarget;var session=mediaSession;var inputGeneration=audioInput.Generation;
  if(recordingOpening||recordingEnding||recorder!=null){if(allowed==null)RecordingBusy();return;} // By hand: a slide can have started one while the window for the file was open.
  var encoder=AppPlaces.Helper("MediaEncoder");
  recordingOpening=true;recordingWithAppAudio=app;recordingWithAudio=app||input;ForgetSeenNotes(slide:allowed!=null);
#if !MAC
  recordingFinalize=Task.FromResult(false);
#endif
  using var start=new System.Threading.CancellationTokenSource();recordingKey=recordingStart=start;Mp4Writer? opening=null;Surface? surface=null;RecordingRoom? room=null;string said="";string? working=null;
  bool wanted()=>!start.IsCancellationRequested&&!recordingClosing&&session==mediaSession&&allowed?.Invoke()!=false;
  void canceled(){if(!recordingClosing&&state.Text==said)state.Text=T(RecordingCanceled);}
  void inputReady(){if(input&&(!InputAudioAvailable||inputGeneration!=audioInput.Generation))throw new IOException(InputGone);}
  try{
   recordingProfile=ResolveCaptureTarget(target);
   // Snapshot a Save dialog selection before the app-audio adapter can yield.
   var destination=Path.GetExtension(path).Equals(".mp4",StringComparison.OrdinalIgnoreCase)?new RecordingDestination(path,requireNewFile:allowed!=null):null;
   recordingStage=target.ApprovedStage;recordingMask=recordingProfile?.Look is string look?doc.Looks.Single(l=>l.Name==look).For(recordingProfile.Id):null;
   inputReady();room=new RecordingRoom(()=>askDrive(path,working),askDriveEvery); // Never about a file that is at the chosen place now: it will be replaced.
   if(destination!=null){
    state.Text=said=T("Starting recording…");
    opening=new Mp4Writer(destination,encoder,captureWidth,captureHeight,captureFps,audioProvider:recordingWithAudio?RecordingSound:null,longest:longestRecording);working=opening.Working;
    start.Token.Register(opening.Abandon);
    if(!await CaptureStart.Wanted(opening.Ready,wanted)){canceled();return;}
   }
   if(recordingWithAppAudio){
    state.Text=said=T("Starting PaxCue's sound…");start.Token.Register(programAudio.Stop);await programAudio.StartAsync();if(!wanted()){canceled();return;}
   }
   ResolveCaptureTarget(target);
   surface=new Surface(target.Stage){Bus=media,LiveFrame=CurrentInput,SafeMargin=recordingProfile?.SafeMargin??0,OutputRotation=recordingProfile?.Rotate??0,OutputStyle=recordingProfile?.OutputStyle??"Program",Calibration=recordingProfile?.Calibration};
   surface.Draw(OutputProjection.Apply(engine.State,recordingProfile,recordingStage,recordingMask)); // Before the clock: the first drawing may take long. Each picture draws the desk anew.
   if(opening!=null){await room.Asked;if(!wanted()){canceled();return;}} // It has answered long ago, or it does not.
   if((opening!=null?room.Last:askDrive(path,null)) is {} drive&&NoRoomFor(drive,opening!=null))throw new IOException(T(NoRoom));
   long? common=null;
   if(together!=null){
    together.RecorderReady();if(!await CaptureStart.WantedInTime(together.Moment,wanted)){canceled();return;}
    // Without a stream that began, the recording starts alone and counts from its own start below, never from the time at which the stream was given up.
    common=together.Common();ResolveCaptureTarget(target);
   }
   // From here to the end nothing waits, so a stop comes either before all of it or after.
   inputReady();if(input)recordingInputFeed=audioInput.Subscribe();recordingLevel=NewLevel(app,input); // PaxCue's own sound from before the start is left out at the first picture, see PcmFanout.
   recorder=opening!=null?opening:new AviWriter(path,captureWidth,captureHeight,captureFps);opening=null;recordingStart=null;
   working=recorder.Working;recordingRoom=room;room=null;
   recordingPath=path;recordingFiles=(path,1,1);recordingBefore=TimeSpan.Zero;recordingParts=Task.FromResult(true);nextFileFrom=0;noNextFile=null;recordSurface=surface;surface=null;
#if !MAC
   ArmRecordingWatch(recorder,common);captureClock.Restart();
#endif
   recordTimer.Interval=TimeSpan.FromMilliseconds(1000d/captureFps);
#if MAC
   captureClock.Restart();
#endif
   recordTimer.Start();rehearsalTiming?.Mark("record-start");state.Text=T("Recording")+$"    {captureHeight}p    {captureFps} fps    "+string.Join("    ",new[]{app?T("app audio"):"",input?T("Local input"):"",!recordingWithAudio?T("silent"):""}.Where(t=>t!=""))+RoomAtStart(recorder);
  }catch(Exception ex){if(recorder!=null){StopRecording(Reason(ex));return;}if(wanted())RecordingRefused(Reason(ex));else canceled();}
  finally{
   recordingStart=null;opening?.Abandon();surface?.StopRenderingTimers();room?.Dispose();
   if(recorder==null){recordingProfile=null;recordingInputFeed?.Dispose();recordingInputFeed=null;programAudio.Stop();recordingWithAppAudio=false;recordingWithAudio=false;recordingLevel=null;}
   recordingOpening=false;
  }
 }
 void RecordFrame(){
  if(recorder==null||recordSurface==null)return;
  try{
#if !MAC
   if(recordingWatch is {Lost:true} interrupted){
    rehearsalTiming?.Mark("record-sample",interrupted.Due);StopRecording();return;
   }
#endif
   if(recordingWithAppAudio&&!programAudio.Running)throw new IOException(programAudio.Status);
#if !MAC
   int due=(recordingWatch??throw new IOException("Recording guard missing")).Due;
#else
   int due=(int)Math.Floor(captureClock.Elapsed.TotalSeconds*captureFps);
#endif
   int count=Math.Max(0,due-recorder.Frames);if(count==0)return;
   rehearsalTiming?.Mark("record-sample",due);
#if !MAC
   if(count>CaptureWatch.MaxDue){recordingWatch?.Fail(CaptureLoss.Late);StopRecording();return;}
#else
   if(count>4)throw new IOException("Capture could not keep time at the chosen quality. Use a lower resolution.");
#endif
   RecordPictures(count);KeepRecordingLimits();
  }catch(Exception e){StopRecording(Reason(e));}
 }
 /// <summary>Draws the desk as it is now, black and stage included, and hands it over for the pictures that are due. Each takes its own sound.</summary>
 void RecordPictures(int count){
  int due=recorder!.Frames+count;
#if !MAC
  recordingWatch?.Observe(ControlsFor(recordSurface!,recordingInputFeed),beginFrame:true);
#endif
  recordSurface!.Draw(OutputProjection.Apply(engine.State,recordingProfile,recordingStage,recordingMask));
  var pixels=CaptureFrame(recordSurface,captureWidth,captureHeight);
#if !MAC
  double since=SoundSince(count,recorder.Frames,captureFps,recordingWatch is {} guard?System.Diagnostics.Stopwatch.GetElapsedTime(guard.Started).TotalSeconds:0);programAudio.Expect(since);recordingInputFeed?.Expect(since);
#endif
  for(int i=0;i<count;i++){
   rehearsalTiming?.Frame(false,due,pixels);
   recorder.SubmitCapturedFrame(pixels);
   rehearsalTiming?.Accepted(false,due);
  }
 }
#if !MAC
 /// <summary>The normal stop, for the operator and for cues: first the pictures already due at this moment, see <see cref="CaptureStop"/>. The guard stays on with all its
 /// limits, so five owed or a last draw that takes too long is a loss. Everything else, such as an emergency stop, a failure or a window already closed, calls StopRecording
 /// and hands over nothing.</summary>
 void EndRecording(long? taken=null){
  long at=CaptureStop.Moment(taken,System.Diagnostics.Stopwatch.GetTimestamp());
  if(recorder is {} writer&&recordSurface!=null&&!recordingEnding){
   lastRecordStop=TakeLastRecordingPictures(writer,at);
   CheckFinalAdmission(recordingWatch,lastRecordStop.Value);
  }
  StopRecording();
 }
 /// <summary>What was still due at this moment, for a stop and for a change to a new file.</summary>
 CaptureStop TakeLastRecordingPictures(IProgramRecorder writer,long at)=>CaptureStop.Run(recordingWatch?.Started??at,at,System.Diagnostics.Stopwatch.Frequency,captureFps,
  ()=>recordingWatch is {Lost:false,Open:true}&&!recordingClosing&&(!recordingWithAppAudio||programAudio.Running),()=>writer.Frames,()=>writer.Room,RecordPictures);
#else
 void EndRecording(long? taken=null)=>StopRecording();
#endif
 void RecordingSettings(){
  if(recorder!=null||recordingOpening||recordingEnding){state.Text=T("Stop recording and wait for finalization before changing quality.");return;}
  var panel=new StackPanel{Margin=new Thickness(20,8,20,18)};var w=Dialog("Recording quality and output",panel,560,510);
  if(settingsView!=null)w.Owner=settingsView;
  var choices=new[]{"640 × 360    12 fps","1280 × 720    24 fps","1920 × 1080    30 fps"};
  var combo=ProductionField(new ComboBox{ItemsSource=choices,SelectedIndex=captureHeight==1080?2:captureHeight==720?1:0},"Resolution and frame rate");
  var options=CaptureChoices();
  var route=ProductionField(new ComboBox{ItemsSource=options,ItemTemplate=NamedTemplate("Name"),SelectedItem=options.FirstOrDefault(c=>c.Id==recordingTarget.Id&&c.Stage==recordingTarget.Stage)??options[0]},"Recording output");
  panel.Children.Add(Label("Recording output"));panel.Children.Add(route);
  var privacy=ProductionStatus("Stage output may include private notes and upcoming slides.",Warn);panel.Children.Add(privacy);
  void status()=>privacy.Visibility=route.SelectedItem is CaptureChoice{Stage:true}?Visibility.Visible:Visibility.Collapsed;
  route.SelectionChanged+=(_,_)=>status();status();
  panel.Children.Add(Label("Resolution and frame rate"));panel.Children.Add(combo);
  (int W,int H,int Fps) quality()=>combo.SelectedIndex switch{1=>(1280,720,24),2=>(1920,1080,30),_=>(640,360,12)};
  var size=Note("");void sizes(){var q=quality();size.Text=RecordingSizeNote(q.W,q.H,q.Fps);}combo.SelectionChanged+=(_,_)=>sizes();sizes();panel.Children.Add(size);
  panel.Children.Add(Note("Choose audio when saving an MP4. Silent AVI recordings stop at 1.8 GB."));
  var feedback=ProductionStatus();panel.Children.Add(feedback);
  var save=Primary(ProductionButton("Apply to next recording",feedback,()=>{
   if(recorder!=null||recordingOpening||recordingEnding)throw new InvalidOperationException(T("Stop recording before changing settings."));
   if(route.SelectedItem is not CaptureChoice c)return;ResolveCaptureTarget(c);
   (captureWidth,captureHeight,captureFps)=quality();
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
    combo.SelectedIndex=2;Must(size.Text==string.Format(T("An MP4 takes up to about {0} GB an hour. After {1} hours, or at 4 GB on a drive that takes no larger file, the recording goes on in a new file."),5.5.ToString("0.0"),4),"what the quality window says about room and time: "+size.Text);
   }finally{w.Close();}return;
  }
#endif
  w.ShowDialog();
 }
 void StopRecording(string? reason=null){
  // A start that is still waiting ends at once, and its recording never begins.
  if(recorder==null){recordingStart?.Cancel();return;}
  recordTimer.Stop();captureClock.Stop();if(recordingEnding)return;
#if !MAC
  if(reason!=null)recordingWatch?.Fail(CaptureLoss.Source);
  // A file without a picture has nothing to confirm: there is no recording at all, or black and mute are in the file before and nothing was asked for since.
  if(recorder.Frames==0&&recordingWatch is {Lost:false} unused&&(recordingFiles.Count==1||unused.Receipt.Command.Sequence==recordingCarried))unused.Closed();
  else recordingWatch?.Finish();
  if(RecordingInterrupted){
   cueRecording=null;pendingRecording=0;ForgetRecordingLimit();
   reason??=FaultLabel(recordingWatch?.Receipt);
  }
#endif
  recordingRoom?.Dispose();recordingRoom=null;string? limit=reason==null&&RecordingLimit is {} known?T(known):null;
  var writer=recorder;recorder=null;recordSurface?.StopRenderingTimers();recordSurface=null;bool hadAudio=recordingWithAudio;long underruns=programAudio.UnderrunBytes+(recordingInputFeed?.Underrun??0),drops=programAudio.DroppedBytes+(recordingInputFeed?.Dropped??0);
  recordingInputFeed?.Dispose();recordingInputFeed=null;programAudio.Stop();recordingWithAppAudio=false;recordingWithAudio=false;
  // What is missing in the sound that was chosen. Nobody may have been at the desk.
  string? silence=recordingLevel is not {} level?null:level.Empty?NothingHeard:level.Missed?NoInputSound:null;recordingLevel=null;
  recordingEnding=true;state.Text=((reason??limit) is {} why?T(reason!=null?"Recording stopped early":"Recording ended")+": "+why+". ":"")+T("Closing the recording file…");
  recordingFinalize=FinalizeRecording(writer,hadAudio?(underruns+drops)/192000d:0,reason,limit,silence);
 }
 /// <param name="missing">Seconds of sound that came too late or were too much.</param>
 /// <param name="limit">Why it ended by itself, for a recording that is whole all the same.</param>
 /// <param name="silence">That the sound which was chosen is not in it. The file is whole all the same.</param>
 async Task<bool> FinalizeRecording(IProgramRecorder writer,double missing,string? reason,string? limit,string? silence){
  bool whole=false;
  void said(int files){
   if(reason==null&&whole)RecordingIsWhole();
   if(silence!=null)recordingNotes.Insert(0,new("Check recording",Path.GetFileName(recordingFiles.First)+": "+T(silence),DateTime.Now)); // First, so that a file that is not whole stays what matters most.
   SayForRecording(T(reason!=null?"Recording stopped early":whole?"Recording saved":"Check recording")+": "+recordingFiles.First+(files>1?"    "+string.Format(T("{0} files"),files):"")+
    (missing>=.1?"    "+string.Format(T("{0} s of sound missing"),missing.ToString("0.0")):"")+((reason??limit) is {} why?"    "+why:"")+(silence!=null?"    "+T(silence):"")+(whole?"":"    "+T("Check the saved recording before continuing.")),reason!=null||!whole||silence!=null);
  }
  try{
   try{await Task.Run(writer.Finish);}finally{whole=await recordingParts;}
#if !MAC
   if(recordingWatch?.Lost==true)reason??=FaultLabel(recordingWatch.Receipt);
#endif
   said(recordingFiles.Count);return reason==null&&whole;
  }catch(IOException e)when(e.Message==RecordingDestination.NoFrames){
   if(recordingFiles.Count>1){said(recordingFiles.Count-1);return reason==null&&whole;} // It ended before the first picture in a new file.
   if(reason==null)state.Text=T(RecordingDestination.NoFrames);
   else{recordingWatch=null;lastRecording=null;lastRecordStop=null;RecordingRefused(reason);} // There is no recording to check.
   return false;
  }
  catch(Exception e){
#if !MAC
   recordingWatch?.Fail(CaptureLoss.Writer);
#endif
   ForgetRecordingLimit();SayForRecording(T("The recording file could not be closed")+": "+Reason(e),true);return false;
  }
  finally{
#if !MAC
   KeepRecordingResult();
#endif
   recordingEnding=false;
  }
 }
}