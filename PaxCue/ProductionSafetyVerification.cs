using System.IO;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 async Task<string> VerifyChartWorkflow(){
  var prior=doc;var id=playlist;var width=Width;var height=Height;
  async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();}
  async Task shots(string label){
   await settle();SaveVisual(label+".png",Host);
   Width=1060;Height=640;await settle();SaveVisual(label+"-compact.png",Host);
   Width=width;Height=height;await settle();
  }
  try{
   var show=SampleService();LoadWorkspace(show,show.Playlists[0].Id);SetlistView();engine.Take(3);
   return await VerifyCharts(settle,shots);
  }finally{
   if(activeEditorMode!=null)CloseMode();Width=width;Height=height;LoadWorkspace(prior,id);
  }
 }
 // Exercised by both the integrated verification and --verify --guard. No devices or endpoints.
 async Task<string> VerifyProductionSafety(){
  if(!verify||recorder!=null||liveStream!=null)throw new InvalidOperationException("Capture guard fixture needs an idle verification window.");
  VerifyCaptureMuteGate();VerifyInputMuteFeedback();VerifyCaptureHold();VerifySustainedIntervals();
#if !MAC
  VerifyCaptureWatch();
  await VerifyNormalStop();
  await VerifyStreamRoutes();
  await VerifyCaptureSound();
#endif
  var limits=await VerifyRecordingLimits();
  var old=doc;var selected=playlist;var prior=media.Volume;var muted=media.Muted;
  var folder=Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"capture-test-"+Guid.NewGuid().ToString("N"))).FullName;
  var path=Path.Combine(folder,"role.avi");
  var wave=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));
  async Task drain(){await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);}
  static void check(bool ok,string message){if(!ok)throw new InvalidOperationException("Production safety check failed • "+message);}
  try{
   // Two late ticks, a repeated timestamp and a long pause must all run in bounded time.
   long slot=0;
   check(AdvanceVideoSlot(TimeSpan.FromMilliseconds(35),ref slot)==1&&slot==1,"first frame");
   check(AdvanceVideoSlot(TimeSpan.FromMilliseconds(201),ref slot)==5&&slot==6,"drop missed frames without a catch-up loop");
   check(AdvanceVideoSlot(TimeSpan.FromMilliseconds(202),ref slot)==0&&slot==6,"no duplicate frame");
   check(AdvanceVideoSlot(TimeSpan.FromSeconds(120),ref slot)==30&&slot==3600,"bound the audio backlog");
   check(AdvanceVideoSlot(TimeSpan.FromMilliseconds(120034),ref slot)==1&&slot==3601,"recover normal frame cadence");

   var audience=new DisplayProfile(Guid.NewGuid(),"House",false);
   var clear=new ClearProfile(Guid.NewGuid(),"Stop tracks and effects",Plane.None,StopAudio:true);
   var effect=new MediaPlaylist(Guid.NewGuid(),"Cue effect",true,false,[new(Guid.NewGuid(),wave)],Effects:true);
   var quiet=new ClearProfile(Guid.NewGuid(),"Stop timelines",Plane.None,StopAutomation:true);
   var show=SampleService() with{Displays=[audience],ClearProfiles=[clear,quiet],MediaPlaylists=[effect],MediaPaths=[wave]};
   LoadWorkspace(show,show.Playlists[0].Id);media.SetVolume(0,true);engine.Take(0);await drain();
   var choice=CaptureChoices().Single(c=>c.Id==audience.Id);
   check(ResolveCaptureTarget(choice)==audience,"approved audience output");
   bool refused(CaptureChoice c){try{ResolveCaptureTarget(c);return false;}catch(InvalidOperationException){return true;}}
   foreach(var changed in new[]{audience with{Enabled=false},audience with{Rotate=180},audience with{Stage=true}}){
    Rebase(show with{Displays=[changed]});check(refused(choice),"reject a disabled, modified or reassigned route");
   }
   BeginRecording(path,false,false,choice);
   check(recorder==null&&!recordingOpening&&!File.Exists(path),"stale audience recording must never write a private stage picture");
   // The executable deliberately does not exist. Endpoint is loopback and must never be opened.
   var missing=Path.Combine(folder,"no-encoder.exe");
   var endpoint="rtmp://127.0.0.1:1/test/fixture";
   StartStreaming(missing,endpoint,choice,new StreamSettings(),false,false);
   check(liveStream==null&&!streamOpening&&streamStatus.Text==T("Output changed. Review the destination before starting capture."),"destination refused before stream creation");
   var layout=new StageTemplate("Approved confidence",Scene.Text("Public stage text"));
   var stage=new DisplayProfile(Guid.NewGuid(),"Confidence",true,StageLayout:layout.Name);
   var stageShow=show with{Displays=[audience,stage],StageTemplates=[..show.StageTemplates??[],layout]};
   Rebase(stageShow);
   var stageChoice=CaptureChoices().Single(c=>c.Id==stage.Id);
   check(ResolveCaptureTarget(stageChoice)==stage&&stageChoice.ApprovedStage==layout.Layout,"reviewed layout is available");
   cueRecording=new(folder,false,stageChoice);cueStream=new(missing,endpoint,choice,new StreamSettings(),false,false);
   var privateScene=layout.Layout with{Elements=[new(Guid.NewGuid(),ShapeType.Text,"",80,60,1760,120,Binding:"Notes")]};
   Rebase(stageShow with{StageTemplates=[..show.StageTemplates??[],layout with{Layout=privateScene}]});
   check(refused(stageChoice)&&!refused(choice)&&cueRecording==null&&cueStream!=null,"editing a same-name stage template must invalidate that approval only");
   Rebase(show);await drain();
   // Another process can occupy a generated path during async audio setup.
   var stamp=DateTime.Now;
   var race=CueRecordingPath(folder,stamp);
   var saveDialog=new RecordingDestination(race);
   File.WriteAllText(race,"Fixture from the other process");
   try{
    check(CueRecordingPath(folder,stamp)!=race,"generated names never collide");
    bool refusedLatePath=false;
    try{using var writer=new Mp4Writer(saveDialog,AppPlaces.Helper("MediaEncoder"));}catch(IOException e){refusedLatePath=e.Message.Contains("changed during setup");}
    check(refusedLatePath&&File.ReadAllText(race)=="Fixture from the other process","a manual recording must not adopt a file created after the Save dialog");
    BeginRecording(race,false,false,choice,()=>true);
    check(recorder==null&&!recordingOpening&&File.ReadAllText(race)=="Fixture from the other process","automatic capture must never replace an occupied name");
   }finally{File.Delete(race);}
   var original=engine.State;
   var rec=new CueRecording(folder,false,choice);
   var stream=new CueStream(missing,endpoint,choice,new StreamSettings(),false,false);
   cueRecording=rec;cueStream=stream;streamStatus.Text="Fixture idle";
   void starts()=>engine.Execute(new CueAction(ActionKind.StartRecording),new CueAction(ActionKind.StartStream));
   void idle(string stage)=>check(recorder==null&&!recordingOpening&&liveStream==null&&!streamOpening&&
    streamStatus.Text=="Fixture idle"&&!Directory.EnumerateFiles(folder).Any(),stage);
   // Even the original public preview API must reject a saved SRT URL
   // before finding a decoder, stopping an input or opening a listener.
   using(var blockedPreview=new NetworkVideoBus()){
    foreach(bool listen in new[]{false,true}){
     bool blocked=false;
     try{blockedPreview.Start(missing,"srt://127.0.0.1:9000",listen);}
     catch(InvalidDataException error){blocked=error.Message==ExperimentalSrt.Disabled;}
     check(blocked&&!blockedPreview.Running&&blockedPreview.Latest==null,"no automatic SRT preview or listener");
    }
   }
   cueStream=stream with{Endpoint="SRT://127.0.0.1:9000"};
   engine.Execute(new CueAction(ActionKind.StartStream));
   check(cueStream==null&&pendingStream==0,"a stale SRT approval must be revoked before dispatch");
   await drain();idle("an SRT cue cannot open an encoder");
   var generation=audioInput.Generation;
   cueStream=stream with{Input=true,InputGeneration=generation};
   engine.Execute(new CueAction(ActionKind.StartStream));
   check(pendingStream>0,"stream start awaits dispatch");
   StopAudioInput();
   check(cueStream==null&&pendingStream==0&&generation!=audioInput.Generation,"stopping the input revokes its pending approval");
   await drain();idle("revoked input cannot open an encoder");
   cueStream=stream with{Input=true,InputGeneration=generation};
   engine.Execute(new CueAction(ActionKind.StartStream));
   check(pendingStream==0,"an old input approval cannot attach to a new device generation");
   cueStream=stream;StopAudioInput();
   check(cueStream==stream,"a silent stream does not require an input grant");
   // The same for a recording.
   cueRecording=rec with{Input=true,InputGeneration=audioInput.Generation};check(!new AudioPreviewSession(this).CanPreview,"a preview could replace an input that slides may record");
   engine.Execute(new CueAction(ActionKind.StartRecording));check(pendingRecording>0,"recording start awaits dispatch");
   StopAudioInput();check(cueRecording==null&&pendingRecording==0,"stopping the input revokes the recording permission for it");await drain();idle("a revoked input cannot open a recording");
   cueRecording=rec;StopAudioInput();check(cueRecording==rec,"a recording without the input does not require an input grant");
   starts();ForgetCueCapture();
   // Same field values with new identities simulate revocation followed by a new approval.
   cueRecording=rec with{};cueStream=stream with{};await drain();idle("revoked grants stay revoked");
   engine.Execute(new CueAction(ActionKind.StartRecording),new CueAction(ActionKind.StopRecording),
    new CueAction(ActionKind.StartStream),new CueAction(ActionKind.StopStream));
   await drain();idle("stop in same cue supersedes pending start");
   starts();StopAutomation();await drain();idle("stop automation cancels pending capture");
   // Another list, an edit or a group of layers to clear stops what runs by itself, because that would go on at the wrong place. What a slide has asked for has nothing to do with it.
   foreach(var (what,act) in new (string,Action)[]{("another list",SetlistView),("an edit",()=>Edit(engine.Sequence[^1],p=>p with{Title=p.Title+" 2"}))}){
    starts();autoFollow.Arm(engine);act();check(!autoFollow.Armed&&pendingRecording>0&&pendingStream>0&&cueRecording!=null&&cueStream!=null,what+" cancels what a slide has asked for");
    StopAutomation();await drain();idle("stop automation after "+what);
   }
   bool stopped=false,kept=false;autoFollow.Arm(engine);engine.Execute(new CueAction(ActionKind.ClearProfile,Argument:quiet.Id.ToString()));
   _=Dispatcher.BeginInvoke(new Action(()=>{stopped=!autoFollow.Armed;kept=pendingRecording>0&&pendingStream>0;StopAutomation();}));starts();await drain();
   check(stopped&&kept,"a group that stops timelines cancels what a slide has asked for");idle("stop automation after a group to clear");
   // A slide whose recording folder is gone says so.
   cueRecording=rec with{Folder=Path.Combine(folder,"gone")};engine.Execute(new CueAction(ActionKind.StartRecording));await drain();string gone=T("Recording folder is unavailable. Choose it again.");
   check(recordingNotes is [{Title:"Recording did not start"} told]&&told.Text==gone&&state.Text==T("Recording did not start")+": "+gone,"a recording folder that is gone: "+state.Text);idle("a recording folder that is gone");
   ForgetCaptureNotes();cueRecording=rec;
   starts();LoadWorkspace(show,show.Playlists[0].Id);await drain();idle("workspace switch cancels pending capture");
   check(cueRecording==null&&cueStream==null,"workspace cannot inherit permission");
   check(ReferenceEquals(original.Current,engine.State.Current)&&original.TakeSerial==engine.State.TakeSerial,"capture controls never replay a cue");

#if !MAC
   // Tunnel keyboard events through actual WPF windows without touching desktop focus.
   static bool key(System.Windows.UIElement target,Key which){
    var source=System.Windows.PresentationSource.FromVisual(target)??throw new InvalidOperationException("Missing secondary window source");
    var args=new KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,source,Environment.TickCount,which){RoutedEvent=System.Windows.UIElement.PreviewKeyDownEvent};
    target.RaiseEvent(args);return args.Handled;
   }
   void safety(System.Windows.UIElement element){
    var steady=engine.State;
    check(key(element,Key.F8)&&engine.State.AudienceBlack!=steady.AudienceBlack&&key(element,Key.F8)&&engine.State.AudienceBlack==steady.AudienceBlack,"blackout and restore from a secondary window");
    autoFollow.Arm(engine);check(key(element,Key.F10)&&!autoFollow.Armed,"stop automation from a secondary window");
    check(key(element,Key.F9)&&!engine.State.Layers.ContainsKey(Plane.Slide)&&engine.State.TakeSerial==steady.TakeSerial,"clear slides without advancing");
   }
   LiveDrawing();
   try{
    await drain();
    var penSize=Within<System.Windows.Controls.ComboBox>(drawingWindow!).Single();
    var current=engine.State;
    key(penSize,Key.Right);key(penSize,Key.Space);
    check(ReferenceEquals(engine.State,current),"pen control keyboard navigation cannot take a cue");
    safety(penSize);
   }finally{drawingWindow?.Close();}
   engine.Take(0);
   var (sheet,answer)=MessageBox.Make(this,"Confirm the synthetic destination?","Rehearsal",
    System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Warning,System.Windows.MessageBoxResult.No);
   sheet.Opacity=0;sheet.ShowActivated=false;sheet.Show();
   try{
    await drain();
    var defaultButton=Within<System.Windows.Controls.Button>(sheet).Single(b=>b.IsDefault);
    check(defaultButton.Content?.ToString()==T("No"),"explicit confirmation required");
    safety(defaultButton);
   }finally{sheet.Close();}
   check(answer()!=System.Windows.MessageBoxResult.Yes,"closing the sheet must never publish");
