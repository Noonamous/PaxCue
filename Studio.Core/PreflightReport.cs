namespace Studio.Core;
public enum IssueSeverity { Error,Warning,Info }
public sealed record PreflightIssue(IssueSeverity Severity,string Area,string Detail,Guid? PresentationId=null,Guid? CueId=null,string? MediaPath=null){
 public string Label=>$"{Severity}  |  {Area}  |  {Detail}";
}
public static class PreflightReport{
 public static PreflightIssue[] Analyze(Workspace doc,IEnumerable<string> availableScreens,IEnumerable<string> installedFonts,DateTimeOffset now,Guid? playlistId=null){
  var issues=new List<PreflightIssue>();bool truncated=false;
  void add(IssueSeverity sev,string area,string detail,Guid? p=null,Guid? c=null,string? path=null){
   if(issues.Count>=2000){truncated=true;return;}issues.Add(new(sev,area,detail,p,c,path));
  }
  try{doc.Validate();}catch(Exception ex){add(IssueSeverity.Error,"Workspace",ex.Message);return issues.ToArray();}
  var screens=availableScreens.ToHashSet(StringComparer.OrdinalIgnoreCase);var fonts=installedFonts.ToHashSet(StringComparer.OrdinalIgnoreCase);
  var selected=playlistId.HasValue?doc.Playlists.FirstOrDefault(p=>p.Id==playlistId):null;
  if(playlistId.HasValue&&selected==null){add(IssueSeverity.Error,"Playlist","Selected playlist no longer exists.");return issues.ToArray();}
  var order=selected==null?Array.Empty<Occurrence>():Rundown.Expand(doc,selected);
  var occurrences=order.Select((o,i)=>(o,i)).GroupBy(x=>(x.o.Presentation,x.o.CueId)).ToDictionary(g=>g.Key,g=>g.Select(x=>x.i+1).ToArray());
  var knownAssets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var mediaCache=new Dictionary<string,(string Area,string Problem)?>(StringComparer.OrdinalIgnoreCase);
  var decks=(doc.MediaPlaylists??[]).ToDictionary(p=>p.Id);
  var profiles=(doc.MediaProfiles??[]).ToDictionary(p=>p.Path,StringComparer.OrdinalIgnoreCase);
  (string Area,string Problem)? mediaProblem(string path){
   if(mediaCache.TryGetValue(path,out var result))return result;
   try{
    var file=new FileInfo(path);if(!file.Exists)result=("Missing media","file unavailable");
    else if(file.Length<=0)result=("Media file","empty file");
    else if(MediaPlaylistRun.IsImage(path)){
     var d=RasterDimensions.Read(path);
     if(d==null)result=("Media file","unreadable or unsupported raster header");
     else if(d.Value.W>16384||d.Value.H>16384||(long)d.Value.W*d.Value.H>64_000_000)result=("Media file","raster exceeds safe preview dimensions");
    }
   }catch(IOException){result=("Media file","could not inspect local file");}catch(UnauthorizedAccessException){result=("Media file","access denied");}
   mediaCache.Add(path,result);return result;
  }
  void check(IEnumerable<Scene> scenes,IEnumerable<CueAction> actions,IEnumerable<string> standalone,string label,Guid? p=null,Guid? c=null){
   var sceneQueue=new Queue<Scene>(scenes);var actionQueue=new Queue<CueAction>(actions);var pathQueue=new Queue<string>(standalone);
   var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var families=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var checkedDecks=new HashSet<Guid>();int steps=0;
   while(sceneQueue.Count>0||actionQueue.Count>0||pathQueue.Count>0){
    if(++steps>20000){add(IssueSeverity.Warning,"Media dependencies",label+": dependency check limit reached; inspect manually.",p,c);break;}
    if(sceneQueue.TryDequeue(out var scene)){
     foreach(var e in scene.Elements){
      if(e.Type is ShapeType.Image or ShapeType.Video)pathQueue.Enqueue(e.Value);if(e.FillPath!=null)pathQueue.Enqueue(e.FillPath);
      if(e.Type==ShapeType.Text){families.Add(e.Font);foreach(var span in e.TextStyles??[])if(span.Style.Font is string family)families.Add(family);}
     }
    }else if(actionQueue.TryDequeue(out var action)){
     if(action.Scene!=null)sceneQueue.Enqueue(action.Scene);
     if(action.Kind==ActionKind.StartMediaPlaylist&&Guid.TryParse(action.Argument,out var id)&&checkedDecks.Add(id)&&decks.TryGetValue(id,out var deck))
      foreach(var item in deck.Items)pathQueue.Enqueue(item.Path);
    }else if(pathQueue.TryDequeue(out var path)&&paths.Add(path)){
     knownAssets.Add(path);if(mediaProblem(path) is var fault&&fault.HasValue)add(IssueSeverity.Error,fault.Value.Area,label+": "+fault.Value.Problem+" — "+path,p,c,path);
     if(profiles.TryGetValue(path,out var profile))foreach(var marker in profile.Markers??[])foreach(var a in marker.Actions)actionQueue.Enqueue(a);
    }
   }
   foreach(var name in families.Where(f=>!fonts.Contains(f)))add(IssueSeverity.Warning,"Font",label+": "+name+" not installed (including text run fonts).",p,c);
  }
  foreach(var p in doc.Library){
   foreach(var c in p.Cues){
    if(selected!=null&&!occurrences.ContainsKey((p.Id,c.Id)))continue;
    var label=p.Title+" / "+c.Name;
    if(selected!=null&&occurrences.TryGetValue((p.Id,c.Id),out var positions))label+=" (#"+string.Join(", #",positions.Take(8))+(positions.Length>8?$", +{positions.Length-8} more":"")+")";
    check([c.Visual],c.Actions,[],label,p.Id,c.Id);
   }
  }
  // Shared operator tools can be invoked independently of the rundown, so check
  // them in both scopes. Unused library cues and bin media are full-workspace only.
  foreach(var m in doc.Macros)check([],m.Actions,[],"Macro "+m.Name);
  foreach(var l in doc.StageTemplates??[])check([l.Layout],[],[],"Stage layout "+l.Name);
  foreach(var o in doc.Overlays??[])check([o.Visual],[],[],"Overlay "+o.Name);
  foreach(var timeline in (doc.Timelines??[]).Where(t=>selected==null||t.Playlist==selected.Id))
   check([],timeline.Events.SelectMany(e=>e.Actions),[],"Timeline "+timeline.Name);
  if(selected==null){
   foreach(var t in doc.Stickers??[])check([t.Artwork],[],[],"Sticker "+t.Name);
   foreach(var p in WorkspacePackage.AssetPaths(doc).Where(p=>!knownAssets.Contains(p)).ToArray())check([],[],[p],"Unattached workspace media");
  }
  foreach(var folder in doc.SearchFolders??[])if(folder.Enabled&&!Directory.Exists(folder.Path))add(IssueSeverity.Warning,"Media search path",folder.Name+": local folder unavailable.");
  foreach(var shortcut in doc.Shortcuts??[])if(ShortcutRules.Problem(doc,shortcut) is string problem)add(IssueSeverity.Warning,"Shortcut",shortcut.Gesture+": "+problem+"; disabled.");
  foreach(var t in (doc.Timelines??[]).Where(t=>selected==null||t.Playlist==selected.Id))try{TimelineCompiler.Compile(doc,t);}catch(Exception e){add(IssueSeverity.Error,"Timeline",t.Name+": "+e.Message);}
  foreach(var c in (doc.Calendar??[]).Where(c=>selected==null||c.Playlist==selected.Id)){var pl=doc.Playlists.FirstOrDefault(p=>p.Id==c.Playlist);if(pl==null||!Rundown.Expand(doc,pl).Any(c.Cue.Matches))add(IssueSeverity.Error,"Calendar",c.Name+": cue no longer resolves; repair before arming.");else if(c.When<now)add(IssueSeverity.Info,"Calendar",c.Name+": scheduled time has passed.");}
  foreach(var d in doc.Displays??[]){if(!d.Enabled)continue;if(d.Device!=""&&!screens.Contains(d.Device))add(IssueSeverity.Error,"Screen",d.Name+": assigned non-primary display unavailable.");else if(d.Device=="")add(IssueSeverity.Info,"Screen",d.Name+": windowed rehearsal output.");
   if(d.Look!=null&&!doc.Looks.Any(l=>l.Name==d.Look))add(IssueSeverity.Error,"Screen",d.Name+": fixed look missing.");if(d.StageLayout!=null&&!StageLayouts.Builtins.Contains(d.StageLayout)&&!(doc.StageTemplates??[]).Any(t=>t.Name==d.StageLayout))add(IssueSeverity.Error,"Screen",d.Name+": fixed stage layout missing.");
  }
  foreach(var group in (doc.Displays??[]).Where(d=>d.Enabled&&d.Device!="").GroupBy(d=>d.Device,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))add(IssueSeverity.Error,"Screen","Duplicate physical display assignment: "+group.Key);
  foreach(var p in selected==null?doc.Playlists:new[]{selected})if(Rundown.Expand(doc,p).Length==0)add(IssueSeverity.Warning,"Playlist",p.Name+": no playable cues.");
  foreach(var id in doc.Library.Where(p=>!string.IsNullOrWhiteSpace(p.Metadata?.Ccli)).GroupBy(p=>p.Metadata!.Ccli,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))add(IssueSeverity.Warning,"Song metadata","CCLI "+id.Key+": duplicate presentations may require disambiguation when importing service plans.");
  add(IssueSeverity.Info,"Rehearsal",selected==null?"All workspace assets checked; file/header presence is not proof of successful decode.":"Current rundown, cue actions/linked media and shared operator resources checked; unrelated library cues and bin media not checked.");
  add(IssueSeverity.Info,"Rehearsal","Test actual decoded media, audio, physical outputs, devices and venue network before live use.");
  if(truncated)issues.Add(new(IssueSeverity.Warning,"Preflight","2,000 issue display limit reached; report is incomplete. Narrow the show scope."));
  return issues.OrderBy(x=>x.Severity).ThenBy(x=>x.Area).ThenBy(x=>x.Detail).ToArray();
 }
}
