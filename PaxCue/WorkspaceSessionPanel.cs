using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 SessionPreferences sessionPrefs=new();
 SessionPreferenceStore? preferenceStore;
 SavedWorkspace? savedWorkspace;
 Workspace? cleanDocument;
 bool requireNewWorkspaceFile;
 string? startupIssue;
 bool documentDirty=>!ReferenceEquals(doc,cleanDocument);
 void PrepareWorkspaceStartup(){
  // A two-process verification may exercise this real startup path, but only in its
  // own randomly named fixture directory beside the candidate. Never use a personal profile.
  if(verify){
   SelectTestLanguage();
   if(!PrepareLauncherFixture())return;
  }
  preferenceStore=new SessionPreferenceStore(Path.Combine(launcherProfile??Path.Combine(AppPlaces.Home,"Preferences"),"session.json"));
  sessionPrefs=preferenceStore.Read();
  // Persist a fresh profile’s chosen default on its first normal preference write.
  if(!verify&&sessionPrefs.Theme==null)sessionPrefs=sessionPrefs with{Theme=OperatorAppearance.Current};
  UseLanguage(sessionPrefs.Language);
  if(!verify)CheckWelcome();
  if(!sessionPrefs.RestoreLast||sessionPrefs.Recent?.FirstOrDefault() is not RecentWorkspace recent)return;
  if(verify&&!string.Equals(recent.Path,Path.Combine(launcherProfile!,"rehearsal.presenter.json"),StringComparison.OrdinalIgnoreCase)){
   startupIssue="The rehearsal requested a workspace outside its fixture.";return;
  }
  try{var snapshot=WorkspaceFiles.Open(recent.Path);doc=snapshot.Document;savedWorkspace=snapshot;}
  catch(Exception ex){startupIssue="Last workspace could not reopen: "+ex.Message+"; opened a blank rehearsal demo.";}
 }
 Guid InitialPlaylist()=>savedWorkspace!=null&&sessionPrefs.Recent?.FirstOrDefault() is RecentWorkspace recent&&doc.Playlists.Any(p=>p.Id==recent.Playlist)?recent.Playlist:doc.Playlists[0].Id;
 void InitWorkspaceSession(){
  cleanDocument=doc;
  RefreshDocumentTitle();
  if(startupIssue!=null)state.Text=startupIssue;
  if(verify)return;
  // A closed app never resumes a live cue, camera, output window, or scheduled transport.
  Closing+=BeforeClosing;
 }
 void BeforeClosing(object? sender,System.ComponentModel.CancelEventArgs args){
#if !MAC
   // A queued close on a newly responsive desk must not abort the neutral
   // writer between the independent deadline and the next dispatcher tick.
   if(streamRoutes.Where(r=>r.Live&&r.Watch!.Lost).ToArray() is {Length:>0} lost){args.Cancel=true;foreach(var route in lost)StopRoute(route);return;}
#endif
   if(importOperation!=null||nativeExport!=null){args.Cancel=true;CancelDocumentTransfer();return;}
   if(packageOperation!=null){args.Cancel=true;state.Text="A portable transfer is running. Wait or cancel it from File.";return;}
   if(CaptureDelaysClosing()){args.Cancel=true;return;}
   if(!ConfirmLeave(closing:true)){args.Cancel=true;return;}
   if(savedWorkspace!=null)RememberWorkspace(savedWorkspace.Path);
 }
 /// <summary>A recording that runs is finished first. What has not begun never begins: neither because the desk closes, nor while it asks about unsaved work.</summary>
 bool CaptureDelaysClosing(){
  pendingRecording=pendingStream=0; // Starts asked for by slides, also those the dispatcher has not come to. First, so that a stream that waits for the recording does not begin alone.
  // A stream started by hand. If one destination is being sent already, only the other one is given up.
  if(streamOpening){if(StreamSending)foreach(var route in streamRoutes.Where(r=>!r.Live).ToArray())StopRoute(route);else EndStreaming();}
  if(recorder!=null||recordingOpening||recordingEnding||nextFile!=null){if(recorder!=null||recordingStart!=null)EndRecording();state.Text=T("Wait for recording finalization before closing PaxCue.");return true;}
  if(streamOpening||streamEnding){state.Text=T("Wait for stream connection or finalization before closing.");return true;}
  return false;
 }
 void RefreshDocumentTitle(){
#if !PAX_CLASSIC
  SyncWorkspaceName();
#endif
  Title="PaxCue  |  "+doc.Name+(documentDirty?" *":"");}
 void StorePreferences(){
  if(preferenceStore==null||keepingPreferences||verify&&launcherProfile==null)return;
  try{preferenceStore.Write(sessionPrefs);}catch(Exception ex){state.Text="Workspace saved; session preferences were not written: "+ex.Message;}
 }
 // This thread also paces a recording and a stream. While one runs, the disk work of a save is done on another thread and this one goes on drawing.
 // The caller still gets its answer when the save has ended, as from a question on screen. Without a recording or stream nothing changes.
 // Nothing takes the place of the workspace meanwhile: every way to do so asks WorkspaceReady first.
 bool savingWorkspace,keepingPreferences;Func<string,Workspace,string?,SavedWorkspace> writeWorkspace=(path,show,hash)=>WorkspaceFiles.Save(path,show,hash);
 T SaveBeside<T>(Func<T> save){
  if(recorder==null&&liveStream==null)return save();
  bool before=savingWorkspace;savingWorkspace=true; // A setting can be written while a save still runs. That must not end the protection of the save.
  try{
   var task=Task.Run(save);var frame=new DispatcherFrame();task.ContinueWith(_=>Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(()=>frame.Continue=false)),TaskScheduler.Default);
   Dispatcher.PushFrame(frame);return task.GetAwaiter().GetResult();
  }finally{savingWorkspace=before;}
 }
 void RememberSaved(string path){sessionPrefs=sessionPrefs.Touch(path,playlist);KeepPreferences(saved:true);}
 /// <summary>For what may change while something is recorded or sent: the disk work is done beside, as for a save.</summary>
 void KeepPreferences(bool saved=false){
  if(preferenceStore is not {} store||keepingPreferences||verify&&launcherProfile==null)return; // One that is being kept looks for changes at its end.
  var prefs=sessionPrefs;
  keepingPreferences=true;
  try{SaveBeside(()=>{store.Write(prefs);return true;});}
  catch(Exception ex){state.Text=(saved?"Workspace saved; session":"Session")+" preferences were not written: "+ex.Message;}
  finally{keepingPreferences=false;}
  if(!ReferenceEquals(sessionPrefs,prefs))StorePreferences(); // A setting changed meanwhile. The newest must be the last one on disk.
 }
 void RememberWorkspace(string path){sessionPrefs=sessionPrefs.Touch(path,playlist);StorePreferences();}
 void AdoptSaved(SavedWorkspace snapshot){
  var remembered=(sessionPrefs.Recent??[]).FirstOrDefault(r=>string.Equals(r.Path,snapshot.Path,StringComparison.OrdinalIgnoreCase))?.Playlist;
  LoadWorkspace(snapshot.Document,remembered.HasValue&&snapshot.Document.Playlists.Any(p=>p.Id==remembered)?remembered.Value:snapshot.Document.Playlists[0].Id);
  savedWorkspace=snapshot;requireNewWorkspaceFile=false;cleanDocument=doc;ResetRecovery(false);RefreshDocumentTitle();RememberWorkspace(snapshot.Path);
  state.Text="Opened: "+snapshot.Path+" (live output unchanged)";
 }
 // Wall, classic Edit, Chart, Reflow and Plan stage changes outside doc.
 // Until the editor itself has settled, neither a clean title nor a successful
 // checkpoint proves it is safe to close or replace the workspace.
 bool WorkspaceReady(bool replacing){
  if(savingWorkspace){state.Text=T("The workspace is being saved. Try again in a moment.");return false;}
  if(!replacing&&ChartReadyForSave)return true;
  if(activeEditorMode==null||!replacing&&planner==null&&(modeSave==null||bibleMode!=null))return true;
  state.Text=T("Finish the open view first. Save or cancel your changes there, then try again.");
  if(!verify)MessageBox.Show(this,state.Text,T("Editor still open"),MessageBoxButton.OK,MessageBoxImage.Information);
  return false;
 }
 bool ConfirmLeave(bool closing=false){
  if(!WorkspaceReady(replacing:!closing))return false;
  if(verify||!documentDirty)return true;
  var answer=MayEdit&&!sundayView
   ?MessageBox.Show(this,T("Save your workspace changes before continuing?"),T("Unsaved workspace"),MessageBoxButton.YesNoCancel,MessageBoxImage.Question,yes:"Save",no:"Discard")
   :MessageBox.Show(this,T("This view cannot save the workspace. Keep a recovery copy and continue?"),T("Unsaved workspace"),MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel,yes:"Keep recovery copy");
  return CompleteLeave(answer);
 }
 bool CompleteLeave(MessageBoxResult answer){
  if(answer==MessageBoxResult.Yes)return SaveWorkspace(false)&&!documentDirty; // An edit made during the save is not in the file.
  if(answer is not (MessageBoxResult.No or MessageBoxResult.OK))return false;
  if(FlushRecovery())return true;
  if(!verify)MessageBox.Show(this,"The recovery checkpoint could not be saved. Save a separate copy before leaving the draft.","Draft not backed up",MessageBoxButton.OK,MessageBoxImage.Warning);
  return false;
 }
 bool CanWriteWorkspace(){
  if(MayEdit&&!sundayView)return true;
  state.Text=T("Saving requires Full view and permission to edit.");
  return false;
 }
 bool SaveWorkspace(bool asCopy,bool conflictCopy=false){
  if(!CanWriteWorkspace()||!WorkspaceReady(replacing:false))return false;
  try{
   var before=savedWorkspace;var show=doc;SavedWorkspace saved;
   if(!asCopy&&before!=null){
    try{saved=SaveBeside(()=>writeWorkspace(before.Path,show,before.Hash));}
    catch(WorkspaceConflictException ex){
     state.Text=ex.Message;
     if(verify)return false;
     MessageBox.Show(this,ex.Message,T("Save a separate copy"),MessageBoxButton.OK,MessageBoxImage.Warning);
     return SaveWorkspace(true,conflictCopy:true);
    }
   }else{
    bool fresh=requireNewWorkspaceFile||conflictCopy;
    string name=string.Concat(doc.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
    var f=new SaveFileDialog{InitialDirectory=WorkspaceDirectory(),Filter="PaxCue|*.presenter.json",FileName=name+(fresh?" - "+T("Copy"):"")+".presenter.json",OverwritePrompt=!fresh,Title=fresh?T("Save As needs a new filename to protect the original."):T("Save workspace")};
    if(f.ShowDialog(this)!=true||!CanWriteWorkspace()||!WorkspaceReady(replacing:false))return false;
    show=doc;var target=f.FileName;before=savedWorkspace;saved=SaveBeside(()=>WorkspaceFiles.SaveAs(target,show,before,fresh));
   }
   savedWorkspace=saved;requireNewWorkspaceFile=false;cleanDocument=show;ResetRecovery(documentDirty);RefreshDocumentTitle();state.Text="Workspace saved: "+saved.Path;RememberSaved(saved.Path);return true;
  }catch(Exception ex){
   var message=T(ex.Message);state.Text="Save failed: "+message;
   if(!verify)MessageBox.Show(this,message,"Workspace not saved",MessageBoxButton.OK,MessageBoxImage.Error);
   return false;
  }
 }
 void SaveAs()=>SaveWorkspace(true);
 void OpenWorkspacePath(string path){
  // Validate before asking to leave; an invalid file never changes the current draft.
  var snapshot=WorkspaceFiles.Open(path);if(!ConfirmLeave())return;AdoptSaved(WorkspaceFiles.Open(snapshot.Path));
 }
 void OpenRecent(){
  var panel=new StackPanel{Margin=new Thickness(20)};
  var w=Dialog("Recent workspaces",panel,710,480);
  var intro=TransferInfo(T("Only the draft changes. Live output stays unchanged."));panel.Children.Add(intro);
  var list=TransferList("Recent workspaces",254);
  panel.Children.Add(list);
  var empty=TransferTitle(T("No recent workspaces"));panel.Children.Add(empty);
  var open=Primary(Btn("Open selected",()=>{
   if(list.SelectedItem is not TransferFile r)return;
   w.Close();OpenWorkspacePath(r.Path);
  }));
  Button forget=null!;
  forget=Btn("Remove from recent",()=>{
   if(list.SelectedItem is not TransferFile r)return;
   var index=list.SelectedIndex;
   sessionPrefs=sessionPrefs.Forget(r.Path);StorePreferences();redraw(index);
  });
  forget.ToolTip=T("The file stays on this computer.");
  var browse=Btn("Browse for workspace…",()=>{w.Close();Open();});
  var close=Btn("Close",w.Close);close.IsCancel=true;
  panel.Children.Add(TransferActions(open,forget,browse,close));
  void redraw(int index){
   list.ItemsSource=(sessionPrefs.Recent??[]).Select(r=>new TransferFile(r.Path)).ToArray();
   list.SelectedIndex=Math.Min(index,list.Items.Count-1);
   bool any=list.Items.Count>0;open.IsEnabled=forget.IsEnabled=any;
   open.Visibility=forget.Visibility=list.Visibility=intro.Visibility=any?Visibility.Visible:Visibility.Collapsed;
   empty.Visibility=any?Visibility.Collapsed:Visibility.Visible;
   if(any)list.ScrollIntoView(list.SelectedItem);
  }
  list.SelectionChanged+=(_,_)=>{open.IsEnabled=forget.IsEnabled=list.SelectedItem!=null;};
  redraw(0);
  w.Loaded+=(_,_)=>{if(list.Items.Count>0)list.Focus();else browse.Focus();};
#if !MAC
  list.PreviewKeyDown+=(_,e)=>{
   if(e.Key!=System.Windows.Input.Key.Enter||!open.IsEnabled||list.SelectedItem==null)return;
   e.Handled=true;open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  };
  list.MouseDoubleClick+=(_,e)=>{
   if(e.OriginalSource is DependencyObject origin&&ItemsControl.ContainerFromElement(list,origin) is ListBoxItem&&open.IsEnabled)
    open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  };
#endif
  w.ShowDialog();
 }
 void LoadDetached(Workspace v,Guid chosen,bool requireNewFile=false){
  LoadWorkspace(v,chosen);savedWorkspace=null;requireNewWorkspaceFile=requireNewFile;cleanDocument=null;ResetRecovery(true);RefreshDocumentTitle();
 }
 void NewWorkspace(){RequireEditing();
  string? name=Prompt("Workspace name","New show");if(string.IsNullOrWhiteSpace(name)||!ConfirmLeave())return;
  var fresh=Workspace.Demo() with{Name=name.Trim(),Library=[],Playlists=[new Studio.Core.Playlist(Guid.NewGuid(),"Service",[])],Macros=[]};
  LoadDetached(fresh,fresh.Playlists[0].Id);state.Text="New workspace; live program unchanged.";
 }
}
