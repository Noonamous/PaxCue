using System.Text.Json;
namespace Studio.Core;
[Flags] public enum Plane { None=0, Input=1, Media=2, Slide=4, Announcement=8, Prop=16, Message=32, All=63 }
public enum ShapeType { Text, Rectangle, Image, Video, LiveInput, Ellipse, Triangle, Diamond, Arrow, Star, Path, Web, SlideView }
public sealed record ChordMark(int Start,int End,string Label);
public sealed record Element(Guid Id,ShapeType Type,string Value,double X,double Y,double W,double H,string Color="#FFFFFF",double Size=64,string Align="Center",double Opacity=1,string Font="Segoe UI",bool Bold=false,bool Italic=false,double Rotation=0,string Binding="None",ChordMark[]? Chords=null,string ScaleMode="Fit",string? GradientEnd=null,string Animation="None",double AnimationSeconds=1,Decoration? Decoration=null,Guid? TimerId=null,TextStyleSpan[]? TextStyles=null,Guid? ObjectGroup=null,bool Locked=false,ImageCrop? Crop=null,bool FlipHorizontal=false,bool FlipVertical=false,string Exit="None",double ExitSeconds=.6,string Loop="None",double LoopSeconds=4,string Reading="Auto",string TextFill="Color",string? FillPath=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]int Build=0,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]bool BuildLines=false,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]string? Show=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]string? Source=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]string? Effect=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]double EffectAmount=0,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]string? Name=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]bool Hidden=false);
public sealed record Scene(string Name, Element[] Elements,string Background="#00000000",BackgroundEffect? BackgroundEffect=null){
 /// <summary>The scene as an audience may see it, without objects hidden in the editor.</summary>
 public Scene Seen()=>Elements.Any(e=>e.Hidden)?this with{Elements=Elements.Where(e=>!e.Hidden).ToArray()}:this;
 public static Scene Text(string words,string name="Slide")=>new(name,[new(Guid.NewGuid(),ShapeType.Text,words,96,108,1728,864)]);
}
// Saved as numbers: only ever add to the end.
public enum TransitionKind { Cut, Dissolve, WipeLeft, PushLeft, FadeThrough, SoftWipe, WipeRight, WipeUp, WipeDown, PushRight, PushUp, PushDown, CoverLeft, CoverUp, RevealLeft, ZoomIn, ZoomOut, CircleOpen, SplitOpen, Blinds }
public enum ActionKind { SetPlane, ClearPlanes, SetLook, SetStage, StartTimer, StopTimer, SetStageMessage, StartMediaPlaylist, StopMediaPlaylist, StartNamedTimer, PauseNamedTimer, ResumeNamedTimer, ResetNamedTimer, StopNamedTimer, StopAllTimers, ClearProfile, SendDevice, StartRecording, StopRecording, StartStream, StopStream, AdjustTimer, ShowOverlay, HideOverlay, ControlMedia, SetMask, MuteInput, UnmuteInput }
public sealed record CueAction(ActionKind Kind,Plane Target=Plane.None,Scene? Scene=null,string? Argument=null,int Seconds=0,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]Guid? Screen=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]string[]? Fields=null);
public sealed record Cue(Guid Id,string Name,Scene Visual,CueAction[] Actions,string Notes="",TransitionKind Transition=TransitionKind.Cut,double TransitionSeconds=.6,string? Hotkey=null,AutoFollow? Follow=null,bool Disabled=false,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]bool HardCut=false,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]string? Color=null);
public sealed record Group(Guid Id,string Name,string Color,Guid[] CueIds);
public sealed record Arrangement(Guid Id,string Name,Guid[] GroupIds);
public sealed record SongMetadata(string Artist="",string Author="",string Publisher="",string Copyright="",string Ccli="",string CreditPolicy="None",string Key="");
public sealed record Presentation(Guid Id,string Title,Cue[] Cues,Group[] Groups,Arrangement[] Arrangements,SongMetadata? Metadata=null,Plane Destination=Plane.Slide,string[]? Tags=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]SlideTransition? Transition=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]SongChart? Chart=null);
// Section, PlannedSeconds and Note are operator planning data. They never reach an output.
public sealed record Entry(Guid Id,Guid PresentationId,Guid? ArrangementId=null,Guid? Section=null,int PlannedSeconds=0,string Note="");
public sealed record PlaylistSection(Guid Id,string Name,string Color="#5F7185"){public bool Valid=>Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=100&&System.Text.RegularExpressions.Regex.IsMatch(Color??"","^#[0-9A-Fa-f]{6}$");}
public sealed record Playlist(Guid Id,string Name,Entry[] Entries,string? SmartQuery=null,bool Template=false,PlaylistSection[]? Sections=null,string StartsAt="",string Folder="",PlaylistPlaceholder[]? Placeholders=null);
public sealed record LookRoute(Guid DisplayId,Plane Planes,Theme? Theme=null,StageTemplate? Mask=null);public sealed record Look(string Name,Plane Planes,double TransitionSeconds=0,LookRoute[]? Routes=null){public Plane For(Guid displayId)=>(Routes??[]).FirstOrDefault(r=>r.DisplayId==displayId)?.Planes??Planes;}
public sealed record Macro(string Name,CueAction[] Actions,string? Color=null,string Collection="");
public sealed record StageTemplate(string Name,Scene Layout);
public sealed record Theme(string Name,string Background,string Font,string Color,double Size,string Align,bool Bold,bool Italic,string? GradientEnd=null,Decoration? Decoration=null,bool ApplyBackground=true,BackgroundEffect? BackgroundEffect=null,ThemeSlide[]? Slides=null);
public sealed record MediaMarker(Guid Id,double At,CueAction[] Actions,string Label);
public sealed record MediaProfile(string Path,double InSeconds=0,double? OutSeconds=null,bool Loop=true,double Volume=1,bool Muted=false,string Scale="Fit",MediaMarker[]? Markers=null,double Speed=1,bool FlipHorizontal=false,bool FlipVertical=false,string? Effect=null,double EffectAmount=.6,double FadeIn=0,double FadeOut=0,int Plays=0,bool ClearAtEnd=false){
 public bool Valid=>double.IsFinite(Speed)&&Speed is >=.1 and <=4&&(Effect==null||MediaEffects.Names.Contains(Effect))&&double.IsFinite(EffectAmount)&&EffectAmount is >=0 and <=1&&double.IsFinite(FadeIn)&&FadeIn is >=0 and <=30&&double.IsFinite(FadeOut)&&FadeOut is >=0 and <=30&&Plays is >=0 and <=999;
}
public static class MediaEffects{
 // Saved by name. The first group is drawn over the picture; the second changes the picture itself.
 public static readonly string[] Over=["Darken","Lighten","Warm","Cool","Vignette"],Pixels=["Black and white","Sepia","Negative","Blur","High contrast"];public static readonly string[] Names=[..Over,..Pixels];
}
public sealed record DisplayProfile(Guid Id,string Name,bool Stage,string Device="",string? Look=null,string? StageLayout=null,double SafeMargin=0,int Rotate=0,bool Enabled=true,string OutputStyle="Program",OutputCalibration? Calibration=null){
 /// <summary>The layers, theme and mask of a fixed look, captured when the output opened. Never saved.</summary>
 [System.Text.Json.Serialization.JsonIgnore] public LookRoute? Frozen{get;init;}
 public DisplayProfile Freeze(Workspace d)=>Look is string name&&d.Looks.FirstOrDefault(l=>l.Name==name) is Look l?this with{Frozen=(l.Routes??[]).FirstOrDefault(r=>r.DisplayId==Id)??new(Id,l.Planes)}:this;
}
public sealed record OverlayTemplate(Guid Id,string Name,Plane Layer,Scene Visual,bool ClearToLogo=false,double AutoClearSeconds=0,string Collection="");
public sealed record MediaPreset(string Name,bool Loop,double Volume,bool Muted,string Scale);
public sealed record Shortcut(string Gesture,string Command,int Index=1,string? Macro=null,Guid? PlaylistId=null,CuePointer? Target=null);
public sealed record Workspace(int Version,string Name,Presentation[] Library,Playlist[] Playlists,Look[] Looks,Macro[] Macros,string[]? MediaPaths=null,StageTemplate[]? StageTemplates=null,Theme[]? Themes=null,ShowTimeline[]? Timelines=null,ScheduledTake[]? Calendar=null,MediaProfile[]? MediaProfiles=null,DisplayProfile[]? Displays=null,MidiBinding[]? MidiBindings=null,OverlayTemplate[]? Overlays=null,MediaPreset[]? MediaPresets=null,Shortcut[]? Shortcuts=null,MediaPlaylist[]? MediaPlaylists=null,LibraryCollection[]? LibraryCollections=null,NamedTimer[]? NamedTimers=null,ClearProfile[]? ClearProfiles=null,DeviceCommand[]? DeviceCommands=null,MediaSearchFolder[]? SearchFolders=null,StickerTemplate[]? Stickers=null,StageMessagePreset[]? StageMessages=null,bool SingleProp=false,SlideTransition? Transition=null,GroupPreset[]? GroupPresets=null,StageTemplate[]? Masks=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]LivingDesign[]? Backgrounds=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]LivingPicture[]? Pictures=null) {
 public static Workspace Demo(){
  Cue make(string n,string w)=>new(Guid.NewGuid(),n,new Scene(n,[new(Guid.NewGuid(),ShapeType.Text,w,96,108,1728,864,Size:112,Bold:true)]),[]);
  var a=make("Welcome","WELCOME\nWe are glad you are here");var b=make("Verse","Let the morning shine");var c=make("Chorus","Sing together\nLet hope rise");var d=make("Closing","See you next week");
  var gs=new[]{new Group(Guid.NewGuid(),"Welcome","#2B9CBA",[a.Id]),new Group(Guid.NewGuid(),"Verse","#3972BD",[b.Id]),new Group(Guid.NewGuid(),"Chorus","#A8508E",[c.Id]),new Group(Guid.NewGuid(),"Closing","#D19B43",[d.Id])};
  var arr=new Arrangement(Guid.NewGuid(),"Service order",[gs[0].Id,gs[1].Id,gs[2].Id,gs[1].Id,gs[2].Id,gs[3].Id]);
  var p=new Presentation(Guid.NewGuid(),"Sunday rehearsal",[a,b,c,d],gs,[arr]);
  var q=make("Announcement","COMMUNITY NIGHT\nFRIDAY");var other=new Presentation(Guid.NewGuid(),"Announcements",[q],[new(Guid.NewGuid(),"Notice","#45A297",[q.Id])],[]);
  var banner=new Scene("Banner",[new(Guid.NewGuid(),ShapeType.Text,"Service starts shortly",120,30,1680,130,Size:48)]);
  return new(1,"Sunday workspace",[p,other],[new(Guid.NewGuid(),"Sunday service",[new(Guid.NewGuid(),p.Id,arr.Id),new(Guid.NewGuid(),other.Id)])],
   [new("Full program",Plane.All),new("Lyrics only",Plane.Slide),new("Lobby",Plane.Media|Plane.Announcement|Plane.Message)],
   [new("Pre-service",[new(ActionKind.SetPlane,Plane.Message,banner),new(ActionKind.StartTimer,Argument:"Service starts",Seconds:300)]),new("Clear program",[new(ActionKind.ClearPlanes,Plane.All)])]);
 }
 static void Check([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)]bool b,string s){if(!b)throw new InvalidDataException(s);}
 public static readonly string[] ShowWhen=["Timer running","Timer finished","Video playing","Audio playing","Stage message up","Slide is up","No slide is up"];
 public static bool Single(Plane p)=>p is Plane.Input or Plane.Media or Plane.Slide or Plane.Announcement or Plane.Prop or Plane.Message;
 // Never rebuild the list of allowed bindings for every object in a service.
 static readonly string[] ObjectBindings=["None","Current text","Next text","Current group","Next group","Presentation","Notes","Clock","Timer","Named timer","Stage message","Current chords","Next chords","Current numbers","Next numbers","Current Roman","Next Roman","Current chord-only","Next chord-only","Current number-only","Next number-only","Current key","Next key",..ChartStage.Bindings,"Slide number","Slides left","Video time left","Audio time left","Next item","Text file","RSS feed"];
 public static void ValidateScene(Scene s){
  Check(s!=null&&s.Elements!=null&&s.Elements.Length<=400&&(s.BackgroundEffect==null||s.BackgroundEffect.Valid),"Invalid scene");
  // A title or lyric slide typically has just one object. Only allocate
  // indexes when the field being checked can actually have duplicates.
  HashSet<Guid>? ids=s.Elements.Length>1?new(s.Elements.Length):null;
  Dictionary<Guid,(bool Locked,int Count)>? groups=null;
  const string grouped="Object groups need at least two members with a shared lock state";
  foreach(var e in s.Elements){
   Check(e!=null&&(ids==null||ids.Add(e.Id)),"Missing or duplicate objects");
   if(e.ObjectGroup is Guid group){
    Check(group!=Guid.Empty,"Invalid object group");
    groups??=new();
    if(groups.TryGetValue(group,out var prior))Check(prior.Locked==e.Locked,grouped);
    groups[group]=(e.Locked,prior.Count+1);
   }
   Check(e.Value!=null&&e.Value.Length<=20000&&e.W>0&&e.H>0&&e.W<=7680&&e.H<=4320&&double.IsFinite(e.X)&&double.IsFinite(e.Y)&&double.IsFinite(e.W)&&double.IsFinite(e.H)&&e.Size>0&&e.Size<=500&&e.Opacity>=0&&e.Opacity<=1&&double.IsFinite(e.Rotation)&&Math.Abs(e.Rotation)<=360&&Enum.IsDefined(e.Type)&&(e.Decoration==null||e.Decoration.Valid)&&(e.ScaleMode is "Fit" or "Fill" or "Stretch")&&Motions.Valid(e.Animation)&&double.IsFinite(e.AnimationSeconds)&&e.AnimationSeconds>=.05&&e.AnimationSeconds<=120&&ObjectBindings.Contains(e.Binding),"Invalid object");
   Check(e.Name==null||e.Name.Length is >0 and <=100,"Shorten the object name");Check(e.Build is >=0 and <=99&&(!e.BuildLines||e.Build>0&&e.Type==ShapeType.Text)&&(e.Show==null||ShowWhen.Contains(e.Show))&&(e.Effect==null||e.Type is ShapeType.Image or ShapeType.Video&&MediaEffects.Names.Contains(e.Effect))&&double.IsFinite(e.EffectAmount)&&e.EffectAmount is >=0 and <=1,"Invalid object behavior");Check(e.Type!=ShapeType.SlideView||e.Value is "Current" or "Next" or "Program","Choose which slide this picture shows");
   Check(e.Binding=="Text file"?e.Source!=null&&LocalPath.Is(e.Source)&&Path.GetExtension(e.Source).ToLowerInvariant() is ".txt" or ".csv":e.Binding=="RSS feed"?e.Source!=null&&WebAddress.Valid(e.Source):e.Source==null,"Choose a local text file or a feed address");
   Check(Motions.ValidExit(e.Exit)&&double.IsFinite(e.ExitSeconds)&&e.ExitSeconds>=.05&&e.ExitSeconds<=30&&Motions.Loops.Contains(e.Loop)&&double.IsFinite(e.LoopSeconds)&&e.LoopSeconds>=.2&&e.LoopSeconds<=120&&(e.Reading is "Auto" or "Left to right" or "Right to left"),"Invalid object motion or reading direction");
   Check((e.TextFill is "Color" or "Cut out" or "Image" or "Blur behind" or "Invert behind")&&(e.TextFill=="Image")==(e.FillPath!=null)&&(e.TextFill=="Color"||e.Type==ShapeType.Text)&&(e.FillPath==null||LocalImage(e.FillPath)),"Invalid text fill");
   if(e.Type==ShapeType.Path)Check(PathShape.Valid(e.Value),"Invalid drawing");if(e.Type==ShapeType.Web)Check(WebAddress.Valid(e.Value),"Web pages need an http or https address");
   Check(e.Crop==null||e.Type==ShapeType.Image&&e.Crop.Valid,"Invalid image crop");Check((!e.FlipHorizontal&&!e.FlipVertical)||e.Type==ShapeType.Image,"Flip is supported for images only");
   if(e.Binding=="Named timer")Check(e.TimerId.HasValue&&e.TimerId.Value!=Guid.Empty,"Named timer binding requires a preset");if(e.Chords!=null)Check(e.Chords.All(m=>m!=null&&m.Start>=0&&m.End>=m.Start&&m.End<=e.Value.Length&&m.Label is {Length:<=64}),"Invalid chord ranges");
   if(e.TextStyles!=null)Check(e.Type==ShapeType.Text&&RichText.Valid(e.Value,e.TextStyles),"Invalid rich-text spans");if(e.Type is ShapeType.Image or ShapeType.Video)Check(LocalPath.Is(e.Value)&&(e.Type==ShapeType.Image?new[]{".png",".jpg",".jpeg",".bmp"}:new[]{".mp4",".wmv",".avi",".mov"}).Contains(Path.GetExtension(e.Value),StringComparer.OrdinalIgnoreCase),"Image must be local");
  }
  if(groups!=null)foreach(var group in groups.Values)Check(group.Count>1,grouped);
 }
 public void ValidateAction(CueAction a){
  Check(a!=null&&Enum.IsDefined(a.Kind)&&(a.Target&~Plane.All)==0,"Unknown action");
  if(a.Kind==ActionKind.SetPlane){Check(Single(a.Target)&&a.Scene!=null,"Missing scene or plane");ValidateScene(a.Scene!);}
  if(a.Kind==ActionKind.ClearPlanes)Check(a.Target!=Plane.None,"Empty clear");
  if(a.Kind==ActionKind.SendDevice)Check(Guid.TryParse(a.Argument,out var deviceId)&&(DeviceCommands??[]).Any(d=>d.Id==deviceId),"Unknown device command");Check(a.Screen==null||a.Kind is ActionKind.SetStage or ActionKind.SetMask&&(Displays??[]).Any(d=>d.Stage==(a.Kind==ActionKind.SetStage)&&d.Id==a.Screen),"Unknown screen");if(a.Kind==ActionKind.SetMask)Check(a.Argument==""||(Masks??[]).Any(m=>m.Name==a.Argument),"Unknown mask");if(a.Kind==ActionKind.ControlMedia)Check(MediaSteps.All.Contains(a.Argument)&&a.Seconds is >=0 and <=86400,"Invalid media control");Check(a.Fields==null||a.Kind==ActionKind.ShowOverlay&&a.Fields.Length<=40&&a.Fields.All(f=>f!=null&&f.Length<=1000&&f.Contains('=')),"Invalid message fields");if(a.Kind==ActionKind.SetLook)Check(Looks.Any(l=>l.Name==a.Argument),"Unknown look");
  if(a.Kind==ActionKind.AdjustTimer)Check(a.Seconds!=0&&Math.Abs((long)a.Seconds)<=86400&&(string.IsNullOrEmpty(a.Argument)||Guid.TryParse(a.Argument,out var at)&&(NamedTimers??[]).Any(t=>t?.Id==at)),"Invalid timer change");if(a.Kind is ActionKind.ShowOverlay or ActionKind.HideOverlay)Check(Guid.TryParse(a.Argument,out var oid)&&(Overlays??[]).Any(o=>o.Id==oid&&!o.ClearToLogo),"Unknown prop or message");
  if(a.Kind==ActionKind.SetStage)Check(StageLayouts.Builtins.Contains(a.Argument)||(StageTemplates??[]).Any(t=>t.Name==a.Argument),"Unknown stage layout");
  if(a.Kind==ActionKind.StartMediaPlaylist)Check(Guid.TryParse(a.Argument,out var id)&&(MediaPlaylists??[]).Any(m=>m.Id==id&&(m.Items.Length>0||m.Folder!=null)),"Unknown or empty media playlist");if(a.Kind==ActionKind.StopMediaPlaylist)Check(a.Argument is null or "All" or "Audio" or "Visual" or "Effects","Invalid media stop target");if(a.Kind is ActionKind.StartNamedTimer or ActionKind.PauseNamedTimer or ActionKind.ResumeNamedTimer or ActionKind.ResetNamedTimer or ActionKind.StopNamedTimer)Check(Guid.TryParse(a.Argument,out var tid)&&(NamedTimers??[]).Any(t=>t?.Id==tid),"Unknown named timer");if(a.Kind==ActionKind.ClearProfile)Check(Guid.TryParse(a.Argument,out var cid)&&(ClearProfiles??[]).Any(p=>p.Id==cid),"Unknown clear group");if(a.Kind==ActionKind.StartTimer)Check(a.Seconds>0&&a.Seconds<=86400,"Invalid timer");if(a.Kind==ActionKind.SetStageMessage)Check((a.Argument?.Length??0)<=500&&a.Seconds>=0&&a.Seconds<=3600,"Invalid stage message");
 }
 // A workspace is an immutable value: once an instance validates, repeating the walk for the same instance is wasted time on the operator's thread.
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Workspace,object> validated=new();static readonly object ok=new();
 public void Validate(){if(validated.TryGetValue(this,out _))return;ValidateAll();validated.AddOrUpdate(this,ok);}
 void ValidateAll(){
  Check(Version==1&&!string.IsNullOrWhiteSpace(Name)&&Library!=null&&Playlists!=null&&Looks!=null&&Macros!=null,"Invalid workspace");
  Check(Library.Length<=3000,"Invalid library");
  // Cues and macros may refer to a preset before the scene binding pass.
  var named=NamedTimers??[];
  Check(named.Length<=100&&named.All(t=>t is {Valid:true})&&named.Select(t=>t.Id).Distinct().Count()==named.Length,"Invalid named timer definitions");
  var libraryById=new Dictionary<Guid,Presentation>(Library.Length);
  foreach(var p in Library){
   Check(p!=null&&p.Cues!=null&&p.Groups!=null&&p.Arrangements!=null,"Incomplete presentation");
   Check(libraryById.TryAdd(p.Id,p),"Invalid library");
  }
  Check(Playlists.All(p=>p!=null&&p.Entries!=null)&&Looks.All(l=>l!=null)&&Macros.All(m=>m!=null&&m.Actions!=null),"Missing workspace item");
  var messages=StageMessages??[];Check(messages.Length<=100&&messages.All(m=>m.Valid)&&messages.Select(m=>m.Id).Distinct().Count()==messages.Length,"Invalid stage message presets");var stickers=Stickers??[];Check(stickers.Length<=200&&stickers.All(t=>t.Valid)&&stickers.Select(t=>t.Id).Distinct().Count()==stickers.Length,"Invalid reusable stickers");var searchFolders=SearchFolders??[];Check(searchFolders.Length<=32&&searchFolders.Select(f=>f.Id).Distinct().Count()==searchFolders.Length&&searchFolders.Select(f=>f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()==searchFolders.Length&&searchFolders.All(f=>f.Valid),"Invalid search folder configuration");var commands=DeviceCommands??[];Check(commands.Length<=128&&commands.Select(c=>c.Id).Distinct().Count()==commands.Length&&commands.All(c=>c.Valid),"Invalid device commands");
  Check(Looks!.Length>0&&Looks.Select(l=>l.Name).Distinct().Count()==Looks.Length&&Looks.All(l=>(l.Planes&~Plane.All)==0&&double.IsFinite(l.TransitionSeconds)&&l.TransitionSeconds>=0&&l.TransitionSeconds<=10&&(l.Routes??[]).Select(r=>r.DisplayId).Distinct().Count()==(l.Routes??[]).Length&&(l.Routes??[]).All(r=>(r.Planes&~Plane.All)==0&&(Displays??[]).Any(d=>!d.Stage&&d.Id==r.DisplayId))),"Invalid looks");foreach(var r in Looks.SelectMany(l=>l.Routes??[])){if(r.Theme!=null)CheckTheme(r.Theme);if(r.Mask!=null)ValidateScene(r.Mask.Layout);}
  Check(Transition==null||Transition.Valid,"Invalid default transition");var kinds=GroupPresets??[];Check(kinds.Length<=60&&kinds.All(g=>g.Valid)&&kinds.Select(g=>g.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==kinds.Length&&kinds.Where(g=>g.Hotkey!=null).Select(g=>g.Hotkey!.ToUpperInvariant()).Distinct().Count()==kinds.Count(g=>g.Hotkey!=null),"Invalid group presets");var masks=Masks??[];Check(masks.Length<=100&&masks.Select(m=>m.Name).Distinct().Count()==masks.Length&&masks.All(m=>!string.IsNullOrWhiteSpace(m.Name)),"Invalid masks");foreach(var m in masks)ValidateScene(m.Layout);
  foreach(var p in Library){var tags=p.Tags??[];Check(tags.Length<=40&&tags.All(t=>!string.IsNullOrWhiteSpace(t)&&t.Length<=50)&&(tags.Length<2||tags.Distinct(StringComparer.OrdinalIgnoreCase).Count()==tags.Length),"Invalid presentation tags");Check(p.Destination is Plane.Slide or Plane.Announcement,"Invalid presentation destination");Check(p.Transition==null||p.Transition.Valid,"Invalid presentation transition");Check(p.Chart==null||p.Chart.Valid,"Invalid song chart");if(p.Metadata!=null)Check(p.Metadata.CreditPolicy is "None" or "First" or "Last" or "All","Invalid copyright display policy");
   // The same sets validate uniqueness and resolve edges. Do not rebuild
   // them for every group, arrangement or reference check.
   Check(p.Cues.Length<=3000,"Too many slides");
   var ids=new HashSet<Guid>(p.Cues.Length);
   var gids=new HashSet<Guid>(p.Groups.Length);
   HashSet<string>? hotkeys=null;
   foreach(var c in p.Cues){
    Check(c!=null&&c.Actions!=null,"Incomplete slide");Check(ids.Add(c.Id),"Duplicate IDs");
    if(!string.IsNullOrWhiteSpace(c.Hotkey)){
     hotkeys??=new(StringComparer.OrdinalIgnoreCase);
     Check(CueHotkeys.Valid(c.Hotkey)&&hotkeys.Add(c.Hotkey),"Invalid or duplicate per-presentation cue hotkeys");
    }
    Check(Enum.IsDefined(c.Transition)&&double.IsFinite(c.TransitionSeconds)&&c.TransitionSeconds>=0&&c.TransitionSeconds<=10,"Invalid cue transition");Check(c.Color==null||System.Text.RegularExpressions.Regex.IsMatch(c.Color,"^#[0-9A-Fa-f]{6}$"),"Invalid slide label color");Check(c.Follow==null||c.Follow.Valid,"Invalid cue auto-advance");ValidateScene(c.Visual);foreach(var a in c.Actions)ValidateAction(a);
   }
   foreach(var group in p.Groups){
    Check(group!=null&&group.CueIds!=null,"Incomplete group");Check(gids.Add(group.Id),"Duplicate IDs");
    foreach(var id in group.CueIds)Check(ids.Contains(id),"Broken group/cue reference");
   }
   var arrangements=p.Arrangements.Length>1?new HashSet<Guid>(p.Arrangements.Length):null;
   foreach(var order in p.Arrangements){
    Check(order!=null&&order.GroupIds!=null,"Incomplete arrangement");
    Check(arrangements==null||arrangements.Add(order.Id),"Duplicate IDs");
    foreach(var id in order.GroupIds)Check(gids.Contains(id),"Broken group/cue reference");
   }
  }
  var collections=LibraryCollections??[];Check(collections.Length<=500&&collections.Select(c=>c.Id).Distinct().Count()==collections.Length&&collections.Select(c=>c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==collections.Length&&collections.All(c=>!string.IsNullOrWhiteSpace(c.Name)&&c.Presentations.Distinct().Count()==c.Presentations.Length&&c.Presentations.All(libraryById.ContainsKey)),"Invalid library collections");Check(Playlists!.Select(x=>x.Id).Distinct().Count()==Playlists.Length,"Duplicate playlist");
  foreach(var pl in Playlists){
   Check(pl.Entries.Select(i=>i.Id).Distinct().Count()==pl.Entries.Length,"Duplicate playlist entry");
   var sections=pl.Sections??[];var sectionIds=sections.Select(x=>x.Id).ToHashSet();Check(sections.Length<=100&&sections.All(x=>x.Valid)&&sectionIds.Count==sections.Length,"Invalid playlist sections");
   Check(pl.Entries.All(i=>(i.Section==null||sectionIds.Contains(i.Section.Value))&&i.PlannedSeconds>=0&&i.PlannedSeconds<=86400&&(i.Note?.Length??0)<=2000),"Invalid playlist entry plan");Check(string.IsNullOrEmpty(pl.StartsAt)||TimeOnly.TryParseExact(pl.StartsAt,"HH:mm",out _),"Playlist start time must be HH:mm");var slots=pl.Placeholders??[];Check(slots.Length<=200&&slots.All(x=>x.Valid)&&slots.Select(x=>x.Id).Distinct().Count()==slots.Length&&(pl.Folder?.Length??0)<=200,"Invalid playlist placeholder or folder");
   foreach(var i in pl.Entries){libraryById.TryGetValue(i.PresentationId,out var p);Check(p!=null&&(!i.ArrangementId.HasValue||p.Arrangements.Any(a=>a.Id==i.ArrangementId)),"Broken playlist reference");}
  }
  Check(Macros!.All(m=>(m.Color==null||System.Text.RegularExpressions.Regex.IsMatch(m.Color,"^#[0-9A-Fa-f]{6}$"))&&(m.Collection?.Length??0)<=80),"Invalid macro color or collection");foreach(var m in Macros!)foreach(var a in m.Actions)ValidateAction(a); if(MediaPaths!=null)foreach(var path in MediaPaths)Check(LocalMedia(path),"Invalid local media path");
  var stages=StageTemplates??[];Check(stages.Select(t=>t.Name).Distinct().Count()==stages.Length,"Duplicate stage template");foreach(var t in stages){Check(!string.IsNullOrWhiteSpace(t.Name),"Name the stage layout");ValidateScene(t.Layout);}
  var themes=Themes??[];Check(themes.Select(t=>t.Name).Distinct().Count()==themes.Length&&themes.All(t=>t.Size>0&&t.Size<=500&&(t.Decoration==null||t.Decoration.Valid)&&(t.BackgroundEffect==null||t.BackgroundEffect.Valid)),"Invalid themes");foreach(var t in themes)CheckTheme(t);
  var made=Backgrounds??[];Check(made.Length<=200&&made.All(b=>b is{Valid:true})&&made.Select(b=>b.Id).Distinct().Count()==made.Length,"Invalid saved backgrounds");Check((Pictures??[]).Length<=300&&(Pictures??[]).All(LivingPictures.Admit)&&(Pictures??[]).Select(p=>p.Id).Distinct().Count()==(Pictures??[]).Length,"Invalid background photos");
  var timelines=Timelines??[];Check(timelines.Select(t=>t.Id).Distinct().Count()==timelines.Length,"Duplicate timeline");
  foreach(var t in timelines){Check(!string.IsNullOrWhiteSpace(t.Name)&&t.Duration>0&&t.Duration<=86400&&t.Events.Length<=3000,"Invalid timeline");foreach(var e in t.Events){Check(e.At>=0&&e.At<=t.Duration&&double.IsFinite(e.At),"Invalid event time");foreach(var a in e.Actions)ValidateAction(a);}}
  var calendar=Calendar??[];Check(calendar.Select(t=>t.Id).Distinct().Count()==calendar.Length,"Duplicate calendar entry");
  var shortcuts=Shortcuts??[];Check(shortcuts.Select(x=>x.Gesture).Distinct(StringComparer.OrdinalIgnoreCase).Count()==shortcuts.Length&&shortcuts.All(x=>!string.IsNullOrWhiteSpace(x.Gesture)&&x.Command is "next" or "previous" or "take" or "blackout" or "clear-slide" or "macro" or "stop"),"Invalid shortcuts");
  var overlays=Overlays??[];Check(overlays.Select(o=>o.Id).Distinct().Count()==overlays.Length,"Duplicate overlays");foreach(var o in overlays){Check(o.Layer is Plane.Prop or Plane.Message or Plane.Announcement,"Invalid overlay plane");Check(double.IsFinite(o.AutoClearSeconds)&&o.AutoClearSeconds>=0&&o.AutoClearSeconds<=86400&&(o.Collection?.Length??0)<=80,"Invalid prop settings");ValidateScene(o.Visual);}
  var presets=MediaPresets??[];Check(presets.Select(p=>p.Name).Distinct().Count()==presets.Length&&presets.All(p=>p.Volume>=0&&p.Volume<=1&&new[]{"Fit","Fill","Stretch"}.Contains(p.Scale)),"Invalid media presets");
  var mediaLists=MediaPlaylists??[];Check(mediaLists.Length<=500&&mediaLists.Select(p=>p.Id).Distinct().Count()==mediaLists.Length,"Duplicate media playlist");
  foreach(var p in mediaLists)Check((p.Folder==null||p.Items.Length==0&&LocalPath.Is(p.Folder))&&double.IsFinite(p.Crossfade)&&p.Crossfade is >=0 and <=20&&(!p.Effects||p.Audio)&&!string.IsNullOrWhiteSpace(p.Name)&&p.Items.Length<=2000&&p.Items.Select(i=>i.Id).Distinct().Count()==p.Items.Length&&p.Items.All(i=>LocalMedia(i.Path)&&(MediaPaths??[]).Contains(i.Path,StringComparer.OrdinalIgnoreCase)&&MediaPlaylistRun.IsAudio(i.Path)==p.Audio&&double.IsFinite(i.ImageSeconds)&&i.ImageSeconds>=1&&i.ImageSeconds<=600),"Invalid media playlist item");
  var clearProfiles=ClearProfiles??[];Check(clearProfiles.Length<=100&&clearProfiles.All(p=>p.Valid)&&clearProfiles.Select(p=>p.Id).Distinct().Count()==clearProfiles.Length,"Invalid clear groups");
  foreach(var scene in WorkspacePackage.Scenes(this))foreach(var element in scene.Elements){
   if(element.Binding!="Named timer")continue;
   bool found=false;
   foreach(var preset in named)if(preset.Id==element.TimerId){found=true;break;}
   Check(found,"Unknown named timer binding");
  }
  var midi=MidiBindings??[];Check(midi.Select(m=>(m.Channel,m.Note)).Distinct().Count()==midi.Length,"Duplicate MIDI mapping");foreach(var m in midi)MidiMap.Validate(m);
  var displays=Displays??[];Check(displays.Select(d=>d.Id).Distinct().Count()==displays.Length&&displays.All(d=>d.SafeMargin>=0&&d.SafeMargin<=.2&&(d.Rotate is 0 or 90 or 180 or 270)&&OutputStyles.All.Contains(d.OutputStyle)&&(!d.Stage||d.OutputStyle=="Program")&&(d.Calibration==null||d.Calibration.Valid&&(!d.Calibration.HasColor||!d.Stage&&d.OutputStyle=="Program")&&(OutputStyles.SupportsCalibration(d.OutputStyle)||d.Calibration==new OutputCalibration()))),"Invalid display settings");
  var profiles=MediaProfiles??[];Check(profiles.Select(p=>p.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()==profiles.Length,"Duplicate media profile");
  foreach(var p in profiles){Check(p.Valid,"Invalid media playback settings");Check(LocalMedia(p.Path)&&double.IsFinite(p.InSeconds)&&p.InSeconds>=0&&p.InSeconds<=86400&&(!p.OutSeconds.HasValue||double.IsFinite(p.OutSeconds.Value)&&p.OutSeconds.Value>p.InSeconds&&p.OutSeconds.Value<=86400)&&p.Volume>=0&&p.Volume<=1&&new[]{"Fit","Fill","Stretch"}.Contains(p.Scale),"Invalid media profile");
   var markers=p.Markers??[];Check(markers.Select(m=>m.Id).Distinct().Count()==markers.Length&&markers.All(m=>double.IsFinite(m.At)&&m.At>=p.InSeconds&&(!p.OutSeconds.HasValue||m.At<=p.OutSeconds.Value)),"Invalid playback marker");foreach(var marker in markers)foreach(var a in marker.Actions)ValidateAction(a);
  }
 }
 static void CheckTheme(Theme t){Check(!string.IsNullOrWhiteSpace(t.Name)&&t.Size>0&&t.Size<=500&&(t.Decoration==null||t.Decoration.Valid)&&(t.BackgroundEffect==null||t.BackgroundEffect.Valid),"Invalid theme");var s=t.Slides??[];Check(s.Length<=40&&s.Select(x=>x.Name).Distinct().Count()==s.Length&&s.All(x=>!string.IsNullOrWhiteSpace(x.Name)),"Invalid theme slides");foreach(var x in s)ValidateScene(x.Visual);}
 static bool LocalImage(string path)=>LocalMedia(path)&&(Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp");
 public static bool LocalMedia(string path)=>LocalPath.Is(path)&&new[]{".png",".jpg",".jpeg",".bmp",".mp4",".wmv",".avi",".mov",".wav",".mp3",".m4a",".wma"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
 public static Workspace Read(string path)=>WorkspaceFiles.Open(path).Document;
 public void Write(string path)=>WorkspaceFiles.Save(path,this,null,overwriteExplicitly:true);
}
public sealed record Occurrence(Guid Entry,Guid Presentation,Guid Group,int GroupIndex,int CueIndex,Guid CueId,string Title,string Section,string Color,Cue Cue,string Key="",int Capo=0,string Pace="");
public static class Rundown {
 public static Entry[] ResolveEntries(Workspace d,Playlist pl)=>string.IsNullOrWhiteSpace(pl.SmartQuery)?pl.Entries:SearchIndex.Find(d,pl.SmartQuery).Select(p=>new Entry(new Guid(System.Security.Cryptography.SHA256.HashData(pl.Id.ToByteArray().Concat(p.Id.ToByteArray()).ToArray()).AsSpan(0,16)),p.Id,p.Arrangements.FirstOrDefault()?.Id)).ToArray();
 public static Occurrence[] Expand(Workspace d,Playlist pl){
  var entries=ResolveEntries(d,pl);if(entries.Length==0)return [];
  var wanted=entries.Select(e=>e.PresentationId).ToHashSet();var library=d.Library.Where(p=>wanted.Contains(p.Id)).ToDictionary(p=>p.Id);
  var parts=new Dictionary<Guid,(Dictionary<Guid,Group> Groups,Dictionary<Guid,Cue> Cues)>();var result=new List<Occurrence>(entries.Length*8);
  foreach(var entry in entries){
   if(!library.TryGetValue(entry.PresentationId,out var p))throw new InvalidOperationException("Playlist entry has no library presentation");
   if(!parts.TryGetValue(p.Id,out var part))parts[p.Id]=part=(p.Groups.ToDictionary(g=>g.Id),p.Cues.ToDictionary(c=>c.Id));
   var seq=entry.ArrangementId is Guid id?p.Arrangements.Single(a=>a.Id==id).GroupIds:p.Groups.Select(g=>g.Id).ToArray();string key=p.Metadata?.Key??"";int capo=p.Chart?.Capo??0;var pace=string.Join("  ",new[]{p.Chart?.Tempo is{Length:>0} speed?speed+" BPM":"",p.Chart?.Meter??""}.Where(x=>x!=""));
   for(int i=0;i<seq.Length;i++){var g=part.Groups[seq[i]];for(int j=0;j<g.CueIds.Length;j++)result.Add(new(entry.Id,p.Id,g.Id,i,j,g.CueIds[j],p.Title,g.Name,g.Color,part.Cues[g.CueIds[j]],key,capo,pace));}
  }
  return result.ToArray();
 }
}
