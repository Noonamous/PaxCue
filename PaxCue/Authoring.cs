using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly MediaBus media=new();
 readonly ListBox mediaList=new(){Height=80,Background=Ui.Field,Foreground=Brushes.White};
 readonly ListBox setList=new(){MaxHeight=155,Background=Ui.Field,Foreground=Brushes.White};
 readonly TextBlock transport=new(){Foreground=Brushes.LightSteelBlue,TextWrapping=TextWrapping.Wrap};
 bool browsing;
 sealed record MediaItem(string Path){public string Label=>System.IO.Path.GetFileName(Path);public string Icon=>MediaPlaylistRun.IsAudio(Path)?"\uE8D6":MediaPlaylistRun.IsImage(Path)?"\uE91B":"\uE714";public override string ToString()=>Label;public System.Windows.Media.Imaging.BitmapSource? Thumbnail=>MediaThumb(Path);}
 /// <summary>One line in the service list. A header row has no entry and can never be selected or taken.</summary>
 sealed record HeaderRow(Guid Id,string Label,Brush Color,string Detail){public bool IsHeader=>true;public bool IsSlot=>false;public string Number=>"";public bool Live=>false;public bool UpNext=>false;public Scene? Picture=>null;public double Share=>0;}
 sealed class SetRow(Entry entry,string label,string detail="",string number="",Brush? color=null,Scene? picture=null):System.ComponentModel.INotifyPropertyChanged{
  bool live,upNext;double share;public Scene? Picture=>picture;public double Share{get=>share;set{if(share==value)return;share=value;PropertyChanged?.Invoke(this,new(nameof(Share)));}}public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;public Entry Entry=>entry;public string Label=>label;public string Detail=>detail;public string Number=>number;public Brush Color=>color??Brushes.Transparent;public bool IsHeader=>false;public bool IsSlot=>false;
  public bool UpNext{get=>upNext;set{if(upNext==value)return;upNext=value;PropertyChanged?.Invoke(this,new(nameof(UpNext)));}}
  public bool Live{get=>live;set{if(live==value)return;live=value;PropertyChanged?.Invoke(this,new(nameof(Live)));}}
  public override string ToString()=>label;
 }
 void RefreshExtras(){
  invalidatePreflight?.Invoke();
  RefreshMediaBins();if(currentMediaBin is Guid bid)ChooseMediaBin(bid);else FilterMedia(mediaKind);
  var selected=(setList.SelectedItem as SetRow)?.Entry.Id;var was=refreshing;refreshing=true;setList.ItemsSource=ServiceRows(doc,doc.Playlists.Single(p=>p.Id==playlist));FilterService();setList.SelectedItem=setList.Items.OfType<SetRow>().FirstOrDefault(r=>r.Entry.Id==selected);refreshing=was;
  SyncNav();RefreshLiveControls();
 }
 static object[] ServiceRows(Workspace d,Playlist p){
  var songs=d.Library.ToDictionary(x=>x.Id);var resolved=p with{Entries=Rundown.ResolveEntries(d,p)};int n=0;Brush color=Brushes.Transparent;
  var totals=resolved.Entries.Where(e=>e.Section!=null).GroupBy(e=>e.Section!.Value).ToDictionary(g=>g.Key,g=>g.Sum(e=>e.PlannedSeconds));
  return ServicePlanner.Lines(resolved).Select(object(l)=>{
   if(l.Header is PlaylistSection h){color=ToneOr(h.Color,"#5F7185");return new HeaderRow(h.Id,h.Name,color,ServicePlanner.Length(totals.GetValueOrDefault(h.Id)));}
   if(l.Slot is PlaylistPlaceholder slot)return new SlotRow(slot.Id,slot.Name,color,"To fill");
   var e=l.Entry!;var s=songs[e.PresentationId];var order=e.ArrangementId is Guid a?s.Arrangements.FirstOrDefault(x=>x.Id==a)?.Name:null;
   return new SetRow(e,s.Title,string.Join("    ",new[]{order,ServicePlanner.Length(e.PlannedSeconds),e.Note}.Where(x=>!string.IsNullOrWhiteSpace(x))),(++n).ToString(),color,WallEdits.Order(s).Select(x=>x.Cue.Visual).FirstOrDefault());
  }).ToArray();
 }
 void BrowseSelected(){
  if(Selected is not Presentation p)return;
  StopTimelines();engine.Browse(p.Id);browsing=true;title.Text=p.Title;RefreshCues();
 }
 void SetlistView(){StopTimelines();committedPlaylist=playlist;browsing=false;engine.LoadDraft(doc,playlist);title.Text=doc.Playlists.Single(p=>p.Id==playlist).Name;RefreshCues();}
 void NewPlaylist(){
  var name=Prompt("Name the new service",T("Sunday service"),action:"Create service");if(string.IsNullOrWhiteSpace(name))return;AddPlaylist(new Playlist(Guid.NewGuid(),ServicePlanner.UniqueName(doc,name.Trim()),[]));
 }
 void AddPlaylist(Playlist p,Workspace? from=null){var prior=playlist;playlist=p.Id;try{Rebase(ServicePlanner.WithPlaylist(from??doc,p));}catch{playlist=prior;throw;}}
 void NewFromTemplate(){
  var templates=doc.Playlists.Where(p=>p.Template).ToArray();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("New service from template",panel,480,330);
  var options=templates.Length>0?templates:[ServicePlanner.SundayTemplate()];var pick=new ComboBox{ItemsSource=options,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};panel.Children.Add(Label("Template"));panel.Children.Add(pick);
  if(templates.Length==0)panel.Children.Add(Note("You have no saved templates yet, so this starts with Welcome, Worship, Sermon, Response and Closing. Save any service as a template in Plan."));
  var name=new TextBox{Text=ServicePlanner.UniqueName(doc,"Sunday "+NextSunday().ToString("MMMM d"))};panel.Children.Add(Label("Service name"));panel.Children.Add(name);
  var ok=Primary(Mini("Create service",()=>{if(pick.SelectedItem is not Playlist t)return;AddPlaylist(ServicePlanner.Instantiate(doc,t,name.Text));w.Close();}));ok.Margin=new Thickness(0,14,0,0);ok.HorizontalAlignment=HorizontalAlignment.Left;ok.IsDefault=true;panel.Children.Add(ok);w.ShowDialog();
 }
 static DateTime NextSunday(){var d=DateTime.Today;return d.AddDays((7-(int)d.DayOfWeek)%7);}
 void Reflow()=>OpenReflowMode();
 void ImportMedia(){
  var f=new OpenFileDialog{Multiselect=true,Filter="Media|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.wmv;*.avi;*.mov;*.wav;*.mp3;*.m4a;*.wma"};
  if(f.ShowDialog(this)!=true)return;
  ImportMediaPaths(f.FileNames);
 }
 void TakeMedia(bool foreground=false){
  if(mediaList.SelectedItem is not MediaItem m)return;
  if(!File.Exists(m.Path))throw new IOException("Media file is missing: "+m.Path);
  var ext=Path.GetExtension(m.Path).ToLowerInvariant();
  var profile=(doc.MediaProfiles??[]).FirstOrDefault(p=>string.Equals(p.Path,m.Path,StringComparison.OrdinalIgnoreCase));
  if(new[]{".wav",".mp3",".m4a",".wma"}.Contains(ext)){StopDeck(audioDeck,false);media.PlayAudio(m.Path,profile);return;}if(!foreground)StopDeck(visualDeck,false);
  var kind=new[]{".png",".jpg",".jpeg",".bmp"}.Contains(ext)?ShapeType.Image:ShapeType.Video;
  engine.Execute(new CueAction(ActionKind.SetPlane,foreground?Plane.Prop:Plane.Media,new Scene(m.Label,[new(Guid.NewGuid(),kind,m.Path,0,0,1920,1080,ScaleMode:profile?.Scale??"Fit")])));
 }
 void UpdateTransport(){
  RefreshPreviewTransport();if(programAudioClear!=null)MarkLayer(programAudioClear,media.AudioReady||media.EffectCount>0);
  bool visible=media.AudioReady||media.Muted;
  transport.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
  if(!visible)return;
  var value=media.AudioReady?media.AudioStatus:"";
  if(media.AudioReady&&transportTarget.SelectedItem is not ClipSource{Audio:true})
   value+="    "+ClipClock(media.AudioPosition.TotalSeconds)+" "+T("of")+" "+ClipClock(media.AudioDuration.TotalSeconds);
  if(media.Muted)value=(value+"    "+T("Muted")).Trim();
  transport.Text=value;
 }
}
