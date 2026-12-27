using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Studio.Core;
namespace PresenterStudio;
public static class PackageSafetyTests{
 sealed class Progress(Action<WorkspacePackage.PackageProgress> action):IProgress<WorkspacePackage.PackageProgress>{public void Report(WorkspacePackage.PackageProgress value)=>action(value);}
 public static void Run(Action<bool,string> need){
  string root=Path.Combine(VerificationFiles.Folder,"Package-safety-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try{
  string a=Path.Combine(root,"A.wav"),b=Path.Combine(root,"B.wav"),clone=Path.Combine(root,"Clone.wav"),plain=Path.Combine(root,"Plain.wav");
  File.WriteAllBytes(a,[1,2,3,4,5,6,7]);File.WriteAllBytes(b,[9,8,7,6,5]);File.Copy(a,clone);File.Copy(a,plain);
  var device=new DeviceCommand(Guid.NewGuid(),"Fixture command",DeviceProtocol.RossTalkTcp,"127.0.0.1",19999,"CUT");
  var act=new CueAction(ActionKind.SendDevice,Argument:device.Id.ToString());var ws=Workspace.Demo();
  ws=ws with{MediaPaths=[a,b,clone,plain],DeviceCommands=[device],Displays=[new(Guid.NewGuid(),"Logical display",false,"SYNTHETIC-MONITOR")],
   Library=ws.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Actions=[act]}:c).ToArray()}:p).ToArray(),
   Macros=[new("Fixture command macro",[act])],MediaProfiles=[new(a,Markers:[new(Guid.NewGuid(),0,[act],"Fixture marker")])]};
  var before=ws;
  string good=Path.Combine(root,"good.presenter.zip"),hardware=Path.Combine(root,"hardware.presenter.zip"),dest=Path.Combine(root,"destination");Directory.CreateDirectory(dest);string sentinel=Path.Combine(dest,"existing.txt");File.WriteAllText(sentinel,"untouched");
  WorkspacePackage.Export(ws,good);WorkspacePackage.Export(ws,hardware,true);
  var summary=WorkspacePackage.Inspect(good);var h=WorkspacePackage.Inspect(hardware);
  need(summary.Assets==2&&summary.MediaBytes==12&&summary.DeviceCommands==0&&summary.AssignedScreens==0&&h.DeviceCommands==1&&h.AssignedScreens==1,"portable summary deduplicates content and omits hardware by default");
  var imported=WorkspacePackage.ImportWithReceipt(good,dest,summary.ManifestHash);
  need(imported.Document.Macros.Single().Actions.Length==0&&(imported.Document.DeviceCommands??[]).Length==0&&imported.Document.Library[0].Cues[0].Actions.Length==0&&imported.Document.MediaProfiles![0].Markers![0].Actions.Length==0,"portable filtering removes device actions across all cue contexts");
  need(imported.Document.Displays is [{Device:"",Name:"Logical display"}]&&ws==before&&ws.DeviceCommands is {Length:1},"logical screen preserved and original untouched");
  var returned=imported.Document.MediaPaths??throw new InvalidDataException("Missing imported media.");
  need(returned[2]==returned[3]&&File.ReadAllBytes(returned[0]).SequenceEqual(File.ReadAllBytes(a))&&File.Exists(Path.Combine(imported.Directory,"workspace.presenter.json")),"atomic imported copy relinks ordinary duplicate media");
  need(returned[0]!=returned[2]&&imported.Document.MediaProfiles!.Single().Path==returned[0]&&File.ReadAllBytes(returned[2]).SequenceEqual(File.ReadAllBytes(a)),"an unprofiled duplicate does not inherit the profiled asset's markers");
  var dual=ws with{
   MediaPaths=[a,clone],
   MediaProfiles=[new(a,Volume:.25,Markers:[new(Guid.NewGuid(),1,[new(ActionKind.StopTimer)],"Stop")]),new(clone,InSeconds:2,Volume:.75,Loop:false)],
   MediaPlaylists=[new(Guid.NewGuid(),"Two uses",true,false,[new(Guid.NewGuid(),clone),new(Guid.NewGuid(),a),new(Guid.NewGuid(),clone)])]
  };
  var two=Path.Combine(root,"independent-profiles.presenter.zip");WorkspacePackage.Export(dual,two);
  var mediaReview=WorkspacePackage.Inspect(two);
  var pair=WorkspacePackage.ImportWithReceipt(two,dest,mediaReview.ManifestHash);
  var reopened=WorkspaceFiles.Open(Path.Combine(pair.Directory,"workspace.presenter.json")).Document;
  var deckPaths=reopened.MediaPlaylists!.Single().Items.Select(i=>i.Path).ToArray();
  var settings=reopened.MediaProfiles!.ToDictionary(p=>p.Path,StringComparer.OrdinalIgnoreCase);
  need(mediaReview.Assets==1&&mediaReview.MediaBytes==7&&settings.Count==2&&deckPaths[0]==deckPaths[2]&&deckPaths[0]!=deckPaths[1]&&deckPaths.All(p=>File.ReadAllBytes(p).SequenceEqual(File.ReadAllBytes(a))),"one packed blob imports as independent profiled files and preserves repeated deck references");
  need(settings[deckPaths[0]] is {Volume:.75,InSeconds:2,Loop:false}&&settings[deckPaths[1]] is {Volume:.25,Markers:[{Actions:[{Kind:ActionKind.StopTimer}]}]},"distinct trims, playback settings and marker actions survive save and reopen");
  var repeated=CuePointer.From(Rundown.Expand(ws,ws.Playlists[0])[4]);
  var track=new ShowTimeline(Guid.NewGuid(),"Device-safe service",ws.Playlists[0].Id,12,false,[
   new(Guid.NewGuid(),0,null,[act],"Hardware only"),
   new(Guid.NewGuid(),2,repeated,[act],"Take repeated occurrence"),
   new(Guid.NewGuid(),4,null,[new(ActionKind.StopTimer),act,new(ActionKind.SetStageMessage,Argument:"Fixture")],"Mixed actions")
  ]);
  var timed=ws with{Timelines=[track]};
  var timedFile=Path.Combine(root,"timed.presenter.zip");WorkspacePackage.Export(timed,timedFile);
  var filtered=WorkspacePackage.Import(timedFile,dest);var remaining=filtered.Timelines!.Single();
  var compiled=TimelineCompiler.Compile(filtered,remaining);
  need(remaining.Events.Select(e=>e.Id).SequenceEqual(track.Events.Skip(1).Select(e=>e.Id))&&compiled.Events is [{At:2,TakeIndex:4,Actions:[]},{At:4,TakeIndex:null,Actions:[{Kind:ActionKind.StopTimer},{Kind:ActionKind.SetStageMessage}]}],"portable timeline drops device-only no-ops but preserves the repeated take, event identities, action order and exact time");
  WorkspacePackage.Export(timed,timedFile,includeHardware:true);
  var retained=WorkspacePackage.Import(timedFile,dest);
  need(TimelineCompiler.Compile(retained,retained.Timelines!.Single()).Events is [{Actions:[{Kind:ActionKind.SendDevice}]},{TakeIndex:4,Actions:[{Kind:ActionKind.SendDevice}]},{Actions:[_,{Kind:ActionKind.SendDevice},_]}],"explicit same-venue export preserves device-only and mixed events without executing them");
  var hw=WorkspacePackage.Import(hardware,dest,h.ManifestHash);need(hw.DeviceCommands!.Single()==device&&hw.Displays!.Single().Device=="SYNTHETIC-MONITOR"&&hw.Library[0].Cues[0].Actions.Single()==act,"same-venue explicit hardware option retains presets without activating");
  var baseline=Directory.GetFileSystemEntries(dest).Order().ToArray();
  bool reject(Action test){try{test();return false;}catch(InvalidDataException){return true;}catch(JsonException){return true;}}
  bool untouched()=>Directory.GetFileSystemEntries(dest).Order().SequenceEqual(baseline)&&File.ReadAllText(sentinel)=="untouched";
  List<(string Name,byte[] Data)> entries=[];
  using(var zip=ZipFile.OpenRead(good))foreach(var e in zip.Entries){using var s=e.Open();using var m=new MemoryStream();s.CopyTo(m);entries.Add((e.FullName,m.ToArray()));}
  var manifest=JsonSerializer.Deserialize<WorkspacePackage.Manifest>(entries.Single(e=>e.Name=="workspace.json").Data)!;
  string altered(string name,IEnumerable<(string Name,byte[] Data)> items){
   var path=Path.Combine(root,name+".presenter.zip");using(var zip=ZipFile.Open(path,ZipArchiveMode.Create))foreach(var e in items){using var output=zip.CreateEntry(e.Name).Open();output.Write(e.Data);}return path;
  }
  var noProfile=manifest with{Workspace=manifest.Workspace with{MediaProfiles=null}};
  var noProfileFile=altered("orphan-alias",entries.Select(e=>e.Name=="workspace.json"?(e.Name,JsonSerializer.SerializeToUtf8Bytes(noProfile)):e));
  need(reject(()=>WorkspacePackage.Import(noProfileFile,dest))&&untouched(),"a profile alias without an owning profile cannot create extra local files");
  var linkedFolder=Path.Combine(root,"Private source");
  Directory.CreateDirectory(linkedFolder);
  var first=Path.Combine(linkedFolder,"01.wav");var second=Path.Combine(linkedFolder,"02.wav");
  File.WriteAllBytes(first,[3,8,1]);File.WriteAllBytes(second,[6,5,4]);File.WriteAllText(Path.Combine(linkedFolder,"notes.txt"),"Do not include");
  var linkedDeck=new MediaPlaylist(Guid.NewGuid(),"Walk in",true,true,[],Shuffle:true,Crossfade:1,Folder:linkedFolder);
  var oldPack=manifest with{Workspace=manifest.Workspace with{MediaPlaylists=[linkedDeck]}};
  string unsafeFolder=altered("legacy-folder",entries.Select(e=>e.Name=="workspace.json"?(e.Name,JsonSerializer.SerializeToUtf8Bytes(oldPack)):e));
  need(reject(()=>WorkspacePackage.Import(unsafeFolder,dest))&&untouched(),"a foreign folder cannot become a local playback source during portable import");
  var local=new Element(Guid.NewGuid(),ShapeType.Text,"Original field",0,0,800,250,Binding:"Text file",Source:Path.Combine(linkedFolder,"notes.txt"));
  var feed=local with{Id=Guid.NewGuid(),Binding="RSS feed",Source="https://example.invalid/fixture-feed"};
  var label=new StageTemplate("Local feeds",new Scene("Stage",[local,feed]));
  var linked=Workspace.Demo() with{MediaPlaylists=[linkedDeck],StageTemplates=[label],Macros=[new("Go",[new(ActionKind.StartMediaPlaylist,Argument:linkedDeck.Id.ToString())])]};
  var portable=Path.Combine(root,"reviewed.presenter.zip");
  need(reject(()=>WorkspacePackage.Export(linked,portable))&&!File.Exists(portable),"non-interactive packaging never silently captures folder files");
  var plan=WorkspacePackage.PrepareExport(linked);
  need(plan.Folders==1&&plan.Files.Select(f=>f.Path).SequenceEqual(new[]{first,second})&&plan.Disconnected==2&&plan.MediaBytes==6,"review lists exact playable files in order and warns about disconnected text and feed bindings");
  File.WriteAllBytes(Path.Combine(linkedFolder,"unreviewed.wav"),[9,1,1,1,1,1]);
  WorkspacePackage.ExportReviewed(plan,portable);
  var snapshot=WorkspacePackage.Import(portable,root);var deck=snapshot.MediaPlaylists!.Single();
  need(deck.Id==linkedDeck.Id&&deck.Folder==null&&deck.Repeat&&deck.Shuffle&&deck.Crossfade==1&&deck.Items.Length==2&&deck.Items.Select(i=>File.ReadAllBytes(i.Path)[0]).SequenceEqual(new byte[]{3,6})&&snapshot.Macros.Single().Actions.Single().Argument==deck.Id.ToString(),"folder snapshot keeps deck identity, trigger, options and playback order and never includes later files");
  using(var packed=ZipFile.OpenRead(portable)){
   using var reader=new StreamReader(packed.GetEntry("workspace.json")!.Open());string content=reader.ReadToEnd();
   need(!content.Contains("Private source")&&!content.Contains("fixture-feed")&&snapshot.StageTemplates!.Single().Layout.Elements.All(e=>e.Binding=="None"&&e.Source==null&&e.Hidden)&&linked.MediaPlaylists![0].Folder==linkedFolder&&linked.StageTemplates![0].Layout.Elements[0].Source==local.Source,"portable copy omits machine-local paths and feed URLs and keeps original bindings");
  }
  var legacy=manifest with{Workspace=manifest.Workspace with{StageTemplates=[label]}};
  string linkedArchive=altered("legacy-links",entries.Select(e=>e.Name=="workspace.json"?(e.Name,JsonSerializer.SerializeToUtf8Bytes(legacy)):e));
  var oldReview=WorkspacePackage.Inspect(linkedArchive);
  need(oldReview.Disconnected==2&&WorkspacePackage.Import(linkedArchive,root,oldReview.ManifestHash).StageTemplates!.Single().Layout.Elements.All(e=>e.Source==null&&e.Hidden),"legacy portable text and feed sources are counted in review and disabled before adoption");
  var exported=File.ReadAllBytes(portable);
  bool changedAfterReview=false;File.WriteAllBytes(first,[2,9,8]);
  try{WorkspacePackage.ExportReviewed(plan,portable);}catch(IOException){changedAfterReview=true;}
  need(changedAfterReview&&File.ReadAllBytes(portable).SequenceEqual(exported)&&!Directory.EnumerateFiles(root,"*.writing").Any(),"same-size change after export review protects the prior destination");
  need(reject(()=>WorkspacePackage.ExportReviewed(plan,second))&&File.ReadAllBytes(second).SequenceEqual(new byte[]{6,5,4}),"a media source cannot become the portable archive");
  string corrupt=altered("corrupt",entries.Select(e=>e.Name==manifest.Assets.Last().File?(e.Name,e.Data.Select(b=>(byte)(b^1)).ToArray()):e));
  need(reject(()=>WorkspacePackage.Import(corrupt,dest,summary.ManifestHash))&&untouched(),"same-length corrupt asset rolls back staged import after earlier asset");
  var traversal=altered("traversal",entries.Append(("../escaped.txt",new byte[]{42})));
  need(reject(()=>WorkspacePackage.Import(traversal,dest))&&untouched()&&!File.Exists(Path.Combine(root,"escaped.txt")),"unexpected traversal entry rejected before extraction");
  var duplicate=altered("duplicate",entries.Append(("WORKSPACE.JSON",entries.Single(e=>e.Name=="workspace.json").Data)));
  need(reject(()=>WorkspacePackage.Import(duplicate,dest))&&untouched(),"case-colliding duplicate manifest rejected");
  var orphanAssetBytes=new byte[]{64,32};var orphanHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(orphanAssetBytes));var orphanName="media/"+orphanHash.ToLowerInvariant()+".wav";
  var orphanManifest=manifest with{Assets=[..manifest.Assets,new WorkspacePackage.Asset(orphanName,orphanHash,orphanAssetBytes.Length)]};
  var orphan=altered("orphan",entries.Select(e=>e.Name=="workspace.json"?(e.Name,JsonSerializer.SerializeToUtf8Bytes(orphanManifest)):e).Append((orphanName,orphanAssetBytes)));
  need(reject(()=>WorkspacePackage.Import(orphan,dest))&&untouched(),"declared but unreferenced asset rejected");
  var newManifest=manifest with{Workspace=manifest.Workspace with{Name="Changed rehearsal"}};
  var changed=altered("changed",entries.Select(e=>e.Name=="workspace.json"?(e.Name,JsonSerializer.SerializeToUtf8Bytes(newManifest)):e));
  need(reject(()=>WorkspacePackage.Import(changed,dest,summary.ManifestHash))&&untouched(),"manifest change after operator review rejected");
  var missing=altered("missing",entries.Where(e=>e.Name!=manifest.Assets[0].File));
  need(reject(()=>WorkspacePackage.Import(missing,dest))&&untouched(),"missing asset rejected before commit");
  var prop=System.Text.Encoding.UTF8.GetString(entries.Single(e=>e.Name=="workspace.json").Data);var duplicateJson=altered("duplicate-json",entries.Select(e=>e.Name=="workspace.json"?(e.Name,System.Text.Encoding.UTF8.GetBytes("{\"Version\":1,"+prop[1..])):e));
  need(reject(()=>WorkspacePackage.Import(duplicateJson,dest))&&untouched(),"duplicate JSON property rejected");
  using(var cancel=new System.Threading.CancellationTokenSource()){
   bool cancelled=false;try{WorkspacePackage.Import(good,dest,summary.ManifestHash,cancel.Token,new Progress(p=>cancel.Cancel()));}catch(OperationCanceledException){cancelled=true;}
   need(cancelled&&untouched(),"cancelled mid-import removes only its staged files");
  }
  string existing=Path.Combine(root,"existing.presenter.zip");File.Copy(good,existing);var oldBytes=File.ReadAllBytes(existing);
  using(var cancel=new System.Threading.CancellationTokenSource()){
   bool cancelled=false;try{WorkspacePackage.Export(ws,existing,false,cancel.Token,new Progress(p=>{if(p.Phase=="Bundling media")cancel.Cancel();}));}catch(OperationCanceledException){cancelled=true;}
   need(cancelled&&File.ReadAllBytes(existing).SequenceEqual(oldBytes)&&!Directory.EnumerateFiles(root,"*.writing").Any(),"cancelled export keeps prior portable file and removes pending archive");
  }
  }finally{
   var full=Path.GetFullPath(root);
   if(Path.GetDirectoryName(full)==Path.TrimEndingDirectorySeparator(VerificationFiles.Folder)&&Path.GetFileName(full).StartsWith("Package-safety-",StringComparison.Ordinal)&&Directory.Exists(full))Directory.Delete(full,true);
  }
 }
}
