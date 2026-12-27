using System.IO;
using Studio.Core;
namespace PresenterStudio;
public static class RecoverySafetyTests{
 public static void Run(Action<bool,string> need){
  var root=Path.Combine(Path.GetTempPath(),"PresenterRecoveryV2-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  var store=new RecoveryStore(root,2);var doc=Workspace.Demo();var second=new Playlist(Guid.NewGuid(),"Other playlist",[]);
  doc=doc with{Playlists=[..doc.Playlists,second]};var source=Path.Combine(root,"Never touched.presenter.json");var saved=WorkspaceFiles.Save(source,doc,null);var session=Guid.NewGuid();var context=new RecoveryContext(session,second.Id,source,saved.Hash);
  var first=store.Checkpoint(doc,context);var newest=store.Checkpoint(doc with{Name="Unsaved draft"},context);var catalog=store.Catalog();
  var item=catalog.Entries.Single(e=>e.Path==newest);var loaded=store.Open(item);
  need(loaded.Workspace.Name=="Unsaved draft"&&item.SourcePath==source&&item.BaseHash==saved.Hash&&item.Playlist==second.Id&&item.Session==session&&WorkspaceFiles.Hash(source)==saved.Hash,"recovery restores playlist and source metadata without touching saved file");
  var raw=File.ReadAllBytes(newest);File.AppendAllText(newest," ");bool rejection=false;try{store.Open(item);}catch(InvalidDataException){rejection=true;}need(rejection,"review-bound recovery rejects changed bytes");
  File.WriteAllBytes(newest,raw);var text=File.ReadAllText(newest);var at=text.LastIndexOf("\"Hash\":\"",StringComparison.Ordinal)+8;char alt=text[at]=='A'?'B':'A';text=text[..at]+alt+text[(at+1)..];File.WriteAllText(newest,text);
  need(store.Catalog().Skipped==1&&store.Latest()?.Path==first&&File.Exists(newest),"damaged checksum falls back and preserves bad generation");
  var legacy=Path.Combine(root,"20000101-010101-0000000-"+Guid.NewGuid()+".recovery.json");doc.Write(legacy);
  var orphan=Path.Combine(root,"unrelated.recovery.json");File.WriteAllText(orphan,"unrelated data");
  var pending=Path.Combine(root,"pending.recovery2.json.writing");File.WriteAllText(pending,"unfinished");
  var other=store.Checkpoint(doc with{Name="Other session"},new RecoveryContext(Guid.NewGuid(),doc.Playlists[0].Id));
  var current=store.Checkpoint(doc with{Name="New snapshot"},context);
  var fallback=store.Catalog();
  need(File.Exists(first)&&fallback.Entries.Count(x=>x.Session==session)==2&&store.Open(fallback.Entries.Single(x=>x.Path==first)).Workspace.Name==doc.Name,"a damaged checkpoint and an unrelated session cannot displace the last readable same-session fallback");
  var latest=store.Checkpoint(doc with{Name="Newest snapshot"},context);
  need(File.Exists(current)&&File.Exists(latest)&&File.Exists(newest)&&File.Exists(legacy)&&File.Exists(other)&&File.ReadAllText(orphan)=="unrelated data"&&File.Exists(pending),"retention protects corrupt, legacy, another show and non-checkpoint files");
  need(!File.Exists(first),"per-session rolling retention removes only older valid generated snapshot");
  var old=store.Catalog().Entries.Single(e=>e.Path==legacy);need(old.Legacy&&store.Open(old).Descriptor.Playlist==doc.Playlists[0].Id,"legacy recovery remains openable");
  var fake=item with{Path=source};rejection=false;try{store.Open(fake);}catch(InvalidDataException){rejection=true;}need(rejection&&WorkspaceFiles.Hash(source)==saved.Hash,"recovery cannot read arbitrary saved file as generation");
  var oversized=Path.Combine(root,"20990101-010101-0000000-"+Guid.NewGuid()+"-"+Guid.NewGuid()+".recovery2.json");using(var stream=File.Create(oversized))stream.SetLength(28_000_001);
  need(store.Catalog().Skipped==2&&File.Exists(oversized)&&store.Latest()?.Path==latest,"oversized generation rejected before allocation");
  bool badContext=false;try{store.Checkpoint(doc,new(Guid.NewGuid(),Guid.NewGuid()));}catch(InvalidDataException){badContext=true;}need(badContext,"invalid recovery playlist rejected");
  foreach(var p in Directory.EnumerateFiles(root)){File.Delete(p);}Directory.Delete(root);
 }
}