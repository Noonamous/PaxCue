using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
// Charts: reading PDFs, key changes, chords on syllables, and one song behind both the chart and the slides.
public static class ChartTests{
 internal static string Folder(){for(var d=new DirectoryInfo(AppContext.BaseDirectory);d!=null;d=d.Parent){var p=Path.Combine(d.FullName,"TestAssets","Charts");if(Directory.Exists(p))return p;}throw new DirectoryNotFoundException("TestAssets/Charts");}
 static string Shown(Presentation p,int part)=>string.Join("\n",SongCharts.Open(p).Sections[part].Lines);
 /// <summary>Runs every chart check and names all the ones that fail, not only the first.</summary>
 public static void Run(Action<bool,string> need){var missed=new List<string>();Check((ok,what)=>{if(ok)need(true,what);else missed.Add(what);});need(missed.Count==0,string.Join("; ",missed));}
 static void Check(Action<bool,string> need){
  StudioChartChecks.Run(need);
  string fails(Action a){try{a();return "";}catch(Exception e) when(e is InvalidDataException or InvalidOperationException){return e.Message;}}
  // ---- Keys ----
  foreach(var (chord,from,to,want) in new[]{("D/F#","G","A","E/G#"),("D/F#","G","Bb","F/A"),("D/F#","G","Db","Ab/C"),("D/F#","G","F","C/E"),("D/F#","G","Gb","Db/F"),("D/F#","G","B","F#/A#"),("D/F#","G","Eb","Bb/D"),("Gsus4/B","G","C","Csus4/E"),("C/E","C","F#","F#/A#"),("Gmaj7/B","G","Ab","Abmaj7/C"),("Am/C","Am","Cm","Cm/Eb"),("F♯m7/C♯","D","E","G#m7/D#"),("N.C.","G","A","N.C.")})need(ChartMusic.Chord(chord,from,to)==want,$"{chord} from {from} to {to} is {want}");
  need(ChartMusic.NormalizeKey("B♭ minor")=="Bbm"&&ChartMusic.NormalizeKey("H")==""&&ChartMusic.Chord("Em7","G","G",true)=="6m7"&&ChartMusic.Chord("D/F#","G","G",true)=="5/7"&&ChartMusic.Shape("Bb",3)=="G"&&ChartMusic.Shape("Bb",4)=="F#","keys, numbers and capo shapes");
  // ---- Lines ----
  var line=ChartMusic.Parse("[D/F#] [G]Silver [Em7]windows on the [Cadd9]water");need(line.Text=="Silver windows on the water"&&line.Tokens[0].Loose&&line.Tokens[1] is{At:0,Loose:false}&&line.Tokens[2].At==7&&ChartMusic.Write(line)=="[D/F#] [G]Silver [Em7]windows on the [Cadd9]water","a lead-in chord stands apart from the first word");
  need(ChartMusic.Parse("| G | D/F# |").Band&&ChartMusic.Parse("[G] [D] x2").Band&&!ChartMusic.Parse("A new day").Band&&ChartMusic.Parse("Sing it out (x2)").Text=="Sing it out","band lines and directions are told from lyrics");
  need(ChartMusic.BadBrackets("[Gone")&&!ChartMusic.BadBrackets("[G]one")&&ChartMusic.Nudge("un[D]til",4,1) is("unt[D]il",_)&&ChartMusic.Nudge("un[D]til",4,-1) is("u[D]ntil",_)&&ChartMusic.Nudge("until",2,1)==null,"a chord moves one letter at a time");
  // ---- PDF ----
  var dir=Folder();string f(string n)=>Path.Combine(dir,n+".pdf");var before=File.ReadAllBytes(f("Harbor Lights"));var harbor=ChartPdf.Read(f("Harbor Lights"));var facts=harbor.Metadata!;
  need(harbor is{Title:"Harbor Lights",Chart:{Key:"G",Tempo:"96",Meter:"6/8"}}&&facts is{Author:"Lina Brooks, Micah Lin",Artist:"Night Ferry",Key:"G",Ccli:"9900001",Copyright:"© 2026 Paper Lantern Workshop | Blue Window"},"a chart's title, people, key, speed and license are read");
  var order=harbor.Arrangements.FirstOrDefault()?.GroupIds??harbor.Groups.Select(g=>g.Id).ToArray();need(SongCharts.Order(harbor,order).SequenceEqual(["Intro","Verse 1","Pre-Chorus","Chorus","Instrumental","Bridge","Chorus","Tag","Outro"])||SongCharts.Order(harbor,order).Select(n=>n.Replace(" (2)","")).SequenceEqual(["Intro","Verse 1","Pre-Chorus","Chorus","Instrumental","Bridge","Chorus","Tag","Outro"]),"sections come in playing order");
  need(Shown(harbor,1)=="[D/F#] [G]Silver [Em7]windows on the [Cadd9]water\nWe [G]follow every [D7]little [C]light\nI will [Em]wait un[D/F#]til the [G]morning\nIllu[A7]minate the [C]widest [G/B]crossing","every chord sits on its syllable");need(File.ReadAllBytes(f("Harbor Lights")).SequenceEqual(before),"the PDF is only read");
  var letter=ChartPdf.Read(f("Letterpress"));need(letter.Metadata!.Key=="Bbm"&&letter.Groups.Select(g=>g.Name).SequenceEqual(["Verse 1","Chorus","Verse 2","Bridge"])&&letter.Cues.All(c=>SongCharts.Words(c.Visual)!.Chords is null or{Length:0}),"two columns read down, then across");
  var single=ChartPdf.Read(f("Single Font"));need(single.Metadata!.Key=="Db"&&single.Groups.Select(g=>g.Name).SequenceEqual(["Verse 1","Tag (x2)"])&&Shown(single,0).EndsWith("[Db] [Gb]\nNew page begins without a chord"),"a part that runs over the page stays together");
  var sw=ChartPdf.Read(f("Switchback"));need(sw.Chart is{Key:"F#m",Tempo:"112.5",Meter:"12/8"}&&sw.Groups.Select(g=>g.Name).SequenceEqual(["Verse 1A","Post-Chorus (2x)","Bridge","Coda"])&&sw.Groups.Select((_,i)=>Shown(sw,i)).Any(x=>x.Contains("||: [F#m] | [Dmaj7] | N.C. | [C#7] :|| x2"))&&sw.Groups.Select((_,i)=>Shown(sw,i)).Any(x=>x.Contains("[D]Switch[E]back")),"bars, repeats and minor keys are kept");
  var cedar=ChartPdf.Read(f("Cedar Road"));need(cedar.Metadata!.Key=="Eb"&&Shown(cedar,1).Contains("[Eb/G]“song” — café wait[Bb]ing"),"a chart printed from a browser keeps accents and quotes");
  foreach(var kind in new[]{"packed","rc4","aes128","aes256","damaged-index"})need(ChartPdf.Read(f("Lantern "+kind)) is{Title:"Lantern Hill"} l&&Shown(l,0)=="[A]Lantern [E/G#]hill is shining","PDF storage is understood: "+kind);
  need(fails(()=>ChartPdf.Read(f("Password Required"))).Contains("password")&&fails(()=>ChartPdf.Read(f("Picture Only"))).Contains("no text")&&fails(()=>ChartPdf.Read(f("Damaged"))).Contains("damaged"),"unreadable PDFs say why");
  // Cut and altered files must be refused or read, never crash or hang.
  var source=File.ReadAllBytes(f("Lantern aes256"));var odd=true;var random=new Random(7);for(int i=0;i<160;i++){var bent=(byte[])source.Clone();if(i%2==0)bent=bent[..random.Next(20,bent.Length)];else for(int k=0;k<8;k++)bent[random.Next(bent.Length)]=(byte)random.Next(256);try{ChartPdf.Read(bent,"x");}catch(InvalidDataException){}catch{odd=false;}}need(odd,"damaged PDFs fail safely");
  // ---- One song, two views ----
  var ws=Workspace.Demo();ws=ws with{Library=[..ws.Library,harbor]};ws.Validate();var words=string.Join("|",harbor.Cues.Select(c=>SongCharts.Words(c.Visual)!.Value));var d=SongCharts.Open(harbor);
  var inA=SongCharts.Save(harbor,d with{Target="A",Capo=2});ws=ws with{Library=[..ws.Library[..^1],inA]};ws.Validate();need(inA.Metadata!.Key=="A"&&string.Join("|",inA.Cues.Select(c=>SongCharts.Words(c.Visual)!.Value))==words&&inA.Cues.Select(c=>c.Id).SequenceEqual(harbor.Cues.Select(c=>c.Id))&&SongCharts.Open(inA) is{Key:"G",Shape:"G"} back0&&back0.Sections[1].Lines.SequenceEqual(d.Sections[1].Lines),"a new key moves only the chords and remembers how the song was written");
  var home=SongCharts.Save(inA,SongCharts.Open(inA) with{Target="G",Capo=0});need(home.Cues.Zip(harbor.Cues).All(x=>(SongCharts.Words(x.First.Visual)!.Chords??[]).SequenceEqual(SongCharts.Words(x.Second.Visual)!.Chords??[])),"going back to the first key gives the first chords");
  need(SongCharts.Save(inA,SongCharts.Open(inA)).Cues.Zip(inA.Cues).All(x=>ReferenceEquals(x.First,x.Second)),"saving an unchanged chart leaves every slide alone");
  var verse=harbor.Groups[1];var slide=harbor.Cues.Single(c=>c.Id==verse.CueIds[0]);var retyped=harbor with{Cues=harbor.Cues.Select(c=>c.Id==slide.Id?c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Id==SongCharts.Words(c.Visual)!.Id?e with{Value="Changed in Edit",Chords=[]}:e).ToArray()}}:c).ToArray()};need(SongCharts.Open(retyped).Sections[1].Lines[0]=="Changed in Edit","words changed on a slide show in the chart");
  var kept=harbor with{Cues=harbor.Cues.Select(c=>c.Id==verse.CueIds[^1]?c with{Notes="Lights down"}:c).ToArray()};need(fails(()=>SongCharts.Save(kept,SongCharts.Open(kept) with{Sections=SongCharts.Open(kept).Sections.Select((s,i)=>i==1?s with{Lines=s.Lines[..1]}:s).ToArray()})).Contains("notes"),"a slide with its own notes is not dropped quietly");
  need(ws.Library[^1].Cues.Where(c=>SongCharts.Read(c.Visual).Any(l=>l.Band)).All(c=>string.IsNullOrWhiteSpace(SongCharts.Words(c.Visual)!.Value)),"band lines leave the audience slide empty");
  var json=System.Text.Json.JsonSerializer.Serialize(ws);var again=System.Text.Json.JsonSerializer.Deserialize<Workspace>(json)!;again.Validate();need(SongCharts.Open(again.Library[^1]).Sections[1].Lines.SequenceEqual(d.Sections[1].Lines)&&!System.Text.Json.JsonSerializer.Serialize(Workspace.Demo()).Contains("\"Chart\""),"charts are saved, and older files gain nothing");
  // ---- Files ----
  var set=SongCharts.Restore(SongCharts.Backup("Sunday",[(inA,order),(sw,sw.Groups.Select(g=>g.Id).ToArray())]));need(set is{Name:"Sunday",Songs.Length:2}&&SongCharts.Open(set.Songs[0]) is{Key:"G",Target:"A",Capo:2} s0&&s0.Sections[1].Lines.SequenceEqual(d.Sections[1].Lines),"a Stage Chart set goes out and comes back");need(fails(()=>SongCharts.Restore("{\"songs\":[{\"title\":\"bad\",\"sections\":[]}]}"))!=""&&fails(()=>SongCharts.Restore("[1"))!="","a bad set is refused whole");
  var text=SongCharts.FromText(ChartPdf.Plain(SongCharts.Text(harbor,order)),"x");need(text.Title=="Harbor Lights"&&Shown(text,1)==Shown(harbor,1),"chart text reads back the same");var typed=SongCharts.FromText(ChartPdf.Plain("Porch Song\nKey: C\nVerse 1\nC       G/B\nSitting outside\n[Am]Evening comes\nChorus\n| F | G |"),"x");need(typed is{Title:"Porch Song"}&&Shown(typed,0)=="[C]Sitting [G/B]outside\n[Am]Evening comes"&&SongCharts.Read(typed.Cues[^1].Visual)[0].Band,"chords typed above words land on them");
  var native=Path.Combine(VerificationFiles.Folder,"chart-roundtrip.pro");File.WriteAllBytes(native,NativeExport.Write(harbor).Bytes);var read=NativeImport.FileRead(native,Path.Combine(VerificationFiles.Folder,"chart-media")).Songs[0].Presentation;need(string.Join("\n",read.Groups[1].CueIds.SelectMany(id=>SongCharts.Read(read.Cues.Single(c=>c.Id==id).Visual)).Select(ChartMusic.Write))==Shown(harbor,1),"chords keep their syllables through a ProPresenter file");
  // ---- Stage ----
  var pl=ws.Playlists[0] with{Entries=[new(Guid.NewGuid(),inA.Id,inA.Arrangements.FirstOrDefault()?.Id)],Sections=null,Placeholders=null,SmartQuery=""};var engine=new Engine(ws with{Playlists=[pl,..ws.Playlists[1..]]});int at=engine.Sequence.ToList().FindIndex(o=>o.Section=="Verse 1");engine.Take(at);var snap=engine.State;
  need(snap.Chart!.Section.All(o=>o.Section=="Verse 1")&&snap.Chart.Order[snap.Chart.At]=="Verse 1"&&snap.Current is{Capo:2,Key:"A"}&&ChartStage.Lines(snap.Current,"Current section chart")[0].Tokens[1].Label=="A"&&ChartStage.Lines(snap.Current,"Current section chart + capo")[0].Tokens[1].Label=="G"&&ChartStage.Lines(snap.Current,"Current section chart numbers")[0].Tokens[1].Label=="1","the stage gets the whole part in the playing key, capo shapes or numbers");
  byte[] pixels(bool stage,Snapshot s){var face=new Surface(stage);face.Measure(new Size(480,270));face.Arrange(new Rect(0,0,480,270));face.Draw(s);face.UpdateLayout();var b=new RenderTargetBitmap(480,270,96,96,PixelFormats.Pbgra32);b.Render(face);var px=new byte[480*270*4];b.CopyPixels(px,480*4,0);return px;}
  static int gold(byte[] px){int n=0;for(int i=0;i<px.Length;i+=4)if(px[i+2]>190&&px[i+1]>150&&px[i]<130)n++;return n;}
  foreach(var name in ChartStage.Layouts){engine.Execute(new CueAction(ActionKind.SetStage,Argument:name));need(gold(pixels(true,engine.State))>60,"chords are drawn on the stage screen: "+name);}need(gold(pixels(false,engine.State))==0,"no chord reaches the audience");
  // A chart object placed on an audience slide by mistake draws nothing there.
  var leak=engine.State with{Layers=engine.State.Layers.ToDictionary(x=>x.Key,x=>x.Value with{Elements=[..ChartStage.Starting("Chart").Elements.Where(e=>ChartStage.Drawn(e.Binding))]})};need(gold(pixels(false,leak))==0,"chart objects stay off audience screens");
  engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Slide));need(ChartStage.Plain(engine.State,"Current section chart")=="","clearing the slide clears its chart");
  // ---- Paper ----
  var paper=new Size(816,1056);var pages=ChartPages.Make(harbor,order,"Chords",false,paper);var pdf=ChartPages.Pdf(pages,paper);need(pages.Count==1&&pdf[0]=='%'&&pdf.Length>20_000,"a normal song prints on one page");
  var lines=Enumerable.Range(1,14).SelectMany(n=>new[]{$"Verse {n}"}.Concat(Enumerable.Range(1,8).Select(k=>$"[G]Line number {k} of [D/F#]verse {n} goes on"))).ToArray();var tall=SongCharts.FromText(ChartPdf.Plain("Long\n"+string.Join("\n",lines)),"Long");need(ChartPages.Make(tall,tall.Groups.Select(g=>g.Id).ToArray(),"Chords",true,paper).Count is 2 or 3,"a long song turns to a second page");
 }
}

