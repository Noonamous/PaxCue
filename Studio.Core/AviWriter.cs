using System.Collections.Concurrent;
using System.Text;
namespace Studio.Core;
// Legacy uncompressed RGB AVI. The dispatcher submits bounded immutable frames;
// only the worker writes frame chunks. Finalization happens after all accepted chunks drain.
public sealed class AviWriter:IProgramRecorder {
 readonly RecordingDestination destination;readonly string tempPath;readonly FileStream fs;readonly BinaryWriter w;
 readonly int width,height,fps,frameBytes,maxFrames;readonly long riffSize,moviSize,moviStart,totalFrames,streamLength;
 readonly List<(uint Offset,uint Size)> index=[];readonly BlockingCollection<byte[]> queue;readonly Task worker;
 readonly object gate=new();bool finished;int submitted,written;readonly Action? beforeWrite;
 volatile CaptureWatch? watch;
 internal CaptureWatch ArmSafety(long? started=null){
  if(watch!=null||submitted!=0||finished||worker.IsCompleted)throw new InvalidOperationException("Recording must be armed before capture");
  var guard=new CaptureWatch(fps,queue.CompleteAdding,started:started);
  watch=guard;guard.Start();return guard;
 }
 /// <summary>Bytes. A plain AVI cannot be much larger.</summary>
 internal const long Largest=1_800_000_000;
 internal string PartialPath=>tempPath;internal int Written=>Volatile.Read(ref written);
 void Code(string four)=>w.Write(Encoding.ASCII.GetBytes(four));
 long Value(uint v=0){long off=fs.Position;w.Write(v);return off;}
 void Patch(long off,uint value){long prior=fs.Position;fs.Position=off;w.Write(value);fs.Position=prior;}
 long List(string type){Code("LIST");long size=Value();Code(type);return size;}
 void CloseList(long size){Patch(size,checked((uint)(fs.Position-size-4)));}
 public AviWriter(string path,int width=640,int height=360,int fps=12):this(path,width,height,fps,Largest,null,null){}
 internal AviWriter(string path,int width,int height,int fps,long byteLimit,int? queueCapacity,Action? beforeWrite){
  if(width<16||height<16||width>1920||height>1080||fps is <1 or >60||byteLimit>Largest||byteLimit<256)throw new ArgumentOutOfRangeException();
  destination=new(path);tempPath=destination.PartialFile(".partial");this.width=width;this.height=height;this.fps=fps;this.beforeWrite=beforeWrite;
  frameBytes=checked(((width*3+3)&~3)*height);
  fs=new FileStream(tempPath,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read);w=new BinaryWriter(fs);
  try{
   Code("RIFF");riffSize=Value();Code("AVI ");var hdrl=List("hdrl");Code("avih");w.Write(56u);w.Write((uint)(1_000_000/fps));w.Write((uint)(frameBytes*fps));w.Write(0u);w.Write(16u);totalFrames=Value();w.Write(0u);w.Write(1u);w.Write((uint)frameBytes);w.Write((uint)width);w.Write((uint)height);for(int i=0;i<4;i++)w.Write(0u);
   var strl=List("strl");Code("strh");w.Write(56u);Code("vids");Code("DIB ");w.Write(0u);w.Write((ushort)0);w.Write((ushort)0);w.Write(0u);w.Write(1u);w.Write((uint)fps);w.Write(0u);streamLength=Value();w.Write((uint)frameBytes);w.Write(0xffffffffu);w.Write(0u);w.Write((short)0);w.Write((short)0);w.Write((short)width);w.Write((short)height);
   Code("strf");w.Write(40u);w.Write(40u);w.Write(width);w.Write(height);w.Write((ushort)1);w.Write((ushort)24);w.Write(0u);w.Write((uint)frameBytes);for(int i=0;i<4;i++)w.Write(0u);
   CloseList(strl);CloseList(hdrl);moviSize=List("movi");moviStart=fs.Position-4;
   // Reserve both every frame's RIFF chunk overhead and final idx1 entry BEFORE accepting it.
   maxFrames=checked((int)Math.Min(fps*3600L,(byteLimit-fs.Position-8)/(frameBytes+8L+(frameBytes&1)+16)));
   if(maxFrames<1)throw new IOException("AVI size cap cannot hold one frame.");
   int scaleCapacity=Math.Clamp(32_000_000/frameBytes,2,8);
   queue=new BlockingCollection<byte[]>(queueCapacity.HasValue?Math.Clamp(queueCapacity.Value,1,scaleCapacity):scaleCapacity);
   worker=FrameWriterWorker.Start(()=>{
    try{foreach(var frame in queue.GetConsumingEnumerable()){WriteFrame(frame);watch?.ProgramWritten();}}
    catch{watch?.Fail(CaptureLoss.Writer);throw;}
   });
  }catch{w.Dispose();fs.Dispose();throw;}
 }
 public int Frames=>Volatile.Read(ref submitted);
 public int Room{get{lock(gate)return finished?0:Math.Min(queue.BoundedCapacity-queue.Count,maxFrames-submitted);}}
 public int Left=>maxFrames-Frames;
 public string? Working=>tempPath;
 public void AddFrame(byte[] bgr)=>Submit(bgr,false);
 public void SubmitCapturedFrame(byte[] bgr)=>Submit(bgr,true);
 void Submit(byte[] bgr,bool immutable){
  lock(gate){
   if(finished||worker.IsFaulted||worker.IsCompleted)throw new IOException("AVI frame writer unavailable"+(worker.Exception==null?"":": "+worker.Exception.GetBaseException().Message));
   if(bgr.Length!=frameBytes)throw new InvalidDataException("Expected bottom-up BGR24 frame.");
   if(submitted>=maxFrames)throw new IOException("AVI size/time limit reached.");
   var packet=immutable?bgr:(byte[])bgr.Clone();
   bool added=watch is {} guard?guard.Offer(()=>queue.TryAdd(packet)):queue.TryAdd(packet);
   if(!added)throw new IOException("Disk could not keep up; recording stopped before losing additional frames.");
   Interlocked.Increment(ref submitted);
  }
 }
 void WriteFrame(byte[] bgr){
  beforeWrite?.Invoke();uint offset=checked((uint)(fs.Position-moviStart));Code("00db");w.Write((uint)bgr.Length);w.Write(bgr);if((bgr.Length&1)!=0)w.Write((byte)0);index.Add((offset,(uint)bgr.Length));Interlocked.Increment(ref written);
 }
 void ClosePartial(){try{w.Dispose();}finally{try{fs.Dispose();}finally{queue.Dispose();}}}
 public void Finish(){
  lock(gate){if(finished)return;finished=true;watch?.Finish();queue.CompleteAdding();}
  bool deferClose=false;
  try{
   try{worker.WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();}
   catch(TimeoutException){deferClose=true;_ = worker.ContinueWith(t=>{_ = t.Exception;try{ClosePartial();}catch{}},TaskScheduler.Default);throw new IOException("AVI disk writer timed out; partial recording retained at "+tempPath);}
   if(index.Count!=Frames||Written!=Frames)throw new IOException("AVI writer did not drain every accepted frame.");
   CloseList(moviSize);Code("idx1");w.Write((uint)index.Count*16);
   foreach(var f in index){Code("00db");w.Write(16u);w.Write(f.Offset);w.Write(f.Size);}
   Patch(totalFrames,(uint)index.Count);Patch(streamLength,(uint)index.Count);Patch(riffSize,checked((uint)(fs.Length-8)));w.Flush();fs.Flush(true);
  }catch(Exception ex){watch?.Fail(CaptureLoss.Writer);throw new IOException("AVI finalization failed; partial retained at "+tempPath+": "+ex.Message,ex);}
  finally{if(!deferClose)ClosePartial();}
  if(Frames==0)RecordingDestination.Discard(tempPath);
  destination.Commit(tempPath,Written);watch?.Closed();
 }
 public void Dispose(){if(!finished)Finish();}
}