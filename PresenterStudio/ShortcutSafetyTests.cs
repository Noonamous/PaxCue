using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
public static class ShortcutSafetyTests{
 public static void Run(Action<bool,string> need){
  need(ShortcutRules.Canonical("Shift+Control+n")=="Ctrl+Shift+N"&&ShortcutRules.Canonical("f6")=="F6"&&ShortcutRules.Canonical("Ctrl+1")=="Ctrl+1","canonical modifier aliases and safe function keys");
  need(new[]{"F8","F9","F10","Ctrl+S","Ctrl+Shift+Z","Ctrl+C","Alt+F4","Win+R","Ctrl+Ctrl+A","A","Shift+N","Ctrl+","F25"}.All(s=>ShortcutRules.Canonical(s)==null),"reserved system/editing and ambiguous gestures rejected");
  var doc=Workspace.Demo();var playlist=doc.Playlists[0];var seq=Rundown.Expand(doc,playlist);var occurrence=seq[4];var target=new Shortcut("F6","take",5,PlaylistId:playlist.Id,Target:CuePointer.From(occurrence));
  var with=doc with{Shortcuts=[target]};with.Validate();need(ShortcutRules.Find(with,"F6")==target&&ShortcutRules.ResolveTake(target,playlist.Id,false,seq)==4,"exact repeated occurrence mapping");
  need(ShortcutRules.ResolveTake(target,Guid.NewGuid(),false,seq)==-1&&ShortcutRules.ResolveTake(target,playlist.Id,true,seq)==-1,"shortcut does not execute in another playlist or library browse");
  var legacy=doc with{Shortcuts=[new Shortcut("F7","take",1)]};legacy.Validate();need(ShortcutRules.Find(legacy,"F7")==null&&ShortcutRules.Problem(legacy,legacy.Shortcuts[0])!.Contains("index-only"),"unsafe old positional shortcut loads but is disabled");
  var duplicate=doc with{Shortcuts=[new("Ctrl+Shift+N","next"),new("Shift+Control+n","blackout")]};duplicate.Validate();need(ShortcutRules.Find(duplicate,"Ctrl+Shift+N")==null&&duplicate.Shortcuts.All(s=>ShortcutRules.Problem(duplicate,s)=="Conflicting gesture"),"semantic collisions fail closed");
  var macro=doc with{Shortcuts=[new("F3","macro",Macro:"Not found")]};need(ShortcutRules.Find(macro,"F3")==null&&PreflightReport.Analyze(macro,[],[],DateTimeOffset.Now).Any(i=>i.Area=="Shortcut"),"missing macro disabled in preflight");
  var moved=PlaylistDraft.Move(playlist,playlist.Entries[0].Id,playlist.Entries.Length);var movedDoc=DraftChange.RemapPointers(with,with with{Playlists=with.Playlists.Select(p=>p.Id==playlist.Id?moved:p).ToArray()});var movedSeq=Rundown.Expand(movedDoc,moved);var mapped=movedDoc.Shortcuts![0];var index=ShortcutRules.ResolveTake(mapped,playlist.Id,false,movedSeq);
  need(index>=0&&movedSeq[index].CueId==occurrence.CueId&&movedSeq[index].Group==occurrence.Group&&movedSeq[index].Entry==occurrence.Entry,"shortcut retargets exact occurrence after playlist entry move");
  var p=with.Library.Single(x=>x.Id==occurrence.Presentation);var arr=p.Arrangements[0];int last=Array.LastIndexOf(arr.GroupIds,occurrence.Group);var smaller=p with{Arrangements=p.Arrangements.Select(a=>a.Id==arr.Id?a with{GroupIds=a.GroupIds.Where((_,i)=>i!=last).ToArray()}:a).ToArray()};
  var changed=DraftChange.RemapPointers(with,with with{Library=with.Library.Select(x=>x.Id==p.Id?smaller:x).ToArray()});
  need(changed.Shortcuts![0].Target?.CueId==Guid.Empty&&ShortcutRules.Find(changed,"F6")==null,"removing a repeated group leaves bound shortcut disabled");
  need(MainWindow.InputFocus(new TextBox())==OperatorInputFocus.Editing&&MainWindow.InputFocus(new ComboBox())==OperatorInputFocus.Editing&&MainWindow.InputFocus(new ListBox())==OperatorInputFocus.Navigation&&MainWindow.InputFocus(new AccessibleCueCard())==OperatorInputFocus.Show,"WPF focus classification protects editing and list navigation");
  need(MainWindow.Gesture(Key.N,ModifierKeys.Control|ModifierKeys.Shift)=="Ctrl+Shift+N"&&MainWindow.Gesture(Key.D1,ModifierKeys.Control)=="Ctrl+1"&&MainWindow.Gesture(Key.F4,ModifierKeys.Alt)==null,"WPF physical key normalization");
 }
}