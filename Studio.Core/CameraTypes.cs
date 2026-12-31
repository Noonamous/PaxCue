namespace Studio.Core;

/// <summary>One way in which a camera can deliver its picture: its place in the camera's own list, its size, pictures a second, and how it is compressed.</summary>
/// <param name="Packing">0 is not compressed. 1 is each picture by itself, as MJPG. 2 is one made from another, as H.264, which arrives later.</param>
internal readonly record struct CameraType(int Index,int Width,int Height,double Rate,int Packing);

/// <summary>
/// Chooses what a camera is asked for. The worker and the desk's checks compile this one file.
/// <para>What counts is the picture that arrives: the largest that fits into the wish. A camera that only offers more is scaled down to it. Nothing is ever enlarged.</para>
/// </summary>
internal static class CameraTypes{
 /// <summary>So many pictures a second reach the screens. A faster source keeps an even beat: every second or third picture.</summary>
 internal const int Fastest=30;
 internal static int Every(double rate)=>rate is >0 and <10_000?Math.Max(1,(int)Math.Round(rate/Fastest)):1;
 /// <summary>The size that arrives: the camera's own, or scaled down to fit into the wish.</summary>
 internal static (int Width,int Height) Arrives(int width,int height,int wide,int high){
  if(width<=wide&&height<=high)return(width,height);
  double fit=Math.Min((double)wide/width,(double)high/height);
  return(Math.Max(16,(int)Math.Round(width*fit)&~1),Math.Max(16,(int)Math.Round(height*fit)&~1));
 }
 internal static CameraType? Best(IEnumerable<CameraType> offered,int wide,int high){
  CameraType? best=null;
  foreach(var one in offered)
   if(one.Width>=16&&one.Height>=16&&(best is not CameraType known||Better(one,known)))best=one;
  return best;
  bool Better(CameraType one,CameraType other){
   // Movement first. Over a slow cable cameras offer their largest pictures only 5 or 10 times a second.
   int order=Motion(one).CompareTo(Motion(other));
   if(order==0)order=Seen(one).CompareTo(Seen(other));
   // The same picture for less work: not scaled down, then the beat closest to 30 on the screens, then no pictures that would only be left out, then compressed as little as possible.
   if(order==0)order=Area(other).CompareTo(Area(one));
   if(order==0)order=Away(other).CompareTo(Away(one));
   if(order==0)order=other.Rate.CompareTo(one.Rate);
   if(order==0)order=other.Packing.CompareTo(one.Packing);
   return order>0;
  }
  static int Motion(CameraType one)=>one.Rate>=23.5?2:one.Rate>=14.5?1:0;
  long Seen(CameraType one){var(w,h)=Arrives(one.Width,one.Height,wide,high);return(long)w*h;}
  static long Area(CameraType one)=>(long)one.Width*one.Height;
  static double Away(CameraType one)=>Math.Abs(Math.Round(one.Rate/Every(one.Rate))-Fastest);
 }
}
