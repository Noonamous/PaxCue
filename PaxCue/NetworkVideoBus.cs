using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Video from the network, decoded by an external FFmpeg, or from an NDI source.</summary>
public sealed class NetworkVideoBus:IDisposable{
 LiveRun? run,before;
 internal LiveRun? Run=>run;
 public BitmapSource? Latest=>run?.Pictures.Latest;
 public bool Running=>run?.Running==true;
 public string Status=>LiveRun.Line(run,"Network video off");
 public void Start(string ffmpeg,string url,bool listen)=>Start(ffmpeg,url,listen,null);
 internal void Start(string ffmpeg,string url,bool listen,ExperimentalSrt? approval,VideoWish? wanted=null){
  var endpoint=NetworkVideoEndpoint.Parse(url,listen);var wish=wanted??VideoWish.Standard;
  ExperimentalSrt.Require(endpoint,listen?ExperimentalSrt.Operation.Listen:ExperimentalSrt.Operation.Pull,approval);
#if !MAC
  if(!StreamingEncoder.Select(ffmpeg).Available)throw new InvalidDataException(StreamingEncoder.LocalOnly);
#else
  if(!File.Exists(ffmpeg)||!ExternalTool.Is(ffmpeg,"ffmpeg"))throw new FileNotFoundException("Choose a standalone FFmpeg executable");
#endif
  Stop();var info=Decoder(ffmpeg,endpoint,listen,wish);
  run=new(endpoint.Scheme=="srt"?MainWindow.T(ExperimentalSrt.Label):"",listen?"Waiting for incoming network video":"Connecting to the video source",wish,before,r=>Read(r,info));
 }
 internal static ProcessStartInfo Decoder(string ffmpeg,Uri endpoint,bool listen,VideoWish wish){
  var si=new ProcessStartInfo(ffmpeg){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  si.Environment.Remove("FFREPORT");
  void args(params string[] items){foreach(var s in items)si.ArgumentList.Add(s);}
  bool standard=wish.Width==0;
  // The first whole picture of an HD source can be larger than what is enough to know a small one.
  args("-hide_banner","-nostdin","-loglevel","error","-fflags","+genpts","-probesize",standard?"32768":"2000000","-analyzeduration","1000000","-protocol_whitelist",ExperimentalSrt.InputProtocols(endpoint));
  // RTSP has a limit under a name of its own. A decoder that does not know one of its options ends before the first picture.
  if(listen&&endpoint.Scheme=="rtmp")args("-listen","1","-timeout","15");else if(endpoint.Scheme=="rtsp")args("-timeout","8000000","-rtsp_transport","tcp");else args("-rw_timeout","8000000");
  // HLS comes in pieces of several seconds. Read at once, each piece would flash past and then stand still.
  if(endpoint.Scheme is "http" or "https")args("-re");
  // HLS can offer one video in several sizes, in any order. Left to itself, the decoder takes the largest.
  // A source can change its size while it runs, as a turned phone does. Its pictures then keep the size they began with.
  // The decoder would otherwise build its filters anew and count from 0 again. It then drops every picture until it has caught up with the time that has passed.
  if(!standard)args("-reinit_filter","0");
  args("-i",endpoint.AbsoluteUri);if(standard)args("-map","0:v:0");args("-an","-sn","-dn");
  // Larger than standard: the source's own size and beat. Never enlarged, no picture twice, and every second one of a source with 50 or 60.
  // Every picture comes as a bitmap file, which says how large it is. Such files hold the lowest row first, so they are turned over before.
  string W=wish.Width.ToString(CultureInfo.InvariantCulture),H=wish.Height.ToString(CultureInfo.InvariantCulture);
  args("-vf",(standard?"fps=15,scale=640:360:force_original_aspect_ratio=decrease,pad=640:360:(ow-iw)/2:(oh-ih)/2":
   $"select='not(between(t-prev_selected_t,0,0.0249))',scale=w='round(iw*min(1,min({W}/iw,{H}/ih)))':h='round(ih*min(1,min({W}/iw,{H}/ih)))',setpts=N/30/TB")+",vflip");
  if(!standard)args("-r","30");
  args("-c:v","bmp","-pix_fmt","bgra","-flush_packets","1","-f","image2pipe","pipe:1");
  return si;
 }
 /// <summary>The size that a bitmap file states, if it is one of those that were asked for. A source from the network is not trusted.</summary>
 internal static (int Width,int Height) BitmapSize(ReadOnlySpan<byte> head){
  static int number(ReadOnlySpan<byte> h,int at)=>BinaryPrimitives.ReadInt32LittleEndian(h[at..]);
  if(head.Length==54&&head[0]=='B'&&head[1]=='M'&&number(head,10)==54&&number(head,14)==40&&BinaryPrimitives.ReadInt16LittleEndian(head[26..])==1&&BinaryPrimitives.ReadInt16LittleEndian(head[28..])==32&&number(head,30)==0){
   int width=number(head,18),height=number(head,22);
   if(width is >=2 and <=1920&&height is >=2 and <=1080&&number(head,2)==54+width*height*4)return(width,height);
  }
  throw new InvalidDataException("Unexpected picture from the decoder");
 }
 static void Read(LiveRun run,ProcessStartInfo info){
  var p=run.Open(info,asks:false);
  _=p.StandardError.ReadToEndAsync(); // Read, so that the decoder never waits for it. Never shown, because it can hold the address.
  try{
   var input=p.StandardOutput.BaseStream;var head=new byte[54];
   while(!run.Stopping){
    input.ReadExactly(head);var(width,height)=BitmapSize(head);
    input.ReadExactly(run.Pictures.Next(width,height));run.Pictures.Ready();run.Say("Network video active");
   }
  }catch(Exception e) when(e is IOException or InvalidDataException or ObjectDisposedException or InvalidOperationException){
   run.Say(run.Pictures.Arriving.Width>0?"Network video disconnected.":"No network video arrived. Check the address and the source.");
  }
 }
 public void StartNdi(string source){
  if(NdiRuntime.Problem() is string p)throw new InvalidOperationException(p);
  Stop();run=new(source,"Connecting",VideoWish.Standard,before,r=>ReadNdi(r,source));
 }
 static void ReadNdi(LiveRun run,string source){
  nint name=Marshal.StringToCoTaskMemUTF8(source),receiver=0;
  try{
   var make=new NdiRuntime.ReceiveCreate{Source=new(){Name=name},Color=0,Bandwidth=100};receiver=NdiRuntime.NewReceiver(ref make);if(receiver==0)throw new IOException("no receiver");
   while(!run.Stopping){
    var v=new NdiRuntime.Video();int kind=NdiRuntime.Receive(receiver,ref v,0,0,200);if(kind==4)throw new IOException("lost");
    if(kind==0)run.Pictures.Settle();
    if(kind!=1)continue;
    try{
     if(v.Width is <1 or >8192||v.Height is <1 or >8192||v.Stride<v.Width*4)continue;
     var into=run.Pictures.Next(v.Width,v.Height);int row=v.Width*4;
     for(int y=0;y<v.Height;y++)Marshal.Copy(v.Data+(nint)y*v.Stride,into,y*row,row);
     run.Pictures.Ready(CameraTypes.Every(v.RateD>0?v.RateN/(double)v.RateD:0));run.Say("");
    }finally{NdiRuntime.Release(receiver,ref v);}
   }
  }catch(IOException){run.Say("The NDI source stopped.");}
  finally{if(receiver!=0)NdiRuntime.DropReceiver(receiver);Marshal.FreeCoTaskMem(name);}
 }
 public void Stop(){if(run==null)return;run.Stop();before=run;run=null;}
 public void Dispose(){Stop();before?.WaitForEnd(1500);}
}
