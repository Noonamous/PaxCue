using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;

/// <summary>Sound stays with the picture: the clock of a sound card, the reserve of a recording or stream, and the delay. Made-up sound at made-up times. No window, device or process.</summary>
internal static class SoundPaceChecks{
 const int Rate=48_000,Packet=960,Numbers=32_000; // An input is read 20 ms at a time.
 internal static void Run(Action<bool,string> check){Clock(check);Reserve(check);Together(check);Delay(check);Kept(check);}

 // ---- Made-up sound and times ----
 /// <summary>When a sound card hands over each packet, in seconds, and the number of its first sample. The card's clock is off by so many millionths. It gives 50 ms at a time, each up to 4 ms late, and once a second 20 ms late.</summary>
 /// <param name="held">Between these times nothing comes. Then it comes all at once.</param>
 /// <param name="lost">What would have come between these times never comes.</param>
 /// <param name="slip">From this time on everything comes so much later.</param>
 static IEnumerable<(double At,long First)> Card(double seconds,double ppm=0,(double From,double To) held=default,(double From,double To) lost=default,(double From,double By) slip=default){
  double last=0;long given=0,read=0;
  for(int k=0;;k++){
   given+=2400;double at=given/(Rate*(1+ppm/1e6))+.012+k*7919%193/193d*.004+(k%20==19?.02:0);
   if(given>slip.From*Rate)at+=slip.By;if(at>=held.From&&at<held.To)at=held.To;
   last=Math.Max(last,at);if(last>seconds)yield break;
   bool gone=last>=lost.From&&last<lost.To;
   for(;read+Packet<=given;read+=Packet)if(!gone)yield return (last,read);
  }
 }
 static short Number(long sample)=>(short)(sample%Numbers+1);
 /// <summary>Left the number of each sample, so that a gap, a jump and a repeat show. It is never 0, that is silence. Right a slow triangle, so that a click shows.</summary>
 static byte[] Numbered(long first,int frames=Packet){
  var pcm=new byte[4*frames];var to=MemoryMarshal.Cast<byte,short>(pcm.AsSpan());
  for(int i=0;i<frames;i++){int x=(int)((first+i)%Rate);to[2*i]=Number(first+i);to[2*i+1]=(short)(x<Rate/2?x-Rate/4:3*Rate/4-x);}
  return pcm;
 }
 static short Left(byte[] pcm,int frame)=>BitConverter.ToInt16(pcm,4*frame);
 /// <summary>A recording or stream takes its sound picture by picture. Each picture is up to 6 ms late, every hundredth 60 ms.</summary>
 /// <param name="come">A packet comes in, at this time and beginning with this sample.</param>
 /// <param name="before">Whether what came before the first picture is there as well.</param>
 static void Record(PcmFanout.Feed feed,IEnumerable<(double At,long First)> card,Action<double,long> come,double start,double seconds,int fps,bool before,Action<int,byte[]> picture){
  using var next=card.GetEnumerator();bool more=next.MoveNext();
  for(int k=0;;k++){
   double at=start+k/(double)fps+k*91%97/97d*.006+(k%100==99?.06:0);if(at>start+seconds)return;
   for(;more&&next.Current.At<=at;more=next.MoveNext())if(before||next.Current.At>=start)come(next.Current.At,next.Current.First);
   picture(k,feed.Pull(4*(Rate/fps)));
  }
 }
 /// <summary>Hears numbered sound: every pause, every place where the numbers do not go on, and the largest step on the right side.</summary>
 sealed class Ear{
  internal readonly List<(int At,int Length)> Pauses=[];internal int Heard,Jumps,Step;int at;short left,right;
  internal void Hear(byte[] pcm){
   for(int i=0;i<pcm.Length;i+=4,at++){
    short l=BitConverter.ToInt16(pcm,i),r=BitConverter.ToInt16(pcm,i+2);
    if(l!=0){Heard++;if(left!=0){if(l!=left%Numbers+1)Jumps++;Step=Math.Max(Step,Math.Abs(r-right));}}
    else if(Pauses.Count>0&&Pauses[^1].At+Pauses[^1].Length==at)Pauses[^1]=(Pauses[^1].At,Pauses[^1].Length+1);
    else Pauses.Add((at,1));
    left=l;right=r;
   }
  }
 }

