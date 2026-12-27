using System.IO;
using System.Windows;
using System.Windows.Controls;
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
  sessionPrefs=preferenceStore.Read();UseLanguage(sessionPrefs.Language);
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
  Closing+=(_,args)=>{
   if(importOperation!=null||nativeExport!=null){args.Cancel=true;CancelDocumentTransfer();return;}
   if(packageOperation!=null){args.Cancel=true;state.Text="A portable transfer is running. Wait or cancel it from File.";return;}if(recorder!=null||recordingOpening||recordingEnding){args.Cancel=true;if(recorder!=null)StopRecording();state.Text="Wait for recording finalization before closing PaxCue.";return;}if(streamOpening||streamEnding){args.Cancel=true;state.Text="Wait for stream connection or finalization before closing.";return;}
   if(!ConfirmLeave(closing:true)){args.Cancel=true;return;}
   if(savedWorkspace!=null)RememberWorkspace(savedWorkspace.Path);
  };
 }
 void RefreshDocumentTitle(){Title="PaxCue  |  "+doc.Name+(documentDirty?" *":"");}
 void StorePreferences(){
  if(preferenceStore==null||verify&&launcherProfile==null)return;
  try{preferenceStore.Write(sessionPrefs);}catch(Exception ex){state.Text="Workspace saved; session preferences were not written: "+ex.Message;}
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
  if(answer==MessageBoxResult.Yes)return SaveWorkspace(false);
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
   if(!asCopy&&savedWorkspace!=null){
    try{savedWorkspace=WorkspaceFiles.Save(savedWorkspace.Path,doc,savedWorkspace.Hash);}
    catch(WorkspaceConflictException ex){
     state.Text=ex.Message;
     if(verify)return false;
     MessageBox.Show(this,ex.Message,T("Save a separate copy"),MessageBoxButton.OK,MessageBoxImage.Warning);
     return SaveWorkspace(true,conflictCopy:true);
    }
   }else{
    bool fresh=requireNewWorkspaceFile||conflictCopy;
    string name=string.Concat(doc.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
    var f=new SaveFileDialog{Filter="PaxCue|*.presenter.json",FileName=name+(fresh?" - "+T("Copy"):"")+".presenter.json",OverwritePrompt=!fresh,Title=fresh?T("Save As needs a new filename to protect the original."):T("Save workspace")};
    if(f.ShowDialog(this)!=true||!CanWriteWorkspace()||!WorkspaceReady(replacing:false))return false;
    savedWorkspace=WorkspaceFiles.SaveAs(f.FileName,doc,savedWorkspace,fresh);
   }
   requireNewWorkspaceFile=false;cleanDocument=doc;ResetRecovery(false);RefreshDocumentTitle();state.Text="Workspace saved: "+savedWorkspace.Path;RememberWorkspace(savedWorkspace.Path);return true;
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
 void SessionSettings(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Workspace preferences",panel,600,460);
  var restore=new CheckBox{Content=T("Reopen the last workspace at startup"),IsChecked=sessionPrefs.RestoreLast,Foreground=TextMain};
  panel.Children.Add(restore);
  panel.Children.Add(Note("The program starts blank. Outputs, input devices, media and automation stay off. Recover unsaved work from File."));
  panel.Children.Add(Heading("Language"));
  var languages=Languages();
  var language=new ComboBox{ItemsSource=languages,ItemTemplate=NamedTemplate("Name"),SelectedItem=languages.FirstOrDefault(l=>l.Id==sessionPrefs.Language)??languages[0],Margin=new Thickness(0,0,0,4)};
  System.Windows.Automation.AutomationProperties.SetName(language,T("Language"));
  panel.Children.Add(language);
  panel.Children.Add(Note("Restart PaxCue to change the language. Untranslated controls stay in English."));
  var church=new CheckBox{Content=T("Hide Bible, CCLI and chord tools"),IsChecked=sessionPrefs.HideChurchTools,Foreground=TextMain,Margin=new Thickness(0,6,0,6)};panel.Children.Add(church);
  var apply=Primary(Btn("Apply preferences",()=>{
   sessionPrefs=sessionPrefs with{RestoreLast=restore.IsChecked==true,Language=((LanguageChoice)language.SelectedItem).Id,HideChurchTools=church.IsChecked==true};
   StorePreferences();w.Close();
  }));
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;
  panel.Children.Add(TransferActions(apply,cancel));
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
