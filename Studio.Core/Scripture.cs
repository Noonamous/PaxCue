using System.Text.Json;
using System.Text.RegularExpressions;
namespace Studio.Core;
public sealed record Verse(string Book,int Chapter,int Number,string Text);
public sealed record BibleVersion(Guid Id,string Name,string Copyright,Verse[] Verses);
public static class Scripture{
 static string Canonical(string text)=>Regex.Replace(text.Trim(),@"[\s.]+"," ").ToLowerInvariant();
 static int Number(string s)=>int.TryParse(s,out var n)&&n>0?n:throw new InvalidDataException("Invalid chapter/verse");
 public static BibleVersion ReadTsv(string name,string copyright,TextReader reader){
  var result=new List<Verse>();string? line;while((line=reader.ReadLine())!=null){
   if(string.IsNullOrWhiteSpace(line)||line.StartsWith('#'))continue;
   var fields=line.Split('\t',4);if(fields.Length==4&&fields[0].Equals("book",StringComparison.OrdinalIgnoreCase))continue;
   if(fields.Length!=4||result.Count>=100000||fields[3].Length>4000)throw new InvalidDataException("Invalid scripture TSV row (book, chapter, verse, text)");
   result.Add(new(fields[0].Trim(),Number(fields[1]),Number(fields[2]),fields[3]));
  }return Validate(new(Guid.NewGuid(),name,copyright,result.ToArray()));
 }
 public static BibleVersion Validate(BibleVersion version){
  if(string.IsNullOrWhiteSpace(version.Name)||version.Verses.Length==0||version.Verses.Length>100000||version.Verses.Any(v=>string.IsNullOrWhiteSpace(v.Book)||v.Chapter<1||v.Number<1||v.Text.Length>4000))throw new InvalidDataException("Invalid scripture version");
  if(version.Verses.GroupBy(v=>(Canonical(v.Book),v.Chapter,v.Number)).Any(g=>g.Count()>1))throw new InvalidDataException("Duplicate scripture reference");return version;
 }
 public static Verse[] Lookup(BibleVersion version,string reference){
  var m=Regex.Match(reference.Trim(),@"^(.+?)\s+(\d+):(\d+)(?:\s*-\s*(\d+))?$");
  if(!m.Success)throw new InvalidDataException("Enter a reference such as John 3:16-18");
  var book=Canonical(m.Groups[1].Value);int chapter=Number(m.Groups[2].Value),first=Number(m.Groups[3].Value),last=m.Groups[4].Success?Number(m.Groups[4].Value):first;
  if(last<first||last-first>60)throw new InvalidDataException("Use a range of up to 61 verses in one chapter");
  return version.Verses.Where(v=>Canonical(v.Book)==book&&v.Chapter==chapter&&v.Number>=first&&v.Number<=last).OrderBy(v=>v.Number).ToArray();
 }
 public static (BibleVersion Version,Verse Verse)[] Search(BibleVersion version,string words)=>version.Verses.Where(v=>words.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(w=>v.Text.Contains(w,StringComparison.OrdinalIgnoreCase))).Take(100).Select(v=>(version,v)).ToArray();
 public static Presentation CreatePresentation(BibleVersion[] versions,string reference){
  if(versions.Length is <1 or >3)throw new InvalidDataException("Choose one to three versions");
  var verses=versions.Select(v=>Lookup(v,reference)).ToArray();if(verses[0].Length==0||verses.Any(v=>v.Length!=verses[0].Length))throw new InvalidDataException("Reference not present in all selected versions");
  var cues=new List<Cue>();
  for(int i=0;i<verses[0].Length;i++){
   var first=verses[0][i];if(verses.Any(v=>v[i].Number!=first.Number))throw new InvalidDataException("Version verse numbering differs");
   var title=$"{first.Book} {first.Chapter}:{first.Number}";var els=new List<Element>{new(Guid.NewGuid(),ShapeType.Text,title,80,30,1760,100,"#9DC5F1",50,"Left")};
   double height=850d/versions.Length;
   for(int v=0;v<versions.Length;v++){var y=130+height*v;els.Add(new(Guid.NewGuid(),ShapeType.Text,versions[v].Name+" • "+verses[v][i].Text,90,y,1740,height-65,"#FFFFFF",versions.Length==1?72:47,"Left"));els.Add(new(Guid.NewGuid(),ShapeType.Text,versions[v].Copyright,90,y+height-65,1740,58,"#A0B2C7",24,"Left"));}
   cues.Add(new(Guid.NewGuid(),title,new(title,els.ToArray(),"#080D16"),[]));
  }
  return new(Guid.NewGuid(),reference,cues.ToArray(),[new(Guid.NewGuid(),"Scripture","#407991",cues.Select(c=>c.Id).ToArray())],[]);
 }
}
public sealed class BibleStore{
 readonly string root;public BibleStore(string root)=>this.root=Path.GetFullPath(root);
 public void Save(BibleVersion v){Scripture.Validate(v);Directory.CreateDirectory(root);var path=Path.Combine(root,v.Id.ToString("N")+".bible.json");var temp=path+".writing";File.WriteAllText(temp,JsonSerializer.Serialize(v));File.Move(temp,path,true);}
 public BibleVersion[] ReadAll(){
  if(!Directory.Exists(root))return [];var list=new List<BibleVersion>();foreach(var f in Directory.EnumerateFiles(root,"*.bible.json"))try{if(new FileInfo(f).Length<=40_000_000){var d=JsonSerializer.Deserialize<BibleVersion>(File.ReadAllText(f));if(d!=null)list.Add(Scripture.Validate(d));}}catch(Exception){}return list.OrderBy(x=>x.Name).ToArray();
 }
}
