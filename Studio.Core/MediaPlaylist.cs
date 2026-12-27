namespace Studio.Core;
public sealed record MediaPlaylistItem(Guid Id,string Path,double ImageSeconds=8);
public sealed record MediaPlaylist(Guid Id,string Name,bool Audio,bool Repeat,MediaPlaylistItem[] Items,bool Shuffle=false,double Crossfade=0,string? Folder=null,bool Effects=false){
 /// <summary>A playlist that follows a folder reads it when it starts, in name order.</summary>
 public MediaPlaylist Resolve(Random? random=null){
  var items=Items;if(Folder!=null){if(!Directory.Exists(Folder))throw new IOException("The folder for "+Name+" was not found.");items=Directory.EnumerateFiles(Folder).Take(5000).Where(f=>Workspace.LocalMedia(f)&&MediaPlaylistRun.IsAudio(f)==Audio).Order(StringComparer.CurrentCultureIgnoreCase).Take(2000).Select(f=>new MediaPlaylistItem(Guid.NewGuid(),f)).ToArray();if(items.Length==0)throw new IOException("There is nothing to play in the folder for "+Name+".");}
  if(Shuffle){items=[..items];(random??Random.Shared).Shuffle(items);}return this with{Items=items};
 }
}
public sealed record MediaRequest(long Serial,Guid? PlaylistId,string StopKind="All",int Seconds=0);
/// <summary>Steps that work the transport of what is already playing in the background.</summary>
public static class MediaSteps{public const string PlayVideo="Play video",PauseVideo="Pause video",JumpVideo="Jump video",PlayAudio="Play audio",PauseAudio="Pause audio",JumpAudio="Jump audio";public static readonly string[] All=[PlayVideo,PauseVideo,JumpVideo,PlayAudio,PauseAudio,JumpAudio];}
/// <summary>Slide, macro, timeline and marker steps that name a screen mask.</summary>
public static class MaskSteps{
 public static bool Uses(Workspace d,string mask)=>StepNames.Count(d,ActionKind.SetMask,mask)>0;
 public static Workspace Rename(Workspace d,string from,string to)=>StepNames.Rename(d,ActionKind.SetMask,from,to);
}
/// <summary>Every step in slides, macros, timelines and markers that refers to something by its name.</summary>
public static class StepNames{
 public static int Count(Workspace d,ActionKind kind,string name)=>d.Library.SelectMany(p=>p.Cues).SelectMany(c=>c.Actions).Concat(d.Macros.SelectMany(m=>m.Actions)).Concat((d.Timelines??[]).SelectMany(t=>t.Events).SelectMany(e=>e.Actions)).Concat((d.MediaProfiles??[]).SelectMany(p=>p.Markers??[]).SelectMany(m=>m.Actions)).Count(a=>a.Kind==kind&&a.Argument==name);
 public static Workspace Rename(Workspace d,ActionKind kind,string from,string to){
  if(Count(d,kind,from)==0)return d;bool Names(CueAction a,string name)=>a.Kind==kind&&a.Argument==name;CueAction[] fix(CueAction[] all)=>all.Any(a=>Names(a,from))?all.Select(a=>Names(a,from)?a with{Argument=to}:a).ToArray():all;
  return d with{Library=d.Library.Select(p=>p.Cues.Any(c=>c.Actions.Any(a=>Names(a,from)))?p with{Cues=p.Cues.Select(c=>c with{Actions=fix(c.Actions)}).ToArray()}:p).ToArray(),Macros=d.Macros.Select(m=>m with{Actions=fix(m.Actions)}).ToArray(),
   Timelines=d.Timelines?.Select(t=>t with{Events=t.Events.Select(e=>e with{Actions=fix(e.Actions)}).ToArray()}).ToArray(),MediaProfiles=d.MediaProfiles?.Select(p=>p.Markers==null?p:p with{Markers=p.Markers.Select(m=>m with{Actions=fix(m.Actions)}).ToArray()}).ToArray()};
 }
}
public sealed class MediaPlaylistRun{
 public MediaPlaylist? Playlist{get;private set;}
 public int Index{get;private set;}=-1;
 public Guid Token{get;private set;}
 public MediaPlaylistItem? Item=>Playlist!=null&&Index>=0?Playlist.Items[Index]:null;
 public bool Running=>Item!=null;
 public void Start(MediaPlaylist list){if(list.Items.Length==0)throw new InvalidOperationException("Playlist has no media");Playlist=list;Index=0;Token=Guid.NewGuid();}
 public bool Advance(Guid token){if(!Running||token!=Token)return false;var p=Playlist!;if(Index+1<p.Items.Length)Index++;else if(p.Repeat)Index=0;else {Stop();return false;}Token=Guid.NewGuid();return true;}
 public void Stop(){Playlist=null;Index=-1;Token=Guid.Empty;}
 public static bool IsAudio(string p)=>new[]{".wav",".mp3",".m4a",".wma"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase);
 public static bool IsImage(string p)=>new[]{".png",".jpg",".jpeg",".bmp"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase);
}
