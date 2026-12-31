namespace Studio.Core;

// IDs refer to source groups. Slot numbers identify their individual visits during
// an edit. -1 is a new visit, even when it repeats a group next to itself.
public sealed record OrderShift(Guid Playlist,Guid Entry,int[] Forward,int[] Backward){
 public OrderShift Reverse()=>new(Playlist,Entry,Backward,Forward);
 public static OrderShift From(Guid playlist,Guid entry,Guid[] before,Guid[] after,int[]? origins=null){
  if(origins==null){
   var visits=Enumerable.Range(0,before.Length).GroupBy(i=>before[i]).ToDictionary(g=>g.Key,g=>new Queue<int>(g));
   origins=after.Select(id=>visits.TryGetValue(id,out var q)&&q.TryDequeue(out var n)?n:-1).ToArray();
  }
  if(origins.Length!=after.Length)throw new ArgumentException("Stale song order.");
  var forward=Enumerable.Repeat(-1,before.Length).ToArray();
  for(int i=0;i<after.Length;i++){
   int old=origins[i];if(old==-1)continue;
   if(old<0||old>=before.Length||before[old]!=after[i]||forward[old]!=-1)throw new ArgumentException("Invalid group position.");
   forward[old]=i;
  }
  return new(playlist,entry,forward,origins);
 }
 public CuePointer Map(CuePointer pointer){
  int at=pointer.GroupIndex;
  return at>=0&&at<Forward.Length&&Forward[at]>=0?pointer with{GroupIndex=Forward[at]}:pointer with{CueId=Guid.Empty};
 }
}

// Editing a service must never publish a snapshot. Resolve the location of the
// original take independently. A removed occurrence leaves a gap, not a fake live slide.
public sealed partial class Engine{
 sealed record Place(Occurrence? At,int Gap=-1);
 sealed class Pin(Occurrence taken){
  public readonly Occurrence Taken=taken;
  public Place Where=new(taken);
  readonly System.Runtime.CompilerServices.ConditionalWeakTable<Workspace,Place> visited=new();
  public void Follow(Workspace old,Workspace d,Guid pl,Occurrence[] previous,Occurrence[] next,OrderShift? shift){
   if(shift?.Entry!=Taken.Entry||shift.Playlist!=pl){
    if(Where.At is {} oldCue&&previous.Any(o=>Same(o,oldCue))){
     var ptr=DraftChange.RemapOccurrence(previous,next,CuePointer.From(oldCue));
     if(next.FirstOrDefault(ptr.Matches) is {} found)Where=new(found);
    }
    return;
   }
   visited.AddOrUpdate(old,Where);
   if(visited.TryGetValue(d,out var place)){Where=place;return;}
   if(Where.At is {} c){
    var p=shift.Map(CuePointer.From(c));
    var match=next.FirstOrDefault(o=>p.Matches(o)&&o.Group==c.Group&&o.Presentation==c.Presentation);
    Where=match!=null?new(match):new(null,Math.Min(c.GroupIndex,shift.Backward.Length));
   }else{
    int slot=Where.Gap;
    // The first surviving successor stays next through further edits.
    while(slot<shift.Forward.Length&&shift.Forward[slot]<0)slot++;
    Where=new(null,slot<shift.Forward.Length?shift.Forward[slot]:Math.Min(Where.Gap,shift.Backward.Length));
   }
   visited.AddOrUpdate(d,Where);
  }
 }
 Pin? mainPin,noticePin,cursorPin;
 int cut=-1;
 // Coming back after an interruption. Nothing is live, but Next knows where to start.
 CuePointer? resume;
 public bool BetweenGroups=>cut>=0&&resume==null;
 /// <summary>Places Next on this cue without showing it. False when something is already live or the cue is gone.</summary>
 public bool ResumeAt(CuePointer place){
  if(State.TakeSerial>0||State.Current!=null||cursor>=0)return false;int at=Array.FindIndex(list,place.Matches);if(at<0)return false;
  resume=place;cut=at;nextForCursor=-2;return true;
 }
 public int ResumeIndex=>resume!=null?cut:-1;
 public Occurrence? Located(Occurrence? live){
  if(live==null)return null;
  if(ReferenceEquals(mainPin?.Taken,live))return mainPin!.Where.At;
  if(ReferenceEquals(noticePin?.Taken,live))return noticePin!.Where.At;
  return live;
 }
 void SetTaken(Occurrence c,bool notice){
  cut=-1;resume=null;cursorPin=new Pin(c);if(notice)noticePin=cursorPin;else mainPin=cursorPin;
 }
 public void LoadDraft(Workspace d,Guid pl)=>LoadDraft(d,pl,null);
 public void LoadDraft(Workspace d,Guid pl,OrderShift? shift){
  d.Validate();var service=d.Playlists.Single(p=>p.Id==pl);var next=Rundown.Expand(d,service);
  mainPin?.Follow(draft,d,pl,list,next,shift);noticePin?.Follow(draft,d,pl,list,next,shift);
  bool exact=cursorPin!=null&&shift?.Entry==cursorPin.Taken.Entry&&shift.Playlist==pl;
  var pointer=exact?cursorPin!.Where.At is {} matched?CuePointer.From(matched):null:
    lastTaken is Occurrence c?DraftChange.RemapOccurrence(list,next,CuePointer.From(c)):null;
  if(resume!=null){var moved=shift!=null&&shift.Playlist==pl&&shift.Entry==resume.EntryId?shift.Map(resume):DraftChange.RemapOccurrence(list,next,resume);if(moved.CueId!=Guid.Empty)resume=moved;}
  draft=d;list=next;cut=-1;cursor=pointer==null?-1:Array.FindIndex(next,pointer.Matches);
  if(cursorPin?.Where is {At:null,Gap:>=0} gap&&service.Entries.Any(e=>e.Id==cursorPin.Taken.Entry)){
   var id=cursorPin.Taken.Entry;
   var later=service.Entries.SkipWhile(e=>e.Id!=id).Skip(1).Select(e=>e.Id).ToHashSet();
   cut=Array.FindIndex(next,o=>o.Entry==id&&o.GroupIndex>=gap.Gap||later.Contains(o.Entry));
   if(cut<0)cut=next.Length;
   cursor=-1;lastTaken=null;
  }else if(cursor>=0)lastTaken=next[cursor];
  // Looking at another service in between does not lose the place.
  if(resume!=null&&cursor<0)cut=Array.FindIndex(next,resume.Matches);
 }
}
