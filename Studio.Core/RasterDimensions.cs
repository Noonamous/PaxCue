using System.Buffers.Binary;
namespace Studio.Core;
internal static class RasterDimensions{
 // Read only image headers; no decoding, output creation or external calls.
 internal static (int W,int H)? Read(string file){
  try{using var fs=File.OpenRead(file);return ReadStream(fs);}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
 }
 internal static (int W,int H)? Read(byte[] data){using var src=new MemoryStream(data,false);return ReadStream(src);}
 static (int W,int H)? ReadStream(Stream fs){
  try{
   Span<byte> hdr=stackalloc byte[26];if(fs.Length<26)return null;fs.ReadExactly(hdr);
   if(hdr[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})&&hdr.Slice(12,4).SequenceEqual("IHDR"u8))
    return Valid(BinaryPrimitives.ReadInt32BigEndian(hdr[16..20]),BinaryPrimitives.ReadInt32BigEndian(hdr[20..24]));
   if(hdr[0]=='B'&&hdr[1]=='M'){
    int size=BinaryPrimitives.ReadInt32LittleEndian(hdr[14..18]);
    if(size==12)return Valid(BinaryPrimitives.ReadUInt16LittleEndian(hdr[18..20]),BinaryPrimitives.ReadUInt16LittleEndian(hdr[20..22]));
    if(size>=40){int h=BinaryPrimitives.ReadInt32LittleEndian(hdr[22..26]);return h==int.MinValue?null:Valid(BinaryPrimitives.ReadInt32LittleEndian(hdr[18..22]),Math.Abs(h));}
   }
   if(hdr[0]!=255||hdr[1]!=216)return null;
   fs.Position=2;Span<byte> b=stackalloc byte[5];
   for(int i=0;i<4096&&fs.Position<Math.Min(fs.Length,8_000_000);i++){
    int marker=fs.ReadByte();if(marker!=255)return null;
    do{marker=fs.ReadByte();}while(marker==255);
    if(marker is -1 or 217 or 218 or 0)return null;
    if(marker is 1 or >=208 and <=215)continue;
    fs.ReadExactly(b[..2]);int size=BinaryPrimitives.ReadUInt16BigEndian(b[..2]);
    if(size<2||fs.Position+size-2>fs.Length)return null;
    if(marker is 192 or 193 or 194 or 195 or 197 or 198 or 199 or 201 or 202 or 203 or 205 or 206 or 207){
     if(size<7)return null;fs.ReadExactly(b);
     return Valid(BinaryPrimitives.ReadUInt16BigEndian(b[3..5]),BinaryPrimitives.ReadUInt16BigEndian(b[1..3]));
    }
    fs.Position+=size-2;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return null;
 }
 static (int,int)? Valid(int w,int h)=>w is >0 and <=100000&&h is >0 and <=100000?(w,h):null;
 internal static (Element Frame,int CropX,int CropY) Place(Element e,(int W,int H) source){
  if(e.Crop!=null||e.ScaleMode=="Stretch")return(e,0,0);
  double scale=e.ScaleMode=="Fill"?Math.Max(e.W/source.W,e.H/source.H):Math.Min(e.W/source.W,e.H/source.H);
  double w=source.W*scale,h=source.H*scale;
  if(e.ScaleMode=="Fit")return(e with{X=e.X+(e.W-w)/2,Y=e.Y+(e.H-h)/2,W=w,H=h},0,0);
  return(e,(int)Math.Clamp(Math.Round((w-e.W)/w*50000),0,49999),(int)Math.Clamp(Math.Round((h-e.H)/h*50000),0,49999));
 }
}
