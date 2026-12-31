using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// Repeatable synthetic timing run: dotnet PaxCue.dll --verify --bench
// Uses generated songs only, a hidden window and no output, device or operator file.
public partial class MainWindow{
 static Workspace BenchShow(int songs,int cuesPerSong){
  var words=new[]{"morning","river","mountain","lantern","harbor","anthem","gather","voices","evening","kindness"};
  var library=Enumerable.Range(1,songs).Select(s=>{
   var cues=Enumerable.Range(1,cuesPerSong).Select(i=>new Cue(Guid.NewGuid(),$"Slide {i}",Scene.Text($"{words[(s+i)%10]} {words[(s*3+i)%10]} song {s}\n{words[(s*7+i)%10]} line {i}"),[])).ToArray();
   var groups=Enumerable.Range(0,cuesPerSong/2).Select(g=>new Group(Guid.NewGuid(),$"Verse {g+1}","#3972BD",[cues[g*2].Id,cues[g*2+1].Id])).ToArray();
   return new Presentation(Guid.NewGuid(),$"Bench song {s:0000}",cues,groups,[new(Guid.NewGuid(),"Sunday",[..groups.Select(g=>g.Id),groups[0].Id])],new SongMetadata(Author:"Writer "+s%50,Ccli:(100000+s).ToString(),Key:"G"));
  }).ToArray();
  return Workspace.Demo() with{Name="Bench",Library=library,Playlists=[new(Guid.NewGuid(),"Bench service",library.Take(40).Select(p=>new Entry(Guid.NewGuid(),p.Id,p.Arrangements[0].Id)).ToArray())],Macros=[]};
 }
 async Task<string> RunBenchmark(){
  var lines=new List<string>();
  async Task Idle()=>await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
  async Task measure(string name,int runs,Action a,bool reportFirst=false){
   var samples=new List<double>();for(int i=0;i<runs+1;i++){var t=Stopwatch.StartNew();a();UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Loaded);t.Stop();if(i==0&&reportFirst)lines.Add($"First frame, still outlined text\t{t.Elapsed.TotalMilliseconds:0.0}\t\t1");if(i>0||runs==1)samples.Add(t.Elapsed.TotalMilliseconds);await Idle();}
   samples.Sort();lines.Add($"{name}\t{samples[samples.Count/2]:0.0}\t{samples[^1]:0.0}\t{samples.Count}");
  }
  var show=BenchShow(1500,10);GC.GetTotalMemory(true);
  await measure("Validate 1,500-song workspace",5,()=>(show with{Name="Fresh "+Guid.NewGuid()}).Validate());
  await measure("Open 1,500-song library with 480-cue service",3,()=>LoadWorkspace(show with{Name="Open "+Guid.NewGuid()},show.Playlists[0].Id));
  int n=0;await measure("Edit one slide in that service (draft commit)",5,()=>{var p=doc.Library[0];var c=p.Cues[0];Replace(p with{Cues=p.Cues.Select(x=>x.Id==c.Id?x with{Visual=x.Visual with{Elements=[x.Visual.Elements[0] with{Value="Edited "+ ++n}]}}:x).ToArray()});});
  double w=178;await measure("Change slide zoom one step",5,()=>{w=w>200?178:w+10;cardWidth=w;BenchZoom();});
  await measure("Search library, one keystroke",5,()=>{searchBox.Text=searchBox.Text=="river"?"river g":"river";});searchBox.Text="";
  int k=0;await measure("Take next cue",20,()=>engine.Take(k++%400));
  // One 1920x1080 frame drawn by the processor, the slowest path (recording and streaming use it at a smaller size).
  foreach(var (label,motion) in new[]{("Draw one full-HD frame, still outlined text","None"),("Draw one full-HD frame, letters animating","Letters rise")}){
   double time=0;var face=new Surface(false,()=>time);face.Measure(new Size(1920,1080));face.Arrange(new Rect(0,0,1920,1080));var words=new Element(Guid.NewGuid(),ShapeType.Text,"Let the morning shine on every hill\nSing together, let the whole house ring",96,108,1728,864,Size:104,Animation:motion,AnimationSeconds:1,Decoration:new Decoration("#FF102030",4,"#A0000000",5,7,8));
   var g=new Engine(show with{Library=[show.Library[0] with{Cues=[..show.Library[0].Cues.Select(c=>c with{Visual=new Scene("S",[words],"#101820")})]}],Playlists=[show.Playlists[0] with{Entries=show.Playlists[0].Entries[..1]}]});g.Take(0);face.Draw(g.State);if(motion!="None"){var t=Stopwatch.StartNew();time=.05;face.InvalidateVisual();face.UpdateLayout();lines.Add($"Prepare the letters, once per slide\t{t.Elapsed.TotalMilliseconds:0.0}\t\t1");}
   await measure(label,15,()=>{time=time>.9?.1:time+.05;face.InvalidateVisual();face.UpdateLayout();var b=new System.Windows.Media.Imaging.RenderTargetBitmap(1920,1080,96,96,System.Windows.Media.PixelFormats.Pbgra32);b.Render(face);},reportFirst:motion=="None");face.StopRenderingTimers();
  }
  lines.AddRange(LivingTests.Times());using var process=Process.GetCurrentProcess();lines.Add($"Working set MB\t{process.WorkingSet64/1048576d:0}\t\t1");lines.Add($"Managed heap MB\t{GC.GetTotalMemory(true)/1048576d:0}\t\t1");
  // Keep additional measurements after the historical memory and frame samples.
  var sample=BenchShow(1,60).Library[0];var bytes=NativeExport.Write(sample).Bytes;
  await measure("Read synthetic native presentation, 60 slides (memory)",3,()=>{
   var read=NativeImport.Read(bytes,"Bench import").Presentation;
   if(read.Cues.Length!=sample.Cues.Length||read.Arrangements.FirstOrDefault()?.GroupIds.Length!=sample.Arrangements[0].GroupIds.Length)
    throw new InvalidDataException("Native timing fixture lost slides or repeat order.");
  });
  return "Operation\tMedian ms\tMax ms\tRuns\n"+string.Join("\n",lines);
 }
}
public partial class MainWindow{
 // Narrow checks for use while editing. Release evidence always comes from plain --verify.
 Func<Task<string>>? QuickMode(){
  var args=Environment.GetCommandLineArgs();
  if(args.Contains("--launch-create")||args.Contains("--launch-return"))return VerifyLauncherSession;
#if !PAX_CLASSIC
  if(args.Contains("--slide-desk"))return VerifySlideDesk;
#endif
#if !MAC
  if(args.Contains("--theme-parity"))return VerifyThemeParity;
  if(args.Contains("--menu-left"))return VerifyLeftMenu;
  if(args.Contains("--menu-keys"))return VerifySlideMenuKeys;
  if(args.Contains("--menu-commands"))return VerifySlideCommands;
#endif
  if(args.Contains("--appearance"))return VerifyAppearance;
  if(args.Contains("--operator-settings"))return VerifyToolbarSettings;
  if(args.Contains("--chart-privacy"))return VerifyChartPrivacy;
  if(args.Contains("--design-desk"))return RunDesignRehearsal;
  if(args.Contains("--rundown"))return VerifyRundownWorkflow;
  if(args.Contains("--bench"))return RunBenchmark;
  if(args.Contains("--tests"))return ()=>Task.FromResult(Tests.Run());
  if(args.Contains("--guard"))return VerifyProductionSafety;
  if(args.Contains("--mixed-audio"))return VerifyAudioInput;
  if(args.Contains("--process-loopback"))return VerifyProcessLoopback;
  if(args.Contains("--recording"))return TestRecording;
#if !MAC
  if(args.Contains("--long-recording"))return VerifyLongRecording;
#endif
  if(args.Contains("--sustained")||args.Contains("--sustained-live"))return VerifySustainedCapture;
  if(args.Contains("--workspace"))return async()=>string.Join(Environment.NewLine,VerifyWorkspaceSession(),await CheckRecovery(),VerifyPortableTransfer());
#if !MAC
  if(args.Contains("--input-ui"))return VerifyInputSafety;
  if(args.Contains("--live-video"))return VerifyLiveVideo;
  if(args.Contains("--keyboard"))return ()=>Task.FromResult(VerifyKeyboardSafety());
  if(args.Contains("--timing-ui"))return ()=>Task.FromResult(VerifyActiveAutomation());
  if(args.Contains("--migration"))return VerifyMigration;
  if(args.Contains("--welcome"))return VerifyWelcome;
  if(args.Contains("--continuity"))return VerifyContinuity;
  if(args.Contains("--stage-ui"))return ()=>Task.FromResult(VerifyStagePanels());
  if(args.Contains("--capture-ui"))return ()=>Task.FromResult(VerifyCaptureInterface());
  if(args.Contains("--stream-setup"))return VerifyStreamingEncoder;
  if(args.Contains("--destinations"))return VerifyStreamDestinations;
  if(args.Contains("--controller-service"))return VerifyControllerService;
  if(args.Contains("--timer-ui"))return VerifyTimerInterface;
  if(args.Contains("--draft-ui"))return VerifyDraftInterface;
  if(args.Contains("--ui"))return VerifyInterface;
  if(args.Contains("--clip-ui"))return TestMedia;
  if(args.Contains("--access"))return VerifyOperatorAccess;
  if(args.Contains("--operator-workflows"))return CheckOperatorWorkflows;
  if(args.Contains("--playback"))return TestMediaPlayback;
  if(args.Contains("--media-check"))return VerifyMediaTest;
  if(args.Contains("--effect-error"))return VerifyEffectFailure;
  if(args.Contains("--transfers"))return VerifyDocumentTransfers;
#endif
  if(args.Contains("--pdf-pages"))return async()=>VerifyReviewPack()+Environment.NewLine+await VerifyPdfImport();
  if(args.Contains("--arrangements"))return VerifyArrangementStrip;
  if(args.Contains("--identity"))return VerifyPaxIdentity;
  if(args.Contains("--charts"))return VerifyChartWorkflow;
  if(args.Contains("--performance"))return ()=>Task.FromResult(VerifyLargeShow());
  if(args.Contains("--screens"))return VerifyPreparation;
  if(args.Contains("--paint"))return ()=>Task.FromResult(string.Join("\n",LivingTests.Times()));
  if(args.Contains("--light-desk"))return VerifyLightDesk;
  if(args.Contains("--light-motion"))return LightMotion;
  if(args.Contains("--living"))return async()=>{var old=doc;var at=playlist;async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();}try{return await VerifyLiving(settle,async name=>{await settle();SaveVisual(name+".png",Host);});}finally{LoadWorkspace(old,at);}};
  if(args.Contains("--alive"))return VerifyAlive;
  if(args.Contains("--wall"))return VerifyWall;
  if(args.Contains("--frame"))return ()=>VerifyWindowFrame(async()=>{UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();});
  if(args.Contains("--service"))return VerifyFullService;
  if(args.Contains("--interruption"))return VerifyInterruptedRehearsal;
  if(args.Contains("--recovery"))return CheckRecovery;
  return null;
 }
 void BenchZoom()=>ResizeCards();
}
