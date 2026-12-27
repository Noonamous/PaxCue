using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
namespace PresenterStudio;
public sealed record CameraDevice(string Name,string Link);
public sealed class LiveInputBus:IDisposable{
 readonly string helper;Process? process;CancellationTokenSource? cancel;Task? read;int generation;BitmapSource? latest;
 public BitmapSource? Latest=>Volatile.Read(ref latest);
 public bool Running=>process is {HasExited:false};
 public string Status{get;private set;}="Input off";
 public LiveInputBus(string helperPath){helper=helperPath;}
 ProcessStartInfo Info(params string[] args){var p=new ProcessStartInfo{FileName=helper,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(p,"LiveCamera");foreach(var a in args)p.ArgumentList.Add(a);return p;}
 public async Task<CameraDevice[]> EnumerateAsync(){
  if(!File.Exists(helper))throw new FileNotFoundException("Local camera adapter unavailable",helper);
  using var p=Process.Start(Info("--list"))??throw new IOException("Cannot enumerate camera devices");
  var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));try{await p.WaitForExitAsync(timeout.Token);}catch{try{if(!p.HasExited)p.Kill();}catch{}throw;}
  if(p.ExitCode!=0)throw new IOException("Camera enumeration failed: "+await errors);
  return (await output).Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(x=>x.TrimEnd('\r').Split('\t',2)).Where(a=>a.Length==2&&a[1].Length>0).Select(x=>new CameraDevice(x[0],x[1])).ToArray();
 }
 public void Start(CameraDevice? selected,bool synthetic=false){
  if(!synthetic&&selected==null)throw new InvalidOperationException("Select a camera first.");Stop();if(!File.Exists(helper))throw new FileNotFoundException("Local camera adapter unavailable",helper);
  var p=Process.Start(synthetic?Info("--synthetic"):Info("--camera",selected!.Link))??throw new IOException("Cannot start camera adapter");process=p;var c=new CancellationTokenSource();cancel=c;int run=++generation;Status=synthetic?"Synthetic input starting":"Opening selected camera";var err=p.StandardError.ReadToEndAsync();
  read=Task.Run(async ()=>{
   try{
    using var input=p.StandardOutput.BaseStream;byte[] header=new byte[16];await input.ReadExactlyAsync(header,c.Token);
    if(System.Text.Encoding.ASCII.GetString(header,0,7)!="STCAM01")throw new InvalidDataException("Bad camera frame header");
    int width=BitConverter.ToInt32(header,8),height=BitConverter.ToInt32(header,12);if(width<16||height<16||width>1920||height>1080)throw new InvalidDataException("Camera dimensions out of range");
    int bytes=checked(width*height*4);while(!c.IsCancellationRequested){
     var data=new byte[bytes];await input.ReadExactlyAsync(data,c.Token);var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr32,null,data,width*4);bitmap.Freeze();
     if(run!=Volatile.Read(ref generation))break;Volatile.Write(ref latest,bitmap);Status=synthetic?"Synthetic input active":$"Camera active {width}×{height}";
    }
   }catch(OperationCanceledException){}catch(Exception ex){if(run==Volatile.Read(ref generation)&&!c.IsCancellationRequested){Status="Input stopped: "+ex.Message;Volatile.Write(ref latest,null);}}
   finally{if(run==Volatile.Read(ref generation)&&!c.IsCancellationRequested){try{if(p.HasExited){var detail=await err;if(!string.IsNullOrWhiteSpace(detail))Status="Input stopped: "+detail.Trim();}}catch{}}}
  });
 }
 public void Stop(){
  Interlocked.Increment(ref generation);var p=process;var c=cancel;var task=read;process=null;cancel=null;read=null;Volatile.Write(ref latest,null);Status="Input off";
  if(p==null)return;try{c?.Cancel();p.StandardInput.Close();}catch{}
  // No microphone or desktop capture. Closing stdin releases camera normally;
  // terminate only this helper if a driver remains stuck.
  try{if(!p.WaitForExit(900))p.Kill();}catch{}
  if(task!=null)_=task.ContinueWith(_=>{p.Dispose();c?.Dispose();},TaskScheduler.Default);else{p.Dispose();c?.Dispose();}
 }
 public void Dispose()=>Stop();
}
