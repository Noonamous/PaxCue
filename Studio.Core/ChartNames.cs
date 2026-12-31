using System.Text.RegularExpressions;
namespace Studio.Core;
/// <summary>
/// What a printed chart calls its parts, and what it says to the band. Both have to be told
/// from sung words: a part name taken for a lyric reaches the audience and joins two parts,
/// and a lyric taken for an instruction disappears from the screen.
/// </summary>
public static class ChartNames{
 const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
 const string Counted=@"(?:x\s*[0-9]{1,2}|[0-9]{1,2}\s*x|×\s*[0-9]{1,2}|[0-9]{1,2}\s*×|[0-9]{1,2}\s+times)",Spelled=@"(?:once|twice|(?:two|three|four)\s+times)",
  Part=@"(?:intro|verse|chorus|bridge|tag|coda|ending|outro|refrain|interlude|vamp|hook|top|beginning|instrumental|solo|turnaround|(?:pre|post)[- ]?chorus|v[0-9]|c[0-9]|ch|pc|br)(?:\s*[0-9]+[a-z]?)?";
 static readonly Regex part=new(@"^(?:intro|outro|verse|chorus|(?:pre|post|down)[- ]?chorus|bridge|tag|ending|turnaround|turn|vamp|instrumental|channel|refrain|interlude|break(?:down)?|hook|solo|coda|instrumental break|prelude|postlude|response|reprise|middle 8|middle eight|ad[- ]?lib|stanza|strophe)(?:\s*[0-9]+[a-wyz]?|\s+[A-D])?$",Any),
 // Short names. C and B alone could also be chords, so they need a number or a colon.
  brief=new(@"^(?:(?<v>V|VS|VRS)\.?\s*(?=[0-9]|$)|(?<c>CH|CHO|CHOR)\.?|(?<c>C)(?=1$)|(?<b>B)(?=1$)|(?<p>PC|PRE|PRECH)\.?|(?<b>BR|BRG|BRDG)\.?|(?<i>INST|INSTR)\.?|(?<t>TG)\.?)\s*(?<n>[0-9]+[A-WYZa-wyz]?)?$",RegexOptions.CultureInvariant),
  count=new($@"^(?:(?:repeat|play|sing)\s+)?(?:{Counted}|{Spelled})(?:\s+(?:only|total))?$|^repeat(?:ed)?$",Any),
  spoken=new($@"^(?:repeat(?:\s+(?:the\s+)?(?:(?:last|first|previous|whole|entire)\s+)?(?:(?:[0-9]+|two|three|four)\s+)?(?:lines?|phrases?|chords?|bars?|part|section|song))?(?:\s+(?:{Counted}|{Spelled}))?|(?:to|go\s*to|back\s+to|return\s+to|then|skip\s+to|jump\s+to)\s+(?:the\s+)?{Part}(?:\s+\(?{Counted}\)?)?|d\.\s*[cs]\.?(?:\s+al\s+(?:coda|fine))?|d[cs]\s+al\s+(?:coda|fine)|(?:to|al)\s+coda|capo\s*:?\s*[0-9]{{1,2}}(?:st|nd|rd|th)?(?:\s+fret)?|no\s+capo|(?:[0-9]+(?:st|nd|rd|th)|last)\s+time(?:\s+only)?|key\s+change(?:\s*(?:to|:)\s*[A-G][#b]?m?)?|(?:modulate|mod\.?)(?:\s+up|\s+down)?(?:\s+to\s+[A-G][#b]?m?)?|rit\.?|ritard(?:ando)?\.?|rall\.?|fermata|a\s+tempo|a\s*cappella|acapella|build|all in|soft|down|hold|tacet|stop|break|drums only|no drums|fade(?: out)?)$",Any),
 // Words that only the band needs. One of these decides it. The softer ones below also appear in songs, so all of them must be.
  band=new(@"\b(?:band|drums?|drummer|keys|guitars?|bass|pads?|piano|organ|acoustic|electric|instrumental(?:ly)?|instruments?|vocals?|vox|softly|tacet|ritard|crescendo|decrescendo|dynamics|vamp|intro|outro|verse|chorus|bridge|interlude|turnaround|coda|capo|modulate|click|choke|freely|whisper(?:ed)?|spoken|cappella|bars?|beats?|measures?|chords?|repeat|optional|harmony|unison|tempo)\b",Any),
  quiet=new(@"^(?:all|men|women|ladies|guys|girls|boys|leader|choir|congregation|everyone|group|echo|hold|break|stop|pause|fade|build|solo|hits?|soft|quiet|quietly|loud|louder|big|full|half|slow|slower|slowly|fast|faster|low|high|tag|ending|only|no|in|out|and|with|then|last|first|second|third|time|times|key|down|up|x?[0-9]+x?|[0-9]+(?:st|nd|rd|th)|,|&|\+|-)$",Any),
  sure=new(@"\b(?:all|men|women|ladies|leader|choir|congregation|everyone|group|echo|hold|break|stop|pause|fade|build|solo|hits?|soft|quiet|quietly|louder|slower|faster|tag|ending|[0-9]+(?:st|nd|rd|th))\b",Any),
  pair=new(@"^[(\[]\s*([^()\[\]]*?)\s*[)\]]$"),tail=new(@"^(?<name>.*?\S)\s*(?:[:\-–—]\s*)?(?<note>\([^()]*\)|\[[^\[\]]*\])$"),
  plain=new($@"^(?<name>.*?\S)\s*(?:[:\-–—]\s*|\s)(?<note>{Counted}|{Spelled}|repeat(?:\s+(?:{Counted}|{Spelled}))?|to\s+(?:the\s+)?{Part})$",Any),dashed=new(@"^(?<name>.*?\S)\s*(?:\s[-–—]|:)\s+(?<note>[^:]{1,40})$");
 /// <summary>A repeat count such as (2x), x3, ×2 or (3 times).</summary>
 public static bool IsRepeat(string text){var t=text.Trim();var m=pair.Match(t);return m.Success?count.IsMatch(m.Groups[1].Value):Regex.IsMatch(t,$"^{Counted}$",Any)||Regex.IsMatch(t,$@"^(?:repeat|play|sing)\s+(?:{Counted}|{Spelled})$",Any);}
 /// <summary>Something for the band rather than for singing. Text inside parentheses is given more benefit of the doubt.</summary>
 public static bool IsDirection(string text){
  var t=text.Trim();if(t.Length is 0 or >80)return false;if(IsRepeat(t)||spoken.IsMatch(t)||t is "Fine" or "FINE")return true;var m=pair.Match(t);if(!m.Success)return false;var inside=m.Groups[1].Value.Trim();
  if(inside==""||count.IsMatch(inside)||spoken.IsMatch(inside)||inside.Equals("fine",StringComparison.OrdinalIgnoreCase)||ChartMusic.IsChord(inside)||Section(inside)!="")return true;
  if(band.IsMatch(inside))return true;var words=Regex.Matches(inside,@"[^\s,]+").Select(x=>x.Value.Trim('.',';',':')).Where(x=>x!="").ToArray();return words.Length<=5&&words.All(quiet.IsMatch)&&sure.IsMatch(inside);
 }
 static string Whole(string name){
  name=Regex.Replace(name.Trim(),@"^v(?=\s*[0-9]+[a-z]?$)","V");var m=brief.Match(name);if(!m.Success&&name.Length>1)m=brief.Match(name.ToUpperInvariant());
  if(m.Success){var n=m.Groups["n"].Value;return(m.Groups["v"].Success?"Verse":m.Groups["c"].Success?"Chorus":m.Groups["p"].Success?"Pre-Chorus":m.Groups["b"].Success?"Bridge":m.Groups["i"].Success?"Instrumental":"Tag")+(n==""?"":" "+n);}
  name=Regex.Replace(Regex.Replace(name,@"^(verse|choruse|stanza|bridge|tag)s(?=\s|$)","$1",Any),@"^choruse(?=\s|$)","Chorus",Any);
  string[] first=["1st","2nd","3rd","4th","5th"],spoken=["first","second","third","fourth","fifth"],words=["one","two","three","four","five"],roman=["i","ii","iii","iv","v"];
  var before=Regex.Match(name,@"^(\w+)\s+(verse|chorus|bridge|stanza)$",Any);if(before.Success){var w=before.Groups[1].Value.ToLowerInvariant();int at=Math.Max(Array.IndexOf(first,w),Array.IndexOf(spoken,w));if(at>=0)return before.Groups[2].Value+" "+(at+1);}
  var after=Regex.Match(name,@"^(.*[A-Za-z])\s*(?:#\s*|no\.?\s*|number\s+|-\s*|\s)\(?([0-9]{1,2}[a-wyz]?|one|two|three|four|five|i{1,3}|iv|v)\)?\.?$",Any);
  if(after.Success){var w=after.Groups[2].Value.ToLowerInvariant();int at=Math.Max(Array.IndexOf(words,w),Array.IndexOf(roman,w));return after.Groups[1].Value+" "+(at>=0?(at+1).ToString():after.Groups[2].Value);}
  return name;
 }
 static string? Named(string text){
  var big=Regex.Match(text,@"^(final|last|double|half|big|full|quiet|soft|outro|ending|big final)\s+(chorus|verse|bridge|refrain|tag)$",Any);if(big.Success)return Tidy(big.Value);
  var range=Regex.Match(text,@"^(verses?|v|choruses|chorus)\.?\s*([0-9]{1,2})\s*(?:-|–|to|thru|through)\s*([0-9]{1,2})$",Any);if(range.Success)text=range.Groups[1].Value+" "+range.Groups[2].Value+" / "+range.Groups[3].Value;
  var names=Regex.Split(text,@"\s*[/&+,]\s*|\s+and\s+",Any).Select(Whole).ToArray();
  // "Verse 1 / 2" names two verses.
  for(int i=1;i<names.Length;i++)if(Regex.IsMatch(names[i],"^[0-9]{1,2}$")&&Regex.Match(names[i-1],@"^(.*\D)[0-9]+[a-z]?$",Any) is{Success:true} before)names[i]=before.Groups[1].Value+names[i];
  return names.All(n=>part.IsMatch(n))?string.Join(" / ",names.Select(Tidy)):null;
 }
 static string Tidy(string n)=>Regex.Replace(Regex.Replace(Regex.Replace(n.ToLowerInvariant(),@"(?<![\w'])[a-z]",m=>m.Value.ToUpperInvariant()),@"(Pre|Post|Down)[ -]?chorus","$1-Chorus",Any),@"([0-9])([a-z])",m=>m.Groups[1].Value+m.Groups[2].Value.ToUpperInvariant());
 static string Note(string note){var open=note[0] is '(' or '[';var inside=open?note[1..^1].Trim():note.Trim();if(inside=="")return "";if(!count.IsMatch(inside))return " ("+inside+")";inside=Regex.Replace(Regex.Replace(inside.ToLowerInvariant(),@"\s+"," "),@"(?<=x|×)\s(?=[0-9])|(?<=[0-9])\s(?=x\b|×)","");return open||char.IsLetter(inside[0])&&inside[0]!='x'?" ("+inside+")":" "+inside;}
 /// <summary>The part this line names, in one tidy form with any repeat or remark after it, or nothing when it is not a name.</summary>
 public static string Section(string text){
  if(text.Length is 0 or >90)return "";
  var s=Regex.Replace(text.Trim(),@"^\[([^\[\]]+)\]\s*","$1 ").Trim();s=Regex.Replace(s,@"^[*_=~<{>»•\-–—\s]+|[*_=~>}«\-–—:.\s]+$","");if(pair.Match(s) is{Success:true} all)s=all.Groups[1].Value;
  var notes="";
  for(int i=0;i<3;i++){
   if(Named(Regex.Replace(s,@"[\s:.\-–—]+$","")) is string name)return name+notes;
   Match m=tail.Match(s);if(!m.Success)m=plain.Match(s);if(!m.Success){m=dashed.Match(s);if(m.Success&&(ChartMusic.IsChord(m.Groups["note"].Value)||!IsDirection("("+m.Groups["note"].Value+")")))return "";}if(!m.Success)return "";
   notes=Note(m.Groups["note"].Value)+notes;s=m.Groups["name"].Value;
  }
  return "";
 }
 /// <summary>A name with the repeat and remarks taken off, for finding the part it means.</summary>
 public static string Base(string name)=>Regex.Replace(name,@"(?:\s+(?:\([^()]*\)|x[0-9]+|[0-9]+x|×[0-9]+|[0-9]+×|[0-9]+ times))+$","",Any).Trim();
 /// <summary>"Repeat Chorus" or "Back to V1": the part to sing again, when the line asks for one.</summary>
 public static string Again(string text){
  var t=text.Trim();if(pair.Match(t) is{Success:true} p)t=p.Groups[1].Value;var m=Regex.Match(t,@"^(?:repeat|back\s+to|return\s+to|sing)\s+(?:the\s+)?(.+)$",Any);if(m.Success)return Section(m.Groups[1].Value);m=Regex.Match(t,@"^(.+?)\s+again$",Any);return m.Success?Section(m.Groups[1].Value):"";
 }
 /// <summary>How many letters at the start of a row name its part, as in "V1: words" or "Intro: E A B".</summary>
 public static int Lead(string text,out string name){
  name="";var m=Regex.Match(text,@"^(?:\[(?<n>[^\[\]]{1,60})\](?:\s*(?<n2>\([^()]*\)))?\s*:?|(?<n>[^:]{1,60}?)\s*:)\s*(?=\S)");
  if(m.Success&&(name=Section(m.Groups["n"].Value+" "+m.Groups["n2"].Value))!=""||m.Success&&text[0]!='['&&(name=Letter(m.Groups["n"].Value))!="")return m.Length;
  // Without a colon the rest has to be music, or "Bridge the river" would lose its first word.
  foreach(Match gap in Regex.Matches(text,@"\s+(?:[-–—]\s+)?")){name=Section(text[..gap.Index]);var rest=text[(gap.Index+gap.Length)..].Split(' ',StringSplitOptions.RemoveEmptyEntries);if(name!=""&&rest.Length>1&&rest.All(r=>ChartMusic.IsChord(r)||ChartMusic.IsBar(r))&&rest.Any(ChartMusic.IsChord))return gap.Index+gap.Length;}
  name="";return 0;
 }
 /// <summary>V, C, B and the like on their own. Only for charts that use letters throughout, or where a colon says so.</summary>
 public static string Letter(string text)=>text.Trim().TrimEnd(':','.').ToUpperInvariant() switch{"V"=>"Verse","C"=>"Chorus","B"=>"Bridge","P"=>"Pre-Chorus","T"=>"Tag","I"=>"Intro","O"=>"Outro",_=>""};
 /// <summary>Everyday words that name a part only when they stand apart above a line of chords.</summary>
 public static bool Loose(string text)=>Regex.IsMatch(text.Trim(),@"^(?:end|special|rap|spoken|climb|lift|build|drop|groove|jam|link|riff|prayer|leader|choir)(?:\s*[0-9])?\s*:?$",Any);
}
