namespace Studio.Core;
public enum MotionUnit{Whole,Letter,Word,Line}
public enum MotionEffect{Fade,Rise,Drop,FromLeft,FromRight,Pop,Snow,Twinkle,Bounce}
/// <summary>An entrance: which piece of the object moves at a time, and how each piece arrives.</summary>
public sealed record EntranceMotion(string Name,string Family,MotionUnit Unit,MotionEffect Effect);
public static class Motions{
 // The first five names predate the catalog and keep their own drawing code. Names are saved in workspaces: never rename one.
 public static readonly string[] Classic=["None","Fade in","Slide up","Typewriter","Scroll"];
 public static readonly EntranceMotion[] Entrances=[
  new("Rise in","Whole object",MotionUnit.Whole,MotionEffect.Rise),new("Drop in","Whole object",MotionUnit.Whole,MotionEffect.Drop),new("Slide in from left","Whole object",MotionUnit.Whole,MotionEffect.FromLeft),new("Slide in from right","Whole object",MotionUnit.Whole,MotionEffect.FromRight),new("Zoom in","Whole object",MotionUnit.Whole,MotionEffect.Pop),
  new("Lines fade in","Line by line",MotionUnit.Line,MotionEffect.Fade),new("Lines rise","Line by line",MotionUnit.Line,MotionEffect.Rise),new("Lines from left","Line by line",MotionUnit.Line,MotionEffect.FromLeft),new("Lines from right","Line by line",MotionUnit.Line,MotionEffect.FromRight),
  new("Words fade in","Word by word",MotionUnit.Word,MotionEffect.Fade),new("Words rise","Word by word",MotionUnit.Word,MotionEffect.Rise),new("Words drop","Word by word",MotionUnit.Word,MotionEffect.Drop),new("Words pop","Word by word",MotionUnit.Word,MotionEffect.Pop),
  new("Letters fade in","Letter by letter",MotionUnit.Letter,MotionEffect.Fade),new("Letters rise","Letter by letter",MotionUnit.Letter,MotionEffect.Rise),new("Letters pop","Letter by letter",MotionUnit.Letter,MotionEffect.Pop),
  new("Letters snow in","Winter and playful",MotionUnit.Letter,MotionEffect.Snow),new("Words snow in","Winter and playful",MotionUnit.Word,MotionEffect.Snow),new("Letters twinkle","Winter and playful",MotionUnit.Letter,MotionEffect.Twinkle),new("Words twinkle","Winter and playful",MotionUnit.Word,MotionEffect.Twinkle),new("Letters bounce","Winter and playful",MotionUnit.Letter,MotionEffect.Bounce),new("Words bounce","Winter and playful",MotionUnit.Word,MotionEffect.Bounce)];
 /// <summary>How an object leaves when its slide is replaced or cleared. Each runs the matching entrance backwards.</summary>
 public static readonly EntranceMotion[] ExitMotions=[
  new("Fade out","Whole object",MotionUnit.Whole,MotionEffect.Fade),new("Rise out","Whole object",MotionUnit.Whole,MotionEffect.Drop),new("Fall out","Whole object",MotionUnit.Whole,MotionEffect.Rise),new("Leave to left","Whole object",MotionUnit.Whole,MotionEffect.FromLeft),new("Leave to right","Whole object",MotionUnit.Whole,MotionEffect.FromRight),new("Shrink out","Whole object",MotionUnit.Whole,MotionEffect.Pop),
  new("Lines fade out","Line by line",MotionUnit.Line,MotionEffect.Fade),new("Lines leave to left","Line by line",MotionUnit.Line,MotionEffect.FromLeft),new("Words fade out","Word by word",MotionUnit.Word,MotionEffect.Fade),new("Words fall away","Word by word",MotionUnit.Word,MotionEffect.Rise),new("Letters fade out","Letter by letter",MotionUnit.Letter,MotionEffect.Fade),new("Letters drift away","Letter by letter",MotionUnit.Letter,MotionEffect.Snow)];
 public static readonly string[] Exits=["None",..ExitMotions.Select(e=>e.Name)];static readonly Dictionary<string,EntranceMotion> byExit=ExitMotions.ToDictionary(e=>e.Name);
 public static EntranceMotion? FindExit(string? name)=>name!=null&&byExit.TryGetValue(name,out var m)?m:null;public static bool ValidExit(string? name)=>name!=null&&Exits.Contains(name);
 /// <summary>Movement that keeps going while the slide is up.</summary>
 public static readonly string[] Loops=["None","Pulse","Float","Sway","Spin","Glow","Ticker"];
 public static (double Y,double Scale,double Angle,double Opacity) Loop(string name,double age,double period){
  if(name=="None"||!double.IsFinite(age))return(0,1,0,1);double turn=age/period,wave=Math.Sin(turn*2*Math.PI);return name switch{"Pulse"=>(0,1+.06*wave,0,1),"Float"=>(-16*wave,1,0,1),"Sway"=>(0,1,5*wave,1),"Spin"=>(0,1,turn%1*360,1),"Glow"=>(0,1,0,.72+.28*Math.Cos(turn*2*Math.PI)),_=>(0,1,0,1)};
 }
 public static readonly string[] Names=[..Classic,..Entrances.Select(e=>e.Name)];
 static readonly Dictionary<string,EntranceMotion> byName=Entrances.ToDictionary(e=>e.Name);
 public static EntranceMotion? Find(string? name)=>name!=null&&byName.TryGetValue(name,out var m)?m:null;
 public static bool Valid(string? name)=>name!=null&&Names.Contains(name);
 public static string Family(string name)=>Find(name)?.Family??(name=="None"?"":"Classic");
 public static double Smooth(double t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
 /// <summary>Progress of one piece. The first starts at once, the last lands exactly when the whole animation ends.</summary>
 public static double Piece(double progress,int index,int count){
  if(count<=1)return Math.Clamp(progress,0,1);double share=Math.Clamp(3d/count,.12,.6);double start=index*(1-share)/(count-1);return Math.Clamp((progress-start)/share,0,1);
 }
 /// <summary>Offset in pixels, scale and opacity at a point in the entrance. At 1 the piece is exactly at rest.</summary>
 public static (double X,double Y,double Scale,double Opacity) At(MotionEffect effect,double progress,double distance){
  double p=Math.Clamp(progress,0,1),rest=Math.Pow(1-p,3);return effect switch{MotionEffect.Rise=>(0,distance*rest,1,Smooth(p)),MotionEffect.Drop=>(0,-distance*rest,1,Smooth(p)),MotionEffect.FromLeft=>(-distance*rest,0,1,Smooth(p)),MotionEffect.FromRight=>(distance*rest,0,1,Smooth(p)),MotionEffect.Pop=>(0,0,1-.35*rest,Smooth(p)),MotionEffect.Snow=>(Math.Sin((1-p)*Math.PI*3)*distance*.35*(1-p),-distance*1.6*(1-p)*(1-p),1,Smooth(p*1.4)),MotionEffect.Twinkle=>(0,0,1+.3*Math.Sin(p*Math.PI*3)*(1-p),Math.Clamp(Smooth(p)*(1-.45*(1-p)*(1+Math.Cos(p*Math.PI*6))),0,1)),MotionEffect.Bounce=>(0,-distance*Math.Abs(Math.Cos(p*Math.PI*2.5))*(1-p)*(1-p),1,Smooth(p*2)),_=>(0,0,1,Smooth(p))};
 }
 public static (int Start,int Length)[] Words(string text){
  var found=new List<(int,int)>();int start=-1;for(int i=0;i<=text.Length;i++){bool gap=i==text.Length||char.IsWhiteSpace(text[i]);if(gap&&start>=0){found.Add((start,i-start));start=-1;}else if(!gap&&start<0)start=i;}return found.ToArray();
 }
 // Scripts whose letters join or reorder would be torn apart letter by letter, so those move by word.
 static bool Joined(char c)=>c is >='\u0590' and <='\u08FF' or >='\u0900' and <='\u0DFF' or >='\u0E00' and <='\u109F' or >='\u1780' and <='\u18AF' or >='\uFB1D' and <='\uFDFF' or >='\uFE70' and <='\uFEFC';
 public static (int Start,int Length)[] Letters(string text){
  if(text.Any(Joined))return Words(text);var at=System.Globalization.StringInfo.ParseCombiningCharacters(text);var found=new List<(int,int)>();
  for(int i=0;i<at.Length;i++){int end=i+1<at.Length?at[i+1]:text.Length;if(!char.IsWhiteSpace(text[at[i]]))found.Add((at[i],end-at[i]));}return found.ToArray();
 }
 static readonly (TransitionKind Kind,string Name,string Family)[] transitions=[
  (TransitionKind.Cut,"Cut","Simple"),(TransitionKind.Dissolve,"Dissolve","Simple"),(TransitionKind.FadeThrough,"Fade out, then in","Simple"),
  (TransitionKind.SoftWipe,"Soft wipe","Wipe"),(TransitionKind.WipeLeft,"Wipe from left","Wipe"),(TransitionKind.WipeRight,"Wipe from right","Wipe"),(TransitionKind.WipeUp,"Wipe from bottom","Wipe"),(TransitionKind.WipeDown,"Wipe from top","Wipe"),
  (TransitionKind.PushLeft,"Push left","Move"),(TransitionKind.PushRight,"Push right","Move"),(TransitionKind.PushUp,"Push up","Move"),(TransitionKind.PushDown,"Push down","Move"),(TransitionKind.CoverLeft,"Cover left","Move"),(TransitionKind.CoverUp,"Cover up","Move"),(TransitionKind.RevealLeft,"Uncover left","Move"),
  (TransitionKind.ZoomIn,"Zoom in","Shape"),(TransitionKind.ZoomOut,"Zoom out","Shape"),(TransitionKind.CircleOpen,"Circle open","Shape"),(TransitionKind.SplitOpen,"Open from middle","Shape"),(TransitionKind.Blinds,"Blinds","Shape")];
 public static IReadOnlyList<(TransitionKind Kind,string Name,string Family)> Transitions=>transitions;
 public static string Label(TransitionKind kind)=>transitions.First(t=>t.Kind==kind).Name;
}
