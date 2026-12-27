using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyInterruptedRehearsal(){
  var original=doc;var previousPlaylist=playlist;
#if !MAC
  var priorWidth=Width;var priorHeight=Height;
  async Task settleNotice(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);UpdateLayout();}
#endif
  var demo=Workspace.Demo();var song=demo.Library[0];
  const string privateText="STAGE TEST / HOLD",draftSecret="UNTAKEN REFLOW DRAFT";
  var verse=song.Cues[1];var chorus=song.Cues[2];var source=verse.Visual.Elements[0];
  var verseWords="Brighter than the morning\nHope is here";var verseText=source with{Value=verseWords,Chords=[new(0,0,"D/F#"),new(0,8,"G"),new(26,30,"C")]};
  verse=verse with{Visual=verse.Visual with{Elements=[verseText]},Notes="PRIVATE CONDUCTOR NOTE",Actions=[new(ActionKind.SetStageMessage,Argument:privateText,Seconds:3),new(ActionKind.StartTimer,Argument:"Verse timer",Seconds:45)]};
  chorus=chorus with{Actions=[new(ActionKind.StartTimer,Argument:"Chorus timer",Seconds:30)]};
  song=song with{Cues=song.Cues.Select(c=>c.Id==verse.Id?verse:c.Id==chorus.Id?chorus:c).ToArray()};
  var chordBox=new Element(Guid.NewGuid(),ShapeType.Text,"",80,60,1760,420,"#FFFFFF",72,"Left",Font:"Consolas",Binding:"Current chords");
  var nextBox=new Element(Guid.NewGuid(),ShapeType.Text,"",80,510,1760,250,"#9EC9FF",52,"Left",Binding:"Next chords");
  var notes=new Element(Guid.NewGuid(),ShapeType.Text,"",80,780,1760,110,"#FFD28A",42,"Left",Binding:"Notes");
  var message=new Element(Guid.NewGuid(),ShapeType.Text,"",80,920,1760,120,"#FFB247",58,"Center",Bold:true,Binding:"Stage message");
  var template=new StageTemplate("Synthetic confidence",new Scene("Confidence",[chordBox,nextBox,notes,message],"#17253C"));
  var audience=new DisplayProfile(Guid.NewGuid(),"Synthetic auditorium",false,Look:"Full program");
  var stage=new DisplayProfile(Guid.NewGuid(),"Synthetic confidence",true,StageLayout:template.Name);
  var stream=new DisplayProfile(Guid.NewGuid(),"Synthetic lyric feed",false,Look:"Lyrics only");
  var clear=new ClearProfile(Guid.NewGuid(),"Clear lyrics",Plane.Slide);
  var workspace=demo with{Library=[song,demo.Library[1]],Displays=[audience,stage,stream],StageTemplates=[template],ClearProfiles=[clear]};
  var physicalAudience=new MonitorIdentity("SIMULATED-AUDIENCE",false,new(1920,0,1920,1080));
  var physicalStage=new MonitorIdentity("SIMULATED-STAGE",false,new(3840,0,1920,1080));
  var primary=new MonitorIdentity("SIMULATED-PRIMARY",true,new(0,0,1920,1080));
  var observations=new Dictionary<Window,RoutePlacement>();
  Window OpenRehearsal(DisplayProfile p,MonitorIdentity? identity=null){
   var before=outputs.Keys.ToHashSet();Plane? mask=p.Look is string look?doc.Looks.Single(l=>l.Name==look).For(p.Id):null;
   OpenOutput(p.Stage,null,mask,p);var w=outputs.Keys.Single(x=>!before.Contains(x));w.ShowInTaskbar=false;
   if(identity!=null){physicalRoutes[w]=(identity,p.Stage);destinations[w]=identity.Device;observations[w]=new(identity.Device,identity.Bounds);}
   return w;
  }
  static IEnumerable<T> Nodes<T>(DependencyObject root)where T:DependencyObject{if(root is T t)yield return t;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var node in Nodes<T>(VisualTreeHelper.GetChild(root,i)))yield return node;}
  byte[] image(Surface surface)=>CaptureFrame(surface,640,360);
  void proof(string file,Surface surface){surface.UpdateLayout();SaveVisual(file,surface);}
  Snapshot publicOnly(Snapshot s)=>s with{StageMessage="",StageMessageUntil=null,StageScene=null,Next=null,Current=s.Current is Occurrence c?c with{Cue=c.Cue with{Notes=""}}:null,Layers=s.Layers.ToDictionary(p=>p.Key,p=>p.Value with{Elements=p.Value.Elements.Where(e=>e.Binding=="None").Select(e=>e with{Chords=null}).ToArray()})};
  void privateAbsent(Window w){
   byte[] actual=image(outputs[w]);var check=new Surface();var s=publicOnly(engine.State);check.Draw(ForRoute(w,s),masks.GetValueOrDefault(w));byte[] expected=image(check);check.StopRenderingTimers();
   if(!actual.SequenceEqual(expected))throw new InvalidOperationException("Public output changed with private-only chord, note, next-cue or stage-message metadata.");
  }
  try{
   LoadWorkspace(workspace,workspace.Playlists[0].Id);setList.SelectedIndex=0;engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:"Full program"),new CueAction(ActionKind.StartTimer,Argument:"Service countdown",Seconds:120));ManualTake(0);
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene("Blue program background",[],"#1D3557")));
   // Deliberately include stage-bound fields in an audience overlay to prove that public rendering does not resolve or display them.
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Prop,new Scene("Privacy probe",[
    new(Guid.NewGuid(),ShapeType.Text,"Private placeholder",30,30,1800,100,Binding:"Stage message"),
    new(Guid.NewGuid(),ShapeType.Text,"Private chords",30,145,1800,100,Binding:"Current chords"),
    new(Guid.NewGuid(),ShapeType.Text,"Private note",30,260,1800,100,Binding:"Notes"),
    new(Guid.NewGuid(),ShapeType.Text,"Private next",30,375,1800,100,Binding:"Next text"),
    new(Guid.NewGuid(),ShapeType.Text,"SUNDAY REHEARSAL",35,920,1850,100,"#B7C9E3",36,"Left")
   ])));
   var a=OpenRehearsal(audience,physicalAudience);var c=OpenRehearsal(stage,physicalStage);var feed=OpenRehearsal(stream);
   ManualTake(1);
   if(engine.State.Current?.CueId!=verse.Id||engine.State.StageMessage!=privateText||engine.State.StageMessageUntil==null||!Surface.ResolveValue(chordBox,engine.State).Contains("D/F#")||Surface.ResolveValue(notes,engine.State)!="PRIVATE CONDUCTOR NOTE"||Surface.ResolveValue(message,engine.State)!=privateText)throw new InvalidOperationException("Stage rehearsal fixture failed.");
   privateAbsent(a);privateAbsent(feed);
   var stagePublic=new Surface(true);stagePublic.Draw(OutputProjection.Apply(publicOnly(engine.State),stage,template.Layout,null));
   if(image(stagePublic).SequenceEqual(image(outputs[c])))throw new InvalidOperationException("Stage route did not render private stage information.");stagePublic.StopRenderingTimers();
   proof("rehearsal-01-audience.png",outputs[a]);proof("rehearsal-01-confidence.png",outputs[c]);proof("rehearsal-01-lyric-feed.png",outputs[feed]);
   var live=engine.State;OpenReflowMode();UpdateLayout();
   var field=Nodes<TextBox>(activeEditorMode??throw new InvalidOperationException("Reflow did not open")).First(x=>x.Text.Contains("Sing together"));field.Text=draftSecret;UpdateLayout();
   if(engine.State!=live||doc.Library[0].Cues.Single(x=>x.Id==chorus.Id).Visual.Elements[0].Value.Contains(draftSecret))throw new InvalidOperationException("Untaken Reflow draft reached live workspace.");
   HandleTopologyChange([primary,physicalAudience],w=>observations.GetValueOrDefault(w));
   if(outputs.ContainsKey(c)||!outputs.ContainsKey(a)||!outputs.ContainsKey(feed)||engine.State!=live||activeEditorMode==null)throw new InvalidOperationException("Confidence loss closed the unaffected audience or changed live state.");
   UpdateLayout();
   ManualTake(2);if(engine.State.Current?.CueId!=chorus.Id||engine.State.Current.Cue.Visual.Elements.Any(e=>e.Value.Contains(draftSecret))||engine.Cursor!=2)throw new InvalidOperationException("Audience did not take the intended original chorus.");
   privateAbsent(a);privateAbsent(feed);proof("rehearsal-02-audience-during-loss.png",outputs[a]);proof("rehearsal-02-lyric-feed-during-loss.png",outputs[feed]);SaveVisual("rehearsal-02-untaken-reflow.png",Host);
   var wait=System.Diagnostics.Stopwatch.StartNew();while(engine.State.StageMessageUntil!=null&&wait.Elapsed<TimeSpan.FromSeconds(5))await Task.Delay(100);
   if(engine.State.StageMessage!=""||engine.State.StageMessageUntil!=null)throw new InvalidOperationException("Timed stage message revived or failed to expire during loss.");
   var reconnect=engine.State;var timerDeadline=reconnect.TimerDeadline;
   // A topology reappearance must not open anything. Only an explicit correctly named stage route open follows.
   HandleTopologyChange([primary,physicalAudience,physicalStage],w=>observations.GetValueOrDefault(w));
   if(outputs.Count!=2||engine.State!=reconnect)throw new InvalidOperationException("Display rediscovery auto-opened or replayed a cue.");
