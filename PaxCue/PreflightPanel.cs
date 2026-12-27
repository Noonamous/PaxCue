using System.Threading;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void Preflight(){
  if(preflightWindow!=null){preflightWindow.Activate();return;}
  PreflightPanel();
 }
 sealed record IssueRow(PreflightIssue Issue,string Title,string Detail,Brush Color){public override string ToString()=>Issue.Severity+", "+Title+", "+Detail;}
 // Keep absolute paths out of the operator view until the location is requested.
 static string ShortPaths(string text)=>System.Text.RegularExpressions.Regex.Replace(text,@"(?:[A-Za-z]:|\\\\)[^:*?""<>|\r\n]*\\([^\\:*?""<>|\r\n]+)","$1");
 static IssueRow RowOf(PreflightIssue i){
  string title=T(i.Area),description=ShortPaths(i.Detail);
  if(i.Area=="Rehearsal"){
   if(i.Detail.StartsWith("Current rundown,",StringComparison.Ordinal)){
    title=T("This service");description=T("Includes cue actions, linked media and shared resources. Other library items are excluded.");
   }else if(i.Detail.StartsWith("All workspace assets",StringComparison.Ordinal)){
    title=T("Whole workspace");description=T("Files and headers checked. Run Test media to check decoding.");
   }else if(i.Detail.StartsWith("Test actual decoded",StringComparison.Ordinal))description=T("Test playback, sound, displays, devices and the venue network before going live.");
  }else if(i.Area.StartsWith("Media test: ",StringComparison.Ordinal)&&i.MediaPath is {Length:>0} path){
   var file=Path.GetFileName(path);
   description=description.Replace(file+": ","",StringComparison.OrdinalIgnoreCase);
   if(description.EndsWith("\n"+file,StringComparison.OrdinalIgnoreCase))description=description[..^(file.Length+1)];
  }
  return new(i,title,description,i.Severity==IssueSeverity.Error?Bad:i.Severity==IssueSeverity.Warning?Warn:FocusBlue);
 }
 void PreflightPanel(bool verification=false){
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the active editor first.");
  var body=new DockPanel{Margin=new Thickness(20,16,20,16)};var w=new Window{Title=T("Preflight check"),Owner=this,Width=Math.Min(1000,SystemParameters.WorkArea.Width),Height=Math.Min(720,SystemParameters.WorkArea.Height),MinWidth=Math.Min(820,SystemParameters.WorkArea.Width),MinHeight=Math.Min(520,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Resources=Resources,Content=body};WindowFrame.Dress(w);w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){w.Close();e.Handled=true;}};preflightWindow=w;
  var head=new DockPanel{Margin=new Thickness(0,0,0,10)};DockPanel.SetDock(head,Dock.Top);body.Children.Add(head);var scope=Segments("Check scope",["This service","Whole workspace"],0,_=>{});scope.VerticalAlignment=VerticalAlignment.Top;DockPanel.SetDock(scope,Dock.Right);head.Children.Add(scope);
  var words=new StackPanel();head.Children.Add(words);var headline=new TextBlock{Text="Checking…",FontSize=18,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};words.Children.Add(headline);var checkedAt=Note("Checks files, fonts, links and screen assignments. Nothing is played, taken or opened.");checkedAt.Margin=new Thickness(0,3,12,0);words.Children.Add(checkedAt);
  var buttons=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(buttons,Dock.Bottom);body.Children.Add(buttons);var closing=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(closing,Dock.Right);buttons.Children.Add(closing);var acts=new WrapPanel();buttons.Children.Add(acts);
  var testing=new DockPanel{Margin=new Thickness(0,0,0,10),MinHeight=34};
  DockPanel.SetDock(testing,Dock.Top);body.Children.Add(testing);
  var testActs=new Grid{VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(testActs,Dock.Right);testing.Children.Add(testActs);
  var testText=new TextBlock{Text=T("Media has not been tested. The silent check leaves live output unchanged."),TextWrapping=TextWrapping.Wrap,
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0),Foreground=TextMain};
  testing.Children.Add(testText);
#if !MAC
  System.Windows.Automation.AutomationProperties.SetLiveSetting(headline,System.Windows.Automation.AutomationLiveSetting.Polite);
