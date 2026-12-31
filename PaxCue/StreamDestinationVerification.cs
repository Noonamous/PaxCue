#if !MAC
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;

// Several destinations at once, tried on the desk itself: its form, its review, its tick, its stops and its window. The senders are made up, so nothing connects anywhere.
public partial class MainWindow{
 /// <summary>Moves only when told. It counts as the computer's clock does and lies in the past, so a stop is never in the future.</summary>
 sealed class RouteClock:TimeProvider{
  long now=Stopwatch.GetTimestamp()-3600*Stopwatch.Frequency;
  public override long TimestampFrequency=>Stopwatch.Frequency;
  /// <summary>A little later at every look, so that two looks are never taken for one.</summary>
  public override long GetTimestamp()=>Interlocked.Increment(ref now);
  /// <summary>Until the next picture is due. Rounded up, never short of it.</summary>
  internal void Picture(int fps)=>Interlocked.Add(ref now,(Stopwatch.Frequency+fps-1)/fps);
 }
 /// <summary>A sender without a process. It keeps what would have left this computer. Its guard is the real one.</summary>
 sealed class TestSender(string address,StreamSettings settings,RouteClock clock):IStreamSender{
  const int Queue=8; // As many as the real one holds.
  readonly TaskCompletionSource<bool> connected=new(TaskCreationOptions.RunContinuationsAsynchronously);
  readonly Queue<(byte[] Video,byte[] Audio,byte[]? App)> waiting=new();
  CaptureWatch? watch;bool closing;
  internal string Address{get;}=address;
  internal readonly List<(byte[] Video,byte[] Audio)> Sent=[];
  internal TaskCompletionSource? Hold; // For a sender that takes its time to finish.
  internal volatile bool Exited,Aborted,Disposed,Blocked;
  internal void Answer(bool accepted=true){if(!accepted)Exited=true;connected.TrySetResult(accepted);}
  internal bool Black(int at)=>Sent[at].Video.AsSpan().IndexOfAnyExcept((byte)0)<0;
  public Task<bool> Connected=>connected.Task;
  public int Frames{get;private set;}
  public int EncodedFrames=>connected.Task is {IsCompletedSuccessfully:true,Result:true}?Sent.Count:0;
  public int Room=>Queue-waiting.Count;
  public bool Running=>!closing&&watch?.Open!=false&&!Exited;
  public string Status=>watch?.Lost==true?"Stream interrupted. Check the receiver.":"Encoder sending program frames";
  public CaptureWatch ArmSafety(bool greenKey){
   if(watch!=null||Frames!=1||!connected.Task.IsCompleted||!Running)throw new InvalidOperationException("Stream must be armed before capture");
   return watch=new CaptureWatch(settings.Fps,()=>{},()=>Exited,()=>Exited=true,settings,clock,greenKey,opened:Frames);
  }
  public void AddCapturedFrame(byte[] video,byte[] pcm,byte[]? appOnly){
   if(!Running)throw new IOException("Stream encoder is not running");
   bool add(){if(waiting.Count==Queue)return false;waiting.Enqueue((video,pcm,appOnly));return true;}
   if(!(watch is {} guard?guard.Offer(add):add()))throw new IOException("Stream could not keep up. Lower quality or check connection.");
   Frames++;Write();
  }
  void Write(){
   while(!Blocked&&waiting.TryDequeue(out var p)){
    if(watch is not {} guard)Sent.Add((p.Video,p.Audio));
    else if(!guard.WriteLive(p.Video,p.Audio,p.App,(v,a)=>Sent.Add((v,a))))break;
   }
  }
  public async Task FinishAsync(){
   closing=true;watch?.Finish();
   if(Hold!=null)await Hold.Task;
   if(!Blocked){Write();watch?.ClosePicture((v,a)=>Sent.Add((v,a)));}
   if(Blocked||watch?.Lost==true){Abort();throw new IOException("Stream interrupted. Check the receiver.");}
   watch?.Closed();Exited=true;
  }
  public void Abort(){Aborted=closing=true;watch?.Cancel();waiting.Clear();Exited=true;}
  public void Dispose(){if(Disposed)return;Disposed=true;if(!Exited)Abort();}
 }
 /// <summary>Everything a check of the routes needs, and the way back.</summary>
 sealed class RouteDesk{
  readonly MainWindow desk;readonly Func<string,string,StreamSettings,IStreamSender> sender;readonly Func<Window,string,string,string,bool> review;readonly Func<long> stop;readonly TimeSpan limit;readonly CueStream? grant;
  internal readonly RouteClock Clock=new();
  internal readonly List<TestSender> Opened=[];
  internal readonly StreamSettings Settings=new(640,360,15,800);
  internal readonly StreamDestination Alpha=new("Alpha","rtmp://127.0.0.1:9/live/synthetic-key-alpha"),Beta=new("Beta","rtmps://127.0.0.1:9/live/synthetic-key-beta");
  internal readonly StreamRun Run;
  /// <summary>Every text the operator, a tooltip or a screen reader got to see. In the end none of them may hold a key.</summary>
  internal readonly HashSet<string> Said=[];
  internal readonly List<string> Asked=[];
  internal bool Yes=true;
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Stream destinations check failed. "+what);}
  internal RouteDesk(MainWindow desk){
   this.desk=desk;(sender,review,stop,limit,grant)=(desk.openSender,desk.reviewStream,desk.streamStopClock,desk.connectLimit,desk.cueStream);
   // A file with the right name. It is hashed and never started.
   var program=Path.Combine(Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"routes-"+Guid.NewGuid().ToString("N"))).FullName,"ffmpeg.exe");
   File.WriteAllText(program,"Not a program");
   Run=new(program,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(program))),new CaptureChoice(null,false,T("Audience program")),Settings,false,false,desk.audioInput.Generation,["rtmp","rtmps"]);
   desk.openSender=(_,address,settings)=>{var made=new TestSender(address,settings,Clock);lock(Opened)Opened.Add(made);return made;};
   desk.reviewStream=(_,question,title,yes)=>{Asked.Add(question);Said.Add(question);Said.Add(title);Said.Add(yes);return Yes;};
   desk.streamStopClock=Clock.GetTimestamp;
  }
  /// <summary>A slide's permission for both. Every loss has to withdraw it.</summary>
  internal CueStream Permission()=>new(Run.Executable,Alpha.Address,Run.Target,Settings,false,false,0,Run.EncoderDigest,Alpha.Name,Beta);
  internal StreamState State(string name)=>Route(name).State;
  /// <summary>Whatever else happens, a route that is sending has one picture for every one that was due, and its guard is content.</summary>
  internal void Whole(params StreamDestination[] sending){foreach(var to in sending){var route=Route(to.Name);check(route.Sending&&route.Sender!.Frames==Math.Max(1,route.Watch!.Due)&&Of(to).Sent.Count==route.Sender.Frames,to.Name+" lost a picture or was given one too many");}}
  internal async Task Start(StreamRun run,params StreamDestination[] to){
   int before=Opened.Count;desk.StartStreaming(run,to);
   await Until(()=>Opened.Count==before+to.Length&&desk.streamRoutes.All(r=>r.Sender!=null),"one encoder for each destination");
  }
  internal async Task Answered(params StreamDestination[] to){foreach(var one in to)Of(one).Answer();await Until(()=>to.All(one=>Route(one.Name).Live),"a connection");}
  internal void Idle(string what)=>check(desk.liveStream==null&&!desk.streamOpening&&desk.streamSurface==null&&!desk.streamTimer.IsEnabled&&!desk.StreamSending&&desk.streamRoutes.All(r=>!r.Busy),what+": something is still running");
  internal TestSender Of(StreamDestination to){lock(Opened)return Opened.Last(s=>s.Address==to.Address);}
  internal int Count(StreamDestination to){lock(Opened)return Opened.Count(s=>s.Address==to.Address);}
  internal StreamRoute Route(string name)=>desk.streamRoutes.Single(r=>r.Name==name);
  /// <summary>Lets the desk work until something is so. The time limit is only there to end a check that is wrong.</summary>
  internal async Task Until(Func<bool> done,string what){
   var waited=Stopwatch.StartNew();
   while(!done()){check(waited.Elapsed<TimeSpan.FromSeconds(10),what+" did not happen");await Task.Delay(5);}
   Listen();
  }
  /// <summary>As many pictures as the clock makes due, one after the other, for the stream and for a recording beside it.</summary>
  internal void Pictures(int count){for(int i=0;i<count;i++){Clock.Picture(Settings.Fps);desk.StreamTick();desk.RecordFrame();}Listen();}
  internal void Listen(){
   desk.SyncToolbar();
   foreach(var text in new[]{desk.streamStatus.Text,desk.state.Text,desk.StreamWarning(),desk.LiveControlStatus(),desk.captureToolbarLabel,desk.liveTool!.ToolTip as string,AutomationProperties.GetItemStatus(desk.liveTool)})Said.Add(text??"");
   foreach(var row in desk.HealthRows()){Said.Add(row.Value);Said.Add(row.Detail);}
   foreach(var route in desk.streamRoutes)foreach(var text in new[]{route.ToString()!,route.Name,route.Host,route.Problem??"",$"{route.To}"})Said.Add(text);
   if(desk.streamWindow!=null)Listen(desk.streamWindow);
   Said.Add($"{desk.streamRun} {desk.cueStream}");
  }
  internal void Listen(Window w){
   foreach(var part in Within<FrameworkElement>(w)){
    if(part is TextBlock words)Said.Add(words.Text);if(part is TextBox box)Said.Add(box.Text);
    foreach(var text in new[]{part.ToolTip as string,AutomationProperties.GetName(part),AutomationProperties.GetHelpText(part),AutomationProperties.GetItemStatus(part)})Said.Add(text??"");
   }
  }
  internal async Task Close(){
   if(desk.liveStream!=null||desk.streamOpening)desk.AbortStream();
   await desk.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
   desk.streamWindow?.Close();desk.streamRoutes.Clear();desk.streamRun=null;desk.activeStreamSettings=null;desk.pendingStream=0;desk.ShowStreamStatus();
   (desk.openSender,desk.reviewStream,desk.streamStopClock,desk.connectLimit,desk.cueStream)=(sender,review,stop,limit,grant);
   desk.ForgetCaptureNotes();if(desk.engine.State.AudienceBlack)desk.engine.Blackout();desk.SyncToolbar();
  }
 }
 string CaptureLabel(){SyncToolbar();return ((TextBlock)((StackPanel)liveTool!.Content).Children[1]).Text;}

 /// <summary>What two destinations share and what they never share. For --guard and --destinations.</summary>
 async Task VerifyStreamRoutes(){
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Stream destinations check failed. "+what);}
  check(verify&&streamRoutes.Count==0&&!streamOpening&&!streamEnding&&recorder==null&&!recordingEnding,"an idle verification window is needed");
  var quality=(captureWidth,captureHeight,captureFps);var kept=(lastRecording,lastRecordStop,cueRecording);
  var at=new RouteDesk(this);var (alpha,beta)=(at.Alpha,at.Beta);
  CueStream allowed()=>at.Permission();StreamState state(string name)=>at.State(name);void whole(params StreamDestination[] sending)=>at.Whole(sending);void idle(string what)=>at.Idle(what);
  Task start(params StreamDestination[] to)=>at.Start(at.Run,to);Task answered(params StreamDestination[] to)=>at.Answered(to);
  void paint(string hex)=>engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic frame",[],hex)));
  try{
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name));if(engine.State.AudienceBlack)engine.Blackout();paint("#C02010");

   // Connecting is not sending. One picture opens each connection, and the clock of a destination begins when it answers.
   cueStream=allowed();await start(alpha,beta);
   check(at.Opened.All(s=>s.Sent.Count==1&&!s.Black(0)&&s.Sent[0].Audio.All(b=>b==0)),"exactly one picture without sound opens a connection");
   at.Clock.Picture(1);at.Pictures(3);
   check(!StreamSending&&state("Alpha")==StreamState.Connecting&&state("Beta")==StreamState.Connecting&&at.Opened.All(s=>s.Frames==1)&&CaptureLabel()==T("Starting"),"a destination that has not answered is shown or counted as sending");
   check(at.Said.All(t=>!t.Contains(T("Sending"))&&!t.Contains("Encoder sending")),"connecting is called sending");
   await answered(alpha);
   check(StreamSending&&state("Beta")==StreamState.Connecting&&CaptureLabel()==T("Streaming")+" 1/2","one of two is sending");
   at.Pictures(20);whole(alpha);
   check(at.Route("Alpha").Sender!.Frames==20&&at.Of(beta).Frames==1,"one destination waited for the other");
   await answered(beta);at.Pictures(10);whole(alpha,beta);
   check(at.Route("Alpha").Sender!.Frames==30&&at.Route("Beta").Sender!.Frames==10&&CaptureLabel()==T("Streaming")+" 2/2","each counts on its own clock");
   check(ReferenceEquals(at.Of(alpha).Sent[^1].Video,at.Of(beta).Sent[^1].Video),"the picture is drawn once for both");
   check(cueStream!=null&&!StreamInterrupted,"a good start keeps the slide's permission");

   // A recording beside them, with its own guard on the same clock.
   (captureWidth,captureHeight,captureFps)=(64,36,at.Settings.Fps);
   var file=new StopRecorder(100_000,-1);
   recordingProfile=null;recordingStage=null;recordingMask=null;recordingPath=null;recordingWithAudio=recordingWithAppAudio=false;lastRecordStop=null;
   recordSurface=new Surface(false){Bus=media,LiveFrame=CurrentInput};recorder=file;var fileGuard=recordingWatch=new CaptureWatch(captureFps,()=>{},time:at.Clock);file.Offer=fileGuard.Offer;ObserveCaptureControls();
   void recorded()=>check(recorder==file&&!RecordingInterrupted&&file.Frames==fileGuard.Due,"the recording lost a picture");
   at.Pictures(5);recorded();whole(alpha,beta);

   // Black reaches both. Each says so by itself, and the desk repeats the one that is least far.
   at.Of(beta).Blocked=true;engine.Blackout();at.Pictures(1);
   check(at.Of(alpha).Black(at.Of(alpha).Sent.Count-1)&&ControlStep(at.Route("Alpha"))==ControlSteps[3]&&ControlStep(at.Route("Beta"))==ControlSteps[2]&&LiveControlStatus()==T(ControlSteps[2]),"black written for one was reported for both");
   at.Of(beta).Blocked=false;at.Pictures(1);
   check(at.Of(beta).Black(at.Of(beta).Sent.Count-1)&&LiveControlStatus()==T(ControlSteps[3]),"black on both");
   whole(alpha,beta);recorded();
   engine.Blackout();at.Pictures(1);check(!at.Of(alpha).Black(at.Of(alpha).Sent.Count-1)&&!at.Of(beta).Black(at.Of(beta).Sent.Count-1),"black released on both");

   // One is lost. The other and the recording do not miss a picture, slides may no longer start a stream, and nothing starts again by itself.
   int opened=at.Opened.Count;at.Of(alpha).Exited=true;at.Pictures(3);
   check(state("Alpha") is StreamState.Interrupted or StreamState.Finishing&&StreamSending&&StreamInterrupted&&cueStream==null&&pendingStream==0,"a lost destination");
   await at.Until(()=>!at.Route("Alpha").Ending,"the end of the lost destination");
   whole(beta);recorded();at.Pictures(30);whole(beta);recorded();
   check(at.Opened.Count==opened&&state("Alpha")==StreamState.Interrupted&&CaptureLabel().Contains(" 1/2"),"a lost destination started again by itself, or is still counted");
   check(StreamWarning().StartsWith("Alpha: ",StringComparison.Ordinal)&&StreamWarning().Contains(string.Format(T("{0} is still being sent."),"Beta"))&&HealthRows().Count(r=>r.Name=="Stream"&&r.Ink==Bad)==1,"the warning names the lost one and the one that goes on");

   // Again, by hand. Beta is not touched while Alpha connects, not even when black is pressed meanwhile.
   var lost=at.Route("Alpha");StartDestination(alpha,lost);
   await at.Until(()=>at.Opened.Count==opened+1&&at.Route("Alpha").Sender!=null,"a new encoder for the lost destination");
   check(streamRoutes.Count==2&&streamRoutes[0].Name=="Alpha"&&!ReferenceEquals(streamRoutes[0],lost)&&state("Alpha")==StreamState.Connecting,"it keeps its place");
   at.Pictures(4);whole(beta);
   var early=at.Of(alpha);check(!early.Black(0),"the picture that opened it");
   engine.Blackout();await at.Until(()=>at.Count(alpha)==3&&at.Route("Alpha").Sender==at.Of(alpha),"a new connection under black");
   await at.Until(()=>early.Aborted&&early.Disposed,"the end of the older connection");
   check(early.Sent.Count==1&&at.Of(alpha).Black(0)&&at.Of(alpha).Sent.Count==1&&state("Alpha")==StreamState.Connecting,"an older picture stayed on its way after black was asked for");
   early.Answer();await answered(alpha);at.Pictures(3);whole(alpha,beta);recorded();
   check(at.Of(alpha).Sent.TakeLast(3).All(p=>p.Video.All(b=>b==0))&&!StreamInterrupted&&cueStream==null,"it is sending again under black, without a permission for slides");
   engine.Blackout();at.Pictures(2);whole(alpha,beta);

   // One that cannot keep up is given up when its queue is full. Again the others do not notice.
   var slow=at.Of(beta);slow.Blocked=true;at.Pictures(12);
   await at.Until(()=>!at.Route("Beta").Ending,"the end of the slow destination");
   check(state("Beta")==StreamState.Interrupted&&slow.Aborted&&at.Route("Beta").Last?.Loss==CaptureLoss.QueueFull,"a destination that cannot keep up");
   whole(alpha);recorded();

   // One is stopped by hand: its last pictures go out, and the other one goes on.
   StartDestination(beta,at.Route("Beta"));await at.Until(()=>at.Route("Beta").Sender!=null,"a third encoder for Beta");await answered(beta);at.Pictures(6);whole(alpha,beta);
   var closing=at.Of(beta);closing.Hold=new(TaskCreationOptions.RunContinuationsAsynchronously);at.Clock.Picture(at.Settings.Fps);EndRoute(at.Route("Beta"));at.Pictures(4);
   check(state("Beta")==StreamState.Finishing&&closing.Frames==7&&!MayStartAgain(at.Route("Beta")),"nothing more is handed to one that is finishing");whole(alpha);recorded();
   closing.Hold.SetResult();await at.Until(()=>!at.Route("Beta").Ending,"the end of Beta");
   check(state("Beta")==StreamState.Ended&&at.Of(beta).Sent.Count==7&&!at.Of(beta).Aborted&&at.Route("Beta").Sent==7&&!StreamInterrupted&&CaptureLabel().StartsWith(T("Recording + streaming"),StringComparison.Ordinal)&&!CaptureLabel().Contains("/2"),"one destination stopped by hand ends whole");
   at.Pictures(4);whole(alpha);recorded();

   // All together: one stop time, one last drawing, both ends whole, and the recording goes on.
   StartDestination(beta,at.Route("Beta"));await at.Until(()=>at.Route("Beta").Sender!=null,"a fourth encoder for Beta");await answered(beta);at.Pictures(3);
   at.Clock.Picture(at.Settings.Fps);at.Clock.Picture(at.Settings.Fps);int owedAlpha=at.Route("Alpha").Watch!.Due;EndStreaming();
   await at.Until(()=>!streamEnding,"the end of both");
   check(await streamFinalize&&streamRoutes.All(r=>r.State==StreamState.Ended&&r.Stop is {End:CaptureEnd.Complete,Handed:2})&&streamRoutes[0].Stop!.Value.At==streamRoutes[1].Stop!.Value.At&&at.Of(alpha).Sent.Count==owedAlpha&&at.Of(beta).Sent.Count==5,"a stop of both takes the last pictures of each");
   check(ReferenceEquals(at.Of(alpha).Sent[^1].Video,at.Of(beta).Sent[^1].Video),"the last picture is drawn once");
   idle("after the stop of both");at.Pictures(3);recorded();
   EndRecording(at.Clock.GetTimestamp());check(await recordingFinalize&&!RecordingInterrupted,"the recording ends whole");

   // Refused, silent, or stopped while connecting. None of these ever counts as sent.
   cueStream=allowed();await start(alpha,beta);at.Of(alpha).Answer(false);await answered(beta);
   await at.Until(()=>state("Alpha")==StreamState.Refused&&at.Of(alpha).Aborted,"a refusal");
   check(at.Route("Alpha").Problem==StreamRoute.NoAnswer&&at.Route("Alpha").Sent==0&&StreamSending&&cueStream==null&&CaptureLabel()==T("Streaming")+" 1/2","a refused destination");
   at.Pictures(5);whole(beta);EndStreaming();await at.Until(()=>!streamEnding,"the end after a refusal");idle("after a refusal");
   opened=at.Opened.Count;connectLimit=TimeSpan.FromMilliseconds(150);StartStreaming(at.Run,[alpha,beta]);
   await at.Until(()=>at.Opened.Count==opened+2&&streamRoutes.All(r=>r.State==StreamState.Refused),"the end of the wait");
   connectLimit=TimeSpan.FromSeconds(20);idle("after two that did not answer");await at.Until(()=>at.Of(alpha).Aborted&&at.Of(beta).Aborted,"the end of both encoders");
   check(CaptureLabel()==T("Check stream")&&at.Of(alpha).Sent.Count==1,"nothing was sent but the pictures that opened the connections");
   await start(alpha,beta);await answered(alpha);EndRoute(at.Route("Beta"));await at.Until(()=>state("Beta")==StreamState.Stopped&&at.Of(beta).Aborted,"the stop of one that is connecting");
   at.Pictures(3);whole(alpha);check(!StreamInterrupted,"giving up a connection is not a fault");
   EndStreaming();await at.Until(()=>!streamEnding,"the end of Alpha");
   await start(alpha,beta);EndStreaming();await at.Until(()=>streamRoutes.All(r=>r.State==StreamState.Stopped),"the stop of both while connecting");idle("after a stop while connecting");
   at.Of(alpha).Answer();at.Of(beta).Answer();await Task.Delay(120);idle("an answer that comes after the stop");

   // The encoder was changed after the review. The result of the last stream stays, and no encoder starts.
   opened=at.Opened.Count;var results=streamRoutes.ToArray();
   StartStreaming(at.Run with{EncoderDigest=new string('0',64)},[alpha,beta]);await at.Until(()=>!streamOpening,"the refusal of a changed encoder");
   check(at.Opened.Count==opened&&streamRoutes.SequenceEqual(results)&&streamStatus.Text==T(StreamingEncoder.Changed),"a changed encoder");

   // A slide starts both with one permission, and stops both.
   cueStream=allowed();engine.Execute(new CueAction(ActionKind.StartStream));
   await at.Until(()=>at.Opened.Count==opened+2&&streamRoutes.Count==2&&streamRoutes.All(r=>r.Sender!=null),"a slide starts both");await answered(alpha,beta);at.Pictures(4);whole(alpha,beta);
   engine.Execute(new CueAction(ActionKind.StopStream));await at.Until(()=>streamRoutes.All(r=>r.State==StreamState.Ended),"a slide stops both");check(cueStream!=null,"a normal stop keeps the slide's permission");
   idle("after the slide's stop");

   // Closing, or an emergency: at once, nothing more is handed over, and both are cut.
   await start(alpha,beta);await answered(alpha,beta);at.Pictures(2);at.Clock.Picture(at.Settings.Fps);AbortStream();
   check(at.Of(alpha).Aborted&&at.Of(beta).Aborted&&at.Of(alpha).Sent.Count==2&&at.Of(beta).Sent.Count==2&&cueStream==null,"an emergency stop of both");idle("after an emergency");
   check(at.Said.All(t=>!t.Contains("synthetic-key")),"a key was shown: "+at.Said.FirstOrDefault(t=>t.Contains("synthetic-key"))?.Replace("synthetic-key","[key]"));
  }finally{
   if(recorder!=null)StopRecording();await recordingFinalize;
   (captureWidth,captureHeight,captureFps)=quality;(lastRecording,lastRecordStop,cueRecording)=kept;
   await at.Close();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.Sequence.Count!=0)engine.Take(0);
  }
  await VerifyStreamStarts();
 }

 /// <summary>The way an operator goes: set up two, review, start, see each one, lose one, start it again, stop one, add another, stop all. Every step on the desk's own windows, with pictures of them.</summary>
 async Task<string> VerifyDestinationWindows(){
  var at=new RouteDesk(this);var previous=words;
  const string keyA="synthetic-key-face-0001?s_bl=1&a=Cd%2B",keyB="synthetic-key-tube-0002",full="rtmps://127.0.0.1:9/live/synthetic-key-venue";
  string[] outputs=["rtmp","rtmps","srt"];
  static T field<T>(Window w,string name) where T:DependencyObject=>Within<T>(w).Single(x=>AutomationProperties.GetName(x)==name);
  static PasswordBox[] keys(Window w)=>[..Within<PasswordBox>(w)];
  static bool told(Window w,string what)=>Within<TextBlock>(w).Any(t=>t.Shown()&&t.Text==T(what));
  bool shows(string name,string word)=>streamWindow!=null&&Within<TextBlock>(streamWindow).Any(t=>t.Shown()&&t.Text==T(word)&&AutomationProperties.GetName(t)==name+", "+T(word));
  bool can(string button)=>Within<Button>(streamWindow!).Single(b=>b.Shown()&&AutomationProperties.GetName(b)==button).IsEnabled; // The line of a removed one is hidden and keeps its words.
  Window open(){var form=StreamSetupForm(at.Run.Executable,at.Run.EncoderDigest,outputs);Present(form);form.UpdateLayout();return form;}
  static void unique(Window w){
   var named=Within<Control>(w).Where(c=>c is ComboBox or TextBox or PasswordBox or Button or CheckBox&&c.Shown()&&AutomationProperties.GetName(c).Length>0).Select(AutomationProperties.GetName).ToArray();
   Must(named.Length>0&&named.Distinct().Count()==named.Length,"two controls have the same accessible name: "+named.GroupBy(n=>n).FirstOrDefault(g=>g.Count()>1)?.Key);
  }
  try{
   // One destination looks as it always did, with a service and a name.
   var form=open();
   Must(keys(form) is [var only]&&AutomationProperties.GetName(only)==T("Publish URL")&&!Within<Button>(form).Any(b=>b.Shown()&&Equals(b.Content,T("Remove"))),"one destination");
   SaveWindow("destinations-one.png",form);
   Press(form,"Add destination");form.UpdateLayout();
   Must(keys(form).Length==2&&!field<CheckBox>(form,T(ExperimentalSrt.Option)).IsEnabled&&!field<Button>(form,T("Add destination")).IsEnabled,"two at most, and no SRT beside another destination");
   field<ComboBox>(form,"Destination 1, "+T("Streaming service")).SelectedIndex=Array.FindIndex(StreamService.All,s=>s.Name=="Facebook");
   form.UpdateLayout();unique(form);
   var face=field<PasswordBox>(form,"Destination 1, "+T("Stream key"));var tube=field<PasswordBox>(form,"Destination 2, "+T("Stream key"));
   Must(field<TextBox>(form,"Destination 1, "+T("Name")).Text=="Facebook"&&field<TextBox>(form,"Destination 2, "+T("Name")).Text=="YouTube","each is named after its service");
   face.Password=keyA;Must(!field<Button>(form,T("Start stream")).IsEnabled,"one key is missing");
   tube.Password=keyB;Must(field<Button>(form,T("Start stream")).IsEnabled&&field<Button>(form,T("Keep ready for slides")).IsEnabled,"both keys are there");
   at.Listen(form);SaveWindow("destinations-two.png",form);
   // A name that nobody has typed follows the service and is always a free one.
   var first=field<ComboBox>(form,"Destination 1, "+T("Streaming service"));var second=field<ComboBox>(form,"Destination 2, "+T("Streaming service"));int facebook=first.SelectedIndex;
   string named(int n)=>field<TextBox>(form,$"Destination {n}, "+T("Name")).Text;
   second.SelectedIndex=facebook;Must(named(1)=="Facebook"&&named(2)=="Facebook 2","two of one service");
   first.SelectedIndex=second.SelectedIndex=0;Must(named(1)=="Stream 1"&&named(2)=="Stream 2","two other servers: "+named(1)+", "+named(2));
   // A key alone does not say where to. The operator is told what to do, not that an address is wrong.
   Press(form,"Start stream");Must(at.Asked.Count==0&&told(form,StreamDestination.ServiceNeeded),"a key without a service");
   field<TextBox>(form,"Destination 1, "+T("Name")).Text="Hall";Must(told(form,StreamDestination.ServiceNeeded),"another name is no service");field<TextBox>(form,"Destination 1, "+T("Name")).Text="";
   first.SelectedIndex=facebook;Must(!told(form,StreamDestination.ServiceNeeded),"what was missing is still said after it was chosen");second.SelectedIndex=Array.FindIndex(StreamService.All,s=>s.Name=="YouTube");
   Must(named(1)=="Facebook"&&named(2)=="YouTube"&&face.Password==keyA&&tube.Password==keyB,"back to the first choice");
   // The same name twice: corrected in the form, nothing is asked and nothing starts.
   var name=field<TextBox>(form,"Destination 2, "+T("Name"));name.Text="facebook";Press(form,"Start stream");
   Must(at.Asked.Count==0&&at.Opened.Count==0&&form.IsVisible&&told(form,StreamDestination.NameTwice),"the same name twice");
   tube.Password=keyB+"x";tube.Password=keyB;Must(told(form,StreamDestination.NameTwice),"another key is no other name");
   name.Text="YouTube";at.Listen(form);Must(!told(form,StreamDestination.NameTwice),"the same name is still said after it was changed");
   // The words of an address that is not one are the core's own. They go as well.
   const string invalid="Choose a valid RTMP/RTMPS (app and key) or SRT endpoint.";first.SelectedIndex=0;face.Password="rtmp://"+keyA;Press(form,"Start stream");Must(at.Asked.Count==0&&told(form,invalid),"an address without a server");
   face.Password=keyA;Must(!told(form,invalid),"a wrong address is still said after it was changed");first.SelectedIndex=facebook;
   Must(told(form,"The destination may be public. RTMP is unencrypted. Use RTMPS for privacy.")&&at.Asked.Count==0&&at.Opened.Count==0,"what is always said stays, and nothing starts by itself");
   // No is no.
   at.Yes=false;Press(form,"Start stream");
   Must(at.Asked is [var asked]&&new[]{"Facebook","YouTube","rtmps://rtmp-api.facebook.com:443","rtmps://a.rtmps.youtube.com",at.Run.Target.Name}.All(asked.Contains)&&!asked.Contains("synthetic")&&!asked.Contains(T("This connection is unencrypted.")),"the review names each destination and its server, and no key");
   await Task.Delay(50);Must(at.Opened.Count==0&&!streamOpening&&form.IsVisible&&face.Password==keyA&&tube.Password==keyB,"a no starts nothing and keeps what was typed");
   at.Yes=true;Press(form,"Start stream");
   await at.Until(()=>at.Opened.Count==2&&streamRoutes.Count==2&&streamRoutes.All(r=>r.Sender!=null),"both encoders");
   Must(!form.IsVisible&&face.Password.Length==0&&tube.Password.Length==0,"the form keeps no key");
   Must(at.Opened.Select(s=>s.Address).Order().SequenceEqual(new[]{"rtmps://rtmp-api.facebook.com:443/rtmp/"+keyA,"rtmps://a.rtmps.youtube.com/live2/"+keyB}.Order()),"each encoder gets its own address");
   TestSender sender(string name)=>(TestSender)at.Route(name).Sender!;

   // Its window came by itself. Each line speaks for its own destination.
   Must(streamWindow is {IsVisible:true}&&!streamWindow.ShowActivated,"the destinations are shown without taking the keys");
   await at.Until(()=>shows("Facebook","Connecting")&&shows("YouTube","Connecting"),"both connecting");unique(streamWindow!);
   Must(can("Facebook, "+T("Stop"))&&!can("Facebook, "+T("Start again…"))&&!can("Facebook, "+T("Remove")),"what can be done while connecting");
   SaveWindow("destinations-connecting.png",streamWindow!);
   sender("YouTube").Answer();await at.Until(()=>shows("YouTube","Sending")&&shows("Facebook","Connecting"),"one sending, one connecting");
   sender("Facebook").Answer();await at.Until(()=>at.Route("Facebook").Live,"both sending");at.Pictures(45);
   await at.Until(()=>shows("YouTube","Sending")&&shows("Facebook","Sending"),"both shown as sending");SaveWindow("destinations-sending.png",streamWindow!);

   sender("Facebook").Exited=true;at.Pictures(2);
   await at.Until(()=>shows("Facebook","Interrupted")&&shows("YouTube","Sending")&&can("Facebook, "+T("Start again…"))&&!can("Facebook, "+T("Stop"))&&can("YouTube, "+T("Stop"))&&!can("YouTube, "+T("Start again…")),"one lost, the other one sending");
   SaveWindow("destinations-interrupted.png",streamWindow!);
   at.Yes=false;Press(streamWindow!,"Facebook, "+T("Start again…"));await Task.Delay(50);
   Must(at.Opened.Count==2&&at.Asked[^1].Contains("Facebook")&&!at.Asked[^1].Contains("YouTube"),"starting again asks about that destination alone");
   at.Yes=true;Press(streamWindow!,"Facebook, "+T("Start again…"));
   await at.Until(()=>at.Opened.Count==3&&at.Route("Facebook").Sender!=null&&shows("Facebook","Connecting"),"the lost one connects again");
   Must(at.Opened[^1].Address.EndsWith(keyA,StringComparison.Ordinal),"with the key of this session");
   sender("Facebook").Answer();await at.Until(()=>at.Route("Facebook").Live,"the lost one is back");at.Pictures(10);
   Must(streamRoutes.All(r=>r.Sending&&r.Sender!.Frames==r.Watch!.Due),"both send again");

   var youtube=sender("YouTube");Press(streamWindow!,"YouTube, "+T("Stop"));
   await at.Until(()=>shows("YouTube","Ended")&&shows("Facebook","Sending")&&can("YouTube, "+T("Remove")),"one stopped by its own button");
   Must(!youtube.Aborted&&youtube.Exited&&at.Route("Facebook").Sending,"the stop of one is whole and leaves the other");
   // Slides may start both. Removing one takes only that one out of their permission. A second click at the same place does not reach the next line.
   cueStream=new(at.Run.Executable,youtube.Address,at.Run.Target,at.Settings,false,false,0,at.Run.EncoderDigest,"YouTube",at.Route("Facebook").To);double two=streamWindow!.ActualHeight;
   Press(streamWindow!,"YouTube, "+T("Remove"));Must(streamRoutes is [{Name:"Facebook"}],"removed");
   Must(cueStream is {} rest&&rest.To is [{Name:"Facebook"} kept]&&kept.Address.EndsWith(keyA,StringComparison.Ordinal)&&Within<TextBlock>(streamWindow!).Any(t=>t.Shown()&&t.Text==string.Format(T("Slides can now start the stream to {0} only."),"Facebook")),"slides may not start the removed one any more");
   Must(!shows("YouTube","Ended")&&shows("Facebook","Sending")&&!can("Facebook, "+T("Remove"))&&streamWindow!.ActualHeight<two,"the next line moved up, and its button waits");
   cueStream=null;await at.Until(()=>can(T("Add destination…")),"room for another one");
   // A clicker moves the slides also from here. The arrow keys belong to the buttons of this window.
   if(engine.Sequence.Count>1){
    engine.Take(0);int slide=engine.Cursor;var pages=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(streamWindow!)!,0,System.Windows.Input.Key.PageDown){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
    streamWindow!.RaiseEvent(pages);Must(pages.Handled&&engine.Cursor==slide+1,"a clicker while this window is in front");
    var arrow=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(streamWindow!)!,0,System.Windows.Input.Key.Right){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
    streamWindow!.RaiseEvent(arrow);Must(!arrow.Handled&&engine.Cursor==slide+1,"the arrow keys stay with the buttons");
   }

   // Another one beside it, through its own small form.
   Press(streamWindow!,T("Add destination…"));var more=streamWindow!.OwnedWindows.OfType<Window>().Single(w=>w.Title==T("Add destination"));more.UpdateLayout();
   var address=keys(more).Single();address.Password="srt://127.0.0.1:9000";int questions=at.Asked.Count;Press(more,"Start stream");
   Must(at.Asked.Count==questions&&told(more,StreamDestination.OnlyOne),"no SRT beside another destination");
   // The one that is sent belongs to another workspace by now. It goes on, and its address is still not taken twice.
   ForgetCueCapture();address.Password="rtmps://rtmp-api.facebook.com:443/rtmp/"+keyA;Must(!told(more,StreamDestination.OnlyOne),"SRT is still said after another address");Press(more,"Start stream");
   Must(at.Asked.Count==questions&&told(more,StreamDestination.AddressTwice),"the same address twice after a change of the workspace");
   field<TextBox>(more,T("Name")).Text="Hall";Must(told(more,StreamDestination.AddressTwice),"another name is no other address");
   address.Password=full;at.Listen(more);Must(!told(more,StreamDestination.AddressTwice)&&at.Asked.Count==questions,"the same address is still said after it was changed");SaveWindow("destinations-add.png",more);Press(more,"Start stream");
   await at.Until(()=>at.Opened.Count==4&&streamRoutes.Count==2&&at.Route("Hall").Sender!=null,"the added one connects");
   Must(!more.IsVisible&&address.Password.Length==0&&at.Asked.Count==questions+1&&at.Opened[^1].Address==full,"it was reviewed like the first ones");
   sender("Hall").Answer();await at.Until(()=>shows("Hall","Sending")&&shows("Facebook","Sending")&&!can(T("Add destination…")),"two again");at.Pictures(3);
   var bottom=Within<Button>(streamWindow!).Single(b=>Equals(b.Content,T("Close")));var inside=Within<ScrollViewer>(streamWindow!).First();
   Must(inside.ScrollableHeight==0&&bottom.TransformToAncestor(streamWindow!).Transform(new Point(0,bottom.ActualHeight)).Y<=streamWindow!.ActualHeight,"the window grew with the second line, "+inside.ScrollableHeight+" too short");
   Press(streamWindow!,T("Stop all"));await at.Until(()=>shows("Hall","Ended")&&shows("Facebook","Ended"),"all stopped");
   Must(liveStream==null&&streamSurface==null&&await streamFinalize,"both ended whole");
   // The pause after the last removal can still be on when both have ended. The button opens by itself.
   await at.Until(()=>can("Facebook, "+T("Remove")),"its button after the pause");
   Press(streamWindow!,"Facebook, "+T("Remove"));Must(streamRoutes is [{Name:"Hall"}]&&!can("Hall, "+T("Remove")),"a double click removes one");
   await at.Until(()=>can("Hall, "+T("Remove")),"a moment later");Press(streamWindow!,"Hall, "+T("Remove"));
   await at.Until(()=>Within<TextBlock>(streamWindow!).Any(t=>t.Shown()&&t.Text==T("No destination is left. Choose Start streaming… to set up a stream.")),"an empty list");
   Press(streamWindow!,T("Close"));Must(streamWindow==null,"closed");

   // Ready for slides: both with one permission. Nothing starts now.
   form=open();Press(form,"Add destination");form.UpdateLayout();
   field<PasswordBox>(form,"Destination 1, "+T("Publish URL")).Password=full;field<PasswordBox>(form,"Destination 2, "+T("Stream key")).Password=keyB;
   int before=at.Asked.Count;at.Yes=false;Press(form,"Keep ready for slides");Must(form.IsVisible&&cueStream==null&&at.Asked.Count==before+1,"a no gives slides nothing");
   at.Yes=true;Press(form,"Keep ready for slides");Must(at.Asked.Count==before+2&&new[]{"Stream 1","YouTube","rtmps://127.0.0.1:9","rtmps://a.rtmps.youtube.com"}.All(at.Asked[^1].Contains)&&!at.Asked[^1].Contains("synthetic"),"the review names what slides may start");
   Must(!form.IsVisible&&at.Opened.Count==4&&liveStream==null&&!streamOpening&&cueStream is {} grant&&grant.To is [{Name:"Stream 1"},{Name:"YouTube"}]&&grant.To[1].Address.EndsWith(keyB,StringComparison.Ordinal),"slides may start both, and nothing has started");
   at.Listen();cueStream=null;

   // The longest words of each language in the same windows.
   var english=Enum.GetValues<StreamState>().Select(StreamWord).ToArray();Must(english.Distinct().Count()==english.Length,"every state has a word of its own");
   foreach(var language in new[]{"es","fr","de","pt"}){
    UseLanguage(language);form=open();
    try{
     Press(form,"Add destination");form.UpdateLayout();SaveWindow("destinations-two-"+language+".png",form);
     Must(T("Add destination")!="Add destination"&&T("Streaming service")!="Streaming service"&&T("Start again…")!="Start again…"&&!Enum.GetValues<StreamState>().Select(StreamWord).Intersect(english).Any(),"words in "+language);
    }finally{form.Close();}
    streamRoutes.Add(new(at.Alpha){Problem=StreamRoute.NoAnswer});streamRoutes.Add(new(at.Beta){Stopped=true});streamRun=at.Run;ShowStreamDestinations();
    try{await at.Until(()=>shows("Alpha","Not connected"),"the window in "+language);SaveWindow("destinations-"+language+".png",streamWindow!);}finally{streamWindow!.Close();streamRoutes.Clear();streamRun=null;}
   }
   Must(at.Said.All(t=>!t.Contains("synthetic")),"a key was shown");
   // Nor is a key in a saved workspace, in the preferences or in any file that this desk has written.
   WorkspaceFiles.Save(Path.Combine(VerificationFiles.Folder,"destinations-"+Guid.NewGuid().ToString("N")+".presenter.json"),doc,null);
   File.WriteAllText(Path.Combine(VerificationFiles.Folder,"destinations-preferences.json"),System.Text.Json.JsonSerializer.Serialize(sessionPrefs));
   Must(ContentHome!=AppPlaces.Home,"an isolated folder is needed");
   foreach(var folder in new[]{VerificationFiles.Folder,ContentHome}.Distinct().Where(Directory.Exists))foreach(var file in new DirectoryInfo(folder).EnumerateFiles("*",SearchOption.AllDirectories).Where(f=>f.Length<8_000_000&&f.Extension is not(".png" or ".mp4" or ".exe" or ".dll"))){
    string text;try{text=File.ReadAllText(file.FullName);}catch(IOException){continue;}
    foreach(var secret in new[]{keyA,keyB,"synthetic-key-venue"})Must(!text.Contains(secret),"a key was written to "+file.Name);
   }
   return "Two destinations through the setup form, review, separate states and buttons, a loss, a manual restart, a single stop, an added destination and slide permission verified. No key in any text, name or tooltip.";
  }finally{words=previous;await at.Close();}
 }
}
#endif
