using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Studio.Core;
namespace PresenterStudio;
// Drives the song order strip, folders, placeholders, groups, macros and content windows through their real controls while a slide is live.
public partial class MainWindow{
 Window Opened(string caption){var w=OwnedWindows.OfType<Window>().LastOrDefault(x=>x.Title==T(caption))??throw new InvalidOperationException("Preparation check failed: the window did not open: "+caption);w.UpdateLayout();return w;}
 static T Named<T>(DependencyObject root,string name) where T:FrameworkElement=>Within<T>(root).FirstOrDefault(x=>AutomationProperties.GetName(x)==name)??throw new InvalidOperationException("Preparation check failed: no control named "+name);
 static void Choose(ItemsControl menu,params string[] path){ItemsControl at=menu;foreach(var name in path)at=at.Items.OfType<MenuItem>().FirstOrDefault(i=>AutomationProperties.GetName(i)==name)??throw new InvalidOperationException("Preparation check failed: no menu item "+string.Join(" > ",path));Must(at.IsEnabled,path[^1]+" is disabled");at.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));}
 async Task<string> VerifyShowScreen(Func<Task> settle,Func<string,Task> shots){
  var sample=SampleService();var notice=new OverlayTemplate(Guid.NewGuid(),"Parking notice",Plane.Message,new("Notice",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,880,1920,160,"#D9101216"),new(Guid.NewGuid(),ShapeType.Text,"Car [[Plate]] has its lights on",80,900,1760,120,"#FFFFFF",56)]));
  sample=sample with{Overlays=[notice,new(Guid.NewGuid(),"Lower third",Plane.Prop,new("L3",[new(Guid.NewGuid(),ShapeType.Rectangle,"",100,800,900,170,"#C2487A"),new(Guid.NewGuid(),ShapeType.Text,"Pastor Dana Reed",130,820,840,120,"#FFFFFF",64,"Left")])),new(Guid.NewGuid(),"Corner star",Plane.Prop,new("Star",[new(Guid.NewGuid(),ShapeType.Star,"",1640,60,200,200,"#D19B43")]))],Macros=[new("Walk in",[new(ActionKind.StartTimer,Argument:"Service starts",Seconds:300)],"#4B8C6B","Before"),new("Sermon start",[new(ActionKind.ClearPlanes,Plane.Media)],"#A8508E","During")],Displays=[new(Guid.NewGuid(),"Band monitor",true),new(Guid.NewGuid(),"Pastor monitor",true),new(Guid.NewGuid(),"Main screen",false)]};
  LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);await settle();var live=engine.State.Current;var serial=engine.State.TakeSerial;void same(string at)=>Must(ReferenceEquals(engine.State.Current,live)&&engine.State.TakeSerial==serial,"live slide changed after "+at);
  Studio.Core.Playlist now()=>doc.Playlists.Single(p=>p.Id==playlist);void undoTo(Workspace d,string at){for(int i=0;i<12&&!ReferenceEquals(doc,d)&&doc!=d;i++)UndoDraft();Must(doc==d,"undo after "+at);}
  // Song order strip.
  var began=doc;var songRow=setList.Items.OfType<SetRow>().First(r=>r.Label=="Morning Over the Hills");setList.SelectedItem=songRow;await settle();var order=ServicePlanner.Sequence(doc.Library.Single(p=>p.Id==songRow.Entry.PresentationId),songRow.Entry);
  Must(orderBar!.Shown()&&orderCells.Count==order.Length&&orderEntry==songRow.Entry.Id,"song order strip shows the chosen song");Must(orderCells.Count(c=>Equals(c.Chip.BorderBrush,Accent))==1&&orderCells[live!.GroupIndex].Chip.BorderBrush==Accent,"the live part is marked");
  Choose(orderCells[1].Chip.ContextMenu,"Repeat Chorus");await settle();var longer=ServicePlanner.Sequence(doc.Library.Single(p=>p.Id==songRow.Entry.PresentationId),now().Entries.Single(e=>e.Id==songRow.Entry.Id));Must(longer.Length==order.Length+1&&longer[1]==longer[2]&&orderCells.Count==longer.Length,"repeat from the strip");same("changing the song order");
  Choose(orderCells[2].Chip.ContextMenu,"Remove from this service");await settle();Must(orderCells.Count==order.Length,"remove from the strip");undoTo(began,"the song order");Press(orderChips,"Go to Bridge, part "+(Array.FindLastIndex(order,g=>sample.Library[1].Groups.Single(x=>x.Id==g).Name=="Bridge")+1));same("going to a part");
  // Placeholders and headers.
  EditCurrentPlaylist(p=>ServicePlanner.AddPlaceholder(p,"Offering song",ServicePlanner.Lines(p).Length-2));await settle();var slot=setList.Items.OfType<SlotRow>().Single();await shots("show-screen");setList.SelectedItem=slot;var before=now().Entries.Length;ChooseForPlaceholder(slot);var w=Opened("Fill Offering song");Named<TextBox>(w,"Find a presentation").Text="Steady";w.UpdateLayout();SaveWindow("placeholder.png",w);Press(w,"Use this presentation");await settle();
  Must(now().Entries.Length==before+1&&!setList.Items.OfType<SlotRow>().Any()&&setList.Items.OfType<SetRow>().Count(r=>r.Label=="Steady Light")==2,"placeholder filled");same("filling a placeholder");undoTo(began,"placeholders");
  // Folders.
  MoveToFolder(sample.Playlists[1].Id,"Templates/Sunday");await settle();var nav=navPlaylists.Items.OfType<NavItem>().ToArray();Must(nav.Select(n=>(n.Name,n.Depth)).SequenceEqual([("Templates",0),("Sunday",1),(sample.Playlists[1].Name,2),(sample.Playlists[0].Name,0)]),"folders in the playlist list: "+string.Join(", ",nav.Select(n=>n.Name+n.Depth)));
  navPlaylists.SelectedItem=nav[0];await settle();Must(navPlaylists.Items.Count==2&&(navPlaylists.SelectedItem as NavItem)?.Id==playlist,"folder closes and the open service stays chosen");navPlaylists.SelectedItem=navPlaylists.Items[0];await settle();Must(navPlaylists.Items.Count==4,"folder opens");
  var cm=new ContextMenu();FillNavMenu(cm,navPlaylists.Items.OfType<NavItem>().First());Choose(cm,"Remove folder and keep its playlists");Must(doc.Playlists[1].Folder=="Sunday","folder removed, playlists kept");same("folders");undoTo(began,"folders");
  // Song groups and their keys.
  Must(CueHotkeys.FindGroup(engine.Sequence,3,"C",doc.GroupPresets)==-1,"group keys stay off until groups are saved");GroupPresetPanel();w=Opened("Song groups");var groups=Named<ListBox>(w,"Song groups");groups.SelectedIndex=6;w.UpdateLayout();Must(Named<TextBox>(w,"Group name").Text=="Chorus","chorus preset");Press(w,"Color #2F8F8F");Within<CheckBox>(w).Single().IsChecked=true;w.UpdateLayout();SaveWindow("song-groups.png",w);Press(w,"Save song groups");await settle();
  Must(doc.Library[1].Groups.Single(g=>g.Name=="Chorus").Color=="#2F8F8F","songs recolored");same("song groups");int chorus=CueHotkeys.FindGroup(engine.Sequence,engine.Cursor,"C",doc.GroupPresets,songRow.Entry.Id);Must(chorus>=0&&engine.Sequence[chorus].Section=="Chorus"&&engine.Sequence[chorus].CueIndex==0,"group key finds the chorus");
  var slideMenu=new ContextMenu();FillCueMenu(slideMenu,engine.Sequence[3],3);Choose(slideMenu,"Label color","Teal");Must(CueOf(engine.Sequence[3]).Color=="#2F8F8F","slide label color");undoTo(began,"groups");
  // Tiles and macros.
  if(livePanel is DependencyObject side)foreach(var name in new[]{"Props","Messages","Macros"}){var page=Within<TabControl>(side).First().Items.OfType<TabItem>().Single(t=>AutomationProperties.GetName(t)==name);Within<TabControl>(side).First().SelectedItem=page;await settle();SaveVisual("tiles-"+name.ToLowerInvariant()+".png",Host);}
  Must(Within<Surface>(propRows).Count()==0||Within<Surface>(propRows).Count()==2,"props drawn as pictures");Press(macroRows,"Walk in");Must(engine.State.TimerDeadline!=null,"macro tile runs");same("a macro tile");
  MacrosPanel();w=Opened("Macros");w.UpdateLayout();SaveWindow("macros.png",w);
  Must(!Named<Button>(w,"Move up").IsEnabled&&Named<Button>(w,"Move down").IsEnabled,"macro order bounds");
  Press(w,"Delete this macro");w.UpdateLayout();Must(Named<Button>(w,"Delete macro").Shown(),"inline macro deletion confirmation");
  Press(w,"Cancel");Must(ReferenceEquals(doc,began),"cancel macro deletion");
  Press(w,"Edit this macro");var edit=Opened("Edit macro");Must(Within<TextBox>(edit).First().Text=="Walk in","macro opens for editing");Within<TextBox>(edit).First().Text="Doors open";SaveWindow("macro-edit.png",edit);Choose(Named<Button>(edit,"Add an action").ContextMenu,"Clear","Clear props");Press(edit,"Move up");edit.UpdateLayout();SaveWindow("macro-edit.png",edit);Press(edit,"Save macro");Must(doc.Macros[0] is{Name:"Doors open",Color:"#4B8C6B",Collection:"Before",Actions:[{Kind:ActionKind.ClearPlanes,Target:Plane.Prop},{Kind:ActionKind.StartTimer}]},"macro renamed and reordered");w.Close();undoTo(began,"macros");
