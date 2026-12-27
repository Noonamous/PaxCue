using System.Text;
namespace Studio.Core;
public enum DuplicateKind{SameSong,SameTitle,DifferentSongs}
public sealed record DuplicateGroup(DuplicateKind Kind,string Label,Guid[] Ids){public bool CanMerge=>Kind!=DuplicateKind.DifferentSongs;}
public sealed record LibraryEdit(string? Artist=null,string? Author=null,string? Publisher=null,string? Copyright=null,string? Key=null,string? CreditPolicy=null,string[]? AddTags=null,string[]? RemoveTags=null,Guid? AddCollection=null,Guid? RemoveCollection=null);
public sealed record SongMerge(Workspace Workspace,int Entries,int AddedArrangements,int AutomationToRepair);
public static class LibraryMaintenance{
 public static string TitleKey(string title){var b=new StringBuilder();foreach(var c in title.Normalize(NormalizationForm.FormKD))if(char.IsLetterOrDigit(c))b.Append(char.ToLowerInvariant(c));return b.Length==0?title.Trim().ToLowerInvariant():b.ToString();}
 static string Ccli(Presentation p)=>(p.Metadata?.Ccli??"").Trim();
 // A shared CCLI number is the same song. A shared title is only a hint, and two titles with
 // different CCLI numbers are reported as different songs so nobody merges them by accident.
 public static DuplicateGroup[] Duplicates(Workspace d){
  var result=new List<DuplicateGroup>();
  foreach(var g in d.Library.Where(p=>Ccli(p)!="").GroupBy(Ccli,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))result.Add(new(DuplicateKind.SameSong,"CCLI "+g.Key+"  ·  "+g.First().Title,g.Select(p=>p.Id).ToArray()));
  var paired=result.Select(r=>r.Ids.ToHashSet()).ToArray();
  foreach(var g in d.Library.GroupBy(p=>TitleKey(p.Title)).Where(g=>g.Count()>1)){
   var ids=g.Select(p=>p.Id).ToArray();if(paired.Any(s=>ids.All(s.Contains)))continue;
   bool conflict=g.Select(Ccli).Where(c=>c!="").Distinct(StringComparer.OrdinalIgnoreCase).Count()>1;result.Add(new(conflict?DuplicateKind.DifferentSongs:DuplicateKind.SameTitle,g.First().Title,ids));
  }
  return result.OrderBy(r=>r.Kind).ThenBy(r=>r.Label,StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 public static Workspace Edit(Workspace d,IEnumerable<Guid> ids,LibraryEdit edit){
  var chosen=ids.ToHashSet();if(chosen.Count==0)throw new InvalidOperationException("Select at least one presentation.");
  if(chosen.Any(id=>d.Library.All(p=>p.Id!=id)))throw new InvalidDataException("A selected presentation no longer exists.");
  Presentation change(Presentation p){
   var m=p.Metadata??new();
   var next=m with{Artist=edit.Artist??m.Artist,Author=edit.Author??m.Author,Publisher=edit.Publisher??m.Publisher,Copyright=edit.Copyright??m.Copyright,Key=edit.Key??m.Key,CreditPolicy=edit.CreditPolicy??m.CreditPolicy};
   var remove=(edit.RemoveTags??[]).ToHashSet(StringComparer.OrdinalIgnoreCase);var tags=(p.Tags??[]).Where(t=>!remove.Contains(t)).Concat(edit.AddTags??[]).Select(t=>t.Trim()).Where(t=>t.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   return p with{Metadata=next==new SongMetadata()&&p.Metadata==null?null:next,Tags=tags.Length==0?null:tags};
  }
  var collections=d.LibraryCollections??[];
  foreach(var id in new[]{edit.AddCollection,edit.RemoveCollection})if(id is Guid c&&collections.All(x=>x.Id!=c))throw new InvalidDataException("Library not found");
  var result=d with{Library=d.Library.Select(p=>chosen.Contains(p.Id)?change(p):p).ToArray(),LibraryCollections=d.LibraryCollections==null?null:collections.Select(c=>c.Id==edit.AddCollection?c with{Presentations=c.Presentations.Concat(d.Library.Where(p=>chosen.Contains(p.Id)).Select(p=>p.Id)).Distinct().ToArray()}:c.Id==edit.RemoveCollection?c with{Presentations=c.Presentations.Where(x=>!chosen.Contains(x)).ToArray()}:c).ToArray()};
  result.Validate();return result;
 }
 public static string[] UsedIn(Workspace d,Guid presentation)=>d.Playlists.Where(p=>p.Entries.Any(e=>e.PresentationId==presentation)).Select(p=>p.Name).ToArray();
 public static Workspace RemoveUnused(Workspace d,IEnumerable<Guid> ids){
  var chosen=ids.ToHashSet();foreach(var p in d.Library.Where(p=>chosen.Contains(p.Id)))if(UsedIn(d,p.Id) is {Length:>0} uses)throw new InvalidOperationException($"\"{p.Title}\" is used in {string.Join(", ",uses.Take(3))}. Remove it from those playlists first.");
  var result=d with{Library=d.Library.Where(p=>!chosen.Contains(p.Id)).ToArray(),LibraryCollections=d.LibraryCollections?.Select(c=>c with{Presentations=c.Presentations.Where(x=>!chosen.Contains(x)).ToArray()}).ToArray()};result.Validate();return result;
 }
 // Every playlist slot that used a removed copy plays the same named groups in the same order
 // afterwards. If the kept song cannot do that, the merge is refused rather than approximated.
 public static SongMerge Merge(Workspace d,Guid keep,IEnumerable<Guid> remove){
  var gone=remove.Where(x=>x!=keep).ToHashSet();var target=d.Library.FirstOrDefault(p=>p.Id==keep)??throw new InvalidDataException("Choose the song to keep.");
  var copies=d.Library.Where(p=>gone.Contains(p.Id)).ToArray();if(copies.Length==0||copies.Length!=gone.Count)throw new InvalidDataException("Choose at least one duplicate to merge.");
  foreach(var c in copies){
   if(Ccli(c)!=""&&Ccli(target)!=""&&!string.Equals(Ccli(c),Ccli(target),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException($"\"{c.Title}\" has a different CCLI number. These are different songs and were not merged.");
   if(!(Ccli(c)!=""&&string.Equals(Ccli(c),Ccli(target),StringComparison.OrdinalIgnoreCase))&&TitleKey(c.Title)!=TitleKey(target.Title))throw new InvalidOperationException($"\"{c.Title}\" and \"{target.Title}\" share neither a CCLI number nor a title.");
  }
  int moved=0,added=0;var merged=target;var arrangements=new Dictionary<(Guid,Guid?),Guid?>();
  Guid? arrangement(Presentation from,Guid? id){
   if(arrangements.TryGetValue((from.Id,id),out var known))return known;
   var byId=from.Groups.ToDictionary(g=>g.Id);var names=(id is Guid a?from.Arrangements.Single(x=>x.Id==a).GroupIds:from.Groups.Select(g=>g.Id)).Select(g=>byId[g].Name).ToArray();
   var order=names.Select(n=>{var hit=merged.Groups.Where(g=>string.Equals(g.Name,n,StringComparison.OrdinalIgnoreCase)).ToArray();if(hit.Length!=1)throw new InvalidOperationException($"\"{target.Title}\" has {(hit.Length==0?"no":"more than one")} \"{n}\" group, so a playlist using the other copy would change. Rename its groups to match, then merge.");return hit[0].Id;}).ToArray();
   Guid? result;if(order.SequenceEqual(merged.Groups.Select(g=>g.Id)))result=null;
   else if(merged.Arrangements.FirstOrDefault(x=>x.GroupIds.SequenceEqual(order)) is Arrangement same)result=same.Id;
   else{var label=from.Arrangements.FirstOrDefault(x=>x.Id==id)?.Name??"Merged order";var n=new Arrangement(Guid.NewGuid(),label,order);merged=merged with{Arrangements=[..merged.Arrangements,n]};result=n.Id;added++;}
   return arrangements[(from.Id,id)]=result;
  }
  var sources=copies.ToDictionary(c=>c.Id);var touched=new HashSet<Guid>();
  var playlists=d.Playlists.Select(p=>p with{Entries=p.Entries.Select(e=>{if(!sources.TryGetValue(e.PresentationId,out var from))return e;moved++;touched.Add(e.Id);return e with{PresentationId=keep,ArrangementId=arrangement(from,e.ArrangementId)};}).ToArray()}).ToArray();
  var tags=copies.SelectMany(c=>c.Tags??[]).Aggregate((merged.Tags??[]).ToList(),(l,t)=>{if(!l.Contains(t,StringComparer.OrdinalIgnoreCase))l.Add(t);return l;});
  if(Ccli(target)==""&&copies.Select(Ccli).FirstOrDefault(c=>c!="") is string number)merged=merged with{Metadata=(merged.Metadata??new()) with{Ccli=number}};
  merged=merged with{Tags=tags.Count==0?null:tags.Take(40).ToArray()};
  int pointers=(d.Timelines??[]).SelectMany(t=>t.Events).Count(e=>e.Take!=null&&touched.Contains(e.Take.EntryId))+(d.Calendar??[]).Count(c=>touched.Contains(c.Cue.EntryId))+(d.Shortcuts??[]).Count(s=>s.Target!=null&&touched.Contains(s.Target.EntryId));
  var result=d with{Library=d.Library.Where(p=>!gone.Contains(p.Id)).Select(p=>p.Id==keep?merged:p).ToArray(),Playlists=playlists,LibraryCollections=d.LibraryCollections?.Select(c=>c with{Presentations=c.Presentations.Select(x=>gone.Contains(x)?keep:x).Distinct().ToArray()}).ToArray()};
  result.Validate();return new(result,moved,added,pointers);
 }
}
