using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public sealed class NetworkVideoBus:IDisposable{
 const int W=640,H=360,Bytes=W*H*3;
 Process? process;CancellationTokenSource? cancel;Task? reader;BitmapSource? latest;int generation;
 public BitmapSource? Latest=>Volatile.Read(ref latest);
 volatile bool ndi;public bool Running=>ndi||process is {HasExited:false};
 public string Status{get;private set;}="Network video off";
 public void Start(string ffmpeg,string url,bool listen){
  var endpoint=NetworkVideoEndpoint.Parse(url,listen);if(!File.Exists(ffmpeg)||!ExternalTool.Is(ffmpeg,"ffmpeg"))throw new FileNotFoundException("Choose a standalone FFmpeg executable");
  Stop();var si=new ProcessStartInfo(ffmpeg){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  void args(params string[] items){foreach(var s in items)si.ArgumentList.Add(s);}
  args("-hide_banner","-nostdin","-loglevel","error","-fflags","+genpts","-probesize","32768","-analyzeduration","1000000","-protocol_whitelist",endpoint.Scheme is "http" or "https"?"http,https,tcp,tls,crypto":"rtmp,rtmps,rtsp,srt,tcp,tls,rtp,udp,crypto");
  if(listen&&endpoint.Scheme=="rtmp")args("-listen","1","-timeout","15");else{args("-rw_timeout","8000000");if(endpoint.Scheme=="rtsp")args("-rtsp_transport","tcp");}
  args("-i",endpoint.AbsoluteUri,"-map","0:v:0","-an","-sn","-dn","-vf","fps=15,scale=640:360:force_original_aspect_ratio=decrease,pad=640:360:(ow-iw)/2:(oh-ih)/2","-pix_fmt","bgr24","-f","rawvideo","pipe:1");
  var p=Process.Start(si)??throw new IOException("Cannot start input decoder");process=p;var c=new CancellationTokenSource();cancel=c;int run=Interlocked.Increment(ref generation);Status=listen?"Waiting for incoming network video":"Connecting to selected video source";
  var errors=p.StandardError.ReadToEndAsync();reader=Task.Run(async()=>{
   try{
    using var stream=p.StandardOutput.BaseStream;
    while(!c.IsCancellationRequested){var data=new byte[Bytes];await stream.ReadExactlyAsync(data,c.Token);var frame=BitmapSource.Create(W,H,96,96,PixelFormats.Bgr24,null,data,W*3);frame.Freeze();
     if(run!=Volatile.Read(ref generation))break;Volatile.Write(ref latest,frame);Status="Network video active    640 × 360    15 fps (video only)";
    }
   }catch(OperationCanceledException){}catch{if(run==Volatile.Read(ref generation)&&!c.IsCancellationRequested){Volatile.Write(ref latest,null);Status="Network video disconnected or decoder ended; URL not logged.";}}
   finally{try{await errors;}catch{}}
  });
 }
 public void StartNdi(string source){
  if(NdiRuntime.Problem() is string p)throw new InvalidOperationException(p);Stop();var c=new CancellationTokenSource();cancel=c;int run=Interlocked.Increment(ref generation);ndi=true;Status="Connecting to "+source;
  reader=Task.Run(()=>{
   nint name=System.Runtime.InteropServices.Marshal.StringToCoTaskMemUTF8(source),receiver=0;try{
    var make=new NdiRuntime.ReceiveCreate{Source=new(){Name=name},Color=0,Bandwidth=100};receiver=NdiRuntime.NewReceiver(ref make);if(receiver==0)throw new IOException("no receiver");
    while(!c.IsCancellationRequested){var v=new NdiRuntime.Video();int kind=NdiRuntime.Receive(receiver,ref v,0,0,200);if(kind==4)throw new IOException("lost");if(kind!=1)continue;
     try{if(v.Width is >0 and <=8192&&v.Height is >0 and <=8192&&v.Stride>=v.Width*4){var frame=BitmapSource.Create(v.Width,v.Height,96,96,PixelFormats.Bgr32,null,v.Data,v.Stride*v.Height,v.Stride);frame.Freeze();if(run!=Volatile.Read(ref generation))break;Volatile.Write(ref latest,frame);Status=$"{source}    {v.Width} × {v.Height}";}}finally{NdiRuntime.Release(receiver,ref v);}}
   }catch{if(run==Volatile.Read(ref generation)){Volatile.Write(ref latest,null);Status="The NDI source stopped.";ndi=false;}}finally{if(receiver!=0)NdiRuntime.DropReceiver(receiver);System.Runtime.InteropServices.Marshal.FreeCoTaskMem(name);}
  });
 }
 public void Stop(){
  Interlocked.Increment(ref generation);if(ndi){ndi=false;try{cancel?.Cancel();reader?.Wait(1500);}catch{}cancel=null;reader=null;Volatile.Write(ref latest,null);Status="Network video off";}var p=process;var c=cancel;var task=reader;process=null;cancel=null;reader=null;Volatile.Write(ref latest,null);Status="Network video off";
  if(p==null)return;try{c?.Cancel();if(!p.HasExited)p.Kill(true);}catch{}
  if(task!=null)_=task.ContinueWith(_=>{p.Dispose();c?.Dispose();},TaskScheduler.Default);else{p.Dispose();c?.Dispose();}
 }
 public void Dispose()=>Stop();
}
