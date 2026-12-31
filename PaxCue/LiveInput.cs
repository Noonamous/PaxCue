using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using System.Threading;
namespace PresenterStudio;
public sealed record CameraDevice(string Name,string Link);
/// <summary>A camera or a capture card on this computer, read by a helper of its own. No microphone and no desktop capture.</summary>
public sealed class LiveInputBus:IDisposable{
 readonly string helper;LiveRun? run,before;
 internal LiveRun? Run=>run;
 public BitmapSource? Latest=>run?.Pictures.Latest;
 public bool Running=>run?.Running==true;
 public string Status=>LiveRun.Line(run,"Input off");
 public LiveInputBus(string helperPath){helper=helperPath;}
 internal ProcessStartInfo Info(params string[] args){var p=new ProcessStartInfo{FileName=helper,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};Studio.Core.AppPlaces.Prepare(p,"LiveCamera");foreach(var a in args)p.ArgumentList.Add(a);return p;}
 // Starting a process takes a while too, so not even that happens on the window's thread.
 public Task<CameraDevice[]> EnumerateAsync()=>Task.Run(Enumerate);
 async Task<CameraDevice[]> Enumerate(){
  if(!File.Exists(helper))throw new FileNotFoundException("Local camera adapter unavailable",helper);
  using var p=Process.Start(Info("--list"))??throw new IOException("Cannot enumerate camera devices");
  var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));try{await p.WaitForExitAsync(timeout.Token);}catch{try{if(!p.HasExited)p.Kill();}catch{}throw;}
  if(p.ExitCode!=0)throw new IOException("Camera enumeration failed: "+await errors);
  return (await output).Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(x=>x.TrimEnd('\r').Split('\t',2)).Where(a=>a.Length==2&&a[1].Length>0).Select(x=>new CameraDevice(x[0],x[1])).ToArray();
 }
 public void Start(CameraDevice? selected,bool synthetic=false)=>Start(selected,synthetic,VideoWish.Standard);
 internal void Start(CameraDevice? selected,bool synthetic,VideoWish wish){
  if(!synthetic&&selected==null)throw new InvalidOperationException("Select a camera first.");
  Stop();if(!File.Exists(helper))throw new FileNotFoundException("Local camera adapter unavailable",helper);
  string[] source=synthetic?["--synthetic"]:["--camera",selected!.Link],size=wish.Width==0?[]:[wish.Width.ToString(CultureInfo.InvariantCulture),wish.Height.ToString(CultureInfo.InvariantCulture)];
  var info=Info([..source,..size]);
  run=new("",synthetic?"Starting the test pattern":"Opening the camera",wish,before,r=>Read(r,info,synthetic?"Test pattern":"Camera active"));
 }
 internal static void Read(LiveRun run,ProcessStartInfo info,string active){
  var p=run.Open(info,asks:true);var errors=p.StandardError.ReadToEndAsync();
  try{
   var input=p.StandardOutput.BaseStream;var head=new byte[16];input.ReadExactly(head);
   if(!head.AsSpan(0,8).SequenceEqual("STCAM01\0"u8))throw new InvalidDataException("Bad camera frame header");
   int width=BitConverter.ToInt32(head,8),height=BitConverter.ToInt32(head,12);
   if(width is <16 or >1920||height is <16 or >1080)throw new InvalidDataException("Camera dimensions out of range");
   while(!run.Stopping){input.ReadExactly(run.Pictures.Next(width,height));run.Pictures.Ready();run.Say(active);}
  }catch(Exception e) when(e is IOException or InvalidDataException or ObjectDisposedException or InvalidOperationException){
   // The helper says in one line why a camera did not open or was lost. That line is complete once it has ended.
   string why="";try{if(errors.Wait(LiveRun.Patience))why=errors.Result.Trim();}catch(AggregateException){}
   run.Say("Input stopped",why==""?e.Message:why);
  }
 }
 public void Stop(){if(run==null)return;run.Stop();before=run;run=null;}
 public void Dispose(){Stop();before?.WaitForEnd(1500);}
}
