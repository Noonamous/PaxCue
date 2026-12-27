using System.Text;
namespace Studio.Core;
// Streaming-only AVI interleave for raw bottom-up BGR24 and signed little-
// endian 48 kHz stereo PCM. Unknown RIFF/movi lengths for a nonseekable pipe,
// no fake final index. All packets have exactly one frame's worth of audio.
public sealed class LiveAviMux:IDisposable{
 readonly BinaryWriter output;readonly int videoBytes,audioBytes;
 public LiveAviMux(Stream stream,int width,int height,int fps){
  if(width<16||height<16||width>1920||height>1080||width%4!=0||fps is <1 or >60||48000%fps!=0)throw new ArgumentOutOfRangeException();
  videoBytes=checked(width*height*3);audioBytes=48000/fps*4;
  output=new BinaryWriter(stream,Encoding.ASCII,true);
  using var header=new MemoryStream();using var w=new BinaryWriter(header,Encoding.ASCII,true);
  void code(string s)=>w.Write(Encoding.ASCII.GetBytes(s));
  long list(string s){code("LIST");long p=header.Position;w.Write(0u);code(s);return p;}
  void finish(long p){long save=header.Position;header.Position=p;w.Write((uint)(save-p-4));header.Position=save;}
  code("RIFF");w.Write(uint.MaxValue);code("AVI ");long hdrl=list("hdrl");
  code("avih");w.Write(56u);w.Write((uint)(1_000_000/fps));w.Write((uint)(videoBytes*fps+192000));w.Write(0u);w.Write(0x100u);w.Write(0u);w.Write(0u);w.Write(2u);w.Write((uint)videoBytes);w.Write((uint)width);w.Write((uint)height);for(int i=0;i<4;i++)w.Write(0u);
  long video=list("strl");code("strh");w.Write(56u);code("vids");code("DIB ");w.Write(0u);w.Write((ushort)0);w.Write((ushort)0);w.Write(0u);w.Write(1u);w.Write((uint)fps);w.Write(0u);w.Write(0u);w.Write((uint)videoBytes);w.Write(uint.MaxValue);w.Write(0u);w.Write((short)0);w.Write((short)0);w.Write((short)width);w.Write((short)height);
  code("strf");w.Write(40u);w.Write(40u);w.Write(width);w.Write(height);w.Write((ushort)1);w.Write((ushort)24);w.Write(0u);w.Write((uint)videoBytes);for(int i=0;i<4;i++)w.Write(0u);finish(video);
  long audio=list("strl");code("strh");w.Write(56u);code("auds");w.Write(0u);w.Write(0u);w.Write((ushort)0);w.Write((ushort)0);w.Write(0u);w.Write(4u);w.Write(192000u);w.Write(0u);w.Write(0u);w.Write((uint)audioBytes);w.Write(uint.MaxValue);w.Write(4u);for(int i=0;i<4;i++)w.Write((short)0);
  code("strf");w.Write(16u);w.Write((ushort)1);w.Write((ushort)2);w.Write(48000u);w.Write(192000u);w.Write((ushort)4);w.Write((ushort)16);finish(audio);finish(hdrl);
  code("LIST");w.Write(uint.MaxValue);code("movi");w.Flush();output.Write(header.ToArray());output.Flush();
 }
 public void Write(byte[] video,byte[] audio){
  if(video.Length!=videoBytes||audio.Length!=audioBytes)throw new InvalidDataException("Invalid stream video/PCM packet size");
  output.Write(Encoding.ASCII.GetBytes("00db"));output.Write((uint)video.Length);output.Write(video);
  if((video.Length&1)!=0)output.Write((byte)0);
  output.Write(Encoding.ASCII.GetBytes("01wb"));output.Write((uint)audio.Length);output.Write(audio);
  if((audio.Length&1)!=0)output.Write((byte)0);
  output.Flush();
 }
 public void Dispose()=>output.Dispose();
}
