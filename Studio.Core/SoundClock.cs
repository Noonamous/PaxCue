using System.Runtime.InteropServices;
namespace Studio.Core;

/// <summary>
/// Keeps the sound of one source at this computer's time. A sound card counts its 48,000 samples a second by a clock of its own, the pictures are taken by another. In a long service the two part so far that everybody sees it, and the queue between them runs over or dry.
/// How late the sound comes is measured where it arrives. Only the earliest packet of some seconds counts, because all others were held up on their way. What the card has gained or lost is taken out or put in by playing a thousandth faster or slower for a few seconds. Nobody hears that. Every other packet goes on untouched.
/// </summary>
/// <param name="second">So many ticks are a second of the clock that the times are read from.</param>
internal sealed class SoundClock(long second){
 const int Rate=48_000;
 /// <summary>In samples. A difference below 2 ms is left alone. More than 15 ms since the last measurement is no clock: sound was lost or held back, and the queues behind deal with that.</summary>
 internal const int Small=96,Jump=720;
 const int First=5*Rate,Window=10*Rate;
 bool running;long began,handed,least=long.MaxValue,until=First;long? usual;
 int owed; // Samples still to be taken out. Below zero they are to be put in.

 /// <summary>What is handed on for a packet that has just come in.</summary>
 /// <param name="now">The time at which it came in.</param>
 internal byte[] Take(byte[] packet,long now){
  if(!running)(running,began)=(true,now);
  bool bending=owed!=0;var given=bending?Bend(packet):packet;if(!bending)Remember(packet);
  handed+=given.Length/4;long past=now-began,at=past/second*Rate+past%second*Rate/second;
  // While something is taken out or put in, nothing is measured. Afterwards it begins anew.
  if(bending){if(owed==0)(least,until)=(long.MaxValue,at+Window);return given;}
  least=Math.Min(least,at-handed);if(at<until)return given;
  if(usual is not {} was||Math.Abs(least-was)>Jump)usual=least;
  else if(Math.Abs(least-was)>Small)owed=(int)(was-least);
  (least,until)=(long.MaxValue,at+Window);return given;
 }

 // ---- A thousandth faster or slower ----
 // Between two samples there are 1024 steps. The value at a step is made of the 8 samples before it and the 8 after it. Each sample goes one step further away from its place, or one less far, until a whole one is gone or has been added.
 const int Steps=1024,Before=7,Taps=16;
 static readonly double[] Weights=Prepare();
 short[] near=new short[2*Before]; // The last samples that were handed on and, while bending, those that wait for the ones behind them.
 int step;
 static double[] Prepare(){
  var all=new double[Steps*Taps];
  for(int s=0;s<Steps;s++){
   double sum=0;
   for(int i=0;i<Taps;i++){
    double x=i-Before-s/(double)Steps,u=x/(Taps/2); // sin(x)/x, faded out to both sides.
    double w=Math.Abs(u)>=1?0:(x==0?1:Math.Sin(Math.PI*x)/(Math.PI*x))*(.42+.5*Math.Cos(Math.PI*u)+.08*Math.Cos(2*Math.PI*u));
    all[s*Taps+i]=w;sum+=w;
   }
   for(int i=0;i<Taps;i++)all[s*Taps+i]/=sum;
  }
  return all;
 }
 void Remember(byte[] packet){
  var last=MemoryMarshal.Cast<byte,short>(packet);int n=Math.Min(last.Length,near.Length);
  near.AsSpan(n).CopyTo(near);last[^n..].CopyTo(near.AsSpan(near.Length-n));
 }
 byte[] Bend(byte[] packet){
  var came=MemoryMarshal.Cast<byte,short>(packet);var all=new short[near.Length+came.Length];near.CopyTo(all,0);came.CopyTo(all.AsSpan(near.Length));
  int frames=all.Length/2,at=Before,made=0;var bent=new short[2*(frames+frames/Steps+2)];
  while(owed!=0&&at+Taps-Before<=frames){
   var weights=Weights.AsSpan(step*Taps,Taps);double left=0,right=0;
   for(int i=0,j=2*(at-Before);i<Taps;i++,j+=2){left+=weights[i]*all[j];right+=weights[i]*all[j+1];}
   bent[2*made]=Whole(left);bent[2*made+1]=Whole(right);made++;at++;
   if(owed>0){if(++step==Steps){step=0;at++;owed--;}}
   else{if(step==0){step=Steps;at--;}if(--step==0)owed++;}
  }
  if(owed==0){all.AsSpan(2*at).CopyTo(bent.AsSpan(2*made));made+=frames-at;at=frames;}
  near=all[(2*(at-Before))..];
  return MemoryMarshal.AsBytes(bent.AsSpan(0,2*made)).ToArray();
 }
 static short Whole(double value)=>(short)Math.Clamp(Math.Round(value),short.MinValue,short.MaxValue);
}
