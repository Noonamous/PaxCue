#if !MAC
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;

// Two real encoders, two receivers and a recording, all on this computer. Nothing listens on or connects to another address.
public partial class MainWindow{
 /// <summary>
 /// A line between an encoder and a receiver on this computer. It can hold a connection back before anything passes, as a distant server does, and it can drop it.
 /// With a server it is the far end of an encrypted connection, so that the same receiver takes RTMPS.
 /// </summary>
 sealed class TestLine:IDisposable{
  readonly TcpListener door=new(IPAddress.Loopback,0);readonly CancellationTokenSource closed=new();readonly List<Socket> open=[];
  internal int Port{get;}
  /// <summary>For the next connection: the receiver it goes to, and how long it is held first.</summary>
  internal int Receiver;internal TimeSpan Held;
  /// <summary>Encrypted connections that were made, what the encoders sent through this line, and what went wrong in it.</summary>
  internal int Secured;internal long Taken;internal string Trouble="";readonly TestTls.Server? server;
  internal TestLine(TestTls.Server? server=null){this.server=server;door.Start();Port=((IPEndPoint)door.LocalEndpoint).Port;_=Accept();}
  async Task Accept(){
   try{while(true){var from=await door.AcceptSocketAsync(closed.Token);_=Carry(from,Receiver,Held);}}
   catch(Exception e) when(e is OperationCanceledException or SocketException or ObjectDisposedException){}
  }
  async Task Carry(Socket from,int receiver,TimeSpan held){
   var to=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);var stop=closed.Token;TestTls? hidden=null;
   lock(open){open.Add(from);open.Add(to);}
   try{
    if(held>TimeSpan.Zero)await Task.Delay(held,stop);
    var near=new NetworkStream(from);if(server!=null){hidden=await TestTls.Accept(near,server,stop);Interlocked.Increment(ref Secured);}
    async Task<byte[]> hear(){
     byte[] some;if(hidden!=null)some=await hidden.Read(stop);else{some=new byte[65536];some=some[..await near.ReadAsync(some,stop)];}
     Interlocked.Add(ref Taken,some.Length);return some;
    }
    if(receiver==0){while((await hear()).Length>0){}return;} // Nobody behind it: only to see whether anything is sent.
    await to.ConnectAsync(IPAddress.Loopback,receiver,stop);var far=new NetworkStream(to);
    async Task answers(){
     var some=new byte[65536];
     try{while(await far.ReadAsync(some,stop) is int n&&n>0)if(hidden!=null)await hidden.Write(some.AsMemory(0,n),stop);else await near.WriteAsync(some.AsMemory(0,n),stop);if(hidden==null)from.Shutdown(SocketShutdown.Send);}
     catch(Exception e) when(Over(e)){}
    }
    var back=answers();while(await hear() is {Length:>0} some)await far.WriteAsync(some,stop);
    to.Shutdown(SocketShutdown.Send);await Task.WhenAny(back,Task.Delay(2000,stop));
   }catch(Exception e) when(Over(e)){Trouble=e.GetType().Name+": "+e.Message;}
   finally{hidden?.Dispose();from.Dispose();to.Dispose();}
  }
  static bool Over(Exception e)=>e is OperationCanceledException or SocketException or ObjectDisposedException or IOException or System.Security.Cryptography.CryptographicException;
  /// <summary>As when a network goes away: both ends see a reset, and nothing more passes.</summary>
  internal void Drop(){lock(open){foreach(var one in open)try{one.LingerState=new LingerOption(true,0);one.Close();}catch(Exception e) when(e is SocketException or ObjectDisposedException){}open.Clear();}}
  public void Dispose(){closed.Cancel();door.Stop();Drop();}
 }
 /// <summary>
 /// Alpha answers at once, Beta after a second and a half, and a recording begins with Alpha. Alpha's network goes away and Alpha is started again by hand.
 /// Black and mute reach all three. Then every file is decoded: Beta and the recording must have every picture that was due, as if nothing had happened to Alpha.
 /// Then once more with the encrypted connection on the other side: Alpha is lost and made again over RTMPS, and the recording is lost too. No destination may notice.
 /// Last, a server that nobody vouched for.
 /// </summary>
 async Task<string> VerifyDestinationLoopback(){
  var ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));
  if(ffmpeg==null)return "Loopback skipped (optional FFmpeg absent).";
  var ffprobe=Path.Combine(Path.GetDirectoryName(ffmpeg)!,ExternalTool.FileName("ffprobe"));if(!File.Exists(ffprobe))return "Loopback skipped (optional FFprobe absent).";
  if(!verify||audioInput.Running||recorder!=null||liveStream!=null||streamRoutes.Count>0||ContentHome==AppPlaces.Home)throw new InvalidOperationException("The loopback check needs an idle verification window.");
  var encoder=await StreamingEncoder.CheckAsync(new(ffmpeg),default);
  Must(encoder.Outputs.Contains("rtmp")&&encoder.Outputs.Contains("rtmps"),"the encoder can send RTMP and RTMPS");
  var usual=openSender;using var server=new TestTls.Server();
  try{
   var trust=server.Save(Directory.CreateDirectory(Path.Combine(ContentHome,"Destinations-"+Guid.NewGuid().ToString("N"))).FullName);
   openSender=(program,address,settings)=>new RtmpStream(program,address,settings,trust);
   var one=await RunDestinations(encoder,ffprobe,server,alphaHidden:false);var two=await RunDestinations(encoder,ffprobe,server,alphaHidden:true);
   openSender=usual;
   return "Two destinations and an MP4 on this computer: "+one+". Again: "+two+". "+await RefuseUnknownServer(encoder,server)+" No external address, device or real sound.";
  }finally{openSender=usual;}
 }
 /// <summary>An RTMPS server with a certificate that this computer has no reason to trust. The encoder has to turn back before it sends anything, so the stream key stays here.</summary>
 async Task<string> RefuseUnknownServer(StreamingEncoder.Checked encoder,TestTls.Server server){
  using var line=new TestLine(server);const string secret="loopback-only";
  try{
   StartStreaming(new StreamRun(encoder.Path,encoder.Digest,new CaptureChoice(null,false,"Synthetic loopback program"),new StreamSettings(640,360,15,800),false,false,audioInput.Generation,encoder.Outputs),[new("Gamma",$"rtmps://127.0.0.1:{line.Port}/live/{secret}")]);
   var waited=Stopwatch.StartNew();while(streamRoutes.Count!=1||streamRoutes[0].State!=StreamState.Refused){Must(waited.Elapsed<TimeSpan.FromSeconds(15)&&!StreamSending,"an unknown server is refused: "+streamStatus.Text);await Task.Delay(10);}
   await Task.Delay(300);var all=string.Join(" ",streamStatus.Text,state.Text,streamRoutes[0].Problem,StreamWarning(),captureToolbarLabel,string.Join(" ",HealthRows().Select(r=>r.Value+" "+r.Detail)));
   Must(line.Secured==1&&line.Taken==0&&line.Trouble==""&&liveStream==null&&!StreamSending&&!streamOpening,$"nothing is sent to an unknown server: {line.Secured} connections, {line.Taken} bytes, {line.Trouble}");
   Must(!all.Contains(secret)&&!all.Contains("/live/"),"the address of the refused server is shown");
   return "An RTMPS server without a trusted certificate was refused after "+waited.Elapsed.TotalSeconds.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" s and got no byte of the stream or its key.";
  }finally{AbortStream();streamRoutes.Clear();streamRun=null;activeStreamSettings=null;ShowStreamStatus();}
 }
 async Task<string> RunDestinations(StreamingEncoder.Checked encoder,string ffprobe,TestTls.Server server,bool alphaHidden){
  string ffmpeg=encoder.Path,plain="rtmp",hidden="rtmps";
  static ProcessStartInfo info(string program,params string[] arguments){var start=new ProcessStartInfo(program){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var one in arguments)start.ArgumentList.Add(one);return start;}
  async Task<string> run(string program,params string[] arguments){
   using var child=Process.Start(info(program,arguments))??throw new IOException("A probe did not start");
   var output=child.StandardOutput.ReadToEndAsync();var errors=child.StandardError.ReadToEndAsync();
   try{await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));if(child.ExitCode!=0)throw new InvalidDataException(await errors);return await output;}finally{if(!child.HasExited)child.Kill(true);}
  }
  var folder=Directory.CreateDirectory(Path.Combine(ContentHome,"Destinations-"+Guid.NewGuid().ToString("N"))).FullName;
  var receivers=new List<Process>();
  // One receiver takes one connection and keeps it as a file.
  int receive(string file){
   int port;using(var free=new TcpListener(IPAddress.Loopback,0)){free.Start();port=((IPEndPoint)free.LocalEndpoint).Port;free.Stop();}
   var child=Process.Start(info(ffmpeg,"-hide_banner","-loglevel","error","-y","-listen","1","-timeout","10","-i",$"rtmp://127.0.0.1:{port}/live/loopback","-map","0:v:0","-map","0:a:0","-c","copy","-f","flv",file))??throw new IOException("A receiver did not start");
   _=child.StandardError.ReadToEndAsync();_=child.StandardOutput.ReadToEndAsync();receivers.Add(child);return port;
  }
  string alphaFile=Path.Combine(folder,"alpha.flv"),againFile=Path.Combine(folder,"alpha-again.flv"),betaFile=Path.Combine(folder,"beta.flv"),recordFile=Path.Combine(folder,"recording.mp4");
  using var alphaLine=new TestLine(alphaHidden?server:null);using var betaLine=new TestLine(alphaHidden?null:server);
  var quality=(captureWidth,captureHeight,captureFps);var (gain,mute,wait)=(audioInput.Gain,audioInput.Muted,pairedConnect);
  const int fps=15;var report=new List<string>();
  void color(string hex)=>engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic loopback frame",[],hex)));
  try{
   audioInput.Start(ffmpeg,null,true);audioInputArmed=true;audioInput.Gain=.8;audioInput.Muted=false;
   for(int i=0;i<80&&!audioInput.Ready;i++)await Task.Delay(50);Must(InputAudioAvailable,"a synthetic tone");
   alphaLine.Receiver=receive(alphaFile);betaLine.Receiver=receive(betaFile);betaLine.Held=TimeSpan.FromSeconds(1.5);await Task.Delay(700);
   Must(receivers.All(r=>!r.HasExited),"both receivers wait");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name));if(engine.State.AudienceBlack)engine.Blackout();color("#FF0000");
   var target=new CaptureChoice(null,false,"Synthetic loopback program");(captureWidth,captureHeight,captureFps)=(640,360,fps);lastRecordStop=null;
   StreamDestination alpha=new("Alpha",$"{(alphaHidden?hidden:plain)}://127.0.0.1:{alphaLine.Port}/live/loopback"),beta=new("Beta",$"{(alphaHidden?plain:hidden)}://127.0.0.1:{betaLine.Port}/live/loopback");
   StreamRoute route(string name)=>streamRoutes.Single(r=>r.Name==name);
   var together=new CaptureStart();pairedConnect=TimeSpan.FromSeconds(15); // A slow computer may take longer than an operator should wait for the recording. That limit is tried with made-up senders.
   StartStreaming(new StreamRun(encoder.Path,encoder.Digest,target,new StreamSettings(640,360,fps,800),false,true,audioInput.Generation,encoder.Outputs),[alpha,beta],together:together);
   BeginRecording(recordFile,false,true,target,together:together);
   async Task until(Func<bool> done,string what,double seconds=15){var waited=Stopwatch.StartNew();while(!done()){Must(waited.Elapsed.TotalSeconds<seconds,what);await Task.Delay(10);}}
   await until(()=>route("Alpha").Live&&recorder!=null,"Alpha and the recording begin");
   var alphaGuard=route("Alpha").Watch!;var recordGuard=recordingWatch!;var writer=recorder!;long begin=recordGuard.Started;
   Must(alphaGuard.Started==begin&&route("Beta").State==StreamState.Connecting&&StreamSending,"Alpha and the recording share one start, and Beta does not hold them up");
   double now()=>(Stopwatch.GetTimestamp()-begin)/(double)Stopwatch.Frequency;
   bool recording=true;
   async Task at(double seconds){while(now()<seconds){await Task.Delay(Math.Clamp((int)((seconds-now())*1000),1,50));Must(!recording||recorder==writer&&!RecordingInterrupted,"the recording goes on, at "+now().ToString("0.00")+" s: "+state.Text);}}
   await until(()=>route("Beta").Live,"Beta answers later");
   var betaRoute=route("Beta");var betaSender=betaRoute.Sender!;var betaGuard=betaRoute.Watch!;double late=(betaGuard.Started-begin)/(double)Stopwatch.Frequency;
   Must(late>.8,"Beta was held back and still began, "+late.ToString("0.000")+" s after Alpha");
   void whole(){Must(ReferenceEquals(route("Beta"),betaRoute)&&betaRoute.Sending&&!betaGuard.Lost&&(!recording||!recordGuard.Lost),"Beta and the recording do not notice: "+betaGuard.Receipt.Loss+", "+recordGuard.Receipt.Loss);}

   await at(4);var first=route("Alpha");int sentBefore=first.Sender!.Frames;alphaLine.Drop();double dropped=now();
   // The guard sees the loss first, on its own thread. The desk then closes the route at its next picture.
   await until(()=>first.Last!=null&&!first.Busy,"the loss of Alpha is seen and closed",9);double seen=now();
   Must(first is {State:StreamState.Interrupted,Last.Loss:not CaptureLoss.None}&&StreamInterrupted&&StreamSending&&StreamWarning().Contains("Beta"),$"Alpha is reported as lost, Beta as sending: {first.State}, {route("Beta").State}, {StreamWarning()}");whole();
   await at(6);color("#0000FF");whole();
   alphaLine.Receiver=receive(againFile);await at(6.6);Must(!receivers[^1].HasExited,"a new receiver for Alpha");
   StartDestination(first.To!,first);await until(()=>route("Alpha").Live,"Alpha is sending again");
   var again=route("Alpha");var againSender=again.Sender!;double back=(again.Watch!.Started-begin)/(double)Stopwatch.Frequency;whole();Must(!StreamInterrupted,"no warning is left");
   if(alphaHidden){
    // The recorder's helper is ended from outside. Both destinations go on, and nothing calls that recording saved.
    await at(8);recording=false;((Process)typeof(Mp4Writer).GetField("process",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(writer)!).Kill();
    await until(()=>recorder==null&&!recordingEnding,"the loss of the recording is seen and closed",9);double lost=now();
    Must(!await recordingFinalize&&RecordingInterrupted&&recordGuard.Lost&&!File.Exists(recordFile)&&Directory.GetFiles(folder,"*.partial.mp4").Length==1,"a lost recording is said to be lost, and what there is stays: "+state.Text);
    whole();Must(again.Sending&&!StreamInterrupted&&StreamSending,"both destinations go on without the recording");
    report.Add(FormattableString.Invariant($"The recording was ended from outside at 8 s, shown as lost by {lost:0.000} s ({recordGuard.Receipt.Loss}), and its unfinished file kept"));
   }
   await at(9);audioInput.Muted=true;engine.Blackout();
   await at(9.5);Must(LiveControlStatus()==T("Control written locally. Check the receiver."),"black and mute reach both destinations");
   await at(11);color("#00FF00");engine.Blackout();audioInput.Muted=false;
   await at(14.005);whole();Must(again.Sending,"Alpha still sends");
   long stopAt=Stopwatch.GetTimestamp();EndRecording(stopAt);EndStreaming(stopAt);
   var recordStop=lastRecordStop;var (betaStop,againStop)=(betaRoute.Stop,again.Stop);
   var ends=await Task.WhenAll([betaRoute.Finalize,again.Finalize,..recording?new[]{recordingFinalize}:[]]).WaitAsync(TimeSpan.FromSeconds(45));
   Must(ends.All(good=>good),"every end is confirmed: "+state.Text+" / "+streamStatus.Text);
   foreach(var one in receivers)await one.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12));

   async Task<int> pictures(string file){
    using var parsed=JsonDocument.Parse(await run(ffprobe,"-v","error","-count_frames","-select_streams","v:0","-show_entries","stream=codec_name,width,height,nb_read_frames","-of","json",file));
    var v=parsed.RootElement.GetProperty("streams")[0];Must(v.GetProperty("codec_name").GetString()=="h264"&&v.GetProperty("width").GetInt32()==640&&v.GetProperty("height").GetInt32()==360,"the format of "+Path.GetFileName(file));
    return int.Parse(v.GetProperty("nb_read_frames").GetString()!);
   }
   var faults=new List<string>();
   async Task judge(string name,string file,CaptureStop? stop,CaptureReceipt? receipt,int submitted,int? encoded,double started){
    int decoded=await pictures(file);int due=stop?.Due??-1;
    faults.AddRange(CaptureStopTests.Faults(name,stop,due,decoded));faults.AddRange(CaptureStopTests.Delivery(name,stop,receipt,stopAt,due,submitted,encoded));
    // The picture in the middle at moments of the common clock.
    var seen=new List<string>();
    foreach(var (moment,word,r,g,b) in new[]{(3d,"red",255,0,0),(8,"blue",0,0,255),(10,"black",0,0,0),(12.5,"green",0,255,0)}){
     if(moment<started+.4)continue;
     var rgb=Path.Combine(folder,"sample.rgb");await run(ffmpeg,"-v","error","-y","-ss",(moment-started).ToString("0.000",System.Globalization.CultureInfo.InvariantCulture),"-i",file,"-map","0:v:0","-frames:v","1","-pix_fmt","rgb24","-f","rawvideo",rgb);
     var p=File.ReadAllBytes(rgb);const int c=(180*640+320)*3;
     if(p.Length<640*360*3||Math.Abs(p[c]-r)>45||Math.Abs(p[c+1]-g)>45||Math.Abs(p[c+2]-b)>45)faults.Add($"{name}: not {word} at {moment} s");else seen.Add(word);
    }
    // Sound without a hole, but for the mute. That the tone comes back is part of it.
    var pcm=Path.ChangeExtension(file,"pcm");await run(ffmpeg,"-v","error","-y","-i",file,"-map","0:a:0","-ar","8000","-ac","1","-f","s16le",pcm);
    var s=File.ReadAllBytes(pcm);int silent=0,longest=0,mutePeak=0;
    for(int i=0;i<s.Length/2;i++){
     double t=started+i/8000d;int v=Math.Abs((int)BitConverter.ToInt16(s,i*2));
     if(t is >9.4 and <10.9)mutePeak=Math.Max(mutePeak,v);
     // The opening picture has no sound, and an encoder puts a short lead before the first.
     if(t<started+.3||t is >8.9 and <11.5||v>8)silent=0;else longest=Math.Max(longest,++silent);
    }
    if(longest>2000||mutePeak>8||s.Length/16000d<14-started-.4)faults.Add(FormattableString.Invariant($"{name}: {longest/8000d:0.000} s without sound, {mutePeak} while muted, {s.Length/16000d:0.000} s long"));
    report.Add(FormattableString.Invariant($"{name} began at {started:0.000} s: {due} pictures due, {submitted} handed over, {decoded} decoded, {string.Join("/",seen)}, longest hole in the sound {longest/8000d:0.000} s, muted peak {mutePeak}"));
   }
   if(recording)await judge("Recording",recordFile,recordStop,lastRecording,writer.Frames,null,0);
   await judge($"Beta ({(alphaHidden?plain:hidden).ToUpperInvariant()})",betaFile,betaStop,betaRoute.Last,betaSender.Frames,betaRoute.Sent,late);
   await judge($"Alpha again ({(alphaHidden?hidden:plain).ToUpperInvariant()})",againFile,againStop,again.Last,againSender.Frames,again.Sent,back);
   int kept=await pictures(alphaFile);if(kept is <30||kept>first.Last!.Value.Accepted)faults.Add($"Alpha: {kept} pictures before the loss");
   report.Add(FormattableString.Invariant($"Alpha was dropped at {dropped:0.000} s with {sentBefore} pictures handed over, {kept} decoded, and shown as lost by {seen:0.000} s ({first.Last!.Value.Loss})"));
   var (open,closed)=alphaHidden?(betaLine,alphaLine):(alphaLine,betaLine);
   if(open.Secured!=0||closed.Secured!=(alphaHidden?2:1)||closed.Taken<100_000)faults.Add($"RTMPS was not used as planned: {open.Secured} and {closed.Secured} encrypted connections, {closed.Taken} bytes, {closed.Trouble}");
   File.WriteAllLines(Path.Combine(VerificationFiles.Folder,alphaHidden?"destinations-loopback-2.txt":"destinations-loopback.txt"),[..report,..faults]);
   if(faults.Count>0)throw new InvalidDataException(string.Join(Environment.NewLine,faults));
   return string.Join(". ",report);
  }finally{
   pairedConnect=wait;try{AbortStream();}finally{try{StopRecording();}finally{StopAudioInput();}}
   await recordingFinalize;(audioInput.Muted,audioInput.Gain)=(mute,gain);
   foreach(var one in receivers){if(!one.HasExited)try{one.Kill(true);}catch(InvalidOperationException){}one.Dispose();}
   (captureWidth,captureHeight,captureFps)=quality;if(engine.State.AudienceBlack)engine.Blackout();
   streamRoutes.Clear();streamRun=null;activeStreamSettings=null;ShowStreamStatus();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));if(engine.Sequence.Count!=0)engine.Take(0);
  }
 }
 /// <summary>All about several destinations: what may be entered, what they share, the operator's way, and the real encoders if there is one.</summary>
 async Task<string> VerifyStreamDestinations(){
  StreamDestinationChecks.Run(Must);await VerifyStreamRoutes();
  return string.Join(Environment.NewLine,"Separate clocks, guards, queues, sound, results and stops, one drawing for all, black and mute for each, no automatic restart, withdrawn slide permission, and starts and stops at the same moment as a slide, a click, another workspace or closing verified with made-up senders.",await VerifyDestinationWindows(),await VerifyDestinationLoopback());
 }
}
#endif