 // ---- The clock of a sound card ----
 sealed class Played{internal int Packets,Same,Shortest=int.MaxValue,Longest,Turns;internal long Came,Handed;internal double Rough;}
 /// <summary>What the clock hands on of a sound. The right side is the left one turned around.</summary>
 /// <param name="begin">So many seconds ago the input was started.</param>
 static Played Through(IEnumerable<(double At,long First)> card,Func<long,short> sound,long second=10_000_000,double begin=0){
  var clock=new SoundClock(second);var played=new Played();double twice=2*Math.Cos(2*Math.PI/100);int before=0,last=0;long n=0;
  if(begin>0)clock.Take(new byte[4*Packet],0);
  foreach(var (at,first) in card){
   var packet=new byte[4*Packet];var to=MemoryMarshal.Cast<byte,short>(packet.AsSpan());
   for(int i=0;i<Packet;i++){to[2*i]=sound(first+i);to[2*i+1]=(short)-to[2*i];}
   var given=clock.Take(packet,(long)((begin+at)*second));int frames=given.Length/4;
   played.Packets++;if(ReferenceEquals(given,packet))played.Same++;played.Came+=Packet;played.Handed+=frames;
   played.Shortest=Math.Min(played.Shortest,frames);played.Longest=Math.Max(played.Longest,frames);
   for(int i=0;i<given.Length;i+=4,n++){
    int now=BitConverter.ToInt16(given,i);if(Math.Abs(now+BitConverter.ToInt16(given,i+2))>1)played.Rough=double.MaxValue;
    // In an even tone every sample follows from the two before it.
    if(n>1)played.Rough=Math.Max(played.Rough,Math.Abs(now-twice*last+before));
    if(n>0&&(now>0)!=(last>0))played.Turns++;
    before=last;last=now;
   }
  }
  return played;
 }
 static void Clock(Action<bool,string> check){
  short tone(long at)=>(short)Math.Round(8000*Math.Sin(2*Math.PI*(at%100)/100));
  short square(long at)=>(short)(at/24%2==0?32_767:-32_767);
  // Sound at the right speed goes on untouched, whatever happens on its way.
  var calm=Through(Card(60),tone);check(calm.Packets>2900&&calm.Same==calm.Packets,"sound at the right speed was changed");
  calm=Through(Card(60,held:(20,20.3),lost:(40,40.2)),tone);check(calm.Same==calm.Packets,"sound that was held up or lost was taken for a wrong clock");
  foreach(int ppm in new[]{300,-300}){
   string at=" at "+ppm+" millionths";
   var bent=Through(Card(45,ppm),tone);long corrected=(bent.Came-bent.Handed)*Math.Sign(ppm);
   check(corrected is >400 and <650&&bent.Same>bent.Packets/2,"not corrected"+at+": "+corrected+" samples, "+bent.Same+" of "+bent.Packets+" packets untouched");
   check(bent.Rough<5,"the correction can be heard"+at+": "+bent.Rough);
   check(bent.Shortest>=952&&bent.Longest<=968,"a packet is too short or too long"+at+": "+bent.Shortest+" to "+bent.Longest);
   var loud=Through(Card(30,ppm),square);check(loud.Same<loud.Packets&&Math.Abs(loud.Turns-loud.Came/24)<=2,"the loudest sound turns over"+at+": "+loud.Turns+" turns instead of "+loud.Came/24);
  }
  // A difference is made up for once.
  foreach(double by in new[]{.005,-.005}){
   var slipped=Through(Card(60,slip:(20,by)),tone);long more=slipped.Handed-slipped.Came;int touched=slipped.Packets-slipped.Same;
   check(Math.Abs(more-by*Rate)<=20&&touched is >200 and <300,"5 ms are made up for by "+more+" samples in "+touched+" packets");
  }
  // The finer ticks of a Mac, two days after the start.
  var late=Through(Card(45,300),tone,1_000_000_000,192_140);check(late.Same<late.Packets&&late.Rough<5,"nothing is corrected any more after two days");
 }

