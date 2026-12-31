#if !MAC
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 async Task VerifyPlanningSurfaces(Func<Task> settle){
  var sample=SampleService();var plan=sample.Playlists[0];var entry=plan.Entries[1];var song=sample.Library[1];
  static void require(bool ok,string detail){
   if(!ok)throw new InvalidOperationException("Plan and library check failed: "+detail);
  }
  try{
   Width=1520;Height=900;
   LoadWorkspace(sample,plan.Id);ShowPlaylistDetail();engine.Take(6);await settle();
   var live=engine.State;
   void same(string reason)=>require(ReferenceEquals(live,engine.State),"output changed while "+reason);
   OpenPlanner();var schedule=planner!;schedule.Select(entry.Id);await settle();
   require(Within<Thumb>(schedule.SongList).Any(t=>t.Picture!=null&&t.ActualWidth>=60),"no source previews");
   foreach(var color in song.Groups.Select(g=>g.Color).Distinct())
    require(Within<Border>(schedule.Inspector).Any(b=>b.Background is SolidColorBrush ink&&ink.Color==Tone(color).Color),
      "missing native order color "+color);
   SaveWhole("planning-service.png");
   Width=1060;Height=640;await settle();SaveWhole("planning-compact.png");
   var header=plan.Sections![0];schedule.Select(header.Id);await settle();
   Press(schedule.Inspector,"Section color "+ServicePlanner.Palette[2]);await settle();
   require(schedule.Current.Sections!.Single(s=>s.Id==header.Id).Color==ServicePlanner.Palette[2],"section color");
   SaveWhole("planning-section.png");schedule.Undo();
   schedule.Search.Text="Gather In";await settle();
   require(schedule.SongList.Items.Count==2,"same-title rush search");
   Press(activeEditorMode!,"Add to plan");
   require(state.Text.Contains("2 songs match"),"ambiguous selection warning");
   schedule.Search.Text="ccli:9000204";await settle();
   require(schedule.SongList.Items.Count==1&&!state.Text.Contains("2 songs match"),"stale ambiguous search warning");
   schedule.Search.Text="Gather In";Press(activeEditorMode!,"Add to plan");
   state.Text="Waiting for output";schedule.Search.Text="";
   require(state.Text=="Waiting for output","search cleared a newer message");state.Text="";
   schedule.Select(entry.Id);
   Press(schedule.Inspector,"Repeat Chorus");await settle();
   var edit=schedule.Current.Entries.Single(e=>e.Id==entry.Id);
   require(ServicePlanner.Sequence(schedule.Work.Library.Single(p=>p.Id==song.Id),edit).Length==7,"repeat did not enter plan draft");
   schedule.Undo();schedule.Redo();same("editing the service");
   require(ReferenceEquals(doc,sample),"uncommitted plan modified workspace");
   schedule.Save();await settle();same("saving the plan");
   require(engine.Cursor==7&&engine.Sequence[7].GroupIndex==4,"new chorus displaced the original live occurrence");
   UndoDraft();await settle();same("undoing service change");require(engine.Cursor==6,"wrong chorus after undo");
   OpenPlanner();schedule=planner!;schedule.Select(entry.Id);Press(schedule.Inspector,"Repeat Chorus");
   var assigned=Named<TextBox>(schedule.Inspector,"Note for this service");
   assigned.Text="Pause before the final chorus";schedule.Save();await settle();same("saving mixed edits");
   require(!ReferenceEquals(doc,sample)&&doc.Playlists[0].Entries[1].Note==assigned.Text,"mixed plan edit was lost");
   UndoDraft();await settle();same("restoring mixed edits");

   OpenLibraryManager();var lib=libraryManager!;lib.Select(song.Id);await settle();
   require(Within<Thumb>(lib.List).Any(tile=>tile.Picture!=null&&tile.ActualWidth>=90),"catalog preview missing");
   var preview=Within<Surface>(lib.Side).Single();
   require(Math.Abs(preview.ActualHeight-preview.ActualWidth*9/16)<2,"library preview is letterboxed");
   var first=preview.Song;Press(lib.Side,"Next library slide");await settle();
   require(preview.Song?.CueId==song.Cues[1].Id&&preview.Song!=first,"library next preview");
   Press(lib.Side,"Previous library slide");await settle();same("browsing library slides");
   require(preview.Song?.CueId==song.Cues[0].Id,"library previous preview");
   SaveWhole("library-compact.png");
   Width=1520;Height=900;await settle();SaveWhole("library-inspector.png");
   var title=Named<TextBox>(lib.Side,"Title");
   title.Text="";Press(lib.Side,"Save changes");
   require(doc.Library.Single(p=>p.Id==song.Id).Title==song.Title&&title.Text=="","empty title modified song");
   title.Text=song.Title;
   Press(activeEditorMode!,"Sort by Presentation");await settle();
   require(lib.Ids().SequenceEqual([song.Id])&&lib.List.Items[0].ToString()!.StartsWith("Gather In"),"presentation sort or selection");
   Press(activeEditorMode!,"Sort by Presentation");Press(activeEditorMode!,"Sort by Presentation");
   require(lib.List.Items[0].ToString()!.StartsWith("Welcome"),"catalog order restoration");
   lib.Search.Text="ccli:9000204";await settle();require(lib.List.Items.Count==1,"CCLI search");
   lib.Search.Text="unlikely-title-8675309";await settle();SaveWhole("library-empty.png");
   Press(activeEditorMode!,"Clear filters");await settle();lib.Show(4);await settle();
   require(lib.Groups.Items.Count==2,"duplicate groups");
   lib.Groups.SelectedItem=lib.Groups.Items.OfType<LibraryMode.GroupRow>().Single(g=>!g.Group.CanMerge);
   await settle();require(!Within<Button>(lib.Side).Any(b=>Equals(b.Content,"Keep this one")),"offered merge for conflicting CCLI");
   SaveWhole("library-conflicting-numbers.png");same("reviewing duplicates");
   lib.Show(0);lib.Select(song.Id);await settle();
   Press(lib.Side,"Add to current service");await settle();
   require(doc.Playlists.Single(p=>p.Id==plan.Id).Entries[^1].PresentationId==song.Id,"service destination");
   same("adding the presentation");CloseMode();UndoDraft();await settle();
  }finally{if(activeEditorMode!=null)CloseMode();}
 }
}
#endif
