using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
// Bringing content in and keeping the library tidy: Planning Center, a shared folder, song reports and unused media.
public partial class MainWindow{
 string PreferenceFile(string name)=>Path.Combine(ContentHome,"Preferences",name);
 static string ImportedMediaFolder=>Path.GetFullPath(Path.Combine(ContentHome,"ImportedMedia"));
 static ImportResult WithoutBackground(ImportResult r){
  static bool covers(Element e)=>e.Type is ShapeType.Image or ShapeType.Rectangle&&e.X<=20&&e.Y<=20&&e.X+e.W>=1900&&e.Y+e.H>=1060;
  return r with{Presentation=r.Presentation with{Cues=r.Presentation.Cues.Select(c=>c with{Visual=c.Visual with{Background="#00000000",BackgroundEffect=null,Elements=c.Visual.Elements.SkipWhile(covers).ToArray()}}).ToArray()}};
 }
 sealed record ImportChoice(bool Backgrounds,bool Replace);
 ImportChoice? AskImport(bool powerPoint,string[] same,string[] separate){
  if(!powerPoint&&same.Length==0&&separate.Length==0)return new(true,false);ImportChoice? result=null;var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Import options",panel,520,420);
  var plain=new CheckBox{Content="Leave PowerPoint backgrounds out",Foreground=TextMain,Margin=new Thickness(0,4,0,4)};if(powerPoint){panel.Children.Add(plain);panel.Children.Add(Note("Words and smaller pictures come in without the slide color or full-slide picture, ready for your own theme or background video."));}
  RadioButton keep=new(){Content="Keep both",IsChecked=true,Foreground=TextMain,Margin=new Thickness(0,4,0,4)},replace=new(){Content="Replace the one in the library",Foreground=TextMain,Margin=new Thickness(0,4,0,4)};
  if(same.Length>0){panel.Children.Add(Heading("Already in the library"));panel.Children.Add(Note(string.Join(", ",same.Take(8))+(same.Length>8?$" and {same.Length-8} more":"")));panel.Children.Add(keep);panel.Children.Add(replace);panel.Children.Add(Note("Replacing keeps its place in every service, your own song orders and slide actions. Undo brings the old one back."));}
  if(separate.Length>0){
   panel.Children.Add(Heading("Keep separate copies"));
   panel.Children.Add(Note(T("These titles occur more than once. Each file will keep its own copy.")));
   panel.Children.Add(Note(string.Join(", ",separate.Take(8))+(separate.Length>8?" …":"")));
  }
  var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};panel.Children.Add(row);row.Children.Add(Primary(Btn("Import",()=>{result=new(plain.IsChecked!=true,replace.IsChecked==true);w.Close();})));row.Children.Add(Btn("Cancel",w.Close));w.ShowDialog();return result;
 }
 // Planning Center. The ID and secret live only as long as this window.
 void PlanningCenterPanel()=>PlanningCenterPanel(null);
 Window? pcoWindow;
 void PlanningCenterPanel(Uri? address){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Import from Planning Center",panel,600,640);pcoWindow=w;PlanningCenter? client=null;w.Closed+=(_,_)=>{client?.Dispose();pcoWindow=null;};
  panel.Children.Add(Note("Uses a personal access token from your own Planning Center account (api.planningcenteronline.com, Developer). It only reads. The token is forgotten when this window closes."));
  panel.Children.Add(Label("Application ID"));var id=new TextBox{MaxLength=200};System.Windows.Automation.AutomationProperties.SetName(id,"Application ID");panel.Children.Add(id);panel.Children.Add(Label("Secret"));var secret=new PasswordBox{MaxLength=200,MinHeight=28};panel.Children.Add(secret);
  var types=new ComboBox{ItemTemplate=NamedTemplate("Name"),IsEnabled=false};var plans=new ComboBox{ItemTemplate=NamedTemplate("Name"),IsEnabled=false};var add=new CheckBox{Content="Add songs the library does not have, with the words from Planning Center",IsChecked=true,Foreground=TextMain,Margin=new Thickness(0,8,0,8)};var status=Note("");
  async void run(Func<Task> work){try{status.Text="Reading…";status.Foreground=TextMuted;await work();}catch(Exception e) when(e is IOException or InvalidDataException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException){status.Text=e is IOException or InvalidDataException?e.Message:"Planning Center could not be reached. Check the internet connection.";status.Foreground=Warn;}}
  async Task loadPlans(){plans.ItemsSource=null;if(types.SelectedItem is not PcoChoice t||client==null)return;var list=await client.Plans(t.Id);plans.ItemsSource=list;plans.IsEnabled=list.Length>0;plans.SelectedIndex=list.Length>0?0:-1;status.Text=list.Length==0?"No upcoming plans there.":"";}
  var connect=Primary(Btn("Connect",()=>run(async()=>{client?.Dispose();client=null;var c=new PlanningCenter(id.Text,secret.Password.Length>0?secret.Password:(string?)secret.Tag??"",address);client=c;var list=await c.ServiceTypes();secret.Clear();types.ItemsSource=list;types.IsEnabled=list.Length>0;types.SelectedIndex=list.Length>0?0:-1;await loadPlans();})));connect.HorizontalAlignment=HorizontalAlignment.Left;connect.Margin=new Thickness(0,10,0,4);panel.Children.Add(connect);
  types.DropDownClosed+=(_,_)=>run(loadPlans);panel.Children.Add(Label("Service type"));panel.Children.Add(types);panel.Children.Add(Label("Plan"));panel.Children.Add(plans);panel.Children.Add(add);
  var go=Btn("Review this plan…",()=>run(async()=>{if(client==null||types.SelectedItem is not PcoChoice t||plans.SelectedItem is not PcoChoice p)throw new InvalidDataException("Connect and choose a plan first.");var items=await client.Items(t.Id,p.Id);if(items.Length==0)throw new InvalidDataException("That plan has no items yet.");var songs=add.IsChecked==true?PlanningCenter.MissingSongs(doc,items):[];if(songs.Length>0)Rebase(doc with{Library=[..doc.Library,..songs]});w.Close();state.Text=songs.Length>0?$"Added {songs.Length} song(s) from Planning Center.":"";ImportServicePlan(PlanningCenter.Outline(items),ServicePlanner.UniqueName(doc,p.Name));}));go.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(go);
  var people=Btn("Bring in the people on this plan",()=>run(async()=>{if(client==null||types.SelectedItem is not PcoChoice t||plans.SelectedItem is not PcoChoice p)throw new InvalidDataException("Connect and choose a plan first.");var found=await client.Helpers(t.Id,p.Id);if(found.Length==0)throw new InvalidDataException("Nobody is scheduled on that plan.");var (f,added,spots)=TeamPlanner.Bring(TeamData,found);SaveTeam(f);teamMode?.Reload();status.Text=$"Added {added} people and {spots} positions to your teams. Planning Center does not send contact details here, so import its people export for those.";}));people.HorizontalAlignment=HorizontalAlignment.Left;people.Margin=new Thickness(0,8,0,0);panel.Children.Add(people);panel.Children.Add(status);if(verify){secret.Tag="test-secret";w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 // One library, several computers, through a folder they can all reach.
 void SharedLibraryPanel(){var f=new OpenFolderDialog{Title="Choose the shared library folder"};if(f.ShowDialog(this)==true)SharedLibraryPanel(f.FolderName);}
 Window? sharedWindow;
 string SharedBaseline(string folder)=>PreferenceFile("shared-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(folder).ToLowerInvariant())))[..16]+".json");
 void SharedLibraryPanel(string folder){
  var dock=new DockPanel{Margin=new Thickness(20)};var w=Sheet("Shared library",dock,720,620);sharedWindow=w;w.Closed+=(_,_)=>sharedWindow=null;var top=Note("Compares your library with "+folder+". Nothing is deleted on either side. Pictures and video stay where they are, so keep those in a place every computer can reach.");DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
  var foot=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(foot,Dock.Bottom);dock.Children.Add(foot);var tools=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(tools,Dock.Right);foot.Children.Add(tools);var status=new TextBlock{Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};foot.Children.Add(status);var list=new StackPanel();dock.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var file=SharedBaseline(folder);Dictionary<Guid,string> known=[];try{if(File.Exists(file))known=System.Text.Json.JsonSerializer.Deserialize<Dictionary<Guid,string>>(File.ReadAllBytes(file))??[];}catch(System.Text.Json.JsonException){}
  Dictionary<Guid,Presentation> shared=[];var picks=new List<(ShareRow Row,ComboBox Choice)>();
  void compare(){
   list.Children.Clear();picks.Clear();shared=SharedLibrary.Read(folder);var rows=SharedLibrary.Compare(doc.Library,shared,known);
   foreach(var r in rows){var line=new DockPanel{Background=Rail,Margin=new Thickness(0,0,0,3)};string[] options=r.Step switch{ShareStep.Send=>["Send mine","Leave alone"],ShareStep.Receive=>["Get theirs","Leave alone"],_=>["Leave alone","Send mine","Get theirs"]};var choice=new ComboBox{ItemsSource=options,SelectedIndex=0,Width=130,Margin=new Thickness(4)};System.Windows.Automation.AutomationProperties.SetName(choice,r.Title);DockPanel.SetDock(choice,Dock.Right);line.Children.Add(choice);line.Children.Add(new TextBlock{Text=r.Title+((doc.Library.FirstOrDefault(x=>x.Id==r.Id)??shared.GetValueOrDefault(r.Id))?.Metadata is {} info?string.Concat(new[]{info.Author,info.Ccli.Length>0?"CCLI "+info.Ccli:""}.Where(x=>x.Length>0).Select(x=>"   "+x)):"")+(r.Step==ShareStep.Conflict?"   changed on both sides":""),Foreground=r.Step==ShareStep.Conflict?Warn:TextMain,FontSize=13,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});list.Children.Add(line);picks.Add((r,choice));}
   status.Text=rows.Length==0?"Both sides match.":$"{rows.Length} song(s) differ.";
  }
  void apply(){
   var get=picks.Where(p=>(string)p.Choice.SelectedItem=="Get theirs").Select(p=>shared[p.Row.Id]).ToArray();var send=picks.Where(p=>(string)p.Choice.SelectedItem=="Send mine").Select(p=>doc.Library.Single(x=>x.Id==p.Row.Id)).ToArray();
   if(get.Length>0)Rebase(SharedLibrary.Receive(doc,get));foreach(var p in send)SharedLibrary.Send(folder,p,shared.TryGetValue(p.Id,out var was)?SharedLibrary.Digest(was):null);
   shared=SharedLibrary.Read(folder);foreach(var p in doc.Library)if(shared.TryGetValue(p.Id,out var s)&&SharedLibrary.Digest(s)==SharedLibrary.Digest(p))known[p.Id]=SharedLibrary.Digest(s);Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllBytes(file,System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(known));compare();status.Text=$"Sent {send.Length}, received {get.Length}. "+status.Text;
  }
  Button act(string label,Action run)=>Mini(label,()=>{try{run();}catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException){status.Text=e.Message;status.Foreground=Warn;}});tools.Children.Add(act("Compare again",compare));tools.Children.Add(Primary(act("Apply these choices",apply)));tools.Children.Add(Mini("Close",w.Close));
  try{compare();}catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){status.Text=e.Message;}Present(w);
 }
 SongUsageLog songLog=new(Path.Combine(ContentHome,"Preferences","song-usage.json"));bool songListInCheck;
 // Runs before the live picture is drawn, so it must never wait for the disk.
 void RememberSong(Presentation? p){if(verify&&!songListInCheck||p?.Metadata?.Ccli is not {Length:>0} n)return;songLog.Add(new(DateOnly.FromDateTime(DateTime.Now),p.Title,n,p.Metadata.Author));}
 async void BringSongs(PriorSettings found){
  songLog.Bring(found.Songs,found.SongsOnto);
  if((await songLog.Look(TimeSpan.FromSeconds(2))).State!=SongListState.Saved)state.Text="Song usage history is not saved yet. PaxCue tries again later.";
 }
 void SongReportPanel(){
  var w=SongReport(out _);if(!verify){w.ShowDialog();return;}
  w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();w.Close();
 }
 // Opens at once. The list comes from another thread, and what is not known or not saved yet is said.
 Window SongReport(out Task filled){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Song usage report",panel,520,420);panel.Children.Add(Note("Lists each song with a CCLI number and the days it was shown on this computer. The record stays on this computer. Enter the numbers on CCLI's reporting page yourself."));
  var from=new DatePicker{SelectedDate=DateTime.Today.AddMonths(-6)};var to=new DatePicker{SelectedDate=DateTime.Today};panel.Children.Add(Label("From"));panel.Children.Add(from);panel.Children.Add(Label("To"));panel.Children.Add(to);
  var status=ProductionStatus("Reading the song list…");panel.Children.Add(status);
  SongUse[]? songs=null;bool closed=false,asking=false;w.Closed+=(_,_)=>closed=true;Button save=null!,again=null!;
  save=Primary(Btn("Save report…",SaveReport));again=Btn("Try again",()=>_=Fill());save.IsEnabled=false;again.Visibility=Visibility.Collapsed;
  var row=new WrapPanel();panel.Children.Add(row);row.Children.Add(save);row.Children.Add(again);row.Children.Add(Btn("Close",w.Close));
  filled=Fill();return w;
  async Task Fill(){
   if(asking)return;asking=true;again.Visibility=Visibility.Collapsed;
   SongListView view;
   do{
    view=await songLog.Look(TimeSpan.FromSeconds(2));if(closed)return;
    songs=view.Saved==null?null:[..view.Saved,..view.Waiting];save.IsEnabled=songs!=null;status.Foreground=view.State==SongListState.Saved?TextMain:Warn;
    status.Text=songs==null
     ?view.State==SongListState.Busy?T("The disk has not answered. The song list is not available yet."):T("The song list could not be read. PaxCue left the file as it is. Repair it or move it away, then try again.")+"\n"+Path.Combine(ContentHome,"Preferences","song-usage.json")
     :$"{songs.Select(x=>x.Ccli).Distinct().Count()} song(s) recorded so far."+(view.Waiting.Length==0?"":$" {view.Waiting.Length} of the entries are not saved on disk yet.");
   }while(view.State==SongListState.Busy);
   asking=false;if(view.State==SongListState.Failed)again.Visibility=Visibility.Visible;
  }
  async void SaveReport(){
   try{
    if(from.SelectedDate is not DateTime a||to.SelectedDate is not DateTime b||a>b)throw new InvalidDataException("Choose a start and end date.");
    if(songs is not {} list)return;
    var f=new SaveFileDialog{Filter="Spreadsheet (CSV)|*.csv",FileName="Song usage.csv"};if(f.ShowDialog(w)!=true)return;
    save.IsEnabled=false;var text=SongUsage.Report(list,DateOnly.FromDateTime(a),DateOnly.FromDateTime(b));
    await Task.Run(()=>File.WriteAllText(f.FileName,text,new System.Text.UTF8Encoding(true)));
    state.Text="Song report saved.";if(!closed)w.Close();
   }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){status.Text=e.Message;status.Foreground=Warn;save.IsEnabled=songs!=null;}
  }
 }
 string[] KnownWorkspaceTexts(){
  var list=new List<string>{System.Text.Json.JsonSerializer.Serialize(doc),string.Join("\n",engine.State.Layers.Values.SelectMany(l=>l.Elements).Select(e=>System.Text.Json.JsonSerializer.Serialize(e.Value)))};foreach(var r in history.Documents)list.Add(System.Text.Json.JsonSerializer.Serialize(r));var parent=ContentHome;var files=(sessionPrefs.Recent??[]).Select(r=>r.Path).ToList();
  foreach(var dir in new[]{parent,Path.Combine(parent,"Recovery"),Path.Combine(parent,"Preferences")})if(Directory.Exists(dir))files.AddRange(Directory.EnumerateFiles(dir,"*.json"));
  foreach(var f in files.Distinct(StringComparer.OrdinalIgnoreCase)){if(!File.Exists(f))throw new IOException("A recent workspace cannot be found, so its media cannot be checked: "+f+". Reconnect that drive, or remove it from File > Open recent.");list.Add(File.ReadAllText(f));}return list.ToArray();
 }
 void MediaCleanupPanel(){
  if(!CanWriteWorkspace())return;
  if(importOperation!=null||packageOperation!=null){state.Text=T("Wait for the current transfer to finish.");return;}
  var unused=MediaCleanup.Find(ImportedMediaFolder,KnownWorkspaceTexts());var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Unused media",panel,680,620);panel.Children.Add(Note("Pictures PaxCue copied in when importing, that this workspace, your recent workspaces and saved recovery copies no longer use. If you keep a workspace somewhere else, open it once first so it counts. Your own media files are never listed."));
  var list=new ListBox{Height=300,SelectionMode=SelectionMode.Extended,ItemsSource=unused.Select(u=>new ListBoxItem{Content=$"{Path.GetFileName(u.Path)}   {u.Bytes/1048576d:0.0} MB",ToolTip=u.Path,Tag=u}).ToArray()};panel.Children.Add(list);var status=Note(unused.Length==0?"Nothing is unused.":$"{unused.Length} file(s), {unused.Sum(u=>u.Bytes)/1048576d:0.0} MB.");panel.Children.Add(status);
  var row=new WrapPanel();panel.Children.Add(row);row.Children.Add(Btn("Choose all",list.SelectAll));row.Children.Add(Btn("Move chosen to the Recycle Bin…",()=>{var picked=list.SelectedItems.OfType<ListBoxItem>().Select(i=>(MediaCleanup.Unused)i.Tag).ToArray();if(picked.Length==0)throw new InvalidOperationException("Choose files first.");if(MessageBox.Show(w,$"Move {picked.Length} file(s) to the Recycle Bin? You can restore them from there.","Unused media",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;var still=MediaCleanup.Find(ImportedMediaFolder,KnownWorkspaceTexts()).Select(u=>u.Path).ToHashSet();foreach(var u in picked.Where(u=>still.Contains(u.Path)))Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(u.Path,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);w.Close();state.Text=$"Moved {picked.Length} unused file(s) to the Recycle Bin.";}));row.Children.Add(Btn("Close",w.Close));if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("unused-media.png",w);w.Close();}else w.ShowDialog();
 }
}
