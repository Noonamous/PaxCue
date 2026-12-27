using System.Text;
namespace Studio.Core;
/// <summary>The rest of the live section and the order of the song, held as they were when the slide was taken.</summary>
public sealed record LiveChart(Occurrence[] Section,string[] Order,string[] Colors,int At){
 public static LiveChart Of(Occurrence[] list,int from,int to,int at){
  var names=new List<string>();var colors=new List<string>();int now=0,group=-1;for(int i=from;i<=to;i++){if(list[i].GroupIndex==group)continue;group=list[i].GroupIndex;if(group==list[at].GroupIndex)now=names.Count;names.Add(list[i].Section);colors.Add(list[i].Color);}
  return new(list[from..(to+1)].Where(o=>o.GroupIndex==list[at].GroupIndex).ToArray(),names.ToArray(),colors.ToArray(),now);
 }
}
// Chart layouts for stage screens. They are ordinary stage layouts, so they can be copied, restyled, sent to one
// screen only or chosen by a slide, and like every stage object they never draw on an audience screen.
public static class ChartStage{
 public static readonly string[] Layouts=["Chart","Chart + capo","Chart numbers"];
 public static readonly string[] Bindings=["Current section chart","Current section chart + capo","Current section chart numbers","Next chart","Next chart + capo","Next chart numbers","Song order","Chart details","Chart details + capo"];
 public static bool Charted(string layout)=>Layouts.Contains(layout);
 /// <summary>True for objects drawn as chords over words instead of plain text.</summary>
 public static bool Drawn(string binding)=>binding.StartsWith("Current section chart")||binding.StartsWith("Next chart")||binding=="Song order";
 public static ChartLine[] Lines(Occurrence? o,string binding){
  if(o==null)return [];bool numbers=binding.EndsWith("numbers"),capo=binding.EndsWith("+ capo");var key=ChartMusic.NormalizeKey(o.Key);
  return SongCharts.Read(o.Cue.Visual).Select(l=>numbers||capo?ChartMusic.Move(l,key,capo?ChartMusic.Shape(key,o.Capo):key,numbers):l).ToArray();
 }
 public static string Details(Occurrence? o,bool capo){
  if(o==null)return "";var key=ChartMusic.NormalizeKey(o.Key);return string.Join("    ",new[]{o.Key==""?"":"Key "+o.Key,capo&&o.Capo>0?"Capo "+o.Capo+(key==""?"":", play "+ChartMusic.Shape(key,o.Capo)):"",o.Pace}.Where(x=>x!=""));
 }
 /// <summary>The same words for places that can only show plain text.</summary>
 public static string Plain(Snapshot s,string binding)=>binding switch{"Song order"=>string.Join("   ",s.Chart?.Order??[]),"Chart details"=>Details(s.Current,false),"Chart details + capo"=>Details(s.Current,true),_=>!s.Layers.ContainsKey(Plane.Slide)&&binding[0]=='C'?"":string.Join("\n",Lines(binding[0]=='N'?s.Next:s.Current,binding).Select(ChartMusic.Write))};
 public static Scene Starting(string name){
  static Element words(string binding,string sample,double x,double y,double w,double h,double size,string color="#FFFFFF",string align="Left",bool bold=false,string? show=null)=>new(Guid.NewGuid(),ShapeType.Text,sample,x,y,w,h,color,size,align,1,"Segoe UI",bold,Binding:binding,Show:show);
  static Element box(double y,double h,string color,string? show=null)=>new(Guid.NewGuid(),ShapeType.Rectangle,"",0,y,1920,h,color,Show:show);
  var kind=name=="Chart + capo"?" + capo":name=="Chart numbers"?" numbers":"";bool numbers=kind==" numbers";string details=kind==" + capo"?" + capo":"";
  return new(name,[box(0,92,"#1A1E26"),words("Presentation","Song title",48,0,900,92,42,bold:true),words("Chart details"+details,kind==" + capo"?"Key E    Capo 2, play D    72 BPM  4/4":"Key E    72 BPM  4/4",960,0,912,92,36,"#FFD75E","Right"),
   words("Song order","Verse 1   Chorus   Verse 2   Chorus   Bridge",48,104,1824,52,30),
   words("Current section chart"+kind,numbers?"[1]Let the morning [4]shine\n[6m]All the earth will [5]sing":"[E]Let the morning [A]shine\n[C#m]All the earth will [B]sing",48,172,1824,540,120),
   box(728,214,"#12151B"),words("None","NEXT",48,740,130,46,30,"#8E97A6",bold:true),words("Next group","Chorus",180,740,1690,46,32,"#C9D1DE"),words("Next chart"+kind,numbers?"[4]Lift your voice and [1]sing":"[A]Lift your voice and [E]sing",48,792,1824,142,64,"#C9D1DE"),
   box(92,84,"#512A35","Stage message up"),words("Stage message","Message to the stage",30,92,1860,84,45,align:"Center",show:"Stage message up"),
   box(956,124,"#1A1E26"),words("Clock","10:42 AM",48,956,800,124,48,"#C9D1DE"),words("Timer","00:05:00",1072,956,800,124,48,"#90EE90","Right")],"#000000");
 }
}
/// <summary>Native files need a real character under every chord. A chord beside the words gets an unseen one, balanced so centered lyrics stay centered.</summary>
public static class ChartAnchors{
 const char Hook='\u200b',Room='\u2001';
 public static Element Hold(Element e){
  if(e.Type!=ShapeType.Text||e.Chords is not{Length:>0} all||!all.Any(m=>Beside(e.Value,m)))return e;
  var text=new StringBuilder();var marks=new List<ChordMark>();var spans=e.TextStyles;int at=0,shift=0;
  void put(int where,string s){spans=spans?.Select(x=>x.Start>=where?x with{Start=x.Start+s.Length}:x.Start+x.Length>where?x with{Length=x.Length+s.Length}:x).ToArray();shift+=s.Length;}
  foreach(var line in e.Value.Split('\n')){
   if(at>0)text.Append('\n');bool band=string.IsNullOrWhiteSpace(line);int left=0,right=0,start=text.Length;var mine=new List<ChordMark>();int i=0;
   foreach(var m in all.Where(m=>m.Start>=at&&m.Start<=at+line.Length&&(m.Start<at+line.Length||line.Length==0||m.End==m.Start)).OrderBy(m=>m.Start)){
    int s=m.Start-at;text.Append(line,i,s-i);i=s;if(!Beside(e.Value,m)){mine.Add(new(text.Length,text.Length+m.End-m.Start,m.Label));continue;}
    int pad=band?1:Math.Max(1,(m.Label.Length+1)/2);if(s>0)right+=pad;else left+=pad;put(text.Length,Hook+new string(Room,pad));mine.Add(new(text.Length,text.Length+1,m.Label));text.Append(Hook).Append(Room,pad);
   }
   text.Append(line,i,line.Length-i);
   if(!band&&e.Align=="Center"){int more=right-left;if(more>0){text.Insert(start,new string(Room,more));put(start,new string(Room,more));mine=mine.Select(m=>m with{Start=m.Start+more,End=m.End+more}).ToList();}else if(more<0){put(text.Length,new string(Room,-more));text.Append(Room,-more);}}
   marks.AddRange(mine);at+=line.Length+1;
  }
  return e with{Value=text.ToString(),Chords=marks.ToArray(),TextStyles=spans};
 }
 static bool Beside(string text,ChordMark m)=>m.End==m.Start&&(m.Start>=text.Length||text[m.Start] is not(Hook or Room));
}
