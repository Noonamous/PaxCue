using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
namespace Studio.Core;
/// <summary>What each kind of device needs, in words an operator can follow, with a working example.</summary>
public static class DeviceGuide{
 public sealed record Entry(DeviceProtocol Protocol,string Name,string Address,int Port,string Example,string Help);
 public static readonly Entry[] All=[
  new(DeviceProtocol.OscUdp,"OSC message","127.0.0.1",9000,"/presenter/status\ns:ready","An address, then one value per line: i:1, f:0.5 or s:text."),
  new(DeviceProtocol.RossTalkTcp,"RossTalk","127.0.0.1",7788,"CC 1:1","One RossTalk command."),
  new(DeviceProtocol.ArtDmxUdp,"Art-Net lighting","127.0.0.1",6454,"255,0","Levels 0 to 255, separated by commas, starting at channel 1."),
  new(DeviceProtocol.SacnUdp,"sACN lighting (E1.31)","127.0.0.1",5568,"255,0","Levels 0 to 255, separated by commas, starting at channel 1. Universe 1 to 63999."),
  new(DeviceProtocol.TextTcp,"Text over TCP","127.0.0.1",7000,"GO 1","Each line is sent with a line ending."),
  new(DeviceProtocol.TextUdp,"Text over UDP","127.0.0.1",7000,"GO 1","Sent as one packet, exactly as typed."),
  new(DeviceProtocol.BytesTcp,"Raw bytes over TCP","127.0.0.1",7000,"01 02 FF","Bytes as pairs of hex digits."),
  new(DeviceProtocol.BytesUdp,"Raw bytes over UDP (camera control)","127.0.0.1",1259,"81 01 04 3F 02 01 FF","Bytes as pairs of hex digits. The example recalls camera preset 1 on VISCA cameras."),
  new(DeviceProtocol.HyperDeckTcp,"Blackmagic HyperDeck","127.0.0.1",9993,"play","A HyperDeck command such as play, stop, record or goto: clip id: 1."),
  new(DeviceProtocol.GlobalCacheTcp,"Global Caché relay or infrared","127.0.0.1",4998,"setstate,1:1,1","A setstate or sendir command."),
  new(DeviceProtocol.PjLinkTcp,"Projector (PJLink)","127.0.0.1",4352,"POWR 1","POWR 1 turns on, POWR 0 turns off, AVMT 31 shuts the picture, INPT 31 picks an input. Projectors with a PJLink password are not supported."),
  new(DeviceProtocol.AmpTcp,"Video server (AMP)","127.0.0.1",3811,"Vtr1\n20 01","The channel name, then the command as hex. 20 01 plays, 20 00 stops, 20 02 records."),
  new(DeviceProtocol.SonySerial,"Tape or video deck (Sony 9-pin, serial)","COM1:38400,o,8,1",0,"20 01","The command as hex; the check byte is added. 20 01 plays, 20 00 stops, 20 02 records."),
  new(DeviceProtocol.VdcpSerial,"Video server (VDCP, serial)","COM1:38400,o,8,1",0,"10 01","The command as hex; the frame and check byte are added. 10 01 plays, 10 00 stops, 10 02 records."),
  new(DeviceProtocol.BytesSerial,"Raw bytes over serial","COM1:9600,n,8,1",0,"01 02 FF","Bytes as pairs of hex digits."),
  new(DeviceProtocol.MidiOut,"MIDI","",0,"note 1 60 127","One message per line: note channel number velocity, control channel number value, or program channel number.")
 ];
 public static Entry For(DeviceProtocol p)=>All.Single(x=>x.Protocol==p);
 public static bool Serial(DeviceProtocol p)=>p is DeviceProtocol.SonySerial or DeviceProtocol.VdcpSerial or DeviceProtocol.BytesSerial;
 public static bool Network(DeviceProtocol p)=>!Serial(p)&&p!=DeviceProtocol.MidiOut;
 public static bool Udp(DeviceProtocol p)=>p is DeviceProtocol.OscUdp or DeviceProtocol.ArtDmxUdp or DeviceProtocol.SacnUdp or DeviceProtocol.TextUdp or DeviceProtocol.BytesUdp;
 public static byte[] Hex(string text){
  var parts=text.Split([' ',',','\r','\n','\t'],StringSplitOptions.RemoveEmptyEntries);if(parts.Length is <1 or >512||parts.Any(x=>x.Length!=2||!byte.TryParse(x,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _)))throw new InvalidDataException("Enter bytes as pairs of hex digits, such as 01 FF.");
  return parts.Select(x=>byte.Parse(x,NumberStyles.HexNumber,CultureInfo.InvariantCulture)).ToArray();
 }
 public static (string Port,string Settings) SerialPort(string host){
  var m=System.Text.RegularExpressions.Regex.Match(host??"",@"^(COM[1-9]\d{0,2}|/dev/cu\.[A-Za-z0-9._-]{1,80}):(\d{3,6}),([noe]),([78]),([12])$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
  if(!m.Success)throw new InvalidDataException("Enter the serial port as "+(OperatingSystem.IsMacOS()?"/dev/cu.usbserial-1":"COM1")+":38400,o,8,1 (port, speed, parity, data bits, stop bits).");return(m.Groups[1].Value.StartsWith('/')?m.Groups[1].Value:m.Groups[1].Value.ToUpperInvariant(),$"baud={m.Groups[2].Value} parity={m.Groups[3].Value.ToLowerInvariant()} data={m.Groups[4].Value} stop={m.Groups[5].Value}");
 }
 public static uint[] Midi(string text)=>text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(line=>{
  var p=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);int n(int i,int low,int high)=>i<p.Length&&int.TryParse(p[i],NumberStyles.None,CultureInfo.InvariantCulture,out int v)&&v>=low&&v<=high?v:throw new InvalidDataException("Enter MIDI as: note 1 60 127");
  if(p.Length!=(p[0]=="program"?3:4))throw new InvalidDataException("Enter MIDI as: note 1 60 127");uint kind=p[0] switch{"note"=>0x90,"control"=>0xB0,"program"=>0xC0,_=>throw new InvalidDataException("MIDI messages start with note, control or program.")};
  return kind|(uint)(n(1,1,16)-1)|(uint)n(2,0,127)<<8|(p.Length==4?(uint)n(3,0,127)<<16:0);}).ToArray() is {Length:>0 and <=32} list?list:throw new InvalidDataException("Enter one to 32 MIDI messages.");
 public static byte[] Sacn(byte[] levels,int universe,byte sequence){
  if(universe is <1 or >63999)throw new InvalidDataException("sACN universe is 1 to 63999.");if(levels.Length is <1 or >512)throw new InvalidDataException("Enter 1 to 512 channel levels.");
  var b=new byte[126+levels.Length];void u16(int at,int v)=>BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(at),(ushort)v);void u32(int at,uint v)=>BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(at),v);void length(int at)=>u16(at,0x7000|b.Length-at);
  u16(0,0x10);Encoding.ASCII.GetBytes("ASC-E1.17").CopyTo(b,4);length(16);u32(18,4);SourceId.CopyTo(b,22);length(38);u32(40,2);Encoding.ASCII.GetBytes("Presenter Studio").CopyTo(b,44);b[108]=100;b[111]=sequence;u16(113,universe);
  length(115);b[117]=2;b[118]=0xa1;u16(121,1);u16(123,levels.Length+1);levels.CopyTo(b,126);return b;
 }
 static readonly byte[] SourceId=Guid.NewGuid().ToByteArray();
 static int sacnSequence;public static byte NextSequence()=>(byte)Interlocked.Increment(ref sacnSequence);
 public static byte[] Encode(DeviceCommand c){
  bool ascii=c.Payload.All(x=>x is '\n' or '\r' or >=' ' and <='~');string text=c.Payload.Replace("\r\n","\n").Trim('\n');byte[] line(string s,string end)=>s.Length>0&&ascii?Encoding.ASCII.GetBytes(s+end):throw new InvalidDataException("Enter the command in plain letters, numbers and symbols.");
  byte[] single(string end)=>text.Contains('\n')?throw new InvalidDataException("Enter one command."):line(text,end);
  switch(c.Protocol){
   case DeviceProtocol.SacnUdp:return Sacn(text.Split(',',StringSplitOptions.TrimEntries).Select(x=>byte.TryParse(x,NumberStyles.None,CultureInfo.InvariantCulture,out var v)?v:throw new InvalidDataException("Each level must be 0 to 255.")).ToArray(),c.Universe,NextSequence());
   case DeviceProtocol.TextTcp:return line(text.Replace("\n","\r\n"),"\r\n");
   case DeviceProtocol.TextUdp:return line(text,"");
   case DeviceProtocol.BytesTcp:case DeviceProtocol.BytesUdp:case DeviceProtocol.BytesSerial:return Hex(text);
   case DeviceProtocol.HyperDeckTcp:return single("\r\n");
   case DeviceProtocol.GlobalCacheTcp:return single("\r");
   case DeviceProtocol.PjLinkTcp:if(!System.Text.RegularExpressions.Regex.IsMatch(text,@"^[A-Z0-9]{4} [ -~]{1,32}\z"))throw new InvalidDataException("Enter a PJLink command such as POWR 1.");return line("%1"+text,"\r");
   case DeviceProtocol.AmpTcp:{var parts=text.Split('\n',2);if(parts.Length!=2||!System.Text.RegularExpressions.Regex.IsMatch(parts[0].Trim(),@"^[A-Za-z0-9_-]{1,40}\z"))throw new InvalidDataException("Enter the channel name on the first line and the command on the second.");var name=parts[0].Trim();var hex=Convert.ToHexString(Hex(parts[1]));string login="2"+name.Length.ToString("00")+name;return Encoding.ASCII.GetBytes($"CRAT{login.Length:0000}{login}\nCMDS{hex.Length:0000}{hex}\n");}
   case DeviceProtocol.SonySerial:{var b=Hex(text);if(b.Length is <2 or >17||(b[0]&15)!=b.Length-2)throw new InvalidDataException("The second digit of a 9-pin command is its number of data bytes.");return [..b,(byte)b.Sum(x=>x)];}
   case DeviceProtocol.VdcpSerial:{var b=Hex(text);if(b.Length is <2 or >255)throw new InvalidDataException("Enter 2 to 255 bytes.");return [2,(byte)b.Length,..b,(byte)-b.Sum(x=>x)];}
   case DeviceProtocol.MidiOut:return Midi(text).SelectMany(m=>(m&0xF0)==0xC0?new[]{(byte)m,(byte)(m>>8)}:[(byte)m,(byte)(m>>8),(byte)(m>>16)]).ToArray();
   default:throw new InvalidDataException("Unknown device type");
  }
 }
 /// <summary>Sends over TCP and returns the first thing the device says back, if it says anything soon.</summary>
 public static async Task<string> Talk(System.Net.IPEndPoint endpoint,DeviceProtocol protocol,byte[] packet,CancellationToken cancel){
  using var tcp=new TcpClient(AddressFamily.InterNetwork);await tcp.ConnectAsync(endpoint.Address,endpoint.Port,cancel);var stream=tcp.GetStream();
  async Task<string> hear(int milliseconds){using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);limit.CancelAfter(milliseconds);var b=new byte[512];try{int n=await stream.ReadAsync(b,limit.Token);return new string(Encoding.ASCII.GetString(b,0,n).Select(c=>char.IsControl(c)?' ':c).ToArray()).Trim();}catch(OperationCanceledException) when(!cancel.IsCancellationRequested){return "";}}
  if(protocol==DeviceProtocol.PjLinkTcp){var hello=await hear(1500);if(!hello.StartsWith("PJLINK 0",StringComparison.OrdinalIgnoreCase))throw new IOException(hello.StartsWith("PJLINK 1",StringComparison.OrdinalIgnoreCase)?"The projector asks for a password.":"The projector did not answer as PJLink.");}
  else if(protocol==DeviceProtocol.HyperDeckTcp)await hear(1000);
  if(protocol==DeviceProtocol.AmpTcp){int cut=Array.IndexOf(packet,(byte)10)+1;await stream.WriteAsync(packet.AsMemory(0,cut),cancel);await hear(800);packet=packet[cut..];}
  await stream.WriteAsync(packet,cancel);return protocol is DeviceProtocol.RossTalkTcp?"":await hear(400);
 }
}
public sealed class MidiOutput:IDisposable{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Caps{public ushort Mid,Pid;public uint Version;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;public ushort Technology,Voices,Notes,Mask;public uint Support;}
 [DllImport("winmm.dll")]static extern uint midiOutGetNumDevs();
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern uint midiOutGetDevCaps(nuint id,out Caps caps,uint size);
 [DllImport("winmm.dll")]static extern uint midiOutOpen(out nint handle,uint id,nint callback,nint instance,uint flags);
 [DllImport("winmm.dll")]static extern uint midiOutShortMsg(nint handle,uint message);
 [DllImport("winmm.dll")]static extern uint midiOutClose(nint handle);
 nint handle;readonly object gate=new();readonly CoreMidi.Link? mac;
 public static (uint Id,string Name)[] Devices(){if(OperatingSystem.IsMacOS())return CoreMidi.Destinations();if(!OperatingSystem.IsWindows())return [];var list=new List<(uint,string)>();for(uint i=0;i<midiOutGetNumDevs();i++)if(midiOutGetDevCaps(i,out var c,(uint)Marshal.SizeOf<Caps>())==0)list.Add((i,c.Name));return list.ToArray();}
 public MidiOutput(string name){var d=Devices().Where(x=>x.Name==name).ToArray();if(d.Length==0)throw new IOException($"MIDI output {name} is not connected.");if(OperatingSystem.IsMacOS()){mac=CoreMidi.Link.To(d[0].Id);return;}uint rc=midiOutOpen(out handle,d[0].Id,0,0,0);if(rc!=0)throw new IOException("MIDI output could not open (error "+rc+").");}
 public void Send(uint message){if(OperatingSystem.IsMacOS()){mac?.Send(message);return;}lock(gate)if(handle!=0)midiOutShortMsg(handle,message);}
 public void Dispose(){if(OperatingSystem.IsMacOS())mac?.Dispose();lock(gate)if(handle!=0){midiOutClose(handle);handle=0;}}
}
public static class SerialSender{
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name,uint access,uint share,nint security,uint creation,uint flags,nint template);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool BuildCommDCBW(string text,byte[] dcb);
 [DllImport("kernel32.dll")]static extern bool SetCommState(Microsoft.Win32.SafeHandles.SafeFileHandle h,byte[] dcb);
 [DllImport("kernel32.dll")]static extern bool SetCommTimeouts(Microsoft.Win32.SafeHandles.SafeFileHandle h,uint[] timeouts);
 [DllImport("kernel32.dll")]static extern bool WriteFile(Microsoft.Win32.SafeHandles.SafeFileHandle h,byte[] data,int count,out int written,nint overlapped);
 public static void Send(string host,byte[] data){
  var (port,settings)=DeviceGuide.SerialPort(host);if(OperatingSystem.IsMacOS()){MacSerial.Send(port,settings,data);return;}using var h=CreateFileW(@"\\.\"+port,0xC0000000,0,0,3,0,0);if(h.IsInvalid)throw new IOException(port+" is not available.");
  var dcb=new byte[28];BitConverter.GetBytes(28).CopyTo(dcb,0);if(!BuildCommDCBW(settings,dcb)||!SetCommState(h,dcb)||!SetCommTimeouts(h,[50,0,100,0,1000]))throw new IOException(port+" did not accept those settings.");
  if(!WriteFile(h,data,data.Length,out int n,0)||n!=data.Length)throw new IOException(port+" did not accept the command.");
 }
}
/// <summary>MIDI timecode as eight quarter-frame messages for every two frames.</summary>
public static class MtcEncoder{
 public static uint[] QuarterFrames(double seconds,int rate){
  double fps=rate switch{0=>24,1=>25,3=>30,_=>throw new ArgumentException("Choose 24, 25 or 30 frames per second.")};long total=(long)Math.Floor(Math.Max(0,seconds)*fps+1e-6)%(long)(24*3600*fps);
  int f=(int)(total%(int)fps),s=(int)(total/(int)fps%60),m=(int)(total/(int)fps/60%60),h=(int)(total/(int)fps/3600);
  return new[]{f&15,f>>4,s&15,s>>4,m&15,m>>4,h&15,h>>4|rate<<1}.Select((v,i)=>0xF1u|(uint)(i<<4|v)<<8).ToArray();
 }
}
/// <summary>Sends a running clock as MIDI timecode. The clock is read, never driven, so a stalled sender cannot hold up a service.</summary>
public sealed class MtcSender:IDisposable{
 readonly CancellationTokenSource stop=new();readonly Thread thread;public int Sent;
 public MtcSender(Func<double?> position,int rate,Action<uint> send){
  double fps=rate switch{0=>24,1=>25,3=>30,_=>throw new ArgumentException("Choose 24, 25 or 30 frames per second.")};
  thread=new(()=>{while(!stop.IsCancellationRequested){
   if(position() is not double now){Thread.Sleep(20);continue;}double at=Math.Floor(now*fps/2)*2/fps;var parts=MtcEncoder.QuarterFrames(at,rate);
   var clock=System.Diagnostics.Stopwatch.StartNew();double lead=now-at;
   for(int i=0;i<8&&!stop.IsCancellationRequested;i++){double due=i/(fps*4)-lead;while(clock.Elapsed.TotalSeconds<due&&!stop.IsCancellationRequested)Thread.Sleep(1);send(parts[i]);Sent++;}
   double end=2/fps-lead;while(clock.Elapsed.TotalSeconds<end&&!stop.IsCancellationRequested)Thread.Sleep(1);
  }}){IsBackground=true,Name="Timecode",Priority=ThreadPriority.AboveNormal};thread.Start();
 }
 public void Dispose(){stop.Cancel();thread.Join(500);stop.Dispose();}
}
