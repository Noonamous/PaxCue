using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
// One service from first cue to last on the integrated application: audience, lyric feed and stage
// windows open, a real local clip playing, a timer running, plans and lyrics changing under it, and a
// in-process reload from the recovery copy part way through.
public partial class MainWindow{
 async Task<string> VerifyFullService(){
  var old=doc;var oldPlaylist=playlist;var folder=Path.Combine(VerificationFiles.Folder,"service-recovery-proof-"+Guid.NewGuid().ToString("N"));
  static void must(bool ok,string what){if(!ok)throw new InvalidOperationException("Full service check failed: "+what);}
  async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);}
  Window open(bool stage,string? look){var before=outputs.Keys.ToHashSet();OpenOutput(stage,null,look==null?null:doc.Looks.Single(l=>l.Name==look).For(Guid.Empty));var w=outputs.Keys.Single(x=>!before.Contains(x));w.ShowInTaskbar=false;return w;}
  async Task moving(Guid id){
   var watch=System.Diagnostics.Stopwatch.StartNew();double? first=null;
   while(watch.Elapsed<TimeSpan.FromSeconds(6)){
    if(media.VideoReady(id)&&media.InspectSingle(false,id) is {Ready:true,Playing:true} info){
     first??=info.Position;if(info.Position>first+.04&&media.Frame(id) is {NaturalVideoWidth:>0,NaturalVideoHeight:>0})return;
    }
    await Task.Delay(25);
   }
   throw new InvalidOperationException("Full service check failed: the background decoder never advanced.");
  }
  try{
   VerifyOutputVisibility();await VerifyNamedOutputMonitors();
   var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:"Full program"));
   var hall=open(false,null);var feed=open(false,"Lyrics only");var stand=open(true,null);
   var clip=new Element(Guid.NewGuid(),ShapeType.Video,Path.Combine(AppContext.BaseDirectory,"..","TestAssets","color-bars.avi"),0,0,1920,1080);
   int errors=decoderErrors;engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene("Moving background",[clip])),new CueAction(ActionKind.StartTimer,Argument:"Service",Seconds:3600));await moving(clip.Id);must(media.VideoCount==1,"background clip playing");
   var order=engine.Sequence.ToArray();int taken=0;var second=doc.Playlists.Single(p=>p.Id==playlist).Entries[1];
   var repeats=order.Where(o=>o.Entry==second.Id).GroupBy(o=>o.CueId).Where(g=>g.Count()>1).ToArray();must(repeats.Length>0,"the sample repeats its chorus");
   async Task take(Occurrence want){if(taken==0)ManualTake(0);else ManualNext();taken++;await settle();
    var at=engine.State.Current;must(at!=null&&at.Entry==want.Entry&&at.GroupIndex==want.GroupIndex&&at.CueIndex==want.CueIndex&&at.CueId==want.CueId,"cue "+taken+" is the exact occurrence");
    must(media.VideoCount==1&&engine.State.Layers[Plane.Media].Elements[0].Id==clip.Id&&engine.State.TimerDeadline!=null,"video and timer continue on cue "+taken);
    var lyric=CaptureFrame(outputs[feed],320,180);var stage=CaptureFrame(outputs[stand],320,180);
    must(lyric.Any(x=>x>160)&&stage.Any(x=>x>160)&&!lyric.SequenceEqual(stage),"both feed and stage show distinct visible content on cue "+taken);}
   int half=order.Length/2;foreach(var o in order.Take(half))await take(o);

   // Change the plan and a lyric while that slide is on screen. Everything on every output stays put.
   var live=engine.State;var here=live.Current!;var shown=CaptureFrame(outputs[feed],320,180);var pl=doc.Playlists.Single(p=>p.Id==playlist);
   Rebase(ServicePlanner.WithPlaylist(doc,ServicePlanner.Insert(pl,[doc.Library[3]],int.MaxValue)));
   Rebase(doc with{Library=doc.Library.Select(p=>p.Id!=here.Presentation?p:p with{Cues=p.Cues.Select(c=>c.Id!=here.CueId?c:c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e with{Value="CORRECTED WORDS"}).ToArray()}}).ToArray()}).ToArray()});await settle();
   must(ReferenceEquals(engine.State.Current,here)&&shown.SequenceEqual(CaptureFrame(outputs[feed],320,180)),"mid-service changes leave the picture alone");

   // The safety keys answer from inside an editor and while typing in it.
   OpenEditMode(engine.Sequence[0]);await settle();must(DispatchOperatorKey(Key.F8,ModifierKeys.None,false,OperatorInputFocus.Editing)&&engine.State.AudienceBlack,"F8 blacks out from the editor");var dark=CaptureFrame(outputs[hall],64,36);must(dark.All(value=>value==0),"all three BGR channels are black");
   DispatchOperatorKey(Key.F8,ModifierKeys.None,false,OperatorInputFocus.Editing);must(!engine.State.AudienceBlack,"F8 returns");must(!DispatchOperatorKey(Key.Right,ModifierKeys.None,false,OperatorInputFocus.Editing)&&ReferenceEquals(engine.State.Current,here),"typing keys never advance the show");
   DispatchOperatorKey(Key.F9,ModifierKeys.None,false,OperatorInputFocus.Editing);must(!engine.State.Layers.ContainsKey(Plane.Slide)&&media.VideoCount==1,"F9 clears words and keeps the video");CloseMode();

   // Checkpoint, close every output, load the recovery copy and carry on from the same place.
   var store=new RecoveryStore(folder);store.Checkpoint(doc,new RecoveryContext(Guid.NewGuid(),playlist));var expected=engine.Sequence.ToArray();foreach(var w in outputs.Keys.ToArray())w.Close();
   LoadWorkspace(old,oldPlaylist);engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.StopTimer));await settle();must(media.VideoCount==0,"video released");
   var back=store.Open(store.Catalog().Entries[0]);LoadDetached(back.Workspace,back.Descriptor.Playlist);await settle();
   must(outputs.Count==0&&!engine.State.Layers.ContainsKey(Plane.Slide)&&engine.Sequence.Select(o=>(o.Entry,o.GroupIndex,o.CueIndex,o.CueId)).SequenceEqual(expected.Select(o=>(o.Entry,o.GroupIndex,o.CueIndex,o.CueId))),"recovery opens nothing by itself and keeps the exact order");
   hall=open(false,null);feed=open(false,"Lyrics only");stand=open(true,null);engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene("Moving background",[clip])),new CueAction(ActionKind.StartTimer,Argument:"Service",Seconds:3600));await moving(clip.Id);
   int resume=Array.FindIndex(expected,o=>o.Entry==here.Entry&&o.GroupIndex==here.GroupIndex&&o.CueIndex==here.CueIndex);ManualTake(resume);must(engine.State.Current!.Cue.Visual.Elements[0].Value=="CORRECTED WORDS","the corrected lyric shows once it is taken");
   foreach(var o in expected.Skip(resume+1))await take(o);must(engine.State.Current!.Entry==doc.Playlists.Single(p=>p.Id==playlist).Entries[^1].Id&&decoderErrors==errors,"finished on the song added during the service");
   return $"public masks, build/exit safety, message clears, named profile monitoring, picture off, paging and explicit reopen verified; full {expected.Length}-cue service on three output windows with decoded advancing clip and timer, live plan and lyric changes, editor safety keys, in-process recovery reload and exact repeated choruses";
  }finally{if(activeEditorMode!=null)CloseMode();foreach(var w in outputs.Keys.ToArray())w.Close();if(Directory.Exists(folder))Directory.Delete(folder,true);LoadWorkspace(old,oldPlaylist);engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.StopTimer));engine.Take(0);UpdateLayout();}
 }
}