#if !MAC
   // A status update, the normal 12-second message expiry and rediscovery
   // must all leave the route notice in reach above the footer.
   state.Text="Routine task complete";messageAt=DateTime.UtcNow.AddSeconds(-20);UpdateStatusLine();
   Width=1060;Height=640;await settleNotice();
   var reviewAt=lossReviewButton.TranslatePoint(new Point(0,0),Host);
   var spoken=System.Windows.Automation.AutomationProperties.GetName(lossNames);
   if(state.Text!=""||!lossStrip.Shown()||!lossReviewButton.Shown()||!lossNames.Text.Contains(stage.Name)||
    !spoken.Contains(physicalStage.Device)||spoken.Contains(audience.Name)||!spoken.Contains(T("Confirm the destinations before reopening these screens."))||
    lossNames.ActualWidth<260||reviewAt.X<0||reviewAt.Y<0||reviewAt.X+lossReviewButton.ActualWidth>Host.ActualWidth+1||
    reviewAt.Y+lossReviewButton.ActualHeight>Host.ActualHeight+1||activeEditorMode==null||
    Math.Abs(activeEditorMode.Margin.Bottom-statusBar!.ActualHeight-transportBar!.ActualHeight)>1)
    throw new InvalidOperationException("Compact display loss notice was obscured, expired, or lost the exact closed route during Reflow.");
   SaveVisual("display-loss-compact.png",Host);
   var previewOnly=OpenRehearsal(stage);UpdateStatusLine();await settleNotice();
   if(!lossStrip.Shown())throw new InvalidOperationException("Windowed preview erased a physical route warning.");
   previewOnly.Close();
   var rolledBack=OpenRehearsal(stage,physicalStage);UpdateStatusLine();rolledBack.Close();await settleNotice();
   if(!lossStrip.Shown()||engine.State!=reconnect||outputs.Count!=2)throw new InvalidOperationException("A rolled-back open erased the warning or disturbed the service.");
   Width=priorWidth;Height=priorHeight;await settleNotice();
