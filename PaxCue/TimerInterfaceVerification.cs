#if !MAC
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 void VerifySlideActionsDialog(){
  var draft=doc;var before=engine.State;
  ActionEditor(engine.Sequence[2]);var edit=Opened("Slide actions and notes");edit.UpdateLayout();
  SaveWindow("slide-actions.png",edit);
  var seconds=Named<TextBox>(edit,T("Transition seconds"));seconds.Text="NaN";Press(edit,"Save slide actions");edit.UpdateLayout();
  Must(edit.IsVisible&&seconds.Text=="NaN"&&ReferenceEquals(draft,doc)&&ReferenceEquals(before,engine.State),"non-finite transition escaped the editor");
  SaveWindow("slide-actions-invalid.png",edit);edit.Close();edit.UpdateLayout();Press(edit,"Discard changes");
  Must(!edit.IsVisible&&ReferenceEquals(draft,doc)&&ReferenceEquals(before,engine.State),"discarding a slide edit changed a draft or live state");
 }
 Action<string,Window>? automationFixture;
 string VerifyActiveAutomation(){
  if(!verify)throw new InvalidOperationException("Verification only");
  var initial=doc;var service=playlist;var sample=SampleService();
  try{
   LoadWorkspace(sample,sample.Playlists[0].Id);engine.Take(1);
   var track=new ShowTimeline(Guid.NewGuid(),"Opening sequence",playlist,120,false,[new(Guid.NewGuid(),90,CuePointer.From(engine.Sequence[2]),[],"First verse")]);
   Rebase(doc with{Timelines=[track]});StartTimeline(track);
   var draft=doc;var live=engine.State;
   automationFixture=(name,w)=>{
    if(name!="automation-transport")return;
    Press(w,"Pause");Must(runner!.Phase==RunPhase.Paused,"timeline pause");
    var at=Named<TextBox>(w,T("Position in seconds"));at.Text="NaN";Press(w,"Seek without playing");
    Must(runner.Position<20&&runner.Phase==RunPhase.Paused,"invalid seek moved a timeline");
    at.Text="95";Press(w,"Seek without playing");Must(runner.Position==95&&ReferenceEquals(live,engine.State),"seek fired a skipped marker");
   };
   TimelineEditor();
   Must(ReferenceEquals(live,engine.State)&&ReferenceEquals(draft,doc)&&runner?.Phase==RunPhase.Running,"editing a timeline interrupted playback");
   TimelineTransport();runner!.Stop();
   lastCalendarPoll=DateTimeOffset.Now;calendarArmed=true;
   CalendarEditor();
   Must(calendarArmed&&ReferenceEquals(live,engine.State)&&ReferenceEquals(draft,doc),"opening calendar disarmed it or changed the show");
   calendarArmed=false;
   VerifySlideActionsDialog();
   return "Running timeline edit, pause, seek without taking, armed calendar cancel, invalid slide transition and draft discard verified.";
  }finally{
   automationFixture=null;calendarArmed=false;runner?.Stop();LoadWorkspace(initial,service);engine.Take(0);
  }
 }
 // The window of the local input, where nobody sees it. No input is opened.
 void VerifySoundDelay(){
  const string title="Local audio input";var kept=sessionPrefs;
  try{
   AudioInputPanel();var w=Opened(title);var delay=Named<Slider>(w,T("Sound delay"));
   bool says(string text)=>Within<TextBlock>(w).Any(t=>t.Shown()&&t.Text==text);
   Must(audioInput.Paced,"the local input runs without a clock and a reserve");
   Must(audioInput.Delay==0&&delay.Value==0&&says("0 ms"),"the sound delay begins with "+delay.Value+" ms");
   for(int i=0;i<6;i++)Slider.IncreaseSmall.Execute(null,delay); // An arrow key.
   Must(delay.Value==120&&audioInput.Delay==120&&says("120 ms"),"six steps of the sound delay make "+delay.Value+" ms");
   w.UpdateLayout();SaveWindow("audio-input.png",w);double over=Within<ScrollViewer>(w).First().ScrollableHeight;Must(over==0,"the audio input window is "+over+" too short");
   w.Close();Must(sessionPrefs.SoundDelay==120,"the sound delay is not remembered");
   // The next time PaxCue is opened.
   audioInput.Delay=0;AudioInputPanel();w=Opened(title);Must(Named<Slider>(w,T("Sound delay")).Value==120&&audioInput.Delay==120&&says("120 ms"),"the remembered sound delay is not used");w.Close();
  }finally{sessionPrefs=kept;audioInput.Delay=0;}
 }
 string VerifyCaptureInterface(){
  if(!verify||liveStream!=null||recorder!=null)throw new InvalidOperationException("An idle verification workspace is required.");
  var before=engine.State;var capture=recordingTarget;var grant=cueRecording;var connection=cueStream;
  RecordingSettings();ShowStreamSetup("");CueCapturePanel();VerifySoundDelay();
  Must(recorder==null&&liveStream==null&&ReferenceEquals(before,engine.State)&&capture==recordingTarget&&grant==cueRecording&&connection==cueStream,"setup changed live state or capture approval");
  return "Stage privacy, URL validation, no publication, unchanged grants, recording destination and sound delay verified.";
 }
 async Task<string> VerifyTimerInterface(){
  if(!verify)throw new InvalidOperationException("An isolated timer workspace is required.");
  var old=doc;var selected=playlist;
  var a=new NamedTimer(Guid.NewGuid(),"Opening",NamedTimerMode.Countdown,270,WarnSeconds:30);
  var b=new NamedTimer(Guid.NewGuid(),"Message",NamedTimerMode.CountUp);
  var sample=SampleService() with{NamedTimers=[a,b]};
  LoadWorkspace(sample,sample.Playlists[0].Id);engine.Take(3);
  var w=TimerEditor();
  void show(Window window){window.Opacity=0;window.ShowActivated=false;window.ShowInTaskbar=false;window.Show();window.UpdateLayout();}
  void click(string name){w.UpdateLayout();Must(Named<Button>(w,name).Shown(),"hidden timer command "+name);Press(w,name);w.UpdateLayout();}
  TimerRuntime? runtime()=>engine.State.NamedTimerStates?.SingleOrDefault(x=>x.Id==a.Id);
  try{
   show(w);
   var list=Named<ListBox>(w,"Named timers");var first=list.Items[0];
   var name=Named<TextBox>(w,"Timer name");var seconds=Named<TextBox>(w,"Length in seconds");
   var time=Named<TextBox>(w,"Target time");var mode=Named<ComboBox>(w,"Timer mode");
   Must(!time.Shown()&&seconds.Shown()&&name.Text==a.Name,"countdown field state");
   var cell=timerCells.Single(t=>t.Id==a.Id);
   Must(cell.ActiveCommands.All(c=>!c.IsEnabled)&&cell.ActionLabel==T("Start"),"inactive controls before timer start");
   click("Start");var running=engine.State;
   Must(cell.ActiveCommands.All(c=>c.IsEnabled)&&cell.ActionLabel==T("Pause"),"active control state");
   Must(runtime() is {Running:true}&&Named<Button>(w,"Pause").Shown()&&!Named<Button>(w,"Resume").Shown(),"timer start");
   SaveWindow("timer-running.png",w);
   seconds.Text="invalid";click("Save timer");list.SelectedIndex=1;w.UpdateLayout();
   Must(seconds.Text=="invalid"&&list.SelectedIndex==0&&TimerDefinitions[0]==a&&ReferenceEquals(engine.State,running),"invalid change was lost, saved, or sent live");
   w.Close();w.UpdateLayout();Must(w.IsVisible&&Named<Button>(w,"Keep editing").Shown(),"closing a modified timer discarded the draft");
   Press(w,"Keep editing");Must(seconds.Text=="invalid","returning to the timer discarded the pending field");
   click("Pause");Must(cell.ActionLabel==T("Resume")&&runtime() is {Running:false},"pause during invalid input");
   await Task.Delay(610);
   Must(ReferenceEquals(first,list.Items[0])&&seconds.Text=="invalid","a clock tick rebuilt the list or lost the edit");
   click("Resume");seconds.Text="65";click("Save timer");
   Must(TimerDefinitions[0].Seconds==65&&TimerDefinitions[1]==b&&runtime() is {InitialSeconds:270,Running:true},"editing a running timer reset playback or reordered presets");
   click("Stop");click("Start");Must(runtime() is {InitialSeconds:65,Running:true},"new duration on next start");click("Stop");
   list.SelectedIndex=1;w.UpdateLayout();Must(!seconds.Shown()&&!time.Shown(),"count up shows irrelevant controls");
   mode.SelectedIndex=2;time.Text="26:10";click("Save timer");
   Must(TimerDefinitions[1]==b&&time.Shown()&&!seconds.Shown(),"invalid target accepted");
   SaveWindow("timer-correction.png",w);
   time.Text="9:05";click("Save timer");Must(TimerDefinitions[1] is {Mode:NamedTimerMode.UntilLocalTime,TargetTime:"09:05"},"target normalization");
   click("New timer");Must(TimerDefinitions.Length==2&&list.SelectedIndex==-1,"new preset created before save");
   name.Text="Offering";seconds.Text="80";click("Save timer");Must(TimerDefinitions.Length==3&&list.SelectedIndex==2,"new timer save");
   click("Remove");Must(TimerDefinitions.Length==2&&list.SelectedIndex==0,"remove and return to first timer");
   w.Close();
   var prompt=MakePrompt("Paste chart","",true,"Add chart","Place chords above the words or inside [brackets].");
   show(prompt.Window);
   try{
    prompt.Field.Text="First line";
    var enter=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(prompt.Field)!,0,Key.Enter){RoutedEvent=UIElement.PreviewKeyDownEvent};
    prompt.Field.RaiseEvent(enter);
    Must(prompt.Window.IsVisible&&prompt.Result()==null,"a first Enter committed the multiline draft");
    Must(SubmitPrompt(true,Key.Enter,ModifierKeys.Control)&&!SubmitPrompt(true,Key.Enter,ModifierKeys.None)&&SubmitPrompt(false,Key.Enter,ModifierKeys.None),"text prompt keyboard semantics");
    prompt.Field.Text="First line\nSecond line";Press(prompt.Window,"Add chart");Must(prompt.Result()==prompt.Field.Text,"multi-line import lost a line");
   }finally{if(prompt.Window.IsVisible)prompt.Window.Close();}
   var confirm=MessageBox.Make(this,"Check the destination before continuing.","Recording",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.None);
   show(confirm.Sheet);
   try{Must(Within<Button>(confirm.Sheet).Single(button=>button.IsDefault).Content.Equals(T("No")),"implicit destructive default");}
   finally{confirm.Sheet.Close();}
   Must(confirm.Answer()==MessageBoxResult.No,"closed confirmation");
   return "Timer mode, validation, selection, ticking, live pause and draft isolation, multiline input and safe confirmation defaults verified.";
  }finally{
   if(w.IsVisible)w.Close();engine.Execute(new CueAction(ActionKind.StopAllTimers));LoadWorkspace(old,selected);engine.Take(0);
  }
 }
}
#endif
