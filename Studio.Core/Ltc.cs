namespace Studio.Core;
/// <summary>SMPTE linear timecode, the sound track many playback rigs use to keep lights, video and slides together.</summary>
public static class LtcEncoder{
 public static bool[] Frame(MtcTime t){
  var b=new bool[80];void put(int at,int size,int v){for(int i=0;i<size;i++)b[at+i]=(v>>i&1)!=0;}
  put(0,4,t.Frames%10);put(8,2,t.Frames/10);b[10]=t.RateCode==2;put(16,4,t.Seconds%10);put(24,3,t.Seconds/10);put(32,4,t.Minutes%10);put(40,3,t.Minutes/10);put(48,4,t.Hours%10);put(56,2,t.Hours/10);
  put(64,16,0xBFFC);if(b.Count(x=>x)%2!=0)b[t.RateCode==1?59:27]=true;return b;
 }
 /// <summary>16-bit mono sound for a run of frames. Every bit starts with a swing; a one swings again half way.</summary>
 public static short[] Sound(double fromSeconds,int frames,int rateCode,int sampleRate=48000,double level=.5){
  double fps=rateCode switch{0=>24,1=>25,2=>30000d/1001,_=>30};int whole=rateCode==0?24:rateCode==1?25:30;long first=(long)Math.Round(fromSeconds*fps);var result=new short[(int)Math.Round(frames*sampleRate/fps)];short high=(short)(32767*Math.Clamp(level,0,1));bool up=false;int at=0;
  for(int f=0;f<frames;f++){var bits=Frame(Label(first+f,whole,rateCode));for(int i=0;i<80;i++)for(int half=0;half<2;half++){if(half==0||bits[i])up=!up;int end=(int)Math.Round(((f*80+i)*2+half+1)*sampleRate/(fps*160));while(at<end&&at<result.Length)result[at++]=up?high:(short)-high;}}
  return result;
 }
 static MtcTime Label(long n,int whole,int code){
  if(code==2){long d=n/17982,m=n%17982;n+=18*d+(m<2?0:2*((m-2)/1798));}
  return new((int)(n/(whole*3600L)%24),(int)(n/(whole*60)%60),(int)(n/whole%60),(int)(n%whole),code,code==2?29.97:whole);
 }
}
/// <summary>Reads linear timecode from sound, following its speed and level. Says nothing until two frames in a row agree.</summary>
public sealed class LtcDecoder(int sampleRate=48000){
 double bit;bool high,halfOpen;double peak=600;long samples,lastEdge,lastFrame=-1;readonly bool[] ring=new bool[80];int at;long seen;long lastNumber=-10;double frameLength;
 public MtcTime? Push(short sample){
  samples++;double v=sample;peak=Math.Max(300,Math.Max(Math.Abs(v),peak*.99997));double gate=peak*.25;
  if(high?v>=-gate:v<=gate)return null;high=!high;double gap=samples-lastEdge;lastEdge=samples;
  // A bit lasts 1/80 of a frame. Speeds from a third to three times normal are followed.
  double shortest=sampleRate/(30.0*80)/6,longest=sampleRate/(24.0*80)*3;if(gap<shortest||gap>longest){bit=0;halfOpen=false;seen=0;return null;}
  if(bit==0){bit=gap;return null;}
  if(gap<bit*.75){if(gap<bit*.3){bit=0;return null;}if(!halfOpen){halfOpen=true;half=gap;return null;}halfOpen=false;bit=bit*.9+(half+gap)*.1;return Bit(true);}
  if(halfOpen){halfOpen=false;seen=0;}if(gap>bit*1.5){bit=gap;seen=0;return null;}bit=bit*.9+gap*.1;return Bit(false);
 }
 double half;
 bool At(int i)=>ring[(at+i)%80];int Get(int from,int size){int v=0;for(int i=0;i<size;i++)if(At(from+i))v|=1<<i;return v;}
 MtcTime? Bit(bool one){
  ring[at]=one;at=(at+1)%80;if(++seen<80||Get(64,16)!=0xBFFC)return null;
  int f=Get(0,4)+10*Get(8,2),s=Get(16,4)+10*Get(24,3),m=Get(32,4)+10*Get(40,3),h=Get(48,4)+10*Get(56,2);bool drop=At(10);if(Get(0,4)>9||Get(16,4)>9||Get(32,4)>9||Get(48,4)>9||h>23||m>59||s>59||f>29||drop&&m%10!=0&&s==0&&f<2){lastNumber=-10;return null;}
  long length=lastFrame<0?0:samples-lastFrame;lastFrame=samples;if(length>0)frameLength=frameLength==0||Math.Abs(length-frameLength)>frameLength*.2?length:frameLength*.8+length*.2;
  double fps=frameLength>0?sampleRate/frameLength:30;int code=drop?2:fps<24.5?0:fps<27?1:3;int whole=code==0?24:code==1?25:30;if(f>=whole)code=3;long number=((h*60L+m)*60+s)*30+f;bool follows=number>lastNumber&&(number==lastNumber+1||f==0||drop&&f==2);lastNumber=number;
  return follows?new(h,m,s,f,code,code switch{0=>24,1=>25,2=>29.97,_=>30}):null;
 }
}