#endif
  var filters=new DockPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(filters,Dock.Top);body.Children.Add(filters);
  var severity=Segments("Severity",["All","Errors","Warnings","Info"],0,_=>{});DockPanel.SetDock(severity,Dock.Left);severity.Margin=new Thickness(0,0,10,0);filters.Children.Add(severity);var search=new TextBox{ToolTip=T("Filter by slide, file, font or issue")};System.Windows.Automation.AutomationProperties.SetName(search,"Filter issues");var box=new Grid();box.Children.Add(search);var hintText=new TextBlock{Text=T("Filter issues"),Foreground=TextMuted,Margin=new Thickness(15,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};search.TextChanged+=(_,_)=>hintText.Visibility=search.Text==""?Visibility.Visible:Visibility.Collapsed;box.Children.Add(hintText);filters.Children.Add(box);
  var split=new Grid();split.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});split.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});var results=new Grid();body.Children.Add(results);results.Children.Add(split);
  var message=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(28)};
  var emptyTitle=Small("",17,TextMain);emptyTitle.Margin=new Thickness(0,10,0,5);emptyTitle.TextAlignment=TextAlignment.Center;message.Children.Add(emptyTitle);
  var help=Note("");help.TextAlignment=TextAlignment.Center;message.Children.Add(help);
  var resetFilter=Mini("Clear filters",()=>{search.Text="";severity.SelectedIndex=0;});
  resetFilter.HorizontalAlignment=HorizontalAlignment.Center;message.Children.Add(resetFilter);
  var empty=new Border{Background=Base,CornerRadius=new CornerRadius(4),Child=message};
  results.Children.Add(empty);
  void noResults(string title,string text,bool clear=false){
   emptyTitle.Text=T(title);help.Text=T(text);resetFilter.Visibility=clear?Visibility.Visible:Visibility.Collapsed;
   empty.Visibility=Visibility.Visible;split.Visibility=Visibility.Collapsed;
  }
  var list=new ListBox{ItemTemplate=(DataTemplate)this.FindResource("IssueRow"),Background=Base,BorderThickness=new Thickness(0),Margin=new Thickness(0,0,14,0)};System.Windows.Automation.AutomationProperties.SetName(list,"Issues");split.Children.Add(list);
  var detail=new StackPanel();var detailScroll=new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};Grid.SetColumn(detailScroll,1);split.Children.Add(detailScroll);var preview=new Surface{Height=196};detail.Children.Add(preview);
  detailScroll.SizeChanged+=(_,e)=>{if(e.WidthChanged)preview.Height=Math.Clamp(e.NewSize.Width*9/16,112,250);};
  var issueTitle=new TextBlock{FontSize=14,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,4)};detail.Children.Add(issueTitle);var issueDetail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),BorderBrush=Brushes.Transparent,Background=Brushes.Transparent,Padding=new Thickness(1,3,1,4)};
  System.Windows.Automation.AutomationProperties.SetName(issueDetail,"Issue detail");detail.Children.Add(issueDetail);
  var targetActions=new WrapPanel{Margin=new Thickness(0,10,0,0)};
  detail.Children.Add(targetActions);
  Button? relink=null;
  PreflightIssue[] issues=[],mediaIssues=[];Workspace? captured=null;Guid capturedPlaylist=Guid.Empty;DateTimeOffset stamp=default;int generation=0;bool closed=false;Button? edit=null,save=null;CancellationTokenSource? running=null;string tested="Media decoding: not tested.";
  (Presentation P,Cue C)? affected(PreflightIssue? i){
   if(i?.PresentationId is not Guid pid||i.CueId is not Guid cid||!ReferenceEquals(captured,doc)||capturedPlaylist!=playlist)return null;
   var p=doc.Library.FirstOrDefault(p=>p.Id==pid);var c=p?.Cues.FirstOrDefault(c=>c.Id==cid);return p!=null&&c!=null?(p,c):null;
  }
  PreflightIssue? chosen()=>(list.SelectedItem as IssueRow)?.Issue;void pick(PreflightIssue i)=>list.SelectedItem=list.Items.OfType<IssueRow>().FirstOrDefault(r=>r.Issue==i);
  var location=MiniFace("Show file path");
  bool showPath=false;
  void pathDetails(){
   var issue=chosen();var raw=issue?.Detail??"";var brief=ShortPaths(raw);
   if(issue?.MediaPath is {Length:>0} media){
    if(!raw.Contains(media,StringComparison.OrdinalIgnoreCase))raw+="\n"+media;
    if(brief.EndsWith("\n"+Path.GetFileName(media),StringComparison.OrdinalIgnoreCase))brief=brief[..brief.LastIndexOf('\n')];
   }
   location.Visibility=raw!=brief?Visibility.Visible:Visibility.Collapsed;
   var label=showPath?"Hide file path":"Show file path";
   location.Content=T(label);ProductionField(location,label);
   if(!showPath&&issue?.Area.StartsWith("Media test: ",StringComparison.Ordinal)==true&&list.SelectedItem is IssueRow row)brief=row.Detail;
   issueDetail.Text=showPath?raw:brief;
  }
  location.Click+=(_,_)=>{showPath=!showPath;pathDetails();};
  void inspect(){
   var issue=chosen();var target=affected(issue);
   var row=list.SelectedItem as IssueRow;
   issueTitle.Text=row?.Title??"";
   issueTitle.Foreground=row?.Color??TextMuted;
   showPath=false;pathDetails();
   preview.Visibility=target.HasValue?Visibility.Visible:Visibility.Collapsed;
   if(target.HasValue)preview.Preview(target.Value.C);
   if(edit!=null){
    edit.IsEnabled=target.HasValue;
    edit.Visibility=target.HasValue?Visibility.Visible:Visibility.Collapsed;
   }
   if(relink!=null){
    // The relinker resolves missing references only. A bad codec or trim
    // remains an edit problem even if it has an associated media path.
    bool missing=issue?.MediaPath!=null&&(issue.Area=="Missing media"||issues.Any(i=>i.Area=="Missing media"&&StringComparer.OrdinalIgnoreCase.Equals(i.MediaPath,issue.MediaPath)));
    relink.Visibility=missing?Visibility.Visible:Visibility.Collapsed;
   }
#if !MAC
   detailScroll.ScrollToTop();
#endif
  }
  void filter(){
   var prior=chosen();var selected=severity.SelectedIndex;var visible=issues.Concat(mediaIssues).Where(i=>(selected==0||(int)i.Severity==selected-1)&&i.Label.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).OrderBy(i=>i.Severity).Select(RowOf).ToArray();
   list.ItemsSource=visible;list.SelectedItem=visible.FirstOrDefault(r=>r.Issue==prior)??visible.FirstOrDefault();inspect();
   if(visible.Length>0){empty.Visibility=Visibility.Collapsed;split.Visibility=Visibility.Visible;}
   else if(captured!=null){
    if(issues.Length+mediaIssues.Length==0)noResults("No issues found","Check your displays and sound in the room before going live.");
    else noResults("No matching issues","Try another filter or clear the current search.",true);
   }
  }
  void total(){var all=issues.Concat(mediaIssues).ToArray();int errors=all.Count(i=>i.Severity==IssueSeverity.Error),warnings=all.Count(i=>i.Severity==IssueSeverity.Warning);string n(int x,string s)=>$"{x} {s}{(x==1?"":"s")}";headline.Text=errors>0?$"{n(errors,"problem")} to fix"+(warnings>0?$", {n(warnings,"warning")}":""):warnings>0?$"No errors, {n(warnings,"warning")} to review":"No file or setup problems found";headline.Foreground=errors>0?Bad:warnings>0?Warn:Good;}
  Button test=null!,stop=null!;
  var notTested=testText.Text;
  void testingNow(bool active){
   stop.IsEnabled=active;
   stop.Visibility=active?Visibility.Visible:Visibility.Hidden;
   test.Visibility=active?Visibility.Hidden:Visibility.Visible;
  }
  void invalidate(){
   ++generation;running?.Cancel();running=null;captured=null;
   issues=[];mediaIssues=[];filter();
   save!.IsEnabled=test.IsEnabled=false;testingNow(false);
   headline.Text=T("The workspace changed");headline.Foreground=Warn;
   checkedAt.Text=T("This report belongs to an earlier draft.");
   noResults("Check the revised draft","Choose Check again to review current slides and media.");
   testText.Text=T("Test media will be available after the new check.");
   testText.Foreground=TextMuted;tested="Media decoding not tested.";
  }
  void changed(){
   if(!closed&&captured!=null&&(!ReferenceEquals(captured,doc)||capturedPlaylist!=playlist))invalidate();
  }
  async void check(){
   int ticket=++generation;
   running?.Cancel();running=null;
   issues=[];mediaIssues=[];captured=null;tested="Media decoding not tested.";
   testText.Text=notTested;testText.Foreground=TextMain;
   checkedAt.Text="";test.IsEnabled=save!.IsEnabled=false;testingNow(false);
   var source=doc;var pl=playlist;var scopeId=scope.SelectedIndex==0?pl:(Guid?)null;var now=DateTimeOffset.Now;
   bool noOutput=outputs.Count==0;headline.Text=T("Checking…");headline.Foreground=TextMain;filter();
   noResults("Checking the workspace…","You can continue to run the show.");
   try{
    var screens=verification?new string[]{"SYNTHETIC-MONITOR"}:System.Windows.Forms.Screen.AllScreens.Where(s=>!s.Primary).Select(s=>s.DeviceName).ToArray();
    var fonts=verification?new[]{"Segoe UI"}:System.Windows.Media.Fonts.SystemFontFamilies.Select(f=>f.Source).ToArray();
    var report=verification?PreflightReport.Analyze(source,screens,fonts,now,scopeId):await Task.Run(()=>PreflightReport.Analyze(source,screens,fonts,now,scopeId));
    if(closed||ticket!=generation)return;
    if(!ReferenceEquals(source,doc)||pl!=playlist){invalidate();return;}
    captured=source;capturedPlaylist=pl;stamp=now;issues=noOutput?[..report,new(IssueSeverity.Info,"Output","No output windows are open.")]:report;
    total();checkedAt.Text=T("Checked at")+" "+now.ToString("t");
    save.IsEnabled=test.IsEnabled=true;filter();
   }catch(Exception e){
    if(!closed&&ticket==generation){headline.Foreground=Bad;headline.Text="The check failed. "+e.Message;noResults("Check interrupted","Review the error above and choose Check again.");}
   }
  }
  async Task probe(){
   if(closed||running!=null||captured==null)return;
   if(!ReferenceEquals(captured,doc)||capturedPlaylist!=playlist){invalidate();return;}
   var source=captured;int ticket=generation;
   using var cancel=running=new CancellationTokenSource();
   test.IsEnabled=save!.IsEnabled=false;testingNow(true);
   mediaIssues=[];total();filter();testText.Foreground=TextMain;
   testText.Text=T("Finding media files…");tested="Media decoding not tested.";
   // A superseded scan must never write results, re-enable controls or
   // clear the cancellation token owned by a newer scope.
   bool current()=>!closed&&ticket==generation&&ReferenceEquals(running,cancel);
   try{
    var pl=scope.SelectedIndex==0?capturedPlaylist:(Guid?)null;
    var files=await Task.Run(()=>MediaProbe.Collect(source,pl).GroupBy(u=>u.Path,StringComparer.OrdinalIgnoreCase).ToArray(),cancel.Token);
    if(!current())return;
    cancel.Token.ThrowIfCancellationRequested();
    if(files.Length==0){testText.Text=tested=T("This scope uses no media files.");return;}
    var profiles=(source.MediaProfiles??[]).ToDictionary(p=>p.Path,StringComparer.OrdinalIgnoreCase);
    var ffmpeg=FfmpegLocator.Find(AppPlaces.Home);
    var found=new List<PreflightIssue>();int index=0,done=0,ready=0;
    testText.Text=$"Testing 0 of {files.Length}.";
    // Two workers take files from the list on the UI dispatcher. Cancel
    // stops scheduling immediately, even for thousands of references.
    async Task worker(){
     while(current()&&!cancel.IsCancellationRequested&&index<files.Length){
      var g=files[index++];
      var r=await Task.Run(()=>MediaProbe.CheckAsync(g.Key,profiles.GetValueOrDefault(g.Key),ffmpeg,TimeSpan.FromSeconds(20),cancel.Token));
      if(!current()||cancel.IsCancellationRequested)return;
      done++;if(r.Status==ProbeStatus.Ready)ready++;
      var first=g.First();if(r.Status is not(ProbeStatus.Ready or ProbeStatus.Canceled))found.Add(new(r.Status is ProbeStatus.TimedOut or ProbeStatus.ToolUnavailable?IssueSeverity.Warning:IssueSeverity.Error,"Media test: "+Path.GetFileName(g.Key),$"{r.Detail}\nUsed by {string.Join("; ",g.Take(4).Select(u=>u.Where))}{(g.Count()>4?$" and {g.Count()-4} more":"")}\n{g.Key}",first.Presentation,first.Cue,g.Key));
      testText.Text=$"Testing {done} of {files.Length}.";
     }
    }
    await Task.WhenAll(worker(),worker());
    if(!current())return;
    cancel.Token.ThrowIfCancellationRequested();
    if(!ReferenceEquals(source,doc)||capturedPlaylist!=playlist){invalidate();return;}
    mediaIssues=found.OrderBy(i=>i.Area,StringComparer.OrdinalIgnoreCase).ToArray();
    string result=found.Count==0?"":found.Count==1?" One file needs attention.":$" {found.Count} files need attention.";
    testText.Text=tested=$"{ready} of {files.Length} media file{(files.Length==1?"":"s")} decoded correctly."+result+" Check playback and room sound in rehearsal.";
    testText.Foreground=found.Count>0?Warn:TextMain;
    total();list.SelectedItem=null;filter();
   }catch(OperationCanceledException)when(cancel.IsCancellationRequested){
    if(current()){testText.Text=tested=T("Media test stopped before it finished.");testText.Foreground=Warn;}
   }catch(Exception e){
    if(current()){testText.Text=tested=T("The media test stopped.")+" "+e.Message;testText.Foreground=Bad;}
   }finally{
    if(current()){
     running=null;test.IsEnabled=save.IsEnabled=true;testingNow(false);
    }
   }
  }
  test=Primary(Mini("Test media",()=>probeTask=probe()));stop=Mini("Stop",()=>running?.Cancel(),"Stop the media test");
  test.MinHeight=stop.MinHeight=30;test.Margin=stop.Margin=new Thickness(0);
  testActs.Children.Add(test);testActs.Children.Add(stop);testingNow(false);
  edit=Mini("Edit slide",()=>{
   var target=affected(chosen());if(!target.HasValue)return;
   var (p,c)=target.Value;var group=p.Groups.FirstOrDefault(g=>g.CueIds.Contains(c.Id));
   var o=new Occurrence(Guid.Empty,p.Id,group?.Id??Guid.Empty,0,0,c.Id,p.Title,group?.Name??"Unassigned",group?.Color??"#3972BD",c,p.Metadata?.Key??"");
   w.Close();EditVisualCue(o);
  });edit.IsEnabled=false;edit.ToolTip=T("Edit slide opens this exact slide as a draft.");
  targetActions.Children.Add(edit);
  relink=Mini("Relink media…",()=>{w.Close();RelinkMissingMedia();});
  relink.ToolTip=T("Relink media lets you choose a replacement file.");targetActions.Children.Add(relink);targetActions.Children.Add(location);
  acts.Children.Add(Mini("Set up screens…",()=>{w.Close();OutputProfiles();}));
  save=Mini("Save report…",()=>{
   if(running!=null||captured==null)return;
   if(!ReferenceEquals(captured,doc)||capturedPlaylist!=playlist){invalidate();return;}
   var f=new SaveFileDialog{Filter="Text report|*.txt",FileName="Presenter-preflight.txt"};if(f.ShowDialog(w)!=true)return;
   if(closed||running!=null||!ReferenceEquals(captured,doc)||capturedPlaylist!=playlist)return;
   File.WriteAllLines(f.FileName,new[]{doc.Name,"Scope: "+scope.SelectedItem,"Checked "+stamp.ToString("O"),tested}.Concat(issues.Concat(mediaIssues).Select(i=>$"[{i.Severity}] {i.Area}: {i.Detail}")));
  });save.IsEnabled=false;acts.Children.Add(save);closing.Children.Add(Mini("Check again",check));closing.Children.Add(Mini("Close",w.Close));
  list.SelectionChanged+=(_,_)=>inspect();severity.SelectionChanged+=(_,_)=>filter();search.TextChanged+=(_,_)=>filter();scope.SelectionChanged+=(_,_)=>check();
  invalidatePreflight=changed;
  w.Closed+=(_,_)=>{closed=true;generation++;running?.Cancel();preview.StopRenderingTimers();preflightWindow=null;invalidatePreflight=null;};
  if(verification){
   var live=engine.State;w.Opacity=0;w.ShowInTaskbar=false;w.Show();check();w.UpdateLayout();
   if(issues.All(i=>i.Area!="Missing media")||!ReferenceEquals(captured,doc))throw new InvalidOperationException("Preflight review did not produce fixture missing media.");
   severity.SelectedIndex=1;search.Text="fixture-a";var item=issues.FirstOrDefault(i=>i.Area=="Missing media"&&i.Detail.Contains("fixture-a"));
   if(item==null||list.Items.Count!=1||!edit.IsEnabled||affected(item)?.C.Id!=item.CueId||engine.State!=live)throw new InvalidOperationException("Preflight filter, cue resolution or isolation failed.");
   if(list.Items[0] is not IssueRow named||named.Detail.Contains('\\')||!named.Detail.Contains("fixture-a-missing.png"))throw new InvalidOperationException("Preflight list must show the file name only.");
   if(!location.Shown()||issueDetail.Text.Contains('\\'))throw new InvalidOperationException("Preflight path was not initially condensed.");
   location.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(item.MediaPath==null||!issueDetail.Text.Contains(item.MediaPath))throw new InvalidOperationException("Preflight failed to reveal the full location.");
   search.Text="no_such_fixture_match";w.UpdateLayout();
   if(location.Shown()||issueDetail.Text!="")throw new InvalidOperationException("Preflight kept a stale file location.");
   if(!empty.Shown()||!resetFilter.Shown()||edit.IsEnabled||list.Items.Count!=0)throw new InvalidOperationException("No-results view left a previous slide actionable.");
   resetFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
   if(list.Items.Count==0||empty.Shown()||search.Text!=""||severity.SelectedIndex!=0)throw new InvalidOperationException("Clear filters did not restore all preflight issues.");
   pick(item);w.UpdateLayout();
   if(!location.Shown()||issueDetail.Text.Contains('\\'))throw new InvalidOperationException("File paths must collapse again on reselection.");
   SaveWindow("preflight-dashboard.png",w);
   scope.SelectedIndex=1;if(!issues.Any(i=>i.Detail.Contains("fixture-unused")))throw new InvalidOperationException("Entire workspace preflight scope did not include unused asset.");
   scope.SelectedIndex=0;pick(issues.First(i=>i.Area=="Missing media"&&i.Detail.Contains("fixture-a")));edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
   if(w.Shown()||activeEditorMode==null||engine.State!=live)throw new InvalidOperationException("Preflight edit action did not open exact isolated draft.");
   static IEnumerable<Button> buttonsOf(DependencyObject r){if(r is Button b)yield return b;for(int i=0;i<VisualTreeHelper.GetChildrenCount(r);i++)foreach(var v in buttonsOf(VisualTreeHelper.GetChild(r,i)))yield return v;}
   buttonsOf(activeEditorMode).First(b=>b.Content is string s&&s=="Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(activeEditorMode!=null||engine.State!=live)throw new InvalidOperationException("Preflight edit cancel changed live state.");
  }else if(verify){w.Opacity=0;w.ShowActivated=false;w.Loaded+=(_,_)=>check();w.Show();}else{w.Loaded+=(_,_)=>check();w.ShowDialog();}
 }
 Window? preflightWindow;Task probeTask=Task.CompletedTask;Action? invalidatePreflight;
 void VerifyReadiness(){
  var old=doc;var oldPlaylist=playlist;try{
   var d=Workspace.Demo();var p=d.Library[0];var c=p.Cues[0];var f=Path.Combine(VerificationFiles.Folder,"fixture-a-missing.png");var unused=Path.Combine(VerificationFiles.Folder,"fixture-unused.wav");
   var changed=c with{Visual=c.Visual with{Elements=[..c.Visual.Elements,new Element(Guid.NewGuid(),ShapeType.Image,f,800,600,200,200)]}};
   d=d with{Library=d.Library.Select(x=>x.Id==p.Id?x with{Cues=x.Cues.Select(y=>y.Id==c.Id?changed:y).ToArray()}:x).ToArray(),MediaPaths=[unused],Displays=[new(Guid.NewGuid(),"Missing projector",false,"ABSENT-MONITOR")]};
   LoadWorkspace(d,d.Playlists[0].Id);engine.Take(1);PreflightPanel(true);
  }finally{LoadWorkspace(old,oldPlaylist);engine.Take(0);}
 }
}
