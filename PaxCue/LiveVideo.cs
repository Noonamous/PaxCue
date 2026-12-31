using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace PresenterStudio;

/// <summary>What the operator asks a camera or a network source for. What really arrives is measured and shown.</summary>
internal sealed record VideoWish(string Name,int Width,int Height){
 /// <summary>As always: 640 × 480 from a camera, 640 × 360 at 15 pictures a second from the network.</summary>
 internal static readonly VideoWish Standard=new("Standard",0,0);
 internal static readonly VideoWish[] All=[Standard,new("HD",1280,720),new("Full HD",1920,1080)];
 public string Label=>Width==0?MainWindow.T(Name):$"{Name}    {Width} × {Height}";
 public override string ToString()=>Label;
}

/// <summary>
/// Carries the pictures of one live input from the thread that reads them to the window.
/// <para>Three buffers go round: one is being filled, one holds the newest complete picture, one is being copied to the bitmap on the screens. Neither side waits for the other.
/// A picture that nobody fetched is overwritten, so a slow window costs pictures, never memory or time.</para>
/// <para>All screens, previews and captures draw one and the same bitmap. It is changed in place, so the slide above it is not drawn again for a new picture.</para>
/// </summary>
internal sealed class LivePictures{
 /// <summary>Three buffers of one size. The number of the newest picture changes hands together with a mark that nobody has fetched it yet.</summary>
 sealed class Round(int width,int height){
  const int Fresh=4;
  readonly byte[][] buffers=[.. Enumerable.Range(0,3).Select(_=>GC.AllocateUninitializedArray<byte>(checked(width*height*4),pinned:true))];
  int filling,newest=1,showing=2;
  internal readonly int Width=width,Height=height;
  internal byte[] Filling=>buffers[filling];
  internal byte[] Showing=>buffers[showing];
  internal void Publish()=>filling=Interlocked.Exchange(ref newest,filling|Fresh)&3;
  internal bool Fetch(){
   if((Volatile.Read(ref newest)&Fresh)==0)return false;
   showing=Interlocked.Exchange(ref newest,showing)&3;return true;
  }
 }
 /// <summary>A source that pours out its pictures all at once is not followed faster than this, in milliseconds.</summary>
 internal const int Spacing=12;
 /// <summary>So long the screens may need to take over a picture, in milliseconds. They never do when there is no monitor left.</summary>
 internal const int Held=250;
 const int Kept=64;
 readonly Dispatcher window;readonly Action fetch;
 // The reader's own.
 readonly long[] arrived=new long[Kept];long pictures,beat;Round? filled;bool left;
 // Handed over.
 Round? round;volatile bool closed;int asked;double rate;long last;
 // The window's own.
 WriteableBitmap? bitmap;Round? shown;bool owed;long copied;
 /// <summary>Takes a bitmap for the next picture, unless the screens still hold it. Never waits. Changed only by checks.</summary>
 internal Func<WriteableBitmap,bool> Take=bitmap=>bitmap.TryLock(new Duration(TimeSpan.Zero));

 // The mark has to be seen as gone before the look for a new picture. Otherwise a picture of just that moment would ask nobody.
 internal LivePictures(Dispatcher window){this.window=window;fetch=()=>{Interlocked.Exchange(ref asked,0);Fetch();};}

