using System.Threading;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Drives the real preparation screens the way an operator would, with a slide live throughout,
// and checks after every step that the live program did not change.
public partial class MainWindow{
 /// <summary>A generated Sunday service: original words, repeated arrangements and two same-title songs.</summary>
 static Workspace SampleService(){
  Presentation song(string title,string author,string ccli,string key,string[] tags,string bg,params (string Group,string Color,string[] Slides)[] parts){
   var groups=new List<Group>();var cues=new List<Cue>();foreach(var (name,color,slides) in parts){var made=slides.Select((s,i)=>new Cue(Guid.NewGuid(),slides.Length==1?name:$"{name} {(char)('a'+i)}",Big(s) with{Background=bg},[])).ToArray();cues.AddRange(made);groups.Add(new(Guid.NewGuid(),name,color,made.Select(c=>c.Id).ToArray()));}
   var chorus=groups.FirstOrDefault(g=>g.Name=="Chorus");var orders=chorus==null?[]:new[]{new Arrangement(Guid.NewGuid(),"Full",groups.SelectMany(g=>g.Name.StartsWith("Verse")?[g.Id,chorus.Id]:g==chorus?[]:new[]{g.Id,chorus.Id}).ToArray())};
   return new(Guid.NewGuid(),title,cues.ToArray(),groups.ToArray(),orders,new SongMetadata(Author:author,Ccli:ccli,Key:key),Tags:tags.Length==0?null:tags);
  }
  const string v="#3F7CAC",c="#B0514F",b="#8067A8",o="#4B8C6B";
  var lib=new[]{
   song("Welcome","Service team","","",["Spoken"],"#14202B",("Welcome",o,["Welcome\nWe are glad you are here","Children's groups meet\nin the east hall"])),
   song("Morning Over the Hills","J. Alder","9000101","G",["Opening","Upbeat"],"#1A2433",("Verse 1",v,["Morning over the hills is breaking\nEvery shadow turns to gold","All the sleeping fields are waking\nTo a story often told"]),("Chorus",c,["Lift your voice with the morning\nLift your heart with the sun"]),("Verse 2",v,["Rivers run and trees are ringing\nWith the song they always knew"]),("Bridge",b,["Every hill and every valley\nJoins the song"])),
   song("Steady Light","M. Rowan","9000102","D",["Quiet"],"#231B2E",("Verse 1",v,["Steady light upon the water\nGuide the weary traveler home"]),("Chorus",c,["You remain, you remain\nSteady light in the rain"]),("Verse 2",v,["When the wind has lost its anger\nStill your lantern finds the shore"])),
   song("Gather In","T. Marsh Hill","9000103","E",["Opening"],"#1D2A24",("Verse 1",v,["Gather in from every doorway\nGather in from every road"]),("Chorus",c,["There is room, there is room\nAt the table"])),
   song("Gather In","K. Linden","9000204","A",[],"#2B2019",("Verse 1",v,["Gather in the scattered pieces\nBring the broken and the small"]),("Chorus",c,["Gather in, gather in\nNothing lost at all"])),
   song("The Long Way Home","Service team","","",["Sermon"],"#17191F",("Sermon",b,["The Long Way Home","1. Leaving is easy","2. The road is long","3. The door is open"])),
   song("Open Hands","M. Rowan","9000105","C",["Quiet","Response"],"#26201B",("Verse 1",v,["Open hands and quiet spirit\nHere is all I have to bring"]),("Chorus",c,["Take it all, take it all\nMake it sing"])),
   song("Open Hands","M. Rowan","9000105","C",[],"#26201B",("Verse 1",v,["Open hands and quiet spirit\nHere is all I have to bring"]),("Chorus",c,["Take it all, take it all\nMake it sing"])),
   song("Go in Peace","Service team","","",["Spoken"],"#14202B",("Closing",o,["Go in peace\nSee you next Sunday"]))};
  var p=ServicePlanner.SundayTemplate("Sunday, December 27") with{Template=false};int[][] plan=[[0,1],[2,3],[5],[6],[8]];int[] lengths=[180,240,300,270,1680,240,60];var lines=new List<PlanLine>();int n=0;
  for(int s=0;s<5;s++){lines.Add(new(p.Sections![s],null));foreach(var x in plan[s])lines.Add(new(null,new(Guid.NewGuid(),lib[x].Id,lib[x].Arrangements.FirstOrDefault()?.Id,PlannedSeconds:lengths[n++])));}
  p=ServicePlanner.FromLines(p,lines);
  return Workspace.Demo() with{Name="Sample service",Library=lib,Playlists=[p,ServicePlanner.SundayTemplate()],Macros=[],LibraryCollections=[new(Guid.NewGuid(),"Sunday songs",[lib[1].Id,lib[2].Id])],NamedTimers=[new(Guid.NewGuid(),"Sermon",NamedTimerMode.Countdown,1680)],StageMessages=[new(Guid.NewGuid(),"Wrap up","Please wrap up",20)]};
 }
 static Scene Big(string s){var x=Scene.Text(s);return x with{Elements=x.Elements.Select(e=>e with{Size=104}).ToArray()};}
 static void Must([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)]bool ok,string what){if(!ok)throw new InvalidOperationException("Preparation check failed: "+what);}
 void Press(DependencyObject root,string name){root.Dispatcher.VerifyAccess();UpdateLayout();var b=Within<Button>(root).FirstOrDefault(x=>Equals(x.Content,name)||Equals(x.Content,T(name))||System.Windows.Automation.AutomationProperties.GetName(x)==name)??throw new InvalidOperationException("Preparation check failed: no button "+name);Must(b.IsEnabled,name+" is disabled");b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UpdateLayout();}
 // Uses the real right-click menu, quick edit, motion window and theme gallery with a slide live.
 async Task<string> VerifySlideMenu(Func<Task> settle){
  var live=engine.State;void same(string at)=>Must(ReferenceEquals(engine.State.Current,live.Current)&&engine.State.Layers.SequenceEqual(live.Layers)&&engine.State.TakeSerial==live.TakeSerial,"live program changed after "+at);
  await settle();var start=doc;Occurrence slide()=>engine.Sequence[3];ContextMenu menu(){var m=new ContextMenu();FillCueMenu(m,slide(),3);return m;}
  MenuItem find(ItemsControl m,params string[] path){
#if !MAC
   path=path[0] switch {
    "Transition" when path[1]=="Circle open"=>["Motion","Transition","Shape",path[1]],
    "Transition" or "Text animation"=>["Motion",..path],
    "Theme"=>["Appearance",..path],
    "Add action" or "Remove action (2)"=>["Timing and actions",..path],
    _=>path
   };
#endif
   ItemsControl at=m;foreach(var name in path)at=at.Items.OfType<MenuItem>().FirstOrDefault(i=>System.Windows.Automation.AutomationProperties.GetName(i)==name)??throw new InvalidOperationException("Preparation check failed: no menu item "+string.Join(" > ",path));return (MenuItem)at;}
  void choose(params string[] path){var i=find(menu(),path);Must(i.IsEnabled,string.Join(" > ",path)+" is disabled");var before=doc;i.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Must(!ReferenceEquals(before,doc),string.Join(" > ",path)+" did nothing: "+state.Text);same(path[^1]);}
  Cue now()=>CueOf(slide());
  choose("Transition","Circle open");choose("Transition","Speed","1 second");Must(now().Transition==TransitionKind.CircleOpen&&now().TransitionSeconds==1&&find(menu(),"Transition","Circle open").IsChecked,"transition from menu");choose("Transition","Use on the whole presentation");Must(SongOf(slide()).Cues.All(c=>c.Transition==TransitionKind.CircleOpen),"transition everywhere");
  choose("Text animation","Word by word","Words rise");Must(now().Visual.Elements[0].Animation=="Words rise","animation from menu");choose("Theme","Lyrics","Deep forest");Must(now().Visual.Background=="#0C1C16"&&now().Visual.Elements[0].Animation=="Words rise","theme keeps animation");
  choose("Theme","Use this slide's look on the whole presentation");Must(SongOf(slide()).Cues.All(c=>c.Visual.Background=="#0C1C16"),"look everywhere");choose("Group","Start a new group here","Tag");Must(SongOf(slide()).Groups.Any(g=>g.Name=="Tag")&&engine.Sequence.Count==start.Playlists[0].Entries.Sum(e=>Rundown.Expand(start,new Playlist(Guid.NewGuid(),"x",[e])).Length),"new group keeps the order");
  Occurrence tagged()=>engine.Sequence.First(o=>o.Section=="Tag");Must(tagged().CueId==live.Current!.CueId,"group starts at the slide");choose("Add action","Audience look","Lyrics only");choose("Add action","Timer","Start 5 minute countdown");Must(now().Actions.Length==2,"actions added");choose("Remove action (2)","Look: Lyrics only");Must(now().Actions.Single().Kind==ActionKind.StartTimer,"action removed");
  int undone=0;while(!ReferenceEquals(doc,start)&&doc!=start&&undone<20){UndoDraft();undone++;}Must(undone==10,"each menu choice is one undo step, saw "+undone);same("undo");
  // Show the menu itself as an operator sees it.
  var shown=new ContextMenu{Resources=Resources,Placement=PlacementMode.Center,PlacementTarget=this,StaysOpen=true,Opacity=1};FillCueMenu(shown,slide(),3);
#if !MAC
  shown.Placement=PlacementMode.Bottom;shown.PlacementTarget=(CueCard)cueCards[3];
  await CaptureSlideMenu(shown,settle);
#else
  SaveMenu("slide-menu.png",shown,"Transition");
#endif
  QuickEdit(slide());var quick=quickEditWindow!;quick.UpdateLayout();Within<TextBox>(quick).Single().Text="All the patient fields are waking\nTo a story often told";SaveWindow("quick-edit.png",quick);Press(quick,"Save (Ctrl+Enter)");Must(quickEditWindow==null&&now().Visual.Elements[0].Value.Contains("patient"),"quick edit saved");same("quick edit");UndoDraft();
  QuickEdit(slide());quick=quickEditWindow!;quick.UpdateLayout();Press(quick,"Save and edit the next slide (Ctrl+Down)");Must(quickEditWindow!=null&&quickEditWindow!=quick,"quick edit moves on");quickEditWindow!.UpdateLayout();Must(Within<TextBox>(quickEditWindow).Single().Text.StartsWith("Lift your voice"),"next slide words");quickEditWindow.Close();
  MotionPanel(slide());var motion=motionWindow!;motion.UpdateLayout();var lists=Within<ListBox>(motion).ToArray();lists[0].SelectedItem="Soft wipe";lists[1].SelectedItem="Letters rise";await Task.Delay(420);motion.UpdateLayout();SaveWindow("motion.png",motion);same("motion preview");Must(doc==start,"preview changes nothing");Press(motion,"Apply to this group");Must(now().Transition==TransitionKind.SoftWipe&&now().Visual.Elements[0].Animation=="Letters rise"&&SongOf(slide()).Cues[^1].Transition==TransitionKind.Cut,"motion applied to the group");same("motion apply");motion.Close();UndoDraft();
  SelectSlide(slide());OpenThemeGallery();var gallery=themeWindow!;gallery.UpdateLayout();Must(Within<Surface>(gallery).Count()>=46,"theme tiles");Press(gallery,"Theme Easter morning");await settle();SaveWindow("theme-gallery.png",gallery);Press(gallery,"Apply to presentation");Must(themeWindow==null&&SongOf(slide()).Cues.All(c=>c.Visual.Background=="#FFF1CF")&&doc.Themes==start.Themes,"gallery theme applied");same("theme gallery");UndoDraft();Must(doc==start,"menu checks restored the draft");
  return "slide menu, quick edit, transition and animation preview and theme gallery driven through their real controls with a slide live and unchanged";
 }
 void SaveMenu(string name,ContextMenu menu,string open){
  // Renders the menu and one open submenu side by side without putting a popup on the desktop.
  FrameworkElement column(ItemsControl from){var stack=new StackPanel();foreach(var item in from.Items.OfType<object>().ToArray()){from.Items.Remove(item);if(item is Separator){stack.Children.Add(new Border{Height=1,Background=Tone("#3D3D43"),Margin=new Thickness(8,4,8,4)});continue;}stack.Children.Add((UIElement)item);}return new Border{Background=Tone("#29292D"),BorderBrush=Tone("#4C4C53"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(4),Margin=new Thickness(6),MinWidth=190,VerticalAlignment=VerticalAlignment.Top,Child=stack};}
  var sub=menu.Items.OfType<MenuItem>().Single(i=>System.Windows.Automation.AutomationProperties.GetName(i)==open);var right=column(sub);sub.Items.Add(new MenuItem());var row=new StackPanel{Orientation=Orientation.Horizontal,Background=Tone("#18181A")};row.Children.Add(column(menu));row.Children.Add(right);
  var w=new Window{Resources=Resources,FontFamily=FontFamily,FontSize=12,Foreground=TextMain,Content=row,SizeToContent=SizeToContent.WidthAndHeight,Opacity=0,ShowInTaskbar=false,ShowActivated=false,Owner=this};w.Show();w.UpdateLayout();SaveVisual(name,row);w.Close();
 }
 // Real files, real decoder process: good, damaged, empty, missing, badly trimmed, canceled and timed out.
#if !MAC
 async Task<string> VerifyEffectFailure(){
  if(!verify||healthWindow!=null)throw new InvalidOperationException("An isolated media rehearsal is required.");
  var wave=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));
  var current=engine.State;var token=Guid.NewGuid();var initial=decoderErrors;var message=lastDecoderError;
  var level=media.Volume;var mute=media.Muted;
  try{
   media.SetVolume(0,true);
   media.PlayAudio(wave,new(wave,Loop:true),token);
   Must(await Until(()=>media.AudioPosition.TotalSeconds>.1,6000),"healthy music bed did not start");
   double position=media.AudioPosition.TotalSeconds;
   media.PlayEffect(wave,new(wave,InSeconds:900));
   Must(await Until(()=>decoderErrors>initial,6000),"failed effect was never reported");
   Must(await Until(()=>media.AudioPosition.TotalSeconds>position+.08,2500),"other audio stopped on effect failure");
   ShowHealth();var panel=healthWindow!;panel.UpdateLayout();
   SaveWindow("media-failure.png",panel);
   Must(decoderErrors==initial+1&&lastDecoderError.Contains("silent.wav")&&lastDecoderError.Contains("trim")&&
    media.AudioPlaying&&media.AudioToken==token&&engine.State==current,"effect failure lost its identity or changed playback");
   Must(media.EffectCount==0,"failed sound effect still occupies a slot and appears in the active count");
   Press(panel,"Reset readings");panel.UpdateLayout();
   Must(decoderErrors==0&&media.AudioPlaying&&media.AudioToken==token,"resetting alerts disturbed the healthy audio bed");
   media.PlayEffect(wave,new(wave,0,.3));
   Must(media.EffectCount==1&&await Until(()=>media.EffectCount==0,5000)&&decoderErrors==0,"sound effect retry failed");
   return "failed effect released its slot, reset and retry preserved the active audio track and program";
  }finally{
   healthWindow?.Close();media.StopAudio();media.StopEffects();media.SetVolume(level,mute);
   decoderErrors=initial;lastDecoderError=message;
  }
 }
