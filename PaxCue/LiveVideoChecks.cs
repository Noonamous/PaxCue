using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;

/// <summary>
/// Live video without a camera, a network or a window: which picture a camera is asked for, what a decoder is told and what is believed of its answer,
/// that pictures reach the window whole, the newest first, without waiting and without a new block of memory for each, and what the operator reads about it.
/// </summary>
internal static class LiveVideoChecks{
 internal static void Run(Action<bool,string> need){Sizes(need);Choice(need);Decoder(need);Bitmaps(need);OnWindow(()=>{Pictures(need);Words(need);});}

 static void Sizes(Action<bool,string> need){
  need(new[]{(60d,2),(59.94,2),(50,2),(30,1),(29.97,1),(25,1),(23.976,1),(15,1),(90,3),(120,4),(0,1),(-5,1),(double.NaN,1),(double.PositiveInfinity,1)}.All(x=>CameraTypes.Every(x.Item1)==x.Item2),"a fast source keeps an even beat");
  void arrives(int width,int height,VideoWish wish,int wide,int high)=>need(CameraTypes.Arrives(width,height,wish.Width,wish.Height)==(wide,high),$"{width} × {height} arrives as {wide} × {high} when {wish.Name} is asked for");
  var(hd,full)=(VideoWish.All[1],VideoWish.All[2]);
  arrives(1280,720,full,1280,720);arrives(640,480,hd,640,480);arrives(720,576,full,720,576); // Never enlarged.
  arrives(1920,1080,hd,1280,720);arrives(3840,2160,full,1920,1080);arrives(1600,1200,hd,960,720);arrives(1920,1200,full,1728,1080);arrives(1080,1920,full,608,1080);
  need(VideoWish.All[0]==VideoWish.Standard&&VideoWish.Standard is {Width:0,Height:0}&&hd is {Width:1280,Height:720}&&full is {Width:1920,Height:1080}&&full.Label=="Full HD    1920 × 1080","the sizes that can be chosen");
 }

 static void Choice(Action<bool,string> need){
  var(hd,full)=(VideoWish.All[1],VideoWish.All[2]);
  // Width, height, pictures a second, and how it is compressed: 0 not at all, 1 as MJPG, 2 as H.264.
  void best(string source,VideoWish wish,int expected,params (int Width,int Height,double Rate,int Packing)[] offered){
   var all=offered.Select((o,i)=>new CameraType(i,o.Width,o.Height,o.Rate,o.Packing)).ToList();
   foreach(var order in new[]{all,Enumerable.Reverse(all).ToList()})
    need(CameraTypes.Best(order,wish.Width,wish.Height)?.Index==expected,$"{source}, {wish.Name}: chose {CameraTypes.Best(order,wish.Width,wish.Height)}");
  }
  (int,int,double,int)[] webcam=[(640,480,30,0),(1280,720,10,0),(1920,1080,5,0),(640,480,30,1),(1280,720,30,2),(1920,1080,30,2),(1280,720,30,1),(1920,1080,30,1)];
  best("a camera on a slow cable",hd,6,webcam);best("a camera on a slow cable",full,7,webcam); // MJPG, because H.264 comes later.
  best("one with H.264 only",full,5,webcam[..6]);
  best("one that is only large when it is slow",hd,0,webcam[..3]);best("one that is only large when it is slow",full,0,webcam[..3]);
  (int,int,double,int)[] card=[(1920,1080,60,0),(1920,1080,50,0),(1920,1080,30,0),(1920,1080,25,0),(1280,720,60,0),(1280,720,50,0)];
  best("a capture card",full,2,card);best("a capture card",hd,4,card); // Its own 720 lines rather than 1080 scaled down, and 60 rather than 50, because every second one of 60 makes 30.
  best("a camera with more than was asked for",full,0,(3840,2160,30,1));best("two that both have to be scaled down",full,1,(3840,2160,30,1),(2560,1440,30,1));
  best("film",full,0,(1920,1080,23.976,0),(1280,720,30,0));best("a rate that moves",full,1,(1920,1080,14,0),(640,360,15,0));
  best("the same twice",full,1,(1920,1080,30,1),(1920,1080,30,0));best("tall pictures",full,0,(1080,1920,30,0),(480,640,30,0));
  need(CameraTypes.Best([],1280,720)==null&&CameraTypes.Best([new(0,8,8,30,0),new(1,0,0,30,0)],1280,720)==null,"a camera without a usable picture");
 }

