using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
namespace Studio.Core;
/// <summary>Reads song files made by other programs: OpenLyrics, OpenSong, and SongSelect USR or text files the owner downloaded.</summary>
public static class SongFormats{
 public static string PartName(string code){
  var m=Regex.Match(code.Trim(),@"^([A-Za-z]+)\s*(\d*)[a-z]?$");if(!m.Success)return code.Trim();var n=m.Groups[2].Value;var word=m.Groups[1].Value.ToLowerInvariant() switch{"v" or "vers" or "verse"=>"Verse","c" or "ch" or "chorus"=>"Chorus","b" or "br" or "bridge"=>"Bridge","p" or "pre" or "prechorus"=>"Pre Chorus","t" or "tag"=>"Tag","e" or "end" or "ending"=>"Ending","i" or "intro"=>"Intro","o" or "outro"=>"Outro","r" or "refrain"=>"Refrain",_=>null};
  return word==null?code.Trim():word+(n==""?word=="Verse"?" 1":"":" "+n);
 }
 /// <summary>Builds a song from named parts and the order they are sung in. Chords are written inline as [G].</summary>
 public static Presentation Compose(string title,(string Name,string Body)[] parts,string[] order,SongMetadata meta){
  if(parts.Length==0||parts.All(p=>string.IsNullOrWhiteSpace(p.Body)))throw new InvalidDataException("That song file has no words.");if(parts.Length>200||order.Length>500)throw new InvalidDataException("That song file has too many parts.");
  var cues=new List<Cue>();var groups=new List<Group>();var map=new Dictionary<string,Guid>(StringComparer.OrdinalIgnoreCase);
  foreach(var (raw,body) in parts){
   if(string.IsNullOrWhiteSpace(body))continue;var name=raw.Trim()==""?"Verse "+(groups.Count+1):raw.Trim();int k=2;var unique=name;while(groups.Any(g=>g.Name.Equals(unique,StringComparison.OrdinalIgnoreCase)))unique=name+" ("+k++ +")";
   var made=SongText.Build("x","Verse 1\n"+body.Trim('\n')).Cues.Select((c,i)=>c with{Name=i==0?unique:$"{unique} ({i+1})"}).ToArray();cues.AddRange(made);var g=new Group(Guid.NewGuid(),unique,SongText.Color(unique),made.Select(c=>c.Id).ToArray());groups.Add(g);map.TryAdd(raw.Trim(),g.Id);map.TryAdd(unique,g.Id);
  }
  var sung=order.Select(o=>map.TryGetValue(o.Trim(),out var id)?id:map.TryGetValue(PartName(o),out id)?id:(Guid?)null).OfType<Guid>().ToArray();var arrangements=sung.Length==0||sung.SequenceEqual(groups.Select(g=>g.Id))?[]:new[]{new Arrangement(Guid.NewGuid(),"Song order",sung)};
  return new(Guid.NewGuid(),string.IsNullOrWhiteSpace(title)?"Untitled song":title.Trim(),cues.ToArray(),groups.ToArray(),arrangements,meta==new SongMetadata()?null:meta);
 }
 static string V(XElement? e)=>e?.Value.Trim()??"";
 public static Presentation OpenLyrics(XDocument d){
  XElement? child(XElement? e,string n)=>e?.Elements().FirstOrDefault(x=>x.Name.LocalName==n);var props=child(d.Root,"properties");var lyrics=child(d.Root,"lyrics");
  string lines(XElement e)=>string.Concat(e.Nodes().Select(n=>n is XText t?Regex.Replace(t.Value,@"\s+"," "):n is XElement x?x.Name.LocalName switch{"br"=>"\n","comment"=>"","chord"=>"["+Chord(x)+"]"+lines(x),_=>lines(x)}:""));
  string Chord(XElement x)=>(string?)x.Attribute("name")??((string?)x.Attribute("root")??"")+((string?)x.Attribute("structure") switch{"min"=>"m","maj" or null=>"","min7"=>"m7","dom7"=>"7",var s=>s})+((string?)x.Attribute("bass") is string b?"/"+b:"");
  var parts=(lyrics?.Elements().Where(x=>x.Name.LocalName=="verse")??[]).GroupBy(v=>(string?)v.Attribute("name")??"").Select(g=>(PartName(g.Key),string.Join("\n\n",g.First().Elements().Where(x=>x.Name.LocalName=="lines").Select(l=>string.Join("\n",lines(l).Split('\n').Select(s=>s.Trim())))))).ToArray();
  var authors=child(props,"authors")?.Elements().Select(V)??[];
  return Compose(V(child(props,"titles")?.Elements().FirstOrDefault()),parts,V(child(props,"verseOrder")).Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(PartName).ToArray(),new(Author:string.Join(", ",authors),Publisher:V(child(props,"publisher")),Copyright:V(child(props,"copyright")),Ccli:V(child(props,"ccliNo")),Key:V(child(props,"key"))));
 }
 public static Presentation OpenSong(XDocument d){
  var parts=new List<(string Name,StringBuilder Body)>();string? chords=null;
  void flush(){if(chords!=null&&parts.Count>0)parts[^1].Body.AppendLine(Merge(chords,""));chords=null;}
  foreach(var raw in V2(d.Root?.Element("lyrics")).Replace("\r\n","\n").Split('\n')){
   if(raw.StartsWith(';'))continue;var h=Regex.Match(raw,@"^\s*\[([^\]]*)\]\s*$");if(h.Success){flush();parts.Add((PartName(h.Groups[1].Value),new()));continue;}if(parts.Count==0){if(raw.Trim()=="")continue;parts.Add(("Verse 1",new()));}
   if(raw.StartsWith('.')){flush();chords=raw[1..];continue;}if(raw.Trim() is "" or "||" or "---"){flush();parts[^1].Body.AppendLine();continue;}
   var words=raw.Length>0&&(raw[0]==' '||char.IsDigit(raw[0]))?raw[1..]:raw;foreach(var piece in new[]{chords==null?words:Merge(chords,words)})parts[^1].Body.AppendLine(Regex.Replace(piece.Replace("_",""),@"\s*\|\|?\s*","\n").Trim());chords=null;
  }flush();
  var r=d.Root!;return Compose(V(r.Element("title")),parts.Select(p=>(p.Name,Regex.Replace(p.Body.ToString().Replace("\r\n","\n"),@"\n{3,}","\n\n"))).ToArray(),V(r.Element("presentation")).Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(PartName).ToArray(),new(Author:V(r.Element("author")),Copyright:V(r.Element("copyright")),Ccli:V(r.Element("ccli")),Key:V(r.Element("key"))));
 }
 static string V2(XElement? e)=>e?.Value??"";
 static string Merge(string chords,string words){var b=new StringBuilder(words);foreach(Match m in Regex.Matches(chords,@"\S+").Reverse()){if(!ChordNotation.IsChord(m.Value))continue;while(b.Length<m.Index)b.Append(' ');b.Insert(m.Index,"["+m.Value+"]");}return b.ToString();}
 public static Presentation SongSelectUsr(string text){
  var f=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);string ccli="";foreach(var line in text.Replace("\r\n","\n").Split('\n')){var s=Regex.Match(line,@"^\[S A?(\d+)\]");if(s.Success){ccli=s.Groups[1].Value;continue;}int i=line.IndexOf('=');if(i>0)f[line[..i].Trim()]=line[(i+1)..].Trim();}
  string get(string k)=>f.GetValueOrDefault(k,"");string[] split(string s)=>s.Split("/t");var names=split(get("Fields"));var words=split(get("Words"));
  var parts=words.Select((w,i)=>(i<names.Length?PartName(names[i]):"",string.Join("\n",w.Split("/n").Select(x=>x.Trim())).Trim('\n'))).Where(p=>p.Item2!="").ToArray();
  return Compose(get("Title"),parts,[],new(Author:get("Author").Replace(" | ",", "),Publisher:get("Admin"),Copyright:get("Copyright"),Ccli:ccli,Key:split(get("Keys"))[0]));
 }
 public static bool LooksLikeSongSelect(string text)=>Regex.IsMatch(text,@"CCLI Song\s*#\s*\d+",RegexOptions.IgnoreCase);
 public static Presentation SongSelectText(string text){
  var lines=text.TrimStart('\uFEFF').Replace("\r\n","\n").Split('\n').Select(x=>x.Trim()).ToArray();int first=Array.FindIndex(lines,x=>x!=""),tail=Array.FindIndex(lines,x=>Regex.IsMatch(x,@"^CCLI Song\s*#",RegexOptions.IgnoreCase));if(first<0||tail<=first)throw new InvalidDataException("That text is not a SongSelect lyric file.");
  var parts=new List<(string Name,List<string> Body)>();int end=tail-1;while(end>first&&lines[end]=="")end--;string author=lines[end]!=""&&!Heading(lines[end-1])&&lines[end-1]==""?lines[end--]:"";
  for(int i=first+1;i<=end;i++){if(Heading(lines[i])){parts.Add((PartName(lines[i]),[]));continue;}if(parts.Count==0){if(lines[i]=="")continue;parts.Add(("Verse 1",[]));}parts[^1].Body.Add(lines[i]);}
  var after=lines.Skip(tail+1).Where(x=>x!="").ToArray();var copy=after.FirstOrDefault(x=>x.StartsWith('©')||x.Contains("Public Domain",StringComparison.OrdinalIgnoreCase))??"";
  return Compose(lines[first],parts.Select(p=>(p.Name,string.Join("\n",p.Body).Trim('\n'))).ToArray(),[],new(Author:author.Replace(" | ",", "),Copyright:copy,Ccli:Regex.Match(lines[tail],@"\d+").Value));
 }
 static bool Heading(string s)=>Regex.IsMatch(s,@"^(verse|chorus|pre-?chorus|bridge|tag|ending|intro|outro|refrain|interlude|misc)\s*\d*$",RegexOptions.IgnoreCase);
 public static Presentation Read(string file){
  if(new FileInfo(file).Length>2_000_000)throw new InvalidDataException("That song file is too large.");if(Path.GetExtension(file).Equals(".usr",StringComparison.OrdinalIgnoreCase))return SongSelectUsr(File.ReadAllText(file));
  using var s=File.OpenRead(file);var d=BibleFormats.Xml(s);if(d.Root?.Name.LocalName!="song")throw new InvalidDataException("That file is not an OpenLyrics or OpenSong song.");return d.Root.Name.NamespaceName.Contains("openlyrics",StringComparison.OrdinalIgnoreCase)?OpenLyrics(d):OpenSong(d);
 }
}
/// <summary>Puts a newer copy of a song in place of the old one, keeping its identity so services, arrangements and shortcuts still find it.</summary>
public static class LibraryReplace{
 public static Workspace Apply(Workspace d,Guid old,Presentation fresh){
  var was=d.Library.Single(p=>p.Id==old);var groups=new Dictionary<Guid,Guid>();var cues=new Dictionary<Guid,Guid>();
  foreach(var g in fresh.Groups){var match=was.Groups.FirstOrDefault(x=>x.Name.Equals(g.Name,StringComparison.OrdinalIgnoreCase)&&!groups.ContainsValue(x.Id));if(match==null)continue;groups[g.Id]=match.Id;for(int i=0;i<Math.Min(g.CueIds.Length,match.CueIds.Length);i++)if(!cues.ContainsKey(g.CueIds[i])&&!cues.ContainsValue(match.CueIds[i]))cues[g.CueIds[i]]=match.CueIds[i];}
  Guid G(Guid id)=>groups.GetValueOrDefault(id,id);Guid C(Guid id)=>cues.GetValueOrDefault(id,id);
  var newGroups=fresh.Groups.Select(g=>g with{Id=G(g.Id),CueIds=g.CueIds.Select(C).ToArray()}).ToArray();var known=newGroups.Select(g=>g.Id).ToHashSet();
  // The church's own orders are kept wherever every part they use is still there.
  var kept=was.Arrangements.Where(a=>a.GroupIds.All(known.Contains)).ToArray();var added=fresh.Arrangements.Select(a=>a with{GroupIds=a.GroupIds.Select(G).ToArray()}).Where(a=>!kept.Any(k=>k.GroupIds.SequenceEqual(a.GroupIds))).ToArray();
  var next=fresh with{Id=old,Title=was.Title,Cues=fresh.Cues.Select(c=>{var id=C(c.Id);var prior=was.Cues.FirstOrDefault(x=>x.Id==id);return prior==null?c:c with{Id=id,Actions=prior.Actions.Length>0?prior.Actions:c.Actions,Notes=c.Notes!=""?c.Notes:prior.Notes,Hotkey=prior.Hotkey};}).ToArray(),Groups=newGroups,Arrangements=[..kept,..added],Metadata=fresh.Metadata??was.Metadata,Destination=was.Destination,Tags=was.Tags};
  var orders=next.Arrangements.Select(a=>a.Id).ToHashSet();var result=d with{Library=d.Library.Select(p=>p.Id==old?next:p).ToArray(),Playlists=d.Playlists.Select(l=>l with{Entries=l.Entries.Select(e=>e.PresentationId==old&&e.ArrangementId is Guid a&&!orders.Contains(a)?e with{ArrangementId=null}:e).ToArray()}).ToArray()};result.Validate();return result;
 }
}
