#if !MAC
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;

// Live video in its larger sizes: the real helper, real decoders and real windows that stay invisible. Every picture is made on this computer.
// No camera is opened, and nothing listens on or connects to another address.
public partial class MainWindow{
 async Task<string> VerifyLiveVideo(){
  Must(verify&&!InputOnAir&&!liveInput.Running&&!networkVideo.Running&&!audioInput.Running&&!CaptureProtected,"live video needs an idle verification desk");
  LiveVideoChecks.Run(Must);
  var told=new List<string>();var folder=Directory.CreateDirectory(Path.Combine(ContentHome,"LiveVideo-"+Guid.NewGuid().ToString("N"))).FullName;
  void keep()=>File.WriteAllLines(Path.Combine(VerificationFiles.Folder,"live-video.txt"),told);
  try{
   told.Add(await LiveOnScreens());keep();told.Add(await LiveWindows());keep();told.Add(await LiveStops());keep();told.Add(await LiveFilms(folder));keep();told.Add(await LiveFromNetwork(folder));keep();
  }finally{StopLiveInput();}
  return string.Join(Environment.NewLine,told);
 }

 /// <summary>The first point of a row that is white. A picture that was compressed is never quite white.</summary>
 static int FirstWhite(byte[] pixels,int from,int each,int points){
  for(int x=0,at=from;x<points;x++,at+=each)if(pixels[at]>215&&pixels[at+1]>215&&pixels[at+2]>215)return x;
  return -1;
 }
 /// <summary>
 /// Where the white bar of a test picture stands, seen in its first and last row and on both sides of the middle. In a picture that was put together from two it stands at two places.
 /// The upper half is orange and the lower half blue, so a picture that is upside down or has its colors changed about is seen as well.
 /// </summary>
 static int WholePicture(BitmapSource picture,int blur,string what){
  int w=picture.PixelWidth,h=picture.PixelHeight;var row=new byte[w*4];var at=new List<int>();
  foreach(int y in new[]{0,h/2-6,h/2+5,h-1}){
   picture.CopyPixels(new Int32Rect(0,y,w,1),row,row.Length,0);int bar=FirstWhite(row,0,4,w);at.Add(bar);
   int beside=(bar+w/2)%w*4;bool upper=y<h/2; // Blue, green, red.
   Must(upper?row[beside]<80&&row[beside+2]>170:row[beside]>160&&row[beside+2]<90,$"{what}: the picture is upside down or has other colors, row {y}: {row[beside+2]}, {row[beside+1]}, {row[beside]}");
  }
  Must(at.Min()>=0&&at.Max()-at.Min()<=blur,$"{what}: a picture was put together from two, or has no bar: {string.Join(", ",at)}");
  return at[0];
 }
 /// <summary>Looks at a live input as a window would, for some seconds: every picture whole, the bar moving on, and how many pictures there were.</summary>
 async Task<(int Pictures,double Seconds,double Rate,int Places)> WatchLive(LiveRun run,int width,int height,int blur,double seconds,string what){
  int first=run.Pictures.Shown,last=-1,places=0;var clock=Stopwatch.StartNew();
  while(clock.Elapsed.TotalSeconds<seconds&&run.Pictures.Latest is BitmapSource now){
   Must(now.PixelWidth==width&&now.PixelHeight==height,$"{what}: {now.PixelWidth} × {now.PixelHeight} instead of {width} × {height}");
   int bar=WholePicture(now,blur,what);if(bar!=last)places++;last=bar;await Task.Delay(40);
  }
  return(run.Pictures.Shown-first,clock.Elapsed.TotalSeconds,run.Pictures.Arriving.Rate,places);
 }
 static void AtRate(double rate,double expected,string what)=>Must(Math.Abs(rate-expected)<=expected*.1,FormattableString.Invariant($"{what}: {rate:0.0} pictures a second instead of {expected}"));
 static Process HelperOf(LiveRun run)=>Process.GetProcessById(((Process)typeof(LiveRun).GetField("child",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(run)!).Id);

 /// <summary>The test pattern in Full HD: the preview, the take, windows that follow without being drawn again, copies that are drawn again, captures, black, and the end.</summary>
 async Task<string> LiveOnScreens(){
  var before=engine.State;var others=outputs.Keys.ToHashSet();var capture=new Surface(false){Bus=media,LiveFrame=CurrentInput};var clock=new Stopwatch();
  int passes=0;DispatcherHookEventHandler pass=(_,e)=>{if(e.Operation.Priority==DispatcherPriority.Render)passes++;};
  try{
   var session=new VideoPreviewSession(this,VideoSource.Camera);clock.Start();session.Preview(()=>liveInput.Start(null,true,VideoWish.All[^1]));double begun=clock.Elapsed.TotalMilliseconds;
   var run=liveInput.Run!;Must(run.Running&&session.Frame==null&&begun<120,FormattableString.Invariant($"a start holds up nothing: {begun:0.0} ms"));
   Must(await Until(()=>session.Frame!=null,15000),"a Full HD picture comes: "+liveInput.Status);double opened=clock.Elapsed.TotalSeconds;
   Must(session.Frame is {PixelWidth:1920,PixelHeight:1080}&&CurrentInput()==null&&engine.State.Revision==before.Revision&&session.CanTake,"the preview has the size that was asked for and stays off every screen");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name));if(engine.State.AudienceBlack)engine.Blackout();
   session.Take();Must(session.Live&&(engine.State.LookMask&Plane.Input)!=0,"the input is live");
   OpenOutput(false,null);var plain=outputs[outputs.Keys.Except(others).Single()];await Task.Delay(700);

   // The bitmap is changed in place. The windows show it with their next pass and are not drawn again. The desk itself draws every view twice a second.
   int drawn=plain.Drawings+audiencePreview.Drawings;Dispatcher.Hooks.OperationCompleted+=pass;
   var seen=await WatchLive(run,1920,1080,0,3,"the test pattern");Dispatcher.Hooks.OperationCompleted-=pass;int again=plain.Drawings+audiencePreview.Drawings-drawn;
   var numbers=FormattableString.Invariant($"{seen.Rate:0.0} Full HD pictures a second arrived, {seen.Pictures/seen.Seconds:0.0} were shown, with {passes/seen.Seconds:0.0} passes over the screens and {again} new drawings of two views in {seen.Seconds:0.0} s");
   AtRate(seen.Rate,30,"the test pattern");Must(seen.Pictures>=seen.Seconds*24&&seen.Places>=30,"the pictures reach the windows: "+numbers);
   Must(again<=seen.Seconds*4+4&&!plain.LiveComposed,"a new picture is no new drawing: "+numbers);Must(passes>=seen.Pictures*.8,"the screens are told of each picture: "+numbers);
   Must(liveInput.Status.Contains("1920 × 1080")&&liveInput.Status.Contains(" fps")&&!run.Smaller,"the size and the rate that really arrive are named: "+liveInput.Status);

   // A capture made now has the newest picture, even if its view was not drawn again.
   capture.Draw(OutputProjection.Apply(engine.State,null,null,null));CaptureFrame(capture,1920,1080);drawn=capture.Drawings;var costs=new List<double>();
   for(int i=0;i<10;i++){
    await Task.Delay(45);var now=CurrentInput()!;int bar=WholePicture(now,0,"before a capture");
    clock.Restart();var frame=CaptureFrame(capture,1920,1080);costs.Add(clock.Elapsed.TotalMilliseconds);
    int later=WholePicture(now,0,"after a capture"); // Another view that is drawn during a capture may fetch one more picture.
    var (top,bottom)=(FirstWhite(frame,1079*1920*3,3,1920),FirstWhite(frame,0,3,1920)); // The lowest row comes first.
    Must(top==bottom&&(top==bar||top==later),$"a capture shows the newest picture: the bar stands at {bar} and then {later}, in the capture at {top} and {bottom}");
   }
   Must(capture.Drawings==drawn,"the captured view was not drawn again");costs.Sort();

   // Black is black, whatever arrives underneath.
   engine.Blackout();for(int i=0;i<3;i++){capture.Draw(OutputProjection.Apply(engine.State,null,null,null));Must(CaptureFrame(capture,320,180).All(x=>x==0),"black covers live video");await Task.Delay(60);}
   engine.Blackout();capture.Draw(OutputProjection.Apply(engine.State,null,null,null));Must(CaptureFrame(capture,320,180).Any(x=>x>150),"and live video is back at once");

   // Where a copy of the finished picture is made, that copy needs a new drawing for each picture, and only there.
   var earlier=outputs.Keys.ToHashSet();
   OpenOutput(false,null,null,new DisplayProfile(Guid.NewGuid(),"Fill of the live video check",false,OutputStyle:OutputStyles.PremultipliedFill));
   OpenOutput(false,null,null,new DisplayProfile(Guid.NewGuid(),"Color of the live video check",false,Calibration:new(RedGain:.8)));
   OpenOutput(false,null,null,new DisplayProfile(Guid.NewGuid(),"Corners of the live video check",false,Calibration:new(TopLeftX:.05)));
   var copies=outputs.Where(o=>!earlier.Contains(o.Key)).Select(o=>o.Value).ToArray();
   await Task.Delay(700);Must(copies.Length==3&&copies.All(c=>c.LiveComposed)&&!plain.LiveComposed,"key and fill, corrected colors and bent corners are copies");
   var counts=copies.Select(c=>c.Drawings).ToArray();drawn=plain.Drawings;clock.Restart();await Task.Delay(1500);double span=clock.Elapsed.TotalSeconds;
   var rates=copies.Select((c,i)=>(c.Drawings-counts[i])/span).ToArray();string copied=string.Join(", ",rates.Select(r=>r.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)));
   Must(rates.All(r=>r is >=6 and <=23),"a copy follows, at most 20 times a second and with the desk's own two: "+copied);Must(plain.Drawings-drawn<=span*2+2,"the window beside them is left alone");
   foreach(var window in outputs.Keys.Except(earlier).ToArray())window.Close();
   // The same for letters that show what is behind them.
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Letters",[new(Guid.NewGuid(),ShapeType.Text,"LIVE",200,300,1520,480,Size:300,TextFill:"Invert behind")])));
   Must(await Until(()=>plain.LiveComposed,2000),"letters that show what is behind them are such a copy");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));Must(await Until(()=>!plain.LiveComposed,2000),"and without them the view is left alone again");

   // The end: at once for the window, soon for the helper.
   using var helper=HelperOf(run);clock.Restart();StopLiveInput();double cleared=clock.Elapsed.TotalMilliseconds;
   Must(!InputOnAir&&!liveInput.Running&&CurrentInput()==null&&liveInput.Latest==null&&run.Pictures.Latest==null&&cleared<100,FormattableString.Invariant($"clearing live video holds up nothing: {cleared:0.0} ms"));
   Must(await Task.Run(()=>run.WaitForEnd(5000))&&helper.WaitForExit(0),"its helper has ended");double gone=clock.Elapsed.TotalSeconds;
   return FormattableString.Invariant($"Test pattern: first picture after {opened:0.00} s. {numbers}. A Full HD capture with it took {costs[costs.Count/2]:0.0} ms, at most {costs[^1]:0.0}. Copies (fill, color, corners) were drawn {copied} times a second. Start and clear held the window up for {begun:0.0} and {cleared:0.0} ms, and the helper was gone after {gone:0.00} s.");
  }finally{
   Dispatcher.Hooks.OperationCompleted-=pass;StopLiveInput();if(engine.State.AudienceBlack)engine.Blackout();capture.StopRenderingTimers();
   foreach(var window in outputs.Keys.Except(others).ToArray())window.Close();
  }
 }

 /// <summary>The windows as an operator uses them, where nobody sees them: the size, the preview, the take, the closing and the clear. No camera is opened, and nothing is connected.</summary>
 async Task<string> LiveWindows(){
  const string title="Local video input",net="Network video input";var kept=videoWish;Window? open=null;
  bool says(string text)=>Within<TextBlock>(open!).Any(t=>t.Shown()&&t.Text.Contains(text));
  Window show(string caption,Action panel){panel();open=Opened(caption);return open;}
  void look(string picture){open!.UpdateLayout();SaveWindow(picture,open);double over=Within<ScrollViewer>(open).First().ScrollableHeight;Must(over<=0,FormattableString.Invariant($"{open.Title} is {over:0} too short"));}
  try{
   var w=show(title,LiveInputPanel);var size=Named<ComboBox>(w,T("Picture size"));
   Must(ReferenceEquals(size.SelectedItem,kept)&&size.IsEnabled&&says(T("Input off")),"the window of the local input begins as it was left");
   size.SelectedIndex=2;Press(w,"Synthetic test pattern");
   Must(await Until(()=>says(T("Test pattern")+"    1920 × 1080    ")&&says(" fps"),15000),"the window names the size and the rate: "+liveInput.Status);Must(!says(T("This source delivers a smaller picture. It is not enlarged."))&&!InputOnAir,"a preview as large as was asked for");
   look("live-input.png");Press(w,"Take input live");Must(InputOnAir&&await Until(()=>says(T("Live")+"    "+T("Test pattern"))&&!size.IsEnabled,2000),"the window says that the input is live");
   w.Close();await Task.Delay(300);Must(InputOnAir&&liveInput.Running,"closing the window does not end live video");
   w=show(title,LiveInputPanel);Must(says(T("Live")+"    "+T("Test pattern"))&&!Named<ComboBox>(w,T("Picture size")).IsEnabled&&videoWish==VideoWish.All[2],"the window opened again knows of it");
   Press(w,"Clear / stop camera");Must(!InputOnAir&&await Until(()=>says(T("Input off")),2000),"and clears it");w.Close();
   w=show(net,NetworkVideoPanel);Must(ReferenceEquals(Named<ComboBox>(w,T("Picture size")).SelectedItem,VideoWish.All[2])&&says(T("Network video off")),"both windows share the size");look("network-video.png");w.Close();

   // A screen reader hears what is new, and not each move of the measured rate. All in one go, so that nothing else on the desk can speak in between.
   var words=new StackPanel();var line=ProductionStatus();words.Children.Add(line);open=w=Dialog("Live video",words,420,200);w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();Must(await Until(()=>line.IsLoaded,5000),"a window with one line of status");
   var heard=new List<string>();foreach(string text in new[]{"Camera active    1280 × 720","Camera active    1280 × 720    29 fps","Camera active    1280 × 720    30 fps","Camera active    1280 × 720    29 fps","Camera active    1280 × 720    0 fps","Camera active    1280 × 720    30 fps","Camera active    640 × 480    30 fps","Input stopped"}){int before=LiveRegions.Raised;line.Text=text;if(LiveRegions.Raised>before)heard.Add(text);}
   Must(heard.SequenceEqual(["Camera active    1280 × 720","Camera active    1280 × 720    0 fps","Camera active    1280 × 720    30 fps","Camera active    640 × 480    30 fps","Input stopped"]),"a screen reader hears: "+string.Join(" / ",heard));
   return "Windows: the size, the preview, the take, closing, opening again and the clear, as an operator uses them. A moving rate is announced once.";
  }finally{if(open is {IsVisible:true})open.Close();StopLiveInput();videoWish=kept;}
 }

 /// <summary>Starting and stopping never holds up the window, not even when a driver does not let go of the camera. The guard of a recording allows less than that takes.</summary>
 async Task<string> LiveStops(){
  var clock=new Stopwatch();double slowest=0;LiveRun? last=null;var hd=VideoWish.All[1];
  void timed(Action act){clock.Restart();act();slowest=Math.Max(slowest,clock.Elapsed.TotalMilliseconds);}
  // As a hurried operator does it: each stop comes at another moment of the start before.
  foreach(int wait in new[]{0,0,15,40,90,160,250,400,700,0,0}){timed(()=>liveInput.Start(null,true,hd));last=liveInput.Run;if(wait>0)await Task.Delay(wait);timed(liveInput.Stop);}
  timed(()=>liveInput.Start(null,true,hd));
  Must(await Until(()=>liveInput.Latest is {PixelWidth:1280},20000),"after eleven hurried starts a picture comes: "+liveInput.Status);Must(last!.WaitForEnd(0),"only one helper at a time has the camera");
  timed(liveInput.Stop);Must(slowest<60,FormattableString.Invariant($"no start and no stop holds up the window: {slowest:0.0} ms"));

  // A helper that neither listens nor hands anything over, as behind a driver that hangs. This one talks to this computer only.
  int id=0;long began=0;
  var stuck=new LiveRun("","Opening the camera",VideoWish.Standard,null,r=>{
   var p=r.Open(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"ping.exe"),"-n 60 127.0.0.1"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true},asks:true);
   Volatile.Write(ref id,p.Id);p.StandardOutput.ReadToEnd();
  });
  Must(await Until(()=>Volatile.Read(ref id)!=0,10000),"the stuck helper runs");using var seen=Process.GetProcessById(id);
  var next=new LiveRun("","Opening the camera",VideoWish.Standard,stuck,_=>Volatile.Write(ref began,Stopwatch.GetTimestamp()));
  await Task.Delay(100);Must(Volatile.Read(ref began)==0&&next.Running&&!seen.HasExited,"the next start waits until the camera is free");
  long at=Stopwatch.GetTimestamp();timed(stuck.Stop);double held=clock.Elapsed.TotalMilliseconds;Must(held<30&&!stuck.Running,FormattableString.Invariant($"a stuck helper does not hold up the window: {held:0.0} ms"));
  Must(await Until(()=>Volatile.Read(ref began)!=0,8000),"then the next one begins");double after=(began-at)/(double)Stopwatch.Frequency;
  Must(seen.WaitForExit(0)&&after is >=LiveRun.Patience/1000d-.05 and <3,FormattableString.Invariant($"the stuck helper gets its time and is ended: {after:0.00} s"));
  // What is started can be a small launcher with the decoder behind it. The decoder holds the other end of the pipe, so the reader comes to its end only when both have ended.
  Volatile.Write(ref id,0);
  var behind=new LiveRun("","Connecting to the video source",VideoWish.Standard,null,r=>{
   var p=r.Open(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c ping.exe -n 60 127.0.0.1"){WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true},asks:false);
   if(p.StandardOutput.ReadLine()!=null)Volatile.Write(ref id,p.Id);p.StandardOutput.ReadToEnd();
  });
  Must(await Until(()=>Volatile.Read(ref id)!=0,10000),"the decoder behind a launcher runs");timed(behind.Stop);Must(await Task.Run(()=>behind.WaitForEnd(3000)),"a stop ends a launcher and the decoder behind it");
  // A driver that never lets go: the next source comes all the same, only later.
  var never=new ManualResetEventSlim();Volatile.Write(ref began,0);var deaf=new LiveRun("","Opening the camera",VideoWish.Standard,null,_=>never.Wait());await Task.Delay(50);at=Stopwatch.GetTimestamp();timed(deaf.Stop);
  var beyond=new LiveRun("","Opening the camera",VideoWish.Standard,deaf,_=>Volatile.Write(ref began,Stopwatch.GetTimestamp()));bool came=await Until(()=>Volatile.Read(ref began)!=0,LiveRun.Longest+3000);never.Set();
  double late=(began-at)/(double)Stopwatch.Frequency;Must(came&&late>=LiveRun.Longest/1000d-.05&&beyond.WaitForEnd(2000),FormattableString.Invariant($"a source that never lets go does not stop the next one: {late:0.00} s"));
  Must(slowest<60,FormattableString.Invariant($"no start and no stop holds up the window: {slowest:0.0} ms"));
  // The other way round: a helper that ends by itself, as when a camera is pulled out.
  liveInput.Start(null,true,hd);Must(await Until(()=>liveInput.Latest!=null,20000),"one more picture");var lost=liveInput.Run!;using(var helper=HelperOf(lost))helper.Kill();
  Must(await Until(()=>!lost.Running,3000)&&liveInput.Latest==null&&liveInput.Status.Contains(T("Input stopped")),"a lost camera is said to be lost, and its last picture goes: "+liveInput.Status);liveInput.Stop();
  return FormattableString.Invariant($"Starts and stops: the slowest of 27 held the window up for {slowest:0.0} ms. A helper that did not let go was ended after {after:0.00} s, and only then did the next one begin. Behind a source that could not be ended at all it began after {late:0.00} s.");
 }

 /// <summary>
 /// The way of a camera through Windows' own media reader, with films in the place of a camera: the film's own size and beat first, then the same picture as RGB.
 /// That is all but the opening of a camera and its list of types.
 /// </summary>
 async Task<string> LiveFilms(string folder){
  var told=new List<string>();
  foreach(var(width,height,fps,wish,w,h,rate) in new[]{(1280,720,50,VideoWish.All[2],1280,720,25d),(1920,1080,30,VideoWish.All[2],1920,1080,30),(1920,1080,30,VideoWish.All[1],1280,720,30),(640,480,30,VideoWish.All[2],640,480,30)}){
   string name=$"{width} × {height} with {fps}, {wish.Name}",file=Path.Combine(folder,$"film-{width}-{fps}.mp4");const int seconds=4;
   if(!File.Exists(file))using(var writer=new Mp4Writer(file,AppPlaces.Helper("MediaEncoder"),width,height,fps)){
    await writer.Ready;int stride=(width*3+3)&~3;var clean=new byte[stride*height];
    for(int y=0;y<height;y++)for(int x=0;x<width;x++){int at=y*stride+x*3;bool upper=y>=height/2;(clean[at],clean[at+1],clean[at+2])=upper?((byte)0x0A,(byte)0x50,(byte)0xDC):((byte)0xD2,(byte)0x50,(byte)0x14);} // The lowest row comes first.
    for(int i=0;i<fps*seconds;i++){
     var frame=(byte[])clean.Clone();int bar=i*16%(width-64);for(int y=0;y<height;y++)frame.AsSpan(y*stride+bar*3,64*3).Fill(255);
     while(writer.Room==0)await Task.Delay(5);
     writer.SubmitCapturedFrame(frame);
    }
    await Task.Run(writer.Finish);
   }
   var info=liveInput.Info("--film",file,wish.Width.ToString(System.Globalization.CultureInfo.InvariantCulture),wish.Height.ToString(System.Globalization.CultureInfo.InvariantCulture));
   var run=new LiveRun("","Opening the camera",wish,null,r=>LiveInputBus.Read(r,info,"Camera active"));
   try{
    Must(await Until(()=>run.Pictures.Latest!=null||!run.Running,15000)&&run.Running,name+" is read: "+LiveRun.Line(run,"Input off"));
    var seen=await WatchLive(run,w,h,12,2.6,name);AtRate(seen.Rate,rate,name);Must(seen.Places>=20&&run.Smaller==(w<wish.Width),name+" moves, and a smaller source is said to be one");
    Must(await Until(()=>!run.Running,8000)&&run.Pictures.Latest==null,name+" comes to its end");
    told.Add(FormattableString.Invariant($"{name}: {w} × {h} with {seen.Rate:0.0}")+(LiveRun.Line(run,"Input off").Contains("Type changed")?", and its decoder stated its format once more":""));
   }finally{run.Stop();Must(await Task.Run(()=>run.WaitForEnd(5000)),name+": the helper has ended");}
  }
  return "Films through Windows' media reader: "+string.Join(". ",told)+".";
 }

 /// <summary>The same picture from the network, by way of the real decoder: larger and smaller sources, 50 pictures a second, the standard picture, and RTSP and HLS from servers on this computer.</summary>
 async Task<string> LiveFromNetwork(string folder){
  var ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));if(ffmpeg==null)return "The network part was left out, because the optional FFmpeg is not here.";
  static string bars(int w,int h,int fps)=>$"color=c=0xDC500A:s={w}x{h/2}:r={fps}[a];color=c=0x1450D2:s={w}x{h/2}:r={fps}[b];[a][b]vstack[c];color=c=white:s={w/30}x{h}:r={fps}[d];[c][d]overlay=x='mod(n*{w/240},{w-w/30})'";
  Process begin(params string[] arguments){
   var start=new ProcessStartInfo(ffmpeg){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};foreach(var one in new[]{"-hide_banner","-nostdin","-loglevel","error","-y"}.Concat(arguments))start.ArgumentList.Add(one);
   return Process.Start(start)??throw new IOException("A made-up source did not start");
  }
  static int spare(){using var free=new TcpListener(IPAddress.Loopback,0);free.Start();return((IPEndPoint)free.LocalEndpoint).Port;}
  // The first start of so large a program can take seconds. After it a decoder listens well within the 700 ms below.
  using(var warm=begin("-f","lavfi","-i","color=s=64x64:d=0.1","-f","null","-")){_=warm.StandardError.ReadToEndAsync();await warm.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));}
  string[] coded=["-an","-c:v","libx264","-preset","ultrafast","-tune","zerolatency","-pix_fmt","yuv420p"];
  var told=new List<string>();
  foreach(var(width,height,fps,wish,w,h,rate) in new[]{(1280,720,30,VideoWish.All[2],1280,720,30d),(1920,1080,50,VideoWish.All[1],1280,720,25),(1920,1080,30,VideoWish.All[2],1920,1080,30),(1920,1080,30,VideoWish.Standard,640,360,15)}){
   string name=$"{width} × {height} with {fps} from the network, {wish.Name}";string url=$"rtmp://127.0.0.1:{spare()}/live/check";var session=new VideoPreviewSession(this,VideoSource.Network);session.Preview(()=>networkVideo.Start(ffmpeg,url,true,null,wish));var run=networkVideo.Run!;
   await Task.Delay(700);Must(run.Running,name+": the decoder listens");
   using var source=begin(["-re","-f","lavfi","-i",bars(width,height,fps),"-t","12",..coded,"-g",fps.ToString(System.Globalization.CultureInfo.InvariantCulture),"-f","flv",url]);var errors=source.StandardError.ReadToEndAsync();
   try{
    Must(await Until(()=>session.Frame!=null||!run.Running,15000)&&run.Running,name+" arrives: "+networkVideo.Status);
    await Task.Delay(600);var seen=await WatchLive(run,w,h,Math.Max(6,w/160),2.6,name);AtRate(seen.Rate,rate,name);Must(seen.Places>=15&&run.Smaller==(w<wish.Width),name+" moves, and a smaller source is said to be one");
    Must(!networkVideo.Status.Contains("127.0.0.1")&&networkVideo.Status.Contains($"{w} × {h}"),"the status names the size and never the address");
    using var decoder=HelperOf(run);var clock=Stopwatch.StartNew();session.Clear();double cleared=clock.Elapsed.TotalMilliseconds;
    Must(cleared<60&&!networkVideo.Running&&await Task.Run(()=>run.WaitForEnd(3000))&&decoder.WaitForExit(0),FormattableString.Invariant($"{name}: a stop is quick for the window and ends the decoder, {cleared:0.0} ms"));
    told.Add(FormattableString.Invariant($"{name}: {w} × {h} with {seen.Rate:0.0}"));
   }finally{StopInputSources();if(!source.HasExited)source.Kill();await source.WaitForExitAsync();_=await errors;}
  }
  // A decoder that still waits for its source has to end as well. Left alone it keeps its port for 15 s, and the next start waits for it.
  networkVideo.Start(ffmpeg,$"rtmp://127.0.0.1:{spare()}/live/check",true);var waiting=networkVideo.Run!;await Task.Delay(700);
  using(var idle=HelperOf(waiting)){Must(!idle.HasExited&&networkVideo.Status.Contains(T("Waiting for incoming network video")),"a decoder waits for its source: "+networkVideo.Status);networkVideo.Stop();Must(await Task.Run(()=>waiting.WaitForEnd(3000))&&idle.WaitForExit(0),"a stop ends the decoder that still waits for its source");}
  async Task make(string what,params string[] arguments){
   using var maker=begin(arguments);var errors=maker.StandardError.ReadToEndAsync();await maker.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));Must(maker.ExitCode==0,what+": "+await errors);
  }
  using var closed=new CancellationTokenSource();

  // RTSP, as a network camera speaks it. The camera is made up: it answers, and then it sends a film in the film's own time. Every address is a wrong one until then.
  networkVideo.Start(ffmpeg,$"rtsp://127.0.0.1:{spare()}/film",false,null,VideoWish.All[1]);var nobody=networkVideo.Run!;
  Must(await Until(()=>!nobody.Running,15000)&&networkVideo.Status==T("No network video arrived. Check the address and the source."),"an address where nobody answers: "+networkVideo.Status);
  string film=Path.Combine(folder,"camera.ts");await make("a film for the made-up network camera",["-f","lavfi","-i",bars(1280,720,30),"-t","9",..coded,"-g","1","-f","mpegts",film]);
  var gate=new TcpListener(IPAddress.Loopback,0);gate.Start();_=ServeCamera(gate,File.ReadAllBytes(film),9,closed.Token);
  try{
   var session=new VideoPreviewSession(this,VideoSource.Network);session.Preview(()=>networkVideo.Start(ffmpeg,$"rtsp://127.0.0.1:{((IPEndPoint)gate.LocalEndpoint).Port}/film",false,null,VideoWish.All[1]));var run=networkVideo.Run!;
   Must(await Until(()=>session.Frame!=null||!run.Running,20000)&&run.Running,"RTSP arrives: "+networkVideo.Status);
   await Task.Delay(1000);var seen=await WatchLive(run,1280,720,8,2.6,"RTSP");AtRate(seen.Rate,30,"RTSP");Must(seen.Places>=25,"RTSP moves evenly");
   Must(await Until(()=>!run.Running,12000)&&networkVideo.Status==T("Network video disconnected."),"the end of an RTSP camera is said, without the address: "+networkVideo.Status);
   told.Add(FormattableString.Invariant($"RTSP: 1280 × 720 with {seen.Rate:0.0}"));
  }finally{gate.Stop();StopInputSources();}

  // HLS comes in pieces of two seconds. They have to pass in their own time. A list of several sizes names the small one first here.
  foreach(var(name,width,height) in new[]{("live",1280,720),("small",640,360)})
   await make("four pieces of HLS",["-f","lavfi","-i",bars(width,height,30),"-t","8",..coded,"-g","60","-f","hls","-hls_time","2","-hls_playlist_type","vod","-hls_segment_filename",Path.Combine(folder,name+"%d.ts"),Path.Combine(folder,name+".m3u8")]);
  File.WriteAllText(Path.Combine(folder,"several.m3u8"),"#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=400000,RESOLUTION=640x360\nsmall.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=2000000,RESOLUTION=1280x720\nlive.m3u8\n");
  var door=new TcpListener(IPAddress.Loopback,0);door.Start();
  async Task serve(TcpClient client){
   using(client)try{
    var wire=client.GetStream();var asked=new StringBuilder();var some=new byte[2048];
    while(!asked.ToString().Contains("\r\n\r\n")){int n=await wire.ReadAsync(some,closed.Token);if(n==0||asked.Length>16000)return;asked.Append(Encoding.ASCII.GetString(some,0,n));}
    var file=Path.Combine(folder,Path.GetFileName(asked.ToString().Split(' ')[1]));bool there=File.Exists(file);var body=there?await File.ReadAllBytesAsync(file,closed.Token):Array.Empty<byte>();
    await wire.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(there?"200 OK":"404 Not Found")}\r\nContent-Type: {(file.EndsWith(".m3u8")?"application/vnd.apple.mpegurl":"video/mp2t")}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"),closed.Token);
    await wire.WriteAsync(body,closed.Token);client.Client.Shutdown(SocketShutdown.Send);
   }catch(Exception e) when(e is IOException or OperationCanceledException or SocketException or ObjectDisposedException){}
  }
  async Task accept(){try{while(true)_=serve(await door.AcceptTcpClientAsync(closed.Token));}catch(Exception e) when(e is OperationCanceledException or SocketException or ObjectDisposedException){}}
  _=accept();
  string shelf=$"http://127.0.0.1:{((IPEndPoint)door.LocalEndpoint).Port}/";
  try{
   var session=new VideoPreviewSession(this,VideoSource.Network);session.Preview(()=>networkVideo.Start(ffmpeg,shelf+"several.m3u8",false,null,VideoWish.All[1]));var several=networkVideo.Run!;
   Must(await Until(()=>session.Frame!=null||!several.Running,20000)&&several.Running,"HLS with several sizes arrives: "+networkVideo.Status);
   Must(session.Frame is {PixelWidth:1280,PixelHeight:720},$"of several sizes in HLS the largest that is of use is taken: {session.Frame?.PixelWidth} × {session.Frame?.PixelHeight}");session.Clear();
   session.Preview(()=>networkVideo.Start(ffmpeg,shelf+"live.m3u8",false,null,VideoWish.All[1]));var run=networkVideo.Run!;
   Must(await Until(()=>session.Frame!=null||!run.Running,20000)&&run.Running,"HLS arrives: "+networkVideo.Status);
   await Task.Delay(1000);var seen=await WatchLive(run,1280,720,8,3,"HLS");AtRate(seen.Rate,30,"HLS");Must(seen.Places>=30,"HLS moves evenly");
   Must(await Until(()=>!run.Running,12000)&&networkVideo.Status.Contains(T("Network video disconnected."))&&!networkVideo.Status.Contains("127.0.0.1"),"the end of an HLS film is said, without the address: "+networkVideo.Status);
   told.Add(FormattableString.Invariant($"HLS: 1280 × 720 with {seen.Rate:0.0}"));

   // The third and the fourth piece of this list are smaller. The picture keeps the size it began with, and it goes on.
   File.WriteAllText(Path.Combine(folder,"changing.m3u8"),"#EXTM3U\n#EXT-X-VERSION:3\n#EXT-X-TARGETDURATION:2\n#EXT-X-PLAYLIST-TYPE:VOD\n"+string.Concat(new[]{"live0","live1","small2","small3"}.Select(piece=>$"#EXTINF:2.0,\n{piece}.ts\n"))+"#EXT-X-ENDLIST\n");
   session.Preview(()=>networkVideo.Start(ffmpeg,shelf+"changing.m3u8",false,null,VideoWish.All[1]));var changing=networkVideo.Run!;
   Must(await Until(()=>session.Frame!=null||!changing.Running,20000)&&changing.Running,"HLS that will change its size arrives: "+networkVideo.Status);
   await Task.Delay(4600);var later=await WatchLive(changing,1280,720,14,2,"HLS that has changed its size");AtRate(later.Rate,30,"HLS that has changed its size");Must(later.Places>=20,"HLS that has changed its size moves on");session.Clear();
   told.Add(FormattableString.Invariant($"HLS that changed to 640 × 360 in the middle: still 1280 × 720 with {later.Rate:0.0}"));
  }finally{closed.Cancel();door.Stop();StopInputSources();}
  return "Network video on this computer: "+string.Join(". ",told)+".";
 }

 /// <summary>A network camera on this computer. It answers as one does and then sends its film, a transport stream, in the film's own time over the same connection.</summary>
 static async Task ServeCamera(TcpListener door,byte[] film,double seconds,CancellationToken closed){
  try{
   using var client=await door.AcceptTcpClientAsync(closed);client.NoDelay=true;var wire=client.GetStream();var asked=new StringBuilder();var some=new byte[2048];
   const string about="v=0\r\no=- 0 0 IN IP4 127.0.0.1\r\ns=Check\r\nt=0 0\r\nm=video 0 RTP/AVP 33\r\na=control:film\r\n";
   for(bool playing=false;!playing;){
    int end;while((end=asked.ToString().IndexOf("\r\n\r\n",StringComparison.Ordinal))<0){int n=await wire.ReadAsync(some,closed);if(n==0||asked.Length>16000)return;asked.Append(Encoding.ASCII.GetString(some,0,n));}
    var lines=asked.ToString(0,end).Split("\r\n");asked.Remove(0,end+4);string what=lines[0].Split(' ')[0],number=lines.First(line=>line.StartsWith("CSeq:",StringComparison.OrdinalIgnoreCase));playing=what=="PLAY";
    string more=what switch{"DESCRIBE"=>$"Content-Type: application/sdp\r\nContent-Length: {about.Length}\r\n\r\n{about}","SETUP"=>"Session: 1\r\nTransport: RTP/AVP/TCP;unicast;interleaved=0-1\r\n\r\n","PLAY"=>"Session: 1\r\n\r\n",_=>"Public: OPTIONS, DESCRIBE, SETUP, PLAY, TEARDOWN\r\n\r\n"};
    await wire.WriteAsync(Encoding.ASCII.GetBytes($"RTSP/1.0 200 OK\r\n{number}\r\n{more}"),closed);
   }
   var packet=new byte[16+7*188];var clock=Stopwatch.StartNew();ushort count=0;
   for(int at=0;at<film.Length;count++){
    int size=Math.Min(packet.Length-16,film.Length-at);double due=seconds*at/film.Length;while(clock.Elapsed.TotalSeconds<due)await Task.Delay(10,closed);
    packet[0]=(byte)'$';packet[1]=0;BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(2),(ushort)(12+size)); // How it travels on this connection, then the head of RTP.
    packet[4]=0x80;packet[5]=33;BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(6),count);BinaryPrimitives.WriteUInt32BigEndian(packet.AsSpan(8),(uint)(due*90000));BinaryPrimitives.WriteUInt32BigEndian(packet.AsSpan(12),1);
    film.AsSpan(at,size).CopyTo(packet.AsSpan(16));await wire.WriteAsync(packet.AsMemory(0,16+size),closed);at+=size;
   }
  }catch(Exception e) when(e is IOException or OperationCanceledException or SocketException or ObjectDisposedException){}
 }

 /// <summary>For the sustained check with live video: Full HD beneath the slides and in a window for as long as it lasts. Its limits stay as strict as without.</summary>
 async Task LiveUnderCapture(){
  liveInput.Start(null,true,VideoWish.All[^1]);Must(await Until(()=>liveInput.Latest!=null,15000),"Full HD live video beneath the capture");TakeLiveInput();OpenOutput(false,null);
  await Task.Delay(1000);liveBefore=(liveInput.Run!.Pictures.Shown,Stopwatch.GetTimestamp());
 }
 (int Shown,long At) liveBefore;
 /// <summary>What became of that live video during the capture.</summary>
 string LiveBeneath(){
  var run=liveInput.Run;Must(InputOnAir&&run is {Running:true},"the live video beneath lasts as long as the capture");double seconds=Stopwatch.GetElapsedTime(liveBefore.At).TotalSeconds;
  return FormattableString.Invariant($" Live video of {run.Pictures.Arriving.Width} × {run.Pictures.Arriving.Height} was beneath the whole time: {run.Pictures.Arriving.Rate:0.0} pictures a second arrived at the end, {(run.Pictures.Shown-liveBefore.Shown)/seconds:0.0} were shown over {seconds:0.0} s.");
 }
}
#endif
