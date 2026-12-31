using System.Collections.ObjectModel;
namespace Studio.Core;
public sealed record Snapshot(long Revision,IReadOnlyDictionary<Plane,Scene> Layers,Occurrence? Current,Occurrence? Next,string Look,Plane LookMask,string StageLayout,bool AudienceBlack,string TimerName,DateTimeOffset? TimerDeadline,Scene? StageScene=null,string StageMessage="",TransitionKind Transition=TransitionKind.Cut,double TransitionSeconds=0,long TakeSerial=0,double LookSeconds=0,Occurrence? AnnouncementCurrent=null,MediaRequest[]? MediaRequests=null,long MediaSerial=0,TimerRuntime[]? NamedTimerStates=null,long AutomationStopSerial=0,LookRoute[]? LookRoutes=null,long CueSerial=0,DeviceRequest[]? DeviceRequests=null,long DeviceSerial=0,DateTimeOffset? StageMessageUntil=null,ActiveOverlay[]? ActiveOverlays=null,Scene? Drawing=null,CaptureRequest[]? CaptureRequests=null,long CaptureSerial=0,int BuildStep=0,int SlideNumber=0,int SlideCount=0,string NextItem="",StageScreen[]? ScreenMasks=null,StageScreen[]? StageScreens=null,Theme? ScreenTheme=null,Scene? ScreenMask=null,LiveChart? Chart=null,long ReviseSerial=0);
public sealed partial class Engine{
 Workspace draft;int cursor=-1;Occurrence? lastTaken;readonly Func<DateTimeOffset> clock;
 // A rundown is replaced as a unit on either LoadDraft or Browse. Keep the old read-only
 // view valid for callers that captured it, without allocating a wrapper in every UI loop.
 Occurrence[] rundown=[];int nextForCursor=-2,nextEnabled=-1;
 Occurrence[] list {get=>rundown;set{rundown=value;Sequence=Array.AsReadOnly(value);nextForCursor=-2;}}
 public Workspace Draft=>draft; public IReadOnlyList<Occurrence> Sequence{get;private set;}=[];public int Cursor=>cursor;
 public Snapshot State{get;private set;} public event Action<Snapshot>? Changed;
 public Engine(Workspace doc,Func<DateTimeOffset>? now=null){doc.Validate();draft=doc;clock=now??(()=>DateTimeOffset.UtcNow);State=new(0,new ReadOnlyDictionary<Plane,Scene>(new Dictionary<Plane,Scene>()),null,null,doc.Looks[0].Name,doc.Looks[0].Planes,"Current + next",true,"",null,LookRoutes:doc.Looks[0].Routes);if(doc.Playlists.Length>0)LoadDraft(doc,doc.Playlists[0].Id);}
 static bool Same(Occurrence a,Occurrence b)=>a.Entry==b.Entry&&a.GroupIndex==b.GroupIndex&&a.CueIndex==b.CueIndex&&a.CueId==b.CueId;

