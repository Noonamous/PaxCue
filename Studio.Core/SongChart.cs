using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Studio.Core;
/// <summary>What a song keeps about its chart beyond its slides: the key it was written in, capo, speed and the typed lines.</summary>
public sealed record SongChart(string Key="",int Capo=0,string Tempo="",string Meter="",int Lines=3,ChartPart[]? Parts=null,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]bool SplitLongLines=false,
 [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]bool PreferNumbers=false){
 [System.Text.Json.Serialization.JsonIgnore]
 public bool Valid=>Key is not null&&(Key==""||ChartMusic.NormalizeKey(Key)==Key)&&Capo is >=0 and <=11&&Tempo is{Length:<=30}&&Meter is{Length:<=30}&&Lines is >=1 and <=12&&
  (Parts==null||Parts.Length<=500&&Parts.All(p=>p?.Lines is{Length:<=3000}&&p.Lines.All(l=>l is{Length:<=6000}))&&Parts.Select(p=>p.Group).Distinct().Count()==Parts.Length);
}
/// <summary>The typed lines of one slide group, in the key the chart was written in.</summary>
public sealed record ChartPart(Guid Group,string[] Lines);
public sealed record ChartSection(Guid Id,string Name,string Color,string[] Lines);
/// <summary>A song opened as a chart. Lines are in Key; Target is the key it is played in.</summary>
public sealed record ChartDoc(string Key,string Target,int Capo,string Tempo,string Meter,int Lines,ChartSection[] Sections,bool SplitLongLines=false,bool PreferNumbers=false){
 public string Shape=>ChartMusic.Shape(Target,Capo);
 /// <summary>A line as it reads on the page: in the playing key, in capo shapes or as numbers.</summary>
 public ChartLine Line(string raw,bool capo=false,bool numbers=false){var to=capo?Shape:Target;return ChartMusic.Move(ChartMusic.Parse(raw),Key,to,numbers);}
}
public sealed record ChartSlide(string Text,ChordMark[] Marks,bool Band);
// A chart is another way to see and edit the same slides. The slides stay the truth: anything changed in Edit or
// Reflow is read back from them, and the typed lines are only trusted while they still produce those slides.
public static class SongCharts{
 // ---- Lines and slides ----
 /// <summary>Chart lines as one slide: words the audience sees, with the chords kept as marks the audience never gets.</summary>
 public static ChartSlide Slide(IEnumerable<ChartLine> lines){
  var text=new StringBuilder();var marks=new List<ChordMark>();bool first=true,band=false;
  foreach(var l in lines){
   if(!first)text.Append('\n');first=false;band|=l.Band;int at=text.Length;text.Append(l.Text);
   foreach(var t in l.Tokens){var label=t.Kind==ChartMark.Cue&&!ChartMusic.IsCue(t.Label)?"("+t.Label.Trim('(',')')+")":t.Label;if(label.Length>64)throw new InvalidDataException("Shorten this chord or direction: "+label[..40]+"…");marks.Add(new(at+t.At,at+t.At+(t.Loose?0:t.At+1<l.Text.Length&&char.IsHighSurrogate(l.Text[t.At])?2:1),label));}
  }
  return new(text.ToString(),marks.ToArray(),band);
 }
 // The editor keeps the source line. Only the slide gets a line break. A chord at a removed space
 // leads into the second phrase, and every syllable anchor moves by the same UTF-16 offset as its word.
 static ChartLine[] Phrases(ChartLine line){
  var text=line.Text;var words=Regex.Matches(text,@"\S+");
  if(words.Count<2)return [line];
  int cut=1,best=-1,distance=int.MaxValue;
  static string Bare(string word)=>word.Trim('\'','"','(',')','.',',','!','?',':',';').ToLowerInvariant();
  for(int n=1;n<words.Count;n++){
   var left=words[n-1];var right=words[n];int end=left.Index+left.Length,remain=text.Length-right.Index;
   bool punctuation=",;:.!?—–-".Contains(left.Value[^1]);
   bool dangles=!punctuation&&Bare(left.Value) is "the" or "a" or "an" or "to" or "from" or "of" or "at" or "on" or "with" or "in";
   int rank=Math.Min(end,remain)*3<text.Length||dangles?0:punctuation||right.Value[0]=='('?5:Bare(right.Value) switch{
    "and" or "or" or "but" or "for" or "so" or "when" or "since" or "until" or "while" or "if" or "because" or "though" or "where"=>4,
    "i" or "we" or "he" or "she" or "they" or "i'm" or "we're" or "it's"=>3,
    "you" or "that" or "who" or "which" or "what"=>2,
    "to" or "in" or "a" or "of" or "with" or "from" or "the" or "at"=>1,_=>0
   };
   int gap=Math.Abs(end-remain)+(dangles?6:0);
   if(rank>best||rank==best&&gap<distance){best=rank;cut=n;distance=gap;}
  }
  int start=words[cut].Index,stop=words[cut-1].Index+words[cut-1].Length;
  return [new(text[..stop],line.Tokens.Where(t=>t.At<stop).ToArray(),false),
   new(text[start..],line.Tokens.Where(t=>t.At>=stop).Select(t=>t with{At=Math.Max(0,t.At-start),Loose=t.Loose||t.At<start}).ToArray(),false)];
 }
 /// <summary>Splits lines into slides. A band line never shares a slide with lyrics, so the audience slide stays empty.</summary>
 public static ChartLine[][] Split(IEnumerable<ChartLine> lines,int per,bool splitLongLines=false){
  var made=new List<ChartLine[]>();var block=new List<ChartLine>();
  void flush(){if(block.Count>0){made.Add(block.ToArray());block.Clear();}}
  foreach(var l in lines.Where(l=>!l.Empty)){
   if(splitLongLines&&!l.Band&&l.Text.Length>40){flush();made.Add(Phrases(l));continue;}
   if(block.Count>0&&(block[0].Band!=l.Band||block.Count>=per))flush();
   block.Add(l);
  }
  flush();return made.ToArray();
 }
 /// <summary>The words of a slide: its own text box, never a clock, a credit or a hidden object.</summary>
 public static Element? Words(Scene s){
  Element? best=null;foreach(var e in s.Elements)if(e.Type==ShapeType.Text&&e.Binding=="None"&&!e.Hidden&&(best==null||(e.Chords?.Length>0)&&!(best.Chords?.Length>0)||(e.Chords?.Length>0)==(best.Chords?.Length>0)&&e.Size>best.Size))best=e;return best;
 }
 /// <summary>Each line of a slide typed out as chart text. Spacing characters from other programs are not words.</summary>
 public static string[] Typed(Element e){
  var made=new List<string>();int at=0;static bool gap(char c)=>c is '\u200b' or '\u2001' or '\r';
  foreach(var line in e.Value.Split('\n')){
   var marks=(e.Chords??[]).Where(m=>m.Start>=at&&m.Start<=at+line.Length).OrderBy(m=>m.Start).ToArray();bool words=line.Any(c=>!gap(c)&&!char.IsWhiteSpace(c));
   if(!words)made.Add(ChartMusic.Write(new("",marks.Select(m=>new ChartToken(0,m.Label,ChartMusic.IsBar(m.Label)?ChartMark.Bar:ChartMark.Chord,true)).ToArray(),true)));
   else{
    var b=new StringBuilder();int i=0;
    void text(int to){for(;i<to;i++)if(!gap(line[i])&&!(char.IsWhiteSpace(line[i])&&(b.Length==0||b[^1]==' ')))b.Append(char.IsWhiteSpace(line[i])?' ':line[i]);}
    foreach(var m in marks){int s=m.Start-at;text(s);bool loose=m.End==m.Start||s>=line.Length||gap(line[s])||char.IsWhiteSpace(line[s]);if(loose&&s>=line.Length&&b.Length>0&&b[^1]!=' ')b.Append(' ');b.Append('[').Append(m.Label).Append(']');if(loose)b.Append(' ');}
    text(line.Length);made.Add(b.ToString().Trim());
   }
   at+=line.Length+1;
  }
  return made.ToArray();
 }
 /// <summary>What a slide shows, line by line, for a stage screen or a printed page.</summary>
 public static ChartLine[] Read(Scene? s)=>s==null||Words(s) is not Element e?[]:Typed(e).Select(ChartMusic.Parse).Where(l=>!l.Empty).ToArray();
 static string Tidy(string raw)=>ChartMusic.Write(ChartMusic.Parse(raw));
 static string Moved(string raw,string from,string to)=>ChartMusic.Write(ChartMusic.Move(ChartMusic.Parse(raw),from,to));
 // ---- Song to chart and back ----
 public static ChartDoc Open(Presentation p){
  var c=p.Chart??new SongChart(Lines:Math.Clamp(p.Cues.Select(x=>Words(x.Visual)?.Value.Split('\n').Length??0).DefaultIfEmpty(3).Max(),1,4));var target=ChartMusic.NormalizeKey(p.Metadata?.Key);var key=c.Key==""||target==""||c.Key.EndsWith('m')!=target.EndsWith('m')?target:c.Key;
  var typed=(c.Parts??[]).ToDictionary(x=>x.Group,x=>x.Lines);var cues=p.Cues.ToDictionary(cue=>cue.Id);
  return new(key,target,c.Capo,c.Tempo,c.Meter,c.Lines,p.Groups.Select(g=>{
   var shown=g.CueIds.SelectMany(id=>Words(cues[id].Visual) is Element e?Typed(e):[]).Where(l=>l!="").Select(Tidy).ToArray();
   var kept=typed.GetValueOrDefault(g.Id);bool same=kept!=null&&Produces(kept,key,target,c.SplitLongLines).SequenceEqual(shown);return new ChartSection(g.Id,g.Name,g.Color,same?kept!:shown.Select(l=>Moved(l,target,key)).ToArray());
  }).ToArray(),c.SplitLongLines,c.PreferNumbers);
 }
 // The tidy lines a slide would read back as, so typed and shown lines can be compared fairly.
 static IEnumerable<string> Produces(string[] lines,string key,string target,bool splitLongLines){
  foreach(var raw in lines){
   var l=ChartMusic.Move(ChartMusic.Parse(raw),key,target);if(l.Empty)continue;
   var page=splitLongLines&&!l.Band&&l.Text.Length>40?Phrases(l):[l];
   foreach(var row in Typed(AsElement(Slide(page))))yield return Tidy(row);
  }
 }
 static Element AsElement(ChartSlide s)=>new(Guid.Empty,ShapeType.Text,s.Text,0,0,1,1,Chords:s.Marks);
 /// <summary>Puts a chart back on the song's slides. Slides whose lines did not change are left exactly as they are.</summary>
 public static Presentation Save(Presentation p,ChartDoc d){
  if(d.Target!=""&&d.Key=="")d=d with{Key=d.Target};var was=Open(p);var cues=p.Cues.ToDictionary(c=>c.Id);var sample=p.Cues.FirstOrDefault(c=>Words(c.Visual) is{Binding:"None"});
  var old=p.Groups.ToDictionary(g=>g.Id);var groups=new List<Group>();bool resplit=d.Lines!=was.Lines||d.SplitLongLines!=was.SplitLongLines;
  foreach(var s in d.Sections){
   var lines=s.Lines.Select(ChartMusic.Parse).Where(l=>!l.Empty).Select(l=>ChartMusic.Move(l,d.Key,d.Target)).ToArray();var known=old.GetValueOrDefault(s.Id);
   if(known==null){var made=Split(lines,d.Lines,d.SplitLongLines).Select((x,i)=>Fresh(sample,s.Name,i,Slide(x))).ToArray();foreach(var c in made)cues.Add(c.Id,c);groups.Add(new(s.Id,s.Name,s.Color,made.Select(c=>c.Id).ToArray()));continue;}
   var slots=known.CueIds.Where(id=>Words(cues[id].Visual)!=null).ToArray();var shape=slots.Select(id=>SongCharts.Read(cues[id].Visual)).ToArray();var now=shape.SelectMany(x=>x).ToArray();
   ChartLine[][] pages;var ids=known.CueIds.ToList();
   if(!resplit&&!d.SplitLongLines&&now.Length==lines.Length&&now.Select(l=>l.Band).SequenceEqual(lines.Select(l=>l.Band))){pages=new ChartLine[slots.Length][];int at=0;for(int i=0;i<slots.Length;i++){pages[i]=lines[at..(at+shape[i].Length)];at+=shape[i].Length;}}
   else pages=Split(lines,d.Lines,d.SplitLongLines);
   // A group shown inside another group keeps that group's slides safe by working on its own copies.
   Guid last=Guid.Empty;bool shared(Guid id)=>p.Groups.Any(g=>g.Id!=known.Id&&g.CueIds.Contains(id));
   for(int i=0;i<Math.Max(pages.Length,slots.Length);i++){
    if(i>=pages.Length){var gone=cues[slots[i]];if(gone.Actions.Length>0||gone.Follow!=null||gone.Hotkey!=null||!string.IsNullOrWhiteSpace(gone.Notes))throw new InvalidOperationException($"{gone.Name} would go away, and it has its own actions, timing, hot key or notes. Move those first.");ids.Remove(slots[i]);continue;}
    if(i>=slots.Length){var more=Fresh(slots.Length>0?cues[slots[^1]]:sample,s.Name,i,Slide(pages[i]));cues.Add(more.Id,more);int after=i>0?ids.IndexOf(last):ids.Count-1;ids.Insert(after+1,last=more.Id);continue;}
    last=slots[i];if(pages[i].Select(ChartMusic.Write).SequenceEqual(shape[i].Select(ChartMusic.Write)))continue;
    var prior=cues[slots[i]];
    if((resplit||pages.Length!=slots.Length)&&(prior.Actions.Length>0||prior.Follow!=null||prior.Hotkey!=null||!string.IsNullOrWhiteSpace(prior.Notes)))
     throw new InvalidOperationException($"Reflow would change {prior.Name}, which has its own actions, timing, hot key or notes. Move those first.");
    var c=With(prior,Slide(pages[i]));if(shared(c.Id)){c=c with{Id=Guid.NewGuid(),Hotkey=null};ids[ids.IndexOf(slots[i])]=c.Id;last=c.Id;}cues[c.Id]=c;
   }
   groups.Add(known with{Name=s.Name,Color=s.Color,CueIds=ids.ToArray()});
  }
  var used=groups.SelectMany(g=>g.CueIds).ToHashSet();var before=p.Groups.SelectMany(g=>g.CueIds).ToHashSet();var keep=groups.Select(g=>g.Id).ToHashSet();
  foreach(var g in p.Groups.Where(g=>!keep.Contains(g.Id)))foreach(var id in g.CueIds.Where(id=>!used.Contains(id)))if(cues[id].Actions.Length>0)throw new InvalidOperationException($"{cues[id].Name} has its own actions. Move those before removing {g.Name}.");
  var ordered=new List<Cue>();var seen=new HashSet<Guid>();foreach(var c in p.Cues.Where(c=>!before.Contains(c.Id)))if(seen.Add(c.Id))ordered.Add(cues[c.Id]);foreach(var id in groups.SelectMany(g=>g.CueIds))if(seen.Add(id))ordered.Add(cues[id]);
  var meta=p.Metadata??new SongMetadata();if(d.Target!=ChartMusic.NormalizeKey(meta.Key))meta=meta with{Key=d.Target};
  var saved=p with{Cues=ordered.ToArray(),Groups=groups.ToArray(),Arrangements=p.Arrangements.Select(a=>a with{GroupIds=a.GroupIds.Where(keep.Contains).ToArray()}).Where((a,i)=>a.GroupIds.Length>0||p.Arrangements[i].GroupIds.Length==0).ToArray(),Metadata=meta==new SongMetadata()&&p.Metadata==null?null:meta,Chart=new(d.Key,d.Capo,d.Tempo,d.Meter,d.Lines,d.Sections.Select(s=>new ChartPart(s.Id,s.Lines)).ToArray(),d.SplitLongLines,d.PreferNumbers)};
  if(saved.Cues.Length>3000)throw new InvalidDataException("A song can have up to 3,000 slides.");
  if(!saved.Chart!.Valid)throw new InvalidDataException("Check the chart details.");foreach(var c in saved.Cues)Workspace.ValidateScene(c.Visual);return saved;
 }
 static Cue With(Cue c,ChartSlide s){
  var e=Words(c.Visual)!;if(e.Locked&&e.Value!=s.Text)throw new InvalidOperationException($"The words on {c.Name} are locked. Unlock them in Edit first.");
  return c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(x=>x.Id==e.Id?x with{Value=s.Text,Chords=s.Marks,TextStyles=x.TextStyles==null?null:RichText.Remap(x.Value,s.Text,x.TextStyles)}:x).ToArray()}};
 }
 // A new slide looks like its neighbour but brings none of its actions.
 static Cue Fresh(Cue? like,string name,int index,ChartSlide s){
  var label=index==0?name:$"{name} ({index+1})";var blank=like==null?new Cue(Guid.NewGuid(),label,Scene.Text(""),[]):new Cue(Guid.NewGuid(),label,like.Visual with{Name=label,Elements=ObjectGroups.Copy(like.Visual.Elements).Select(e=>e with{Locked=false}).ToArray()},[],"",like.Transition,like.TransitionSeconds);
  return With(blank with{Visual=blank.Visual with{Elements=blank.Visual.Elements.Select(e=>e.Id==Words(blank.Visual)!.Id?e with{Value="",Chords=null,TextStyles=null}:e).ToArray()}},s);
 }
 /// <summary>A new song from chart sections in playing order. A part that comes back word for word is one group used again.</summary>
 public static Presentation Build(string title,SongMetadata meta,ChartDoc d,Func<string,string>? color=null){
  color??=SongText.Color;var parts=new List<ChartSection>();var order=new List<Guid>();
  foreach(var s in d.Sections){
   var name=s.Name.Trim()==""?"Section":s.Name.Trim();var same=parts.FirstOrDefault(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase)&&(s.Lines.All(string.IsNullOrWhiteSpace)||x.Lines.SequenceEqual(s.Lines)))??parts.FirstOrDefault(x=>Regex.IsMatch(x.Name,"^"+Regex.Escape(name)+@" \(\d+\)$",RegexOptions.IgnoreCase)&&x.Lines.SequenceEqual(s.Lines));
   // "Chorus (2x)" with nothing under it is the chorus already printed, not an empty part that would vanish from the order.
   if(same==null&&s.Lines.All(string.IsNullOrWhiteSpace)){var plain=ChartNames.Base(name);same=parts.LastOrDefault(x=>ChartNames.Base(x.Name).Equals(plain,StringComparison.OrdinalIgnoreCase));if(same==null&&!plain.Any(char.IsDigit))same=parts.LastOrDefault(x=>Regex.Replace(ChartNames.Base(x.Name),@"\s*[0-9]+[A-Z]?$","").Equals(plain,StringComparison.OrdinalIgnoreCase));}
   if(same==null){int n=2;var unique=name;while(parts.Any(x=>x.Name.Equals(unique,StringComparison.OrdinalIgnoreCase)))unique=$"{name} ({n++})";same=new(Guid.NewGuid(),unique,color(name),s.Lines);parts.Add(same);}
   order.Add(same.Id);
  }
  var blank=new Presentation(Guid.NewGuid(),title.Trim()==""?"Untitled":title.Trim(),[],[],[],meta==new SongMetadata()?null:meta);var made=Save(blank,d with{Sections=parts.ToArray()});
  if(made.Cues.Length==0)throw new InvalidDataException($"{made.Title} has no lyrics or chords.");
  return order.SequenceEqual(parts.Select(x=>x.Id))?made:made with{Arrangements=[new(Guid.NewGuid(),"Song order",order.ToArray())]};
 }
 // ---- Files ----
 /// <summary>Chart-mode text follows the same path as Paste, including chords aligned above words.
 /// Keep ordinary presentation text imports on their own path.</summary>
 public static ImportResult ReadChartText(string text,string fallback){
  if(text.Length>2_000_000)throw new InvalidDataException("Chart text exceeds 2 MB.");
  var input=new StringBuilder();var warnings=new HashSet<string>();int rows=0;
  using var reader=new StringReader(text);
  while(reader.ReadLine() is string line){
   var trim=line.Trim();
   if(trim.StartsWith('#'))continue;
   if(line.Length>6000||++rows>6000)throw new InvalidDataException("Choose a smaller chart. The limit is 6,000 lines and 6,000 characters per line.");
   if(trim.StartsWith('{')){
    var d=Regex.Match(trim,@"^\{\s*([\w-]+)\s*(?::\s*(.*?))?\}$");
    if(!d.Success)throw new InvalidDataException($"Check the chart directive on line {rows}.");
    var key=d.Groups[1].Value.ToLowerInvariant();var value=d.Groups[2].Value;
    if(key is "composer" or "author" or "writers")key="writer";
    if(key is "end_of_chorus" or "eoc" or "end_of_verse" or "eov" or "end_of_bridge" or "eob")continue;
    if(key is not ("t" or "title" or "artist" or "st" or "subtitle" or "writer" or "publisher" or "copyright" or "ccli" or "key" or "capo" or "tempo" or "time" or "comment" or "c" or "ci" or "soc" or "start_of_chorus" or "sov" or "start_of_verse" or "sob" or "start_of_bridge")){
     if(warnings.Count<20)warnings.Add("Unmapped chart directive: "+key[..Math.Min(50,key.Length)]);
     continue;
    }
    line="{"+key+": "+value+"}";
   }else if(ChartMusic.BadBrackets(line))throw new InvalidDataException($"Check the chord brackets on line {rows}.");
   input.AppendLine(line);
  }
  var song=FromText(ChartPdf.Plain(input.ToString()),fallback,held: _=>warnings.Add(ChartAudience.Guidance));
  return new(song,warnings.ToArray());
 }
 /// <summary>Reads the plain chart text the PDF reader writes: details in braces, then sections and lines.</summary>
 public static Presentation FromText(string text,string fallback,int lines=3,Func<string,string>? color=null,Action<string>? held=null,Func<string,bool>? approved=null){
  var facts=new Dictionary<string,string>();var sections=new List<(string Name,List<string> Lines)>();
  foreach(var raw in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')){
   var line=raw.Trim();if(line=="")continue;var m=Regex.Match(line,@"^\{(\w+):\s*(.*?)\}$");
   if(m.Success&&m.Groups[1].Value=="comment"){sections.Add((m.Groups[2].Value,[]));continue;}if(m.Success){facts[m.Groups[1].Value]=m.Groups[2].Value;continue;}
   if(sections.Count==0)sections.Add(("Song",[]));sections[^1].Lines.Add(ChartAudience.Protect(line,held,approved));
  }
  string at(string k,int max)=>facts.TryGetValue(k,out var v)?v.Length>max?v[..max]:v:"";var key=ChartMusic.NormalizeKey(at("key",20));
  if(sections.Count>500||sections.Any(s=>s.Name.Length>300||s.Lines.Count>3000||s.Lines.Any(l=>l.Length>6000)))throw new InvalidDataException("This chart has too many or overly long sections or lines.");
  return Build(at("title",300) is{Length:>0} t?t:fallback,new(at("artist",400),at("writer",400),at("publisher",2000),at("copyright",2000),at("ccli",50),"None",key),new(key,key,key!=""&&int.TryParse(at("capo",4),out int capo)&&capo is >0 and <=11?capo:0,at("tempo",30),at("time",30),lines,sections.Select(s=>new ChartSection(Guid.Empty,s.Name,"",s.Lines.ToArray())).ToArray(),PreferNumbers:key!=""&&at("numbers",5)=="true"),color);
 }
 /// <summary>The song as ChordPro text in the key it is played in.</summary>
 public static string Text(Presentation p,Guid[] order){
  var d=Open(p);var m=p.Metadata??new SongMetadata();var b=new StringBuilder();void fact(string k,string v){if(v!="")b.Append('{').Append(k).Append(": ").Append(v.Replace('\n',' ')).Append("}\n");}
  fact("title",p.Title);fact("artist",m.Artist);fact("writer",m.Author);fact("publisher",m.Publisher);fact("key",d.Target);if(d.Capo>0)fact("capo",d.Capo.ToString());fact("tempo",d.Tempo);fact("time",d.Meter);fact("ccli",m.Ccli);fact("copyright",m.Copyright);var by=d.Sections.ToDictionary(s=>s.Id);
  foreach(var id in order){b.Append('\n');fact("comment",by[id].Name);foreach(var l in by[id].Lines)if(l.Trim()!="")b.Append(ChartMusic.Write(d.Line(l))).Append('\n');}return b.ToString();
 }
 public static string[] Order(Presentation p,Guid[] groups){var names=p.Groups.ToDictionary(g=>g.Id,g=>g.Name);return groups.Select(g=>names[g]).ToArray();}
 sealed record SetSong(string title,string artist,string writer,string key,string target,int capo,string tempo,string time,string publisher,string ccli,SetPart[] sections);
 sealed record SetLyric(int line,string phrase);
 sealed record SetPart(string name,string[] lines){
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public SetLyric[]? sungResponses{get;init;}=lines.SelectMany((line,i)=>ChartAudience.SungIn(line).Select(phrase=>new SetLyric(i,phrase))).ToArray() is {Length:>0} a?a:null;
 }
 sealed record SetFile(string name,SetSong[] songs,int active,int size);
 /// <summary>A set in the same file Stage Chart saves, so either program can open it.</summary>
 public static string Backup(string name,IEnumerable<(Presentation Song,Guid[] Order)> songs){
  var list=songs.Select(x=>{var d=Open(x.Song);var parts=d.Sections.ToDictionary(s=>s.Id);var m=x.Song.Metadata??new SongMetadata();
   return new SetSong(x.Song.Title,m.Artist,m.Author,d.Key,d.Target,d.Capo,d.Tempo,d.Meter,string.Join(" | ",new[]{m.Copyright,m.Publisher}.Where(v=>v!="")),m.Ccli,x.Order.Select(g=>new SetPart(parts[g].Name,parts[g].Lines)).ToArray());}).ToArray();
  return JsonSerializer.Serialize(new SetFile(name,list,0,Math.Clamp(songs.Select(x=>x.Song.Chart?.Lines??3).DefaultIfEmpty(3).First(),2,4)),new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
 }
 /// <summary>Reads a set saved by Stage Chart. Only known fields are taken, and anything odd refuses the whole file.</summary>
 public static (string Name,Presentation[] Songs) Restore(string json,Func<string,string>? color=null,Action<string>? held=null){
  static InvalidDataException bad(string? why=null)=>new(why??"This is not a set saved by Stage Chart.");
  if(json.Length>32_000_000)throw bad("That set is larger than 32 MB.");JsonDocument file;try{file=JsonDocument.Parse(json.TrimStart('\uFEFF'),new JsonDocumentOptions{MaxDepth=16});}catch(JsonException){throw bad();}
  using(file){
   var root=file.RootElement;if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("songs",out var songs)||songs.ValueKind!=JsonValueKind.Array||songs.GetArrayLength()>500)throw bad();
   string text(JsonElement at,string field,int max,bool optional=false){
    if(!at.TryGetProperty(field,out var v)){if(optional)return "";throw bad();}if(v.ValueKind!=JsonValueKind.String)throw bad();return clean(v.GetString()!,max);
   }
   string clean(string s,int max)=>s.Length>max||s.Any(c=>c<32&&c is not('\t' or '\n' or '\r'))?throw bad():s;
   string keyed(JsonElement at,string field){var raw=text(at,field,18,true);if(raw=="")return "";var k=ChartMusic.NormalizeKey(raw);return k!=""?k:throw bad("This set has a musical key that cannot be read.");}
   int size=root.TryGetProperty("size",out var z)&&z.ValueKind==JsonValueKind.Number&&z.TryGetInt32(out int n)&&n is >=2 and <=4?n:3;var made=new List<Presentation>();
   foreach(var s in songs.EnumerateArray()){
    if(s.ValueKind!=JsonValueKind.Object||!s.TryGetProperty("capo",out var c)||c.ValueKind!=JsonValueKind.Number||!c.TryGetInt32(out int capo)||capo is <0 or >11||!s.TryGetProperty("sections",out var parts)||parts.ValueKind!=JsonValueKind.Array||parts.GetArrayLength() is 0 or >500)throw bad();
    var key=keyed(s,"key");var target=keyed(s,"target");if(target=="")target=key;if(key==""&&(target!=""||capo>0))throw bad("A song in this set changes key without saying which key it was written in.");
    var sections=parts.EnumerateArray().Select(x=>{
     if(x.ValueKind!=JsonValueKind.Object||!x.TryGetProperty("lines",out var l)||l.ValueKind!=JsonValueKind.Array||l.GetArrayLength()>3000)throw bad();
     var sung=new Dictionary<(int,string),int>();
     if(x.TryGetProperty("sungResponses",out var list)){
      if(list.ValueKind!=JsonValueKind.Array)throw bad();
      foreach(var item in list.EnumerateArray()){
       if(item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty("line",out var row)||row.ValueKind!=JsonValueKind.Number||!row.TryGetInt32(out int index)||index<0||index>=l.GetArrayLength())throw bad();
       var id=(index,text(item,"phrase",64));sung[id]=sung.GetValueOrDefault(id)+1;
      }
     }
     bool consume(int index,string phrase){var id=(index,phrase);if(sung.GetValueOrDefault(id)<=0)return false;sung[id]--;return true;}
     var lines=l.EnumerateArray().Select((v,i)=>v.ValueKind==JsonValueKind.String?ChartAudience.Protect(clean(v.GetString()!,6000),held,p=>consume(i,p)):throw bad()).ToArray();
     return new ChartSection(Guid.Empty,text(x,"name",200),"",lines);
    }).ToArray();
    made.Add(Build(text(s,"title",300),new(text(s,"artist",4000),text(s,"writer",4000,true),"",text(s,"publisher",16000).Trim(),text(s,"ccli",50),"None",target),new(key,target,capo,text(s,"tempo",30),text(s,"time",30),size,sections),color));
   }
   var name=text(root,"name",300,true).Trim();return(name==""?"Sunday Set":name,made.ToArray());
  }
 }
}
