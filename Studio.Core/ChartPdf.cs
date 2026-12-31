using System.Text;
using System.Text.RegularExpressions;
namespace Studio.Core;
// Turns the text on a chart's pages into sections, lyrics and chords. Position is the only clue a printed chart
// gives, so each chord goes to the letter it was printed over, measured from the letters' own places.
public static class ChartPdf{
 const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
 static readonly Regex label=new(@"^(?:(?:songselect®?\s+)?(?:chord chart|lead sheet|lyrics?(?: sheet)?))$",Any),number=new(@"^(?:page\s*)?[0-9]+\s*(?:(?:of|/)\s*[0-9]+)?$",Any),
  footer=new(@"^(?:CCLI\s+(?:Song|Licen[cs]e)|For use solely|All rights reserved|SongSelect®?|www\.ccli\.com)",Any),credit=new(@"^(?:©|\(c\)|copyright\b)",Any),
  suffix=new(@"^(?:[#b♭♯\-]|/[A-G]|[()0-9+]|sus|maj|m(?:in)?|add|dim|aug)",RegexOptions.CultureInvariant),piece=new(@"\([^()]*\)|\[[^\]]+\]|[|:]+|[^\s|:]+",RegexOptions.CultureInvariant);
 sealed class Item{public string Text="";public double X,Y,W,H;public double[] At=[];}
 sealed class Row{public double Y,H;public List<Item> Items=[];public string Text="",Heading="",Lead="";public int Cut;}
 sealed record Token(string Label,double X);
 public static bool Handles(string ext)=>ext.Equals(".pdf",StringComparison.OrdinalIgnoreCase);
 public static Presentation Read(string path,int lines=3,Func<string,string>? color=null)=>SongCharts.FromText(Text(PdfText.Read(path)),Path.GetFileNameWithoutExtension(path),lines,color);
 /// <summary>The chart together with anything on its pages that needs a second look.</summary>
 public static ImportResult Import(string path){var notes=new List<string>();var song=SongCharts.FromText(Text(PdfText.Read(path),notes),Path.GetFileNameWithoutExtension(path),held:_=>{if(!notes.Contains(ChartAudience.Guidance))notes.Add(ChartAudience.Guidance);});return new(song,notes.Select(n=>song.Title+": "+n).ToArray());}
 public static Presentation Read(byte[] file,string fallback,int lines=3)=>SongCharts.FromText(Text(PdfText.Read(file)),fallback,lines);
 static string Heading(string text)=>ChartNames.Section(text);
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
   if(i.Text.Length<=14&&suffix.IsMatch(i.Text))for(int k=made.Count-1;k>=0;k--){var b=made[k];double up=i.Y-b.Y,gap=i.X-b.X-b.W;if(b.X<i.X-9*i.H)break;if(Math.Abs(gap)>.2*b.H||up<-.16*b.H||up>.56*b.H)continue;if(!b.Text.Contains(' ')&&(ChartMusic.IsChord(b.Text+i.Text)||(up>.1*b.H||i.Text[0]=='-'&&gap<.08*b.H)&&ChartMusic.IsNumber(b.Text)&&ChartMusic.IsNumber(b.Text+i.Text))){onto=b;break;}}
   if(onto!=null){onto.W=Math.Max(onto.W,i.X+i.W-onto.X);onto.At=[..onto.At[..^1],..i.At];onto.Text+=i.Text;}else made.Add(i);
  }
  return made;
 }
 static List<Row> Rows(IEnumerable<Item> items){
  var rows=new List<Row>();foreach(var i in items.OrderByDescending(i=>i.Y).ThenBy(i=>i.X)){var last=rows.LastOrDefault();if(last!=null&&Math.Abs(last.Y-i.Y)<=.23*Math.Min(i.H,last.H)){last.Items.Add(i);last.H=Math.Max(last.H,i.H);}else rows.Add(new(){Y=i.Y,H=i.H,Items=[i]});}
  foreach(var r in rows){r.Items=r.Items.OrderBy(i=>i.X).ToList();double right=double.NegativeInfinity;var b=new StringBuilder();foreach(var i in r.Items){if(b.Length>0&&i.X-right>.12*i.H)b.Append(' ');b.Append(i.Text);right=i.X+i.W;}r.Text=Trim(b.ToString());r.Heading=Heading(r.Text);if(r.Heading=="")Leading(r);}
  return rows;
 }
 // "V1: words" and "Intro: E A B" carry the part's name on the same row. Cut counts its letters across the row's pieces.
 static void Leading(Row r){
  int whole=0;string built="";
  for(int k=0;k<r.Items.Count-1&&k<3;k++){
   built=(built+" "+r.Items[k].Text).Trim();whole+=r.Items[k].Text.Length;var name=Heading(built);if(name=="")continue;var next=r.Items[k+1];double gap=next.X-r.Items[k].X-r.Items[k].W;
   if(gap>1.2*r.H||r.Items[k].Text.TrimEnd().EndsWith(':')||r.Items[k].Text.EndsWith(']')||r.Items.Skip(k+1).All(i=>piece.Matches(i.Text).All(m=>ChartMusic.IsChord(m.Value)||ChartMusic.IsBar(m.Value)))){r.Lead=name;r.Cut=whole;return;}
  }
  int cut=ChartNames.Lead(r.Items[0].Text,out var lead);if(cut>0){r.Lead=lead;r.Cut=cut;return;}
  cut=r.Items.Count>1&&r.Items[0].Text.EndsWith(':')?r.Items[0].Text.Length:0;if(cut>0&&ChartNames.Letter(r.Items[0].Text) is{Length:>0} letter){r.Lead=letter;r.Cut=cut;}
 }
 // The row without its part's name.
 static Row Rest(Row r){
  if(r.Lead=="")return r;var kept=new List<Item>();int cut=r.Cut;
  foreach(var i in r.Items){if(cut>=i.Text.Length){cut-=i.Text.Length;continue;}if(cut==0){kept.Add(i);continue;}int from=cut;cut=0;while(from<i.Text.Length&&char.IsWhiteSpace(i.Text[from]))from++;if(from<i.Text.Length)kept.Add(new(){Text=i.Text[from..],At=i.At[from..],X=i.At[from],Y=i.Y,H=i.H,W=i.At[^1]-i.At[from]});}
  return new(){Y=r.Y,H=r.H,Items=kept,Text=Trim(string.Join(" ",kept.Select(i=>i.Text))),Lead=r.Lead};
 }
 // Names that could also be a chord or a word: only on their own above music, in a chart that uses letters or after a gap.
 static void Settle(List<Row> rows,bool letters){
  for(int i=0;i<rows.Count;i++){
   var r=rows[i];if(r.Heading!=""||r.Lead!="")continue;var name=ChartNames.Letter(r.Text);bool letter=name!=""&&(letters||r.Text.TrimEnd().EndsWith(':')),word=ChartNames.Loose(r.Text);if(!letter&&!word)continue;
   var next=i+1<rows.Count?rows[i+1]:null;if(next==null||next.Heading!=""||Symbols(next)?.Any(t=>ChartMusic.IsChord(t.Label))!=true)continue;
   if(letter||i==0||rows[i-1].Heading!=""||rows[i-1].Y-r.Y>1.45*(r.Y-next.Y)){r.Heading=letter?name:System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(r.Text.Trim().TrimEnd(':',' ').ToLowerInvariant());}
  }
 }
 static bool Letters(IEnumerable<Row> rows)=>rows.Any(r=>Regex.IsMatch(r.Text,@"^V\s*[0-9]*\s*[:.]?$"));
 static Token[]? Symbols(Row row,bool numbers=false){
  var made=new List<Token>();bool sung=false;
  foreach(var i in row.Items){
   if((ChartMusic.IsCue(i.Text)&&!ChartMusic.Sung(i.Text)||ChartNames.IsDirection(i.Text))&&!ChartMusic.IsChord(i.Text)){made.Add(new(Regex.Replace(i.Text,@"^\[(.*)\]$","$1"),i.X));continue;}
   foreach(Match m in piece.Matches(i.Text)){var s=Regex.Replace(m.Value,@"^\[(.*)\]$","$1");if(!ChartMusic.IsChord(s)&&!ChartMusic.IsBar(s)&&!ChartMusic.IsCue(s)&&!(numbers&&ChartMusic.IsNumber(s)))return null;sung|=ChartMusic.Sung(s);made.Add(new(s,i.At[m.Index]));}
  }
  // (oh oh oh) is a lyric unless it stands among chords.
  return made.Count==0||sung&&!made.Any(t=>ChartMusic.IsChord(t.Label)||numbers&&ChartMusic.IsNumber(t.Label))?null:made.ToArray();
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
 // A short line of settings such as [E, 74, 4/4] or G | 72 | 3/4. Every part has to be one, or it is ordinary text.
 static bool Settings(string text,Dictionary<string,string> d){
  var parts=Regex.Split(Regex.Replace(text.Trim(),@"^\[(.*)\]$","$1"),@"\s*[,|•·]\s*").Where(s=>s!="").ToArray();var found=new Dictionary<string,string>();
  foreach(var part in parts){
   if(Regex.Match(part,@"^(?:key\s+(?:of\s+)?)?([A-G][#b♯♭]?\s*(?:minor|major|min|maj|m)?)$",Any) is{Success:true} k&&char.IsUpper(k.Groups[1].Value[0]))found.TryAdd("key",ChartMusic.NormalizeKey(k.Groups[1].Value));
   else if(Regex.Match(part,@"^(?:[♩q]\s*=\s*)?([0-9]{2,3}(?:\.[0-9]+)?)(?:\s*bpm)?$",Any) is{Success:true} speed)found.TryAdd("tempo",speed.Groups[1].Value);
   else if(Regex.Match(part,@"^([0-9]{1,2})\s*/\s*(2|4|8|16)$") is{Success:true} time)found.TryAdd("time",time.Groups[1].Value+"/"+time.Groups[2].Value);
   else return false;
  }
  if(found.Count<2&&!text.TrimStart().StartsWith('[')&&!found.ContainsKey("time"))return false;foreach(var f in found)d[f.Key]=f.Value;return found.Count>0;
 }
 static Dictionary<string,string> Details(List<Row> head,List<Row> foot,List<string>? unread=null){
  var d=new Dictionary<string,string>();d["title"]=head.Where(r=>!Regex.IsMatch(r.Text,@"\b(?:Key|Tempo|BPM|Time|Meter)\s*[-:]",Any)).Where(r=>!Settings(r.Text,[])).OrderByDescending(r=>r.H).FirstOrDefault()?.Text??"";
  foreach(var text in head.Select(r=>r.Text)){
   if(text==d["title"]||Settings(text,d))continue;var by=Regex.Match(text,@"(?:based on (?:the )?recording by|^artist\s*[:–-])\s*([^|)]+)",Any);if(by.Success){d["artist"]=by.Groups[1].Value.Trim();continue;}
   var key=Regex.Match(text,@"(?:^|\||\s)key\s*(?:[:–-]\s*|of\s+)?([A-G][#b♯♭]?(?:\s*(?:minor|major|min|maj|m))?)(?=\s|\||$|[),;])",Any);var speed=Regex.Match(text,@"(?:tempo|bpm)\s*(?:[:–-]\s*)?([0-9]+(?:\.[0-9]+)?)",Any);if(!speed.Success)speed=Regex.Match(text,@"\b([0-9]+(?:\.[0-9]+)?)\s*bpm\b",Any);var meter=Regex.Match(text,@"(?:time(?: signature)?|meter)\s*(?:[:–-]\s*)?([0-9]+\s*/\s*[0-9]+)",Any);if(!meter.Success&&(key.Success||speed.Success))meter=Regex.Match(text,@"(?:^|[\s|,•·(])([0-9]{1,2}\s*/\s*(?:2|4|8|16))(?=$|[\s|,•·)])");
   if(key.Success)d["key"]=ChartMusic.NormalizeKey(key.Groups[1].Value);if(speed.Success)d["tempo"]=speed.Groups[1].Value;if(meter.Success)d["time"]=Regex.Replace(meter.Groups[1].Value,@"\s","");
   if(!key.Success&&!speed.Success&&!meter.Success&&!footer.IsMatch(text)&&!credit.IsMatch(text)&&!text.StartsWith('(')&&!d.TryAdd("writer",Regex.Replace(Regex.Replace(text,@"^(?:(?:words (?:&|and) music|music|lyrics|written) by|writers?\s*[:–-]|by)\s+","",Any),@"\s*\|\s*",", ")))unread?.Add(text);
  }
  if(d.TryGetValue("writer",out var w))d.TryAdd("artist",w);var credits=foot.Select(r=>r.Text).ToArray();
  var id=Regex.Match(string.Join(" ",head.Select(r=>r.Text).Concat(credits)),@"CCLI\s*(?:Song\s*)?(?:#|No\.?|Number)?\s*:?\s*([0-9]{1,10})\b",Any);if(id.Success)d["ccli"]=id.Groups[1].Value;
  int from=Array.FindIndex(credits,credit.IsMatch);if(from>=0)d["copyright"]=Regex.Replace(string.Join(" ",credits[from..].TakeWhile(l=>!footer.IsMatch(l)&&!number.IsMatch(l))),@"\s*\|$","");return d;
 }
 static bool Above(Row row,Row? next)=>next is{Heading:""}&&row.Y-next.Y>0&&row.Y-next.Y<=1.6*Math.Max(row.H,next.H);
 // The first line of music. A chart that names only its later sections still has to keep the first one.
 static int Music(List<Row> rows,bool numbers){
  bool song(int i)=>rows[i].Heading==""&&Symbols(rows[i],numbers)?.Any(t=>ChartMusic.IsChord(t.Label)||numbers&&ChartMusic.IsNumber(t.Label))==true;
  bool verse(int i)=>song(i)&&i+1<rows.Count&&Above(rows[i],rows[i+1])&&!song(i+1)&&!credit.IsMatch(rows[i+1].Text)&&!Regex.IsMatch(rows[i+1].Text,@"\b(?:by|key|tempo|bpm)\b",Any);
  int first=Enumerable.Range(0,rows.Count).FirstOrDefault(i=>song(i)&&(Symbols(rows[i],numbers)!.Count(t=>!ChartMusic.IsBar(t.Label))>1||verse(i)&&i+2<rows.Count&&verse(i+2)),-1);
  // Charts that already carry [G] inside the words have no separate chord line.
  int inside=rows.FindIndex(r=>Regex.Matches(r.Text,@"\[([^\]]+)\]").Count(m=>ChartMusic.IsChord(m.Groups[1].Value))>0&&Regex.IsMatch(r.Text,@"\][^\[]*[a-z]{2}"));
  return first<0?inside:inside<0?first:Math.Min(first,inside);
 }
 static void Lines(List<Item> column,List<string> output,string? scale,bool letters){
  var rows=Rows(column);Settle(rows,letters);rows=rows.Select(Rest).ToList();var tokens=rows.Select(r=>r.Heading!=""?null:Symbols(r,scale!=null)?.Select(t=>scale!=null&&ChartMusic.IsNumber(t.Label)?t with{Label=ChartMusic.FromNumber(t.Label,scale)}:t).ToArray()).ToArray();
  for(int i=0;i<rows.Count;i++){
   var row=rows[i];var t=tokens[i];var next=i+1<rows.Count?rows[i+1]:null;if(row.Heading!=""){output.Add("{comment: "+row.Heading+"}");continue;}if(row.Lead!="")output.Add("{comment: "+row.Lead+"}");if(t==null){output.Add(Sung(row,[]));continue;}
   bool bars=t.Any(a=>a.Label.IndexOfAny(['|','%'])>=0||a.Label.Contains("𝄆")||a.Label.Contains("𝄇"));
   if(Above(row,next)&&tokens[i+1]==null&&!bars&&!t.All(a=>ChartNames.IsDirection(a.Label))){if(next!.Lead!="")output.Add("{comment: "+next.Lead+"}");output.Add(Sung(next,t));i++;}else output.Add(Band(t));
  }
 }
 // Instructions printed on their own line would become a slide with nothing on it for the audience. They move
 // onto the words they follow, a repeat goes to the part's name, and "Repeat Chorus" puts the chorus in the order again.
 static List<string> Placed(List<string> body,List<string>? notes){
  var made=new List<string>();var names=new List<string>();var counts=new List<string>();var sung=new List<string>();
  static string named(string l)=>Regex.Match(l,@"^\{comment: (.*)\}$") is{Success:true} m?m.Groups[1].Value:"";
  string? known(string name){var plain=ChartNames.Base(name);return names.LastOrDefault(n=>n.Equals(name,StringComparison.OrdinalIgnoreCase))??names.LastOrDefault(n=>ChartNames.Base(n).Equals(plain,StringComparison.OrdinalIgnoreCase))??(Regex.IsMatch(plain,"[0-9]")?null:names.LastOrDefault(n=>Regex.Replace(ChartNames.Base(n),@"\s*[0-9]+[A-Z]?$","").Equals(plain,StringComparison.OrdinalIgnoreCase)));}
  foreach(var line in body){
   var name=named(line);if(name!=""){if(Regex.IsMatch(name,@"(?:x|×)\s?[0-9]|[0-9]\s?(?:x|×)|[0-9] times|twice",Any))counts.Add(name);names.Add(name);made.Add(line);continue;}
   var plain=line.Trim();var bare=Regex.Replace(plain,@"^\[(.*)\]$","$1");var again=ChartNames.Again(bare);
   if(again!=""&&known(again) is string part){if(ChartNames.Base(again)!=again)counts.Add(again);made.Add("{comment: "+part+"}");continue;}
   if(Only(bare)){
    int last=made.Count-1;var before=last<0?"":named(made[last]);
    if(before!=""&&ChartNames.IsRepeat(bare)&&ChartNames.Base(before)==before){var full=before+" "+(bare[0]=='('?bare:"("+bare.Trim('[',']')+")");made[last]="{comment: "+full+"}";names[^1]=full;counts.Add(full);continue;}
    if(last>=0&&before==""&&made[last].Length<5000){made[last]+=" ["+bare+"]";continue;}
    made.Add("["+bare+"]");continue;
   }
   if(ChartMusic.Sung(plain))sung.Add(ChartMusic.Parse(plain).Text);
   made.Add(line);
  }
  // A leading instruction joins the words after it.
  for(int i=made.Count-2;i>=0;i--)if(Regex.Match(made[i],@"^\[([^\[\]]+)\]$") is{Success:true} m&&Only(m.Groups[1].Value)&&made[i+1][0]!='{'){made[i+1]=made[i]+" "+made[i+1];made.RemoveAt(i);}
  if(counts.Count>0)notes?.Add("Repeats are in the part names, not in the order. Add them in Arrange if the part is taken more than once: "+Few(counts.Distinct()));
  if(sung.Count>0)notes?.Add("Review parentheses in Chart. Use [brackets] for stage directions. "+Few(sung.Distinct()));
  return made;
 }
 // Nothing here to sing or play: an instruction, a repeat sign or N.C.
 static bool Only(string s)=>ChartMusic.NoChord(s)||!ChartMusic.IsChord(s)&&(ChartNames.IsDirection(s)||!s.Contains('[')&&s.Split(' ').All(ChartMusic.IsBar));
 static string Few(IEnumerable<string> list){var all=list.ToArray();return string.Join("; ",all.Take(4).Select(s=>s.Length>60?s[..60]+"…":s))+(all.Length>4?"; …":"");}
 /// <summary>Pasted text as chart text. Chords typed above the words move onto the letters under them.</summary>
 public static string Plain(string text){
  var rows=text.Replace("\r","").Replace("\t","    ").Split('\n');var b=new StringBuilder();bool titled=rows.Any(r=>Regex.IsMatch(r.Trim(),@"^\{t(?:itle)?\s*:",Any)),started=false,letters=rows.Any(r=>Regex.IsMatch(r.Trim(),@"^V\s*[0-9]*\s*[:.]?$"));
  var noted=new Regex(@"(?:\s+\[[^\[\]]*\])+\s*$",RegexOptions.CultureInvariant);
  bool chords(string r)=>r.Trim()!=""&&!r.Contains('[')&&piece.Matches(r) is var all&&all.All(m=>ChartMusic.IsChord(m.Value)||ChartMusic.IsBar(m.Value)||ChartMusic.IsCue(m.Value))&&(all.Any(m=>ChartMusic.IsChord(m.Value))||!all.Any(m=>ChartMusic.Sung(m.Value)));
  void fact(string k,string v)=>b.Append('{').Append(k).Append(": ").Append(v).Append("}\n");
  for(int i=0;i<rows.Length;i++){
   var row=rows[i];var plain=row.Trim();if(plain=="")continue;var d=Regex.Match(plain,@"^\{(\w+)\s*:?\s*(.*?)\}$");
   if(d.Success){
    var raw=d.Groups[1].Value.ToLowerInvariant();var value=d.Groups[2].Value;var name=raw switch{"t"=>"title","st" or "subtitle"=>"artist","c" or "ci" or "soc" or "sov" or "sob" or "start_of_chorus" or "start_of_verse" or "start_of_bridge"=>"comment",_=>raw};
    if(name=="comment"&&value=="")value=raw is "soc" or "start_of_chorus"?"Chorus":raw is "sob" or "start_of_bridge"?"Bridge":"Verse";if(!raw.StartsWith("eo")&&!raw.StartsWith("end_of")){fact(name,value);started|=name=="comment";}continue;
   }
   var part=Heading(plain);if(part==""&&i+1<rows.Length&&(letters||plain.EndsWith(':'))&&ChartNames.Letter(plain) is{Length:>0} letter&&chords(rows[i+1]))part=letter;if(part==""&&ChartNames.Loose(plain)&&i>0&&rows[i-1].Trim()==""&&i+1<rows.Length&&chords(rows[i+1]))part=System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(plain.TrimEnd(':',' ').ToLowerInvariant());if(part!=""){fact("comment",part);started=true;continue;}
   int cut=ChartNames.Lead(plain,out var lead);if(cut>0&&!Regex.IsMatch(plain[cut..],@"^\s*$")){fact("comment",lead);started=true;plain=plain[cut..].Trim();row=plain;}
   var known=Regex.Match(plain,@"^(key|tempo|time|artist|writer|ccli)\s*[:–-]\s*(.+)$",Any);if(known.Success&&!started){fact(known.Groups[1].Value.ToLowerInvariant(),known.Groups[2].Value);continue;}
   if(!titled&&!started&&!chords(row)&&!plain.Contains('[')&&rows.Skip(i+1).Any(r=>Heading(r)!=""||ChartNames.Lead(r.Trim(),out _)>0)){titled=true;fact("title",plain);continue;}
   if(chords(row)&&!row.Contains('|')&&i+1<rows.Length&&rows[i+1].Trim()!=""&&!chords(rows[i+1])&&!noted.Replace(rows[i+1],"").Contains('[')&&noted.Replace(rows[i+1],"").Trim()!=""&&Heading(rows[i+1])==""){
    var beside=noted.Match(rows[++i]).Value;var words=noted.Replace(rows[i],"");int label=ChartNames.Lead(words.TrimStart(),out var above);if(label>0){label+=words.Length-words.TrimStart().Length;fact("comment",above);started=true;words=new string(' ',label)+words[label..];}
    foreach(var m in piece.Matches(row).Reverse()){words=words.PadRight(m.Index);words=words[..m.Index]+"["+m.Value+"]"+words[m.Index..];}b.Append(words.Trim()).Append(beside).Append('\n');continue;
   }
   b.Append(chords(row)&&!row.Contains('|')?string.Join(" ",piece.Matches(row).Select(m=>"["+m.Value+"]")):plain).Append('\n');
  }
  return string.Join("\n",Placed(b.ToString().Split('\n').Where(l=>l!="").ToList(),null))+"\n";
 }
 /// <summary>The chart as plain text: details in braces, a comment for each section, and chords in brackets.</summary>
 public static string Text(PdfPage[] pages,List<string>? notes=null){
  List<Row> head=[],foot=[];var body=new List<string>();var read=new List<Row>();var title="";
  // Bands also write chords as scale numbers. They only count as chords when the chart has no letters at all.
  var printed=pages.SelectMany(p=>Rows(Joined(p))).Where(r=>r.Heading==""&&!number.IsMatch(r.Text)).ToArray();
  bool numbers=!printed.Any(r=>Symbols(r)?.Any(t=>ChartMusic.IsChord(t.Label)&&!ChartMusic.NoChord(t.Label))==true)&&printed.Count(r=>Symbols(r,true)?.Any(t=>ChartMusic.IsNumber(t.Label))==true)>1&&printed.Any(r=>Symbols(r,true)?.Count(t=>ChartMusic.IsNumber(t.Label))>1);string? scale=null;var tonic="";bool letters=Letters(pages.SelectMany(p=>Rows(Joined(p))));
  for(int n=0;n<pages.Length;n++){
   var page=pages[n];var items=Joined(page);if(items.Count==0){notes?.Add("A page is a picture without text. It was not read.");continue;}var all=Rows(items);double cut=all.FirstOrDefault(r=>(footer.IsMatch(r.Text)||credit.IsMatch(r.Text))&&r.Y<page.Height*.6)?.Y??double.NegativeInfinity;
   var main=all.Where(r=>r.Y>cut+.5&&!footer.IsMatch(r.Text)&&!credit.IsMatch(r.Text)&&!number.IsMatch(r.Text)&&!(label.IsMatch(r.Text)&&r.Y>=page.Height*.84)).ToList();foot.AddRange(all.Where(r=>r.Y<=cut+.5||credit.IsMatch(r.Text)||footer.IsMatch(r.Text)));if(main.Count==0)continue;
   Settle(main,letters);bool titled(Row r)=>r.Heading!=""||r.Lead!=""||r.Items.Any(i=>Heading(i.Text)!="");
   if(body.Count==0){
    int first=main.FindIndex(titled);if(first<0){int meta=main.FindLastIndex(r=>Regex.IsMatch(r.Text,@"\b(?:key|tempo|bpm|meter|time)\s*[-:]",Any));first=meta>=0?meta+1:main.Count>1&&main[0].H>1.25*main[1].H?1:0;}
    if(first>0&&main[first].Lead!=""&&Symbols(main[first-1],numbers)!=null)first--;int music=Music(main,numbers);if(music>=0&&music<first){first=music;if(main.Skip(first).Any(titled))notes?.Add("The first lines have no section name. They were kept as the first section.");}
    head=main.GetRange(0,first);main.RemoveRange(0,first);title=Details(head,[])["title"].ToLowerInvariant();
   }
   var repeated=head.Select(r=>r.Text.ToLowerInvariant()).ToHashSet();double top=main.FirstOrDefault(titled)?.Y??0;
   // A running title is only dropped from the top of later pages. Further down it is often a line of the chorus.
   var usable=main.Where(r=>{if(n==0||r.Y<page.Height*.82||r.Y<=top)return true;var plain=Regex.Replace(r.Text,@"\s*[-–—]\s*(?:page\s*)?[0-9]+(?:\s+of\s+[0-9]+)?$","",Any).ToLowerInvariant();return !(title!=""&&plain==title)&&!repeated.Contains(plain);}).ToList();read.AddRange(usable);
   if(numbers&&scale==null){
    var key=Details(head,[]).GetValueOrDefault("key","");if(key==""){key="C";notes?.Add("This number chart has no key. It was read in C. Set the key before the band uses letters.");}
    // Most minor charts still count from the relative major, unless 1 itself is minor.
    scale=key;tonic=key;if(key.EndsWith('m')&&!printed.Any(r=>Symbols(r,true)?.Any(t=>Regex.IsMatch(t.Label,@"^\(?1(?:-|m(?!aj))"))==true))scale=ChartMusic.RelativeMajor(key);
   }
   foreach(var column in Columns(usable.SelectMany(r=>r.Items).ToList(),page.Width))Lines(column,body,scale,letters);
  }
  // Whatever the rules above decided, a printed line that reached neither a slide nor the band is named.
  static string letterised(string t)=>string.Concat(t.Where(char.IsLetter)).ToLowerInvariant();var kept=letterised(string.Concat(body.Where(l=>!l.StartsWith("{comment:")).Select(l=>Regex.Replace(l,@"\[([^\[\]]*)\]",m=>ChartMusic.IsChord(m.Groups[1].Value)?"":m.Groups[1].Value))));
  var lost=read.Where(r=>r.Heading==""&&Symbols(Rest(r),numbers)==null).Select(r=>Rest(r).Text).Where(t=>letterised(t) is{Length:>1} w&&!kept.Contains(w)&&!t.Contains(" - ")&&!t.Contains('[')).ToArray();
  if(lost.Length>0)notes?.Add("Check these lines. They could not be placed on a slide: "+Few(lost));
  body=Placed(body,notes);
  if(!body.Any(l=>l.Trim()!=""&&!l.StartsWith("{comment:")))throw new InvalidDataException("No lyrics or chords were found. Choose a song chart with text you can select.");
  var skipped=new List<string>();var facts=Details(head,foot,skipped);if(scale!=null){facts["key"]=tonic;facts["numbers"]="true";}
  if(skipped.Count>0)notes?.Add("Text above the first section was not imported: "+Few(skipped));
  return string.Join("\n",facts.Where(x=>x.Value!="").Select(x=>"{"+x.Key+": "+x.Value+"}").Concat(body))+"\n";
 }
}
