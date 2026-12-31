using System.IO;
using System.Threading;
using System.Windows;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Takes no pictures. It only makes the desk behave as during a recording.
 sealed class IdleRecorder:IProgramRecorder{public int Frames=>0;public void AddFrame(byte[] bgr){}public void Finish(){}public void Dispose(){}}
 // Ctrl+S during a recording, with a disk that does not answer until the window's thread has shown that it goes on.
 void VerifySaveDuringRecording(){
  if(recorder!=null||liveStream!=null||savedWorkspace is not {} start)throw new InvalidOperationException("The save check needs an idle desk and a saved workspace");
  var real=writeWorkspace;var live=engine.State;using var disk=new ManualResetEventSlim();bool wentOn=false,refused=false,still=false,onWindow=true;
  try{
   recorder=new IdleRecorder();Rebase(doc with{Name="Saved while recording"});
   writeWorkspace=(path,show,hash)=>{onWindow=Dispatcher.CheckAccess();disk.Wait(TimeSpan.FromSeconds(20));return real(path,show,hash);};
   Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
    if(disk.IsSet||!savingWorkspace)return; // The save held this thread up. The check has failed by now.
    wentOn=true;
    try{refused=!SaveWorkspace(false)&&!ConfirmLeave()&&!ConfirmLeave(closing:true);SaveBeside(()=>true);still=savingWorkspace;Rebase(doc with{Name="Edited during the save"});}finally{disk.Set();}
   }));
   bool saved=SaveWorkspace(false);var file=WorkspaceFiles.Open(start.Path);
   if(!saved||!wentOn||!refused||!still||onWindow||savingWorkspace||file.Document.Name!="Saved while recording"||savedWorkspace?.Hash!=file.Hash||doc.Name!="Edited during the save"||!documentDirty||engine.State!=live)
    throw new InvalidOperationException($"Saving during a recording: saved {saved}, window went on {wentOn}, second save and close refused {refused}, still protected after another write {still}, on the window's thread {onWindow}, later edit kept {documentDirty}");
   writeWorkspace=(_,_,_)=>throw new IOException("Synthetic full disk");
   if(SaveWorkspace(false)||savingWorkspace||!documentDirty||savedWorkspace?.Hash!=file.Hash||WorkspaceFiles.Hash(start.Path)!=file.Hash)throw new InvalidOperationException("A failed save during a recording did not keep the draft and the file");
  }finally{disk.Set();recorder=null;writeWorkspace=real;}
  if(!SaveWorkspace(false)||documentDirty||WorkspaceFiles.Open(start.Path).Document.Name!="Edited during the save")throw new InvalidOperationException("The next save did not keep the later edit");
 }
 string VerifyWorkspaceSession(){
  var previous=doc;var previousPlaylist=playlist;var oldPrefs=sessionPrefs;var priorSaved=savedWorkspace;var priorClean=cleanDocument;var live=engine.State;
  var previousPerson=person;var previousNewFile=requireNewWorkspaceFile;
  string path=Path.Combine(VerificationFiles.Folder,"Workspace-session-proof-"+Guid.NewGuid().ToString("N")+".presenter.json");
  try{
   var empty=Workspace.Demo() with{Name="Fresh show",Library=[],Playlists=[new Playlist(Guid.NewGuid(),"New service",[])],Macros=[]};
   var saved=WorkspaceFiles.Save(path,empty,null);AdoptSaved(saved);
   if(documentDirty||engine.Sequence.Count!=0||engine.State!=live||doc.Name!="Fresh show")throw new InvalidOperationException("Actual workspace open changed live output or failed to load empty show");
   OpenPlanner();var plan=planner??throw new InvalidOperationException("Planner did not open");
   plan.AddSection("Staged change");
   if(documentDirty||ConfirmLeave(closing:true)||ConfirmLeave()||SaveWorkspace(false)||activeEditorMode==null||plan.Current.Sections?.Single().Name!="Staged change"||WorkspaceFiles.Hash(path)!=saved.Hash||engine.State!=live)throw new InvalidOperationException("A staged plan could be lost during save, close or replacement");
   plan.Save();
   if(!documentDirty||doc.Playlists[0].Sections?.Single().Name!="Staged change"||CompleteLeave(MessageBoxResult.Cancel)||CompleteLeave(MessageBoxResult.None)||engine.State!=live)throw new InvalidOperationException("Cancel did not preserve the edited draft");
   var runner=new OperatorAccount("Fixture runner",OperatorRole.RunService,new string('0',32),new string('0',64));person=runner;sessionPrefs=sessionPrefs with{People=[runner]};
   if(SaveWorkspace(false)||SaveWorkspace(true)||WorkspaceFiles.Hash(path)!=saved.Hash||!documentDirty)throw new InvalidOperationException("Run-only role could overwrite a workspace");
   person=previousPerson;sessionPrefs=oldPrefs;
   Rebase(doc with{Name="Draft edit"});
   if(!documentDirty||!Title.EndsWith(" *")||engine.State!=live)throw new InvalidOperationException("Dirty title or draft/live isolation failed");
   var source=Path.Combine(VerificationFiles.Folder,"Folder-review-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(source);string media=Path.Combine(source,"Sound check.wav");
   try{
    File.WriteAllBytes(media,[1,2,3,4]);
    var deck=new MediaPlaylist(Guid.NewGuid(),"Sound check",true,false,[],Folder:source);
    var review=WorkspacePackage.PrepareExport(doc with{MediaPlaylists=[deck]});
    if(ReviewPortableExport(review)||!ReviewPortableExport(review,true)||engine.State!=live||doc.MediaPlaylists?.Length>0)throw new InvalidOperationException("Cancel or approve changed the original workspace or live program.");
   }finally{if(File.Exists(media))File.Delete(media);if(!Directory.EnumerateFileSystemEntries(source).Any())Directory.Delete(source);}
   var changed=WorkspaceFiles.Save(saved.Path,doc,saved.Hash);AdoptSaved(changed);
   if(documentDirty||doc.Name!="Draft edit"||engine.State!=live)throw new InvalidOperationException("Actual workspace save/reopen failed");
   VerifySaveDuringRecording();
   LoadDetached(empty,empty.Playlists[0].Id,requireNewFile:true);
   if(savedWorkspace!=null||!requireNewWorkspaceFile||!documentDirty||engine.State!=live)throw new InvalidOperationException("Detached recovery/package must not silently target previous save");
   return "workspace save/conflict checks, saving beside a recording, staged plan close and replace guards, cancellation, run-only saves, recent preferences and detached recovery isolation verified";
  }finally{
   if(activeEditorMode!=null)CloseMode();person=previousPerson;requireNewWorkspaceFile=previousNewFile;sessionPrefs=oldPrefs;savedWorkspace=priorSaved;cleanDocument=priorClean;LoadWorkspace(previous,previousPlaylist);RefreshDocumentTitle();if(File.Exists(path))File.Delete(path);
  }
 }
}
