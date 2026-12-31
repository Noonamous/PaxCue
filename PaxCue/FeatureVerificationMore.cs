using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Real slides of licensed songs through the desk, with a disk that does not answer and one that refuses. Decided by order, not by time.
 async Task VerifySongList(){
  var real=songLog;var before=doc;var patience=TimeSpan.FromSeconds(20);var brief=TimeSpan.FromMilliseconds(50);using var disk=new ManualResetEventSlim();
  bool live(int i)=>engine.Take(i)&&ReferenceEquals(engine.State.Current,engine.Sequence[i]);
  var home=Path.Combine(VerificationFiles.Folder,"song-list-"+Guid.NewGuid().ToString("N"));var file=Path.Combine(home,"Preferences","song-usage.json");Window? report=null;
  try{
   doc=doc with{Library=doc.Library.Select(p=>p with{Metadata=(p.Metadata??new()) with{Ccli="0000001"}}).ToArray()};songListInCheck=true;
   // The report opens during the first read of a disk that does not answer.
   int reads=0;songLog=new("",_=>{Interlocked.Increment(ref reads);disk.Wait(patience);return [new(new(2030,1,6),"Fictional song","0000002","Test")];},(_,_)=>{});
   Must(live(2)&&!disk.IsSet&&songLog.Finish(TimeSpan.Zero)==SongListState.Busy,"a slide goes live while the song list waits for the disk");
   report=SongReport(out var filled);report.Opacity=0;report.ShowActivated=false;report.Show();report.UpdateLayout();var save=Within<Button>(report).Single(b=>Equals(b.Content,T("Save report…")));
   bool says(string words)=>Within<TextBlock>(report!).Any(t=>t.Text.Contains(words));
   bool turn=false;await Dispatcher.InvokeAsync(()=>turn=true,DispatcherPriority.Background);
   Must(turn&&!filled.IsCompleted&&!save.IsEnabled&&!says("recorded so far"),"the report opens and the desk goes on");
   Must(await Until(()=>says(T("The disk has not answered. The song list is not available yet.")))&&!save.IsEnabled&&live(3)&&!filled.IsCompleted,"a report without its list says so, and slides still go live");
   disk.Set();await filled.WaitAsync(patience);var view=await songLog.Look(patience);
   Must(save.IsEnabled&&says("2 song(s)")&&!says("not saved")&&reads==1&&view is {State:SongListState.Saved,Saved.Length:2,Waiting.Length:0},"after one read each song is there once");
   SaveWindow("song-report.png",report);report.Close();report=null;
   songLog=new("",_=>throw new IOException("Synthetic locked song list"),(_,_)=>{});
   Must(live(2)&&songLog.Finish(patience)==SongListState.Failed,"a slide goes live although the song list cannot be read");
   // PaxCue is started again at once, while the old one still writes. The real lock, in a profile of its own.
   disk.Reset();Must(!SingleDesk.Held&&SingleDesk.Enter(home)==SingleDesk.Start.First&&SingleDesk.Held,"a separate profile for this check");
   songLog=new(file,null,(path,all)=>{disk.Wait(patience);SongUsage.Write(path,all);});Must(live(3),"a slide goes live before closing");
   Must(LeaveProfile(brief)==SongListState.Busy&&SingleDesk.Held&&SingleDesk.Enter(home,1)==SingleDesk.Start.NotAnswering&&!File.Exists(file),"the profile stays locked while the song list is being written");
   disk.Set();Must(LeaveProfile(patience)==SongListState.Saved&&!SingleDesk.Held&&SongUsage.Read(file) is [{Ccli:"0000001"}]&&!File.Exists(file+".writing"),"the profile is free once the list is on disk");
   Must(SingleDesk.Enter(home)==SingleDesk.Start.First,"the next PaxCue may start");
   songLog=new("",_=>[],(_,_)=>throw new IOException("Synthetic"));Must(live(2)&&LeaveProfile(patience)==SongListState.Failed&&!SingleDesk.Held,"a failed write is told apart, and with no writer left the profile is free");
  }finally{
   disk.Set();report?.Close();songLog.Finish(patience);SingleDesk.Release();songListInCheck=false;songLog=real;doc=before;if(Directory.Exists(home))Directory.Delete(home,true);
  }
 }
 async Task<string> VerifyScreensControlContent(Func<Task> settle){
  var sample=SampleService();var prop=new OverlayTemplate(Guid.NewGuid(),"Parking notice",Plane.Prop,new("Notice",[new(Guid.NewGuid(),ShapeType.Text,"A blue car has its lights on",80,900,1760,120,"#FFFFFF",56)]),AutoClearSeconds:1,Collection:"Hosts");sample=sample with{Overlays=[prop,new(Guid.NewGuid(),"Church logo",Plane.Prop,new("Logo",[new(Guid.NewGuid(),ShapeType.Star,"",1700,40,160,160,"#E0842C")]),Collection:"Branding")],Macros=[new("Open the service",[new(ActionKind.StartTimer,Argument:"Service starts",Seconds:300)])]};
  LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);await settle();var live=engine.State.Current;void same(string at)=>Must(ReferenceEquals(engine.State.Current,live),"live slide changed after "+at);
  // Props from the live panel, one of which takes itself down.
  Press(propRows,"Parking notice");Must(engine.State.ActiveOverlays?.Length==1,"prop shown");var button=overlayButtons.Single(b=>b.Id==prop.Id).Button;if(engine.State.ActiveOverlays![0].Id!=prop.Id)TriggerOverlay(prop);Must(!Equals(button.Background,Raised),"prop button shows it is up");Must(await Until(()=>(engine.State.ActiveOverlays??[]).All(o=>o.Id!=prop.Id),4000),"prop takes itself down");engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Prop));Must((engine.State.ActiveOverlays??[]).Length==0,"clearing the layer forgets its props");same("props");
  // Remote commands, by name.
  async Task<bool> ask(string c,string? name=null,double s=0,int? i=null)=>(await HandleRemote(new(null,c,i,name,s),default)).Ok;Must(await ask("macro","Open the service")&&engine.State.TimerDeadline!=null&&!await ask("macro","Nope"),"macro by name");var due=engine.State.TimerDeadline!.Value;Must(await ask("timer-add",null,60)&&Math.Abs((engine.State.TimerDeadline!.Value-due).TotalSeconds-60)<.01,"time added");Must(await ask("prop","Church logo")&&(await HandleRemote(new(null,"status"),default)).PropsUp!.Contains("Church logo")&&await ask("prop","Church logo"),"prop by name");Must(await ask("message","Hello <there>")&&engine.State.Layers.ContainsKey(Plane.Message)&&await ask("message","")&&!engine.State.Layers.ContainsKey(Plane.Message),"message");Must(await ask("timer-stop"),"timer stop");same("remote commands");
  // Recording from a slide: refused until allowed, then real.
  engine.Execute(new CueAction(ActionKind.StartRecording));await settle();Must(recorder==null&&!recordingOpening&&state.Text.Contains("Allow it first"),"slide cannot start recording unasked");ForgetCaptureNotes();string recorded="recording from a slide refused until allowed";
  if(File.Exists(AppPlaces.Helper("MediaEncoder"))){var folder=Path.Combine(Path.GetTempPath(),"ps-rec-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{cueRecording=new(folder,false,recordingTarget);engine.Execute(new CueAction(ActionKind.StartRecording));Must(await Until(()=>recorder is {Frames:>6}),"slide starts recording: "+state.Text);engine.Execute(new CueAction(ActionKind.StopRecording));Must(await Until(()=>recorder==null&&!recordingEnding,15000),"slide stops recording");Must(Directory.GetFiles(folder,"Service *.mp4").Single() is var mp4&&new FileInfo(mp4).Length>1000,"recorded file");recorded="recording started and stopped by a slide only after it was allowed";LoadWorkspace(sample,sample.Playlists[0].Id);Must(cueRecording==null,"opening a workspace takes the allowance away");}finally{await recordingFinalize;Directory.Delete(folder,true);}}
  await VerifySongList();engine.Take(3);live=engine.State.Current;
  // Screens.
  OpenOutput(false,null);var screen=outputs.Keys.Last();ScreensPanel();var sheet=screensWindow!;sheet.UpdateLayout();Press(sheet,"Turn picture off");Must(outputs[screen].Off,"picture off");await settle();sheet.UpdateLayout();SaveWindow("screens.png",sheet);Press(sheet,"Turn picture on");Must(!outputs[screen].Off,"picture on");sheet.Close();outputs[screen].Calibration=new(TopLeftX:.12,TopLeftY:.08,BottomRightX:-.1,BottomRightY:-.05);screen.UpdateLayout();outputs[screen].InvalidateVisual();screen.UpdateLayout();SaveWindow("corners.png",screen);screen.Close();
  Must(EditOutputCalibration(new()) is {HasSpan:true,FeatherRight:>0,FeatherLeft:0},"projector row chosen");NdiPanel();CueCapturePanel();LinkPanel();DeviceOutputPanel();TimecodePanel();SongReportPanel();MediaCleanupPanel();same("opening the new windows");
  // Import with replace and without backgrounds.
  var before=doc;var folder2=Path.Combine(Path.GetTempPath(),"ps-imp-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder2);try{
   var file=Path.Combine(folder2,"light.xml");File.WriteAllText(file,"<song><title>Steady Light</title><lyrics>[V1]\n New words here\n</lyrics></song>");var id=doc.Library.Single(p=>p.Title=="Steady Light").Id;ImportFiles([file],replace:true);Must(doc.Library.Length==before.Library.Length&&doc.Library.Single(p=>p.Id==id).Cues[0].Visual.Elements[0].Value=="New words here","replace on import: "+state.Text);UndoDraft();ImportFiles([file],replace:false);Must(doc.Library.Length==before.Library.Length+1,"keep both");UndoDraft();Must(doc==before,"import undone");same("importing");
   var deck=new[]{Path.Combine(AppContext.BaseDirectory,"..","TestAssets","sample.pptx"),Path.Combine(VerificationFiles.Folder,"TestAssets","sample.pptx")}.FirstOrDefault(File.Exists);if(deck!=null){ImportFiles([deck],backgrounds:false,replace:false);Must(doc.Library[^1].Cues.All(c=>c.Visual.Background=="#00000000"),"PowerPoint without backgrounds");UndoDraft();}
   // Shared folder window.
   SharedLibraryPanel(folder2);sheet=sharedWindow!;sheet.UpdateLayout();SaveWindow("shared-library.png",sheet);var baseline=SharedBaseline(folder2);try{Press(sheet,"Apply these choices");Must(Directory.GetFiles(folder2,"*.song.json").Length==doc.Library.Length,"library sent");Must(Within<TextBlock>(sheet).Any(t=>t.Text.Contains("Both sides match")),"both sides match");}finally{sheet.Close();if(File.Exists(baseline))File.Delete(baseline);}same("sharing the library");
  }finally{Directory.Delete(folder2,true);}
  // Planning Center through its window, against a pretend account on this computer.
  using(var server=new TcpListener(IPAddress.Loopback,0)){server.Start();using var stop=new CancellationTokenSource();_=Task.Run(async()=>{try{while(true){using var c=await server.AcceptTcpClientAsync(stop.Token);using var s=c.GetStream();var b=new byte[8192];int n=await s.ReadAsync(b,stop.Token);var request=Encoding.ASCII.GetString(b,0,n);var (code,body)=request.Contains("Basic "+Convert.ToBase64String("id:test-secret"u8))?FeatureTests.Mock.Answer(request.Split(' ')[1]):(401,"{}");var data=Encoding.UTF8.GetBytes(body);await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {code} X\r\nContent-Type: application/json\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n"),stop.Token);await s.WriteAsync(data,stop.Token);}}catch{}});
   PlanningCenterPanel(new Uri($"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/services/v2/"));var pc=pcoWindow!;pc.UpdateLayout();Within<TextBox>(pc).First().Text="id";Press(pc,"Connect");Must(await Until(()=>Within<ComboBox>(pc).Last().SelectedItem!=null),"plan list: "+string.Join(" ",Within<TextBlock>(pc).Select(t=>t.Text)));SaveWindow("planning-center.png",pc);Press(pc,"Review this plan…");Must(await Until(()=>planImport!=null),"plan review opens");Must(pcoWindow==null&&doc.Library.Any(p=>p.Title=="Plain Song"),"missing song added");await settle();SaveWindow("planning-center-review.png",planImport!);planImport!.Close();UndoDraft();stop.Cancel();}same("Planning Center");
  // Linked computers, both ends in this process: this window follows a leader.
  using(var f=new LinkFollower(IPAddress.Loopback,0,"verify link",FollowLink)){using var lead=new LinkLeader(IPAddress.Loopback,f.Port,"verify link");Must(await Until(()=>lead.Connected),"link");lead.Send(LinkMatch.Describe(engine.Sequence,6));Must(await Until(()=>engine.Cursor==6),"follower shows the leader's slide");lead.Send(new("take","Another show","","",1,1,"x"));await Task.Delay(300);Must(engine.Cursor==6&&state.Text.Contains("does not have that exact slide"),"unknown slide changes nothing");}
  {var got=new List<LinkCue>();using var f=new LinkFollower(IPAddress.Loopback,0,"verify link",x=>{lock(got)got.Add(x);});Lead([new(IPAddress.Loopback,f.Port)],"verify link");Must(await Until(()=>leaders[0].Connected),"lead");engine.Take(2);Must(await Until(()=>{lock(got)return got.LastOrDefault()?.Kind=="take"&&got[^1].Title==engine.Sequence[2].Title;}),"leader sends its slide");engine.Blackout();Must(await Until(()=>{lock(got)return got[^1].Kind=="black";}),"leader sends blackout");StopLink();}
  engine.Take(3);live=engine.State.Current;
  // People: run only, then sign in.
  var prefs=sessionPrefs;try{AddPerson("Dana",OperatorRole.Everything,"4321");AddPerson("Volunteer",OperatorRole.RunService,"1111");PeoplePanel();await settle();SaveWindow("people.png",peopleWindow!);peopleWindow!.Close();person=null;before=doc;bool refused=false;try{Rebase(doc with{Name="x"});}catch(InvalidOperationException){refused=true;}Must(refused&&ReferenceEquals(doc,before),"run-only cannot change the service");ManualNext();Must(engine.Cursor==4,"run-only can still run it");person=sessionPrefs.People![0];Rebase(doc with{Name="Signed in"});Must(doc.Name=="Signed in","signed in can change it");UndoDraft();}finally{sessionPrefs=prefs;person=null;}
  // Another language: the same menus, translated.
  try{UseLanguage("es");var dock=new DockPanel();BuildMenu(dock);Must(dock.Children.OfType<Menu>().Single().Items.OfType<MenuItem>().First().Header as string=="Archivo"&&T("Not translated")=="Not translated","Spanish menus");var es=Phrases.Split('\n').Concat(PanelPhrases.Split('\n')).Select(l=>l.Trim('\r').Split('|')).ToArray();Must(es.All(l=>l.Length==5&&l.All(x=>x.Trim()!="")),"every phrase has every language");Must(es.Select(l=>l[0]).Distinct().Count()==es.Length&&(Btn("Save plan",()=>{}).Content as string)=="Guardar plan"&&Label("Off").Text=="Apagado","panel wording in Spanish, with no phrase listed twice");}finally{words=[];}
  sessionPrefs=prefs with{HideChurchTools=true};{var dock=new DockPanel();BuildMenu(dock);Must(!dock.Children.OfType<Menu>().Single().Items.OfType<MenuItem>().SelectMany(m=>m.Items.OfType<MenuItem>()).Any(m=>Equals(m.Header,"Bible passages…")),"church tools hidden");}sessionPrefs=prefs;
  return "props, remote commands, screens, corners, imports, shared library, Planning Center (pretend account), linked computers, people and languages through their real controls; "+recorded;
 }
}
