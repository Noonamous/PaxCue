#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 internal async Task<string> VerifyDraftInterface(){
  if(!verify||activeEditorMode!=null)throw new InvalidOperationException("Draft checks need an idle verification window.");
  var prior=doc;var priorList=playlist;var fixtureId=Guid.NewGuid();
  static bool preview(UIElement target,Key key){
   var source=PresentationSource.FromVisual(target)??throw new InvalidOperationException("Detached picker control.");
   var args=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,key){RoutedEvent=UIElement.PreviewKeyDownEvent};
   target.RaiseEvent(args);return args.Handled;
  }
  try{
   var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);ShowPlaylistDetail();
   var live=engine.State;
   OpenPlanner();var plan=planner!;plan.AddPlaceholder();plan.Select();UpdateLayout();
   var baseline=plan.Work;var start=Named<TextBox>(plan.Inspector,"Start time");var name=Named<TextBox>(plan.Inspector,"Name");
   start.Text="25:99";TestHand.Press(start,Key.Enter);name.Text="Draft service";
   Press(activeEditorMode!,"Save plan (Ctrl+S)");
   Must(planner==plan&&ReferenceEquals(plan.Work,baseline)&&ReferenceEquals(doc,sample)&&Equals(start.ToolTip,plan.Status),"invalid time keeps both pending fields and leaves the workspace alone");
   plan.Undo();plan.PlanList.SelectedIndex=1;
   Must(plan.Ids().Length==0&&ReferenceEquals(plan.Work,baseline)&&start.Text=="25:99"&&name.Text=="Draft service"&&ReferenceEquals(start,Named<TextBox>(plan.Inspector,"Start time")),"undo and row navigation keep the invalid inspector");
   var service=Named<ComboBox>(activeEditorMode!,"Service");service.SelectedIndex=1;
   Must(service.SelectedIndex==0&&plan.Current.Id==sample.Playlists[0].Id&&start.Text=="25:99","invalid edits cannot transfer to another service");
   start.Text="09:14";TestHand.Press(start,Key.Enter);
   Must(plan.Current.StartsAt=="09:14"&&plan.Current.Name=="Draft service","correcting the bad field applies both edits");
   plan.Undo();Must(ReferenceEquals(plan.Work,baseline),"the correction is one undo step");plan.Redo();
   var item=plan.Current.Entries.First();plan.Select(item.Id);
   var length=Named<TextBox>(plan.Inspector,"Length");length.Text="5:99";plan.Save();
   Must(planner==plan&&length.Text=="5:99"&&ReferenceEquals(doc,sample),"invalid lengths also block saving");
   length.Text="5:12";plan.Save();
   Must(planner==null&&doc.Playlists[0].Entries.First().PlannedSeconds==312&&doc.Playlists[0].StartsAt=="09:14","saving takes the still-focused corrected value");

   int chosen=0,canceled=0;
   var picker=PlanSongPicker("gather in",_=>chosen++,()=>canceled++);Host.Children.Add(picker);
   try{
    UpdateLayout();var list=Within<ListBox>(picker).Single();list.SelectedIndex=0;
    var cancel=Within<Button>(picker).Single(b=>Equals(b.Content,T("Cancel")));
    Must(!preview(cancel,Key.Enter)&&chosen==0,"the song picker must not steal Enter from Cancel");
    cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Must(canceled==1&&chosen==0,"Cancel does not choose a song");
    Must(preview(list,Key.Enter)&&chosen==1&&preview(Within<TextBox>(picker).Single(),Key.Enter)&&chosen==2,"Enter still chooses from the list and search box");
    Must(preview(list,Key.Escape)&&canceled==2,"Escape still closes the picker");
   }finally{Host.Children.Remove(picker);}

   // The verify window redirects this store into the disposable verification folder.
   new BibleStore(BibleFolder).Save(new(fixtureId,"Draft test","Synthetic",[new Verse("John",1,1,"A synthetic passage.")]));
   BiblePanel();Must(await Until(()=>bibleMode?.Ready==true,5000),"Bible mode ready");
   var bible=bibleMode!;bible.Query.Text="absenttestquartz";bible.Find();UpdateLayout();
   bool emptyHeading()=>Within<TextBlock>(activeEditorMode!).Any(t=>t.Text==T("No matching verses"));
   Must(emptyHeading()&&bible.Found.Items.Count==0,"an empty search has feedback");
   bible.Query.Text="replacement";UpdateLayout();
   Must(!emptyHeading()&&bible.Found.Parent==null&&bible.Run.Length==0,"new typing immediately clears stale zero-hit results");
   // Use the real routed key path with a counter in place of a take. The
   // layout rehearsal separately checks taking this kind of slide live.
   var version=Named<ComboBox>(activeEditorMode!,"Translation");
   version.SelectedItem=version.Items.OfType<BibleVersion>().Single(v=>v.Id==fixtureId);
   bible.Query.Text="John 1:1";bible.Find();UpdateLayout();
   var verse=bible.Cards.Single();int invokes=0;
   var take=verse.Take;verse.Take=()=>invokes++;
   try{
    Must(verse.Focusable&&KeyboardNavigation.GetIsTabStop(verse)&&preview(verse,Key.Enter)&&invokes==1&&
     preview(verse,Key.Space)&&invokes==2,"Tab-reachable Bible preview accepts Enter and Space exactly once");
    bible.Query.Text="replacement";UpdateLayout();
    Must(bible.Cards.Count==0&&verse.Parent==null,"changing the query detaches the old card");
    // Keep the old control in the visual tree to exercise the window's stale-card guard.
    Host.Children.Add(verse);
    try{Must(preview(verse,Key.Enter)&&invokes==2,"an old Bible card cannot be taken");}
    finally{Host.Children.Remove(verse);}
    var behind=cueCards.OfType<CueCard>().First(c=>PresentationSource.FromVisual(c)!=null);
    var showTake=behind.Take;behind.Take=()=>invokes++;
    try{Must(preview(behind,Key.Space)&&invokes==2,"the underlying Show card stays inert in Bible");}
    finally{behind.Take=showTake;}
   }finally{verse.Take=take;}
   CloseMode();

   var art=new Scene("Draft",[new(Guid.NewGuid(),ShapeType.Rectangle,"",20,20,200,100),new(Guid.NewGuid(),ShapeType.Text,"Before",200,300,1000,240)]);
   var editor=new VisualEditor(this,art){Opacity=0,ShowInTaskbar=false,ShowActivated=false};
   try{editor.Show();editor.UpdateLayout();editor.CheckLetterDraft(Must);}finally{editor.Close();}
   Must(engine.State.TakeSerial==live.TakeSerial&&ReferenceEquals(engine.State.Current,live.Current),"draft changes leave live output alone");
   return "Verified invalid plan edits, correction and undo, picker keyboard routing, Bible zero-match reset, guarded keyboard activation and pending letter image edits.";
  }finally{
   if(activeEditorMode!=null)CloseMode();
   var fixture=Path.Combine(BibleFolder,fixtureId.ToString("N")+".bible.json");if(File.Exists(fixture))File.Delete(fixture);
   LoadWorkspace(prior,priorList);ShowPlaylistDetail();
  }
 }
}

public sealed partial class VisualEditor{
 internal void CheckLetterDraft(Action<bool,string> must){
  var first=author.Current.Elements[0];var text=author.Current.Elements[1];Pick([text.Id]);
  textFill.SelectedItem="Image";value.Text="After";size.Text="88";CommitFields();
  must(NeedsLetterImage&&author.Get(text.Id) is {Value:"After",Size:88,TextFill:"Color",FillPath:null},"unfinished letter image keeps the previous fill and accepts unrelated edits");
  Save();must(Result==null&&NeedsLetterImage,"saving asks for a file while the image picker is incomplete");
  Pick([first.Id]);Pick([text.Id]);
  must(value.Text=="After"&&size.Text=="88"&&!NeedsLetterImage,"switching objects keeps the new words and size");
  width0.Text="bad";Pick([first.Id]);UndoStep();
  must(selected==text.Id&&width0.Text=="bad"&&author.Get(text.Id).Value=="After","invalid inspector data blocks object changes and undo");
  width0.Text=N(text.W);UndoStep();must(author.Get(text.Id).Value=="Before","undo works after correcting the inspector");
 }
}
#endif
