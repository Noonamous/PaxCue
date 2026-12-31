using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Text.RegularExpressions;
using Studio.Core;
namespace PresenterStudio;
public sealed record CaptureAudioDevice(string Name,string? Id=null);
// The operator's mute always wins. A slide may release only its own mute.
// Synchronize publication with both transitions so a pending read cannot put
// private input back in either consumer's queue after it has been flushed.
internal sealed class CaptureInputGate{
 readonly object gate=new();
 bool manual,slide;
 long revision,quietUntil;
 public bool Muted{get{lock(gate)return manual||slide;}}
 public bool Manual{get{lock(gate)return manual;}}
 internal (long Revision,bool Manual,bool Muted) TimingState{get{lock(gate)return (revision,manual,manual||slide);}}
 public void SetManual(bool value,PcmFanout? output){lock(gate)Change(value,false,output);}
 public void SetSlide(bool value,PcmFanout? output){lock(gate)Change(manual,value,output);}
 public void EndScope(){lock(gate){manual|=slide;slide=false;}}
 void Change(bool manualMute,bool slideMute,PcmFanout? output){
  bool before=manual||slide;
  manual=manualMute;slide=slideMute;
  if(before==(manual||slide))return;
  revision++;output?.Flush();
  // Drain the requested 50ms device buffer and in-flight 20ms pipe packets.
  if(before)quietUntil=Stopwatch.GetTimestamp()+Stopwatch.Frequency/10;
 }
 public long BeginRead(){
  lock(gate)return manual||slide||Stopwatch.GetTimestamp()<quietUntil?-1:revision;
 }
 public void Publish(PcmFanout output,long started,byte[] packet){
  lock(gate){
   if(manual||slide||started!=revision)Array.Clear(packet);
   output.Publish(packet);
  }
 }
}
// Sound that waits for its picture. Each packet keeps the state in which it was read, so what was said before or during a mute stays silent when its turn comes.
internal sealed class SoundDelay{
 readonly Queue<(long Started,byte[] Packet)> waiting=[];
 /// <summary>One packet goes in and one comes out, so many packets later. A longer wait begins with silence. A shorter one leaves out what has waited longest.</summary>
 public (long Started,byte[] Packet) Next(long started,byte[] packet,int packets){
  waiting.Enqueue((started,packet));
  if(waiting.Count<=packets)return (started,new byte[packet.Length]);
  while(waiting.Count>packets+1)waiting.Dequeue();
  return waiting.Dequeue();
 }
}
public sealed class AudioInputBus:IDisposable{
 Process? process;CancellationTokenSource? cancel;Task? reader;int generation;PcmFanout? hub;
 readonly CaptureInputGate inputGate=new();
 int peakL,peakR;public int PeakLeft=>Volatile.Read(ref peakL);public int PeakRight=>Volatile.Read(ref peakR);
 internal int Generation=>Volatile.Read(ref generation);
 public bool Running=>madeUp||process is {HasExited:false};volatile bool ready,madeUp;public bool Ready{get=>ready;private set=>ready=value;}
 public string Status{get;private set;}="Audio input off";
 public double Gain{get;set;}=1;
 /// <summary>For recordings and streams. The sound keeps this computer's time, see SoundClock, and each capture a small reserve, see PcmFanout. Timecode is read as it comes.</summary>
 internal bool Paced{get;init;}
 internal const int DelayStep=20;int waiting; // So many packets wait. Each lasts one step.
 /// <summary>The sound goes on so many milliseconds later than it comes in, because the picture of a camera takes longer than the sound of a mixing desk.</summary>
 public int Delay{get=>Volatile.Read(ref waiting)*DelayStep;set=>Volatile.Write(ref waiting,Math.Clamp(value,0,SessionPreferences.LongestSoundDelay)/DelayStep);}
 internal event Action? MuteChanged;
 public bool Muted{get=>inputGate.Muted;set{inputGate.SetManual(value,hub);MuteChanged?.Invoke();}}
 internal bool OperatorMuted=>inputGate.Manual;
 internal (long Revision,bool Manual,bool Muted) TimingState=>inputGate.TimingState;
 internal void SetSlideMute(bool value){inputGate.SetSlide(value,hub);MuteChanged?.Invoke();}
 internal void EndMuteScope()=>inputGate.EndScope();
 /// <summary>What reads an input: FFmpeg on Windows, our own small program on a Mac.</summary>
 public static string? Tool()=>OperatingSystem.IsMacOS()?AppPlaces.Helper("AudioInput"):FfmpegLocator.Find(AppPlaces.Home);
 static ProcessStartInfo Info(string ffmpeg,params string[] args){
  if(!File.Exists(ffmpeg)||!Path.GetFileName(ffmpeg).Equals(OperatingSystem.IsMacOS()?"AudioInput":ExternalTool.FileName("ffmpeg"),StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException("Standalone FFmpeg not available");
  var info=new ProcessStartInfo(ffmpeg){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var a in args)info.ArgumentList.Add(a);return info;
 }
 public static CaptureAudioDevice[] ParseDevices(string diagnostic)=>Regex.Matches(diagnostic,"(?m)^.*?\\\"([^\\\"\\r\\n]+)\\\"\\s+\\(audio\\)\\s*$").Select(m=>new CaptureAudioDevice(m.Groups[1].Value)).DistinctBy(x=>x.Name).ToArray();
 public static async Task<CaptureAudioDevice[]> EnumerateAsync(string ffmpeg){
  using var p=Process.Start(OperatingSystem.IsMacOS()?Info(ffmpeg,"--list"):Info(ffmpeg,"-hide_banner","-list_devices","true","-f","dshow","-i","dummy"))??throw new IOException("Cannot enumerate local audio sources");
  var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
  try{await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));var listed=await output;var said=await errors;return OperatingSystem.IsMacOS()?listed.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('\t',2)).Where(l=>l.Length==2).Select(l=>new CaptureAudioDevice(l[0],l[1])).ToArray():ParseDevices(said);}finally{if(!p.HasExited)try{p.Kill(true);}catch{}}
 }
 public PcmFanout.Feed Subscribe(){if(!Running||!Ready||hub==null)throw new InvalidOperationException("Enable a ready input source first");return hub.Subscribe();}
 public void Start(string ffmpeg,CaptureAudioDevice? device,bool synthetic=false){
  if(!synthetic&&device==null)throw new InvalidOperationException("Select an audio input device");Stop();
  var args=new List<string>{"-hide_banner","-nostdin","-loglevel","error"};
  if(synthetic)args.AddRange(["-re","-f","lavfi","-i","sine=frequency=480:sample_rate=48000"]);
  else args.AddRange(["-f","dshow","-audio_buffer_size","50","-i","audio="+device!.Name]);
  args.AddRange(["-map","0:a:0","-vn","-sn","-dn","-ar","48000","-ac","2","-c:a","pcm_s16le","-f","s16le","pipe:1"]);
  if(OperatingSystem.IsMacOS())args=synthetic?["--synthetic"]:["--capture",device!.Id??""];
  var p=Process.Start(Info(ffmpeg,args.ToArray()))??throw new IOException("Cannot start audio input");
  process=p;var c=new CancellationTokenSource();cancel=c;var fanout=new PcmFanout(Paced);hub=fanout;int run=Interlocked.Increment(ref generation);Status=synthetic?"Synthetic audio preview starting":"Opening explicitly selected audio input";Ready=false;
  var errors=p.StandardError.ReadToEndAsync();
  reader=Task.Run(async()=>{
   try{using var stream=p.StandardOutput.BaseStream;var go=Way(fanout,Paced);
    while(!c.IsCancellationRequested){var started=inputGate.BeginRead();var packet=new byte[3840];await stream.ReadExactlyAsync(packet,c.Token);long now=Stopwatch.GetTimestamp();if(run!=Volatile.Read(ref generation))break;
     int left=0,right=0;for(int i=0;i<packet.Length;i+=4){left=Math.Max(left,Math.Abs((int)BitConverter.ToInt16(packet,i)));right=Math.Max(right,Math.Abs((int)BitConverter.ToInt16(packet,i+2)));}
     Volatile.Write(ref peakL,left);Volatile.Write(ref peakR,right);Ready=true;Status=synthetic?"Synthetic audio active (not played locally)":"Local input active (not played locally)";
     go(started,packet,now);
    }
   }catch(OperationCanceledException){}catch{if(run==Volatile.Read(ref generation)&&!c.IsCancellationRequested){Ready=false;Status="Audio input disconnected";fanout.Dispose();}}
   finally{try{await errors;}catch{}}
  });
 }
 /// <summary>From where a packet was read to every reader: kept to this computer's time, delayed, muted. With the state of the mute in which its reading began, and the time at which it had come in.</summary>
 Action<long,byte[],long> Way(PcmFanout output,bool paced){
  var clock=paced?new SoundClock(Stopwatch.Frequency):null;var later=new SoundDelay();
  return (started,packet,now)=>{var next=later.Next(started,clock?.Take(packet,now)??packet,Volatile.Read(ref waiting));inputGate.Publish(output,next.Started,next.Packet);};
 }
 /// <summary>For checks: an input without a device or a process. What it is given goes the way of a real one.</summary>
 /// <param name="paced">As for a real one. Without it a check knows which sample belongs to which picture.</param>
 internal Action<byte[]> StartMadeUp(bool paced=false,Func<long>? time=null){
  Stop();var fanout=new PcmFanout(paced);hub=fanout;madeUp=Ready=true;Interlocked.Increment(ref generation);var go=Way(fanout,paced);
  return packet=>go(inputGate.BeginRead(),packet,(time??Stopwatch.GetTimestamp)());
 }
 public void Stop(){Interlocked.Increment(ref generation);EndMuteScope();madeUp=false;var p=process;var c=cancel;var t=reader;process=null;cancel=null;reader=null;hub?.Dispose();hub=null;Ready=false;Volatile.Write(ref peakL,0);Volatile.Write(ref peakR,0);Status="Audio input off";
  if(p==null)return;try{c?.Cancel();if(!p.HasExited)p.Kill(true);}catch{}if(t!=null)_=t.ContinueWith(_=>{p.Dispose();c?.Dispose();},TaskScheduler.Default);else{p.Dispose();c?.Dispose();}
 }
 public void Dispose()=>Stop();
}