 /// <summary>For the reader: where the next picture belongs, rows from the top down, four bytes for each point.</summary>
 internal byte[] Next(int width,int height){
  if(filled==null||filled.Width!=width||filled.Height!=height)filled=new(width,height);
  return filled.Filling;
 }
 /// <summary>For the reader: that picture is complete. Of a fast source only every second or third one is handed over, in an even beat.</summary>
 internal void Ready(int every=1){
  if(every>1&&beat++%every!=0){left=true;return;}
  left=false;var made=filled??throw new InvalidOperationException("No picture was filled.");
  Count(Stopwatch.GetTimestamp());made.Publish();Volatile.Write(ref round,made);
  // One request at a time. A busy window fetches whatever is newest when it gets to it.
  if(!closed&&Interlocked.Exchange(ref asked,1)==0)window.BeginInvoke(DispatcherPriority.Background,fetch);
 }
 /// <summary>For the reader: nothing has followed for a while. Some sources only send what changes, so the last picture counts even if it was to be left out.</summary>
 internal void Settle(){if(left)Ready();}
 void Count(long now){
  arrived[(int)(pictures++%Kept)]=now;long first=now;int n=1;
  for(;n<Math.Min(pictures,Kept);n++){long at=arrived[(int)((pictures-1-n)%Kept)];if(now-at>2*Stopwatch.Frequency)break;first=at;}
  Volatile.Write(ref rate,n>1?(n-1)*(double)Stopwatch.Frequency/Math.Max(1,now-first):pictures>1?0:double.NaN);Volatile.Write(ref last,now);
 }
 /// <summary>What really arrives: the size, and pictures a second over the last two seconds. One picture alone has no rate yet, and that is not a number.</summary>
 internal (int Width,int Height,double Rate) Arriving{get{
  if(Volatile.Read(ref round) is not Round now)return default;
  return(now.Width,now.Height,Stopwatch.GetElapsedTime(Volatile.Read(ref last)).TotalSeconds>2?0:Volatile.Read(ref rate));
 }}

 /// <summary>For the window: the bitmap with the newest picture. Nothing before the first one, and nothing after the end.</summary>
 internal BitmapSource? Latest{get{Fetch();return closed?null:bitmap;}}
 /// <summary>For the window: how many pictures have reached the bitmap.</summary>
 internal int Shown{get;private set;}
 void Fetch(){
  if(closed||Volatile.Read(ref round) is not Round now)return;
  if(now.Fetch())owed=true;
  double since=Stopwatch.GetElapsedTime(copied).TotalMilliseconds;
  if(!owed||bitmap!=null&&since<Spacing)return;
  static WriteableBitmap empty(Round of)=>new(of.Width,of.Height,96,96,PixelFormats.Bgr32,null);
  var made=bitmap!=null&&ReferenceEquals(now,shown)?bitmap:empty(now);
  if(!Take(made)){
   // The screens are still taking over the picture before. This one, or a newer one, comes with the next request.
   // Screens that never finish must not stop a recording or a stream. Then the picture gets a bitmap of its own.
   if(since<Held)return;
   made=empty(now);if(!Take(made))return;
  }
  try{Marshal.Copy(now.Showing,0,made.BackBuffer,now.Showing.Length);made.AddDirtyRect(new Int32Rect(0,0,now.Width,now.Height));}
  finally{made.Unlock();}
  bitmap=made;shown=now;owed=false;copied=Stopwatch.GetTimestamp();Shown++;
 }
 /// <summary>From either side: there is no picture any more.</summary>
 internal void Close()=>closed=true;
}

