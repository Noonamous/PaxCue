#if !MAC
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;

/// <summary>How long a recording can be, what its drive still takes and what its next file is called, without the desk. Nothing here fills a drive.</summary>
internal static class LongRecordingChecks{
 internal static void Run(Action<bool,string> check){
  const long gb=1_000_000_000,rate=1_516_000;RecordingRoom.Look look(long free,long largest=long.MaxValue,long length=0)=>new(free,largest,length);
  // The desk and the helper both count up to these.
  foreach(var (fps,pictures) in new[]{(1,14_400),(12,172_800),(24,345_600),(30,432_000),(60,864_000)})check(EncoderReady.Pictures(fps)==pictures,"the longest recording at "+fps+" pictures a second");
  check(MainWindow.RecordingRate(1920,1080,30,true,true)==rate&&MainWindow.RecordingRate(1920,1080,30,false,false)==186_624_000,"what the best quality takes in a second");

  // A recording ends while everything still fits that is written until the next answer, with the reserve on top. In plain numbers: ten seconds at the best quality.
  check(!look(315_160_000).Short(10,rate)&&look(315_159_999).Short(10,rate)&&look(0).Short(10,rate)&&!look(500*gb).Short(10,rate),"when an almost full drive ends a recording");
  check(!look(60*gb,4_294_967_295,3_979_807_295).FileShort(10,rate)&&look(60*gb,4_294_967_295,3_979_807_296).FileShort(10,rate)&&!look(60*gb,length:900*gb).FileShort(10,rate),"when the largest file is full");
  check(!look(long.MaxValue).Short(1e6,rate)&&look(long.MaxValue,long.MaxValue,long.MaxValue).FileShort(0,rate),"very large numbers");
  foreach(string system in new[]{"FAT","FAT32","fat32","msdos"})check(RecordingRoom.LargestFile(system)==4_294_967_295,system+" takes no file over 4 GB");
  foreach(string system in new[]{"exFAT","NTFS","ReFS","apfs",""})check(RecordingRoom.LargestFile(system)==long.MaxValue,"'"+system+"' has no such limit");

  // One question at a time, the first at once. A drive that hangs, fails or says nothing changes nothing.
  static bool until(Func<bool> done)=>SpinWait.SpinUntil(done,TimeSpan.FromSeconds(10));
  using(var room=new RecordingRoom(()=>look(7*gb),TimeSpan.FromHours(1)))check(until(()=>room.Last?.Free==7*gb)&&room.Asked.Wait(1000),"the first question comes at once");
  using(var gate=new ManualResetEventSlim()){
   int asked=0;var next=TimeSpan.FromMilliseconds(5);Func<RecordingRoom.Look?> says=()=>{gate.Wait();return look(7*gb);};
   using var room=new RecordingRoom(()=>{Interlocked.Increment(ref asked);return Volatile.Read(ref says)();},next);
   check(until(()=>Volatile.Read(ref asked)==1),"the first question");Thread.Sleep(100);check(Volatile.Read(ref asked)==1&&room.Last==null,"a drive that hangs was asked again, or answered for");
   gate.Set();check(until(()=>room.Last?.Free==7*gb&&Volatile.Read(ref asked)>3),"asked again after the answer");
   foreach(Func<RecordingRoom.Look?> none in new Func<RecordingRoom.Look?>[]{()=>null,()=>throw new IOException("Synthetic"),()=>throw new InvalidOperationException("Synthetic")}){
    Volatile.Write(ref says,none);int from=Volatile.Read(ref asked);check(until(()=>Volatile.Read(ref asked)>from+3)&&room.Last?.Free==7*gb,"a drive without an answer");
   }
   using var held=new ManualResetEventSlim();using var inside=new ManualResetEventSlim();
   Volatile.Write(ref says,()=>{inside.Set();held.Wait();return look(1);});check(inside.Wait(TimeSpan.FromSeconds(10)),"a last question");
   int last=Volatile.Read(ref asked);room.Dispose();held.Set();Thread.Sleep(60);check(Volatile.Read(ref asked)==last&&room.Last?.Free==7*gb,"it ended while a question was open");
  }

  // The real drive of this check's own folder, also below a path longer than plain Windows calls take. Only the file that is being written counts, never an older one at the chosen place.
  var folder=Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"room-"+Guid.NewGuid().ToString("N"))).FullName;
  while(folder.Length<270)folder=Path.Combine(folder,"Service rehearsal for a multi-location production");
  Directory.CreateDirectory(folder);string file=Path.Combine(folder,"room.mp4"),working=file+".partial";var drive=new DriveInfo(Path.GetPathRoot(folder)!);
  check(RecordingRoom.Read(file) is {Length:0,Free:>0} empty&&Math.Abs(empty.Free-drive.AvailableFreeSpace)<4*gb&&empty.Largest==RecordingRoom.LargestFile(drive.DriveFormat),"the room on a real drive");
  // The name itself, because an unknown one looks like that of a drive without a limit.
  if(OperatingSystem.IsWindows())check(RecordingRoom.FileSystem(RecordingRoom.Folder(folder))==drive.DriveFormat&&drive.DriveFormat!="","the file system of a real drive: "+RecordingRoom.FileSystem(RecordingRoom.Folder(folder)));
  File.WriteAllBytes(file,new byte[999]);File.WriteAllBytes(working,new byte[1234]);
  check(RecordingRoom.Read(file)?.Length==0&&RecordingRoom.Read(file,working)?.Length==1234&&RecordingRoom.Read(file,working+"x")?.Length==0,"the length of the file that is being written");
  if(OperatingSystem.IsWindows()&&"QXYJKVW".Except(DriveInfo.GetDrives().Select(d=>d.Name[0])).FirstOrDefault() is var free and not '\0')check(RecordingRoom.Read(free+@":\Services\room.mp4")==null,"a drive that is not there");

  // What the files after the first are called.
  var names=Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"names-"+Guid.NewGuid().ToString("N"))).FullName;
  string after(string first,int number,int expected){
   var (path,now)=MainWindow.NextFile(Path.Combine(names,first),number);check(now==expected&&Path.GetDirectoryName(path)==names,"the number and the folder of the file after "+first+": "+path);return Path.GetFileName(path);
  }
  foreach(var (first,number,name) in new[]{("Easter.mp4",1,"Easter (2).mp4"),("Easter.mp4",2,"Easter (3).mp4"),("Concert (2025).mp4",1,"Concert (2025) (2).mp4"),("10.30 service.mp4",1,"10.30 service (2).mp4")})check(after(first,number,number+1)==name,"the file after "+first);
  File.WriteAllText(Path.Combine(names,"Easter (2).mp4"),"");Directory.CreateDirectory(Path.Combine(names,"Easter (3).mp4"));check(after("Easter.mp4",1,4)=="Easter (4).mp4","a name that is taken is left out");
  var most=after(new string('n',251)+".mp4",1,2);check(most.Length==255&&most.EndsWith("n (2).mp4",StringComparison.Ordinal),"a name as long as one can be");
  MainWindow.CheckRecordingWords(check);
 }

 /// <summary>What an MP4 says about each of its tracks: its kind, how long it is, and how many pictures or blocks of sound it holds.</summary>
 internal static List<(string Kind,double Seconds,uint Samples)> Tracks(string path){
  using var f=File.OpenRead(path);var found=new List<(string,double,uint)>();string kind="";double seconds=0;uint samples=0;
  byte[] at(long place,int count){var b=new byte[count];f.Position=place;f.ReadExactly(b);return b;}
  void walk(long from,long to){
   while(from+8<=to){
    var head=at(from,8);long size=BinaryPrimitives.ReadUInt32BigEndian(head);string name=Encoding.ASCII.GetString(head,4,4);int skip=8;
    if(size==1){size=(long)BinaryPrimitives.ReadUInt64BigEndian(at(from+8,8));skip=16;}else if(size==0)size=to-from;
    if(size<skip||from+size>to)throw new InvalidDataException("Broken MP4 structure at "+name);
    long body=from+skip;
    switch(name){
     case "moov" or "mdia" or "minf" or "stbl":walk(body,from+size);break;
     case "trak":(kind,seconds,samples)=("",0,0);walk(body,from+size);found.Add((kind,seconds,samples));break;
     case "hdlr" when kind=="":kind=Encoding.ASCII.GetString(at(body+8,4));break;
     case "mdhd":var v=at(body,32);bool wide=v[0]==1;
      seconds=(wide?BinaryPrimitives.ReadUInt64BigEndian(v.AsSpan(24)):BinaryPrimitives.ReadUInt32BigEndian(v.AsSpan(16)))/(double)BinaryPrimitives.ReadUInt32BigEndian(v.AsSpan(wide?20:12));break;
     case "stsz":samples=BinaryPrimitives.ReadUInt32BigEndian(at(body+8,4));break;
    }
    from+=size;
   }
  }
  walk(0,f.Length);return found;
 }

 /// <summary>A whole recording of the longest length, written by the real helper: small and only two pictures a second, so that it takes about a minute. At one a second a helper that forgets the rate would pass.
 /// It has to close, and one picture more is refused.</summary>
 internal static async Task<string> Longest(Action<bool,string> check,string folder){
  const int side=64,rate=2;int most=EncoderReady.LongestSeconds*rate;var path=Path.Combine(folder,"longest.mp4");var picture=new byte[side*3*side];Array.Fill(picture,(byte)90);var took=Stopwatch.StartNew();long growing;
  using(var writer=new Mp4Writer(path,AppPlaces.Helper("MediaEncoder"),side,side,rate)){
   await writer.Ready;check(writer.Left==most,"the longest recording is "+most+" pictures at two a second");
   await Task.Run(()=>{
    while(writer.Left>0){
     // At full speed. The queue counts a place as free a moment before it can be taken, and only one is taken out at a time, so two free places are one for certain. A slow computer may take its time.
     var wait=new SpinWait();Stopwatch? silent=null;
     while(writer.Room<Math.Min(2,writer.Left)){if((silent??=Stopwatch.StartNew()).Elapsed>TimeSpan.FromSeconds(20))throw new IOException("The recording helper stopped taking pictures at "+writer.Frames);wait.SpinOnce(-1);}
     if(writer.Left==1)Thread.Sleep(100);
     writer.SubmitCapturedFrame(picture);
    }
   });
   string refused="";try{writer.SubmitCapturedFrame(picture);}catch(IOException e){refused=e.Message;}
   check(refused==MainWindow.LongestReached&&writer.Frames==most,"one picture more was "+(refused==""?"taken":"refused with: "+refused));
   growing=RecordingRoom.Read(path,writer.Working)?.Length??0;await Task.Run(writer.Finish);
  }
  var tracks=Tracks(path);check(tracks.Count==1&&tracks[0].Kind=="vide"&&tracks[0].Samples==most&&Math.Abs(tracks[0].Seconds-EncoderReady.LongestSeconds)<.01,"the file of the longest recording: "+string.Join(", ",tracks));
  // On a drive that takes no large file its size is what counts, so it has to be seen while the helper has it open.
  long whole=new FileInfo(path).Length;check(growing>whole/2,"the size of the file while it was written: "+growing+" of "+whole);
  return FormattableString.Invariant($"{EncoderReady.LongestSeconds/3600} hours with {tracks[0].Samples} pictures written and closed by the recording helper in {took.Elapsed.TotalSeconds:0.0} s, {growing} of {whole} bytes seen before it was closed");
 }

 /// <summary>The recording helper of another version, and a start that is given up while the helper is still opening its file.</summary>
 internal static async Task Starts(Action<bool,string> check,string folder){
  string encoder=AppPlaces.Helper("MediaEncoder"),path=Path.Combine(folder,"other-version.mp4");
  // One of the version before would give up after an hour. It refuses this desk just as this one refuses the desk of that version.
  var start=new ProcessStartInfo{FileName=encoder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};AppPlaces.Prepare(start,"MediaEncoder");
  foreach(var part in new[]{path,"64","64","1","--ready=1:"+EncoderReady.NewToken()})start.ArgumentList.Add(part);
  using(var helper=Process.Start(start)!){
   helper.StandardInput.Close();var said=helper.StandardOutput.ReadToEndAsync();_=helper.StandardError.ReadToEndAsync();await helper.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
   check(helper.ExitCode==2&&await said==""&&!File.Exists(path),"a desk of another version was not refused: "+helper.ExitCode);
  }
  path=Path.Combine(folder,"given-up.mp4");var given=new Mp4Writer(path,encoder,64,64,1);
  async Task until(Func<bool> done,string what){for(var waited=Stopwatch.StartNew();!done();await Task.Delay(1))check(waited.Elapsed<TimeSpan.FromSeconds(20),what);}
  await until(()=>File.Exists(given.Working),"the helper opens its file");given.Abandon();await until(()=>!File.Exists(given.Working),"a start that was given up left its file behind");check(!File.Exists(path),"a start that was given up made a recording");
  // Stopped before the first picture. Nothing is lost, also when the guard looks once more after the helper has gone.
  path=Path.Combine(folder,"no-picture.mp4");var none=new Mp4Writer(path,encoder,64,64,1);await none.Ready;var guard=none.ArmSafety();string end="";try{none.Finish();}catch(IOException e){end=e.Message;}
  await until(()=>!File.Exists(none.Working),"a recording without a picture left its file behind");await Task.Delay(100);
  check(end==RecordingDestination.NoFrames&&!guard.Lost&&!File.Exists(path),"a stop before the first picture: "+end+" "+guard.Receipt.Loss);
 }
}

