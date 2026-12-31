using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Item clock and rehearsal timing. Both only watch the live program; neither can take a cue.
public partial class MainWindow{
 readonly TextBlock itemTime=new(){FontSize=16,Foreground=TextMain},itemPlan=new(){FontSize=11,Foreground=TextMuted};Guid? itemEntry;DateTimeOffset itemSince;RehearsalClock? rehearsal;Guid rehearsalPlaylist;
 void UpdateItemClock(){
  var now=DateTimeOffset.UtcNow;var entry=engine.State.Current?.Entry;if(entry!=itemEntry){itemEntry=entry;itemSince=now;}
  rehearsal?.Observe(entry,now);if(entry==null){itemTime.Text="";itemPlan.Text=rehearsal!=null?"Rehearsal timing on":"";return;}
  int spent=(int)(now-itemSince).TotalSeconds;int planned=doc.Playlists.FirstOrDefault(p=>p.Id==playlist)?.Entries.FirstOrDefault(e=>e.Id==entry)?.PlannedSeconds??0;itemTime.Text=$"{spent/60}:{spent%60:00}";
  bool over=planned>0&&spent>planned;itemTime.Foreground=over?Warn:TextMain;itemPlan.Text=(rehearsal!=null?"Rehearsing  ":"")+(planned==0?"this item":over?ServicePlanner.Length(spent-planned)+" over":"of "+ServicePlanner.Length(planned));
 }
 void RehearsalTiming(){
  if(rehearsal==null){rehearsal=new(DateTimeOffset.UtcNow);rehearsalPlaylist=playlist;UpdateItemClock();state.Text=outputs.Count>0?"Rehearsal timing is on. Outputs are open, so anything you take is visible.":"Rehearsal timing is on. Run the service, then choose Service, Start / finish rehearsal timing.";return;}
  var spent=rehearsal.Measure(DateTimeOffset.UtcNow);var pl=doc.Playlists.FirstOrDefault(p=>p.Id==rehearsalPlaylist);rehearsal=null;UpdateItemClock();var rows=pl?.Entries.Where(e=>spent.GetValueOrDefault(e.Id)>0).ToArray()??[];if(rows.Length==0){state.Text="Rehearsal timing finished. No service item was live long enough to measure.";return;}
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Rehearsal timing",panel,560,560);panel.Children.Add(Note("Choose which measured lengths to keep in "+pl!.Name+". Items you did not rehearse stay as they are."));var picks=new List<(Guid Id,CheckBox Box)>();
  foreach(var e in rows){var line=new Grid{Margin=new Thickness(0,0,0,6)};line.ColumnDefinitions.Add(new());line.ColumnDefinitions.Add(new(){Width=new GridLength(110)});line.ColumnDefinitions.Add(new(){Width=new GridLength(110)});var box=new CheckBox{Content=doc.Library.First(p=>p.Id==e.PresentationId).Title,IsChecked=true};line.Children.Add(box);var was=Small(e.PlannedSeconds>0?"planned "+ServicePlanner.Length(e.PlannedSeconds):"no plan",12);Grid.SetColumn(was,1);line.Children.Add(was);var now=Small("took "+ServicePlanner.Length(spent[e.Id]),12,e.PlannedSeconds>0&&spent[e.Id]>e.PlannedSeconds?Warn:TextMain);Grid.SetColumn(now,2);line.Children.Add(now);panel.Children.Add(line);picks.Add((e.Id,box));}
  panel.Children.Add(Primary(Btn("Save lengths",()=>{var ids=picks.Where(p=>p.Box.IsChecked==true).Select(p=>p.Id).ToArray();var latest=doc.Playlists.Single(p=>p.Id==rehearsalPlaylist);Rebase(ServicePlanner.WithPlaylist(doc,ServicePlanner.EditEntries(latest,ids,e=>e with{PlannedSeconds=spent[e.Id]})));w.Close();state.Text=$"Saved {ids.Length} measured length{(ids.Length==1?"":"s")} to the plan.";})));panel.Children.Add(Btn("Discard",w.Close));rehearsalWindow=w;w.Closed+=(_,_)=>rehearsalWindow=null;if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 Window? rehearsalWindow,newSongWindow;
 void KeepNewPresentation(Presentation p, bool toService, Window w) {
  var next = doc with { Library = [..doc.Library, p] };
  if (toService) next = ServicePlanner.WithPlaylist(next,
   ServicePlanner.Insert(next.Playlists.Single(x => x.Id == playlist), [p], int.MaxValue));
  Rebase(next);
  w.Close();
  if (toService) ShowPlaylistDetail();
  else { ShowLibraryDetail(); SelectSong(p.Id); }
  state.Text = $"Added {p.Title}" + (toService ? " to the library and this service." : " to the library.");
 }
}
