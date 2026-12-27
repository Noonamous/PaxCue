using System.Buffers.Binary;
namespace Studio.Core;
public sealed class PcmFanout:IDisposable{
 public const int MaxBytes=48000*4; // One second of 48 kHz stereo Int16.
 readonly object gate=new();readonly HashSet<Feed> feeds=[];bool closed;
 public sealed class Feed:IDisposable{
  readonly PcmFanout hub;readonly Queue<byte[]> queue=[];int queued,head;bool active=true;long under,dropped;
  internal Feed(PcmFanout hub){this.hub=hub;}
  public bool Active{get{lock(hub.gate)return active;}}
  public int Buffered{get{lock(hub.gate)return queued;}}
  public long Underrun{get{lock(hub.gate)return under;}}public long Dropped{get{lock(hub.gate)return dropped;}}
  // Each consumer retains its own cursor into a shared immutable packet. A partial
  // pull never copies the queue or discards unconsumed samples.
  void Advance(int n){
   head+=n;queued-=n;
   if(head==queue.Peek().Length){queue.Dequeue();head=0;}
  }
  internal void Push(byte[] packet){
   if(packet.Length==0)return;
   if(packet.Length>MaxBytes){dropped+=packet.Length;return;}
   int overflow=queued+packet.Length-MaxBytes;
   while(overflow>0){
    int n=Math.Min(queue.Peek().Length-head,overflow);
    Advance(n);overflow-=n;dropped+=n;
   }
   queue.Enqueue(packet);queued+=packet.Length;
  }
  public byte[] Pull(int count){
   if(count<0||count>MaxBytes||count%4!=0)throw new ArgumentOutOfRangeException(nameof(count));
   var output=new byte[count];
   lock(hub.gate){
    int offset=0;
    while(offset<count&&queue.Count>0){
     var block=queue.Peek();int n=Math.Min(block.Length-head,count-offset);
     Buffer.BlockCopy(block,head,output,offset,n);Advance(n);offset+=n;
    }
    under+=count-offset;return output;
   }
  }
  internal void Flush(){queue.Clear();queued=head=0;}
  internal void Close(){active=false;Flush();}
  public void Dispose(){lock(hub.gate){Close();hub.feeds.Remove(this);}}
 }
 public Feed Subscribe(){lock(gate){if(closed)throw new InvalidOperationException("PCM source is stopped");var f=new Feed(this);feeds.Add(f);return f;}}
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