 public void Browse(Guid presentation){cut=-1;var p=draft.Library.Single(x=>x.Id==presentation);var entry=new Entry(p.Id,p.Id,p.Arrangements.FirstOrDefault()?.Id);list=Rundown.Expand(draft,new Playlist(p.Id,p.Title,[entry]));cursor=lastTaken is Occurrence c?Array.FindIndex(list,x=>Same(c,x)):-1;}
 public bool Take(int i)=>Take(i,[]);
 public bool Take(int i,CueAction[] additional){
  if(i<0||i>=list.Length||list[i].Cue.Disabled)return false;var c=list[i];
  var scene=WithCredit(c,i);var destination=Destinations.For(draft,c);var song=draft.Library.FirstOrDefault(p=>p.Id==c.Presentation);var change=SlideTransition.For(draft,song,c.Cue);int from=i,to=i;while(from>0&&list[from-1].Entry==c.Entry)from--;while(to+1<list.Length&&list[to+1].Entry==c.Entry)to++;
  var ops=new[]{new CueAction(ActionKind.SetPlane,destination,scene)}.Concat(c.Cue.Actions).Concat(additional).ToArray();
  var proposed=destination==Plane.Announcement?State with{AnnouncementCurrent=c,AudienceBlack=false,CueSerial=State.CueSerial+1}:State with{Current=c,Next=Destinations.NextMain(draft,list,i),AudienceBlack=false,Transition=change.Kind,TransitionSeconds=change.Seconds,TakeSerial=State.TakeSerial+1,CueSerial=State.CueSerial+1,BuildStep=0,SlideNumber=i-from+1,SlideCount=to-from+1,NextItem=to+1<list.Length?list[to+1].Title:"",Chart=LiveChart.Of(list,from,to,i)};var s=Apply(proposed,ops);cursor=i;lastTaken=c;if(s.Layers.TryGetValue(destination,out var shown))onAir[destination]=shown;else onAir.Remove(destination);SetTaken(c,destination==Plane.Announcement);Publish(s);return true;
 }
 Scene WithCredit(Occurrence c,int i){
  var m=draft.Library.FirstOrDefault(p=>p.Id==c.Presentation)?.Metadata;if(m==null||m.CreditPolicy=="None")return c.Cue.Visual.Seen();
  bool first=i==0||list[i-1].Entry!=c.Entry,last=i==list.Length-1||list[i+1].Entry!=c.Entry;
  if(m.CreditPolicy=="First"&&!first||m.CreditPolicy=="Last"&&!last)return c.Cue.Visual.Seen();
  var words=string.Join(" • ",new[]{m.Author,m.Copyright,m.Publisher,string.IsNullOrWhiteSpace(m.Ccli)?"":"CCLI "+m.Ccli}.Where(v=>!string.IsNullOrWhiteSpace(v)));
  if(words.Length==0)return c.Cue.Visual.Seen();return c.Cue.Visual.Seen() with{Elements=[..c.Cue.Visual.Seen().Elements,new Element(c.CueId,ShapeType.Text,words,50,970,1820,90,"#FFFFFF",26,"Left")]};
 }
 /// <summary>The cue Next would take, skipping slides that are turned off. -1 at the end.</summary>
 public int NextIndex{get{
  // A long run of disabled cues must be scanned only once per cursor position.
  if(nextForCursor!=cursor){nextEnabled=Array.FindIndex(list,cut>=0?cut:Math.Min(list.Length,cursor+1),o=>!o.Cue.Disabled);nextForCursor=cursor;}
  return nextEnabled;
 }}
 public int PreviousIndex{get{int before=cut>=0?cut:cursor;return before<=0?-1:Array.FindLastIndex(list,before-1,o=>!o.Cue.Disabled);}}
 Occurrence[] loose=[];int looseAt=-1;
 /// <summary>True while a slide from outside the playlist, such as a Bible verse, is the current one. The place in the service is kept.</summary>
 public bool LooseLive=>looseAt>=0&&looseAt<loose.Length&&ReferenceEquals(State.Current,loose[looseAt]);
 /// <summary>Shows one of a run of slides that is not in the playlist. Next moves through the run, then on to the service.</summary>
 public bool TakeLoose(Occurrence[] run,int i){
  if(i<0||i>=run.Length)return false;var c=run[i];var s=Apply(State with{Current=c,Next=i+1<run.Length?run[i+1]:Destinations.NextMain(draft,list,cursor),AudienceBlack=false,Transition=c.Cue.Transition,TransitionSeconds=c.Cue.TransitionSeconds,TakeSerial=State.TakeSerial+1,CueSerial=State.CueSerial+1,BuildStep=0,SlideNumber=i+1,SlideCount=run.Length,NextItem="",Chart=null},[new CueAction(ActionKind.SetPlane,Plane.Slide,c.Cue.Visual)]);loose=run;looseAt=i;Publish(s);return true;
 }
 /// <summary>Clicks still waiting on the live slide before Next moves on.</summary>
 public int BuildsLeft=>State.AudienceBlack||!State.Layers.TryGetValue(Plane.Slide,out var live)?0:Math.Max(0,Builds.Count(live)-State.BuildStep);
 public bool Build(int by){int step=State.BuildStep+by;if(by==0||step<0||by>0&&BuildsLeft<by)return false;Publish(State with{BuildStep=step,MediaRequests=[],DeviceRequests=[],CaptureRequests=[]});return true;}
 public bool Next()=>BuildsLeft>0?Build(1):Forward();
 bool Forward()=>LooseLive?looseAt+1<loose.Length?TakeLoose(loose,looseAt+1):(cursor>=0||lastTaken==null)&&Take(NextIndex):State.Current!=null&&cursor<0&&cut<0?false:Take(NextIndex);
 // Going back from the first verse returns to the slide the service was on.
 public bool Previous()=>State.BuildStep>0&&State.Layers.ContainsKey(Plane.Slide)&&!State.AudienceBlack?Build(-1):Back();
 bool Back()=>LooseLive?looseAt>0?TakeLoose(loose,looseAt-1):Take(cursor):Take(PreviousIndex);
 public void ClearToLogo(Scene logo)=>Publish(Apply(State with{AudienceBlack=false},[new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.StopAllTimers),new CueAction(ActionKind.SetPlane,Plane.Prop,logo)]));
 public void Blackout()=>Publish(State with{AudienceBlack=!State.AudienceBlack});
 public void Execute(params CueAction[] a)=>Publish(Apply(State,a));
 public bool ExpireStageMessage(){if(State.StageMessageUntil is not DateTimeOffset end||end>clock())return false;Publish(State with{StageMessage="",StageMessageUntil=null});return true;} public int Remaining(DateTimeOffset t)=>State.TimerDeadline is DateTimeOffset end?Math.Max(0,(int)Math.Ceiling((end-t).TotalSeconds)):0;
 Snapshot Apply(Snapshot s,CueAction[] actions){
  foreach(var a in actions)draft.ValidateAction(a);
  var layers=s.Layers.ToDictionary(p=>p.Key,p=>p.Value);var requests=new List<MediaRequest>();var devices=new List<DeviceRequest>();long deviceSerial=s.DeviceSerial;long mediaSerial=s.MediaSerial;var namedTimers=(s.NamedTimerStates??[]).ToDictionary(t=>t.Id);var overlays=(s.ActiveOverlays??[]).ToList();var captures=new List<CaptureRequest>();long captureSerial=s.CaptureSerial;
  void stack(Plane layer,Guid? arriving){if(OverlayStack.Compose(overlays,layer,arriving) is Scene scene)layers[layer]=scene;else layers.Remove(layer);}
  foreach(var a in actions)switch(a.Kind){
   case ActionKind.SetPlane:layers[a.Target]=a.Scene!.Seen();overlays.RemoveAll(o=>o.Layer==a.Target);break;
   case ActionKind.ShowOverlay:{var o=draft.Overlays!.Single(x=>x.Id==Guid.Parse(a.Argument!));overlays.RemoveAll(x=>x.Id==o.Id||draft.SingleProp&&o.Layer==Plane.Prop&&x.Layer==Plane.Prop);double up=a.Seconds>0?a.Seconds:o.AutoClearSeconds;overlays.Add(new(o.Id,o.Name,o.Layer,MessageFields.Fill(o.Visual.Seen(),a.Fields),up>0?clock().AddSeconds(up):null));stack(o.Layer,o.Id);break;}
   case ActionKind.HideOverlay:{var id=Guid.Parse(a.Argument!);if(overlays.FirstOrDefault(x=>x.Id==id) is ActiveOverlay gone){overlays.Remove(gone);stack(gone.Layer,null);}break;}
   case ActionKind.StartRecording:case ActionKind.StopRecording:case ActionKind.StartStream:case ActionKind.StopStream:case ActionKind.MuteInput:case ActionKind.UnmuteInput:captures.Add(new(++captureSerial,a.Kind));break;
   case ActionKind.ClearPlanes:foreach(var k in layers.Keys.Where(p=>(p&a.Target)!=0).ToArray())layers.Remove(k);overlays.RemoveAll(o=>(o.Layer&a.Target)!=0);if((a.Target&Plane.Message)!=0)s=s with{Drawing=null};if((a.Target&Plane.Media)!=0)requests.Add(new(++mediaSerial,null,"Visual"));break;
   case ActionKind.SetLook:s=s with{Look=a.Argument!,LookMask=draft.Looks.Single(l=>l.Name==a.Argument).Planes,LookSeconds=draft.Looks.Single(l=>l.Name==a.Argument).TransitionSeconds,LookRoutes=draft.Looks.Single(l=>l.Name==a.Argument).Routes,ScreenMasks=null,ScreenMask=null};break;
   // A mask step lasts until the look changes. Guid.Empty stands for every audience screen.
   case ActionKind.SetMask:{var cover=(draft.Masks??[]).FirstOrDefault(m=>m.Name==a.Argument)?.Layout;var made=new StageScreen(a.Screen??Guid.Empty,a.Argument!,cover);s=a.Screen==null?s with{ScreenMasks=[made],ScreenMask=cover}:s with{ScreenMasks=[..(s.ScreenMasks??[]).Where(x=>x.Display!=a.Screen),made]};break;}
   case ActionKind.ControlMedia:requests.Add(new(++mediaSerial,null,a.Argument!,a.Seconds));break;
   case ActionKind.SetStage when a.Screen is Guid screen:s=s with{StageScreens=[..(s.StageScreens??[]).Where(x=>x.Display!=screen),new(screen,a.Argument!,(draft.StageTemplates??[]).FirstOrDefault(t=>t.Name==a.Argument)?.Layout)]};break;
   case ActionKind.SetStage:s=s with{StageScreens=null};s=s with{StageLayout=a.Argument!,StageScene=(draft.StageTemplates??[]).FirstOrDefault(t=>t.Name==a.Argument)?.Layout};break;case ActionKind.SetStageMessage:s=s with{StageMessage=a.Argument??"",StageMessageUntil=a.Seconds>0&&!string.IsNullOrWhiteSpace(a.Argument)?clock().AddSeconds(a.Seconds):null};break;
   case ActionKind.StartTimer:s=s with{TimerName=a.Argument??"Countdown",TimerDeadline=clock().AddSeconds(a.Seconds)};break;
      case ActionKind.StopTimer:s=s with{TimerName="",TimerDeadline=null};break;
   case ActionKind.AdjustTimer:{var now=clock();if(string.IsNullOrEmpty(a.Argument)){if(s.TimerDeadline is DateTimeOffset end){var later=(end>now?end:now).AddSeconds(a.Seconds);s=s with{TimerDeadline=later>now?later:now};}}else if(namedTimers.TryGetValue(Guid.Parse(a.Argument),out var t))namedTimers[t.Id]=t.Add(a.Seconds,now);break;}
   case ActionKind.StartNamedTimer:{var tid=Guid.Parse(a.Argument!);namedTimers[tid]=TimerRuntime.Start(draft.NamedTimers!.Single(t=>t.Id==tid),clock());break;}
   case ActionKind.PauseNamedTimer:{var tid=Guid.Parse(a.Argument!);if(namedTimers.TryGetValue(tid,out var t))namedTimers[tid]=t.Pause(clock());break;}
   case ActionKind.ResumeNamedTimer:{var tid=Guid.Parse(a.Argument!);if(namedTimers.TryGetValue(tid,out var t))namedTimers[tid]=t.Resume(clock());break;}
   case ActionKind.ResetNamedTimer:{var tid=Guid.Parse(a.Argument!);if(namedTimers.TryGetValue(tid,out var t))namedTimers[tid]=t.Reset(clock());else namedTimers[tid]=TimerRuntime.Start(draft.NamedTimers!.Single(x=>x.Id==tid),clock()).Reset(clock());break;}
   case ActionKind.StopNamedTimer:namedTimers.Remove(Guid.Parse(a.Argument!));break;
   case ActionKind.StopAllTimers:namedTimers.Clear();s=s with{TimerName="",TimerDeadline=null};break;
   case ActionKind.ClearProfile:{
    var p=draft.ClearProfiles!.Single(x=>x.Id==Guid.Parse(a.Argument!));
    foreach(var k in layers.Keys.Where(k=>(k&p.Layers)!=0).ToArray())layers.Remove(k);overlays.RemoveAll(o=>(o.Layer&p.Layers)!=0);
    if((p.Layers&Plane.Message)!=0)s=s with{Drawing=null};
    if((p.Layers&Plane.Media)!=0)requests.Add(new(++mediaSerial,null,"Visual"));if(p.StopAudio)requests.Add(new(++mediaSerial,null,"AudioAll"));
    if(p.StopTimers){namedTimers.Clear();s=s with{TimerName="",TimerDeadline=null};}
    if(p.ClearStageNext)s=s with{Next=null};if(p.ClearStageMessage)s=s with{StageMessage="",StageMessageUntil=null};if(p.StopAutomation)s=s with{AutomationStopSerial=s.AutomationStopSerial+1};break;
   }
   case ActionKind.SendDevice:devices.Add(new(++deviceSerial,draft.DeviceCommands!.Single(x=>x.Id==Guid.Parse(a.Argument!))));break;case ActionKind.StartMediaPlaylist:requests.Add(new(++mediaSerial,Guid.Parse(a.Argument!)));break;
   case ActionKind.StopMediaPlaylist:requests.Add(new(++mediaSerial,null,a.Argument??"All"));break;
  }
  return s with{Layers=new ReadOnlyDictionary<Plane,Scene>(layers),MediaRequests=requests.ToArray(),MediaSerial=mediaSerial,DeviceRequests=devices.ToArray(),DeviceSerial=deviceSerial,NamedTimerStates=namedTimers.Values.ToArray(),ActiveOverlays=overlays.ToArray(),CaptureRequests=captures.ToArray(),CaptureSerial=captureSerial};
 }
 /// <summary>Takes down props and messages whose time is up. Returns true when something changed.</summary>
 public bool ExpireOverlays(){
  var now=clock();var active=State.ActiveOverlays??[];var gone=active.Where(o=>o.Until<=now).ToArray();if(gone.Length==0)return false;var left=active.Except(gone).ToArray();var layers=State.Layers.ToDictionary(p=>p.Key,p=>p.Value);
  foreach(var layer in gone.Select(o=>o.Layer).Distinct())if(OverlayStack.Compose(left,layer,null) is Scene scene)layers[layer]=scene;else layers.Remove(layer);
  Publish(State with{Layers=new ReadOnlyDictionary<Plane,Scene>(layers),ActiveOverlays=left,MediaRequests=[],DeviceRequests=[],CaptureRequests=[]});return true;
 }
 /// <summary>Live pen marks drawn over the audience picture. They belong to no slide and are never saved.</summary>
 public void Annotate(Scene? drawing){if(drawing!=null)Workspace.ValidateScene(drawing);if(drawing is {Elements.Length:0})drawing=null;Publish(State with{Drawing=drawing,MediaRequests=[],DeviceRequests=[],CaptureRequests=[]});}
 void Publish(Snapshot s){State=s with{Revision=State.Revision+1};Changed?.Invoke(State);}
 public static readonly Plane[] DrawOrder=[Plane.Input,Plane.Media,Plane.Slide,Plane.Announcement,Plane.Prop,Plane.Message];
}
