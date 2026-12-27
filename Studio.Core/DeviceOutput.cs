using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
namespace Studio.Core;
public enum DeviceProtocol{OscUdp,RossTalkTcp,ArtDmxUdp,SacnUdp,TextTcp,TextUdp,BytesTcp,BytesUdp,HyperDeckTcp,GlobalCacheTcp,PjLinkTcp,AmpTcp,SonySerial,VdcpSerial,BytesSerial,MidiOut}
public sealed record DeviceCommand(Guid Id,string Name,DeviceProtocol Protocol,string Host,int Port,string Payload,int Universe=0){
 public bool Valid {get{try{DevicePacket.Encode(this);return Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=100;}catch{return false;}}}
}
public sealed record DeviceRequest(long Serial,DeviceCommand Command);
public static class DevicePacket{
 public static IPEndPoint Endpoint(DeviceCommand command){
  if(!IPAddress.TryParse(command.Host,out var host)||!RemoteScope.AllowedBind(host)||host.GetAddressBytes()[3] is 0 or 255||command.Port is <1 or >65535)throw new InvalidDataException("Device endpoint must be an explicit loopback/private IPv4 unicast address and port.");
  return new(host,command.Port);
 }
 static bool Printable(string s)=>s.All(c=>c is >= ' ' and <= '~');
 static void OscString(Stream outp,string value){
  if(!Printable(value)||value.Length>512)throw new InvalidDataException("OSC strings must be printable ASCII (≤512 characters).");var bytes=Encoding.ASCII.GetBytes(value);outp.Write(bytes);outp.WriteByte(0);while(outp.Position%4!=0)outp.WriteByte(0);
 }
 public static byte[] Encode(DeviceCommand command){
  if(DeviceGuide.Network(command.Protocol))Endpoint(command);else if(DeviceGuide.Serial(command.Protocol))DeviceGuide.SerialPort(command.Host);else if(string.IsNullOrWhiteSpace(command.Host)||command.Host.Length>100)throw new InvalidDataException("Choose a MIDI output.");if(command.Payload==null||command.Payload.Length>4096||!Enum.IsDefined(command.Protocol))throw new InvalidDataException("Invalid device payload");
  if(command.Protocol==DeviceProtocol.RossTalkTcp){if(command.Payload.Length is <1 or >256||!Printable(command.Payload))throw new InvalidDataException("RossTalk requires one printable ASCII command without line breaks.");return Encoding.ASCII.GetBytes(command.Payload+"\r\n");}
  if(command.Protocol==DeviceProtocol.ArtDmxUdp){
   if(command.Universe is <0 or >32767)throw new InvalidDataException("Art-Net universe is 0–32767.");
   var fields=command.Payload.Split(',',StringSplitOptions.TrimEntries);if(fields.Length is <2 or >512||fields.Length%2!=0)throw new InvalidDataException("Enter an even number of 2–512 channel levels.");
   var result=new byte[18+fields.Length];Encoding.ASCII.GetBytes("Art-Net\0").CopyTo(result,0);BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(8),0x5000);BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(10),14);BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(14),(ushort)command.Universe);BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(16),(ushort)fields.Length);
   for(int i=0;i<fields.Length;i++){if(!byte.TryParse(fields[i],NumberStyles.None,CultureInfo.InvariantCulture,out byte level))throw new InvalidDataException("Each DMX level must be 0–255.");result[18+i]=level;}return result;
  }
  if(command.Protocol!=DeviceProtocol.OscUdp)return DeviceGuide.Encode(command);
  var lines=command.Payload.Replace("\r\n","\n").Split('\n');string address=lines[0].Trim();if(address.Length is <2 or >160||!address.StartsWith('/')||!address.All(c=>char.IsAsciiLetterOrDigit(c)||"/_.:-".Contains(c)))throw new InvalidDataException("OSC needs a literal /address on its first line.");
  if(lines.Length>33)throw new InvalidDataException("Too many OSC arguments.");
  using var body=new MemoryStream();using var stream=new MemoryStream();var types=new StringBuilder(",");Span<byte> number=stackalloc byte[4];
  foreach(var line in lines.Skip(1)){
   if(line.Length==0)continue;if(line.Length<2||line[1]!=':')throw new InvalidDataException("OSC arguments use i:integer, f:float or s:string on separate lines.");var value=line[2..];
   switch(line[0]){
    case 'i':if(!int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out int n))throw new InvalidDataException("Invalid OSC integer");types.Append('i');BinaryPrimitives.WriteInt32BigEndian(number,n);body.Write(number);break;
    case 'f':if(!float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out float v)||!float.IsFinite(v))throw new InvalidDataException("Invalid OSC float");types.Append('f');BinaryPrimitives.WriteInt32BigEndian(number,BitConverter.SingleToInt32Bits(v));body.Write(number);break;
    case 's':types.Append('s');OscString(body,value);break;
    default:throw new InvalidDataException("Unsupported OSC argument type.");
   }
  }
  OscString(stream,address);OscString(stream,types.ToString());body.WriteTo(stream);return stream.ToArray();
 }
 /// <summary>Sends once. Returns what the device answered, or an empty string for devices that do not answer.</summary>
 public static async Task<string> Send(DeviceCommand command,CancellationToken cancel){
  byte[] packet=Encode(command);if(command.Protocol==DeviceProtocol.MidiOut){using var midi=new MidiOutput(command.Host);foreach(var m in DeviceGuide.Midi(command.Payload))midi.Send(m);return "";}if(DeviceGuide.Serial(command.Protocol)){await Task.Run(()=>SerialSender.Send(command.Host,packet),cancel);return "";}
  var endpoint=Endpoint(command);using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(4));timeout.Token.ThrowIfCancellationRequested();
  if(!DeviceGuide.Udp(command.Protocol))return await DeviceGuide.Talk(endpoint,command.Protocol,packet,timeout.Token);
  using var udp=new UdpClient(AddressFamily.InterNetwork);await udp.SendAsync(packet,endpoint,timeout.Token);return "";
 }
}
public sealed class DeviceRouter:IDisposable{
 Channel<DeviceCommand>? queue;CancellationTokenSource? cancel;Task? worker;HashSet<DeviceCommand> allowed=[];int generation;
 public bool Armed=>queue!=null;public string Status{get;private set;}="Device outputs disarmed";
 public void Arm(IEnumerable<DeviceCommand> profiles){
  Disarm();allowed=profiles.ToHashSet();if(allowed.Count==0||allowed.Any(x=>!x.Valid))throw new InvalidDataException("Configure valid device presets first.");
  var q=Channel.CreateBounded<DeviceCommand>(new BoundedChannelOptions(16){SingleReader=true,SingleWriter=false,FullMode=BoundedChannelFullMode.Wait});var c=new CancellationTokenSource();queue=q;cancel=c;int run=Interlocked.Increment(ref generation);Status="Device outputs armed (session only)";
  worker=Task.Run(async()=>{try{await foreach(var command in q.Reader.ReadAllAsync(c.Token)){if(run!=Volatile.Read(ref generation))break;try{var said=await DevicePacket.Send(command,c.Token);if(run==Volatile.Read(ref generation))Status="Sent "+command.Name+(said==""?" (no device acknowledgement)":". It answered: "+(said.Length>60?said[..60]:said));}catch(OperationCanceledException){if(c.IsCancellationRequested)break;Status="Send timed out";}catch(Exception e){if(run==Volatile.Read(ref generation))Status="Device send failed"+(e is IOException?": "+e.Message:"");}}}catch(OperationCanceledException){}});
 }
 public bool Enqueue(DeviceCommand command){if(queue==null||!allowed.Contains(command))return false;if(!queue.Writer.TryWrite(command)){Status="Device queue full; command skipped";return false;}return true;}
 public void Disarm(){Interlocked.Increment(ref generation);var q=queue;var c=cancel;var task=worker;queue=null;cancel=null;worker=null;allowed=[];Status="Device outputs disarmed";q?.Writer.TryComplete();c?.Cancel();if(task!=null)_=task.ContinueWith(_=>c?.Dispose(),TaskScheduler.Default);else c?.Dispose();}
 public void Dispose()=>Disarm();
}
