#if !MAC
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Xml.Linq;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 async Task<string> VerifyDocumentTransfers(){
  if(!verify||importOperation!=null||nativeExport!=null)throw new InvalidOperationException("Document rehearsal needs an idle verification window");
  var prior=doc;var chosen=playlist;var priorPerson=person;var prefs=sessionPrefs;
  var folder=Directory.CreateDirectory(Path.Combine(ContentHome,"Document checks")).FullName;
  string file(string name)=>Path.Combine(folder,name);
  var pixel=file("test.png");
  File.WriteAllBytes(pixel,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jA1sAAAAASUVORK5CYII="));
  var visible=new Element(Guid.NewGuid(),ShapeType.Text,"Public fixture",10,10,800,200);
  var sample=Workspace.Demo();var song=sample.Library[0];var cue=song.Cues[0];
  var changed=cue with{Notes="PRIVATE approved notes",Visual=new Scene("Stage test",[
   visible,visible with{Id=Guid.NewGuid(),Binding="Stage message",Value="PRIVATE field"},
   visible with{Id=Guid.NewGuid(),Hidden=true,Value="PRIVATE hidden"},
   visible with{Id=Guid.NewGuid(),Opacity=0,Value="PRIVATE transparent"},
   new(Guid.NewGuid(),ShapeType.Image,pixel,100,280,400,240,ScaleMode:"Stretch")])};
  changed=changed with{Visual=changed.Visual with{Background="#123456"}};
  var source=song with{Title="Projection rehearsal",Cues=[changed,..song.Cues.Skip(1)]};
  var redacted=file("Audience.pptx");var privateCopy=file("Presenter.pptx");
  static void prove(bool ok,string why){if(!ok)throw new InvalidOperationException("Document transfer failed • "+why);}
  static void inspect(string path,bool notes){
   using var zip=ZipFile.OpenRead(path);
   string text(string section)=>string.Join(" ",zip.Entries.Where(e=>e.FullName.StartsWith(section,StringComparison.Ordinal)&&e.FullName.EndsWith(".xml",StringComparison.Ordinal)).Select(e=>{
    using var stream=e.Open();return XDocument.Load(stream).Root!.Value;
   }));
   var slides=text("ppt/slides/");var speaker=text("ppt/notesSlides/");
   prove(slides.Contains("Public fixture")&&!slides.Contains("PRIVATE"),"stage, hidden or transparent samples escaped to audience text");
   prove(speaker.Contains("PRIVATE approved notes")==notes&&(notes||!zip.Entries.Any(e=>e.FullName.StartsWith("ppt/notes",StringComparison.Ordinal))),"unapproved speaker notes in the actual PowerPoint archive");
  }
  string[] imported()=>!Directory.Exists(ImportedMediaFolder)?[]:Directory.GetFiles(ImportedMediaFolder,"*",SearchOption.AllDirectories).Order().ToArray();
  string status="";
  void tell(string text,bool _)=>status=text;
  try{
   LoadWorkspace(sample,sample.Playlists[0].Id);
   var live=engine.State;
   prove(!ExportPathAllowed(file("Sunday.presenter.json"),".json")&&!ExportPathAllowed(file("Sunday.pptx"),".proBundle")&&
    !ExportPathAllowed(PreferenceFile("session.json"),".json")&&ExportPathAllowed(file("Festival.json"),".json"),
    "file type safeguards must protect workspace and preference paths");
   Presentation named(string title,string value){
    var line=new Cue(Guid.NewGuid(),"Verse",Scene.Text(value),[]);
    return new(Guid.NewGuid(),title,[line],[new(Guid.NewGuid(),"Verse","#598BD1",[line.Id])],[]);
   }
   var replacementTitle=sample.Library[1];
   var unique=named(replacementTitle.Title,"Approved replacement");
   var first=named("Same title","First text");var second=named("Same title","Second text");
   var match1=named(sample.Library[0].Title,"Unrelated entry one");var match2=named(sample.Library[0].Title,"Unrelated entry two");
   var batchSongs=new[]{unique,first,second,match1,match2};
   var plan=new NativePlan("Retain separate identities",batchSongs.Select(p=>new NativePlanItem(p.Title,Presentation:p.Id)).ToArray());
   using(var batch=new ImportRead(batchSongs.Select(p=>new ImportResult(p,[])).ToList(),[plan],[],[])){
    prove(batch.ReviewTitles(doc).SequenceEqual([unique.Title])&&batch.Separate.Length==2,"review must offer only the unique match");
    FinishImport([],batch,true,true);
    var planItems=doc.Playlists[^1].Entries.Select(e=>e.PresentationId);
    prove(doc.Library.Length==sample.Library.Length+4&&planItems.SequenceEqual([replacementTitle.Id,first.Id,second.Id,match1.Id,match2.Id])&&
     doc.Library[0]==sample.Library[0]&&doc.Library[1].Cues[0].Visual.Elements[0].Value=="Approved replacement"&&ReferenceEquals(live,engine.State),
     "one approved replacement must not merge duplicate source titles or collapse plan links");
    UndoDraft();prove(ReferenceEquals(doc,sample),"multi-file import must stay one undo step");
   }
   prove(ReviewPowerPoint(source)==null,"cancel chose a destination");
   var audience=ReviewPowerPoint(source,false)!;var speaker=ReviewPowerPoint(source,true)!;
   PptxExport.Write(audience,redacted);PptxExport.Write(speaker,privateCopy);inspect(redacted,false);inspect(privateCopy,true);
   prove(source.Cues[0].Notes==changed.Notes&&source.Cues[0].Visual.Elements.Length==5,"review modified the source");
   var pack=NativePlaylist.Bundle(sample,[source],notes:false);
   var native=file("Audience.proBundle");NativePlaylist.Write(pack,native);
   var roundtrip=NativeImport.FileRead(native).Single().Presentation;
   var text=roundtrip.Cues.SelectMany(c=>c.Visual.Elements).Select(e=>e.Value).ToArray();
   prove(text.Contains("Public fixture")&&!text.Any(t=>t.Contains("PRIVATE"))&&roundtrip.Cues.All(c=>c.Notes==""),"private fields in a native bundle");
   var collision=file("Busy.pptx");var pending=new ReviewedExport(collision);
   File.WriteAllText(collision,"Other operator");
   bool conflict=false;
   try{PptxExport.Write(speaker,pending);}catch(IOException){conflict=true;}
   prove(conflict&&File.ReadAllText(collision)=="Other operator","a file appeared after review");
   var current=new ReviewedExport(collision);
   File.AppendAllText(collision," revised");conflict=false;
   try{NativePlaylist.Write(pack,current);}catch(IOException){conflict=true;}
   prove(conflict&&File.ReadAllText(collision)=="Other operator revised","native export overwrote a newer copy");
   using(var stop=new CancellationTokenSource()){
    var destination=new ReviewedExport(collision);bool stopped=false;
    try{destination.Write(s=>{s.Write([1,2,3]);stop.Cancel();},stop.Token);}catch(OperationCanceledException){stopped=true;}
    prove(stopped&&File.ReadAllText(collision)=="Other operator revised"&&!Directory.EnumerateFiles(folder,"*.writing").Any(),"cancellation touched an existing file");
   }

   var before=imported();int applied=0;
   var runner=new OperatorAccount("Projection operator",OperatorRole.RunService,new string('0',32),new string('0',64));
   using(var writing=new CancellationTokenSource()){
    nativeExport=writing;
    try{person=runner;sessionPrefs=prefs with{People=[runner]};prove(writing.IsCancellationRequested,"role change did not stop a background write");}
    finally{nativeExport=null;}
   }
   await ReadDocuments([redacted],false,_=>applied++,tell);
   prove(applied==0&&imported().SequenceEqual(before)&&status==T("Importing requires Full view and permission to edit."),"run-only role reached extraction");
   person=priorPerson;sessionPrefs=prefs;
   await ReadDocuments([redacted,native],false,batch=>{
    applied++;
    if(batch.Songs.Count==2&&imported().Length>=before.Length+2&&
     batch.ForOptions(batch.Songs[0],false).Presentation.Cues[0].Visual.Background=="#00000000"&&
     batch.ForOptions(batch.Songs[1],false).Presentation.Cues[0].Visual.Background=="#FF123456")applied++;
    // Reject after inspecting the actual extracted media.
   },tell);
   prove(applied==2&&imported().SequenceEqual(before),"mixed batch must strip only PowerPoint backgrounds and discard both unaccepted images • "+status);
   var pendingImport=ReadDocuments([redacted,native],false,_=>applied++,tell);
   CancelDocumentTransfer();await pendingImport;
   prove(applied==2&&status==T("Import cancelled. Nothing changed.")&&imported().SequenceEqual(before),"cancelled import reached the draft");
   pendingImport=ReadDocuments([redacted],false,_=>applied++,tell);
   var replacement=sample with{Name="Separate rehearsal"};
   LoadWorkspace(replacement,chosen:replacement.Playlists[0].Id);await pendingImport;
   prove(applied==2&&status==T("The workspace or service changed. Import cancelled.")&&ReferenceEquals(doc,replacement)&&imported().SequenceEqual(before),"a pending import crossed into a different workspace");
   pendingImport=ReadDocuments([redacted],false,_=>applied++,tell);
   prove(!pendingImport.IsCompleted&&applied==2,"cached import must yield before offering a draft");
   person=runner;sessionPrefs=prefs with{People=[runner]};await pendingImport;
   prove(applied==2&&imported().SequenceEqual(before),$"role change during import, {applied} callbacks, {imported().Length-before.Length} staged files, {status}");
   person=priorPerson;sessionPrefs=prefs;
   await ReadDocuments([redacted],false,read=>FinishImport([redacted],read,true,false),tell);
   var asset=doc.Library[^1].Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image).Value;
   prove(File.Exists(asset)&&File.ReadAllBytes(asset).SequenceEqual(File.ReadAllBytes(pixel))&&imported().Length==before.Length+1&&
    doc.Library.Length==sample.Library.Length+1&&ReferenceEquals(live,engine.State),"accepted media or live output changed • "+status);
   UndoDraft();prove(ReferenceEquals(doc,replacement)&&ReferenceEquals(live,engine.State),"library import must undo in one step");
   RedoDraft();prove(File.Exists(asset)&&doc.Library[^1].Cues[0].Visual.Elements.Any(e=>e.Value==asset),"redo lost the extracted image");
   return "PPTX and native audience privacy, opt-in speaker notes, atomic replacement, same-title identity, role and workspace changes, cancelled staging, committed images and import undo/redo verified";
  }finally{
   person=priorPerson;sessionPrefs=prefs;LoadWorkspace(prior,chosen);
  }
 }
}
#endif
