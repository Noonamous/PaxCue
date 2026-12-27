using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
namespace Studio.Core;
/// <summary>Reads Bible files the owner already has: Zefania, OSIS, OpenSong, USFM, USX, and tab-separated text. No translation is included.</summary>
public static class BibleFormats{
 static readonly string[] names="Genesis|Exodus|Leviticus|Numbers|Deuteronomy|Joshua|Judges|Ruth|1 Samuel|2 Samuel|1 Kings|2 Kings|1 Chronicles|2 Chronicles|Ezra|Nehemiah|Esther|Job|Psalms|Proverbs|Ecclesiastes|Song of Solomon|Isaiah|Jeremiah|Lamentations|Ezekiel|Daniel|Hosea|Joel|Amos|Obadiah|Jonah|Micah|Nahum|Habakkuk|Zephaniah|Haggai|Zechariah|Malachi|Matthew|Mark|Luke|John|Acts|Romans|1 Corinthians|2 Corinthians|Galatians|Ephesians|Philippians|Colossians|1 Thessalonians|2 Thessalonians|1 Timothy|2 Timothy|Titus|Philemon|Hebrews|James|1 Peter|2 Peter|1 John|2 John|3 John|Jude|Revelation".Split('|');
 static readonly string[] usfm="GEN EXO LEV NUM DEU JOS JDG RUT 1SA 2SA 1KI 2KI 1CH 2CH EZR NEH EST JOB PSA PRO ECC SNG ISA JER LAM EZK DAN HOS JOL AMO OBA JON MIC NAM HAB ZEP HAG ZEC MAL MAT MRK LUK JHN ACT ROM 1CO 2CO GAL EPH PHP COL 1TH 2TH 1TI 2TI TIT PHM HEB JAS 1PE 2PE 1JN 2JN 3JN JUD REV".Split(' ');
 static readonly string[] osis="Gen Exod Lev Num Deut Josh Judg Ruth 1Sam 2Sam 1Kgs 2Kgs 1Chr 2Chr Ezra Neh Esth Job Ps Prov Eccl Song Isa Jer Lam Ezek Dan Hos Joel Amos Obad Jonah Mic Nah Hab Zeph Hag Zech Mal Matt Mark Luke John Acts Rom 1Cor 2Cor Gal Eph Phil Col 1Thess 2Thess 1Tim 2Tim Titus Phlm Heb Jas 1Pet 2Pet 1John 2John 3John Jude Rev".Split(' ');
 public static string BookName(string code){int i=Array.FindIndex(usfm,x=>x.Equals(code,StringComparison.OrdinalIgnoreCase));if(i<0)i=Array.FindIndex(osis,x=>x.Equals(code,StringComparison.OrdinalIgnoreCase));return i>=0?names[i]:code;}
 static string Clean(string s)=>Regex.Replace(s,@"\s+"," ").Trim();
 // One verse can arrive in pieces, so pieces are joined and the order is kept.
 sealed class Gather{
  readonly Dictionary<(string,int,int),StringBuilder> text=[];readonly List<(string Book,int Chapter,int Verse)> order=[];long total;
  public void Add(string book,int chapter,int verse,string piece){if(chapter<1||verse<1||book==""||piece.Length==0)return;total+=piece.Length;if(total>40_000_000||order.Count>100_000)throw new InvalidDataException("That Bible file is too large.");var key=(book,chapter,verse);if(!text.TryGetValue(key,out var b)){text[key]=b=new();order.Add(key);}b.Append(piece);}
  public Verse[] Done()=>order.Select(k=>new Verse(k.Book,k.Chapter,k.Verse,Clean(text[k].ToString()))).Where(v=>v.Text!="").ToArray();
 }
 public static XDocument Xml(Stream s){using var r=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=60_000_000,MaxCharactersFromEntities=0});try{return XDocument.Load(r,LoadOptions.PreserveWhitespace);}catch(XmlException e){throw new InvalidDataException("That file is not complete XML: "+e.Message);}}
 static int First(string? s)=>Regex.Match(s??"",@"^\s*(\d{1,3})") is {Success:true} m?int.Parse(m.Groups[1].Value):0;
 static readonly string[] skip=["note","title","reference","rdg","gram"];
 public static Verse[] FromXml(XDocument d){
  var g=new Gather();var root=d.Root!;string name(XElement e)=>e.Name.LocalName;
  switch(name(root).ToLowerInvariant()){
   case "xmlbible":foreach(var b in root.Elements().Where(e=>name(e).Equals("BIBLEBOOK",StringComparison.OrdinalIgnoreCase))){int n=First((string?)b.Attribute("bnumber"));var book=(string?)b.Attribute("bname") is {Length:>0} s?s:n>=1&&n<=66?names[n-1]:"";foreach(var c in b.Elements().Where(e=>name(e).Equals("CHAPTER",StringComparison.OrdinalIgnoreCase)))foreach(var v in c.Descendants().Where(e=>name(e).Equals("VERS",StringComparison.OrdinalIgnoreCase)))g.Add(book,First((string?)c.Attribute("cnumber")),First((string?)v.Attribute("vnumber")),Plain(v)+" ");}break;
   case "bible":foreach(var b in root.Elements("b"))foreach(var c in b.Elements("c"))foreach(var v in c.Elements("v"))g.Add((string?)b.Attribute("n")??"",First((string?)c.Attribute("n")),First((string?)v.Attribute("n")),Plain(v)+" ");break;
   case "osis":{(string,int,int)? open=null;void walk(XNode node){
     if(node is XText t){if(open is {} o)g.Add(o.Item1,o.Item2,o.Item3,t.Value);return;}if(node is not XElement e||skip.Contains(name(e).ToLowerInvariant()))return;
     if(name(e)=="verse"){var id=((string?)e.Attribute("sID")??(string?)e.Attribute("osisID"))?.Split(' ')[0].Split('.');if(e.Attribute("eID")!=null){open=null;return;}if(id is {Length:>=3})open=(BookName(id[0]),First(id[1]),First(id[2]));if(e.Attribute("sID")==null){foreach(var x in e.Nodes())walk(x);open=null;}return;}
     foreach(var x in e.Nodes())walk(x);if(open is {} still&&name(e) is "l" or "p" or "lg")g.Add(open?.Item1??"",open?.Item2??0,open?.Item3??0," ");}
    walk(root);break;}
   case "usx":{string book=BookName((string?)root.Descendants("book").FirstOrDefault()?.Attribute("code")??"");int chapter=0,verse=0;void walk(XNode node,bool words){
     if(node is XText t){if(words)g.Add(book,chapter,verse,t.Value);return;}if(node is not XElement e||name(e) is "note" or "book" or "figure" or "sidebar")return;
     if(name(e)=="chapter"){if(e.Attribute("number")!=null){chapter=First((string?)e.Attribute("number"));verse=0;}return;}if(name(e)=="verse"){verse=e.Attribute("eid")!=null?0:First((string?)e.Attribute("number"));return;}
     var style=(string?)e.Attribute("style")??"";bool scripture=name(e)!="para"||Regex.IsMatch(style,@"^(p|m|pi\d?|mi|q\d?|qr|qc|qm\d?|li\d?|nb|pc|pmo|pm|pmc|pmr|b|d)$");foreach(var x in e.Nodes())walk(x,words&&scripture);if(name(e)=="para"&&scripture)g.Add(book,chapter,verse," ");}
    walk(root,true);break;}
   default:throw new InvalidDataException("That XML file is not a Bible format PaxCue reads. It reads Zefania, OSIS, OpenSong and USX.");
  }
  return g.Done();
 }
 static string Plain(XElement e)=>string.Concat(e.Nodes().Select(n=>n is XText t?t.Value:n is XElement x&&!skip.Contains(x.Name.LocalName.ToLowerInvariant())?Plain(x):""));
 public static Verse[] FromUsfm(string text){
  var g=new Gather();text=Regex.Replace(text,@"\\(f|fe|x|fig|rq)\s.*?\\\1\*","",RegexOptions.Singleline);text=Regex.Replace(text,@"\|[^\\|\r\n]*(?=\\\+?\w+\*)","");string book="";int chapter=0,verse=0;
  foreach(var raw in text.Replace("\r\n","\n").Split('\n')){
   var line=raw.Trim();var id=Regex.Match(line,@"^\\id\s+(\w{3})");if(id.Success){book=BookName(id.Groups[1].Value);chapter=verse=0;continue;}var c=Regex.Match(line,@"^\\c\s+(\d+)");if(c.Success){chapter=int.Parse(c.Groups[1].Value);verse=0;continue;}
   if(Regex.IsMatch(line,@"^\\(h|toc\d?|mt\d?|ms\d?|mr|s\d?|sr|r|rem|sts|ide|usfm|cl|cp|cd|sp|is\d?|ip|iot|io\d?|imt\d?|toca\d?)\b"))continue;
   int at=0;foreach(Match v in Regex.Matches(line,@"\\v\s+(\d+)\S*\s?")){g.Add(book,chapter,verse,Strip(line[at..v.Index])+" ");verse=int.Parse(v.Groups[1].Value);at=v.Index+v.Length;}g.Add(book,chapter,verse,Strip(line[at..])+" ");
  }return g.Done();
 }
 static string Strip(string s)=>Regex.Replace(s,@"\\\+?[a-z]+\d*(?:\*|\s?)","");
 public static Verse[] Read(string file){
  if(new FileInfo(file).Length>80_000_000)throw new InvalidDataException("That Bible file is over 80 MB.");var ext=Path.GetExtension(file).ToLowerInvariant();
  if(ext==".zip"){using var z=ZipFile.OpenRead(file);var all=new List<Verse>();long left=80_000_000;foreach(var e in z.Entries.Where(e=>Path.GetExtension(e.Name).ToLowerInvariant() is ".usfm" or ".sfm" or ".usx" or ".xml").OrderBy(e=>e.FullName,StringComparer.OrdinalIgnoreCase).Take(400)){using var s=e.Open();var m=new MemoryStream();var b=new byte[81920];int n;while((n=s.Read(b))>0){if((left-=n)<0)throw new InvalidDataException("That Bible file is too large once unpacked.");m.Write(b,0,n);}m.Position=0;if(Path.GetExtension(e.Name).ToLowerInvariant() is ".usfm" or ".sfm")all.AddRange(FromUsfm(Encoding.UTF8.GetString(m.ToArray())));else{var d=Xml(m);if(d.Root!.Name.LocalName.ToLowerInvariant() is "usx" or "osis" or "xmlbible" or "bible")all.AddRange(FromXml(d));}}if(all.Count==0)throw new InvalidDataException("No Bible books were found in that zip file.");return all.ToArray();}
  if(ext is ".xml" or ".osis" or ".usx"||ext==""&&File.ReadAllText(file).TrimStart().StartsWith('<')){using var s=File.OpenRead(file);return FromXml(Xml(s));}
  if(ext is ".usfm" or ".sfm")return FromUsfm(File.ReadAllText(file));
  using var r=File.OpenText(file);return Scripture.ReadTsv("x","",r).Verses;
 }
 public static BibleVersion Import(string name,string copyright,IEnumerable<string> files){var verses=files.SelectMany(Read).ToArray();if(verses.Length==0)throw new InvalidDataException("No verses were found.");return Scripture.Validate(new(Guid.NewGuid(),name,copyright,verses.DistinctBy(v=>(v.Book.ToLowerInvariant(),v.Chapter,v.Number)).ToArray()));}
}
