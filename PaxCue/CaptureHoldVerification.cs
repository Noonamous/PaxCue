using System.IO;

namespace PresenterStudio;

public partial class MainWindow{
 // Synthetic rehearsal only. The dispatcher may resume after several deadlines.
 // A delayed callback must never switch protection on and off in the same turn.
 sealed class CaptureHold(int fps){
  // Zero-based packet indices covering the existing [13,16) decoded-audio gate.
  // Missing even the first required index must keep an automatic release closed.
  int pending,nextRecord=13*fps,nextStream=13*fps;
  readonly int exclusiveEnd=16*fps;
  bool mixed,failed;
  internal bool Holding{get;private set;}
  void Require(bool ok,string message){
   if(!failed&&ok)return;
   failed=true;
   throw new InvalidDataException("Sustained capture protection: "+message);
  }
  internal void Begin(double at,bool blueShown,bool black,bool manual){
   Holding=true;
   Require(blueShown&&at>=12&&at<17&&black&&manual,"missed or incomplete blackout and mute");
  }
  static int Route(bool stream)=>stream?2:1;
  internal void Frame(bool stream,bool black){
   Require(Holding&&pending==0&&black,"expected a black frame");
   pending=Route(stream);mixed=false;
  }
  internal void Mix(bool stream,bool silent){
   Require(Holding&&pending==Route(stream)&&!mixed&&silent,"expected silent input with the black frame");
   mixed=true;
  }
  internal void Accepted(bool stream,int index){
   Require(Holding&&pending==Route(stream)&&mixed,"missing protected packet");
   if(stream){if(index==nextStream)nextStream++;}
   else if(index==nextRecord)nextRecord++;
   pending=0;
  }
  internal bool TryRelease(double at,int end,bool black,bool manual){
   Require(Holding&&at>=17&&at<end&&black&&manual&&pending==0,"release requires an active hold");
   if(nextRecord<exclusiveEnd||nextStream<exclusiveEnd)return false;
   Holding=false;
   return true;
  }
 }

 static void VerifyCaptureHold(){
  static void packet(CaptureHold h,bool stream,int index){
   h.Frame(stream,true);h.Mix(stream,true);h.Accepted(stream,index);
  }
  static void window(CaptureHold h,bool stream,int skip=-1){
   for(int i=180;i<255;i++)if(i!=skip)packet(h,stream,i);
  }
  static void both(CaptureHold h){window(h,true);window(h,false);}
  static CaptureHold start(){
   var h=new CaptureHold(15);h.Begin(12.02,true,true,true);return h;
  }
  static void refused(Action<CaptureHold> action){
   var h=start();
   try{action(h);}
   catch(InvalidDataException) when(h.Holding){return;}
   throw new InvalidDataException("A missed or broken safety interval released the rehearsal");
  }
  // Logical interruption, not a wall-clock sleep or an encoder test.
  foreach(double resume in new[]{17d,17.001,22d,41d}){
   var late=new CaptureHold(15);
   try{late.Begin(resume,true,true,true);}
   catch(InvalidDataException) when(late.Holding){continue;}
   throw new InvalidDataException("A skipped hold interval was accepted");
  }
  foreach(bool stream in new[]{false,true}){
   foreach(int skip in new[]{195,217,239}){
    var gap=start();window(gap,stream,skip);window(gap,!stream);
    if(gap.TryRelease(17,22,true,true)||!gap.Holding)
     throw new InvalidDataException("A missing protected index allowed a rehearsal release");
   }
   var partial=start();window(partial,stream);packet(partial,!stream,195);
   if(partial.TryRelease(17,22,true,true)||!partial.Holding)
    throw new InvalidDataException("A single packet cannot establish a complete hold");
   refused(h=>h.Frame(stream,false));
   refused(h=>{h.Frame(stream,true);h.Mix(stream,false);});
   refused(h=>{h.Frame(stream,true);h.Mix(!stream,true);});
   refused(h=>{h.Frame(stream,true);h.Accepted(stream,195);});
   refused(h=>{both(h);h.Frame(stream,true);h.TryRelease(17,22,true,true);});
  }
  refused(h=>{both(h);h.TryRelease(16.999,22,true,true);});
  refused(h=>{both(h);h.TryRelease(22,22,true,true);});
  refused(h=>{both(h);h.TryRelease(17,22,false,true);});
  refused(h=>{both(h);h.TryRelease(17,22,true,false);});
  var valid=start();
  both(valid);
  if(!valid.TryRelease(17,22,true,true)||valid.Holding)throw new InvalidDataException("A confirmed protected interval did not release");
 }
}
