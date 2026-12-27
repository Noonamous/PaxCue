using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using Studio.Core;
namespace PresenterStudio;
// Parts of a slide that change by themselves or by a click: builds, conditions, feeds, slide pictures, masks and effects.
public sealed partial class Surface{
 /// <summary>Seconds left on the clip and the sound that are playing now, or null. Set once by the main window.</summary>
 public static Func<(double? Video,double? Audio)> MediaLeft{get;set;}=()=>(null,null);
 readonly Dictionary<int,double> buildAt=new();int outgoingStep=int.MaxValue,nested;
 static readonly HashSet<string> Public=["Clock","Timer","Named timer","Text file","RSS feed"];
 void NoteBuild(Snapshot? old,Snapshot s){if(old==null||old.TakeSerial!=s.TakeSerial){buildAt.Clear();return;}if(s.BuildStep>old.BuildStep)buildAt[s.BuildStep]=clock();}
 double BuildAge(Scene s,Element e,double age)=>e.Build>0&&buildAt.TryGetValue(Builds.Arrived(s,e),out var t)?Math.Max(0,clock()-t):e.Build>0&&preview==null?double.PositiveInfinity:age;
 static bool Shows(Element e,Snapshot? s){
  if(e.Show==null||s==null)return true;var now=DateTimeOffset.UtcNow;bool running=s.TimerDeadline>now||(s.NamedTimerStates??[]).Any(t=>t.Running&&(t.Mode==NamedTimerMode.CountUp||t.Value(now)>0));
  return e.Show switch{"Timer running"=>running,"Timer finished"=>s.TimerDeadline<=now||(s.NamedTimerStates??[]).Any(t=>t.Mode!=NamedTimerMode.CountUp&&t.Value(now)<=0),"Video playing"=>MediaLeft().Video!=null,"Audio playing"=>MediaLeft().Audio!=null,"Stage message up"=>s.StageMessage!="","Slide is up"=>s.Layers.ContainsKey(Plane.Slide),"No slide is up"=>!s.Layers.ContainsKey(Plane.Slide),_=>true};
 }
 // Charts are laid out once for each slide taken, not on every frame.
 static readonly Dictionary<string,Scene> chartScenes=[];static Scene ChartScene(string name)=>chartScenes.TryGetValue(name,out var s)?s:chartScenes[name]=ChartStage.Starting(name);
 readonly Dictionary<Guid,((Element,Occurrence?,Occurrence?,LiveChart?,Scene?) Key,Drawing Picture)> charts=[];
 Drawing Chart(Element e,Snapshot? s){
  var key=(e,s?.Current,s?.Next,s?.Chart,s?.Layers.GetValueOrDefault(Plane.Slide));
  if(charts.TryGetValue(e.Id,out var kept)&&ReferenceEquals(kept.Key.Item1,key.Item1)&&ReferenceEquals(kept.Key.Item2,key.Item2)&&ReferenceEquals(kept.Key.Item3,key.Item3)&&ReferenceEquals(kept.Key.Item4,key.Item4)&&ReferenceEquals(kept.Key.Item5,key.Item5))return kept.Picture;
  if(charts.Count>40)charts.Clear();var made=ChartPaint.Stage(e,s);charts[e.Id]=(key,made);return made;
 }
 static string Left(double? seconds)=>seconds is double v?TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling(v))) is var t&&t.TotalHours>=1?t.ToString(@"h\:mm\:ss"):t.ToString(@"m\:ss"):"";
 // Capitals and list marks, worked out once for each object.
 static readonly ConditionalWeakTable<Element,Element> shaped=new();
 static Element Shape(Element e)=>e.Type!=ShapeType.Text||e.Decoration is not Decoration d||d.Case==null&&d.List==null?e:shaped.GetValue(e,x=>{var (text,spans)=TextShape.Of(x,x.Value);return x with{Value=text,TextStyles=spans,Chords=null};});
 /// <summary>One line that runs right to left across its box for as long as the slide is up.</summary>
 static void Ticker(DrawingContext d,Element e,string value,Rect r,double age){
  value=string.Join("     •     ",value.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries));if(value=="")return;var style=e.Decoration??new Decoration();var ink=Fill(e);var t=Format(value,e.Size,e.Size,ink,"Left",e.Font,e.Bold,e.Italic,style with{LineSpacing=0},null);
  double travel=r.Width+t.WidthIncludingTrailingWhitespace,x=double.IsFinite(age)?r.Right-age/e.LoopSeconds*r.Width%travel:r.X;d.PushClip(new RectangleGeometry(r));Ink(d,t,new Point(x,r.Y+(r.Height-t.Height)/2),ink,style,false);d.Pop();
 }
 void Picture(DrawingContext d,Element e,Rect r,Snapshot? bind){
  if(nested>0||!stage&&preview==null)return;var frame=Fit(r,1920,1080,"Fit");
  d.PushClip(new RectangleGeometry(frame));d.DrawRectangle(Brushes.Black,null,frame);d.PushTransform(new MatrixTransform(new Matrix(frame.Width/1920,0,0,frame.Height/1080,frame.X,frame.Y)));nested++;
  try{
   if(bind==null)Text(d,e.Value=="Next"?"Next slide":e.Value=="Program"?"Audience screen":"Current slide",new Rect(0,0,1920,1080),130,Brushes.Gray);
   else if(e.Value=="Program"){if(!bind.AudienceBlack)foreach(var p in Engine.DrawOrder)if((bind.LookMask&p)!=0&&bind.Layers.TryGetValue(p,out var layer))SceneDraw(d,layer,p==Plane.Slide?null:bind,step:p==Plane.Slide?bind.BuildStep:int.MaxValue);}
   else if((e.Value=="Next"?bind.Next?.Cue.Visual:bind.Layers.GetValueOrDefault(Plane.Slide)) is Scene slide)SceneDraw(d,slide,step:e.Value=="Next"?int.MaxValue:bind.BuildStep);
  }finally{nested--;}
  d.Pop();d.Pop();
 }
 // ---- Masks and soft edges ---------------------------------------------------------------
 Scene? maskFor;Brush? maskBrush;
 /// <summary>Only the parts of the picture under the mask's shapes reach the screen.</summary>
 Brush MaskBrush(Scene mask){
  if(ReferenceEquals(maskFor,mask)&&maskBrush!=null)return maskBrush;var g=new DrawingGroup();using(var dc=g.Open()){dc.PushClip(new RectangleGeometry(new Rect(0,0,1920,1080)));dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,1920,1080));SceneDraw(dc,mask);dc.Pop();}
  maskFor=mask;return maskBrush=Shade.InPlace(g,new Rect(0,0,1920,1080));
 }
 static Brush Edge(Rect r,double soft,bool across){double f=Math.Clamp(soft/(across?r.Width:r.Height),0,.5);var b=Shade.Exact(across?new Point(r.X,0):new Point(0,r.Y),across?new Point(r.Right,0):new Point(0,r.Bottom));foreach(var (at,on) in new[]{(0d,false),(f*.5,true),(f,true),(1-f,true),(1-f*.5,true),(1d,false)})b.GradientStops.Add(new(Color.FromArgb((byte)(!on?0:at==f*.5||at==1-f*.5?128:255),0,0,0),at));b.Freeze();return b;}
 // ---- Picture effects --------------------------------------------------------------------
 static void Over(DrawingContext d,string? effect,double amount,Rect r){
  byte a(double most)=>(byte)Math.Round(255*most*amount);Brush? wash=effect switch{"Darken"=>new SolidColorBrush(Color.FromArgb(a(1),0,0,0)),"Lighten"=>new SolidColorBrush(Color.FromArgb(a(1),255,255,255)),"Warm"=>new SolidColorBrush(Color.FromArgb(a(.55),255,140,30)),"Cool"=>new SolidColorBrush(Color.FromArgb(a(.55),30,110,255)),
   "Vignette"=>Shade.Edges(Color.FromArgb(a(1),0,0,0)),_=>null};
  if(wash!=null)d.DrawRectangle(wash,null,r);
 }
 readonly Dictionary<(BitmapSource,string,double),BitmapSource> treated=new();
 BitmapSource Treat(BitmapSource image,string? effect,double amount){
  if(effect==null||!MediaEffects.Pixels.Contains(effect))return image;if(treated.TryGetValue((image,effect,amount),out var known))return known;
  if(treated.Count>=12)treated.Clear();return treated[(image,effect,amount)]=Paint(image,effect,amount);
 }
 internal static BitmapSource Paint(BitmapSource image,string effect,double amount){
  var source=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);int w=source.PixelWidth,h=source.PixelHeight,row=w*4;var px=new byte[row*h];source.CopyPixels(px,row,0);
  if(effect=="Blur"){int radius=Math.Max(1,(int)Math.Round(amount*Math.Max(w,h)/40d));for(int pass=0;pass<3;pass++){Smear(px,w,h,radius,4,row);Smear(px,h,w,radius,row,4);}}
  else Parallel.For(0,h,y=>{for(int i=y*row;i<(y+1)*row;i+=4){double b=px[i],g=px[i+1],r=px[i+2],grey=.114*b+.587*g+.299*r;var (nb,ng,nr)=effect switch{"Black and white"=>(grey,grey,grey),"Sepia"=>(grey*.69,grey*.9,Math.Min(255,grey*1.12)),"Negative"=>(255-b,255-g,255-r),_=>((b-128)*2.2+128,(g-128)*2.2+128,(r-128)*2.2+128)};px[i]=mix(b,nb);px[i+1]=mix(g,ng);px[i+2]=mix(r,nr);}});
  byte mix(double from,double to)=>(byte)Math.Clamp(Math.Round(from+(to-from)*amount),0,255);var made=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,px,row);made.Freeze();return made;
 }
 // A running average along one direction. Three passes look like a camera blur.
 static void Smear(byte[] px,int length,int lines,int radius,int step,int next)=>Parallel.For(0,lines,line=>{
  int start=line*next,span=radius*2+1;var copy=new byte[length*4];for(int i=0;i<length;i++)for(int c=0;c<4;c++)copy[i*4+c]=px[start+i*step+c];
  for(int c=0;c<4;c++){int sum=0;for(int i=-radius;i<=radius;i++)sum+=copy[Math.Clamp(i,0,length-1)*4+c];for(int i=0;i<length;i++){px[start+i*step+c]=(byte)(sum/span);sum+=copy[Math.Min(length-1,i+radius+1)*4+c]-copy[Math.Max(0,i-radius)*4+c];}}
 });
 /// <summary>Changing the picture of a moving video is done on a smaller copy, so it stays in time on an ordinary computer.</summary>
 static BitmapSource? Still(MediaPlayer video){int w=Math.Min(854,video.NaturalVideoWidth),h=w*video.NaturalVideoHeight/Math.Max(1,video.NaturalVideoWidth);if(w<1||h<1)return null;var v=new DrawingVisual();using(var dc=v.RenderOpen())dc.DrawVideo(video,new Rect(0,0,w,h));var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);b.Render(v);return b;}
}
/// <summary>Words that come from a text file or a news feed. Reading happens off the drawing thread; the last good words stay up if a read fails.</summary>
public sealed class TextFeeds{
 public static readonly TextFeeds Shared=new();sealed class Feed{public string Words="";public DateTime Next;public bool Busy;}
 readonly Dictionary<(string,string),Feed> feeds=new();static readonly HttpClient web=new(new HttpClientHandler{AllowAutoRedirect=true,MaxAutomaticRedirections=3}){Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=2_000_000};
 public string Get(string binding,string source){
  lock(feeds){
   if(!feeds.TryGetValue((binding,source),out var f)){if(feeds.Count>=40)feeds.Clear();feeds[(binding,source)]=f=new();}
   if(!f.Busy&&DateTime.UtcNow>=f.Next){f.Busy=true;_=Task.Run(async()=>{string? words=null;try{words=binding=="Text file"?ReadFile(source):Titles(await web.GetByteArrayAsync(source));}catch(Exception e) when(e is IOException or UnauthorizedAccessException or HttpRequestException or XmlException or TaskCanceledException or InvalidDataException){}lock(feeds){if(words!=null)f.Words=words;f.Busy=false;f.Next=DateTime.UtcNow.AddSeconds(binding=="Text file"?1:120);}});}
   return f.Words;
  }
 }
 static string ReadFile(string path){using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);if(s.Length>200_000)throw new InvalidDataException("Text file too large");using var r=new StreamReader(s);var t=r.ReadToEnd().Replace("\r\n","\n").Trim();return t.Length>20000?t[..20000]:t;}
 /// <summary>The headlines of an RSS or Atom feed, one per line.</summary>
 public static string Titles(byte[] xml){
  var titles=new List<string>();using var r=XmlReader.Create(new MemoryStream(xml),new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=4_000_000});bool item=false;int depth=0;
  while(titles.Count<60&&r.Read()){if(r.NodeType==XmlNodeType.Element&&r.LocalName is "item" or "entry"&&r.NodeType==XmlNodeType.Element){item=true;depth=r.Depth;}else if(item&&r.NodeType==XmlNodeType.Element&&r.LocalName=="title"&&r.Depth==depth+1&&!r.IsEmptyElement){using var t=r.ReadSubtree();var words=new System.Text.StringBuilder();while(t.Read())if(t.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)words.Append(t.Value);var one=System.Text.RegularExpressions.Regex.Replace(System.Net.WebUtility.HtmlDecode(words.ToString()),@"\s+"," ").Trim();if(one!="")titles.Add(one.Length>300?one[..300]:one);item=false;}}
  return string.Join("\n",titles);
 }
}
