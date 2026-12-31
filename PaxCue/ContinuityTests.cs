using System.IO;
using System.Text;
using System.Text.Json;
using Studio.Core;
namespace PresenterStudio;
// Coming back after a stop nobody chose, surviving one bad moment, and moving to a new version.
public static class ContinuityTests{
 public static void Run(Action<bool,string> need){
  var root=Path.Combine(VerificationFiles.Folder,"continuity-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try{Marker(need,root);Resume(need);Faults(need,root);Drafts(need,root);Returned(need);Earlier(need,root);}finally{try{Directory.Delete(root,true);}catch(IOException){}}
 }
 static void Marker(Action<bool,string> need,string root){
  var path=Path.Combine(root,"Preferences","open-service.json");var store=new ServiceMarkerStore(path);need(store.Read()==null,"no marker before a service");store.Clear();
  var w=Workspace.Demo();var o=Rundown.Expand(w,w.Playlists[0])[2];var file=Path.Combine(root,"Show.presenter.json");
  var m=new ServiceMarker(1,DateTimeOffset.UtcNow,w.Playlists[0].Id,Guid.NewGuid(),file,w.Name,false,CuePointer.From(o),o.Title,o.Section,"Current + next","Full program",2,true);
  store.Write(m);var back=store.Read();need(back!=null&&back==m&&back.Live!.Matches(o)&&back.Useful,"the exact place survives the file");need(!File.Exists(path+".writing"),"no half-written marker is left");
  need(!File.ReadAllText(path).Contains(o.Cue.Visual.Elements.First(e=>e.Type==ShapeType.Text).Value.Split('\n')[0]),"slide words are never put in the marker");
  need(m.SamePlace(m with{Seen=m.Seen.AddHours(1)})&&!m.SamePlace(m with{Unsaved=true})&&!m.SamePlace(null),"only a real difference is written again");
  need(!(m with{Live=null}).Useful&&!(m with{WorkspacePath=null}).Useful&&(m with{Live=null,Unsaved=true}).Useful,"an untouched rehearsal is not offered");
  File.WriteAllText(path,"{\"Version\":1,");need(store.Read()==null,"a cut-off marker is ignored");File.WriteAllText(path,"[]");need(store.Read()==null,"a foreign file is ignored");
  File.WriteAllText(path,new string(' ',70_000));need(store.Read()==null,"an oversized marker is ignored");
  store.Write(m with{WorkspacePath=@"\\server\share\Show.presenter.json"});need(store.Read()?.WorkspacePath==null,"a network path is never followed at startup");
  store.Clear();need(!File.Exists(path),"a normal close removes the marker");
 }
 static void Resume(Action<bool,string> need){
  var w=Workspace.Demo();var list=w.Playlists[0].Id;var e=new Engine(w);var before=e.State;int published=0;e.Changed+=_=>published++;var target=CuePointer.From(e.Sequence[3]);
  need(e.ResumeAt(target)&&e.ResumeIndex==3&&ReferenceEquals(before,e.State)&&published==0&&e.State.AudienceBlack&&!e.BetweenGroups,"resuming shows nothing by itself");
  // Another service opened in between, and an order edit, do not lose the place.
  var second=new Playlist(Guid.NewGuid(),"Evening",[]);var both=w with{Playlists=[..w.Playlists,second]};e.LoadDraft(both,second.Id);need(e.ResumeIndex<0,"the place is not in the other service");e.LoadDraft(both,list);need(e.ResumeIndex==3,"coming back finds it again");
  var ids=w.Library[0].Arrangements[0].GroupIds;Guid[] moved=[ids[1],ids[0],..ids[2..]];var edited=both with{Library=[both.Library[0] with{Arrangements=[both.Library[0].Arrangements[0] with{GroupIds=moved}]},..both.Library[1..]]};
  e.LoadDraft(edited,list,OrderShift.From(list,target.EntryId,ids,moved));need(e.ResumeIndex==3,"an order edit keeps the same slide");
  e.Next();need(e.State.Current?.CueId==target.CueId&&e.Cursor==3&&e.ResumeIndex<0,"the first Next shows the slide that was live");e.Next();need(e.Cursor==4,"then the service continues");
  need(!e.ResumeAt(target),"a running service is never moved");
  var gone=new Engine(w);need(!gone.ResumeAt(target with{CueId=Guid.NewGuid()})&&gone.ResumeIndex<0,"a removed slide is not guessed");gone.Next();need(gone.Cursor==0,"and Next starts at the top");
  var chosen=new Engine(w);chosen.ResumeAt(target);chosen.Take(1);need(chosen.Cursor==1&&chosen.ResumeIndex<0,"clicking another slide wins");
 }
 static void Faults(Action<bool,string> need,string root){
  double now=0;var g=new FaultGuard(()=>now);var bad=new InvalidOperationException("x");
  need(g.Judge(bad)==FaultGuard.Verdict.Contain&&g.Judge(bad)==FaultGuard.Verdict.Contain,"one bad click is survived");need(g.Judge(bad)==FaultGuard.Verdict.StopAutomation,"a repeating error stops automation");
  now=60;need(g.Judge(bad)==FaultGuard.Verdict.Contain,"an old error is forgotten");FaultGuard.Verdict v=default;for(int i=0;i<130;i++)v=g.Judge(bad);need(v==FaultGuard.Verdict.GiveUp,"an endless error ends the program with a recovery copy");
  need(new FaultGuard(()=>0).Judge(new OutOfMemoryException())==FaultGuard.Verdict.GiveUp,"no memory is not survivable");
  var path=Path.Combine(root,"Logs","unexpected-errors.txt");var log=new FaultLog(path);static Exception thrown(string t){try{throw new InvalidDataException(t);}catch(Exception e){return e;}}
  for(int i=0;i<500;i++)log.Add(thrown("same"),"window","0.0.0");need(log.Count==500&&new FileInfo(path).Length<4000,"a repeating error is counted but written once");need(File.ReadAllText(path).Contains("InvalidDataException: same"),"the record says what happened");
  File.WriteAllText(path,new string('x',300_000));new FaultLog(path).Add(thrown("next"),"window","0.0.0");need(new FileInfo(path).Length<4000&&File.Exists(path+".old"),"the record cannot grow without end");
  using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))new FaultLog(path).Add(thrown("locked"),"window","0.0.0");need(true,"a locked record does not cause another error");
 }
 static void Drafts(Action<bool,string> need,string root){
  var folder=Path.Combine(root,"Recovery");var store=new RecoveryStore(folder);var w=Workspace.Demo();Guid mine=Guid.NewGuid(),other=Guid.NewGuid();var list=w.Playlists[0].Id;
  store.Checkpoint(w with{Name="First"},new(mine,list));System.Threading.Thread.Sleep(3);var last=store.Checkpoint(w with{Name="Second"},new(mine,list));System.Threading.Thread.Sleep(3);store.Checkpoint(w with{Name="Another show"},new(other,list));
  var found=new RecoveryStore(folder);need(found.Newest(mine)?.Workspace.Name=="Second"&&found.Newest(other)?.Workspace.Name=="Another show"&&found.Newest(Guid.NewGuid())==null,"the newest copy of that session only");
  File.AppendAllText(last,"x");need(new RecoveryStore(folder).Newest(mine)?.Workspace.Name=="First","a damaged copy falls back to the one before");
 }
 static void Returned(Action<bool,string> need){
  var m=new MonitorIdentity(@"\\.\DISPLAY2",false,new(1920,0,1920,1080));var lost=new LostScreen(m,"MONITOR\\A#1");var primary=new LostScreen(new(@"\\.\DISPLAY1",true,new(0,0,1920,1080)),"MONITOR\\P#1");
  bool back(LostScreen[] now,params string[] used)=>OutputTopology.Returned(lost,now,used);
  need(!back([primary])&&back([primary,lost]),"the same monitor in the same place can be reopened");need(!back([primary,lost],m.Device),"never over an output that is already open");
  need(!back([primary,lost with{Hardware="MONITOR\\B#1"}]),"another monitor under the old name is refused");need(!back([primary,lost with{Monitor=m with{Device=@"\\.\DISPLAY3"}}]),"a renamed display is refused");
  need(!back([primary,lost with{Monitor=m with{Primary=true}}])&&!back([primary,lost with{Monitor=m with{Bounds=new(1920,0,1280,720)}}])&&!back([primary,lost with{Monitor=m with{Bounds=new(-1920,0,1920,1080)}}]),"a primary, resized or moved display is refused");
  need(!back([primary,lost,lost]),"duplicated screens are refused");need(!OutputTopology.Returned(lost with{Hardware=""},[primary,lost with{Hardware=""}],[]),"an unidentified monitor is refused");
 }
 static void Earlier(Action<bool,string> need,string root){
  string old=Path.Combine(root,"PaxCue 0.2.1"),here=Path.Combine(root,"PaxCue new"),shows=Path.Combine(root,"Shows");foreach(var d in new[]{old,here,shows,Path.Combine(old,"Release"),Path.Combine(old,"Preferences"),Path.Combine(old,"Recovery")})Directory.CreateDirectory(d);
  string outside=Path.Combine(shows,"Sunday.presenter.json"),inside=Path.Combine(old,"Youth.presenter.json"),missing=Path.Combine(shows,"Gone.presenter.json");File.WriteAllText(outside,"{}");File.WriteAllText(inside,"{}");
  var person=new OperatorAccount("Volunteer",OperatorRole.RunService,new string('a',32),new string('b',64));var list=Guid.NewGuid();
  var prefs=new SessionPreferences(RestoreLast:true,Recent:[new(outside,list),new(missing,list),new(inside,list)],People:[person],Language:"es",HideChurchTools:true,SundayView:true,SetupComplete:true,RehearsalStage:"Notes",SoundDelay:120);
  var store=new SessionPreferenceStore(Path.Combine(old,"Preferences","session.json"));store.Write(prefs);SongUsage.Write(Path.Combine(old,"Preferences","song-usage.json"),[new(new(2030,1,6),"Fictional song","0000001","Test")]);
  File.WriteAllText(Path.Combine(old,"Recovery","x.recovery2.json"),"x");var stamp=File.ReadAllBytes(Path.Combine(old,"Preferences","session.json"));
  var p=PriorSettings.Read(old,here);need(p.Preferences.Recent!.Select(r=>r.Path).SequenceEqual([outside,inside])&&p.Missing.SequenceEqual([missing])&&p.Inside.SequenceEqual([inside]),"recent shows are checked, and shows inside the old folder are pointed out");
  need(p.LeftBehind&&p.Preferences.People==null&&p.Preferences.Network==null&&p.Preferences.Lighting==null&&p.Drafts==1,"people and connections are left behind and said so");
  var mine=new SessionPreferences(People:[person with{Name="Here"}],Recent:[new(outside,Guid.Empty)]);var merged=p.Onto(mine);
  need(merged is{Language:"es",RestoreLast:true,HideChurchTools:true,SundayView:true,RehearsalStage:"Notes",SoundDelay:120,SetupComplete:true,People:[{Name:"Here"}]}&&merged.Recent!.Length==2,"views and language come over; sign-in here stays");
  need((p with{Preferences=p.Preferences with{SoundDelay=null}}).Onto(mine with{SoundDelay=200}).SoundDelay==200,"a sound delay chosen here stays if the earlier version had none");
  need(p.Onto(mine with{Theme="Pax"}).Theme=="Classic","a legacy portable profile keeps its original appearance");
  need((p with{Preferences=p.Preferences with{Theme="Pax"}}).Onto(mine with{Theme="Classic"}).Theme=="Pax","an explicit imported appearance is kept");
  need(p.SongsOnto([new(new(2030,1,6),"Fictional song","0000001","Test"),new(new(2030,1,13),"Fictional song","0000001","Test")]).Length==2,"song usage is merged without counting a day twice");
  need(PriorSettings.Read(Path.Combine(old,"Release"),here).Home==old&&PriorSettings.Read(Path.Combine(old,"Preferences"),here).Home==old,"choosing a folder inside it also works");
  string refused(string folder){try{PriorSettings.Read(folder,here);return "";}catch(InvalidDataException e){return e.Message;}}
  need(refused(here).Contains("this PaxCue")&&refused(shows).Contains("No PaxCue settings")&&refused(Path.Combine(root,"nowhere"))!=""&&refused(@"\\server\share")!="","wrong folders are explained");
  File.WriteAllText(Path.Combine(old,"Preferences","session.json"),"{broken");need(refused(old).Contains("could not be read"),"damaged settings are not half-imported");File.WriteAllBytes(Path.Combine(old,"Preferences","session.json"),stamp);
  need(File.ReadAllBytes(Path.Combine(old,"Preferences","session.json")).SequenceEqual(stamp)&&Directory.GetFiles(here,"*",SearchOption.AllDirectories).Length==0,"reading changes neither folder");
 }
}
