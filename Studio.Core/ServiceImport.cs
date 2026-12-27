using System.Text;
using System.Text.RegularExpressions;
namespace Studio.Core;
public sealed record PlanItem(int Line,string Title,string Ccli="",string[]? Sequence=null,string Notes="",int Seconds=0,bool Header=false);
public enum PlanStatus{Section,Matched,Ambiguous,Missing}
public enum PlanDecision{None,Use,Placeholder,Skip}
public sealed record PlanReviewRow(PlanItem Item,PlanStatus Status,Presentation[] Candidates,PlanDecision Decision=PlanDecision.None,Guid? Choice=null,bool DefaultOrder=false){
 public bool Resolved=>Status==PlanStatus.Section||Decision is PlanDecision.Skip or PlanDecision.Placeholder||Decision==PlanDecision.Use&&Problem==null;
 public Presentation? Song=>Candidates.FirstOrDefault(p=>p.Id==Choice);
 public string? Problem{get{
  if(Status==PlanStatus.Section||Decision is PlanDecision.Skip or PlanDecision.Placeholder)return null;
  if(Decision==PlanDecision.None)return Status==PlanStatus.Ambiguous?$"{Candidates.Length} songs share this title. Choose one: "+string.Join("  or  ",Candidates.Take(3).Select(LibrarySearch.Identity)):"Not in the library. Choose a song, use a blank placeholder or skip it.";
  if(Song==null)return "Choose a library presentation.";
  if(DefaultOrder||Item.Sequence is not {Length:>0} s)return null;try{ServiceImport.Resolve(Song,s);return null;}catch(InvalidDataException e){return e.Message;}
 }}
}
// Reads a service order the operator already has: a pasted outline, or CSV/TSV with a header row
// in any column order. It is local text only; nothing is fetched and no account is involved.
public static class ServiceImport{
 static readonly Dictionary<string,string> columns=new(StringComparer.OrdinalIgnoreCase){["title"]="title",["song"]="title",["song title"]="title",["item"]="title",["name"]="title",["ccli"]="ccli",["ccli #"]="ccli",["ccli number"]="ccli",["sequence"]="sequence",["arrangement"]="sequence",["order"]="sequence",["notes"]="notes",["note"]="notes",["length"]="length",["duration"]="length",["time"]="length",["section"]="section",["part"]="section"};
 static string[] Split(string line,char separator){
  if(separator=='\t')return line.Split('\t').Select(x=>x.Trim()).ToArray();
  var cells=new List<string>();var b=new StringBuilder();bool quoted=false;
  for(int i=0;i<line.Length;i++){char c=line[i];if(quoted){if(c=='"'){if(i+1<line.Length&&line[i+1]=='"'){b.Append('"');i++;}else quoted=false;}else b.Append(c);}else if(c=='"'&&b.ToString().Trim().Length==0){b.Clear();quoted=true;}else if(c==separator){cells.Add(b.ToString().Trim());b.Clear();}else b.Append(c);}
  if(quoted)throw new InvalidDataException("A quoted field is not closed.");cells.Add(b.ToString().Trim());return cells.ToArray();
 }
 static int Seconds(string text,int line){
  text=text.Trim();var minutes=Regex.Match(text,@"^(\d{1,3})\s*(m|min|mins|minutes)$",RegexOptions.IgnoreCase);
  try{return ServicePlanner.ParseLength(minutes.Success?minutes.Groups[1].Value:text);}catch(InvalidDataException e){throw new InvalidDataException($"Line {line}: {e.Message}");}
 }
 static string[] Tokens(string s)=>s.Split(['|',',',';','>'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
 public static PlanItem[] Parse(string text){
  if(text.Length>1_000_000)throw new InvalidDataException("The service plan is too long.");
  var lines=text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace('\r','\n').Split('\n');int first=Array.FindIndex(lines,l=>!string.IsNullOrWhiteSpace(l));
  if(first<0)throw new InvalidDataException("The service plan is empty.");
  char separator=lines[first].Contains('\t')?'\t':',';var header=lines[first].Contains(separator)?Split(lines[first],separator):[lines[first].Trim()];
  var fields=header.Select(h=>columns.GetValueOrDefault(h.Trim(),"")).ToArray();
  var items=fields.Contains("title")&&(fields.Length>1||lines.Length>first+1)?Table(lines,first,separator,fields):Outline(lines);
  if(items.All(i=>i.Header))throw new InvalidDataException("No service items were found.");
  if(items.Length>500)throw new InvalidDataException("A service plan can hold 500 items.");
  if(items.Any(i=>i.Title.Length>300||i.Notes.Length>2000||(i.Sequence?.Length??0)>100))throw new InvalidDataException("A service plan item is too long.");
  return items;
 }
 static PlanItem[] Table(string[] lines,int first,char separator,string[] fields){
  if(fields.Where(f=>f!="").GroupBy(f=>f).Any(g=>g.Count()>1))throw new InvalidDataException("Two columns have the same meaning. Keep one of each.");
  var items=new List<PlanItem>();string section="";
  for(int i=first+1;i<lines.Length;i++){
   if(string.IsNullOrWhiteSpace(lines[i]))continue;var cells=Split(lines[i],separator);string get(string name){int at=Array.IndexOf(fields,name);return at>=0&&at<cells.Length?cells[at]:"";}
   if(cells.Length>fields.Length&&cells.Skip(fields.Length).Any(c=>c!=""))throw new InvalidDataException($"Line {i+1}: more values than columns.");
   var part=get("section");if(part!=""&&!string.Equals(part,section,StringComparison.OrdinalIgnoreCase)){section=part;items.Add(new(i+1,part,Header:true));}
   var title=get("title");if(title==""){if(part!="")continue;throw new InvalidDataException($"Line {i+1}: a title is required.");}
   items.Add(new(i+1,title,get("ccli"),Tokens(get("sequence")),get("notes"),get("length")==""?0:Seconds(get("length"),i+1)));
  }return items.ToArray();
 }
 static PlanItem[] Outline(string[] lines){
  var items=new List<PlanItem>();
  for(int i=0;i<lines.Length;i++){
   var s=lines[i].Trim();if(s=="")continue;
   if(s.StartsWith('#')&&s.TrimStart('#').Trim() is {Length:>0} h1){items.Add(new(i+1,h1,Header:true));continue;}
   if(s.EndsWith(':')&&s.Length>1){items.Add(new(i+1,s[..^1].Trim(),Header:true));continue;}
   s=Regex.Replace(s,@"^(?:[-*•]|\d{1,3}[.)])\s+","");string notes="",ccli="";int seconds=0;string[] order=[];
   int at=s.IndexOf(" // ",StringComparison.Ordinal);if(at>=0){notes=s[(at+4)..].Trim();s=s[..at];}
   // Only a length in brackets or after a dash counts, so "John 3:16" stays a title.
   s=Regex.Replace(s,@"\((\d{1,3}(?::\d{2}){1,2}|\d{1,3}\s*(?:m|min|mins|minutes))\)|\s[-–]\s(\d{1,3}:\d{2})$",m=>{seconds=Seconds(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value,i+1);return "";},RegexOptions.IgnoreCase);
   s=Regex.Replace(s,@"\(?\bCCLI\s*(?:#|no\.?|:)?\s*(\d{3,12})\)?",m=>{ccli=m.Groups[1].Value;return "";},RegexOptions.IgnoreCase);
   s=Regex.Replace(s,@"\[([^\]]+)\]",m=>{order=Tokens(m.Groups[1].Value);return "";});
   s=s.Trim(' ','-','–',',');if(s=="")throw new InvalidDataException($"Line {i+1}: a title is required.");items.Add(new(i+1,s,ccli,order,notes,seconds));
  }return items.ToArray();
 }
 static readonly (string Short,string Long)[] shorthand=[("pre","pre-chorus"),("pc","pre-chorus"),("v","verse"),("c","chorus"),("ch","chorus"),("b","bridge"),("br","bridge"),("t","tag"),("i","intro"),("in","intro"),("o","outro"),("e","ending"),("end","ending"),("r","refrain")];
 static string Key(string name)=>Regex.Replace(name.ToLowerInvariant(),@"[\s_\-.]+","");
 // V1 or C finds "Verse 1" or "Chorus". Anything that could mean two groups is refused.
 public static Guid[] Resolve(Presentation p,string[] tokens)=>tokens.Select(token=>{
  var hits=p.Groups.Where(g=>string.Equals(g.Name,token,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(hits.Length==0){
   var m=Regex.Match(token.Trim(),@"^([A-Za-z]+)\s*(\d*)$");var word=m.Success?shorthand.FirstOrDefault(x=>x.Short==m.Groups[1].Value.ToLowerInvariant()).Long:null;
   if(word!=null){var number=m.Groups[2].Value;hits=p.Groups.Where(g=>Key(g.Name)==Key(word+number)).ToArray();if(hits.Length==0&&number is "" or "1")hits=p.Groups.Where(g=>Key(g.Name)==Key(word)||Key(g.Name)==Key(word+"1")).ToArray();}
   else hits=p.Groups.Where(g=>Key(g.Name)==Key(token)).ToArray();
  }
  if(hits.Length!=1)throw new InvalidDataException($"\"{token}\" matches {(hits.Length==0?"no group":"more than one group")} in {p.Title}.");return hits[0].Id;
 }).ToArray();
 public static PlanReviewRow[] Review(Workspace d,PlanItem[] items)=>items.Select(i=>{
  if(i.Header)return new PlanReviewRow(i,PlanStatus.Section,[]);
  var title=LibraryMaintenance.TitleKey(i.Title);
  var hits=i.Ccli!=""?d.Library.Where(p=>string.Equals(p.Metadata?.Ccli?.Trim(),i.Ccli,StringComparison.OrdinalIgnoreCase)).ToArray():d.Library.Where(p=>LibraryMaintenance.TitleKey(p.Title)==title).ToArray();
  return hits.Length==1?new(i,PlanStatus.Matched,hits,PlanDecision.Use,hits[0].Id):new PlanReviewRow(i,hits.Length==0?PlanStatus.Missing:PlanStatus.Ambiguous,hits);
 }).ToArray();
 public static PlanReviewRow Choose(PlanReviewRow row,Presentation p)=>row with{Candidates=row.Candidates.Any(c=>c.Id==p.Id)?row.Candidates:[..row.Candidates,p],Decision=PlanDecision.Use,Choice=p.Id};
 public static PlanPreview Build(Workspace d,string name,PlanReviewRow[] rows,string startsAt=""){
  if(string.IsNullOrWhiteSpace(name))throw new InvalidDataException("Name the new service.");
  if(rows.FirstOrDefault(r=>!r.Resolved) is PlanReviewRow open)throw new InvalidDataException($"Line {open.Item.Line}, {open.Item.Title}: {open.Problem}");
  var library=d.Library.ToList();var lines=new List<PlanLine>();var warnings=new List<string>();
  foreach(var row in rows){
   var i=row.Item;if(row.Status==PlanStatus.Section){lines.Add(new(new(Guid.NewGuid(),i.Title,ServicePlanner.Palette[lines.Count(l=>l.Header!=null)%ServicePlanner.Palette.Length]),null));continue;}
   if(row.Decision==PlanDecision.Skip){warnings.Add("Skipped: "+i.Title);continue;}
   Presentation p;Guid? arrangement;
   if(row.Decision==PlanDecision.Placeholder){
    // Takes a transparent blank, never the plan note, if an operator reaches it live.
    var c=new Cue(Guid.NewGuid(),"Placeholder",new Scene("Blank placeholder",[]),[],i.Notes);p=new(Guid.NewGuid(),i.Title,[c],[new(Guid.NewGuid(),"Placeholder","#C98B3C",[c.Id])],[],i.Ccli==""?null:new SongMetadata(Ccli:i.Ccli),Tags:["Placeholder"]);
    library.Add(p);arrangement=null;warnings.Add("Blank placeholder: "+i.Title);
   }else{
    int index=library.FindIndex(x=>x.Id==row.Choice);if(index<0)throw new InvalidDataException(i.Title+": the chosen song is no longer in the library.");p=library[index];arrangement=p.Arrangements.FirstOrDefault()?.Id;
    if(!row.DefaultOrder&&i.Sequence is {Length:>0} s){
     var order=Resolve(p,s);if(p.Arrangements.FirstOrDefault(a=>a.GroupIds.SequenceEqual(order)) is Arrangement same)arrangement=same.Id;
     else{var a=new Arrangement(Guid.NewGuid(),name.Trim()+" order",order);library[index]=p=p with{Arrangements=[..p.Arrangements,a]};arrangement=a.Id;}
    }
   }
   lines.Add(new(null,new(Guid.NewGuid(),p.Id,arrangement,PlannedSeconds:i.Seconds,Note:i.Notes)));
  }
  var playlist=ServicePlanner.FromLines(new Playlist(Guid.NewGuid(),name.Trim(),[],StartsAt:startsAt),lines);var workspace=d with{Library=library.ToArray(),Playlists=[..d.Playlists,playlist]};workspace.Validate();return new(workspace,playlist,warnings.ToArray());
 }
}
