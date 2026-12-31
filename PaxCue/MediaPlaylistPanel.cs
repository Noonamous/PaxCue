using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly MediaPlaylistRun audioDeck=new(),visualDeck=new();
 readonly System.Diagnostics.Stopwatch deckClock=System.Diagnostics.Stopwatch.StartNew();
 double imageUntil=-1;long seenMediaSerial;
 readonly TextBlock deckStatus=new(){Text="No active media playlist",Visibility=Visibility.Collapsed,Foreground=TextMuted,FontSize=11,TextWrapping=TextWrapping.Wrap};
 Guid? currentMediaBin;
 readonly ComboBox mediaBins=new(){MinHeight=25};
 void InitializeDecks(){
  Surface.MediaLeft=media.TimeLeft;media.Cleared+=id=>Dispatcher.BeginInvoke(new Action(()=>{if(engine.State.Layers.TryGetValue(Plane.Media,out var s)&&s.Elements.Any(e=>e.Id==id))engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Media));}));
  media.Ended+=token=>Dispatcher.BeginInvoke(new Action(()=>AdvanceDeck(token)));
  media.Failed+=token=>Dispatcher.BeginInvoke(new Action(()=>{bool failed=audioDeck.Running&&audioDeck.Token==token||visualDeck.Running&&visualDeck.Token==token;if(audioDeck.Running&&audioDeck.Token==token)StopDeck(audioDeck,true);if(visualDeck.Running&&visualDeck.Token==token)StopDeck(visualDeck,true);if(failed){deckStatus.Text="Playlist stopped: media decoder failed";deckStatus.Visibility=Visibility.Visible;}}));
 }
 long audioClearedThrough,mediaSession;
 void StopProgramAudio(){
  // Ignore pending cue requests already in the dispatcher. Later intentional starts still work.
  audioClearedThrough=engine.State.MediaSerial;
  StopAudioTracks();
 }
 void StopAudioTracks(){
  StopDeck(audioDeck,false);media.StopAudio();media.StopEffects();
 }
 void QueueMediaRequests(Snapshot s){
  if(s.MediaSerial<=seenMediaSerial)return;
  var pending=(s.MediaRequests??[]).Where(r=>r.Serial>seenMediaSerial).ToArray();
  if(pending.Length==0)return;
  seenMediaSerial=pending[^1].Serial;
  var session=mediaSession;
  Dispatcher.BeginInvoke(new Action(()=>{
   if(session!=mediaSession)return;
   foreach(var r in pending){
    try{
     if(r.PlaylistId is Guid id){
      var p=(doc.MediaPlaylists??[]).SingleOrDefault(p=>p.Id==id);
      if(p!=null&&(!p.Audio||r.Serial>audioClearedThrough))StartDeck(p);
     }else if(MediaSteps.All.Contains(r.StopKind))_=media.Control(r.StopKind,r.Seconds);
     else switch(r.StopKind){
      case "Effects": media.StopEffects();break;
      case "Audio": StopDeck(audioDeck,true);break;
      case "AudioAll": StopAudioTracks();break;
      case "Visual": StopDeck(visualDeck,true);break;
      case "All": StopDeck(audioDeck,true);media.StopEffects();StopDeck(visualDeck,true);break;
     }
    }catch(Exception ex){deckStatus.Text=ex.Message;deckStatus.Visibility=Visibility.Visible;}
   }
  }));
 }
 void StartDeck(MediaPlaylist p){
  p=p.Resolve();if(p.Effects){foreach(var i in p.Items.Take(1))media.PlayEffect(i.Path,(doc.MediaProfiles??[]).FirstOrDefault(x=>string.Equals(x.Path,i.Path,StringComparison.OrdinalIgnoreCase)));return;}
  if(p.Items.Any(i=>!File.Exists(i.Path)))throw new IOException("Playlist contains missing media. Relink before starting.");
  var run=p.Audio?audioDeck:visualDeck;StopDeck(run,false);run.Start(p);PlayDeckItem(run);
 }
 void PlayDeckItem(MediaPlaylistRun run){
  var item=run.Item??throw new InvalidOperationException("No media playlist item");var list=run.Playlist!;
  var profile=((doc.MediaProfiles??[]).FirstOrDefault(x=>string.Equals(x.Path,item.Path,StringComparison.OrdinalIgnoreCase))??new MediaProfile(item.Path)) with{Loop=false};
  if(list.Audio)media.PlayAudio(item.Path,profile,run.Token,list.Items.Length>1||list.Repeat?list.Crossfade:0);
  else{
   var kind=MediaPlaylistRun.IsImage(item.Path)?ShapeType.Image:ShapeType.Video;media.OneShotVideo=kind==ShapeType.Video?run.Token:Guid.Empty;
   imageUntil=kind==ShapeType.Image?deckClock.Elapsed.TotalSeconds+item.ImageSeconds:-1;
   engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene(list.Name,[new(run.Token,kind,item.Path,0,0,1920,1080,ScaleMode:profile.Scale)])));
  }ShowDeckStatus();
 }
 bool IsOwnVisual(Guid token)=>engine.State.Layers.TryGetValue(Plane.Media,out var s)&&s.Elements.Any(e=>e.Id==token);
 void StopDeck(MediaPlaylistRun run,bool clear){
  if(!run.Running)return;var token=run.Token;bool audio=run.Playlist!.Audio;run.Stop();
  if(audio){if(clear&&media.AudioToken==token)media.StopAudio();}
  else{imageUntil=-1;media.OneShotVideo=Guid.Empty;if(clear&&IsOwnVisual(token))engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Media));}
  ShowDeckStatus();
 }
 void AdvanceDeck(Guid token){
  var run=audioDeck.Running&&audioDeck.Token==token?audioDeck:visualDeck.Running&&visualDeck.Token==token?visualDeck:null;if(run==null)return;
  bool audio=run.Playlist!.Audio;if(audio&&media.AudioToken!=token||!audio&&!IsOwnVisual(token)){StopDeck(run,false);return;}
  var list=run.Playlist!;if(run.Advance(token)){PlayDeckItem(run);return;}
  if(audio){if(media.AudioToken==token&&list.Crossfade<=0)media.StopAudio();}else{imageUntil=-1;media.OneShotVideo=Guid.Empty;} // Preserve final visual frame, until operator clears or replaces it.
  ShowDeckStatus();
 }
 void DeckTick(){
  if(audioDeck.Running&&media.AudioToken!=audioDeck.Token)StopDeck(audioDeck,false);
  if(visualDeck.Running&&!IsOwnVisual(visualDeck.Token))StopDeck(visualDeck,false);
  if(visualDeck.Running&&imageUntil>=0&&deckClock.Elapsed.TotalSeconds>=imageUntil)AdvanceDeck(visualDeck.Token);
 }
 void ShowDeckStatus(){SyncDeckStop();string show(MediaPlaylistRun r)=>r.Running?$"{r.Playlist!.Name}  {r.Index+1}/{r.Playlist.Items.Length}    {Path.GetFileName(r.Item!.Path)}":"";var a=show(audioDeck);var v=show(visualDeck);deckStatus.Text=string.Join("\n",new[]{a,v}.Where(x=>x.Length>0));if(deckStatus.Text.Length==0)deckStatus.Text="No active media playlist";deckStatus.Visibility=v+a==""?Visibility.Collapsed:Visibility.Visible;}
 string[] LibraryPaths()=>doc.MediaPaths??[];
 void RefreshMediaBins(){var lst=doc.MediaPlaylists??[];mediaBins.ItemsSource=lst;mediaBins.ItemTemplate=NamedTemplate("Name");mediaBins.SelectedItem=lst.FirstOrDefault(p=>p.Id==currentMediaBin);if(currentMediaBin!=null&&mediaBins.SelectedItem==null)currentMediaBin=null;SyncMediaNav();}
 void ChooseMediaBin(Guid? id){
  currentMediaBin=id;
  var selected=(doc.MediaPlaylists??[]).FirstOrDefault(p=>p.Id==id);
  if(selected==null){FilterMedia("all");SyncMediaNav();return;}
  MediaPlaylistItem[] shown;
  ClearMediaBinIssue();
  try{shown=selected.Folder==null?selected.Items:(selected with{Shuffle=false}).Resolve().Items;}
  catch(Exception e) when(e is IOException or UnauthorizedAccessException){
   shown=[];mediaBinIssue=e.Message;state.Text=e.Message;
  }
  mediaList.ItemsSource=shown.Select(i=>new MediaItem(i.Path)).ToArray();
  mediaShelf?.Sync();
 }
 void MediaPlaylistEditor(){
  var lists=doc.MediaPlaylists??[];
  var panel=new StackPanel{Margin=new Thickness(20,12,20,16)};var w=Dialog("Media playlists",panel,Math.Min(730,SystemParameters.WorkArea.Width),708);
  var combo=ProductionField(new ComboBox{ItemsSource=lists,ItemTemplate=NamedTemplate("Name")},"Saved media playlists");
  var name=new TextBox{Text="Pre-service"};
  var type=new ComboBox{ItemsSource=new[]{T("Visual backgrounds"),T("Audio")},SelectedIndex=0};
  var repeat=new CheckBox{Content=T("Repeat entire playlist"),Foreground=TextMain};
  var shuffle=new CheckBox{Content=T("Shuffle"),Foreground=TextMain};
  var effects=ProductionField(new CheckBox{Content=T("Sound effects"),Foreground=TextMain},"Sound effects","Play effects over the current music.");
  var cross=new TextBox{Text="0"};
  var folder=ProductionField(new TextBox{IsReadOnly=true},"Follow a folder");
  var items=new List<MediaPlaylistItem>();Guid? editing=null;
  var tracks=ProductionField(new ListBox{Height=136},"Playback order");
  var source=new ComboBox{ItemTemplate=NamedTemplate("Label")};var seconds=new TextBox{Text="8"};
  var hint=ProductionStatus();
  void redraw(int at=-1){
   tracks.ItemsSource=items.Select(i=>Path.GetFileName(i.Path)+(MediaPlaylistRun.IsImage(i.Path)?$"    {i.ImageSeconds:0.#} s":"")).ToArray();
   tracks.SelectedIndex=Math.Min(at,items.Count-1);
  }
  var create=Mini("New playlist",()=>{
   combo.SelectedIndex=-1;editing=null;name.Text=T("New playlist");shuffle.IsChecked=effects.IsChecked=false;
   cross.Text="0";folder.Text="";items=[];redraw();hint.Text="";name.Focus();name.SelectAll();
  });
  panel.Children.Add(Label("Saved media playlists"));combo.IsEnabled=lists.Length>0;panel.Children.Add(ProductionLine(combo,create));
  panel.Children.Add(ProductionPair("Playlist name",name,"Media type",type));
  var flags=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,Children={repeat,shuffle,effects}};
  var settings=new DockPanel{Margin=new Thickness(0,8,0,0)};
  var fadeLabel=Label("Crossfade (seconds, audio)");fadeLabel.Margin=new Thickness(8,0,8,0);fadeLabel.VerticalAlignment=VerticalAlignment.Center;
  cross.Width=64;ProductionField(cross,"Crossfade (seconds, audio)");
  foreach(var field in new FrameworkElement[]{cross,fadeLabel}){DockPanel.SetDock(field,Dock.Right);settings.Children.Add(field);}
  settings.Children.Add(flags);panel.Children.Add(settings);
  var clear=Mini("Clear",()=>folder.Text="","Stop following a folder");
  var pickFolder=ProductionButton("Choose…",hint,()=>{
   if(items.Count>0)throw new InvalidDataException(T("Remove the items or create a new playlist before following a folder."));
   var f=new Microsoft.Win32.OpenFolderDialog();if(f.ShowDialog(w)==true)folder.Text=f.FolderName;
  },"Choose a folder to follow");
  panel.Children.Add(Label("Follow a folder"));panel.Children.Add(ProductionLine(folder,pickFolder,clear));
  panel.Children.Add(Heading("Playback order"));panel.Children.Add(tracks);
  var sourceRow=ProductionPair("Add from imported media",source,"Still image duration (seconds)",seconds,192);panel.Children.Add(sourceRow);
  var library=LibraryPaths().Select(x=>new MediaItem(x)).ToArray();
  double value(TextBox field,double min,double max){
   if(double.TryParse(field.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)&&n>=min&&n<=max)return n;
   field.Focus();field.SelectAll();throw new InvalidDataException(string.Format(T("Enter a value from {0} to {1}."),min,max));
  }
  var add=ProductionButton("Add item",hint,()=>{
   if(source.SelectedItem is not MediaItem m)return;
   if(MediaPlaylistRun.IsAudio(m.Path)!=(type.SelectedIndex==1))throw new InvalidDataException("Choose matching audio or visual media");
   items.Add(new(Guid.NewGuid(),m.Path,MediaPlaylistRun.IsImage(m.Path)?value(seconds,1,600):8));redraw(items.Count-1);
  });
  void move(int shift){
   int i=tracks.SelectedIndex,n=i+shift;if(i<0||n<0||n>=items.Count)return;
   (items[i],items[n])=(items[n],items[i]);redraw(n);
  }
  var up=Mini("Move up",()=>move(-1));var down=Mini("Move down",()=>move(1));
  var remove=Mini("Remove",()=>{if(tracks.SelectedIndex>=0){int i=tracks.SelectedIndex;items.RemoveAt(i);redraw(i);}});
  panel.Children.Add(ProductionActions(add,up,down,remove));panel.Children.Add(hint);
  void sync(){
   bool manual=folder.Text.Length==0,audio=type.SelectedIndex==1;
   effects.IsEnabled=cross.IsEnabled=fadeLabel.IsEnabled=audio;
   if(!audio&&(!double.TryParse(cross.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var rate)||
    !double.IsFinite(rate)||rate<0||rate>20))cross.Text="0";
   clear.IsEnabled=!manual;sourceRow.IsEnabled=manual;
   seconds.IsEnabled=source.SelectedItem is MediaItem m&&MediaPlaylistRun.IsImage(m.Path);
   add.IsEnabled=manual&&source.SelectedIndex>=0&&items.Count<2000;
   int at=tracks.SelectedIndex;up.IsEnabled=at>0;down.IsEnabled=at>=0&&at<items.Count-1;remove.IsEnabled=at>=0;
   type.IsEnabled=items.Count==0;
   if(!manual){hint.Text=T("The folder is read in name order when playback starts.");hint.Foreground=TextMuted;}
   else if(source.Items.Count==0){hint.Text=T("Import matching media or choose a folder.");hint.Foreground=TextMuted;}
   else hint.Text="";
  }
  void filter(){
   source.ItemsSource=library.Where(m=>MediaPlaylistRun.IsAudio(m.Path)==(type.SelectedIndex==1)).ToArray();
   source.SelectedIndex=source.Items.Count>0?0:-1;sync();
  }
  tracks.SelectionChanged+=(_,_)=>sync();source.SelectionChanged+=(_,_)=>sync();folder.TextChanged+=(_,_)=>sync();
  type.SelectionChanged+=(_,_)=>filter();create.Click+=(_,_)=>sync();remove.Click+=(_,_)=>sync();filter();
  combo.SelectionChanged+=(_,_)=>{
   if(combo.SelectedItem is not MediaPlaylist p)return;
   editing=p.Id;name.Text=p.Name;type.SelectedIndex=p.Audio?1:0;repeat.IsChecked=p.Repeat;shuffle.IsChecked=p.Shuffle;
   effects.IsChecked=p.Effects;cross.Text=p.Crossfade.ToString(System.Globalization.CultureInfo.InvariantCulture);
   folder.Text=p.Folder??"";items=p.Items.ToList();redraw(0);sync();
  };
  var save=Primary(ProductionButton("Save playlist",hint,()=>{
   bool audio=type.SelectedIndex==1;
   var p=new MediaPlaylist(editing??Guid.NewGuid(),name.Text.Trim(),audio,repeat.IsChecked==true,items.ToArray(),
    shuffle.IsChecked==true,value(cross,0,20),folder.Text==""?null:folder.Text,audio&&effects.IsChecked==true);
   var updated=lists.Where(x=>x.Id!=p.Id).Append(p).ToArray();Rebase(doc with{MediaPlaylists=updated});
   currentMediaBin=p.Id;RefreshMediaBins();ChooseMediaBin(p.Id);w.Close();
  }));
  var actions=ProductionActions(Mini("Cancel",w.Close),save);actions.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(actions);
  if(lists.Length>0)combo.SelectedIndex=Math.Max(0,Array.FindIndex(lists,p=>p.Id==currentMediaBin));
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
}