public partial class MainWindow{
 /// <summary>What is said about recordings has a translation everywhere, and every text keeps its places for numbers and names in every language.</summary>
 internal static void CheckRecordingWords(Action<bool,string> check){
  var texts=RecordingLimitPhrases.Split('\n').Concat(CaptureSoundPhrases.Split('\n')).Select(line=>line.Trim('\r').Split('|')).ToArray();check(texts.Length>40&&texts.All(p=>p.Length==5&&p.All(t=>t.Trim()==t&&t!="")&&p.Skip(1).All(t=>t!=p[0])),"a text about recordings is not translated");
  foreach(var id in new[]{"es","fr","de","pt"}){
   var said=ReadPhrases(id);
   foreach(var text in texts.Select(p=>p[0]).Concat([LongestReached,DriveFull,FileFull,EndsSoon,FullSoon,NoRoom,RecordingCanceled,RecordingDestination.NoFrames,InputGone,"Check recording","Check stream","Recording","Streaming"]))check(said.TryGetValue(text,out var t)&&t!=text,id+": "+text);
   foreach(var (text,t) in said)check(SamePlaces(text,t),id+": the places in "+t);
  }
  // A reason comes from another part of the program, often with a path, a number or the system's own words after it. Those stay as they are, and so does a reason nobody knows.
  var spoken=words;
  try{
   words=ReadPhrases("de");
   foreach(var (said,expected) in new[]{
    ("MP4 encoder unavailable","Der MP4-Encoder ist nicht verfügbar"),
    ("MP4 finalization failed: 0x80070070: at end","Die MP4-Datei ließ sich nicht abschließen: 0x80070070: at end"),
    ("The recording helper ended before its file was open. Try again. (3)","Das Aufnahmemodul endete, bevor seine Datei offen war. Noch einmal versuchen. (3)"),
    (@"A file appeared at the recording destination. The completed recording is at D:\At rest: 1 (2).mp4",@"Am Aufnahmeziel ist eine andere Datei aufgetaucht. Die vollständige Aufnahme liegt unter D:\At rest: 1 (2).mp4"),
    (@"AVI finalization failed; partial retained at D:\a.partial: Synthetic",@"Die AVI-Datei ließ sich nicht abschließen. Das Aufgenommene liegt unter D:\a.partial: Synthetic"),
    ("Synthetic: a reason at all (1)","Synthetic: a reason at all (1)"),("Die Aufnahmegrenze ist erreicht","Die Aufnahmegrenze ist erreicht"),("","")})check(Reason(said)==expected,"a reason in German: "+Reason(said));
   check(Reason(new IOException(InputGone))==T(InputGone)&&T(InputGone)!=InputGone,"the reason for an input that is gone");words=ReadPhrases("");check(Reason("MP4 finalization failed: 3")=="MP4 finalization failed: 3","a reason in English");
  }finally{words=spoken;}
  check(SamePlaces("{0} min left","Noch {0} min")&&SamePlaces("{0} is saved. It goes on in {1}.","{1} folgt auf {0}.")&&SamePlaces("Capture","Aufnahme"),"a good translation");
  foreach(var slip in new[]{"Noch min","Noch {1} min","Noch {0 min","Noch {0} min {1}","Noch {} min"})check(!SamePlaces("{0} min left",slip),"a slip in a church's own translation: "+slip);
 }
 /// <summary>
 /// What is said about a recording can take more room than its running time: its last minutes, a drive that is almost full, a start that came to nothing. On the toolbar as it is now, in every language.
 /// </summary>
 async Task VerifyCaptureWords(string screen,Action<bool,string> check,Action<FrameworkElement,FrameworkElement,string> contained,bool pictures){
  var spoken=words;var muted=audioInput.Muted;var text=(TextBlock)((StackPanel)liveTool!.Content).Children[1];var almost=new RecordingRoom(()=>new(RecordingRoom.Reserve+1000));await almost.Asked;
  try{
   foreach(var id in new[]{"","es","fr","de","pt"}){
    UseLanguage(id);
    void fits(string expected,string what){
     FitToolbar(ActualWidth);UpdateLayout();what=screen+", "+what+(id==""?"":" in "+id);
     check(text.Text==expected&&text.IsVisible&&text.ActualWidth+text.Margin.Left+text.Margin.Right+1>=text.DesiredSize.Width,FormattableString.Invariant($"{what}: {text.Text} {text.ActualWidth:0}/{text.DesiredSize.Width:0}"));
     contained(liveTool,toolbarShell!,what);contained(healthTool!,toolbarShell!,what+", health");contained(text,liveTool,what+", words");
     if(pictures&&id is "" or "fr")SaveWhole("studio-capture-"+(id==""?"en":id)+"-"+string.Concat(what.Split(", ")[1].TakeWhile(c=>c!=' '))+".png");
    }
    recorder=new StopRecorder(8,-1){Longest=659*captureFps};SetCaptureStatus(true,true,new TimeSpan(3,50,1));fits(T("Streaming")+"  "+T("Recording")+"  "+string.Format(T("{0} min left"),10),"minutes left");
    recorder=new StopRecorder(8,-1);recordingRoom=almost;SetCaptureStatus(true,true,new TimeSpan(3,50,1));fits(T("Streaming")+"  "+T("Recording")+"  3:50:01  "+T("Low space"),"space");
    // No sound, although it was chosen for both: beside another warning only the word, else its length. Then only the stream lacks it. Then the input is muted on purpose.
    var sent=new StreamRoute(new StreamDestination("Alpha","unused")){Level=SoundLevelChecks.AnHour};streamRoutes.Add(sent);recordingLevel=SoundLevelChecks.AnHour;
    SetCaptureStatus(true,true,new TimeSpan(3,50,1));fits(T("Streaming")+"  "+T("Recording")+"  "+T("Low space")+"  "+T("No sound"),"crowd");recordingRoom=null;
    SetCaptureStatus(true,true,new TimeSpan(3,50,1));fits(T("Recording + streaming")+"  "+string.Format(T("No sound for {0}"),"1:05:22"),"silence");recordingLevel=null;
    SetCaptureStatus(true,true,new TimeSpan(3,50,1));fits(T("Streaming")+"  "+T("No sound")+"  "+T("Recording")+"  3:50:01","apart");sent.Level=recordingLevel=new(input:true);audioInput.Muted=true;
    SetCaptureStatus(true,true,new TimeSpan(3,50,1));fits(T("Recording + streaming")+"  3:50:01  "+T("Input muted"),"muted");audioInput.Muted=muted;recordingLevel=null;streamRoutes.Clear();
    recorder=null;recordingRoom=null;recordingNotes.Add(new("Recording did not start","Synthetic reason",DateTime.Now));SetCaptureStatus(false,true,TimeSpan.Zero);fits(T("Streaming")+"  "+T("Recording did not start"),"note");
    ForgetCaptureNotes();
   }
  }finally{words=spoken;recorder=null;recordingRoom=null;almost.Dispose();recordingLevel=null;streamRoutes.Clear();audioInput.Muted=muted;ForgetCaptureNotes();}
 }
 /// <summary>
 /// The same in Sunday view, in its own bar, in a usual window and in the smallest one: nothing of it is cut, also when everything is said at once, and the way back to the full view stays beside it.
 /// </summary>
 async Task VerifySundayCapture(Func<Task> settle,Action<bool,string> check,Action<FrameworkElement,FrameworkElement,string> contained){
  var spoken=words;var muted=audioInput.Muted;double width=Width;var text=sundayCapture!;var back=Within<Button>(sundayBar!).Single(b=>Equals(b.Content,"Full view"));
  var almost=new RecordingRoom(()=>new(RecordingRoom.Reserve+1000));await almost.Asked;var lost=new CaptureStop(0,1,1,1,0,0,CaptureEnd.NoRoom);
  StreamRoute[] two(CaptureStop? stop)=>[..new[]{"Alpha","Beta"}.Select(name=>new StreamRoute(new(name,"rtmp://127.0.0.1:9/live/synthetic")){Connecting=stop==null,Stop=stop})];
  try{
   foreach(int wide in new[]{1440,1060}){
    Width=wide;await settle();
    foreach(var id in new[]{"","es","fr","de","pt"}){
     UseLanguage(id);
     void reads(string expected,string what){
      UpdateLayout();what="Sunday view at "+wide+", "+what+(id==""?"":" in "+id);
      var all=new TextBlock{Text=text.Text,FontFamily=text.FontFamily,FontSize=text.FontSize,FontWeight=text.FontWeight,TextWrapping=text.TextWrapping,LineHeight=text.LineHeight,LineStackingStrategy=text.LineStackingStrategy};
      TextOptions.SetTextFormattingMode(all,TextFormattingMode.Display);all.Measure(new Size(text.TextWrapping==TextWrapping.NoWrap?double.PositiveInfinity:text.ActualWidth,double.PositiveInfinity));
      check(text.Text==expected&&text.IsVisible&&all.DesiredSize.Width<=text.ActualWidth+1&&all.DesiredSize.Height<=text.ActualHeight+1,FormattableString.Invariant($"{what}: {text.Text} {all.DesiredSize.Width:0}x{all.DesiredSize.Height:0} in {text.ActualWidth:0}x{text.ActualHeight:0}"));
      contained(text,sundayBar!,what);contained(back,sundayBar!,what+", Full view");
     }
     SetCaptureStatus(true,true,new TimeSpan(3,50,1));reads(T("Recording + streaming")+"  3:50:01","both");
     // No sound for both, then only for the stream. Then the input is muted on purpose.
     var sent=new StreamRoute(new StreamDestination("Alpha","unused")){Level=SoundLevelChecks.AnHour};streamRoutes.Add(sent);recordingLevel=SoundLevelChecks.AnHour;
     SetCaptureStatus(true,true,new TimeSpan(3,50,1));reads(T("Recording + streaming")+"  "+string.Format(T("No sound for {0}"),"1:05:22"),"no sound");recordingLevel=null;
     SetCaptureStatus(true,true,new TimeSpan(3,50,1));reads(T("Streaming")+"  "+T("No sound")+"  "+T("Recording")+"  3:50:01","no sound in the stream");sent.Level=recordingLevel=new(input:true);audioInput.Muted=true;
     SetCaptureStatus(true,true,new TimeSpan(3,50,1));reads(T("Recording + streaming")+"  3:50:01  "+T("Input muted"),"the input is muted");audioInput.Muted=muted;recordingLevel=null;streamRoutes.Clear();
     recorder=new StopRecorder(8,-1);recordingRoom=almost;recordingNotes.Add(new("Check recording","Synthetic reason",DateTime.Now));streamRoutes.AddRange(two(null));
     SetCaptureStatus(true,true,new TimeSpan(3,50,1));reads(T("Streaming")+" 0/2  "+T("Recording")+"  3:50:01  "+T("Low space")+"  "+T("Check recording"),"everything about the recording");
     if(wide==1060&&id is "" or "fr")SaveWhole("studio-sunday-capture-"+(id==""?"en":id)+"-"+wide+".png");
     recordingLevel=SoundLevelChecks.AnHour;SetCaptureStatus(true,true,new TimeSpan(3,50,1));reads(T("Streaming")+" 0/2  "+T("Recording")+"  "+T("Low space")+"  "+T("No sound")+"  "+T("Check recording"),"everything about the recording, and no sound");recordingLevel=null;
     streamRoutes.Clear();streamRoutes.AddRange(two(lost));SetCaptureStatus(true,false,new TimeSpan(3,50,1));reads(T("Recording")+"  3:50:01  "+T("Low space")+"  "+T("Check stream")+"  "+T("Check recording"),"everything at once");
     recorder=null;recordingRoom=null;streamRoutes.Clear();ForgetCaptureNotes();SetCaptureStatus(false,false,TimeSpan.Zero);UpdateLayout();check(!text.IsVisible&&text.Text=="","Sunday view has nothing to say");
    }
   }
  }finally{words=spoken;recorder=null;recordingRoom=null;almost.Dispose();recordingLevel=null;streamRoutes.Clear();audioInput.Muted=muted;ForgetCaptureNotes();SetCaptureStatus(false,false,TimeSpan.Zero);Width=width;await settle();}
 }

