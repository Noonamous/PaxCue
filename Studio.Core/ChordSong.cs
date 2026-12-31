using System.Text;
using System.Text.RegularExpressions;
namespace Studio.Core;
public static class ChordSong{
 public static string Shift(string label,int semitones,bool flats)=>ChordNotation.Transpose(label,semitones,flats);
 public static Presentation Transpose(Presentation p,int semitones,bool flats){
  var meta=p.Metadata??new SongMetadata();return p with{Metadata=meta with{Key=ChordNotation.TransposeKey(meta.Key,semitones,flats)},Cues=p.Cues.Select(c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e with{Chords=e.Chords?.Select(m=>m with{Label=Shift(m.Label,semitones,flats)}).ToArray()}).ToArray()}}).ToArray()};
 }
 public static (string Text,ChordMark[] Marks) ParseInline(string s)=>ParseInline(s,false);
 static (string Text,ChordMark[] Marks) ParseInline(string s,bool chart){
  if(s.Length>20000)throw new InvalidDataException("Chord text exceeds limit");
  var words=new StringBuilder();var marks=new List<ChordMark>();var beside=new HashSet<int>();
  for(int i=0;i<s.Length;i++){
   if(s[i]=='['){int end=s.IndexOf(']',i+1);if(end>i+1&&end-i<=65){var chord=s[(i+1)..end];if(chart||!chord.Any(char.IsWhiteSpace)&&(chord.StartsWith("N.C.",StringComparison.OrdinalIgnoreCase)||ChordNotation.IsChord(chord))||ChartMusic.IsBar(chord)||ChartMusic.IsCue(chord)){
    // "[G] word" leads in before the word, so G keeps a place of its own and the audience gets no stray space.
    if(end+1<s.Length&&s[end+1]==' '&&(words.Length==0||char.IsWhiteSpace(words[^1]))){beside.Add(marks.Count);end++;}marks.Add(new(words.Length,words.Length,chord));i=end;continue;}}}
   // Brackets in a chart always mean private marks. This is the last
   // boundary before producing public words, including marks appended to
   // a previous row. Never fall through to literal text on a size error.
   if(chart&&s[i] is '[' or ']')
    throw new InvalidDataException("Check brackets and shorten each stage mark to 64 characters. Nothing was imported.");
   words.Append(s[i]);
  }
  var text=words.ToString();return (text,marks.Select((m,n)=>m with{End=!beside.Contains(n)&&m.Start<text.Length&&text[m.Start]!='\n'?m.Start+1:m.Start}).ToArray());
 }
 /// <summary>Keeps every chord whose lyric was not itself rewritten; only chords inside the changed words are dropped.</summary>
 public static ChordMark[]? Remap(string oldText,string newText,ChordMark[]? marks){
  if(marks==null||oldText==newText)return marks;int prefix=0,limit=Math.Min(oldText.Length,newText.Length);while(prefix<limit&&oldText[prefix]==newText[prefix])prefix++;
  int suffix=0;while(suffix<limit-prefix&&oldText[^(suffix+1)]==newText[^(suffix+1)])suffix++;int tail=oldText.Length-suffix,shift=newText.Length-oldText.Length;
  var kept=marks.Select(m=>m.End<=prefix?m:m.Start>=tail?m with{Start=m.Start+shift,End=m.End+shift}:null).OfType<ChordMark>().ToArray();return kept.Length==0?null:kept;
 }
 public static string FormatInline(Element e){
  var b=new StringBuilder(e.Value);foreach(var m in (e.Chords??[]).Reverse().OrderByDescending(m=>m.Start)){if(m.Start>=0&&m.Start<=b.Length)b.Insert(m.Start,"["+m.Label+"]"+(m.End==m.Start&&m.Start<e.Value.Length&&!char.IsWhiteSpace(e.Value[m.Start])&&e.Value[m.Start] is not('\u200b' or '\u2001')?" ":""));}return b.ToString();
 }
 public static ImportResult Import(TextReader input,string fallback,Func<string,bool>? approved=null){
  var metadata=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var warnings=new HashSet<string>();var cues=new List<Cue>();var groups=new List<Group>();var lines=new List<string>();var ids=new List<Guid>();string section="Verse 1";int verse=1,chorus=0,bridge=0,total=0;
  void flush(){if(lines.Count==0)return;var parsed=ParseInline(string.Join("\n",lines),true);lines.Clear();var name=section+" / "+(ids.Count+1);var cue=new Cue(Guid.NewGuid(),name,new(name,[new(Guid.NewGuid(),ShapeType.Text,parsed.Text,96,108,1728,864,Chords:parsed.Marks)]),[]);cues.Add(cue);ids.Add(cue.Id);}
  void close(){flush();if(ids.Count==0)return;var color=section.StartsWith("Chorus")?"#A8508E":section.StartsWith("Bridge")?"#45A297":"#3972BD";groups.Add(new(Guid.NewGuid(),section,color,ids.ToArray()));ids.Clear();}
  while(input.ReadLine() is string line){
   total+=line.Length+1;if(total>2_000_000||cues.Count>2500)throw new InvalidDataException("Chord document exceeds limit");
   var t=line.Trim();if(t.StartsWith('#'))continue;if(t.Length==0){flush();continue;}
   if(t.StartsWith('{')&&t.EndsWith('}')){
    var d=t[1..^1].Split(':',2);var key=d[0].Trim().ToLowerInvariant();var value=d.Length==2?d[1].Trim():"";
    switch(key){
     case "title":case "t":metadata["title"]=value;break;
     case "artist":case "subtitle":case "st":metadata["artist"]=value;break;
     case "composer":case "author":metadata["author"]=value;break;
     case "copyright":case "ccli":case "key":case "publisher":metadata[key]=value;break;
     case "start_of_verse":case "sov":close();section=value.Length>0?value:"Verse "+verse++;break;
     case "start_of_chorus":case "soc":close();section=value.Length>0?value:"Chorus "+(++chorus);break;
     case "start_of_bridge":case "sob":close();section=value.Length>0?value:"Bridge "+(++bridge);break;
     case "end_of_verse":case "eov":case "end_of_chorus":case "eoc":case "end_of_bridge":case "eob":close();section="Verse "+verse++;break;
     case "new_page":case "np":flush();break;
     default:warnings.Add("Unmapped directive: "+key);break;
    }continue;
   }
   // Repeats and band directions stay above the words here too. One on its own line belongs to the line before it.
   if(lines.Count>0&&(ChartNames.IsRepeat(t)||t[0]=='('&&ChartNames.IsDirection(t))){
    if(t.Length>64||t.IndexOfAny(['[',']'])>=0)throw new InvalidDataException("Check brackets and shorten each stage mark to 64 characters. Nothing was imported.");
    lines[^1]+="["+t+"]";continue;
   }
   var safe=ChartAudience.Protect(ChartMusic.Directed(line.TrimEnd(),""),_=>warnings.Add(ChartAudience.Guidance),approved);
   if(ChartMusic.BadBrackets(safe)||Regex.IsMatch(safe,@"\[[^\[\]]{65,}\]"))
    throw new InvalidDataException("Check brackets and shorten each stage mark to 64 characters. Nothing was imported.");
   if(lines.Count>0&&safe.StartsWith("[(")&&safe.EndsWith(")]")&&safe.Count(c=>c=='[')==1){lines[^1]+=safe;continue;}
   lines.Add(safe);if(lines.Count>=4)flush();
  }
  close();if(cues.Count==0)throw new InvalidDataException("Chord document contains no lyrics or chords");
  string val(string k)=>metadata.GetValueOrDefault(k,"");var title=val("title");var m=new SongMetadata(val("artist"),val("author"),val("publisher"),val("copyright"),val("ccli"),"None",val("key"));
  var p=new Presentation(Guid.NewGuid(),string.IsNullOrWhiteSpace(title)?fallback:title,cues.ToArray(),groups.ToArray(),[new(Guid.NewGuid(),"Original order",groups.Select(g=>g.Id).ToArray())],m);
  foreach(var c in p.Cues)Workspace.ValidateScene(c.Visual);return new(p,warnings.ToArray());
 }
}
