using System.Net;
using System.Net.Sockets;
using System.Text;
namespace Studio.Core;
public sealed record DmxFrame(int Universe,byte[] Data,byte Sequence=0);
/// <summary>Reads the two published ways lighting desks send levels over a network: Art-Net and streaming ACN (E1.31).</summary>
public static class DmxPackets{
 public const int ArtNetPort=6454,SacnPort=5568;static readonly byte[] Art="Art-Net\0"u8.ToArray(),Acn=[0,16,0,0,65,83,67,45,69,49,46,49,55,0,0,0];
 public static DmxFrame? Read(ReadOnlySpan<byte> p){
  if(p.Length>=18&&p[..8].SequenceEqual(Art)){if(p[8]!=0||p[9]!=0x50||(p[10]<<8|p[11])<14)return null;int size=p[16]<<8|p[17];return size is <2 or >512||p.Length<18+size?null:new(p[14]|(p[15]&127)<<8,p.Slice(18,size).ToArray(),p[12]);}
  if(p.Length>=126&&p[..16].SequenceEqual(Acn)){
   if(U32(p,18)!=4||U32(p,40)!=2||p[117]!=2||p[118]!=0xA1||(p[112]&0xC0)!=0)return null; // Preview data and ended streams never drive a show.
   int count=(p[123]<<8|p[124])-1;return count is <1 or >512||p[125]!=0||p.Length<126+count?null:new(p[113]<<8|p[114],p.Slice(126,count).ToArray(),p[111]);}
  return null;
 }
 static uint U32(ReadOnlySpan<byte> p,int at)=>(uint)(p[at]<<24|p[at+1]<<16|p[at+2]<<8|p[at+3]);
 public static bool IsPoll(ReadOnlySpan<byte> p)=>p.Length>=12&&p[..8].SequenceEqual(Art)&&p[8]==0&&p[9]==0x20;
 public static byte[] ArtDmx(int universe,byte[] data,byte sequence=1){var size=data.Length+data.Length%2;var p=new byte[18+size];Art.CopyTo(p,0);p[9]=0x50;p[11]=14;p[12]=sequence;p[14]=(byte)universe;p[15]=(byte)(universe>>8&127);p[16]=(byte)(size>>8);p[17]=(byte)size;data.CopyTo(p,18);return p;}
 public static byte[] Sacn(int universe,byte[] data,byte sequence=1,bool preview=false,byte priority=100){
  var p=new byte[126+data.Length];Acn.CopyTo(p,0);void flag(int at){int n=0x7000|(p.Length-at);p[at]=(byte)(n>>8);p[at+1]=(byte)n;}flag(16);p[21]=4;for(int i=0;i<16;i++)p[22+i]=(byte)(i+1);flag(38);p[43]=2;Encoding.UTF8.GetBytes("Test desk").CopyTo(p,44);p[108]=priority;p[111]=sequence;p[112]=(byte)(preview?0x80:0);p[113]=(byte)(universe>>8);p[114]=(byte)universe;flag(115);p[117]=2;p[118]=0xA1;p[122]=1;p[123]=(byte)(data.Length+1>>8);p[124]=(byte)(data.Length+1);data.CopyTo(p,126);return p;}
 /// <summary>Tells a desk that asks who is on the network that this is one Art-Net input.</summary>
 public static byte[] PollReply(IPAddress address,int universe){var p=new byte[239];Art.CopyTo(p,0);p[9]=0x21;address.GetAddressBytes().CopyTo(p,10);p[14]=0x36;p[15]=0x19;p[18]=(byte)(universe>>8&127);p[19]=(byte)(universe>>4&15);p[23]=0xD0;Encoding.ASCII.GetBytes("Presenter Studio").CopyTo(p,26);Encoding.ASCII.GetBytes("Presenter Studio slide control").CopyTo(p,44);p[173]=1;p[174]=0x80;p[182]=0x80;p[190]=(byte)(universe&15);return p;}
}
/// <summary>Where the desk finds each control. Address is the first of seventeen channels, counted from 1, in the order ProPresenter publishes for its own DMX input.</summary>
public sealed record LightingInput(int Universe=0,int Address=1,bool Sacn=false,string Listen="",string Only=""){
 public const int Channels=17;static bool Fits(string? a)=>a==""||IPAddress.TryParse(a,out var ip)&&RemoteScope.AllowedBind(ip);
 public bool Valid=>Universe>=(Sacn?1:0)&&Universe<=(Sacn?63999:32767)&&Address is >=1 and <=496&&Fits(Listen)&&Fits(Only);
 public static readonly string[] Chart=["Choose playlist","Choose playlist item","Choose media playlist","Choose audio playlist","Take slide","Take media","Show prop","Choose prop collection","Run macro","Choose macro collection","Play audio","Set transition","Set transition length (tenths of a second)","Start timer","Stop timer","Reset timer","Control: 1 clear all, 6 clear slide, 11 clear media, 16 clear messages, 21 clear props, 26 clear audio, 31 clear logo, 36 to beginning, 41 play, 46 pause, 51 play or pause, 56 previous, 61 next, 66 start timeline, 71 stop timeline, 76 timeline to beginning"];
}
public enum DeskControl{Playlist,Item,MediaPlaylist,AudioPlaylist,Slide,Media,Prop,PropCollection,Macro,MacroCollection,Audio,Transition,TransitionLength,TimerStart,TimerStop,TimerReset,Control}
public enum DeskAction{None,ClearAll,ClearSlide,ClearMedia,ClearMessages,ClearProps,ClearAudio,ClearLogo,ToBeginning,Play,Pause,Toggle,Previous,Next,TimelineStart,TimelineStop,TimelineToBeginning}
public sealed record DeskChange(DeskControl Control,int Value){
 /// <summary>The control channel is divided into bands of five levels.</summary>
 public DeskAction Action=>Control==DeskControl.Control&&Value is >=1 and <=80?(DeskAction)((Value-1)/5+1):DeskAction.None;
}
/// <summary>Turns levels into presses. The first frame, and the first after a gap, only sets the starting point, so connecting a desk never takes a slide.</summary>
public sealed class LightingReader(LightingInput setup){
 byte[]? last;double heard;byte sequence;
 public DeskChange[] Push(DmxFrame f,double now){
  if(f.Universe!=setup.Universe||f.Data.Length<setup.Address)return [];var levels=new byte[LightingInput.Channels];for(int i=0;i<levels.Length;i++)if(setup.Address-1+i<f.Data.Length)levels[i]=f.Data[setup.Address-1+i];
  bool fresh=last==null||now-heard>3;if(!fresh&&f.Sequence!=0&&sequence!=0){int step=(sbyte)(f.Sequence-sequence);if(step<=0&&step>-20)return [];}
  sequence=f.Sequence;heard=now;var was=last;last=levels;if(fresh)return [];return Enumerable.Range(0,levels.Length).Where(i=>levels[i]!=was![i]).Where(i=>levels[i]!=0&&(i!=16||levels[i]>80||was![i]==0||(levels[i]-1)/5!=(was[i]-1)/5)).Select(i=>new DeskChange((DeskControl)i,levels[i])).ToArray();
 }
}
public sealed class LightingReceiver:IDisposable{
 readonly UdpClient socket;readonly CancellationTokenSource stop=new();readonly LightingInput setup;readonly IPAddress listen;int disposed;long frames;
 public long Frames=>Interlocked.Read(ref frames);public int Port=>((IPEndPoint)socket.Client.LocalEndPoint!).Port;
 public LightingReceiver(LightingInput setup,Action<DmxFrame> received,int? port=null){
  if(!setup.Valid)throw new ArgumentException("Check the universe, address and network address.");this.setup=setup;listen=setup.Listen==""?IPAddress.Loopback:IPAddress.Parse(setup.Listen);var only=setup.Only==""?null:IPAddress.Parse(setup.Only);
  socket=new(AddressFamily.InterNetwork);bool local=IPAddress.IsLoopback(listen);
  // Desks broadcast or multicast, and Windows only hands those to a socket open on every address. Senders outside private networks are dropped below.
  socket.Client.Bind(new IPEndPoint(local?listen:IPAddress.Any,port??(setup.Sacn?DmxPackets.SacnPort:DmxPackets.ArtNetPort)));if(setup.Sacn&&!local)socket.JoinMulticastGroup(new IPAddress(new byte[]{239,255,(byte)(setup.Universe>>8),(byte)setup.Universe}),listen);
  _=Task.Run(async()=>{while(!stop.IsCancellationRequested)try{
   var r=await socket.ReceiveAsync(stop.Token);var from=r.RemoteEndPoint.Address;if(!RemoteScope.AllowedBind(from)||only!=null&&!only.Equals(from))continue;
   if(!setup.Sacn&&DmxPackets.IsPoll(r.Buffer)){var reply=DmxPackets.PollReply(listen,setup.Universe);await socket.SendAsync(reply,r.RemoteEndPoint,stop.Token);continue;}
   if(DmxPackets.Read(r.Buffer) is DmxFrame f&&f.Universe==setup.Universe){Interlocked.Increment(ref frames);received(f);}
  }catch(OperationCanceledException){break;}catch(ObjectDisposedException){break;}catch(SocketException){if(stop.IsCancellationRequested)break;}});
 }
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();socket.Dispose();stop.Dispose();}
}