 /// <summary>The longest file, and a recording in several files. For --long-recording.</summary>
 async Task<string> VerifyLongRecording(){
  string parts=await VerifyRecordingParts();
  return await LongRecordingChecks.Longest((ok,what)=>{if(!ok)throw new InvalidOperationException("Long recording check failed. "+what);},Directory.CreateDirectory(VerificationFiles.Folder).FullName)+". "+parts;
 }

 /// <summary>
 /// The desk's own recordings with the real helper and real files, small ones at four pictures a second, so that a busy computer has more than a second before one is too late.
 /// Their drive says what a check wants. A made-up stream runs beside them all the time and must never notice. And the way back.
 /// </summary>
 sealed class TapeDesk{
  internal const long Plenty=500_000_000_000;
  readonly MainWindow desk;readonly Action back;readonly bool dark;int number,asked;string? about;Func<string?,RecordingRoom.Look?> says=_=>new(Plenty);
  internal readonly RouteDesk At;internal readonly string Folder;
  /// <summary>What the drive says about the file that is being written. It is null before there is one.</summary>
  internal Func<string?,RecordingRoom.Look?> Says{set=>Volatile.Write(ref says,value);}
  /// <summary>As much as the reserve and so many seconds of the running quality.</summary>
  internal long Room(double seconds,bool mp4=true)=>RecordingRoom.Reserve+(long)(seconds*desk.RecordingRate(mp4));
  internal void Free(double seconds,bool mp4=true){long bytes=Room(seconds,mp4);Says=_=>new(bytes);}
  internal int Asked=>Volatile.Read(ref asked);internal string? About=>Volatile.Read(ref about);
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Recording check failed. "+what);}
  internal TapeDesk(MainWindow desk){
   this.desk=desk;check(desk.verify&&desk.recorder==null&&!desk.recordingOpening&&!desk.recordingEnding&&desk.nextFile==null&&desk.streamRoutes.Count==0,"an idle verification window is needed");
   var quality=(desk.captureWidth,desk.captureHeight,desk.captureFps);var kept=(desk.lastRecording,desk.lastRecordStop,desk.cueRecording,desk.recordingTarget,desk.recordingKey);var bar=desk.sundayCapture;
   var seams=(desk.askDrive,desk.askDriveEvery,desk.longestRecording,desk.nextFileAhead,desk.beforeNextFile);
   check(seams.askDrive==(Func<string,string?,RecordingRoom.Look?>)RecordingRoom.Read&&seams.askDriveEvery==RecordingRoom.Every&&seams.longestRecording==EncoderReady.LongestSeconds&&seams.nextFileAhead==60,"what the desk itself uses");
   // A new desk starts black. The checks ask for black themselves, so they need a picture to begin with.
   dark=desk.engine.State.AudienceBlack;if(dark)desk.engine.Blackout();
   back=()=>{
    (desk.captureWidth,desk.captureHeight,desk.captureFps)=quality;(desk.lastRecording,desk.lastRecordStop,desk.cueRecording,desk.recordingTarget,desk.recordingKey)=kept;
    desk.sundayCapture=bar;(desk.askDrive,desk.askDriveEvery,desk.longestRecording,desk.nextFileAhead,desk.beforeNextFile)=seams;
   };
   Folder=Directory.CreateDirectory(Path.Combine(VerificationFiles.Folder,"tapes-"+Guid.NewGuid().ToString("N"))).FullName;At=new RouteDesk(desk);
   (desk.captureWidth,desk.captureHeight,desk.captureFps)=(64,36,4);desk.sundayCapture=SundayCaptureText();desk.askDriveEvery=TimeSpan.FromMilliseconds(40);
   desk.askDrive=(_,working)=>{Volatile.Write(ref about,working);Interlocked.Increment(ref asked);return Volatile.Read(ref says)(working);};
  }
  internal async Task Close(){
   if(desk.recorder!=null||desk.recordingStart!=null)desk.StopRecording();await desk.recordingFinalize;for(int i=0;i<500&&(desk.nextFile!=null||desk.recordingOpening);i++)await Task.Delay(20);back();await At.Close();if(desk.engine.State.AudienceBlack!=dark)desk.engine.Blackout();
  }
  /// <summary>Waits while the stream beside goes on: a picture for each of the recording, and one more. None may be missing.</summary>
  internal async Task Until(Func<bool> done,string what){
   int seen=-1;await At.Until(()=>{if(desk.recorder is {} now&&now.Frames!=seen){seen=now.Frames;At.Pictures(1);}return done();},what+" ("+desk.state.Text+")");At.Pictures(1);At.Whole(At.Beta);
  }
  internal string NewPath(string kind="mp4")=>Path.Combine(Folder,"tape-"+ ++number+"."+kind);
  internal async Task Begin(string path,bool sound=false){desk.BeginRecording(path,false,sound,At.Run.Target);await Until(()=>!desk.recordingOpening,"the start of a recording");}
  internal async Task<IProgramRecorder> Running(string kind="mp4",bool sound=false){
   await Begin(NewPath(kind),sound);check(desk.recorder!=null,"the recording started: "+desk.state.Text);var made=desk.recorder!;await Pictures(made,2);check(desk.recorder!=null,"it goes on: "+desk.state.Text);return made;
  }
  /// <summary>A recording into a file that is only made up, on the real clock.</summary>
  internal void Pretend(StopRecorder made){
   string path=NewPath();desk.recordingKey=new object();desk.lastRecording=null;desk.lastRecordStop=null;desk.recordingPath=path;desk.recordingFiles=(path,1,1);desk.recordingBefore=TimeSpan.Zero;desk.recordingParts=Task.FromResult(true);
   desk.nextFileFrom=0;desk.noNextFile=null;desk.recordingNotes.Clear();desk.recordSurface=new Surface(false){Bus=desk.media,LiveFrame=desk.CurrentInput};desk.recorder=made;
   var guard=desk.recordingWatch=new CaptureWatch(desk.captureFps,()=>{});made.Offer=guard.Offer;desk.ObserveCaptureControls();
   desk.captureClock.Restart();desk.recordTimer.Interval=TimeSpan.FromMilliseconds(1000d/desk.captureFps);desk.recordTimer.Start();
  }
  /// <summary>So many pictures more, unless it ends or goes on in a new file.</summary>
  internal async Task Pictures(IProgramRecorder writer,int count){int to=writer.Frames+count;await Until(()=>!ReferenceEquals(desk.recorder,writer)||writer.Frames>=to,"more pictures");}
  /// <summary>The end of the recording and of its closing. True if it is whole.</summary>
  internal async Task<bool> Over(string what){await Until(()=>desk.recorder==null,what);var end=desk.recordingFinalize;await Until(()=>end.IsCompleted,"the closing after "+what);return await end;}
  internal Task<bool> Stopped(string what){desk.EndRecording();return Over(what);}
  /// <summary>What the Capture button says. Sunday view, where the toolbar is put away, says the same, or nothing if there is nothing to say.</summary>
  internal string Label(){
   string said=desk.CaptureLabel();var bar=desk.sundayCapture!;
   check(said==T("Capture")?bar.Visibility==Visibility.Collapsed:bar.Visibility==Visibility.Visible&&bar.Text==said&&Equals(bar.ToolTip,desk.captureToolbarLabel),"Sunday view says '"+bar.Text+"' and the toolbar '"+said+"'");return said;
  }
  internal HealthItem Row()=>desk.HealthRows().Single(r=>r.Name=="Recording");
  internal List<MenuItem> Menu(){var menu=new ContextMenu();desk.FillCaptureMenu(menu);return menu.Items.OfType<MenuItem>().ToList();}
  /// <summary>The files of one recording: the chosen one, then "(2)" and so on. Each is closed, starts at its own beginning and holds all of its pictures, and sound for as long.</summary>
  internal void Files(string first,bool sound,params IProgramRecorder[] parts){
   for(int i=0;i<parts.Length;i++){
    var path=i==0?first:Path.Combine(Folder,Path.GetFileNameWithoutExtension(first)+" ("+(i+1)+").mp4");double seconds=parts[i].Frames/(double)desk.captureFps;
    var tracks=LongRecordingChecks.Tracks(path);string found=Path.GetFileName(path)+" with "+parts[i].Frames+" pictures: "+string.Join(", ",tracks);
    check(tracks.Count==(sound?2:1)&&tracks.Single(t=>t.Kind=="vide") is var video&&video.Samples==parts[i].Frames&&Math.Abs(video.Seconds-seconds)<.01,found);
    if(sound)check(Math.Abs(tracks.Single(t=>t.Kind=="soun").Seconds-seconds)<.1,found);
   }
   check(Directory.GetFiles(Folder,Path.GetFileNameWithoutExtension(first)+"*").Length==parts.Length,"the files of "+first+": "+string.Join(", ",Directory.GetFiles(Folder).Select(Path.GetFileName)));
  }
 }