#endif
   var restored=OpenRehearsal(stage,physicalStage);
#if !MAC
   UpdateStatusLine();await settleNotice();
   if(lossStrip.Shown()||displayLosses.Count!=0)throw new InvalidOperationException("Verified explicit reopen left a stale display warning.");
#endif
   if(engine.State!=reconnect||engine.State.TimerDeadline!=timerDeadline||engine.State.StageMessage!=""||engine.State.Current?.CueId!=chorus.Id||ForRoute(restored,engine.State).StageScene!=template.Layout||engine.State.CueSerial!=reconnect.CueSerial||engine.State.DeviceSerial!=reconnect.DeviceSerial||engine.State.MediaSerial!=reconnect.MediaSerial)throw new InvalidOperationException("Reopen replayed cue/timer/actions, restored stale stage text or selected wrong layout.");
   if(!Surface.ResolveValue(chordBox,engine.State).Contains("Sing together")||Surface.ResolveValue(nextBox,engine.State).Contains(draftSecret)||Surface.ResolveValue(message,engine.State)!="")throw new InvalidOperationException("Restored confidence route has wrong current/next or expired message.");
   privateAbsent(a);privateAbsent(feed);proof("rehearsal-03-audience-restored.png",outputs[a]);proof("rehearsal-03-confidence-restored.png",outputs[restored]);
   var cancel=Nodes<Button>(activeEditorMode!).First(b=>Equals(b.Content,"Cancel"));cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(activeEditorMode!=null||engine.State!=reconnect)throw new InvalidOperationException("Reflow cancel disturbed restored live output.");
   engine.Execute(new CueAction(ActionKind.ClearProfile,Argument:clear.Id.ToString()));if(engine.State.Layers.ContainsKey(Plane.Slide)||!engine.State.Layers.ContainsKey(Plane.Media)||!engine.State.Layers.ContainsKey(Plane.Prop)||engine.State.StageMessage!="")throw new InvalidOperationException("Scoped lyric clear affected other layers.");
   privateAbsent(a);privateAbsent(feed);proof("rehearsal-04-lyrics-cleared.png",outputs[a]);
