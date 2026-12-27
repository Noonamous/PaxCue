using System.Text;
using System.Text.RegularExpressions;
namespace Studio.Core;
// Turns the text on a chart's pages into sections, lyrics and chords. Position is the only clue a printed chart
// gives, so each chord goes to the letter it was printed over, measured from the letters' own places.
public static class ChartPdf{
 const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
 static readonly Regex heading=new(@"^(?:intro|outro|verse|chorus|(?:pre|post|down)[- ]?chorus|bridge|tag|ending|turnaround|turn|vamp|instrumental|channel|refrain|interlude|break(?:down)?|hook|solo|coda|instrumental break|prelude|response)(?:\s*[0-9]+[a-z]?)?$",Any),
  label=new(@"^(?:(?:songselect®?\s+)?(?:chord chart|lead sheet|lyrics?(?: sheet)?))$",Any),number=new(@"^(?:page\s*)?[0-9]+\s*(?:(?:of|/)\s*[0-9]+)?$",Any),
  footer=new(@"^(?:CCLI\s+(?:Song|Licen[cs]e)|For use solely|All rights reserved|SongSelect®?|www\.ccli\.com)",Any),credit=new(@"^(?:©|\(c\)|copyright\b)",Any),
  suffix=new(@"^(?:[#b♭♯]|/[A-G]|[()0-9+]|sus|maj|m(?:in)?|add|dim|aug)",RegexOptions.CultureInvariant),piece=new(@"\([^()]*\)|\[[^\]]+\]|[|:]+|[^\s|:]+",RegexOptions.CultureInvariant);
 sealed class Item{public string Text="";public double X,Y,W,H;public double[] At=[];}
 sealed class Row{public double Y,H;public List<Item> Items=[];public string Text="",Heading="";}
 sealed record Token(string Label,double X);
 public static bool Handles(string ext)=>ext.Equals(".pdf",StringComparison.OrdinalIgnoreCase);
 public static Presentation Read(string path,int lines=3,Func<string,string>? color=null)=>SongCharts.FromText(Text(PdfText.Read(path)),Path.GetFileNameWithoutExtension(path),lines,color);
 public static Presentation Read(byte[] file,string fallback,int lines=3)=>SongCharts.FromText(Text(PdfText.Read(file)),fallback,lines);
 static string Heading(string text){
  var s=Regex.Replace(Regex.Replace(text.Trim(),@"^\[(.+)\]$","$1"),":$","");var repeat=Regex.Match(s,@"\s+(\(?(?:x[0-9]+|[0-9]+x|×[0-9]+)\)?)$",Any);
  var names=Regex.Split(repeat.Success?s[..^repeat.Length]:s,@"\s*[/&]\s*");if(!names.All(n=>heading.IsMatch(n)))return "";
  return string.Join(" / ",names.Select(n=>Regex.Replace(Regex.Replace(Regex.Replace(n.ToLowerInvariant(),@"\b[a-z]",m=>m.Value.ToUpperInvariant()),@"(Pre|Post|Down)[ -]?chorus","$1-Chorus",Any),@"([0-9])([a-z])",m=>m.Groups[1].Value+m.Groups[2].Value.ToUpperInvariant())))+(repeat.Success?" "+repeat.Groups[1].Value.ToLowerInvariant():"");
 }
 static string Trim(string s)=>Regex.Replace(s,@"\s+"," ").Trim();
 // Tidies letters without losing track of where each one was printed.
 static Item? Clean(PdfPiece p){
  var b=new StringBuilder();var at=new List<double>();
  for(int i=0;i<p.Text.Length;i++){char c=p.Text[i];double x=p.Spots[i],next=p.Spots[i+1];var s=c switch{'\0' or '\ufb01'=>"fi",'\ufb02'=>"fl",'\u00ad' or '\u200b'=>"",'\u00a0' or '\t'=>" ",<' '=>" ",_=>c.ToString()};for(int k=0;k<s.Length;k++){b.Append(s[k]);at.Add(x+(next-x)*k/s.Length);}}
  at.Add(p.Spots[^1]);var text=b.ToString();
  foreach(Match m in Regex.Matches(text,@"(?:^|[\s(""'])[WwC] (?=[a-z])").Reverse()){int gone=m.Index+m.Length-1;text=text.Remove(gone,1);at.RemoveAt(gone);}
  int first=0,last=text.Length;while(first<last&&char.IsWhiteSpace(text[first]))first++;while(last>first&&char.IsWhiteSpace(text[last-1]))last--;if(first==last)return null;
  text=text[first..last];var spots=at.GetRange(first,last-first+1).ToArray();
  if(!text.IsNormalized(NormalizationForm.FormC)){var made=text.Normalize(NormalizationForm.FormC);var kept=new List<double>();for(int i=0;i<=made.Length;i++)kept.Add(spots[Math.Min(spots.Length-1,made[..i].Normalize(NormalizationForm.FormD).Length*(spots.Length-1)/Math.Max(1,made.Normalize(NormalizationForm.FormD).Length))]);(text,spots)=(made,kept.ToArray());}
  return new(){Text=text,X=spots[0],Y=p.Y,W=spots[^1]-spots[0],H=p.H,At=spots};
 }
 // The small raised parts of a chord are often drawn separately. They join only when the result is still one chord.
 static List<Item> Joined(PdfPage page){
  var made=new List<Item>();
  foreach(var i in page.Pieces.Select(Clean).OfType<Item>().OrderBy(i=>i.X).ThenBy(i=>i.Y)){
   Item? onto=null;
   if(i.Text.Length<=14&&suffix.IsMatch(i.Text))for(int k=made.Count-1;k>=0;k--){var b=made[k];double up=i.Y-b.Y,gap=i.X-b.X-b.W;if(b.X<i.X-9*i.H)break;if(Math.Abs(gap)>.2*b.H||up<-.16*b.H||up>.56*b.H)continue;if(!b.Text.Contains(' ')&&ChartMusic.IsChord(b.Text+i.Text)){onto=b;break;}}
   if(onto!=null){onto.W=Math.Max(onto.W,i.X+i.W-onto.X);onto.At=[..onto.At[..^1],..i.At];onto.Text+=i.Text;}else made.Add(i);
  }
  return made;
 }
 static List<Row> Rows(IEnumerable<Item> items){
  var rows=new List<Row>();foreach(var i in items.OrderByDescending(i=>i.Y).ThenBy(i=>i.X)){var last=rows.LastOrDefault();if(last!=null&&Math.Abs(last.Y-i.Y)<=.23*Math.Min(i.H,last.H)){last.Items.Add(i);last.H=Math.Max(last.H,i.H);}else rows.Add(new(){Y=i.Y,H=i.H,Items=[i]});}
  foreach(var r in rows){r.Items=r.Items.OrderBy(i=>i.X).ToList();double right=double.NegativeInfinity;var b=new StringBuilder();foreach(var i in r.Items){if(b.Length>0&&i.X-right>.12*i.H)b.Append(' ');b.Append(i.Text);right=i.X+i.W;}r.Text=Trim(b.ToString());r.Heading=Heading(r.Text);}
  return rows;
 }
 static Token[]? Symbols(Row row){
  var made=new List<Token>();
  foreach(var i in row.Items){
   if(ChartMusic.IsCue(i.Text)&&!ChartMusic.IsChord(i.Text)){made.Add(new(i.Text,i.X));continue;}
   foreach(Match m in piece.Matches(i.Text)){var s=Regex.Replace(m.Value,@"^\[(.*)\]$","$1");if(!ChartMusic.IsChord(s)&&!ChartMusic.IsBar(s)&&!ChartMusic.IsCue(s))return null;made.Add(new(s,i.At[m.Index]));}
  }
  return made.Count>0?made.ToArray():null;
 }
 static string Band(IEnumerable<Token> t)=>string.Join(" ",t.Select(x=>ChartMusic.IsBar(x.Label)||ChartMusic.NoChord(x.Label)?x.Label:"["+x.Label+"]"));
 static string Sung(Row row,Token[] tokens){
  var b=new StringBuilder();double end=double.NegativeInfinity;bool tie=false;var spots=new List<(double X,int At)>();
  foreach(var i in row.Items){
   var word=i.Text;if(word is "-" or "–"){tie=true;continue;}if(b.Length>0&&!tie&&i.X-end>.115*i.H)b.Append(' ');tie=Regex.IsMatch(word,@"\s[-–]$");if(tie)word=word[..^2];
   for(int j=0;j<word.Length;){int n=char.IsHighSurrogate(word[j])&&j+1<word.Length?2:1;if(!char.IsWhiteSpace(word[j]))spots.Add((i.At[j],b.Length));if(word[j]!=' '||b.Length==0||b[^1]!=' ')b.Append(word,j,n);j+=n;}
   end=i.X+i.W;
  }
  if(spots.Count==0)return Band(tokens);var lead=new List<string>();var tail=new List<string>();var marks=new List<(int At,string Label)>();
  foreach(var t in tokens){if(t.X<spots[0].X-row.H*.25)lead.Add(t.Label);else if(t.X>=end-.03*row.H)tail.Add(t.Label);else marks.Add((spots.MinBy(s=>Math.Abs(t.X-s.X)).At,t.Label));}
  var text=b.ToString();foreach(var (at,s) in Enumerable.Reverse(marks))text=text[..at]+"["+s+"]"+text[at..];return string.Join(" ",lead.Select(s=>"["+s+"]").Append(text.Trim()).Concat(tail.Select(s=>"["+s+"]")));
 }
 static List<Item>[] Columns(List<Item> items,double width){
  if(items.Count==0)return [];double h=items.Select(i=>i.H).Order().ElementAt(items.Count/2);var heads=items.Where(i=>Heading(i.Text)!="").Select(i=>i.X).Order().ToArray();var cuts=new List<double>();
  for(int j=1;j<heads.Length;j++)if(heads[j]-heads[j-1]>width*.26)cuts.Add(heads[j]-h*.55);
  // Without headings to go by, only a wide empty band down the middle makes two columns.
  if(cuts.Count==0){double longest=0,split=0,run=0;for(double x=width*.31;x<width*.7;x+=h/4){run=items.Any(i=>i.X<x&&i.X+i.W>x)?0:run+h/4;if(run>longest){longest=run;split=x-run/2;}}if(longest>h*2.5)cuts.Add(split);}
  foreach(var x in cuts){if(items.Any(i=>i.X<x-1&&i.X+i.W>x+1))continue;var left=items.Where(i=>i.X<x).ToList();var right=items.Where(i=>i.X>=x).ToList();if(new[]{left,right}.All(a=>a.Count>=3&&a.Count(i=>i.Text.Length>5)>=2))return [left,right];}
  return [items];
 }
 static Dictionary<string,string> Details(List<Row> head,List<Row> foot){
  var d=new Dictionary<string,string>();d["title"]=head.Where(r=>!Regex.IsMatch(r.Text,@"\b(?:Key|Tempo|BPM|Time|Meter)\s*[-:]",Any)).OrderByDescending(r=>r.H).FirstOrDefault()?.Text??"";
  foreach(var text in head.Select(r=>r.Text)){
   if(text==d["title"])continue;var by=Regex.Match(text,@"(?:based on (?:the )?recording by|^artist\s*[:–-])\s*([^|)]+)",Any);if(by.Success){d["artist"]=by.Groups[1].Value.Trim();continue;}
   var key=Regex.Match(text,@"(?:^|\||\s)key\s*(?:[:–-]\s*)?([A-G][#b♯♭]?(?:\s*(?:minor|major|min|maj|m))?)(?=\s|\||$|[),;])",Any);var speed=Regex.Match(text,@"(?:tempo|bpm)\s*(?:[:–-]\s*)?([0-9]+(?:\.[0-9]+)?)",Any);if(!speed.Success)speed=Regex.Match(text,@"\b([0-9]+(?:\.[0-9]+)?)\s*bpm\b",Any);var meter=Regex.Match(text,@"(?:time(?: signature)?|meter)\s*(?:[:–-]\s*)?([0-9]+\s*/\s*[0-9]+)",Any);
   if(key.Success)d["key"]=ChartMusic.NormalizeKey(key.Groups[1].Value);if(speed.Success)d["tempo"]=speed.Groups[1].Value;if(meter.Success)d["time"]=Regex.Replace(meter.Groups[1].Value,@"\s","");
   if(!key.Success&&!speed.Success&&!meter.Success&&!footer.IsMatch(text)&&!credit.IsMatch(text)&&!text.StartsWith('('))d.TryAdd("writer",Regex.Replace(Regex.Replace(text,@"^(?:(?:words (?:&|and) music|music|lyrics|written) by|writers?\s*[:–-]|by)\s+","",Any),@"\s*\|\s*",", "));
  }
  if(d.TryGetValue("writer",out var w))d.TryAdd("artist",w);var credits=foot.Select(r=>r.Text).ToArray();
  var id=Regex.Match(string.Join(" ",head.Select(r=>r.Text).Concat(credits)),@"CCLI\s*(?:Song\s*)?(?:#|No\.?|Number)?\s*:?\s*([0-9]{1,10})\b",Any);if(id.Success)d["ccli"]=id.Groups[1].Value;
  int from=Array.FindIndex(credits,credit.IsMatch);if(from>=0)d["copyright"]=Regex.Replace(string.Join(" ",credits[from..].TakeWhile(l=>!footer.IsMatch(l)&&!number.IsMatch(l))),@"\s*\|$","");return d;
 }
 static void Lines(List<Item> column,List<string> output){
  var rows=Rows(column);var tokens=rows.Select(r=>r.Heading!=""?null:Symbols(r)).ToArray();
  for(int i=0;i<rows.Count;i++){
   var row=rows[i];var t=tokens[i];var next=i+1<rows.Count?rows[i+1]:null;if(row.Heading!=""){output.Add("{comment: "+row.Heading+"}");continue;}if(t==null){output.Add(Sung(row,[]));continue;}
   bool bars=t.Any(a=>a.Label.IndexOfAny(['|','%'])>=0||a.Label.Contains("𝄆")||a.Label.Contains("𝄇"));
   if(next is{Heading:""}&&tokens[i+1]==null&&!bars&&row.Y-next.Y>0&&row.Y-next.Y<=1.6*Math.Max(row.H,next.H)){output.Add(Sung(next,t));i++;}else output.Add(Band(t));
  }
 }
 /// <summary>Pasted text as chart text. Chords typed above the words move onto the letters under them.</summary>
 public static string Plain(string text){
  var rows=text.Replace("\r","").Replace("\t","    ").Split('\n');var b=new StringBuilder();bool titled=rows.Any(r=>Regex.IsMatch(r.Trim(),@"^\{t(?:itle)?\s*:",Any)),started=false;
  bool chords(string r)=>r.Trim()!=""&&!r.Contains('[')&&piece.Matches(r).All(m=>ChartMusic.IsChord(m.Value)||ChartMusic.IsBar(m.Value)||ChartMusic.IsCue(m.Value));
  void fact(string k,string v)=>b.Append('{').Append(k).Append(": ").Append(v).Append("}\n");
  for(int i=0;i<rows.Length;i++){
   var row=rows[i];var plain=row.Trim();if(plain=="")continue;var d=Regex.Match(plain,@"^\{(\w+)\s*:?\s*(.*?)\}$");
   if(d.Success){
    var raw=d.Groups[1].Value.ToLowerInvariant();var value=d.Groups[2].Value;var name=raw switch{"t"=>"title","st" or "subtitle"=>"artist","c" or "ci" or "soc" or "sov" or "sob" or "start_of_chorus" or "start_of_verse" or "start_of_bridge"=>"comment",_=>raw};
    if(name=="comment"&&value=="")value=raw is "soc" or "start_of_chorus"?"Chorus":raw is "sob" or "start_of_bridge"?"Bridge":"Verse";if(!raw.StartsWith("eo")&&!raw.StartsWith("end_of")){fact(name,value);started|=name=="comment";}continue;
   }
   var part=Heading(plain);if(part!=""){fact("comment",part);started=true;continue;}
   var known=Regex.Match(plain,@"^(key|tempo|time|artist|writer|ccli)\s*[:–-]\s*(.+)$",Any);if(known.Success&&!started){fact(known.Groups[1].Value.ToLowerInvariant(),known.Groups[2].Value);continue;}
   if(!titled&&!started&&!chords(row)&&!plain.Contains('[')&&rows.Skip(i+1).Any(r=>Heading(r)!="")){titled=true;fact("title",plain);continue;}
   if(chords(row)&&!row.Contains('|')&&i+1<rows.Length&&rows[i+1].Trim()!=""&&!chords(rows[i+1])&&!rows[i+1].Contains('[')&&Heading(rows[i+1])==""){
    var words=rows[++i];foreach(var m in piece.Matches(row).Reverse()){words=words.PadRight(m.Index);words=words[..m.Index]+"["+m.Value+"]"+words[m.Index..];}b.Append(words.Trim()).Append('\n');continue;
   }
   b.Append(chords(row)&&!row.Contains('|')?string.Join(" ",piece.Matches(row).Select(m=>"["+m.Value+"]")):plain).Append('\n');
  }
  return b.ToString();
 }
 /// <summary>The chart as plain text: details in braces, a comment for each section, and chords in brackets.</summary>
 public static string Text(PdfPage[] pages){
  List<Row> head=[],foot=[];var body=new List<string>();var title="";
  for(int n=0;n<pages.Length;n++){
   var page=pages[n];var items=Joined(page);if(items.Count==0)continue;var all=Rows(items);double cut=all.FirstOrDefault(r=>(footer.IsMatch(r.Text)||credit.IsMatch(r.Text))&&r.Y<page.Height*.6)?.Y??double.NegativeInfinity;
   var main=all.Where(r=>r.Y>cut+.5&&!footer.IsMatch(r.Text)&&!credit.IsMatch(r.Text)&&!number.IsMatch(r.Text)&&!(label.IsMatch(r.Text)&&r.Y>=page.Height*.84)).ToList();foot.AddRange(all.Where(r=>r.Y<=cut+.5||credit.IsMatch(r.Text)||footer.IsMatch(r.Text)));if(main.Count==0)continue;
   bool titled(Row r)=>r.Heading!=""||r.Items.Any(i=>Heading(i.Text)!="");
   if(body.Count==0){
    int first=main.FindIndex(titled);if(first<0){int meta=main.FindLastIndex(r=>Regex.IsMatch(r.Text,@"\b(?:key|tempo|bpm|meter|time)\s*[-:]",Any));first=meta>=0?meta+1:main.Count>1&&main[0].H>1.25*main[1].H?1:0;}
    head=main.GetRange(0,first);main.RemoveRange(0,first);title=Details(head,[])["title"].ToLowerInvariant();
   }
   var repeated=head.Select(r=>r.Text.ToLowerInvariant()).ToHashSet();double top=main.FirstOrDefault(titled)?.Y??0;
   // A running title is only dropped from the top of later pages. Further down it is often a line of the chorus.
   var usable=main.Where(r=>{if(n==0||r.Y<page.Height*.82||r.Y<=top)return true;var plain=Regex.Replace(r.Text,@"\s*[-–—]\s*(?:page\s*)?[0-9]+(?:\s+of\s+[0-9]+)?$","",Any).ToLowerInvariant();return !(title!=""&&plain==title)&&!repeated.Contains(plain);}).SelectMany(r=>r.Items).ToList();
   foreach(var column in Columns(usable,page.Width))Lines(column,body);
  }
  if(!body.Any(l=>l.Trim()!=""&&!l.StartsWith("{comment:")))throw new InvalidDataException("No lyrics or chords were found. Choose a song chart with text you can select.");
  return string.Join("\n",Details(head,foot).Where(x=>x.Value!="").Select(x=>"{"+x.Key+": "+x.Value+"}").Concat(body))+"\n";
 }
}
