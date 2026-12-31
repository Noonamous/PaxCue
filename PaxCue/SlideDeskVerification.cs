#if !MAC
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // Exercise the real operator controls in the isolated rehearsal. No system input,
 // saved monitor assignment, or output window is needed to inspect the slide desk.
 async Task<string> VerifySlideDesk(){
  if(!verify||activeEditorMode!=null)throw new InvalidOperationException("Use an idle verification window for the slide desk.");
  var prior=doc;var pl=playlist;var w=Width;var h=Height;var drawer=mediaVisible;
  var simple=sundayView;var view=viewTabs!.SelectedIndex;var size=cardWidth;var open=orderOpen;
  static void check(bool ok,string what){
   if(!ok)throw new InvalidOperationException("Slide desk check failed: "+what);
  }
  async Task settle(){
   using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(6));
   UpdateLayout();
   await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle,timeout.Token);
   UpdateLayout();
  }
  CueCard card(int i)=>CardAtIndex(i)??throw new InvalidOperationException("Missing cue "+i);
  void inView(CueCard c){
   check(CardPlace(c) is Rect box&&box.Top>=cueScroll!.VerticalOffset-1&&
    box.Bottom<=cueScroll.VerticalOffset+cueScroll.ViewportHeight+1,$"cue {c.Index+1} clipped at {Width} x {Height}, {CardPlace(c)}, offset {cueScroll!.VerticalOffset}, viewport {cueScroll.ViewportHeight}");
  }
  void color(Brush? fill,Brush? ink,string authored,string name){
   var exact=Tone(authored);
   check(fill is SolidColorBrush actual&&actual.Color==exact.Color,"wrong authored color on "+name);
   double l1=Luminance(exact),l2=Luminance(ink!);
   check((Math.Max(l1,l2)+.05)/(Math.Min(l1,l2)+.05)>=4.5,"low contrast on "+name);
  }
  void identity(CueCard c){
   var o=c.Cue;
   color(c.GroupLabel?.Background,c.NameLabel?.Foreground,o.Color,"group "+(c.Index+1));
   color((c.NumberLabel?.Parent as Border)?.Background,c.NumberLabel?.Foreground,o.Cue.Color??o.Color,"number "+(c.Index+1));
   var strip=c.GroupLabel??throw new InvalidOperationException("Missing section strip");
   var origin=strip.TranslatePoint(new Point(),c);
   check(strip.CornerRadius==new CornerRadius(0)&&Math.Abs(origin.X-c.BorderThickness.Left)<=1&&
    Math.Abs(origin.X+strip.ActualWidth-(c.ActualWidth-c.BorderThickness.Right))<=1,
    $"section strip must span the card on {c.Index+1} at {Width}");
   check(c.NameLabel!.Text==CueName(o)&&c.NumberLabel!.Text==(c.Index+1).ToString(),
    "section and slide number readable without color");
   if(c.Tag1 is {Visibility:Visibility.Visible} state){
    var panel=(Border)state.Parent;
    var x=panel.TranslatePoint(new Point(),strip).X;
    check(ReferenceEquals(panel.Background,Ui.House)&&Math.Abs(x+panel.ActualWidth-strip.ActualWidth)<=1&&
     Math.Abs(panel.ActualHeight-strip.ActualHeight)<=1,"state at the edge of the strip");
    double a=Luminance(panel.Background),b=Luminance(state.Foreground);
    check((Math.Max(a,b)+.05)/(Math.Min(a,b)+.05)>=4.5,"insufficient live or next contrast");
   }
  }
  void picture(int i){
   var c=card(i);identity(c);
   var face=c.Face??throw new InvalidOperationException("Missing vector preview for cue "+(i+1));
   var label=c.NameLabel!;
   check(face.ActualWidth>100&&Math.Abs(face.ActualWidth*9/16-face.ActualHeight)<2,"preview aspect ratio "+(i+1));
   double bottom=face.TranslatePoint(new Point(0,face.ActualHeight),c).Y;
   var strip=c.GroupLabel!;
   check(Math.Abs(strip.TranslatePoint(new Point(),c).Y-bottom)<=1&&
    Math.Abs(strip.ActualWidth-face.ActualWidth)<=1&&Math.Abs(strip.ActualHeight-24)<=1,
    $"section strip must join the full preview at {Width} on cue {i+1}");
   foreach(var t in new[]{c.NumberLabel,label,c.Tag1,c.SelectedMark}){
    if(t==null||!t.Shown())continue;
    var p=t.TranslatePoint(new Point(),c);
    check(p.Y>=bottom-1&&p.X>=0&&p.X+t.ActualWidth<=c.ActualWidth+1&&p.Y+t.ActualHeight<=c.ActualHeight+1,
     $"caption overlap on cue {i+1} ({t.Text}) at {Width}");
   }
   check(label.ActualWidth>=20,$"missing cue name on {i+1} at {Width}, card {c.ActualWidth}, label {label.ActualWidth}");
  }
  try{
   if(simple)SetSundayView(false);
   Width=1536;Height=900;
   var sample=SampleService();var song=sample.Library[1];var plan=sample.Playlists[0];
   var marked=song.Cues[1] with{Notes="Pause for the reading.",Hotkey="Q",Color="#FCE684",
    Follow=new AutoFollow(45),Actions=[new CueAction(ActionKind.ClearPlanes,Plane.Message)]};
   var revised=song with{Cues=song.Cues.Select(c=>c.Id==marked.Id?marked:c).ToArray()};
   sample=sample with{Library=sample.Library.Select(p=>p.Id==song.Id?revised:p).ToArray()};
   LoadWorkspace(sample,plan.Id);ShowPlaylistDetail();PickView(0);
   if(!mediaVisible)ToggleMedia();
   setList.SelectedItem=setList.Items.OfType<SetRow>().Single(r=>r.Entry.Id==plan.Entries[1].Id);
   if(!orderOpen)Press(this,"Show or hide arrangement");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));engine.Take(3);
   await settle();
   var live=engine.State;
   void held(string where)=>check(ReferenceEquals(engine.State,live)&&engine.Cursor==3,"unexpected take during "+where);
   await VerifyOperatorPopups(card(3),settle);held("slide context menu");
   check(orderCells.Count==6&&stripModel?.Entry.Id==plan.Entries[1].Id,"selected song order");
   foreach(var (idx,button,_) in orderCells){
    var group=song.Groups.Single(g=>g.Id==stripModel!.Order[idx]);
    color(button.Background,button.Foreground,group.Color,"arrangement visit "+idx);
    check(orderLiveMarks[idx].Shown()==(idx==0),"incorrect current group mark");
   }
   foreach(var b in groupChoices.Children.OfType<Button>()){
    var g=song.Groups.Single(g=>g.Id==((OrderOffer)b.Tag).Group);
    var add=((StackPanel)b.Content).Children.OfType<Border>().Single();
    color(add.Background,((TextBlock)add.Child).Foreground,g.Color,"group source "+g.Name);
   }
   check(card(3).Cue.CueId==marked.Id&&AutomationProperties.GetAcceleratorKey(card(3))=="Q","assigned shortcut");
   check(card(3).Tag1?.Text==LiveLabel&&card(4).Tag1?.Text==T("Next"),"live and next cues");
   var widths=new List<string>();
   foreach(var (width,height) in new[]{(1536,900),(1366,768),(1060,640)}){
    Width=width;Height=height;await settle();
    RevealCue(card(3),false);await settle();
    inView(card(3));picture(3);picture(4);
    check(orderView.ScrollableWidth<1,$"six-visit arrangement clipped at {width} ({orderView.ScrollableWidth})");
    widths.Add($"{width} x {height} ({cueScroll!.ActualWidth:0} wide desk)");
    SaveWhole($"slide-desk-{width}.png");
    ChooseSlide(3,false);await settle();
    check(card(3).SelectedMark!.Shown()&&card(3).Tag1?.Text==LiveLabel&&card(3).BorderBrush==Accent,"selected live cue");
    picture(3);ClearChosen();
    Press(orderChips,"Go to Chorus, part 4");await settle();
    check(LocatedIndex==6&&cueHighlight.Shown()&&card(6).Cue.CueId==card(4).Cue.CueId,"second chorus target");
    inView(card(6));picture(6);held("order jump");
    if(width==1060)SaveWhole("slide-desk-repeat.png");
    ClearOrderLocation();RevealCue(card(3),false);await settle();
   }
   cardWidth=130;ResizeCards();await settle();RevealCue(card(3),false);
   ChooseSlide(3,false);await settle();picture(3);inView(card(3));ClearChosen();
   cardWidth=size;ResizeCards();
   foreach(int mode in new[]{1,2}){
    PickView(mode);await settle();RevealCue(card(3),false);await settle();
    var words=Within<TextBlock>(card(3)).Select(t=>t.Text).ToArray();
    check(card(3).Face==null&&words.Any(x=>x.Contains("sleeping fields"))&&words.All(x=>!x.Contains(marked.Notes)),"public text only");
    inView(card(3));identity(card(3));held("text view");
    SaveWhole(mode==1?"slide-desk-words.png":"slide-desk-outline.png");
   }
   SetSundayView(true);await settle();
   check(!tableView&&!easyView&&sundayPicture.Shown()&&sundayNote.Text==marked.Notes,"Sunday preview and operator note");
   color(sundayNextGroup.Background,sundayNextName.Foreground,card(4).Cue.Color,"Sunday next cue");
   identity(card(3));held("volunteer mode");SaveWhole("slide-desk-sunday.png");
   SetSundayView(false);await settle();
   check(tableView&&viewTabs.SelectedIndex==2,"full view restored");held("full view");
   SetSundayView(true);engine.Take(engine.Sequence.Count-1);await settle();
   check(!sundayPicture.Shown()&&sundayNext.Song==null&&sundayNextHead.Text==T("End of service"),"end of service");
   SetSundayView(false);PickView(0);
   var empty=new Playlist(Guid.NewGuid(),"Empty rehearsal",[]);
   LoadWorkspace(sample with{Playlists=[..sample.Playlists,empty]},empty.Id);ShowPlaylistDetail();await settle();
   check(cueCards.Count==0&&LocatedIndex<0&&!cueHighlight.Shown()&&
    Within<Button>(groupStack).Any(b=>b.Shown()&&b.IsEnabled),"empty service action and no stale target");
   SaveWhole("slide-desk-empty.png");
   await VerifyArrangementDesk(settle);
   await VerifyPlanningSurfaces(settle);
   await VerifyMediaShelf(settle,inView);
   return "Verified compact native context menus, checked colors, named ranges, arrow navigation, work-area edges, exact authored group and cue colors, contrast, full-width section strips, vector preview and caption separation, live plus selection, next, repeated chorus jump with unchanged live snapshot at "+
    string.Join(", ",widths)+", minimum zoom, large text, outline, Sunday mode, full view restoration, last cue, empty service, filtered order targeting, part colors, previews, repeated live edit, undo, redo, cut, service assignment, cancel, planner repeats and catalog previews, sorting, duplicate safety, drawer resizing, filtered deck stop and playlist targeting.";
  }finally{
   if(sundayView)SetSundayView(false);
   Width=w;Height=h;orderOpen=open;cardWidth=size;
   ClearOrderLocation();ClearChosen();LoadWorkspace(prior,pl);ShowPlaylistDetail();PickView(view);
   if(drawer!=mediaVisible)ToggleMedia();
   if(simple)SetSundayView(true);
   await settle();
  }
 }
 // Keep another arrangement first in the library and hide the target in the
 // service filter. The clicked service order still owns the edit and its repeats.
 async Task VerifyArrangementDesk(Func<Task> settle){
  var sample=SampleService();var song=sample.Library[1];var plan=sample.Playlists[0];var entry=plan.Entries[1];
  var full=song.Arrangements.Single();
  var alternate=new Arrangement(Guid.NewGuid(),"Short version",[song.Groups[2].Id,song.Groups[0].Id]);
  song=song with{Arrangements=[alternate,full]};
  sample=sample with{Library=sample.Library.Select(p=>p.Id==song.Id?song:p).ToArray()};
  LoadWorkspace(sample,plan.Id);ShowPlaylistDetail();PickView(0);
  if(!orderOpen)Press(this,"Show or hide arrangement");
  void pick(int index)=>setList.SelectedItem=setList.Items.OfType<SetRow>().Single(r=>r.Entry.Id==plan.Entries[index].Id);
  static void require(bool ok,string details){
   if(!ok)throw new InvalidOperationException("Arrangement desk check failed: "+details);
  }
  Window current()=>arrangementWindow??throw new InvalidOperationException("Song order window did not open.");
  void press(string command)=>Press(current(),command);
  void open(){
   Choose(orderMenu.ContextMenu,"Groups and arrangements…");
   current().UpdateLayout();
   require(Named<ComboBox>(current(),"Saved song orders").SelectedItem is Arrangement a&&a.Id==full.Id,"edited the wrong saved order");
  }
  try{
   pick(1);engine.Take(6);await settle();
   require(engine.State.Current?.GroupIndex==3,"fixture must begin on the second chorus");
   var live=engine.State;var untouched=doc;
   void held(string why)=>require(ReferenceEquals(live,engine.State)&&ReferenceEquals(live.Layers,engine.State.Layers),"changed output during "+why);
   var stale=orderMenu.ContextMenu;pick(2);await settle();
   Choose(stale,"Groups and arrangements…");require(arrangementWindow==null,"stale menu opened another song");
   pick(1);searchBox.Text="Steady Light";serviceFilter.Text="Welcome";await settle();
   require(orderEntry==entry.Id,"active song was lost when hidden by the filter");
   open();press("4. Chorus");await settle();
   var active=Named<Button>(current(),"4. Chorus");
   require(AutomationProperties.GetItemStatus(active)==T("Selected")&&Within<Surface>(current()).Any(),"repeated group preview");
   SaveWhole("parts-chorus.png",current());
   current().Width=700;current().Height=540;await settle();SaveWhole("parts-compact.png",current());
   press("Delete");require(Within<TextBlock>(current()).Any(t=>t.Text.Contains("service")&&t.Foreground==Ui.Bad),"in-use deletion guard");
   press("1. Verse 1");await settle();
   press("Part color #C98B3C");await settle();
   var input=Named<TextBox>(current(),"Part name");input.Text="First verse";
   require(Named<Button>(current(),"1. First verse").Background==Tone("#C98B3C"),"part color and label refresh");
   press("Move Verse 1 a down");await settle();
   require(Named<Button>(current(),"Move Verse 1 a up").IsEnabled&&input.Text=="First verse","renamed group lost a slide move");
   var list=Named<ListBox>(current(),"Song parts");list.SelectedIndex=2;await settle();
   require(input.Text=="Verse 2","keyboard part selection failed");
   press("New part");press("Delete part");press("Duplicate");press("Rename arrangement");
   Named<TextBox>(current(),"Song order name").Text="Alternative ending";press("Apply name");
   press("New");press("Delete");press("Cancel");await settle();
   require(doc==untouched&&arrangementWindow==null,"cancel discarded more than the draft");held("cancel");
   searchBox.Text="";serviceFilter.Text="";await settle();pick(1);
   open();press("2. Chorus");press("Repeat");press("Save song order");await settle();held("inserting a repeat");
   var changed=doc.Library.Single(p=>p.Id==song.Id);
   require(changed.Arrangements[0]==alternate&&changed.Arrangements[1].GroupIds.Length==7&&
      engine.Cursor==7&&engine.Sequence[7].GroupIndex==4&&orderCells[4].Chip.BorderBrush==Accent,
      "original live chorus did not follow its own visit");
   UndoDraft();await settle();require(engine.Cursor==6,"undo repeat");held("undo");
   RedoDraft();await settle();require(engine.Cursor==7,"redo repeat");held("redo");
   open();press("5. Chorus");press("Remove");press("Save song order");await settle();held("cut");
   require(engine.BetweenGroups&&cueCards.All(c=>c.BorderBrush!=Accent),"cut left a false live mark");
   UndoDraft();await settle();require(engine.Cursor==7,"undo cut");held("undo cut");
   open();press("1. Verse 1");press("Move right");press("Move left");press("Duplicate");press("Rename arrangement");
   Named<TextBox>(current(),"Song order name").Text="Late service";press("Apply name");
   var assign=Within<CheckBox>(current()).Single(b=>b.Shown()&&Equals(b.Content,T("Use in this service")));
   require(assign.IsChecked!=true,"copy reassigned the service without consent");
   assign.IsChecked=true;press("Save song order");await settle();held("service assignment");
   var saved=doc.Library.Single(p=>p.Id==song.Id).Arrangements.Single(a=>a.Name=="Late service");
   require(doc.Playlists.Single(p=>p.Id==plan.Id).Entries.Single(e=>e.Id==entry.Id).ArrangementId==saved.Id,"assigned the wrong entry");
   openCopy();
   void openCopy(){
    Choose(orderMenu.ContextMenu,"Groups and arrangements…");current().UpdateLayout();
    require(Named<ComboBox>(current(),"Saved song orders").SelectedItem is Arrangement copy&&copy.Id==saved.Id,"reopen saved copy");
    press("Cancel");
   }
  }finally{
   arrangementWindow?.Close();searchBox.Text="";serviceFilter.Text="";
  }
 }

}
#endif
