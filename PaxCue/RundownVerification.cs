using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // Drives the actual rundown over a generated service. The calendar is armed only with an empty
 // schedule and always disarmed before yielding to the dispatcher. No destinations or devices.
 async Task<string> VerifyRundownWorkflow(){
  if(!verify||outputs.Count!=0||rundownBoard!=null)throw new InvalidOperationException("Rundown verification requires an isolated operator window.");
  var prior=doc;var priorId=playlist;
  static void check(bool ok,string message){if(!ok)throw new InvalidOperationException("Rundown verification failed: "+message);}
  static void click(Button b,bool force=false){
   if(!force)check(b.IsEnabled,"expected an enabled button: "+b.Content);
   b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  try{
   const string serviceNote="Hold for the leader at stage right.",slideNote="Wait for the hand signal.",revised="Revised words for the last section";
   var show=SampleService();var plan=show.Playlists[0];var song=show.Library[1];
   var chorus=song.Groups.Single(g=>g.Name=="Chorus");
   var entry=plan.Entries[1] with{Note=serviceNote};
   plan=plan with{Entries=[plan.Entries[0],entry,..plan.Entries[2..]]};
   var welcome=show.Library[0];
   welcome=welcome with{Cues=[welcome.Cues[0] with{Disabled=true},..welcome.Cues[1..]]};
   song=song with{Cues=song.Cues.Select(c=>c.Id==chorus.CueIds[0]?c with{Notes=slideNote}:c).ToArray()};
   show=show with{Library=[welcome,song,..show.Library[2..]],Playlists=[plan,..show.Playlists[1..]]};
   LoadWorkspace(show,plan.Id);
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:"Full program"));
   var repeated=engine.Sequence.Where(o=>o.Entry==entry.Id&&o.Group==chorus.Id).ToArray();
   check(repeated.Length==3,"fixture needs three repeats");
   int index=Array.FindIndex(engine.Sequence.ToArray(),o=>Destinations.Same(o,repeated[1]));
   check(engine.Take(index),"second chorus take");var held=engine.State;
   ShowRundownOverview();var board=rundownBoard!;var w=board.Window;
   async Task settle(){
    w.UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
    board.Refresh();w.UpdateLayout();
   }
   void key(Key key){
#if MAC
    TestHand.Press(board.Search,key);
#else
    var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(board.Search)!,0,key){RoutedEvent=UIElement.PreviewKeyDownEvent};
    board.Search.RaiseEvent(e);
    if(key is Key.F8 or Key.F9 or Key.F10)check(e.Handled,"safety key was not handled: "+key);
#endif
   }
   void picture(string name){
    check(board.Take.ActualWidth>180&&board.Take.ActualHeight>=30&&board.List.ActualWidth>=315&&board.List.ActualHeight>180,"layout is clipped: "+name);
    SaveWindow(name+".png",w);
   }
   await settle();
   check(board.Selected?.Index==index&&board.Selected.Live&&board.Selected.Title.Contains("2/3"),"opens at exact live repeat");
   check(board.Program.Contains(song.Title)&&board.Program.Contains("2/3")&&
    board.Program.IndexOf(chorus.Name,StringComparison.Ordinal)==board.Program.LastIndexOf(chorus.Name,StringComparison.Ordinal),
    "program heading includes the full title and one unambiguous part name");
   check(board.Selected?.Item.Start=="10:03"&&board.Selected.Item.Length=="4:00"&&board.Selected.Item.Section=="Welcome","planned time, length and service section");
   check(Within<TextBlock>(w).Any(t=>t.Text==serviceNote)&&Within<TextBlock>(w).Any(t=>t.Text==slideNote),"both kinds of notes appear in the inspector");
   check(!held.Layers.Values.SelectMany(s=>s.Elements).Any(e=>e.Value.Contains(serviceNote)),"private service note reached a program layer");
   picture("rundown-service");
   board.Search.Text="stage right";
   check(board.List.Items.Count==engine.Sequence.Count(o=>o.Entry==entry.Id),"per-entry notes search");
   board.Search.Text="worship";
   check(board.List.Items.Count>0&&board.List.Items.OfType<RundownRow>().All(r=>r.Item.Section=="Worship"),"service section search");
   board.Search.Text="hand signal";check(board.List.Items.Count==3,"slide notes include every repeat");
   board.NotesOnly.IsChecked=true;board.Search.Text="";
   check(board.List.Items.Count>0&&board.List.Items.OfType<RundownRow>().All(r=>r.HasNotes),"notes filter");
   board.Search.Text="nothing in this service matches";
   check(board.Selected==null&&!board.Take.IsEnabled&&board.List.Items.Count==0,"empty filter disables Take");
   click(board.Jump);check(board.Selected?.Index==index&&board.NotesOnly.IsChecked==false&&board.Search.Text=="","jump clears filters");
   board.Locked.IsChecked=true;
   click(board.Next);check(board.Selected?.Index==index+1&&!board.Take.IsEnabled,"locked preview advances independently");
   click(board.Take,true);click(board.Previous);key(Key.Down);key(Key.Up);
   check(board.Selected?.Index==index&&ReferenceEquals(engine.State,held),"preview navigation and a forced locked click cannot take");
   board.Locked.IsChecked=false;board.List.SelectedIndex=0;
   check(!board.Take.IsEnabled&&board.Selected?.Occurrence.Cue.Disabled==true,"turned-off cue cannot be taken");
   calendarArmed=true;click(board.Take,true);
   check(calendarArmed&&ReferenceEquals(engine.State,held),"a rejected take must not pause automation");calendarArmed=false;
   click(board.Jump);

   // Deliver a click while the board is still showing the pre-edit order. The old app took
   // the revised cue, then labeled the draft live even when the original text was still up.
   var edited=song with{Cues=song.Cues.Select(c=>c.Id==chorus.CueIds[0]?c with{Visual=Big(revised)}:c).ToArray()};
   var changed=show with{Library=[welcome,edited,..show.Library[2..]]};
   LoadWorkspace(changed,plan.Id);click(board.Take,true);
   check(ReferenceEquals(engine.State,held)&&board.Selected==null&&!board.Take.IsEnabled,"stale take after a draft change");
   click(board.Jump);await settle();
   check(board.Selected is {Revised:true,Live:false} chosen&&ReferenceEquals(chosen.Held,held.Current)&&chosen.Lyrics==revised,"revised draft is distinct from the live words");
   check(Within<TextBlock>(w).Any(t=>t.Text==held.Current!.Cue.Visual.Elements[0].Value)&&Within<TextBlock>(w).Any(t=>t.Text==revised),"both text versions are visible for review");
   picture("rundown-revised");
   w.Width=800;w.Height=550;board.Locked.IsChecked=true;await settle();picture("rundown-compact");
