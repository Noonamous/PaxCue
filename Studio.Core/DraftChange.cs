namespace Studio.Core;
public static class DraftChange{
 // A persisted automation pointer is position plus identity. Reordering must not
 // accidentally retarget a repeated chorus. Preserve only unambiguous occurrences.
 public static CuePointer RemapOccurrence(Occurrence[] oldSeq,Occurrence[] newSeq,CuePointer pointer){
  if(pointer.CueId==Guid.Empty)return pointer;
  var before=oldSeq.FirstOrDefault(pointer.Matches);if(before==null)return pointer;CuePointer invalid=pointer with{CueId=Guid.Empty};
  var oldGroup=oldSeq.Where(x=>x.Entry==before.Entry&&x.Group==before.Group).Select(x=>x.GroupIndex).Distinct().Order().ToArray();
  var newGroup=newSeq.Where(x=>x.Entry==before.Entry&&x.Group==before.Group).Select(x=>x.GroupIndex).Distinct().Order().ToArray();
  // If an occurrence of a repeated group was inserted or deleted, ordinal identity
  // is ambiguous; fail closed instead of guessing which occurrence is intended.
  if(oldGroup.Length!=newGroup.Length||oldGroup.Length==0)return invalid;
  int ordinal=Array.IndexOf(oldGroup,before.GroupIndex);if(ordinal<0)return invalid;
  var a=oldSeq.Where(x=>x.Entry==before.Entry&&x.GroupIndex==before.GroupIndex&&x.CueId==before.CueId).OrderBy(x=>x.CueIndex).ToArray();
  var b=newSeq.Where(x=>x.Entry==before.Entry&&x.GroupIndex==newGroup[ordinal]&&x.CueId==before.CueId).OrderBy(x=>x.CueIndex).ToArray();
  if(a.Length!=b.Length||a.Length==0)return invalid;int cueOrdinal=Array.FindIndex(a,pointer.Matches);return cueOrdinal<0?invalid:CuePointer.From(b[cueOrdinal]);
 }
 public static Workspace RemapPointers(Workspace old,Workspace next,OrderShift? shift=null){
  // Validate new document first: invalid source references must not be rewritten.
  next.Validate();
  // Reuse the validated draft when no stored pointer moves. Creating a second
  // workspace here would trigger another full library walk on every slide edit.
  if(next.Timelines is not {Length:>0}&&next.Calendar is not {Length:>0}&&next.Shortcuts is not {Length:>0})return next;
  bool changed=false;
  var oldSeqs=new Dictionary<Guid,Occurrence[]>();var newSeqs=new Dictionary<Guid,Occurrence[]>();
  Occurrence[] seq(Workspace w,Dictionary<Guid,Occurrence[]> cache,Guid id){if(cache.TryGetValue(id,out var found))return found;var pl=w.Playlists.FirstOrDefault(p=>p.Id==id);return cache[id]=pl==null?[]:Rundown.Expand(w,pl);}
  CuePointer remap(Guid id,CuePointer ptr){
   var mapped=shift!=null&&shift.Playlist==id&&shift.Entry==ptr.EntryId?shift.Map(ptr):RemapOccurrence(seq(old,oldSeqs,id),seq(next,newSeqs,id),ptr);
   changed|=mapped!=ptr;return mapped;
  }
  var timelines=(next.Timelines??[]).Select(t=>{
   var prior=(old.Timelines??[]).FirstOrDefault(x=>x.Id==t.Id&&x.Playlist==t.Playlist);
   if(prior==null)return t;
   return t with{Events=t.Events.Select(e=>e.Take is CuePointer ptr&&prior.Events.Any(x=>x.Id==e.Id&&x.Take==ptr)?e with{Take=remap(t.Playlist,ptr)}:e).ToArray()};
  }).ToArray();
  var cal=(next.Calendar??[]).Select(c=>(old.Calendar??[]).Any(x=>x.Id==c.Id&&x.Playlist==c.Playlist&&x.Cue==c.Cue)?c with{Cue=remap(c.Playlist,c.Cue)}:c).ToArray();
  var shortcuts=(next.Shortcuts??[]).Select(s=>s.Command=="take"&&s.PlaylistId is Guid pl&&s.Target is CuePointer target&&(old.Shortcuts??[]).Any(x=>ShortcutRules.Canonical(x.Gesture)==ShortcutRules.Canonical(s.Gesture)&&x.PlaylistId==pl&&x.Target==target)?s with{Target=remap(pl,target)}:s).ToArray();
  return changed?next with{Timelines=timelines,Calendar=cal,Shortcuts=shortcuts}:next;
 }
 public static Presentation Duplicate(Presentation p,string title){
  var cues=p.Cues.ToDictionary(c=>c.Id,_=>Guid.NewGuid());var groups=p.Groups.ToDictionary(g=>g.Id,_=>Guid.NewGuid());
  Scene copy(Scene s)=>s with{Elements=ObjectGroups.Copy(s.Elements)};
  return p with{Id=Guid.NewGuid(),Title=title,Cues=p.Cues.Select(c=>c with{Id=cues[c.Id],Visual=copy(c.Visual),Actions=c.Actions.Select(a=>a.Scene==null?a:a with{Scene=copy(a.Scene)}).ToArray()}).ToArray(),
   Groups=p.Groups.Select(g=>g with{Id=groups[g.Id],CueIds=g.CueIds.Select(id=>cues[id]).ToArray()}).ToArray(),
   Arrangements=p.Arrangements.Select(a=>a with{Id=Guid.NewGuid(),GroupIds=a.GroupIds.Select(id=>groups[id]).ToArray()}).ToArray()};
 }
 public static Presentation DuplicateCue(Presentation p,Guid group,int index){
  var g=p.Groups.Single(x=>x.Id==group);if(index<0||index>=g.CueIds.Length)throw new InvalidDataException("Slide index not found");var original=p.Cues.Single(c=>c.Id==g.CueIds[index]);
  Scene copy(Scene s)=>s with{Elements=ObjectGroups.Copy(s.Elements)};var c=original with{Id=Guid.NewGuid(),Name=original.Name+" copy",Hotkey=null,Visual=copy(original.Visual),Actions=original.Actions.Select(a=>a.Scene==null?a:a with{Scene=copy(a.Scene)}).ToArray()};
  var ids=g.CueIds.ToList();ids.Insert(index+1,c.Id);return p with{Cues=[..p.Cues,c],Groups=p.Groups.Select(x=>x.Id==g.Id?x with{CueIds=ids.ToArray()}:x).ToArray()};
 }
 public static Presentation MoveCue(Presentation p,Guid group,int from,int to){
  var g=p.Groups.Single(x=>x.Id==group);if(from<0||to<0||from>=g.CueIds.Length||to>=g.CueIds.Length)return p;var ids=g.CueIds.ToList();var id=ids[from];ids.RemoveAt(from);ids.Insert(to,id);return p with{Groups=p.Groups.Select(x=>x.Id==g.Id?x with{CueIds=ids.ToArray()}:x).ToArray()};
 }
 public static Presentation RemoveCue(Presentation p,Guid id){
  if(p.Cues.Length<=1)throw new InvalidOperationException("A presentation needs at least one slide.");if(!p.Cues.Any(c=>c.Id==id))throw new InvalidDataException("Slide not found");
  return p with{Cues=p.Cues.Where(c=>c.Id!=id).ToArray(),Groups=p.Groups.Select(g=>g with{CueIds=g.CueIds.Where(x=>x!=id).ToArray()}).ToArray()};
 }
}
