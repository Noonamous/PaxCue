using Studio.Core;
using System.Diagnostics;
using System.IO;
using System.Threading;
namespace PresenterStudio;
// PCM received from the explicit application-only helper. Fixed maximum queue;
// underflow is counted and filled with silence rather than scraping system audio.
public sealed class ProgramAudio:IDisposable{
 readonly string helper;PcmFanout? bus;PcmFanout.Feed? pcm;Process? process;CancellationTokenSource? cancel;Task? reader;int generation;
 public long UnderrunBytes=>pcm?.Underrun??0;
 public long DroppedBytes=>pcm?.Dropped??0;
 int peak;
 public int Peak=>Volatile.Read(ref peak);
 internal Task Released{get;private set;}=Task.CompletedTask;
 public string Status{get;private set;}="Audio off";
 public ProgramAudio(string path){helper=path;}
 public async Task StartAsync(bool synthetic=false){
  Stop();if(!File.Exists(helper))throw new FileNotFoundException("Application audio adapter unavailable",helper);
  var si=new ProcessStartInfo{FileName=helper,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(si,"ProcessAudio");si.ArgumentList.Add(synthetic?"--synthetic":"--presenter");
  if(!synthetic&&OperatingSystem.IsWindows()){
   using var self=Process.GetCurrentProcess();
   si.ArgumentList.Add(self.Id.ToString());
   si.ArgumentList.Add(self.StartTime.ToFileTimeUtc().ToString());
  }
  var p=Process.Start(si)??throw new IOException("Cannot start app audio helper");process=p;var source=new CancellationTokenSource();cancel=source;int run=Interlocked.Increment(ref generation);Status="Starting app-only audio";
  var errors=p.StandardError.ReadToEndAsync();var stream=p.StandardOutput.BaseStream;
  try{
   byte[] head=new byte[20];using var deadline=CancellationTokenSource.CreateLinkedTokenSource(source.Token);deadline.CancelAfter(TimeSpan.FromSeconds(8));await stream.ReadExactlyAsync(head,deadline.Token);
   if(System.Text.Encoding.ASCII.GetString(head,0,7)!="STAUD01"||BitConverter.ToInt32(head,8)!=48000||BitConverter.ToInt32(head,12)!=2||BitConverter.ToInt32(head,16)!=16)throw new InvalidDataException("Invalid audio adapter format");
   if(run!=Volatile.Read(ref generation))throw new OperationCanceledException("The audio capture was stopped.");
   var active=new PcmFanout(paced:true);bus=active;pcm=active.Subscribe();var clock=new SoundClock(Stopwatch.Frequency);
   Status=synthetic?"Synthetic audio active":"PaxCue process-only audio active";
   reader=Task.Run(async()=>{
    try{
     while(!source.IsCancellationRequested){
      var packet=new byte[3840];await stream.ReadExactlyAsync(packet,source.Token);long now=Stopwatch.GetTimestamp();if(run!=Volatile.Read(ref generation))break;
      int maximum=0;
      for(int i=0;i<packet.Length;i+=2)maximum=Math.Max(maximum,Math.Abs((int)BitConverter.ToInt16(packet,i)));
      if(run!=Volatile.Read(ref generation))break;
      Volatile.Write(ref peak,maximum);
      active.Publish(clock.Take(packet,now));
     }
    }catch(OperationCanceledException){}catch(Exception ex){if(run==Volatile.Read(ref generation)&&!source.IsCancellationRequested)Status="App audio ended: "+ex.Message;}
    finally{try{if(run==Volatile.Read(ref generation)&&p.HasExited){var e=await errors;if(e.Length>0&&run==Volatile.Read(ref generation))Status="App audio ended: "+e.Trim();}}catch{}}
   });
  }catch{if(run==Volatile.Read(ref generation))Stop();throw;}
 }
 internal void Expect(double seconds)=>pcm?.Expect(seconds);
 public byte[] Pull(int bytes){
  if(bytes<0||bytes>PcmFanout.MaxBytes||bytes%4!=0)throw new ArgumentOutOfRangeException(nameof(bytes));
  return pcm?.Pull(bytes)??new byte[bytes];
 }
 /// <summary>For a stream: each destination reads the sound at a position of its own. The common one is given up, so that nobody has to keep it moving.</summary>
 internal PcmFanout.Feed Reader(){
  var active=bus??throw new IOException(Status);
  pcm?.Dispose();return active.Subscribe();
 }
 public bool Running=>process is {HasExited:false}&&reader is {IsCompleted:false};
 public int BufferedBytes=>pcm?.Buffered??0;
 public void Stop(){
  Interlocked.Increment(ref generation);
  var p=process;var c=cancel;var t=reader;
  process=null;cancel=null;reader=null;
  bus?.Dispose();bus=null;pcm=null;
  Volatile.Write(ref peak,0);Status="Audio off";
  if(p==null)return;
  // The helper exits on EOF. Disconnect synchronously, but keep its final flush,
  // timeout and cleanup off the live presentation dispatcher.
  try{c?.Cancel();p.StandardInput.Close();}catch(InvalidOperationException){}catch(IOException){}
  Released=Task.Run(async()=>{
   try{
    if(!p.WaitForExit(900))p.Kill();
    if(t!=null)await t.ConfigureAwait(false);
   }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(IOException){}
   finally{p.Dispose();c?.Dispose();}
  });
 }
 public void Dispose()=>Stop();
}