#if !MAC
   // Pre-change closure and a later failed topology check can arrive while
   // the operator is reading the first warning. A stale click must be harmless.
   var held=engine.State;
   DisplayChanging(this,EventArgs.Empty);await settleNotice();
   if(outputs.Count!=2||!outputs.ContainsKey(a)||displayLosses.Count!=1||!lossNames.Text.Contains(stage.Name))throw new InvalidOperationException("Pre-change stage closure lost its warning or closed the audience.");
   Press(lossStrip,"Review screens");await settleNotice();
   var firstReview=lossReview??throw new InvalidOperationException("No display review opened.");
   var oldButton=Named<Button>(firstReview,"Mark reviewed");
   CloseUnverifiedDisplays();await settleNotice();
   oldButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(lossReview!=null||displayLosses.Count!=2||!lossNames.Text.Contains(stage.Name)||!lossNames.Text.Contains(audience.Name)||lossNames.Text.Contains(stream.Name))throw new InvalidOperationException("Stale review acknowledged a later closure or mixed in a windowed output.");
   Press(lossStrip,"Review screens");await settleNotice();
   SaveWindow("display-loss-review.png",lossReview!);Press(lossReview!,"Keep warning");
   if(!lossStrip.Shown()||lossReview!=null||displayLosses.Count!=2)throw new InvalidOperationException("Closing the review silently cleared the warning.");
   Press(lossStrip,"Review screens");await settleNotice();Press(lossReview!,"Mark reviewed");
   if(lossStrip.Shown()||displayLosses.Count!=0||lossReview!=null||outputs.Count!=1||!outputs.ContainsKey(feed)||engine.State!=held)
    throw new InvalidOperationException("Review did not dismiss the exact notice independently of the remaining output and program.");
#endif
   return "interrupted WPF rehearsal: simulated confidence loss and explicit reopen, unchanged audience/lyric feed, original chorus during uncommitted Reflow, private chords/notes/stage bindings withheld from public pixels, timed stage message expired, current/next and cue/timer/action serials preserved, scoped clear retained media/prop; no physical monitors or external stream used";
  }finally{
#if !MAC
   lossReview?.Close();Width=priorWidth;Height=priorHeight;
#endif
   if(activeEditorMode!=null){Host.Children.Remove(activeEditorMode);activeEditorMode=null;}foreach(var w in outputs.Keys.ToArray())w.Close();LoadWorkspace(original,previousPlaylist);engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.StopTimer),new CueAction(ActionKind.SetStageMessage,Argument:""),new CueAction(ActionKind.SetStage,Argument:"Current + next"));engine.Take(0);
  }
 }
}