 // ---- The reserve ----
 static void Reserve(Action<bool,string> check){
  const int goal=Rate/25; // 40 ms
  using(var hub=new PcmFanout(paced:true)){
   // The first picture. Older sound is left out, 40 ms stay behind, and nothing of it counts as missing.
   using var feed=hub.Subscribe();for(int i=0;i<150;i++)hub.Publish(Numbered(i*Packet));
   var pcm=feed.Pull(4*1600);
   check(Left(pcm,0)==Number(150*Packet-goal-1600)&&Left(pcm,1599)==Number(150*Packet-goal-1)&&feed.Buffered==4*goal&&feed.Underrun==0&&feed.Dropped==0,"the first picture does not begin with the newest sound");
   // After a mute it begins anew. There is too little for the picture and the reserve, so silence comes first.
   hub.Flush();hub.Publish(Numbered(200*Packet));pcm=feed.Pull(4*1600);var second=feed.Pull(4*1600);
   check(pcm.All(v=>v==0)&&Left(second,959)==0&&Left(second,960)==Number(200*Packet)&&Left(second,1599)==Number(200*Packet+639)&&feed.Underrun==0&&feed.Dropped==0,"no silence before the first sound after a mute");
   // Two pictures are due at once, and the desk is late by 550 samples more. The reserve stays behind all of it.
   hub.Flush();for(int i=0;i<10;i++)hub.Publish(Numbered((300+i)*Packet));feed.Expect(3750d/Rate);feed.Pull(4*1600);second=feed.Pull(4*1600);
   check(Left(second,1599)==Number(310*Packet-goal-551)&&feed.Buffered==4*(goal+550)&&feed.Underrun==0&&feed.Dropped==0,"two pictures at once take the reserve");
  }
  using(var hub=new PcmFanout(paced:true)){
   // With every picture 10 samples too few come. That makes a longer pause now and then, not a hole in every picture.
   using var feed=hub.Subscribe();var ear=new Ear();long next=1600+goal;hub.Publish(Numbered(0,(int)next));ear.Hear(feed.Pull(4*1600));
   for(int i=0;i<600;i++,next+=1590){hub.Publish(Numbered(next,1590));ear.Hear(feed.Pull(4*1600));}
   check(ear.Pauses.Count==9&&ear.Pauses.All(p=>p.Length==490)&&feed.Underrun==4*9*490&&ear.Jumps==0,"too little sound: "+ear.Pauses.Count+" pauses");
  }
  // Begun at four moments and at every speed, with or without sound from before: nothing is missing, nothing comes twice. At about every fourth other moment, mostly just after the card has handed over its sound, one or two short pauses are possible.
  foreach(int fps in new[]{30,24,15,12})foreach(int moment in new[]{0,14,28,42})foreach(bool before in new[]{false,true}){
   using var hub=new PcmFanout(paced:true);using var feed=hub.Subscribe();var ear=new Ear();
   Record(feed,Card(15),(_,first)=>hub.Publish(Numbered(first)),2+moment/1000d,12,fps,before,(_,pcm)=>ear.Hear(pcm));
   int silence=ear.Pauses.Sum(p=>p.Length);
   check(ear.Jumps==0&&ear.Heard>11*Rate&&ear.Pauses.All(p=>p.At==0)&&silence==(before?0:Rate/fps+goal)&&feed.Underrun==0&&feed.Dropped==0,
    "sound is missing at "+fps+" pictures a second, begun "+moment+" ms later: "+ear.Pauses.Count+" pauses, "+ear.Jumps+" jumps");
  }
  foreach(int fps in new[]{30,12}){
   string at=" at "+fps+" pictures a second";
   // The card is held up for 0.3 s, then everything comes at once. That is one pause. Three seconds later the sound is on time again, without a click.
   using(var hub=new PcmFanout(paced:true)){
    using var feed=hub.Subscribe();var ear=new Ear();long came=0;
    Record(feed,Card(27,held:(10,10.3)),(_,first)=>{came+=Packet;hub.Publish(Numbered(first));},2,24,fps,false,(_,pcm)=>ear.Hear(pcm));
    check(ear.Pauses.Count==2&&4*ear.Pauses[1].Length==feed.Underrun,"held-up sound makes more than one pause"+at);
    check(feed.Dropped>0&&feed.Buffered<=4*(goal+Rate/fps+Rate/50+2400)&&came==ear.Heard+(feed.Dropped+feed.Buffered)/4,"held-up sound stays late"+at+": "+feed.Buffered/192+" ms wait");
    check(ear.Step<=20,"a cut can be heard"+at+": "+ear.Step);
   }
   // 0.2 s never come. That is a pause of this length, and nothing is cut out.
   using(var hub=new PcmFanout(paced:true)){
    using var feed=hub.Subscribe();var ear=new Ear();Record(feed,Card(27,lost:(10,10.2)),(_,first)=>hub.Publish(Numbered(first)),2,24,fps,false,(_,pcm)=>ear.Hear(pcm));
    int silence=ear.Pauses.Skip(1).Sum(p=>p.Length);check(ear.Pauses.Count is 2 or 3&&4*silence==feed.Underrun&&silence<Rate/4&&feed.Dropped==0&&ear.Jumps==0,"lost sound makes a wrong pause"+at+": "+silence/48+" ms");
   }
  }
 }

