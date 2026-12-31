#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 async Task VerifyMediaShelf(Func<Task> settle,Action<CueCard> inView){
  var sample=SampleService();
  var path=VerificationFiles.Folder;
  var sound=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));
  var still=Path.Combine(path,"Opening.jpg");
  var missing=Path.Combine(path,"Unavailable.png");
  var absent=Path.Combine(path,"Removed media folder");
  var empty=new MediaPlaylist(Guid.NewGuid(),"Guest slides",false,false,[]);
  var linked=new MediaPlaylist(Guid.NewGuid(),"Evening service",false,false,[],Folder:absent);
  var deck=new MediaPlaylist(Guid.NewGuid(),"Welcome loop",false,true,[new(Guid.NewGuid(),still,60)]);
  static void require(bool ok,string reason){
   if(!ok)throw new InvalidOperationException("Media drawer check failed: "+reason);
  }
  Button item(string name)=>Named<Button>(mediaDrawer!,name);
  void filter(string kind){FilterMedia(kind);SyncMediaNav();}
  void bin(MediaPlaylist which){
   var entry=mediaNav.Items.OfType<NavItem>().Single(n=>n.Id==which.Id&&n.Kind=="bin");
   mediaNav.ScrollIntoView(entry);mediaNav.SelectedItem=entry;
  }
  bool says(string words)=>Within<TextBlock>(mediaDrawer!).Any(t=>t.Shown()&&t.Text.Contains(words));
  try{
   Width=1520;Height=900;
   if(mediaVisible)ToggleMedia();
   LoadWorkspace(sample,sample.Playlists[0].Id);ShowPlaylistDetail();PickView(0);
   ClearOrderLocation();ClearChosen();filter("all");
   engine.Take(4);await settle();
   var current=CardAtIndex(4)!;RevealCue(current,false);await settle();
   var scenery=LivingPictures.For([RehearsalScenery.Make("Opening",0)]).Single();
   File.WriteAllBytes(still,Convert.FromBase64String(scenery.Data));
   var live=engine.State;
   ToggleMedia();await settle();inView(current);
   Width=1060;Height=640;await settle();inView(current);
   require(says("Drop media here")&&mediaList.Parent is Grid{AllowDrop:true},"empty library or drop target");
   SaveWhole("media-shelf-empty.png");
   ToggleMedia();await settle();
   ToggleMedia();await settle();inView(current);
   mediaRow!.Height=new GridLength(168);await settle();inView(current);
   LocateOrderCue(CardAtIndex(8)!);await settle();
   mediaRow.Height=new GridLength(152);await settle();
   require(LocatedIndex==8,"lost explicit browsing target");inView(CardAtIndex(8)!);
   ClearOrderLocation();cueScroll!.ScrollToEnd();await settle();
   ToggleMedia();await settle();ToggleMedia();await settle();
   require(cueScroll.VerticalOffset>CardPlace(current)!.Value.Bottom,"manual scroll returned to live cue");
   RevealCue(current,false);await settle();
   require(ReferenceEquals(live,engine.State),"drawer resized the live program");

   var populated=sample with{MediaPaths=File.Exists(sound)?[still,sound,missing]:[still,missing],MediaPlaylists=[empty,linked,deck]};
   LoadWorkspace(populated,sample.Playlists[0].Id);ShowPlaylistDetail();engine.Take(4);await settle();
   mediaRow.Height=new GridLength(152);filter("all");await settle();
   live=engine.State;
   var take=item("Take the chosen item as background or audio");var prop=item("Show in front of slides");
   require(!take.IsEnabled&&!prop.IsEnabled,"take enabled without a selection");
   mediaList.SelectedIndex=0;await settle();
   require(take.IsEnabled&&prop.IsEnabled&&Within<Image>(mediaList).Any(i=>i.Source!=null&&i.Stretch==Stretch.Uniform),"still image preview or commands");
   SaveWhole("media-shelf-still.png");
   if(File.Exists(sound)){
    mediaList.SelectedIndex=1;await settle();
    require(take.IsEnabled&&!prop.IsEnabled&&!prop.Shown(),"audio presented as prop");
   }
   mediaList.SelectedIndex=mediaList.Items.Count-1;await settle();
   require(!take.IsEnabled&&item("Relink missing media").Shown()&&says("Missing"),"missing file action");
   SaveWhole("media-shelf-missing.png");
   bin(empty);await settle();
   require(says("This playlist is empty")&&!item("Play the chosen media playlist in order").Shown(),"empty manual playlist");
   SaveWhole("media-shelf-playlist.png");
   bin(linked);await settle();
   SaveWhole("media-shelf-folder.png");
   require(mediaBinIssue!=null&&says("was not found")&&item("Retry").Shown()&&item("Edit playlist").Shown(),"unavailable linked folder: "+mediaBinIssue);
   Press(mediaDrawer!,"Retry");await settle();require(currentMediaBin==linked.Id&&mediaList.Items.Count==0,"retry changed source");
   Press(mediaDrawer!,"Edit playlist");var w=Opened("Media playlists");
   try{
    require((Named<ComboBox>(w,"Saved media playlists").SelectedItem as MediaPlaylist)?.Id==linked.Id,"editor opened the first playlist");
   }finally{w.Close();}
   bin(deck);await settle();mediaList.SelectedIndex=0;
   require(item("Play the chosen media playlist in order").Shown()&&mediaBinIssue==null&&!state.Text.Contains("was not found"),"recovered playlist state");
   // Use a locally rendered still on the private verification engine. No
   // decoder, physical screen or output connection is opened.
   require(ReferenceEquals(live,engine.State),"browser changed live output before Take");
   Press(mediaDrawer!,"Run playlist");await settle();
   try{
    require(visualDeck.Running&&IsOwnVisual(visualDeck.Token)&&stopMediaDecks!.Shown(),"active stop hidden");
    SaveWhole("media-shelf-running.png");
    filter("video");await settle();
    require(says("No videos in this library")&&stopMediaDecks!.Shown(),"filter hid active playlist stop");
    var category=(ListBoxItem)mediaNav.ItemContainerGenerator.ContainerFromItem(mediaNav.SelectedItem);
    var start=category.TranslatePoint(new Point(),mediaNav).Y;
    require(start>=-1&&start+category.ActualHeight<=mediaNav.ActualHeight+1,"changed filter not in the visible list");
    SaveWhole("media-shelf-filter.png");
    Press(mediaDrawer!,"Stop");await settle();
    require(!visualDeck.Running&&!stopMediaDecks!.Shown()&&!engine.State.Layers.ContainsKey(Plane.Media),"filtered stop did not clear its own media");
    Press(mediaDrawer!,"All media");await settle();
    require(mediaKind=="all"&&currentMediaBin==null&&mediaList.HasItems,"filter reset");
   }finally{StopDeck(visualDeck,true);}
   require(ReferenceEquals(live.Current,engine.State.Current)&&engine.Cursor==4,"media playback changed the slide");
  }finally{
   filter("all");if(mediaVisible)ToggleMedia();
  }
 }
}
#endif
