using System.Net;
using System.Net.Sockets;
using System.Text;
namespace Studio.Core;
public sealed record CitpItem(string Name,DateTime Changed,int Width=1920,int Height=1080);
/// <summary>
/// Shows a lighting desk the names and pictures of one media playlist, using the published CITP media server messages (MSEX 1.0).
/// It only answers questions about pictures. Nothing a desk sends here can change the show.
/// </summary>
public sealed class CitpServer:IDisposable{
 public const int AnnouncePort=4809;public static readonly IPAddress AnnounceGroup=new(new byte[]{239,224,0,180});const uint Rgb8=0x38424752,Jpeg=0x4745504A;
 readonly TcpListener listener;readonly IPAddress bind;readonly string name,library;readonly CitpItem[] items;readonly Func<int,int,int,bool,Task<byte[]?>> picture;readonly CancellationTokenSource stop=new();readonly SemaphoreSlim slots=new(6);int disposed;
 public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;public long Pictures;
 /// <param name="picture">Item, width, height, and true for JPEG or false for blue-green-red bytes.</param>
 public CitpServer(string name,string library,CitpItem[] items,Func<int,int,int,bool,Task<byte[]?>> picture,IPAddress? address=null){bind=address??IPAddress.Loopback;if(!RemoteScope.AllowedBind(bind))throw new ArgumentException("Choose an address on a private network.");this.name=name;this.library=library;this.items=items.Take(255).ToArray();this.picture=picture;listener=new(bind,0);}
 public void Start(bool announce=true){listener.Start(6);_=Task.Run(Loop);if(announce)_=Task.Run(Announce);}
 async Task Announce(){using var udp=new UdpClient(new IPEndPoint(bind,0));if(!IPAddress.IsLoopback(bind))udp.Client.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.MulticastInterface,bind.GetAddressBytes());var body=Location(Port,name);while(!stop.IsCancellationRequested)try{await udp.SendAsync(body,new IPEndPoint(AnnounceGroup,AnnouncePort),stop.Token);await Task.Delay(1000,stop.Token);}catch(OperationCanceledException){break;}catch(SocketException){try{await Task.Delay(3000,stop.Token);}catch(OperationCanceledException){break;}}}
 async Task Loop(){while(!stop.IsCancellationRequested)try{var c=await listener.AcceptTcpClientAsync(stop.Token);if(!RemoteScope.AllowedBind(((IPEndPoint)c.Client.RemoteEndPoint!).Address)||!slots.Wait(0)){c.Dispose();continue;}_=Task.Run(async()=>{try{using(c)await Serve(c.GetStream());}catch{}finally{slots.Release();}});}catch(OperationCanceledException){break;}catch(ObjectDisposedException){break;}catch(SocketException){if(stop.IsCancellationRequested)break;}}
 sealed class Out{readonly MemoryStream m=new();public Out U8(int v){m.WriteByte((byte)v);return this;}public Out U16(int v)=>U8(v).U8(v>>8);public Out U32(uint v)=>U16((int)(v&65535)).U16((int)(v>>16));public Out U64(ulong v)=>U32((uint)v).U32((uint)(v>>32));public Out Raw(byte[] b){m.Write(b);return this;}public Out Wide(string s)=>Raw(Encoding.Unicode.GetBytes(s)).U16(0);public Out Text(string s)=>Raw(Encoding.UTF8.GetBytes(s)).U8(0);public byte[] Done()=>m.ToArray();}
 static byte[] Wrap(string kind,byte[] rest)=>new Out().Raw("CITP"u8.ToArray()).U8(1).U8(0).U16(0).U32((uint)(20+rest.Length)).U16(1).U16(0).Raw(Encoding.ASCII.GetBytes(kind)).Raw(rest).Done();
 public static byte[] Message(string kind,byte[] body)=>Wrap("MSEX",new Out().U8(1).U8(0).Raw(Encoding.ASCII.GetBytes(kind)).Raw(body).Done());
 public static byte[] Location(int port,string name)=>Wrap("PINF",new Out().Raw("PLoc"u8.ToArray()).U16(port).Text("MediaServer").Text(name).Text("Running").Done());
 async Task Serve(NetworkStream s){
  await s.WriteAsync(Message("SInf",new Out().Wide("Presenter Studio").U8(1).U8(0).U8(1).Text("").Done()),stop.Token);
  while(true){
   var head=new byte[20];await s.ReadExactlyAsync(head,stop.Token);uint size=BitConverter.ToUInt32(head,8);if(Encoding.ASCII.GetString(head,0,4)!="CITP"||size is <20 or >65536)return;var rest=new byte[size-20];await s.ReadExactlyAsync(rest,stop.Token);if(Encoding.ASCII.GetString(head,16,4)!="MSEX"||rest.Length<6)continue;
   var kind=Encoding.ASCII.GetString(rest,2,4);if(rest[0]!=1||rest[1]!=0)continue;var b=rest[6..];foreach(var reply in await Answer(kind,b))await s.WriteAsync(reply,stop.Token);
  }
 }
 async Task<List<byte[]>> Answer(string kind,byte[] b){
  var send=new List<byte[]>();int[] chosen(int at)=>b.Length<=at?[]:b[at]==0?Enumerable.Range(0,items.Length).ToArray():b.Skip(at+1).Take(b[at]).Select(x=>(int)x).Where(x=>x<items.Length).ToArray();
  switch(kind){
   case "GELI" when b.Length>=2:{bool have=b[0]==1&&(b[1]==0||b.Skip(2).Take(b[1]).Contains((byte)0));var o=new Out().U8(b[0]).U8(have?1:0);if(have)o.U8(0).U8(0).U8(255).Wide(library).U8(items.Length);send.Add(Message("ELIn",o.Done()));break;}
   case "GEIn" when b.Length>=3:{var list=b[0]==1&&b[1]==0?chosen(2):[];var o=new Out().U8(b[1]).U8(list.Length);foreach(int i in list)o.U8(i).U8(i).U8(i).Wide(items[i].Name.Length>80?items[i].Name[..80]:items[i].Name).U64((ulong)new DateTimeOffset(items[i].Changed.ToUniversalTime()).ToUnixTimeSeconds()).U16(items[i].Width).U16(items[i].Height).U32(0).U8(0);send.Add(Message("MEIn",o.Done()));break;}
   case "GELT" when b.Length>=11:if(b[9]==1&&items.Length>0)await add(0,true);break;
   case "GETh" when b.Length>=12:if(b[9]==1&&b[10]==0)foreach(int i in chosen(11))await add(i,false);break;
  }
  return send;
  async Task add(int i,bool whole){
   uint format=BitConverter.ToUInt32(b,0);if(format is not (Rgb8 or Jpeg))return;int w=Math.Clamp((int)BitConverter.ToUInt16(b,4),16,512),h=Math.Clamp((int)BitConverter.ToUInt16(b,6),16,512);if((b[8]&1)!=0){double fit=Math.Min(w/(double)items[i].Width,h/(double)items[i].Height);w=Math.Max(16,(int)(items[i].Width*fit));h=Math.Max(16,(int)(items[i].Height*fit));}
   // The length field holds 16 bits, so a raw picture is made small enough to fit.
   if(format==Rgb8)while(w*h*3>65535){w=w*9/10;h=h*9/10;}var data=await picture(i,w,h,format==Jpeg);if(data==null||data.Length>65535)return;Interlocked.Increment(ref Pictures);
   var o=new Out().U8(1).U8(0);if(!whole)o.U8(i);send.Add(Message(whole?"ELTh":"EThn",o.U32(format).U16(w).U16(h).U16(data.Length).Raw(data).Done()));
  }
 }
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();listener.Stop();stop.Dispose();}
}
