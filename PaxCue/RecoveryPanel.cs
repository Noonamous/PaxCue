using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 RecoveryStore? recovery;
 bool recoveryDirty,recoveryFailed;
 long recoveryRevision;
 Guid recoverySession=Guid.NewGuid();
 DateTimeOffset lastRecovery=DateTimeOffset.MinValue;
 sealed record RecoveryWork(Workspace Document,RecoveryContext Context,long Revision,Task<string> Write);
 RecoveryWork? recoveryWork;
 bool recoveryReviewing;
 void InitRecovery(){if(!verify)recovery=new RecoveryStore(Path.Combine(AppPlaces.Home,"Recovery"));}
 void MarkRecovery(){if(recovery!=null){recoveryRevision++;recoveryDirty=true;}}
 void ResetRecovery(bool dirty){recoveryFailed=false;recoverySession=Guid.NewGuid();recoveryRevision++;recoveryDirty=dirty;lastRecovery=DateTimeOffset.MinValue;}
 RecoveryContext CaptureRecoveryContext(){
  var saved=savedWorkspace;var local=saved!=null&&SessionPreferences.Local(saved.Path);
  return new(recoverySession,playlist,local?saved!.Path:null,local?saved!.Hash:null);
 }
 bool ObserveRecovery(bool wait=false){
  var work=recoveryWork;if(work==null)return true;if(!work.Write.IsCompleted&&!wait)return true;
  recoveryWork=null;
  try{
   work.Write.GetAwaiter().GetResult();
   if(work.Context.Session==recoverySession)recoveryFailed=false;
   if(work.Revision==recoveryRevision&&work.Context.Session==recoverySession&&ReferenceEquals(doc,work.Document))recoveryDirty=false;
   return true;
  }catch(Exception ex){if(work.Context.Session==recoverySession)recoveryFailed=true;state.Text="Recovery checkpoint failed: "+ex.Message;return false;}
 }
 void RecoveryTick(){
  if(recovery==null)return;ObserveRecovery();
  if(!recoveryDirty||recoveryWork!=null||DateTimeOffset.UtcNow-lastRecovery<TimeSpan.FromSeconds(30))return;
  StartRecovery();
 }
 void StartRecovery(){
  if(recovery==null||recoveryWork!=null)return;
  var store=recovery;var captured=doc;var context=CaptureRecoveryContext();var revision=recoveryRevision;
  lastRecovery=DateTimeOffset.UtcNow;
  recoveryWork=new(captured,context,revision,Task.Run(()=>store.Checkpoint(captured,context)));
 }
 // Explicit discard/close/remove is the only time we join an in-flight recovery write.
 // The normal presentation clock must never serialize or flush a checkpoint in its dispatcher tick.
 bool FlushRecovery(bool force=false){
  if(recovery==null)return verify||!recoveryDirty;
  ObserveRecovery(true);
  if(!force&&!recoveryDirty)return true;
  StartRecovery();return ObserveRecovery(true);
 }
 async void RestoreRecovery(){
  if(recovery==null||recoveryReviewing)return;
  if(activeEditorMode!=null){state.Text="Save or cancel the current slide editor before restoring recovery.";return;}
  var store=recovery;recoveryReviewing=true;
  try{
   var session=recoverySession;var source=doc;
   state.Text=T("Checking saved drafts…");var catalog=await Task.Run(store.Catalog);
   if(!IsLoaded||store!=recovery||session!=recoverySession||!ReferenceEquals(doc,source)||activeEditorMode!=null){
    state.Text=T("The workspace changed. Review recovery drafts again when ready.");return;
   }
#if MAC
   RecoveryDialog(store,catalog);
#else
   await ReviewSavedDrafts(store,catalog);
#endif
  }
  catch(Exception e){state.Text="Recovery review failed: "+e.Message;}finally{recoveryReviewing=false;}
 }
