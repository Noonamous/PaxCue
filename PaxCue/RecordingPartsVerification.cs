#if !MAC
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

// One recording in several files, tried on the desk itself with the real helper: by itself, by command and from a slide, and when something goes wrong meanwhile. See RecordingParts.
public partial class MainWindow{
 async Task<string> VerifyRecordingParts(){
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Recording files check failed. "+what);}
  var tape=new TapeDesk(this);var at=tape.At;var (gain,muted)=(audioInput.Gain,audioInput.Muted);const string runs="Recording + streaming";
  MenuItem? newFile()=>tape.Menu().SingleOrDefault(item=>Equals(item.Header,T("Continue in a new file")));
  static void click(MenuItem item)=>item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));
  static string file(string first,int number)=>Path.GetFileNameWithoutExtension(first)+" ("+number+").mp4";
  async Task<IProgramRecorder> next(IProgramRecorder before){await tape.Until(()=>recorder==null||!ReferenceEquals(recorder,before),"a new file");check(recorder!=null,"it goes on: "+state.Text);return recorder!;}
  static bool refuses(string path)=>throw new IOException("Synthetic refusal.");
  try{
   cueRecording=new(tape.Folder,false,at.Run.Target);await at.Start(at.Run,at.Beta);await at.Answered(at.Beta);at.Pictures(2);

   // By itself, with sound. A file takes 48 pictures here, and the next one is opened when 40 are left, so its helper has nine seconds to start. In the end every picture that was due is in one of the files,
   // the sound goes on through all of them, and the guard of each file counts from where the one before ended, so a change of files gives nobody more time.
   (longestRecording,nextFileAhead)=(12,10);audioInput.Gain=1;audioInput.Muted=false;await Task.Delay(120);var play=audioInput.StartMadeUp();audioInputArmed=true;
   var parts=new List<IProgramRecorder>{await tape.Running(sound:true)};string first=recordingPath!;long began=recordingWatch!.Started,starts=began,given=0;var feed=recordingInputFeed!;var key=recordingKey;
   void hears(){
    check(recorder!=null,"it goes on: "+state.Text);
    if(!ReferenceEquals(recorder,parts[^1])){starts+=(long)((Int128)parts[^1].Frames*Stopwatch.Frequency/captureFps);parts.Add(recorder!);check(recordingWatch!.Started==starts,"the clock of file "+parts.Count+": "+(recordingWatch.Started-starts));}
    long heard=given-feed.Buffered+feed.Underrun;check(ReferenceEquals(recordingInputFeed,feed)&&feed.Dropped==0&&heard==parts.Sum(p=>p.Frames)*48_000L,"sound for "+heard/48_000d+" pictures, not "+parts.Sum(p=>p.Frames));
    while(feed.Buffered<150_000){var block=SoundLevelChecks.Square(2400,6000,6000);play(block);given+=block.Length;}
   }
   hears();var stop=tape.Menu()[0];
   foreach(int number in new[]{2,3})await tape.Until(()=>{hears();return parts.Count==number&&recorder!.Frames>0;},"file "+number);
   check(recordingFiles.Count==3&&recordingPath==Path.Combine(tape.Folder,file(first,3))&&ReferenceEquals(recordingKey,key),"the third file: "+recordingPath);
   await tape.Until(()=>{hears();return state.Text==string.Format(T("{0} is saved. The recording goes on in {1}."),file(first,2),file(first,3))&&tape.About==parts[^1].Working;},"what is said about a new file, and a question about it");
   check(tape.Label().StartsWith(T(runs)+"  0:",StringComparison.Ordinal)&&tape.Label().Split("  ").Length==2&&recordingNotes.Count==0&&tape.Row().Ink!=Warn,"a new file is no end: "+CaptureLabel()+", "+tape.Row().Detail);
   // The time goes on through all files, wherever it is shown.
   static int seconds(string text)=>System.Text.RegularExpressions.Regex.Match(text,@"(?:(\d+):)?(\d+):(\d\d)(?!.*:)") is {Success:true} t?(t.Groups[1].Success?int.Parse(t.Groups[1].Value)*3600:0)+int.Parse(t.Groups[2].Value)*60+int.Parse(t.Groups[3].Value):-1;
   foreach(var (where,text) in new[]{("the Capture button",tape.Label()),("the status window",tape.Row().Value),("the show API",$"{ApiRead(["capture","status"],new Dictionary<string,string>())?.Body}")})
    check(seconds(text)>=(parts[0].Frames+parts[1].Frames)/4&&seconds(text)<120,"the time at "+where+" after "+(parts[0].Frames+parts[1].Frames)/4+" s in two files: "+text);
   click(stop);check(recorder==null,"a menu that was opened in the first file stops the recording");var end=lastRecordStop!.Value;check(await tape.Over("a normal stop")&&!RecordingInterrupted,"three files: "+state.Text);
   check(end.End==CaptureEnd.Complete&&parts.Sum(p=>p.Frames)==CaptureStop.DueAt(began,end.At,Stopwatch.Frequency,captureFps),"of "+CaptureStop.DueAt(began,end.At,Stopwatch.Frequency,captureFps)+" pictures there are "+string.Join(" + ",parts.Select(p=>p.Frames)));
   check(state.Text.StartsWith(T("Recording saved")+": "+first+"    "+string.Format(T("{0} files"),3),StringComparison.Ordinal),"what is said about three files: "+state.Text);tape.Files(first,true,parts.ToArray());
   int all=parts.Sum(p=>p.Frames);StopAudioInput();(longestRecording,nextFileAhead)=(EncoderReady.LongestSeconds,60);

   // Black is asked for again and again meanwhile. The change waits until the old file has taken it: a file that ends before that would be called lost.
   var one=await tape.Running();first=recordingPath!;engine.Blackout();click(newFile()!);check(nextFile!=null&&newFile()==null,"a second one is offered while the next file is being opened");
   await tape.Until(()=>{engine.Blackout();engine.Blackout();return !ReferenceEquals(recorder,one);},"a new file while black is asked for");
   var two=recorder!;check(two!=null&&engine.State.AudienceBlack,"it goes on under black: "+state.Text);await tape.Pictures(two!,1);
   check(recordingWatch is {Lost:false} watch&&watch.Receipt is {Intent:CaptureIntent.AudienceBlack} said&&said.AcceptedSequence==said.Command.Sequence,"the new file has taken black");
   engine.Blackout();check(await tape.Stopped("a stop after black")&&!RecordingInterrupted&&recordingNotes.Count==0,"a change of files under black: "+state.Text);tape.Files(first,false,one,two!);

   // By command, as often as wanted. A menu of the recording before does not reach the next one.
   one=await tape.Running();first=recordingPath!;var menu=newFile()!;click(menu);two=await next(one);await tape.Pictures(two,1);click(menu);var three=await next(two);await tape.Pictures(three,1);
   check(await tape.Stopped("a normal stop"),"three files by command: "+state.Text);tape.Files(first,false,one,two,three);
   one=await tape.Running();first=recordingPath!;click(menu);click(stop);await tape.Pictures(one,2);check(recorder==one&&nextFile==null,"a menu of the recording before reached this one");
   // If it cannot be opened, all goes on as before, and it is no reason to expect an end.
   beforeNextFile=path=>refuses(path);click(newFile()!);await tape.Until(()=>state.Text==T("No new file could be opened")+": Synthetic refusal. "+T("The recording goes on in the same file."),"what is said if no new file can be opened");
   check(recorder==one&&noNextFile==null&&nextFileFrom==0&&RecordingEndsSoon()==null&&newFile()!=null,"after a new file that could not be opened");beforeNextFile=_=>{};
   // Stopped before the first picture in a new file. That file is not there, and the recording is whole, also under black, which the file before has taken.
   // Black that was asked for since then is in neither of them. That is told as for one file. If a picture was quicker than this check, once more.
   foreach(var (dark,late) in new[]{(false,false),(true,false),(false,true)}){
    if(one!=recorder){one=await tape.Running();first=recordingPath!;}if(dark){engine.Blackout();await tape.Pictures(one,1);}
    var some=new List<IProgramRecorder>{one};
    do{click(newFile()!);var before=recorder!;await at.Until(()=>!ReferenceEquals(recorder,before),"a new file");some.Add(recorder!);}while(recorder!.Frames>0&&some.Count<9);
    check(recorder.Frames==0,"a new file without a picture");if(late)engine.Blackout();StopRecording();bool well=await tape.Over("a stop before the first picture");if(dark||late)engine.Blackout();
    check(well==!late&&RecordingInterrupted==late&&cueRecording==null==late&&state.Text.StartsWith(T(late?"Recording stopped early":"Recording saved")+": "+first,StringComparison.Ordinal)&&tape.Label()==T("Streaming")+(late?"  "+T("Check recording"):""),
     "a stop before the first picture in a new file, "+(dark?"under black":late?"black asked for since":"without black")+": "+state.Text+", "+CaptureLabel());
    some.RemoveAt(some.Count-1);await tape.Until(()=>Directory.GetFiles(tape.Folder,"*.partial*").Length==0,"nothing is left of the file without a picture");tape.Files(first,false,some.ToArray());
   }
   cueRecording=new(tape.Folder,false,at.Run.Target);
   // The same for a recording that never had a picture. There is nothing to check, and nothing is called lost.
   one=await tape.Running();first=recordingPath!;await tape.Stopped("a normal stop");await tape.Begin(first=tape.NewPath());bool none=recorder is {Frames:0};StopRecording();bool saved=await tape.Over("a stop before any picture");
   check(!none||!saved&&!RecordingInterrupted&&state.Text==T(RecordingDestination.NoFrames)&&!File.Exists(first)&&tape.Label()==T("Streaming"),"a recording without a picture: "+state.Text+", "+CaptureLabel());

   // The next file is being opened, and that takes its time. Meanwhile the recording is stopped, or lost. That ends as always, and the other file never comes. The desk waits for it before it closes.
   foreach(bool lost in new[]{false,true}){
    using var gate=new ManualResetEventSlim();using var opening=new ManualResetEventSlim();beforeNextFile=_=>{opening.Set();gate.Wait(TimeSpan.FromSeconds(8));};cueRecording=new(tape.Folder,false,at.Run.Target);
    one=await tape.Running();first=recordingPath!;click(newFile()!);await tape.Until(()=>opening.IsSet,"the next file is being opened");await tape.Pictures(one,2);check(recorder==one&&nextFile!=null,"it goes on while the next file is being opened: "+state.Text);
    if(lost)recordingWatch!.Fail(CaptureLoss.Source);else EndRecording();
    check(await tape.Over(lost?"a loss":"a stop")==!lost&&RecordingInterrupted==lost&&nextFile!=null&&CaptureDelaysClosing(),"the end while the next file is being opened: "+state.Text);
    string told=state.Text="Another message";gate.Set();await tape.Until(()=>nextFile==null&&Directory.GetFiles(tape.Folder,Path.GetFileNameWithoutExtension(first)+"*").Length==1,"the end of the other file");
    check(state.Text==told&&recordingFiles.Count==1&&!CaptureDelaysClosing(),"what came of the other file: "+state.Text);tape.Files(first,false,one);
   }
   beforeNextFile=_=>{};cueRecording=new(tape.Folder,false,at.Run.Target);

   // A drive that takes no file over 4 GB. The new file comes in time, and it is empty, so one is enough.
   tape.Says=_=>new(TapeDesk.Plenty,RecordingRoom.SmallFiles);one=await tape.Running();first=recordingPath!;string old=one.Working!;long length=RecordingRoom.SmallFiles-tape.Room(50);
   tape.Says=working=>new(TapeDesk.Plenty,RecordingRoom.SmallFiles,working==old?length:0);two=await next(one);await tape.Pictures(two,3);
   check(recorder==two&&recordingFiles.Count==2&&nextFile==null&&RecordingEndsSoon()==null,"a new file on a drive that takes no larger one: "+state.Text);
   // The drive is asked about each file in turn. So the second one is changed as well when it grows, and a drive that fills up during the third one ends the recording while that can still be closed.
   old=two.Working!;three=await next(two);await tape.Pictures(three,2);tape.Free(0);
   check(await tape.Over("the end on a full drive in the third file")&&RecordingLimit==DriveFull&&!RecordingInterrupted,"a full drive in the third file: "+state.Text);tape.Files(first,false,one,two,three);tape.Says=_=>new(TapeDesk.Plenty);

   // It is time for a new file, and the first try comes to nothing. Ten seconds later, which this check does not wait for, it succeeds, and nobody expects an end any more.
   // Meanwhile the operator tries it by hand, which fails for the same reason. That gets an answer, although the reason has been said before.
   int tries=0;beforeNextFile=path=>{if(Interlocked.Increment(ref tries)<3)refuses(path);};longestRecording=12;one=await tape.Running();first=recordingPath!;await tape.Until(()=>noNextFile!=null,"a first try");longestRecording=EncoderReady.LongestSeconds;
   check(nextFileFrom>one.Frames+30&&RecordingEndsSoon()!=null,"the next try is ten seconds later: "+(nextFileFrom-one.Frames));await tape.Pictures(one,2);check(Volatile.Read(ref tries)==1,"it was tried again at once");
   state.Text="Another message";click(newFile()!);await tape.Until(()=>state.Text==T("No new file could be opened")+": Synthetic refusal. "+T(EndsSoon),"the answer to a try by hand");check(Volatile.Read(ref tries)==2&&recorder==one,"a try by hand");
   // What was said counts from the same picture on in the next file, so the same reason is said again there after a minute without it.
   check(recordingSaidAt>0,"when something was last said");nextFileFrom=one.Frames;two=await next(one);await tape.Pictures(two,1);check(recordingSaidAt is <=0 and >-9,"when something was last said, in the next file: "+recordingSaidAt);
   check(noNextFile==null&&nextFileFrom==0&&RecordingEndsSoon()==null&&Volatile.Read(ref tries)==3&&await tape.Stopped("a normal stop"),"a third try: "+state.Text);tape.Files(first,false,one,two);beforeNextFile=_=>{};

   // An earlier file is closed away from the window. However long that takes, the new one gets its pictures. After a stop nobody is told any more that the recording goes on.
   using(var gate=new ManualResetEventSlim()){
    var slow=new StopRecorder(int.MaxValue,-1){Next=true,Finishing=()=>gate.Wait(TimeSpan.FromSeconds(20))};tape.Pretend(slow);await tape.Pictures(slow,2);
    click(newFile()!);await tape.Until(()=>recorder is Mp4Writer{Frames:>6},"a new file while the one before is being closed");two=recorder!;string rest_=recordingPath!;
    check(!slow.Finished&&recordingWatch is {Lost:false}&&!recordingParts.IsCompleted&&slow.Frames>=2,"the closing of the file before stopped the window");
    var told=new List<string>();var texts=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock));EventHandler hear=(_,_)=>told.Add(state.Text);texts.AddValueChanged(state,hear);
    try{
     EndRecording();await tape.Until(()=>File.Exists(rest_),"the last file is closed");await Task.Delay(100);check(recordingEnding&&!slow.Finished,"the end did not wait for the file before");
     gate.Set();check(await tape.Over("a stop while the file before is being closed")&&slow.Finished&&state.Text.StartsWith(T("Recording saved")+": ",StringComparison.Ordinal),"a stop while the file before is being closed: "+state.Text);
    }finally{texts.RemoveValueChanged(state,hear);}
    check(told.Count>0&&told.All(t=>!t.Contains(Path.GetFileName(rest_),StringComparison.Ordinal)),"what is said after a stop: "+string.Join(" / ",told));
    check(LongRecordingChecks.Tracks(rest_) is [{Kind:"vide"} v]&&v.Samples==two.Frames,"the last file");
   }

   // An earlier file cannot be closed, because another one has appeared at its place. The recording goes on, nothing is replaced or thrown away, and in the end nobody is told that it is whole.
   one=await tape.Running();first=recordingPath!;string left=one.Working!;File.WriteAllText(first,"Another file");click(newFile()!);two=await next(one);string second=recordingPath!;await tape.Until(()=>recordingNotes.Count==1,"a note about the earlier file");
   check(tape.Label() is var broken&&broken.StartsWith(T(runs)+"  0:0",StringComparison.Ordinal)&&broken.EndsWith("  "+T("Check recording"),StringComparison.Ordinal)&&captureToolbarLabel!.Contains(left)&&tape.Row() is var row&&row.Ink==Warn&&row.Detail.Contains(left),"what is said about a file that is not whole: "+captureToolbarLabel);
   check(tape.Menu()[0].Header is TextBlock words&&words.Text.Contains(left)&&!tape.Label().Contains(T("Check recording")),"once the operator has opened the menu");
   // One more file after that one is whole, and the recording is not.
   await tape.Pictures(two,1);click(newFile()!);three=await next(two);string third=recordingPath!;await tape.Pictures(three,1);
   check(!await tape.Stopped("a normal stop")&&state.Text.EndsWith(T("Check the saved recording before continuing."),StringComparison.Ordinal)&&tape.Row().Value==T("Check recording"),"a recording with an earlier file that is not whole was called whole: "+state.Text);
   check(File.ReadAllText(first)=="Another file"&&LongRecordingChecks.Tracks(left) is [{Kind:"vide"} kept]&&kept.Samples==one.Frames&&LongRecordingChecks.Tracks(second) is [{Kind:"vide"} rest]&&rest.Samples==two.Frames
    &&LongRecordingChecks.Tracks(third) is [{Kind:"vide"} more]&&more.Samples==three.Frames,"all three files are there");
   // Then the drive fills up. It ends by itself as always, but nobody is told that what was recorded until then is saved.
   one=await tape.Running();first=recordingPath!;left=one.Working!;File.WriteAllText(first,"Another file");click(newFile()!);two=await next(one);await tape.Until(()=>recordingNotes.Count==1,"a note about the earlier file");await tape.Pictures(two,1);tape.Free(0);
   check(!await tape.Over("the end on a full drive after a file that is not whole")&&RecordingLimit==DriveFull&&tape.Label()==T("Streaming")+"  "+T("Check recording")+"  "+T("Recording ended"),"a full drive after a file that is not whole: "+state.Text+", "+CaptureLabel());
   check(captureToolbarLabel!.Contains(left)&&!captureToolbarLabel.Contains(T("The recording up to then is saved."))&&tape.Row() is var told_&&told_.Value==T("Check recording")&&told_.Detail.Contains(left)&&state.Text.EndsWith(T("Check the saved recording before continuing."),StringComparison.Ordinal),
    "what is said about it: "+captureToolbarLabel+", "+tape.Row().Value+", "+state.Text);tape.Says=_=>new(TapeDesk.Plenty);

   // From slides. A start while one runs asks for nothing, so nobody is told that it is not allowed.
   void slide(params ActionKind[] kinds)=>engine.Execute(kinds.Select(kind=>new CueAction(kind)).ToArray());
   // What nobody has seen yet about the recording before is still there then, with its time, until the operator has opened the menu.
   slide(ActionKind.StartRecording);await tape.Until(()=>recorder is {Frames:>1},"a slide starts a recording");
   check(tape.Label() is var after&&after.StartsWith(T(runs)+"  0:0",StringComparison.Ordinal)&&after.EndsWith("  "+T("Check recording"),StringComparison.Ordinal)&&captureToolbarLabel!.Contains(left)&&captureToolbarLabel.Contains(T("Recording ended")+": "+T(DriveFull))&&RecordingLimit==null,
    "what nobody has seen of the recording before: "+captureToolbarLabel);
   check(tape.Row() is var earlier&&earlier.Ink==Warn&&earlier.Detail.Contains(left)&&earlier.Detail.Contains(T(DriveFull)),"what the status window says about the recording before: "+tape.Row().Detail);
   var seen=tape.Menu();check(seen.Count(item=>item.Header is TextBlock)==2&&tape.Label().Split("  ").Length==2,"once the operator has opened the menu: "+CaptureLabel());
   // The next start takes it away, by a slide as well. It ended by itself, but the one after it did not.
   one=recorder!;slide(ActionKind.StopRecording,ActionKind.StartRecording);await tape.Until(()=>recorder is {Frames:>1}&&!ReferenceEquals(recorder,one),"the next recording of a slide");
   one=recorder!;first=recordingPath!;key=recordingKey;check(recordingNotes.Count==0,"a new recording takes the notes about the one before away");
   var grant=cueRecording;cueRecording=null;string quiet=state.Text;slide(ActionKind.StartRecording);await tape.Pictures(one,1);check(recorder==one&&state.Text==quiet&&recordingNotes.Count==0,"a start while one runs: "+state.Text);cueRecording=grant;
   // Stop and start on one slide close the file and begin another recording.
   slide(ActionKind.StopRecording,ActionKind.StartRecording);await tape.Until(()=>recorder is {Frames:>1}&&!ReferenceEquals(recorder,one),"the next recording of a slide");two=recorder!;
   check(!ReferenceEquals(recordingKey,key)&&recordingPath!=first&&recordingFiles.Count==1&&LongRecordingChecks.Tracks(first) is [{Kind:"vide"} before_]&&before_.Samples==one.Frames,"stop and start on one slide: "+state.Text);
   // A stop right after that means the new one too, so it never begins. And without permission the stop still works, and the start says what is missing.
   first=recordingPath!;slide(ActionKind.StopRecording,ActionKind.StartRecording);slide(ActionKind.StopRecording);await tape.Over("a slide's stop");await tape.Until(()=>pendingRecording==0,"no start is left");await Task.Delay(100);
   check(recorder==null&&!recordingOpening&&recordingNotes.Count==0&&LongRecordingChecks.Tracks(first) is [{Kind:"vide"} last]&&last.Samples==two.Frames,"stop, start and stop: "+state.Text);
   slide(ActionKind.StartRecording);await tape.Until(()=>recorder is {Frames:>1},"a slide starts a recording");first=recordingPath!;cueRecording=null;slide(ActionKind.StopRecording,ActionKind.StartRecording);
   check(await tape.Over("a slide's stop without permission")&&File.Exists(first)&&tape.Label()==T("Streaming")+"  "+T("Recording did not start"),"a slide's stop and start without permission: "+state.Text+", "+CaptureLabel());

   at.Pictures(3);at.Whole(at.Beta);check(!StreamInterrupted&&at.State("Beta")==StreamState.Sending&&at.Said.All(t=>!t.Contains("synthetic-key")),"the stream beside all these");
   return "One recording went on in three files with "+all+" pictures and its sound, none missing; new files by command, under black, on a drive that takes no larger ones and after a refusal; stops, losses and slides meanwhile.";
  }finally{
   StopAudioInput();(audioInput.Gain,audioInput.Muted)=(gain,muted);await tape.Close();
  }
 }
}
#endif
