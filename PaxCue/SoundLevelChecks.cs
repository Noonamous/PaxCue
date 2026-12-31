using System.Runtime.InteropServices;
using Studio.Core;
namespace PresenterStudio;

/// <summary>What counts as sound, and when it is said that none arrives. Made-up samples only: no window, device, encoder or clock.</summary>
internal static class SoundLevelChecks{
 const int Rate=48_000;
 /// <summary>So many frames of a square tone of 1000 Hz. A negative height turns a side around.</summary>
 internal static byte[] Square(int frames,int left,int right,int offset=0){
  var pcm=new byte[4*frames];var samples=MemoryMarshal.Cast<byte,short>(pcm.AsSpan());
  for(int i=0;i<frames;i++){int way=i/24%2==0?1:-1;samples[2*i]=(short)Math.Clamp(offset+way*left,short.MinValue,short.MaxValue);samples[2*i+1]=(short)Math.Clamp(offset+way*right,short.MinValue,short.MaxValue);}
  return pcm;
 }
 /// <summary>As if so many seconds of nothing had been handed over.</summary>
 internal static void Skip(SoundLevel level,int seconds){var second=new byte[4*Rate];for(;seconds>0;seconds--)level.Add(second);}
 static SoundLevel? hour;
 /// <summary>Nothing for 1:05:22, as long as a text about it gets. Made once, because that many samples take a moment.</summary>
 internal static SoundLevel AnHour{get{if(hour==null){hour=new(input:true);Skip(hour,3922);}return hour;}}
 /// <summary>How far the bar goes for a sound of this size.</summary>
 internal static double Bar(int size)=>1+Math.Log10(size/32768d)/3;
 internal static void Run(Action<bool,string> check){
  const int tenth=Rate/10;byte[] none=new byte[4*tenth],tone=Square(tenth,3000,3000),full=Square(tenth,40_000,40_000);
  static void add(SoundLevel to,byte[] mix,int tenths,byte[]? own=null,bool expected=true){for(;tenths>0;tenths--)to.Add(mix,own,expected);}
  static int said(SoundLevel of)=>of.Silent?(int)of.Quiet.TotalSeconds:0;
  // Never any sound: after 20 seconds. Then it counts on. A click does not end it, a quarter of a second does.
  var level=new SoundLevel(input:true);add(level,none,199);check(said(level)==0&&!level.Unheard&&!level.Empty,"a silence is said too early");
  add(level,none,1);check(said(level)==20&&level.Unheard&&level.Empty&&level.Level==0&&!level.Sounds,"nothing from the start");
  add(level,none,50);add(level,tone,2);check(said(level)==25,"two tenths of a second are a click");add(level,tone,1);check(said(level)==0&&level.Sounds&&!level.Heard,"sound is back");
  // Heard for a second in all, it may be silent for three minutes: a prayer, a gate, a desk that sends exact zeros.
  add(level,tone,7);check(level.Heard&&!level.Unheard&&!level.Empty,"a second of sound in all");
  add(level,none,1799);check(said(level)==0&&level.Still,"a silent prayer");add(level,none,1);check(said(level)==180,"nothing for three minutes");
  // What is noise and what is sound. A constant offset is neither.
  level=new(input:true);add(level,Square(tenth,32,32),200);check(said(level)==20&&level.Level==0,"the noise of a line counts as sound");
  level=new(input:true);add(level,Square(tenth,33,33),3000);check(said(level)==0&&level.Heard&&level.Level>0,"a quiet room with an open microphone counts as nothing");
  level=new(input:true);add(level,Square(tenth,0,0,600),200);check(said(level)==20&&level.Level==0,"a constant offset counts as sound");
  foreach(var (left,right,offset) in new[]{(3000,0,0),(0,3000,0),(3000,-3000,0),(3000,3000,600)}){
   level=new(input:true);add(level,Square(tenth,left,right,offset),10);check(level.Heard&&Math.Abs(level.Level-Bar(3000))<.001,"sound at "+left+" and "+right+" on "+offset+": "+level.Level);
  }
  // A plug clicks. That neither ends a silence nor counts as the input being heard.
  var click=new byte[4*tenth];Square(48,20_000,20_000).CopyTo(click,0);level=new(input:true);for(int i=0;i<4;i++){add(level,none,49);add(level,click,1);}check(said(level)==20&&!level.Heard,"a click every five seconds hid the silence");
  // PaxCue's own music is not the local input. It ends the silence, and the input still counts as never heard.
  level=new(input:true);add(level,tone,1800,own:tone);check(said(level)==0&&!level.Sounds&&!level.Heard&&level.Unheard&&!level.Empty,"PaxCue's own sound counts as the input");add(level,none,200);check(said(level)==20,"nothing after a song");
  level=new(input:true);add(level,Square(tenth,3500,3500),10,own:tone);check(level.Heard,"the input under a song");
  // On purpose.
  level=new(input:true);add(level,none,3000,expected:false);check(said(level)==0&&!level.Unheard&&level.Missed&&level.Empty,"a mute was said as a fault");
  add(level,none,199);check(said(level)==0,"it counts from the end of the mute");add(level,none,1);check(said(level)==20,"nothing after the mute");
  // Another capture has already heard the input. PaxCue's own sound alone never gets the longer time.
  level=new(input:true,known:true);add(level,none,1799);check(said(level)==0&&!level.Unheard,"a second destination asks for sound too early");add(level,none,1);check(said(level)==180&&level.Unheard,"nothing at a second destination");
  level=new(input:false);add(level,tone,50);add(level,none,200);check(said(level)==20&&!level.Heard&&!level.Unheard,"PaxCue's own sound alone");
  // The same in the portions of 30, 24, 15, 12 and 4 pictures a second.
  foreach(int fps in new[]{30,24,15,12,4}){
   byte[] still=new byte[4*Rate/fps],loud=Square(Rate/fps,3000,3000);int enough=(fps+3)/4;string at=" at "+fps+" pictures a second";level=new(input:true);
   add(level,still,20*fps-1);check(said(level)==0,"too early"+at);add(level,still,1);check(said(level)==20,"20 seconds"+at);
   add(level,loud,enough-1);check(said(level)>=20,"less than a quarter of a second"+at);add(level,loud,1);check(said(level)==0,"a quarter of a second"+at);
   add(level,loud,fps);check(level.Heard,"a second of sound"+at);add(level,still,180*fps-1);check(said(level)==0,"too early after sound"+at);add(level,still,1);check(said(level)==180,"three minutes"+at);
  }
  // A test recording with one word in it has sound.
  level=new(input:true);add(level,none,120);add(level,tone,12);add(level,none,118);check(said(level)==0&&level.Heard&&!level.Unheard&&!level.Empty,"a test recording with one word");
  // The bar. -20 dB is two thirds of it. It can be read for a second, then it falls.
  level=new(input:true);add(level,Square(tenth,3277,3277),1);check(Math.Abs(level.Level-2/3d)<.001,"the level: "+level.Level);
  add(level,none,10);check(Math.Abs(level.Level-2/3d)<.001,"the level cannot be read");add(level,none,5);check(level.Level==0,"the level does not fall");
  // Too loud is what is at the limit for a second, on one side of the zero line as well. A peak now and then is not, nor is what PaxCue plays itself.
  level=new(input:true);add(level,full,10);check(!level.TooLoud,"a short peak");add(level,full,1);check(level.TooLoud&&level.Level>.999,"too loud");
  add(level,tone,90);check(level.TooLoud,"it cannot be read");add(level,tone,20);check(!level.TooLoud,"it does not end");
  level=new(input:true);add(level,Square(tenth,20_000,20_000,15_000),11);check(level.TooLoud,"cut off on one side");
  level=new(input:true);for(int i=0;i<30;i++){add(level,tone,9);add(level,full,1);check(!level.TooLoud,"a peak every second");}
  level=new(input:true);add(level,full,50,own:full);check(!level.TooLoud,"a loud song is blamed on the input");level=new(input:false);add(level,full,50);check(!level.TooLoud,"PaxCue's own sound alone is too loud");
  // It takes no memory and changes nothing, and no size of a block stops it.
  level=new(input:true);var before=(byte[])tone.Clone();level.Add(tone,tone);long used=GC.GetAllocatedBytesForCurrentThread();
  for(int i=0;i<3000;i++)level.Add(tone,i%3==0?none:tone,i%2==0);_=level.Level;_=level.Quiet;_=level.Silent;used=GC.GetAllocatedBytesForCurrentThread()-used;
  check(used==0&&tone.AsSpan().SequenceEqual(before),"measuring took "+used+" bytes or changed the sound");level.Add(default);level.Add(new byte[3],new byte[1]);level.Add(new byte[8],new byte[4]);
 }
}