// A hand-written v1 fixture exercises the real interchange shape independently of our writer.
internal static class StudioChartChecks{
 internal const string Aligned="Key: G\nVerse\nG      D/F#\nSignal test\nIntro\n| G | D/F# |\n";
 internal const string ChordPro="{title: Signal Test}\n{key: G}\n{capo: 2}\n{writer: Team}\n{tempo: 96}\n{time: 4/4}\n{comment: Intro}\n| [G] | [D/F#] |\n{comment: Verse}\n[G]Signal [D/F#]test\n{comment: Verse}\n[G]Signal [D/F#]test\n";
 internal const string Fixture="""
 {"app":"stage-chart","version":1,"songs":[{
  "id":"song-a","title":"Signal Test","artist":"Workshop","writers":"Team","key":"G","tempo":"96","time":"4/4","ccli":"9900099","copyright":"",
  "settings":{"shift":2,"capo":2,"numbers":true,"linesPerSlide":2},"addedAt":123,"editedAt":124,
  "sections":[
   {"id":"intro","name":"Intro","lines":[{"id":"i1","words":"","chords":[{"at":0,"name":"|"},{"at":1,"name":"G"},{"at":2,"name":"D/F#"},{"at":3,"name":"|"},{"at":4,"name":"(To Verse)"}]}]},
   {"id":"verse","name":"Verse","lines":[
    {"id":"v1","words":"Signal test from the window, and green lights confirm the final check","chords":[{"at":-1,"name":"D/F#"},{"at":0,"name":"G"},{"at":7,"name":"C"},{"at":33,"name":"D/F#"},{"at":69,"name":"C"}]},
    {"id":"v2","words":"Cue two","chords":[{"at":0,"name":"G"}]}]},
   {"id":"spare","name":"Verse","lines":[{"id":"o1","words":"Unused section","chords":[]}]}
  ],"order":["intro","verse","verse"],"actions":[{"kind":"StartStream"}],"source":"fixture-only"
 }],"sets":[{"id":"set1","name":"Line check","date":"2026-12-20","items":[
   {"id":"e1","songId":"song-a","shift":2,"capo":2,"note":"Talkback only"},
   {"id":"e2","songId":"song-a","shift":-2,"capo":1,"note":"Private ending"},
   {"id":"e3","songId":"song-a","shift":2,"capo":2,"note":"Reset"}],"editedAt":125}]}
 """;
 internal static void Run(Action<bool,string> need){
  static bool fails(Action act){try{act();return false;}catch(InvalidDataException){return true;}}
  var package=StageChartStudio.Read(Fixture);var songs=package.Songs.Select(s=>s.Presentation).ToArray();
  var a=songs[0];var b=songs[1];var order=a.Arrangements.Single().GroupIds;var doc=SongCharts.Open(a);
  need(songs.Length==2&&doc is {Key:"G",Target:"A",Shape:"G",Capo:2,Lines:2,PreferNumbers:true}&&SongCharts.Open(b) is {Key:"G",Target:"F",Shape:"E",Capo:1},"Studio imports concert keys, capo shapes and number preferences independently");
  need(a.Groups.Length==3&&a.Groups[2].Name==a.Groups[1].Name&&order.SequenceEqual([a.Groups[0].Id,a.Groups[1].Id,a.Groups[1].Id])&&a.Groups[1].Id!=b.Groups[1].Id,"repeated and omitted same-name sections keep their own identities in each key");
  var band=SongCharts.Words(a.Cues[0].Visual)!;var first=SongCharts.Words(a.Cues[1].Visual)!;
  need(band.Value==""&&band.Chords!.Select(x=>x.Label).SequenceEqual(["|","A","E/G#","|","(To Verse)"])&&songs.SelectMany(p=>p.Cues).All(c=>c.Actions.Length==0&&c.Notes==""),"instrumental bars and band cues stay private and foreign actions are ignored");
  need(first.Chords![0]==new ChordMark(0,0,"E/G#")&&first.Chords[1]==new ChordMark(0,1,"A")&&first.Chords[3]==new ChordMark(33,34,"E/G#")&&first.Chords[4]==new ChordMark(69,69,"D"),"lead-in, syllable and trailing chord anchors survive the shift");
  var ws=Workspace.Demo();ws=ws with{Library=[..ws.Library,..songs]};var keys=songs.ToDictionary(x=>x.Id,x=>x.Id);
  var issues=new HashSet<string>();ws=NativeLinks.AddPlans(ws,package.Plans,keys,issues);ws.Validate();var plan=ws.Playlists[^1];
  need(plan.Name=="Line check (2026-12-20)"&&plan.Entries.Select(x=>x.PresentationId).SequenceEqual([a.Id,b.Id,a.Id])&&plan.Entries.Select(x=>x.Note).SequenceEqual(["Talkback only","Private ending","Reset"])&&plan.Entries.Select(x=>x.Id).Distinct().Count()==3,"a dated Studio set preserves its order, repeated entries and private notes");
  need(ReferenceEquals(ws,NativeLinks.AddPlans(ws,package.Plans,keys,issues))&&StageChartStudio.Identical(a,StageChartStudio.Read(Fixture).Songs[0].Presentation)&&!StageChartStudio.Identical(a,a with{Cues=[a.Cues[0] with{Actions=[new(ActionKind.StartTimer,Seconds:10)]},..a.Cues[1..]]}),"a retry reuses pristine versions and never adopts a locally changed cue");
  var engine=new Engine(ws with{Playlists=[plan,..ws.Playlists[..^1]]});engine.Take(1);var snap=engine.State;
  need(snap.Current is {Key:"A",Capo:2}&&ChartStage.Lines(snap.Current,"Current section chart + capo")[0].Tokens[0].Label=="D/F#"&&ChartStage.Lines(snap.Current,"Current section chart numbers")[0].Tokens[1].Label=="1","the active Studio arrangement resolves concert, capo and number stage views");
  var split=SongCharts.Save(a,doc with{SplitLongLines=true});var visible=SongCharts.Words(split.Cues[1].Visual)!;
  need(split.Groups[1].CueIds.Length==2&&visible.Value=="Signal test from the window,\nand green lights confirm the final check"&&visible.Chords![3].Start==visible.Value.IndexOf("green",StringComparison.Ordinal)&&visible.Chords[3].Label=="E/G#","a long line gets its own slide, a phrase break and the same chord on the same letter");
  var back=System.Text.Json.JsonSerializer.Deserialize<Presentation>(System.Text.Json.JsonSerializer.Serialize(split))!;
  var open=SongCharts.Open(back);var restored=SongCharts.Save(back,open with{SplitLongLines=false});
  need(open.SplitLongLines&&open.Sections[1].Lines.SequenceEqual(doc.Sections[1].Lines)&&restored.Groups[1].CueIds.Length==1&&SongCharts.Words(restored.Cues[1].Visual)!.Value==first.Value&&ReferenceEquals(snap,engine.State),"reload, edit and unsplit restore the original typed lines without a live take");
  var protectedCue=a with{Cues=[a.Cues[0],a.Cues[1] with{Notes="Private cue"},..a.Cues[2..]]};
  bool protectedNotes=false;
  try{SongCharts.Save(protectedCue,doc with{SplitLongLines=true});}catch(InvalidOperationException e) when(e.Message.Contains("notes")){protectedNotes=true;}
  need(protectedNotes,"reflow cannot silently move private notes to different lyrics");
  var set=plan.Entries.Select(e=>{var p=songs.Single(p=>p.Id==e.PresentationId);return(p,p.Arrangements[0].GroupIds,e.Note);}).ToArray();
  string export(bool notes)=>System.Text.Encoding.UTF8.GetString(StageChartStudio.Write(plan.Name,set,notes));
  var safe=export(false);var again=StageChartStudio.Read(safe);var shared=StageChartStudio.Read(export(true));
  need(!safe.Contains("Talkback only")&&!safe.Contains("Unused section")&&again.Songs.Length==2&&again.Plans[0].Items.Length==3&&again.Plans[0].Items.All(i=>i.Note=="")&&shared.Plans[0].Items[1].Note=="Private ending","Studio export omits private notes unless requested and skips unplayed lyrics");
  need(again.Plans[0].Name==plan.Name&&SongCharts.Open(again.Songs[0].Presentation).Sections[1].Lines.SequenceEqual(doc.Sections[1].Lines)&&again.Songs[0].Presentation.Chart!.PreferNumbers,"reimport retains the set date and stored chart anchors and settings");
  foreach(var (change,value) in new[]{("\"version\":1","\"version\":2"),("\"id\":\"spare\"","\"id\":\"verse\""),("\"at\":33","\"at\":98"),("\"name\":\"D/F#\"","\"name\":\"D]public\""),("\"songId\":\"song-a\"","\"songId\":\"missing\""),("\"capo\":2","\"capo\":15"),("\"intro\",\"verse\"","\"absent\",\"verse\""),("\"name\":\"G\"","\"name\":\"G\",\"name\":\"A\"")})
   need(fails(()=>StageChartStudio.Read(Fixture.Replace(change,value))),"Studio refuses the whole malformed backup for "+change);
  need(fails(()=>StageChartStudio.Read(Fixture.Replace("Signal test","😀gnal test").Replace("\"at\":0,\"name\":\"G\"","\"at\":1,\"name\":\"G\""))),"Studio rejects an anchor splitting a surrogate pair");
 }
}
