using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Studio.Core;
// Moving backgrounds that a person makes: colors, strokes painted by hand and a few textures, all kept as
// plain layers. Nothing here needs Windows. A design is copied onto each slide that uses it, so what is on
// screen never changes while somebody is still working on the design.
/// <summary>A place somebody rubbed out of a layer.</summary>
public sealed record LivingCut(string Path,double Size);
/// <summary>One thing in a background: a stroke somebody painted (Path is set), a texture that fills the screen, or a photo.</summary>
public sealed record LivingLayer(Guid Id,string Kind,string Color,double Amount=.6,double Size=.5,double Speed=.5,string Move="Sway",string? Path=null,bool Hidden=false,
 [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]string? Color2=null,string Blend="Light",[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]int Mirror=0,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]string? Guide=null,
 [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]double Beat=0,string When="Always",[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]bool Clip=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]string? Shape=null,
 [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]LivingCut[]? Cuts=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]string? Picture=null,
 [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]LightPath? Line=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]bool Reverse=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]double? Density=null){
 public const int MostCuts=30;
 public static readonly string[] Brushes=["Ribbon","Glow","Sparks","Smoke","Fire","Ink","Bristle","Stream","Strings","Veil","Chalk","Stamp","Cutout","Wind","Ripple","Swirl","Shimmer"],Pushes=["Wind","Ripple","Swirl","Shimmer"],
  Textures=["Aurora","Silk","Water","Mist","Rays","Stars","Embers","Soft lights"],Moves=["Still","Sway","Flow","Rise","Breathe","Circle","Fall","Draw","Path"],Blends=["Light","Cover","Shade","Tint"],Whens=["Always","Choruses","Quiet parts","Grows"],
  Shapes=["Dot","Ring","Star","Cross","Petal","Drop","Moon","Snowflake"];
 public static readonly int[] Mirrors=[0,1,2,4,6,8,12,16];public const string Photo="Photo";
 [JsonIgnore] public bool Painted=>Path!=null;
 /// <summary>Moves what is under it instead of adding something of its own.</summary>
 [JsonIgnore] public bool Pushing=>Pushes.Contains(Kind);
 [JsonIgnore] public bool Valid=>Id!=Guid.Empty&&(Kind==Photo?Path==null&&LivingPictures.Named(Picture):Picture==null&&(Painted?Brushes.Contains(Kind)&&LivingPath.Valid(Path!):Textures.Contains(Kind)))&&Moves.Contains(Move)&&LivingColor.Valid(Color)&&(Color2==null||LivingColor.Valid(Color2))&&Part(Amount)&&Part(Size)&&Part(Speed)&&Part(Beat)
  &&(Line==null||Kind=="Strings"&&Line.Valid)&&(Density==null||Part(Density.Value))&&Blends.Contains(Blend)&&Mirrors.Contains(Mirror)&&(Guide==null||LivingPath.Valid(Guide))&&Whens.Contains(When)&&(Shape==null||Shapes.Contains(Shape))&&(Cuts==null||Cuts.Length<=MostCuts&&Cuts.All(c=>c!=null&&Part(c.Size)&&c.Path!=null&&LivingPath.Valid(c.Path)));
 static bool Part(double v)=>double.IsFinite(v)&&v is >=0 and <=1;
}
/// <summary>The last touches over the whole picture, each from 0 to 1.</summary>
public sealed record LivingTouch(double Bloom=0,double Edges=0,double Canvas=0,double Camera=0){
 [JsonIgnore] public bool Valid=>new[]{Bloom,Edges,Canvas,Camera}.All(v=>double.IsFinite(v)&&v is >=0 and <=1);
}
public sealed record LivingDesign(Guid Id,string Name,string MadeBy,string Top,string Bottom,LivingLayer[] Layers,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]LivingTouch? Touch=null,
 [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]int Sky=0,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]bool Hold=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]double? Moment=null){
 public const int MostLayers=60;
 [JsonIgnore] public bool Valid=>Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=80&&MadeBy is{Length:<=80}&&LivingColor.Valid(Top)&&LivingColor.Valid(Bottom)&&Layers is{Length:<=MostLayers}&&Layers.All(l=>l is{Valid:true})&&Layers.Select(l=>l.Id).Distinct().Count()==Layers.Length&&(Moment==null||Moment is >=0 and <=64)&&Sky>=0&&Sky<LightLooks.Skies.Length&&(Touch==null||Touch.Valid);
 static readonly ConditionalWeakTable<LivingDesign,string> marks=new();
 /// <summary>The same words for the same picture, whichever copy of the design it is.</summary>
 [JsonIgnore] public string Mark=>marks.GetValue(this,d=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(d with{Id=Guid.Empty,Name="",MadeBy="",Layers=d.Layers.Select(l=>l with{Id=Guid.Empty}).ToArray()})))[..24]);
}
/// <summary>A photo used in a background, kept inside the show so it travels with it. The id is made from its content.</summary>
public sealed record LivingPicture(string Id,string Data);
/// <summary>Photos used in backgrounds. Slides only name them, so a photo is stored once however many slides show it.</summary>
public static class LivingPictures{
 public const int MostBytes=400_000;
 static readonly System.Collections.Concurrent.ConcurrentDictionary<string,LivingPicture> known=new();static readonly ConditionalWeakTable<LivingPicture,object> seen=new();static readonly Dictionary<string,(int W,int H,byte[] Bgra)?> open=new();
 /// <summary>Reads a JPEG or PNG into plain pixels. The app on each kind of computer supplies this.</summary>
 public static Func<byte[],(int W,int H,byte[] Bgra)?>? Decode;
 public static bool Named(string? id)=>id is{Length:32}&&id.All(Uri.IsHexDigit);
 static string Name(byte[] data)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))[..32];
 static bool Picture(byte[] d)=>d.Length is >100 and <=MostBytes&&(d[0]==0xFF&&d[1]==0xD8||d[0]==0x89&&d[1]==0x50);
 public static string Add(byte[] data){if(!Picture(data))throw new InvalidDataException("That picture cannot be used.");var p=new LivingPicture(Name(data),Convert.ToBase64String(data));known.TryAdd(p.Id,p);seen.TryAdd(p,p);return p.Id;}
 /// <summary>Checks a stored photo against its name and makes it available for drawing.</summary>
 public static bool Admit(LivingPicture? p){
  if(p?.Data==null||!Named(p.Id)||p.Data.Length>MostBytes*4/3+8)return false;if(seen.TryGetValue(p,out _)){known.TryAdd(p.Id,p);return true;}
  try{var data=Convert.FromBase64String(p.Data);if(!Picture(data)||Name(data)!=p.Id)return false;}catch(FormatException){return false;}known.TryAdd(p.Id,p);seen.TryAdd(p,p);return true;
 }
 public static LivingPicture[] For(IEnumerable<LivingDesign> designs)=>designs.SelectMany(d=>d.Layers).Select(l=>l.Picture).OfType<string>().Distinct().Order(StringComparer.Ordinal).Select(id=>known.GetValueOrDefault(id)).OfType<LivingPicture>().ToArray();
 /// <summary>Keeps exactly the photos this show uses inside it.</summary>
 public static Workspace Keep(Workspace d){
  var used=new HashSet<LivingDesign>(ReferenceEqualityComparer.Instance);foreach(var b in d.Backgrounds??[])used.Add(b);foreach(var p in d.Library)foreach(var c in p.Cues)if(c.Visual.BackgroundEffect?.Living is LivingUse u)used.Add(u.Design);
  foreach(var t in d.Themes??[]){if(t.BackgroundEffect?.Living is LivingUse u)used.Add(u.Design);foreach(var x in t.Slides??[])if(x.Visual.BackgroundEffect?.Living is LivingUse v)used.Add(v.Design);}
  var need=For(used);var has=d.Pictures??[];return need.Select(p=>p.Id).SequenceEqual(has.Select(p=>p.Id))?d:d with{Pictures=need.Length==0?null:need};
 }
 public static (int W,int H,byte[] Bgra)? Pixels(string id){
  lock(open){if(open.TryGetValue(id,out var got))return got;if(!known.TryGetValue(id,out var p)||Decode==null)return null;(int,int,byte[])? made=null;try{made=Decode(Convert.FromBase64String(p.Data));}catch(Exception e) when(e is not OutOfMemoryException){}if(open.Count>=8)open.Clear();return open[id]=made;}
 }
}
/// <summary>How a slide uses a design. Tempo 0 follows the song.</summary>
public sealed record LivingUse(LivingDesign Design,string Mood=LivingMood.Follow,bool MatchTheme=false,double Strength=1,double Bpm=0){
 [JsonIgnore] public bool Valid=>Design is{Valid:true}&&LivingMood.Names.Contains(Mood)&&double.IsFinite(Strength)&&Strength is >=.1 and <=1&&double.IsFinite(Bpm)&&(Bpm==0||Bpm is >=30 and <=240);
}
/// <summary>A painted stroke, saved as whole numbers from 0 to 1000 across and down, with how hard the pen pressed when it was lighter than full.</summary>
public static class LivingPath{
 public const int MostPoints=60;
 static readonly ConditionalWeakTable<string,(double X,double Y,double W)[]> read=new();
 public static (double X,double Y,double W)[] Points(string path)=>read.GetValue(path,p=>Parse(p)??[]);
 static (double X,double Y,double W)[]? Parse(string path){
  if(path.Length is 0 or >1500)return null;var made=new List<(double,double,double)>();
  foreach(var pair in path.Split(' ')){var part=pair.Split(',');if(part.Length is not(2 or 3))return null;var n=new int[]{0,0,1000};for(int i=0;i<part.Length;i++)if(!int.TryParse(part[i],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n[i]))return null;if(n[0] is < -200 or >1200||n[1] is < -200 or >1200||n[2] is <0 or >1000)return null;made.Add((n[0]/1000d,n[1]/1000d,n[2]/1000d));}
  return made.Count<=MostPoints?made.ToArray():null;
 }
 static readonly ConditionalWeakTable<string,(double X,double Y,double W)[]> smooth=new();
 /// <summary>The stroke as a flowing curve through its points, without the corners between them.</summary>
 public static (double X,double Y,double W)[] Curve(string path,bool closed=false)=>closed?Bend(Points(path),true):smooth.GetValue(path,p=>Bend(Points(p),false));
 static readonly ConditionalWeakTable<string,(double X,double Y,double W)[]> detailed=new();
 internal static (double X,double Y,double W)[] Fine(string path)=>detailed.GetValue(path,key=>{
  var p=Points(key);bool circle=p.Length>3&&p[0]==p[^1];
  return circle?[..Bend(p[..^1],true,48),p[0]]:Bend(p,false,48);
 });
 static (double X,double Y,double W)[] Bend((double X,double Y,double W)[] p,bool closed,int fine=6){
  if(p.Length<3)return p;int n=p.Length;var made=new List<(double,double,double)>(n*fine+1);(double X,double Y,double W) at(int i)=>closed?p[(i+n)%n]:p[Math.Clamp(i,0,n-1)];
  for(int i=0;i<(closed?n:n-1);i++){var (a,b,c,d)=(at(i-1),at(i),at(i+1),at(i+2));
   // Tangents are held to the shorter neighbour, so a long stretch beside a short one never bulges.
   double ab=Far(a,b),bc=Math.Max(1e-6,Far(b,c)),cd=Far(c,d),m=ab<1e-6?0:Math.Min(1,ab/bc),q=cd<1e-6?0:Math.Min(1,cd/bc),fa=ab<1e-6?0:.5*bc/ab*m,fd=cd<1e-6?0:.5*bc/cd*q;
   (double X,double Y) t1=((c.X-b.X)*.5+(b.X-a.X)*fa,(c.Y-b.Y)*.5+(b.Y-a.Y)*fa),t2=((c.X-b.X)*.5+(d.X-c.X)*fd,(c.Y-b.Y)*.5+(d.Y-c.Y)*fd);
   for(int k=0;k<fine;k++){double t=k/(double)fine,u=t*t,v=u*t,h0=2*v-3*u+1,h1=v-2*u+t,h2=3*u-2*v,h3=v-u;made.Add((h0*b.X+h1*t1.X+h2*c.X+h3*t2.X,h0*b.Y+h1*t1.Y+h2*c.Y+h3*t2.Y,b.W+(c.W-b.W)*t));}}
  if(!closed)made.Add(p[^1]);return made.ToArray();
 }
 static double Far((double X,double Y,double W) a,(double X,double Y,double W) b)=>Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
 public static bool Valid(string path)=>Parse(path)!=null;
 public static string Write(IEnumerable<(double X,double Y,double W)> p)=>string.Join(' ',p.Select(q=>{int part(double v,double low,double high)=>(int)Math.Round(Math.Clamp(v,low,high)*1000);int w=part(q.W,0,1);return string.Create(CultureInfo.InvariantCulture,$"{part(q.X,-.2,1.2)},{part(q.Y,-.2,1.2)}")+(w<1000?","+w.ToString(CultureInfo.InvariantCulture):"");}));
 /// <summary>Keeps the shape of a stroke with as few points as it needs.</summary>
 public static string From(IReadOnlyList<(double X,double Y,double W)> points){
  if(points.Count==0)throw new InvalidDataException("Draw a stroke first.");double slack=.002;var kept=points.ToArray();do{kept=Thin(points,slack);slack*=1.5;}while(kept.Length>MostPoints);return Write(kept);
 }
 /// <summary>A path something travels along, keeping where the hand hurried and where it lingered.</summary>
 public static string Travel(IReadOnlyList<(double X,double Y,double Seconds)> p){
  if(p.Count<2||p[^1].Seconds<=p[0].Seconds)throw new InvalidDataException("Draw a longer path.");int n=48;var made=new (double,double,double)[n];int at=0;
  for(int i=0;i<n;i++){double t=p[0].Seconds+(p[^1].Seconds-p[0].Seconds)*i/(n-1);while(at<p.Count-2&&p[at+1].Seconds<t)at++;double gap=p[at+1].Seconds-p[at].Seconds,k=gap<=0?0:Math.Clamp((t-p[at].Seconds)/gap,0,1);made[i]=(p[at].X+(p[at+1].X-p[at].X)*k,p[at].Y+(p[at+1].Y-p[at].Y)*k,1);}
  return Write(made);
 }
 /// <summary>Turns, resizes or flips a stroke around its own middle, or moves it.</summary>
 public static string Shift(string path,double dx,double dy,double scale=1,double turn=0,bool flip=false){
  const double wide=16d/9;var p=Points(path);double cx=(p.Min(a=>a.X)+p.Max(a=>a.X))/2,cy=(p.Min(a=>a.Y)+p.Max(a=>a.Y))/2,c=Math.Cos(turn)*scale,s=Math.Sin(turn)*scale;
  return Write(p.Select(a=>{double x=(a.X-cx)*wide*(flip?-1:1),y=a.Y-cy;return(cx+dx+(x*c-y*s)/wide,cy+dy+x*s+y*c,a.W);}));
 }
 static (double X,double Y,double W)[] Thin(IReadOnlyList<(double X,double Y,double W)> p,double slack){
  if(p.Count<3)return p.ToArray();var keep=new bool[p.Count];keep[0]=keep[^1]=true;var work=new Stack<(int,int)>();work.Push((0,p.Count-1));
  while(work.Count>0){var (a,b)=work.Pop();double worst=slack;int at=-1;for(int i=a+1;i<b;i++){double d=Away(p[i],p[a],p[b]);if(d>worst){worst=d;at=i;}}if(at>=0){keep[at]=true;work.Push((a,at));work.Push((at,b));}}
  return p.Where((_,i)=>keep[i]).ToArray();
 }
 static double Away((double X,double Y,double W) p,(double X,double Y,double W) a,(double X,double Y,double W) b){double dx=b.X-a.X,dy=b.Y-a.Y,l=dx*dx+dy*dy,t=l==0?0:Math.Clamp(((p.X-a.X)*dx+(p.Y-a.Y)*dy)/l,0,1),x=p.X-a.X-dx*t,y=p.Y-a.Y-dy*t,w=(p.W-a.W-(b.W-a.W)*t)*.08;return Math.Sqrt(x*x+y*y+w*w);}
}
/// <summary>Ruler and compass for a hand that wants them: each turns one drag into a true shape.</summary>
public static class LivingGuide{
 public static readonly string[] Names=["Free hand","Straight line","Circle","Wave","Spiral","Arch"];
 public static (double X,double Y,double W)[] Draw(string name,double x0,double y0,double x1,double y1){
  const double wide=16d/9;double dx=(x1-x0)*wide,dy=y1-y0,far=Math.Sqrt(dx*dx+dy*dy),nx=far==0?0:-dy/far,ny=far==0?0:dx/far;if(far<.004)return[(x0,y0,1)];
  (double,double,double) at(double x,double y)=>(x0+x/wide,y0+y,1);double turn=Math.Atan2(dy,dx);
  return name switch{
   "Circle"=>Enumerable.Range(0,41).Select(i=>at(far*Math.Cos(turn+i*Math.PI/20),far*Math.Sin(turn+i*Math.PI/20))).ToArray(),
   "Wave"=>Enumerable.Range(0,57).Select(i=>{double t=i/56d,up=Math.Sin(t*Math.PI*6)*Math.Min(.09,far*.12);return at(dx*t+nx*up,dy*t+ny*up);}).ToArray(),
   "Spiral"=>Enumerable.Range(0,60).Select(i=>{double t=i/59d,r=far*Math.Pow(t,.8),a=turn+(t-1)*Math.PI*6;return at(r*Math.Cos(a),r*Math.Sin(a));}).ToArray(),
   "Arch"=>Enumerable.Range(0,31).Select(i=>{double t=i/30d,up=Math.Sin(t*Math.PI)*far*.45*(dx>=0?-1:1);return at(dx*t+nx*up,dy*t+ny*up);}).ToArray(),
   _=>[(x0,y0,1),(x1,y1,1)]};
 }
}
/// <summary>Colors as amounts of light, which is how they add up on a screen.</summary>
public readonly record struct LivingColor(double R,double G,double B){
 public static double Light(double v)=>v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
 public static double Shown(double v)=>v<=.0031308?v*12.92:1.055*Math.Pow(v,1/2.4)-.055;
 public double Luminance=>.2126*R+.7152*G+.0722*B;
 public static bool Valid(string? hex)=>hex is{Length:7}&&hex[0]=='#'&&hex.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF")<0;
 /// <summary>Reads #RRGGBB, #AARRGGBB or a color name. Null when it is none of those, or see-through.</summary>
 public static LivingColor? Read(string? text){
  if(string.IsNullOrWhiteSpace(text))return null;var s=text.Trim();if(s.Length==9&&s[0]=='#'){if(!s.AsSpan(1,2).Equals("FF",StringComparison.OrdinalIgnoreCase))return null;s="#"+s[3..];}
  if(Valid(s)){double part(int i)=>Light(Convert.ToInt32(s.Substring(i,2),16)/255d);return new(part(1),part(3),part(5));}
  var named=System.Drawing.Color.FromName(s);return named.IsKnownColor&&named.A==255?new(Light(named.R/255d),Light(named.G/255d),Light(named.B/255d)):null;
 }
 public string Hex{get{static int b(double v)=>(int)Math.Round(Math.Clamp(Shown(Math.Clamp(v,0,1)),0,1)*255);return $"#{b(R):X2}{b(G):X2}{b(B):X2}";}}
 public LivingColor Mix(LivingColor o,double t)=>new(R+(o.R-R)*t,G+(o.G-G)*t,B+(o.B-B)*t);
 public (double H,double S,double L) Hsl(){double r=Shown(R),g=Shown(G),b=Shown(B),max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),l=(max+min)/2,d=max-min;if(d<1e-6)return(0,0,l);double h=max==r?(g-b)/d+(g<b?6:0):max==g?(b-r)/d+2:(r-g)/d+4;return(h/6,d/(1-Math.Abs(2*l-1)),l);}
 public static LivingColor FromHsl(double h,double s,double l){h-=Math.Floor(h);s=Math.Clamp(s,0,1);double a=s*Math.Min(l,1-l);double f(double n){double k=(n+h*12)%12;return Light(Math.Clamp(l-a*Math.Max(-1,Math.Min(Math.Min(k-3,9-k),1)),0,1));}return new(f(0),f(8),f(4));}
}
/// <summary>What the song lends to a background: how strongly it glows and a slight tint.</summary>
public static class LivingMood{
 public const string Follow="Follow the song",AsMade="Keep as made";
 public static readonly string[] Names=[Follow,AsMade,"Calm","Warm","Joyful","Reflective","Powerful"];
 /// <summary>Slow major songs are calm and fast ones joyful. Minor songs are reflective, or powerful when they drive.</summary>
 public static string For(double bpm,string? key){bool minor=System.Text.RegularExpressions.Regex.IsMatch(key??"","^[A-G][#b♯♭]?(m(?!aj)|min)");return minor?bpm>=100?"Powerful":"Reflective":bpm>=112?"Joyful":bpm>=84?"Warm":"Calm";}
 /// <summary>How full this part of the song usually is, from 0 to 1.</summary>
 public static double Energy(string? section){
  var s=(section??"").ToLowerInvariant();bool has(params string[] any)=>any.Any(s.Contains);
  return s==""?.5:has("pre-chorus","pre chorus","prechorus","build")?.65:has("chorus","refrain","coro","refrão","refrain")?.95:has("bridge","puente","pont","brücke","ponte")?.8:has("intro","outro","ending","coda","tag","welcome","closing","prayer")?.3:has("interlude","instrumental","solo","turnaround")?.6:has("verse","estrofa","couplet","strophe","verso")?.45:.5;
 }
 public static double Tempo(string? pace){var m=System.Text.RegularExpressions.Regex.Match(pace??"",@"^\s*(\d{2,3}(?:[.,]\d+)?)");return m.Success&&double.TryParse(m.Groups[1].Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&v is >=30 and <=240?v:0;}
 internal static (double Gain,double Tint,LivingColor Color) Of(string mood)=>mood switch{"Calm"=>(.8,.10,new(.25,.5,.9)),"Warm"=>(.95,.14,new(1,.5,.16)),"Joyful"=>(1.15,.12,new(1,.72,.2)),"Reflective"=>(.68,.16,new(.32,.32,.95)),"Powerful"=>(1.25,.10,new(.95,.2,.25)),_=>(1,0,new(1,1,1))};
}
/// <summary>Everything one moving picture depends on, except the moment and how full the song is.</summary>
public sealed record LivingRecipe(LivingDesign Design,string Mood,double Bpm,double Strength,double Darkest,double Brightest,string? ThemeTop=null,string? ThemeBottom=null){
 public string Key{get;}=string.Create(CultureInfo.InvariantCulture,$"{Design.Mark}|{Mood}|{Bpm}|{Strength}|{Darkest:0.####}|{Brightest:0.####}|{ThemeTop}|{ThemeBottom}");
 public const double UsualTempo=72;
 public static LivingRecipe For(Scene s,LivingUse use,double songTempo=0,string? key=null){
  double bpm=use.Bpm>0?use.Bpm:songTempo>0?songTempo:UsualTempo;var (low,high)=Room(s);bool theme=use.MatchTheme&&LivingColor.Read(s.Background)!=null;
  return new(use.Design,use.Mood==LivingMood.Follow?LivingMood.For(bpm,key):use.Mood,bpm,use.Strength,low,high,theme?s.Background:null,theme?s.BackgroundEffect?.EndColor:null);
 }
 /// <summary>How dark and how bright the picture may be so the words on it keep a contrast of 4.5 to 1.</summary>
 public static (double Darkest,double Brightest) Room(Scene s){
  var words=s.Elements.Where(e=>e.Type==ShapeType.Text&&!e.Hidden&&(e.Value!=""||e.Binding!="None")).MaxBy(e=>e.Size*Math.Max(1,Math.Min(200,e.Value.Length)));
  double ink=(LivingColor.Read(words?.Color)??new(1,1,1)).Luminance;return ink>.179?(0,Math.Max(.012,(ink+.05)/4.5-.05)*.94):(Math.Min(.96,(4.5*(ink+.05)-.05)*1.04),1);
 }
}
/// <summary>The main colors of a photo, strongest first, so a background can start from a picture somebody took.</summary>
public static class PhotoColors{
 public static string[] Pick(byte[] bgra,int count=6){
  var bins=new Dictionary<int,(double N,double R,double G,double B)>();for(int i=0;i+3<bgra.Length;i+=4){if(bgra[i+3]<128)continue;int b=bgra[i],g=bgra[i+1],r=bgra[i+2],key=(r>>4)<<8|(g>>4)<<4|b>>4;var x=bins.GetValueOrDefault(key);bins[key]=(x.N+1,x.R+r,x.G+g,x.B+b);}
  var all=bins.Values.Select(x=>{double r=x.R/x.N,g=x.G/x.N,b=x.B/x.N,most=Math.Max(r,Math.Max(g,b)),least=Math.Min(r,Math.Min(g,b));return(R:r,G:g,B:b,Score:Math.Sqrt(x.N)*(.25+(most<1?0:(most-least)/most))*(.35+most/255));}).OrderByDescending(x=>x.Score).ToList();
  var picked=new List<(double R,double G,double B)>();for(double apart=90;apart>=20&&picked.Count<count;apart-=35)foreach(var x in all)if(picked.Count<count&&picked.All(p=>Math.Abs(p.R-x.R)+Math.Abs(p.G-x.G)+Math.Abs(p.B-x.B)>=apart))picked.Add((x.R,x.G,x.B));
  return picked.Select(p=>$"#{(int)Math.Round(p.R):X2}{(int)Math.Round(p.G):X2}{(int)Math.Round(p.B):X2}").ToArray();
 }
}
/// <summary>Colors that sit well beside a chosen one.</summary>
public static class LivingHarmony{
 public static readonly string[] Names=["Close neighbours","Opposites","Three ways","Light to dark"];
 public static string[] From(string color,string way){var (h,s,l)=LivingColor.Read(color)!.Value.Hsl();if(s<.08)s=.08;string c(double dh,double ds=1,double dl=0)=>LivingColor.FromHsl(h+dh,s*ds,Math.Clamp(l+dl,.12,.9)).Hex;
  return way switch{"Opposites"=>[color,c(.5),c(.03,.8,.18),c(.47,.8,.18),c(-.03,.9,-.15),c(.53,.9,-.15)],"Three ways"=>[color,c(1/3d),c(2/3d),c(0,.7,.2),c(1/3d,.7,.2),c(2/3d,.7,.2)],"Light to dark"=>[c(.02,.8,.3),c(.01,.9,.15),color,c(0,1,-.1),c(-.02,1,-.2),c(-.03,1,-.3)],_=>[color,c(.05),c(.1),c(-.05),c(-.1),c(.04,.7,.25)]};}
}
/// <summary>A background as a file, so somebody can make one at home and bring it in.</summary>
public static class LivingFile{
 public const string Extension=".livingbackground";sealed record Saved(string Format,LivingDesign Design,LivingPicture[]? Pictures=null);const string Name="Presenter Studio background 1";
 public static void Write(string path,LivingDesign d)=>File.WriteAllBytes(path,JsonSerializer.SerializeToUtf8Bytes(new Saved(Name,d,LivingPictures.For([d])),new JsonSerializerOptions{WriteIndented=true}));
 public static LivingDesign Read(string path){
  var f=new FileInfo(path);if(!f.Exists||f.Length>8_000_000)throw new InvalidDataException("That file is not a saved background.");Saved? s=null;try{s=JsonSerializer.Deserialize<Saved>(File.ReadAllBytes(path));}catch(JsonException){}
  return s is{Format:Name,Design:{Valid:true} d}&&(s.Pictures??[]).All(LivingPictures.Admit)&&LivingPictures.For([d]).Length==d.Layers.Select(l=>l.Picture).OfType<string>().Distinct().Count()?d:throw new InvalidDataException("That file is not a saved background.");
 }
}
