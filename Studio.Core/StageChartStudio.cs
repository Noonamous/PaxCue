using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Studio.Core;

/// <summary>Stage Chart Studio's version 1 library and set files. All IDs are local references.
/// Only typed musical data gets through. In particular, there is no path, action or script import.</summary>
public static class StageChartStudio {
 const int MaxBytes=32_000_000;
 const string SourceTag="Stage Chart Studio";
 sealed record Source(string Title,SongMetadata Meta,ChartDoc Chart,Guid[] Order,int Shift,int LineCount,int Characters);

 static InvalidDataException Bad(string why)=>new("Stage Chart Studio. "+why);
 static void Object(JsonElement obj){
  if(obj.ValueKind!=JsonValueKind.Object)throw Bad("Expected a record.");
  var keys=new HashSet<string>(StringComparer.Ordinal);
  foreach(var property in obj.EnumerateObject())
   if(keys.Count>=80||!keys.Add(property.Name))throw Bad("A record has too many or duplicate fields.");
 }
 static JsonElement.ArrayEnumerator List(JsonElement obj,string field,int limit,bool required=false){
  if(!obj.TryGetProperty(field,out var list)||list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()>limit||required&&list.GetArrayLength()==0)
   throw Bad($"Check the number of {field} in the file.");
  return list.EnumerateArray();
 }
 static string Text(JsonElement obj,string field,int limit,bool required=false,bool multiline=false){
  if(!obj.TryGetProperty(field,out var value)){if(!required)return "";throw Bad($"Missing {field}.");}
  if(value.ValueKind!=JsonValueKind.String)throw Bad($"Expected text for {field}.");
  var s=value.GetString()!;
  if(s.Length>limit||required&&string.IsNullOrWhiteSpace(s)||s.Any(c=>c<32&&!(multiline&&c is '\t' or '\n' or '\r')))throw Bad($"Check the text in {field}.");
  return s;
 }
 static int Number(JsonElement obj,string field,int min,int max,int? fallback=null){
  if(!obj.TryGetProperty(field,out var v)){if(fallback is int n)return n;throw Bad($"Missing {field}.");}
  if(v.ValueKind!=JsonValueKind.Number||!v.TryGetInt32(out int i)||i<min||i>max)throw Bad($"Check {field}. Expected {min} to {max}.");
  return i;
 }
 static bool Flag(JsonElement obj,string field){
  if(!obj.TryGetProperty(field,out var v))return false;
  return v.ValueKind switch{JsonValueKind.True=>true,JsonValueKind.False=>false,_=>throw Bad($"Check {field}.")};
 }
 static string Identity(JsonElement obj,HashSet<string> ids,string kind){
  Object(obj);var id=Text(obj,"id",160,true);
  if(!ids.Add(id))throw Bad($"Duplicate {kind} ID.");
  return id;
 }
 static string TypedLine(JsonElement line){
  var words=Text(line,"words",6000);
  // Brackets are the native chart editor's markup. An unescaped bracket must never turn part
  // of a private direction into audience words. Refuse ambiguous input as a whole.
  if(words.IndexOfAny(['[',']'])>=0)throw Bad("Remove square brackets from lyric text before importing.");
  var tokens=new List<ChartToken>();int previous=-1;
  foreach(var mark in List(line,"chords",500)){
   Object(mark);int at=Number(mark,"at",-1,words==""?500:words.Length);
   // On instrumental lines the file stores ordinal positions rather than lyric offsets.
   if(at<previous||words!=""&&at>=0&&!RichText.Boundary(words,at))throw Bad("A chord is out of order or splits a character.");
   previous=at;var label=Text(mark,"name",64,true).Trim();
   if(label.IndexOfAny(['[',']'])>=0)throw Bad("A chord name contains a square bracket.");
   var kind=ChartMusic.IsBar(label)?ChartMark.Bar:ChartMusic.IsChord(label)?ChartMark.Chord:ChartMark.Cue;
   tokens.Add(new(words==""?0:Math.Max(0,at),label,kind,words==""||at<0||at==words.Length));
  }
  var raw=ChartMusic.Write(new(words,tokens.ToArray(),words==""&&tokens.Count>0));
  if(raw.Length>6000)throw Bad("A typed chart line exceeds 6,000 characters.");
  var check=ChartMusic.Parse(raw);
  if(check.Text!=words||check.Tokens.Length!=tokens.Count||!check.Tokens.Zip(tokens).All(pair=>pair.First.At==pair.Second.At&&pair.First.Label==pair.Second.Label))
   throw Bad("A line cannot be represented without changing its lyrics or chord positions. Check spacing and band directions.");
  return raw;
 }
 static Source ReadSong(JsonElement song){
  var title=Text(song,"title",300,true).Trim();var rawKey=Text(song,"key",30).Trim();var key=ChartMusic.NormalizeKey(rawKey);
  if(rawKey!=""&&key=="")throw Bad($"Check the key of {title}.");
  var meta=new SongMetadata(Text(song,"artist",4000),Text(song,"writers",4000),"",Text(song,"copyright",16000,multiline:true),Text(song,"ccli",80),"None",key);
  if(!song.TryGetProperty("settings",out var settings))throw Bad($"Missing settings for {title}.");
  Object(settings);
  int shift=Number(settings,"shift",-12,12,0),capo=Number(settings,"capo",0,11,0),lines=Number(settings,"linesPerSlide",1,12,2);
  var parts=new List<ChartSection>();var names=new HashSet<string>();var byId=new Dictionary<string,Guid>();int lineCount=0,characters=0;
  foreach(var part in List(song,"sections",500,true)){
   string id=Identity(part,names,"section");var name=Text(part,"name",200).Trim();
   if(name=="")name="Section "+(parts.Count+1);
   var rows=new List<string>();var rowIds=new HashSet<string>();
   foreach(var line in List(part,"lines",3000)){
    Identity(line,rowIds,"line");var raw=TypedLine(line);
    if(++lineCount>6000||(characters+=raw.Length)>500_000)throw Bad($"The chart for {title} is too large.");
    rows.Add(raw);
   }
   var group=Guid.NewGuid();byId.Add(id,group);parts.Add(new(group,name,SongText.Color(name),rows.ToArray()));
  }
  var order=new List<Guid>();
  foreach(var part in List(song,"order",500,true)){
   if(part.ValueKind!=JsonValueKind.String||!byId.TryGetValue(part.GetString()!,out var id))
    throw Bad($"A section in the order for {title} is missing.");
   order.Add(id);
  }
  var chart=new ChartDoc(key,key,capo,Text(song,"tempo",30),Text(song,"time",30),lines,parts.ToArray(),Flag(settings,"splitLongLines"),Flag(settings,"numbers"));
  return new(title,meta,chart,order.ToArray(),shift,lineCount,characters);
 }
 /// <summary>Reads one whole backup. A broken reference never falls back to a different song by title.</summary>
 public static NativePackage Read(string json){
  if(json.Length>MaxBytes||Encoding.UTF8.GetByteCount(json)>MaxBytes)throw Bad("The library exceeds 32 MB.");
  try{
   using var file=JsonDocument.Parse(json.TrimStart('\uFEFF'),new JsonDocumentOptions{MaxDepth=16});
   var root=file.RootElement;Object(root);
   if(Text(root,"app",40,true)!="stage-chart"||Number(root,"version",1,1)!=1)throw Bad("Choose a version 1 .stagechart library or set.");
   var originals=new Dictionary<string,Source>();var variants=new Dictionary<(string,int,int),Presentation>();
   var songs=new List<ImportResult>();var plans=new List<NativePlan>();var ids=new HashSet<string>();
   // Bound the expanded result as well as the file. One long song can be repeated in hundreds of sets.
   int lines=0,characters=0,entries=0,totalSlides=0;var expanded=new Dictionary<Guid,int>();
   Presentation Materialize(string id,int shift,int capo){
    if(!originals.TryGetValue(id,out var source))throw Bad("A set points to a song missing from the library.");
    var key=source.Chart.Key;
    if(key==""&&(shift!=0||capo!=0))throw Bad($"Choose a written key for {source.Title} before changing key or capo.");
    int steps=(shift%12+12)%12;var variant=(id,steps,capo);
    if(variants.TryGetValue(variant,out var existing))return existing;
    if(songs.Count>=1000||(lines+=source.LineCount)>50_000||(characters+=source.Characters)>16_000_000)
     throw Bad("Too many song versions. Export a smaller set.");
    // Shift is relative to the stored key. Capo affects the guitarist's view only.
    var target=ChartMusic.Shape(key,-steps);
    var newIds=source.Chart.Sections.ToDictionary(s=>s.Id,_=>Guid.NewGuid());
    var parts=source.Chart.Sections.Select(s=>s with{Id=newIds[s.Id]}).ToArray();
    var order=source.Order.Select(g=>newIds[g]).ToArray();
    var song=SongCharts.Save(new(Guid.NewGuid(),source.Title,[],[],[],source.Meta,Tags:[SourceTag]),source.Chart with{Target=target,Capo=capo,Sections=parts});
    var sizes=song.Groups.ToDictionary(g=>g.Id,g=>g.CueIds.Length);int count=order.Sum(g=>sizes[g]);
    if(count==0||count>10_000)throw Bad($"Check the playing order of {source.Title}. It is empty or too large.");
    song=song with{Arrangements=[new(Guid.NewGuid(),"Stage Chart order",order)]};
    songs.Add(new(song,[]));variants.Add(variant,song);expanded.Add(song.Id,count);return song;
   }
   foreach(var item in List(root,"songs",500,true)){
    var id=Identity(item,ids,"song");var source=ReadSong(item);originals.Add(id,source);
    Materialize(id,source.Shift,source.Chart.Capo);
   }
   ids.Clear();
   foreach(var set in List(root,"sets",200)){
    Identity(set,ids,"set");var name=Text(set,"name",300,true).Trim();var date=Text(set,"date",10);
    if(date!=""&&!DateOnly.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw Bad($"Check the date of {name}.");
    var items=new List<NativePlanItem>();var itemIds=new HashSet<string>();
    foreach(var row in List(set,"items",1000)){
     Identity(row,itemIds,"set item");
     var song=Materialize(Text(row,"songId",160,true),Number(row,"shift",-12,12),Number(row,"capo",0,11));
     if(++entries>3000||(totalSlides+=expanded[song.Id])>50_000)throw Bad("Too many repeated slides. Export a smaller set.");
     items.Add(new(song.Title,Presentation:song.Id,Arrangement:song.Arrangements[0].Id,Note:Text(row,"note",2000,multiline:true)));
    }
    if(date!="")name=(name.Length>87?name[..87]:name)+" ("+date+")";
    plans.Add(new(name,items.ToArray(),ChartSet:true));
   }
   return new(songs.ToArray(),plans.ToArray(),[]);
  }catch(JsonException){throw Bad("The backup is damaged or too deeply nested.");}
   catch(InvalidOperationException){throw Bad("The backup contains an invalid value.");}
 }
 /// <summary>Reuse only an identical, previously imported version. Distinct IDs, slide actions,
 /// edits, local artwork or an ambiguous match all result in an independent copy.</summary>
 public static bool Identical(Presentation a,Presentation b){
  if(a.Title!=b.Title||a.Metadata!=b.Metadata||a.Tags is not [SourceTag]||b.Tags is not [SourceTag]||
     a.Chart is not {Parts:not null} one||b.Chart is not {Parts:not null} two||one with{Parts=null}!=two with{Parts=null}||
     a.Cues.Length!=b.Cues.Length||a.Groups.Length!=b.Groups.Length||a.Arrangements.Length!=1||b.Arrangements.Length!=1||
     a.Destination!=b.Destination||a.Transition!=b.Transition||one.Parts.Length!=two.Parts.Length)return false;
  for(int i=0;i<a.Cues.Length;i++){
   var x=a.Cues[i];var y=b.Cues[i];
   if(x.Actions.Length!=0||y.Actions.Length!=0||x with{Id=y.Id,Actions=y.Actions,Visual=y.Visual}!=y||
      x.Visual with{Elements=y.Visual.Elements}!=y.Visual||x.Visual.Elements is not [var l]||y.Visual.Elements is not [var r]||
      l with{Id=r.Id,Chords=r.Chords}!=r||!(l.Chords??[]).SequenceEqual(r.Chords??[]))return false;
  }
  var groups=a.Groups.Zip(b.Groups).ToDictionary(x=>x.First.Id,x=>x.Second.Id);
  var cues=a.Cues.Zip(b.Cues).ToDictionary(x=>x.First.Id,x=>x.Second.Id);
  return a.Groups.Zip(b.Groups).All(x=>x.First.Name==x.Second.Name&&x.First.Color==x.Second.Color&&
      x.First.CueIds.Select(id=>cues.GetValueOrDefault(id)).SequenceEqual(x.Second.CueIds))&&
    one.Parts.Zip(two.Parts).All(x=>groups.GetValueOrDefault(x.First.Group)==x.Second.Group&&x.First.Lines.SequenceEqual(x.Second.Lines))&&
    a.Arrangements[0].GroupIds.Select(id=>groups.GetValueOrDefault(id)).SequenceEqual(b.Arrangements[0].GroupIds);
 }
 /// <summary>One local Studio backup. Entry notes are private and only exported on explicit request.
 /// Slide actions, media, hidden objects, operator notes and unplayed sections are never included.</summary>
 public static byte[] Write(string name,IEnumerable<(Presentation Song,Guid[] Order,string Note)> entries,bool includeNotes=false){
  var saved=new Dictionary<(Guid,string),string>();var songs=new List<object>();var items=new List<object>();
  long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();static string id()=>Guid.NewGuid().ToString("N");
  var date="";var dated=Regex.Match(name,@"^(.+) \((\d{4}-\d{2}-\d{2})\)$");
  if(dated.Success&&DateOnly.TryParseExact(dated.Groups[2].Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)){
   name=dated.Groups[1].Value;date=dated.Groups[2].Value;
  }
  if(string.IsNullOrWhiteSpace(name)||name.Length>300)throw Bad("Choose a shorter set name.");
  int rows=0,characters=0;
  foreach(var (song,order,note) in entries){
   if(items.Count>=1000||order.Length is <1 or >500)throw Bad("Choose a smaller set with at least one played section per song.");
   var doc=SongCharts.Open(song);
   int shift=0;
   if(doc.Target!=""&&doc.Key!=""){
    shift=Enumerable.Range(0,12).First(k=>ChartMusic.SameKey(ChartMusic.Shape(doc.Key,-k),doc.Target));
    if(shift>6)shift-=12;
   }
   var key=(song.Id,string.Join(",",order));
   if(!saved.TryGetValue(key,out var songId)){
    if(songs.Count>=500)throw Bad("Choose a set with no more than 500 songs.");
    saved.Add(key,songId=id());var meta=song.Metadata??new SongMetadata();
    var used=order.ToHashSet();var sections=new List<object>();var names=new Dictionary<Guid,string>();int count=0;
    foreach(var section in doc.Sections.Where(x=>used.Contains(x.Id))){
     var lines=new List<object>();
     foreach(var raw in section.Lines){
      var line=ChartMusic.Parse(raw);if(line.Empty)continue;
      if(++rows>50_000||(characters+=raw.Length)>16_000_000)throw Bad("Choose a smaller set.");
      var chords=line.Tokens.Select((t,n)=>new{at=line.Band?n:t.At==0&&t.Loose?-1:t.At,name=t.Label}).ToArray();
      lines.Add(new{id=id(),words=line.Text,chords});count++;
     }
     var partId=id();names.Add(section.Id,partId);sections.Add(new{id=partId,name=section.Name,lines});
    }
    if(count==0||names.Count!=used.Count)throw Bad($"Check the lyrics and sections in {song.Title}. A set cannot include an empty song.");
    var settings=new{shift,capo=doc.Capo,numbers=doc.PreferNumbers,linesPerSlide=doc.Lines,splitLongLines=doc.SplitLongLines};
    songs.Add(new{id=songId,title=song.Title,artist=meta.Artist,writers=meta.Author,key=doc.Key,tempo=doc.Tempo,time=doc.Meter,ccli=meta.Ccli,
      copyright=string.Join(" | ",new[]{meta.Copyright,meta.Publisher}.Where(v=>v!="")),sections,
      order=order.Select(g=>names[g]).ToArray(),settings,addedAt=now,editedAt=now});
   }
   items.Add(new{id=id(),songId,shift,capo=doc.Capo,note=includeNotes?note??"":"",});
  }
  if(items.Count==0)throw Bad("Choose a song or service to save.");
  var file=JsonSerializer.SerializeToUtf8Bytes(new{app="stage-chart",version=1,songs,sets=new[]{new{id=id(),name,date,items,editedAt=now}}});
  if(file.Length>MaxBytes)throw Bad("Choose a set smaller than 32 MB.");
  return file;
 }
}
