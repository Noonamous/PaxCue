using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;
public static class AviSafetyTests{
 public static void Run(Action<bool,string> need){
  var root=Path.Combine(Path.GetTempPath(),"Avi-queue-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  const int bytes=16*16*3;
  try{
   var previous=Path.Combine(root,"prior.avi");
   var sentinel=new byte[]{7,11,15,43};File.WriteAllBytes(previous,sentinel);
   foreach(string candidate in new[]{previous,Path.Combine(root,"empty.avi")}){
    using var instant=new AviWriter(candidate,16,16,12);bool rejectedEmpty=false;
    try{instant.Finish();}catch(IOException error){rejectedEmpty=error.Message==RecordingDestination.NoFrames;}
    need(rejectedEmpty&&(candidate==previous?File.ReadAllBytes(previous).SequenceEqual(sentinel):!File.Exists(candidate)),
     "zero-frame AVI must neither publish nor replace a prior recording");
   }
   string path=Path.Combine(root,"queued.avi");var entered=new ManualResetEventSlim();var release=new ManualResetEventSlim();
   using(var writer=new AviWriter(path,16,16,12,1_800_000_000,1,()=>{entered.Set();if(!release.Wait(TimeSpan.FromSeconds(5)))throw new IOException("Synthetic gate timeout");})){
    try{
     byte[] red=Enumerable.Repeat((byte)17,bytes).ToArray();byte[] blue=Enumerable.Repeat((byte)123,bytes).ToArray();
     writer.AddFrame(red);if(!entered.Wait(TimeSpan.FromSeconds(3)))throw new IOException("AVI worker did not start.");
     writer.AddFrame(blue);red[0]=99;blue[0]=99;bool rejected=false;var wait=Stopwatch.StartNew();
     try{writer.AddFrame(blue);}catch(IOException ex){rejected=ex.Message.Contains("Disk could not keep up");}
     need(rejected&&wait.ElapsedMilliseconds<500&&writer.Frames==2&&writer.Written==0&&!File.Exists(path),"bounded AVI queue rejects surplus before blocking dispatcher");
    }finally{release.Set();}
    writer.Finish();need(writer.Written==2&&writer.Frames==2,"AVI accepted frames all drained");
   }
   var file=File.ReadAllBytes(path);int find(string marker,int start=0){var needle=Encoding.ASCII.GetBytes(marker);for(int i=start;i<=file.Length-needle.Length;i++)if(file.AsSpan(i,needle.Length).SequenceEqual(needle))return i;throw new InvalidDataException(marker);}
   int movi=find("movi")+4,index=find("idx1",movi);int next=movi+8+bytes;
   need(Encoding.ASCII.GetString(file,movi,4)=="00db"&&BitConverter.ToUInt32(file,movi+4)==bytes&&file[movi+8]==17&&file[next+8]==123&&BitConverter.ToUInt32(file,index+4)==32,"AVI preserved ordered copied frames and two index entries");
   need(BitConverter.ToUInt32(file,4)==file.Length-8,"AVI RIFF length patched after finalization");
   string direct=Path.Combine(root,"capture.avi");
   using(var immutable=new AviWriter(direct,16,16,12)){
    var still=Enumerable.Repeat((byte)63,bytes).ToArray();immutable.SubmitCapturedFrame(still);immutable.SubmitCapturedFrame(still);immutable.Finish();
    var received=File.ReadAllBytes(direct);
    need(immutable.Written==2&&received.AsSpan(movi+8,bytes).SequenceEqual(still)&&received.AsSpan(next+8,bytes).SequenceEqual(still),"the same immutable capture may occupy two consecutive frame slots");
   }
   string small=Path.Combine(root,"cap.avi");using(var limited=new AviWriter(small,16,16,12,2000,4,null)){
    var frame=new byte[bytes];need(limited.Left==2,"an AVI knows how many pictures it takes");limited.AddFrame(frame);limited.AddFrame(frame);need(limited.Left==0,"an AVI knows when it is full");bool cap=false;try{limited.AddFrame(frame);}catch(IOException e){cap=e.Message.Contains("size/time limit");}
    limited.Finish();need(cap&&limited.Frames==2&&new FileInfo(small).Length<=2000,"AVI cap reserves index overhead and stops valid prefix");
   }
   string failing=Path.Combine(root,"old.avi");File.WriteAllText(failing,"prior user file");string partial;
   using(var writer=new AviWriter(failing,16,16,12,2000,2,()=>throw new IOException("Synthetic write failure"))){
    partial=writer.PartialPath;writer.AddFrame(new byte[bytes]);bool failed=false;try{writer.Finish();}catch(IOException e){failed=e.Message.Contains("partial retained");}
    need(failed&&File.ReadAllText(failing)=="prior user file"&&File.Exists(partial),"failed writer retains previous destination and partial");
   }
   string changed=Path.Combine(root,"changed.avi");File.WriteAllText(changed,"start");
   using(var writer=new AviWriter(changed,16,16,12,2000,2,null)){
    writer.AddFrame(new byte[bytes]);File.WriteAllText(changed,"edited while recording");bool conflict=false;try{writer.Finish();}catch(IOException e){conflict=e.Message.Contains("destination changed");}
    need(conflict&&File.ReadAllText(changed)=="edited while recording"&&File.Exists(writer.PartialPath),"changed recording destination not overwritten");
   }
   string none=Path.Combine(root,"none.avi");
   using(var writer=new AviWriter(none,16,16,12,2000,2,null)){
    bool empty=false;try{writer.Finish();}catch(IOException e){empty=e.Message==RecordingDestination.NoFrames;}
    need(empty&&!File.Exists(none)&&!File.Exists(writer.PartialPath),"a recording without a picture leaves nothing behind");
   }
   string appeared=Path.Combine(root,"appeared.avi");
   using(var writer=new AviWriter(appeared,16,16,12,2000,2,null)){
    writer.AddFrame(new byte[bytes]);File.WriteAllText(appeared,"new competing file");bool conflict=false;try{writer.Finish();}catch(IOException e){conflict=e.Message.Contains("file appeared");}
    need(conflict&&File.ReadAllText(appeared)=="new competing file"&&File.Exists(writer.PartialPath),"new destination appearing during recording not overwritten");
   }
  }finally{foreach(var file in Directory.EnumerateFiles(root))File.Delete(file);Directory.Delete(root);}
 }
}