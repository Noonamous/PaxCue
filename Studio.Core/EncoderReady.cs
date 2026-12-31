using System.Buffers.Binary;
using System.Text;
namespace Studio.Core;

/// <summary>
/// How the recorder's helper (MediaEncoder: Worker/ on Windows, Mac/Helpers/ on a Mac) says that it can take pictures. Version 2.
/// Both helpers and both desks compile this one file, so there is no second description of it.
/// <para>The desk adds one last argument, "--ready=2:" and 32 lower-case hexadecimal digits, new for each recording. Without it the helper says nothing, as before.
/// A helper that does not know the version refuses the arguments with exit code 2.</para>
/// <para>The helper answers once on standard output, and only after the file is open and the encoder has accepted the picture and sound formats: "STENC01" and a zero,
/// width, height, pictures a second and sound (0 or 1) as 32-bit little-endian numbers, then the same 32 digits. Nothing else goes to standard output.
/// It says nothing about any picture, about the finished file, or about how fast the encoder will be.</para>
/// <para>Version 2 differs in one thing only: both sides count up to LongestSeconds. A helper of version 1 gives up after one hour without closing the file, so it must refuse at the start.</para>
/// </summary>
internal static class EncoderReady{
 internal const string Option="--ready=2:";
 /// <summary>The longest recording. LongRecordingChecks makes one of this length with the real helper.</summary>
 internal const int LongestSeconds=4*3600;
 /// <summary>So many pictures at most. For the desk, which says when that is reached, and for the helper, which refuses one more.</summary>
 internal static int Pictures(int fps,int seconds=LongestSeconds)=>checked(fps*seconds);
 /// <summary>What the encoder aims at in bits a second, and about the most it takes. Still slides take far less.</summary>
 internal static int VideoBits(int width)=>width>=1920?12_000_000:width>=1280?7_000_000:3_000_000;
 /// <summary>Sound in the file, in bytes a second.</summary>
 internal const int SoundBytes=16_000;
 internal const int Size=8+4*4+32;
 internal static string NewToken()=>Guid.NewGuid().ToString("N");
 internal static bool TryToken(string argument,out string? token){
  token=argument.StartsWith(Option,StringComparison.Ordinal)?argument[Option.Length..]:null;
  if(token is {Length:32}&&token.All(c=>c is >='0' and <='9' or >='a' and <='f'))return true;
  token=null;return false;
 }
 internal static byte[] Message(string token,int width,int height,int fps,bool sound){
  var said=new byte[Size];"STENC01\0"u8.CopyTo(said);
  int at=8;foreach(int n in new[]{width,height,fps,sound?1:0}){BinaryPrimitives.WriteInt32LittleEndian(said.AsSpan(at),n);at+=4;}
  if(Encoding.ASCII.GetBytes(token,said.AsSpan(at))!=32)throw new ArgumentException("Unexpected token",nameof(token));
  return said;
 }
 internal static void Say(Stream output,string token,int width,int height,int fps,bool sound){output.Write(Message(token,width,height,fps,sound));output.Flush();}
}
