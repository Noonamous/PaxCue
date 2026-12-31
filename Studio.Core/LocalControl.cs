using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
namespace Studio.Core;
public sealed record ControlCommand(string? Token,string? Command,int? Index=null,string? Name=null,double Seconds=0,string? OccurrenceKey=null);
public static class ControlCommands{
 public static readonly string[] All=["status","next","previous","take","blackout","clear-slide","clear-all","macro","look","prop","timer-start","timer-stop","timer-add","message","stage-message"];
 public static bool Known(string? command)=>command!=null&&All.Contains(command);
}
public sealed record RemoteCue(int Index,string Title,string Section,string Label,bool Selected,bool Live,bool Disabled=false,string? OccurrenceKey=null,
 [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? SectionColor=null){
 // Match the engine's identity for a particular appearance of a slide, including repeated groups.
 public static string KeyFor(Occurrence o)=>FormattableString.Invariant($"{o.Entry:N}.{o.GroupIndex}.{o.CueIndex}.{o.CueId:N}");
}
public sealed record ControlReply(bool Ok,string Message,long Revision=0,string? Current=null,string? Next=null,bool Black=false,string? CurrentText=null,string? NextText=null,string? Timers=null,RemoteCue[]? Cues=null,bool CanControl=true,string? StageMessage=null,string[]? Macros=null,string[]? Looks=null,string[]? Props=null,string[]? PropsUp=null,string? Look=null){
 [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? CurrentSectionColor { get; init; }
 [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? NextSectionColor { get; init; }
}
public sealed class LocalControl:IDisposable{
 readonly TcpListener listener=new(IPAddress.Loopback,0);readonly CancellationTokenSource stop=new();readonly Func<ControlCommand,CancellationToken,Task<ControlReply>> handle;
 readonly byte[] secret=RandomNumberGenerator.GetBytes(24);
 public string Token=>Convert.ToHexString(secret);
 public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
 public LocalControl(Func<ControlCommand,CancellationToken,Task<ControlReply>> handle){this.handle=handle;}
 public void Start(){listener.Start(8);_=Loop();}
 async Task Loop(){
  while(!stop.IsCancellationRequested){
   try{using var client=await listener.AcceptTcpClientAsync(stop.Token);await Serve(client);}
   catch(OperationCanceledException){break;}catch(ObjectDisposedException){break;}catch(SocketException){if(stop.IsCancellationRequested)break;}
  }
 }
 async Task Serve(TcpClient client){
  try{
   using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);limit.CancelAfter(TimeSpan.FromSeconds(3));using var stream=client.GetStream();
   var data=new List<byte>();var buffer=new byte[1];
   while(data.Count<=8192){int n=await stream.ReadAsync(buffer,limit.Token);if(n==0||buffer[0]==10)break;data.Add(buffer[0]);}
   ControlReply reply;
   if(data.Count>8192)reply=new(false,"Request too large");
   else{
    ControlCommand? cmd=null;try{cmd=JsonSerializer.Deserialize<ControlCommand>(Encoding.UTF8.GetString(data.ToArray()),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});}catch(JsonException){}
    if(cmd?.Token is not string token||token.Length!=48||!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(token),Encoding.ASCII.GetBytes(Token)))reply=new(false,"Unauthorized");
    else if(!ControlCommands.Known(cmd.Command))reply=new(false,"Unknown command");
    else{try{reply=await handle(cmd,limit.Token).WaitAsync(limit.Token);}catch(Exception){reply=new(false,"Command rejected");}}
   }
   var response=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply)+"\n");await stream.WriteAsync(response,limit.Token);
  }catch(IOException){}catch(OperationCanceledException){}catch(SocketException){}
 }
 public void Dispose(){stop.Cancel();listener.Stop();stop.Dispose();}
}
