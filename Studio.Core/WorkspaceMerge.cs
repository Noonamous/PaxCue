namespace Studio.Core;
public sealed record MergeResult(Workspace Workspace,int Presentations,int Playlists,int Collections,int RemovedActions,int StaticBindings);
public static class WorkspaceMerge{
 // Import independent library copies rather than overwriting IDs or silently
 // reusing another workspace's automation, devices, stage presets or outputs.
 public static MergeResult Libraries(Workspace target,Workspace source,bool playlists=true,bool collections=true){
  target.Validate();source.Validate();int removed=0,staticBindings=0;
  var usedTitles=target.Library.Select(p=>p.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);
  string name(string original,HashSet<string> used){if(used.Add(original))return original;for(int n=1;;n++){var candidate=original+" (imported"+(n==1?"":(" "+n))+")";if(used.Add(candidate))return candidate;}}
  Scene sanitize(Scene s)=>s with{Elements=s.Elements.Select(e=>{
   if(e.Binding!="Named timer")return e;staticBindings++;return e with{Binding="None",TimerId=null};
  }).ToArray()};
  CueAction[] actions(CueAction[] list){
   var result=new List<CueAction>();foreach(var action in list){
    if(action.Kind is ActionKind.SetPlane or ActionKind.ClearPlanes or ActionKind.StartTimer or ActionKind.StopTimer or ActionKind.SetStageMessage or ActionKind.StopAllTimers||action.Kind==ActionKind.AdjustTimer&&string.IsNullOrEmpty(action.Argument)){result.Add(action.Scene!=null?action with{Scene=sanitize(action.Scene)}:action);continue;}
    removed++;
   }return result.ToArray();
  }
  var map=new Dictionary<Guid,Presentation>();var arrangements=new Dictionary<(Guid,Guid),Guid>();
  foreach(var p in source.Library){
   var copy=DraftChange.Duplicate(p,name(p.Title,usedTitles));
   copy=copy with{Cues=copy.Cues.Select(c=>c with{Visual=sanitize(c.Visual),Actions=actions(c.Actions)}).ToArray()};
   map.Add(p.Id,copy);for(int i=0;i<p.Arrangements.Length;i++)arrangements[(p.Id,p.Arrangements[i].Id)]=copy.Arrangements[i].Id;
  }
  var newPlaylists=new List<Playlist>();
  if(playlists){var names=target.Playlists.Select(p=>p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);foreach(var p in source.Playlists){
   var sections=(p.Sections??[]).ToDictionary(x=>x.Id,x=>x with{Id=Guid.NewGuid()});
   var from=Rundown.ResolveEntries(source,p);var entries=from.Select(e=>new Entry(Guid.NewGuid(),map[e.PresentationId].Id,e.ArrangementId is Guid a?arrangements[(e.PresentationId,a)]:null,e.Section is Guid s?sections[s].Id:null,e.PlannedSeconds,e.Note)).ToArray();
   newPlaylists.Add(new(Guid.NewGuid(),name(p.Name,names),entries,Template:p.Template,Sections:p.Sections?.Select(x=>sections[x.Id]).ToArray(),StartsAt:p.StartsAt,Folder:p.Folder,Placeholders:ServicePlanner.CopySlots(p.Placeholders,id=>sections.TryGetValue(id,out var s)?s.Id:Array.FindIndex(from,e=>e.Id==id) is >=0 and var i?entries[i].Id:null)));
  }}
  var newCollections=new List<LibraryCollection>();
  if(collections){var names=(target.LibraryCollections??[]).Select(c=>c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);foreach(var c in source.LibraryCollections??[])newCollections.Add(new(Guid.NewGuid(),name(c.Name,names),c.Presentations.Select(p=>map[p].Id).ToArray()));}
  var merged=target with{Library=[..target.Library,..map.Values],Playlists=[..target.Playlists,..newPlaylists],LibraryCollections=[..(target.LibraryCollections??[]),..newCollections],MediaPaths=(target.MediaPaths??[]).Concat(source.MediaPaths??[]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()};
  merged.Validate();return new(merged,map.Count,newPlaylists.Count,newCollections.Count,removed,staticBindings);
 }
}
