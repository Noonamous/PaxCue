using System.IO;
using Studio.Core;
namespace PresenterStudio;
public static class PersistenceSafetyTests{
 public static void Run(Action<bool,string> need){
  string folder=Path.Combine(Path.GetTempPath(),"PresenterSave-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  var path=Path.Combine(folder,"Source.presenter.json");var copy=Path.Combine(folder,"Separate.presenter.json");
  var big=Path.Combine(folder,"Large.presenter.json");var drafts=Path.Combine(folder,"Drafts");
  try{
   var doc=Workspace.Demo();var original=WorkspaceFiles.Save(path,doc,null);
   var changed=WorkspaceFiles.Save(path,doc with{Name="Another writer"},original.Hash);
   bool rejected(Action action){try{action();return false;}catch(WorkspaceConflictException){return true;}}
   need(rejected(()=>WorkspaceFiles.SaveAs(path,doc,original,false))&&WorkspaceFiles.Hash(path)==changed.Hash,"Save As cannot bypass an externally changed open file");
   need(rejected(()=>WorkspaceFiles.SaveAs(path,doc,null,true))&&WorkspaceFiles.Hash(path)==changed.Hash,"a recovery save cannot overwrite the original or an existing copy");
   var saved=WorkspaceFiles.SaveAs(copy,doc with{Name="Recovered"},null,true);
   need(WorkspaceFiles.Open(copy).Document.Name=="Recovered"&&WorkspaceFiles.Hash(copy)==saved.Hash&&WorkspaceFiles.Hash(path)==changed.Hash,"a new recovery filename keeps both documents");
   File.Delete(copy);
   need(rejected(()=>WorkspaceFiles.Save(copy,doc,saved.Hash))&&!File.Exists(copy)&&!Directory.EnumerateFiles(folder,"*.writing").Any(),"a removed destination is not silently recreated or left pending");
   if(OperatingSystem.IsWindows()){
    File.SetAttributes(path,FileAttributes.ReadOnly);bool blocked=false;
    try{WorkspaceFiles.Save(path,doc,changed.Hash);}catch(Exception ex) when(ex is UnauthorizedAccessException or IOException){blocked=true;}
    finally{File.SetAttributes(path,FileAttributes.Normal);}
    need(blocked&&WorkspaceFiles.Hash(path)==changed.Hash&&!Directory.EnumerateFiles(folder,"*.writing").Any(),"read-only save failure leaves original bytes and no temporary file");
   }
   // The largest library the model accepts, with twelve ordinary slides a song, has to
   // save, reopen and reach a recovery checkpoint. It used to stop at 20 MB.
   var library=Enumerable.Range(1,3000).Select(n=>{
    var cues=Enumerable.Range(1,12).Select(i=>new Cue(Guid.NewGuid(),"Slide "+i,Scene.Text($"invented river line {i}\nanother fictional phrase for item {n}"),[])).ToArray();
    return new Presentation(Guid.NewGuid(),"Library item "+n,cues,[new(Guid.NewGuid(),"Verse","#3972BD",cues.Select(c=>c.Id).ToArray())],[]);
   }).ToArray();
   var show=doc with{Library=library,Playlists=[new(Guid.NewGuid(),"Service",[])],Macros=[]};
   var large=WorkspaceFiles.Save(big,show,null);var reopened=WorkspaceFiles.Open(big);
   static string full(Workspace w)=>System.Text.Json.JsonSerializer.Serialize(w);
   need(large.Hash==reopened.Hash&&full(reopened.Document)==full(show),"a 3,000-item library saves and reopens with every setting unchanged");
   var held=new RecoveryStore(drafts);held.Checkpoint(show,new(Guid.NewGuid(),show.Playlists[0].Id));
   need(held.Latest()?.Workspace.Library.Length==3000,"a 3,000-item library reaches a readable recovery checkpoint");
   var tooLarge=show with{Name=new string('z',64_000_000)};bool refused=false;
   try{WorkspaceFiles.Save(big,tooLarge,large.Hash);}catch(InvalidDataException){refused=true;}
   need(refused&&WorkspaceFiles.Hash(big)==large.Hash&&!Directory.EnumerateFiles(folder,"*.writing").Any(),"oversized replacement cannot truncate a valid large show");
   // Settings that differ from their default, and null where the default is a value,
   // must survive the compact form.
   var rich=Workspace.Demo();var element=rich.Library[0].Cues[0].Visual.Elements[0] with{Color="#FFF",Size=63.5,Align="Left",Opacity=0,Bold=true,Font="Arial",Hidden=true,Rotation=-4,AnimationSeconds=2};
   rich=rich with{Library=[rich.Library[0] with{Cues=[rich.Library[0].Cues[0] with{Visual=new Scene("Set",[element]),Notes="note",TransitionSeconds=0},..rich.Library[0].Cues[1..]]},..rich.Library[1..]]};
   var compact=WorkspaceFiles.Encode(rich);var back=System.Text.Json.JsonSerializer.Deserialize<Workspace>(compact)!;
   need(full(back)==full(rich)&&compact.Length<full(rich).Length*.6,"compact writing keeps every changed setting for the ordinary reader");
  }finally{
   if(Directory.Exists(drafts))Directory.Delete(drafts,true);
   foreach(string target in new[]{path,copy,big})if(File.Exists(target))File.Delete(target);
   if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
  }
 }
}
