#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // Optional diagnostics on actual WPF arrangements. A native clipping region
 // may be intentional (e.g. a scroll viewport), so inspect these alongside PNGs.
 static readonly bool auditControlLayout=Environment.GetCommandLineArgs().Contains("--layout-audit")&&Environment.GetCommandLineArgs().Contains("--verify");
 static void AuditControlLayout(string file,FrameworkElement root){
  if(!auditControlLayout)return;
  var rows=new List<string>();
  void visit(DependencyObject item){
   if(item is UIElement ui&&!ui.IsVisible)return;
   if(item is FrameworkElement e&&(e is TextBlock or ButtonBase or ListBox or TextBox or ComboBox or StackPanel or TabItem or WrapPanel)){
    var clip=LayoutInformation.GetLayoutClip(e);
    if(clip!=null&&!clip.Bounds.IsEmpty&&(clip.Bounds.Width+2<e.ActualWidth||clip.Bounds.Height+2<e.ActualHeight)){
     string label=e switch{
      TextBlock t=>t.Text,
      ContentControl c when c.Content is string s=>s,
      _=>AutomationProperties.GetName(e)
     };
     label=(label??"").Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');
     rows.Add($"{file}\t{e.GetType().Name}\t{label[..Math.Min(60,label.Length)]}\t{e.ActualWidth:0}x{e.ActualHeight:0}\t{clip.Bounds.Width:0}x{clip.Bounds.Height:0}");
    }
   }
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)visit(VisualTreeHelper.GetChild(item,i));
  }
  visit(root);
  if(rows.Count>0)File.AppendAllLines(Path.Combine(VerificationFiles.Folder,"control-clips.tsv"),rows);
 }
 async Task<string> VerifyInterface(){
  if(!verify||activeEditorMode!=null)throw new InvalidOperationException("An isolated operator window is required.");
  var old=doc;var pl=playlist;var size=new Size(Width,Height);var drawer=mediaVisible;var wasSunday=sundayView;var bar=nextBar;int view=viewTabs!.SelectedIndex;
  TabControl? liveTabs=null;object? previousLiveTab=null;
  var failures=new List<string>();int checks=0;
  void check(bool ok,string message){checks++;if(!ok)failures.Add(message);}
  async Task settle(){
   UpdateLayout();using var limit=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(6));
   await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle,limit.Token);UpdateLayout();
  }
  Rect bounds(FrameworkElement e)=>e.TransformToAncestor(Host).TransformBounds(new Rect(e.RenderSize));
  void contained(FrameworkElement e,FrameworkElement parent,string context){
   var b=bounds(e);var p=bounds(parent);p.Inflate(1,1);
   check(e.Shown()&&p.Contains(b)&&b.Width>=18&&b.Height>=(e is TextBlock?14:18),$"{context} ({e.GetType().Name} {b}) outside {p}");
  }
  try{
   if(wasSunday)SetSundayView(false);
   if(nextBar)SetNextBar(false);
   var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);ShowPlaylistDetail();PickView(0);
   if(!mediaVisible)ToggleMedia();await settle();
   // An operator can return from preparation with any tab active. WPF only
   // realizes the selected page. Navigate just as an operator would.
   liveTabs=Within<TabControl>(livePanel!).First();
   previousLiveTab=liveTabs.SelectedItem;
   TabItem page(string name)=>liveTabs.Items.OfType<TabItem>().Single(t=>AutomationProperties.GetName(t)==name);
   liveTabs.SelectedItem=page("Timers");await settle();
   check(clipPanel?.Visibility==Visibility.Collapsed,"playback controls shown without media");
   check(countdownAdjust.Visibility==Visibility.Collapsed,"timer adjustment visible before start");
   foreach(var (w,h) in new[]{(1440,860),(1366,768),(1250,720),(1060,640)}){
    Width=w;Height=h;await settle();engine.Take(2);engine.Take(3);await settle();
    var live=engine.State;var screen=$"studio-{w}";
    SaveWhole(screen+".png");
    var commands=Within<Button>(modeRail!).Where(b=>b.Shown()).OrderBy(b=>VerticalToolbar?bounds(b).Top:bounds(b).Left).ToArray();
    check(commands.Contains(modeTools["Show"])&&commands.Contains(modeTools["Edit"])&&commands.Contains(modeTools["Chart"]),screen+" core views absent from the rail");
    for(int i=0;i<commands.Length;i++){
     var b=commands[i];var name=AutomationProperties.GetName(b);
     contained(b,modeRail!,screen+" rail "+name);
     if(i>0)check(VerticalToolbar?bounds(b).Top>=bounds(commands[i-1]).Bottom-1:bounds(b).Left>=bounds(commands[i-1]).Right-1,screen+" rail commands overlap at "+name);
     check(b.ActualWidth>=44&&b.ActualHeight>=39,screen+" rail hit area "+name);
    }
    var tools=Within<Button>(toolbarShell!).Where(b=>b.Shown()).OrderBy(b=>bounds(b).Left).ToArray();
    for(int i=0;i<tools.Length;i++){
     var b=tools[i];string name=AutomationProperties.GetName(b);contained(b,toolbarShell!,screen+" "+name);
     if(i>0)check(bounds(b).Left>=bounds(tools[i-1]).Right-1,screen+" tools overlap before "+name);
    }
    var viewport=Within<ScrollContentPresenter>(setList).First();var viewBounds=bounds(viewport);
    var timed=Within<TextBlock>(setList).Where(x=>x.Name=="No"&&x.Shown()&&bounds(x).IntersectsWith(viewBounds)).ToArray();
    var log=Path.Combine(VerificationFiles.Folder,"service-width.tsv");
    File.AppendAllLines(log,timed.Select(x=>$"{screen}\t{viewBounds}\t{bounds(x)}\t{x.Text}"));
    check(timed.Length>0&&timed.All(x=>bounds(x).Right<=viewBounds.Right+1),screen+" a service number or duration is clipped in "+viewBounds);
    var liveTags=Within<Border>(setList).Where(x=>x.Name=="LiveTag"&&x.Shown()&&bounds(x).IntersectsWith(viewBounds)).ToArray();
    check(liveTags.Length==1&&bounds(liveTags[0]).Right<=viewBounds.Right+1,screen+" clipped or missing live service marker");
    var active=(CueCard)cueCards[3];var a=bounds(active);var scroll=bounds(cueScroll!);
    check(a.Top>=scroll.Top-1&&a.Bottom<=scroll.Bottom+1,screen+" current slide clipped "+a+" viewport "+scroll);
    check(active.FooterState==3&&active.Tag1?.Text==LiveLabel&&active.BorderBrush==Accent,screen+" wrong live cue");
    check(((CueCard)cueCards[4]).Tag1?.Text==T("Next"),screen+" next cue missing");
    check(!progressText.Shown()&&!outputStatus.Text.Contains(progressText.Text,StringComparison.Ordinal),screen+" duplicate position");
    check(liveTool!=null&&AutomationProperties.GetItemStatus(liveTool)==T("Capture"),screen+" idle capture status");
    SetCaptureStatus(true,true,new TimeSpan(1,12,21));FitToolbar(this.ActualWidth);UpdateLayout();
    var captureText=(TextBlock)((StackPanel)liveTool!.Content).Children[1];
    contained(liveTool,toolbarShell!,screen+" recording and streaming");contained(healthTool!,toolbarShell!,screen+" recording health");
    check(captureText.Text==T("Recording + streaming")+"  1:12:21"&&captureText.IsVisible&&captureText.ActualWidth+captureText.Margin.Left+captureText.Margin.Right+1>=captureText.DesiredSize.Width,$"{screen} missing capture status or elapsed time {captureText.Text} {captureText.ActualWidth}/{captureText.DesiredSize.Width}");
    contained(captureText,liveTool,screen+" elapsed time");
    if(w==1060)SaveWhole("studio-capture-status.png");
    await VerifyCaptureWords(screen,check,contained,w==1060);
    SyncToolbar();UpdateLayout();
    var first=bounds(modeTools["Edit"]);MarkTool("Edit");await settle();
    check(bounds(modeTools["Edit"])==first&&AutomationProperties.GetItemStatus(modeTools["Edit"])==T("Selected"),screen+" selected toolbar moved");
    MarkTool("Show");await settle();
    check(ReferenceEquals(live,engine.State),screen+" navigation changed live state");
   }
   var heading=cueHeadings.First(h=>engine.Sequence[h.Index].Presentation==sample.Library[1].Id);
   var priorLive=engine.State;
   void changeSong(Plane route,string key,string author){
    Edit(engine.Sequence[heading.Index],p=>p with{Destination=route,Metadata=p.Metadata! with{Key=key,Author=author}});
   }
   changeSong(Plane.Announcement,"E","Changed credit");await settle();
   check(heading.Route.Text==T("Announcement layer")&&heading.Detail.Text=="Changed credit"&&ReferenceEquals(priorLive,engine.State),"announcement routing and credit were stale after editing the selected song");
   changeSong(Plane.Slide,"A","Fresh author");await settle();
   check(heading.Route.Text==T("Key")+" A"&&heading.Detail.Text=="Fresh author"&&ReferenceEquals(priorLive,engine.State),"returning to slide left a stale destination, key or credit");
   var current=engine.State;serviceFilter.Text="__zero results__";await settle();SaveWhole("studio-filter.png");
   check(resetServiceFilter.Shown()&&!planEmptyService.Shown()&&setList.Items.Count==0,"no-match reset missing");
   Press(emptyService!,"Clear filter");await settle();check(!emptyService!.Shown()&&setList.Items.OfType<SetRow>().Count()==7&&ReferenceEquals(current,engine.State),"clearing filter changed live state");
   SetSundayView(true);await settle();SaveWhole("studio-sunday.png");
   check(!title.Shown()&&playlists.Shown()&&serviceLine.Shown()&&progressText.Shown(),"Sunday title, progress or timeline");
   foreach(var button in bigTransport.Where(b=>b.Shown()))contained(button,transportBar!,"Sunday "+AutomationProperties.GetName(button));
   await VerifySundayCapture(settle,check,contained);
   ManualBlack();await settle();SaveWhole("studio-blackout.png");
   check(programStatus.Text==T("Blackout")&&litCard==null&&nowText.Text.StartsWith(T("Blackout"),StringComparison.Ordinal),"blackout still shows a live cue");
   ManualBlack();SetSundayView(false);await settle();
   liveTabs.SelectedItem=page("Macros");await settle();
   check(!Within<Button>(livePanel!).Any(b=>AutomationProperties.GetName(b)=="Start the service countdown"&&b.Shown()),"countdown active under Macros");
   liveTabs.SelectedItem=page("Timers");await settle();
   check(Named<Button>(livePanel!,"Start the service countdown").Shown(),"countdown not visible on Timers after Macros");
   Press(livePanel!,"Start the service countdown");UpdateLiveTimers();await settle();
   check(engine.State.TimerDeadline!=null&&stopCountdown!.Shown()&&countdownAdjust.Shown()&&serviceTimer.Text!="0:00","countdown controls did not start");
   SaveWhole("studio-countdown.png");Press(livePanel!,"Stop the service countdown");UpdateLiveTimers();await settle();
   check(engine.State.TimerDeadline==null&&!countdownAdjust.Shown(),"countdown adjustment after stop");
   var folder=Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"ui-media-folder")).FullName;
   var follow=new MediaPlaylist(Guid.NewGuid(),"Folder sound",true,false,[],Folder:folder);
   LoadWorkspace(sample with{MediaPlaylists=[follow]},sample.Playlists[0].Id);engine.Take(3);await settle();
   var prior=engine.State;ChooseMediaBin(follow.Id);var wav=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));
   ImportMediaPaths([wav]);await settle();
   check(doc.MediaPlaylists!.Single().Items.Length==0&&doc.MediaPlaylists!.Single().Folder==folder&&!Directory.EnumerateFileSystemEntries(folder).Any(),"folder playlist was modified");
   check(currentMediaBin==null&&mediaKind=="all"&&mediaList.Items.OfType<MediaItem>().Any(x=>x.Path==wav)&&ReferenceEquals(prior,engine.State),"library import with folder playlist selected");
   FilterMedia("image");RefreshExtras();await settle();check(mediaList.Items.Count==0&&mediaKind=="image","media filter was lost on draft refresh");
   check(mediaList.Parent is Grid{AllowDrop:true},"empty media filter must still accept a file drop");
   audioDeck.Start(new MediaPlaylist(Guid.NewGuid(),"Audio stop",true,false,[new(Guid.NewGuid(),wav)]));
   try{ShowDeckStatus();UpdateLayout();check(stopMediaDecks!.Shown(),"stop playlist hidden when a filter returns no media");}
   finally{audioDeck.Stop();ShowDeckStatus();}
   FilterMedia("all");SyncMediaNav();
   // The controller exposes only visible lyrics. Dedicated private notes and
   // stage-message fields keep their separate permission paths.
   var welcome=sample.Library[0];
   var publicOnly=welcome with{Cues=welcome.Cues.Select(c=>{
    var word=c.Visual.Elements.First(PublicCueWords);
    return c with{Notes="private-test-notes",Visual=c.Visual with{Elements=[..c.Visual.Elements,
     word with{Id=Guid.NewGuid(),Value="private-test-bound",Binding="Clock"},
     word with{Id=Guid.NewGuid(),Value="private-test-hidden",Hidden=true},
     word with{Id=Guid.NewGuid(),Value="private-test-invisible",Opacity=0}]}};
   }).ToArray()};
   LoadWorkspace(sample with{Library=sample.Library.Select(song=>song.Id==welcome.Id?publicOnly:song).ToArray()},sample.Playlists[0].Id);
   engine.Take(0);await settle();
   var reply=await HandleRemote(new(null,"status"),default);
   string expected(int index)=>welcome.Cues[index].Visual.Elements.First(PublicCueWords).Value;
   check(reply.Ok&&reply.CurrentText==expected(0)&&reply.NextText==expected(1),"controller current or next text exposed non-public content");
   check(Words(publicOnly.Cues[0].Visual)==expected(0)&&Words(publicOnly.Cues[1].Visual)==expected(1),"presentation text includes a hidden or bound placeholder");
   var repeat=await HandleRemote(new(null,"status"),default);
   check(ReferenceEquals(reply.Cues,repeat.Cues)&&reply.Cues!.Any(x=>x.Live),"an unchanged controller poll recreated the service tiles");
   ManualBlack();var blackTiles=await HandleRemote(new(null,"status"),default);
   check(blackTiles.Cues!.All(x=>!x.Live)&&reply.Cues!.Any(x=>x.Live),"blackout must suppress the live marker without rewriting an earlier reply");
   ManualBlack();
   var key=reply.Cues![0].OccurrenceKey;
   var firstCue=engine.Sequence[0];var beforeReorder=engine.State;
   Edit(firstCue,p=>DraftChange.MoveCue(p,firstCue.Group,0,1));
   var rejected=await HandleRemote(new(null,"take",1,OccurrenceKey:key),default);
   check(key!=null&&!rejected.Ok&&rejected.Message==T("The service order changed. Choose the cue again.")&&ReferenceEquals(beforeReorder,engine.State),"a stale remote press after service reorder must not take a different slide");
   var fresh=await HandleRemote(new(null,"take",1,OccurrenceKey:rejected.Cues![0].OccurrenceKey),default);
   check(fresh.Ok&&fresh.CurrentText==expected(1),"new remote selection must take the intended slide after a reorder");
   var disabled=welcome with{Cues=[welcome.Cues[0] with{Disabled=true},..welcome.Cues[1..]]};
   LoadWorkspace(sample with{Library=[disabled,..sample.Library[1..]]},sample.Playlists[0].Id);engine.Take(1);
   var beforeDisabled=engine.State;
   var status=await HandleRemote(new(null,"status"),default);
   var ignoreKeyed=await HandleRemote(new(null,"take",1,OccurrenceKey:status.Cues![0].OccurrenceKey),default);
   var ignoreManual=await HandleRemote(new(null,"take",1),default);
   check(status.Cues[0].Disabled&&!ignoreKeyed.Ok&&!ignoreManual.Ok&&ReferenceEquals(beforeDisabled,engine.State),"disabled cue was exposed as playable or accepted remotely");
   var logo=new OverlayTemplate(Guid.NewGuid(),"House reset",Plane.Prop,Scene.Text("Logo"),ClearToLogo:true);
   var ordinary=logo with{Id=Guid.NewGuid(),Name="Small logo",ClearToLogo=false};
   var form=ordinary with{Id=Guid.NewGuid(),Name="Nameplate",Visual=Scene.Text("[[Name]]")};
   Rebase(doc with{Overlays=[logo,ordinary,form]});ManualBlack();
   var black=engine.State;
   ToggleOverlay(logo);
   var denied=await HandleRemote(new(null,"prop",Name:logo.Name),default);
   var emptyForm=await HandleRemote(new(null,"prop",Name:form.Name),default);
   check(black.AudienceBlack&&ReferenceEquals(black,engine.State)&&!denied.Ok&&!emptyForm.Ok&&denied.Props!.SequenceEqual([ordinary.Name]),"cancelled or remote logo and blank props must leave blackout intact");
   ManualBlack();
   var toggled=await HandleRemote(new(null,"prop",Name:ordinary.Name),default);
   check(toggled.Ok&&toggled.PropsUp!.Contains(ordinary.Name),"ordinary prop toggle must remain available");
   if(failures.Count!=0)throw new InvalidOperationException($"{failures.Count} of {checks} interface checks failed\n"+string.Join("\n",failures));
   return $"{checks} interface checks at 1440, 1366, 1250 and 1060 px, real controls, Sunday blackout, zero matches, countdown, folder import, deck stop, routing edits, elapsed capture, private text, stale and disabled controller takes verified.";
  }finally{
   if(sundayView)SetSundayView(false);
   if(liveTabs!=null)liveTabs.SelectedItem=previousLiveTab;
   if(nextBar!=bar)SetNextBar(bar);
   serviceFilter.Clear();Width=size.Width;Height=size.Height;LoadWorkspace(old,pl);ShowPlaylistDetail();PickView(view);
   if(drawer!=mediaVisible)ToggleMedia();if(wasSunday)SetSundayView(true);engine.Take(0);await settle();
  }
 }
}
#endif
