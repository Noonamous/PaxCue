#if !MAC
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;

// What the desk says about the sound of each destination and of the recording, and recordings that a slide starts with the local input.
// Senders and input are made up, the recordings are small real ones. Nothing of it can be heard.
public partial class MainWindow{
 async Task VerifyCaptureSound(){
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Capture sound check failed. "+what);}
  const string advice="Check the mixing desk, the cable and the chosen input.";
  var (gain,muted)=(audioInput.Gain,audioInput.Muted);var (volume,mute)=(media.Volume,media.Muted);
  var tape=new TapeDesk(this);var at=tape.At;var (alpha,beta)=(at.Alpha,at.Beta);string both=T("Streaming")+" 2/2";
  static string missing(SoundLevel level)=>string.Format(T("No sound for {0}"),Lasting(level.Quiet));
  static Point[] buttons(Window of)=>[..Within<Button>(of).Where(b=>b.Shown()).Select(b=>b.TransformToAncestor(of).Transform(new Point()))];
  static void click(MenuItem item)=>item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));
  MenuItem? entry(string name)=>tape.Menu().SingleOrDefault(item=>Equals(item.Header,T(name)));
  void slide(ActionKind kind)=>engine.Execute(new CueAction(kind));
  void allow()=>cueRecording=new(tape.Folder,false,at.Run.Target,true,audioInput.Generation);
  try{
   // PaxCue's own sound alone. A mute in PaxCue is said at once, a silence only while a song plays. Which songs count is tried with the playback.
   var own=new SoundLevel(input:false);media.SetVolume(.5,false);check(!SoundExpected(own)&&SoundSays(own)==null,"PaxCue plays nothing");
   media.SetVolume(.5,true);check(SoundSays(own) is {Missing:false} off&&off.Word==T("PaxCue muted"),"PaxCue is muted");media.SetVolume(0,false);check(SoundSays(own) is {Missing:false},"PaxCue's volume is at 0");
   media.SetVolume(.5,false);SoundLevelChecks.Skip(own,20);check(SoundSays(own) is {Missing:true} gone&&gone.Advice==T("PaxCue is playing. Check its volume here and in Windows."),"a song that does not arrive");
   media.SetVolume(volume,mute);

   audioInput.Gain=.5;audioInput.Muted=false;await Task.Delay(120);var play=audioInput.StartMadeUp();audioInputArmed=true;int frames=at.Settings.PcmBytes/4;
   // So many pictures, each with its own block of sound. A height of 0 is none.
   void hand(int pictures,int height){for(;pictures>0;pictures--){play(SoundLevelChecks.Square(frames,height,height));at.Pictures(1);}}

   // The picture that opens a connection is not measured. Then each destination counts for itself, after the gain.
   await at.Start(at.Run with{Input=true,InputGeneration=audioInput.Generation},alpha,beta);check(!SoundLevels.Any(),"the picture that opens a connection was measured");
   await at.Answered(alpha,beta);var (a,b)=(at.Route("Alpha").Level!,at.Route("Beta").Level!);check(a is {Input:true,Heard:false}&&b!=null&&!ReferenceEquals(a,b)&&a.Quiet==TimeSpan.Zero,"each has its own level, from its own start");
   hand(16,6000);check(a.Heard&&b.Heard&&Math.Abs(a.Level-SoundLevelChecks.Bar(3000))<.001&&BitConverter.ToInt16(at.Of(alpha).Sent[^1].Audio,0)==3000,"the level is not that of what was sent: "+a.Level);
   // The bars, with words for a screen reader.
   streamWindow?.Close();ShowStreamDestinations();var w=streamWindow!;w.UpdateLayout();
   check(Within<LevelBar>(w).Count(bar=>bar.Shown())==2&&new[]{"Alpha, ","Beta, "}.All(who=>Within<TextBlock>(w).Any(t=>AutomationProperties.GetName(t)==who+T("Sound coming in"))),"the levels in the destinations window");SaveWindow("capture-sound.png",w);
   ShowHealth();healthWindow!.UpdateLayout();
   check(Within<LevelBar>(healthWindow).Single().Shown()&&Within<TextBlock>(healthWindow).Any(t=>AutomationProperties.GetHelpText(t)==T("Sound coming in")),"the level in the status window");SaveWindow("capture-sound-status.png",healthWindow);healthWindow.Close();

   // Nothing for three minutes. It is said at every place, at the bottom only once, and no button moves.
   var before=buttons(w);foreach(var level in new[]{a,b})SoundLevelChecks.Skip(level,178);hand(15,0);check(tape.Label()==both&&a is {Still:true,Silent:false},"it is said too early once the input was heard: "+CaptureLabel());
   hand(15,0);string said=both+"  "+string.Format(T("No sound for {0}"),"3:00");check(tape.Label()==said&&captureToolbarLabel==said+"    "+T(advice),"the Capture button: "+captureToolbarLabel);
   state.Text="";WatchSound();check(state.Text==T("No sound")+". "+T(advice)&&ReferenceEquals(state.Foreground,Warn),"the line at the bottom: "+state.Text);state.Text="";WatchSound();check(state.Text=="","it is said again and again");
   check(HealthRows().Single(r=>r.Name==SoundRowName) is var row&&row.Ink==Warn&&row.Value==missing(a)&&row.Detail.StartsWith(T(advice),StringComparison.Ordinal)&&ReferenceEquals(row.Sound,a),"the status window: "+row.Value+", "+row.Detail);
   check(tape.Menu()[0] is {Header:TextBlock words}&&words.Text==T("No sound")+". "+T(advice),"the menu");
   await at.Until(()=>Within<TextBlock>(w).Count(t=>t.Text==missing(a)+". "+T(advice))==2,"the words in the destinations window");w.UpdateLayout();
   check(buttons(w).SequenceEqual(before)&&Within<ScrollViewer>(w).First().ScrollableHeight==0,"something moved under the pointer");
   state.Text="";hand(5,6000);check(!a.Silent&&tape.Label()==both,"sound is back: "+CaptureLabel());WatchSound();check(state.Text==T("Sound is back."),"what is said when the sound is back: "+state.Text);

   // Muted on purpose, by the operator and by a slide. Nothing is said at the bottom. The menu can only give back what a slide has taken.
   foreach(var level in new[]{a,b})SoundLevelChecks.Skip(level,180);WatchSound();state.Text="";audioInput.Muted=true;hand(1,6000);WatchSound();
   check(state.Text==""&&a.Quiet==TimeSpan.Zero&&tape.Label()==both+"  "+T("Input muted")&&captureToolbarLabel!.EndsWith("    "+T("Input muted by operator"),StringComparison.Ordinal),"muted by the operator: "+captureToolbarLabel+", "+state.Text);
   check(entry("Turn audio input sound on")==null,"the menu takes the operator's mute away");audioInput.Muted=false;audioInput.SetSlideMute(true);hand(1,6000);
   check(tape.Label()==both+"  "+T("Input muted")&&captureToolbarLabel!.EndsWith("    "+T("Muted by slide"),StringComparison.Ordinal),"muted by a slide: "+captureToolbarLabel);
   click(entry("Turn audio input sound on")!);check(!audioInput.Muted,"the menu gives back what a slide has muted");await Task.Delay(150);

   // One destination is stopped and started again. The other one has heard the input, so a prayer at that moment is no fault.
   EndRoute(at.Route("Alpha"));await at.Until(()=>!at.Route("Alpha").Ending,"the end of Alpha");check(at.Route("Alpha").Level==null,"an ended destination has a level");
   StartDestination(alpha,at.Route("Alpha"));await at.Until(()=>at.Route("Alpha").Sender!=null,"a start again");await at.Answered(alpha);var again=at.Route("Alpha").Level!;
   check(!ReferenceEquals(again,a)&&!again.Heard&&again.Quiet==TimeSpan.Zero,"a destination that starts again counts anew");SoundLevelChecks.Skip(again,100);check(again is {Still:true,Silent:false},"what the other destination has heard is forgotten");
   EndStreaming();await at.Until(()=>!streamEnding,"the end of both");

   // A busy desk is late and owes several pictures at once. The reserve stays behind all of that, so nothing is missing at a start or after a mute, in a destination and below in a recording.
   const int reserve=4*1920;play=audioInput.StartMadeUp(paced:true);void fill(){for(int i=0;i<45;i++)play(new byte[3840]);}
   await at.Start(at.Run with{Input=true,InputGeneration=audioInput.Generation},alpha);await at.Answered(alpha);var late=at.Route("Alpha");fill();for(int i=0;i<4;i++)at.Clock.Picture(at.Settings.Fps);at.Clock.Picture(2*at.Settings.Fps);StreamTick(); // And half a picture.
   check(late is {Input:{Underrun:0} left,Sender.Frames:4}&&Math.Abs(left.Buffered-reserve-at.Settings.PcmBytes/2)<400,"three pictures at once take the reserve of a destination: "+late.Sender?.Frames+" pictures, "+late.Input?.Underrun+" missing, "+late.Input?.Buffered+" left");
   EndStreaming();await at.Until(()=>!streamEnding,"its end");

   // A stream without sound has nothing to say. It goes on beside the recordings.
   await at.Start(at.Run,beta);await at.Answered(beta);at.Pictures(3);check(!SoundLevels.Any()&&tape.Label()==T("Streaming"),"a stream without sound: "+CaptureLabel());
   await tape.Begin(tape.NewPath(),true);audioInput.Muted=true;audioInput.Muted=false;fill();RecordPictures(2); // All in one go, so that no tick of the desk comes between.
   check(recordingInputFeed is {Underrun:0,Buffered:>=reserve},"two pictures at once take the reserve of a recording: "+recordingInputFeed?.Underrun+" missing, "+recordingInputFeed?.Buffered+" left");
   await tape.Pictures(recorder!,1);check(await tape.Stopped("a normal stop"),"its end: "+state.Text);tape.Menu();play=audioInput.StartMadeUp();
   // A recording with sound, in two files, and nothing arrives. Only it lacks its sound, so that stands beside its word.
   var one=await tape.Running(sound:true);var taped=recordingLevel!;check(taped is {Input:true,Heard:false},"the recording is not measured");SoundLevelChecks.Skip(taped,20);
   check(tape.Label()==T("Streaming")+"  "+T("Recording")+"  "+T("No sound")&&captureToolbarLabel!.Contains("    0:0",StringComparison.Ordinal)&&captureToolbarLabel.EndsWith("    "+T("Recording")+": "+missing(taped)+". "+T(advice),StringComparison.Ordinal),"the recording: "+captureToolbarLabel);
   click(entry("Continue in a new file")!);await tape.Until(()=>!ReferenceEquals(recorder,one),"a new file");check(ReferenceEquals(recordingLevel,taped)&&taped.Silent,"a new file counts anew");await tape.Pictures(recorder!,1);
   check(await tape.Stopped("a normal stop")&&recordingLevel==null&&state.Text.EndsWith("    "+T(NothingHeard),StringComparison.Ordinal),"the end: "+state.Text);
   check(tape.Label()==T("Streaming")+"  "+T("Check recording")&&tape.Row().Detail.EndsWith(": "+T(NothingHeard),StringComparison.Ordinal),"what stays after it: "+CaptureLabel()+", "+tape.Row().Detail);
   tape.Menu();check(tape.Label()==T("Streaming"),"after the menu was opened: "+CaptureLabel());
   // PaxCue's own sound was there all the time, and the input never. The button does not say so, the end does.
   await tape.Running(sound:true);var music=SoundLevelChecks.Square(48_000,3000,3000);var mixed=recordingLevel=new(input:true);for(int i=0;i<21;i++)mixed.Add(music,music);
   check(!mixed.Silent&&await tape.Stopped("a normal stop")&&state.Text.EndsWith("    "+T(NoInputSound),StringComparison.Ordinal),"an input that was never heard: "+state.Text);tape.Menu();

   // A recording that a slide starts, with the local input. The permission is for this input alone, and it is looked at twice.
   allow();slide(ActionKind.StartRecording);await tape.Until(()=>recorder is {Frames:>1},"a slide starts a recording");string path=recordingPath!;
   check(recordingInputFeed!=null&&recordingLevel is {Input:true},"a slide's recording without the input");check(await tape.Stopped("its stop")&&LongRecordingChecks.Tracks(path).Any(t=>t.Kind=="soun"),"a slide's recording has no sound");
   pendingRecording=0;audioInput.StartMadeUp();slide(ActionKind.StartRecording);
   check(pendingRecording==0&&recorder==null&&tape.Label()==T("Streaming")+"  "+T("Recording did not start"),"an old permission reached another input: "+CaptureLabel());
   allow();slide(ActionKind.StartRecording);check(pendingRecording>0,"a start that waits");audioInput.StartMadeUp();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
   check(recorder==null&&!recordingOpening,"the input changed between the slide and the start");
   allow();StopAudioInput();check(cueRecording==null,"the end of the input leaves a permission for it");
  }finally{
   healthWindow?.Close();if(recorder!=null)StopRecording();await recordingFinalize;StopAudioInput();(audioInput.Gain,audioInput.Muted)=(gain,muted);media.SetVolume(volume,mute);soundMissed=null;await tape.Close();
  }
 }
}
#endif
