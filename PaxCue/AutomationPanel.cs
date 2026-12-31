using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 TimelineRunner? runner;
 readonly Stopwatch timelineClock=Stopwatch.StartNew();
 readonly DispatcherTimer timelineTimer=new(){Interval=TimeSpan.FromMilliseconds(50)};
 readonly Slider timelineScrub=new(){Minimum=0,Maximum=1,Width=150,VerticalAlignment=VerticalAlignment.Center};bool updatingScrub; readonly TextBlock timelineStatus=new(){Foreground=System.Windows.Media.Brushes.LightSkyBlue,TextWrapping=TextWrapping.Wrap};
 readonly TextBox searchBox=new(){Margin=new Thickness(0,4,0,4)};

 bool calendarArmed;
 DateTimeOffset lastCalendarPoll;
 readonly HashSet<Guid> completedSchedule=[];
 void InitAutomation(){
  runner=new(()=>timelineClock.Elapsed.TotalSeconds,e=>{
   if(e.TakeIndex is int i){if(!engine.Take(i,e.Actions))throw new InvalidOperationException("Timeline cue no longer resolves");}
   else engine.Execute(e.Actions);
  });
  ProductionField(timelineScrub,"Seek without playing");
  timelineScrub.PreviewMouseLeftButtonDown+=(_,_)=>{mtcChase=false;runner?.Pause();};
  timelineScrub.ValueChanged+=(_,_)=>{if(!updatingScrub&&runner?.Duration>0){mtcChase=false;runner.Seek(timelineScrub.Value);}};
  timelineTimer.Tick+=(_,_)=>{
   try{if(!mtcChase)runner.Tick();CheckMtc();TickCalendar();media.Tick();DeckTick();TickAutoFollow();deviceOutputStatus.Text=deviceRouter.Status;}catch(Exception e){state.Text="Automation paused: "+e.Message;mtcChase=false;runner.Pause();calendarArmed=false;autoFollow.Disarm("Auto-advance paused after error");}
   SyncTimelineDisplay(runner);
  };timelineTimer.Start();
  InitRecovery();
 }

 // Poll automation at its normal rate without rebuilding ticks and formatting identical
 // labels twenty times a second. Loading a different event array invalidates the markers.
 IReadOnlyList<CompiledEvent>? shownMarkers;
 (string Title,RunPhase Phase,int Seconds,int Duration,bool Armed)? shownClock;
 void SyncTimelineDisplay(TimelineRunner timeline){
  double position=timeline.Position;
  updatingScrub=true;
  try{
   if(!ReferenceEquals(shownMarkers,timeline.Markers)){
    shownMarkers=timeline.Markers;
    timelineScrub.Ticks=new System.Windows.Media.DoubleCollection(shownMarkers.Select(m=>m.At));
    timelineScrub.TickPlacement=TickPlacement.BottomRight;
   }
   double maximum=Math.Max(1,timeline.Duration);
   if(timelineScrub.Maximum!=maximum)timelineScrub.Maximum=maximum;
   if(timelineScrub.Value!=position)timelineScrub.Value=position;
  }finally{updatingScrub=false;}
  var display=(timeline.Title,timeline.Phase,(int)position,(int)timeline.Duration,calendarArmed);
  if(shownClock==display)return;
  shownClock=display;
  timelineScrub.IsEnabled=timeline.Duration>0;
  timelineStatus.Foreground=timeline.Phase==RunPhase.Interrupted?Warn:timeline.Phase==RunPhase.Running?Ui.Sky:TextMuted;
  timelineStatus.Text=timeline.Duration>0?$"{timeline.Title}\n{T(timeline.Phase.ToString())}  {AutomationClock(position)} / {AutomationClock(timeline.Duration)}":T("No timeline loaded");
  if(calendarArmed)timelineStatus.Text+="\n"+T("Calendar is armed");
 }
 void PauseForManual(){mtcChase=false;runner?.Pause();calendarArmed=false;}
 void ManualTake(int i){
  var cues=engine.Sequence;
  if(i<0||i>=cues.Count||cues[i].Cue.Disabled)return;
  PauseForManual();engine.Take(i);
 }
 void ManualNext(){PauseForManual();engine.Next();}
 void ManualPrevious(){PauseForManual();engine.Previous();}
 void ManualBlack(){PauseForManual();autoFollow.Disarm("Auto-advance stopped (blackout)");deviceRouter.Disarm();engine.Blackout();}
 void ManualClear(){PauseForManual();autoFollow.Disarm("Auto-advance stopped (slide clear)");engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));}
 /// <summary>The operator's own stop, or a fault. A recording or stream that a slide asked for and that has not begun does not begin either.</summary>
 void StopAutomation(){pendingRecording=pendingStream=0;StopTimelines();}
 /// <summary>For another list, an edit or a slide: what runs by itself would go on at the wrong place. A recording or stream that a slide asked for has nothing to do with that.</summary>
 void StopTimelines(){mtcChase=false;runner?.Stop();calendarArmed=false;autoFollow.Disarm();UpdateAutoFollowLabel();}
 void RefreshSearch(){
  if(refreshing)return;var selected=Song(library.SelectedItem)?.Id;var items=FilteredLibrary();library.ItemsSource=SongRows(items);ShowLibraryCount(items.Length);SelectSong(selected);
 }
 void QuickSearch(){ShowLibraryDetail();searchBox.Focus();searchBox.SelectAll();}
 void TimelineEditor(){
  var opened=doc;var service=opened.Playlists.Single(p=>p.Id==playlist);
  var available=(opened.Timelines??[]).Where(t=>t.Playlist==service.Id).ToArray();
  var source=AutomationCues(opened,service);
  var panel=new StackPanel{Margin=new Thickness(20,8,20,16)};
  var w=Dialog("Timeline builder",panel,932,690);
  w.MinWidth=Math.Min(760,SystemParameters.WorkArea.Width);
  var scale=new MarkerScale();
  var cueByPointer=source.ToDictionary(r=>CuePointer.From(r.Cue),r=>r.Cue);
  var colors=cueByPointer.ToDictionary(p=>p.Key,p=>p.Value.Color);
  var status=ProductionStatus();var select=new ComboBox{ItemsSource=new[]{T("New timeline")}.Concat(available.Select(t=>t.Name)).ToArray()};
  OperatorField(select);
  var name=OperatorField(new TextBox());var duration=OperatorField(new TextBox());
  var loop=new CheckBox{Content=T("Repeat timeline"),Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
  var settings=new DockPanel();DockPanel.SetDock(loop,Dock.Right);settings.Children.Add(loop);settings.Children.Add(ProductionField(duration,"Duration in seconds"));
  if(available.Length>0)panel.Children.Add(ProductionPair("Timeline",select,"Name",name));
  else{panel.Children.Add(Label("Name"));panel.Children.Add(ProductionField(name,"Name"));}
  var list=ProductionField(new ListBox{Height=182},"Markers");ScheduleList(list);
  var empty=Note("Add a slide or macro at the time it should run.");
  var at=ProductionField(new TextBox{Text="0"},"Marker time in seconds");
  var pick=ProductionField(new ComboBox{ItemsSource=source.Select(row=>row.Label).ToArray(),SelectedIndex=source.Length>0?0:-1},"Slide");
  var macros=ProductionField(new ComboBox{ItemsSource=opened.Macros,DisplayMemberPath="Name",SelectedIndex=opened.Macros.Length>0?0:-1},"Macro");
  var events=new List<TimelineEvent>();ShowTimeline? original=null;Guid id=Guid.NewGuid();bool filling=false,dirty=false;
  var confirm=new CheckBox{Content=T("Allow live playback"),Foreground=Ui.Text,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,4)};
  Button reset=null!,remove=null!,update=null!;
  var run=ProductionButton("Save and run",status,()=>save(true));
  var saveOnly=Primary(ProductionButton("Save timeline",status,()=>save(false)));
  reset=Mini("Discard edits",()=>load());
  remove=ProductionButton("Remove marker",status,()=>{
   int i=list.SelectedIndex;if(i<0)return;
   events.RemoveAt(i);redraw(events.ElementAtOrDefault(Math.Min(i,events.Count-1))?.Id);changed();
  });
  update=ProductionButton("Update time",status,()=>{
   int i=list.SelectedIndex;if(i<0)return;
   var item=events[i] with{At=markerTime()};events[i]=item;redraw(item.Id);changed();
  });
  var addSlide=ProductionButton("Add slide",status,()=>{
   if(pick.SelectedIndex<0)return;
   var row=source[pick.SelectedIndex];add(new(Guid.NewGuid(),markerTime(),CuePointer.From(row.Cue),[],row.Label));
  });
  var addMacro=ProductionButton("Add macro",status,()=>{
   if(macros.SelectedItem is not Macro macro)return;
   if(macro.Actions.Length==0)throw new InvalidDataException(T("Choose a macro with actions."));
   add(new(Guid.NewGuid(),markerTime(),null,macro.Actions,macro.Name));
  });
  void add(TimelineEvent item){
   if(events.Count>=3000)throw new InvalidDataException(T("A timeline holds up to 3000 markers."));
   events.Add(item);redraw(item.Id);changed();
  }
  double durationValue()=>ReadAutomationSeconds(duration,double.Epsilon,86400,"Enter a duration above 0 and up to 86400 seconds.");
  double markerTime()=>ReadAutomationSeconds(at,0,durationValue(),"Enter a time within the timeline.");
  void actions(){
   remove.IsEnabled=update.IsEnabled=list.SelectedIndex>=0;
   confirm.IsEnabled=events.Count>0;run.IsEnabled=confirm.IsChecked==true&&events.Count>0;
   reset.IsEnabled=dirty;select.IsEnabled=!dirty&&available.Length>0;
  }
  void changed(){
   if(filling)return;dirty=true;confirm.IsChecked=false;status.Text="";actions();
  }
  void redraw(Guid? selected=null){
   events=events.OrderBy(e=>e.At).ToList();
   scale.SetPoints(events,colors);
   list.ItemsSource=events.Select(e=>{
    var target=e.Take==null?null:cueByPointer.GetValueOrDefault(e.Take);
    string detail=target==null?T(e.Take==null?"Macro":"Slide")
     :string.Join("   ",new[]{target.Section,target.Cue.Name}.Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct());
    return new ScheduleItem(AutomationSeconds(e.At)+" s",e.At>=60?AutomationClock(e.At):"",e.Label,detail,target?.Color);
   }).ToArray();
   empty.Visibility=events.Count==0?Visibility.Visible:Visibility.Collapsed;
   list.SelectedIndex=events.FindIndex(e=>e.Id==selected);if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);actions();
  }
  void load(){
   filling=true;
   try{
    original=select.SelectedIndex>0?available[select.SelectedIndex-1]:null;
    id=original?.Id??Guid.NewGuid();string proposal=service.Name;
    if(original==null)for(int i=2;available.Any(t=>t.Name.Equals(proposal,StringComparison.OrdinalIgnoreCase));i++)proposal=service.Name+" "+i;
    name.Text=original?.Name??proposal;
    duration.Text=AutomationSeconds(original?.Duration??60);loop.IsChecked=original?.Loop==true;
    events=original?.Events.ToList()??[];dirty=false;confirm.IsChecked=false;at.Text="0";status.Text="";redraw();
   }finally{filling=false;}
  }
  void save(bool play){
   RequireSameAutomationDraft(opened);
   if(play&&confirm.IsChecked!=true)return;
   if(list.SelectedIndex>=0&&markerTime()!=events[list.SelectedIndex].At){
    at.Focus();throw new InvalidDataException(T("Update the marker time or add a new marker before saving."));
   }
   if(string.IsNullOrWhiteSpace(name.Text)){name.Focus();throw new InvalidDataException(T("Name the timeline."));}
   var t=new ShowTimeline(id,name.Text.Trim(),service.Id,durationValue(),loop.IsChecked==true,events.ToArray());
   var compiled=TimelineCompiler.Compile(opened,t);
   if(play)CheckTimelineStart(opened,t,compiled);
   if(dirty||original==null){
    var saved=opened.Timelines??[];
    Rebase(opened with{Timelines=original==null?[..saved,t]:saved.Select(x=>x.Id==id?t:x).ToArray()});
   }
   if(play)StartTimeline(t);w.Close();
  }
  list.SelectionChanged+=(_,_)=>{
   if(list.SelectedIndex>=0&&list.SelectedIndex<events.Count)at.Text=AutomationSeconds(events[list.SelectedIndex].At);
   scale.SelectMarker(list.SelectedIndex);
   if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
   actions();
  };
  duration.TextChanged+=(_,_)=>scale.SetLength(duration.Text);
  at.TextChanged+=(_,_)=>{if(!filling){confirm.IsChecked=false;actions();}};
  at.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&update.IsEnabled){e.Handled=true;update.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  select.SelectionChanged+=(_,_)=>load();name.TextChanged+=(_,_)=>changed();duration.TextChanged+=(_,_)=>changed();loop.Click+=(_,_)=>changed();confirm.Click+=(_,_)=>actions();
  OperatorField(at);OperatorField(pick);OperatorField(macros);
  var columns=new Grid{Margin=new Thickness(0,16,0,12)};
  columns.ColumnDefinitions.Add(new(){Width=new GridLength(1.12,GridUnitType.Star)});
  columns.ColumnDefinitions.Add(new());
  var left=new StackPanel();
  var markers=OperatorPane(left);
  markers.Margin=new Thickness(0,0,20,0);
  columns.Children.Add(markers);
  left.Children.Add(ScheduleHeading("Markers",remove));
  left.Children.Add(scale);
  left.Children.Add(AutomationList(list,empty));
  var right=new StackPanel();
  Grid.SetColumn(right,1);columns.Children.Add(right);
  right.Children.Add(Ui.Words("Timeline",17,Ui.Text,true));
  right.Children.Add(Label("Duration in seconds"));right.Children.Add(settings);
  right.Children.Add(new Border{Background=Ui.Line,Height=1,Margin=new Thickness(0,16,0,5)});
  right.Children.Add(Label("Marker time in seconds"));right.Children.Add(ProductionLine(at,update));
  if(source.Length>0){right.Children.Add(Label("Slide"));right.Children.Add(ProductionLine(pick,addSlide));}
  else right.Children.Add(Note("This service has no enabled slides."));
  if(opened.Macros.Length>0){right.Children.Add(Label("Macro"));right.Children.Add(ProductionLine(macros,addMacro));}
  else {var info=Note("Create a macro to add its actions here.");info.Margin=new Thickness(0,9,0,0);right.Children.Add(info);}
  panel.Children.Add(columns);panel.Children.Add(AutomationNotice());panel.Children.Add(status);
  var footer=new DockPanel();
  var edits=AutomationFooter(reset,Mini("Cancel",w.Close),saveOnly);
  DockPanel.SetDock(edits,Dock.Right);footer.Children.Add(edits);
  var playRow=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
  confirm.Margin=new Thickness(0,0,10,0);run.Margin=new Thickness(0);run.MinHeight=32;
  playRow.Children.Add(confirm);playRow.Children.Add(run);
  footer.Children.Add(playRow);panel.Children.Add(footer);
  if(available.Length>0)select.SelectedIndex=1;else load();
  ShowAutomationDialog(w,"automation-timeline",()=>{
   if(source.Length<1||available.Length>0)return;
   Must(!run.IsEnabled&&!remove.IsEnabled,"new timeline cannot start without markers");
   at.Text="0";addSlide.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(events.Count==1&&list.SelectedIndex==0&&update.IsEnabled&&!run.IsEnabled,"adding a marker selects it without arming playback");
   at.Text="75";update.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(events[0].At==0&&status.Text.Length>0,"timeline rejects a time past its end");SaveWindow("automation-timeline-error.png",w);
   at.Text="12";update.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(events[0].At==12&&status.Text=="","marker correction keeps the selected marker");
   SaveWindow("automation-timeline-edit.png",w);
  });
 }
 static void CheckTimelineStart(Workspace workspace,ShowTimeline target,CompiledTimeline compiled){
  if(compiled.Events.Length==0)throw new InvalidOperationException(T("Add a marker before running this timeline."));
  var sequence=Rundown.Expand(workspace,workspace.Playlists.Single(p=>p.Id==target.Playlist));
  if(compiled.Events.Any(e=>e.TakeIndex is int i&&sequence[i].Cue.Disabled))
   throw new InvalidOperationException(T("A timeline slide is disabled. Remove its marker or enable the slide."));
 }
 void StartTimeline(ShowTimeline t){
  var compiled=TimelineCompiler.Compile(doc,t);CheckTimelineStart(doc,t,compiled);
  // No clocks, pending takes or selections change until the entire timeline has passed validation.
  mtcChase=false;calendarArmed=false;autoFollow.Disarm();UpdateAutoFollowLabel();
  playlist=t.Playlist;engine.LoadDraft(doc,playlist);browsing=false;Refresh();runner!.Start(compiled);
 }
 void TimelineTransport(){
  var panel=new StackPanel{Margin=new Thickness(20,12,20,16)};var w=Dialog("Timeline transport",panel,620,588);
  w.MinWidth=Math.Min(470,SystemParameters.WorkArea.Width);
  var available=doc.Timelines??[];var opened=doc;var status=ProductionStatus();bool create=false;
  var summary=new StackPanel();panel.Children.Add(OperatorPane(summary));
  var live=Ui.Words("",21,Ui.Text,true);summary.Children.Add(live);
  var current=ProductionStatus();current.FontSize=14;current.FontWeight=FontWeights.SemiBold;
  var phaseRow=new DockPanel{Margin=new Thickness(0,6,0,9)};
  var clock=Ui.Words("",18,Ui.Text,true);DockPanel.SetDock(clock,Dock.Right);
  phaseRow.Children.Add(clock);phaseRow.Children.Add(current);summary.Children.Add(phaseRow);
  var progress=TimelineProgress(out var advance);summary.Children.Add(progress);
  var pause=ProductionButton("Pause",status,()=>{
   if(runner?.Phase==RunPhase.Running){mtcChase=false;runner.Pause();}
   else if(runner?.Phase is RunPhase.Paused or RunPhase.Interrupted)runner.Resume();
  });
  var stop=ProductionButton("Stop all automation",status,StopAutomation);
  var controls=ProductionActions(pause,stop);summary.Children.Add(controls);
  pause.MinWidth=84;pause.MinHeight=stop.MinHeight=32;stop.Foreground=Ui.Bad;
  pause.Margin=new Thickness(0,0,8,0);stop.Margin=new Thickness(0);
  var position=ProductionField(new TextBox{Text=AutomationSeconds(Math.Floor((runner?.Position??0)*100)/100)},"Position in seconds");
  var seek=ProductionButton("Seek without playing",status,()=>{
   if(runner==null||runner.Duration<=0)return;
   var at=ReadAutomationSeconds(position,0,runner.Duration,"Enter a time within the timeline.");
   mtcChase=false;runner.Seek(at);
  },"Pauses playback and skips earlier markers.");
  var navigation=new StackPanel{Margin=new Thickness(0,8,0,4)};
  navigation.Children.Add(Label("Position in seconds"));navigation.Children.Add(ProductionLine(OperatorField(position),seek));panel.Children.Add(navigation);
  var pick=ProductionField(new ComboBox(),"Timeline");
  var selected=Array.FindIndex(available,t=>t.Playlist==playlist&&t.Name==runner?.Title);
  if(selected<0)selected=Array.FindIndex(available,t=>t.Playlist==playlist);
  if(available.Length>0){
   var names=doc.Playlists.ToDictionary(x=>x.Id,x=>x.Name);
   pick.ItemsSource=available.Select(t=>t.Name+", "+names.GetValueOrDefault(t.Playlist,T("Missing service"))).ToArray();
   panel.Children.Add(Heading("Timeline"));panel.Children.Add(OperatorField(pick));
  }
  var warning=Note("");warning.Foreground=Warn;warning.Margin=new Thickness(0,8,0,0);
  var start=Primary(ProductionButton("Run from start",status,()=>{
   RequireSameAutomationDraft(opened);
   if(pick.SelectedIndex<0)return;
   StartTimeline(available[pick.SelectedIndex]);w.Close();
  }));
  void selection(){
   var selectedTimeline=pick.SelectedIndex>=0?available[pick.SelectedIndex]:null;
   bool ready=selectedTimeline?.Events.Length>0;
   start.IsEnabled=ready;
   warning.Text=!ready?T("Add a marker before running this timeline."):T(selectedTimeline!.Loop?"Starts live playback and repeats the timeline.":"Starts live playback and replaces active automation.");
   status.Text="";
  }
  pick.SelectionChanged+=(_,_)=>selection();
  if(available.Length>0){pick.SelectedIndex=Math.Max(0,selected);panel.Children.Add(warning);selection();}
  else panel.Children.Add(Note("Build a timeline to run slides and macros at set times."));
  var build=Mini("Create timeline…",()=>{create=true;w.Close();});
  panel.Children.Add(status);panel.Children.Add(AutomationFooter(Mini("Close",w.Close),available.Length>0?start:Primary(build)));
  (RunPhase? Phase,int Seconds,string? Title,bool Chase,bool Armed)? last=null;
  void sync(object? _,EventArgs args){
   var now=(runner?.Phase,(int)(runner?.Position??0),runner?.Title,mtcChase,TimedAutomationActive);
   if(last==now)return;last=now;
   bool loaded=runner?.Duration>0,running=runner?.Phase==RunPhase.Running;
   live.Text=loaded?runner!.Title:T("No timeline loaded");
   phaseRow.Visibility=progress.Visibility=navigation.Visibility=loaded?Visibility.Visible:Visibility.Collapsed;
   controls.Visibility=loaded||TimedAutomationActive?Visibility.Visible:Visibility.Collapsed;
   if(loaded){
    current.Text=T(runner!.Phase.ToString())+(mtcChase?"  "+T("Following timecode"):"");
    clock.Text=$"{AutomationClock(runner.Position)} / {AutomationClock(runner.Duration)}";
    advance(runner.Position/runner.Duration);
   }
   current.Foreground=runner?.Phase==RunPhase.Interrupted?Ui.Bad:running?Ui.Live:Ui.Soft;
   pause.Visibility=loaded?Visibility.Visible:Visibility.Collapsed;pause.IsEnabled=running||runner?.Phase is RunPhase.Interrupted or RunPhase.Paused;
   string action=running?"Pause":"Resume";pause.Content=T(action);ProductionField(pause,action);
  }
  sync(null,EventArgs.Empty);timelineTimer.Tick+=sync;
  try{ShowAutomationDialog(w,"automation-transport",()=>{
   Must(runner?.Duration>0||navigation.Visibility==Visibility.Collapsed,"empty transport cannot seek or resume");
   Must(available.Length>0||!panel.Children.Contains(warning),"empty transport shows a path to create a timeline");
  });}finally{timelineTimer.Tick-=sync;}
  if(create)TimelineEditor();
 }
 const string CalendarFormat="yyyy-MM-dd HH:mm:ss";
 static DateTimeOffset CalendarTime(TextBox field){
  if(!DateTime.TryParseExact(field.Text.Trim(),CalendarFormat,CultureInfo.InvariantCulture,DateTimeStyles.None,out var local)){
   field.Focus();field.SelectAll();throw new InvalidDataException(T("Use the local date and time in YYYY-MM-DD HH:MM:SS format."));
  }
  if(TimeZoneInfo.Local.IsInvalidTime(local)||TimeZoneInfo.Local.IsAmbiguousTime(local))
   throw new InvalidDataException(T("Choose a time outside the daylight saving change."));
  var when=new DateTimeOffset(local);
  if(when<=DateTimeOffset.Now)throw new InvalidDataException(T("Choose a future time."));
  return when;
 }
 void CalendarEditor(){
  var opened=doc;var service=opened.Playlists.Single(p=>p.Id==playlist);
  var source=AutomationCues(opened,service);
  var panel=new StackPanel{Margin=new Thickness(20,12,20,16)};var w=Dialog("Local calendar",panel,862,650);
  w.MinWidth=Math.Min(680,SystemParameters.WorkArea.Width);
  var colors=source.ToDictionary(r=>CuePointer.From(r.Cue),r=>r.Cue.Color);
  var scheduled=(opened.Calendar??[]).OrderBy(t=>t.When).ToList();
  var list=ProductionField(new ListBox{Height=172},"Scheduled slides");ScheduleList(list);
  var status=ProductionStatus();var header=ProductionStatus();var empty=Note("Add a slide to schedule it for this computer.");
  var names=opened.Playlists.ToDictionary(p=>p.Id,p=>p.Name);
  var time=new TextBox{Text=DateTime.Now.AddMinutes(5).ToString(CalendarFormat,CultureInfo.InvariantCulture)};
  var pick=new ComboBox{ItemsSource=source.Select(row=>row.Label).ToArray(),SelectedIndex=source.Length==0?-1:0};
  var save=Primary(ProductionButton("Save schedule",status,()=>{
   RequireSameAutomationDraft(opened);
   if(scheduled.Any(e=>!(opened.Calendar??[]).Any(x=>x.Id==e.Id)&&e.When<=DateTimeOffset.Now))
    throw new InvalidDataException(T("A new entry is now in the past. Remove it or choose a later time."));
   Rebase(opened with{Calendar=scheduled.ToArray()});w.Close();
  }));save.IsEnabled=false;
  Button remove=null!;
  void redraw(Guid? selected=null){
   scheduled=scheduled.OrderBy(x=>x.When).ToList();
   list.ItemsSource=scheduled.Select(t=>{
    var local=t.When.ToLocalTime();
    return new ScheduleItem(local.ToString("HH:mm:ss",CultureInfo.InvariantCulture),local.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
     t.Name,names.GetValueOrDefault(t.Playlist,T("Missing service")),t.Playlist==service.Id?colors.GetValueOrDefault(t.Cue):null);
   }).ToArray();
   list.SelectedIndex=scheduled.FindIndex(t=>t.Id==selected);
   if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
   empty.Visibility=scheduled.Count==0?Visibility.Visible:Visibility.Collapsed;
   remove.IsEnabled=list.SelectedIndex>=0;
   save.IsEnabled=!scheduled.SequenceEqual((opened.Calendar??[]).OrderBy(x=>x.When));
  }
  var add=ProductionButton("Schedule slide",status,()=>{
   if(pick.SelectedIndex<0)return;
   var row=source[pick.SelectedIndex];var when=CalendarTime(time);var pointer=CuePointer.From(row.Cue);
   if(scheduled.Any(t=>t.When==when&&t.Playlist==service.Id&&t.Cue==pointer))throw new InvalidOperationException(T("This slide is already scheduled at that time."));
   var item=new ScheduledTake(Guid.NewGuid(),row.Label,when,service.Id,pointer);
   scheduled.Add(item);redraw(item.Id);
  });
  remove=ProductionButton("Remove entry",status,()=>{
   int i=list.SelectedIndex;if(i<0)return;
   scheduled.RemoveAt(i);redraw(scheduled.ElementAtOrDefault(Math.Min(i,scheduled.Count-1))?.Id);
  });
  list.SelectionChanged+=(_,_)=>remove.IsEnabled=list.SelectedIndex>=0;
  var disarm=Mini("Disarm",()=>{calendarArmed=false;});
  header.FontSize=17;header.FontWeight=FontWeights.SemiBold;header.Margin=new Thickness(0);
  var top=ProductionLine(header,disarm);top.Margin=new Thickness(0,0,0,12);panel.Children.Add(top);
  var agenda=new StackPanel();
  agenda.Children.Add(ScheduleHeading("Scheduled slides",remove));
  agenda.Children.Add(AutomationList(list,empty));
  panel.Children.Add(OperatorPane(agenda));
  if(source.Length>0){
   var fields=ProductionPair("Slide",OperatorField(pick),"Local time (YYYY-MM-DD HH:MM:SS)",OperatorField(time),252);
   fields.Margin=new Thickness(0,4,0,0);
   var schedule=ProductionLine(fields,add);
   add.Margin=new Thickness(12,30,0,0);add.MinHeight=33;add.VerticalAlignment=VerticalAlignment.Bottom;
   panel.Children.Add(schedule);
  }else panel.Children.Add(Note("This service has no enabled slides."));
  var details=Note("Saving leaves the calendar off. Arm it in Timers for this session. Missed entries are skipped.");
  details.Margin=new Thickness(0,13,0,8);panel.Children.Add(details);
  var notice=AutomationNotice();panel.Children.Add(notice);panel.Children.Add(status);
  panel.Children.Add(AutomationFooter(Mini("Cancel",w.Close),save));
  (bool Armed,bool Active)? last=null;
  void sync(object? _,EventArgs e){
   var next=(calendarArmed,TimedAutomationActive);if(last==next)return;last=next;
   header.Text=T(calendarArmed?"Calendar is armed":"Calendar is off");
   header.Foreground=calendarArmed?Warn:TextMain;disarm.Visibility=calendarArmed?Visibility.Visible:Visibility.Collapsed;
   notice.Visibility=TimedAutomationActive?Visibility.Visible:Visibility.Collapsed;
  }
  redraw();sync(null,EventArgs.Empty);timelineTimer.Tick+=sync;
  try{ShowAutomationDialog(w,"automation-calendar",()=>{
   if(source.Length==0)return;
   int count=scheduled.Count;time.Text="2000-01-01 09:00:00";add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(status.Text.Length>0&&scheduled.Count==count&&!save.IsEnabled,"calendar rejects past entries without enabling Save");
   time.Text=DateTime.Now.AddMinutes(12).ToString(CalendarFormat,CultureInfo.InvariantCulture);
   add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(scheduled.Count==count+1&&save.IsEnabled&&remove.IsEnabled,"adding a future entry selects it without arming the calendar");
   add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(scheduled.Count==count+1&&status.Text.Length>0,"calendar rejects duplicate slide and time");
   SaveWindow("automation-calendar-duplicate.png",w);
   remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(!save.IsEnabled&&scheduled.Count==count,"removing a newly scheduled entry restores the saved calendar");
  });}finally{timelineTimer.Tick-=sync;}
 }
 void ToggleCalendar(){
  if(calendarArmed){calendarArmed=false;return;}
  var now=DateTimeOffset.Now;
  if(!(doc.Calendar??[]).Any(e=>e.When>now)){state.Text=T("Schedule a future slide before arming the calendar.");state.Foreground=Warn;return;}
  if(MessageBox.Show(this,T("Start scheduled slides for this session? This stops the timeline and auto-advance and can change live output."),T("Arm calendar"),MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  var start=DateTimeOffset.Now;
  if(!(doc.Calendar??[]).Any(e=>e.When>start)){state.Text=T("No upcoming slides.");return;}
  mtcChase=false;runner?.Stop();autoFollow.Disarm("Auto-advance stopped (calendar armed)");UpdateAutoFollowLabel();
  completedSchedule.Clear();lastCalendarPoll=start;calendarArmed=true;
 }
 void TickCalendar(){
  if(!calendarArmed)return;var now=DateTimeOffset.Now;var previous=lastCalendarPoll;lastCalendarPoll=now;
  if(now-previous>TimeSpan.FromSeconds(2)||now<previous){calendarArmed=false;state.Text=T("Calendar disarmed after clock jump or sleep.");return;}
  foreach(var entry in (doc.Calendar??[]).Where(x=>x.When>previous&&x.When<=now&&!completedSchedule.Contains(x.Id)).OrderBy(x=>x.When)){
   completedSchedule.Add(entry.Id);
   var p=doc.Playlists.SingleOrDefault(x=>x.Id==entry.Playlist)??throw new InvalidOperationException(T("Missing service"));
   var seq=Rundown.Expand(doc,p);var i=Array.FindIndex(seq,entry.Cue.Matches);
   if(i<0||seq[i].Cue.Disabled)throw new InvalidOperationException(T("Scheduled slide is missing or disabled."));
   playlist=p.Id;engine.LoadDraft(doc,playlist);browsing=false;Refresh();
   if(!engine.Take(i))throw new InvalidOperationException(T("Scheduled slide is missing or disabled."));
  }
 }
}
