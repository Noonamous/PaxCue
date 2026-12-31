using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

// The Capture button and its menu, one for both themes. The menu can stay open while a slide starts, stops or replaces something, or while a start becomes a recording or a stream.
// Stop means the one that the menu was opened for, also when it has begun meanwhile. It never means another one.
public partial class MainWindow{
 /// <summary>The start of the latest recording. It stays the same from there to the end of that recording, however many files it has.</summary>
 object? recordingKey;
 (string Label,Action? Do) RecordingCommand(){
  var key=recordingKey;bool on=recorder!=null||recordingStart!=null;
  return (on?"Stop recording":"Start recording",()=>{if(!ReferenceEquals(recordingKey,key))return;if(on)EndRecording();else StartRecording();});
 }
 (string Label,Action? Do)[] NewFileCommand(){
  var key=recordingKey;return recorder is {Splits:true}&&nextFile==null?[("Continue in a new file",()=>{if(ReferenceEquals(recordingKey,key))ContinueInNewFile(asked:true);})]:[];
 }
 (string Label,Action? Do) StreamCommand(){
  var run=streamRun;int attempt=streamAttempt;bool on=liveStream!=null||streamOpening;
  return (on?"Stop streaming":"Start streaming…",()=>{if(!ReferenceEquals(streamRun,run)||attempt!=streamAttempt)return;if(on)EndStreaming();else StreamingPanel();});
 }
 /// <summary>
 /// Why there is no recording or stream although one was wanted: it ended by itself, a start came to nothing, or an earlier file is not whole or has no sound. Nobody may be looking when that happens,
 /// because a slide can do the start. So it stays on the Capture button until the operator has opened its menu, and in the status window until the next start.
 /// </summary>
 /// <param name="Limit">For a recording that ended by itself: the reason as it is known in the program.</param>
 sealed record CaptureNote(string Title,string Text,DateTime At,string? Limit=null){
  internal bool New=true;
  /// <summary>It is about an earlier recording. A slide has started another one since.</summary>
  internal bool Past;
 }
 readonly List<CaptureNote> recordingNotes=[];CaptureNote? streamNote;
 /// <summary>What matters most of it: a file that is not whole, else the latest.</summary>
 CaptureNote? RecordingNote=>recordingNotes.LastOrDefault(note=>note.Title=="Check recording")??recordingNotes.LastOrDefault();
 string? RecordingLimit=>recordingNotes.LastOrDefault(note=>note.Limit!=null&&!note.Past)?.Limit;
 /// <summary>It ended by itself and could not be closed, or was lost at the same moment. Then that is what is said.</summary>
 void ForgetRecordingLimit()=>recordingNotes.RemoveAll(note=>note.Limit!=null&&!note.Past);
 /// <summary>At a start. One by hand takes the notes about earlier recordings away. When a slide starts one, nobody may have seen yet that an earlier file is not whole, or that the recording before ended by itself. That stays.</summary>
 void ForgetSeenNotes(bool slide){
  recordingNotes.RemoveAll(note=>!slide||!note.New||note.Title=="Recording did not start");foreach(var note in recordingNotes)note.Past=true;
 }
 void ForgetCaptureNotes(){recordingNotes.Clear();streamNote=null;}
 void RecordingRefused(string why,string? said=null){
  const string title="Recording did not start";
  recordingNotes.RemoveAll(note=>note.Title==title);recordingNotes.Add(new(title,why,DateTime.Now));SayForRecording(said??T(title)+": "+why,true);
 }
 void StreamRefused(string why){streamNote=new("Stream did not start",why,DateTime.Now);state.Text=why;state.Foreground=Warn;}
 /// <summary>For the status window: the last thing that happened, unless something runs or is about to.</summary>
 static HealthItem NoteRow(string name,CaptureNote note)=>new(name,T(note.Past||note.Title=="Check recording"?"Check recording":note.Limit!=null?"Ended by itself":"Did not start"),
  note.At.ToString("t")+"    "+(note.Past&&note.Limit!=null?T(note.Title)+". ":"")+note.Text,Warn);
 void FillCaptureMenu(ContextMenu m){
  void tell(string words){
   var item=new MenuItem{Header=new TextBlock{Text=words,TextWrapping=TextWrapping.Wrap,MaxWidth=300}};AutomationProperties.SetName(item,words);
   item.Click+=(_,_)=>Attempt(ShowHealth);m.Items.Add(item);
  }
  // Without its length, because an open menu stands still. The level is in the window that this opens.
  var sound=SoundNow();if(sound.Most is {Missing:true})tell(SoundSentence(sound));
  // While a file is being closed, it is not yet certain that the recording is whole. What there is to say about it waits.
  foreach(var note in new[]{recordingEnding?[]:recordingNotes.ToArray(),streamNote is {} refused?new[]{refused}:[]}.SelectMany(all=>all)){
   string words=T(note.Title)+"    "+note.At.ToString("t")+"\n"+note.Text;note.New=false;tell(words);
  }
  if(m.Items.Count>0)m.Items.Add(new Separator());
  (string,Action?)[] destinations=streamRoutes.Count>0?[("Stream destinations…",()=>ShowStreamDestinations())]:[];
  // A slide has muted the input and none gave it back. The window for the input shows only the operator's own mute.
  (string,Action?)[] lift=audioInput.Muted&&!audioInput.OperatorMuted&&SoundLevels.Any(level=>level.Input)?[("",null),("Turn audio input sound on",()=>audioInput.SetSlideMute(false))]:[];
  FillMenu(m,[RecordingCommand(),..NewFileCommand(),("Recording quality…",RecordingSettings),("",null),
   StreamCommand(),..destinations,("Recording and streaming from slides…",CueCapturePanel),("NDI…",NdiPanel),..lift]);
 }
 string? captureToolbarLabel;
 /// <summary>The same words in Sunday view, where the toolbar is put away. Nothing while nothing is recorded or sent and all is well.</summary>
 TextBlock? sundayCapture;
 static TextBlock SundayCaptureText()=>new(){FontSize=14,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,LineHeight=18,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,MaxHeight=36,
  VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,18,0),TextTrimming=TextTrimming.CharacterEllipsis,Visibility=Visibility.Collapsed};
 bool sundayNarrow,sundayWarns;
 /// <summary>In a narrow Sunday bar these words leave room for the name of the service, and more of it only if nothing is wrong. Two lines are as high as the buttons beside them, and all that can be said at once fits into them.</summary>
 void FitSundayCapture(){if(sundayCapture!=null)sundayCapture.MaxWidth=!sundayNarrow?460:sundayWarns?320:260;}
 bool SetCaptureStatus(bool recording,bool streaming,TimeSpan duration){
  if(liveTool==null)return false;
  recording&=!RecordingInterrupted;streaming&=!StreamInterrupted||StreamSending; // One lost destination does not hide another one that is sent.
  string time=Lasting(duration);
  var soon=recording?RecordingEndsSoon():null;
  var notes=new List<CaptureNote>();
  if(!recordingOpening&&!recordingEnding)notes.AddRange(recordingNotes.Where(note=>note.New));
  if(streamNote is {New:true} refused&&!streaming&&!streamOpening&&!streamEnding)notes.Add(refused);
  var says=new List<string>();
  // No sound although it was chosen, or muted. If only the stream or only the recording lacks its sound, the word stands beside that one.
  var sound=SoundNow(recording,streaming);var last=sound.Apart?sound.Taped:sound.Most;bool crowded=sound.Apart||soon!=null||notes.Count>0||CaptureAlert;
  // Only a recording ends by itself. What is said about that stands beside the recording alone, never beside the stream.
  if(recording&&streaming&&soon==null&&!sound.Apart)says.Add(T("Recording + streaming")+StreamShare());
  else{
   if(streaming)says.Add(T("Streaming")+StreamShare());
   if(sound is {Apart:true,Sent:{Missing:true} sent})says.Add(sent.Word);
   if(recording)says.Add(T("Recording"));
  }
  // The length of a silence stands in place of the running time, which is then in the tooltip. Beside another warning there is only room for the word, and none for a mute.
  if(recording&&soon is not {Timed:true}&&last is not {Missing:true})says.Add(time);
  if(soon!=null)says.Add(soon.Value.Label);
  if(last is {} heard&&(heard.Missing||!crowded))says.Add(crowded?heard.Word:heard.Fact);
  if(says.Count==0&&CaptureAlert)says.Add(CaptureAlertLabel);
  else if(CaptureAlert){if(StreamInterrupted&&!streaming)says.Add(T("Check stream"));if(RecordingInterrupted)says.Add(T("Check recording"));} // What goes on never hides what was lost.
  if(says.Count==0&&(recordingOpening||streamOpening))says.Add(T("Starting"));
  if(says.Count==0&&(recordingEnding||streamEnding))says.Add(T("Finishing"));
  says.AddRange(notes.Select(note=>T(note.Past?"Check recording":note.Title)));
  bool idle=says.Count==0;if(idle)says.Add(T("Capture"));
  string label=string.Join("  ",says.Distinct()),detail=label;
  if(recording&&(soon is {Timed:true}||last is {Missing:true}))detail+="    "+time;
  if(soon!=null)detail+="    "+soon.Value.Advice;
  void tells(string who,SoundState? what){if(what is {} about)detail+="    "+who+(crowded?about.All:about.Advice);}
  if(sound.Apart){tells(T("Streaming")+": ",sound.Sent);tells(T("Recording")+": ",sound.Taped);}else tells("",last);
  foreach(var note in notes)detail+="    "+(note.Past?note.At.ToString("t")+" ":"")+(note.Past||notes.Count>1?T(note.Title)+": ":"")+note.Text;
  if(CaptureAlert){
   if(StreamInterrupted)detail+="    "+StreamWarning();
   if(RecordingInterrupted)detail+="    "+T("Check the saved recording before continuing.");
  }
  var color=recording||streaming||CaptureAlert?Bad:notes.Count>0?Warn:TextMain;
  if(sundayCapture!=null){
   sundayCapture.Text=idle?"":label;sundayCapture.ToolTip=idle?null:detail;sundayCapture.Foreground=color;
   sundayCapture.Visibility=idle?Visibility.Collapsed:Visibility.Visible;sundayWarns=crowded||sound.Most is {Missing:true};FitSundayCapture();
  }
  var p=(StackPanel)liveTool.Content;var words=(TextBlock)p.Children[1];
  bool resize=words.Text.Length!=label.Length||((TextBlock)p.Children[0]).Foreground!=color;
  if(captureToolbarLabel==detail&&!resize)return false;
  captureToolbarLabel=detail;
  words.MaxWidth=double.PositiveInfinity;words.TextTrimming=TextTrimming.None;words.Text=label;
  ((TextBlock)p.Children[0]).Foreground=color;
  AutomationProperties.SetItemStatus(liveTool,detail);
  liveTool.ToolTip=recording||streaming||detail!=label?detail:T("Recording and streaming");
  return resize||!recording;
 }
}
