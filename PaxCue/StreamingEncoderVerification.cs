#if !MAC
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 void VerifyStreamForm(Window w,bool ready){
  Present(w);w.UpdateLayout();
  try{
   Button named(string label)=>Within<Button>(w).First(b=>Equals(b.Content,T(label)));
   var arm=named("Keep ready for slides");var start=named("Start stream");
   var experimental=Within<CheckBox>(w).Single(box=>AutomationProperties.GetName(box)==T(ExperimentalSrt.Option));
   Must(experimental.IsChecked==false&&AutomationProperties.GetHelpText(experimental)==T(ExperimentalSrt.Warning),"SRT must default off and disclose the receiver risk");
   Must(!start.IsEnabled&&!arm.IsEnabled,"missing stream endpoint enabled publish");
   if(ready)SaveWindow("stream-ready.png",w);
   Within<ComboBox>(w).First(c=>c.SelectedItem is CaptureChoice).SelectedIndex=1;w.UpdateLayout();
   Must(Within<TextBlock>(w).Any(t=>t.Text==T("Stage output may include private notes and upcoming slides.")&&t.Shown()),"private stream destination must show warning");
   var address=Within<PasswordBox>(w).Single();
   address.Password="invalid";
   Must(start.IsEnabled==ready&&arm.IsEnabled==ready,"activation requires a checked encoder and a destination");
   experimental.IsChecked=true;w.UpdateLayout();
   Must(start.IsEnabled==ready&&!arm.IsEnabled&&Within<TextBlock>(w).Any(t=>t.Shown()&&t.Text.Contains(T(ExperimentalSrt.Warning))),
    "manual SRT requires an encoder, receiver warning and no slide permission");
   Must(Within<TextBlock>(w).Any(t=>t.Text==T("Stage output may include private notes and upcoming slides.")&&t.Shown()),"SRT cannot hide the stage warning");
   if(ready)SaveWindow("stream-experimental.png",w);
   experimental.IsChecked=false;w.UpdateLayout();
   Must(start.IsEnabled==ready&&arm.IsEnabled==ready&&address.Password=="invalid","changing modes cannot change the destination or leave SRT armed");
   // A word on its own may be a key without its service. A whole address of the wrong kind gets the reason for that.
   foreach(var wrong in new[]{"invalid","https://example.invalid/live"}){
    address.Password=wrong;string explanation="";
    try{StreamEndpoint.Parse(wrong);}catch(InvalidDataException e){explanation=T(wrong=="invalid"?StreamDestination.ServiceNeeded:e.Message);}
    Must(explanation.Length>0,"invalid stream URL accepted");
    if(!ready)continue;
    Press(w,"Start stream");w.UpdateLayout();
    Must(Within<TextBlock>(w).Any(t=>t.Text==explanation&&t.Shown()),"invalid endpoint needs correction in the dialog");
   }
   Must(liveStream==null&&!streamOpening,"invalid URL allowed a stream");
   SaveWindow("stream-correction.png",w);
  }finally{w.Close();}
 }
 // Only the reviewed encoder can run in this check. Even a regression in the
 // approval check cannot send a frame: there is never a valid destination.
 async Task<string> VerifyStreamingEncoder(){
  const string reviewedFixture="ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07";
  Must(verify&&ContentHome!=AppPlaces.Home&&!File.Exists(EncoderFile)&&liveStream==null&&!streamOpening&&cueStream==null,"isolated encoder setup");
  var original=engine.State;var grant=cueRecording;var target=recordingTarget;
  void unchanged(){
   Must(liveStream==null&&!streamOpening&&cueStream==null&&recorder==null&&cueRecording==grant&&recordingTarget==target&&
    ReferenceEquals(original,engine.State),"encoder setup changed live frames, routing or permissions");
  }
  Button button(Window w,string name)=>Within<Button>(w).First(b=>Equals(b.Content,T(name)));
  EncoderGuide open(StreamingEncoder.Choice choice,bool connect){
   var guide=new EncoderGuide(this,this,choice,connect);
   Present(guide.Window);guide.Window.UpdateLayout();return guide;
  }
  void close(EncoderGuide guide){if(guide.Window.IsVisible)guide.Window.Close();}
  foreach(var path in new[]{"ffmpeg.exe",@"..\ffmpeg.exe",@"\\example.invalid\test\ffmpeg.exe",@"C:\folder\ffprobe.exe",@"C:\show:media\ffmpeg.exe"})
   Must(!StreamingEncoder.Select(path).Available,"refuse unsafe selection");
  // Inert files in a private profile model the two standard extraction layouts.
  // Discovery must not invoke them, grant approval or read the actual Downloads folder.
  var downloads=Path.Combine(ContentHome,"Download-test");
  Directory.CreateDirectory(downloads);
  Must(StreamingEncoder.FromDownloads(downloads).Problem==StreamingEncoder.NotFound,"empty extraction folder feedback");
  var build=Path.Combine(downloads,"ffmpeg-release-essentials","ffmpeg-9.1-essentials_build","bin");
  Directory.CreateDirectory(build);var tool=Path.Combine(build,"ffmpeg.exe");File.WriteAllBytes(tool,[]);
  Must(StreamingEncoder.FromDownloads(downloads)==new StreamingEncoder.Choice(tool),"standard ZIP extraction only proposes the local file");
  var second=Path.Combine(downloads,"ffmpeg-9.2-essentials_build","bin");
  Directory.CreateDirectory(second);File.WriteAllBytes(Path.Combine(second,"ffmpeg.exe"),[]);
  Must(StreamingEncoder.FromDownloads(downloads).Problem==StreamingEncoder.Ambiguous&&!File.Exists(EncoderFile),
       "multiple copies need explicit selection");
  unchanged();
  const string codecs=" V....D libx264 H.264\n A....D aac AAC";
  Must(StreamingEncoder.Capabilities(codecs,"Input:\n rtmp\nOutput:\n srt\n").SequenceEqual(["srt"]),"input-only protocol cannot publish");
  foreach(var pair in new[]{(" V....D libx264rgb\n A....D aac","Output:\n rtmp"),(" V....D libx264","Output:\n rtmps"),(codecs,"Input:\n srt\nOutput:\n file")}){
   bool refused=false;
   try{StreamingEncoder.Capabilities(pair.Item1,pair.Item2);}catch(InvalidDataException e){refused=e.Message==StreamingEncoder.Incomplete;}
   Must(refused,"require H.264, AAC and at least one output");
  }
  var first=open(StreamingEncoder.Empty,true);
  try{
   var w=first.Window;
   foreach(var name in new[]{"Browse…","Find automatically","Check encoder","Open ffmpeg.org","Cancel","Continue"}){
    var b=button(w,name);Must(b.Focusable&&AutomationProperties.GetName(b)==T(name),"keyboard focus and accessible name for "+name);
   }
   Must(!button(w,"Continue").IsEnabled&&!button(w,"Check encoder").IsEnabled&&button(w,"Browse…").IsEnabled&&
    Equals(button(w,"Open ffmpeg.org").ToolTip,"https://ffmpeg.org/download.html"),"missing encoder requires local selection");
   Must(Within<TextBlock>(w).Any(t=>t.Text.Contains("Recording works without it.")&&t.Shown()),
    "the guide must explain that only streaming requires the separate encoder");
   SaveWindow("encoder-guide.png",w);
   w.Width=w.MinWidth;w.Height=w.MinHeight;w.UpdateLayout();SaveWindow("encoder-compact.png",w);
   w.Width=Math.Min(668,SystemParameters.WorkArea.Width);w.Height=Math.Min(508,SystemParameters.WorkArea.Height);
   first.Select(StreamingEncoder.Select("wrong.exe"));
   Must(!button(w,"Continue").IsEnabled,"invalid selection cannot continue");
   SaveWindow("encoder-warning.png",w);
   Press(w,"Cancel");Must(first.Result==null&&!File.Exists(EncoderFile),"cancel changed preferences");unchanged();
  }finally{close(first);}
  var previous=words;
  try{
   foreach(var language in new[]{"es","fr","de","pt"}){
    UseLanguage(language);var translated=open(StreamingEncoder.Empty,true);
    try{
     Must(T("Streaming encoder")!="Streaming encoder"&&button(translated.Window,"Browse…").IsEnabled,"translated guide and Browse action");
     SaveWindow("encoder-guide-"+language+".png",translated.Window);
    }finally{close(translated);}
   }
  }finally{words=previous;}
  Directory.CreateDirectory(Path.GetDirectoryName(EncoderFile)!);
  File.WriteAllText(EncoderFile,"{broken");
  Must(CurrentEncoder().Problem==StreamingEncoder.Changed,"unreadable preference must not silently fall back");
  File.Delete(EncoderFile);
  var found=CurrentEncoder();
  Must(found.Digest==null&&(!found.Available||found.Source==StreamingEncoder.Found),"discovery cannot bypass the operator's check");
  if(!found.Available)return "Missing and invalid FFmpeg guide, empty, unique and ambiguous extraction checks, offline help, focus, codec requirements, cancellation and unchanged live state verified. No optional encoder installed.";
  try{using var match=await StreamingEncoder.HoldAsync(found.Path,reviewedFixture);}
  catch(InvalidDataException){return "Missing and invalid FFmpeg setup verified. Unreviewed encoder discovery was not executed.";}

  // This is the normal saved path, including the asynchronous
  // verification that runs while the operator can already enter a destination.
  foreach(bool stale in new[]{false,true}){
   var form=StreamSetupForm(found.Path,stale?new string('0',64):reviewedFixture);
   Present(form);form.UpdateLayout();
   try{
    var change=button(form,"Change encoder…");
    var address=Within<PasswordBox>(form).Single();address.Password="invalid";
    Must(!button(form,"Start stream").IsEnabled&&!button(form,"Keep ready for slides").IsEnabled,"await verification before approving a stream");
    var timer=Stopwatch.StartNew();
    while(!change.IsEnabled&&timer.Elapsed<TimeSpan.FromSeconds(18))await Task.Delay(20);
    Must(change.IsEnabled&&button(form,"Start stream").IsEnabled!=stale&&button(form,"Keep ready for slides").IsEnabled!=stale,"saved encoder preflight must enforce the pin");
    address.Clear();
    if(stale)Must(Within<TextBlock>(form).Any(t=>t.Text==T(StreamingEncoder.Changed)),"explain how to fix an encoder change");
    SaveWindow(stale?"stream-encoder-error.png":"stream-saved.png",form);
    unchanged();
   }finally{form.Close();}
  }

  var interrupted=open(found,false);
  try{
   Press(interrupted.Window,"Check encoder");Press(interrupted.Window,"Cancel");await interrupted.Pending;
   Must(interrupted.Result==null&&!File.Exists(EncoderFile),"closing a check must not save or continue");unchanged();
  }finally{close(interrupted);}
  var guide=open(StreamingEncoder.Empty,true);
  StreamingEncoder.Checked verified;
  try{
   var w=guide.Window;Press(w,"Find automatically");await guide.Pending;
   Must(button(w,"Check encoder").IsEnabled&&!button(w,"Continue").IsEnabled,"discovery alone must not approve");
   guide.Select(found with{Digest=new string('0',64)});
   Press(w,"Check encoder");await guide.Pending;
   Must(!button(w,"Continue").IsEnabled&&Within<TextBlock>(w).Any(t=>t.Text==T(StreamingEncoder.Changed)),"mismatched encoder accepted");
   SaveWindow("encoder-changed.png",w);
   // Hold the reviewed image stable while the regular Browse flow calculates
   // its own first-use digest without any previously saved approval.
   using var match=await StreamingEncoder.HoldAsync(found.Path,reviewedFixture);
   guide.Select(StreamingEncoder.Select(found.Path));
   Press(w,"Check encoder");await guide.Pending;
   Must(button(w,"Continue").IsEnabled&&!File.Exists(EncoderFile),"successful check should wait for Continue");
   Press(w,"Check again");await guide.Pending;
   SaveWindow("encoder-ready.png",w);
   Press(w,"Continue");
   verified=guide.Result??throw new InvalidOperationException("No checked encoder");
   Must(verified.Digest==reviewedFixture&&verified.Outputs.SequenceEqual(["rtmp","rtmps","srt"]),"reviewed FFmpeg capabilities");
   Must(CurrentEncoder()==new StreamingEncoder.Choice(found.Path,verified.Digest,StreamingEncoder.Saved),"reload remembered encoder");
   var protectedChoice=File.ReadAllBytes(EncoderFile);
   Must(!System.Text.Encoding.UTF8.GetString(protectedChoice).Contains(verified.Digest),"unprotected encoder preference");
   protectedChoice[^1]^=1;
   var damaged=PreferenceFile("encoder-tamper-check.config");File.WriteAllBytes(damaged,protectedChoice);
   Must(StreamingEncoder.Detect(damaged,AppPlaces.Home).Problem==StreamingEncoder.Changed,"edited preference must not authorize a program");
   unchanged();
   var beforeMode=File.ReadAllBytes(EncoderFile);
   ShowStreamSetup(verified.Path,verified.Digest,verified.Outputs);unchanged();
   Must(beforeMode.SequenceEqual(File.ReadAllBytes(EncoderFile)),"SRT consent must never be written to the encoder preference");
   var reopened=StreamSetupForm(verified.Path,verified.Digest,verified.Outputs);
   Present(reopened);reopened.UpdateLayout();
   try{
    Must(Within<CheckBox>(reopened).Single(box=>AutomationProperties.GetName(box)==T(ExperimentalSrt.Option)).IsChecked==false&&
     Within<PasswordBox>(reopened).Single().Password.Length==0,"a checked encoder must never restore SRT or a destination");
   }finally{reopened.Close();}unchanged();
  }finally{close(guide);}
  var chosen=open(CurrentEncoder(),false);
  try{
   Press(chosen.Window,"Check encoder");await chosen.Pending;
   Must(button(chosen.Window,"Use encoder").IsEnabled,"saved choice can be checked in Settings");
   // A stream has ended, and its destinations can be started again. From now on with the encoder that is chosen here.
   streamRun=new StreamRun("replaced.exe",new string('0',64),CaptureChoices()[0],new(),false,false,0,["srt"]);
   Press(chosen.Window,"Use encoder");
   Must(chosen.Result?.Digest==verified.Digest,"settings confirmation");
   Must(streamRun is {} again&&again.Executable==verified.Path&&again.EncoderDigest==verified.Digest&&again.Outputs!.Contains("rtmps"),"starting again uses the replaced encoder");streamRun=null;
   unchanged();
  }finally{close(chosen);}
  // Re-check the approval at the actual armed start. A failed pin must revoke
  // it before opening a device or launching FFmpeg with any stream arguments.
  string other=new string('0',64);
  var destination=CaptureChoices()[0];
  cueStream=new(found.Path,"invalid",destination,new(),false,false,0,other);
  StartStreaming(found.Path,"invalid",destination,new(),false,false,()=>cueStream!=null,other);
  var elapsed=Stopwatch.StartNew();
  while(streamOpening&&elapsed.Elapsed<TimeSpan.FromSeconds(12))await Task.Delay(20);
  Must(streamStatus.Text==T(StreamingEncoder.Changed),"changed armed encoder reached stream creation");
  unchanged();
  return "Separate encoder verified. Guide, invalid and missing paths, cancellation, offline FFmpeg H.264/AAC and RTMP/RTMPS/SRT checks, recheck, saved selection, Settings, continuation, changed-binary revocation and live isolation passed. No publish requests or browser launches.";
 }
}
#endif
