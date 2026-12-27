namespace Studio.Core;
/// <summary>One visible line of a service plan: a section header, an entry with slides, or a placeholder still to fill. Exactly one is set.</summary>
public sealed record PlanLine(PlaylistSection? Header,Entry? Entry,PlaylistPlaceholder? Slot=null){public Guid Id=>Header?.Id??Entry?.Id??Slot!.Id;}
public sealed record PlannedStart(Guid Entry,int OffsetSeconds,int PlannedSeconds,TimeOnly? At);
// Pure edits for service preparation. Headers are annotations on the playlist: they own no
// cue, so they can never be taken. Every edit keeps entry IDs, arrangement IDs and the order
// of untouched entries, which is what timeline, calendar and shortcut pointers resolve against.
public static class ServicePlanner{
 public static readonly string[] Palette=["#4F8FBF","#B0628F","#C98B3C","#4B9E86","#8478C4","#B5614F","#5F7185"];
 public static readonly string[] SundaySections=["Welcome","Worship","Sermon","Response","Closing"];
 static void Editable(Playlist p){if(!string.IsNullOrWhiteSpace(p.SmartQuery))throw new InvalidOperationException("Freeze this smart playlist before editing it.");}
 // Tolerant by design: an entry without a section, or one left behind an earlier header by an
 // older editor, belongs to the header above it. No entry is ever hidden or dropped.
 public static PlanLine[] Lines(Playlist p){
  var sections=p.Sections??[];var order=sections.Select((s,i)=>(s.Id,i)).ToDictionary(x=>x.Id,x=>x.i);
  var result=new List<PlanLine>(p.Entries.Length+sections.Length);int current=-1;
  foreach(var e in p.Entries){
   if(e.Section is Guid id&&order.TryGetValue(id,out int at))while(current<at)result.Add(new(sections[++current],null));
   result.Add(new(null,e));
  }
  while(current<sections.Length-1)result.Add(new(sections[++current],null));
  // A placeholder whose neighbour is gone moves to the end, so it is never lost.
  var placed=new Dictionary<Guid,int>();foreach(var slot in p.Placeholders??[]){
   var key=slot.After??Guid.Empty;int at=slot.After==null?0:result.FindIndex(l=>l.Id==key)+1;if(slot.After!=null&&at==0){result.Add(new(null,null,slot));continue;}
   int before=placed.GetValueOrDefault(key);result.Insert(at+before,new(null,null,slot));placed[key]=before+1;
  }
  return result.ToArray();
 }
 public static Playlist FromLines(Playlist p,IEnumerable<PlanLine> lines){
  Guid? section=null,previous=null;var entries=new List<Entry>();var sections=new List<PlaylistSection>();var slots=new List<PlaylistPlaceholder>();
  foreach(var line in lines){
   if(line.Slot is PlaylistPlaceholder slot){slots.Add(slot with{After=previous});continue;}previous=line.Id;
   if(line.Header is PlaylistSection h){sections.Add(h);section=h.Id;}
   else{var e=line.Entry!;entries.Add(e.Section==section?e:e with{Section=section});}
  }
  return p with{Entries=entries.ToArray(),Sections=sections.Count==0?null:sections.ToArray(),Placeholders=slots.Count==0?null:slots.ToArray()};
 }
 // Choosing a header for a move or copy means the header with everything under it.
 static HashSet<Guid> Expand(PlanLine[] lines,IEnumerable<Guid> ids){
  var chosen=ids.ToHashSet();if(chosen.Any(id=>lines.All(l=>l.Id!=id)))throw new InvalidDataException("A selected plan item no longer exists.");
  bool inside=false;foreach(var l in lines){if(l.Header!=null)inside=chosen.Contains(l.Id);else if(inside)chosen.Add(l.Id);}
  return chosen;
 }
 public static Playlist Move(Playlist p,IEnumerable<Guid> ids,int line){
  Editable(p);var lines=Lines(p);var chosen=Expand(lines,ids);line=Math.Clamp(line,0,lines.Length);
  var rest=lines.Where(l=>!chosen.Contains(l.Id)).ToList();int at=lines.Take(line).Count(l=>!chosen.Contains(l.Id));
  rest.InsertRange(at,lines.Where(l=>chosen.Contains(l.Id)));return FromLines(p,rest);
 }
 /// <summary>Moves the selection one visible line up or down, keeping its internal order.</summary>
 public static Playlist Nudge(Playlist p,IEnumerable<Guid> ids,int direction){
  var lines=Lines(p);var chosen=Expand(lines,ids);if(chosen.Count==0)return p;
  int first=Array.FindIndex(lines,l=>chosen.Contains(l.Id)),last=Array.FindLastIndex(lines,l=>chosen.Contains(l.Id));
  if(direction<0&&first==0||direction>0&&last==lines.Length-1)return p;
  // A whole section steps over whole neighbouring sections, never into the middle of one.
  if(lines[first].Header!=null){
   if(direction<0){int prev=Array.FindLastIndex(lines,first-1,l=>l.Header!=null);return Move(p,chosen,Math.Max(0,prev));}
   int next=Array.FindIndex(lines,last+1,l=>l.Header!=null);int after=next<0?-1:Array.FindIndex(lines,next+1,l=>l.Header!=null);return next<0?p:Move(p,chosen,after<0?lines.Length:after);
  }
  return Move(p,chosen,direction<0?first-1:last+2);
 }
 public static (Playlist Playlist,Guid[] Created) Duplicate(Playlist p,IEnumerable<Guid> ids){
  Editable(p);var lines=Lines(p);var chosen=Expand(lines,ids);if(chosen.Count==0)return (p,[]);
  var copies=lines.Where(l=>chosen.Contains(l.Id)).Select(l=>l.Header!=null?new PlanLine(l.Header with{Id=Guid.NewGuid(),Name=l.Header.Name+" copy"},null):l.Slot!=null?new PlanLine(null,null,l.Slot with{Id=Guid.NewGuid()}):new PlanLine(null,l.Entry! with{Id=Guid.NewGuid()})).ToArray();
  int after=Array.FindLastIndex(lines,l=>chosen.Contains(l.Id))+1;
  return (FromLines(p,[..lines[..after],..copies,..lines[after..]]),copies.Select(c=>c.Id).ToArray());
 }
 // Removing a header keeps its entries; they join the section above.
 public static Playlist Remove(Playlist p,IEnumerable<Guid> ids){Editable(p);var chosen=ids.ToHashSet();return FromLines(p,Lines(p).Where(l=>!chosen.Contains(l.Id)));}
 public static Playlist Insert(Playlist p,IEnumerable<Presentation> items,int line){
  Editable(p);var lines=Lines(p).ToList();
  lines.InsertRange(Math.Clamp(line,0,lines.Count),items.Select(x=>new PlanLine(null,new Entry(Guid.NewGuid(),x.Id,x.Arrangements.FirstOrDefault()?.Id))));return FromLines(p,lines);
 }
 public static Playlist AddSection(Playlist p,string name,int line,string? color=null){
  Editable(p);var lines=Lines(p).ToList();var section=new PlaylistSection(Guid.NewGuid(),name.Trim(),color??Palette[(p.Sections?.Length??0)%Palette.Length]);
  if(!section.Valid)throw new InvalidDataException("Give the section a name of 1-100 characters.");
  lines.Insert(Math.Clamp(line,0,lines.Count),new(section,null));return FromLines(p,lines);
 }
 public static Playlist AddPlaceholder(Playlist p,string name,int line){
  Editable(p);var slot=new PlaylistPlaceholder(Guid.NewGuid(),(name??"").Trim());if(!slot.Valid)throw new InvalidDataException("Give the placeholder a name of 1-100 characters.");
  var lines=Lines(p).ToList();lines.Insert(Math.Clamp(line,0,lines.Count),new(null,null,slot));return FromLines(p,lines);
 }
 public static Playlist RenamePlaceholder(Playlist p,Guid id,string name){
  var next=p with{Placeholders=(p.Placeholders??[]).Select(s=>s.Id==id?s with{Name=(name??"").Trim()}:s).ToArray()};if(next.Placeholders!.Any(s=>!s.Valid))throw new InvalidDataException("Give the placeholder a name of 1-100 characters.");return next;
 }
 /// <summary>Puts a presentation where a placeholder was. The placeholder is gone afterwards.</summary>
 public static Playlist FillPlaceholder(Playlist p,Guid id,Presentation song){
  Editable(p);var lines=Lines(p);if(lines.All(l=>l.Slot?.Id!=id))throw new InvalidDataException("That placeholder no longer exists.");
  return FromLines(p,lines.Select(l=>l.Slot?.Id==id?new PlanLine(null,new Entry(Guid.NewGuid(),song.Id,song.Arrangements.FirstOrDefault()?.Id)):l));
 }
 // Copies get new IDs, so each placeholder has to follow the copy of the line it sat after.
 internal static PlaylistPlaceholder[]? CopySlots(PlaylistPlaceholder[]? slots,Func<Guid,Guid?> copyOf)=>slots?.Select(s=>s with{Id=Guid.NewGuid(),After=s.After is Guid a?copyOf(a)??a:null}).ToArray();
 // ---- Folders ---- A folder is only a path on the playlist, such as "2026/December". It exists while a playlist is in it.
 public static string CleanFolder(string? path){var parts=(path??"").Split('/','\\').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();var text=string.Join("/",parts);if(text.Length>200||parts.Length>6)throw new InvalidDataException("Use a shorter folder name.");return text;}
 public static Workspace SetFolder(Workspace d,Guid playlist,string folder){var clean=CleanFolder(folder);return d with{Playlists=d.Playlists.Select(p=>p.Id==playlist?p with{Folder=clean}:p).ToArray()};}
 public static string[] Folders(Workspace d)=>d.Playlists.SelectMany(p=>{var parts=(p.Folder??"").Split('/');return parts[0]==""?[]:Enumerable.Range(1,parts.Length).Select(n=>string.Join("/",parts[..n]));}).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
 static bool Inside(string? folder,string parent)=>string.Equals(folder,parent,StringComparison.OrdinalIgnoreCase)||(folder??"").StartsWith(parent+"/",StringComparison.OrdinalIgnoreCase);
 /// <summary>Renames a folder and everything under it. A blank new name moves its playlists up to where the folder was.</summary>
 public static Workspace RenameFolder(Workspace d,string folder,string name){
  int cut=folder.LastIndexOf('/');var parent=cut<0?"":folder[..cut];var target=CleanFolder(parent+"/"+name);
  return d with{Playlists=d.Playlists.Select(p=>Inside(p.Folder,folder)?p with{Folder=CleanFolder(target+p.Folder[folder.Length..])}:p).ToArray()};
 }
 public static Playlist EditSection(Playlist p,Guid id,Func<PlaylistSection,PlaylistSection> edit)=>p with{Sections=(p.Sections??[]).Select(s=>s.Id==id?edit(s):s).ToArray()};
 public static Playlist EditEntries(Playlist p,IEnumerable<Guid> ids,Func<Entry,Entry> edit){var set=ids.ToHashSet();return p with{Entries=p.Entries.Select(e=>set.Contains(e.Id)?edit(e) with{Id=e.Id}:e).ToArray()};}
 /// <summary>A new, independent playlist: fresh playlist, section and entry IDs, same songs and arrangements.</summary>
 public static Playlist Instantiate(Workspace d,Playlist source,string name,bool template=false){
  if(string.IsNullOrWhiteSpace(name))throw new InvalidDataException("Name the new service.");
  var sections=(source.Sections??[]).ToDictionary(s=>s.Id,s=>s with{Id=Guid.NewGuid()});
  var before=Rundown.ResolveEntries(d,source);var entries=before.Select(e=>e with{Id=Guid.NewGuid(),Section=e.Section is Guid s&&sections.TryGetValue(s,out var n)?n.Id:null}).ToArray();var ids=before.Zip(entries).ToDictionary(x=>x.First.Id,x=>x.Second.Id);
  return source with{Id=Guid.NewGuid(),Name=name.Trim(),Entries=entries,SmartQuery=null,Template=template,Sections=source.Sections?.Select(s=>sections[s.Id]).ToArray(),Placeholders=CopySlots(source.Placeholders,id=>ids.TryGetValue(id,out var e)?e:sections.TryGetValue(id,out var s)?s.Id:null)};
 }
 public static Playlist SundayTemplate(string name="Sunday template")=>new(Guid.NewGuid(),name,[],Template:true,Sections:SundaySections.Select((s,i)=>new PlaylistSection(Guid.NewGuid(),s,Palette[i])).ToArray(),StartsAt:"10:00");
 public static string UniqueName(Workspace d,string name){var used=d.Playlists.Select(p=>p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);if(!used.Contains(name))return name;for(int i=2;;i++)if(!used.Contains(name+" "+i))return name+" "+i;}
 public static Workspace WithPlaylist(Workspace d,Playlist p)=>d with{Playlists=d.Playlists.Any(x=>x.Id==p.Id)?d.Playlists.Select(x=>x.Id==p.Id?p:x).ToArray():[..d.Playlists,p]};
 public static Workspace RemovePlaylist(Workspace d,Guid id){
  if(d.Playlists.Length<=1)throw new InvalidOperationException("A workspace needs at least one playlist.");
  var uses=(d.Timelines??[]).Where(t=>t.Playlist==id).Select(t=>"timeline "+t.Name).Concat((d.Calendar??[]).Where(c=>c.Playlist==id).Select(c=>"calendar item "+c.Name)).ToArray();
  if(uses.Length>0)throw new InvalidOperationException("Remove what depends on this playlist first: "+string.Join(", ",uses.Take(4))+".");
  return d with{Playlists=d.Playlists.Where(p=>p.Id!=id).ToArray(),Shortcuts=(d.Shortcuts??[]).Where(s=>s.PlaylistId!=id).ToArray()};
 }
 public static Guid[] Sequence(Presentation p,Entry e)=>e.ArrangementId is Guid id?p.Arrangements.Single(a=>a.Id==id).GroupIds:p.Groups.Select(g=>g.Id).ToArray();
 // Order changes made for one service must not change the same song in another service, so a
 // shared arrangement is copied. An arrangement already private to this entry is edited in place.
 public static Workspace SetSequence(Workspace d,Guid playlist,Guid entry,Guid[] order,bool inline=false){
  if(!inline&&order.Length==0)throw new InvalidDataException("A song needs at least one group in its order.");
  var pl=d.Playlists.Single(p=>p.Id==playlist);Editable(pl);var e=pl.Entries.Single(x=>x.Id==entry);var p=d.Library.Single(x=>x.Id==e.PresentationId);
  if(order.Any(id=>p.Groups.All(g=>g.Id!=id)))throw new InvalidDataException("Unknown slide group in song order.");
  if(Sequence(p,e).SequenceEqual(order))return d;
  Guid target;Presentation changed=p;var label=pl.Name+" order";
  var current=p.Arrangements.FirstOrDefault(a=>a.Id==e.ArrangementId);bool owned=current!=null&&(inline||current.Name.StartsWith(label,StringComparison.Ordinal))&&d.Playlists.SelectMany(x=>x.Entries).Count(x=>x.ArrangementId==current.Id)==1;
  if(!inline&&!owned&&p.Arrangements.FirstOrDefault(a=>a.GroupIds.SequenceEqual(order)) is Arrangement same)target=same.Id;
  else if(owned){target=current!.Id;changed=p with{Arrangements=p.Arrangements.Select(a=>a.Id==target?a with{GroupIds=order}:a).ToArray()};}
  else{int n=1;string name=label;while(p.Arrangements.Any(a=>a.Name==name))name=label+" "+ ++n;target=Guid.NewGuid();changed=p with{Arrangements=[..p.Arrangements,new(target,name,order)]};}
  return WithPlaylist(d with{Library=d.Library.Select(x=>x.Id==p.Id?changed:x).ToArray()},EditEntries(pl,[entry],x=>x with{ArrangementId=target}));
 }
 public static Workspace RepeatGroup(Workspace d,Guid playlist,Guid entry,int position){
  var e=d.Playlists.Single(p=>p.Id==playlist).Entries.Single(x=>x.Id==entry);var order=Sequence(d.Library.Single(x=>x.Id==e.PresentationId),e).ToList();
  if(position<0||position>=order.Count)throw new InvalidDataException("Choose a group to repeat.");order.Insert(position+1,order[position]);return SetSequence(d,playlist,entry,order.ToArray());
 }
 // The slot keeps its place, section, note and length. Cue pointers into the old song fail
 // closed when the draft is committed; they are never guessed onto the new one.
 public static Playlist Swap(Playlist p,Guid entry,Presentation replacement){Editable(p);return EditEntries(p,[entry],e=>e with{PresentationId=replacement.Id,ArrangementId=replacement.Arrangements.FirstOrDefault()?.Id});}
 public static PlannedStart[] Schedule(Playlist p){
  TimeOnly? start=TimeOnly.TryParseExact(p.StartsAt,"HH:mm",out var t)?t:null;int offset=0;
  return p.Entries.Select(e=>{var row=new PlannedStart(e.Id,offset,e.PlannedSeconds,start?.Add(TimeSpan.FromSeconds(offset)));offset+=e.PlannedSeconds;return row;}).ToArray();
 }
 public static string Length(int seconds)=>seconds<=0?"":seconds>=3600?$"{seconds/3600}:{seconds/60%60:00}:{seconds%60:00}":$"{seconds/60}:{seconds%60:00}";
 // "5" is minutes, "5:30" is minutes and seconds, "1:05:00" is hours.
 public static int ParseLength(string? text){
  text=(text??"").Trim();if(text.Length==0)return 0;var parts=text.Split(':');
  if(parts.Length>3||parts.Any(x=>!int.TryParse(x,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out _)))throw new InvalidDataException("Enter a length such as 5, 5:30 or 1:05:00.");
  var n=parts.Select(int.Parse).ToArray();long total=n.Length==1?n[0]*60L:n.Length==2?n[0]*60L+n[1]:n[0]*3600L+n[1]*60L+n[2];
  if(n.Length>1&&n[1..].Any(x=>x>59)||total>86400)throw new InvalidDataException("Enter a length such as 5, 5:30 or 1:05:00.");return (int)total;
 }
}
