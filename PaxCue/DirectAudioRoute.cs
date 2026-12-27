using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
namespace PresenterStudio;
public sealed record RenderEndpoint(string Name,string Id);
public sealed record DirectRouteSettings(string Ffmpeg,string Helper,RenderEndpoint Endpoint,bool Discard=false);
// A separate decoder-to-WASAPI pipeline. The WPF direct-audio track remains
// the cue clock but is always muted while a dedicated route is selected.
public sealed class DirectAudioRoute:IDisposable{
 sealed class Run{
  public readonly object Gate=new();public readonly CancellationTokenSource Cancel=new();public Process? Decoder,Sink;public Task? Worker;
 }
 Run? run;int generation;double gain=1;bool muted;long packets,frames,peak;string status="Dedicated output off";
 public string Status=>Volatile.Read(ref status);public long Packets=>Interlocked.Read(ref packets);public long Frames=>Interlocked.Read(ref frames);public long Peak=>Interlocked.Read(ref peak);
 public bool Active=>run!=null;
 static ProcessStartInfo Info(string exe,params string[] args){
  if(!File.Exists(exe))throw new FileNotFoundException("Audio output adapter unavailable");
  var si=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(si,"RenderAudio");foreach(var a in args)si.ArgumentList.Add(a);return si;
 }
 public static RenderEndpoint[] ParseEndpoints(string output)=>output.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(line=>line.TrimEnd('\r').Split('\t',2)).Where(a=>a.Length==2&&!string.IsNullOrWhiteSpace(a[0])&&!string.IsNullOrWhiteSpace(a[1])).Select(a=>new RenderEndpoint(a[0],a[1])).DistinctBy(a=>a.Id).ToArray();
 public static async Task<RenderEndpoint[]> Enumerate(string helper){
  using var p=Process.Start(Info(helper,"--list"))??throw new IOException("Could not enumerate render endpoints");var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
  try{await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8));if(p.ExitCode!=0)throw new IOException("Audio endpoint enumeration failed");await stderr;return ParseEndpoints(await stdout);}finally{if(!p.HasExited)try{p.Kill(true);}catch{}}
 }
 // The speed filter works between half and double speed, so larger changes take several steps.
 internal static string[] Tempo(double speed){if(speed==1)return[];var steps=new List<double>();while(speed>2){steps.Add(2);speed/=2;}while(speed<.5){steps.Add(.5);speed/=.5;}steps.Add(speed);return["-af",string.Join(",",steps.Select(s=>"atempo="+s.ToString("0.######",CultureInfo.InvariantCulture)))];}
 public void SetGain(double value,bool mute){Volatile.Write(ref gain,Math.Clamp(value,0,1));Volatile.Write(ref muted,mute);}
 public void Start(DirectRouteSettings options,string path,double position,double end,double volume,bool mute,double speed=1){
  Stop();SetGain(volume,mute);if(!double.IsFinite(position)||!double.IsFinite(end)||position<0||end<=position||!double.IsFinite(speed)||speed is <.1 or >4)throw new ArgumentException("Invalid routed clip time range");
  if(!File.Exists(path)||!File.Exists(options.Ffmpeg)||!File.Exists(options.Helper))throw new FileNotFoundException("Audio source or route helper missing");
  var r=new Run();run=r;int g=Interlocked.Increment(ref generation);Interlocked.Exchange(ref packets,0);Interlocked.Exchange(ref frames,0);Interlocked.Exchange(ref peak,0);Volatile.Write(ref status,"Opening dedicated audio output");
  r.Worker=Task.Run(async()=>{
   var token=r.Cancel.Token;
   try{
    Process sink;lock(r.Gate){token.ThrowIfCancellationRequested();sink=Process.Start(options.Discard?Info(options.Helper,"--discard"):Info(options.Helper,"--render",options.Endpoint.Id))??throw new IOException("Cannot start selected audio sink");r.Sink=sink;}
    var sinkErrors=sink.StandardError.ReadToEndAsync();var ready=await sink.StandardOutput.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(6),token);if(ready!="READY")throw new IOException("Selected endpoint could not initialize");
    string n(double v)=>v.ToString("0.######",CultureInfo.InvariantCulture);
    Process decoder;lock(r.Gate){token.ThrowIfCancellationRequested();decoder=Process.Start(Info(options.Ffmpeg,["-hide_banner","-nostdin","-loglevel","error","-ss",n(position),"-t",n(end-position),"-i",path,..Tempo(speed),"-map","0:a:0","-vn","-sn","-dn","-ar","48000","-ac","2","-c:a","pcm_s16le","-f","s16le","pipe:1"]))??throw new IOException("Cannot start audio decoder");r.Decoder=decoder;}
    var decoderErrors=decoder.StandardError.ReadToEndAsync();
    if(g==Volatile.Read(ref generation))Volatile.Write(ref status,options.Discard?"Synthetic discard sink active":"Dedicated output active");
    using(var input=decoder.StandardOutput.BaseStream)using(var output=sink.StandardInput.BaseStream){
     byte[] data=new byte[3840];while(!token.IsCancellationRequested){
      int count=await input.ReadAtLeastAsync(data,data.Length,false,token);if(count==0)break;if(count%4!=0)throw new InvalidDataException("PCM alignment error");
      double level=Volatile.Read(ref muted)?0:Volatile.Read(ref gain);if(level!=1)for(int i=0;i<count;i+=2){short sample=(short)Math.Clamp((int)Math.Round(BitConverter.ToInt16(data,i)*level),short.MinValue,short.MaxValue);BitConverter.TryWriteBytes(data.AsSpan(i,2),sample);}
      await output.WriteAsync(data.AsMemory(0,count),token);await output.FlushAsync(token);if(g==Volatile.Read(ref generation))Interlocked.Increment(ref packets);
     }
    }
    await decoder.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(5),token);
    var finished=await sink.StandardOutput.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5),token);
    await sink.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(5),token);await decoderErrors;await sinkErrors;
    if(decoder.ExitCode!=0||sink.ExitCode!=0||finished==null||!finished.StartsWith("DONE ",StringComparison.Ordinal))throw new IOException("Routed audio failed");
    var values=finished.Split(' ');if(values.Length!=3||!long.TryParse(values[1],out long played)||!long.TryParse(values[2],out long max))throw new InvalidDataException("Invalid sink summary");
    if(g==Volatile.Read(ref generation)){Interlocked.Exchange(ref frames,played);Interlocked.Exchange(ref peak,max);Volatile.Write(ref status,"Dedicated clip completed");}
   }catch(OperationCanceledException){}catch{if(g==Volatile.Read(ref generation))Volatile.Write(ref status,"Dedicated output failed; default playback remains muted");}
   finally{lock(r.Gate){foreach(var p in new[]{r.Decoder,r.Sink})if(p!=null){try{if(!p.HasExited)p.Kill(true);}catch{}p.Dispose();}r.Decoder=null;r.Sink=null;}}
  });
 }
 public void Stop(){
  Interlocked.Increment(ref generation);var r=run;run=null;Volatile.Write(ref status,"Dedicated output idle");if(r==null)return;
  r.Cancel.Cancel();lock(r.Gate){foreach(var p in new[]{r.Decoder,r.Sink})if(p!=null)try{if(!p.HasExited)p.Kill(true);}catch{}}
  if(r.Worker!=null)_=r.Worker.ContinueWith(_=>r.Cancel.Dispose(),TaskScheduler.Default);else r.Cancel.Dispose();
 }
 public void Dispose()=>Stop();
}
