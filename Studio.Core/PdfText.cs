using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
namespace Studio.Core;
/// <summary>A piece of text on a page. Spots holds where each character starts, plus where the last one ends.</summary>
public sealed record PdfPiece(string Text,double X,double Y,double W,double H,double[] Spots);
public sealed record PdfPage(double Width,double Height,PdfPiece[] Pieces,bool Picture);
// Reads the text and its exact position out of a PDF, from the published file format. It opens nothing else: no
// scripts, links, forms or attachments. Damaged files are rebuilt when their objects can still be found.
public sealed class PdfText{
 public const int MaxBytes=32*1024*1024,MaxPages=100;const int MaxDepth=60,MaxInflated=160*1024*1024;
 sealed record Name(string Text);sealed record Ref(int Id,int Gen);sealed record Op(string Text);sealed record Data(byte[] Bytes);
 sealed class Dict:Dictionary<string,object?>{public int At=-1;public int Id,Gen;public byte[]? Body;}
 sealed class Damaged(string why):Exception(why);
 readonly byte[] file;readonly Dictionary<int,(long At,int Inside,int Gen)> table=[];readonly Dictionary<int,object?> known=[];readonly Dictionary<int,object?[]> packs=[];readonly Dictionary<object,Font> fonts=new(ReferenceEqualityComparer.Instance);Dict trailer=[];byte[]? secret;bool aes,newest,plainStreams,plainStrings;long inflated;int steps;
 PdfText(byte[] b)=>file=b;
 public static PdfPage[] Read(string path){var info=new FileInfo(path);if(info.Length>MaxBytes)throw new InvalidDataException("This PDF is larger than 32 MB. Split it into smaller files.");return Read(File.ReadAllBytes(path));}
 public static PdfPage[] Read(byte[] bytes){
  if(bytes.Length>MaxBytes)throw new InvalidDataException("This PDF is larger than 32 MB. Split it into smaller files.");
  if(Find(bytes,"%PDF-"u8,0,Math.Min(bytes.Length,1024))<0)throw new InvalidDataException("This is not a PDF. Choose a PDF chart with selectable text.");
  try{var p=new PdfText(bytes);p.Open();return p.Pages();}
  catch(Exception e) when(e is Damaged or IndexOutOfRangeException or ArgumentException or InvalidCastException or KeyNotFoundException or OverflowException or FormatException or CryptographicException or NullReferenceException){throw new InvalidDataException("This PDF cannot be read. It may be damaged. Export a fresh copy.");}
 }
 static int Find(byte[] b,ReadOnlySpan<byte> what,int from,int to){int i=b.AsSpan(from,to-from).IndexOf(what);return i<0?-1:from+i;}
 // ---- Objects ----
 static bool White(int c)=>c is 0 or 9 or 10 or 12 or 13 or 32;
 static bool Mark(int c)=>c is '(' or ')' or '<' or '>' or '[' or ']' or '{' or '}' or '/' or '%';
 sealed class Reader(byte[] b,int at,int end){
  public int At=at;public readonly byte[] B=b;public readonly int End=Math.Min(end,b.Length);
  public void Space(){while(At<End){if(White(B[At]))At++;else if(B[At]=='%'){while(At<End&&B[At] is not(10 or 13))At++;}else break;}}
  static int Hex(int c)=>c is >='0' and <='9'?c-'0':c is >='a' and <='f'?c-'a'+10:c is >='A' and <='F'?c-'A'+10:-1;
  /// <summary>The next value, or an Op for a bare word. Null at the end is told apart by At reaching End.</summary>
  public object? Next(int depth=0){
   if(depth>MaxDepth)throw new Damaged("nested too deeply");Space();if(At>=End)return new Op("");int c=B[At];
   if(c=='/'){At++;var n=new StringBuilder();while(At<End&&!White(B[At])&&!Mark(B[At])){if(B[At]=='#'&&At+2<End&&Hex(B[At+1])>=0&&Hex(B[At+2])>=0){n.Append((char)(Hex(B[At+1])*16+Hex(B[At+2])));At+=3;}else n.Append((char)B[At++]);}return new Name(n.ToString());}
   if(c=='('){
    At++;var s=new MemoryStream();int open=1;
    while(At<End){int x=B[At++];if(x=='('){open++;}else if(x==')'){if(--open==0)break;}else if(x=='\\'&&At<End){x=B[At++];if(x is >='0' and <='7'){int v=x-'0';for(int k=0;k<2&&At<End&&B[At] is >=(byte)'0' and <=(byte)'7';k++)v=v*8+B[At++]-'0';s.WriteByte((byte)v);continue;}if(x==13){if(At<End&&B[At]==10)At++;continue;}if(x==10)continue;x=x switch{'n'=>10,'r'=>13,'t'=>9,'b'=>8,'f'=>12,_=>x};}s.WriteByte((byte)x);}
    return new Data(s.ToArray());
   }
   if(c=='<'&&At+1<End&&B[At+1]=='<'){At+=2;var d=new Dict();while(true){Space();if(At>=End)return d;if(B[At]=='>'){At+=At+1<End&&B[At+1]=='>'?2:1;return d;}var k=Next(depth+1);if(k is not Name n){if(k is Op{Text:""}||k is Op{Text:"endobj" or "stream"})return d;continue;}Space();if(At<End&&B[At]=='>'){d[n.Text]=null;continue;}d[n.Text]=Value(depth+1);}}
   if(c=='<'){At++;var s=new MemoryStream();int half=-1;while(At<End&&B[At]!='>'){int h=Hex(B[At++]);if(h<0)continue;if(half<0)half=h;else{s.WriteByte((byte)(half*16+h));half=-1;}}At++;if(half>=0)s.WriteByte((byte)(half*16));return new Data(s.ToArray());}
   if(c=='['){At++;var a=new List<object?>();while(true){Space();if(At>=End)return a.ToArray();if(B[At]==']'){At++;return a.ToArray();}var v=Value(depth+1);if(v is Op{Text:"" or "endobj"})return a.ToArray();a.Add(v);if(a.Count>400_000)throw new Damaged("long list");}}
   if(c is ')' or ']' or '>' or '{' or '}'){At++;return new Op(((char)c).ToString());}
   int from=At;while(At<End&&!White(B[At])&&!Mark(B[At]))At++;var w=Encoding.Latin1.GetString(B,from,At-from);
   if(c is >='0' and <='9' or '-' or '+' or '.'){if(double.TryParse(w,NumberStyles.Float&~NumberStyles.AllowExponent,CultureInfo.InvariantCulture,out var v))return v;int dash=w.LastIndexOf('-');if(dash>0&&double.TryParse(w[..dash].Trim('-'),NumberStyles.Float,CultureInfo.InvariantCulture,out v))return c=='-'?-v:v;return 0d;}
   return w switch{"true"=>true,"false"=>false,"null"=>null,_=>new Op(w)};
  }
  /// <summary>A value that may be a reference such as 12 0 R.</summary>
  public object? Value(int depth=0){
   var v=Next(depth);if(v is not double n||n<0||n!=Math.Floor(n)||n>int.MaxValue)return v;int back=At;Space();if(At>=End||B[At] is <(byte)'0' or >(byte)'9'){At=back;return v;}
   if(Next(depth) is double g&&g>=0&&g==Math.Floor(g)&&g<=65535){Space();if(At<End&&B[At]=='R'&&(At+1>=End||White(B[At+1])||Mark(B[At+1]))){At++;return new Ref((int)n,(int)g);}}At=back;return v;
  }
 }
 object? Get(object? v){for(int i=0;v is Ref r;i++){if(i>30)return null;v=Load(r.Id);}return v;}
 object? Get(Dict? d,string k)=>d!=null&&d.TryGetValue(k,out var v)?Get(v):null;
 double Num(object? v,double other=0)=>Get(v) is double d?d:other;
 Dict? Map(object? v)=>Get(v) as Dict;object?[] List(object? v)=>Get(v) as object?[]??[];string Text(object? v)=>Get(v) is Name n?n.Text:"";
 object? Load(int id){
  if(known.TryGetValue(id,out var had))return had;known[id]=null;if(!table.TryGetValue(id,out var x))return null;if(++steps>400_000)throw new Damaged("too many objects");
  object? made=null;
  if(x.Inside>=0){if(!packs.TryGetValue((int)x.At,out var pack))packs[(int)x.At]=pack=Unpack((int)x.At);foreach(var p in pack)if(p is (int n,object v)&&n==id){made=v==(object)DBNull.Value?null:v;break;}}
  else made=ObjectAt((int)x.At,id);
  return known[id]=made;
 }
 object? ObjectAt(int at,int id){
  if(at<0||at>=file.Length)return null;var r=new Reader(file,at,file.Length);if(r.Next() is not double n||r.Next() is not double g||r.Next() is not Op{Text:"obj"})throw new Damaged("object");if(id>=0&&(int)n!=id)throw new Damaged("object number");
  var v=r.Value();if(v is Dict d){r.Space();if(r.At+6<=file.Length&&file.AsSpan(r.At,6).SequenceEqual("stream"u8)){int s=r.At+6;if(s<file.Length&&file[s]==13)s++;if(s<file.Length&&file[s]==10)s++;d.At=s;}d.Id=(int)n;d.Gen=(int)g;}
  return secret==null?v:Unlock(v,(int)n,(int)g,0);
 }
 object?[] Unpack(int id){
  if(Load(id) is not Dict d||d.At<0)return [];var b=Body(d);int count=(int)Num(Get(d,"N")),first=(int)Num(Get(d,"First"));if(count is <0 or >200_000)throw new Damaged("object stream");var head=new Reader(b,0,first);var made=new List<object?>();
  var at=new List<(int,int)>();for(int i=0;i<count;i++)if(head.Next() is double n&&head.Next() is double o)at.Add(((int)n,(int)o));
  foreach(var (n,o) in at)made.Add((n,new Reader(b,first+o,b.Length).Value()??DBNull.Value));return made.ToArray();
 }
 void Open(){
  bool fine=false;try{int tail=Math.Max(0,file.Length-2048);int s=file.AsSpan(tail).LastIndexOf("startxref"u8);if(s>=0&&new Reader(file,tail+s+9,file.Length).Next() is double at){Sections((int)at);Unscramble();fine=Map(trailer.GetValueOrDefault("Root"))!=null&&Map(Get(Map(trailer["Root"]),"Pages"))!=null;}}
  catch(Exception e) when(e is not InvalidDataException){}
  if(!fine){secret=null;Rebuild();}
 }
 void Unscramble(){if(Map(trailer.GetValueOrDefault("Encrypt")) is Dict d)Key(d);}
 void Sections(int at){
  var done=new HashSet<int>();var todo=new Queue<int>();todo.Enqueue(at);
  while(todo.TryDequeue(out at)){
   if(!done.Add(at)||done.Count>500)continue;var r=new Reader(file,at,file.Length);r.Space();Dict head;
   if(r.At+4<=file.Length&&file.AsSpan(r.At,4).SequenceEqual("xref"u8)){
    r.At+=4;
    while(true){var v=r.Next();if(v is Op{Text:"trailer"})break;if(v is not double first||r.Next() is not double count)throw new Damaged("xref");for(int i=0;i<count;i++){if(r.Next() is not double o||r.Next() is not double g||r.Next() is not Op kind)throw new Damaged("xref row");if(kind.Text=="n")table.TryAdd((int)first+i,((long)o,-1,(int)g));}}
    head=r.Value() as Dict??throw new Damaged("trailer");if(head.GetValueOrDefault("XRefStm") is double x)todo.Enqueue((int)x);
   }else{
    head=ObjectAt(at,-1) as Dict??throw new Damaged("xref stream");if(head.At<0)throw new Damaged("xref stream");var b=Body(head,false);var w=List(head.GetValueOrDefault("W")).Select(x=>(int)Num(x)).ToArray();if(w.Length<3||w.Any(x=>x is <0 or >8))throw new Damaged("widths");
    var index=List(head.GetValueOrDefault("Index")).Select(x=>(int)Num(x)).ToArray();if(index.Length==0)index=[0,(int)Num(head.GetValueOrDefault("Size"))];int p=0;long field(int n,long other){if(n==0)return other;long v=0;for(int i=0;i<n;i++)v=v<<8|b[p++];return v;}
    for(int k=0;k+1<index.Length;k+=2)for(int i=0;i<index[k+1]&&p+w[0]+w[1]+w[2]<=b.Length;i++){long type=field(w[0],1),one=field(w[1],0),two=field(w[2],0);if(type==1)table.TryAdd(index[k]+i,(one,-1,(int)two));else if(type==2)table.TryAdd(index[k]+i,(one,(int)two,0));}
   }
   foreach(var (k,v) in head)trailer.TryAdd(k,v);if(head.GetValueOrDefault("Prev") is double prev)todo.Enqueue((int)prev);
  }
 }
 // Finds every object by looking for it, the way readers recover a file whose index is wrong.
 void Rebuild(){
  table.Clear();known.Clear();packs.Clear();trailer=[];var streams=new List<int>();
  for(int i=0;i+3<file.Length;i++){
   if(file[i]=='o'&&file[i+1]=='b'&&file[i+2]=='j'&&(i==0||file[i-1]!='d')){int p=i-1;while(p>=0&&White(file[p]))p--;int g=p;while(p>=0&&file[p] is >=(byte)'0' and <=(byte)'9')p--;if(p==g)continue;while(p>=0&&White(file[p]))p--;int n=p;while(p>=0&&file[p] is >=(byte)'0' and <=(byte)'9')p--;if(p==n||n-p>9)continue;int id=int.Parse(Encoding.ASCII.GetString(file,p+1,n-p),CultureInfo.InvariantCulture);table[id]=(p+1,-1,0);streams.Add(id);}
   else if(file[i]=='t'&&i+7<file.Length&&file.AsSpan(i,7).SequenceEqual("trailer"u8)){try{if(new Reader(file,i+7,file.Length).Value() is Dict t)foreach(var (k,v) in t)trailer[k]=v;}catch(Damaged){}}
  }
  if(table.Count==0)throw new Damaged("no objects");
  Unscramble();foreach(var id in streams.Distinct().ToArray()){
   Dict? d;try{d=Load(id) as Dict;}catch(Damaged){continue;}if(d==null)continue;
   if(Text(d.GetValueOrDefault("Type"))=="XRef")foreach(var (k,v) in d)trailer.TryAdd(k,v);else if(Text(d.GetValueOrDefault("Type"))=="Catalog"&&!trailer.ContainsKey("Root"))trailer["Root"]=new Ref(id,0);
  }
  if(secret==null)Unscramble();foreach(var id in streams)if(known.GetValueOrDefault(id) is Dict d&&Text(d.GetValueOrDefault("Type"))=="ObjStm")try{foreach(var x in packs[id]=Unpack(id))if(x is (int n,object v)){table.TryAdd(n,(id,0,0));if(v is Dict c&&Text(c.GetValueOrDefault("Type"))=="Catalog")trailer.TryAdd("Root",new Ref(n,0));}}catch(Damaged){}
  if(Map(trailer.GetValueOrDefault("Root"))==null)throw new Damaged("no catalog");
 }
 // ---- Streams ----
 byte[] Body(Dict d,bool unlock=true){
  if(d.Body!=null)return d.Body;if(d.At<0)return [];int size=(int)Num(d.GetValueOrDefault("Length"),-1);
  bool ends(int at){if(at<0||at>file.Length)return false;while(at<file.Length&&White(file[at]))at++;return at+9<=file.Length&&file.AsSpan(at,9).SequenceEqual("endstream"u8);}
  if(size<0||!ends(d.At+size)){int e=Find(file,"endstream"u8,d.At,file.Length);size=(e<0?file.Length:e)-d.At;while(size>0&&file[d.At+size-1] is 10 or 13){size--;if(size>0&&file[d.At+size]==10&&file[d.At+size-1]==13)size--;break;}}
  var b=file.AsSpan(d.At,size).ToArray();if(unlock&&secret!=null&&!plainStreams&&Text(d.GetValueOrDefault("Type"))!="XRef")b=Unlock(b,d.Id,d.Gen);
  var names=Get(d.GetValueOrDefault("Filter")) is Name one?[one.Text]:List(d.GetValueOrDefault("Filter")).Select(Text).ToArray();var options=Get(d.GetValueOrDefault("DecodeParms")??d.GetValueOrDefault("DP"));var each=options is Dict single?[single]:(options as object?[]??[]).Select(Map).ToArray();
  for(int i=0;i<names.Length;i++){b=names[i] switch{"FlateDecode" or "Fl"=>Predict(Inflate(b),each.ElementAtOrDefault(i)),"LZWDecode" or "LZW"=>Predict(Lzw(b,Num(Get(each.ElementAtOrDefault(i),"EarlyChange"),1)!=0),each.ElementAtOrDefault(i)),"ASCIIHexDecode" or "AHx"=>new Reader([(byte)'<',..b,(byte)'>'],0,b.Length+2).Next() is Data h?h.Bytes:[],"ASCII85Decode" or "A85"=>Ascii85(b),"RunLengthDecode" or "RL"=>Runs(b),"Crypt"=>b,_=>throw new Damaged("filter")};if((inflated+=b.Length)>MaxInflated)throw new InvalidDataException("This PDF unpacks to more than 160 MB. Split it into smaller files.");}
  return d.Body=b;
 }
 byte[] Inflate(byte[] b){
  foreach(int skip in new[]{2,0}){
   if(b.Length<=skip)continue;var made=new MemoryStream();try{using var z=new DeflateStream(new MemoryStream(b,skip,b.Length-skip),CompressionMode.Decompress);var buffer=new byte[65536];for(int n;(n=z.Read(buffer))>0;){made.Write(buffer,0,n);if(made.Length+inflated>MaxInflated)throw new InvalidDataException("This PDF unpacks to more than 160 MB. Split it into smaller files.");}return made.ToArray();}catch(InvalidDataException) when(made.Length+inflated<=MaxInflated){if(made.Length>0)return made.ToArray();}
  }
  return [];
 }
 byte[] Predict(byte[] b,Dict? o){
  int kind=(int)Num(Get(o,"Predictor"),1);if(kind<2)return b;int colors=Math.Clamp((int)Num(Get(o,"Colors"),1),1,32),bits=Math.Clamp((int)Num(Get(o,"BitsPerComponent"),8),1,16),columns=Math.Clamp((int)Num(Get(o,"Columns"),1),1,1_000_000),unit=Math.Max(1,colors*bits/8),row=(colors*bits*columns+7)/8;
  if(kind==2){if(bits==8)for(int y=0;y+row<=b.Length;y+=row)for(int x=unit;x<row;x++)b[y+x]+=b[y+x-unit];return b;}
  var made=new byte[(b.Length+row)/(row+1)*row];int rows=made.Length/row;
  for(int y=0;y<rows;y++){int from=y*(row+1),to=y*row;int f=b[from];for(int x=0;x<row&&from+1+x<b.Length;x++){int a=x>=unit?made[to+x-unit]:0,u=y>0?made[to-row+x]:0,c=x>=unit&&y>0?made[to-row+x-unit]:0;int p=a+u-c,pa=Math.Abs(p-a),pu=Math.Abs(p-u),pc=Math.Abs(p-c);made[to+x]=(byte)(b[from+1+x]+(f switch{1=>a,2=>u,3=>(a+u)/2,4=>pa<=pu&&pa<=pc?a:pu<=pc?u:c,_=>0}));}}
  return made;
 }
 static byte[] Lzw(byte[] b,bool early){
  var made=new MemoryStream();var words=new List<byte[]>();void reset(){words.Clear();for(int i=0;i<258;i++)words.Add(i<256?[(byte)i]:[]);}reset();int bits=9,have=0,held=0;byte[]? was=null;
  foreach(var x in b){held=held<<8|x;have+=8;if(have<bits)continue;int code=held>>(have-bits)&((1<<bits)-1);have-=bits;held&=(1<<have)-1;if(code==257)break;if(code==256){reset();bits=9;was=null;continue;}
   byte[] now;if(code<words.Count)now=words[code];else if(was!=null)now=[..was,was[0]];else break;made.Write(now);if(made.Length>MaxInflated)break;if(was!=null&&words.Count<4096)words.Add([..was,now[0]]);was=now;int n=words.Count+(early?1:0);bits=n>=2048?12:n>=1024?11:n>=512?10:9;}
  return made.ToArray();
 }
 static byte[] Ascii85(byte[] b){
  var made=new MemoryStream();long v=0;int n=0;foreach(var c in b){if(White(c))continue;if(c=='~')break;if(c=='z'&&n==0){made.Write([0,0,0,0]);continue;}if(c is <33 or >117)continue;v=v*85+c-33;if(++n==5){for(int i=3;i>=0;i--)made.WriteByte((byte)(v>>(i*8)));v=0;n=0;}}
  if(n>1){for(int i=n;i<5;i++)v=v*85+84;for(int i=3;i>4-n;i--)made.WriteByte((byte)(v>>(i*8)));}return made.ToArray();
 }
 static byte[] Runs(byte[] b){var made=new MemoryStream();for(int i=0;i<b.Length;){int n=b[i++];if(n==128)break;if(n<128){int k=Math.Min(n+1,b.Length-i);made.Write(b,i,k);i+=k;}else if(i<b.Length){for(int k=0;k<257-n;k++)made.WriteByte(b[i]);i++;}}return made.ToArray();}
 // ---- Files that open without a password but are still scrambled ----
 static readonly byte[] Pad=[0x28,0xBF,0x4E,0x5E,0x4E,0x75,0x8A,0x41,0x64,0x00,0x4E,0x56,0xFF,0xFA,0x01,0x08,0x2E,0x2E,0x00,0xB6,0xD0,0x68,0x3E,0x80,0x2F,0x0C,0xA9,0xFE,0x64,0x53,0x69,0x7A];
 void Key(Dict d){
  var locked=new InvalidDataException("This PDF needs a password. Save an unlocked copy and try again.");if(Text(d.GetValueOrDefault("Filter"))!="Standard")throw locked;
  int v=(int)Num(d.GetValueOrDefault("V")),r=(int)Num(d.GetValueOrDefault("R")),size=(int)Num(d.GetValueOrDefault("Length"),40)/8;byte[] raw(string k)=>Get(d.GetValueOrDefault(k)) is Data s?s.Bytes:[];var o=raw("O");var u=raw("U");
  if(v>=4){string method(string use){var n=Text(d.GetValueOrDefault(use));if(n is "" or "Identity")return "None";var f=Map(Get(Map(d.GetValueOrDefault("CF")),n));return Text(f?.GetValueOrDefault("CFM"));}var streams=method("StmF");var strings=method("StrF");plainStreams=streams=="None";plainStrings=strings=="None";aes=(plainStreams?strings:streams).StartsWith("AESV");size=v==4?16:32;}else if(v==1)size=5;
  if(r>=5){
   if(u.Length<48||raw("UE").Length<32)throw locked;byte[] hash(byte[] salt)=>r==5?SHA256.HashData(salt):Hash6(salt);if(!hash(u[32..40]).SequenceEqual(u[..32]))throw locked;using var c=Aes.Create();c.Key=hash(u[40..48]);secret=c.DecryptCbc(raw("UE")[..32],new byte[16],PaddingMode.None);newest=true;
  }else{
   if(o.Length<32||u.Length<16||size is <5 or >16)throw locked;var id=List(trailer.GetValueOrDefault("ID")).FirstOrDefault() is object first&&Get(first) is Data s0?s0.Bytes:[];int permissions=unchecked((int)(long)Num(d.GetValueOrDefault("P")));var b=new List<byte>();b.AddRange(Pad);b.AddRange(o[..32]);b.AddRange(BitConverter.GetBytes(permissions));b.AddRange(id);if(r>=4&&Get(d.GetValueOrDefault("EncryptMetadata")) is false)b.AddRange([255,255,255,255]);
   var k=MD5.HashData(b.ToArray());if(r>=3)for(int i=0;i<50;i++)k=MD5.HashData(k[..size]);k=k[..size];byte[] check;if(r==2)check=Rc4(k,Pad);else{check=Rc4(k,MD5.HashData([..Pad,..id]));for(int i=1;i<20;i++)check=Rc4(k.Select(x=>(byte)(x^i)).ToArray(),check);}
   if(!check.AsSpan(0,16).SequenceEqual(u.AsSpan(0,16)))throw locked;secret=k;
  }
  // Anything read before the key was known has to be read again. The lock itself is never scrambled.
  var keep=trailer.GetValueOrDefault("Encrypt") is Ref e?e.Id:-1;known.Clear();packs.Clear();if(keep>=0)known[keep]=d;
 }
 static byte[] Hash6(byte[] salt){
  var k=SHA256.HashData(salt);for(int i=0;;i++){var one=k;var block=new byte[one.Length*64];for(int n=0;n<64;n++)one.CopyTo(block,n*one.Length);using var c=Aes.Create();c.Key=k[..16];var e=c.EncryptCbc(block,k[16..32],PaddingMode.None);int mod=0;for(int n=0;n<16;n++)mod=(mod+e[n])%3;k=mod==0?SHA256.HashData(e):mod==1?SHA384.HashData(e):SHA512.HashData(e);if(i>=63&&e[^1]<=i-31)break;}
  return k[..32];
 }
 static byte[] Rc4(byte[] key,byte[] b){var s=new byte[256];for(int i=0;i<256;i++)s[i]=(byte)i;for(int i=0,j=0;i<256;i++){j=(j+s[i]+key[i%key.Length])&255;(s[i],s[j])=(s[j],s[i]);}var made=new byte[b.Length];for(int n=0,i=0,j=0;n<b.Length;n++){i=(i+1)&255;j=(j+s[i])&255;(s[i],s[j])=(s[j],s[i]);made[n]=(byte)(b[n]^s[(s[i]+s[j])&255]);}return made;}
 byte[] Unlock(byte[] b,int id,int gen){
  var k=secret!;if(!newest){byte[] seed=[..k,(byte)id,(byte)(id>>8),(byte)(id>>16),(byte)gen,(byte)(gen>>8)];if(aes)seed=[..seed,0x73,0x41,0x6C,0x54];k=MD5.HashData(seed)[..Math.Min(16,secret!.Length+5)];if(!aes)return Rc4(k,b);}
  int n=(b.Length-16)/16*16;if(n<=0)return [];using var c=Aes.Create();c.Key=k;var made=c.DecryptCbc(b.AsSpan(16,n),b.AsSpan(0,16),PaddingMode.None);int pad=made[^1];return pad is >0 and <=16?made[..^pad]:made;
 }
 object? Unlock(object? v,int id,int gen,int depth){if(plainStrings||depth>MaxDepth)return v;if(v is Data s)return new Data(Unlock(s.Bytes,id,gen));if(v is object?[] a){for(int i=0;i<a.Length;i++)a[i]=Unlock(a[i],id,gen,depth+1);return a;}if(v is Dict d)foreach(var key in d.Keys.ToArray())d[key]=Unlock(d[key],id,gen,depth+1);return v;}
 // ---- Pages ----
 PdfPage[] Pages(){
  var made=new List<PdfPage>();var seen=new HashSet<object>(ReferenceEqualityComparer.Instance);
  void walk(Dict? n,Dict held,int depth){
   if(n==null||depth>MaxDepth||!seen.Add(n))return;var kept=new Dict();foreach(var k in new[]{"Resources","MediaBox","CropBox","Rotate"})if(n.TryGetValue(k,out var v)||held.TryGetValue(k,out v))kept[k]=v;
   if(n.ContainsKey("Kids")){foreach(var kid in List(n["Kids"]))walk(Map(kid),kept,depth+1);return;}
   if(made.Count>=MaxPages)throw new InvalidDataException("This PDF has more than 100 pages. Split it by song and try again.");made.Add(Page(n,kept));
  }
  walk(Map(Get(Map(trailer.GetValueOrDefault("Root")),"Pages")),[],0);if(made.Count==0)throw new Damaged("no pages");
  for(int i=0;i<made.Count;i++)if(made[i].Pieces.Length==0&&made[i].Picture)throw new InvalidDataException($"Page {i+1} is only a picture. Use a searchable PDF with text you can select.");
  if(made.All(p=>p.Pieces.Length==0))throw new InvalidDataException("This PDF has no text to read. Use a searchable PDF with text you can select.");return made.ToArray();
 }
 PdfPage Page(Dict page,Dict kept){
  var box=List(kept.GetValueOrDefault("CropBox"));if(box.Length<4)box=List(kept.GetValueOrDefault("MediaBox"));double a=0,b=0,c=612,d=792;if(box.Length>=4){a=Num(box[0]);b=Num(box[1]);c=Num(box[2]);d=Num(box[3]);if(a>c)(a,c)=(c,a);if(b>d)(b,d)=(d,b);}double w=c-a,h=d-b;if(!(w>0&&h>0&&w<20000&&h<20000))throw new Damaged("page size");
  int turn=(((int)Num(kept.GetValueOrDefault("Rotate"))%360)+360)%360;var m=turn switch{90=>new M(0,-1,1,0,-b,c),180=>new M(-1,0,0,-1,c,d),270=>new M(0,1,-1,0,d,-a),_=>new M(1,0,0,1,-a,-b)};
  var parts=Get(page.GetValueOrDefault("Contents")) is Dict only?[only]:List(page.GetValueOrDefault("Contents")).Select(Map).OfType<Dict>().ToArray();var all=new MemoryStream();foreach(var x in parts){all.Write(Body(x));all.WriteByte(10);}
  var glyphs=new List<Glyph>();bool picture=false;Run(all.ToArray(),Map(kept.GetValueOrDefault("Resources"))??[],m,glyphs,ref picture,0);return new(turn is 90 or 270?h:w,turn is 90 or 270?w:h,Join(glyphs),picture);
 }
 readonly record struct M(double A,double B,double C,double D,double E,double F){public static M operator*(M x,M y)=>new(x.A*y.A+x.B*y.C,x.A*y.B+x.B*y.D,x.C*y.A+x.D*y.C,x.C*y.B+x.D*y.D,x.E*y.A+x.F*y.C+y.E,x.E*y.B+x.F*y.D+y.F);}
 readonly record struct Glyph(string Text,double X,double End,double Y,double H,object Font);
 readonly record struct Pen(M Page,Font? Font,double Size,double Letter,double Word,double Wide,double Lead,double Rise);
 void Run(byte[] code,Dict resources,M start,List<Glyph> glyphs,ref bool picture,int depth){
  if(depth>8)return;var r=new Reader(code,0,code.Length);var args=new List<object?>();var pen=new Pen(start,null,0,0,0,1,0,0);var saved=new Stack<Pen>();M tm=new(1,0,0,1,0,0),line=tm;
  double n(int i)=>i<args.Count&&args[i] is double v?v:0;void next(double x,double y){line=new M(1,0,0,1,x,y)*line;tm=line;}
  void show(byte[] s){
   if(pen.Font is not Font f)return;
   foreach(var (text,width,space) in f.Decode(s)){
    var at=new M(pen.Size*pen.Wide,0,0,pen.Size,0,pen.Rise)*tm*pen.Page;double advance=(width/1000*pen.Size+pen.Letter+(space?pen.Word:0))*pen.Wide;double h=Math.Sqrt(at.C*at.C+at.D*at.D);
    // Slanted baselines are watermarks or decoration, never a line of a chart.
    if(text!=""&&h>.5&&Math.Abs(at.B)<=.05*Math.Abs(at.A)&&at.A>0){double wide=width/1000*at.A;glyphs.Add(new(text,at.E,at.E+wide,at.F,h,f));if(glyphs.Count>500_000)throw new InvalidDataException("This PDF has too much text for a chart.");}
    tm=new M(1,0,0,1,advance,0)*tm;
   }
  }
  void font(object? name,double size){Dict? d=name as Dict;if(name is Name x)d=Map(Get(Map(resources.GetValueOrDefault("Font")),x.Text));pen=pen with{Size=size,Font=d==null?pen.Font:fonts.TryGetValue(d,out var f)?f:fonts[d]=new Font(this,d)};}
  while(true){
   var v=r.Next();if(v is not Op op){args.Add(v);if(args.Count>2000)args.Clear();continue;}if(op.Text=="")break;if(++steps>3_000_000)throw new Damaged("too many steps");
   switch(op.Text){
    case "q":if(saved.Count<500)saved.Push(pen);break;case "Q":if(saved.TryPop(out var was))pen=was;break;
    case "cm":pen=pen with{Page=new M(n(0),n(1),n(2),n(3),n(4),n(5))*pen.Page};break;case "BT":tm=line=new(1,0,0,1,0,0);break;
    case "Tf":font(args.ElementAtOrDefault(0),n(1));break;case "Tc":pen=pen with{Letter=n(0)};break;case "Tw":pen=pen with{Word=n(0)};break;case "Tz":pen=pen with{Wide=n(0)/100};break;case "TL":pen=pen with{Lead=n(0)};break;case "Ts":pen=pen with{Rise=n(0)};break;
    case "Td":next(n(0),n(1));break;case "TD":pen=pen with{Lead=-n(1)};next(n(0),n(1));break;case "Tm":tm=line=new(n(0),n(1),n(2),n(3),n(4),n(5));break;case "T*":next(0,-pen.Lead);break;
    case "Tj":if(args.LastOrDefault() is Data one)show(one.Bytes);break;case "'":next(0,-pen.Lead);if(args.LastOrDefault() is Data two)show(two.Bytes);break;
    case "\"":pen=pen with{Word=n(0),Letter=n(1)};next(0,-pen.Lead);if(args.LastOrDefault() is Data three)show(three.Bytes);break;
    case "TJ":foreach(var x in args.LastOrDefault() as object?[]??[]){if(x is Data s)show(s.Bytes);else if(x is double k)tm=new M(1,0,0,1,-k/1000*pen.Size*pen.Wide,0)*tm;}break;
    case "gs":if(args.LastOrDefault() is Name g&&List(Get(Map(Get(Map(resources.GetValueOrDefault("ExtGState")),g.Text)),"Font")) is{Length:2} set)font(Map(set[0]),Num(set[1]));break;
    case "Do":if(args.LastOrDefault() is Name o&&Map(Get(Map(resources.GetValueOrDefault("XObject")),o.Text)) is Dict form){if(Text(form.GetValueOrDefault("Subtype"))=="Image")picture=true;else if(Text(form.GetValueOrDefault("Subtype"))=="Form"&&form.At>=0){var x=List(form.GetValueOrDefault("Matrix")).Select(z=>Num(z)).ToArray();var place=x.Length==6?new M(x[0],x[1],x[2],x[3],x[4],x[5]):new M(1,0,0,1,0,0);Run(Body(form),Map(form.GetValueOrDefault("Resources"))??resources,place*pen.Page,glyphs,ref picture,depth+1);}}break;
    case "ID":{picture=true;int e=r.At+1;while(e+2<code.Length&&!(White(code[e-1])&&code[e]=='E'&&code[e+1]=='I'&&(e+2>=code.Length||White(code[e+2]))))e++;r.At=Math.Min(code.Length,e+2);break;}
   }
   args.Clear();
  }
 }
 // Letters drawn one after another on the same line become one piece; a small gap is a space and a wide one starts a new piece.
 static PdfPiece[] Join(List<Glyph> glyphs){
  var made=new List<PdfPiece>();var text=new StringBuilder();var spots=new List<double>();Glyph was=default;double x=0;
  void close(){if(text.Length>0&&text.ToString().Trim()!=""){spots.Add(was.End);made.Add(new(text.ToString(),x,was.Y,was.End-x,was.H,spots.ToArray()));}text.Clear();spots.Clear();}
  foreach(var g in glyphs){
   if(text.Length>0){double gap=g.X-was.End;if(!ReferenceEquals(g.Font,was.Font)||Math.Abs(g.H-was.H)>.02*was.H||Math.Abs(g.Y-was.Y)>.05*was.H||gap>.6*g.H||gap<-.3*g.H)close();else if(gap>.1*g.H&&!char.IsWhiteSpace(text[^1])&&!char.IsWhiteSpace(g.Text[0])){text.Append(' ');spots.Add(was.End);}}
   if(text.Length==0)x=g.X;for(int i=0;i<g.Text.Length;i++)spots.Add(g.X+(g.End-g.X)*i/g.Text.Length);text.Append(g.Text);was=g;
  }
  close();return made.ToArray();
 }
 // ---- Fonts ----
 sealed class Font{
  readonly Dictionary<int,string> text=[];readonly Dictionary<int,double> width=[];readonly string?[] codes=new string?[256];readonly bool wide;readonly double other;readonly Dictionary<int,int> cids=[];readonly List<(int Bytes,int From,int To)> spaces=[];readonly bool identity=true;readonly double scale=1;
  public Font(PdfText p,Dict d){
   var kind=p.Text(d.GetValueOrDefault("Subtype"));if(p.Map(d.GetValueOrDefault("ToUnicode")) is Dict map&&map.At>=0)try{Map(p.Body(map),text,null);}catch(Damaged){}
   if(kind=="Type0"){
    wide=true;var child=p.Map(p.List(d.GetValueOrDefault("DescendantFonts")).FirstOrDefault())??[];other=p.Num(child.GetValueOrDefault("DW"),1000);var w=p.List(child.GetValueOrDefault("W"));
    for(int i=0;i+1<w.Length;){int first=(int)p.Num(w[i]);if(p.Get(w[i+1]) is object?[] list){for(int k=0;k<list.Length;k++)width[first+k]=p.Num(list[k]);i+=2;}else if(i+2<w.Length){int to=Math.Min((int)p.Num(w[i+1]),first+70000);double v=p.Num(w[i+2]);for(int k=first;k<=to;k++)width[k]=v;i+=3;}else break;}
    if(p.Get(d.GetValueOrDefault("Encoding")) is Dict made&&made.At>=0){identity=false;Map(p.Body(made),null,cids);}if(spaces.Count==0)spaces.Add((2,0,0xffff));return;
   }
   spaces.Clear();var name=p.Text(d.GetValueOrDefault("BaseFont"));int plus=name.IndexOf('+');if(plus==6)name=name[7..];var info=p.Map(d.GetValueOrDefault("FontDescriptor"));other=p.Num(info?.GetValueOrDefault("MissingWidth"));
   if(kind=="Type3"&&p.List(d.GetValueOrDefault("FontMatrix")) is{Length:6} fm)scale=p.Num(fm[0])*1000;
   var encoding=p.Get(d.GetValueOrDefault("Encoding"));var basis=encoding is Name n?n.Text:encoding is Dict e?p.Text(e.GetValueOrDefault("BaseEncoding")):"";var table=basis=="MacRomanEncoding"?PdfGlyphs.Mac:PdfGlyphs.Windows;for(int i=32;i<256;i++)codes[i]=table[i-32]=='\0'?null:table[i-32].ToString();
   if(basis==""&&!name.Contains("TrueType")&&info==null){codes[39]="\u2019";codes[96]="\u2018";}
   if(encoding is Dict changed){int at=0;foreach(var x in p.List(changed.GetValueOrDefault("Differences")))if(p.Get(x) is double c)at=(int)c;else if(p.Get(x) is Name g){if(at is >=0 and <256)codes[at]=PdfGlyphs.Named(g.Text)??codes[at];at++;}}
   var widths=p.List(d.GetValueOrDefault("Widths"));int start=(int)p.Num(d.GetValueOrDefault("FirstChar"));for(int i=0;i<widths.Length&&start+i<256;i++)width[start+i]=p.Num(widths[i]);
   if(widths.Length==0)for(int i=32;i<256;i++)width[i]=codes[i] is string s?PdfGlyphs.Standard(name,s[0]):0;
  }
  void Map(byte[] b,Dictionary<int,string>? to,Dictionary<int,int>? ids){
   var r=new Reader(b,0,b.Length);var args=new List<object?>();static int code(object? v){int n=0;if(v is Data d)foreach(var x in d.Bytes.TakeLast(4))n=n<<8|x;return n;}static string words(byte[] d)=>d.Length==1?((char)d[0]).ToString():Encoding.BigEndianUnicode.GetString(d);
   while(true){
    var v=r.Next();if(v is not Op op){args.Add(v);continue;}if(op.Text=="")break;
    if(op.Text=="endcodespacerange"&&ids!=null)for(int i=0;i+1<args.Count;i+=2)if(args[i] is Data a)spaces.Add((a.Bytes.Length,code(args[i]),code(args[i+1])));
    if(op.Text=="endbfchar"&&to!=null)for(int i=0;i+1<args.Count;i+=2)if(args[i+1] is Data t)to[code(args[i])]=words(t.Bytes);
    if(op.Text=="endbfrange"&&to!=null)for(int i=0;i+2<args.Count;i+=3){int from=code(args[i]),last=Math.Min(code(args[i+1]),from+65535);if(args[i+2] is object?[] list){for(int k=0;k<list.Length&&from+k<=last;k++)if(list[k] is Data t)to[from+k]=words(t.Bytes);}else if(args[i+2] is Data one&&one.Bytes.Length>0){var s=words(one.Bytes);if(s.Length>0)for(int k=0;from+k<=last;k++)to[from+k]=s[..^1]+(char)(s[^1]+k);}}
    if(op.Text=="endcidchar"&&ids!=null)for(int i=0;i+1<args.Count;i+=2)if(args[i+1] is double c)ids[code(args[i])]=(int)c;
    if(op.Text=="endcidrange"&&ids!=null)for(int i=0;i+2<args.Count;i+=3)if(args[i+2] is double c){int from=code(args[i]),last=Math.Min(code(args[i+1]),from+65535);for(int k=from;k<=last;k++)ids[k]=(int)c+k-from;}
    args.Clear();
   }
  }
  public IEnumerable<(string Text,double Width,bool Space)> Decode(byte[] s){
   if(!wide){foreach(var c in s)yield return(text.GetValueOrDefault(c)??codes[c]??"",width.GetValueOrDefault(c,other)*scale,c==32);yield break;}
   for(int i=0;i<s.Length;){
    int code=0,used=0;for(int n=1;n<=4&&i+n<=s.Length&&used==0;n++){code=code<<8|s[i+n-1];if(spaces.Any(x=>x.Bytes==n&&code>=x.From&&code<=x.To))used=n;}if(used==0){used=Math.Min(spaces.Min(x=>x.Bytes),s.Length-i);code=0;for(int n=0;n<used;n++)code=code<<8|s[i+n];}i+=used;
    int cid=identity?code:cids.GetValueOrDefault(code);yield return(text.GetValueOrDefault(code)??"",width.GetValueOrDefault(cid,other),used==1&&code==32);
   }
  }
 }
}
/// <summary>Character tables from the published PDF format: which code is which letter, and how wide the standard fonts are.</summary>
static class PdfGlyphs{
 const string Ascii=" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\0";
 internal static readonly string Windows=Ascii+"€\0‚ƒ„…†‡ˆ‰Š‹Œ\0Ž\0\0‘’“”•–—˜™š›œ\0žŸ"+string.Concat(Enumerable.Range(0xA0,0x60).Select(i=>(char)i));
 internal static readonly string Mac=Ascii+"ÄÅÇÉÑÖÜáàâäãåçéèêëíìîïñóòôöõúùûü†°¢£§•¶ß®©™´¨≠ÆØ∞±≤≥¥µ∂∑∏π∫ªºΩæø¿¡¬√ƒ≈∆«»…\u00a0ÀÃÕŒœ–—“”‘’÷◊ÿŸ⁄€‹›ﬁﬂ‡·‚„‰ÂÊÁËÈÍÎÏÌÓÔ\uf8ffÒÚÛÙıˆ˜¯˘˙˚¸˝˛ˇ";
 static readonly Dictionary<string,string> names=Make();
 static Dictionary<string,string> Make(){
  var d=new Dictionary<string,string>();const string list="space  exclam ! quotedbl \" numbersign # dollar $ percent % ampersand & quotesingle ' parenleft ( parenright ) asterisk * plus + comma , hyphen - minus − period . slash / zero 0 one 1 two 2 three 3 four 4 five 5 six 6 seven 7 eight 8 nine 9 colon : semicolon ; less < equal = greater > question ? at @ bracketleft [ backslash \\ bracketright ] asciicircum ^ underscore _ grave ` braceleft { bar | braceright } asciitilde ~ quoteleft ‘ quoteright ’ quotedblleft “ quotedblright ” quotesinglbase ‚ quotedblbase „ bullet • endash – emdash — ellipsis … dagger † daggerdbl ‡ trademark ™ copyright © registered ® degree ° section § paragraph ¶ periodcentered · middot · guillemotleft « guillemotright » guilsinglleft ‹ guilsinglright › fraction ⁄ onehalf ½ onequarter ¼ threequarters ¾ multiply × divide ÷ plusminus ± cent ¢ sterling £ yen ¥ Euro € exclamdown ¡ questiondown ¿ germandbls ß AE Æ ae æ OE Œ oe œ Oslash Ø oslash ø dotlessi ı fi fi fl fl ff ff ffi ffi ffl ffl f_f ff f_i fi f_l fl f_f_i ffi f_f_l ffl nbspace \u00a0 nonbreakingspace \u00a0 sfthyphen - softhyphen - musicsharpsign ♯ musicflatsign ♭ Delta Δ increment Δ";
  var p=list["space  ".Length..].Split(' ');d["space"]=" ";for(int i=0;i+1<p.Length;i+=2)d[p[i]]=p[i+1];
  foreach(var (mark,joins) in new[]{("acute",'\u0301'),("grave",'\u0300'),("circumflex",'\u0302'),("dieresis",'\u0308'),("tilde",'\u0303'),("ring",'\u030a'),("cedilla",'\u0327'),("caron",'\u030c'),("macron",'\u0304'),("ogonek",'\u0328')})for(char c='A';c<='z';c++)if(char.IsAsciiLetter(c)){var s=(c.ToString()+joins).Normalize(NormalizationForm.FormC);if(s.Length==1)d[c+mark]=s;}
  return d;
 }
 internal static string? Named(string n){
  if(names.TryGetValue(n,out var v))return v;if(n.Length==1)return n;int dot=n.IndexOf('.');if(dot>0)return Named(n[..dot]);
  if(n.StartsWith("uni")&&n.Length>=7&&int.TryParse(n.AsSpan(3,4),NumberStyles.HexNumber,null,out var u))return ((char)u).ToString();if(n.StartsWith('u')&&n.Length is >=5 and <=7&&int.TryParse(n.AsSpan(1),NumberStyles.HexNumber,null,out u)&&u<0x110000&&u is <0xD800 or >0xDFFF)return char.ConvertFromUtf32(u);return n is ".notdef"?"":null;
 }
 static readonly int[] Sans=[278,278,355,556,556,889,667,191,333,333,389,584,278,333,278,278,556,556,556,556,556,556,556,556,556,556,278,278,584,584,584,556,1015,667,667,722,722,667,611,778,722,278,500,667,556,833,722,778,667,778,722,667,611,722,667,944,667,667,611,278,278,278,469,556,333,556,556,500,556,556,278,556,556,222,222,500,222,833,556,556,556,556,333,500,278,556,500,722,500,500,500,334,260,334,584],
  SansBold=[278,333,474,556,556,889,722,238,333,333,389,584,278,333,278,278,556,556,556,556,556,556,556,556,556,556,333,333,584,584,584,611,975,722,722,722,722,667,611,778,722,278,556,722,611,833,722,778,667,778,722,667,611,722,667,944,667,667,611,333,278,333,584,556,333,556,611,556,611,556,333,611,611,278,278,556,278,889,611,611,611,611,389,556,333,611,556,778,556,556,500,389,280,389,584],
  Serif=[250,333,408,500,500,833,778,180,333,333,500,564,250,333,250,278,500,500,500,500,500,500,500,500,500,500,278,278,564,564,564,444,921,722,667,667,722,611,556,722,722,333,389,722,611,889,722,722,556,722,667,556,611,722,722,944,722,722,611,333,278,333,469,500,333,444,500,444,500,444,333,500,500,278,278,500,278,778,500,500,500,500,333,389,278,500,500,722,500,500,444,480,200,480,541],
  SerifBold=[250,333,555,500,500,1000,833,278,333,333,500,570,250,333,250,278,500,500,500,500,500,500,500,500,500,500,333,333,570,570,570,500,930,722,667,722,722,667,611,778,778,389,500,778,667,944,722,778,611,778,722,556,667,722,722,1000,722,722,667,333,278,333,581,500,333,500,556,444,556,444,333,500,556,278,333,556,278,833,556,500,556,556,444,389,333,556,500,722,500,500,444,394,220,394,520];
 /// <summary>How wide a letter is in one of the fonts every reader has, for files that leave the widths out.</summary>
 internal static double Standard(string font,char c){
  if(font.Contains("Courier",StringComparison.OrdinalIgnoreCase)||font.Contains("Mono",StringComparison.OrdinalIgnoreCase))return 600;bool bold=font.Contains("Bold",StringComparison.OrdinalIgnoreCase),serif=font.Contains("Times",StringComparison.OrdinalIgnoreCase)||font.Contains("Serif",StringComparison.OrdinalIgnoreCase);var t=serif?bold?SerifBold:Serif:bold?SansBold:Sans;
  if(c is >=' ' and <='~')return t[c-32];var plain=c.ToString().Normalize(NormalizationForm.FormD)[0];if(plain is >=' ' and <='~')return t[plain-32];return c switch{'‘' or '’'=>serif?333:bold?278:222,'“' or '”'=>serif?bold?500:444:bold?500:333,'–'=>serif?500:556,'—' or '…'=>1000,'©' or '®'=>serif?bold?747:760:737,'•'=>350,'·' or '\u00a0'=>t[0],_=>serif?500:556};
 }
}
