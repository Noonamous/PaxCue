using System.Text.RegularExpressions;
namespace Studio.Core;
// Turns pasted lyrics into an editable song. Headings such as "Verse 1", "[Chorus]" or "Bridge:"
// start a group; a heading that repeats, with or without its words, repeats that group in the order.
public static class SongText{
 static readonly Regex heading=new(@"^\s*[\[\(]?\s*(?<name>(?:verse|chorus|pre[- ]?chorus|bridge|tag|intro|outro|ending|refrain|interlude|vamp|turnaround|instrumental|hook)(?:\s*\d{1,2}[a-z]?)?)\s*(?:[x×]\s*(?<times>\d))?\s*[\]\)]?\s*:?\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static string Title(string s)=>string.Join(" ",s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(w=>char.ToUpperInvariant(w[0])+w[1..].ToLowerInvariant()));
 public static string Color(string name)=>name.StartsWith("Verse")?"#3F7CAC":name.StartsWith("Chorus")||name.StartsWith("Refrain")?"#B0514F":name.StartsWith("Bridge")?"#8067A8":name.StartsWith("Pre")?"#C98B3C":"#4B8C6B";
 public static Presentation Build(string title,string text,int linesPerSlide=2,SongMetadata? metadata=null){
  if(string.IsNullOrWhiteSpace(title))throw new InvalidDataException("Give the song a title.");if(text.Length>200_000)throw new InvalidDataException("That text is too long for one song.");if(linesPerSlide is <1 or >12)throw new InvalidDataException("Use 1 to 12 lines on each slide.");
  var blocks=new List<(string Name,bool Named,int Times,List<List<string>> Stanzas)>();List<string>? stanza=null;
  foreach(var raw in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')){
   var line=raw.Trim();if(line.Length==0){stanza=null;continue;}var h=heading.Match(line);
   if(h.Success){blocks.Add((Title(h.Groups["name"].Value.Replace('-',' ')),true,h.Groups["times"].Success?Math.Clamp(int.Parse(h.Groups["times"].Value),1,9):1,[]));stanza=null;continue;}
   // Without headings, each stanza becomes its own verse.
   if(blocks.Count==0||stanza==null&&!blocks[^1].Named)blocks.Add(("",false,1,[]));if(stanza==null)blocks[^1].Stanzas.Add(stanza=[]);stanza.Add(line);
  }
  var cues=new List<Cue>();var groups=new List<Group>();var order=new List<Guid>();var bodies=new Dictionary<Guid,string>();int verse=0;
  foreach(var (given,named,times,stanzas) in blocks){
   var name=named?given:"Verse "+ ++verse;var body=string.Join("\n\n",stanzas.Select(s=>string.Join("\n",s)));
   var same=groups.FirstOrDefault(g=>g.Name.Equals(name,StringComparison.OrdinalIgnoreCase)&&(body==""||bodies[g.Id]==body));
   if(same==null){
    if(body=="")continue;int n=2;var unique=name;while(groups.Any(g=>g.Name.Equals(unique,StringComparison.OrdinalIgnoreCase)))unique=name+" ("+n++ +")";
    var made=stanzas.SelectMany(s=>s.Chunk(linesPerSlide)).Select((lines,i)=>{var parsed=ChordSong.ParseInline(string.Join("\n",lines));var scene=Scene.Text(parsed.Text);return new Cue(Guid.NewGuid(),i==0?unique:$"{unique} ({i+1})",parsed.Marks.Length==0?scene:scene with{Elements=scene.Elements.Select(e=>e with{Chords=parsed.Marks}).ToArray()},[]);}).ToArray();
    cues.AddRange(made);same=new Group(Guid.NewGuid(),unique,Color(unique),made.Select(c=>c.Id).ToArray());groups.Add(same);bodies[same.Id]=body;
   }
   for(int i=0;i<times;i++)order.Add(same.Id);
  }
  if(cues.Count==0){var c=new Cue(Guid.NewGuid(),"Slide 1",Scene.Text("New slide"),[]);cues.Add(c);groups.Add(new(Guid.NewGuid(),"Verse 1",Color("Verse"),[c.Id]));order.Add(groups[0].Id);}
  var song=new Presentation(Guid.NewGuid(),title.Trim(),cues.ToArray(),groups.ToArray(),order.SequenceEqual(groups.Select(g=>g.Id))?[]:[new(Guid.NewGuid(),"Song order",order.ToArray())],metadata==new SongMetadata()?null:metadata);
  foreach(var c in song.Cues)Workspace.ValidateScene(c.Visual);return song;
 }
}
/// <summary>Measures how long each service item was live, without taking or changing anything itself.</summary>
public sealed class RehearsalClock{
 readonly Dictionary<Guid,double> spent=[];Guid? current;DateTimeOffset since;public DateTimeOffset Started{get;}
 public RehearsalClock(DateTimeOffset now)=>Started=since=now;
 public void Observe(Guid? entry,DateTimeOffset now){if(entry==current)return;Close(now);current=entry;since=now;}
 void Close(DateTimeOffset now){if(current is Guid id)spent[id]=spent.GetValueOrDefault(id)+Math.Max(0,(now-since).TotalSeconds);since=now;}
 /// <summary>Whole seconds per item, including the item live now. Going back to an item adds to its time.</summary>
 public IReadOnlyDictionary<Guid,int> Measure(DateTimeOffset now){Close(now);return spent.ToDictionary(x=>x.Key,x=>(int)Math.Clamp(Math.Round(x.Value),0,86400));}
}
