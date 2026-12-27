using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Studio.Core;
public sealed record ApiRequest(string Method,string[] Path,IReadOnlyDictionary<string,string> Query,JsonElement? Body,bool ReadOnly=false);
/// <summary>Status 200 carries JSON or a picture, 204 carries nothing.</summary>
public sealed record ApiResult(int Status,object? Body=null,byte[]? Picture=null){
 public static readonly ApiResult Done=new(204),Missing=new(404),Bad=new(400);
 public static ApiResult Json(object? body)=>new(200,body??Null);
 static readonly object Null=JsonDocument.Parse("null").RootElement.Clone();
}
/// <summary>
/// A small HTTP server that answers the published ProPresenter network commands, so controllers written for them also work here.
/// Those commands carry no password. Web pages are refused, only one chosen computer may be let in, and it is off until the operator turns it on.
/// </summary>
public sealed class ShowApiServer:IDisposable{
 public const int DefaultPort=50001,MaxBody=262144;
 static readonly JsonSerializerOptions Plain=new(){Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
 readonly TcpListener listener;readonly IPAddress bind;readonly IPAddress? only;readonly CancellationTokenSource stop=new();readonly CancellationToken halt;readonly SemaphoreSlim slots=new(24);readonly Func<ApiRequest,CancellationToken,Task<ApiResult>> handle;readonly TimeSpan pace;int disposed;
 public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;public string Address=>bind+":"+Port;public long Answered;
 public ShowApiServer(Func<ApiRequest,CancellationToken,Task<ApiResult>> handle,IPAddress? address=null,int port=DefaultPort,IPAddress? only=null,double paceSeconds=.2){
  bind=address??IPAddress.Loopback;if(!RemoteScope.AllowedBind(bind))throw new ArgumentException("Choose this computer or an address on a private network.");
  if(port is <0 or >65535||port is >0 and <1024)throw new ArgumentException("Choose a port from 1024 to 65535.");if(only!=null&&!RemoteScope.AllowedBind(only))throw new ArgumentException("The allowed device needs a private network address.");
  this.handle=handle;this.only=only;pace=TimeSpan.FromSeconds(Math.Clamp(paceSeconds,.02,5));listener=new(bind,port){ExclusiveAddressUse=true};halt=stop.Token;
 }
 public void Start(){listener.Start(16);_=Task.Run(Loop);}
 async Task Loop(){
  while(!halt.IsCancellationRequested)try{
   var client=await listener.AcceptTcpClientAsync(halt);var from=(client.Client.RemoteEndPoint as IPEndPoint)?.Address;
   if(only!=null&&!only.Equals(from)&&!(from!=null&&IPAddress.IsLoopback(from))||!slots.Wait(0)){client.Dispose();continue;}_=Service(client);
  }catch(OperationCanceledException){break;}catch(ObjectDisposedException){break;}catch(SocketException){if(halt.IsCancellationRequested)break;}
 }
 async Task Service(TcpClient client){try{using(client){client.NoDelay=true;await Serve(client);}}catch{}finally{slots.Release();}}
 bool OwnHost(string? host)=>host!=null&&(string.Equals(host,Address,StringComparison.OrdinalIgnoreCase)||IPAddress.IsLoopback(bind)&&string.Equals(host,"localhost:"+Port,StringComparison.OrdinalIgnoreCase)||Port==80&&host==bind.ToString());
 async Task Serve(TcpClient client){
  using var deadline=CancellationTokenSource.CreateLinkedTokenSource(halt);deadline.CancelAfter(TimeSpan.FromSeconds(8));var token=deadline.Token;using var stream=client.GetStream();
  var header=new List<byte>();var one=new byte[1];int tail=0;while(header.Count<16384){if(await stream.ReadAsync(one,token)==0)return;header.Add(one[0]);tail=unchecked((tail<<8)|one[0]);if(tail==0x0d0a0d0a)break;}
  if(tail!=0x0d0a0d0a)return;var lines=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n",StringSplitOptions.RemoveEmptyEntries);if(lines.Length==0)return;var first=lines[0].Split(' ');if(first.Length!=3)return;
  var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var line in lines.Skip(1)){int i=line.IndexOf(':');if(i<=0||!h.TryAdd(line[..i],line[(i+1)..].Trim())){await Send(stream,new(400),token);return;}}
  // A page in a web browser announces itself in one of these ways. Refusing it stops any site from driving the show.
  if(h.ContainsKey("Origin")||h.TryGetValue("Sec-Fetch-Site",out var site)&&site is not "none"||!OwnHost(h.GetValueOrDefault("Host"))){await Send(stream,new(403),token);return;}
  if(h.ContainsKey("Transfer-Encoding")||h.TryGetValue("Content-Length",out var stated)&&(!int.TryParse(stated,out var n)||n<0||n>MaxBody)){await Send(stream,new(400),token);return;}
  JsonElement? body=null;int length=h.TryGetValue("Content-Length",out var size)?int.Parse(size):0;
  if(length>0){var data=new byte[length];if(string.Equals(h.GetValueOrDefault("Expect"),"100-continue",StringComparison.OrdinalIgnoreCase))await stream.WriteAsync("HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray(),token);await stream.ReadExactlyAsync(data,token);try{using var parsed=JsonDocument.Parse(data,new JsonDocumentOptions{MaxDepth=24});body=parsed.RootElement.Clone();}catch(JsonException){await Send(stream,new(400),token);return;}}
  if(Read(first[0],first[1],body) is not ApiRequest request){await Send(stream,new(400),token);return;}
  if(request.Method=="POST"&&request.Path is ["v1","status","updates"]){await Follow(client,stream,body,request.Query.ContainsKey("sse"));return;}
  if(request.Method=="GET"&&request.Query.TryGetValue("chunked",out var live)&&live is "true" or "1"){await Watch(client,stream,[request with{ReadOnly=true}],false,request.Query.ContainsKey("sse"));return;}
  await Send(stream,await Ask(request,token),token);
 }
 public static ApiRequest? Read(string method,string target,JsonElement? body){
  if(method is not ("GET" or "PUT" or "POST" or "DELETE")||target.Length>4096)return null;int q=target.IndexOf('?');var path=(q<0?target:target[..q]).Split('/',StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();if(path.Length>16)return null;
  var query=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);if(q>=0)foreach(var pair in target[(q+1)..].Split('&',StringSplitOptions.RemoveEmptyEntries)){var p=pair.Split('=',2);query[Uri.UnescapeDataString(p[0])]=p.Length>1?Uri.UnescapeDataString(p[1]):"";}
  return new(method,path,query,body);
 }
 async Task<ApiResult> Ask(ApiRequest r,CancellationToken token){try{Interlocked.Increment(ref Answered);return await handle(r,token).WaitAsync(token);}catch(OperationCanceledException){throw;}catch{return ApiResult.Bad;}}
 static byte[] Bytes(object? body)=>JsonSerializer.SerializeToUtf8Bytes(body,Plain);
 static string Phrase(int s)=>s switch{200=>"OK",204=>"No Content",400=>"Bad Request",403=>"Forbidden",404=>"Not Found",_=>"Error"};
 static async Task Send(NetworkStream stream,ApiResult r,CancellationToken token){
  var data=r.Picture??(r.Body!=null?Bytes(r.Body):[]);var type=r.Picture is {Length:>1} p?p[0]==0x89?"image/png":"image/jpeg":"application/json";
  await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {r.Status} {Phrase(r.Status)}\r\n"+(r.Status==204?"":$"Content-Type: {type}\r\nContent-Length: {data.Length}\r\n")+"Connection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n\r\n"),token);if(data.Length>0)await stream.WriteAsync(data,token);
 }
 async Task Follow(TcpClient client,NetworkStream stream,JsonElement? body,bool sse){
  if(body is not {ValueKind:JsonValueKind.Array} list||list.GetArrayLength() is <1 or >64){await Send(stream,ApiResult.Bad,halt);return;}
  var asked=new List<ApiRequest>();var wrong=new List<string>();foreach(var item in list.EnumerateArray()){
   var url=item.ValueKind==JsonValueKind.String?item.GetString()!:"";var r=Read("GET","/v1/"+(url.StartsWith("v1/")?url[3..]:url.TrimStart('/')),null);
   if(r!=null)r=r with{ReadOnly=true};if(r==null||(await Ask(r,halt)) is not {Status:200,Picture:null})wrong.Add(url);else asked.Add(r with{Query=new Dictionary<string,string>{["url"]=url}});}
  if(wrong.Count>0){await Send(stream,new(400,wrong),halt);return;}await Watch(client,stream,asked,true,sse);
 }
 /// <summary>Holds the line open and writes an answer each time it differs from the last one sent.</summary>
 async Task Watch(TcpClient client,NetworkStream stream,IReadOnlyList<ApiRequest> asked,bool named,bool sse){
  using var gone=CancellationTokenSource.CreateLinkedTokenSource(halt);var token=gone.Token;
  if(!named&&await Ask(asked[0],token) is var probe&&(probe.Status!=200||probe.Picture!=null)){await Send(stream,probe,token);return;}
  _=Task.Run(async()=>{var b=new byte[256];try{while(await stream.ReadAsync(b,token)>0){}}catch{}try{gone.Cancel();}catch(ObjectDisposedException){}});
  await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: "+(sse?"text/event-stream":"application/json")+"\r\nTransfer-Encoding: chunked\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n"),token);
  var last=new byte[asked.Count][];
  while(!token.IsCancellationRequested){
   for(int i=0;i<asked.Count;i++){
    var r=await Ask(asked[i],token);if(r.Status!=200)continue;var data=Bytes(r.Body);var mark=SHA256.HashData(data);if(last[i]!=null&&mark.AsSpan().SequenceEqual(last[i]))continue;last[i]=mark;
    var url=named?asked[i].Query["url"]:string.Join('/',asked[i].Path);var text=Encoding.UTF8.GetString(data);var message=sse?"event: "+url.Replace("\r","").Replace("\n","")+"\ndata: "+text+"\n\n":named?"{\"url\":"+JsonSerializer.Serialize(url,Plain)+",\"data\":"+text+"}\r\n\r\n":text+"\r\n\r\n";
    var payload=Encoding.UTF8.GetBytes(message);using var slow=CancellationTokenSource.CreateLinkedTokenSource(token);slow.CancelAfter(TimeSpan.FromSeconds(5));await stream.WriteAsync((byte[])[..Encoding.ASCII.GetBytes(payload.Length.ToString("x")+"\r\n"),..payload,13,10],slow.Token);
   }
   await Task.Delay(pace,token);
  }
 }
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();listener.Stop();stop.Dispose();}
}
