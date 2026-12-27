using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void DuplicateSelectedPresentation(){
  if(Selected is not Presentation p)return;var copy=DraftChange.Duplicate(p,p.Title+" copy");var next=doc with{Library=[..doc.Library,copy]};if(libraryCollection is Guid c)next=LibraryCollections.Assign(next,c,copy.Id,true);Rebase(next);ShowLibraryDetail();SelectSong(copy.Id);
 }
 void DuplicateSlide(Occurrence c){var p=doc.Library.Single(x=>x.Id==c.Presentation);Replace(DraftChange.DuplicateCue(p,c.Group,c.CueIndex));}
 void MoveSlide(Occurrence c,int delta){var p=doc.Library.Single(x=>x.Id==c.Presentation);Replace(DraftChange.MoveCue(p,c.Group,c.CueIndex,c.CueIndex+delta));}
 void DeleteSlide(Occurrence c){
  var p=doc.Library.Single(x=>x.Id==c.Presentation);
  if(MessageBox.Show(this,"Remove this slide from the draft and all group occurrences? Any ambiguous timeline or calendar references will need repair. Current live output is unchanged.","Remove slide",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  if(!verify&&recovery!=null&&!FlushRecovery(true))throw new InvalidOperationException("Could not save a pre-removal recovery checkpoint. Save the workspace and try again.");Replace(DraftChange.RemoveCue(p,c.CueId));
 }
}
