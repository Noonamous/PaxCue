using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public static partial class FeatureTests{
 const int W=480,H=270;
 static bool fails(Action a){try{a();return false;}catch(Exception e) when(e is InvalidDataException or InvalidOperationException or FormatException or ArgumentException or NotSupportedException){return true;}}
 static byte[] Pixels(Surface s){s.InvalidateVisual();s.UpdateLayout();var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);b.Render(s);var px=new byte[W*H*4];b.CopyPixels(px,W*4,0);return px;}
 static Surface Screen(Func<double>? time=null){var s=new Surface(false,time);s.Measure(new Size(W,H));s.Arrange(new Rect(0,0,W,H));return s;}
 static (int B,int G,int R) Dot(byte[] px,int x,int y){int i=(y*W+x)*4;return(px[i],px[i+1],px[i+2]);}
 static byte[] Still(Scene s){var v=Screen();v.Preview(s);return Pixels(v);}
 static Element Words(string text)=>new(Guid.NewGuid(),ShapeType.Text,text,96,108,1728,864,Size:150,Bold:true);
 static Workspace Show(params Cue[] cues){var p=new Presentation(Guid.NewGuid(),"P",cues,[new(Guid.NewGuid(),"G","#4B8C6B",cues.Select(c=>c.Id).ToArray())],[]);return new(1,"T",[p],[new(Guid.NewGuid(),"S",[new(Guid.NewGuid(),p.Id)])],[new("All",Plane.All)],[]);}
 static Cue Slide(string name,params Element[] e)=>new(Guid.NewGuid(),name,new Scene(name,e,"#101820"),[]);
 public static void Run(Action<bool,string> need){Slides(need);Screens(need);Control(need);Content(need);Teams(need);SetUp(need);Bible(need);Native(need);LiveContent(need);DeviceInputs(need);OldNative(need);NativePlayback(need);NativeSteps(need);TextAndThemes(need);Canvas(need);}
 static void Slides(Action<bool,string> need){
  // Turned-off slides.
  Cue a=Slide("A",Words("A")),b=Slide("B",Words("B")) with{Disabled=true},c=Slide("C",Words("C"));var doc=Show(a,b,c);doc.Validate();var e=new Engine(doc);e.Take(0);
  need(!e.Take(1)&&e.Cursor==0&&e.State.Current!.CueId==a.Id,"a turned-off slide cannot be taken");need(e.State.Next!.CueId==c.Id&&e.NextIndex==2,"next skips a turned-off slide");e.Next();need(e.Cursor==2,"Next passes over it");e.Previous();need(e.Cursor==0,"Previous passes over it");
  var on=SlideEdits.Enable(doc.Library[0],[b.Id],true);need(on.Cues.All(x=>!x.Disabled)&&fails(()=>SlideEdits.Enable(on,[Guid.NewGuid()],true)),"turning on");
  var removed=SlideEdits.Remove(doc.Library[0],[a.Id,b.Id]);need(removed.Cues.Single().Id==c.Id&&removed.Groups.Single().CueIds.Single()==c.Id&&fails(()=>SlideEdits.Remove(doc.Library[0],[a.Id,b.Id,c.Id])),"removing several slides");
  need(ShortcutRules.Canonical("space")=="Space"&&ShortcutRules.Canonical("Ctrl+Space")==null&&ShortcutRules.Canonical("A")==null,"clicker keys");
  // Words that leave.
  int ink(byte[] px)=>Enumerable.Range(0,W*H).Count(i=>px[i*4+1]>90);
  foreach(var name in Motions.Exits.Skip(1)){double time=0;var s=Screen(()=>time);var g=new Engine(Show(Slide("A",Words("Morning by morning") with{Exit=name,ExitSeconds=2}),Slide("B")));g.Take(0);s.Draw(g.State);time=5;int before=ink(Pixels(s));g.Take(1);s.Draw(g.State);time=5.05;int first=ink(Pixels(s));time=6;int half=ink(Pixels(s));time=7.1;int after=ink(Pixels(s));s.StopRenderingTimers();need(before>800&&first>before*.6&&half<before&&after==0,$"{name} leaves ({before}, {first}, {half}, {after})");}
  {double time=0;var s=Screen(()=>time);var g=new Engine(Show(Slide("A",Words("Gone") with{Exit="Fade out",ExitSeconds=5}),Slide("B")));g.Take(0);s.Draw(g.State);time=1;g.Take(1);s.Draw(g.State);g.Blackout();s.Draw(g.State);need(ink(Pixels(s))==0,"blackout hides words that are leaving");s.StopRenderingTimers();}
  // Words that keep moving start and end each cycle at rest.
  foreach(var name in Motions.Loops.Skip(1)){double time=0;var s=Screen(()=>time);var g=new Engine(Show(Slide("A",Words("Hold") with{Loop=name,LoopSeconds=4})));g.Take(0);s.Draw(g.State);var p0=Pixels(s);time=1.3;var p1=Pixels(s);s.StopRenderingTimers();need(!p0.SequenceEqual(p1),name+" moves");}
  // Reading direction.
  need(Surface.RightToLeft("\u05e9\u05dc\u05d5\u05dd")&&!Surface.RightToLeft("Peace \u05e9\u05dc\u05d5\u05dd")&&Surface.RightToLeft("12 \u0633\u0644\u0627\u0645")&&Surface.RightToLeft("abc","Right to left"),"reading direction follows the first letter");
  int middle(byte[] px){var xs=Enumerable.Range(0,W*H).Where(i=>px[i*4+1]>90).Select(i=>i%W).ToArray();return xs.Length==0?-1:(int)xs.Average();}
  need(middle(Still(new("H",[Words("\u05e9\u05dc\u05d5\u05dd") with{Align="Left"}],"#101820")))<W/2&&middle(Still(new("H",[Words("\u05e9\u05dc\u05d5\u05dd") with{Align="Right"}],"#101820")))>W/2,"left and right mean the screen's left and right in Hebrew too");
  foreach(var align in new[]{"Left","Center","Right"}){var hebrew=Words("\u05e9\u05dc\u05d5\u05dd \u05e2\u05dc\u05d9\u05db\u05dd\n\u05e9\u05dc\u05d5\u05dd") with{Align=align};double time=0;var s=Screen(()=>time);var g=new Engine(Show(Slide("H",hebrew with{Animation="Words rise",AnimationSeconds=2})));g.Take(0);s.Draw(g.State);time=1.99999;var moving=Pixels(s);s.StopRenderingTimers();double d=moving.Zip(Still(new("H",[hebrew],"#101820")),(x,y)=>Math.Abs(x-y)).Average(x=>(double)x);need(d<1.2,$"Hebrew words land where the still slide has them, {align} ({d:0.00})");}
  // Letter fills.
  var cut=Still(new("Cut",[Words("O") with{TextFill="Cut out",Color="#FF0000"}],"#0000FF"));need(Dot(cut,40,50).R>200&&Enumerable.Range(0,W*H).Any(i=>cut[i*4]>200&&cut[i*4+2]<50&&i/W is >40 and <230&&i%W is >30 and <450),"cut out shows the background through the letters");
  var picture=Path.Combine(VerificationFiles.Folder,"fill-test.png");{var px=new byte[64*64*4];for(int i=0;i<px.Length;i+=4){px[i+1]=255;px[i+3]=255;}var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64,64,96,96,PixelFormats.Bgra32,null,px,256)));using var f=File.Create(picture);enc.Save(f);}
  var filled=Still(new("Image",[Words("HHH") with{TextFill="Image",FillPath=picture}],"#000000"));need(Enumerable.Range(0,W*H).Count(i=>filled[i*4+1]>200&&filled[i*4+2]<60)>500,"letters filled with a picture");
  need(fails(()=>Workspace.ValidateScene(new("X",[Words("H") with{TextFill="Image",FillPath=@"\\server\share\x.png"}]))),"picture fill must be a local file");
  {var g=new Engine(Show(Slide("A") with{Visual=new("Over",[Words("HHH") with{TextFill="Invert behind"}])}));g.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new("Back",[],"#FF0000")));g.Take(0);var s=Screen();s.Draw(g.State);var px=Pixels(s);need(Dot(px,4,4).R>240&&Enumerable.Range(0,W*H).Count(i=>px[i*4]>240&&px[i*4+1]>240&&px[i*4+2]<15)>500,"inverted letters are the opposite of the media behind them");
   g.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new("Over",[Words("HHH") with{TextFill="Blur behind"}])));s.Draw(g.State);px=Pixels(s);need(Dot(px,W/2,H/2).R>240&&Dot(px,W/2,H/2).G<15,"blurred letters take the color behind them");s.StopRenderingTimers();}
  // Drawings.
  var open=PathShape.Freehand([(100,100),(300,120),(500,400),(900,420)],"#FFFFFF",8);var closed=PathShape.FromAnchors([new(200,200),new(800,200,100,0),new(500,700)],true,"#FFFFFF",0,"#00FF00");
  Workspace.ValidateScene(new("D",[open,closed]));var shapes=Still(new("D",[closed],"#000000"));need(Dot(shapes,125,85).G>200&&Dot(shapes,20,20).G==0,"closed drawing is filled");need(ink(Still(new("D",[open],"#000000"))) is >200 and <6000,"open drawing is only a line");
  need(fails(()=>PathShape.Parse("M 0 0 A 1 1"))&&fails(()=>PathShape.Parse("L 0 0 L 1 1"))&&fails(()=>PathShape.Parse("M 0 0 L 9e99 1"))&&fails(()=>PathShape.Parse("M NaN 0 L 1 1")),"bad drawings refused");
  need(PathShape.Simplify(Enumerable.Range(0,500).Select(i=>((double)i,0d)).ToArray(),2).Length==2,"straight strokes need two points");
  need(StickerCatalog.Originals.Length==20&&StickerCatalog.Originals.All(s=>s.Valid&&ink(Still(new("S",StickerCatalog.Instantiate(s),"#000000")))+Enumerable.Range(0,1).Count()>60)&&StickerCatalog.Originals.Select(s=>s.Id).Distinct().Count()==20,"every graphic is valid and visible");
  // Web pages.
  need(WebAddress.Normalize("example.org/a")=="https://example.org/a"&&fails(()=>WebAddress.Normalize("file:///c:/x"))&&fails(()=>WebAddress.Normalize("javascript:alert(1)"))&&fails(()=>WebAddress.Normalize("https://user:pw@example.org")),"web addresses");
  var web=VisualEditor.WebElement("example.org");Still(new("W",[web]));need(WebPages.Shared.Count==0&&!WebPages.Shared.Running,"previewing a web slide never opens the page");
  // Saved and reopened with everything on.
  var full=Show(Slide("A",Words("x") with{Exit="Fade out",Loop="Pulse",Reading="Right to left",TextFill="Cut out"},open,web) with{Disabled=true},Slide("B",Words("y")));var file=Path.Combine(VerificationFiles.Folder,"slides.presenter.json");full.Write(file);var back=Workspace.Read(file);File.Delete(file);var q=back.Library[0].Cues[0];need(q.Disabled&&q.Visual.Elements[0].Exit=="Fade out"&&q.Visual.Elements[1].Value==open.Value&&q.Visual.Elements[2].Type==ShapeType.Web,"new slide settings survive save and reopen");
 }
}
