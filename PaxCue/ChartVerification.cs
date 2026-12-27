using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
// Works the Chart view the way a band leader would, with a slide live throughout.
public partial class MainWindow{
 // Optional high resolution captures of synthetic chart fixtures. No change to the live operator.
 bool FilmProof=>verify&&Environment.GetCommandLineArgs().Contains("--charts")&&Environment.GetCommandLineArgs().Contains("--film-proof");
 void FilmCapture(string name){if(FilmProof)SaveWhole("proof-"+name+".png",null,2);}
 void FilmScreens(string name){
  if(!FilmProof)return;
  foreach(bool band in new[]{false,true}){
   var panel=new Surface(band){Width=1920,Height=1080};
   panel.Draw(engine.State);
   panel.Measure(new Size(1920,1080));panel.Arrange(new Rect(0,0,1920,1080));
   panel.UpdateLayout();
   SaveVisual("proof-"+name+(band?"-band":"-room")+".png",panel);
   panel.StopRenderingTimers();
  }
 }

 // Start with a malformed, still-visible edit. Run the same Ctrl+S branch as PreviewKeyDown,
 // then verify the bytes by reopening a disposable workspace, not by checking the title bar alone.
 void VerifyChartSave(ChartMode c){
  var original=doc;var workingSong=c.Song;var live=engine.State;
  var priorSaved=savedWorkspace;var priorClean=cleanDocument;var priorPrefs=sessionPrefs;var priorPerson=person;var priorRequireNew=requireNewWorkspaceFile;
  var priorRecovery=(recoverySession,recoveryRevision,recoveryDirty,recoveryFailed,lastRecovery);
  var path=Path.Combine(VerificationFiles.Folder,"chart-save-"+Guid.NewGuid().ToString("N")+".presenter.json");
  try{
   var disk=WorkspaceFiles.Save(path,doc,null);savedWorkspace=disk;cleanDocument=doc;requireNewWorkspaceFile=false;
   Must(c.Dirty&&!WorkspaceReady(false)&&c.TrySaveShortcut(Key.S,ModifierKeys.Control,false)&&c.Dirty&&
     c.LineBox!.Text.EndsWith("[Unclosed")&&WorkspaceFiles.Hash(path)==disk.Hash,"Chart Ctrl+S must preserve an incomplete edit and the prior workspace");
   Press(c.Side,"Cancel");
   c.LineBox!.Text+="\nSaved chart edit";
   Must(c.TrySaveShortcut(Key.S,ModifierKeys.Control,true)&&c.Dirty&&ReferenceEquals(doc,original),"a held Chart save key cannot apply a draft");
   var runner=new OperatorAccount("Chart runner",OperatorRole.RunService,new string('0',32),new string('0',64));person=runner;sessionPrefs=sessionPrefs with{People=[runner]};
   Must(c.TrySaveShortcut(Key.S,ModifierKeys.Control,false)&&c.Dirty&&ReferenceEquals(doc,original)&&WorkspaceFiles.Hash(path)==disk.Hash,"run-only Chart Ctrl+S cannot change the file or discard pending lyrics");
   person=priorPerson;sessionPrefs=priorPrefs;
   Must(c.TrySaveShortcut(Key.S,ModifierKeys.Control,false)&&!c.Dirty&&!documentDirty&&chartMode==c&&ChartReadyForSave&&!WorkspaceReady(true),"Chart save settles the fields and keeps the view open and protected from replacement");
   var reopened=WorkspaceFiles.Open(path);
   var copy=SongCharts.Open(reopened.Document.Library.Single(p=>p.Id==workingSong));
   Must(reopened.Hash!=disk.Hash&&copy.Sections[1].Lines[^1]=="Saved chart edit"&&copy.SplitLongLines&&
     ReferenceEquals(engine.State.Current,live.Current)&&engine.State.TakeSerial==live.TakeSerial,"Chart Ctrl+S persisted the edited section and never took a slide");
   UndoDraft();Must(ReferenceEquals(doc,original),"a saved chart edit remains a single undo step");c.Open(workingSong);
  }finally{
   savedWorkspace=priorSaved;cleanDocument=priorClean;sessionPrefs=priorPrefs;person=priorPerson;requireNewWorkspaceFile=priorRequireNew;
   (recoverySession,recoveryRevision,recoveryDirty,recoveryFailed,lastRecovery)=priorRecovery;
   RefreshDocumentTitle();if(File.Exists(path))File.Delete(path);
  }
 }
 void VerifyNativeChartDocument(Presentation song){
  var draft=doc;var live=engine.State;
  var folder=Path.Combine(VerificationFiles.Folder,"chart-native-"+Guid.NewGuid().ToString("N"));
  var target=Path.Combine(folder,"signal.pro");var cue=song.Cues[1];
  var changed=cue with{Notes="PRIVATE FIXTURE NOTE",Actions=[new(ActionKind.SetStageMessage,Argument:"PRIVATE ACTION")],
   Visual=cue.Visual with{Elements=[..cue.Visual.Elements,
    new(Guid.NewGuid(),ShapeType.Text,"PRIVATE STAGE SAMPLE",10,10,100,100,Binding:"Stage message"),
    new(Guid.NewGuid(),ShapeType.Text,"PRIVATE HIDDEN OBJECT",10,10,100,100,Hidden:true),
    new(Guid.NewGuid(),ShapeType.Image,Path.Combine(folder,"not-bundled.png"),10,10,100,100)]}};
  var source=song with{Cues=song.Cues.Select(c=>c.Id==changed.Id?changed:c).ToArray()};
  Guid[] order=[song.Groups[1].Id,song.Groups[0].Id,song.Groups[1].Id];
  Directory.CreateDirectory(folder);
  try{
   Must(ReviewNativeSong(source,order)==null&&!Directory.EnumerateFileSystemEntries(folder).Any(),"canceling the .pro review creates no output");
   var redacted=ReviewNativeSong(source,order,false)??throw new InvalidOperationException("Missing default native document");
   var shared=ReviewNativeSong(source,null,true)??throw new InvalidOperationException("Missing approved native document");
   Must(redacted.Warnings.Contains(T("Pictures and videos are left out of a single .pro file. Export a bundle or playlist to include them."))&&
    redacted.Warnings.Contains(T("Slide actions are left out of a single .pro file. Export a bundle or playlist to include them."))&&
    redacted.Warnings.Contains(T("Hidden objects and live text fields are omitted.")),"the operator sees single-file limitations before choosing a destination");
   foreach(var bytes in new[]{redacted.Bytes,shared.Bytes}){
    var raw=System.Text.Encoding.ASCII.GetString(bytes);
    Must(!raw.Contains("PRIVATE STAGE SAMPLE")&&!raw.Contains("PRIVATE HIDDEN OBJECT")&&!raw.Contains("PRIVATE ACTION")&&!raw.Contains("not-bundled.png"),"stage, hidden, action and media content stay outside the .pro, even with private notes enabled");
   }
   WriteExportFile(target,redacted.Bytes);
   var copy=NativeImport.FileRead(target).Single().Presentation;
   Must(copy.Cues.All(c=>c.Notes==""&&c.Actions.Length==0)&&copy.Cues.SelectMany(c=>c.Visual.Elements).Any(e=>e.Chords?.Any(m=>m.Label=="E/G#")==true)&&
     copy.Arrangements[0].GroupIds.SequenceEqual([copy.Groups[1].Id,copy.Groups[0].Id,copy.Groups[1].Id]),"default .pro preserves the active order and concert chords, with no notes or actions");
   if(OperatingSystem.IsWindows()){
    bool failed=false;
    using(var held=File.Open(target,FileMode.Open,FileAccess.Read,FileShare.Read)){
     try{WriteExportFile(target,shared.Bytes);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){failed=true;}
    }
    Must(failed&&File.ReadAllBytes(target).SequenceEqual(redacted.Bytes)&&!Directory.EnumerateFiles(folder,"*.writing").Any(),"a locked destination survives a failed replacement and has no temporary copy");
   }
   WriteExportFile(target,shared.Bytes);
   var withNotes=NativeImport.FileRead(target).Single().Presentation;
   Must(withNotes.Cues.Count(c=>c.Notes.Trim()=="PRIVATE FIXTURE NOTE")==1&&source.Cues[1]==changed&&ReferenceEquals(draft,doc)&&
    ReferenceEquals(engine.State.Current,live.Current)&&engine.State.TakeSerial==live.TakeSerial,"a confirmed .pro replacement preserves notes without changing the draft or live program");
  }finally{
   if(File.Exists(target))File.Delete(target);
   if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
  }
 }
 async Task VerifyStudioChartFiles(ChartMode c,Func<Task> settle,Func<string,Task> shots){
  var before=doc;var selected=playlist;var service=before.Playlists.Single(p=>p.Id==selected);
  var first=service.Entries[0];var live=engine.State;
  string fixture(string name)=>Path.Combine(VerificationFiles.Folder,"chart-"+Guid.NewGuid().ToString("N")+"-"+name);
  var studio=fixture("signal.stagechart");var invalid=fixture("broken.stagechart");
  var aligned=fixture("signal.txt");var chord=fixture("signal.cho");var exported=fixture("copy.stagechart");
  try{
   File.WriteAllText(studio,StudioChartChecks.Fixture);
   File.WriteAllText(invalid,StudioChartChecks.Fixture.Replace("\"songId\":\"song-a\"","\"songId\":\"missing\""));
   File.WriteAllText(aligned,StudioChartChecks.Aligned);File.WriteAllText(chord,StudioChartChecks.ChordPro);
   // Use the same dispatcher and the same file extensions as the two file pickers.
   var text=ReadImports([aligned,chord],chartMode:true);
   Must(text.Failures.Count==0&&text.Songs.Count==2,"chart text accepted "+string.Join(" ",text.Failures));
   foreach(var imported in text.Songs){
    var song=imported.Presentation;var audience=song.Cues.Select(x=>SongCharts.Words(x.Visual)!.Value).ToArray();
    Must(song.Groups.Length==2&&audience.Count(x=>x=="Signal test")==1&&audience.Count(x=>x=="")==1&&
      song.Cues.Any(cue=>SongCharts.Words(cue.Visual)?.Chords?.Contains(new ChordMark(7,8,"D/F#"))==true),"chart text keeps the chord grid and bars off audience slides");
   }
   var pro=ReadImports([chord]).Songs.Single().Presentation;
   Must(pro.Chart is {Capo:2,Tempo:"96",Meter:"4/4"}&&pro.Metadata!.Author=="Team"&&pro.Arrangements[0].GroupIds.SequenceEqual([pro.Groups[0].Id,pro.Groups[1].Id,pro.Groups[1].Id]),"chart text import retains details and repeated sections");
   Must(ReadImports([aligned]).Songs[0].Presentation.Chart==null,"plain File import still accepts ordinary slide text");
   File.WriteAllText(aligned,SongCharts.Text(pro,pro.Arrangements[0].GroupIds));
   var textBack=ReadImports([aligned]).Songs.Single().Presentation;
   Must(textBack.Chart is {Capo:2}&&textBack.Cues.All(c=>!SongCharts.Words(c.Visual)!.Value.Contains("{comment:"))&&
    textBack.Cues.Any(c=>SongCharts.Words(c.Visual)!.Chords?.Any(m=>m.Label=="D/F#")==true),"reimport a chart saved with a .txt extension without sending band markup to the audience");
   var rejected=ReadImports([invalid],chartMode:true);
   Must(rejected.Failures.Count==1&&rejected.Plans.Count==0&&rejected.Songs.Count==0,"broken Studio reference rejected before draft changes");
   var read=ReadImports([studio],chartMode:true);c.Bring(read,replace:false);await settle();
   Must(doc.Library.Length==before.Library.Length+2&&doc.Playlists.Length==before.Playlists.Length+1&&playlist==selected&&
      doc.Playlists.Single(p=>p.Id==selected).Entries.SequenceEqual(service.Entries)&&c.Reading=="Numbers","Studio set imported without replacing or selecting the running service. "+c.Status);
   var importedDraft=doc;
   c.Bring(ReadImports([studio]),replace:true);await settle();
   Must(ReferenceEquals(doc,importedDraft)&&doc.Playlists[^1].Entries[0].Note=="Talkback only","a retry never replaces the library or duplicates a Studio set");
   c.Select(1,true);await settle();
   var split=Within<CheckBox>(c.Page).Single(x=>AutomationProperties.GetName(x)==T("Split long lines"));
   split.IsChecked=true;split.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
   Must(c.Now!.Chart!.SplitLongLines&&c.Now.Groups[1].CueIds.Length==2&&c.LineBox!.Text.Replace("\r","").Split('\n').Length==2,"phrase layout leaves typed lines intact");
   await shots("chart-studio");FilmCapture("studio");
   VerifyNativeChartDocument(c.Now);
   WriteExportFile(exported,StageChartStudio.Write(c.Now.Title,c.StudioSet()));
   var saved=ReadImports([exported]);
   Must(saved.Songs.Count==1&&saved.Songs[0].Presentation.Chart?.SplitLongLines==true&&File.ReadAllText(studio)==StudioChartChecks.Fixture,"Studio export is readable and leaves the source untouched");
   c.LineBox!.Text+="\n[Unclosed";c.Bring(read,replace:false);
   Must(c.Dirty&&c.LineBox.Text.EndsWith("[Unclosed")&&c.Now.Chart.SplitLongLines,"an import finishing during an invalid edit preserves the typed text");
   VerifyChartSave(c);c.SetReading("Chords");
   UndoDraft();Must(ReferenceEquals(doc,importedDraft),"phrase layout is one undo step");
   UndoDraft();Must(ReferenceEquals(doc,before)&&playlist==selected,"Studio set and library import undo together");
   Must(ReferenceEquals(engine.State.Current,live.Current)&&engine.State.TakeSerial==live.TakeSerial&&engine.State.Layers.SequenceEqual(live.Layers),"Studio import, edits, export and undo left live program untouched");
   c.Open(first.PresentationId,first.Id);await settle();
  }finally{
   foreach(var path in new[]{studio,invalid,aligned,chord,exported})if(File.Exists(path))File.Delete(path);
  }
 }
 async Task<string> VerifyCharts(Func<Task> settle,Func<string,Task> shots){
  var live=engine.State;void same(string at)=>Must(ReferenceEquals(engine.State.Current,live.Current)&&engine.State.Layers.SequenceEqual(live.Layers),"live program changed after "+at);
  ComboBox pick(DependencyObject root,string name)=>Within<ComboBox>(root).First(c=>AutomationProperties.GetName(c)==name);TextBox box(string name)=>Within<TextBox>(chartMode!.Side).First(t=>AutomationProperties.GetName(t)==name);
  // Import into the open service, as one undo step.
  var before=doc;if(FilmProof){await settle();FilmCapture("operator");}GoTo("Chart");var c=chartMode!;if(FilmProof){await settle();FilmCapture("empty");}await VerifyStudioChartFiles(c,settle,shots);
  string[] files=["Harbor Lights","Switchback","Letterpress","Password Required"];c.Bring(ReadImports(files.Select(f=>Path.Combine(ChartTests.Folder(),f+".pdf")).ToArray()));await settle();
  Must(doc.Library.Length==before.Library.Length+3&&c.Now!.Title=="Harbor Lights"&&c.ImportNotices.Any(x=>x.Contains("password"))&&!c.Status.Contains("Password Required"),"charts imported and the locked one explained: "+c.Status);Must(doc.Playlists.Single(p=>p.Id==playlist).Entries.Length==before.Playlists.Single(p=>p.Id==playlist).Entries.Length+3,"charts join the service");same("import");
  Press(activeEditorMode!,T("Chart import details"));same("reopening import details");
  UndoDraft();Must(doc.Library.Length==before.Library.Length,"import is one undo step");RedoDraft();c.Open(doc.Library.Single(p=>p.Title=="Harbor Lights").Id);await settle();await shots("chart");FilmCapture("import");
  // Key, capo and numbers through the controls people use.
  var keys=pick(c.Page,"Key");keys.SelectedIndex=Array.IndexOf(ChartMode.KeyList("G"),"A");await settle();Must(c.Now!.Metadata!.Key=="A"&&Within<ChartText>(c.Page).ElementAt(1).Lines[0].Tokens[1].Label=="A","key change");FilmCapture("key");
  pick(c.Page,"Capo").SelectedIndex=2;await settle();Must(c.Now!.Chart!.Capo==2&&c.Reading=="Capo"&&Within<ChartText>(c.Page).ElementAt(1).Lines[0].Tokens[1].Label=="G"&&Within<TextBlock>(c.Page).Any(t=>t.Text==string.Format(T("Play {0}"),"G")),"capo chords");same("key and capo");await shots("chart-capo");FilmCapture("capo");
  c.SetReading("Numbers");await settle();Must(Within<ChartText>(c.Page).ElementAt(1).Lines[0].Tokens[1].Label=="1","numbers");FilmCapture("numbers");c.SetReading("Chords");
  // Type a line, move its chord, refuse a broken bracket, save.
  c.Select(1,true);await settle();var lines=c.LineBox!;var typed=lines.Text;lines.Text=typed+"\n[A]Broken [E";Must(c.Dirty&&c.Status.Contains("bracket"),"broken bracket explained");Press(c.Side,"Cancel");await settle();lines=c.LineBox!;lines.Text=typed+"\nOne more [E]line";lines.CaretIndex=lines.Text.IndexOf("[E]line",StringComparison.Ordinal)+1;if(FilmProof){await settle();FilmCapture("before");}c.Nudge(1);Must(lines.Text.EndsWith("l[E]ine"),"nudge");await settle();SaveVisual("chart-edit.png",Host);FilmCapture("edit");
  Press(c.Side,"Save part (Ctrl+Enter)");await settle();Must(SongCharts.Open(c.Now!).Sections[1].Lines[^1]=="One more l[D]ine"&&SongCharts.Open(c.Now!).Sections[1].Lines[0]=="[D/F#] [G]Silver [Em7]windows on the [Cadd9]water","typed in the playing key, kept in the written key");same("typing");FilmCapture("typed");
  // Order: repeat, move, separate copy, leave out.
  int parts=c.Order(c.Now!).Length;c.Again(c.Order(c.Now!)[1]);Must(c.Order(c.Now!).Length==parts+1,"repeat");c.Separate(2);Must(c.Order(c.Now!)[2]!=c.Order(c.Now!)[1],"separate copy");c.Move(2,0);c.Remove(0);Must(c.Order(c.Now!).Length==parts,"move and leave out");same("song order");
  // Details.
  var song=Within<ListBox>(c.Side).First(l=>AutomationProperties.GetName(l)=="Chart details");song.SelectedIndex=1;await settle();box("Tempo").Text="101";Press(c.Side,"Save song details");await settle();Must(c.Now!.Chart!.Tempo=="101","details");same("details");
  // Take a part from the chart and see it on the stage screen, never on the audience screen.
  c.SetCapo(2);if(FilmProof){await settle();FilmCapture("ready");}c.Take(1);await settle();Must(engine.State.Current!.Section=="Verse 1"&&engine.State.Chart!.Section.Length>1,"take from the chart");await shots("chart-live");FilmCapture("live");
  var serial=engine.State.TakeSerial;
  var oldWidth=Width;var oldHeight=Height;
  try{
   Width=1060;Height=640;await settle();
   var current=Within<Border>(c.Page).Single(b=>b.Shown()&&b.Child is TextBlock label&&label.Text==LiveLabel);
   var takeLabel=T("Take live")+", Verse 1, part 2";
   var trigger=Within<Button>(c.Page).Single(button=>AutomationProperties.GetName(button)==takeLabel);
   Must(AutomationProperties.GetName(current)==LiveLabel+", Verse 1"&&!trigger.Shown()&&!trigger.IsEnabled,
    "compact chart must replace only the live take with the current verse badge. "+AutomationProperties.GetName(current));
   c.Take(1);Must(serial==engine.State.TakeSerial,"live chart button retriggered an occurrence");
  }finally{Width=oldWidth;Height=oldHeight;await settle();}
  var stage=new Surface(true){Width=1280,Height=720};var room=new Grid();room.Children.Add(stage);var host=new Window{Content=room,Width=1296,Height=760,Opacity=0,ShowInTaskbar=false};host.Show();foreach(var name in ChartStage.Layouts){engine.Execute(new CueAction(ActionKind.SetStage,Argument:name));stage.Draw(engine.State);host.UpdateLayout();SaveVisual("stage-"+name.ToLowerInvariant().Replace(" + ","-").Replace(' ','-')+".png",stage);if(name=="Chart")FilmScreens("verse");}host.Close();
  // Performance view: pages turn without moving the service, or follow it.
  c.Perform();var view=c.Performing!;view.Opacity=0;view.UpdateLayout();await settle();Must(view.Leaves>=parts&&view.Board.Lines.Length>0,"performance pages");SaveWindow("chart-stage-view.png",view);var cursor=engine.Cursor;int leaf=view.LeafAt;view.Next();Must(view.LeafAt==leaf+1&&engine.Cursor==cursor,"turning a page moves nothing live");view.Back();view.Jump(view.SongAt+1);view.Follow.IsChecked=true;view.Look();Must(view.SongAt!=0&&view.PartAt==engine.State.Current!.GroupIndex,"follows live");
  engine.Next();FilmScreens("next");while(engine.State.Current!.Section=="Verse 1")engine.Next();FilmScreens("pre");view.Look();Must(view.PartAt==engine.State.Current!.GroupIndex,"keeps following");view.Close();Must(c.Performing==null,"performance view closes");
  // Paper.
  ChartPagesPanel(c.Now!,c.Order(c.Now!),[(c.Now!,c.Order(c.Now!))],"Capo",true);await settle();SaveWindow("chart-pages.png",chartPagesWindow!);chartPagesWindow!.Close();
  // Leaving keeps what was typed, and a Stage Chart set makes its own service.
  c.Select(1,true);await settle();c.LineBox!.Text+="\nKept on leaving";GoTo("Show");Must(activeEditorMode==null&&SongCharts.Open(doc.Library.Single(p=>p.Title=="Harbor Lights")).Sections[1].Lines[^1]=="Kept on leaving","leaving saves the part");
  var set=Path.Combine(VerificationFiles.Folder,"set-check.json");File.WriteAllText(set,SongCharts.Backup("Evening set",[(doc.Library[0],doc.Library[0].Groups.Select(g=>g.Id).ToArray())]));int lists=doc.Playlists.Length;ImportFiles([set],true,false);Must(doc.Playlists.Length==lists+1&&doc.Playlists.Any(p=>p.Name=="Evening set"&&p.Entries.Length==1),"a set becomes a service");
  return "charts: Studio v1 sets, safe retry, text and ChordPro imports, long phrases, PDF import, key, capo, numbers, typing, order, live, stage layouts, performance view, pages and sets";
 }
}
