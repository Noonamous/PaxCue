namespace Studio.Core;
public enum NativeLinkKind{Stage,Look,Macro,Timer,ClearGroup,Prop,Message,Audio,PlayOnce,Device}
/// <summary>Something an imported slide does that depends on this workspace, such as "use the stage layout called Band". It is matched by name when the import is added.</summary>
public sealed record NativeLink(Guid Cue,NativeLinkKind Kind,string Name,ActionKind Action=ActionKind.SetStage,int Seconds=0,NamedTimer? Timer=null,string? Path=null,bool Repeat=false,MediaProfile? Clip=null,string? Screen=null,string? Payload=null,bool Effect=false,string[]? Fields=null,int At=int.MaxValue);
/// <summary>A presentation's own timeline. A step shows a slide, runs actions, or both.</summary>
public sealed record NativeTimeStep(Guid Id,double At,Guid? Cue,CueAction[] Actions,string Label);
public sealed record NativeTimeline(double Duration,bool Loop,NativeTimeStep[] Steps);
public sealed record NativePlanItem(string Title,string? SectionColor=null,Guid? Presentation=null,Guid? Arrangement=null,string? ArrangementName=null,bool Placeholder=false,string Note="");
public sealed record NativePlan(string Name,NativePlanItem[] Items,string Folder="",bool ChartSet=false);
public sealed record NativePackage(ImportResult[] Songs,NativePlan[] Plans,string[] Warnings);
public static class NativeLinks{
 static bool Same(string a,string b)=>a.Trim().Equals(b.Trim(),StringComparison.OrdinalIgnoreCase);
 static T? One<T>(IEnumerable<T> all) where T:class{var two=all.Take(2).ToArray();return two.Length==1?two[0]:null;}
 /// <summary>Connects imported slide actions to what this workspace already has. A name that is missing or used twice is reported and left off, never guessed.</summary>
 public static (Workspace Workspace,Presentation Song) Attach(Workspace d,ImportResult import,ISet<string> notes)=>AttachAll(d,import,notes) is var r?(r.Workspace,r.Song):default;
 /// <summary>The same, with the presentation's timeline connected and ready for <see cref="AddTimeline"/>.</summary>
 public static (Workspace Workspace,Presentation Song,NativeTimeline? Timeline) AttachAll(Workspace d,ImportResult import,ISet<string> notes){
  var add=new Dictionary<Guid,List<(int At,CueAction Step)>>();var fresh=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  // Playback settings belong to the file. The church's own settings, or the first slide that used it, win.
  void clip(MediaProfile p){
   if((d.MediaProfiles??[]).FirstOrDefault(x=>x.Path.Equals(p.Path,StringComparison.OrdinalIgnoreCase)) is not MediaProfile had){d=WithMedia(d,p.Path) with{MediaProfiles=[..d.MediaProfiles??[],p]};fresh.Add(p.Path);return;}
   if(had with{Markers=null}!=p with{Markers=null}||(had.Markers??[]).Length!=(p.Markers??[]).Length)notes.Add($"{Path.GetFileName(p.Path)} already has other playback settings here, so those were kept.");
  }
  foreach(var link in import.Links??[]){
   CueAction[]? actions=null;string what="";
   switch(link.Kind){
    case NativeLinkKind.Stage:what="stage layout";if((One((d.StageTemplates??[]).Where(t=>Same(t.Name,link.Name)))?.Name??StageLayouts.Builtins.FirstOrDefault(b=>Same(b,link.Name))) is string stage){
      var screens=link.Screen==null?[]:(d.Displays??[]).Where(x=>x.Stage&&Same(x.Name,link.Screen)).Take(2).ToArray();
      // A slide that sets one layout, for a screen we do not have by that name, sets it for the stage.
      bool only=(import.Links??[]).Count(l=>l.Cue==link.Cue&&l.Kind==NativeLinkKind.Stage)==1;
      if(link.Screen!=null&&screens.Length!=1&&!only){notes.Add($"No single stage screen here is called \"{link.Screen}\", so its layout \"{link.Name}\" was left out.");continue;}
      actions=[new(ActionKind.SetStage,Argument:stage,Screen:screens.Length==1?screens[0].Id:null)];}break;
    case NativeLinkKind.Look:what="look";if(One(d.Looks.Where(l=>Same(l.Name,link.Name))) is Look look)actions=[new(ActionKind.SetLook,Argument:look.Name)];break;
    case NativeLinkKind.Macro:what="macro";if(One(d.Macros.Where(m=>Same(m.Name,link.Name))) is Macro macro)actions=macro.Actions;break;
    case NativeLinkKind.ClearGroup:what="clear group";if(One((d.ClearProfiles??[]).Where(c=>Same(c.Name,link.Name))) is ClearProfile clear)actions=[new(ActionKind.ClearProfile,Argument:clear.Id.ToString())];
     // "Clear All" is built in over there, and is half of its documented way to clear to a logo.
     else if(Same(link.Name,"Clear All")&&!(d.ClearProfiles??[]).Any(c=>Same(c.Name,link.Name)))actions=[new(ActionKind.ClearPlanes,import.Presentation.Cues.Any(c=>c.Id==link.Cue&&c.Visual.Elements.Length>0)?Plane.All&~import.Presentation.Destination:Plane.All),new(ActionKind.StopMediaPlaylist,Argument:"Audio")];break;
    case NativeLinkKind.Prop or NativeLinkKind.Message:what=link.Kind==NativeLinkKind.Prop?"prop":"message";var layer=link.Kind==NativeLinkKind.Prop?Plane.Prop:Plane.Message;
     if(One((d.Overlays??[]).Where(o=>o.Layer==layer&&!o.ClearToLogo&&Same(o.Name,link.Name))) is OverlayTemplate overlay){
      var blanks=MessageFields.Names(overlay.Visual);bool known(string f)=>blanks.Any(b=>Same(b,f[..f.IndexOf('=')]));var given=(link.Fields??[]).Where(known).ToArray();
      foreach(var f in (link.Fields??[]).Where(f=>!known(f)))notes.Add($"The message \"{overlay.Name}\" has no blank called \"{f[..f.IndexOf('=')]}\", so its words were left out.");
      actions=[new(link.Action,Argument:overlay.Id.ToString(),Seconds:link.Seconds,Fields:given.Length==0?null:given)];}break;
    case NativeLinkKind.Timer:what="timer";var timers=(d.NamedTimers??[]).Where(t=>Same(t.Name,link.Name)).ToArray();var timer=One(timers);
     if(timers.Length==0&&link.Timer is {Valid:true} made&&(d.NamedTimers??[]).Length<100){timer=made with{Id=Guid.NewGuid()};d=d with{NamedTimers=[..d.NamedTimers??[],timer]};notes.Add($"Added a timer called {timer.Name}.");}
     if(timer!=null)actions=[new(link.Action,Argument:timer.Id.ToString(),Seconds:link.Seconds)];break;
    case NativeLinkKind.Audio:what="audio file";var path=link.Path!;var list=(d.MediaPlaylists??[]).FirstOrDefault(m=>m.Audio&&m.Repeat==link.Repeat&&m.Effects==link.Effect&&m.Items.Length==1&&m.Items[0].Path.Equals(path,StringComparison.OrdinalIgnoreCase));
     if(list==null&&(d.MediaPlaylists??[]).Length<500){list=new(Guid.NewGuid(),link.Name,true,link.Repeat,[new(Guid.NewGuid(),path)],Effects:link.Effect);d=WithMedia(d,path) with{MediaPlaylists=[..d.MediaPlaylists??[],list]};}
     if(list!=null){actions=[new(ActionKind.StartMediaPlaylist,Argument:list.Id.ToString())];if(link.Clip!=null)clip(link.Clip);}break;
    case NativeLinkKind.Device:what="device";var send=(d.DeviceCommands??[]).FirstOrDefault(c=>c.Protocol==DeviceProtocol.MidiOut&&c.Host==link.Name&&c.Payload==link.Payload);
     if(send==null&&(d.DeviceCommands??[]).Length<200){send=new(Guid.NewGuid(),Short(link.Name+" "+link.Payload,"MIDI",100),DeviceProtocol.MidiOut,link.Name,0,link.Payload!);if(send.Valid){d=d with{DeviceCommands=[..d.DeviceCommands??[],send]};notes.Add($"Added MIDI messages for \"{link.Name}\". Check the channel and device name under Automation, then arm the outputs.");}else send=null;}
     if(send!=null)actions=[new(ActionKind.SendDevice,Argument:send.Id.ToString())];break;
    case NativeLinkKind.PlayOnce:d=WithMedia(d,link.Path!);clip(link.Clip??new(link.Path!,Loop:false));continue;
   }
   if(actions==null){notes.Add($"No single {what} here is called \"{link.Name}\", so slides that used it leave that step out.");continue;}
   if(!add.TryGetValue(link.Cue,out var steps))add[link.Cue]=steps=[];steps.AddRange(actions.Select(a=>(link.At,a)));
  }
  // Steps go back between the slide's own steps, where the file had them: a clear that came first must not wipe what follows it.
  CueAction[] all(Guid id,CueAction[] own)=>!add.TryGetValue(id,out var more)?own:[..Enumerable.Range(0,own.Length).SelectMany(i=>more.Where(m=>m.At==i).Select(m=>m.Step).Append(own[i])),..more.Where(m=>m.At>=own.Length).Select(m=>m.Step)];
  if(fresh.Count>0)d=d with{MediaProfiles=d.MediaProfiles!.Select(p=>fresh.Contains(p.Path)&&p.Markers!=null?p with{Markers=p.Markers.Select(m=>m with{Actions=all(m.Id,m.Actions)}).Where(m=>m.Actions.Length>0).ToArray()}:p).ToArray()};
  foreach(var path in import.Presentation.Cues.SelectMany(c=>c.Actions).Where(a=>a.Kind==ActionKind.SetPlane&&a.Scene!=null).SelectMany(a=>a.Scene!.Elements).Where(e=>e.Type is ShapeType.Image or ShapeType.Video).Select(e=>e.Value))d=WithMedia(d,path);
  return(d,import.Presentation with{Cues=import.Presentation.Cues.Select(c=>add.ContainsKey(c.Id)?c with{Actions=all(c.Id,c.Actions)}:c).ToArray()},import.Timeline is NativeTimeline t?t with{Steps=t.Steps.Select(x=>x with{Actions=all(x.Id,x.Actions)}).ToArray()}:null);
 }
 /// <summary>Adds a presentation's own timeline once the presentation is in the library. It never starts by itself.</summary>
 public static Workspace AddTimeline(Workspace d,Guid song,NativeTimeline time,ISet<string> notes){
  if(d.Library.FirstOrDefault(p=>p.Id==song) is not Presentation p||(d.Timelines??[]).Length>=500)return d;
  // It needs a service to run in, so the song gets one of its own.
  var name=ServicePlanner.UniqueName(d,Short(p.Title,"Imported",80)+" timeline");var home=new Playlist(Guid.NewGuid(),name,[new(Guid.NewGuid(),song)]);var next=d with{Playlists=[..d.Playlists,home]};
  var order=Rundown.Expand(next,home);var events=new List<TimelineEvent>();
  foreach(var s in time.Steps){var at=s.Cue is Guid c?order.FirstOrDefault(o=>o.CueId==c):null;if(s.Cue!=null&&at==null)notes.Add($"A timeline step in \"{p.Title}\" pointed at a slide that is turned off or missing.");if(at!=null||s.Actions.Length>0)events.Add(new(Guid.NewGuid(),s.At,at==null?null:CuePointer.From(at),s.Actions,s.Label));}
  if(events.Count==0)return d;notes.Add($"The timeline in \"{p.Title}\" was added as \"{name}\", with a playlist of the same name to run it in.");
  return next with{Timelines=[..d.Timelines??[],new(Guid.NewGuid(),name,home.Id,time.Duration,time.Loop,events.OrderBy(e=>e.At).ToArray())]};
 }
 static Workspace WithMedia(Workspace d,string path)=>(d.MediaPaths??[]).Contains(path,StringComparer.OrdinalIgnoreCase)?d:d with{MediaPaths=[..d.MediaPaths??[],path]};
 /// <summary>Adds imported playlists after their songs are in the library. An item that cannot be matched to exactly one song is reported and left out.</summary>
 public static Workspace AddPlans(Workspace d,IEnumerable<NativePlan> plans,IReadOnlyDictionary<Guid,Guid> placed,ISet<string> notes){
  foreach(var plan in plans){
   var sections=new List<PlaylistSection>();var entries=new List<Entry>();Guid? section=null,last=null;var slots=new List<PlaylistPlaceholder>();
   foreach(var item in plan.Items){
    if(item.Placeholder){if(slots.Count<100){var slot=new PlaylistPlaceholder(Guid.NewGuid(),Short(item.Title,"To be chosen",100),last);slots.Add(slot);}continue;}
    if(item.SectionColor!=null){if(sections.Count<100){var s=new PlaylistSection(Guid.NewGuid(),Short(item.Title,"Section",100),item.SectionColor);if(s.Valid){sections.Add(s);section=last=s.Id;}}continue;}
    var song=item.Presentation is Guid id&&placed.TryGetValue(id,out var known)?d.Library.FirstOrDefault(p=>p.Id==known):plan.ChartSet?null:One(d.Library.Where(p=>LibraryMaintenance.TitleKey(p.Title)==LibraryMaintenance.TitleKey(item.Title)));
    if(plan.ChartSet&&(song==null||song.Arrangements.Length!=1))throw new InvalidDataException($"Missing song or arrangement for {item.Title} in {plan.Name}.");
    if(song==null){notes.Add($"\"{item.Title}\" in {plan.Name} was left out: its file is not in the export and no single song here has that title.");continue;}
    Guid? order=plan.ChartSet?song.Arrangements[0].Id:item.Arrangement is Guid a&&song.Arrangements.Any(x=>x.Id==a)?a:item.ArrangementName is string n&&n!=""?One(song.Arrangements.Where(x=>Same(x.Name,n)))?.Id:null;
    if(order==null&&(item.Arrangement!=null||!string.IsNullOrEmpty(item.ArrangementName)))notes.Add($"The song order for \"{song.Title}\" in {plan.Name} was not found, so it shows every part once.");
    entries.Add(new(Guid.NewGuid(),song.Id,order,section,Note:item.Note));last=entries[^1].Id;
   }
   if(plan.ChartSet&&d.Playlists.Any(p=>!p.Template&&string.IsNullOrWhiteSpace(p.SmartQuery)&&p.Name==Short(plan.Name,"Imported playlist",100)&&
      p.Entries.Select(e=>(e.PresentationId,e.ArrangementId,e.Note)).SequenceEqual(entries.Select(e=>(e.PresentationId,e.ArrangementId,e.Note))))){
    notes.Add($"The set {plan.Name} is already in the workspace.");continue;
   }
   d=d with{Playlists=[..d.Playlists,new(Guid.NewGuid(),ServicePlanner.UniqueName(d,Short(plan.Name,"Imported playlist",100)),entries.ToArray(),Sections:sections.ToArray(),Folder:ServicePlanner.CleanFolder(plan.Folder),Placeholders:slots.Count==0?null:slots.ToArray())]};
  }
  return d;
 }
 static string Short(string s,string fallback,int max){s=(s??"").Trim();return s==""?fallback:s.Length>max?s[..max]:s;}
}