 static void Decoder(Action<bool,string> need){
  var(hd,full)=(VideoWish.All[1],VideoWish.All[2]);
  string[] asked(string url,bool listen,VideoWish wish){
   var start=NetworkVideoBus.Decoder("ffmpeg-of-this-check",NetworkVideoEndpoint.Parse(url,listen),listen,wish);
   need(start is {UseShellExecute:false,CreateNoWindow:true,RedirectStandardOutput:true,RedirectStandardError:true}&&start.Arguments.Length==0&&!start.Environment.ContainsKey("FFREPORT"),"a decoder without a shell, a window or a log file");
   return [..start.ArgumentList];
  }
  string after(string[] a,string name){int i=Array.IndexOf(a,name);need(i>=0&&i==Array.LastIndexOf(a,name)&&i+1<a.Length,name+" is there once");return i>=0&&i+1<a.Length?a[i+1]:"";}
  foreach(var(url,listen) in new[]{("rtmp://127.0.0.1:1935/live/check",false),("rtmp://127.0.0.1:1935/live/check",true),("rtsp://127.0.0.1/check",false),("https://127.0.0.1/check.m3u8",false),("http://127.0.0.1:8000/check.m3u8",false)}){
   var usual=asked(url,listen,VideoWish.Standard);
   need(after(usual,"-vf")=="fps=15,scale=640:360:force_original_aspect_ratio=decrease,pad=640:360:(ow-iw)/2:(oh-ih)/2,vflip"&&!usual.Contains("-r")&&after(usual,"-probesize")=="32768","the standard picture is what it always was");
   foreach(var wish in new[]{hd,full}){
    var a=asked(url,listen,wish);string chain=after(a,"-vf");
    need(chain.Contains($"w='round(iw*min(1,min({wish.Width}/iw,{wish.Height}/ih)))'")&&chain.Contains($"h='round(ih*min(1,min({wish.Width}/iw,{wish.Height}/ih)))'")&&!chain.Contains("fps=")&&!chain.Contains("pad=")&&chain.EndsWith(",vflip"),wish.Name+" from the network is never enlarged and keeps its own beat");
    need(chain.Contains("0.0249")&&after(a,"-r")=="30"&&after(a,"-probesize")=="2000000","every second picture of 50 or 60");
    need(!chain.Contains("force_original")&&after(a,"-reinit_filter")=="0"&&Array.IndexOf(a,"-reinit_filter")<Array.IndexOf(a,"-i")&&!usual.Contains("-reinit_filter"),"a source that changes its size keeps the filters it began with");
   }
   foreach(var a in new[]{usual,asked(url,listen,full)}){
    need(after(a,"-i")==url&&a.Count(x=>x.Contains("127.0.0.1"))==1&&a.Contains("-nostdin")&&after(a,"-loglevel")=="error"&&after(a,"-protocol_whitelist").Length>0,"the address stands in one place");
    need(a.Contains("-re")==url.StartsWith("http")&&(!a.Contains("-re")||Array.IndexOf(a,"-re")<Array.IndexOf(a,"-i")),"only pieces of HLS are read in their own time");
    bool rtsp=url.StartsWith("rtsp");
    need(a.Contains("-listen")==listen&&a.Contains("-timeout")==(listen||rtsp)&&a.Contains("-rw_timeout")==!(listen||rtsp),"each source has the one limit that it knows");
    need(!listen||after(a,"-timeout")=="15","a listener waits as long as before");need(!rtsp||after(a,"-timeout")=="8000000"&&after(a,"-rtsp_transport")=="tcp","RTSP comes over one connection and says when nothing comes");
    need(a.Contains("-map")==(a==usual),"the larger sizes take the largest picture of several");
    need(a[^1]=="pipe:1"&&after(a,"-f")=="image2pipe"&&after(a,"-c:v")=="bmp"&&after(a,"-pix_fmt")=="bgra"&&a.Contains("-an"),"pictures that say how large they are, and no sound");
   }
  }
 }

