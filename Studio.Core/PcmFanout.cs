using System.Buffers.Binary;
using System.Runtime.InteropServices;
namespace Studio.Core;
/// <param name="paced">Its readers are recordings and streams. Each takes the sound of one picture at a time and keeps a small reserve, see Steady. Otherwise a reader gets what has come, as it came.</param>
public sealed class PcmFanout(bool paced=false):IDisposable{
 public const int MaxBytes=48000*4; // One second of 48 kHz stereo Int16.
 // For a paced reader. 40 ms are left after a picture, because sound comes in portions and a picture can be late. All in bytes.
 const int Goal=MaxBytes/25,Spare=MaxBytes/100,Room=MaxBytes/50,Fade=MaxBytes/100,Long=30*MaxBytes,Soon=3*MaxBytes;
 readonly object gate=new();readonly HashSet<Feed> feeds=[];bool closed;
 public sealed class Feed:IDisposable{
  readonly PcmFanout hub;readonly Queue<byte[]> queue=[];int queued,head;bool active=true;long under,dropped;
  // For a paced reader: whether nothing was taken yet, how much silence comes before the next sound, and the least that was left in the queue while so much was seen.
  readonly bool paced;bool fresh;int hold,least=int.MaxValue,seen,coming;
  internal Feed(PcmFanout hub,bool paced){this.hub=hub;this.paced=fresh=paced;}
  public bool Active{get{lock(hub.gate)return active;}}
  public int Buffered{get{lock(hub.gate)return queued;}}
  public long Underrun{get{lock(hub.gate)return under;}}public long Dropped{get{lock(hub.gate)return dropped;}}
  // Each consumer retains its own cursor into a shared immutable packet. A partial
  // pull never copies the queue or discards unconsumed samples.
  void Advance(int n){
   head+=n;queued-=n;
   if(head==queue.Peek().Length){queue.Dequeue();head=0;}
  }
  void Skip(int count){while(count>0){int n=Math.Min(queue.Peek().Length-head,count);Advance(n);count-=n;}}
  int Read(Span<byte> output){
   int offset=0;
   while(offset<output.Length&&queue.Count>0){
    var block=queue.Peek();int n=Math.Min(block.Length-head,output.Length-offset);
    block.AsSpan(head,n).CopyTo(output[offset..]);Advance(n);offset+=n;
   }
   return offset;
  }
  internal void Push(byte[] packet){
   if(packet.Length==0)return;
   if(packet.Length>MaxBytes){dropped+=packet.Length;return;}
   int overflow=queued+packet.Length-MaxBytes;
   if(overflow>0){Skip(overflow);if(!fresh)dropped+=overflow;} // What came before the first picture is not missed.
   queue.Enqueue(packet);queued+=packet.Length;
  }
  /// <summary>Before the pictures of one tick take their sound. So many seconds have passed since the last picture, because a tick comes a little late and can owe several pictures. The reserve of a first picture is kept behind all of that, and not behind this moment.</summary>
  internal void Expect(double seconds){lock(hub.gate)coming=(int)Math.Round(Math.Clamp(seconds,0,1)*(MaxBytes/4))*4;}
  public byte[] Pull(int count){
   if(count<0||count>MaxBytes||count%4!=0)throw new ArgumentOutOfRangeException(nameof(count));
   var output=new byte[count];if(count==0)return output;
   lock(hub.gate){
    if(fresh)Begin(count);
    int held=Math.Min(hold,count);hold-=held;int missing=count-held-Read(output.AsSpan(held));under+=missing;
    if(paced)Steady(output,missing);
    return output;
   }
  }
  // The first picture, also after a mute. Older sound is left out. If there is not enough for a reserve, silence comes first.
  void Begin(int count){
   fresh=false;int more=queued-Math.Max(count,coming)-Goal;
   if(more>0)Skip(more);else hold=-more;
  }
  // Sound that came too late makes one pause that is a little longer than it had to be, so that not every picture has a hole. If after a while more is left all the time than the reserve, for example because a sound card was held up, the sound is that much late. Then that much is cut out.
  void Steady(Span<byte> output,int missing){
   if(missing>0){hold=Spare;under+=Spare;(least,seen)=(int.MaxValue,Long-Soon);return;}
   least=Math.Min(least,queued);seen+=output.Length;if(seen<Long)return;
   int more=least-Goal-output.Length;(least,seen)=(int.MaxValue,0);if(more<=Room)return;
   var next=new byte[Math.Min(Fade,output.Length)];Skip(more-next.Length);Read(next);Blend(output[^next.Length..],next);dropped+=more;
  }
  // From the sound before a cut into the sound after it.
  static void Blend(Span<byte> before,ReadOnlySpan<byte> after){
   var to=MemoryMarshal.Cast<byte,short>(before);var from=MemoryMarshal.Cast<byte,short>(after);int frames=to.Length/2;
   for(int i=0;i<to.Length;i++)to[i]=(short)(to[i]+(from[i]-to[i])*(i/2+1)/(frames+1));
  }
  internal void Flush(){queue.Clear();queued=head=hold=seen=0;least=int.MaxValue;fresh=paced;}
  internal void Close(){active=false;Flush();}
  public void Dispose(){lock(hub.gate){Close();hub.feeds.Remove(this);}}
 }
 public Feed Subscribe(){lock(gate){if(closed)throw new InvalidOperationException("PCM source is stopped");var f=new Feed(this,paced);feeds.Add(f);return f;}}
 // Data is an immutable owned stereo PCM packet; each subscriber has independent position.
 public void Publish(byte[] pcm){if(pcm.Length%4!=0)throw new InvalidDataException("PCM alignment");lock(gate){if(closed)return;foreach(var feed in feeds)feed.Push(pcm);}}
 // Drop buffered samples at a privacy boundary without replacing subscribers.
 public void Flush(){lock(gate){foreach(var feed in feeds)feed.Flush();}}
 public void Dispose(){lock(gate){closed=true;foreach(var f in feeds)f.Close();feeds.Clear();}}
}
public static class PcmMix{
 public static byte[] Combine(byte[] a,byte[] b,double gain,bool mute){
  if(a.Length!=b.Length||a.Length%4!=0||!double.IsFinite(gain)||gain<0||gain>2)throw new InvalidDataException("Audio mix packet mismatch");
  if(mute||gain==0)return a;var result=new byte[a.Length];
  for(int i=0;i<a.Length;i+=2){int left=BinaryPrimitives.ReadInt16LittleEndian(a.AsSpan(i,2)),right=BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(i,2));int sum=(int)Math.Round(left+gain*right);BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan(i,2),(short)Math.Clamp(sum,short.MinValue,short.MaxValue));}
  return result;
 }
}
