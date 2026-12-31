namespace Studio.Core;
public enum AutoFollowMode{NextCue,LoopEntry}
public sealed record AutoFollow(double Seconds,AutoFollowMode Mode=AutoFollowMode.NextCue){
 public bool Valid=>double.IsFinite(Seconds)&&Seconds is >=.5 and <=3600&&Enum.IsDefined(Mode);
}
// Session-only opt-in. It pins the exact taken occurrence, scene identity and
// next occurrence. A draft edit, blackout, clear, stall or competing clock
// cannot silently retarget the timed take.
public sealed class AutoFollowRunner(Func<double> clock){
 sealed record Pending(long Serial,int Cursor,Occurrence Current,int Target,Occurrence Next,Plane Layer,Scene Visual,double Due,long Revise);
 Pending? pending;long serial;double lastPoll;
 public bool Armed{get;private set;} public string Status{get;private set;}="Auto-advance off";
 public double Remaining=>pending==null?0:Math.Max(0,pending.Due-clock());
 public void Arm(Engine engine){pending=null;serial=engine.State.CueSerial;lastPoll=clock();Armed=true;Status="Armed; take a timed cue";}
 public void Disarm(string reason="Auto-advance off"){Armed=false;pending=null;Status=reason;}
 public void Observe(Engine engine){
  if(!Armed)return;var s=engine.State;
  // An in-place correction keeps the same take on air, so its clock carries on.
  if(pending!=null&&s.CueSerial==serial&&s.ReviseSerial!=pending.Revise&&s.Layers.TryGetValue(pending.Layer,out var revised))pending=pending with{Visual=revised,Revise=s.ReviseSerial};
  if(s.CueSerial==serial){if(pending!=null&&!StillValid(engine,pending))Disarm("Auto-advance stopped (live cue changed or cleared)");return;}
  serial=s.CueSerial;pending=null;int cursor=engine.Cursor;var seq=engine.Sequence;
  if(cursor<0||cursor>=seq.Count||s.AudienceBlack){Disarm("Auto-advance stopped (no live cue)");return;}
  var current=seq[cursor];var layer=Destinations.For(engine.Draft,current);
  var live=layer==Plane.Announcement?s.AnnouncementCurrent:s.Current;
  if(!Destinations.Same(current,live)||!s.Layers.TryGetValue(layer,out var visual)){Disarm("Auto-advance stopped (cue not live)");return;}
  var follow=current.Cue.Follow;if(follow==null){Status="Armed; untimed cue";return;}
  int target=cursor+1;
  while(target<seq.Count&&seq[target].Cue.Disabled&&seq[target].Entry==current.Entry)target++;
  if(follow.Mode==AutoFollowMode.LoopEntry&&(target>=seq.Count||seq[target].Entry!=current.Entry)){target=cursor;while(target>0&&seq[target-1].Entry==current.Entry)target--;while(target<cursor&&seq[target].Cue.Disabled)target++;}
  while(target<seq.Count&&seq[target].Cue.Disabled)target++;
  if(target>=seq.Count){Disarm("Auto-advance ended (end of show)");return;}
  pending=new(s.CueSerial,cursor,current,target,seq[target],layer,visual,clock()+follow.Seconds,s.ReviseSerial);
  Status="Next: "+seq[target].Title+" / "+seq[target].Cue.Name;
 }
 bool StillValid(Engine e,Pending p){
  var s=e.State;var list=e.Sequence;return !s.AudienceBlack&&s.CueSerial==p.Serial&&e.Cursor==p.Cursor&&p.Cursor<list.Count&&p.Target<list.Count&&Destinations.Same(list[p.Cursor],p.Current)&&Destinations.Same(list[p.Target],p.Next)&&ReferenceEquals(s.Layers.GetValueOrDefault(p.Layer),p.Visual);
 }
 public bool Tick(Engine engine){
  if(!Armed)return false;double now=clock();if(!double.IsFinite(now)||now<lastPoll||now-lastPoll>2){Disarm("Auto-advance interrupted (clock stall)");return false;}lastPoll=now;
  Observe(engine);if(pending is not Pending p||now<p.Due)return false;
  if(!StillValid(engine,p)){Disarm("Auto-advance stopped (cue changed)");return false;}
  pending=null;try{if(!engine.Take(p.Target)){Disarm("Auto-advance target unavailable");return false;}Observe(engine);return true;}catch{Disarm("Auto-advance failed; take manually");throw;}
 }
}
