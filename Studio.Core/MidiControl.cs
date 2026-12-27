using System.Runtime.InteropServices;
namespace Studio.Core;
public sealed record MidiBinding(int Channel,int Note,string Command,int Index=1,string? Macro=null);
public static class MidiMap{
 public static MidiBinding? Resolve(uint message,IEnumerable<MidiBinding> bindings){
  int status=(int)(message&255),kind=status&0xf0,channel=(status&15)+1,note=(int)((message>>8)&127),velocity=(int)((message>>16)&127);
  // Only genuine note-on with positive velocity is accepted. Note-off never triggers a cue.
  if(kind!=0x90||velocity==0)return null;
  return bindings.FirstOrDefault(x=>x.Channel==channel&&x.Note==note);
 }
 public static void Validate(MidiBinding x){
  if(x.Channel is <1 or >16||x.Note is <0 or >127||x.Command is not ("next" or "previous" or "take" or "blackout" or "clear-slide" or "macro")||x.Index<1)throw new InvalidDataException("Invalid MIDI control mapping");
 }
}
public sealed class MidiInput:IDisposable{
 const uint CallbackFunction=0x30000,Data=0x3C3;
 delegate void Callback(nint h,uint msg,nuint instance,nuint p1,nuint p2);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Caps{
  public ushort Mid,Pid;public uint Version;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;public uint Support;
 }
 [DllImport("winmm.dll")]static extern uint midiInGetNumDevs();
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern uint midiInGetDevCaps(nuint id,out Caps caps,uint size);
 [DllImport("winmm.dll")]static extern uint midiInOpen(out nint handle,uint id,Callback cb,nuint instance,uint flags);
 [DllImport("winmm.dll")]static extern uint midiInStart(nint handle);
 [DllImport("winmm.dll")]static extern uint midiInStop(nint handle);
 [DllImport("winmm.dll")]static extern uint midiInReset(nint handle);
 [DllImport("winmm.dll")]static extern uint midiInClose(nint handle);
 nint handle;readonly Callback? cb;volatile bool alive;readonly CoreMidi.Link? mac;
 public static (uint Id,string Name)[] Devices(){
  if(OperatingSystem.IsMacOS())return CoreMidi.Sources();if(!OperatingSystem.IsWindows())return [];
  var results=new List<(uint,string)>();for(uint i=0;i<midiInGetNumDevs();i++)if(midiInGetDevCaps(i,out var c,(uint)Marshal.SizeOf<Caps>())==0)results.Add((i,c.Name));
  return results.ToArray();
 }
 public MidiInput(uint device,Action<uint> message){
  if(OperatingSystem.IsMacOS()){var stream=new MidiStream();alive=true;mac=CoreMidi.Link.Listen(device,b=>stream.Push(b,m=>{if(alive)try{message(m);}catch{}}));return;}
  cb=(_,m,_,p1,_)=>{if(alive&&m==Data)try{message((uint)p1);}catch{}};
  uint rc=midiInOpen(out handle,device,cb,0,CallbackFunction);if(rc!=0)throw new IOException("MIDI open error "+rc);
  alive=true;rc=midiInStart(handle);if(rc!=0){Dispose();throw new IOException("MIDI start error "+rc);}
 }
 public void Dispose(){alive=false;if(OperatingSystem.IsMacOS())mac?.Dispose();if(handle!=0){midiInStop(handle);midiInReset(handle);midiInClose(handle);handle=0;}GC.KeepAlive(cb);}
}
public sealed record MtcTime(int Hours,int Minutes,int Seconds,int Frames,int RateCode,double FramesPerSecond){
 public double TotalSeconds=>RateCode==2?((Hours*3600+Minutes*60+Seconds)*30+Frames-2*((Hours*60+Minutes)-(Hours*60+Minutes)/10))/(30000d/1001):Hours*3600+Minutes*60+Seconds+Frames/FramesPerSecond;
}
// Assemble eight MIDI timecode quarter frames, rejecting incomplete or discontinuous sequences.
public sealed class MtcDecoder{
 readonly int[] nibbles=new int[8];int expected;
 public MtcTime? Push(byte status,byte data){
  if(status!=0xf1)return null;int kind=(data>>4)&7;
  if(kind!=expected){expected=0;if(kind!=0)return null;}
  nibbles[kind]=data&15;expected=kind+1;if(expected!=8)return null;expected=0;
  int f=nibbles[0]|((nibbles[1]&1)<<4),s=nibbles[2]|((nibbles[3]&3)<<4),m=nibbles[4]|((nibbles[5]&3)<<4),h=nibbles[6]|((nibbles[7]&1)<<4),r=(nibbles[7]>>1)&3;
  double fps=r switch{0=>24,1=>25,2=>29.97,_=>30};
  if(h>=24||m>=60||s>=60||f>=Math.Ceiling(fps)||(r==2&&m%10!=0&&s==0&&f<2))return null;
  return new(h,m,s,f,r,fps);
 }
}
