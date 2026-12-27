using System.Globalization;
namespace Studio.Core;
public enum PathVerb{Move,Line,Curve,Close}
public readonly record struct PathStep(PathVerb Verb,double X=0,double Y=0,double X1=0,double Y1=0,double X2=0,double Y2=0);
/// <summary>Drawn lines and curves. Points are fractions of the object's box, so a drawing scales with it. Only absolute M, L, C and Z are allowed.</summary>
public static class PathShape{
 public static PathStep[] Parse(string text){
  if(string.IsNullOrWhiteSpace(text)||text.Length>20000)throw new InvalidDataException("Invalid drawing");
  var t=text.Split([' ',',','\n','\r','\t'],StringSplitOptions.RemoveEmptyEntries);var steps=new List<PathStep>();int i=0;bool open=false;
  double number(){if(i>=t.Length||!double.TryParse(t[i++],NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||!double.IsFinite(v)||v is < -4 or >5)throw new InvalidDataException("Invalid drawing point");return v;}
  while(i<t.Length){
   var verb=t[i++];if(steps.Count>=3000||verb!="M"&&!open)throw new InvalidDataException("Invalid drawing");
   switch(verb){
    case "M":steps.Add(new(PathVerb.Move,number(),number()));open=true;break;
    case "L":steps.Add(new(PathVerb.Line,number(),number()));break;
    case "C":{double a=number(),b=number(),c=number(),d=number();steps.Add(new(PathVerb.Curve,number(),number(),a,b,c,d));break;}
    case "Z":steps.Add(new(PathVerb.Close));open=false;break;
    default:throw new InvalidDataException("Invalid drawing command");
   }
  }
  if(steps.Count<2)throw new InvalidDataException("A drawing needs at least two points");return steps.ToArray();
 }
 public static bool Valid(string text){try{Parse(text);return true;}catch(InvalidDataException){return false;}}
 static string N(double v)=>Math.Round(v,4).ToString(CultureInfo.InvariantCulture);
 /// <summary>Drops points that add nothing, keeping the drawn line within the tolerance.</summary>
 public static (double X,double Y)[] Simplify((double X,double Y)[] p,double tolerance){
  if(p.Length<3)return p;var keep=new bool[p.Length];keep[0]=keep[^1]=true;var work=new Stack<(int A,int B)>();work.Push((0,p.Length-1));
  while(work.Count>0){var (a,b)=work.Pop();double far=0;int at=-1;double dx=p[b].X-p[a].X,dy=p[b].Y-p[a].Y,len=Math.Sqrt(dx*dx+dy*dy);
   for(int i=a+1;i<b;i++){double d=len<1e-9?Math.Sqrt(Math.Pow(p[i].X-p[a].X,2)+Math.Pow(p[i].Y-p[a].Y,2)):Math.Abs(dy*(p[i].X-p[a].X)-dx*(p[i].Y-p[a].Y))/len;if(d>far){far=d;at=i;}}
   if(at>0&&far>tolerance){keep[at]=true;work.Push((a,at));work.Push((at,b));}}
  return p.Where((_,i)=>keep[i]).ToArray();
 }
 public sealed record Anchor(double X,double Y,double HandleX=0,double HandleY=0);
 /// <summary>Builds a drawing from canvas points. Each anchor may carry a handle that bends the line on both sides of it.</summary>
 public static Element FromAnchors(IReadOnlyList<Anchor> a,bool closed,string color,double width,string? fill=null){
  if(a.Count<2)throw new InvalidDataException("Draw at least two points.");
  double left=a.Min(p=>p.X-Math.Abs(p.HandleX)),top=a.Min(p=>p.Y-Math.Abs(p.HandleY)),w=Math.Max(8,a.Max(p=>p.X+Math.Abs(p.HandleX))-left),h=Math.Max(8,a.Max(p=>p.Y+Math.Abs(p.HandleY))-top);
  string at(double x,double y)=>N((x-left)/w)+" "+N((y-top)/h);var b=new System.Text.StringBuilder("M "+at(a[0].X,a[0].Y));
  void to(Anchor p,Anchor q)=>b.Append(p.HandleX==0&&p.HandleY==0&&q.HandleX==0&&q.HandleY==0?" L "+at(q.X,q.Y):" C "+at(p.X+p.HandleX,p.Y+p.HandleY)+" "+at(q.X-q.HandleX,q.Y-q.HandleY)+" "+at(q.X,q.Y));
  for(int i=1;i<a.Count;i++)to(a[i-1],a[i]);if(closed){to(a[^1],a[0]);b.Append(" Z");}
  return new(Guid.NewGuid(),ShapeType.Path,b.ToString(),left,top,w,h,closed?fill??color:"#00000000",Decoration:new Decoration(color,width));
 }
 /// <summary>A freehand stroke, thinned and rounded so it stays light to draw.</summary>
 public static Element Freehand((double X,double Y)[] points,string color,double width){
  var p=Simplify(points,2.5);if(p.Length<2)throw new InvalidDataException("Drag to draw a line.");
  return FromAnchors(p.Select((q,i)=>i==0||i==p.Length-1?new Anchor(q.X,q.Y):new Anchor(q.X,q.Y,(p[i+1].X-p[i-1].X)/6,(p[i+1].Y-p[i-1].Y)/6)).ToArray(),false,color,width);
 }
}
