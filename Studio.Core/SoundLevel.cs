using System.Runtime.InteropServices;
namespace Studio.Core;

/// <summary>
/// How loud the sound is that one recording or one destination really gets, and for how long there has been none. It is given every block after mixing, reads it and changes nothing.
/// The size of a sound is its swing, half the way from the lowest to the highest sample of a side. A sound card with a constant offset is silent all the same.
/// </summary>
/// <param name="input">The local input was chosen for it.</param>
/// <param name="known">Something else that is being recorded or sent has already heard this input.</param>
internal sealed class SoundLevel(bool input,bool known=false){
 const int Second=48_000*4; // 48 kHz, two sides, 16 bit.
 /// <summary>-60 dB. The noise of a quiet line is below it, a room with an open microphone above it.</summary>
 internal const int Floor=33;
 /// <summary>So many seconds without a sound are a fault. Once the input was heard it takes longer, because a prayer can be silent.</summary>
 internal const int First=20,Later=180;
 readonly int[] top=new int[3]; // The largest swing in this half second and in the two before it.
 int cell,full,clipped,run,fed,hot;long taken,quiet,sounded,heard,unheard; // Bytes, except full, which counts samples, and clipped, which counts half seconds.
 internal bool Input=>input;
 /// <param name="mix">What is recorded or sent.</param>
 /// <param name="own">PaxCue's own sound in it. The rest is what the local input adds.</param>
 /// <param name="expected">There should be a sound. Nobody has muted it.</param>
 internal void Add(ReadOnlySpan<byte> mix,ReadOnlySpan<byte> own=default,bool expected=true){
  if(cell>=Second/2){
   clipped=full>cell/200?clipped+1:0;if(clipped>1)hot=10*Second; // More than one sample in a hundred, for a second.
   (top[2],top[1],top[0])=(top[1],top[0],0);cell=full=0;
  }
  var all=MemoryMarshal.Cast<byte,short>(mix);var app=MemoryMarshal.Cast<byte,short>(own);
  int size=Swing(all,default),added=input?Swing(all,app):size;
  taken+=mix.Length;cell+=mix.Length;top[0]=Math.Max(top[0],size);hot=Math.Max(0,hot-mix.Length);
  if(size>=Floor)sounded+=mix.Length;
  if(added>=Floor)heard+=mix.Length;else if(expected)unheard+=mix.Length;
  // A quarter of a second in one go is a sound. A click is not.
  run=size>=Floor?Math.Min(run+mix.Length,Second/4):Math.Max(run-mix.Length,0);
  fed=added>=Floor?Math.Min(fed+mix.Length,Second/4):Math.Max(fed-mix.Length,0);
  quiet=expected&&run<Second/4?quiet+mix.Length:0;
  // Only what the input causes is too loud. A song that was made that loud is no fault.
  if(input&&size>16_000)for(int i=0;i<all.Length;i++)if((all[i]==short.MaxValue||all[i]<=-short.MaxValue)&&Math.Abs(all[i]-(i<app.Length?app[i]:0))>=Floor)full++;
 }
 /// <summary>The larger of both sides, after something was taken away.</summary>
 static int Swing(ReadOnlySpan<short> all,ReadOnlySpan<short> less){
  int most=0;
  for(int side=0;side<2;side++){
   int low=int.MaxValue,high=int.MinValue;
   for(int i=side;i<all.Length;i+=2){int at=all[i]-(i<less.Length?less[i]:0);if(at<low)low=at;if(at>high)high=at;}
   if(high>low)most=Math.Max(most,(high-low+1)/2);
  }
  return most;
 }
 int Wait=>known||Heard?Later:First;
 /// <summary>The loudest of the last second or a little more: 0 below -60 dB, 1 at full scale.</summary>
 internal double Level{get{int most=Math.Max(top[0],Math.Max(top[1],top[2]));return most<Floor?0:Math.Clamp(1+Math.Log10(most/32768d)/3,0,1);}}
 internal bool TooLoud=>hot>0;
 /// <summary>There is sound from what was chosen. PaxCue's own beside a silent local input is not meant.</summary>
 internal bool Sounds=>fed>0;
 /// <summary>For how long there has been no sound although there should be one.</summary>
 internal TimeSpan Quiet=>TimeSpan.FromSeconds(quiet/Second);
 /// <summary>For so long that it has to be said.</summary>
 internal bool Silent=>quiet>=(long)Wait*Second;
 /// <summary>For a while, remarkable or not.</summary>
 internal bool Still=>quiet>=(long)First*Second;
 /// <summary>The input was heard, for a second in all.</summary>
 internal bool Heard=>input&&heard>=Second;
 /// <summary>The input was on for long enough and never heard. PaxCue's own sound can hide that.</summary>
 internal bool Unheard=>input&&!Heard&&unheard>=(long)Wait*Second;
 /// <summary>The input was never heard in what is long enough to judge, be it silent or muted. For the end of a recording.</summary>
 internal bool Missed=>input&&!Heard&&taken>=(long)Wait*Second;
 /// <summary>Nothing at all, in what is long enough to judge.</summary>
 internal bool Empty=>sounded<Second&&taken>=(long)First*Second;
}
