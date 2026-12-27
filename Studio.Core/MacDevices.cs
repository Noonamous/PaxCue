using System.Runtime.InteropServices;
using System.Runtime.Versioning;
namespace Studio.Core;
/// <summary>Turns a raw MIDI byte stream into the packed short messages the rest of the app uses. System exclusive is skipped.</summary>
public sealed class MidiStream{
 int status,need,have,first;bool exclusive;
 static int Length(int s)=>s switch{>=0xF8=>0,0xF1 or 0xF3=>1,0xF2=>2,>=0xF0=>0,_=>(s&0xF0) is 0xC0 or 0xD0?1:2};
 public void Push(ReadOnlySpan<byte> data,Action<uint> message){
  foreach(var b in data){
   if(b>=0xF8){message(b);continue;}
   if(b>=0x80){
    exclusive=b==0xF0;have=0;if(exclusive||b==0xF7){status=0;continue;}
    status=b;need=Length(b);if(need==0){message(b);status=0;}continue;
   }
   if(exclusive||status==0)continue;
   if(++have==1&&need==2){first=b;continue;}
   message(need==1?(uint)(status|b<<8):(uint)(status|first<<8|b<<16));have=0;
   // Running status is only allowed for channel messages.
   if(status>=0xF0)status=0;
  }
 }
}
/// <summary>The packet list layout CoreMIDI reads and writes.</summary>
public static class MidiPackets{
 /// <summary>One list holding one short message, sent at once.</summary>
 public static byte[] One(uint message){
  int s=(int)(message&255),n=s switch{>=0xF8=>1,0xF1 or 0xF3=>2,0xF2=>3,>=0xF0=>1,_=>(s&0xF0) is 0xC0 or 0xD0?2:3};
  var b=new byte[4+8+2+256];BitConverter.GetBytes(1u).CopyTo(b,0);BitConverter.GetBytes((ushort)n).CopyTo(b,12);for(int i=0;i<n;i++)b[14+i]=(byte)(message>>(8*i));return b;
 }
 /// <summary>Apple silicon starts every packet on a four byte boundary; Intel Macs do not.</summary>
 public static unsafe void Read(nint list,bool aligned,Action<byte[]> packet){
  uint count=Marshal.PtrToStructure<uint>(list);nint at=list+4;
  for(uint i=0;i<count;i++){int n=(ushort)Marshal.ReadInt16(at+8);var data=new byte[n];Marshal.Copy(at+10,data,0,n);packet(data);at+=10+n;if(aligned)at=(at+3)&~(nint)3;}
 }
}
[SupportedOSPlatform("macos")]
static class CoreMidi{
 const string Midi="/System/Library/Frameworks/CoreMIDI.framework/CoreMIDI",Foundation="/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
 public delegate void ReadProc(nint packets,nint context,nint source);
 [DllImport(Midi)]static extern int MIDIClientCreate(nint name,nint notify,nint context,out uint client);
 [DllImport(Midi)]static extern int MIDIClientDispose(uint client);
 [DllImport(Midi)]static extern int MIDIInputPortCreate(uint client,nint name,ReadProc read,nint context,out uint port);
 [DllImport(Midi)]static extern int MIDIOutputPortCreate(uint client,nint name,out uint port);
 [DllImport(Midi)]static extern int MIDIPortConnectSource(uint port,uint source,nint context);
 [DllImport(Midi)]static extern int MIDISend(uint port,uint destination,byte[] packets);
 [DllImport(Midi)]static extern nuint MIDIGetNumberOfSources();
 [DllImport(Midi)]static extern uint MIDIGetSource(nuint index);
 [DllImport(Midi)]static extern nuint MIDIGetNumberOfDestinations();
 [DllImport(Midi)]static extern uint MIDIGetDestination(nuint index);
 [DllImport(Midi)]static extern int MIDIObjectGetStringProperty(uint item,nint property,out nint value);
 [DllImport(Foundation)]static extern nint CFStringCreateWithCharacters(nint allocator,[MarshalAs(UnmanagedType.LPWStr)]string text,nint length);
 [DllImport(Foundation)]static extern nint CFStringGetLength(nint text);
 [DllImport(Foundation)]static extern void CFStringGetCharacters(nint text,Range range,[Out]char[] buffer);
 [DllImport(Foundation)]static extern void CFRelease(nint item);
 [StructLayout(LayoutKind.Sequential)]struct Range{public nint Start,Length;}
 static T With<T>(string text,Func<nint,T> use){var s=CFStringCreateWithCharacters(0,text,text.Length);try{return use(s);}finally{CFRelease(s);}}
 static string Name(uint item){
  nint value=0;if(With("displayName",p=>MIDIObjectGetStringProperty(item,p,out value))!=0||value==0)return "MIDI device";
  try{int n=(int)CFStringGetLength(value);var b=new char[n];CFStringGetCharacters(value,new(){Length=n},b);return new string(b);}finally{CFRelease(value);}
 }
 static (uint Id,string Name)[] List(uint count,Func<nuint,uint> get)=>Enumerable.Range(0,(int)count).Select(i=>(Id:get((nuint)i),i)).Where(x=>x.Id!=0).Select(x=>(x.Id,Name(x.Id))).ToArray();
 public static (uint Id,string Name)[] Sources()=>List((uint)MIDIGetNumberOfSources(),MIDIGetSource);
 public static (uint Id,string Name)[] Destinations()=>List((uint)MIDIGetNumberOfDestinations(),MIDIGetDestination);
 static void Need(int code,string what){if(code!=0)throw new IOException(what+" (error "+code+").");}
 /// <summary>One connection. The callback is held here so it cannot be collected while CoreMIDI may still call it.</summary>
 public sealed class Link:IDisposable{
  uint client,port,target;ReadProc? read;readonly object gate=new();
  public static Link Listen(uint source,Action<byte[]> packet){
   var x=new Link();try{x.Open();bool aligned=RuntimeInformation.ProcessArchitecture==Architecture.Arm64;
    x.read=(list,_,_)=>{try{MidiPackets.Read(list,aligned,packet);}catch{}};
    Need(With("Input",n=>MIDIInputPortCreate(x.client,n,x.read,0,out x.port)),"MIDI input could not open");Need(MIDIPortConnectSource(x.port,source,0),"MIDI input could not start");return x;
   }catch{x.Dispose();throw;}
  }
  public static Link To(uint destination){var x=new Link{target=destination};try{x.Open();Need(With("Output",n=>MIDIOutputPortCreate(x.client,n,out x.port)),"MIDI output could not open");return x;}catch{x.Dispose();throw;}}
  void Open()=>Need(With("Presenter Studio",n=>MIDIClientCreate(n,0,0,out client)),"MIDI is not available");
  public void Send(uint message){lock(gate)if(client!=0)MIDISend(port,target,MidiPackets.One(message));}
  public void Dispose(){lock(gate)if(client!=0){MIDIClientDispose(client);client=0;}GC.KeepAlive(read);}
 }
}
/// <summary>Serial through the Mac's own terminal calls. Only functions with fixed arguments are used, because variable ones are passed differently on Apple silicon.</summary>
public static class MacSerial{
 [StructLayout(LayoutKind.Sequential)]public unsafe struct Settings{public ulong Input,Output,Control,Local;public fixed byte Keys[20];public ulong InSpeed,OutSpeed;}
 const ulong SizeMask=0x300,Seven=0x200,Eight=0x300,TwoStop=0x400,Receive=0x800,Parity=0x1000,Odd=0x2000,IgnoreModem=0x8000;
 [DllImport("libc",SetLastError=true,CharSet=CharSet.Ansi)]static extern int open(string path,int flags);
 [DllImport("libc")]static extern int close(int file);
 [DllImport("libc",SetLastError=true)]static extern nint write(int file,ref byte data,nint count);
 [DllImport("libc")]static extern int tcgetattr(int file,out Settings settings);
 [DllImport("libc")]static extern int tcsetattr(int file,int when,ref Settings settings);
 [DllImport("libc")]static extern void cfmakeraw(ref Settings settings);
 [DllImport("libc")]static extern int cfsetspeed(ref Settings settings,ulong speed);
 [DllImport("libc")]static extern int tcdrain(int file);
 public static ulong Control(ulong current,char parity,int data,int stop){
  var c=current&~(SizeMask|TwoStop|Parity|Odd)|(data==7?Seven:Eight)|Receive|IgnoreModem;if(stop==2)c|=TwoStop;if(parity!='n')c|=Parity;if(parity=='o')c|=Odd;return c;
 }
 public static (ulong Speed,char Parity,int Data,int Stop) Read(string settings){var p=settings.Split(' ').Select(x=>x.Split('=')[1]).ToArray();return(ulong.Parse(p[0],System.Globalization.CultureInfo.InvariantCulture),p[1][0],p[2][0]-'0',p[3][0]-'0');}
 [SupportedOSPlatform("macos")]
 public static void Send(string port,string settings,byte[] data){
  if(!port.StartsWith("/dev/",StringComparison.Ordinal))throw new IOException(port+" is a Windows port. Choose this Mac's port, such as /dev/cu.usbserial-1.");
  const int ReadWrite=2,NoWait=4,NoTerminal=0x20000,Again=35;int f=open(port,ReadWrite|NoWait|NoTerminal);if(f<0)throw new IOException(port+" is not available.");
  try{
   var (speed,parity,bits,stop)=Read(settings);if(tcgetattr(f,out var s)!=0)throw new IOException(port+" is not a serial port.");
   cfmakeraw(ref s);s.Control=Control(s.Control,parity,bits,stop);if(cfsetspeed(ref s,speed)!=0||tcsetattr(f,0,ref s)!=0)throw new IOException(port+" did not accept those settings.");
   var clock=System.Diagnostics.Stopwatch.StartNew();int at=0;
   while(at<data.Length){nint n=write(f,ref data[at],data.Length-at);if(n>0){at+=(int)n;continue;}if(n<0&&Marshal.GetLastPInvokeError()!=Again||clock.ElapsedMilliseconds>1000)throw new IOException(port+" did not accept the command.");Thread.Sleep(5);}
   tcdrain(f);
  }finally{close(f);}
 }
 /// <summary>Ports a person can choose from. Empty on Windows.</summary>
 public static string[] Ports(){try{return OperatingSystem.IsMacOS()?Directory.GetFiles("/dev","cu.*").OrderBy(x=>x).ToArray():[];}catch{return [];}}
}
