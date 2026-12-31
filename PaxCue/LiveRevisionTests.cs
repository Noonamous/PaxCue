using System.IO;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public static class LiveRevisionTests{
 static Workspace Words(Workspace w,Guid cue,string text)=>w with{Library=w.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c.Id!=cue?c:c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Type==ShapeType.Text?e with{Value=text}:e).ToArray()}}).ToArray()}).ToArray()};
 static string Shown(Engine e,Plane p=Plane.Slide)=>e.State.Layers[p].Elements.First(x=>x.Type==ShapeType.Text).Value;
 public static void Run(Action<bool,string> need){
  var w=Workspace.Demo();var song=w.Library[0];var verse=song.Cues[1];var timer=new CueAction(ActionKind.StartTimer,Argument:"Set by the slide",Seconds:60);
  w=w with{Library=[song with{Cues=song.Cues.Select(c=>c.Id==verse.Id?c with{Actions=[timer],Transition=TransitionKind.Dissolve,TransitionSeconds=1}:c).ToArray()},..w.Library[1..]]};
  var now=new DateTimeOffset(2030,1,6,10,0,0,TimeSpan.Zero);var list=w.Playlists[0].Id;var e=new Engine(w,()=>now);int published=0;
  need(e.LiveEdit==null&&!e.Revise(),"nothing to update before a take");
  e.Take(1);e.Changed+=_=>published++;var live=e.State;now=now.AddSeconds(20);
  need(e.LiveEdit==null&&!e.Revise()&&published==0,"an unchanged live slide publishes nothing");
  var edited=Words(w,verse.Id,"Let the morning shine on");e.LoadDraft(edited,list);
  need(ReferenceEquals(live,e.State)&&e.LiveEdit?.CueId==verse.Id,"editing the live slide is noticed and never published");
  need(e.Revise()&&published==1&&Shown(e)=="Let the morning shine on"&&e.LiveEdit==null,"the correction reaches the screen once");
  need(e.State.TakeSerial==live.TakeSerial&&e.State.CueSerial==live.CueSerial&&e.State.TimerDeadline==live.TimerDeadline&&e.State.MediaSerial==live.MediaSerial&&e.State.DeviceSerial==live.DeviceSerial&&e.State.MediaRequests is {Length:0},"no take, action, timer, media or device command is repeated");
  need(e.Cursor==1&&e.State.Next?.CueId==live.Next?.CueId&&e.Located(e.State.Current)?.GroupIndex==1&&e.State.Chart?.Section.Any(o=>o.Cue.Visual.Elements[0].Value=="Let the morning shine on")==true,"stage content and the place in the service stay exact");
  e.LoadDraft(w,list);need(e.LiveEdit!=null&&Shown(e)=="Let the morning shine on","undoing the edit is also only a draft change");e.LoadDraft(edited,list);need(e.LiveEdit==null,"redo agrees with the screen again");
  // The same verse is sung twice. Only the occurrence on air is on screen, and its order can still move.
  var entry=w.Playlists[0].Entries[0];var order=song.Arrangements[0].GroupIds;var moved=new[]{order[0],order[2],order[1],order[3],order[4],order[5]};
  Workspace arranged(Guid[] ids)=>edited with{Library=edited.Library.Select(p=>p.Id==song.Id?p with{Arrangements=[p.Arrangements[0] with{GroupIds=ids}]}:p).ToArray()};
  e.LoadDraft(arranged(moved),list,OrderShift.From(list,entry.Id,order,moved));need(e.Cursor==2,"an updated slide keeps following its own occurrence");
  var fixedAgain=Words(arranged(moved),verse.Id,"Let the morning shine again");e.LoadDraft(fixedAgain,list);need(e.Revise()&&e.State.SlideNumber==3&&e.State.Next?.GroupIndex==3,"position and next follow the new order");
  var gone=moved.Where((_,i)=>i!=2).ToArray();e.LoadDraft(Words(arranged(gone),verse.Id,"Removed words"),list,OrderShift.From(list,entry.Id,moved,gone,[0,1,3,4,5]));need(e.BetweenGroups&&e.LiveEdit==null&&!e.Revise(),"a slide removed from the order is held, not updated");
  var cleared=new Engine(w);cleared.Take(1);cleared.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));cleared.LoadDraft(edited,list);need(cleared.LiveEdit==null&&!cleared.Revise()&&!cleared.State.Layers.ContainsKey(Plane.Slide),"a cleared slide never comes back by updating it");
  var dark=new Engine(w);dark.Take(1);dark.Blackout();dark.LoadDraft(edited,list);need(dark.Revise()&&dark.State.AudienceBlack,"updating during a blackout stays black");
  // Lines revealed one click at a time stay where the operator left them.
  var built=w with{Library=w.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c.Id!=song.Cues[2].Id?c:c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(x=>x with{Value="One\nTwo\nThree",Build=1,BuildLines=true}).ToArray()}}).ToArray()}).ToArray()};
  var steps=new Engine(built);steps.Take(2);steps.Next();steps.LoadDraft(Words(built,song.Cues[2].Id,"One\nTwo corrected\nThree"),list);need(steps.Revise()&&steps.State.BuildStep==1&&steps.BuildsLeft==2,"a build keeps its step");
  steps.Next();steps.Next();steps.LoadDraft(Words(built,song.Cues[2].Id,"One\nTwo\nThree\nFour"),list);need(steps.Revise()&&steps.BuildsLeft==0,"a finished build stays finished");
  // A timed cue keeps its clock.
  double clock=0;var timed=w with{Library=w.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c.Id==verse.Id?c with{Actions=[],Follow=new(5)}:c).ToArray()}).ToArray()};var auto=new Engine(timed);var runner=new AutoFollowRunner(()=>clock);runner.Arm(auto);auto.Take(1);runner.Observe(auto);clock=1.5;runner.Tick(auto);clock=3;auto.LoadDraft(Words(timed,verse.Id,"Timed words"),list);auto.Revise();runner.Tick(auto);
  need(runner.Armed&&runner.Remaining==2,"auto-advance continues from the same take");clock=4.5;runner.Tick(auto);clock=5.1;need(runner.Tick(auto)&&auto.Cursor==2,"and advances on time");
  // Entrance animation and transition: the corrected picture is simply there.
  double time=0;var animated=w with{Library=w.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(x=>x with{Animation="Fade in",AnimationSeconds=2}).ToArray()}}).ToArray()}).ToArray()};
  var show=new Engine(animated);var face=new Surface(false,()=>time){Width=192,Height=108};void draw(){face.Draw(show.State);face.Measure(new(192,108));face.Arrange(new(0,0,192,108));face.UpdateLayout();}
  long light(){draw();var b=new System.Windows.Media.Imaging.RenderTargetBitmap(192,108,96,96,PixelFormats.Pbgra32);b.Render(face);var px=new byte[192*108*4];b.CopyPixels(px,192*4,0);return px.Where((_,i)=>i%4==1).Sum(x=>(long)x);}
  show.Take(1);long start=light();time=10;long full=light();show.LoadDraft(Words(animated,verse.Id,"Let the morning shine!"),list);show.Revise();long after=light();need(full>start+10000&&after>full*.9,"a correction does not fade the words in again");
 }
}
