#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// Launch PaxCue.cmd --verify --continuity: correcting a live slide, coming back after an
// interruption, reopening a returned screen and moving to a new folder, on synthetic data.
public partial class MainWindow{
 async Task<string> VerifyContinuity(){
  var original=doc;var was=playlist;var oldSaved=savedWorkspace;var oldClean=cleanDocument;var oldStore=recovery;var oldNew=requireNewWorkspaceFile;var oldPrefs=sessionPrefs;var oldPrefStore=preferenceStore;var oldScreens=presentScreens;
  var root=Path.Combine(VerificationFiles.Folder,"continuity");Directory.CreateDirectory(root);var done=new List<string>();
  async Task settle(int ms=0){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);if(ms>0)await Task.Delay(ms);UpdateLayout();}
  static Button key(DependencyObject at,string name)=>Within<Button>(at).First(b=>b.Shown()&&(b.Content as string==name||AutomationProperties.GetName(b)==name));
  void click(Button b){Must(b.IsEnabled&&b.Focusable,"reachable: "+(b.Content as string));b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
  async Task until(Func<bool> ready,string what){for(int i=0;i<200&&!ready();i++)await Task.Delay(25);Must(ready(),what);await settle();}
  Workspace words(Workspace w,Guid cue,string text)=>w with{Library=w.Library.Select(p=>p with{Cues=p.Cues.Select(c=>c.Id!=cue?c:c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Type==ShapeType.Text?e with{Value=text}:e).ToArray()}}).ToArray()}).ToArray()};
  try{
   // 1. A typo on screen.
   var show=Workspace.Demo() with{Name="Fictional Sunday"};LoadWorkspace(show,show.Playlists[0].Id);await settle(200);ManualTake(1);var live=engine.State;var cue=live.Current!.CueId;
   Must(!reviseBar.Shown(),"no notice while the draft matches");Rebase(words(doc,cue,"Brighter than the morning"));await settle(150);
   Must(ReferenceEquals(engine.State,live)&&reviseBar.Shown(),"the desk says the screen is behind and changes nothing");SaveWhole("continuity-live-edit.png");
   click(key(reviseBar,T("Update live slide")));await settle(150);
   Must(engine.State.Layers[Plane.Slide].Elements.Any(e=>e.Value=="Brighter than the morning")&&engine.State.TakeSerial==live.TakeSerial&&!reviseBar.Shown(),"one press puts the corrected words up without another take");done.Add("live correction");

   // 2. An unexpected error. The picture stays; the draft is copied.
   recovery=new RecoveryStore(Path.Combine(root,"Recovery"));var held=engine.State;faultGuard=new(()=>0);
   Must(ContainFault(new InvalidOperationException("Synthetic fault"),"check")&&ReferenceEquals(engine.State,held)&&state.Text.Contains("Synthetic fault"),"the desk carries on and says so");
   Must(FlushRecovery()&&recovery.Newest(recoverySession)?.Workspace.Library[0].Cues.Any(c=>c.Visual.Elements.Any(e=>e.Value=="Brighter than the morning"))==true,"unsaved work is copied after an error");
   Must(HealthRows().Any(r=>r.Name=="This computer"),"system health shows the computer");done.Add("contained error");

   // 3. Back after an interruption: saved file, unsaved change, same slide.
   var path=Path.Combine(root,"Fictional Sunday.presenter.json");var file=WorkspaceFiles.SaveAs(path,show,null,true);LoadWorkspace(file.Document,show.Playlists[0].Id);savedWorkspace=file;cleanDocument=doc;ResetRecovery(false);
   var session=recoverySession;Rebase(words(doc,cue,"An unsaved line"));MarkRecovery();Must(FlushRecovery(),"checkpoint");var pointer=CuePointer.From(engine.Sequence[2]);
   var place=new ServiceMarker(1,DateTimeOffset.UtcNow.AddMinutes(-2),playlist,session,path,show.Name,true,pointer,engine.Sequence[2].Title,engine.Sequence[2].Section,"Notes","Lyrics only",1,true);
   // A new process: nothing has been taken and the rehearsal demo is open.
   var began=engine;engine=new Engine(original);engine.Changed+=_=>Dispatcher.Invoke(Draw);LoadWorkspace(original,original.Playlists[0].Id);savedWorkspace=null;ResetRecovery(false);await settle(100);
   try{
    ResumePanel(place);await settle(100);var sheet=resumeSheet!;SaveWindow("continuity-restore.png",sheet);
    Must(key(sheet,T("Restore service")).IsDefault&&key(sheet,T("Not now")).IsCancel&&engine.State.Current==null,"Enter restores, Escape leaves everything alone");
    click(key(sheet,T("Restore service")));await until(()=>Within<TextBlock>(sheet).Any(t=>t.Text==T("Service restored")),"restore finished");SaveWindow("continuity-restored.png",sheet);
    Must(doc.Name==show.Name&&doc.Library[0].Cues.Any(c=>c.Visual.Elements.Any(e=>e.Value=="An unsaved line"))&&documentDirty,"the unsaved line is back and still marked unsaved");
    Must(savedWorkspace?.Path==path&&!requireNewWorkspaceFile,"Save goes to the same file because nobody changed it");
    Must(engine.State.Current==null&&engine.State.AudienceBlack&&engine.State.TakeSerial==0&&physicalRoutes.Count==0&&engine.ResumeIndex==2&&engine.State.StageLayout=="Notes"&&engine.State.Look=="Lyrics only","nothing is live; the place, stage layout and look are ready");
    sheet.Close();await settle(100);SaveWhole("continuity-ready.png");ManualNext();Must(engine.State.Current?.CueId==pointer.CueId&&engine.Cursor==2,"Next shows the slide that was live");
    // Someone saved the file elsewhere in the meantime: keep both.
    engine=new Engine(original);LoadWorkspace(original,original.Playlists[0].Id);WorkspaceFiles.Save(path,show with{Name="Changed elsewhere"},file.Hash);
    var said=await RestoreService(place);Must(savedWorkspace==null&&requireNewWorkspaceFile&&doc.Name==show.Name&&said!="","a changed original is protected by Save As");
    // The draft is gone. The saved file still opens and the loss is said.
    engine=new Engine(original);LoadWorkspace(original,original.Playlists[0].Id);said=await RestoreService(place with{RecoverySession=Guid.NewGuid()});Must(doc.Name=="Changed elsewhere"&&said.Contains(T("The unsaved changes could not be recovered.")),"a missing draft is reported, not hidden");
    var kept=doc;string refused="";try{await RestoreService(place with{RecoverySession=Guid.NewGuid(),WorkspacePath=Path.Combine(root,"Missing.presenter.json")});}catch(InvalidOperationException e){refused=e.Message;}Must(refused!=""&&ReferenceEquals(kept,doc),"nothing changes when nothing can be opened");
   }finally{resumeSheet?.Close();engine=began;}
   done.Add("interrupted service");

   // 4. A projector drops out and comes back.
   LoadWorkspace(show,show.Playlists[0].Id);await settle();var profile=new DisplayProfile(Guid.NewGuid(),"Synthetic auditorium",false,Look:"Full program");var open=outputs.Keys.ToHashSet();OpenOutput(false,null,null,profile);var window=outputs.Keys.Single(x=>!open.Contains(x));window.ShowInTaskbar=false;
   var monitor=new MonitorIdentity("SIMULATED-AUDIENCE",false,new(1920,0,1920,1080));var primary=new MonitorIdentity("SIMULATED-PRIMARY",true,new(0,0,1920,1080));physicalRoutes[window]=(monitor,false);destinations[window]=monitor.Device;routeHardware[window]="SIMULATED\\A";
   LostScreen[] room=[new(primary,"SIMULATED\\P")];presentScreens=()=>room;KeepAwake();Must(awake,"the computer is kept awake while a screen is open");
   Must(HoldSignOut()&&outputs.ContainsKey(window)&&state.Text.Contains("Windows"),"signing out waits for an open screen, and says why");
   HandleTopologyChange([primary],_=>null);await settle(100);KeepAwake();Must(!HoldSignOut(),"signing out goes ahead once no screen is open");signingOut=false;Must(!awake&&lossStrip.Shown()&&!lossReopenButton.Shown(),"the lost screen is named and cannot be reopened while it is gone");SaveWhole("continuity-screen-lost.png");
   room=[new(primary,"SIMULATED\\P"),new(monitor,"SIMULATED\\OTHER")];SyncReturnedDisplays();Must(!lossReopenButton.Shown(),"another monitor under the same name is not offered");
   room=[new(primary,"SIMULATED\\P"),new(monitor,"SIMULATED\\A")];SyncReturnedDisplays();await settle(100);Must(lossReopenButton.Shown()&&!outputs.Keys.Any(physicalRoutes.ContainsKey),"the returned monitor is offered and nothing opens by itself");SaveWhole("continuity-screen-back.png");
   LostOutput? asked=null;reopenOutput=l=>{asked=l;var had=outputs.Keys.ToHashSet();OpenOutput(l.Stage,null,l.Mask,l.Profile);var w=outputs.Keys.Single(x=>!had.Contains(x));w.ShowInTaskbar=false;physicalRoutes[w]=(l.Screen.Monitor,l.Stage);destinations[w]=l.Screen.Monitor.Device;};
   var picture=engine.State;click(lossReopenButton);await settle(200);Must(asked!=null,"the press asks for the screen: "+state.Text);Must(asked.Profile?.Id==profile.Id&&!asked.Stage,"with its own settings");Must(ReferenceEquals(picture,engine.State),"without a take");Must(!lossStrip.Shown(),"and the warning clears: "+lossNames.Text);
   foreach(var w in physicalRoutes.Keys.ToArray())w.Close();done.Add("returned screen");

   // 5. What the computer itself could do to a service.
   var issues=ComputerIssues(true,true);Must(issues.Length==2&&issues.All(i=>i.Severity==IssueSeverity.Warning)&&ComputerIssues(false,false).Length==0&&ComputerIssues().Length==0,"screen saver and battery are warned about");

   // 6. A new version, with an earlier folder beside it.
   var earlier=Path.Combine(root,"Earlier PaxCue");preferenceStore=new(Path.Combine(root,"New","session.json"));sessionPrefs=new(SetupComplete:false);
   new SessionPreferenceStore(Path.Combine(earlier,"Preferences","session.json")).Write(new(RestoreLast:true,Recent:[new(path,Guid.Empty)],Language:"es",HideMedia:true,SetupComplete:true));var before=File.ReadAllBytes(Path.Combine(earlier,"Preferences","session.json"));
   while(outputs.Count>0)outputs.Keys.First().Close();engine.Blackout();if(!engine.State.AudienceBlack)engine.Blackout();
   var guide=welcome=new WelcomeGuide(this,true,()=>[]);Present(guide.Sheet);await settle(100);Must(key(guide.Sheet,"Bring earlier settings…").IsEnabled,"the first page offers earlier settings");SaveWindow("continuity-welcome.png",guide.Sheet);
   guide.Earlier(PriorSettings.Read(earlier,root));await settle(100);Must(preferenceStore.Read().Recent is null or {Length:0},"nothing is written before the review");SaveWindow("continuity-earlier.png",guide.Sheet);
   click(key(guide.Sheet,"Use these settings"));await settle(100);SaveWindow("continuity-earlier-done.png",guide.Sheet);var now=preferenceStore.Read();
   Must(now is{RestoreLast:true,Language:"es",HideMedia:true,SetupComplete:true}&&now.Recent![0].Path==path&&before.SequenceEqual(File.ReadAllBytes(Path.Combine(earlier,"Preferences","session.json"))),"settings arrive and the earlier folder is untouched");
   guide.Sheet.Close();Must(preferenceStore.Read().Language=="es","closing setup afterwards keeps them");done.Add("earlier settings");
   return "continuity verified: "+string.Join(", ",done);
  }finally{
   welcome?.Sheet.Close();reopenOutput=null;presentScreens=oldScreens;displayLosses.Clear();ShowDisplayLosses();foreach(var w in physicalRoutes.Keys.ToArray())w.Close();faultGuard=new(()=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency);
   ObserveRecovery(true);recovery=oldStore;sessionPrefs=oldPrefs;preferenceStore=oldPrefStore;requireNewWorkspaceFile=oldNew;LoadWorkspace(original,was);savedWorkspace=oldSaved;cleanDocument=oldClean;RefreshDocumentTitle();
  }
 }
}
#endif