#if !MAC
  VerifySlideActionsDialog();
#endif
  // Message blanks.
  engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Message));bool refused=false;try{ShowWithBlanks(notice);}catch(InvalidDataException){refused=true;}Must(refused,"empty blank refused");blankBoxes[notice.Id][0].Box.Text="ABC 123";ShowWithBlanks(notice);Must(engine.State.Layers[Plane.Message].Elements.Any(e=>e.Value=="Car ABC 123 has its lights on"),"blank filled in");engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Message));
  // The slide editor with the newer settings.
  OpenEditMode(engine.Sequence[2]);await settle();Within<TabItem>(activeEditorMode!).First(t=>AutomationProperties.GetName(t)=="Build"||Equals(t.Header,"Build")).IsSelected=true;await settle();var byLine=Named<CheckBox>(activeEditorMode!,"One line for each click");byLine.IsChecked=true;byLine.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));await shots("edit-content");Press(activeEditorMode!,"Save & return to Show");Must(CueOf(engine.Sequence[2]).Visual.Elements.Any(e=>e.BuildLines),"line by line saved");same("editing a slide");undoTo(began,"the slide editor");
  // Default transition, masks, looks, timers, media.
  ShowPlaylistDetail();DefaultTransitionPanel();w=Opened("Default transition");Named<ComboBox>(w,"Whole show").SelectedItem="Dissolve";SaveWindow("default-transition.png",w);Press(w,"Save the default transition");Must(doc.Transition is{Kind:TransitionKind.Dissolve},"default transition saved");same("default transition");undoTo(began,"the default transition");
  MaskPanel();w=Opened("Screen masks");await settle();
  var masksBefore=doc;int previousCount=doc.Masks?.Length??0;
  Press(w,"Add the mask Circle");await settle();
  var maskList=Named<ListBox>(w,"Masks");
  Must(maskList.Items.Count==previousCount+1&&maskList.SelectedItem is StageTemplate,"added mask appears in the preview");
  // Selection becomes null while the list refreshes after deleting the last mask.
  maskList.SelectedIndex=-1;await settle();maskList.SelectedIndex=maskList.Items.Count-1;await settle();
  SaveWindow("masks.png",w);Press(w,"Remove this mask");await settle();
  Must(maskList.Items.Count==previousCount,"removing a mask clears its preview safely");
  w.Close();undoTo(masksBefore,"mask add and remove");OpenLookMatrix();NamedTimerPanel();MediaPlaylistEditor();
  var clip=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));
  Must(File.Exists(clip)&&new FileInfo(clip).Length>44,"real synthetic audio fixture for the media inspector");Rebase(doc with{MediaPaths=[clip]});mediaList.SelectedIndex=0;MediaInspector();w=Opened("Media inspector");await settle();SaveWindow("media-inspector.png",w);w.Close();same("content windows");
  if(themeWindow==null){OpenThemeGallery();await settle();SaveWindow("theme-gallery.png",themeWindow!);themeWindow!.Close();}OpenPlanner();await settle();planner!.AddPlaceholder();await shots("planner-placeholder");CloseMode();same("the planner");
  var control=await VerifyShowApi(settle);
  return control+"; song order strip, placeholders, playlist folders, song groups and keys, slide colors, picture tiles, macro editing, message blanks, line by line and default transition through their real controls";
 }
}
