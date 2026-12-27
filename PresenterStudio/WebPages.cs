using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
/// <summary>
/// Live web pages as pictures. A private, signed-out, muted copy of Edge or Chrome runs hidden and sends frames
/// over this computer only, so a page looks the same on every screen, recording and stream.
/// A page loads only while a slide or layer that holds it is live; previews never touch the network.
/// </summary>
public sealed class WebPages:IDisposable{
 public static readonly WebPages Shared=new();
 sealed class Page{public BitmapSource? Frame;public readonly CancellationTokenSource Stop=new();public string Status="Loading";}
 readonly ConcurrentDictionary<string,Page> pages=new();readonly object gate=new();Process? browser;string? profile;IntPtr job;Task<int>? port;
 static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(5)};
 public event Action<string>? Status;public int Count=>pages.Count;public bool Running{get{lock(gate)return browser is {HasExited:false};}}
 public static string? Find(){
  if(OperatingSystem.IsMacOS())return new[]{"Google Chrome","Microsoft Edge"}.SelectMany(n=>new[]{"/Applications",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Applications")}.Select(f=>$"{f}/{n}.app/Contents/MacOS/{n}")).FirstOrDefault(File.Exists);
  string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),x86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
  return new[]{Path.Combine(x86,@"Microsoft\Edge\Application\msedge.exe"),Path.Combine(pf,@"Microsoft\Edge\Application\msedge.exe"),Path.Combine(pf,@"Google\Chrome\Application\chrome.exe"),Path.Combine(x86,@"Google\Chrome\Application\chrome.exe")}.FirstOrDefault(File.Exists);
 }
 public BitmapSource? Frame(string address)=>pages.TryGetValue(address,out var p)?Volatile.Read(ref p.Frame):null;
 public string Report(string address)=>pages.TryGetValue(address,out var p)?p.Status:"Not live";
 public void Sync(IEnumerable<string> live){
  var wanted=live.Where(WebAddress.Valid).Distinct().Take(4).ToHashSet();
  foreach(var gone in pages.Keys.Where(k=>!wanted.Contains(k)).ToArray())if(pages.TryRemove(gone,out var p))p.Stop.Cancel();
  foreach(var address in wanted)if(!pages.ContainsKey(address)){var p=new Page();if(pages.TryAdd(address,p))_=Task.Run(()=>Run(address,p));}
  if(pages.IsEmpty)Close();
 }
 Task<int> Browser(){lock(gate){
  if(port!=null&&browser!=null&&(!port.IsCompleted||!browser.HasExited))return port;var exe=Find()??throw new IOException("Web pages need Microsoft Edge or Google Chrome on this computer.");
  Erase(profile);profile=Path.Combine(Path.GetTempPath(),"PresenterStudio-web-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);
  var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
  foreach(var a in new[]{"--headless=new","--remote-debugging-port=0","--remote-debugging-address=127.0.0.1","--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-extensions","--disable-sync","--disable-background-networking","--disable-component-update","--deny-permission-prompts","--mute-audio","--hide-scrollbars","--autoplay-policy=no-user-gesture-required","--window-size=1920,1080","about:blank"})start.ArgumentList.Add(a);
  var p=browser=Process.Start(start)??throw new IOException("The page viewer could not start.");string file=Path.Combine(profile,"DevToolsActivePort");
  return port=Task.Run(async()=>{
   for(int i=0;i<200;i++){
    // Edge may hand over to a second process as it starts, so the one that answers is the one to look after.
    try{if(File.Exists(file)&&File.ReadAllLines(file) is {Length:>1} lines&&int.TryParse(lines[0],out int n)){await Adopt(p,$"ws://127.0.0.1:{n}{lines[1]}");return n;}}catch(IOException){}await Task.Delay(50);}
   throw new IOException("The page viewer did not answer.");});
 }}
 async Task Adopt(Process started,string address){
  using var limit=new CancellationTokenSource(5000);using var socket=new ClientWebSocket();await socket.ConnectAsync(new Uri(address),limit.Token);await socket.SendAsync("{\"id\":1,\"method\":\"SystemInfo.getProcessInfo\"}"u8.ToArray(),WebSocketMessageType.Text,true,limit.Token);
  var buffer=new byte[65536];var got=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),limit.Token);using var json=JsonDocument.Parse(buffer.AsMemory(0,got.Count));int id=json.RootElement.GetProperty("result").GetProperty("processInfo").EnumerateArray().First(x=>x.GetProperty("type").GetString()=="browser").GetProperty("id").GetInt32();
  var real=Process.GetProcessById(id);if(!new[]{"msedge","chrome","Google Chrome","Microsoft Edge"}.Contains(real.ProcessName,StringComparer.OrdinalIgnoreCase))throw new IOException("The page viewer could not be identified.");
  lock(gate){if(browser!=started){try{real.Kill(true);}catch{}real.Dispose();throw new IOException("The page viewer was closed.");}if(real.Id!=started.Id){browser=real;started.Dispose();}else real.Dispose();
   // If this app ever ends unexpectedly, Windows closes the page viewer with it.
   if(!OperatingSystem.IsWindows()){var watch=new ProcessStartInfo("/bin/sh"){UseShellExecute=false};foreach(var a in new[]{"-c","while kill -0 $0 2>/dev/null;do kill -0 $1 2>/dev/null||exit;sleep 2;done;kill $1",Environment.ProcessId.ToString(),browser!.Id.ToString()})watch.ArgumentList.Add(a);Process.Start(watch)?.Dispose();return;}
   if(job==IntPtr.Zero&&(job=CreateJobObject(IntPtr.Zero,null))!=IntPtr.Zero){var data=new byte[IntPtr.Size==8?144:112];BitConverter.GetBytes(0x2000).CopyTo(data,16);SetInformationJobObject(job,9,data,data.Length);}if(job!=IntPtr.Zero)AssignProcessToJobObject(job,browser!.Handle);}
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern IntPtr CreateJobObject(IntPtr security,string? name);
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern bool SetInformationJobObject(IntPtr job,int kind,byte[] data,int length);
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 async Task Run(string address,Page page){
  try{
   int at=await Browser();using var request=new HttpRequestMessage(HttpMethod.Put,$"http://127.0.0.1:{at}/json/new?about:blank");using var made=await http.SendAsync(request,page.Stop.Token);using var info=JsonDocument.Parse(await made.Content.ReadAsStringAsync());
   using var socket=new ClientWebSocket();await socket.ConnectAsync(new Uri(info.RootElement.GetProperty("webSocketDebuggerUrl").GetString()!),page.Stop.Token);int id=0;using var turn=new SemaphoreSlim(1,1);
   async Task send(string method,object data){await turn.WaitAsync(page.Stop.Token);try{var bytes=JsonSerializer.SerializeToUtf8Bytes(new{id=++id,method,@params=data});await socket.SendAsync(bytes,WebSocketMessageType.Text,true,page.Stop.Token);}finally{turn.Release();}}
   await send("Page.enable",new{});await send("Emulation.setDeviceMetricsOverride",new{width=1920,height=1080,deviceScaleFactor=1,mobile=false});await send("Page.setDownloadBehavior",new{behavior="deny"});
   var preparing=Enumerable.Range(1,id).ToHashSet();int navigation=-1;bool arrived=false;int filming=0;
   async Task film(){Interlocked.Exchange(ref filming,1);await send("Page.startScreencast",new{format="jpeg",quality=88,maxWidth=1920,maxHeight=1080});}
   // A page that never finishes loading is still shown, a little later, and a picture that never came is asked for again.
   async Task keepAsking(){try{for(int i=0;i<20;i++){await Task.Delay(filming==0?6000:2000,page.Stop.Token);if(Volatile.Read(ref page.Frame)!=null)return;if(filming==1)await send("Page.stopScreencast",new{});await film();}}catch(Exception e) when(e is OperationCanceledException or WebSocketException or ObjectDisposedException or InvalidOperationException){}}
   var buffer=new byte[1<<20];using var message=new MemoryStream();
   while(!page.Stop.IsCancellationRequested){
    message.SetLength(0);WebSocketReceiveResult part;do{part=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),page.Stop.Token);if(part.MessageType==WebSocketMessageType.Close)throw new IOException("The page closed.");message.Write(buffer,0,part.Count);if(message.Length>40_000_000)throw new IOException("The page sent too much.");}while(!part.EndOfMessage);
    using var json=JsonDocument.Parse(message.GetBuffer().AsMemory(0,(int)message.Length));var root=json.RootElement;
    // The page opens only once the viewer has confirmed it is reporting events; otherwise a quick page can finish unnoticed.
    if(navigation<0&&root.TryGetProperty("id",out var ready)){preparing.Remove(ready.GetInt32());if(preparing.Count==0){page.Status="Waiting for "+WebAddress.Host(address);navigation=id+1;await send("Page.navigate",new{url=address});}continue;}
    if(root.TryGetProperty("id",out var reply)&&reply.GetInt32()==navigation&&root.TryGetProperty("result",out var result)&&result.TryGetProperty("errorText",out var error)&&error.GetString() is {Length:>0} why){page.Status="Could not open "+WebAddress.Host(address)+" ("+why+")";Status?.Invoke(page.Status);continue;}
    if(!root.TryGetProperty("method",out var method))continue;
    // Until the address itself has been read, the viewer only has its own empty page, which must never reach a screen.
    if(method.GetString()=="Page.frameNavigated"&&root.GetProperty("params").GetProperty("frame") is var main&&!main.TryGetProperty("parentId",out _)&&main.GetProperty("url").GetString()!="about:blank"){if(!arrived){arrived=true;page.Status="Loading the picture";_=keepAsking();}}
    else if(method.GetString()=="Page.domContentEventFired"){if(arrived&&filming==0)await film();}
    else if(method.GetString()=="Page.screencastFrame"){
     var p=root.GetProperty("params");await send("Page.screencastFrameAck",new{sessionId=p.GetProperty("sessionId").GetInt32()});
     if(!page.Status.StartsWith("Could not")){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=new MemoryStream(p.GetProperty("data").GetBytesFromBase64());image.EndInit();image.Freeze();Volatile.Write(ref page.Frame,image);page.Status="Live";}
    }else if(method.GetString()=="Page.javascriptDialogOpening")await send("Page.handleJavaScriptDialog",new{accept=false});
   }
  }catch(OperationCanceledException){}catch(Exception e){page.Status=e is IOException?e.Message:"The web page stopped.";if(!page.Stop.IsCancellationRequested)Status?.Invoke(page.Status);}
 }
 static void Erase(string? folder){if(folder==null)return;_=Task.Run(async()=>{for(int i=0;i<20;i++){try{if(Directory.Exists(folder))Directory.Delete(folder,true);return;}catch{await Task.Delay(250);}}});}
 void Close(){lock(gate){var p=browser;browser=null;port=null;if(p==null)return;try{if(!p.HasExited)p.Kill(true);}catch{}p.Dispose();Erase(profile);profile=null;}}
 public void Dispose(){foreach(var p in pages.Values)p.Stop.Cancel();pages.Clear();string? folder=profile;Close();for(int i=0;i<10&&folder!=null&&Directory.Exists(folder);i++)try{Directory.Delete(folder,true);}catch{Thread.Sleep(100);}}
}
