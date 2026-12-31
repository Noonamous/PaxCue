#if !MAC
using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
namespace PresenterStudio;

/// <summary>
/// The server's end of a TLS connection for the loopback check: TLS 1.2 with one cipher suite (ECDHE on P-256, ECDSA, AES-128-GCM), and a certificate that exists in memory only.
/// The one that comes with Windows takes a key only from the user's key store, and no check may put one there. Nothing but the checks uses this.
/// A mistake in here can only make a check fail: the encoder examines the certificate, the signature and every record by itself.
/// </summary>
sealed class TestTls:IDisposable{
 /// <summary>A server on this computer that nobody trusts, until an encoder is given its certificate file.</summary>
 internal sealed class Server:IDisposable{
  readonly ECDsa key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
  internal byte[] Certificate{get;}
  internal Server(){
   var name=new X500DistinguishedName("CN=PaxCue loopback check");var request=new CertificateRequest(name,key,HashAlgorithmName.SHA256);
   var place=new SubjectAlternativeNameBuilder();place.AddIpAddress(IPAddress.Loopback);
   request.CertificateExtensions.Add(place.Build());
   request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
   request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyCertSign,true));
   request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")],false));
   using var made=request.Create(name,X509SignatureGenerator.CreateForECDsa(key),DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1),RandomNumberGenerator.GetBytes(8));
   Certificate=made.RawData;
  }
  internal byte[] Sign(byte[] words)=>key.SignData(words,HashAlgorithmName.SHA256,DSASignatureFormat.Rfc3279DerSequence);
  /// <summary>The certificate without its key, as an encoder takes it.</summary>
  internal string Save(string folder){var file=Path.Combine(folder,"loopback-certificate.pem");File.WriteAllText(file,PemEncoding.WriteString("CERTIFICATE",Certificate));return file;}
  public void Dispose()=>key.Dispose();
 }

 const byte Change=20,Alert=21,Handshake=22,Data=23;
 readonly Stream line;readonly AesGcm open,seal;readonly byte[] openStart,sealStart;ulong opened,sealedRecords;
 TestTls(Stream line,byte[] keys){
  this.line=line;open=new(keys.AsSpan(0,16),16);seal=new(keys.AsSpan(16,16),16);openStart=keys[32..36];sealStart=keys[36..40];
 }
 /// <summary>Everything up to the first byte of the program. It ends with an error if the other side leaves or says something else.</summary>
 internal static async Task<TestTls> Accept(Stream line,Server server,CancellationToken stop){
  using var said=new MemoryStream();
  async Task<byte[]> hear(byte kind){
   var (type,body)=await Read(line,stop);if(type!=Handshake||body.Length<4||body[0]!=kind)throw new IOException("Unexpected TLS record "+type);
   said.Write(body);return body;
  }
  void tell(MemoryStream to,byte kind,params byte[][] parts){
   var body=Join(parts);var message=Join([kind],Size(body.Length,3),body);said.Write(message);to.Write(Join([Handshake,3,3],Size(message.Length,2),message));
  }
  // What the encoder offers. Only what this server needs is looked for.
  var hello=await hear(1);int at=6;int number(){int n=BinaryPrimitives.ReadUInt16BigEndian(hello.AsSpan(at));at+=2;return n;}
  var client=hello[at..(at+32)];at+=32;at+=1+hello[at];
  bool suite=false,longer=false;for(int end=number()+at;at<end;)suite|=number()==0xC02B;
  at+=1+hello[at];for(int end=number()+at;at<end;){int what=number(),length=number();longer|=what==23;at+=length;}
  if(!suite)throw new IOException("The encoder offers no common cipher suite");
  var mine=RandomNumberGenerator.GetBytes(32);using var share=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);var point=share.ExportParameters(false).Q;
  var offer=Join([3,0,23,65,4],point.X!,point.Y!);var signature=server.Sign(Join(client,mine,offer));
  byte[] extensions=longer?[0xFF,1,0,1,0,0,23,0,0]:[0xFF,1,0,1,0];
  using(var answer=new MemoryStream()){
   tell(answer,2,[3,3],mine,[0,0xC0,0x2B,0],Size(extensions.Length,2),extensions);
   tell(answer,11,Size(server.Certificate.Length+3,3),Size(server.Certificate.Length,3),server.Certificate);
   tell(answer,12,offer,[4,3],Size(signature.Length,2),signature);tell(answer,14);
   await line.WriteAsync(answer.ToArray(),stop);
  }
  var theirs=await hear(16);
  using var other=ECDiffieHellman.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=new(){X=theirs[6..38],Y=theirs[38..70]}});
  var common=share.DeriveRawSecretAgreement(other.PublicKey);
  var master=longer?Spread(common,"extended master secret",SHA256.HashData(said.ToArray()),48):Spread(common,"master secret",Join(client,mine),48);
  var tls=new TestTls(line,Spread(master,"key expansion",Join(mine,client),40));
  if(await Read(line,stop) is not (Change,_))throw new IOException("The encoder left the handshake");
  var (last,finished)=await tls.ReadRecord(stop);
  if(last!=Handshake||!finished.AsSpan().SequenceEqual(Join([20,0,0,12],Spread(master,"client finished",SHA256.HashData(said.ToArray()),12))))throw new IOException("The encoder heard another handshake");
  said.Write(finished);
  await line.WriteAsync(new byte[]{Change,3,3,0,1,1},stop);
  await tls.WriteRecord(Handshake,Join([20,0,0,12],Spread(master,"server finished",SHA256.HashData(said.ToArray()),12)),stop);
  return tls;
 }
 /// <summary>The next bytes of the program, or none after the encoder has said that it is done.</summary>
 internal async Task<byte[]> Read(CancellationToken stop){
  while(true){
   var (type,body)=await ReadRecord(stop);
   if(type==Alert)return [];
   if(type==Data&&body.Length>0)return body;
   if(type is not (Data or Handshake))throw new IOException("Unexpected TLS record "+type);
  }
 }
 internal async Task Write(ReadOnlyMemory<byte> bytes,CancellationToken stop){
  for(int at=0;at<bytes.Length;at+=16384)await WriteRecord(Data,bytes.Slice(at,Math.Min(16384,bytes.Length-at)).ToArray(),stop);
 }
 async Task<(byte Type,byte[] Body)> ReadRecord(CancellationToken stop){
  var (type,body)=await Read(line,stop);if(body.Length<24)throw new IOException("Short TLS record");
  var clear=new byte[body.Length-24];open.Decrypt(Join(openStart,body[..8]),body.AsSpan(8,clear.Length),body.AsSpan(8+clear.Length),clear,Seen(opened++,type,clear.Length));return (type,clear);
 }
 async Task WriteRecord(byte type,byte[] clear,CancellationToken stop){
  var number=new byte[8];BinaryPrimitives.WriteUInt64BigEndian(number,sealedRecords);var hidden=new byte[clear.Length];var tag=new byte[16];
  seal.Encrypt(Join(sealStart,number),clear,hidden,tag,Seen(sealedRecords++,type,clear.Length));
  await line.WriteAsync(Join([type,3,3],Size(hidden.Length+24,2),number,hidden,tag),stop);
 }
 static async Task<(byte Type,byte[] Body)> Read(Stream line,CancellationToken stop){
  var head=new byte[5];await line.ReadExactlyAsync(head,stop);var body=new byte[BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(3))];await line.ReadExactlyAsync(body,stop);return (head[0],body);
 }
 // Sealed with every record, so that none can be left out, repeated or taken for another kind.
 static byte[] Seen(ulong number,byte type,int length){var seen=new byte[13];BinaryPrimitives.WriteUInt64BigEndian(seen,number);seen[8]=type;seen[9]=seen[10]=3;BinaryPrimitives.WriteUInt16BigEndian(seen.AsSpan(11),(ushort)length);return seen;}
 /// <summary>As many bytes as wanted from one secret, a purpose and a seed (the pseudorandom function of TLS 1.2).</summary>
 static byte[] Spread(byte[] secret,string purpose,byte[] seed,int count){
  var start=Join(Encoding.ASCII.GetBytes(purpose),seed);var step=start;var made=new List<byte>();
  while(made.Count<count){step=HMACSHA256.HashData(secret,step);made.AddRange(HMACSHA256.HashData(secret,Join(step,start)));}
  return made.Take(count).ToArray();
 }
 static byte[] Size(int n,int bytes){var size=new byte[4];BinaryPrimitives.WriteInt32BigEndian(size,n);return size[(4-bytes)..];}
 static byte[] Join(params byte[][] parts){var all=new byte[parts.Sum(p=>p.Length)];int at=0;foreach(var part in parts){part.CopyTo(all,at);at+=part.Length;}return all;}
 public void Dispose(){open.Dispose();seal.Dispose();line.Dispose();}
}
#endif