/// <summary>
/// One start of a live input. A thread of its own waits until the start before it is over, opens the source, reads, and puts everything away.
/// <para>The window starts and stops it but never waits for it. A camera can take half a second to let go, and the guard of a recording allows less than that.</para>
/// </summary>
internal sealed class LiveRun{
 /// <summary>So long a camera has to let go, in milliseconds. Then its helper is ended from outside.</summary>
 internal const int Patience=900;
 /// <summary>
 /// So long a start waits for the one before it, in milliseconds. That is more than its end can take: to be asked, for its last words, and to be put away.
 /// If it is still not over then, a driver holds it for good. The next source must not wait for that until PaxCue is closed.
 /// </summary>
 internal const int Longest=3*Patience+2000+200;
 readonly object gate=new();readonly ManualResetEventSlim over=new();
 Process? child;bool asks;volatile bool stopping;volatile string says,detail="";
 internal readonly LivePictures Pictures=new(Dispatcher.CurrentDispatcher);
 /// <summary>Stands before everything that is said about this input: a warning, or the name of an NDI source.</summary>
 internal readonly string Label;
 internal readonly VideoWish Wish;
 internal LiveRun(string label,string says,VideoWish wish,LiveRun? before,Action<LiveRun> read){
  Label=label;this.says=says;Wish=wish;
  new Thread(()=>{
   try{before?.over.Wait(Longest);before=null;if(!stopping)read(this);}
   catch(Exception){Say("The input stopped.");}
   finally{Pictures.Close();PutAway();over.Set();}
  }){IsBackground=true,Name="PaxCue live input"}.Start();
 }
 internal bool Stopping=>stopping;
 internal bool Running=>!stopping&&!over.IsSet;
 /// <summary>What the input is doing, as a phrase that can be translated. The detail is shown as it is.</summary>
 internal void Say(string phrase,string more=""){if(stopping)return;says=phrase;detail=more;}
 /// <summary>Starts the source's own process. If the input was stopped in the meantime, that process is ended at once.</summary>
 /// <param name="asks">A camera's helper is asked to end, so that it lets go of the camera. A decoder has nothing to let go of.</param>
 internal Process Open(ProcessStartInfo info,bool asks){
  var made=Process.Start(info)??throw new IOException("The helper did not start.");
  lock(gate){child=made;this.asks=asks;if(stopping)End();}
  return made;
 }
 internal void Stop(){
  lock(gate){if(stopping)return;stopping=true;if(child!=null)End();}
  Pictures.Close();
 }
 // The lock is held.
 void End(){
  var p=child!;
  if(!asks){_=Task.Run(()=>EndNow(p));return;} // Not on the window's thread, because that takes a look at every process on this computer.
  try{p.StandardInput.Close();}catch(Exception e) when(e is InvalidOperationException or IOException){}
  // A driver can hold up the helper. Only this helper is ended then.
  _=Task.Delay(Patience).ContinueWith(_=>EndNow(p),TaskScheduler.Default);
 }
 // Under the lock: PutAway lets go of a process only when nobody is still ending it.
 void EndNow(Process p){lock(gate)if(ReferenceEquals(child,p))Kill(p);}
 // With all that it started: a small launcher can stand before the real FFmpeg, as in an installation by Chocolatey.
 static void Kill(Process p){try{if(!p.HasExited)p.Kill(true);}catch(Exception e) when(e is InvalidOperationException or Win32Exception or AggregateException){}}
 void PutAway(){
  Process? p;lock(gate)p=child;
  if(p==null)return;
  try{
   if(asks)p.StandardInput.Close();
   p.StandardOutput.Close(); // A helper that is just handing over a picture gets an error and ends.
   if(!p.WaitForExit(asks?Patience:0)){Kill(p);p.WaitForExit(2000);}
  }catch(Exception e) when(e is InvalidOperationException or IOException or Win32Exception){}
  lock(gate)child=null;
  p.Dispose();
 }
 /// <summary>Only when PaxCue closes: waits until the camera is free again. Says whether it is.</summary>
 internal bool WaitForEnd(int milliseconds)=>over.Wait(milliseconds);

 /// <summary>What an input is doing and, once pictures come, how large they really are and how many come in a second.</summary>
 internal static string Line(LiveRun? run,string off){
  if(run==null)return MainWindow.T(off);
  var (width,height,rate)=run.Pictures.Arriving;
  return string.Join("    ",new[]{run.Label,MainWindow.T(run.says),run.detail,run.Running&&width>0?$"{width} × {height}"+(double.IsNaN(rate)?"":$"    {Math.Round(rate)} fps"):""}.Where(part=>part!=""));
 }
 /// <summary>The source was asked for more than it has. Nothing is enlarged, so the operator is told.</summary>
 internal bool Smaller=>Running&&Pictures.Arriving is var (width,height,_)&&width>0&&width<Wish.Width&&height<Wish.Height;
}
