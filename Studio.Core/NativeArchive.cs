using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
namespace Studio.Core;
/// <summary>Reads .proBundle and .proPlaylist archives. Some are written with a wrong ZIP64 directory offset, which the standard reader refuses, so the directory is then located by its own signatures.</summary>
public sealed class NativeArchive:IDisposable{
 public sealed record Item(string Name,long Length);
 sealed record Raw(long Local,long Packed,int Method);
 readonly ZipArchive? zip;readonly FileStream? file;readonly Dictionary<Item,ZipArchiveEntry> entries=[];readonly Dictionary<Item,Raw> raws=[];
 public IReadOnlyList<Item> Items{get;}
 public bool Repaired=>zip==null;
 public NativeArchive(string path){
  ZipArchive? opened=null;
  try{opened=ZipFile.OpenRead(path);if(opened.Entries.Count>10000)throw new IOException("Too many files in this archive.");foreach(var e in opened.Entries)entries[new(e.FullName,e.Length)]=e;zip=opened;Items=entries.Keys.ToArray();}
  catch(InvalidDataException){opened?.Dispose();entries.Clear();file=File.OpenRead(path);try{Items=Directory(file);}catch{file.Dispose();throw;}}
  catch{opened?.Dispose();throw;}
 }
 static InvalidDataException Broken()=>new("This archive is damaged or is not a ProPresenter export.");
 static byte[] At(FileStream f,long position,int count){if(position<0||count<0||position+count>f.Length)throw Broken();var b=new byte[count];f.Position=position;f.ReadExactly(b);return b;}
 Item[] Directory(FileStream f){
  int tail=(int)Math.Min(f.Length,70000);var end=At(f,f.Length-tail,tail);long directoryEnd=-1,size=0,offset=0,count=0;
  for(int i=end.Length-56;i>=0&&directoryEnd<0;i--)if(U32(end,i)==0x06064b50){directoryEnd=f.Length-tail+i;count=(long)U64(end,i+32);size=(long)U64(end,i+40);offset=(long)U64(end,i+48);}
  for(int i=end.Length-22;i>=0&&directoryEnd<0;i--)if(U32(end,i)==0x06054b50){directoryEnd=f.Length-tail+i;count=U16(end,i+10);size=U32(end,i+12);offset=U32(end,i+16);}
  if(directoryEnd<0||count is <1 or >10000)throw Broken();
  foreach(var start in new[]{offset,directoryEnd-size,directoryEnd-size+98,directoryEnd-size-98,offset+98,offset-98}.Distinct())if(Parse(f,start,directoryEnd,(int)count) is Item[] found)return found;
  throw Broken();
 }
 Item[]? Parse(FileStream f,long start,long end,int count){
  if(start<0||start>=end||end-start>50_000_000)return null;var b=At(f,start,(int)(end-start));int p=0;raws.Clear();var found=new List<Item>();
  for(int n=0;n<count;n++){
   if(p+46>b.Length||U32(b,p)!=0x02014b50)return null;int method=U16(b,p+10),name=U16(b,p+28),extra=U16(b,p+30),note=U16(b,p+32);if(p+46+name+extra+note>b.Length)return null;
   long packed=U32(b,p+20),length=U32(b,p+24),local=U32(b,p+42);
   for(int x=p+46+name,stop=x+extra;x+4<=stop;){int id=U16(b,x),len=U16(b,x+2),v=x+4,limit=Math.Min(stop,v+len);if(id==1){long next(long was){if(was!=uint.MaxValue)return was;if(v+8>limit)throw Broken();var r=(long)U64(b,v);v+=8;return r;}length=next(length);packed=next(packed);local=next(local);}x+=4+len;}
   if((U16(b,p+8)&1)!=0||method is not (0 or 8)||packed<0||length<0||local<0||local>=start||method==0&&packed!=length)throw Broken();
   var item=new Item(Encoding.UTF8.GetString(b,p+46,name),length);if(!raws.TryAdd(item,new(local,packed,method)))throw new InvalidDataException("Duplicate file names in this archive.");found.Add(item);p+=46+name+extra+note;
  }
  return p==b.Length?found.ToArray():null;
 }
 static ushort U16(byte[] b,int i)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(i));static uint U32(byte[] b,int i)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i));static ulong U64(byte[] b,int i)=>BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(i));
 /// <summary>Copies exactly the declared number of bytes, so a file that unpacks to more than it claims is refused.</summary>
 public void Copy(Item item,Stream destination){
  using var source=Open(item);var buffer=new byte[1<<16];long left=item.Length;
  while(left>0){int n=source.Read(buffer,0,(int)Math.Min(left,buffer.Length));if(n==0)throw Broken();destination.Write(buffer,0,n);left-=n;}
  if(source.ReadByte()!=-1)throw new InvalidDataException("A file in this archive is larger than it says.");
 }
 public byte[] Read(Item item,int limit){if(item.Length<1||item.Length>limit)throw new InvalidDataException("A document in this archive is empty or too large.");using var m=new MemoryStream((int)item.Length);Copy(item,m);return m.ToArray();}
 Stream Open(Item item){
  if(zip!=null)return entries[item].Open();var r=raws[item];var head=At(file!,r.Local,30);if(U32(head,0)!=0x04034b50)throw Broken();
  long at=r.Local+30+U16(head,26)+U16(head,28);if(at+r.Packed>file!.Length)throw Broken();var part=new Part(file,at,r.Packed);return r.Method==0?part:new DeflateStream(part,CompressionMode.Decompress);
 }
 sealed class Part(FileStream f,long at,long length):Stream{
  long pos;public override int Read(byte[] b,int o,int n){n=(int)Math.Min(n,length-pos);if(n<=0)return 0;f.Position=at+pos;n=f.Read(b,o,n);pos+=n;return n;}
  public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;public override long Length=>length;public override long Position{get=>pos;set=>throw new NotSupportedException();}
  public override void Flush(){}public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int n)=>throw new NotSupportedException();
 }
 public void Dispose(){zip?.Dispose();file?.Dispose();}
}