 static void Bitmaps(Action<bool,string> need){
  static byte[] head(int width,int height,int bits=32,int start=54,int kind=40,int packed=0,int planes=1,int? size=null){
   var h=new byte[54];h[0]=(byte)'B';h[1]=(byte)'M';
   void put(int at,int value)=>BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(at),value);
   put(2,size??unchecked(54+width*height*4));put(10,start);put(14,kind);put(18,width);put(22,height);h[26]=(byte)planes;h[28]=(byte)bits;put(30,packed);return h;
  }
  foreach(var(w,h) in new[]{(640,360),(1280,720),(1920,1080),(608,1080),(2,2)})need(NetworkVideoBus.BitmapSize(head(w,h))==(w,h),$"a picture of {w} × {h}");
  bool refused(byte[] h){try{NetworkVideoBus.BitmapSize(h);return false;}catch(InvalidDataException){return true;}}
  var good=head(1280,720);byte[] other(int at,byte value){var h=(byte[])good.Clone();h[at]=value;return h;}
  need(new[]{head(1921,1080),head(1920,1081),head(1,720),head(1280,0),head(1280,-720),head(-1280,720),head(int.MaxValue,2),head(1920,int.MaxValue),head(0,0)}.All(refused),"a picture of a size that nobody asked for");
  need(new[]{head(1280,720,bits:24),head(1280,720,start:1078),head(1280,720,kind:124),head(1280,720,packed:3),head(1280,720,planes:2),head(1280,720,size:54),head(1280,720,size:54+1280*720*4+4),other(0,(byte)'P'),other(1,(byte)'N')}.All(refused),"a picture of another kind");
  need(new byte[][]{[],good[..53],[..good,0]}.All(refused),"a head that is not whole");
 }

 // A thread with a window's own loop, so that the desk's timers stay out of it.
 static void OnWindow(Action run){
  Exception? fault=null;
  var window=new Thread(()=>{try{run();}catch(Exception e){fault=e;}finally{Dispatcher.CurrentDispatcher.InvokeShutdown();}}){IsBackground=true,Name="PaxCue live video check"};
  window.SetApartmentState(ApartmentState.STA);window.Start();window.Join();
  if(fault!=null)throw new InvalidOperationException("Live video check: "+fault.Message,fault);
 }
 static void Pictures(Action<bool,string> need){
  const int W=320,H=180;var loop=Dispatcher.CurrentDispatcher;
  int posted=0;DispatcherHookEventHandler count=(_,e)=>{if(e.Operation.Priority==DispatcherPriority.Background)Interlocked.Increment(ref posted);};
  void turn()=>loop.Invoke(()=>{},DispatcherPriority.ContextIdle);
  // A picture is one value all over. If it is not, it was put together from two.
  static void paint(byte[] picture,int value)=>MemoryMarshal.Cast<byte,int>(picture.AsSpan()).Fill(value);
  var points=new int[W*H];
  int value(BitmapSource? picture){picture!.CopyPixels(points,W*4,0);return Array.TrueForAll(points,p=>p==points[0])?points[0]&0xFFFFFF:-1;}
  static void pause()=>Thread.Sleep(LivePictures.Spacing+4);

  var pictures=new LivePictures(loop);var clock=new Stopwatch();
  need(pictures.Latest==null&&pictures.Arriving is (0,0,_)&&pictures.Shown==0,"nothing before the first picture");
  loop.Hooks.OperationPosted+=count;
  void send(int v,int width=W,int height=H){paint(pictures.Next(width,height),v);pictures.Ready();}
  for(int i=1;i<=50;i++)send(i);
  need(posted==1,$"one request for 50 pictures, not {posted}");
  var first=pictures.Latest;need(value(first)==50&&pictures.Shown==1,"the newest picture is the one that is shown");
  turn();need(pictures.Shown==1&&ReferenceEquals(first,pictures.Latest),"nothing is copied twice");
  pause();send(51);need(posted==2,"after the window has answered it is asked again");turn();
  need(value(first)==51&&pictures.Shown==2&&ReferenceEquals(first,pictures.Latest),"the bitmap on the screens stays and is changed in place");
  // Filling without Ready: the next one is begun, but it is not a picture yet.
  paint(pictures.Next(W,H),99);pause();need(value(pictures.Latest)==51,"half a picture is never shown");pictures.Ready();turn();need(value(pictures.Latest)==99,"and then the whole one");
  need(pictures.Arriving is (W,H,>0),"what arrives has a size and a rate");

  // Another size is another bitmap. The one before keeps its last picture.
  pause();send(7,160,90);turn();var second=pictures.Latest;
  need(second is {PixelWidth:160,PixelHeight:90}&&!ReferenceEquals(first,second)&&value(first)==99&&pictures.Arriving is (160,90,_),"another size gets a bitmap of its own");
  pause();send(8);turn();need(pictures.Latest is {PixelWidth:W}&&value(pictures.Latest)==8,"and back again");

  // The reader overtakes the window in the middle of a copy: two more pictures are complete by then and a third is begun. None of them may touch the one that is being copied.
  var usual=pictures.Take;pause();send(70);pictures.Take=b=>{pictures.Take=usual;send(71);send(72);paint(pictures.Next(W,H),73);return usual(b);};
  need(value(pictures.Latest)==70,"a picture is left alone while it is copied");pause();turn();need(value(pictures.Latest)==72,"and the newest whole one follows");

  // A fast source: every second picture, in an even beat. The last one is never lost, because some sources only send what changes.
  var fast=new LivePictures(loop);void swift(int v){paint(fast.Next(W,H),v);fast.Ready(2);}
  swift(31);swift(32);need(value(fast.Latest)==31,"of a fast source every second picture is left out");
  fast.Settle();pause();need(value(fast.Latest)==32,"the last picture of a fast source comes when nothing follows it");
  fast.Settle();pause();need(value(fast.Latest)==32&&fast.Shown==2,"and it comes once");
  swift(33);pause();need(value(fast.Latest)==33,"the beat goes on");swift(34);swift(35);pause();need(value(fast.Latest)==35&&fast.Shown==4,"and stays even");
  fast.Settle();pause();need(value(fast.Latest)==35&&fast.Shown==4,"nothing was left out just now");turn();

  // Busy screens hold the bitmap for a moment. With no monitor left they hold it for good, and a recording has to go on.
  pause();send(60);turn();var held=pictures.Latest;clock.Start();pictures.Take=b=>!ReferenceEquals(b,held)&&usual(b);
  pause();send(61);turn();need(clock.ElapsedMilliseconds>LivePictures.Held-20||ReferenceEquals(held,pictures.Latest)&&value(held)==60,"a bitmap that the screens still hold is left alone"); // Unless this computer paused in between.
  Thread.Sleep(LivePictures.Held);var fresh=pictures.Latest;need(!ReferenceEquals(held,fresh)&&value(fresh)==61&&value(held)==60,"screens that never let go do not stop a recording");pictures.Take=usual;

  // Memory: nothing for a picture on the reader's side, next to nothing on the window's.
  send(9);long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<200;i++){pictures.Next(W,H);pictures.Ready();}
  long reader=GC.GetAllocatedBytesForCurrentThread()-before;need(reader==0,$"reading 200 pictures took {reader} bytes of new memory");
  turn();long window=0;for(int i=0;i<10;i++){pause();send(20+i);before=GC.GetAllocatedBytesForCurrentThread();var now=pictures.Latest;window+=GC.GetAllocatedBytesForCurrentThread()-before;need(value(now)==20+i,"picture after picture");}
  need(window<10*W*H,$"showing ten pictures took {window} bytes of new memory");turn();

  // A source without a brake, and a window that looks when it can.
  const int all=3000;var sender=new Thread(()=>{for(int i=1;i<=all;i++)send(1000+i);}){IsBackground=true};
  int last=0,shown=pictures.Shown;bool torn=false,back=false;clock.Restart();sender.Start();
  while(last<1000+all&&clock.Elapsed.TotalSeconds<20){turn();int now=value(pictures.Latest);if(now==-1)torn=true;else if(now>=1000){back|=now<last;last=now;}}
  need(!torn,"a picture was put together from two");need(!back,"an older picture came after a newer one");need(last==1000+all,$"the last picture arrives, not {last}");
  need(pictures.Shown-shown<=clock.Elapsed.TotalMilliseconds/LivePictures.Spacing+2,"a source without a brake is followed only as fast as a screen can show it");
  // A window that is busy for a long time holds nobody up.
  sender=new Thread(()=>{for(int i=1;i<=all;i++)send(5000+i);}){IsBackground=true};sender.Start();
  clock.Restart();while(sender.IsAlive&&clock.Elapsed.TotalSeconds<20)Thread.Sleep(1); // Sleep, because Join would let the window's loop turn.
  need(!sender.IsAlive,"the reader never waits for the window");pause();turn();need(value(pictures.Latest)==5000+all,"and the window goes on with the newest");

  int asked=posted;pictures.Close();need(pictures.Latest==null,"no picture after the end");send(1);need(posted==asked&&pictures.Latest==null,"a late picture wakes nobody");
  need(value(first)==99,"what was drawn before the end is left alone");
  loop.Hooks.OperationPosted-=count;
 }

 // What the window says, from the start to the end.
 static void Words(Action<bool,string> need){
  need(LiveRun.Line(null,"Input off")==MainWindow.T("Input off"),"an input that was never started");
  using var next=new SemaphoreSlim(0);using var done=new SemaphoreSlim(0);string line="";
  var run=new LiveRun("A label","Opening the camera",VideoWish.All[1],null,r=>{
   void step(Action act){next.Wait();act();done.Release();}
   void picture(int width,int height){r.Pictures.Next(width,height);r.Pictures.Ready();}
   step(()=>{picture(640,360);r.Say("Camera active");});step(()=>{Thread.Sleep(20);picture(640,360);});step(()=>{picture(1280,720);r.Say("Camera active","A detail");});step(()=>r.Say("Input stopped","Why"));
  });
  void after(){next.Release();if(!done.Wait(10000))throw new InvalidOperationException("the made-up source did not go on");line=LiveRun.Line(run,"Input off");}
  try{
   need(LiveRun.Line(run,"Input off")=="A label    "+MainWindow.T("Opening the camera")&&!run.Smaller,"before the first picture there is no size");
   after();need(line=="A label    "+MainWindow.T("Camera active")+"    640 × 360"&&run.Smaller,"one picture has a size and no rate yet: "+line);
   after();need(line.StartsWith("A label    "+MainWindow.T("Camera active")+"    640 × 360    ")&&line.EndsWith(" fps")&&!line.EndsWith(" 0 fps"),"with the second one there is a rate: "+line);
   after();need(line.StartsWith("A label    "+MainWindow.T("Camera active")+"    A detail    1280 × 720")&&!run.Smaller,"another size is named, and it is as large as was asked for: "+line);
   after();need(run.WaitForEnd(10000)&&LiveRun.Line(run,"Input off")=="A label    "+MainWindow.T("Input stopped")+"    Why"&&!run.Running&&run.Pictures.Latest==null,"after the end there is no size any more");
  }finally{run.Stop();next.Release(4);run.WaitForEnd(10000);}
 }
}
