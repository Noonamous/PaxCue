using System.Diagnostics;
using System.IO;
using Studio.Core;
namespace PresenterStudio;

/// <summary>
/// One recording in several files. The next file is opened while the one before is still being written. When it is ready, both change over between two pictures: whatever is due by then goes into
/// the old file and everything after it into the new one, each picture with its own sound. So nothing is missing or there twice, and the guard's deadlines go on as if there were one file.
/// If the next file cannot be opened, nothing has happened, and the recording goes on in the file it has.
/// </summary>
public partial class MainWindow{
 /// <summary>So many seconds before a file is as long or as large as it can be, the next one is opened. If that fails, it is tried again every ten seconds, from this picture on.</summary>
 int nextFileAhead=60;int nextFileFrom;
 /// <summary>Why the next file could not be opened although it was time for it. Then the recording ends with the file it has, unless a later try succeeds.</summary>
 string? noNextFile;
 bool NextFileDue(IProgramRecorder writer)=>writer.Splits&&(writer.Left<=nextFileAhead*captureFps||FileShort(nextFileAhead+DriveWait));
 /// <summary>Only for checks: comes before the next file is opened, on the same thread.</summary>
 Action<string> beforeNextFile=_=>{};
 /// <summary>Set while the next file is being opened.</summary>
 object? nextFile;
 /// <summary>The file that was chosen, the number of the one that is being written, and how many there are.</summary>
 (string First,int Number,int Count) recordingFiles=("",1,1);
 /// <summary>What the guard of a new file was told first: black and mute as the file before has taken them.</summary>
 long recordingCarried;
 /// <summary>What is in the earlier files, and their closing. That is false if one of them is not whole.</summary>
 TimeSpan recordingBefore;Task<bool> recordingParts=Task.FromResult(true);
 TimeSpan RecordingTime=>recordingBefore+captureClock.Elapsed;
 /// <summary>The sound for one picture. It is the same for every file of a recording, so it goes on from one to the next.</summary>
 byte[] RecordingSound(int bytes){
  var app=recordingWithAppAudio?programAudio.Pull(bytes):new byte[bytes];var mixed=CaptureMix(app,recordingInputFeed,bytes);
  Hear(recordingLevel,mixed,app);return mixed;
 }

 /// <summary>For the operator at any moment, and by itself before the end of a file.</summary>
 /// <param name="asked">By the operator, who always gets an answer.</param>
 async void ContinueInNewFile(bool asked=false){
  if(recorder is not {Splits:true,Frames:>0} old||nextFile!=null||recordingClosing)return;
  nextFile=old;Mp4Writer? next=null;RecordingRoom? room=null;string? why=null;
  bool wanted()=>ReferenceEquals(recorder,old)&&!recordingClosing&&recordingWatch is {Lost:false,Open:true};
  try{
   string encoder=AppPlaces.Helper("MediaEncoder"),path="";int number=0;var ask=askDrive;
   var (files,width,height,fps,longest,before)=(recordingFiles,captureWidth,captureHeight,captureFps,longestRecording,beforeNextFile);Func<int,byte[]>? sound=recordingWithAudio?RecordingSound:null;
   // Away from this thread, which goes on drawing for the file that is open. A new process and a new file can take a moment.
   var made=next=await Task.Run(()=>{
    (path,number)=NextFile(files.First,files.Number);before(path);
    return new Mp4Writer(new RecordingDestination(path,requireNewFile:true),encoder,width,height,fps,sound,longest:longest);
   });
   room=new RecordingRoom(()=>ask(path,made.Working),askDriveEvery);
   if(!await CaptureStart.Wanted(made.Ready,wanted))return;
   // Not at a moment at which the old file still waits for a black picture or has no room for what is due. The next moment will do.
   while(!ChangeFiles(old,made,room,path,number)){await Task.Delay(15);if(!wanted())return;}
   next=null;room=null;
  }catch(Exception e){why=Reason(e).TrimEnd('.')+".";} // From making the file to arming its guard. The recording has not been touched.
  finally{nextFile=null;next?.Abandon();room?.Dispose();}
  if(why==null||!ReferenceEquals(recorder,old))return;
  bool due=NextFileDue(old);if(due){noNextFile=why;nextFileFrom=old.Frames+10*captureFps;} // The next picture says it, together with what that means, see RecordingEndsSoon. But each reason only once.
  if(!due||asked)SayForRecording(T("No new file could be opened")+": "+why+" "+T(due?EndsSoon:"The recording goes on in the same file."),true);
 }
 /// <summary>From the first line to the last nothing waits.</summary>
 /// <returns>False if it cannot be done right now. Then nothing was changed, and whatever is wrong with the recording is found by its next tick as always.</returns>
 bool ChangeFiles(IProgramRecorder old,Mp4Writer next,RecordingRoom room,string path,int number){
  var guard=recordingWatch!;
  if(TakeLastRecordingPictures(old,Stopwatch.GetTimestamp()).End!=CaptureEnd.Complete)return false;
  if(guard.Receipt is var said&&said.Intent!=CaptureIntent.Program&&said.AcceptedSequence!=said.Command.Sequence)return false;
  // The new file counts from the end of the last picture in the old one, so each picture is due when it would have been due without a new file.
  var armed=next.ArmSafety(guard.Started+(long)((Int128)old.Frames*Stopwatch.Frequency/captureFps));
  guard.Finish();recorder=next;recordingWatch=armed;ObserveCaptureControls();recordingCarried=armed.Receipt.Command.Sequence;
  string before=recordingPath!;recordingPath=path;recordingFiles=(recordingFiles.First,number,recordingFiles.Count+1);nextFileFrom=0;noNextFile=null;recordingSaidAt-=old.Frames;
  recordingBefore+=TimeSpan.FromSeconds((double)old.Frames/captureFps);captureClock.Restart();
  recordingRoom?.Dispose();recordingRoom=room;
  recordingParts=ClosePart(recordingParts,old,guard,Path.GetFileName(before),Path.GetFileName(path));
  return true;
 }
 async Task<bool> ClosePart(Task<bool> earlier,IProgramRecorder part,CaptureWatch guard,string name,string next){
  bool whole=await earlier;string? why=null;
  try{await Task.Run(part.Finish);if(guard.Lost)why=FaultLabel(guard.Receipt);}
  catch(Exception e){guard.Fail(CaptureLoss.Writer);why=Reason(e);}
  if(why==null){if(recorder!=null)SayForRecording(string.Format(T("{0} is saved. The recording goes on in {1}."),name,next),false);return whole;} // Not when it has just been stopped.
  recordingNotes.Add(new("Check recording",name+": "+why,DateTime.Now));SayForRecording(T("Check recording")+". "+name+": "+why,true);return false;
 }
 /// <summary>"Easter.mp4" is followed by "Easter (2).mp4", and that by "Easter (3).mp4". A name that is taken is left out.</summary>
 internal static (string Path,int Number) NextFile(string first,int number){
  string folder=Path.GetDirectoryName(Path.GetFullPath(first))!,name=Path.GetFileNameWithoutExtension(first),kind=Path.GetExtension(first);
  while(++number<10_000){
   string end=" ("+number+")"+kind,path=Path.Combine(folder,(name.Length+end.Length>255?name[..(255-end.Length)]:name)+end);
   if(!File.Exists(path)&&!Directory.Exists(path))return(path,number);
  }
  throw new IOException(T("Choose a different recording folder."));
 }
}