#if MAC
 void RecoveryDialog(RecoveryStore store,RecoveryCatalog catalog,bool verification=false){
  if(catalog.Entries.Length==0){state.Text="No valid recovery file found. Unreadable files were left untouched.";return;}
  var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Review recovery drafts",panel,780,640);
  var warning=Small("These are historical local checkpoints, not proof of an unsaved crash. Opening creates a detached draft: the original workspace file and current live program stay unchanged. Save As to keep the recovered draft.",12);warning.TextWrapping=TextWrapping.Wrap;panel.Children.Add(warning);
  panel.Children.Add(Label("Recovery generations"));
  var list=new ListBox{ItemsSource=catalog.Entries,DisplayMemberPath="Label",Height=190};panel.Children.Add(list);
  var details=Small("",12);details.TextWrapping=TextWrapping.Wrap;details.Margin=new Thickness(0,7,0,7);panel.Children.Add(details);
  var status=Small(catalog.Skipped>0?$"{catalog.Skipped} unreadable generation(s) were skipped and preserved.":"Verified local recovery generations.",12);status.TextWrapping=TextWrapping.Wrap;panel.Children.Add(status);
  void inspect(){
   if(list.SelectedItem is not RecoveryDescriptor entry)return;
   details.Text=$"{entry.Name}\n{entry.Presentations} presentations    {entry.Slides} slides\nCaptured: {entry.Captured.ToLocalTime():yyyy-MM-dd HH:mm:ss}\nSource: {entry.SourcePath??"Detached draft / source not recorded"}\n"+(entry.Legacy?"Legacy checkpoint: first playlist will be selected.":"Recorded playlist will be restored. Integrity digest will be rechecked before opening.");
   if(savedWorkspace!=null&&entry.SourcePath!=null&&string.Equals(savedWorkspace.Path,entry.SourcePath,StringComparison.OrdinalIgnoreCase))details.Text+="\nThis is the current workspace. Its saved file stays unchanged.";
  }
  list.SelectionChanged+=(_,_)=>inspect();list.SelectedIndex=0;
  var row=new WrapPanel();panel.Children.Add(row);
  var restore=Btn("Open selected as separate draft",()=>{
   if(list.SelectedItem is not RecoveryDescriptor entry)return;
   try{var item=store.Open(entry);if(!ConfirmLeave())return;LoadDetached(item.Workspace,item.Descriptor.Playlist,requireNewFile:true);state.Text="Recovered separate draft: "+item.Workspace.Name+". "+T("Save As needs a new filename to protect the original.");w.Close();}
   catch(Exception ex){status.Text=ex.Message;}
  });row.Children.Add(restore);row.Children.Add(Btn("Cancel",w.Close));
  if(verification){
   w.Opacity=0;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();list.SelectedIndex=catalog.Entries.Length-1;w.UpdateLayout();
   if(w.Content is FrameworkElement visual)SaveVisual("recovery-review.png",visual);
   restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(w.Shown())throw new InvalidOperationException("Recovery selection did not open.");
  }else w.ShowDialog();
 }
 Task<string> CheckRecovery()=>Task.FromResult(VerifyRecoveryReview());
 string VerifyRecoveryReview(){
#else
 async Task<string> CheckRecovery(){
#endif
  var original=doc;var oldPlaylist=playlist;var originalNew=requireNewWorkspaceFile;var originalSaved=savedWorkspace;var originalClean=cleanDocument;var oldStore=recovery;var oldDirty=recoveryDirty;var originalSession=recoverySession;var originalRevision=recoveryRevision;var oldTime=lastRecovery;var live=engine.State;
  var location=Path.Combine(VerificationFiles.Folder,"Recovery-proof-"+Guid.NewGuid().ToString("N"));var store=new RecoveryStore(location);
  try{
   var first=Workspace.Demo() with{Name="Recovered rehearsal draft"};var secondPlaylist=new Playlist(Guid.NewGuid(),"Recovery target",[]);
   first=first with{Playlists=[..first.Playlists,secondPlaylist]};
   store.Checkpoint(first,new(Guid.NewGuid(),secondPlaylist.Id));store.Checkpoint(first with{Name="Newer checkpoint"},new(Guid.NewGuid(),first.Playlists[0].Id));
   recovery=store;
#if MAC
   RecoveryDialog(store,store.Catalog(),true);
#else
   if(!verify)throw new InvalidOperationException("A recovery fixture requires an isolated test session.");
   var changed=store.Checkpoint(first with{Name="Updated elsewhere"},new(Guid.NewGuid(),first.Playlists[0].Id));
   var catalog=store.Catalog();
   // A writer has replaced the exact file the operator originally reviewed.
   if(catalog.Entries[0].Path!=changed||Path.GetDirectoryName(changed)!=location)
    throw new InvalidOperationException("Unexpected test recovery location.");
   File.AppendAllText(changed," ");
   await ReviewSavedDrafts(store,catalog,true);
#endif
   if(savedWorkspace!=null||doc.Name!=first.Name||playlist!=secondPlaylist.Id||engine.State!=live||!documentDirty)throw new InvalidOperationException("Recovery dialog did not restore the selected historical detached draft and playlist safely.");
   // Check background completion from an older captured revision cannot clear a newer draft.
   StartRecovery();var oldWork=recoveryWork??throw new InvalidOperationException("Recovery worker not started");
   Rebase(doc with{Name="Newer edit during checkpoint"});oldWork.Write.GetAwaiter().GetResult();ObserveRecovery();
   if(!recoveryDirty||doc.Name!="Newer edit during checkpoint")throw new InvalidOperationException("Old recovery completion cleared a newer change.");
   if(!FlushRecovery()||recoveryDirty||store.Latest()?.Workspace.Name!="Newer edit during checkpoint"||engine.State!=live)throw new InvalidOperationException("Recovery did not save the newest draft without altering live.");
   return "actual recovery history review, detached playlist selection, old-writer/new-draft isolation and final checkpoint verified"
#if !MAC
    +", selected row and playlist synchronized, changed file rejected and refresh requires a new selection"
#endif
    ;
  }finally{
   ObserveRecovery(true);recovery=oldStore;requireNewWorkspaceFile=originalNew;savedWorkspace=originalSaved;cleanDocument=originalClean;LoadWorkspace(original,oldPlaylist);recoveryDirty=oldDirty;recoverySession=originalSession;recoveryRevision=originalRevision;lastRecovery=oldTime;RefreshDocumentTitle();
  }
 }
}