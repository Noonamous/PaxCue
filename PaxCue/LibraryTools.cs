using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 long lastRecordedTake;readonly List<(DateTimeOffset When,string Title,string Cue,string Ccli)> sessionUsage=[];
 void TrackUsage(Snapshot s){
  if(s.TakeSerial==0||s.TakeSerial==lastRecordedTake||s.Current==null)return;
  lastRecordedTake=s.TakeSerial;
  var p=doc.Library.FirstOrDefault(p=>p.Id==s.Current.Presentation);
  RememberSong(p);if(!verify)sessionUsage.Add((DateTimeOffset.Now,s.Current.Title,s.Current.Cue.Name,p?.Metadata?.Ccli??""));
 }
 void SongMetadataEditor(){
  if(Selected is not Presentation p)return;var m=p.Metadata??new();
  var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Song information / credits",panel,550,580);
  var title=new TextBox{Text=p.Title};panel.Children.Add(StaffInput("Title",title));
  var artist=new TextBox{Text=m.Artist};var author=new TextBox{Text=m.Author};
  panel.Children.Add(StaffPair(StaffInput("Artist",artist),StaffInput("Writer / author",author)));
  var publisher=new TextBox{Text=m.Publisher};var copyright=new TextBox{Text=m.Copyright};
  panel.Children.Add(StaffInput("Publisher",publisher));panel.Children.Add(StaffInput("Copyright text",copyright));
  var ccli=new TextBox{Text=m.Ccli};var key=new TextBox{Text=m.Key};
  panel.Children.Add(StaffPair(StaffInput("CCLI identifier",ccli),StaffInput("Song key",key),2));
  var policy=new ComboBox{ItemsSource=new[]{"None","First","Last","All"},SelectedItem=m.CreditPolicy};
  panel.Children.Add(StaffInput("Copyright overlay",policy));
  panel.Children.Add(StaffFooter(w,Mini("Save metadata",()=>{Replace(p with{Title=title.Text,Metadata=new(artist.Text,author.Text,publisher.Text,copyright.Text,ccli.Text,(string)policy.SelectedItem,key.Text)});w.Close();})));w.ShowDialog();
 }
 void ExportUsage(){
  var file=new SaveFileDialog{FileName="Presenter-session-usage.csv",Filter="CSV|*.csv"};if(file.ShowDialog(this)!=true)return;
  static string Q(string v)=>"\""+v.Replace("\"","\"\"")+"\"";
  // Prefix untrusted formula-looking strings; CSV is a report, never a formula.
  static string Safe(string v)=>v.Length>0&&"=+-@\t\r".Contains(v[0])?"'"+v:v;
  using var writer=new StreamWriter(file.FileName,false,new System.Text.UTF8Encoding(true));writer.WriteLine("Time,Presentation,Cue,CCLI");
  foreach(var x in sessionUsage)writer.WriteLine(string.Join(",",Q(x.When.ToString("O")),Q(Safe(x.Title)),Q(Safe(x.Cue)),Q(Safe(x.Ccli))));
  state.Text=$"Exported {sessionUsage.Count} local cue takes. No external reporting was sent.";
 }
 void SmartPlaylist(){
  var query=Prompt("Match title, lyrics, groups or metadata",T("Chorus"),action:"Continue");if(string.IsNullOrWhiteSpace(query))return;
  var name=Prompt("Smart playlist title",query);if(string.IsNullOrWhiteSpace(name))return;
  var p=new Playlist(Guid.NewGuid(),name,[],query.Trim());playlist=p.Id;Rebase(doc with{Playlists=[..doc.Playlists,p]});
 }
 void FreezeSmart(Playlist p){
  if(MessageBox.Show(this,"Convert smart results into a regular editable playlist? The current ordered results will be preserved.","Freeze playlist",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  var frozen=p with{Entries=Rundown.ResolveEntries(doc,p),SmartQuery=null};
  Rebase(doc with{Playlists=doc.Playlists.Select(x=>x.Id==p.Id?frozen:x).ToArray()});
 }
 void CopyPlaylist(){
  var old=doc.Playlists.Single(x=>x.Id==playlist);var title=Prompt("Name the copy",ServicePlanner.UniqueName(doc,old.Name+" copy"));if(string.IsNullOrWhiteSpace(title))return;
  AddPlaylist(ServicePlanner.Instantiate(doc,old,title));
 }
}
