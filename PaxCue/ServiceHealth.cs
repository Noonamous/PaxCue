using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

// One set of controls for the lifetime of the window. The timer updates values in place so it
// never steals focus, scroll position or a screen reader's place while a service is running.
public partial class MainWindow{
 readonly Queue<double> lagSamples=new();
 long lastHealthTick;
 double worstLag;
 int decoderErrors;
 string lastDecoderError="";
 Window? healthWindow;
 void SampleHealth(){
  long now=Stopwatch.GetTimestamp();
  if(lastHealthTick!=0){
   double late=Math.Max(0,(now-lastHealthTick)*1000d/Stopwatch.Frequency-timer.Interval.TotalMilliseconds);
   if(lagSamples.Count==120)lagSamples.Dequeue();
   lagSamples.Enqueue(late);worstLag=Math.Max(worstLag,late);
  }
  lastHealthTick=now;UpdateLiveTimers();
 }
 sealed record HealthItem(string Name,string Value,string Detail,Brush Ink,SoundLevel? Sound=null);
 HealthItem[] HealthRows(){
  var samples=lagSamples.ToArray();Array.Sort(samples);
  double p95=samples.Length==0?0:samples[(int)Math.Ceiling(samples.Length*.95)-1];
  int audience=outputs.Values.Count(o=>!o.IsStage&&!o.Off);
  int stage=outputs.Values.Count(o=>o.IsStage&&!o.Off);
  int off=outputs.Count-audience-stage;
  int due=recorder==null?0:Math.Max(0,(int)(captureClock.Elapsed.TotalSeconds*captureFps)-recorder.Frames);
  // For several destinations: the one that is furthest behind.
  var stream=streamRoutes.Where(r=>r.Live).Select(r=>r.Sender!).MaxBy(s=>s.Frames-s.EncodedFrames);
  int queued=stream==null?0:Math.Max(0,stream.Frames-stream.EncodedFrames);
  int fps=activeStreamSettings?.Fps??30;
  long missing=programAudio.UnderrunBytes+(recordingInputFeed?.Underrun??0)+streamRoutes.Sum(r=>(r.App?.Underrun??0)+(r.Input?.Underrun??0));
  long dropped=programAudio.DroppedBytes+(recordingInputFeed?.Dropped??0)+streamRoutes.Sum(r=>(r.App?.Dropped??0)+(r.Input?.Dropped??0));
  bool hasAudio=recordingWithAudio||streamWithAudio||streamRoutes.Any(r=>r.Input!=null);
  bool permitRec=cueRecording!=null,permitStream=cueStream!=null;
  bool stageAllowed=cueRecording?.Target.Stage==true||cueStream?.Target.Stage==true;
  string type(bool isStage)=>T(isStage?"Private stage":"Audience");
  string phase(bool starting,bool ending)=>T(starting?"Starting":ending?"Finishing":"Off");
  return [
   new("Outputs",engine.State.AudienceBlack?T("Audience blackout"):outputs.Count==0?T("No outputs open"):$"{T("Audience")} {audience}    {T("Stage")} {stage}",
    $"{T("Physical")} {physicalRoutes.Count}    {T("Windowed")} {outputs.Count-physicalRoutes.Count}    {T("Picture off")} {off}",
    audience==0||engine.State.AudienceBlack||off>0?Warn:Good),
   new("Draft",recoveryFailed?T("Recovery write failed"):documentDirty?T("Unsaved changes"):T("Saved"),
    T(recoveryFailed?"Save a separate copy now.":recovery==null?"Recovery inactive":recoveryWork!=null?"Writing recovery copy…":
     recoveryDirty?"Recovery copy pending":documentDirty?"Recovery copy current":"No unsaved workspace changes"),
    recoveryFailed?Bad:documentDirty?Warn:Good),
#if !MAC
   RecordingInterrupted?new HealthItem("Recording",FaultLabel(recordingWatch?.Receipt??lastRecording),
    T("Stopped early. Check the saved recording."),Bad):
#endif
   recorder==null&&!recordingOpening&&!recordingEnding&&RecordingNote is {} note?NoteRow("Recording",note):
   new("Recording",recorder==null?phase(recordingOpening,recordingEnding):$"{type(recordSurface?.IsStage==true)}    {Clock(RecordingTime.TotalSeconds)}",
    recorder==null?$"{captureHeight}p    {captureFps} fps    {recordingTarget.Name}":$"{recorder.Frames:N0} {T("frames")}    {due} {T("behind")}{RecordingFree()}{RecordingRemarks()}",
    recorder==null?TextMuted:due>2||RecordingEndsSoon()!=null||recordingNotes.Count>0?Warn:Good),
#if !MAC
   streamRoutes.Where(r=>r.Failed).MaxBy(r=>r.Interrupted) is {} failed?new HealthItem("Stream",(failed.Interrupted?FaultLabel(failed.Watch?.Receipt??failed.Last):T("Not connected"))+StreamShare(),
    StreamWarning()+(StreamSending&&streamSurface?.IsStage==true?"    "+T("Includes private stage output"):""),Bad):
#endif
   stream==null&&!streamOpening&&!streamEnding&&streamNote is {} asked?NoteRow("Stream",asked):
   new("Stream",stream==null?phase(streamOpening,streamEnding):$"{type(streamSurface?.IsStage==true)}    {fps} fps{StreamShare()}",
#if !MAC
    LiveControlStatus()??
#endif
    (stream==null?streamRoutes.Any(r=>r.Sender!=null)?T("Connecting / waiting for encoder progress"):ndi==null?T("No encoder running"):ndiStatus:$"{stream.EncodedFrames:N0} {T("encoded")}    {queued} {T("queued")}"),
    stream==null?TextMuted:queued>fps*2?Warn:Good),
   new("Media decoders",$"{media.VideoCount} {T("video")}    {(media.AudioReady?1:0)} {T("audio")}    {media.EffectCount} {T("effects")}",
    decoderErrors==0?T("No decoder errors"):$"{decoderErrors}    {lastDecoderError}",decoderErrors==0?Good:Bad),
   SoundRow(hasAudio,missing,dropped),
   new("Interface delay",samples.Length==0?T("Measuring…"):$"{p95:0} ms P95    {worstLag:0} ms {T("peak")}",
    T("Recent delay and peak since reset"),p95>=300?Bad:p95>=100?Warn:TextMain),
   new("Cue permissions",!permitRec&&!permitStream?T("Disarmed"):permitRec&&permitStream?T("REC + STREAM"):T(permitRec?"Recording":"Stream"),
    T(stageAllowed?"Includes private stage output":permitRec||permitStream?"Cues can start capture":"Cues cannot start capture"),
    stageAllowed?Warn:permitRec||permitStream?Ui.Sky:TextMuted),
   ComputerRow()
  ];
 }
 void ShowHealth(){
  if(healthWindow!=null){healthWindow.Activate();return;}
  var panel=new DockPanel{Background=Ui.Ground};
  var w=Dialog("Performance and health",panel,Math.Min(828,SystemParameters.WorkArea.Width),680);healthWindow=w;
  var head=new DockPanel{Margin=new Thickness(18,14,18,14)};
  var memory=Ui.Words("",12,TextMuted);memory.ToolTip=T("Memory in use");DockPanel.SetDock(memory,Dock.Right);head.Children.Add(memory);
  var title=Ui.Words("",18,TextMain,true);LiveRegions.Region(title);head.Children.Add(title);
  DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
  var controls=new WrapPanel{Margin=new Thickness(18,12,12,12)};
  DockPanel.SetDock(controls,Dock.Bottom);panel.Children.Add(controls);
  var caption=new TextBlock{Text=T("Local readings only. Check the projector and stream receiver separately."),Foreground=TextMuted,
   TextWrapping=TextWrapping.Wrap,Margin=new Thickness(18,10,18,0)};
  DockPanel.SetDock(caption,Dock.Bottom);panel.Children.Add(caption);
  var grid=new Grid{Margin=new Thickness(18,0,18,0)};panel.Children.Add(grid);
  grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.2,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.85,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new(){Width=new GridLength(2.5,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var cells=new List<(TextBlock Value,TextBlock Detail,TextBlock Alert)>();
  var bar=new LevelBar();var initial=HealthRows();
  for(int i=0;i<initial.Length;i++){
   grid.RowDefinitions.Add(new(){Height=GridLength.Auto,MinHeight=44});
   var rule=new Border{Background=Ui.Line,Height=1,VerticalAlignment=VerticalAlignment.Top};
   Grid.SetRow(rule,i);Grid.SetColumnSpan(rule,4);grid.Children.Add(rule);
   TextBlock cell(int column,string text,int size,Brush ink,bool strong=false){
    var line=Ui.Words(text,size,ink,strong);
    line.TextWrapping=TextWrapping.Wrap;line.Margin=new Thickness(0,6,column==3?0:12,6);
    Grid.SetColumn(line,column);Grid.SetRow(line,i);grid.Children.Add(line);return line;
   }
   cell(0,initial[i].Name,12,TextMain,true);
   var value=cell(1,"",13,TextMain,true);var detail=cell(2,"",12,TextMuted);
   var alert=cell(3,"",12,TextMuted,true);alert.MinWidth=54;alert.TextAlignment=TextAlignment.Right;
   cells.Add((value,detail,alert));
   // The level has its own place under the words, so nothing moves when it comes or goes.
   if(initial[i].Name==SoundRowName){value.Margin=new Thickness(0,6,12,14);bar.VerticalAlignment=VerticalAlignment.Bottom;bar.Margin=new Thickness(0,0,12,5);Grid.SetColumn(bar,1);Grid.SetRow(bar,i);grid.Children.Add(bar);}
  }
  void draw(HealthItem[] rows){
   for(int i=0;i<rows.Length;i++){
    var item=rows[i];var (value,detail,alert)=cells[i];
    // Before the way out for words that have not changed.
    if(item.Name==SoundRowName){bar.Show(item.Sound);AutomationProperties.SetHelpText(value,item.Sound is {} heard?SoundWord(heard):"");}
    string level=item.Ink==Bad?T("Error"):item.Ink==Warn?T("Check"):"";
    if(value.Text==item.Value&&detail.Text==item.Detail&&alert.Text==level&&value.Foreground==item.Ink)continue;
    value.Text=item.Value;detail.Text=item.Detail;alert.Text=level;
    value.Foreground=item.Ink;alert.Foreground=item.Ink;
    AutomationProperties.SetName(value,string.Join(", ",new[]{T(item.Name),level,item.Value,item.Detail}.Where(t=>t!="")));
    AutomationProperties.SetItemStatus(value,level);
   }
   int issues=rows.Count(r=>r.Ink==Bad||r.Ink==Warn);
   title.Text=issues==0?T("No local alerts"):$"{T("Review these items")} ({issues})";
   title.Foreground=rows.Any(r=>r.Ink==Bad)?Bad:issues>0?Warn:Good;
   using var process=Process.GetCurrentProcess();memory.Text=$"{process.WorkingSet64/1048576d:0} MB";
  }
  void action(string text,Action open)=>controls.Children.Add(Mini(text,()=>{w.Close();open();}));
  action("Preflight check…",Preflight);action("Outputs",ShowOutputDashboard);
  action("Cue permissions",CueCapturePanel);action("Local audio input…",AudioInputPanel);
  if(recovery!=null)action("Review recovery drafts",RestoreRecovery);
  controls.Children.Add(Mini("Reset readings",()=>{lagSamples.Clear();lastHealthTick=0;worstLag=0;decoderErrors=0;lastDecoderError="";draw(HealthRows());},"Clear interface delay and decoder error history"));
  controls.Children.Add(Mini("Close",w.Close));
  var poll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};poll.Tick+=(_,_)=>draw(HealthRows());
  w.Closed+=(_,_)=>{poll.Stop();healthWindow=null;};
  draw(initial);if(verify){w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;}w.Show();poll.Start();
 }
}
