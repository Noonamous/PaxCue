using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public static class MotionTests{
 const int W=480,H=270;
 public static void Run(Action<bool,string> need){
  // Transitions: before, halfway and after, for solid slides and for words over live video.
  Scene red=new("Red",[],"#FF0000"),blue=new("Blue",[],"#0000FF");
  byte[] at(Surface s){s.InvalidateVisual();s.UpdateLayout();var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);b.Render(s);var px=new byte[W*H*4];b.CopyPixels(px,W*4,0);return px;}
  (byte B,byte G,byte R) dot(byte[] px,int x,int y){int i=(y*W+x)*4;return(px[i],px[i+1],px[i+2]);}
  Surface screen(Func<double> time){var s=new Surface(false,time);s.Measure(new Size(W,H));s.Arrange(new Rect(0,0,W,H));return s;}
  Workspace two(Scene a,Scene b,TransitionKind k,double seconds){var x=new Cue(Guid.NewGuid(),"A",a,[]);var y=new Cue(Guid.NewGuid(),"B",b,[],Transition:k,TransitionSeconds:seconds);var p=new Presentation(Guid.NewGuid(),"P",[x,y],[new(Guid.NewGuid(),"G","#4B8C6B",[x.Id,y.Id])],[]);return new(1,"T",[p],[new(Guid.NewGuid(),"S",[new(Guid.NewGuid(),p.Id)])],[new("All",Plane.All)],[]);}
  need(Motions.Transitions.Count==20&&Motions.Transitions.Select(t=>t.Kind).Order().SequenceEqual(Enum.GetValues<TransitionKind>())&&Motions.Transitions.Select(t=>t.Name).Distinct().Count()==20,"every transition has one name");
  need((int)TransitionKind.Cut==0&&(int)TransitionKind.Dissolve==1&&(int)TransitionKind.WipeLeft==2&&(int)TransitionKind.PushLeft==3,"saved transition numbers unchanged");
  foreach(var (kind,name,_) in Motions.Transitions.Skip(1)){
   double time=0;var s=screen(()=>time);var e=new Engine(two(red,blue,kind,2));e.Take(0);s.Draw(e.State);e.Take(1);s.Draw(e.State);
   time=.02;var start=at(s);time=1;var mid=at(s);time=2.01;var end=at(s);need(dot(start,W/2+3,H/2+50).R>225,name+" starts on the old slide");need(!mid.SequenceEqual(start)&&!mid.SequenceEqual(end),name+" is under way halfway through");need(Enumerable.Range(0,W*H).All(i=>end[i*4]==255&&end[i*4+2]==0),name+" ends exactly on the new slide");s.StopRenderingTimers();
  }
  (byte,byte,byte) half(TransitionKind k,int x,int y){double time=0;var s=screen(()=>time);var e=new Engine(two(red,blue,k,2));e.Take(0);s.Draw(e.State);e.Take(1);s.Draw(e.State);time=1;var r=dot(at(s),x,y);s.StopRenderingTimers();return r;}
  (byte,byte,byte) r=(0,0,255),b=(255,0,0);need(half(TransitionKind.WipeRight,40,135)==r&&half(TransitionKind.WipeRight,440,135)==b&&half(TransitionKind.WipeUp,240,40)==r&&half(TransitionKind.WipeUp,240,230)==b&&half(TransitionKind.WipeDown,240,40)==b,"wipe directions");
  need(half(TransitionKind.PushRight,40,135)==b&&half(TransitionKind.PushUp,240,230)==b&&half(TransitionKind.PushDown,240,40)==b&&half(TransitionKind.CoverUp,240,230)==b&&half(TransitionKind.CoverLeft,440,135)==b&&half(TransitionKind.RevealLeft,440,135)==b,"push, cover and uncover directions");
  need(half(TransitionKind.CircleOpen,240,135)==b&&half(TransitionKind.CircleOpen,5,5)==r&&half(TransitionKind.SplitOpen,240,135)==b&&half(TransitionKind.SplitOpen,20,135)==r&&half(TransitionKind.Blinds,240,4)==b&&half(TransitionKind.Blinds,240,26)==r,"circle, middle and blinds shapes");
  Scene over(string color,double x)=>new("Clear",[new(Guid.NewGuid(),ShapeType.Rectangle,"",x,340,300,400,color)]);
  foreach(var kind in new[]{TransitionKind.WipeLeft,TransitionKind.WipeUp,TransitionKind.SplitOpen}){double time=0;var s=screen(()=>time);var e=new Engine(two(over("#FF0000",100),over("#0000FF",100),kind,2));e.Take(0);s.Draw(e.State);e.Take(1);s.Draw(e.State);time=1.9;var px=at(s);need(Enumerable.Range(0,W*H).All(i=>px[i*4]<40||px[i*4+2]<40),kind+" never stacks old words under new ones on a see-through slide");s.StopRenderingTimers();}

  // Text entrances: hidden at the start, partly there, and identical to the still slide when they land.
  need(Motions.Names.Length==27&&Motions.Names.Distinct().Count()==27&&Motions.Classic.All(Motions.Valid)&&!Motions.Valid("Spin")&&!Motions.Valid(null),"animation names");
  need(Motions.Piece(0,0,9)==0&&Math.Abs(Motions.Piece(1,8,9)-1)<1e-9&&Motions.Piece(.4,0,9)>Motions.Piece(.4,4,9),"pieces arrive in order and finish together");
  need(Motions.Letters("e\u0301a b").Length==3&&Motions.Letters("\u0633\u0644\u0627\u0645 \u0644\u0643").SequenceEqual(Motions.Words("\u0633\u0644\u0627\u0645 \u0644\u0643")),"accents stay on their letter and joined scripts move by word");
  int ink(byte[] px)=>Enumerable.Range(0,W*H).Count(i=>px[i*4+1]>90);
  Element words(string animation)=>new(Guid.NewGuid(),ShapeType.Text,"Lift your voice with\nthe morning and sing it over all the hills again",96,108,1728,864,Size:104,Animation:animation,AnimationSeconds:2);
  double difference(Element e){var still=new Surface();still.Measure(new Size(W,H));still.Arrange(new Rect(0,0,W,H));still.Preview(new Scene("S",[e with{Animation="None"}],"#101820"));var want=at(still);double time=0;var s=screen(()=>time);var g=new Engine(two(red,new Scene("S",[e],"#101820"),TransitionKind.Cut,0));g.Take(1);s.Draw(g.State);time=e.AnimationSeconds*.99999;var got=at(s);s.StopRenderingTimers();return want.Zip(got,(a,c)=>Math.Abs(a-c)).Average(x=>(double)x);}
  foreach(var name in Motions.Names.Skip(1).Where(n=>n is not ("Scroll" or "Slide up"))){
   double time=0;var s=screen(()=>time);var e=new Engine(two(red,new Scene("Words",[words(name)],"#101820"),TransitionKind.Cut,0));e.Take(1);s.Draw(e.State);int none=ink(at(s));time=1;int some=ink(at(s));time=2.1;int all=ink(at(s));s.StopRenderingTimers();
   need(none<all*.12&&some>none&&all>800,$"{name} starts hidden and arrives ({none}, {some}, {all})");
  }
  var plain=words("Letters rise");var spans=new TextStyleSpan[]{new(5,4,new TextRunStyle(Color:"#FFCC00",Italic:true))};
  foreach(var (what,e) in new (string,Element)[]{("plain",plain),("words",words("Words pop")),("lines",words("Lines from left")),("outlined",plain with{Decoration=new("#FF203040",6,"#A0000000",5,7)}),("spaced left",plain with{Align="Left",Decoration=new(Vertical:"Top",LineSpacing:1.4)}),("mixed styles",plain with{TextStyles=spans}),("shrunk to fit",plain with{H=260}),("gradient outline",plain with{GradientEnd="#FF8800",Decoration=new("#FF000000",4)}),("gradient",plain with{GradientEnd="#FF8800",Animation="Words rise"})}){double d=difference(e);need(d<1.2,$"{what} text lands where the still slide has it (average difference {d:0.00})");}
  var shape=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",300,300,900,400,"#FFFFFF",Animation:"Slide in from left",AnimationSeconds:1);need(difference(shape)<.5,"shapes can use the same entrances");
  {double time=.3;var s=screen(()=>time);s.Play(red,new Cue(Guid.NewGuid(),"After",blue,[new CueAction(ActionKind.StartTimer,Argument:"x",Seconds:5)],Transition:TransitionKind.PushLeft,TransitionSeconds:1));need(dot(at(s),W/2,H/2).R>200,"preview plays from the previous slide");time=1.4;need(dot(at(s),W/2,H/2).B==255,"preview ends on the slide");s.StopRenderingTimers();}

  // Themes: readable, valid, on installed fonts.
  double light(string hex){var c=(Color)ColorConverter.ConvertFromString(hex);double f(byte v){double x=v/255d;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);}return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}double contrast(string a,string c){double x=light(a),y=light(c);return(Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
  var themes=ThemeCatalog.All.Select(t=>t.Look).ToArray();need(themes.Length>=45&&themes.Select(t=>t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==themes.Length&&themes.All(t=>t.Decoration?.Valid!=false&&t.BackgroundEffect?.Valid!=false),"theme catalog valid and unique");
  foreach(var t in themes){if(t.ApplyBackground)need(new[]{t.Background,t.BackgroundEffect?.EndColor}.OfType<string>().All(x=>contrast(t.Color,x)>=4.5),t.Name+" text is readable on its background");else need(t.Decoration is {} d&&(d.OutlineWidth>0||d.ShadowColor!=null),t.Name+" has an edge that reads over video");}
  var installed=TestHand.FontNames().ToHashSet(StringComparer.OrdinalIgnoreCase);var missing=themes.Select(t=>t.Font).Distinct().Where(f=>!installed.Contains(f)).ToArray();need(missing.Length==0,"theme fonts installed: "+string.Join(", ",missing));

  // Slide menu edits.
  var doc=Workspace.Demo();var song=doc.Library[0];Workspace with(Presentation p){var d=doc with{Library=[p,..doc.Library.Skip(1)]};d.Validate();return d;}bool fails(Action a){try{a();return false;}catch(Exception e) when(e is InvalidDataException or InvalidOperationException){return true;}}
  var id=song.Cues[2].Id;var t2=SlideEdits.Transition(song,[id],TransitionKind.CircleOpen,1);with(t2);need(t2.Cues[2].Transition==TransitionKind.CircleOpen&&t2.Cues.Where(c=>c.Id!=id).SequenceEqual(song.Cues.Where(c=>c.Id!=id)),"transition touches one slide");need(fails(()=>SlideEdits.Transition(song,[Guid.NewGuid()],TransitionKind.Cut,1))&&fails(()=>SlideEdits.Transition(song,[id],TransitionKind.Cut,99)),"bad transition refused");
  var file=Path.Combine(VerificationFiles.Folder,"motion-roundtrip.presenter.json");var saved=with(SlideEdits.Animate(t2,[id],"Words rise",1.5));saved.Write(file);var back=Workspace.Read(file);File.Delete(file);need(back.Library[0].Cues[2].Transition==TransitionKind.CircleOpen&&back.Library[0].Cues[2].Visual.Elements[0].Animation=="Words rise","transition and animation survive save and reopen");
  var locked=song with{Cues=song.Cues.Select(c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e with{Locked=true}).ToArray()}}).ToArray()};need(SlideEdits.Animate(locked,[id],"Zoom in",1).Cues[2].Visual.Elements[0].Animation=="None","locked text keeps its animation");
  var hot=SlideEdits.Hotkey(song,id,"c");need(hot.Cues[2].Hotkey=="C"&&SlideEdits.Hotkey(hot,id," ").Cues[2].Hotkey==null&&fails(()=>SlideEdits.Hotkey(hot,song.Cues[0].Id,"C"))&&fails(()=>SlideEdits.Hotkey(song,id,"F5")),"hot key set, cleared and never stolen");
  var acted=SlideEdits.AddActions(song,id,doc.Macros[0].Actions);with(acted);need(acted.Cues[2].Actions.Length==2&&acted.Cues[2].Actions[0].Scene!.Elements[0].Id!=doc.Macros[0].Actions[0].Scene!.Elements[0].Id&&SlideEdits.RemoveAction(acted,id,0).Cues[2].Actions.Single().Kind==ActionKind.StartTimer,"actions added and removed");
  var verse=song.Groups[1];var longer=DraftChange.DuplicateCue(song,verse.Id,0);var split=SlideEdits.StartGroup(longer,verse.Id,1,"Tag","#4B8C6B");var sd=with(split);need(split.Groups.Length==5&&split.Arrangements[0].GroupIds.Length==8&&Rundown.Expand(sd,sd.Playlists[0]).Select(x=>x.CueId).SequenceEqual(Rundown.Expand(with(longer),doc.Playlists[0]).Select(x=>x.CueId)),"new group keeps every repeat in order");need(fails(()=>SlideEdits.StartGroup(longer,verse.Id,0,"X","#4B8C6B")),"first slide cannot split its group");
  var merged=SlideEdits.MoveToGroup(split,split.Groups[2].Id,0,song.Groups[2].Id);with(merged);need(merged.Groups.Length==4&&merged.Groups[2].CueIds.Length==2&&merged.Arrangements[0].GroupIds.Length==6,"moving the last slide removes the empty group");
  var narrow=split with{Arrangements=[split.Arrangements[0] with{GroupIds=[verse.Id]}]};need(fails(()=>SlideEdits.MoveToGroup(narrow,verse.Id,0,song.Groups[2].Id)),"a slide cannot vanish from an order");
  var chorded=song with{Cues=[song.Cues[0] with{Visual=new Scene("C",[new(Guid.NewGuid(),ShapeType.Text,"Lift your voice",0,0,900,300,Chords:[new(5,5,"G")])])},..song.Cues[1..]]};var box=chorded.Cues[0].Visual.Elements[0];var reworded=SlideEdits.Words(chorded,chorded.Cues[0].Id,new Dictionary<Guid,string>{[box.Id]="Lift your heart"});need(reworded.Cues[0].Visual.Elements[0] is {Value:"Lift your heart",Chords:[{Label:"G",Start:5}]},"quick edit keeps chords on their words");
 }
}
