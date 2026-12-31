#if !MAC
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
// What keeps a service going when something other than the operator goes wrong: an
// unexpected error, a computer that wants to sleep or sign out, or a stop nobody chose.
public partial class MainWindow{
 /// <summary>The desk, for callers that may be on another thread and must not touch Application.MainWindow.</summary>
 internal static MainWindow? OpenDesk{get;private set;}
 ServiceMarkerStore? markerStore;ServiceMarker? interrupted,lastMarker;Task markerWrite=Task.CompletedTask;
 readonly FaultLog faults=new(Path.Combine(AppPlaces.Home,"Logs","unexpected-errors.txt"));
 FaultGuard faultGuard=new(()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency);
 bool awake,signingOut;Window? resumeSheet;
 static string ProductVersion=>typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"";
 void InitServiceGuard(){
  if(verify)return;OpenDesk=this;
  // A second copy opened on purpose must not rewrite the first copy's place.
  if(SingleDesk.Held)markerStore=new(Path.Combine(AppPlaces.Home,"Preferences","open-service.json"));
  if(markerStore?.Read() is {Useful:true} found)interrupted=found;
  SystemEvents.PowerModeChanged+=PowerChanged;
  SourceInitialized+=(_,_)=>{HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(PowerMessages);SingleDesk.WhenCalled(()=>Dispatcher.BeginInvoke(ComeForward));};
  Closed+=(_,_)=>{
   SystemEvents.PowerModeChanged-=PowerChanged;if(awake)SystemDesk.StayAwake(false);OpenDesk=null;
  };
  if(interrupted!=null&&!welcomeDue)ContentRendered+=OfferResume;else interrupted=null;
  InitSetupActivation();
 }
 /// <summary>The last step when the desk closes, after every output, recording and stream has been told to stop. The next PaxCue may use this profile only when nothing here can still write to it.
 /// If the disk has not answered by then, the lock stays and goes with this program.</summary>
 SongListState LeaveProfile(TimeSpan patience){
  if(verify&&!songListInCheck)return SongListState.Saved;
  bool quiet;try{quiet=markerWrite.Wait(patience);}catch(AggregateException){quiet=true;}
  if(!signingOut)markerStore?.Clear();markerStore=null;
  var songs=songLog.Close(patience);
  if(songs==SongListState.Failed&&!verify)faults.Add(new IOException("The song list could not be saved. Songs shown since it was last saved are missing from it."),"song list",ProductVersion);
  if(quiet&&songs!=SongListState.Busy)SingleDesk.Release();
  return songs;
 }
 void ComeForward(){if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();state.Text=T("PaxCue is already open.");}
 // ---- Unexpected errors ----
 /// <summary>True when the desk can carry on. Whatever is on screen is not touched.</summary>
 internal bool ContainFault(Exception error,string where){
  faults.Add(error,where,ProductVersion);var verdict=faultGuard.Judge(error);
  if(verdict==FaultGuard.Verdict.GiveUp){SaveLastChance(error,where,record:false);return false;}
  if(verdict==FaultGuard.Verdict.StopAutomation)try{StopAutomation();}catch(Exception e){faults.Add(e,"stopping automation",ProductVersion);}
  try{if(documentDirty){MarkRecovery();StartRecovery();}}catch(Exception e){faults.Add(e,"recovery copy",ProductVersion);}
  state.Text=T("Something went wrong and was stopped. The live output was left as it is.")+" "+error.Message.Replace('\r',' ').Replace('\n',' ');state.Foreground=Bad;messageAt=DateTime.UtcNow.AddSeconds(20);
  return true;
 }
 /// <summary>The program is about to end. Runs on whichever thread failed.</summary>
 internal void SaveLastChance(Exception? error,string where,bool record=true){
  try{
   if(record&&error!=null)faults.Add(error,where,ProductVersion);
   var draft=doc;if(recovery is {} store&&!ReferenceEquals(draft,cleanDocument))store.Checkpoint(draft,CaptureRecoveryContext());
  }catch(Exception e){try{faults.Add(e,"final recovery copy",ProductVersion);}catch{}}
  if(!signingOut)songLog.Finish(TimeSpan.FromSeconds(2));
 }
 // ---- Sleep, screen saver, signing out ----
 bool NeedsAwake=>physicalRoutes.Count>0||recorder!=null||recordingOpening||recordingEnding||liveStream!=null||streamOpening||streamEnding||ndi!=null;
 void KeepAwake(){var need=NeedsAwake;if(need!=awake&&(verify||SystemDesk.StayAwake(need)))awake=need;}
 IntPtr PowerMessages(IntPtr window,int message,IntPtr command,IntPtr point,ref bool handled){
  // Windows asks the active window before it starts a screen saver or turns the screens off.
  if(message==0x112&&awake&&((long)command&0xFFF0) is 0xF140 or 0xF170)handled=true;
  return IntPtr.Zero;
 }
 void PowerChanged(object sender,PowerModeChangedEventArgs e){
  if(e.Mode!=PowerModes.Resume)return;
  // Projectors often come back differently after sleep, sometimes without a display message.
  Dispatcher.BeginInvoke(()=>{if(physicalRoutes.Count==0)return;DisplayChanged(this,EventArgs.Empty);state.Text=T("The computer was asleep. Check every screen.");state.Foreground=Warn;});
 }
 /// <summary>Windows is signing out or shutting down. True asks it to wait.</summary>
 internal bool HoldSignOut(){
  signingOut=true;SaveLastChance(null,"sign out",record:false);WriteMarker(wait:true);
  if(physicalRoutes.Count==0&&recorder==null&&!recordingEnding&&liveStream==null&&!streamEnding){songLog.Finish(TimeSpan.FromSeconds(2));return false;}
  signingOut=false;state.Text=T("Windows tried to sign out. PaxCue stayed open because an output is in use. Close it first.");state.Foreground=Warn;messageAt=DateTime.UtcNow.AddSeconds(60);return true;
 }
 /// <summary>What on this computer, outside the show, could interrupt it. Nothing is changed.</summary>
 PreflightIssue[] ComputerIssues(bool? saver=null,bool? battery=null){
  if(verify&&saver==null&&battery==null)return [];var found=new List<PreflightIssue>();
  if(!App.CaptureWorkers.Ready)found.Add(new(IssueSeverity.Warning,"This computer",
   "Capture timing may be unreliable. Keep recording and streaming off. "+App.CaptureWorkers.Detail));
  if(saver??SystemDesk.ScreenSaverOn())found.Add(new(IssueSeverity.Warning,"This computer","A screen saver is on. It can cover a projector while another program is in front. Turn it off in Windows for the service."));
  if(battery??System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline)found.Add(new(IssueSeverity.Warning,"This computer","Running on battery. Connect power before the service."));
  return found.ToArray();
 }
 HealthItem ComputerRow(){
  bool battery=!verify&&System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline;
  return new("This computer",battery?T("On battery"):T(awake?"Kept awake for the outputs":"Normal sleep settings"),
   faults.Count==0?T("No unexpected errors"):$"{faults.Count} {T("unexpected errors were stopped. Details are in the Logs folder.")}",faults.Count>0||battery?Warn:Good);
 }
 // ---- The place in the service ----
 ServiceMarker CaptureMarker(){
  var s=engine.State;var file=savedWorkspace is {} saved&&SessionPreferences.Local(saved.Path)?saved.Path:null;
  var at=engine.ResumeIndex>=0?engine.Sequence[engine.ResumeIndex]:engine.LooseLive?null:engine.Located(s.Current);
  // A library preview or a Bible verse is not a place in the service. The last real place still is.
  var home=at==null?null:doc.Playlists.FirstOrDefault(p=>p.Entries.Any(e=>e.Id==at.Entry));
  if(home==null&&lastMarker is{Live:not null} kept&&s.Current!=null&&doc.Playlists.Any(p=>p.Id==kept.Playlist))
   return kept with{Seen=DateTimeOffset.UtcNow,RecoverySession=recoverySession,WorkspacePath=file,WorkspaceName=doc.Name,Unsaved=documentDirty&&recovery!=null,StageLayout=s.StageLayout,Look=s.Look,Screens=physicalRoutes.Count,Showing=!s.AudienceBlack};
  return new(1,DateTimeOffset.UtcNow,home?.Id??playlist,recoverySession,file,doc.Name,documentDirty&&recovery!=null&&!ReferenceEquals(doc,startupDemo),
   home==null?null:CuePointer.From(at!),home==null?"":at!.Title,home==null?"":at!.Section,s.StageLayout,s.Look,physicalRoutes.Count,!s.AudienceBlack);
 }
 void WriteMarker(bool wait=false){
  // An unanswered question about the last run is worth more than this run's empty desk.
  if(markerStore is not {} store||interrupted!=null)return;if(!markerWrite.IsCompleted){if(!wait)return;try{markerWrite.Wait(2000);}catch(AggregateException){}}
  var now=CaptureMarker();if(!wait&&now.SamePlace(lastMarker)&&now.Seen-lastMarker!.Seen<TimeSpan.FromSeconds(30))return;
  lastMarker=now;markerWrite=Task.Run(()=>{try{if(now.Useful)store.Write(now);else store.Clear();}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}});
  if(wait)try{markerWrite.Wait(2000);}catch(AggregateException){}
 }
 void GuardTick(){KeepAwake();WriteMarker();if(displayLosses.Count>0)SyncReturnedDisplays();}
 void OfferResume(object? sender,EventArgs e){
  ContentRendered-=OfferResume;if(!IsVisible||interrupted is not {} place)return;
  try{ResumePanel(place);}catch(Exception x){state.Text=x.Message;}finally{if(!verify)interrupted=null;}
 }
 void ResumePanel(ServiceMarker place){
  var panel=new StackPanel{Margin=new Thickness(22,16,22,18)};var w=Dialog("Interrupted service",panel,560,560);resumeSheet=w;w.Closed+=(_,_)=>resumeSheet=null;
  var heading=TransferTitle(T("PaxCue did not close normally"));AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level1);panel.Children.Add(heading);
  var facts=new Grid{Margin=new Thickness(0,6,0,10)};facts.ColumnDefinitions.Add(new(){Width=new GridLength(150)});facts.ColumnDefinitions.Add(new());
  void fact(string name,string value,System.Windows.Media.Brush? ink=null){
   if(value=="")return;int row=facts.RowDefinitions.Count;facts.RowDefinitions.Add(new(){Height=GridLength.Auto});
   var a=new TextBlock{Text=T(name),Foreground=TextMuted,FontSize=13,Margin=new Thickness(0,4,12,4)};var b=new TextBlock{Text=value,Foreground=ink??TextMain,FontSize=13,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,4)};
   Grid.SetRow(a,row);Grid.SetRow(b,row);Grid.SetColumn(b,1);facts.Children.Add(a);facts.Children.Add(b);
  }
  string slide=place.Live==null?"":place.Title+(place.Title==place.Section||place.Section==""?"":"    "+place.Section);
  fact("Show",place.WorkspaceName);fact(place.Showing?"On screen":"Last slide",slide);fact("Last seen",place.Seen.ToLocalTime().ToString("g"));
  fact("Unsaved changes",T(place.Unsaved?"Included from the recovery copy":"None"),place.Unsaved?Warn:null);
  panel.Children.Add(facts);var status=TransferInfo(T("Pick up where the service stopped. Nothing goes live, and screens stay off until you turn them on."));LiveRegions.Region(status);panel.Children.Add(status);
  Button restore=null!,drafts=null!,later=null!,screens=null!;
  restore=Primary(Mini("Restore service",async()=>{
   restore.IsEnabled=drafts.IsEnabled=later.IsEnabled=false;status.Text=T("Restoring…");status.Foreground=TextMuted;
   try{
    var said=await RestoreService(place);if(resumeSheet!=w)return;
    heading.Text=T("Service restored");facts.Visibility=Visibility.Collapsed;status.Text=said;status.Foreground=TextMain;status.FontSize=14;
    restore.Visibility=drafts.Visibility=Visibility.Collapsed;w.SizeToContent=SizeToContent.Height;later.IsEnabled=true;later.Content=T("Done");AutomationProperties.SetName(later,T("Done"));
    if(place.Screens>0&&ServiceScreens.Length>0){screens.Visibility=Visibility.Visible;screens.Focus();}else later.Focus();
   }catch(Exception x){status.Text=x.Message;status.Foreground=Warn;drafts.IsEnabled=later.IsEnabled=true;restore.IsEnabled=true;later.Focus();}
  }));restore.IsDefault=true;
  screens=Primary(Mini("Turn on screens",()=>{try{TurnOnScreens();w.Close();}catch(InvalidOperationException x){status.Text=x.Message;status.Foreground=Warn;}}));screens.Visibility=Visibility.Collapsed;
  drafts=Mini("Review saved drafts…",()=>{w.Close();Dispatcher.BeginInvoke(RestoreRecovery);});
  later=Mini("Not now",w.Close);later.IsCancel=true;
  panel.Children.Add(TransferActions(restore,screens,drafts,later));w.Loaded+=(_,_)=>restore.Focus();Present(w);
 }
 /// <summary>Brings back the show and the place in it. Outputs, media, timers and automation stay off.</summary>
 async Task<string> RestoreService(ServiceMarker place){
  var store=recovery;var before=doc;
  var draft=place.Unsaved&&store!=null?await Task.Run(()=>store.Newest(place.RecoverySession)):null;
  SavedWorkspace? file=null;string? problem=null;var path=draft?.Descriptor.SourcePath??place.WorkspacePath;
  if(path!=null)try{file=await Task.Run(()=>WorkspaceFiles.Open(path));}catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException){problem=e.Message;}
  if(!ReferenceEquals(before,doc)||activeEditorMode!=null)throw new InvalidOperationException(T("The show changed. Nothing was restored."));
  if(draft==null&&file==null)throw new InvalidOperationException(T("The show could not be opened.")+" "+(problem??T("No recovery copy was found.")));
  if(draft!=null){
   var d=draft.Descriptor;LoadDetached(draft.Workspace,draft.Workspace.Playlists.Any(p=>p.Id==place.Playlist)?place.Playlist:d.Playlist,requireNewFile:true);
   // These are the unsaved changes to exactly this file, so Save may write to it. The usual conflict check still applies.
   if(file!=null&&d.BaseHash!=null&&string.Equals(file.Hash,d.BaseHash,StringComparison.OrdinalIgnoreCase)){savedWorkspace=file;requireNewWorkspaceFile=false;RefreshDocumentTitle();}
  }else{
   AdoptSaved(file!);if(doc.Playlists.Any(p=>p.Id==place.Playlist)&&playlist!=place.Playlist){LoadWorkspace(doc,place.Playlist);RefreshDocumentTitle();}
  }
  var actions=new List<CueAction>();
  if(StageLayouts.Names(doc).Contains(place.StageLayout))actions.Add(new(ActionKind.SetStage,Argument:place.StageLayout));if(doc.Looks.Any(l=>l.Name==place.Look))actions.Add(new(ActionKind.SetLook,Argument:place.Look));
  if(engine.State.TakeSerial==0&&actions.Count>0)engine.Execute(actions.ToArray());
  bool found=place.Live!=null&&engine.ResumeAt(place.Live);SetlistView();SyncConsole(engine.State);
  if(found){int at=engine.ResumeIndex;var row=setList.Items.OfType<SetRow>().FirstOrDefault(r=>r.Entry.Id==engine.Sequence[at].Entry);if(row!=null)setList.SelectedItem=row;ScrollToBlock(at);}
  var said=found?string.Format(T("Next shows the slide that was live: {0}."),engine.Sequence[engine.ResumeIndex] is var o&&o.Title!=o.Section?o.Title+", "+o.Section:engine.Sequence[engine.ResumeIndex].Title):
   place.Live==null?T("The show is open again."):T("The show is open again, but the last slide is no longer in it.");
  if(place.Unsaved&&draft==null)said+=" "+T("The unsaved changes could not be recovered.");else if(draft!=null)said+=" "+T("Unsaved changes are back. Save when you are ready.");
  state.Text=said;return said;
 }
}
/// <summary>One desk for each PaxCue folder. Two would write the same recovery folder and fight over the same screens.</summary>
static class SingleDesk{
 static FileStream? held;static EventWaitHandle? call,answer;static RegisteredWaitHandle? waiting;
 internal static bool Held=>held!=null;
 static string Key(string home)=>"PaxCue-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(home.ToUpperInvariant())))[..24];
 internal enum Start{First,AlreadyOpen,NotAnswering}
 internal static Start Enter(string home,int patience=4000){
  var folder=Path.Combine(home,"Preferences");
  try{
   Directory.CreateDirectory(folder);held=new FileStream(Path.Combine(folder,"in-use.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
   call=new(false,EventResetMode.AutoReset,"Local\\"+Key(home)+"-call");answer=new(false,EventResetMode.AutoReset,"Local\\"+Key(home)+"-answer");return Start.First;
  }catch(UnauthorizedAccessException){return Start.First;}
  catch(IOException e) when((e.HResult&0xFFFF) is 32 or 33){
   if(!EventWaitHandle.TryOpenExisting("Local\\"+Key(home)+"-call",out var ring)||!EventWaitHandle.TryOpenExisting("Local\\"+Key(home)+"-answer",out var heard))return Start.NotAnswering;
   using(ring)using(heard){heard.Reset();ring.Set();return heard.WaitOne(patience)?Start.AlreadyOpen:Start.NotAnswering;}
  }catch(IOException){return Start.First;}
 }
 /// <summary>Runs when somebody starts PaxCue again. The answer comes from the window itself, so a frozen desk does not claim to be fine.</summary>
 internal static void WhenCalled(Func<System.Windows.Threading.DispatcherOperation> show){
  if(call==null||answer==null)return;var reply=answer;
  waiting=ThreadPool.RegisterWaitForSingleObject(call,(_,_)=>{try{show().Completed+=(_,_)=>{try{reply.Set();}catch(ObjectDisposedException){}};}catch(InvalidOperationException){}},null,-1,false);
 }
 internal static void Release(){waiting?.Unregister(null);waiting=null;call?.Dispose();answer?.Dispose();call=answer=null;held?.Dispose();held=null;}
}
#endif