#endif
 async Task<string> VerifyMediaTest(){
  var ffmpeg=FfmpegLocator.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")));if(ffmpeg==null)return "optional media decoder unavailable";
  var assets=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets"));string clip=Path.Combine(assets,"color-bars.avi"),sound=Path.Combine(assets,"silent.wav"),broken=Path.Combine(VerificationFiles.Folder,"probe-damaged.mp4"),nothing=Path.Combine(VerificationFiles.Folder,"probe-empty.png"),gone=Path.Combine(VerificationFiles.Folder,"probe-gone.mp4");
  File.WriteAllBytes(broken,Enumerable.Range(0,4096).Select(i=>(byte)(i*31)).ToArray());File.WriteAllBytes(nothing,[]);File.Delete(gone);var limit=TimeSpan.FromSeconds(20);
  async Task expect(ProbeStatus want,string file,MediaProfile? trim=null,TimeSpan? time=null,CancellationToken cancel=default){var r=await MediaProbe.CheckAsync(file,trim,ffmpeg,time??limit,cancel);Must(r.Status==want&&r.Detail.Length>0&&!r.Detail.Contains(assets),$"media test of {Path.GetFileName(file)} gave {r.Status} ({r.Detail}), expected {want}");}
  await expect(ProbeStatus.Ready,clip);await expect(ProbeStatus.Ready,sound);await expect(ProbeStatus.Unreadable,broken);await expect(ProbeStatus.Empty,nothing);await expect(ProbeStatus.Missing,gone);await expect(ProbeStatus.TrimInvalid,clip,new MediaProfile(clip,InSeconds:900));await expect(ProbeStatus.TimedOut,clip,time:TimeSpan.FromMilliseconds(1));using(var stop=new CancellationTokenSource()){stop.Cancel();await expect(ProbeStatus.Canceled,clip,cancel:stop.Token);}Must((await MediaProbe.CheckAsync(clip,null,null,limit)).Status==ProbeStatus.ToolUnavailable,"missing decoder is reported, not passed");
  var d=SampleService();var song=d.Library[1];Cue holding(Cue c,string file,ShapeType kind)=>c with{Visual=c.Visual with{Elements=[..c.Visual.Elements,new Element(Guid.NewGuid(),kind,file,0,0,400,300)]}};
  d=d with{Library=d.Library.Select(p=>p.Id==song.Id?p with{Cues=[holding(p.Cues[0],clip,ShapeType.Video),holding(p.Cues[1],broken,ShapeType.Video),..p.Cues[2..]]}:p).ToArray()};LoadWorkspace(d,d.Playlists[0].Id);engine.Take(0);var live=engine.State;
  Preflight();var w=preflightWindow!;for(int i=0;i<100&&!Within<TextBlock>(w).Any(t=>t.Text.StartsWith("Checked at"));i++)await Task.Delay(30);Press(w,"Test media");await probeTask;w.UpdateLayout();var issue=Within<ListBox>(w).Single(l=>System.Windows.Automation.AutomationProperties.GetName(l)=="Issues").Items.OfType<IssueRow>().Single(r=>r.Issue.Area.StartsWith("Media test"));
  Must(issue.Issue.CueId==song.Cues[1].Id&&issue.Title.EndsWith("probe-damaged.mp4")&&issue.Issue.Detail.Contains("#4"),"damaged clip names its exact slide");Must(engine.State==live&&media.VideoCount==0&&outputs.Count==0,"media test must not touch the live program");SaveWindow("media-test.png",w);
#if !MAC
  var scope=Named<ListBox>(w,"Check scope");
  bool has(string value)=>Within<TextBlock>(w).Any(t=>t.Text.Contains(value,StringComparison.OrdinalIgnoreCase));
  var issueList=Named<ListBox>(w,"Issues");
  bool mediaIssue()=>issueList.Items.OfType<IssueRow>().Any(r=>r.Issue.Area.StartsWith("Media test"));
  scope.SelectedIndex=1;
  Must(await Until(()=>has("Checked at"),4000),"second media scope never loaded");
  Must(!has("decoded correctly")&&!mediaIssue(),"changing preflight scope retained a previous decode result");
  Press(w,"Test media");var running=probeTask;
  scope.SelectedIndex=0;await running;
  Must(await Until(()=>has("Checked at"),4000)&&!has("decoded correctly")&&!mediaIssue(),"old decoder completed over a new scope");
  Press(w,"Test media");Press(w,"Stop");await probeTask;
  Must(has("stopped before")&&!mediaIssue()&&!has("decoded correctly"),"stopping a retest left a false success");
  Press(w,"Test media");var priorScan=probeTask;
  Rebase(doc with{Name="Changed during preflight"});await priorScan;w.UpdateLayout();
  Must(has("workspace changed")&&!mediaIssue()&&!has("decoded correctly")&&ReferenceEquals(live,engine.State),"a stale media result survived a draft revision");
  SaveWindow("media-changed.png",w);
  Press(w,"Check again");Must(await Until(()=>has("Checked at"),4000),"fresh preflight did not finish");
  Press(w,"Test media");await probeTask;
  Must(mediaIssue()&&has("decoded correctly")&&ReferenceEquals(live,engine.State),"fresh retest did not find the original damaged file");
#endif
  w.Close();
  return "media test decoded real local clips and reported damaged, empty, missing, badly trimmed, canceled and timed-out files against the exact slide";
 }
 async Task<string> VerifyPreparation(){
  var old=doc;var oldPlaylist=playlist;double width=Width,height=Height;
  async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();}
  async Task shots(string name){await settle();SaveVisual(name+".png",Host);Width=1060;Height=640;await settle();Must(cueScroll!=null&&(!cueScroll.Shown()||cueScroll.ActualWidth>=200),name+" compact slides too narrow");SaveVisual(name+"-compact.png",Host);Width=width;Height=height;await settle();}
  try{
   var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);engine.Take(3);var live=engine.State;void same(string at)=>Must(ReferenceEquals(engine.State.Current,live.Current)&&engine.State.Layers.SequenceEqual(live.Layers)&&engine.State.StageLayout==live.StageLayout,"live program changed after "+at);
   Must(setList.Items.OfType<HeaderRow>().Count()==5&&setList.Items.OfType<SetRow>().Count()==7,"service list sections");Must(setList.Items.OfType<SetRow>().Single(r=>r.Live).Label=="Morning Over the Hills","live marker");await shots("show");

   // Plan: search, refuse a guess, choose the right song, repeat, reorder, duplicate, time, save.
   OpenPlanner();var plan=planner!;Must(activeEditorMode!=null&&transportBar!=null&&transportBar.Shown()&&activeEditorMode.Margin.Bottom>=transportBar.ActualHeight,"transport reachable in Plan");
   plan.Search.Text="gather in";Must(plan.SongList.Items.Count==2,"same-title search");var before=plan.Work;Press(activeEditorMode,"Add to plan");Must(ReferenceEquals(before,plan.Work)&&state.Text.Contains("2 songs match"),"ambiguous add must explain itself");
   plan.Search.Text="ccli:9000204";plan.PlanList.SelectedIndex=5;Press(activeEditorMode,"Add to plan");var added=plan.Current.Entries.Single(e=>!sample.Playlists[0].Entries.Any(x=>x.Id==e.Id));Must(sample.Library.Single(s=>s.Id==added.PresentationId).Metadata!.Author=="K. Linden","CCLI chose the right song");same("adding");
   var morning=plan.Current.Entries[1];plan.Select(morning.Id);var count=ServicePlanner.Sequence(plan.Work.Library.Single(s=>s.Id==morning.PresentationId),morning).Length;Press(plan.Inspector,"Repeat Chorus");morning=plan.Current.Entries.Single(e=>e.Id==morning.Id);Must(ServicePlanner.Sequence(plan.Work.Library.Single(s=>s.Id==morning.PresentationId),morning).Length==count+1,"repeat chorus");
   await shots("plan");plan.Select(added.Id,morning.Id);Press(activeEditorMode,"Duplicate");Must(plan.Current.Entries.Length==10,"duplicate two");Press(activeEditorMode,"Undo (Ctrl+Z)");Must(plan.Current.Entries.Length==8,"undo duplicate");plan.Select(added.Id);Press(activeEditorMode,"Move up");
   plan.FromThis(true);var template=plan.Current;Must(template.Template,"template saved");plan.FromThis(false);var second=plan.Current;Must(!second.Template&&second.Entries.Select(e=>e.Id).Intersect(template.Entries.Select(e=>e.Id)).Count()==0&&second.Entries.Select(e=>(e.PresentationId,e.ArrangementId)).SequenceEqual(template.Entries.Select(e=>(e.PresentationId,e.ArrangementId))),"independent service from template");
   Must(ReferenceEquals(doc,sample)||doc==sample,"plan is private until saved");Press(activeEditorMode,"Save plan (Ctrl+S)");Must(activeEditorMode==null&&playlist==second.Id&&doc.Playlists.Length==4,"plan saved");same("saving the plan");UndoDraft();Must(doc.Playlists.Length==2,"plan is one undo step");same("undo");playlist=sample.Playlists[0].Id;Refresh();SetlistView();

   // Library: bulk tags, compare and merge a real duplicate, never merge different songs.
   OpenLibraryManager();var lib=libraryManager!;lib.Select(sample.Library[2].Id,sample.Library[6].Id);var tags=Within<TextBox>(lib.Side).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="Add tags");tags.Text="Acoustic";Press(lib.Side,"Apply to 2 songs");Must(doc.Library.Count(p=>(p.Tags??[]).Contains("Acoustic"))==2,"bulk tag");lib.Select(sample.Library[2].Id);await shots("library");
   lib.Show(4);await settle();Must(lib.Groups.Items.Count==2,"duplicate groups");lib.Groups.SelectedItem=lib.Groups.Items.OfType<LibraryMode.GroupRow>().Single(g=>!g.Group.CanMerge);UpdateLayout();Must(!Within<Button>(lib.Side).Any(b=>Equals(b.Content,"Keep this one")),"different CCLI cannot merge");lib.Groups.SelectedItem=lib.Groups.Items.OfType<LibraryMode.GroupRow>().Single(g=>g.Group.CanMerge);await shots("duplicates");Press(lib.Side,"Keep this one");Must(doc.Library.Length==sample.Library.Length-1,"merge");same("library work");Press(activeEditorMode!,"Close library (Esc)");

   // Import: nothing is created until every line has an explicit answer.
   ImportServicePlan("Welcome:\nWelcome\n\nWorship:\nMorning Over the Hills\nGather In\nA Song We Do Not Own\n","Imported Sunday");var import=planImport!;import.UpdateLayout();var create=Within<Button>(import).Single(x=>Equals(x.Content,"Create service"));Must(!create.IsEnabled,"unresolved import must not create");
   var use=Within<Button>(import).First(x=>x.Content is string s&&s.Contains("9000204"));SaveWindow("plan-import.png",import);use.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));import.UpdateLayout();Within<Button>(import).Last(x=>Equals(x.Content,"Blank placeholder")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));import.UpdateLayout();Must(create.IsEnabled,"resolved import");create.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));var made=doc.Playlists.Single(p=>p.Name=="Imported Sunday");Must(made.Entries.Length==4&&made.Sections!.Length==2&&doc.Library.Single(p=>p.Id==made.Entries[2].PresentationId).Metadata!.Ccli=="9000204","imported service");same("import");

   // Edit two slides in one visit, reflow with split and merge, and confirm the live slide never moves.
   LoadWorkspace(sample,sample.Playlists[0].Id);engine.Take(3);live=engine.State;var target=engine.Sequence[2];OpenEditMode(target);await settle();var slides=Within<ListBox>(activeEditorMode!).Single(l=>System.Windows.Automation.AutomationProperties.GetName(l)=="Slides");TextBox words()=>Within<TextBox>(activeEditorMode!).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="Text or file");
   words().Text="Morning over the hills is waking\nEvery shadow turns to gold";slides.SelectedIndex=1;await settle();words().Text="All the quiet fields are waking\nTo a story often told";await shots("edit");Press(activeEditorMode!,"Save & return to Show");var edited=doc.Library.Single(p=>p.Id==target.Presentation);Must(edited.Cues[0].Visual.Elements[0].Value.StartsWith("Morning over the hills is waking")&&edited.Cues[1].Visual.Elements[0].Value.StartsWith("All the quiet"),"two slides saved together");same("editing");UndoDraft();Must(doc.Library.Single(p=>p.Id==target.Presentation).Cues[0].Visual==sample.Library[1].Cues[0].Visual,"edit is one undo step");
   setList.SelectedItem=setList.Items.OfType<SetRow>().ElementAt(1);OpenReflowMode();await settle();var lines=Within<TextBox>(activeEditorMode!).First();lines.CaretIndex=lines.Text.IndexOf('\n');Press(activeEditorMode!,"Split at cursor (Ctrl+Enter)");await shots("reflow");Must(Within<TextBox>(activeEditorMode!).Count()==sample.Library[1].Cues.Length+1,"split");Press(activeEditorMode!,"Merge with next");Must(Within<TextBox>(activeEditorMode!).First().Text==((sample.Library[1].Cues[0].Visual.Elements[0].Value)),"merge restores the lyric");Press(activeEditorMode!,"Undo split or merge");Press(activeEditorMode!,"Save & return to Show");Must(doc.Library.Single(p=>p.Id==target.Presentation).Cues.Length==sample.Library[1].Cues.Length+1&&engine.Sequence.Count(o=>o.Presentation==target.Presentation)==8,"split slide joins the running order");same("reflow");

   // Paste a new song into the running service, then rehearse and keep the measured lengths.
   NewPresentation();var song=newSongWindow!;song.UpdateLayout();void put(string name,string text)=>Within<TextBox>(song).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)==name).Text=text;put("Title","Lantern Song");put("Lyrics","Verse 1\nHold the lantern high\nAll the night is young\n\nChorus\nWe will walk by the light\n\nVerse 2\nHold the lantern low\nLet the children come\n\nChorus");song.UpdateLayout();SaveWindow("new-song.png",song);Press(song,"Add to service");Must(doc.Library[^1].Title=="Lantern Song"&&doc.Library[^1].Arrangements.Length==1&&doc.Playlists.Single(p=>p.Id==playlist).Entries[^1].PresentationId==doc.Library[^1].Id,"pasted song joins the service");same("adding a pasted song");
   RehearsalTiming();await Task.Delay(1100);UpdateItemClock();RehearsalTiming();SaveWindow("rehearsal.png",rehearsalWindow!);var kept=doc.Playlists.Single(p=>p.Id==playlist).Entries.Single(e=>e.Id==live.Current!.Entry);Press(rehearsalWindow!,"Save lengths");Must(doc.Playlists.Single(p=>p.Id==playlist).Entries.Single(e=>e.Id==kept.Id).PlannedSeconds is >=1 and <=4,"measured length saved");same("rehearsal timing");
   // Reorder a song in the parts editor, then open and close outputs from the one Screens window.
   ShowLibraryDetail();SelectSong(doc.Playlists.Single(p=>p.Id==playlist).Entries[2].PresentationId);var songBefore=Selected!;GroupEditor();var editor=arrangementWindow!;editor.UpdateLayout();var first=songBefore.Arrangements[0];int partCount=first.GroupIds.Length;Button find(string name)=>Within<Button>(editor).First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==name);
   void click(string name){editor.UpdateLayout();find(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));editor.UpdateLayout();}string partName(int i)=>songBefore.Groups.Single(g=>g.Id==first.GroupIds[i]).Name;
   Press(editor,"Duplicate");click("1. "+partName(0));Press(editor,"Move right");Press(editor,"Repeat");SaveWindow("arrangement.png",editor);Press(editor,"Save song order");var reordered=doc.Library.Single(p=>p.Id==songBefore.Id);Must(reordered.Arrangements.Length==songBefore.Arrangements.Length+1&&reordered.Arrangements[0]==first&&reordered.Arrangements[^1].GroupIds.Length==partCount+1&&reordered.Arrangements[^1].GroupIds[1]==first.GroupIds[0]&&reordered.Arrangements[^1].GroupIds[2]==first.GroupIds[0],"song order saved beside the original");same("arranging");ShowPlaylistDetail();
   Rebase(doc with{Displays=[new(Guid.NewGuid(),"Lyric feed",false,Look:"Lyrics only"),new(Guid.NewGuid(),"Band monitor",true)]});ScreensPanel();var screens=screensWindow!;screens.UpdateLayout();Press(screens,"Audience window");screens.UpdateLayout();Press(screens,"Stage window");screens.UpdateLayout();Within<Button>(screens).First(b=>Equals(b.Content,"Open")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));screens.UpdateLayout();Must(outputs.Count==3&&profileWindows.Count==1,"outputs opened from Screens");SaveWindow("screens-saved.png",screens);while(outputs.Count>0){int open=outputs.Count;Within<Button>(screens).First(b=>Equals(b.Content,"Close")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));screens.UpdateLayout();Must(outputs.Count==open-1,"one output closed");}screens.Close();same("screens");
   ToggleMedia();await shots("media");ToggleMedia();ShowHealth();healthWindow!.UpdateLayout();SaveWindow("health.png",healthWindow);healthWindow.Close();
   LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);
