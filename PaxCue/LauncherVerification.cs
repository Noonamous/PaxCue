using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 string? launcherProfile;
 bool PrepareLauncherFixture(){
  var args=Environment.GetCommandLineArgs();
  bool create=args.Contains("--launch-create");
  if(!verify||create==args.Contains("--launch-return"))return false;
  var token=args.FirstOrDefault(a=>a.StartsWith("--launch-id=",StringComparison.Ordinal));
  if(token==null||!Guid.TryParseExact(token["--launch-id=".Length..],"N",out var id))return false;
  var path=Path.Combine(AppContext.BaseDirectory,"operator-rehearsal-"+id.ToString("N"));
  try{
   if(create){
    if(Directory.Exists(path))return false;
    Directory.CreateDirectory(path);
   }
   if(!Directory.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
   foreach(var file in new[]{"session.json","rehearsal.presenter.json"}){
    var item=Path.Combine(path,file);
    if(File.Exists(item)&&(File.GetAttributes(item)&FileAttributes.ReparsePoint)!=0)return false;
   }
   launcherProfile=path;return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 // Two separate invocations through the operator's actual launcher. Neither invocation
 // can inherit this machine's preferences, recovery folder, endpoints or last-open file.
 async Task<string> VerifyLauncherSession(){
  if(!verify||launcherProfile==null)throw new InvalidOperationException("Use a fresh --launch-id GUID and launch-create before launch-return.");
  var path=Path.Combine(launcherProfile,"rehearsal.presenter.json");
  recovery=new RecoveryStore(Path.Combine(launcherProfile,"Recovery"));
  async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();}
  void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Launcher rehearsal failed • "+what+" • "+state.Text);}
  void standby(){
   var s=engine.State;
   check(s.AudienceBlack&&s.Current==null&&s.TakeSerial==0&&s.Layers.Count==0&&s.StageMessage==""&&outputs.Count==0,
    "startup must leave every output off and every public and private layer blank");
   check(!calendarArmed&&!autoFollow.Armed&&!deviceRouter.Armed&&runner?.Phase==RunPhase.Stopped&&!mtcChase&&
    cueRecording==null&&cueStream==null&&recorder==null&&liveStream==null&&ndi==null&&media.VideoCount==0&&!media.AudioPlaying&&!audioInput.Running,
    "startup must not arm automation, capture, devices or media");
  }
  await settle();standby();
  if(Environment.GetCommandLineArgs().Contains("--launch-create")){
   var generated=SampleService();
   var selected=generated.Playlists[0].Id;
   var prepared=generated with{Name="Evening rehearsal",Playlists=[generated.Playlists[1],generated.Playlists[0]]};
   var first=WorkspaceFiles.Save(path,prepared,null);
   sessionPrefs=new SessionPreferences(RestoreLast:true).Touch(path,selected);
   AdoptSaved(first);SetlistView();await settle();standby();
   check(playlist==selected&&engine.Sequence.Count>=10,"service selected rather than the empty template");
   check(DispatchOperatorKey(Key.PageDown,ModifierKeys.None,false,OperatorInputFocus.Show)&&engine.Cursor==0,"first clicker advance");
   Press(Host,"Take the next slide");await settle();
   check(engine.Cursor==1&&engine.State.TakeSerial==2,"toolbar advances exactly one cue");
   var live=engine.State;
   Rebase(doc with{Name="Saved rehearsal"});
   check(documentDirty&&DispatchOperatorKey(Key.S,ModifierKeys.Control,false,OperatorInputFocus.Show)&&!documentDirty,"Ctrl+S commits the edited workspace");
   check(WorkspaceFiles.Open(path).Document.Name=="Saved rehearsal"&&ReferenceEquals(engine.State,live),"save never changes live output");
   var hash=WorkspaceFiles.Hash(path);
   Rebase(doc with{Name="Recovered rehearsal"});
   check(FlushRecovery()&&recovery.Catalog().Entries.Length==1&&WorkspaceFiles.Hash(path)==hash,"write a separate recovery generation");
   check(DispatchOperatorKey(Key.F8,ModifierKeys.None,false,OperatorInputFocus.Editing)&&engine.State.AudienceBlack,"blackout from text entry");
   // Leave a real unsaved draft and an in-memory allowance. Neither may be auto-taken or armed on return.
   cueRecording=new(launcherProfile,false,recordingTarget);
   await settle();SaveVisual("launcher-before-exit.png",Host);
   return $"Process {Environment.ProcessId} saved and checkpointed {engine.Sequence.Count} cues via the service UI. Clicker, next button, Ctrl+S and F8 passed. Disk SHA-256 {hash}.";
  }
  check(startupIssue==null&&savedWorkspace?.Path==path&&doc.Name=="Saved rehearsal"&&!documentDirty,"reopen only the saved version on process restart");
  check(playlist==doc.Playlists[1].Id&&sessionPrefs.RestoreLast,"restore the chosen service and its selection");
  var identity=engine.Sequence.Select(CuePointer.From).ToArray();
  var originalHash=WorkspaceFiles.Hash(path);
  await settle();SaveVisual("launcher-reopened.png",Host);
  var entry=recovery.Catalog().Entries.First(e=>e.BaseHash==originalHash&&e.SourcePath==path);
  check(entry.BaseHash==originalHash&&entry.SourcePath==path,"checkpoint provenance");
  var restored=recovery.Open(entry);LoadDetached(restored.Workspace,restored.Descriptor.Playlist,requireNewFile:true);
  check(doc.Name=="Recovered rehearsal"&&savedWorkspace==null&&requireNewWorkspaceFile&&documentDirty&&
   identity.SequenceEqual(engine.Sequence.Select(CuePointer.From))&&WorkspaceFiles.Hash(path)==originalHash,"detached recovery and repeated occurrence identity");
  standby();
  check(DispatchOperatorKey(Key.PageDown,ModifierKeys.None,false,OperatorInputFocus.Show)&&engine.State.TakeSerial==1,"first explicit cue after recovery");
  await settle();SaveVisual("launcher-recovered.png",Host);
  return $"Process {Environment.ProcessId} reopened the chosen service in standby, restored {identity.Length} exact occurrences separately and took one explicit cue. Original SHA-256 {originalHash}.";
 }
}
