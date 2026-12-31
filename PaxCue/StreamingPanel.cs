using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // A stream has one picture. It is drawn once and handed to every destination. What belongs to one destination is in its StreamRoute.
 readonly List<StreamRoute> streamRoutes=[];StreamRun? streamRun;
 Surface? streamSurface;DisplayProfile? streamProfile;Scene? streamStage;Plane? streamMask;
 readonly ProgramAudio streamAudio=new(AppPlaces.Helper("ProcessAudio"));
 readonly DispatcherTimer streamTimer=new();readonly Stopwatch streamClock=new();
 readonly TextBlock streamStatus=new(){Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,Text="Streaming off"};
 bool streamSetup,streamShutdown,streamWithAudio;StreamSettings? activeStreamSettings;
 /// <summary>What the operator reviewed, the same for every destination. Kept for this session, so that one of them can be started again.</summary>
 sealed record StreamRun(string Executable,string? EncoderDigest,CaptureChoice Target,StreamSettings Settings,bool Audio,bool Input,int InputGeneration,string[]? Outputs=null){
  /// <summary>Which enabling of the local input was agreed to. It can be enabled again while the stream goes on. Then the next question is about the new one, and it stays the same stream.</summary>
  public int InputGeneration{get;set;}=InputGeneration;
 }
 Func<string,string,StreamSettings,IStreamSender> openSender=(encoder,address,settings)=>new RtmpStream(encoder,address,settings);
 // For everything that only asks whether there is a stream. With one destination these are that one.
 StreamRoute? FirstRoute=>streamRoutes.FirstOrDefault(r=>r.Sender!=null)??streamRoutes.FirstOrDefault();
 IStreamSender? liveStream=>FirstRoute?.Sender;
 CaptureWatch? streamWatch=>FirstRoute?.Watch;
 CaptureReceipt? lastStream=>FirstRoute?.Last;
 CaptureStop? lastStreamStop{get=>FirstRoute?.Stop;set{if(FirstRoute is {} route)route.Stop=value;}}
 PcmFanout.Feed? streamInputFeed=>FirstRoute?.Input;
 bool streamOpening=>streamSetup||streamRoutes.Any(r=>r.Connecting);
 bool streamEnding=>streamRoutes.Any(r=>r.Ending);
 /// <summary>At least one destination takes pictures and its guard has not given it up.</summary>
 bool StreamSending=>streamRoutes.Any(r=>r.Sending);
 /// <summary>True when every destination of this stream was finished without a loss.</summary>
 Task<bool> streamFinalize=>Task.WhenAll(streamRoutes.Select(r=>r.Finalize)).ContinueWith(t=>t.Result.All(good=>good),TaskScheduler.Default);
 void InitStreaming(){
  streamTimer.Tick+=(_,_)=>StreamTick();
  audioInput.MuteChanged+=ObserveCaptureControls;
 }
 void StreamingPanel(){
  if(liveStream!=null){state.Text=T("Stop streaming before changing the connection.");return;}if(streamOpening||streamEnding||streamShutdown)return;
  var encoder=CurrentEncoder();
  if(encoder.Available&&encoder.Digest!=null)ShowStreamSetup(encoder.Path,encoder.Digest);
  else if(ChooseEncoder(this,encoder,true) is {} chosen)ShowStreamSetup(chosen.Path,chosen.Digest,chosen.Outputs);
 }
 void ShowStreamSetup(string executable,string? digest=null,string[]? outputs=null){
  var form=StreamSetupForm(executable,digest,outputs);
  if(verify){VerifyStreamForm(form,outputs!=null);return;}
  form.ShowDialog();
 }
 const string CannotSend="This FFmpeg cannot send to that destination. Change the encoder or the URL.";
 static CheckBox ExperimentalSrtChoice()=>ProductionField(new CheckBox{
  Content=T(ExperimentalSrt.Option),IsChecked=false,Foreground=TextMain,Margin=new Thickness(0,5,0,5)
 },ExperimentalSrt.Option,ExperimentalSrt.Warning);
 Window StreamSetupForm(string executable,string? digest=null,string[]? outputs=null){
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Live stream",panel,696,700);
  var session=mediaSession;
  var progress=ProductionStatus();
  var experimental=ExperimentalSrtChoice();panel.Children.Add(experimental);
  const string destinationWarning="The destination may be public. RTMP is unencrypted. Use RTMPS for privacy.";
  var safety=ProductionStatus(destinationWarning,Warn);panel.Children.Add(safety);
  var to=new DestinationList(this,w);panel.Children.Add(to.Face);
  StreamSettings[] qualities=[new(640,360,15,1000),new(),new(1920,1080,30,6000)];
  var quality=new ComboBox{ItemsSource=new[]{"360p  15 fps  (1.0 Mbps)","720p  24 fps  (3.0 Mbps)","1080p  30 fps  (6.0 Mbps)"},SelectedIndex=1};
  StreamSettings chosen()=>qualities[Math.Max(0,quality.SelectedIndex)];
  var routes=CaptureChoices();
  var route=new ComboBox{ItemsSource=routes,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};
  panel.Children.Add(ProductionPair("Output to stream",route,"Video quality / target bitrate",quality,242));
  var upload=Note("");panel.Children.Add(upload);
  void uploadState(){
   upload.Visibility=to.Count>1?Visibility.Visible:Visibility.Collapsed;
   upload.Text=string.Format(T("Two destinations use two encoders and need about {0} Mbps of upload."),StreamDestination.Upload(chosen(),to.Count).ToString("0.0"));
  }
  quality.SelectionChanged+=(_,_)=>uploadState();uploadState();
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
  var failing=Note("A capture or encoder failure stops the stream. Reconnect manually.");panel.Children.Add(failing);
  var feedback=ProductionStatus("",Warn);panel.Children.Add(feedback);to.Feedback=feedback;
  void go(bool keep){
   bool srt=experimental.IsChecked==true;
   var wanted=to.Judge(()=>{
    var all=StreamDestination.Check(to.Read());foreach(var one in all)ExperimentalSrt.CheckSelection(one.Uri,srt,keep);
    if(digest!=null&&outputs!=null&&all.Any(one=>!outputs.Contains(one.Uri.Scheme)))throw new InvalidDataException(CannotSend);
    return all;
   });
   var target=(CaptureChoice)route.SelectedItem;bool useAudio=withAudio.IsChecked==true,useInput=withInput.IsChecked==true;
   if(digest==null||outputs==null)throw new InvalidDataException(StreamingEncoder.Changed);
   string caution=srt?T(ExperimentalSrt.Warning)+"\n\n":"";
   if(srt&&cueStream!=null)caution+=T("Starting SRT clears slide permission to stream.")+"\n\n";
   if(!reviewStream(w,caution+StreamQuestion(wanted,target,useAudio,useInput,keep?"Let slides and macros send {0} to:":"Send {0} to:"),srt?ExperimentalSrt.Label:"Confirm live stream",
    srt?"Start SRT anyway":keep?"Keep ready for slides":"Start stream"))return;
   var settings=chosen();
   ResolveCaptureTarget(target);
   if(useInput&&(audioInput.Generation!=reviewedInput||!InputAudioAvailable))throw new InvalidOperationException(InputGone);
   if(session!=mediaSession||streamOpening||streamEnding||streamShutdown||liveStream!=null)
    throw new InvalidOperationException("Stop streaming before changing the connection.");
   var approval=ExperimentalSrt.Confirmed(wanted[0].Uri,ExperimentalSrt.Operation.Publish,srt);
   if(srt){cueStream=null;pendingStream=0;}
   to.Clear();w.Close();
   if(keep){
    cueStream=new(executable,wanted[0].Address,target,settings,useAudio,useInput,reviewedInput,digest,wanted[0].Name,wanted.ElementAtOrDefault(1));
    state.Text=string.Format(T("Slides can now start the stream to {0} until this workspace is closed."),string.Join(" + ",wanted.Select(one=>one.Name+" ("+StreamEndpoint.HostLabel(one.Uri)+")")));
   }else{
    StartStreaming(new StreamRun(executable,digest,target,settings,useAudio,useInput,audioInput.Generation,outputs),wanted,approval:approval);
    // The operator has just asked for two. Show both at once, without taking the keys that run the slides.
    if(wanted.Length>1&&streamRoutes.Count>1)ShowStreamDestinations(activate:false);
   }
  }
  var arm=ProductionButton("Keep ready for slides",feedback,()=>go(true));
  var start=Primary(ProductionButton("Start stream",feedback,()=>go(false)));
  panel.Children.Add(ProductionActions(Mini("Cancel",w.Close),arm,start));
  void Enable(){
   bool srt=experimental.IsChecked==true;
   start.IsEnabled=to.Filled&&digest!=null&&outputs!=null&&ExperimentalSrt.Supported(outputs,srt);
   arm.IsEnabled=start.IsEnabled&&!srt;
   experimental.IsEnabled=to.Count==1;
   failing.Text=T(to.Count>1?"If one destination fails, the other one goes on. Start the failed one again by hand.":"A capture or encoder failure stops the stream. Reconnect manually.");
   uploadState();
  }
  void SelectionChanged(){
   bool srt=experimental.IsChecked==true;to.UseSrt(srt);
   safety.Text=srt?T(ExperimentalSrt.Warning)+" "+T(ExperimentalSrt.ManualOnly):T(destinationWarning);
   feedback.Text=outputs!=null&&!ExperimentalSrt.Supported(outputs,srt)?
    T(srt?"This encoder cannot send SRT. Change the encoder.":"This encoder cannot send RTMP or RTMPS. Change the encoder."):"";
   feedback.Foreground=Warn;Enable();
  }
  experimental.Checked+=(_,_)=>SelectionChanged();experimental.Unchecked+=(_,_)=>SelectionChanged();
  to.Changed+=Enable;SelectionChanged();
  void Ready(StreamingEncoder.Checked encoder){
   executable=encoder.Path;digest=encoder.Digest;outputs=encoder.Outputs;
   progress.Text=encoder.Description;progress.Foreground=Good;progress.ToolTip=executable;
   SelectionChanged();
  }
  void ChangeEncoder(){
   var current=CurrentEncoder();
   if(ChooseEncoder(w,current,false) is {} result)Ready(result);
  }
  var change=ProductionField(Mini("Change encoder…",ChangeEncoder),"Change encoder…");
  panel.Children.Insert(0,ProductionLine(progress,change));
  var closed=new CancellationTokenSource();
  w.Closed+=(_,_)=>{closed.Cancel();closed.Dispose();to.Clear();};
  if(outputs!=null&&digest!=null)Ready(new(executable,digest,outputs));
  else if(executable.Length>0&&digest!=null){
   change.IsEnabled=false;progress.Text=T("Checking FFmpeg…");
   w.Loaded+=async (_,_)=>{
    var stop=closed.Token;
    try{
     var result=await Task.Run(()=>StreamingEncoder.CheckAsync(new(executable,digest),stop),stop);
     if(!stop.IsCancellationRequested)Ready(result);
    }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
    catch(InvalidDataException e){if(!stop.IsCancellationRequested){progress.Text=T(e.Message);progress.Foreground=Warn;}}
    finally{if(!stop.IsCancellationRequested)change.IsEnabled=true;}
   };
  }else progress.Text=T("Setup needed");
  return w;
 }
 /// <summary>What the operator agrees to: the output, each destination by name and server, and what is private about it. Never an address or a key.</summary>
 static string StreamQuestion(StreamDestination[] to,CaptureChoice target,bool useAudio,bool useInput,string ask){
  var lines=new List<string>{string.Format(T(ask),target.Name),""};
  foreach(var one in to){
   var uri=one.Uri;bool open=uri.Scheme=="rtmp"||uri.Scheme=="srt"&&!SrtEndpoint.HasEncryption(uri);
   lines.Add("•  "+one.Name+"    "+StreamEndpoint.HostLabel(uri)+(open?"\n    "+T("This connection is unencrypted."):""));
  }
  lines.Add("");
  if(target.Stage)lines.Add(T("Stage output may include private notes and upcoming slides."));
  if(useAudio)lines.Add(T("PaxCue's own sound is included."));
  if(useInput)lines.Add(T("The selected local audio input is included."));
  if(!useAudio&&!useInput)lines.Add(T("No audio selected. The stream will be silent."));
  return string.Join("\n",lines);
 }
 /// <summary>Changes with every stop of the whole stream, so that a start still waiting for the recorder or a destination ends too.</summary>
 int streamAttempt;
 /// <summary>How long a destination may take to answer, and how long a recording asked for at the same time waits for one before it starts alone.</summary>
 TimeSpan connectLimit=TimeSpan.FromSeconds(20),pairedConnect=TimeSpan.FromSeconds(2);
 const string StreamFailed="Stream could not start. Check encoder and destination; endpoint not logged.",InputGone="Selected audio input is no longer ready.";
 void StartStreaming(string executable,string endpoint,CaptureChoice target,StreamSettings settings,bool useAudio,bool useInput,Func<bool>? allowed=null,string? encoderDigest=null,ExperimentalSrt? approval=null,CaptureStart? together=null)=>
  StartStreaming(new StreamRun(executable,encoderDigest,target,settings,useAudio,useInput,audioInput.Generation),[new(T("Stream"),endpoint)],allowed,approval,together);
 /// <param name="together">For a recording asked for at the same time: one start time for both.</param>
 async void StartStreaming(StreamRun run,StreamDestination[] to,Func<bool>? allowed=null,ExperimentalSrt? approval=null,CaptureStart? together=null){
  try{
   if(streamShutdown||allowed?.Invoke()==false||streamOpening||streamEnding||liveStream!=null)return;
   streamNote=null;var before=streamRoutes.ToArray();var last=streamRun;StreamRoute[] routes=[..to.Select(one=>new StreamRoute(one))];
   streamRoutes.Clear();streamRoutes.AddRange(routes);streamRun=run;
   if(await OpenStream(run,routes,allowed,approval,together))return;
   // No encoder was started. This one needs a new review, so nothing of it is kept, and what was said about the last stream still holds.
   // Another workspace or operator meanwhile took these destinations along. Then the older ones do not come back with their keys either.
   if(routes.Any(r=>r.To==null)){foreach(var route in before)route.Forget();before=[..before.Where(r=>r.Failed)];}
   streamRoutes.Clear();streamRoutes.AddRange(before);streamRun=last;
  }finally{together?.StreamGone();}
 }
 /// <summary>One more destination for a stream that is set up, or one of them again. The operator has just agreed to it. Another one that is sending is left alone.</summary>
 async void StartDestination(StreamDestination to,StreamRoute? again=null){
  int at=again==null?streamRoutes.Count:streamRoutes.IndexOf(again);
  if(streamRun is not {} run||at<0||at>=StreamDestination.Most||again?.Busy==true||streamSetup||streamShutdown)return;
  streamNote=null;
  var route=new StreamRoute(to);if(again==null)streamRoutes.Add(route);else streamRoutes[at]=route;
  await OpenStream(run,[route],null,null,null,joins:true);
 }
 /// <returns>False if the desk could not be made ready, before any encoder was started.</returns>
 async Task<bool> OpenStream(StreamRun run,StreamRoute[] routes,Func<bool>? allowed,ExperimentalSrt? approval,CaptureStart? together,bool joins=false){
  var session=mediaSession;bool setup=true;streamSetup=true;
  // Until the encoders start, another workspace ends this, another operator does, who takes the destinations along (see ForgetCueCapture), and so does the end of a slide's permission.
  // From then on the destinations belong to the stream that runs. What takes the permission away from the next start, such as the loss of one of them or a click on a song, ends none.
  int attempt=streamAttempt;
  bool wanted()=>attempt==streamAttempt&&!streamShutdown&&routes.Any(r=>!r.Stopped)&&(!setup||session==mediaSession&&allowed?.Invoke()!=false&&routes.All(r=>r.To!=null));
  // Every destination has its own encoder. Once the desk is ready for them, nothing here holds up another start.
  void done(){if(setup){setup=false;streamSetup=false;}}
  bool withdrawn(){
   foreach(var route in routes)route.Stopped=true;
   done();ReleaseStream();if(!streamShutdown)ShowStreamStatus();
   return true;
  }
  if(streamSurface==null){streamWithAudio=run.Audio;streamStatus.Foreground=TextMuted;}
  try{
   var profile=ResolveCaptureTarget(run.Target);
   // A slide's approval stays tied to the reviewed binary as well as its route.
   // Keep it protected against replacement until every encoder has been created.
   if(run.EncoderDigest==null)throw new InvalidDataException(StreamingEncoder.Changed);
   using var held=await Task.Run(()=>StreamingEncoder.HoldAsync(run.Executable,run.EncoderDigest));
   if(!wanted())return withdrawn();
   ResolveCaptureTarget(run.Target);
   foreach(var one in StreamDestination.Check([..routes.Select(r=>r.To!)]))
    ExperimentalSrt.Require(one.Uri,ExperimentalSrt.Operation.Publish,approval,fromCue:allowed!=null);
   if(together!=null){
    streamStatus.Text=T("Starting");
    if(!await CaptureStart.WantedInTime(together.Recorder,wanted))return withdrawn();
    ResolveCaptureTarget(run.Target);
   }
   if(run.Audio&&!streamAudio.Running){
    streamStatus.Text=T("Starting PaxCue's sound…");await streamAudio.StartAsync();
    if(!wanted())return withdrawn();
    ResolveCaptureTarget(run.Target);
   }
   if(run.Input)CheckStreamInput(run);
   if(streamSurface==null){
    streamProfile=profile;streamStage=run.Target.ApprovedStage;streamMask=profile?.Look is string look?doc.Looks.Single(l=>l.Name==look).For(profile.Id):null;
    activeStreamSettings=run.Settings;streamWithAudio=run.Audio;
    streamSurface=new Surface(profile?.Stage??run.Target.Stage){Bus=media,LiveFrame=CurrentInput,SafeMargin=profile?.SafeMargin??0,OutputRotation=profile?.Rotate??0,OutputStyle=profile?.OutputStyle??"Program",Calibration=profile?.Calibration};
   }
   routes=[..routes.Where(r=>!r.Stopped)];
   foreach(var route in routes){route.Connecting=true;route.FromSlide=allowed!=null;}
   done();ShowStreamStatus();
   if(together!=null)_=Task.Delay(pairedConnect).ContinueWith(_=>together.StreamGone(),TaskScheduler.Default);
   await Task.WhenAll(routes.Select(route=>OpenRoute(route,run,wanted,together)));
   return true;
  }catch(Exception error){
   bool changed=false;
   try{ResolveCaptureTarget(run.Target);}catch(InvalidOperationException){changed=true;}
   string problem=error is InvalidOperationException{Message:InputGone}?InputGone:StreamFailed;
   if(error is InvalidDataException{Message:StreamingEncoder.Changed}){
    problem=T(StreamingEncoder.Changed);
    if(cueStream?.EncoderDigest==run.EncoderDigest){cueStream=null;pendingStream=0;}
   }
   if(changed)problem=T("Output changed. Review the destination before starting capture.");
   if(allowed!=null){cueStream=null;pendingStream=0;} // Any failure takes it away, so that a slide which comes round again does not try for ever.
   done();
   foreach(var route in routes){route.Connecting=false;route.Problem=problem;}
   if(joins){ReleaseStream();ShowStreamWarning();return true;}
   AbortStream(T(problem));
   if(allowed!=null)StreamRefused(T(problem));else state.Text=streamStatus.Text; // Nobody may be at the desk when a slide starts it.
   return false;
  }finally{done();}
 }
 void CheckStreamInput(StreamRun run){if(!InputAudioAvailable||run.InputGeneration!=audioInput.Generation)throw new InvalidOperationException(InputGone);}
 bool StreamBlack=>streamSurface!=null&&(ControlsFor(streamSurface,null)&CaptureIntent.AudienceBlack)!=0;
 /// <summary>
 /// Connects one destination and then starts its clock. An encoder needs a picture to begin and takes no other until its destination has answered.
 /// So it first gets one, the desk as it is now and without sound, which counts as the first picture. The clock and the guard start when the encoder reports progress.
 /// Until then the destination is connecting, however long that takes, and nothing else waits for it.
 /// </summary>
 async Task OpenRoute(StreamRoute route,StreamRun run,Func<bool> wanted,CaptureStart? together){
  bool asked()=>wanted()&&!route.Stopped;
  IStreamSender? sender=null;string? problem=null;string address=route.To!.Address;
  try{
   while(true){
    // Away from this thread, which may be drawing for another destination or a recording.
    sender=await Task.Run(()=>openSender(run.Executable,address,run.Settings));
    if(!asked())return;
    route.Sender=sender;bool black=StreamBlack;
    HandOver(route,1,StreamPicture([route],run.Settings),run.Settings);
    // An older picture must not follow after black was asked for. Then this connection is given up and made again with a black one.
    bool answered=await CaptureStart.Wanted(Task.WhenAny(sender.Connected,Task.Delay(connectLimit)),()=>asked()&&(black||!StreamBlack));
    if(!asked())return;
    if(answered&&sender.Connected is {IsCompletedSuccessfully:true,Result:true})break;
    if(answered){problem=StreamRoute.NoAnswer;return;}
    route.Sender=null;Discard(sender);sender=null;
   }
   ResolveCaptureTarget(run.Target);if(run.Input)CheckStreamInput(run);
   if(!sender.Running){problem=StreamRoute.NoAnswer;return;}
   // From here to the end nothing waits. The sound begins now, not with what was heard while connecting.
   if(streamWithAudio)route.App=streamAudio.Reader();
   if(run.Input)route.Input=audioInput.Subscribe();
   route.Level=NewLevel(streamWithAudio,run.Input);
   route.Watch=sender.ArmSafety(streamSurface!.OutputStyle=="Green-key lyrics");ObserveCaptureControls();
   if(!streamTimer.IsEnabled){streamTimer.Interval=TimeSpan.FromMilliseconds(1000d/run.Settings.Fps);streamClock.Restart();streamTimer.Start();}
   together?.StreamBegan(route.Watch.Started);
   if(ReferenceEquals(sender,liveStream))rehearsalTiming?.Mark("stream-start");
  }catch(InvalidOperationException error){
   // Words from anywhere else could hold the address and its key. These two are the desk's own.
   const string changed="Output changed. Review the destination before starting capture.";problem=error.Message==InputGone?InputGone:error.Message==T(changed)?changed:StreamFailed;
  }catch(Exception){problem=StreamFailed;}
  finally{
   route.Connecting=false;
   if(!route.Live){
    route.Sender=null;if(sender!=null)Discard(sender);
    if(problem!=null&&asked()){route.Problem=problem;cueStream=null;pendingStream=0;}
    else route.Stopped=true; // Given up without a stop of its own, for example by a slide before there was an encoder. Nothing is starting any more.
    route.DropSound();ReleaseStream();
   }
   if(!streamShutdown){if(route.Problem!=null)ShowStreamWarning();else ShowStreamStatus();}
  }
 }
 /// <summary>Ends a sender that never began. Ending a process can take a moment, so this thread does not wait for it.</summary>
 static void Discard(IStreamSender sender)=>_=Task.Run(()=>{sender.Abort();sender.Dispose();});
 void StreamTick(){
  if(streamSurface==null||activeStreamSettings is not StreamSettings settings)return;
  // Each destination is looked at by itself. One that is lost, closed or behind ends alone.
  var owed=new List<(StreamRoute Route,int Count)>();
  foreach(var route in streamRoutes.Where(r=>r.Live).ToArray()){
   var watch=route.Watch!;var sender=route.Sender!;var trace=ReferenceEquals(sender,liveStream)?rehearsalTiming:null;
   if(watch.Lost){trace?.Mark("stream-sample",watch.Due);StopRoute(route);continue;}
   if(!sender.Running||streamWithAudio&&!streamAudio.Running){Lose(route);continue;}
   int due=watch.Due,count=due-sender.Frames;if(count<=0)continue;
   trace?.Mark("stream-sample",due);
   if(count>CaptureWatch.MaxDue){watch.Fail(CaptureLoss.Late);StopRoute(route);continue;}
   owed.Add((route,count));
  }
  if(owed.Count==0)return;
  byte[] frame;
  try{frame=StreamPicture([..owed.Select(o=>o.Route)],settings);}
  catch{foreach(var (route,_) in owed)Lose(route);return;}
  foreach(var (route,count) in owed){
   try{HandOver(route,count,frame,settings);}
   catch{Lose(route);}
  }
  ShowStreamStatus(picture:true);
 }
 void Lose(StreamRoute route){route.Watch?.Fail(CaptureLoss.Source);StopRoute(route);}
 /// <summary>Draws the desk once as it is now, black and stage included. Every guard that gets the picture first notes the controls it is drawn under.</summary>
 byte[] StreamPicture(StreamRoute[] routes,StreamSettings settings){
  foreach(var route in routes)route.Watch?.Observe(ControlsFor(streamSurface!,route.Input),beginFrame:true);
  streamSurface!.Draw(OutputProjection.Apply(engine.State,streamProfile,streamStage,streamMask));
  return CaptureFrame(streamSurface,settings.Width,settings.Height);
 }
 /// <summary>Gives one destination the pictures it is owed. Each takes its own sound, muted if the input is. The picture that opens a connection has none.</summary>
 void HandOver(StreamRoute route,int count,byte[] frame,StreamSettings settings){
  var sender=route.Sender!;int due=sender.Frames+count;bool opening=route.Watch==null;
  var trace=ReferenceEquals(sender,liveStream)?rehearsalTiming:null; // A rehearsal follows one stream.
  double since=SoundSince(count,sender.Frames,settings.Fps,route.Watch is {} guard?(streamStopClock()-guard.Started)/(double)Stopwatch.Frequency:0);route.App?.Expect(since);route.Input?.Expect(since);
  for(int i=0;i<count;i++){
   trace?.Frame(true,due,frame);
   var app=route.App?.Pull(settings.PcmBytes)??new byte[settings.PcmBytes];
   var mixed=CaptureMix(app,route.Input,settings.PcmBytes);Hear(route.Level,mixed,app);
   if(opening&&streamRun?.Input==true)trace?.Mixed(true,mixed);
   sender.AddCapturedFrame(frame,mixed,route.App!=null&&route.Input!=null?app:null);
   trace?.Accepted(true,due);
  }
 }
 /// <summary>The time of a normal stop, on the clock the guards use.</summary>
 Func<long> streamStopClock=Stopwatch.GetTimestamp;
 /// <summary>The normal stop of every destination, for the operator and for cues, as EndRecording. AbortStream and every failure hand over nothing.</summary>
 void EndStreaming(long? taken=null){
  long at=CaptureStop.Moment(taken,streamStopClock());
  TakeLastPictures([..streamRoutes.Where(r=>r.Live)],at);StopStreaming();
 }
 /// <summary>The normal stop of one destination. Another one goes on.</summary>
 void EndRoute(StreamRoute route){
  if(route.Live)TakeLastPictures([route],streamStopClock());
  StopRoute(route);
 }
 /// <summary>What was still due at the stop. All of them share the one stop time and one drawing.</summary>
 void TakeLastPictures(StreamRoute[] routes,long at){
  if(streamSurface==null||activeStreamSettings is not {} settings)return;
  byte[]? frame=null;
  foreach(var route in routes){
   var sender=route.Sender!;var watch=route.Watch!;
   route.Stop=CaptureStop.Run(watch.Started,at,Stopwatch.Frequency,settings.Fps,
    ()=>watch is {Lost:false,Open:true}&&!streamShutdown&&sender.Running&&(!streamWithAudio||streamAudio.Running),()=>sender.Frames,()=>sender.Room,
    count=>HandOver(route,count,frame??=StreamPicture(routes,settings),settings),opened:1);
   CheckFinalAdmission(watch,route.Stop.Value);
  }
 }
 void StopStreaming(){
  streamAttempt++;
  foreach(var route in streamRoutes.ToArray())StopRoute(route);
 }
 void StopRoute(StreamRoute route){
  route.Stopped=true; // One that is still connecting sees this and ends by itself.
  if(!route.Live)return;
  var sender=route.Sender!;route.Watch!.Finish();
  route.Ending=true;route.Sender=null;route.DropSound();ReleaseStream();
  if(route.Failed)ShowStreamWarning();else ShowStreamStatus();
  route.Finalize=FinishRoute(route,sender);
 }
 /// <summary>Lets go of the picture and the sound once no destination uses them.</summary>
 void ReleaseStream(){
  if(streamSetup||streamRoutes.Any(r=>r.Sender!=null||r.Connecting))return;
  streamTimer.Stop();streamClock.Stop();streamSurface?.StopRenderingTimers();streamSurface=null;streamAudio.Stop();streamWithAudio=false;
 }
 async Task<bool> FinishRoute(StreamRoute route,IStreamSender sender){
  try{await sender.FinishAsync();}catch{route.Watch?.Fail(CaptureLoss.Writer);}
  route.Sent=sender.EncodedFrames;sender.Dispose();route.Ending=false;KeepStreamResult(route);
  if(route.Failed)ShowStreamWarning();else ShowStreamStatus();
  return !route.Failed;
 }
 /// <summary>Ends everything at once: closing, or a start that failed. Nothing more is handed over.</summary>
 void AbortStream(string? status=null){
  streamAttempt++;bool sent=false;
  foreach(var route in streamRoutes.ToArray()){
   route.Stopped=true;if(route.Sender is not {} sender)continue;
   sent|=route.Live;route.Sender=null;sender.Abort();sender.Dispose();route.DropSound();route.Finalize=Task.FromResult(false);KeepStreamResult(route);
  }
  streamTimer.Stop();streamClock.Stop();streamSurface?.StopRenderingTimers();streamSurface=null;streamAudio.Stop();streamWithAudio=false;
  streamStatus.Text=status??T("Streaming off");
  if(!sent)return;
  cueStream=null;pendingStream=0;
  if(StreamInterrupted&&!streamShutdown)ShowStreamWarning();
 }
}