#if !MAC
   VerifyAutomationDialogs();
#endif
   var menus=await VerifyCharts(settle,shots);LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);menus+="; "+await VerifySlideMenu(settle);menus+="; "+await VerifySlideEditor(settle,shots);menus+="; "+await VerifySlideFeatures(settle);menus+="; "+await VerifyScreensControlContent(settle);menus+="; "+await VerifyLiving(settle,shots);LoadWorkspace(sample,sample.Playlists[0].Id);engine.Take(3);live=engine.State;menus+="; "+await VerifyTeam(settle,shots,same);LoadWorkspace(sample,sample.Playlists[0].Id);engine.Take(3);live=engine.State;menus+="; "+await VerifySunday(settle,shots,same);menus+="; "+await VerifyLayout(settle,shots,sample);menus+="; "+await VerifyShowScreen(settle,shots);menus+="; "+await VerifyWindowFrame(settle);
   var tested=await VerifyMediaTest();
#if !MAC
   tested+=". Verified scope changes, stop, draft revision and retry. "+await VerifyEffectFailure();
#endif
   return menus+"; "+tested+"; service planning, library maintenance, duplicate merge, plan import, pasted lyrics, rehearsal timing, song order, opening and closing screens, slide editing and reflow driven through the real screens with a slide live and unchanged";
  }finally{if(activeEditorMode!=null)CloseMode();planImport?.Close();Width=width;Height=height;LoadWorkspace(old,oldPlaylist);engine.Take(0);UpdateLayout();}
 }
}
