using System.Text;
using System.Text.RegularExpressions;
namespace Studio.Core;
public enum ChartMark{Chord,Bar,Cue}
/// <summary>One thing written above the words. A loose one belongs beside the words rather than on a syllable.</summary>
public sealed record ChartToken(int At,string Label,ChartMark Kind,bool Loose);
/// <summary>One line of a chart: clean lyrics plus what sits above them. A band line has no lyrics at all.</summary>
public sealed record ChartLine(string Text,ChartToken[] Tokens,bool Band){public bool Empty=>Text.Length==0&&Tokens.Length==0;}
public sealed record ChartRun(string Label,string Word,ChartMark Kind);
// Chart text is plain typing: [G]Word puts G on that syllable, [G] Word leads in before it, and a line of
// chords and bar lines on its own belongs to the band. Names follow the key, so F# major gets an A#, not a Bb.
public static class ChartMusic{
 public static readonly string[] Keys=["C","Db","D","Eb","E","F","F#","G","Ab","A","Bb","B"];
 static readonly string[] MinorKeys=["C","C#","D","Eb","E","F","F#","G","G#","A","Bb","B"],Sharps=["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"],Flats=["C","Db","D","Eb","E","F","Gb","G","Ab","A","Bb","B"];
 static readonly int[] Major=[0,2,4,5,7,9,11],Minor=[0,2,3,5,7,8,10],Natural=[0,2,4,5,7,9,11];const string Letters="CDEFGAB";
 const RegexOptions Plain=RegexOptions.CultureInvariant,Any=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
 static readonly Regex key=new(@"^([A-Ga-g])([#b]?)\s*(m|min(?:or)?|maj(?:or)?)?$",Any),
  chord=new(@"^\(?([A-G][b#]?)(?:(?:maj|min|sus|aug|dim|add|alt|no|omit|M|m|Δ|ø|°|[-+0-9#b(),]|/[0-9])+)?(?:/[A-G][b#]?)?\)?\*?$",Plain),
  loose=new(@"^[(\[]*(?:[A-G][#b]?(?:maj|min|m|sus|dim|aug|add|no|alt|M|\+|-|°|ø|Δ|[0-9]|b|#|\(|\)|,)*)?(?:/[A-G][#b]?)?[)\]*]*$",Plain),
  bar=new(@"^(?:(?:[|:٪%/·.•\-–—*]|𝄆|𝄇)+|\(?(?:x\s*[0-9]+|[0-9]+\s*x|[0-9]+\.|[0-9]+(?:st|nd|rd|th))\)?|×\s*[0-9]+)$",Any),
  cue=new(@"^(?:\([^()]*\)|build|all in|soft|down|hold|tacet|stop|break|drums only|no drums|repeat|fade(?: out)?|to (?:chorus|bridge|verse|tag|coda|ending|intro|outro)(?: [0-9]+)?)$",Any),
  aside=new(@"^\([^()]*\)$",Plain),
  token=new(@"\[([^\]\n]+)\]|\((?:[^()]|\([^()]*\))*\)(?:/[A-G][#b]?)?|\S+?(?=\s|\[|$)",Plain),
  trailing=new(@"\s+(\([^()]*\)|x\s?[0-9]+|[0-9]+\s?x|×\s?[0-9]+|[0-9]+\s?×|/{2,}|[|:]*\|[|:\s]*)$",Any),bracket=new(@"\[([^\[\]\r\n]+)\]",Plain),closing=new(@"\s*\[[^\[\]\r\n]+\]$",Plain|RegexOptions.RightToLeft);
 static int Mod(int n)=>(n%12+12)%12;
 static string Plainly(string s)=>s.Replace('♯','#').Replace('♭','b');
 public static string NormalizeKey(string? value){
  var m=key.Match(Plainly((value??"").Trim()));if(!m.Success)return "";var kind=m.Groups[3].Value;
  return m.Groups[1].Value.ToUpperInvariant()+m.Groups[2].Value.ToLowerInvariant()+(kind!=""&&kind!="M"&&kind.ToLowerInvariant() is "m" or "min" or "minor"?"m":"");
 }
 static int Pitch(string note){note=Plainly(note);return Mod(Natural[Letters.IndexOf(note[0])]+(note.Length>1?note[1]=='#'?1:note[1]=='b'?-1:0:0));}
 static string Degree(string note,string key){
  int step=(Letters.IndexOf(note[0])-Letters.IndexOf(key[0])+7)%7,off=Mod(Pitch(note)-Pitch(key)-(key.EndsWith('m')?Minor:Major)[step]+6)-6;
  return new string(off<0?'b':'#',Math.Abs(off))+(step+1);
 }
 /// <summary>The chords a player reads with a capo on: the sounding key, lowered by the capo.</summary>
 public static string Shape(string target,int capo){
  target=NormalizeKey(target);if(target==""||capo==0)return target;bool minor=target.EndsWith('m');return(minor?MinorKeys:Keys)[Mod(Pitch(target)-capo)]+(minor?"m":"");
 }
 /// <summary>Every key of the same kind, for a list to choose from.</summary>
 public static string[] Choices(string key)=>key.EndsWith('m')?MinorKeys.Select(k=>k+"m").ToArray():Keys;
 public static bool SameKey(string a,string b)=>a==b||a!=""&&b!=""&&a.EndsWith('m')==b.EndsWith('m')&&Pitch(a)==Pitch(b);
 public static bool NoChord(string s)=>Regex.IsMatch(s,@"^N\.?\s*C\.?$",Any);
 public static bool IsChord(string? s)=>s is{Length:>0 and <72}&&(NoChord(s)||loose.IsMatch(Plainly(s))&&s.Any(c=>c is >='A' and <='G')||chord.IsMatch(Plainly(s)));
 public static bool IsBar(string s)=>bar.IsMatch(s);
 public static bool IsCue(string s)=>cue.IsMatch(s);
 /// <summary>An echo such as (oh oh oh): in parentheses, but for singing. Brackets always stay with the band.</summary>
 public static bool Sung(string s){s=bracket.Replace(s,"").Trim();return aside.IsMatch(s)&&s.Any(char.IsLetter)&&!ChartNames.IsDirection(s);}
 static string?[] Spelling(string key){
  var names=new string?[12];var scale=key.EndsWith('m')?Minor:Major;
  for(int i=0;i<7;i++){int pitch=Mod(Pitch(key)+scale[i]),letter=(Letters.IndexOf(key[0])+i)%7,off=Mod(pitch-Natural[letter]);if(off is 0 or 1 or 11)names[pitch]=Letters[letter]+(off==0?"":off==1?"#":"b");}
  return names;
 }
 /// <summary>One chord moved from the key it was written in to another, or shown as a scale number there.</summary>
 public static string Chord(string label,string from,string to,bool numbers=false){
  from=NormalizeKey(from);to=NormalizeKey(to);if(from==""||to==""||!IsChord(label)||NoChord(label))return label;if(from==to&&!numbers)return label;
  int up=Pitch(to)-Pitch(from);var names=Spelling(to);
  var made=Regex.Replace(Plainly(label),@"(^\(?|/)([A-G][#b]?)",m=>{var note=m.Groups[2].Value;int pitch=Mod(Pitch(note)+up);bool flat=note.EndsWith('b')||note.Length==1&&Degree(note,from).StartsWith('b');
   var name=from==to?note:names[pitch]??(flat?Flats:Sharps)[pitch];return m.Groups[1].Value+(numbers?Degree(name,to):name);},Plain);
  if(!numbers)return Regex.Replace(Regex.Replace(made,@"^(\(?[A-G][#b]?)(?:min|-)","$1m",Plain),@"^(\(?[A-G][#b]?)maj(?=/|$)","$1",Plain);
  made=Regex.Replace(Regex.Replace(made,@"([0-9])dim","$1o",Plain),@"([0-9])aug","$1+",Plain);var first=new Regex(@"([0-9])(?:min|-)",Plain);made=first.Replace(made,"$1m",1);return Regex.Replace(made,@"([0-9])maj(?=/|$)","$1",Plain);
 }
 // The scale numbers of a band chart: 1, 6-, 4maj7, 57, b7, 5/7.
 static readonly Regex number=new(@"^\(?([b#]?)([1-7])((?:maj|min|sus|add|dim|aug|no|[mMΔø°o+\-]|11|13|[245679]|[#b](?:5|9|11|13)|[(),])*?)(?:/([b#]?)([1-7]))?\)?\*?$",Plain);
 public static bool IsNumber(string s)=>s.Length is >0 and <24&&number.IsMatch(Plainly(s));
 /// <summary>A scale number as the chord it stands for in this key. Letters stay the one stored form, so transposing, capo and slides need no second path.</summary>
 public static string FromNumber(string label,string key){
  var m=number.Match(Plainly(label));key=NormalizeKey(key);if(!m.Success||key=="")return label;
  string note(string sign,string degree){
   int step=degree[0]-'1',pitch=Mod(Pitch(key)+(key.EndsWith('m')?Minor:Major)[step]+(sign=="b"?-1:sign=="#"?1:0)),letter=(Letters.IndexOf(key[0])+step)%7,off=Mod(pitch-Natural[letter]+6)-6;
   return Math.Abs(off)<=1?Letters[letter]+(off==0?"":off>0?"#":"b"):(off>0?Sharps:Flats)[pitch];
  }
  var kind=m.Groups[3].Value;if(kind.StartsWith('-'))kind="m"+kind[1..];else if(kind.StartsWith('o')||kind.StartsWith('°'))kind="dim"+kind[1..];else if(kind.StartsWith('+'))kind="aug"+kind[1..];
  return note(m.Groups[1].Value,m.Groups[2].Value)+kind+(m.Groups[5].Success?"/"+note(m.Groups[4].Value,m.Groups[5].Value):"");
 }
 public static string RelativeMajor(string key){key=NormalizeKey(key);return key.EndsWith('m')?Keys[Mod(Pitch(key)+3)]:key;}
 static ChartMark Kind(string s)=>IsChord(s)?ChartMark.Chord:IsBar(s)?ChartMark.Bar:ChartMark.Cue;
 /// <summary>Puts directions typed at the end of a lyric in brackets. They are for the band, never for the screen, whatever chords or notes stand after them.</summary>
 public static string Directed(string raw,string gap){
  var after="";
  while(true){
   var note=closing.Match(raw);if(note.Success&&note.Index>0){after=note.Value+after;raw=raw[..note.Index];continue;}
   var end=trailing.Match(raw);if(!end.Success||end.Groups[1].Value[0]=='('&&!ChartNames.IsDirection(end.Groups[1].Value)||bracket.Replace(raw[..end.Index],"").Trim()=="")return raw+after;after=gap+"["+end.Groups[1].Value+"]"+after;raw=raw[..end.Index];
  }
 }
 public static ChartLine Parse(string raw){
  raw=Regex.Replace(raw.Trim(),@"\s*\[\s*\]","");if(raw=="")return new("",[],false);if(!IsChord(raw)&&!Sung(raw)&&(IsCue(raw)||ChartNames.IsDirection(raw)))raw="["+raw+"]";
  bool band(Match m)=>m.Groups[1].Success||IsChord(m.Value)||IsBar(m.Value)||IsCue(m.Value);
  // Tight bars such as |G|D| only open up when nothing on the line is a lyric.
  if(raw.Contains('|')){var open=Regex.Replace(raw,@"([:|]*\|[:|]*)"," $1 ").Trim();if(token.Matches(open).All(band))raw=open;}
  var parts=token.Matches(raw);var rest=bracket.Replace(raw," ").Trim();
  if(!Regex.IsMatch(raw,@"\][^\s\[|:%]")&&parts.Count>0&&parts.All(band)&&(rest==""||parts.Count>1||IsBar(rest)||IsChord(rest)||IsCue(rest))&&!(parts.Any(m=>!m.Groups[1].Success&&Sung(m.Value))&&!parts.Any(m=>!m.Groups[1].Success&&IsChord(m.Value))))
   return new("",parts.Select(m=>(m.Groups[1].Success?m.Groups[1].Value:m.Value).Trim()).Where(s=>s!="").Select(s=>new ChartToken(0,s,Kind(s),true)).ToArray(),true);
  raw=Directed(raw," ");
  var words=new StringBuilder();var tokens=new List<ChartToken>();int at=0;
  void add(string s){if(words.Length==0||char.IsWhiteSpace(words[^1]))s=s.TrimStart();words.Append(s);}
  foreach(Match m in bracket.Matches(raw)){
   add(raw[at..m.Index]);at=m.Index+m.Length;var label=m.Groups[1].Value.Trim();if(label!="")tokens.Add(new(words.Length,label,Kind(label),at>=raw.Length||char.IsWhiteSpace(raw[at])||raw[at]=='['));
  }
  add(raw[at..]);var text=words.ToString().TrimEnd();return new(text,tokens.Select(t=>t.At>=text.Length?t with{At=text.Length,Loose=true}:t).ToArray(),false);
 }
 /// <summary>The line as pieces to set side by side, each with what goes above it.</summary>
 public static ChartRun[] Runs(ChartLine l){
  var made=new List<ChartRun>();int i=0;
  for(int n=0;n<l.Tokens.Length;n++){
   var t=l.Tokens[n];if(t.At>i){made.Add(new("",l.Text[i..t.At],ChartMark.Chord));i=t.At;}if(t.Loose){made.Add(new(t.Label,"",t.Kind));continue;}
   int end=n+1<l.Tokens.Length?Math.Max(i,l.Tokens[n+1].At):l.Text.Length;made.Add(new(t.Label,l.Text[i..end],t.Kind));i=end;
  }
  if(i<l.Text.Length)made.Add(new("",l.Text[i..],ChartMark.Chord));return made.ToArray();
 }
 /// <summary>The line typed out again in one tidy form.</summary>
 public static string Write(ChartLine l){
  if(l.Band)return string.Join(" ",l.Tokens.Select(t=>t.Kind==ChartMark.Bar||NoChord(t.Label)?t.Label:"["+t.Label+"]"));
  var b=new StringBuilder();int at=0;
  foreach(var t in l.Tokens){b.Append(l.Text,at,t.At-at);at=t.At;if(t.Loose&&t.At>=l.Text.Length&&b.Length>0&&b[^1]!=' ')b.Append(' ');b.Append('[').Append(t.Label).Append(']');if(t.Loose&&t.At<l.Text.Length)b.Append(' ');}
  return b.Append(l.Text,at,l.Text.Length-at).ToString();
 }
 public static ChartLine Move(ChartLine l,string from,string to,bool numbers=false)=>l with{Tokens=l.Tokens.Select(t=>t.Kind==ChartMark.Chord?t with{Label=Chord(t.Label,from,to,numbers)}:t).ToArray()};
 public static bool BadBrackets(string text)=>Regex.IsMatch(text,@"\[\s*\]")||bracket.Replace(text,"").IndexOfAny(['[',']'])>=0;
 /// <summary>Moves the bracket at the cursor one letter along. Null means there is no chord there.</summary>
 public static (string Text,int Cursor)? Nudge(string text,int at,int by){
  var all=bracket.Matches(text);var m=all.FirstOrDefault(x=>x.Index<at&&x.Index+x.Length>at)??all.FirstOrDefault(x=>x.Index==at||x.Index+x.Length==at);if(m==null)return null;
  int i=m.Index,j=i+m.Length;string letter;if(by<0){var before=text[..i];var starts=System.Globalization.StringInfo.ParseCombiningCharacters(before);if(starts.Length==0)return(text,at);letter=before[starts[^1]..];}else{if(j>=text.Length)return(text,at);letter=System.Globalization.StringInfo.GetNextTextElement(text,j);}
  if(letter.IndexOfAny(['\r','\n','[',']'])>=0)return(text,at);return by<0?(text[..(i-letter.Length)]+m.Value+letter+text[j..],i-letter.Length+1):(text[..i]+letter+m.Value+text[(j+letter.Length)..],i+letter.Length+1);
 }
}
