using System.IO;
using Studio.Core;
namespace PresenterStudio;
static class WallTests{
 internal static void Run(Action<bool,string> need){
  Element box(string v,double x=100)=>new(Guid.NewGuid(),ShapeType.Text,v,x,100,1700,800);Cue slide(params Element[] e)=>new(Guid.NewGuid(),"S",new("S",e),[]);bool refused(Action a){try{a();return false;}catch(Exception e) when(e is InvalidOperationException or InvalidDataException){return true;}}
  var red=new TextRunStyle("#FF0000");var words=box("One two\r\nThree four\r\nFive") with{Chords=[new(0,1,"G"),new(9,10,"C"),new(21,22,"D")],TextStyles=[new(15,4,red)]};
  var plain=WallEdits.Plain(words);need(plain.Value=="One two\nThree four\nFive"&&plain.Chords![1].Start==8&&plain.Value.Substring(plain.TextStyles![0].Start,4)=="four","one kind of line ending keeps chords and letter styles");
  var (rest,line)=WallEdits.Lift(words,1);need(line.Value=="Three four"&&line.Chords is [{Start:0,Label:"C"}]&&line.Value.Substring(line.TextStyles![0].Start,4)=="four"&&rest.Value=="One two\nFive"&&rest.Chords!.Length==2&&rest.Chords[1].Start==8&&rest.TextStyles==null,"a line leaves with its chords and styles");
  var home=WallEdits.Drop(box("Top\nEnd") with{Color="#00FF00"},1,line);need(home.Value=="Top\nThree four\nEnd"&&home.Chords![0].Start==4&&home.Color=="#00FF00"&&home.Value.Substring(home.TextStyles![0].Start,4)=="four","and lands between two others in the look it finds there");
  need(WallEdits.Reorder(words,0,3).Value=="Three four\nFive\nOne two"&&WallEdits.Reorder(words,2,0).Value=="Five\nOne two\nThree four"&&WallEdits.Reorder(words,1,2).Value==plain.Value,"lines change places");
  var (a,b)=WallEdits.Split(words,8);need(a.Value=="One two"&&b.Value=="Three four\nFive"&&b.Chords![0].Start==0&&refused(()=>WallEdits.Split(words,0)),"words split at the cursor");need(WallEdits.Lift(box("Only"),0).Kept.Value=="","the last line can leave");
  Group group(string n,params Cue[] c)=>new(Guid.NewGuid(),n,"#3972BD",c.Select(x=>x.Id).ToArray());var logo=new Element(Guid.NewGuid(),ShapeType.Ellipse,"",10,10,80,80);
  var v1=slide(box("Alpha"),box("small",300));var v2=slide(box("Beta") with{X=400},logo);var ch=slide(box("Gamma"),logo with{Id=Guid.NewGuid()});var p=new Presentation(Guid.NewGuid(),"Song",[v1,v2,ch],[group("Verse 1",v1,v2),group("Chorus",ch)],[]);
  var first=v1.Visual.Elements[0];var after=v1.Visual with{Background="#112233",Elements=[first with{Color="#FFD84A",X=200,Value="Changed"},v1.Visual.Elements[1]]};
  var all=WallEdits.Spread(p,v1.Id,v1.Visual,after,WallEdits.Within(p,v1.Id,WallReach.Song));need(all.Cues.All(c=>c.Visual.Background=="#112233"&&c.Visual.Elements[0].Color=="#FFD84A")&&all.Cues[1].Visual.Elements[0].Value=="Beta"&&all.Cues[1].Visual.Elements[0].X==400&&all.Cues[2].Visual.Elements[0].X==200,"a look ripples, words stay, and place follows only what stood there");
  var some=WallEdits.Spread(p,v1.Id,v1.Visual,after,WallEdits.Within(p,v1.Id,WallReach.Section));need(ReferenceEquals(some.Cues[2],ch)&&some.Cues[1]!=v2,"a section stops at its edge");
  var off=WallEdits.Spread(p,v2.Id,v2.Visual,v2.Visual with{Elements=[v2.Visual.Elements[0]]},WallEdits.Within(p,v2.Id,WallReach.Song));need(off.Cues[2].Visual.Elements.Length==1&&off.Cues[0].Visual.Elements.Length==2,"taking a mark away takes its twins");
  var on=WallEdits.Spread(p,v1.Id,v1.Visual,v1.Visual with{Elements=[logo with{Id=Guid.NewGuid(),X=900},..v1.Visual.Elements]},WallEdits.Within(p,v1.Id,WallReach.Song));need(on.Cues.All(c=>c.Visual.Elements[0].X==900)&&on.Cues.Select(c=>c.Visual.Elements[0].Id).Distinct().Count()==3,"a new mark goes on every slide, under the words");
  var made=WallEdits.Twin(v1,"New slide",true);var more=WallEdits.Insert(p,v1.Id,made);need(more.Cues[1].Id==made.Id&&more.Groups[0].CueIds[1]==made.Id&&made.Visual.Elements[0].Value=="","a new slide sits after this one");
  var moved=WallEdits.Move(p,v1.Id,ch.Id,true);need(moved.Groups[1].CueIds.SequenceEqual([ch.Id,v1.Id])&&refused(()=>WallEdits.Move(p,ch.Id,v1.Id,false)),"slides change sections and none is left empty");
  // Saving over a copy that moved on.
  var mine=WallEdits.With(p,v1.Id,after);need(ReferenceEquals(WallEdits.Merge(p,mine,p),mine)&&WallEdits.Changes(p,mine)==1&&WallEdits.Changes(p,p)==0,"saving counts what changed");var renamed=p with{Title="New name",Cues=[v1 with{Notes="n"},v2,ch]};var kept=WallEdits.Merge(p,mine,renamed);need(kept.Title=="New name"&&kept.Cues[0].Notes=="n"&&kept.Cues[0].Visual.Background=="#112233","saving keeps what changed elsewhere");
  need(refused(()=>WallEdits.Merge(p,mine,null))&&refused(()=>WallEdits.Merge(p,mine,SlideEdits.Remove(p,[v1.Id])))&&refused(()=>WallEdits.Merge(p,more,moved)),"unsafe saves are refused");
  // Requests in plain words.
  var fonts=new[]{"Segoe UI","Georgia"};Telling? ask(string s)=>Tell.Read(s,p,v2.Id,fonts,[new("Warm sanctuary","#19130E","Georgia","#F9E7C4",100,"Center",false,false)]);Element did(string s,Cue c)=>ask(s)!.Change!(c).Visual.Elements[0];
  var ask1=ask("make the chorus yellow and bigger")!;need(ask1.Cues.SequenceEqual([ch.Id])&&did("make the chorus yellow and bigger",ch) is{Color:"#FFD84A",Size:>64},"the chorus turns yellow and grows");need(ask("Whole song: font Georgia, bold!")!.Cues.Length==3&&did("Whole song: font Georgia, bold!",v1) is{Font:"Georgia",Bold:true},"a font by name everywhere");
  var both=ask("dark blue background and white words")!.Change!(v2).Visual;need(both.Background=="#14284B"&&both.Elements[0].Color=="#FFFFFF"&&ask("bigger")!.Cues.SequenceEqual([v2.Id]),"each color lands on what it names");need(did("words rise",v1).Animation=="Words rise"&&did("no shadow",v1).Decoration!.ShadowColor==null&&did("size 90",v1).Size==90,"movement, shadow and size");
  need(did("warm sanctuary",v1).Font=="Georgia"&&ask("add a slide")!.Do=="add"&&ask("hello there")==null&&ask("verse 1 red")!.Cues.Length==2,"looks and tools by name, and nothing from nonsense");foreach(var c in both.Elements.Where(e=>e.Type==ShapeType.Text))need(c.Value!="","words are never lost");
  need(WallEdits.Blend("#000000","#FFFFFF",.5)=="#FF808080"&&WallEdits.Between(v1.Visual,after,.5).Elements[0].X==150&&ReferenceEquals(WallEdits.Between(v1.Visual,after,1),after),"a change can be shown as movement");
 }
}
