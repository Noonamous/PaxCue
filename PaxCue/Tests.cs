using Studio.Core;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PresenterStudio;
public static class Tests{
 static void VerifyPcmReaders(Action<bool,string> need){
  using(var hub=new PcmFanout()){
   using var a=hub.Subscribe();using var b=hub.Subscribe();
   var source=Enumerable.Range(0,PcmFanout.MaxBytes).Select(i=>(byte)(i%251)).ToArray();
   hub.Publish(source[..12]);hub.Publish(source[12..]);hub.Publish([]);
   need(a.Pull(4).SequenceEqual(source[..4])&&b.Pull(16).SequenceEqual(source[..16]),"different PCM reads advance independent partial and whole packet cursors");
   hub.Publish(source[..8]);
   need(a.Dropped==4&&a.Buffered==PcmFanout.MaxBytes&&b.Dropped==0&&b.Buffered==PcmFanout.MaxBytes-8,"drop just the oldest aligned samples from a slow reader");
   hub.Publish(new byte[PcmFanout.MaxBytes+4]);
   need(a.Dropped==PcmFanout.MaxBytes+8&&b.Dropped==PcmFanout.MaxBytes+4&&a.Buffered==PcmFanout.MaxBytes,"oversized PCM packet leaves pending data intact");
   need(a.Pull(PcmFanout.MaxBytes).SequenceEqual(source[8..].Concat(source[..8]))&&b.Pull(PcmFanout.MaxBytes).SequenceEqual(source[16..].Concat(source[..8]).Concat(new byte[8]))&&b.Underrun==8,"preserve packet order with a silent tail only for the reader that underflows");
  }
 }
 static void VerifyLibraryValidation(Workspace doc,Action<bool,string> need,Func<Action,bool> invalidInput){
  // A single ungrouped text object is the common case. The same validator
  // must still reject broken multi-object scenes and malformed imports.
  var label=Scene.Text("Synthetic words").Elements[0];var groupId=Guid.NewGuid();
  var left=label with{ObjectGroup=groupId,Locked=true};var right=left with{Id=Guid.NewGuid()};
  static void scene(params Element[] elements)=>Workspace.ValidateScene(new Scene("Check",elements));
  scene();scene(label);scene(left,right);
  foreach(var binding in ChartStage.Bindings)scene(label with{Binding=binding});
  need(invalidInput(()=>scene(label,label))&&invalidInput(()=>scene(left))&&invalidInput(()=>scene(left,right with{Locked=false})),
   "duplicate ids, singleton object groups and inconsistent group locks rejected");
  need(invalidInput(()=>scene(label with{ObjectGroup=Guid.Empty}))&&invalidInput(()=>scene(label with{Binding="chart details"}))&&
   invalidInput(()=>scene(label with{ScaleMode="fill"})),"invalid group id, unknown binding and invalid scale remain rejected");
  var sample=doc.Library[0];var item=sample.Cues[0];
  bool broken(Presentation p)=>invalidInput(()=> (doc with{Library=[p],Playlists=[]}).Validate());
  need(broken(sample with{Cues=[null!]})&&broken(sample with{Cues=[item with{Actions=null!}]})&&
   broken(sample with{Groups=[null!]})&&broken(sample with{Arrangements=[null!]}),"incomplete objects in a library produce a readable validation error");
  need(broken(sample with{Cues=[item with{Hotkey="a"},item with{Id=Guid.NewGuid(),Hotkey="A"}],Groups=[],Arrangements=[]})&&
   broken(sample with{Groups=[new(Guid.NewGuid(),"Broken","#000000",[Guid.NewGuid()])],Arrangements=[]})&&
   broken(sample with{Arrangements=[new(Guid.NewGuid(),"Broken",[Guid.NewGuid()])]}),"duplicate per-song hotkeys and unresolved cue or group ids rejected");
  var pair=sample with{Cues=[item,item with{Id=Guid.NewGuid()}],Groups=[],Arrangements=[]};
  (doc with{Library=[pair],Playlists=[]}).Validate();
  need(broken(pair with{Cues=[item,item]})&&invalidInput(()=>(doc with{Library=[pair,pair],Playlists=[]}).Validate()),"duplicate slide and presentation ids rejected");
 }
 public static string Run(){
  int count=0;var missed=new List<string>();bool all=Environment.GetCommandLineArgs().Contains("--all");void need(bool a,string msg){if(!a){if(!all)throw new Exception(msg);missed.Add(msg);return;}count++;}
  var doc=Workspace.Demo();doc.Validate();var now=new DateTimeOffset(2026,12,22,1,0,0,TimeSpan.Zero);var e=new Engine(doc,()=>now);
  need(e.State.AudienceBlack&&e.State.Current==null,"startup safe");
  static bool invalidInput(Action action){try{action();return false;}catch(InvalidDataException){return true;}}
  VerifyLibraryValidation(doc,need,invalidInput);
  need(invalidInput(()=>Workspace.ValidateScene(new Scene("Broken",[null!]))),"missing scene objects are rejected before drawing");
  need(invalidInput(()=>(doc with{Library=[null!]}).Validate()),"missing presentation rejected before indexing");
  need(invalidInput(()=>(TeamFile.Empty with{Teams=[new VolunteerTeam(Guid.NewGuid(),"Incomplete","#121212",null!,[])]}).Validate()),"missing position list is rejected");
  need(invalidInput(()=>Workspace.ValidateScene(new Scene("Missing file",[new(Guid.NewGuid(),ShapeType.Text,"",0,0,100,100,Binding:"Text file")]))),"linked text needs a valid source");
  need(e.Sequence.Count==7,"expanded occurrence count");need(e.Sequence[2].CueId==e.Sequence[4].CueId&&e.Sequence[2].GroupIndex!=e.Sequence[4].GroupIndex,"reused chorus source");
  need(e.Take(2)&&e.State.Next?.Section=="Verse","jump to chorus");
  var revision=e.State.Revision;e.LoadDraft(doc,doc.Playlists[0].Id);need(e.State.Revision==revision,"browse leaves program");
  var red=new Scene("background",[],"#AA2222");e.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,red));need(e.State.Layers.ContainsKey(Plane.Media)&&e.State.Layers.ContainsKey(Plane.Slide),"independent media");
  e.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));need(!e.State.Layers.ContainsKey(Plane.Slide)&&e.State.Layers.ContainsKey(Plane.Media)&&e.Cursor==2&&e.State.Next?.Section=="Verse","clear scope / cursor");
  need(e.Next()&&e.Cursor==3&&e.State.Layers.ContainsKey(Plane.Media),"next resumes cursor and keeps background");
  revision=e.State.Revision;e.Execute(doc.Macros[0].Actions);need(e.State.Revision==revision+1&&e.State.Layers.ContainsKey(Plane.Message)&&e.Remaining(now.AddSeconds(85))==215,"atomic macro and timer");
  revision=e.State.Revision;try{e.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:"invalid"));throw new Exception("Accepted invalid action");}catch(InvalidDataException){}
  need(e.State.Revision==revision&&e.State.Layers.ContainsKey(Plane.Media),"invalid action rolled back");
  e.Blackout();need(e.State.AudienceBlack&&e.State.Layers.ContainsKey(Plane.Slide),"blackout preserves layers");
  e.Blackout();e.Execute(new CueAction(ActionKind.SetLook,Argument:"Lyrics only"));need(e.State.LookMask==Plane.Slide,"look mask");
  var hold=e.State;var cue=doc.Library[0].Cues[0];var revised=doc with{Library=doc.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Visual=Scene.Text("Edit")}:c).ToArray()}:p).ToArray()};
  e.LoadDraft(revised,revised.Playlists[0].Id);need(ReferenceEquals(hold,e.State),"in-flight draft change isolated");
  var temp=Path.Combine(Path.GetTempPath(),"Studio-"+Guid.NewGuid()+".presenter.json");try{revised.Write(temp);var read=Workspace.Read(temp);need(read.Library[0].Cues[0].Visual.Elements[0].Value=="Edit","file roundtrip");need(Rundown.Expand(read,read.Playlists[0]).Length==7,"repeated arrangement persisted");}finally{if(File.Exists(temp))File.Delete(temp);}
  var scene=new Scene("solid",[],"#2244CC");e.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetPlane,Plane.Media,scene),new CueAction(ActionKind.SetLook,Argument:"Full program"));
  var surf=new Surface();surf.Measure(new Size(320,180));surf.Arrange(new Rect(0,0,320,180));surf.Draw(e.State);
  byte[] px=new byte[4];void sample(){surf.UpdateLayout();var bm=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);bm.Render(surf);bm.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);}
  sample();need(px[0]==204&&px[1]==68&&px[2]==34,"media render pixel "+string.Join(",",px));
  e.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("opaque",[],"#00AA00")));surf.Draw(e.State);sample();need(px[1]==170&&px[0]==0,"slide overlays media");
  e.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));surf.Draw(e.State);sample();need(px[0]==204&&px[1]==68,"clear slide reveals background");
  e.Blackout();surf.Draw(e.State);sample();need(px[0]==0&&px[1]==0&&px[2]==0,"blackout rendered black");
  var live=e.State; e.Browse(doc.Library[1].Id); need(e.Sequence.Count==1&&ReferenceEquals(live,e.State),"library browse does not take");
  need(e.Take(0)&&e.State.Current?.Title=="Announcements","library cue take");
  var nextSet=doc.Playlists[0] with {Entries=doc.Playlists[0].Entries.Reverse().ToArray()}; var change=doc with{Playlists=[nextSet]};
  var previous=e.State;e.LoadDraft(change,nextSet.Id);need(ReferenceEquals(previous,e.State)&&e.Sequence[0].Title=="Announcements","playlist reordering preserves live snapshot");
  need(!e.Next(),"detached live cursor cannot take unexpected item");
  var docs=doc with{Macros=[..doc.Macros,new Macro("Custom clear",[new CueAction(ActionKind.ClearPlanes,Plane.Prop|Plane.Message)])]};docs.Validate();need(docs.Macros.Length==3,"custom macro persisted in model");
  var model=new SceneAuthor(Scene.Text("Editable"));var obj=model.Current.Elements[0];
  var moved=SceneAuthor.Move(obj,44,34,true);model.Change(moved);need(moved.X%16==0&&moved.Y%16==0,"snap and move");
  model.Change(SceneAuthor.Resize(moved,165,-80,true));need(model.Current.Elements[0].W>obj.W,"resize");need(model.Undo()&&model.Current.Elements[0]==moved,"undo resize");need(model.Redo()&&model.Current.Elements[0].W>moved.W,"redo resize");
  model.Duplicate(obj.Id);need(model.Current.Elements.Length==2&&model.Current.Elements[1].Id!=obj.Id,"duplicate object identity");model.Reorder(model.Current.Elements[1].Id,-1);need(model.Current.Elements[0].Id!=obj.Id,"z order");
  var theme=new Theme("Test","#112233","Segoe UI","#FFCC00",80,"Left",true,false);var styled=SceneAuthor.ApplyTheme(model.Current,theme);need(styled.Background==theme.Background&&styled.Elements[0].Value=="Editable"&&styled.Elements[0].Id==model.Current.Elements[0].Id&&styled.Elements[0].Bold,"theme preserves content and identities");
  var linked=new Element(Guid.NewGuid(),ShapeType.Text,"placeholder",10,10,1900,100,Binding:"Stage message");var tpl=new StageTemplate("Test layout",new Scene("Stage", [linked],"#334455"));var stageDoc=doc with{StageTemplates=[tpl],Themes=[theme]};stageDoc.Validate();e.LoadDraft(stageDoc,stageDoc.Playlists[0].Id);
  e.Execute(new CueAction(ActionKind.SetStage,Argument:"Test layout"),new CueAction(ActionKind.SetStageMessage,Argument:"Stage only"));need(e.State.StageScene==tpl.Layout&&Surface.ResolveValue(linked,e.State)=="Stage only","stage layout and message");
  var renderStage=new Surface(true);renderStage.Measure(new Size(320,180));renderStage.Arrange(new Rect(0,0,320,180));renderStage.Draw(e.State);renderStage.UpdateLayout();var stagePixels=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);stagePixels.Render(renderStage);stagePixels.CopyPixels(new Int32Rect(160,130,1,1),px,4,0);need(px[0]==0x55&&px[1]==0x44&&px[2]==0x33,"custom stage layout renders");
  e.Execute(new CueAction(ActionKind.SetStage,Argument:"Current + next"));need(e.State.StageScene==null,"return to builtin stage layout");
  var p0=doc.Playlists[0];var seq=Rundown.Expand(doc,p0);var timeline=new ShowTimeline(Guid.NewGuid(),"Test show",p0.Id,8,false,[new(Guid.NewGuid(),0,CuePointer.From(seq[0]),[],"Open"),new(Guid.NewGuid(),2,CuePointer.From(seq[1]),[new(ActionKind.SetStageMessage,Argument:"Ready")],"Verse and message"),new(Guid.NewGuid(),5,CuePointer.From(seq[2]),[],"Chorus")]);
  var compiled=TimelineCompiler.Compile(doc,timeline);double tick=0;var fired=new List<string>();var run=new TimelineRunner(()=>tick,x=>fired.Add(x.Label));
  run.Start(compiled);need(fired.SequenceEqual(new[]{"Open"}),"zero-time marker fired");
  tick=1;run.Tick();need(fired.Count==1,"not early");tick=2;run.Tick();need(fired.Count==2,"marker fired once");run.Tick();need(fired.Count==2,"no duplicate marker");
  run.Pause();tick=10;run.Tick();need(fired.Count==2&&run.Position==2,"paused timeline stable");
  run.Seek(4);need(fired.Count==2&&run.Position==4,"seek no output");run.Resume();tick=11;run.Tick();need(fired.Count==3&&fired[2]=="Chorus","resume from seek");
  tick=20;run.Tick();need(run.Phase==RunPhase.Interrupted,"sleep interrupts instead of burst firing");
  run.Stop();need(run.Phase==RunPhase.Stopped&&run.Position==0,"stop timeline");
  var broken=timeline with{Events=[timeline.Events[0] with{Take=timeline.Events[0].Take! with{CueId=Guid.NewGuid()}}]};try{TimelineCompiler.Compile(doc,broken);throw new Exception("bad pointer accepted");}catch(InvalidDataException){count++;}
  var atomicEngine=new Engine(doc);var v=atomicEngine.State.Revision;atomicEngine.Take(1,compiled.Events[1].Actions);need(atomicEngine.State.Revision==v+1&&atomicEngine.State.StageMessage=="Ready","cue and timeline action atomic");
  need(SearchIndex.Find(doc,"hope rise").Any(x=>x.Title=="Sunday rehearsal")&&SearchIndex.Find(doc,"nonexistent phrase").Length==0,"search across slide text");
  var dir=Path.Combine(Path.GetTempPath(),"PresenterRecovery-"+Guid.NewGuid());var store=new RecoveryStore(dir);var original=store.Checkpoint(doc);var changedDoc=doc with{Name="Recovered workspace",Timelines=[timeline]};
  var latest=store.Checkpoint(changedDoc);need(store.Latest()?.Workspace.Name=="Recovered workspace","latest recovery draft");
  File.WriteAllText(latest,"invalid JSON");need(store.Latest()?.Workspace.Name==doc.Name,"fallback corrupt generation");
  var assets=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));var packaged=doc with{MediaPaths=[assets]};
  var zip=Path.Combine(dir,"test.presenter.zip");WorkspacePackage.Export(packaged,zip);var unpack=WorkspacePackage.Import(zip,dir);need(unpack.MediaPaths?.Length==1&&File.Exists(unpack.MediaPaths[0])&&unpack.MediaPaths[0]!=assets,"portable media relink");
  need(File.ReadAllBytes(unpack.MediaPaths![0]).SequenceEqual(File.ReadAllBytes(assets)),"packaged media byte equality");
  foreach(var file in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories))File.Delete(file);
  foreach(var sub in Directory.EnumerateDirectories(dir,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))Directory.Delete(sub);Directory.Delete(dir);
  var pMotion=doc.Library[0];var motionCues=pMotion.Cues.Select((c,i)=>i==0?c with{Visual=new Scene("Red",[],"#FF0000")}:i==1?c with{Visual=new Scene("Blue",[],"#0000FF"),Transition=TransitionKind.WipeLeft,TransitionSeconds=2}:c).ToArray();
  var motionDoc=doc with{Library=doc.Library.Select(p=>p.Id==pMotion.Id?p with{Cues=motionCues}:p).ToArray()};var motionEngine=new Engine(motionDoc);double animationTime=0;var surface=new Surface(false,()=>animationTime);surface.Measure(new Size(320,180));surface.Arrange(new Rect(0,0,320,180));
  motionEngine.Take(0);surface.Draw(motionEngine.State);motionEngine.Take(1);surface.Draw(motionEngine.State);animationTime=1;surface.InvalidateVisual();surface.UpdateLayout();
  var wipe=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);wipe.Render(surface);wipe.CopyPixels(new Int32Rect(40,90,1,1),px,4,0);need(px[0]==255&&px[2]==0,"wipe left half");
  wipe.CopyPixels(new Int32Rect(280,90,1,1),px,4,0);need(px[2]==255&&px[0]==0,"wipe right half");
  motionEngine.Blackout();surface.Draw(motionEngine.State);surface.UpdateLayout();var black=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);black.Render(surface);black.CopyPixels(new Int32Rect(40,90,1,1),px,4,0);need(px[0]==0&&px[2]==0,"blackout cancels transition");
  var testSurface=new Surface{TestPattern=true,SafeMargin=.1,OutputRotation=90};testSurface.Measure(new Size(320,180));testSurface.Arrange(new Rect(0,0,320,180));testSurface.UpdateLayout();
  var pattern=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);pattern.Render(testSurface);pattern.CopyPixels(new Int32Rect(1,1,1,1),px,4,0);need(px[0]==0&&px[1]==0&&px[2]==0,"output safe area");
  var profile=new MediaProfile(assets,.2,1.2,false,.6,true,"Fill");need(Math.Abs(MediaBus.EffectiveOut(profile,4)-1.2)<.001,"trim out bounded by profile");need(Math.Abs(MediaBus.EffectiveOut(profile,.9)-.9)<.001,"trim out bounded by decoder");
  var bible1=Scripture.ReadTsv("Synthetic A","Fixture attribution",new StringReader("Test\t1\t1\tFirst verse\nTest\t1\t2\tSecond verse"));
  var bible2=Scripture.ReadTsv("Synthetic B","Fixture B",new StringReader("Test\t1\t1\tAlternate first\nTest\t1\t2\tAlternate second"));
  var scripture=Scripture.CreatePresentation([bible1,bible2],"Test 1:1-2");need(scripture.Cues.Length==2&&scripture.Cues[0].Visual.Elements.Any(x=>x.Value.Contains("Alternate first")),"multi-version scripture slides");need(Scripture.Search(bible1,"Second").Length==1,"scripture search");
  var smart=new Playlist(Guid.NewGuid(),"Smart Chorus",[],"Chorus");var smartEntries=Rundown.ResolveEntries(doc,smart);need(smartEntries.Length==1&&Rundown.ResolveEntries(doc,smart)[0].Id==smartEntries[0].Id,"stable smart playlist identity");
  var metadataDoc=doc with{Library=doc.Library.Select((p,i)=>i==0?p with{Metadata=new SongMetadata("Artist","Author","Publisher","2026","12345","First")}:p).ToArray()};
  var metaEngine=new Engine(metadataDoc);metaEngine.Take(0);need(metaEngine.State.Layers[Plane.Slide].Elements.Any(e=>e.Value.Contains("CCLI 12345")),"copyright first cue");metaEngine.Take(1);need(metaEngine.State.Layers[Plane.Slide].Elements.All(e=>!e.Value.Contains("CCLI 12345")),"copyright policy");
  var maps=new[]{new MidiBinding(1,60,"next")};need(MidiMap.Resolve(0x00643C90,maps)?.Command=="next","MIDI note on");need(MidiMap.Resolve(0x00003C90,maps)==null&&MidiMap.Resolve(0x00643C80,maps)==null,"MIDI note off ignored");
  var mtc=new MtcDecoder(); MtcTime? frame=null; byte[] mtcData=[0x02,0x10,0x23,0x30,0x42,0x50,0x61,0x72];foreach(byte m in mtcData)frame=mtc.Push(0xF1,m);
  need(frame?.Hours==1&&frame.Minutes==2&&frame.Seconds==3&&frame.Frames==2&&frame.FramesPerSecond==25,"MIDI timecode decode");
  var chased=new List<string>();var chase=new TimelineRunner(()=>0,x=>chased.Add(x.Label));chase.Start(compiled);chase.FollowExternal(.3);need(chased.Count==1&&chase.Phase==RunPhase.Running,"timecode follow continuous");chase.FollowExternal(4);need(chase.Phase==RunPhase.Interrupted&&chased.Count==1,"timecode discontinuity fail closed");
  var eLogo=new Engine(doc);eLogo.Take(0);eLogo.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,Scene.Text("Background")),new CueAction(ActionKind.StartTimer,Seconds:20));eLogo.Blackout();var logo=Scene.Text("Logo");eLogo.ClearToLogo(logo);need(!eLogo.State.AudienceBlack&&eLogo.State.Layers.Count==1&&eLogo.State.Layers[Plane.Prop]==logo&&eLogo.State.TimerDeadline==null,"configured clear to logo");
  var current=eLogo.State.Current;eLogo.Execute(new CueAction(ActionKind.SetPlane,Plane.Announcement,Scene.Text("Notice")));need(eLogo.State.Current==current&&eLogo.State.Layers.ContainsKey(Plane.Announcement),"independent announcements preserve current cue");
  var lookDoc=doc with{Looks=[new Look("Full",Plane.All),new Look("Hide media",Plane.Slide,2)]};var lookEngine=new Engine(lookDoc);lookEngine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene("Red",[],"#FF0000")));lookEngine.Blackout();double lt=0;var lookSurface=new Surface(false,()=>lt);lookSurface.Measure(new Size(320,180));lookSurface.Arrange(new Rect(0,0,320,180));lookSurface.Draw(lookEngine.State);lookEngine.Execute(new CueAction(ActionKind.SetLook,Argument:"Hide media"));lookSurface.Draw(lookEngine.State);lt=1;lookSurface.InvalidateVisual();lookSurface.UpdateLayout();var half=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);half.Render(lookSurface);half.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);need(px[2]>=120&&px[2]<=135,"look half fade actual pixel");
  var shortcuts=doc with{Shortcuts=[new Shortcut("Ctrl+Shift+N","next")]};shortcuts.Validate();need(new System.Windows.Input.KeyGestureConverter().ConvertFromInvariantString(shortcuts.Shortcuts[0].Gesture) is System.Windows.Input.KeyGesture,"custom shortcut parses");
  var chordImport=ChordSong.Import(new StringReader("{title: Synthetic song}\n{key: G}\n{soc}\n[D/F#]First [G]word\nNext [Em7]line\n{eoc}\n{sov: Verse 2}\n[C]End\n{eov}"),"fallback").Presentation;
  need(chordImport.Cues.Length==2&&chordImport.Groups[0].Name=="Chorus 1"&&chordImport.Metadata?.Key=="G","ChordPro groups and key");
  var chordObject=chordImport.Cues[0].Visual.Elements[0];need(chordObject.Value=="First word\nNext line"&&chordObject.Chords?.Length==3&&chordObject.Chords[1].Start==6,"ChordPro exact lyric offset");
  var shifted=ChordSong.Transpose(chordImport,2,false);need(shifted.Metadata?.Key=="A"&&shifted.Cues[0].Visual.Elements[0].Chords![0].Label=="E/G#"&&shifted.Cues[0].Visual.Elements[0].Value==chordObject.Value,"transpose key, slash, lyric stability");
  need(ChordSong.Shift("Em7",-1,true)=="Ebm7"&&ChordSong.Shift("N.C.",4,false)=="N.C.","transposition suffix and no chord");
  need(ChordSong.ParseInline(ChordSong.FormatInline(chordObject)).Marks.SequenceEqual(chordObject.Chords!),"inline chord author roundtrip");
  var green=new Surface{OutputStyle="Green-key lyrics"};green.Measure(new Size(320,180));green.Arrange(new Rect(0,0,320,180));var bannerEngine=new Engine(doc);bannerEngine.Take(0);green.Draw(bannerEngine.State);green.UpdateLayout();var greenBitmap=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);greenBitmap.Render(green);greenBitmap.CopyPixels(new Int32Rect(20,20,1,1),px,4,0);need(px[1]==255&&px[0]==0&&px[2]==0,"green key background");
  bannerEngine.Blackout();green.Draw(bannerEngine.State);green.UpdateLayout();var greenClear=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);greenClear.Render(green);var pixels=new byte[320*180*4];greenClear.CopyPixels(pixels,320*4,0);need(Enumerable.Range(0,320*180).All(i=>pixels[4*i]==0&&pixels[4*i+1]==255&&pixels[4*i+2]==0),"green output empty under blackout");
  var planRows=ServicePlan.Read(new StringReader("Title\tCCLI\tSequence\tNotes\nSunday rehearsal\t\tVerse|Chorus|Verse|Chorus\t\nSpoken prayer\t\t\tPrivate operator note"));
  var plan=ServicePlan.Prepare(doc,"Test service",planRows);var planSequence=Rundown.Expand(plan.Workspace,plan.Playlist);need(planSequence.Length==5&&planSequence.Take(4).Select(x=>x.Section).SequenceEqual(new[]{"Verse","Chorus","Verse","Chorus"}),"local plan repeated group order");
  need(planSequence[4].Cue.Visual.Elements.Length==0&&planSequence[4].Cue.Notes=="Private operator note","unlinked plan item is blank on audience");
  need(doc.Library.Length==2&&doc.Playlists.Length==1,"plan draft does not change original workspace");
  try{ServicePlan.Prepare(doc,"Bad",[new PlanRow("Sunday rehearsal","",["Unknown section"],"")]);throw new Exception("Missing section accepted");}catch(InvalidDataException){count++;}
  var destinationDoc=doc with{Library=doc.Library.Select((p,i)=>i==1?p with{Destination=Plane.Announcement}:p).ToArray()};
  destinationDoc.Validate();var destinationEngine=new Engine(destinationDoc);destinationEngine.Take(0);var dCurrent=destinationEngine.State.Current;var dNext=destinationEngine.State.Next;var dSerial=destinationEngine.State.TakeSerial;
  destinationEngine.Take(destinationEngine.Sequence.Count-1);need(destinationEngine.State.Current==dCurrent&&destinationEngine.State.Next==dNext&&destinationEngine.State.TakeSerial==dSerial&&destinationEngine.State.AnnouncementCurrent?.Title=="Announcements","announcement destination independent of main stage");
  need(destinationEngine.State.Layers.ContainsKey(Plane.Slide)&&destinationEngine.State.Layers.ContainsKey(Plane.Announcement),"independent destination layers");
  destinationEngine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Announcement));need(destinationEngine.State.Layers.ContainsKey(Plane.Slide)&&!destinationEngine.State.Layers.ContainsKey(Plane.Announcement),"clear announcement only");
  destinationEngine.Take(5);need(destinationEngine.State.Next==null,"stage next skips announcement");
  var mediaPlan=new MediaPlaylist(Guid.NewGuid(),"Two tracks",true,false,[new(Guid.NewGuid(),assets),new(Guid.NewGuid(),assets)]);
  var deckDoc=doc with{MediaPaths=[assets],MediaPlaylists=[mediaPlan]};deckDoc.Validate();var deckEngine=new Engine(deckDoc);deckEngine.Execute(new CueAction(ActionKind.StartMediaPlaylist,Argument:mediaPlan.Id.ToString()),new CueAction(ActionKind.StopMediaPlaylist,Argument:"Visual"));
  need(deckEngine.State.MediaRequests?.Length==2&&deckEngine.State.MediaRequests[0].PlaylistId==mediaPlan.Id&&deckEngine.State.MediaRequests[1].StopKind=="Visual","ordered media playlist actions");
  var runDeck=new MediaPlaylistRun();runDeck.Start(mediaPlan);var firstToken=runDeck.Token;need(runDeck.Advance(firstToken)&&runDeck.Index==1&&runDeck.Token!=firstToken,"deck end advances repeated path by token");
  need(!runDeck.Advance(firstToken)&&runDeck.Index==1,"stale ended event ignored");need(!runDeck.Advance(runDeck.Token)&&!runDeck.Running,"deck stops after final item");
  runDeck.Start(mediaPlan with{Repeat=true});runDeck.Advance(runDeck.Token);need(runDeck.Advance(runDeck.Token)&&runDeck.Index==0,"deck repeats entire playlist");
  var pkg=Path.Combine(Path.GetTempPath(),"Presenter-deck-"+Guid.NewGuid()+".zip");var outputDir=Path.Combine(Path.GetTempPath(),"Presenter-deck-assets-"+Guid.NewGuid());WorkspacePackage.Export(deckDoc,pkg);var deckLinked=WorkspacePackage.Import(pkg,outputDir);need(deckLinked.MediaPlaylists!.Single().Items.All(i=>i.Path==deckLinked.MediaPaths!.Single()&&i.Path!=assets),"media playlist portable relinking");File.Delete(pkg);
  var calibration=new OutputCalibration(MaskLeft:.1,FeatherLeft:.2,Brightness:.5);need(calibration.Valid&&!new OutputCalibration(MaskLeft:.35,MaskRight:.35,FeatherLeft:.35).Valid,"screen calibration bounds");
  var calibrated=new Surface{Calibration=calibration};calibrated.Measure(new Size(320,180));calibrated.Arrange(new Rect(0,0,320,180));calibrated.Preview(new Scene("white",[],"#FFFFFF"));calibrated.UpdateLayout();var cbm=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);cbm.Render(calibrated);
  cbm.CopyPixels(new Int32Rect(12,90,1,1),px,4,0);need(px[2]==0,"screen matte pixel black");
  cbm.CopyPixels(new Int32Rect(64,90,1,1),px,4,0);need(px[2]>=55&&px[2]<=75,"edge feather midpoint after dim, observed "+px[2]);
  cbm.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);need(px[2]>=125&&px[2]<=132,"software brightness half");
  calibrated.Calibration=new OutputCalibration(FlipHorizontal:true);calibrated.Preview(new Scene("mirror",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,960,1080,"#FF0000")],"#0000FF"));calibrated.UpdateLayout();var mirror=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);mirror.Render(calibrated);mirror.CopyPixels(new Int32Rect(280,90,1,1),px,4,0);need(px[2]==255&&px[0]==0,"horizontal mirror pixel");
  var missing=Path.Combine(Path.GetTempPath(),"Presenter-missing-"+Guid.NewGuid(),"silent.wav");var missingDoc=doc with{MediaPaths=[missing],MediaPlaylists=[new MediaPlaylist(Guid.NewGuid(),"Missing cue",true,false,[new(Guid.NewGuid(),missing)])],MediaProfiles=[new MediaProfile(missing)]};missingDoc.Validate();
  var proposed=MediaRelink.Find(missingDoc,[assets]);need(proposed.Length==1&&proposed[0].Candidates.Single()==assets,"media relink exact filename match");
  var repaired=MediaRelink.Apply(missingDoc,new Dictionary<string,string>{{missing,assets}});need(repaired.MediaPaths!.Single()==assets&&repaired.MediaProfiles!.Single().Path==assets&&repaired.MediaPlaylists!.Single().Items[0].Path==assets&&missingDoc.MediaPaths!.Single()==missing,"relink all references and preserve source draft");
  try{MediaRelink.Apply(repaired,new Dictionary<string,string>{{assets,assets}});throw new Exception("Existing source overwritten by relink");}catch(InvalidDataException){count++;}
  var styledSurface=new Surface();styledSurface.Measure(new Size(320,180));styledSurface.Arrange(new Rect(0,0,320,180));styledSurface.Preview(new Scene("Styled text",[new Element(Guid.NewGuid(),ShapeType.Text,"TEST",100,200,1720,680,"#FFFFFF",400,"Center",Bold:true,Decoration:new Decoration("#FF0000",25,"#00FF00",45,30,0,"Center",0,true,false,false))],"#000000"));styledSurface.UpdateLayout();var styledBitmap=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);styledBitmap.Render(styledSurface);var styledPixels=new byte[320*180*4];styledBitmap.CopyPixels(styledPixels,320*4,0);int outlineCount=0,shadowCount=0;for(int i=0;i<styledPixels.Length;i+=4){if(styledPixels[i+2]>160&&styledPixels[i]<80&&styledPixels[i+1]<80)outlineCount++;if(styledPixels[i+1]>160&&styledPixels[i]<80&&styledPixels[i+2]<80)shadowCount++;}need(outlineCount>100&&shadowCount>100,"rendered text outline and shadow pixels");
  styledSurface.Preview(new Scene("Rounded shape",[new Element(Guid.NewGuid(),ShapeType.Rectangle,"",200,200,1520,680,"#FF0000",GradientEnd:"#0000FF",Decoration:new Decoration(CornerRadius:250))],"#000000"));styledSurface.UpdateLayout();var round=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);round.Render(styledSurface);round.CopyPixels(new Int32Rect(34,34,1,1),px,4,0);need(px[0]==0&&px[2]==0,"rounded rectangle corner");round.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);need(px[0]>50&&px[2]>50,"gradient rounded rectangle interior");
  need(!new Decoration(OutlineWidth:100).Valid,"invalid decoration bounded");
  var collection=new LibraryCollection(Guid.NewGuid(),"Rehearsal library",[doc.Library[0].Id]);var libraryDoc=doc with{LibraryCollections=[collection]};libraryDoc.Validate();
  need(LibraryCollections.Filter(libraryDoc,collection.Id,"").Single().Id==doc.Library[0].Id&&LibraryCollections.Filter(libraryDoc,null,"").Length==2,"library filters without deleting presentations");
  var assigned=LibraryCollections.Assign(libraryDoc,collection.Id,doc.Library[1].Id,true);need(LibraryCollections.Filter(assigned,collection.Id,"").Length==2&&libraryDoc.LibraryCollections![0].Presentations.Length==1,"library membership immutable");
  var removed=LibraryCollections.Assign(assigned,collection.Id,doc.Library[0].Id,false);need(removed.Library.Length==2&&Rundown.Expand(removed,removed.Playlists[0]).Length==7,"library removal preserves playlist occurrences");
  var styledTheme=new Theme("Advanced", "#000000","Segoe UI","#E0E0E0",100,"Center",true,false,"#FF3300",new Decoration("#330000",2),false);var sampleTheme=new Scene("Preserve",[new(Guid.NewGuid(),ShapeType.Text,"Lyric",10,20,1000,600,Chords:[new ChordMark(0,1,"C")])],"#123456");
  var themeApplied=SceneAuthor.ApplyTheme(sampleTheme,styledTheme);need(themeApplied.Background==sampleTheme.Background&&themeApplied.Elements[0].Chords!.Single().Label=="C"&&themeApplied.Elements[0].GradientEnd=="#FF3300"&&themeApplied.Elements[0].Decoration?.OutlineWidth==2,"advanced theme preserves lyrics and chords with optional background");
  var repeated=doc.Library[0];var dupe=DraftChange.Duplicate(repeated,"Clone");need(dupe.Id!=repeated.Id&&dupe.Cues.Select(c=>c.Id).Intersect(repeated.Cues.Select(c=>c.Id)).Count()==0&&dupe.Arrangements.Single().GroupIds.Length==repeated.Arrangements.Single().GroupIds.Length,"duplicate presentation remaps identities");
  var editedP=DraftChange.DuplicateCue(repeated,repeated.Groups[0].Id,0);var pointer=timeline.Events[1].Take!;var withTimeline=doc with{Timelines=[timeline],Calendar=[new ScheduledTake(Guid.NewGuid(),"Scheduled",now,doc.Playlists[0].Id,pointer)]};
  var remapped=DraftChange.RemapPointers(withTimeline,withTimeline with{Library=withTimeline.Library.Select(p=>p.Id==repeated.Id?editedP:p).ToArray()});need(TimelineCompiler.Compile(remapped,remapped.Timelines![0]).Events[1].TakeIndex==2&&remapped.Calendar![0].Cue.CueId==pointer.CueId,"duplicate cue remaps later timeline and calendar cue");
  var removedP=DraftChange.RemoveCue(repeated, pointer.CueId);var disabled=DraftChange.RemapPointers(withTimeline,withTimeline with{Library=withTimeline.Library.Select(p=>p.Id==repeated.Id?removedP:p).ToArray()});need(disabled.Timelines![0].Events[1].Take!.CueId==Guid.Empty&&disabled.Calendar![0].Cue.CueId==Guid.Empty,"removed scheduled cue fails closed");
  var keyed=doc with{Library=doc.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==2?c with{Hotkey="C"}:c).ToArray()}:p).ToArray()};keyed.Validate();var keyedSeq=Rundown.Expand(keyed,keyed.Playlists[0]);need(CueHotkeys.Find(keyedSeq,0,"c")==2&&CueHotkeys.Find(keyedSeq,2,"C")==4&&CueHotkeys.Find(keyedSeq,4,"C")==2,"per-presentation repeated cue hotkey cycling");
  var keyedCopy=DraftChange.DuplicateCue(keyed.Library[0],keyed.Library[0].Groups[2].Id,0);need(keyedCopy.Cues.Count(c=>c.Hotkey=="C")==1,"duplicate slide clears duplicated hotkey");
  var historyTest=new DraftHistory(2);var rev0=new DraftRevision(doc,doc.Playlists[0].Id);var movedPlaylist=PlaylistDraft.Move(doc.Playlists[0],doc.Playlists[0].Entries[0].Id,doc.Playlists[0].Entries.Length);var movedWorkspace=doc with{Playlists=[movedPlaylist]};var rev1=new DraftRevision(movedWorkspace,movedPlaylist.Id);
  historyTest.Commit(rev0);need(historyTest.Undo(rev1)==rev0&&historyTest.Redo(rev0)==rev1,"draft undo/redo exact snapshots");
  historyTest.Undo(rev1);historyTest.Commit(rev0);need(!historyTest.CanRedo,"new draft clears redo");
  need(movedPlaylist.Entries[0].Id==doc.Playlists[0].Entries[1].Id&&movedPlaylist.Entries[1].Id==doc.Playlists[0].Entries[0].Id,"playlist drag move preserves entry IDs");
  var inserted=PlaylistDraft.Insert(movedPlaylist,doc.Library[0],1);need(inserted.Entries.Length==3&&inserted.Entries[1].PresentationId==doc.Library[0].Id&&inserted.Entries[1].Id!=movedPlaylist.Entries[0].Id,"library drag inserts independent entry");
  var reorderEngine=new Engine(doc);reorderEngine.Take(0);var liveBeforeReorder=reorderEngine.State;reorderEngine.LoadDraft(movedWorkspace,movedPlaylist.Id);need(reorderEngine.State==liveBeforeReorder&&reorderEngine.Cursor==1,"playlist reorder preserves live snapshot and remaps cursor");
  var timerA=new NamedTimer(Guid.NewGuid(),"Doors",NamedTimerMode.Countdown,60);var timerB=new NamedTimer(Guid.NewGuid(),"Elapsed",NamedTimerMode.CountUp,0);var timerDoc=doc with{NamedTimers=[timerA,timerB]};var tc=now;var te=new Engine(timerDoc,()=>tc);
  te.Execute(new CueAction(ActionKind.StartNamedTimer,Argument:timerA.Id.ToString()),new CueAction(ActionKind.StartNamedTimer,Argument:timerB.Id.ToString()));tc=now.AddSeconds(12);
  need(te.State.NamedTimerStates!.Single(t=>t.Id==timerA.Id).Format(tc)=="00:00:48"&&(te.State.NamedTimerStates??[]).Single(t=>t.Id==timerB.Id).Format(tc)=="00:00:12","two independent timer modes");
  te.Execute(new CueAction(ActionKind.PauseNamedTimer,Argument:timerA.Id.ToString()));tc=now.AddSeconds(20);need(te.State.NamedTimerStates!.Single(t=>t.Id==timerA.Id).Value(tc)==48&&(te.State.NamedTimerStates??[]).Single(t=>t.Id==timerB.Id).Value(tc)==20,"pause isolated timer");
  te.Execute(new CueAction(ActionKind.ResumeNamedTimer,Argument:timerA.Id.ToString()));tc=now.AddSeconds(25);need(te.State.NamedTimerStates!.Single(t=>t.Id==timerA.Id).Value(tc)==43,"resume timer");
  te.Execute(new CueAction(ActionKind.ResetNamedTimer,Argument:timerB.Id.ToString()));need(te.State.NamedTimerStates!.Single(t=>t.Id==timerB.Id).Value(tc)==0,"count-up reset paused");
  var bound=new Element(Guid.NewGuid(),ShapeType.Text,"",0,0,100,100,Binding:"Named timer",TimerId:timerA.Id);
  var timerStage=timerDoc with{NamedTimers=[timerB,timerA],StageTemplates=[new("Countdown",new Scene("timer",[bound]))]};
  timerStage.Validate();
  need(invalidInput(()=>(timerStage with{NamedTimers=[timerB]}).Validate())&&invalidInput(()=>(timerStage with{NamedTimers=null}).Validate()),
   "a stage timer must resolve to its own preset even when other timers exist");
  var timerStart=new CueAction(ActionKind.StartNamedTimer,Argument:timerA.Id.ToString());
  var timerAdjust=new CueAction(ActionKind.AdjustTimer,Argument:timerA.Id.ToString(),Seconds:5);
  var timerMacro=timerDoc with{Macros=[new("Countdown",[timerStart,timerAdjust])]};
  timerMacro.Validate();
  need(invalidInput(()=>(timerMacro with{NamedTimers=[null!,timerA]}).Validate())&&invalidInput(()=>(timerMacro with{NamedTimers=[timerB]}).Validate()),
   "workspace rejects null presets and macro targets missing from the timer list");
  var malformedTimers=timerDoc with{NamedTimers=[null!,timerB]};
  need(invalidInput(()=>malformedTimers.ValidateAction(timerStart))&&invalidInput(()=>malformedTimers.ValidateAction(timerAdjust)),
   "standalone timer actions reject missing targets without dereferencing a null preset");
  te.Execute(new CueAction(ActionKind.StopAllTimers));need(te.State.NamedTimerStates!.Length==0,"clear every named timer");
  var clearGroup=new ClearProfile(Guid.NewGuid(),"Lyrics and timers",Plane.Slide,true,true,true,true);var clearDoc=timerDoc with{ClearProfiles=[clearGroup]};var clearEngine=new Engine(clearDoc,()=>now);clearEngine.Take(0);clearEngine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,Scene.Text("background")),new CueAction(ActionKind.StartNamedTimer,Argument:timerA.Id.ToString()));var clearCursor=clearEngine.Cursor;var clearRev=clearEngine.State.Revision;clearEngine.Execute(new CueAction(ActionKind.ClearProfile,Argument:clearGroup.Id.ToString()));
  need(clearEngine.State.Revision==clearRev+1&&clearEngine.Cursor==clearCursor&&clearEngine.State.Current!=null&&clearEngine.State.Next==null&&!clearEngine.State.Layers.ContainsKey(Plane.Slide)&&clearEngine.State.Layers.ContainsKey(Plane.Media),"clear group atomic scope and retained cursor");
  need(clearEngine.State.NamedTimerStates!.Length==0&&clearEngine.State.MediaRequests!.Single().StopKind=="AudioAll"&&clearEngine.State.AutomationStopSerial==1,"clear profile explicit timer audio and automation stop");
  var audienceA=new DisplayProfile(Guid.NewGuid(),"Front",false);var audienceB=new DisplayProfile(Guid.NewGuid(),"Lobby",false);var routesLook=new Look("Route look",Plane.All,0,[new(audienceA.Id,Plane.Slide),new(audienceB.Id,Plane.Media)]);
  var routesDoc=doc with{Displays=[audienceA,audienceB],Looks=[routesLook]};routesDoc.Validate();var routesEngine=new Engine(routesDoc);need(routesLook.For(audienceA.Id)==Plane.Slide&&routesLook.For(audienceB.Id)==Plane.Media&&routesEngine.State.LookRoutes?.Length==2,"per-screen look route resolution");
  routesEngine.LoadDraft(routesDoc with{Looks=[routesLook with{Routes=[new(audienceA.Id,Plane.None)]}]},routesDoc.Playlists[0].Id);need(routesEngine.State.LookRoutes!.Single(r=>r.DisplayId==audienceA.Id).Planes==Plane.Slide,"draft look edits preserve live route snapshot");routesEngine.Execute(new CueAction(ActionKind.SetLook,Argument:routesLook.Name));need(routesEngine.State.LookRoutes!.Single().Planes==Plane.None,"take look updates route mask");
  var routeSurf=new Surface();routeSurf.Measure(new Size(320,180));routeSurf.Arrange(new Rect(0,0,320,180));routesEngine.Take(0);routesEngine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene("red",[],"#FF0000")),new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("blue",[],"#0000FF")));routeSurf.Draw(routesEngine.State with{LookMask=Plane.Media});routeSurf.UpdateLayout();var routeBmp=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);routeBmp.Render(routeSurf);routeBmp.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);need(px[2]==255&&px[0]==0,"route renders media independently");
  need(RemoteScope.AllowedBind(System.Net.IPAddress.Loopback)&&RemoteScope.PrivateV4(System.Net.IPAddress.Parse("192.168.1.42"))&&RemoteScope.PrivateV4(System.Net.IPAddress.Parse("172.31.1.2"))&&!RemoteScope.AllowedBind(System.Net.IPAddress.Any)&&!RemoteScope.AllowedBind(System.Net.IPAddress.Parse("8.8.8.8")),"remote binding rejects wildcard and public addresses");
  var projection=OutputProjection.Apply(routesEngine.State,audienceA,null,null);need(projection.LookMask==Plane.None&&routesEngine.State.LookMask==Plane.All,"output projection isolates dynamic route");var fixedProjection=OutputProjection.Apply(routesEngine.State,audienceB,null,Plane.Media);need(fixedProjection.LookMask==Plane.Media,"fixed recording output mask");
  var fixedStageScene=Scene.Text("Frozen stage");var stageProfile=new DisplayProfile(Guid.NewGuid(),"Stage",true,StageLayout:"Custom");var stageProjection=OutputProjection.Apply(routesEngine.State,stageProfile,fixedStageScene,null);need(stageProjection.StageScene==fixedStageScene&&stageProjection.StageLayout=="Custom"&&routesEngine.State.StageScene!=fixedStageScene,"fixed stage layout projection isolated");
  var health=PreflightReport.Analyze(missingDoc,[],["Segoe UI"],now);need(health.Any(x=>x.Severity==IssueSeverity.Error&&x.Area=="Missing media"),"preflight detects real missing path");
  var badScreen=new DisplayProfile(Guid.NewGuid(),"Missing projector",false,Device:"monitor-absent");var health2=PreflightReport.Analyze(disabled with{Displays=[badScreen]},[],["Segoe UI"],now);need(health2.Any(x=>x.Area=="Screen"&&x.Severity==IssueSeverity.Error)&&health2.Any(x=>x.Area=="Calendar"&&x.Severity==IssueSeverity.Error),"preflight catches missing screen and disabled scheduled cue");
  var sessionRoot=Path.Combine(Path.GetTempPath(),"StudioSession-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(sessionRoot);
  var sessionFile=Path.Combine(sessionRoot,"Show.presenter.json");var prefFile=Path.Combine(sessionRoot,"prefs.json");
  try{
   var snap=WorkspaceFiles.Save(sessionFile,doc,null);need(WorkspaceFiles.Open(sessionFile).Hash==snap.Hash,"workspace session content hash");
   var newer=doc with{Name="New workspace edit"};var updated=WorkspaceFiles.Save(sessionFile,newer,snap.Hash);need(updated.Hash!=snap.Hash&&WorkspaceFiles.Open(sessionFile).Document.Name==newer.Name,"guarded atomic save");
   bool conflict=false;try{WorkspaceFiles.Save(sessionFile,doc,snap.Hash);}catch(WorkspaceConflictException){conflict=true;}
   need(conflict&&WorkspaceFiles.Open(sessionFile).Hash==updated.Hash&&!Directory.EnumerateFiles(sessionRoot,"*.writing").Any(),"external writer protected and temporary file removed");
   var prefs=new SessionPreferences().Touch(sessionFile,doc.Playlists[0].Id).Touch(sessionFile,Guid.Empty).Touch(@"\\server\share\remote.presenter.json",Guid.Empty) with{RestoreLast=true};
   var sessionStore=new SessionPreferenceStore(prefFile);sessionStore.Write(prefs);var loadedPrefs=sessionStore.Read();need(loadedPrefs.RestoreLast&&loadedPrefs.Recent?.Length==1&&loadedPrefs.Recent[0].Playlist==Guid.Empty,"recent workspace deduplication, local-only restore");
   need(loadedPrefs.Forget(sessionFile).Recent?.Length==0,"forget recent path without deleting workspace");
   File.WriteAllText(prefFile,"bad json");need(!sessionStore.Read().RestoreLast&&sessionStore.Read().Recent==null,"corrupt startup preferences fail safely");
   var safeEngine=new Engine(WorkspaceFiles.Open(sessionFile).Document);need(safeEngine.State.AudienceBlack&&safeEngine.State.Layers.Count==0&&safeEngine.State.Current==null&&safeEngine.Cursor==-1,"reopened workspace starts blank and idle");
  }finally{foreach(var f in new[]{sessionFile,prefFile})if(File.Exists(f))File.Delete(f);if(!Directory.EnumerateFileSystemEntries(sessionRoot).Any())Directory.Delete(sessionRoot);}
  need(ChordNotation.Format("D/F#","G",ChordDisplay.Nashville)=="5/7"&&ChordNotation.Format("Em7","G",ChordDisplay.Nashville)=="6m7","Nashville root quality and inversion");
  need(ChordNotation.Format("Em7","G",ChordDisplay.Roman)=="vi7"&&ChordNotation.Format("Bbmaj7","C",ChordDisplay.Roman)=="bVIImaj7","Roman degree quality");
  need(ChordNotation.Format("C","A minor",ChordDisplay.Nashville)=="b3"&&ChordNotation.Format("Am","A minor",ChordDisplay.Nashville)=="1m","minor tonic relative degrees");
  need(ChordNotation.Format("N.C.","G",ChordDisplay.Nashville)=="N.C."&&ChordNotation.Format("E/F#","",ChordDisplay.Roman)=="E/F#","unknown key and no chord are preserved");
  need(ChordSong.Shift("F♯m7/B♭",2,false)=="G#m7/C"&&ChordNotation.TransposeKey("F minor",2,true)=="G minor","unicode accidental and spelled key transposition");
  var chordPlaylist=new Playlist(Guid.NewGuid(),"Test chord set",[new Entry(Guid.NewGuid(),chordImport.Id,chordImport.Arrangements[0].Id)]);
  var chordStageDoc=doc with{Library=[chordImport],Playlists=[chordPlaylist]};var chordStageEngine=new Engine(chordStageDoc);chordStageEngine.Take(0);var chordLive=chordStageEngine.State;
  var chordBind=new Element(Guid.NewGuid(),ShapeType.Text,"",0,0,1200,400,Binding:"Current numbers");
  need(Surface.ResolveValue(chordBind,chordLive).Contains("5/7")&&Surface.ResolveValue(chordBind,chordLive).Contains("First word"),"actual stage Nashville binding");
  need(Surface.ResolveValue(chordBind with{Binding="Current Roman"},chordLive).Contains("V/VII")&&!Surface.ResolveValue(chordBind with{Binding="Current chord-only"},chordLive).Contains("First word"),"Roman and chord-only stage binding");
  need(Surface.ResolveValue(chordBind with{Binding="Current key"},chordLive)=="G","live stage key snapshot");
  chordStageEngine.LoadDraft(chordStageDoc with{Library=[shifted]},chordPlaylist.Id);need(Surface.ResolveValue(chordBind with{Binding="Current key"},chordStageEngine.State)=="G","draft key edits do not change live key");
  chordStageEngine.Take(0);chordStageEngine.Execute(new CueAction(ActionKind.SetStage,Argument:"Numbers only"));need(chordStageEngine.State.Current?.Key=="A"&&chordStageEngine.State.StageLayout=="Numbers only","explicit take changes key; number-only layout accepted");
  foreach(var graphicType in GraphicShapes.Types.Where(t=>t!=ShapeType.Rectangle)){
   var gs=new Surface();gs.Measure(new Size(320,180));gs.Arrange(new Rect(0,0,320,180));gs.Preview(new Scene("Graphic", [new(Guid.NewGuid(),graphicType,"",200,200,1520,680,"#FF0000")],"#000000"));gs.UpdateLayout();
   var bitmap=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);bitmap.Render(gs);bitmap.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);
   need(px[2]>200,graphicType+" real center pixel");bitmap.CopyPixels(new Int32Rect(34,34,1,1),px,4,0);need(px[2]<30,graphicType+" transparent outside contour");gs.StopRenderingTimers();
  }
  var richBase=new TextRunStyle("#FF0000","Arial",80,true,false,true,false);
  var richAlt=new TextRunStyle("#00FF00",Size:70,Italic:true);
  var richRuns=RichText.Apply("abcdefgh",null,1,6,richBase);
  var richPatched=RichText.Apply("abcdefgh",richRuns,3,2,richAlt);
  need(richPatched.Length==3&&richPatched[0].Start==1&&richPatched[0].Length==2&&richPatched[1].Start==3&&richPatched[1].Style==richAlt&&richPatched[2].Start==5,"selection style splits overlapping ranges");
  var richInserted=RichText.Remap("abcdefgh","abcXXdefgh",richPatched);
  need(richInserted[^1].Start==7&&richInserted[1].Start==5&&RichText.Valid("abcXXdefgh",richInserted),"text insertion shifts unchanged suffix styles");
  var richWithin=RichText.Remap("abcdefgh","abZcdefgh",richRuns);
  need(richWithin.Single().Length==7,"inserted characters inside uniform run inherit style");
  var richSlice=RichText.Slice(richRuns,4,4);need(richSlice.Single().Start==0&&richSlice.Single().Length==3,"reflow split keeps relative style indices");
  need(!RichText.Valid("A😀B",[new TextStyleSpan(2,1,richBase)]),"reject split surrogate character");
  var richScene=new Scene("Rich", [new Element(Guid.NewGuid(),ShapeType.Text,"RED   GREEN",50,100,1820,880,"#FFFFFF",160,"Center",TextStyles:[new TextStyleSpan(0,3,new("#FF0000",Bold:true)),new TextStyleSpan(6,5,new("#00FF00",Italic:true))])],"#000000");
  Workspace.ValidateScene(richScene);var richSurface=new Surface();richSurface.Measure(new Size(480,270));richSurface.Arrange(new Rect(0,0,480,270));richSurface.Preview(richScene);richSurface.UpdateLayout();
  var richBmp=new RenderTargetBitmap(480,270,96,96,PixelFormats.Pbgra32);richBmp.Render(richSurface);var richPixels=new byte[480*270*4];richBmp.CopyPixels(richPixels,480*4,0);
  int redCount=0,greenCount=0;for(int i=0;i<richPixels.Length;i+=4){if(richPixels[i+2]>180&&richPixels[i+1]<40)redCount++;if(richPixels[i+1]>180&&richPixels[i+2]<40)greenCount++;}
  need(redCount>100&&greenCount>100,"actual WPF rich text distinct character-run colors");
  var richDoc=doc with{Library=doc.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Visual=richScene}:c).ToArray()}:p).ToArray()};richDoc.Validate();var richSerialized=System.Text.Json.JsonSerializer.Serialize(richDoc);var richDecoded=System.Text.Json.JsonSerializer.Deserialize<Workspace>(richSerialized)!;need(richDecoded.Library[0].Cues[0].Visual.Elements[0].TextStyles!.SequenceEqual(richScene.Elements[0].TextStyles!),"rich text workspace roundtrip");
  var followDoc=doc with{Library=doc.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Follow=new AutoFollow(.5)}:j==3?c with{Follow=new AutoFollow(.5,AutoFollowMode.LoopEntry)}:c).ToArray()}:p with{Destination=Plane.Announcement,Cues=p.Cues.Select(c=>c with{Follow=new AutoFollow(.5,AutoFollowMode.LoopEntry)}).ToArray()}).ToArray()};followDoc.Validate();
  double followClock=0;var followEngine=new Engine(followDoc);var follower=new AutoFollowRunner(()=>followClock);follower.Arm(followEngine);
  followClock=.6;need(!follower.Tick(followEngine)&&followEngine.Cursor==-1,"arming never takes a cue automatically");
  followEngine.Take(0);follower.Observe(followEngine);followClock=.9;need(!follower.Tick(followEngine)&&followEngine.Cursor==0,"auto-advance waits exact cue duration");
  followClock=1.2;need(follower.Tick(followEngine)&&followEngine.Cursor==1&&follower.Armed&&follower.Remaining==0,"auto-advance takes next ordered cue; untimed holds");
  followEngine.Take(5);follower.Observe(followEngine);followClock=1.8;need(follower.Tick(followEngine)&&followEngine.Cursor==0,"loop follows entry boundary rather than next presentation");
  followEngine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));follower.Observe(followEngine);followClock=2.4;need(!follower.Armed&&!follower.Tick(followEngine),"cleared cue disarms auto follow");
  follower.Arm(followEngine);followEngine.Take(0);follower.Observe(followEngine);followClock=5;need(!follower.Tick(followEngine)&&!follower.Armed,"stall disarms instead of catching up");
  follower.Arm(followEngine);followEngine.Take(6);follower.Observe(followEngine);var mainTake=followEngine.State.TakeSerial;var anyTake=followEngine.State.CueSerial;followClock=5.6;need(follower.Tick(followEngine)&&followEngine.Cursor==6&&followEngine.State.TakeSerial==mainTake&&followEngine.State.CueSerial==anyTake+1,"announcement auto-loop retains main take serial");
  followEngine.Blackout();follower.Observe(followEngine);need(!follower.Armed,"blackout disarms timed cue");
  var followJson=System.Text.Json.JsonSerializer.Deserialize<Workspace>(System.Text.Json.JsonSerializer.Serialize(followDoc))!;need(followJson.Library[0].Cues[0].Follow?.Seconds==.5&&followJson.Library[0].Cues[3].Follow?.Mode==AutoFollowMode.LoopEntry,"cue timing persists in workspace");
  var backgroundSample=new Scene("Gradient",[],"#FF0000",new BackgroundEffect("#0000FF",0));
  var backgroundSurface=new Surface();backgroundSurface.Measure(new Size(320,180));backgroundSurface.Arrange(new Rect(0,0,320,180));backgroundSurface.Preview(backgroundSample);backgroundSurface.UpdateLayout();
  byte[] bgPixel=new byte[4];var bgBitmap=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);bgBitmap.Render(backgroundSurface);bgBitmap.CopyPixels(new Int32Rect(8,90,1,1),bgPixel,4,0);
  need(bgPixel[2]>230&&bgPixel[0]<30,"rendered horizontal background left color");bgBitmap.CopyPixels(new Int32Rect(311,90,1,1),bgPixel,4,0);need(bgPixel[0]>230&&bgPixel[2]<30,"rendered horizontal background right color");
  backgroundSurface.Preview(new Scene("Vignette",[],"#FFFFFF",new BackgroundEffect(Vignette:1)));backgroundSurface.UpdateLayout();var vignetteBitmap=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);vignetteBitmap.Render(backgroundSurface);vignetteBitmap.CopyPixels(new Int32Rect(160,90,1,1),bgPixel,4,0);need(bgPixel[2]>240,"vignette retains center");vignetteBitmap.CopyPixels(new Int32Rect(0,0,1,1),bgPixel,4,0);need(bgPixel[2]<40,"vignette darkens edges");
  var drifting=new BackgroundEffect("#0000FF",0,Motion:BackgroundMotion.Drift,Period:20);need(Math.Abs(drifting.At(5).Angle-35)<.01&&Math.Abs(drifting.At(15).Angle+35)<.01,"deterministic background motion timing");
  var bgTheme=new Theme("Background test","#FF0000","Arial","#FFFFFF",64,"Center",false,false,BackgroundEffect:drifting);need(SceneAuthor.ApplyTheme(Scene.Text("Example"),bgTheme).BackgroundEffect==drifting&&SceneAuthor.ApplyTheme(backgroundSample,bgTheme with{ApplyBackground=false}).BackgroundEffect==backgroundSample.BackgroundEffect,"theme apply preserves background effect choice");
  double bgClock=0;var movingSurface=new Surface(time:()=>bgClock);movingSurface.Measure(new Size(320,180));movingSurface.Arrange(new Rect(0,0,320,180));var bgEngine=new Engine(doc);bgEngine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,backgroundSample with{BackgroundEffect=drifting}));if(bgEngine.State.AudienceBlack)bgEngine.Blackout();movingSurface.Draw(bgEngine.State);movingSurface.UpdateLayout();
  var frameA=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);frameA.Render(movingSurface);frameA.CopyPixels(new Int32Rect(160,15,1,1),bgPixel,4,0);int beforeRed=bgPixel[2];
  var secondMovingSurface=new Surface(time:()=>bgClock);secondMovingSurface.Measure(new Size(320,180));secondMovingSurface.Arrange(new Rect(0,0,320,180));secondMovingSurface.Draw(bgEngine.State);bgClock=5;secondMovingSurface.InvalidateVisual();secondMovingSurface.UpdateLayout();var frameB=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);frameB.Render(secondMovingSurface);frameB.CopyPixels(new Int32Rect(160,15,1,1),bgPixel,4,0);need(Math.Abs(beforeRed-bgPixel[2])>8,"actual live background drift changes rendered pixels: "+beforeRed+" / "+bgPixel[2]);movingSurface.StopRenderingTimers();secondMovingSurface.StopRenderingTimers();
  need(new StreamSettings().Valid&&!new StreamSettings(701,400,23,100).Valid,"bounded stream quality");
  var protectedEndpoint=StreamEndpoint.Parse("rtmps://example.invalid/live/secret-test-key");need(StreamEndpoint.HostLabel(protectedEndpoint)=="rtmps://example.invalid"&&!StreamEndpoint.HostLabel(protectedEndpoint).Contains("secret"),"stream key excluded from displayed destination");
  bool badStream=false;try{StreamEndpoint.Parse("file:///C:/test.flv");}catch(InvalidDataException){badStream=true;}need(badStream,"non-RTMP stream destination rejected");
  need(NetworkVideoEndpoint.Parse("rtmp://127.0.0.1:1935/live/studio",true).Host=="127.0.0.1"&&NetworkVideoEndpoint.Parse("rtsp://example.invalid/camera",false).Scheme=="rtsp","explicit supported network video modes");
  bool wildcardRejected=false,publicRejected=false;try{NetworkVideoEndpoint.Parse("rtmp://0.0.0.0:1935/live/studio",true);}catch(InvalidDataException){wildcardRejected=true;}try{NetworkVideoEndpoint.Parse("rtmp://8.8.8.8:1935/live/studio",true);}catch(InvalidDataException){publicRejected=true;}need(wildcardRejected&&publicRejected,"network video rejects wildcard and public listeners");
  var inputPcm=new byte[]{0x30,0x75,0xd0,0x8a};var mixResult=PcmMix.Combine(inputPcm,inputPcm,1,false);need(BitConverter.ToInt16(mixResult,0)==short.MaxValue&&BitConverter.ToInt16(mixResult,2)==short.MinValue,"PCM mix saturates without wrapping");
  need(PcmMix.Combine(inputPcm,inputPcm,1,true).SequenceEqual(inputPcm),"muted input leaves presenter PCM unchanged");
  using(var hub=new PcmFanout()){using var fa=hub.Subscribe();using var fb=hub.Subscribe();hub.Publish(inputPcm);need(fa.Pull(4).SequenceEqual(inputPcm)&&fb.Pull(4).SequenceEqual(inputPcm),"independent audio feed cursors");need(fa.Pull(4).All(b=>b==0)&&fa.Underrun==4&&fb.Underrun==0,"audio feed underrun remains isolated");hub.Dispose();need(!fa.Active&&!fb.Active,"closing input invalidates all subscribed capture feeds");}
  VerifyPcmReaders(need);
  need(AudioInputBus.ParseDevices("[dshow @ 123] \"Microphone A\" (audio)\n[dshow @ 123] \"Camera\" (video)\n").Single().Name=="Microphone A","audio device parser excludes video inputs");
  var oscDevice=new DeviceCommand(Guid.NewGuid(),"OSC",DeviceProtocol.OscUdp,"127.0.0.1",9000,"/cue\ni:7\nf:1.5\ns:go");
  var oscPacket=DevicePacket.Encode(oscDevice);need(Convert.ToHexString(oscPacket)=="2F637565000000002C69667300000000000000073FC00000676F0000","OSC address, type tags, padding and big endian data");
  var artDevice=new DeviceCommand(Guid.NewGuid(),"Light",DeviceProtocol.ArtDmxUdp,"192.168.1.2",6454,"0,255",258);var artBytes=DevicePacket.Encode(artDevice);need(Convert.ToHexString(artBytes)=="4172742D4E6574000050000E00000201000200FF","ArtDmx header, universe and levels");
  need(!((oscDevice with{Host="0.0.0.0"}).Valid)&&!((oscDevice with{Host="8.8.8.8"}).Valid)&&!((oscDevice with{Host="192.168.1.255"}).Valid),"device outputs reject wildcard, public and broadcast");
  var ddoc=doc with{DeviceCommands=[oscDevice]};var dengine=new Engine(ddoc);dengine.Execute(new CueAction(ActionKind.SendDevice,Argument:oscDevice.Id.ToString()));need(dengine.State.DeviceRequests?.Single().Command==oscDevice&&dengine.State.DeviceSerial==1,"device cue emits immutable request");
  dengine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:"test"));need(dengine.State.DeviceRequests?.Length==0&&dengine.State.DeviceSerial==1,"unrelated cue action does not replay device command");
  var sourceMerge=doc with{DeviceCommands=[oscDevice],Library=doc.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Actions=[new CueAction(ActionKind.SendDevice,Argument:oscDevice.Id.ToString())]}:c).ToArray()}:p).ToArray(),LibraryCollections=[new LibraryCollection(Guid.NewGuid(),"Source library",[doc.Library[0].Id])]};
  var mergedLibrary=WorkspaceMerge.Libraries(doc,sourceMerge);need(mergedLibrary.Presentations==2&&mergedLibrary.Workspace.Library.Length==4&&mergedLibrary.Workspace.Library.Take(2).SequenceEqual(doc.Library),"workspace merge preserves original identities and adds independent copies");
  need(mergedLibrary.Workspace.Library.Skip(2).All(p=>doc.Library.All(d=>d.Id!=p.Id))&&mergedLibrary.Workspace.DeviceCommands==doc.DeviceCommands&&mergedLibrary.RemovedActions==1&&mergedLibrary.Workspace.Library.Skip(2).SelectMany(p=>p.Cues).All(c=>c.Actions.All(a=>a.Kind!=ActionKind.SendDevice)),"imported device actions omitted and collisions remapped");
  var importedSet=mergedLibrary.Workspace.Playlists.Last();need(Rundown.Expand(mergedLibrary.Workspace,importedSet).Select(o=>o.Section).SequenceEqual(Rundown.Expand(sourceMerge,sourceMerge.Playlists[0]).Select(o=>o.Section))&&mergedLibrary.Workspace.LibraryCollections!.Last().Presentations[0]==mergedLibrary.Workspace.Library[2].Id,"imported repeated arrangement and collection membership remapped");
  need(DirectAudioRoute.ParseEndpoints("Speakers (sample)\t{endpoint.1}\nHeadphones\t{endpoint.2}\ninvalid").Select(x=>x.Id).SequenceEqual(new[]{"{endpoint.1}","{endpoint.2}"}),"render-only endpoint list parser");
  var keyScene=new Scene("Alpha proof",[new Element(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,960,1080,"#80FF0000")],"#00000000");
  byte[] signalPixel=new byte[4];foreach(var styleName in new[]{OutputStyles.AlphaKey,OutputStyles.PremultipliedFill,OutputStyles.StraightFill}){
   var keySurface=new Surface{OutputStyle=styleName};keySurface.Measure(new Size(320,180));keySurface.Arrange(new Rect(0,0,320,180));keySurface.Preview(keyScene);keySurface.UpdateLayout();var signalBmp=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);signalBmp.Render(keySurface);
   signalBmp.CopyPixels(new Int32Rect(80,90,1,1),signalPixel,4,0);
   need(styleName==OutputStyles.AlphaKey?signalPixel[2] is >=126 and <=130&&signalPixel[0]==signalPixel[2]&&signalPixel[1]==signalPixel[2]:styleName==OutputStyles.PremultipliedFill?signalPixel[2] is >=126 and <=130&&signalPixel[1]==0:signalPixel[2]>250&&signalPixel[1]==0,"actual "+styleName+" pixel signal");
   signalBmp.CopyPixels(new Int32Rect(240,90,1,1),signalPixel,4,0);need(signalPixel[0]==0&&signalPixel[1]==0&&signalPixel[2]==0,"transparent portion black in "+styleName);
   keySurface.StopRenderingTimers();
  }
  var keyProfile=new DisplayProfile(Guid.NewGuid(),"Key",false,OutputStyle:OutputStyles.AlphaKey);var fillProfile=new DisplayProfile(Guid.NewGuid(),"Fill",false,OutputStyle:OutputStyles.PremultipliedFill);
  (doc with{Displays=[keyProfile,fillProfile]}).Validate();need(!OutputStyles.SupportsCalibration(OutputStyles.AlphaKey),"separate key/fill calibration blocked to preserve matching signal");
  var corrected=new Surface{Calibration=new OutputCalibration(RedGain:.5,GreenGain:1.25,BlueGain:1,Gamma:1)};corrected.Measure(new Size(320,180));corrected.Arrange(new Rect(0,0,320,180));corrected.Preview(new Scene("Color gain",[],"#C86432"));corrected.UpdateLayout();var correctedBmp=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);correctedBmp.Render(corrected);correctedBmp.CopyPixels(new Int32Rect(160,90,1,1),signalPixel,4,0);need(Math.Abs(signalPixel[2]-100)<=2&&Math.Abs(signalPixel[1]-125)<=2&&Math.Abs(signalPixel[0]-50)<=2,"actual software output color gains");
  var gammaPixel=new byte[]{64,64,64,255};OutputColor.Convert(gammaPixel,new OutputCalibration(Gamma:2));need(gammaPixel[0] is >=126 and <=130&&gammaPixel[3]==255,"SDR gamma lift LUT");
  var keyEngine=new Engine(doc);keyEngine.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,keyScene));if(keyEngine.State.AudienceBlack)keyEngine.Blackout();var liveKey=new Surface{OutputStyle=OutputStyles.AlphaKey};liveKey.Measure(new Size(320,180));liveKey.Arrange(new Rect(0,0,320,180));liveKey.Draw(keyEngine.State);keyEngine.Blackout();liveKey.Draw(keyEngine.State);liveKey.UpdateLayout();var blackKey=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);blackKey.Render(liveKey);blackKey.CopyPixels(new Int32Rect(80,90,1,1),signalPixel,4,0);need(signalPixel[2]==0&&signalPixel[0]==0,"live key blackout produces zero alpha key");
  var assignedProfile=new DisplayProfile(Guid.NewGuid(),"Front",false,Device:"SECONDARY");var otherProfile=new DisplayProfile(Guid.NewGuid(),"Stage",true,Device:"THIRD");need(OutputBatch.Plan([assignedProfile,otherProfile],["SECONDARY","THIRD"],[]).Length==2,"validate all explicit monitor assignments before batch open");
  bool missingOutput=false,occupiedOutput=false;try{OutputBatch.Plan([assignedProfile,otherProfile],["SECONDARY"],[]);}catch(InvalidDataException){missingOutput=true;}try{OutputBatch.Plan([assignedProfile],["SECONDARY"],["SECONDARY"]);}catch(InvalidDataException){occupiedOutput=true;}need(missingOutput&&occupiedOutput,"batch refuses missing and occupied outputs before opening any");
  ExperimentalSrtChecks.Run(need);StreamDestinationChecks.Run(need);LongRecordingChecks.Run(need);SoundLevelChecks.Run(need);LiveVideoChecks.Run(need);SoundPaceChecks.Run(need);
  var srt=StreamEndpoint.Parse("srt://127.0.0.1:9000?passphrase=synthetic-passphrase");need(srt.Query.Contains("mode=caller")&&srt.Query.Contains("pbkeylen=16")&&srt.Query.Contains("enforced_encryption=1")&&!StreamEndpoint.HostLabel(srt).Contains("passphrase"),"SRT caller options enforced and secret hidden");
  var srtReceive=NetworkVideoEndpoint.Parse("srt://127.0.0.1:9000",true);need(srtReceive.Query.Contains("mode=listener")&&srtReceive.Query.Contains("listen_timeout="),"explicit SRT loopback receive");
  bool noDowngrade=false,noSrtWildcard=false;try{StreamEndpoint.Parse("srt://127.0.0.1:9000?passphrase=synthetic-passphrase&enforced_encryption=0");}catch(InvalidDataException){noDowngrade=true;}try{NetworkVideoEndpoint.Parse("srt://0.0.0.0:9000",true);}catch(InvalidDataException){noSrtWildcard=true;}need(noDowngrade&&noSrtWildcard,"SRT rejects encryption downgrade and wildcard listeners");
  var searchRoot=Path.Combine(Path.GetTempPath(),"PresenterSearch-"+Guid.NewGuid().ToString("N"));var searchSub=Path.Combine(searchRoot,"nested");Directory.CreateDirectory(searchSub);var img1=Path.Combine(searchRoot,"slide.png");var img2=Path.Combine(searchSub,"slide.png");var txt=Path.Combine(searchRoot,"not-media.txt");var searchZip=Path.Combine(searchRoot,"scope-proof.presenter.zip");
  try{
   File.WriteAllText(img1,"synthetic metadata");File.WriteAllText(img2,"synthetic metadata");File.WriteAllText(txt,"ignored");
   var folder=new MediaSearchFolder(Guid.NewGuid(),"Test search",searchRoot,false);
   need(MediaSearch.Scan([folder]).Paths.SequenceEqual(new[]{img1}),"explicit nonrecursive search ignores nested and nonmedia");
   var deep=MediaSearch.Scan([folder with{Recursive=true}]);need(deep.Paths.Length==2&&!deep.Truncated&&deep.Paths.Contains(img2),"bounded recursive search finds nested supported files");
   need(MediaSearch.Scan([folder with{Enabled=false}]).Paths.Length==0&&!(folder with{Path=Path.GetPathRoot(searchRoot)!}).Valid,"disabled search and disk root blocked");
   var lostMedia=Path.Combine(searchRoot,"missing","slide.png");var searchDoc=doc with{MediaPaths=[lostMedia],SearchFolders=[folder with{Recursive=true}]};need(MediaRelink.Find(searchDoc,deep.Paths).Single().Candidates.Length==2,"multiple search roots preserve ambiguity");
   WorkspacePackage.Export(doc with{SearchFolders=[folder]},searchZip);using var archive=System.IO.Compression.ZipFile.OpenRead(searchZip);using var manifest=new StreamReader(archive.GetEntry("workspace.json")!.Open());var json=manifest.ReadToEnd();need(!json.Contains("PresenterSearch-")&&!json.Contains("SearchFolders"),"portable package strips machine-local search folders");
  }finally{foreach(var f in new[]{img1,img2,txt,searchZip})if(File.Exists(f))File.Delete(f);if(!Directory.EnumerateFileSystemEntries(searchSub).Any())Directory.Delete(searchSub);if(!Directory.EnumerateFileSystemEntries(searchRoot).Any())Directory.Delete(searchRoot);}
  var tagSticker=StickerCatalog.Originals[1];var insertedSticker=StickerCatalog.Instantiate(tagSticker);need(tagSticker.Valid&&insertedSticker.Length==3&&insertedSticker.All(e=>tagSticker.Artwork.Elements.All(o=>o.Id!=e.Id)),"original sticker objects copied with independent identity");
  var savedSticker=tagSticker with{Id=Guid.NewGuid(),Name="Reusable test"};var stickerDoc=doc with{Stickers=[savedSticker]};stickerDoc.Validate();need(System.Text.Json.JsonSerializer.Deserialize<Workspace>(System.Text.Json.JsonSerializer.Serialize(stickerDoc))!.Stickers?.Single().Name=="Reusable test","sticker library persisted");
  var stickerSurface=new Surface();stickerSurface.Measure(new Size(320,180));stickerSurface.Arrange(new Rect(0,0,320,180));stickerSurface.Preview(new Scene("Sticker",insertedSticker,"#000000"));stickerSurface.UpdateLayout();var stickerBitmap=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);stickerBitmap.Render(stickerSurface);stickerBitmap.CopyPixels(new Int32Rect(160,90,1,1),px,4,0);need(px[0]>15||px[1]>15||px[2]>15,"actual reusable graphic rendered");
  var arrangeA=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",100,100,200,100,Rotation:90);var arrangeB=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",700,350,160,80);var arrangeC=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",1300,800,120,60);
  var arrangeSource=new Scene("Arrange",[arrangeA,arrangeB,arrangeC]);var arrangeIds=arrangeSource.Elements.Select(e=>e.Id).ToArray();
  var aligned=ObjectPlacement.Apply(arrangeSource,arrangeIds,ObjectPlacementMode.Right,true);need(aligned.Elements.All(e=>Math.Abs(ObjectPlacement.RenderBounds(e).Right-1920)<.001)&&aligned.Elements.Select(e=>e.Id).SequenceEqual(arrangeIds),"right alignment honors rotated bounds and object identities");
  var distributed=ObjectPlacement.Apply(arrangeSource,arrangeIds,ObjectPlacementMode.HorizontalGap);var boxes=distributed.Elements.Select(ObjectPlacement.RenderBounds).OrderBy(b=>b.Left).ToArray();need(Math.Abs((boxes[1].Left-boxes[0].Right)-(boxes[2].Left-boxes[1].Right))<.001&&Math.Abs(boxes[0].Left-ObjectPlacement.RenderBounds(arrangeA).Left)<.001,"equal horizontal gaps preserve selection bounds");
  var movedGroup=ObjectPlacement.Offset(arrangeSource,arrangeIds.Take(2),32,-16,false);need(movedGroup.Elements[0].X==132&&movedGroup.Elements[1].Y==334&&movedGroup.Elements[2]==arrangeC,"multiobject offset only moves selection");
  var clonedGroup=ObjectPlacement.Offset(arrangeSource,arrangeIds.Take(2),20,10,true);need(clonedGroup.Elements.Length==5&&clonedGroup.Elements.Take(3).SequenceEqual(arrangeSource.Elements)&&clonedGroup.Elements.Select(e=>e.Id).Distinct().Count()==5,"duplicate set preserves sources and independent IDs");
  var arrangeAuthor=new SceneAuthor(arrangeSource);arrangeAuthor.Commit(aligned);need(arrangeAuthor.Undo()&&arrangeAuthor.Current==arrangeSource&&arrangeAuthor.Redo()&&arrangeAuthor.Current==aligned,"arrange supports atomic undo/redo");
  bool rejectArrange=false;try{ObjectPlacement.Apply(arrangeSource,arrangeIds.Take(2),ObjectPlacementMode.VerticalGap);}catch(InvalidDataException){rejectArrange=true;}need(rejectArrange,"distribution rejects insufficient selection");
  var nativeBundleP=doc.Library[0] with{Title="../CON: Test",Cues=doc.Library[0].Cues.Select((c,i)=>i==0?c with{Notes="Private test note"}:c).ToArray()};
  var bundleResult=NativeBundle.Prepare([nativeBundleP,doc.Library[1] with{Title=nativeBundleP.Title}]);need(bundleResult.Documents.Length==2&&bundleResult.Documents.All(d=>!d.Name.Contains('/')&&!d.Name.Contains(':'))&&bundleResult.Documents.Select(d=>d.Name).Distinct().Count()==2,"native bundle names safe and unique");
  need(bundleResult.Warnings.Any(w=>w.Contains("Private operator notes"))&&NativeImport.Read(bundleResult.Documents[0].Bytes,"Fallback").Presentation.Cues[0].Notes=="","native bundle private notes omitted by default");
  need(NativeImport.Read(NativeBundle.Prepare([nativeBundleP],true).Documents[0].Bytes,"Fallback").Presentation.Cues[0].Notes=="Private test note","native bundle notes explicit opt-in");
  var bundleProof=Path.Combine(VerificationFiles.Folder,"Native-bundle-roundtrip.proBundle");NativeBundle.Write(bundleResult,bundleProof);var bundleRoundtrip=NativeImport.FileRead(bundleProof);need(bundleRoundtrip.Length==2&&bundleRoundtrip[0].Presentation.Cues.Length==nativeBundleP.Cues.Length&&bundleRoundtrip[0].Presentation.Arrangements[0].GroupIds.Length==nativeBundleP.Arrangements[0].GroupIds.Length,"native multi-document bundle roundtrip preserves arrangement occurrences");
  bool badNative=false;try{NativeImport.Read([0x80],"Bad");}catch(InvalidDataException){badNative=true;}need(badNative,"native truncated varint rejected");
  var badBundleFile=Path.Combine(VerificationFiles.Folder,"invalid-native-"+Guid.NewGuid().ToString("N")+".proBundle");
  try{
   using(var malformedZip=System.IO.Compression.ZipFile.Open(badBundleFile,System.IO.Compression.ZipArchiveMode.Create)){foreach(var n in new[]{"A.pro","a.pro"}){using var st=malformedZip.CreateEntry(n).Open();st.Write(bundleResult.Documents[0].Bytes);}}
   bool badBundle=false;try{NativeImport.FileRead(badBundleFile);}catch(InvalidDataException){badBundle=true;}need(badBundle,"duplicate native bundle entry rejected before decode");
  }finally{if(File.Exists(badBundleFile))File.Delete(badBundleFile);}
  var msgPreset=new StageMessagePreset(Guid.NewGuid(),"Hold","Hold for conductor",5);var msgClear=new ClearProfile(Guid.NewGuid(),"Private message only",Plane.None,ClearStageMessage:true);
  var msgDoc=doc with{StageMessages=[msgPreset],ClearProfiles=[msgClear]};msgDoc.Validate();
  var msgClock=DateTimeOffset.Parse("2026-01-01T12:00:00Z");var msgEngine=new Engine(msgDoc,()=>msgClock);
  need(msgEngine.State.StageMessage==""&&msgEngine.State.StageMessageUntil==null,"saved stage preset never starts itself");
  need(System.Text.Json.JsonSerializer.Deserialize<Workspace>(System.Text.Json.JsonSerializer.Serialize(msgDoc))!.StageMessages?.Single()==msgPreset,"private stage message preset persists");
  msgEngine.Take(0);var msgCurrent=msgEngine.State.Current;var msgLayer=msgEngine.State.Layers[Plane.Slide];
  var audienceBound=new Element(Guid.NewGuid(),ShapeType.Text,"",100,100,1720,200,"#F4E228",Size:120,Binding:"Stage message");
  msgEngine.Execute(new CueAction(ActionKind.SetPlane,Plane.Prop,new Scene("Audience overlay must not show private stage text",[audienceBound])));
  byte[] msgPixels(bool stage,Snapshot snap){
   var surface=new Surface(stage);surface.Measure(new Size(320,180));surface.Arrange(new Rect(0,0,320,180));surface.Draw(snap);surface.UpdateLayout();var image=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);image.Render(surface);var pixels=new byte[320*180*4];image.CopyPixels(pixels,320*4,0);return pixels;
  }
  var audBefore=msgPixels(false,msgEngine.State);var stageBefore=msgPixels(true,msgEngine.State);
  msgEngine.Execute(msgPreset.Action());
  need(msgEngine.State.StageMessage==msgPreset.Text&&msgEngine.State.StageMessageUntil==msgClock.AddSeconds(5)&&msgEngine.State.Current==msgCurrent&&msgEngine.State.Layers[Plane.Slide]==msgLayer,"stage message duration and live cue/layer isolation");
  need(msgPixels(false,msgEngine.State).SequenceEqual(audBefore)&&!msgPixels(true,msgEngine.State).SequenceEqual(stageBefore),"actual audience pixels unchanged even with stage binding, stage pixels updated");
  msgClock=msgClock.AddSeconds(4);need(!msgEngine.ExpireStageMessage(),"message does not expire early");
  msgEngine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:"New message",Seconds:10));msgClock=msgClock.AddSeconds(2);need(!msgEngine.ExpireStageMessage()&&msgEngine.State.StageMessage=="New message","older expiry cannot clear replacement");
  msgClock=msgClock.AddSeconds(8);need(msgEngine.ExpireStageMessage()&&msgEngine.State.StageMessage==""&&msgEngine.State.StageMessageUntil==null&&!msgEngine.ExpireStageMessage(),"stage expiry clears exactly once");
  msgEngine.Execute(msgPreset.Action());msgEngine.Execute(new CueAction(ActionKind.ClearProfile,Argument:msgClear.Id.ToString()));need(msgEngine.State.StageMessage==""&&msgEngine.State.Current==msgCurrent&&msgEngine.State.Layers[Plane.Slide]==msgLayer,"private clear group retains current program");
  bool rejectMsg=false;try{msgEngine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:"Too long",Seconds:3601));}catch(InvalidDataException){rejectMsg=true;}need(rejectMsg,"invalid stage duration rejected");
  PackageSafetyTests.Run(need);PptxSafetyTests.Run(need);ObjectGroupTests.Run(need);SlideStyleTests.Run(need);RecoverySafetyTests.Run(need);PersistenceSafetyTests.Run(need);AviSafetyTests.Run(need);ShortcutSafetyTests.Run(need);ImageFramingTests.Run(need);OutputTopologyTests.Run(need);PptxThemeTests.Run(need);PptxGroupTests.Run(need);TextCorrectionTests.Run(need);PreflightTests.Run(need);ServicePlannerTests.Run(need);MotionTests.Run(need);FeatureTests.Run(need);ChartTests.Run(need);ChartPdfTests.Run(need);LiveRevisionTests.Run(need);ContinuityTests.Run(need);LivingTests.Run(need);MacDeviceTests.Run(need);WallTests.Run(need);if(missed.Count>0)throw new Exception($"{missed.Count} of {missed.Count+count} checks failed:\n"+string.Join("\n",missed));return $"PASS: {count} deterministic checks including WPF pixel output";
 }
}