 // ---- From the card into a recording ----
 static void Together(Action<bool,string> check){
  foreach(var (ppm,seconds) in new[]{(100,300),(-100,300),(300,120),(-300,120)}){
   using var input=new AudioInputBus();double time=0,rate=Rate*(1+ppm/1e6),least=double.MaxValue,most=double.MinValue;
   var play=input.StartMadeUp(paced:true,()=>(long)(time*Stopwatch.Frequency));using var feed=input.Subscribe();
   Record(feed,Card(seconds+3,ppm),(at,first)=>{time=at;play(Numbered(first));},2,seconds,30,true,(k,pcm)=>{
    // How old is the last sample of this picture? It cannot be told where the numbers begin again.
    if(k<60||Enumerable.Range(1592,8).Any(i=>Left(pcm,i)!=Left(pcm,i-1)+1))return;
    double at=2+k/30d;long now=(long)(at*rate),last=now-(now-(Left(pcm,1599)-1))%Numbers;double age=at-(last+1)/rate;
    least=Math.Min(least,age);most=Math.Max(most,age);
   });
   check(most>=least&&most-least<.008&&feed.Underrun==0&&feed.Dropped==0,"sound and picture part at "+ppm+" millionths: "+Math.Round(1000*(most-least),1)+" ms in "+seconds+" s, "+feed.Underrun+" bytes missing, "+feed.Dropped+" dropped");
  }
 }

 // ---- The delay ----
 static void Delay(Action<bool,string> check){
  using var input=new AudioInputBus();check(!input.Paced&&input.Delay==0,"timecode is read later than it comes");
  input.Delay=5000;check(input.Delay==SessionPreferences.LongestSoundDelay,"a delay without a limit");input.Delay=-20;check(input.Delay==0,"a delay below nothing");input.Delay=139;check(input.Delay==120,"the delay goes in steps of 20 ms");
  // Every packet holds nothing but its number.
  input.Delay=100;var play=input.StartMadeUp();using var feed=input.Subscribe();short next=0;
  int[] step(int packets){
   var heard=new int[packets];
   for(int i=0;i<packets;i++){
    var packet=new byte[4*Packet];MemoryMarshal.Cast<byte,short>(packet.AsSpan()).Fill(++next);play(packet);
    var pcm=feed.Pull(4*Packet);heard[i]=pcm.AsSpan().SequenceEqual(new byte[4*Packet])?0:MemoryMarshal.Cast<byte,short>(pcm.AsSpan()).ContainsAnyExcept(Left(pcm,0))?-1:Left(pcm,0);
   }
   return heard;
  }
  void expect(int[] numbers,string what){var heard=step(numbers.Length);check(heard.SequenceEqual(numbers),what+": "+string.Join(" ",heard));}
  expect([0,0,0,0,0,1,2,3],"100 ms later");
  input.Delay=160;expect([0,0,0,4,5],"a longer delay does not wait");
  input.Delay=40;expect([12,13],"a shorter delay leaves nothing out");
  input.Delay=0;expect([16,17],"no delay any more");
  // A mute acts at once. What was said before it and during it does not come later.
  input.Delay=100;expect([0,0,0,0,0,18],"100 ms again");
  input.Muted=true;expect([0,0,0],"a mute waits for the delay");input.Muted=false;Thread.Sleep(120); // The first moment after a mute stays silent.
  expect([0,0,0,0,0,27,28],"what was said before or during a mute can be heard after it");
  // A slide mutes in the same way.
  input.SetSlideMute(true);expect([0,0],"a slide's mute waits for the delay");input.SetSlideMute(false);Thread.Sleep(120);expect([0,0,0,0,0,36],"what was said during a slide's mute can be heard after it");
 }

 // ---- It is remembered ----
 static void Kept(Action<bool,string> check){
  static SessionPreferences again(SessionPreferences prefs)=>JsonSerializer.Deserialize<SessionPreferences>(JsonSerializer.Serialize(prefs.Normalize()))!.Normalize();
  check(again(new(SoundDelay:120)).SoundDelay==120&&again(new(SoundDelay:1000)).SoundDelay==1000,"the delay is not remembered");
  check(new int?[]{null,0,-20,1001}.All(ms=>again(new(SoundDelay:ms)).SoundDelay==null)&&!JsonSerializer.Serialize(new SessionPreferences()).Contains("SoundDelay"),"a delay that cannot be is remembered");
 }
}
