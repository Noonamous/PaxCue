using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void ExportReviewPack(){
  // This is a preparation operation, not a live program recording.
  if(outputs.Count>0||liveStream!=null||streamOpening||streamEnding||recorder!=null||recordingOpening||calendarArmed||autoFollow.Armed||runner?.Phase==RunPhase.Running||mtcChase||webControl!=null||localControl!=null){state.Text="Close outputs and stop recording, automation and remote control before exporting a rehearsal book.";return;}
  var chosen=Selected;
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Export rehearsal book and slides",panel,620,480);
  panel.Children.Add(Note("The ZIP includes a PDF rehearsal book and a CSV cue list from the draft. Cue actions, video, animation and live inputs stay off."));
  var scope=new ComboBox{ItemsSource=chosen==null?new[]{T("Current playlist")}:new[]{T("Current playlist"),T("Selected presentation (first arrangement)")},SelectedIndex=0};
  System.Windows.Automation.AutomationProperties.SetName(scope,T("Export scope"));
  panel.Children.Add(Heading("Export scope"));panel.Children.Add(scope);
  var images=new CheckBox{Content=T("Include separate 960 × 540 PNG slide images"),Foreground=TextMain,IsChecked=true,Margin=new Thickness(0,10,0,4)};panel.Children.Add(images);
  var notes=new CheckBox{Content=T("Include private slide notes"),Foreground=TextMain,IsChecked=false,Margin=new Thickness(0,0,0,4)};panel.Children.Add(notes);
  panel.Children.Add(TransferPrivacy(notes));
  panel.Children.Add(Note("The CSV contains all selected text. PDF excerpts can be cut short. Finish this export before the service."));
  var problem=TransferInfo("",Bad);problem.Visibility=Visibility.Collapsed;panel.Children.Add(problem);
  scope.SelectionChanged+=(_,_)=>problem.Visibility=Visibility.Collapsed;
  var save=Primary(Btn("Choose export file…",()=>{
   var export=scope.SelectedIndex==1&&chosen!=null?new Playlist(Guid.NewGuid(),chosen.Title,[new Entry(Guid.NewGuid(),chosen.Id,chosen.Arrangements.FirstOrDefault()?.Id)]):doc.Playlists.Single(p=>p.Id==playlist);
   var ordered=Rundown.Expand(doc,export);if(ordered.Length==0){state.Text=problem.Text=T("No cues selected for export.");problem.Visibility=Visibility.Visible;return;}
   var f=new SaveFileDialog{Filter="Rehearsal review ZIP|*.zip",FileName="Service rehearsal book.zip"};if(f.ShowDialog(w)!=true)return;
   bool includeNotes=notes.IsChecked==true,includeImages=images.IsChecked==true;w.Close();
   ReviewPack.Write(f.FileName,export.Name,ordered,includeNotes,includeImages);state.Text="Rehearsal review pack exported: "+f.FileName;
  }));var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;panel.Children.Add(TransferActions(save,cancel));w.ShowDialog();
 }
}
