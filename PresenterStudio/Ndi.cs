using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Talks to the NDI runtime if the owner has installed it. The runtime is never bundled, downloaded or searched for elsewhere.</summary>
public static class NdiRuntime{
 [StructLayout(LayoutKind.Sequential)]public struct SendCreate{public nint Name,Groups;[MarshalAs(UnmanagedType.U1)]public bool ClockVideo,ClockAudio;}
 [StructLayout(LayoutKind.Sequential)]public struct Source{public nint Name,Url;}
 [StructLayout(LayoutKind.Sequential)]public struct FindCreate{[MarshalAs(UnmanagedType.U1)]public bool ShowLocal;public nint Groups,ExtraIps;}
 [StructLayout(LayoutKind.Sequential)]public struct ReceiveCreate{public Source Source;public uint Color;public int Bandwidth;[MarshalAs(UnmanagedType.U1)]public bool Fields;public nint Name;}
 [StructLayout(LayoutKind.Sequential)]public struct Video{public int Width,Height;public uint FourCC;public int RateN,RateD;public float Aspect;public uint Format;public long Timecode;public nint Data;public int Stride;public nint Metadata;public long Timestamp;}
 [StructLayout(LayoutKind.Sequential)]public struct Audio{public int Rate,Channels,Samples;public long Timecode;public uint FourCC;public nint Data;public int Stride;public nint Metadata;public long Timestamp;}
 [return:MarshalAs(UnmanagedType.U1)]delegate bool BoolCall();
 public delegate nint SendMake(ref SendCreate c);public delegate void Drop(nint p);public delegate void SendVideo(nint p,ref Video v);public delegate void SendAudio(nint p,ref Audio a);
 public delegate nint FindMake(ref FindCreate c);[return:MarshalAs(UnmanagedType.U1)]public delegate bool FindWait(nint p,uint ms);public delegate nint FindList(nint p,out uint count);
 public delegate nint ReceiveMake(ref ReceiveCreate c);public delegate int Capture(nint p,ref Video v,nint audio,nint metadata,uint ms);public delegate void FreeVideo(nint p,ref Video v);
 public const uint Bgra=0x41524742,Bgrx=0x58524742,FloatPlanar=0x70544C46;
 static nint library;static bool tried;static string? problem;
 public static SendMake NewSender=null!;public static Drop DropSender=null!,DropFinder=null!,DropReceiver=null!;public static SendVideo PutVideo=null!;public static SendAudio PutAudio=null!;public static FindMake NewFinder=null!;public static FindWait WaitFor=null!;public static FindList List=null!;public static ReceiveMake NewReceiver=null!;public static Capture Receive=null!;public static FreeVideo Release=null!;
 public static string? Locate()=>new[]{"NDI_RUNTIME_DIR_V6","NDI_RUNTIME_DIR_V5"}.Select(Environment.GetEnvironmentVariable).Where(d=>!string.IsNullOrWhiteSpace(d)).Select(d=>Path.Combine(d!,"Processing.NDI.Lib.x64.dll")).FirstOrDefault(File.Exists);
 /// <summary>Null when ready, otherwise the reason it is not.</summary>
 public static string? Problem(){
  if(library!=0)return null;if(tried)return problem;var path=Locate();if(path==null)return "NDI is not installed on this computer. Install the free NDI runtime from ndi.video, then reopen PaxCue.";tried=true;
  try{
   var h=NativeLibrary.Load(path);T f<T>(string name) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(h,name));
   if(!f<BoolCall>("NDIlib_initialize")())return problem="This computer's processor cannot run NDI.";
   NewSender=f<SendMake>("NDIlib_send_create");DropSender=f<Drop>("NDIlib_send_destroy");PutVideo=f<SendVideo>("NDIlib_send_send_video_v2");PutAudio=f<SendAudio>("NDIlib_send_send_audio_v3");NewFinder=f<FindMake>("NDIlib_find_create_v2");WaitFor=f<FindWait>("NDIlib_find_wait_for_sources");List=f<FindList>("NDIlib_find_get_current_sources");DropFinder=f<Drop>("NDIlib_find_destroy");NewReceiver=f<ReceiveMake>("NDIlib_recv_create_v3");Receive=f<Capture>("NDIlib_recv_capture_v3");Release=f<FreeVideo>("NDIlib_recv_free_video_v2");DropReceiver=f<Drop>("NDIlib_recv_destroy");
   library=h;return null;
  }catch(Exception e){return problem="NDI could not start: "+e.Message;}
 }
 public static string[] Find(int milliseconds){
  if(Problem() is string p)throw new InvalidOperationException(p);var c=new FindCreate{ShowLocal=true};nint finder=NewFinder(ref c);if(finder==0)throw new IOException("NDI could not look for sources.");
  try{var until=Environment.TickCount64+milliseconds;var names=new SortedSet<string>();while(Environment.TickCount64<until){WaitFor(finder,300);nint list=List(finder,out uint n);for(int i=0;i<n&&i<500;i++)if(Marshal.PtrToStringUTF8(Marshal.PtrToStructure<Source>(list+i*Marshal.SizeOf<Source>()).Name) is string s)names.Add(s);}return names.ToArray();}finally{DropFinder(finder);}
 }
}
public sealed class NdiSender:IDisposable{
 nint sender;public int Frames{get;private set;}
 public NdiSender(string name){if(NdiRuntime.Problem() is string p)throw new InvalidOperationException(p);nint text=Marshal.StringToCoTaskMemUTF8(name);try{var c=new NdiRuntime.SendCreate{Name=text};sender=NdiRuntime.NewSender(ref c);}finally{Marshal.FreeCoTaskMem(text);}if(sender==0)throw new IOException("NDI could not start that output.");}
 public void Video(byte[] bgrx,int width,int height,int fps){var pin=GCHandle.Alloc(bgrx,GCHandleType.Pinned);try{var v=new NdiRuntime.Video{Width=width,Height=height,FourCC=NdiRuntime.Bgrx,RateN=fps,RateD=1,Aspect=(float)width/height,Format=1,Timecode=long.MaxValue,Data=pin.AddrOfPinnedObject(),Stride=width*4};NdiRuntime.PutVideo(sender,ref v);}finally{pin.Free();}Frames++;}
 public void Audio(byte[] pcm){int n=pcm.Length/4;if(n==0)return;var pin=GCHandle.Alloc(Planar(pcm),GCHandleType.Pinned);try{var a=new NdiRuntime.Audio{Rate=48000,Channels=2,Samples=n,Timecode=long.MaxValue,FourCC=NdiRuntime.FloatPlanar,Data=pin.AddrOfPinnedObject(),Stride=n*4};NdiRuntime.PutAudio(sender,ref a);}finally{pin.Free();}}
 public static float[] Planar(byte[] pcm){int n=pcm.Length/4;var f=new float[n*2];for(int i=0;i<n;i++){f[i]=BitConverter.ToInt16(pcm,i*4)/32768f;f[n+i]=BitConverter.ToInt16(pcm,i*4+2)/32768f;}return f;}
 public void Dispose(){if(sender!=0)NdiRuntime.DropSender(sender);sender=0;}
}
public partial class MainWindow{
 NdiSender? ndi;Surface? ndiSurface;DisplayProfile? ndiProfile;Scene? ndiStage;Plane? ndiMask;string ndiStatus="NDI output off";
 readonly ProgramAudio ndiAudio=new(AppPlaces.Helper("ProcessAudio"));readonly DispatcherTimer ndiTimer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(1000d/30)};readonly System.Diagnostics.Stopwatch ndiClock=new();bool ndiReady;long ndiSlot;
 static byte[] CaptureTop(Surface surface,int width,int height){surface.Measure(new Size(width,height));surface.Arrange(new Rect(0,0,width,height));surface.UpdateLayout();var b=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);b.Render(surface);var px=new byte[width*height*4];b.CopyPixels(px,width*4,0);return px;}
 long ndiGeneration;
 bool ndiWithAudio;
 async void StartNdi(CaptureChoice target,string name,bool withAudio){
  long started=ndiGeneration;
  try{
   ResolveCaptureTarget(target);
   StopNdi();started=ndiGeneration;long session=mediaSession;
   if(withAudio){
    ndiStatus=T("Starting");await ndiAudio.StartAsync();
    if(started!=ndiGeneration)return;
    if(session!=mediaSession){StopNdi();return;}
    if(!ndiAudio.Running)throw new IOException(ndiAudio.Status);
   }
   ndiProfile=ResolveCaptureTarget(target);ndiStage=target.ApprovedStage;
   ndiMask=ndiProfile?.Frozen?.Planes;
   ndiSurface=new Surface(ndiProfile?.Stage??target.Stage){Bus=media,LiveFrame=CurrentInput,SafeMargin=ndiProfile?.SafeMargin??0,OutputRotation=ndiProfile?.Rotate??0,OutputStyle=ndiProfile?.OutputStyle??"Program",Calibration=ndiProfile?.Calibration};
   ndi=new NdiSender(name);ndiWithAudio=withAudio;
   if(!ndiReady){ndiReady=true;ndiTimer.Tick+=(_,_)=>NdiTick();}
   ndiClock.Restart();ndiSlot=0;ndiTimer.Start();ndiStatus="Sending "+target.Name+" as "+name;
  }catch(Exception e){
   if(started!=ndiGeneration)return;
   StopNdi();ndiStatus=e.Message;state.Text=e.Message;
  }
 }
 // A delayed dispatcher tick sends just the latest picture. Never spin to catch up.
 internal static int AdvanceVideoSlot(TimeSpan elapsed,ref long previous){
  const long second=TimeSpan.TicksPerSecond;
  long due=elapsed.Ticks/second*30+elapsed.Ticks%second*30/second;
  if(due<=previous)return 0;
  int slots=(int)Math.Min(30,due-previous); // The PCM queue stores at most one second.
  previous=due;
  return slots;
 }
 void NdiTick(){
  if(ndi==null||ndiSurface==null)return;
  try{
   if(ndiWithAudio&&!ndiAudio.Running)throw new IOException(ndiAudio.Status);
   int slots=AdvanceVideoSlot(ndiClock.Elapsed,ref ndiSlot);if(slots==0)return;
   ndiSurface.Draw(OutputProjection.Apply(engine.State,ndiProfile,ndiStage,ndiMask));
   ndi.Video(CaptureTop(ndiSurface,1920,1080),1920,1080,30);
   if(ndiWithAudio)ndi.Audio(ndiAudio.Pull(slots*1600*4));
  }catch(Exception e){StopNdi();ndiStatus="NDI output stopped: "+e.Message;}
 }
 void StopNdi(){ndiGeneration++;ndiWithAudio=false;ndiTimer.Stop();ndiClock.Reset();ndiAudio.Stop();ndiSurface?.StopRenderingTimers();ndiSurface=null;ndi?.Dispose();ndi=null;ndiStatus="NDI output off";}
 void NdiPanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("NDI",panel,620,620);var problem=verify?T("NDI devices are disabled during verification."):NdiRuntime.Problem();
  if(problem!=null)panel.Children.Add(Note(problem));
  panel.Children.Add(Heading("Send a screen over NDI"));var routes=CaptureChoices();
  var route=new ComboBox{ItemsSource=routes,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};panel.Children.Add(route);panel.Children.Add(Label("Name other computers will see"));var name=new TextBox{Text="Presenter Studio",MaxLength=60};panel.Children.Add(name);var sound=new CheckBox{Content="Include Presenter Studio's sound",Foreground=TextMain,Margin=new Thickness(0,8,0,8)};panel.Children.Add(sound);
  var status=Note(ndiStatus);var send=new WrapPanel();panel.Children.Add(send);send.Children.Add(Primary(Btn("Start sending",()=>{if(string.IsNullOrWhiteSpace(name.Text))throw new InvalidDataException("Enter a name.");StartNdi((CaptureChoice)route.SelectedItem,name.Text.Trim(),sound.IsChecked==true);status.Text=ndiStatus;})));send.Children.Add(Btn("Stop sending",()=>{StopNdi();status.Text=ndiStatus;}));panel.Children.Add(status);
  panel.Children.Add(Heading("Receive an NDI source"));
  var session=new VideoPreviewSession(this,VideoSource.Ndi);
  var found=ProductionField(new ComboBox(),"Receive an NDI source");
  var got=ProductionStatus();var feedback=ProductionStatus("",Warn);
  var picture=ProductionField(new Image{Height=170,Stretch=Stretch.Uniform},"Preview");
  var find=ProductionField(new Button{Content=T("Find sources")},"Find sources");
  panel.Children.Add(ProductionLine(found,find));
  find.IsEnabled=problem==null;
  find.Click+=async(_,_)=>{
   if(problem!=null||!find.IsEnabled)return;
   find.IsEnabled=false;feedback.Text=T("Looking…");
   try{
    var list=await Task.Run(()=>NdiRuntime.Find(2500));
    found.ItemsSource=list;found.SelectedIndex=list.Length>0?0:-1;
    feedback.Text=list.Length==0?T("No NDI sources found on this network."):"";
   }catch(Exception e){feedback.Text=e.Message;}
   finally{find.IsEnabled=true;}
  };
  var preview=ProductionButton("Preview",feedback,()=>{
   if(problem!=null)throw new InvalidOperationException(problem);
   if(found.SelectedItem is not string s)throw new InvalidOperationException("Choose a source first.");
   session.Preview(()=>networkVideo.StartNdi(s));
  });
  var take=Primary(ProductionButton("Show on audience",feedback,session.Take));
  var stop=ProductionButton("Stop",feedback,session.Clear);
  panel.Children.Add(ProductionActions(preview,take,stop));
  panel.Children.Add(got);panel.Children.Add(feedback);
  panel.Children.Add(new Border{Background=Brushes.Black,Child=picture});
  foreach(var b in send.Children.OfType<Button>())b.IsEnabled=problem==null;
  void draw(){
   status.Text=ndiStatus;
   var frame=session.Frame;if(!ReferenceEquals(picture.Source,frame))picture.Source=frame;
   preview.IsEnabled=problem==null&&found.SelectedItem is string&&session.CanPreview;
   take.IsEnabled=problem==null&&session.CanTake;stop.IsEnabled=session.CanClear;
   var notice=session.Notice;
   got.Text=notice!=""?notice:videoSource==VideoSource.Ndi?networkVideo.Status:"";
   got.Foreground=notice!=""?Warn:TextMain;
   feedback.Visibility=feedback.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
  }
  found.SelectionChanged+=(_,_)=>draw();
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  poll.Tick+=(_,_)=>draw();draw();poll.Start();
  w.Closed+=(_,_)=>{poll.Stop();session.Close();};
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("ndi.png",w);w.Close();}else w.ShowDialog();
 }
}