 async Task<string> VerifyRecordingLimits(){
  static void check(bool ok,string what){if(!ok)throw new InvalidOperationException("Recording limit check failed. "+what);}
  var tape=new TapeDesk(this);var at=tape.At;const string stream="Streaming",tapeRuns="Recording";
  // Ended by itself for this reason: whole, saved, said at every place, and no fault.
  async Task limited(IProgramRecorder writer,string path,string reason,string extra=""){
   check(await tape.Over(reason)&&!RecordingInterrupted&&RecordingLimit==reason&&recordingRoom==null,"the end by itself is a whole recording: "+state.Text);
   check(state.Text==T("Recording saved")+": "+path+"    "+T(reason),"what is said afterwards: "+state.Text);
   if(writer is Mp4Writer)tape.Files(path,false,writer);else check(new FileInfo(path).Length>writer.Frames*(long)captureWidth*captureHeight*3,"its AVI file");
   string why=T(reason)+". "+T("The recording up to then is saved.")+extra;
   check(tape.Label()==T(stream)+"  "+T("Recording ended")&&(captureToolbarLabel??"").EndsWith(why,StringComparison.Ordinal),"what the Capture button says: "+captureToolbarLabel);
   check(tape.Row() is var row&&row.Value==T("Ended by itself")&&row.Detail.EndsWith(why,StringComparison.Ordinal)&&row.Ink==Warn,"what the status window says: "+row.Value+", "+row.Detail);
   check(tape.Menu()[0].Header is TextBlock words&&words.Text.StartsWith(T("Recording ended"),StringComparison.Ordinal)&&words.Text.EndsWith(why,StringComparison.Ordinal),"what the menu says");
   check(tape.Label()==T(stream)&&tape.Row().Value==T("Ended by itself"),"once the operator has opened the menu: "+CaptureLabel());
   check(cueRecording!=null,"a whole recording takes no permission away");
  }
  async Task silent(string what){await Task.Delay(60);int asked=tape.Asked;await Task.Delay(200);check(tape.Asked==asked,"the drive is still asked after "+what);}
  try{
   cueRecording=new(tape.Folder,false,at.Run.Target);await at.Start(at.Run,at.Beta);await at.Answered(at.Beta);at.Pictures(2);
   await LongRecordingChecks.Starts(check,tape.Folder);

   // The longest file, here four seconds, and no other can be opened. Then the recording ends with it. The desk says so from the last ten minutes on, and why.
   longestRecording=4;beforeNextFile=_=>throw new IOException("Synthetic refusal.");var writer=await tape.Running();string path=recordingPath!,no=T("No new file could be opened")+": Synthetic refusal.";
   await tape.Until(()=>state.Text==no+" "+T(EndsSoon),"what is said if no new file can be opened");
   check(tape.Label()==T(stream)+"  "+T(tapeRuns)+"  "+T("Less than 1 min left")&&(captureToolbarLabel??"").Contains("    0:0")&&captureToolbarLabel!.EndsWith(no+" "+T(EndsSoon),StringComparison.Ordinal),"the last minute: "+captureToolbarLabel);
   check(tape.Row() is var last&&last.Ink==Warn&&last.Detail.Contains(string.Format(T("{0} GB free"),"500"))&&last.Detail.EndsWith(no+" "+T(EndsSoon),StringComparison.Ordinal),"the status window in the last minute: "+tape.Row().Detail);
   await limited(writer,path,LongestReached," "+no);check(writer.Frames+writer.Left==16,"four seconds are 16 pictures, not "+(writer.Frames+writer.Left));await silent("the end");
   longestRecording=EncoderReady.LongestSeconds;beforeNextFile=_=>{};

   // The drive fills up while it runs. Said once beforehand, once more in the last minute, then the end. A new file would not help, so there is none.
   writer=await tape.Running();path=recordingPath!;
   check(writer.Frames+writer.Left==EncoderReady.LongestSeconds*captureFps&&recordingNotes.Count==0&&tape.Label().StartsWith(T("Recording + streaming")+"  0:0",StringComparison.Ordinal)&&state.Text==T(tapeRuns)+"    36p    4 fps    "+T("silent"),"a new recording with plenty of room: "+CaptureLabel()+", "+state.Text);
   await tape.Until(()=>tape.About==writer.Working,"a question about the file that is being written");
   tape.Free(590);await tape.Until(()=>state.Text==T(FullSoon),"the warning");
   check(tape.Label() is var low&&low.StartsWith(T(stream)+"  "+T(tapeRuns)+"  0:0",StringComparison.Ordinal)&&low.EndsWith("  "+T("Low space"),StringComparison.Ordinal)&&recorder==writer,"low space: "+CaptureLabel());
   state.Text="Another message";await tape.Pictures(writer,2);check(state.Text=="Another message","the warning came twice");
   tape.Free(30);await tape.Until(()=>state.Text==T(FullSoon),"the warning in the last minute");tape.Free(0);await limited(writer,path,DriveFull);

   // A drive with room that takes no larger file. Without a new one the file is closed below that size. How long that takes depends on the pictures, so the running time stays in sight.
   tape.Says=_=>new(TapeDesk.Plenty,RecordingRoom.SmallFiles);beforeNextFile=_=>throw new IOException("Synthetic refusal.");writer=await tape.Running();path=recordingPath!;
   check(state.Text.EndsWith(T("This drive takes no file over 4 GB, so the recording goes on in new files."),StringComparison.Ordinal),"what is said at the start on such a drive: "+state.Text);
   long length=RecordingRoom.SmallFiles-tape.Room(50);tape.Says=_=>new(TapeDesk.Plenty,RecordingRoom.SmallFiles,length);await tape.Until(()=>state.Text==no+" "+T(EndsSoon),"the warning about the file");
   check(tape.Label() is var full&&full.StartsWith(T(stream)+"  "+T(tapeRuns)+"  0:0",StringComparison.Ordinal)&&full.EndsWith("  "+T("Check recording"),StringComparison.Ordinal),"the largest file is almost reached: "+CaptureLabel());
   tape.Says=_=>new(TapeDesk.Plenty,RecordingRoom.SmallFiles,RecordingRoom.SmallFiles-100);await limited(writer,path,FileFull," "+no);beforeNextFile=_=>{};

   // An AVI has a rate of its own. At this size it is the lower one, so it still goes on where an MP4 would end.
   tape.Says=_=>new(TapeDesk.Plenty);writer=await tape.Running("avi");path=recordingPath!;tape.Says=_=>new(RecordingRoom.Reserve+15_000);await tape.Until(()=>state.Text==T(FullSoon),"the warning for an AVI");
   await tape.Pictures(writer,2);check(recorder==writer&&tape.Menu().All(item=>!Equals(item.Header,T("Continue in a new file"))),"an AVI goes on, in one file");tape.Free(0);await limited(writer,path,DriveFull);
   // The real drive, asked as the desk asks it. The file is seen growing while it is written.
   var made=askDrive;askDrive=RecordingRoom.Read;writer=await tape.Running("avi");await tape.Until(()=>recordingRoom?.Last is {Free:>0} real&&real.Length>64*36*3,"the size of a file that is being written");
   // A slide can start one while the operator is still choosing a file. Then there is one, and no second one begins.
   string second=tape.NewPath();state.Text="";BeginRecording(second,false,false,at.Run.Target);await tape.Pictures(writer,1);
   check(ReferenceEquals(recorder,writer)&&!recordingOpening&&!File.Exists(second)&&state.Text==T(tapeRuns),"a start by hand while one runs: "+state.Text);
   check(await tape.Stopped("a normal stop"),"an AVI on the real drive: "+state.Text);askDrive=made;check(!RecordingBusy(),"nothing is in the way of the next start");

   // A drive that does not answer delays nothing and ends nothing. What it says too late is nobody's any more.
   using(var gate=new ManualResetEventSlim()){
    tape.Says=_=>{gate.Wait(TimeSpan.FromSeconds(20));return new(0);};writer=await tape.Running();await tape.Pictures(writer,3);
    check(recorder==writer&&recordingRoom is {Last:null}&&RecordingEndsSoon()==null&&RecordingFree()=="","a drive without an answer");
    EndRecording();gate.Set();check(await tape.Over("a normal stop")&&RecordingLimit==null&&!RecordingInterrupted&&state.Text==T("Recording saved")+": "+recordingPath&&tape.Label()==T(stream),"a stop by hand is no limit: "+state.Text);await silent("a stop");
   }

   // Too little room in plain numbers, at the best quality: for an MP4 less than a minute, for an AVI less than a whole one, since a minute of it takes far more than that.
   var tapeQuality=(captureWidth,captureHeight,captureFps,recordingWithAudio);(captureWidth,captureHeight,captureFps,recordingWithAudio)=(1920,1080,30,true);
   try{
    bool tight(long free,bool mp4)=>NoRoomFor(new(free),mp4);check(!tight(390_960_000,true)&&tight(390_959_999,true)&&!tight(2_100_000_000,false)&&tight(2_099_999_999,false),"room for a start at the best quality");
    check(FolderRoom(null)==(T("Recording folder is unavailable. Choose it again."),true)&&FolderRoom(new(390_959_999))==(T(NoRoom),true)&&FolderRoom(new(TapeDesk.Plenty))==("",false)
     &&FolderRoom(new(RecordingRoom.Reserve+25*60*1_516_000L))==(string.Format(T("Room for at least {0} min."),25),false),"what the window for slides says about its folder");
   }finally{(captureWidth,captureHeight,captureFps,recordingWithAudio)=tapeQuality;}

   // Before the start: less than a minute is refused and leaves nothing. The older file stays. A slide gets the same answer and keeps its permission. All of it can still be seen later.
   void refused(string what){
    string why=T("Recording did not start")+": "+T(NoRoom);check(recorder==null&&state.Text==why&&cueRecording!=null&&recordingNotes.Count==1,what+": "+state.Text);
    check(tape.Label()==T(stream)+"  "+T("Recording did not start")&&captureToolbarLabel!.EndsWith(T(NoRoom),StringComparison.Ordinal),what+", the Capture button: "+captureToolbarLabel);
    check(tape.Row() is var row&&row.Value==T("Did not start")&&row.Detail.EndsWith(T(NoRoom),StringComparison.Ordinal)&&row.Ink==Warn,what+", the status window: "+tape.Row().Detail);
    check(tape.Menu()[0].Header is TextBlock words&&words.Text.EndsWith(T(NoRoom),StringComparison.Ordinal)&&tape.Label()==T(stream),what+", the menu");
   }
   tape.Free(59);path=tape.NewPath();await tape.Begin(path);refused("a start without room");await tape.Until(()=>Directory.GetFiles(tape.Folder,Path.GetFileName(path)+"*").Length==0,"a folder without remains");await silent("a refused start");
   tape.Free(59,mp4:false);path=tape.NewPath("avi");File.WriteAllText(path,"An older file");await tape.Begin(path);refused("an AVI without room");check(File.ReadAllText(path)=="An older file"&&Directory.GetFiles(tape.Folder,Path.GetFileName(path)+"*").Length==1,"a refused AVI replaced an older file");
   tape.Free(59);state.Text="";engine.Execute(new CueAction(ActionKind.StartRecording));await tape.Until(()=>state.Text!=""&&!recordingOpening&&state.Text!=T("Starting recording…"),"the answer to a slide");refused("a slide's start without room");
   // A stream asked for at the same time does not wait for a recording that will not come.
   var together=new CaptureStart();BeginRecording(tape.NewPath(),false,false,at.Run.Target,together:together);await tape.Until(()=>!recordingOpening,"the refusal beside a stream that has not begun");
   check(recorder==null&&!together.Moment.IsCompleted,"the refusal waited for the stream");together.StreamBegan(1);check(together.Moment.Result==null,"a refused recording said that it was ready");
   // Some minutes are said. So is one that will hardly last. The next start takes the note about the one before away.
   tape.Free(25*60+1);await tape.Running();check(state.Text.EndsWith("    "+string.Format(T("Room for at least {0} min."),25),StringComparison.Ordinal)&&recordingNotes.Count==0,"room for some minutes: "+state.Text);check(await tape.Stopped("a normal stop"),"a short recording: "+state.Text);
   tape.Free(61);writer=await tape.Running();check(state.Text.EndsWith("    "+T(FullSoon),StringComparison.Ordinal),"room for one minute: "+state.Text);
   // Lost at the same moment. Then that is what is said, and not that it is whole.
   tape.Says=_=>new(0);recordTimer.Stop();recordingWatch!.Fail(CaptureLoss.Source);await at.Until(()=>recordingRoom!.Last?.Free==0,"the answer");KeepRecordingLimits();
   check(!await tape.Over("the end of a lost recording")&&RecordingInterrupted&&recordingNotes.Count==0&&state.Text.StartsWith(T("Recording stopped early"),StringComparison.Ordinal),"a lost recording was called whole: "+state.Text);
   check(tape.Label()==T(stream)+"  "+T("Check recording")&&tape.Row().Ink==Bad,"a lost recording beside a stream: "+CaptureLabel());

   // It ends by itself, but another file has appeared at its place. Nothing is replaced, everything recorded stays under its working name, and nobody is told that it is saved.
   tape.Says=_=>new(TapeDesk.Plenty);writer=await tape.Running();path=recordingPath!;string left=writer.Working!;File.WriteAllText(path,"Another file");tape.Free(0);
   check(!await tape.Over("the end of a recording whose place is taken")&&RecordingInterrupted&&recordingNotes.Count==0&&File.ReadAllText(path)=="Another file","a recording that could not be closed was called whole: "+state.Text);
   check(state.Text.Contains(left)&&tape.Label()==T(stream)+"  "+T("Check recording")&&!captureToolbarLabel!.Contains(T("The recording up to then is saved.")),"what is said about it: "+captureToolbarLabel+", "+state.Text);
   await Task.Delay(300);check(LongRecordingChecks.Tracks(left) is [{Kind:"vide"} rest]&&rest.Samples==writer.Frames,"the pictures that are left");

   // The file is closed away from the window. However long that takes, the stream goes on. Until it is closed, nothing says that it is saved.
   using(var gate=new ManualResetEventSlim()){
    var slow=new StopRecorder(int.MaxValue,-1){Longest=2+CaptureStop.Most,Finishing=()=>gate.Wait(TimeSpan.FromSeconds(5))};recordingKey=new object();lastRecording=null;lastRecordStop=null;recordingFiles=(tape.NewPath(),1,1);recordingParts=Task.FromResult(true);
    recordSurface=new Surface(false){Bus=media,LiveFrame=CurrentInput};recorder=slow;var guard=recordingWatch=new CaptureWatch(captureFps,()=>{},time:at.Clock);slow.Offer=guard.Offer;ObserveCaptureControls();
    at.Pictures(9);check(recorder==null&&recordingEnding&&!slow.Finished&&tape.Label()==T(stream)&&tape.Menu().All(item=>item.Header is not TextBlock),"the end by itself while its file closes slowly");at.Pictures(10);at.Whole(at.Beta);check(recordingEnding&&RecordingBusy()&&state.Text==T("Wait until the last recording is closed."),"the closing stopped the window, or a start did not wait for it: "+state.Text);
    gate.Set();check(await tape.Over("the slow end")&&slow.Finished&&slow.Frames==2&&tape.Label()==T(stream)+"  "+T("Recording ended"),"after the slow end: "+state.Text+", "+CaptureLabel());
   }
   // The reasons on one long recording: again only in the last minute, and then only after a minute without any.
   var long_=new StopRecorder(int.MaxValue,-1);recorder=long_;recordingSaid.Clear();recordingSaidAt=0;noNextFile=null;
   try{
    async Task<bool> says(double seconds){
     tape.Free(seconds);long bytes=tape.Room(seconds);await at.Until(()=>recordingRoom!.Last?.Free==bytes,"the answer");state.Text="";KeepRecordingLimits();return state.Text==T(FullSoon);
    }
    recordingRoom=new RecordingRoom(()=>askDrive("",null),askDriveEvery);
    check(await says(590)&&!await says(580)&&await says(59)&&!await says(58)&&!await says(590)&&!await says(1e6)&&!await says(590),"each reason is said once, and once more in the last minute");
    await says(1e6);for(int i=0;i<=60*captureFps;i++)long_.Pictures.Add([]);await says(1e6);check(await says(590),"after a minute without a reason the next one is new");
    // Two minutes before a file is full, room for ten is still too little if the recording goes on in a new one. If it ends with this file, that is what counts.
    long_.Longest=long_.Frames+120*captureFps;long_.Next=true;check(RecordingEndsSoon()?.Label==T("Low space"),"low space shortly before a new file: "+RecordingEndsSoon()?.Label);
    noNextFile="Synthetic.";check(RecordingEndsSoon()?.Label==string.Format(T("{0} min left"),2),"the last minutes of the last file: "+RecordingEndsSoon()?.Label);noNextFile=null;long_.Next=false;long_.Longest=int.MaxValue;
    recordingBefore=TimeSpan.FromHours(25);check(tape.Row().Value.Contains("    25:0")&&CaptureLabel().Contains("  25:0"),"a recording of more than a day: "+tape.Row().Value+", "+CaptureLabel());
   }finally{recorder=null;recordingRoom?.Dispose();recordingRoom=null;recordingBefore=TimeSpan.Zero;}

   at.Pictures(3);at.Whole(at.Beta);check(!StreamInterrupted&&at.State("Beta")==StreamState.Sending&&at.Said.All(t=>!t.Contains("synthetic-key")),"the stream beside all these");
   // The other way round: the stream is lost and the recording goes on. That it goes on does not hide what was lost.
   tape.Says=_=>new(TapeDesk.Plenty);writer=await tape.Running();Lose(at.Route("Beta"));await at.Until(()=>streamRoutes.All(r=>!r.Busy),"the end of the lost stream");
   check(StreamInterrupted&&recorder==writer&&tape.Label() is var alone&&alone.StartsWith(T(tapeRuns)+"  0:0",StringComparison.Ordinal)&&alone.EndsWith("  "+T("Check stream"),StringComparison.Ordinal),"a lost stream beside a recording: "+CaptureLabel());
   int had=writer.Frames;await at.Until(()=>recorder!=writer||writer.Frames>had+1,"more pictures after the loss of the stream");EndRecording();
   check(await recordingFinalize&&!RecordingInterrupted&&tape.Label()==T("Check stream"),"the end of a recording after a lost stream: "+state.Text+", "+CaptureLabel());
   return "Recordings end by themselves on an almost full drive, and at the longest time or the largest file if no new one can be opened: with a warning before, a whole file and an undisturbed stream. A drive without an answer changes nothing.";
  }finally{await tape.Close();}
 }
}
#endif
