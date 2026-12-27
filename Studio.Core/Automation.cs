namespace Studio.Core;
public sealed record CuePointer(Guid EntryId,int GroupIndex,int CueIndex,Guid CueId){
 public static CuePointer From(Occurrence x)=>new(x.Entry,x.GroupIndex,x.CueIndex,x.CueId);
 public bool Matches(Occurrence x)=>EntryId==x.Entry&&GroupIndex==x.GroupIndex&&CueIndex==x.CueIndex&&CueId==x.CueId;
}
public sealed record TimelineEvent(Guid Id,double At,CuePointer? Take,CueAction[] Actions,string Label);
public sealed record ShowTimeline(Guid Id,string Name,Guid Playlist,double Duration,bool Loop,TimelineEvent[] Events);
public sealed record ScheduledTake(Guid Id,string Name,DateTimeOffset When,Guid Playlist,CuePointer Cue);
public sealed record CompiledEvent(double At,int? TakeIndex,CueAction[] Actions,string Label);
public sealed record CompiledTimeline(string Name,double Duration,bool Loop,CompiledEvent[] Events);
public static class TimelineCompiler{
 public static CompiledTimeline Compile(Workspace d,ShowTimeline t){
  if(t.Duration<=0||t.Duration>86400||!double.IsFinite(t.Duration)||t.Events.Length>3000||t.Events.Select(x=>x.Id).Distinct().Count()!=t.Events.Length)throw new InvalidDataException("Invalid timeline length/event identities");
  var p=d.Playlists.FirstOrDefault(p=>p.Id==t.Playlist)??throw new InvalidDataException("Timeline playlist missing");
  var seq=Rundown.Expand(d,p);
  var events=t.Events.OrderBy(x=>x.At).Select(e=>{
   if(e.At<0||e.At>t.Duration||!double.IsFinite(e.At))throw new InvalidDataException("Timeline marker outside duration");
   int? i=e.Take==null?null:Array.FindIndex(seq,e.Take.Matches);
   if(i is <0)throw new InvalidDataException("Timeline cue no longer resolves; repair before running");
   if(i==null&&e.Actions.Length==0)throw new InvalidDataException("Empty timeline event");
   foreach(var a in e.Actions)d.ValidateAction(a);
   return new CompiledEvent(e.At,i,e.Actions,e.Label);
  }).ToArray();
  return new(t.Name,t.Duration,t.Loop,events);
 }
}
public enum RunPhase{Stopped,Running,Paused,Completed,Interrupted}
public sealed class TimelineRunner{
 readonly Func<double> clock;readonly Action<CompiledEvent> fire;
 CompiledTimeline? timeline;double offset,started,lastPoll;int next;
 public RunPhase Phase{get;private set;}=RunPhase.Stopped;
 public string Title=>timeline?.Name??"No timeline";
 public double Duration=>timeline?.Duration??0; public IReadOnlyList<CompiledEvent> Markers=>timeline?.Events??Array.Empty<CompiledEvent>();
 public double Position=>timeline==null?0:Math.Clamp(Phase==RunPhase.Running?offset+Math.Max(0,clock()-started):offset,0,timeline.Duration);
 public TimelineRunner(Func<double> clock,Action<CompiledEvent> fire){this.clock=clock;this.fire=fire;}
 public void Start(CompiledTimeline sequence){
  if(sequence.Events.Length==0)throw new InvalidOperationException("Timeline has no markers");
  timeline=sequence;offset=0;next=0;started=lastPoll=clock();Phase=RunPhase.Running;Tick();
 }
 public void Pause(){if(Phase==RunPhase.Running){offset=Position;Phase=RunPhase.Paused;}}
 public void Resume(){if(Phase is RunPhase.Paused or RunPhase.Interrupted){started=lastPoll=clock();Phase=RunPhase.Running;}}
 public void Stop(){timeline=null;offset=0;next=0;Phase=RunPhase.Stopped;}
 // Scrubbing is navigation only: never fires earlier events, and never starts a paused timeline.
 public void Seek(double position){
  if(timeline==null)return;if(Phase==RunPhase.Running)Pause();
  offset=Math.Clamp(position,0,timeline.Duration);next=Array.FindIndex(timeline.Events,x=>x.At>=offset);
  if(next<0)next=timeline.Events.Length;
  Phase=RunPhase.Paused;
 }
 public void FollowExternal(double seconds){
  if(timeline==null||Phase!=RunPhase.Running||!double.IsFinite(seconds))return;
  var p=Math.Clamp(seconds,0,timeline.Duration);
  // External discontinuities are not permission to fire a backlog.
  if(p<offset-.02||p-offset>.5){offset=p;started=clock();while(next<timeline.Events.Length&&timeline.Events[next].At<p)next++;Phase=RunPhase.Interrupted;return;}
  try{while(next<timeline.Events.Length&&timeline.Events[next].At<=p){fire(timeline.Events[next]);next++;}offset=p;started=lastPoll=clock();if(p>=timeline.Duration)Phase=RunPhase.Completed;}
  catch{offset=p;Phase=RunPhase.Interrupted;throw;}
 }
 public void Tick(){
  if(timeline==null||Phase!=RunPhase.Running)return;
  var now=clock();var p=Position;
  if(now-lastPoll>2.5){offset=p;while(next<timeline.Events.Length&&timeline.Events[next].At<p)next++;Phase=RunPhase.Interrupted;return;} // Avoid dumping cues after sleep/stall.
  lastPoll=now;
  try{
   while(next<timeline.Events.Length&&timeline.Events[next].At<=p){fire(timeline.Events[next]);next++;}
   if(p>=timeline.Duration){
    offset=timeline.Duration;Phase=RunPhase.Completed;
    if(timeline.Loop){offset=0;next=0;started=lastPoll=now;Phase=RunPhase.Running;}
   }
  }catch{offset=p;Phase=RunPhase.Interrupted;throw;}
 }
}
public static class SearchIndex{
 public static Presentation[] Find(Workspace d,string terms)=>LibrarySearch.Find(d,terms);
}