#endif
   var picture=new Scene("Picture",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,1920,1080,"#193245")]);
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,picture));var held=engine.State.Layers[Plane.Media];
   var token=Guid.NewGuid();media.PlayAudio(wave,token:token);media.PlayEffect(wave);check(media.EffectCount==1&&media.AudioToken==token,"muted soundtrack plus effect");
   engine.Execute(new CueAction(ActionKind.ClearProfile,Argument:clear.Id.ToString()));await drain();
   check(media.AudioToken==Guid.Empty&&media.EffectCount==0&&media.TailCount==0&&ReferenceEquals(engine.State.Layers[Plane.Media],held),"clear audio and effects without touching pictures");
   var play=new CueAction(ActionKind.StartMediaPlaylist,Argument:effect.Id.ToString());
   engine.Execute(play);StopProgramAudio();await drain();check(media.EffectCount==0,"clear wins over queued playback");
   engine.Execute(play);await drain();check(media.EffectCount==1,"new playback still works");
   StopProgramAudio();check(media.EffectCount==0,"operator stop includes effects");
   engine.Execute(play);LoadWorkspace(show,show.Playlists[0].Id);await drain();
   check(media.EffectCount==0,"a queued effect must not transfer between workspaces");
   return "capture destination, stage edits, input changes, path conflicts, secondary-window safety keys, pen navigation, queued start cancellation, same-cue stops, silent effect and audio clears, workspace isolation, delayed frame scheduling, normal and emergency stop verified. "+limits;
  }finally{
   ForgetCueCapture();ForgetCaptureNotes();StopProgramAudio();media.SetVolume(prior,muted);streamStatus.Text=T("Streaming off");
   if(recorder!=null)StopRecording();await recordingFinalize;
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));
   LoadWorkspace(old,selected);if(engine.Sequence.Count!=0)engine.Take(0);await drain();
   if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
  }
 }
}
