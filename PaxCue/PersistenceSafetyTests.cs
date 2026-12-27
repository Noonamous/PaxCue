using System.IO;
using Studio.Core;
namespace PresenterStudio;
public static class PersistenceSafetyTests{
 public static void Run(Action<bool,string> need){
  string folder=Path.Combine(Path.GetTempPath(),"PresenterSave-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  var path=Path.Combine(folder,"Source.presenter.json");var copy=Path.Combine(folder,"Separate.presenter.json");
  var big=Path.Combine(folder,"Large.presenter.json");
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
   // 1,000 long synthetic slide bodies fit under the workspace limit when
   // compact. The old indented writer produced more than 20 MB and failed.
   string words=new('x',18_600);
   var slides=Enumerable.Range(0,1000).Select(i=>new Cue(Guid.NewGuid(),"Item "+i,Scene.Text(words),[])).ToArray();
   var show=doc with{Library=[new Presentation(Guid.NewGuid(),"Large fixture",slides,[],[])],Playlists=[new(Guid.NewGuid(),"Service",[])],Macros=[]};
   var large=WorkspaceFiles.Save(big,show,null);var reopened=WorkspaceFiles.Open(big);
   need(new FileInfo(big).Length is >19_000_000 and <=20_000_000&&large.Hash==reopened.Hash&&reopened.Document.Library.Single().Cues[^1].Visual.Elements.Single().Value==words,"a compact near-limit show remains readable and complete after save");
   var tooLarge=show with{Name=new string('z',1_000_000)};bool refused=false;
   try{WorkspaceFiles.Save(big,tooLarge,large.Hash);}catch(InvalidDataException){refused=true;}
   need(refused&&WorkspaceFiles.Hash(big)==large.Hash&&!Directory.EnumerateFiles(folder,"*.writing").Any(),"oversized replacement cannot truncate a valid near-limit show");
  }finally{
   foreach(string target in new[]{path,copy,big})if(File.Exists(target))File.Delete(target);
   if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
  }
 }
}