#if !MAC
   // Check the actual WPF text width in both places. A matching data string alone
   // passed before, even though the repeat number disappeared under the ellipsis.
   void showsRepeat(DependencyObject container,string label){
    var t=Within<TextBlock>(container).First(x=>x.Text==label);
    int at=label.IndexOf("2/3",StringComparison.Ordinal);
    check(at>=0&&at<label.IndexOf(song.Title,StringComparison.Ordinal),"repeat precedes a long title");
    var prefix=new System.Windows.Media.FormattedText(label[..(at+3)]+"…",System.Globalization.CultureInfo.CurrentUICulture,
     t.FlowDirection,new System.Windows.Media.Typeface(t.FontFamily,t.FontStyle,t.FontWeight,t.FontStretch),
     t.FontSize,t.Foreground,System.Windows.Media.VisualTreeHelper.GetDpi(t).PixelsPerDip);
    check(prefix.Width<=t.ActualWidth,"compact width conceals the selected repeat");
   }
   showsRepeat(w,board.Selected!.Title);showsRepeat(board.List,board.Selected.Label);
#endif
   board.Locked.IsChecked=false;

   var g=song.Groups;
   var moved=ServicePlanner.SetSequence(changed,plan.Id,entry.Id,[g[0].Id,chorus.Id,g[2].Id,g[3].Id,chorus.Id,chorus.Id]);
   LoadWorkspace(moved,plan.Id);board.Refresh();
   check(board.Selected?.Occurrence.GroupIndex==4&&board.Selected.Title.Contains("2/3")&&ReferenceEquals(engine.State,held),"unique repeat remaps across a reorder");
   // The new third chorus now has the old second chorus's index and cue ID. Neither a
   // stale click nor a subsequent polling refresh may guess which occurrence was meant.
   var extra=ServicePlanner.SetSequence(moved,plan.Id,entry.Id,[g[0].Id,chorus.Id,chorus.Id,g[3].Id,chorus.Id,g[2].Id,chorus.Id]);
   var stale=board.Selected!.Occurrence;var staleIndex=board.Selected.Index;
   LoadWorkspace(extra,plan.Id);
   check(Destinations.Same(engine.Sequence[staleIndex],stale),"fixture preserves stale positional identity");
   click(board.Take,true);board.Refresh();
   check(board.Selected==null&&!board.Take.IsEnabled&&!board.Jump.IsEnabled&&ReferenceEquals(engine.State,held),"inserted repeat fails closed");
   board.List.SelectedIndex=staleIndex;
   check(board.Selected?.Title.Contains("3/4")==true,"explicit fresh selection of third chorus");
   click(board.Take);
   check(engine.Cursor==staleIndex&&engine.State.TakeSerial==held.TakeSerial+1&&engine.State.Current?.Cue.Visual.Elements[0].Value==revised&&board.Selected is {Live:true,Revised:false},"exact revised cue taken once");
   var fresh=engine.State;
   engine.Browse(welcome.Id);browsing=true;board.Search.Text="stage right";
   check(browsing&&ReferenceEquals(engine.State,fresh),"search does not abandon a library preview");
   click(board.Jump);click(board.Take);
   check(!browsing&&engine.Cursor==staleIndex&&engine.State.TakeSerial==fresh.TakeSerial+1,"explicit Take re-enters service at exact repeat");
   calendarArmed=true;key(Key.F10);check(!calendarArmed,"F10 while searching");
   key(Key.F8);check(engine.State.AudienceBlack&&!board.Jump.IsEnabled,"F8 blacks out and clears live status");
   key(Key.F8);check(!engine.State.AudienceBlack&&board.Jump.IsEnabled,"F8 restores the current cue");
   key(Key.F9);check(!engine.State.Layers.ContainsKey(Plane.Slide)&&!board.Jump.IsEnabled,"F9 clears the slide while searching");
   w.Close();check(rundownBoard==null&&outputs.Count==0,"rundown closed without opening outputs");
   return "full rundown verified with service timing and notes, exact repeated cue preview, locked and disabled takes, live versus revised text, stale-click rejection, library return and F8/F9/F10";
  }finally{
   calendarArmed=false;rundownWindow?.Close();LoadWorkspace(prior,priorId);
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));engine.Take(0);
  }
 }
}
