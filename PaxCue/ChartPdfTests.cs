using System.IO;
using Studio.Core;
namespace PresenterStudio;
// Charts drawn from invented words straight onto page coordinates, so the rules for
// reading them are checked without a font, a renderer or anybody's published song.
public static class ChartPdfTests{
 const double Wide=7.2,High=12,Step=14.4;
 static PdfPage Page(double size,params string[] rows){
  var pieces=new List<PdfPiece>();double y=740;
  for(int i=0;i<rows.Length;i++){
   double h=i==0?size:High,w=Wide*h/High;var row=rows[i];
   foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(row,@"\S+(?: \S+)*")){
    double x=54+m.Index*w;pieces.Add(new(m.Value,x,y,m.Length*w,h,Enumerable.Range(0,m.Length+1).Select(k=>x+k*w).ToArray()));
   }
   y-=i==0?size*1.5:Step;
  }
  return new(612,792,pieces.ToArray(),false);
 }
 static PdfPage Sheet(params string[] rows)=>Page(24,rows);
 // Known sung responses in these fictional accuracy fixtures are explicitly approved.
 static (Presentation Song,List<string> Notes) Read(params PdfPage[] pages){var notes=new List<string>();var song=SongCharts.FromText(ChartPdf.Text(pages,notes),"Fallback",approved:_=>true);return(song,notes);}
 static string[] Names(Presentation p)=>p.Groups.Select(g=>g.Name).ToArray();
 static string[] Typed(Presentation p,int section)=>SongCharts.Open(p).Sections[section].Lines;
 static string Audience(Presentation p)=>string.Join("\n",p.Cues.Select(c=>SongCharts.Words(c.Visual)?.Value));
 // Every word that is sung reaches the audience once, in its own part, and nothing else does.
 static void Kept(Action<bool,string> need){
  const string one="Copper kettle humming",two="Pour the morning",three="Lift the lid";
  static string flat(Presentation p)=>string.Join("/",p.Cues.Select(c=>SongCharts.Words(c.Visual)?.Value??""));
  void song(string what,string[] rows,string? audience=null,string? names=null){
   Presentation p;try{p=Read(Sheet(["Kettle",..rows])).Song;}catch(Exception e){need(false,what+": "+e.Message);return;}
   var shown=flat(p);need(shown==(audience??one+"/"+two+"/"+three)&&(names==null?p.Groups.Length==3:string.Join("/",Names(p))==names),what+" gave "+shown.Replace('\n','|')+" in "+string.Join("/",Names(p)));
   // The same chart pasted as text follows the same rules.
   var pasted=SongCharts.FromText(ChartPdf.Plain("Kettle\n"+string.Join("\n",rows)),"Kettle",approved:_=>true);need(flat(pasted)==shown,what+" pasted gave "+flat(pasted).Replace('\n','|'));
  }
  foreach(var v in new[]{"Verse","Verse 1","VERSE 1:","V1","v1","V1:","V 1","V.1","Vs. 1","Verse One","1st Verse","First Verse","Verse #1","Verse No. 1","Verse I","Verse (1)","Verse-1","Verse 1.","[Verse 1]","[V1]","(Verse 1)","*Verse 1*","— Verse 1 —","Verse 1 (Softly)","Verse 1 - Softly","Verse 1 (Drums in)","Verse 1a","Verse 1, 2","Verses 1 & 2","Verses 1-2","V1/V2","Verse 1 (x2)","V"})
   song("first part "+v,[v,"E          A",one,"","Chorus","A        E",two,"","Bridge","B",three]);
  foreach(var c in new[]{"Chorus","CH","Ch.","C1","Ch 1","Chorus (2x)","[Chorus] (2x)","[Chorus (2x)]","[Chorus](2x)","Chorus x2","Chorus x 2","Chorus (2 x)","CHORUS 2X","Chorus ×2","Chorus: (2x)","Chorus [2x]","Chorus - 2x","Chorus (2 times)","Chorus (twice)","Chorus (repeat)","Chorus - Repeat","Chorus (2nd time softly)","Chorus - All in","Final Chorus","LAST CHORUS","Chorus + Tag","Chorus II","Refrain (2x)"})
   song("second part "+c,["Verse 1","E          A",one,"",c,"A        E",two,"","Bridge","B",three]);
  foreach(var b in new[]{"[Bridge] (3x)","BR","Bridge A","Pre","Pre Chorus","Post-Chorus","TAG (2x)","Ending","Outro Chorus","Middle 8","Ad lib","Special","End","Build"})
   song("last part "+b,["Verse 1","E          A",one,"","Chorus","A        E",two,"",b,"B",three]);
  foreach(var t in new[]{"(2x)","(x2)","2x","x2","(2X)","×2","(x 2)","(2 x)","(repeat)","(repeat 2x)","(3 times)","(twice)","||: :||","//","(sing 2x)","(2nd time)","(Drums only)","(To Chorus)"}){
   song("after the words "+t,["Verse 1","E          A",one,"Chorus","A        E",two+" "+t,"Bridge","B",three]);
   song("below the words "+t,["Verse 1","E          A",one,"Chorus","A        E",two,t,"Bridge","B",three]);
   song("below the name "+t,["Verse 1","E          A",one,"Chorus",t,"A        E",two,"Bridge","B",three]);
  }
  foreach(var d in new[]{"D.S. al Coda","Fine","(repeat last line)","Repeat last line","(Band in)","Capo 2","N.C.","1st time","Go to Bridge","Tacet","rit.","Key change","Modulate up","(whispered)"})song("instruction "+d,["Verse 1","E          A",one,"Chorus","A        E",two,"",d,"","Bridge","B",three]);
  foreach(var again in new[]{"Chorus","CHORUS (2x)","[Chorus]","Repeat Chorus","(Repeat Chorus 2x)","Back to Chorus","Chorus again"}){
   var p=Read(Sheet("Kettle","Verse 1","E          A",one,"Chorus","A        E",two,"Verse 2","E          A","Second kettle","",again,"","Bridge","B",three)).Song;
   var order=p.Arrangements.FirstOrDefault()?.GroupIds.Select(id=>p.Groups.Single(g=>g.Id==id).Name).ToArray()??[];need(order.SequenceEqual(["Verse 1","Chorus","Verse 2","Chorus","Bridge"])&&p.Groups.All(g=>g.CueIds.Length>0),"a chorus called again is in the order and never empty: "+again+" gave "+string.Join("/",order));
  }
  foreach(var lyric in new[]{"Repeat the sounding joy","Two times I called","(oh oh oh)","(Pour it out)","(hallelujah)","2 by 2 they go","Hold me now","Turn around","Bridge the river","V for victory","The end","Fine linen","Tag along with me","Go to the river","Back to the garden","All my life","(all my life)","(hold on to me)","Verse by verse we go"}){
   song("sung "+lyric,["Verse 1","E          A",one,"Chorus","A        E",two,"G       D",lyric,"Bridge","B",three],one+"/"+two+"\n"+lyric+"/"+three);
   song("sung without chords "+lyric,["Verse 1","E          A",one,"Chorus","A        E",two,lyric,"Bridge","B",three],one+"/"+two+"\n"+lyric+"/"+three);
  }
  foreach(var v in new[]{"V1: ","Verse 1: ","VERSE 1:  "})song("name on the row "+v,["E          A",v+one,"A        E","Chorus: "+two],one+"/"+two,"Verse 1/Chorus");
  foreach(var i in new[]{"Intro: E  A  B","Intro   E  A  B","INTRO: | E | A |","Intro - E A B","[Intro] E A B"})song("music on the row "+i,[i,"Verse 1","E          A",one],"/"+one,"Intro/Verse 1");
  song("letters",["V","E          A",one,"","C","A        E",two,"","B","B",three],null,"Verse/Chorus/Bridge");
  song("letters with colons",["V1:","E          A",one,"C:","A        E",two,"B:","B",three],null,"Verse 1/Chorus/Bridge");
  var (told,notes)=Read(Sheet("Kettle","Verse 1","E          A",one,"(hey hey)","Chorus (2x)","A        E",two,"(Drums only)"));
  need(notes.Any(n=>n.Contains("(hey hey)")&&n.Contains("[brackets]"))&&notes.Any(n=>n.Contains("Chorus (2x)"))&&!Audience(told).Contains("Drums")&&told.Cues.Any(c=>SongCharts.Words(c.Visual)?.Chords?.Any(m=>m.Label=="(Drums only)")==true),"what was shown, repeated or kept for the band is named after import");
  // The rules also hold for a line typed in the chart editor, and slides that already exist do not change.
  need(ChartMusic.Parse("Sing it out (2x)").Text=="Sing it out"&&ChartMusic.Parse("Sing it out (2x) x3") is{Text:"Sing it out",Tokens.Length:2}&&ChartMusic.Parse("Sing it out (oh yes)").Text=="Sing it out (oh yes)"&&ChartMusic.Parse("[(oh oh)]").Band&&ChartMusic.Parse("([G]oh oh [D]oh)").Text=="(oh oh oh)"&&ChartMusic.Parse("[G] (Drums only) [D]").Band&&ChartMusic.Parse("x2").Band&&ChartMusic.Parse("(2x)").Band,"typed lines follow the same rules");
  var saved=Read(Sheet("Kettle","Verse 1","E          A",one)).Song;var cue=saved.Cues[0];var older=saved with{Cues=[cue with{Visual=cue.Visual with{Elements=cue.Visual.Elements.Select(e=>e with{Value="",Chords=[new(0,0,"(oh oh)")]}).ToArray()}}],Chart=saved.Chart! with{Parts=[new(saved.Groups[0].Id,["(oh oh)"])]}};var led=older with{Cues=[older.Cues[0] with{Visual=older.Cues[0].Visual with{Elements=older.Cues[0].Visual.Elements.Select(e=>e with{Chords=[new(0,0,"G"),new(0,0,"(oh oh)")]}).ToArray()}}],Chart=older.Chart! with{Parts=[new(saved.Groups[0].Id,["[G] (oh oh)"])]}};
  need(new[]{older,led}.All(o=>SongCharts.Save(o,SongCharts.Open(o)).Cues[0].Visual.Elements.All(e=>e.Value=="")),"opening and saving an older song never puts its private line on screen");
  need(ChartMusic.Parse("Sing it out (4X) [(sing 2x)]").Text=="Sing it out"&&ChartMusic.Parse("Sing it out (2x) [G]").Text=="Sing it out"&&ChartMusic.Parse("(oh oh oh) x2").Text=="(oh oh oh)"&&ChartMusic.Parse("[G] (oh oh oh) [C]") is{Text:"(oh oh oh)",Tokens.Length:2}&&ChartMusic.Parse("(oh oh oh) [(repeat)]").Text=="(oh oh oh)","several instructions after the words all stay private, and an echo beside a chord or repeat is still sung");
  var typed=ChordSong.Import(new StringReader("{title: Kettle}\n{sov}\n[G]Copper kettle (2x)\n[C]Pour it out (oh yes)\n(Drums only)\n(hey hey)\n{eov}"),"x",approved:_=>true).Presentation;var plainly=typed.Cues.Single().Visual.Elements.Single();
  need(plainly.Value=="Copper kettle\nPour it out (oh yes)\n(hey hey)"&&plainly.Chords!.Select(m=>m.Label).SequenceEqual(["G","(2x)","C","(Drums only)"]),"a ChordPro lyric file keeps repeats and band directions off the screen: "+plainly.Value.Replace('\n','|')+" "+string.Join(" ",plainly.Chords!.Select(m=>m.Label)));
  Shuffled(need);
 }
 // Charts put together at random from the pieces above. Every sung line has to reach the audience once, in order,
 // exactly as printed, and nothing else may. The seed is fixed, so a failure always comes back.
 static void Shuffled(Action<bool,string> need){
  string[] words=["copper","kettle","humming","morning","pour","lift","lid","river","lantern","window","paper","boats","garden","sail","harbor"],heads=["Verse 1","V1","VERSE 2:","[Verse 1]","Verse 1 (Softly)","Chorus","CH","Chorus (2x)","[Chorus] (2x)","Chorus - 2x","Final Chorus","Bridge","[Bridge] (3x)","BR","Pre-Chorus","Tag 2x","Outro","Refrain"],
   chords=["G","D/F#","Em7","C","Am","Bb","F#m7","Asus4"],asides=["(2x)","x2","2x","[2x]","×2","(repeat)","(repeat 2x)","(3 times)","//","(sing 2x)","(1st time)","(Drums only)","(4X)"];
  var r=new Random(20260412);string pick(string[] from)=>from[r.Next(from.Length)];var wrong=new List<string>();
  for(int k=0;k<400;k++){
   var rows=new List<string>{"Kettle"};var sung=new List<string>();
   for(int parts=r.Next(1,6);parts>0;parts--){
    rows.Add(pick(heads));
    for(int lines=r.Next(1,5);lines>0;lines--){
     var line=string.Join(" ",Enumerable.Range(0,r.Next(2,6)).Select(_=>pick(words)))+" "+pick(words)+sung.Count;if(r.Next(5)==0)line="("+line+")";
     var above="";while(above.Length<line.Length-8&&r.Next(4)>0)above+=pick(chords)+new string(' ',r.Next(2,9));if(above!="")rows.Add(above);
     rows.Add(line+(r.Next(4)==0?" "+pick(asides):""));sung.Add(line);if(r.Next(6)==0)rows.Add(pick(asides));
    }
    if(r.Next(2)==0)rows.Add("");
   }
   string shown(Func<Presentation> read){try{return string.Join("\n",read().Cues.Select(c=>SongCharts.Words(c.Visual)?.Value??""));}catch(Exception e){return e.Message;}}
   var want=string.Join("\n",sung);foreach(var got in new[]{shown(()=>Read(Sheet([..rows])).Song),shown(()=>SongCharts.FromText(ChartPdf.Plain(string.Join("\n",rows)),"Kettle",approved:_=>true))})if(got!=want)wrong.Add(string.Join(" / ",rows)+" gave "+got.Replace("\n"," / "));
  }
  need(wrong.Count==0,"400 shuffled charts, read and pasted: "+wrong.Count+" wrong. "+wrong.FirstOrDefault());
 }
 static void ChartAudienceChecks(Action<bool,string> need){
  const string hidden="quietly wave the teal folder";
  string[] words={"Before ("+hidden+")","("+hidden+") After","Before ("+hidden+") After","Before("+hidden+")","Before （"+hidden+"）","[G]Before (quietly [D]wave the teal folder) [A]After","("+hidden+")","Before [(hold)] ("+hidden+") (2x)","Before ("+hidden+") (another private note)"};
  foreach(var row in words){
   var pages=new[]{Sheet("Test page","Verse 1","Open gate",row,"End here")};
   var file=SongCharts.FromText(ChartPdf.Text(pages),"Test page");
   var pasted=SongCharts.ReadChartText("Test page\nVerse 1\nOpen gate\n"+row+"\nEnd here","Test page");
   var pro=ChordSong.Import(new StringReader("{title: Test page}\n{sov}\nOpen gate\n"+row+"\nEnd here"),"Test page");
   foreach(var p in new[]{file,pasted.Presentation,pro.Presentation}){
    var visible=Audience(p);
    need(!visible.Contains("teal")&&!visible.Contains("quietly wave")&&!visible.Contains("private note")&&visible.Contains("Open gate")&&visible.Contains("End here"),"private aside reached a new audience slide: "+visible);
    need(p.Cues.SelectMany(c=>c.Visual.Elements).SelectMany(e=>e.Chords??[]).Any(k=>k.Label.Contains("teal")),"stage retained private note on "+row);
    var reopened=SongCharts.Save(p,SongCharts.Open(p));
    need(!Audience(reopened).Contains("teal"),"opening Chart restored held text on "+row);
   }
   need(pasted.Warnings.Contains(ChartAudience.Guidance)&&pro.Warnings.Contains(ChartAudience.Guidance),"missing private chart guidance on "+row);
  }
  var approved=SongCharts.FromText("{comment: Verse}\nBright water (keep singing) (operator takes the side door)\n(Drums only)","Review",approved:text=>text=="(keep singing)");
  need(Audience(approved).Contains("(keep singing)")&&!Audience(approved).Contains("operator")&&!Audience(approved).Contains("Drums"),"explicit echo approval applies only to the selected response");
  need(Audience(SongCharts.Save(approved,SongCharts.Open(approved)))==Audience(approved),"an existing approved response survives a chart save");
  var copy=SongCharts.Backup("Trial",[(approved,approved.Groups.Select(g=>g.Id).ToArray())]);
  var restored=SongCharts.Restore(copy).Songs.Single();
  need(!Audience(restored).Contains("operator")&&Audience(restored).Contains("keep singing"),"explicit sung responses survive a text set round trip");
  var oldSet=SongCharts.Restore(copy.Replace("sungResponses","oldUnknownField")).Songs.Single();
  need(!Audience(oldSet).Contains("operator")&&!Audience(oldSet).Contains("keep singing"),"unstructured text set requires fresh approval for unclassified parentheses");
  var proNote=ChordSong.Import(new StringReader("[G]Words [leave the teal folder] here"),"Test page").Presentation;
  need(!Audience(proNote).Contains("teal")&&proNote.Cues[0].Visual.Elements[0].Chords!.Any(x=>x.Label=="leave the teal folder"),"all bracketed ChordPro marks stay private");
  // A recognized direction on its own row used to bypass length checks
  // when the importer joined it to the preceding line.
  var exact="(drums "+new string('x',56)+")";
  var limit=ChordSong.Import(new StringReader("Open gate\n"+exact),"Trial").Presentation;
  need(exact.Length==64&&Audience(limit)=="Open gate"&&limit.Cues[0].Visual.Elements[0].Chords!.Single().Label==exact,
      "64-character appended band mark stays on stage");
  foreach(string raw in new[]{"Open gate\n"+exact[..^1]+"x)","Open gate\n(drums "+new string('z',66)+")","Open gate\n[unexpected "+new string('p',68)+"]"}){
   bool blocked=false;
   try{_ = ChordSong.Import(new StringReader(raw),"Trial");}catch(InvalidDataException ex){blocked=ex.Message.Contains("64");}
   need(blocked,"oversize stage information must stop the chart before any audience words are published");
  }
  need(ChartAudience.Protect("G(add9) G7(b9)")=="G(add9) G7(b9)","chord modifiers remain attached");
  var allow=ChartAudience.ApprovedIn(["[G]Line (echo here) [(secret)]"]);
  need(allow("(echo here)")&&!allow("(echo here)")&&!allow("(secret)"),"one lyric cannot approve another occurrence or a stage mark");
  foreach(var malformed in new[]{"Words (who knows","Words (ignore (names) below)","Words in private)","Words ("+new string('z',70)+")"}){
   bool rejected=false;try{_ = SongCharts.FromText(malformed,"Uncertain");}catch(InvalidDataException){rejected=true;}
   need(rejected,"ambiguous stage note must be reviewed before import");
  }
  need(ChartAudience.Protect("[G7(b9)]Words [(cue)]")==("[G7(b9)]Words [(cue)]"),"do not rewrite chord alterations or already marked private notes");
 }
 public static void Run(Action<bool,string> need){
  Kept(need);
  ChartAudienceChecks(need);
  var (brief,notes)=Read(Sheet("Copper Kettle","[E, 74, 4/4]","","V1","E          A","Copper kettle humming","","PC","B","Wait a while","","CH","A        E","Pour the morning","","v2","E          A","Second kettle humming","","BR","F#m   B","Lift the lid","","C1","A","Pour again","","Inst","E  A  B"));
  need(Names(brief).SequenceEqual(["Verse 1","Pre-Chorus","Chorus","Verse 2","Bridge","Chorus 1","Instrumental"])&&SongCharts.Open(brief) is{Key:"E",Tempo:"74",Meter:"4/4"}&&brief.Metadata!.Author==""&&notes.Count==0,"short section names and a settings line are read, never dropped or taken for a writer");
  need(Audience(brief).Split('\n').Count(l=>l=="Copper kettle humming")==1&&!Audience(brief).Contains("V1")&&Typed(brief,0).SequenceEqual(["[E]Copper kett[A]le humming"]),"the first verse keeps its words and chords");
  var (repeat,_)=Read(Sheet("Paper Boats","Key of D | 4/4 | 96 BPM","[Verse 1 / 2]","D       G","Paper boats go","[Chorus] (2x)","A        D","Shine a little","Bridge: x3","G","Quiet now"));
  need(Names(repeat).SequenceEqual(["Verse 1 / Verse 2","Chorus (2x)","Bridge x3"])&&SongCharts.Open(repeat) is{Key:"D",Tempo:"96",Meter:"4/4"}&&!Audience(repeat).Contains("Chorus"),"bracketed names with a repeat and unlabelled key and meter are read");
  var (bare,told)=Read(Sheet("Garden Gate","Words and music by Ima Fictional","G        C","Open up the gate","D        G","Walk along the wall","","Chorus","C      G","Garden in the rain"));
  need(bare.Groups.Length==2&&Audience(bare).StartsWith("Open up the gate\nWalk along the wall")&&bare.Metadata!.Author=="Ima Fictional"&&told.Any(n=>n.Contains("no section name")),"music before the first section name is kept and reported");
  var (single,_)=Read(Sheet("Garden Gate","G","Open up the gate","D","Walk along the wall","Chorus","C      G","Garden in the rain"));
  need(Audience(single).StartsWith("Open up the gate"),"one chord a line is enough to keep an unnamed first verse");
  var (credits,left)=Read(Sheet("Garden Gate","Ima Fictional and N. O. Body","An invented press","Verse 1","G      C","Garden in the rain"));
  need(credits.Groups.Length==1&&!Audience(credits).Contains("press")&&left.Any(n=>n.Contains("An invented press")),"unread header text is named for review instead of vanishing");
  var (numbers,none)=Read(Sheet("Harbor Bell","Key: Bb","Verse 1","1          4","Ring the harbor bell","6-         5/7","Sail beyond the bay","Chorus","1   4maj7   57  b7","Home tonight"));
  need(numbers.Chart is{Key:"Bb",PreferNumbers:true}&&Typed(numbers,0).SequenceEqual(["[Bb]Ring the ha[Eb]rbor bell","[Gm]Sail beyon[F/A]d the bay"])&&!Audience(numbers).Any(char.IsDigit)&&none.Count==0,"a number chart becomes chords in its key and never audience words");
  var doc=SongCharts.Open(numbers);need(ChartMusic.Write(doc.Line(doc.Sections[0].Lines[1],numbers:true))=="[6m]Sail beyon[5/7]d the bay","the band can still read it in numbers");
  var (keyless,warned)=Read(Sheet("Harbor Bell","Verse 1","1          4","Ring the harbor bell","5          1","Sail beyond the bay"));need(keyless.Chart!.Key=="C"&&warned.Any(n=>n.Contains("no key")),"a number chart without a key says so");
  var (minor,_)=Read(Sheet("Night Bell","Key: Em","Verse 1","6-         4","Ring the harbor bell","5          1","Sail beyond the bay"));need(minor.Chart!.Key=="Em"&&Typed(minor,0).SequenceEqual(["[Em]Ring the ha[C]rbor bell","[D]Sail beyon[G]d the bay"]),"minor number charts count from the relative major");
  var (counting,_)=Read(Sheet("Counting Song","Verse 1","1 2 3 4","Hop along with me","G      C","5 6 7 8","Garden in the rain"));need(Audience(counting).Contains("1 2 3 4")&&counting.Chart!.PreferNumbers==false,"counted words stay words when the chart has letter chords");
  var (plain,_)=Read(Sheet("Counting Song","Verse 1","1 2 3 4","Hop along with me"));need(Audience(plain).Contains("1 2 3 4"),"one line of digits is not a number chart");
  var scan=new PdfPage(612,792,[],true);var (mixed,page)=Read(Sheet("Garden Gate","Verse 1","G      C","Garden in the rain"),scan);need(mixed.Groups.Length==1&&page.Any(n=>n.Contains("picture")),"a scanned page inside a chart is reported");
  foreach(var key in ChartMusic.Keys)foreach(var number in new[]{"1","2m","3m","4","5","6m","b7","5/7","4maj7","57","#4dim"}){var chord=ChartMusic.FromNumber(number,key);need(ChartMusic.IsChord(chord)&&(ChartMusic.Chord(chord,key,key,true).Replace("o","dim")==number||chord.Length>1&&key is "F#" or "Db" or "B" or "Gb"),"number "+number+" in "+key+" gave "+chord);}
 }
}
