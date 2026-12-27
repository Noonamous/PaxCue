using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
namespace Studio.Core;
/// <summary>What the leading computer shows, described by names so another computer can find the same slide in its own copy.</summary>
public sealed record LinkCue(string Kind,string Title="",string Group="",string Cue="",int SlideInSong=0,int EntryNumber=0,string Text="");
/// <summary>Finds the slide a leading computer means. Anything that could be two slides is refused, never guessed.</summary>
public static class LinkMatch{
 public static LinkCue Describe(IReadOnlyList<Occurrence> sequence,int index){
  var o=sequence[index];int first=index;while(first>0&&sequence[first-1].Entry==o.Entry)first--;int entry=sequence.Take(index+1).Select(x=>x.Entry).Distinct().Count();
  return new("take",o.Title,o.Section,o.Cue.Name,index-first+1,entry,Words(o));
 }
 static string Words(Occurrence o)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",o.Cue.Visual.Elements.Where(e=>e.Type==ShapeType.Text).Select(e=>e.Value)))))[..16];
 public static int Find(IReadOnlyList<Occurrence> sequence,LinkCue c){
  var hits=new List<int>();int entry=0,at=0;Guid? was=null;
  for(int i=0;i<sequence.Count;i++){if(sequence[i].Entry!=was){was=sequence[i].Entry;entry++;at=0;}at++;if(at==c.SlideInSong&&sequence[i].Title.Equals(c.Title,StringComparison.OrdinalIgnoreCase)&&Words(sequence[i])==c.Text){if(entry==c.EntryNumber)return i;hits.Add(i);}}
  return hits.Count==1?hits[0]:-1;
 }
}
/// <summary>Both ends prove they know the same code before anything is acted on. The code itself never crosses the network, and a recorded message cannot be played back.</summary>
public static class LinkSeal{
 public static byte[] Key(string code){if(code.Trim().Length is <6 or >100)throw new InvalidDataException("Use a link code of at least 6 characters.");return Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(code.Trim()),"Presenter Studio link v1"u8,200_000,HashAlgorithmName.SHA256,32);}
 public static string Sign(byte[] key,string nonce,long serial,string body)=>Convert.ToHexString(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(nonce+"|"+serial+"|"+body)));
 public static string Write(byte[] key,string nonce,long serial,LinkCue cue){var body=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(cue));return serial+"."+body+"."+Sign(key,nonce,serial,body);}
 public static LinkCue? Read(byte[] key,string nonce,ref long last,string line){
  var p=line.Split('.');if(p.Length!=3||!long.TryParse(p[0],out var serial)||serial<=last||p[2].Length!=64)return null;if(!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(p[2]),Encoding.ASCII.GetBytes(Sign(key,nonce,serial,p[1]))))return null;last=serial;
  try{var c=JsonSerializer.Deserialize<LinkCue>(Convert.FromBase64String(p[1]));return c?.Kind is "take" or "clear" or "black" or "hello"?c:null;}catch(Exception e) when(e is JsonException or FormatException){return null;}
 }
}
public sealed class LinkFollower:IDisposable{
 readonly TcpListener listener;readonly byte[] key;readonly Action<LinkCue> act;readonly CancellationTokenSource stop=new();readonly SemaphoreSlim slots=new(4);
 public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;public int Received;public string Status{get;private set;}="Waiting for the leading computer";
 public LinkFollower(IPAddress address,int port,string code,Action<LinkCue> act){if(!RemoteScope.AllowedBind(address))throw new InvalidDataException("Choose an address on this computer or your private network.");key=LinkSeal.Key(code);this.act=act;listener=new(address,port);listener.Start(4);_=Task.Run(Loop);}
 async Task Loop(){while(!stop.IsCancellationRequested)try{var c=await listener.AcceptTcpClientAsync(stop.Token);if(!slots.Wait(0)){c.Dispose();continue;}_=Task.Run(async()=>{try{using(c)await Serve(c);}catch{}finally{slots.Release();}});}catch{if(stop.IsCancellationRequested)break;await Task.Delay(50);}}
 async Task Serve(TcpClient c){
  c.NoDelay=true;using var s=c.GetStream();var nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));await s.WriteAsync(Encoding.ASCII.GetBytes("PSLINK1 "+nonce+"\n"),stop.Token);long last=0;bool trusted=false;
  while(true){using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);limit.CancelAfter(TimeSpan.FromSeconds(trusted?15:4));if(await Lines.Read(s,8192,limit.Token) is not string line)break;var cue=LinkSeal.Read(key,nonce,ref last,line);if(cue==null){Status="A computer with a different link code was refused";return;}trusted=true;Status="Following "+((IPEndPoint)c.Client.RemoteEndPoint!).Address;if(cue.Kind!="hello"){Received++;act(cue);}}
  Status="The leading computer disconnected";
 }
 public void Dispose(){stop.Cancel();listener.Stop();}
}
static class Lines{
 public static async Task<string?> Read(Stream s,int max,CancellationToken cancel){var data=new List<byte>();var one=new byte[1];while(data.Count<=max){if(await s.ReadAsync(one,cancel)==0)return null;if(one[0]==10)return Encoding.UTF8.GetString(data.ToArray());if(one[0]!=13)data.Add(one[0]);}return null;}
}
/// <summary>Sends each change to one following computer. A slow or missing computer is retried in the background and only ever receives the newest state.</summary>
public sealed class LinkLeader:IDisposable{
 readonly CancellationTokenSource stop=new();readonly Channel<LinkCue> queue=Channel.CreateBounded<LinkCue>(new BoundedChannelOptions(1){FullMode=BoundedChannelFullMode.DropOldest});readonly byte[] key;readonly IPEndPoint to;
 public string Status{get;private set;}="Connecting";public bool Connected{get;private set;}
 public LinkLeader(IPAddress address,int port,string code){if(!RemoteScope.AllowedBind(address)||port is <1 or >65535)throw new InvalidDataException("Enter a private network address and port.");key=LinkSeal.Key(code);to=new(address,port);_=Task.Run(Run);}
 public void Send(LinkCue c)=>queue.Writer.TryWrite(c);
 async Task Run(){
  int wait=250;LinkCue? newest=null;
  while(!stop.IsCancellationRequested)try{
   using var c=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);limit.CancelAfter(4000);await c.ConnectAsync(to,limit.Token);using var s=c.GetStream();var hello=await Lines.Read(s,200,limit.Token);if(hello?.StartsWith("PSLINK1 ")!=true||hello.Length!=40)throw new IOException();var nonce=hello[8..];long serial=0;
   async Task put(LinkCue x){await s.WriteAsync(Encoding.ASCII.GetBytes(LinkSeal.Write(key,nonce,++serial,x)+"\n"),stop.Token);}
   await put(new("hello"));Connected=true;Status="Linked to "+to.Address;wait=250;if(newest!=null){await put(newest);newest=null;}
   while(true){using var idle=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);idle.CancelAfter(1500);LinkCue next;try{next=await queue.Reader.ReadAsync(idle.Token);}catch(OperationCanceledException) when(!stop.IsCancellationRequested){next=new("hello");}if(c.Client.Poll(0,SelectMode.SelectRead)&&c.Client.Available==0){if(next.Kind!="hello")newest=next;throw new IOException();}if(next.Kind!="hello")newest=next;await put(next);newest=null;}
  }catch{if(stop.IsCancellationRequested)break;Connected=false;Status="Cannot reach "+to.Address+". Trying again. Check that both use the same code.";try{await Task.Delay(wait,stop.Token);}catch{break;}wait=Math.Min(5000,wait*2);}
 }
 public void Dispose()=>stop.Cancel();
}
/// <summary>Lets programs run by the same Windows user, such as a Stream Deck plugin, control the show. Windows refuses other users and other computers.</summary>
public sealed class ButtonPipe:IDisposable{
 readonly CancellationTokenSource stop=new();readonly Func<ControlCommand,CancellationToken,Task<ControlReply>> handle;readonly string name;
 public ButtonPipe(Func<ControlCommand,CancellationToken,Task<ControlReply>> handle,string name="PresenterStudio.Buttons"){this.handle=handle;this.name=name;Task.Run(Accept);}
 async Task Accept(){while(!stop.IsCancellationRequested){NamedPipeServerStream? p=null;try{p=new(name,PipeDirection.InOut,8,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);await p.WaitForConnectionAsync(stop.Token);var mine=p;p=null;_=Task.Run(()=>Serve(mine));}catch{p?.Dispose();if(stop.IsCancellationRequested)break;try{await Task.Delay(500,stop.Token);}catch{break;}}}}
 async Task Serve(NamedPipeServerStream p){
  try{using(p)while(p.IsConnected){if(await Lines.Read(p,8192,stop.Token) is not string line)break;ControlReply reply;try{var c=JsonSerializer.Deserialize<ControlCommand>(line,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});reply=ControlCommands.Known(c?.Command)?await handle(c! with{Token=null},stop.Token).WaitAsync(TimeSpan.FromSeconds(3),stop.Token):new(false,"Unknown command");}catch(Exception e) when(e is not OperationCanceledException||!stop.IsCancellationRequested){reply=new(false,"Command rejected");}
   await p.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply)+"\n"),stop.Token);}}catch{}
 }
 public void Dispose()=>stop.Cancel();
}
