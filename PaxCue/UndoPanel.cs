using Studio.Core;
using System.Windows.Input;
using System.Windows.Controls;
namespace PresenterStudio;
public partial class MainWindow{
 readonly DraftHistory history=new(40);Guid committedPlaylist;
 void ApplyDraft(Workspace v,Guid chosen,OrderShift? shift=null){
  v.Validate();if(!v.Playlists.Any(x=>x.Id==chosen))chosen=v.Playlists.FirstOrDefault()?.Id??throw new InvalidOperationException("Workspace has no playlist");
  StopAutomation();deviceRouter.Disarm();playlist=chosen;committedPlaylist=chosen;engine.LoadDraft(v,playlist,shift);doc=v;WithdrawChangedApprovals();MarkRecovery();Refresh();RefreshDocumentTitle();
 }
 void LoadWorkspace(Workspace v,Guid chosen){ForgetCueCapture();mediaSession++;importOperation?.Cancel();CancelStalePackageImport();ApplyDraft(v,chosen);history.Reset();}
 void UndoDraft(){RequireEditing();var r=history.Undo(new(doc,committedPlaylist));if(r!=null){ApplyDraft(r.Workspace,r.Playlist,r.Order);state.Text="Undid draft change; live output unchanged.";}}
 void RedoDraft(){RequireEditing();var r=history.Redo(new(doc,committedPlaylist));if(r!=null){ApplyDraft(r.Workspace,r.Playlist,r.Order);state.Text="Redid draft change; live output unchanged.";}}
 bool ApplyUndoShortcut(KeyEventArgs e){
  if(Keyboard.FocusedElement is TextBox or ComboBox)return false;
  if((Keyboard.Modifiers&ModifierKeys.Control)==0)return false;
  if(e.Key==Key.Z){Attempt((Keyboard.Modifiers&ModifierKeys.Shift)!=0?RedoDraft:UndoDraft);return true;}
  if(e.Key==Key.Y){Attempt(RedoDraft);return true;}return false;
 }
}
