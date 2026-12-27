namespace Studio.Core;
/// <summary>What an export needs besides the song: the workspace it names things from, and the pictures, videos and sounds that travel with it.</summary>
public sealed class NativeExportKit(Workspace doc){
 public const string Folder="Media/Assets/";
 readonly Dictionary<string,string> files=new(StringComparer.OrdinalIgnoreCase);readonly HashSet<string> names=new(StringComparer.OrdinalIgnoreCase);
 public Workspace Doc=>doc;
 /// <summary>Path on this computer, then its name inside the export.</summary>
 public IReadOnlyDictionary<string,string> Media=>files;
 /// <summary>Gives a file its place in the export, or null when it is not on this computer.</summary>
 public string? Add(string path){
  if(files.TryGetValue(path,out var known))return known;if(!Workspace.LocalMedia(path)||!File.Exists(path))return null;
  var stem=string.Concat(Path.GetFileNameWithoutExtension(path).Select(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c)?'_':c)).Trim(' ','.');if(stem.Length>100)stem=stem[..100];if(stem=="")stem="Media";
  var ext=Path.GetExtension(path);var name=stem+ext;for(int n=2;!names.Add(name);n++)name=$"{stem} ({n}){ext}";return files[path]=Folder+name;
 }
}
public static partial class NativeExport{
 static Writer Named(string name,Guid? id=null){var w=new Writer();if(id is Guid g)w.M(1,U(g));return w.S(2,name);}
 static Writer Address(int root,string path)=>new Writer().I(3,2).M(4,new Writer().I(1,(ulong)root).S(2,path));
 static Writer Step(ulong type,int field,Writer body,string name="")=>new Writer().M(1,U(Guid.NewGuid())).S(2,name).I(6,1).I(9,type).M(field,body);
 static bool Sound(string path)=>MediaPlaylistRun.IsAudio(path);
 static bool Picture(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp";
 static Writer? MediaFile(string path,string scale,bool flipH,bool flipV,NativeExportKit kit,ISet<string> notes,MediaProfile play){
  if(kit.Add(path) is not string name){notes.Add("Not found on this computer, so left out: "+Path.GetFileName(path)+".");return null;}
  var media=new Writer().M(1,U(Guid.NewGuid())).M(2,Address(10,name));
  if(play.Effect!=null)notes.Add("Picture effects on videos were left out.");flipH^=play.FlipHorizontal;flipV^=play.FlipVertical;
  var move=new Writer().D(1,play.Speed);if(play.InSeconds>0)move.D(2,play.InSeconds);if(play.OutSeconds is double end)move.D(3,end);if(play.FadeIn>0)move.D(7,play.FadeIn).I(9,1);if(play.FadeOut>0)move.D(8,play.FadeOut).I(10,1);move.I(12,Mode(play));if(play.Plays>0)move.I(14,(ulong)play.Plays);
  var level=new Writer().D(1,play.Muted?0:play.Volume);if(Sound(path))return media.M(4,new Writer().M(1,level).M(2,move));
  var draw=new Writer().I(1,scale switch{"Fill"=>1UL,"Stretch"=>2UL,_=>0UL});if(flipH)draw.I(3,1);if(flipV)draw.I(4,1);
  return Picture(path)?media.M(5,new Writer().M(1,draw)):media.M(6,new Writer().M(1,draw).M(2,level).M(3,move).M(4,new Writer().I(4,play.ClearAtEnd?2UL:0)));
 }
 static MediaProfile Plays(Workspace d,string path,bool loop)=>(d.MediaProfiles??[]).FirstOrDefault(p=>p.Path.Equals(path,StringComparison.OrdinalIgnoreCase))??new(path,Loop:loop);
 static ulong Mode(MediaProfile p)=>!p.Loop?0UL:p.Plays>0?2UL:1UL;
 /// <summary>Slide actions that ProPresenter has too. The rest are named in the notes and left out.</summary>
 static IEnumerable<Writer> Actions(CueAction[] actions,NativeExportKit kit,ISet<string> notes,bool nested=false){
  var d=kit.Doc;
  MediaProfile play(string path,bool loop)=>Plays(d,path,loop);
  Writer marks(Writer body,MediaProfile p,bool on){foreach(var m in on?p.Markers??[]:[]){var mark=new Writer().M(1,U(m.Id)).D(2,m.At).S(4,m.Label);foreach(var step in Actions(m.Actions,kit,notes,true))mark.M(5,step);body.M(12,mark);}return body;}
  MediaProfile tune(MediaPlaylist list,string path)=>play(path,false) is var p&&list.Repeat?p with{Loop=true,Plays=0}:p;
  foreach(var a in actions)switch(a.Kind){
   case ActionKind.SetPlane when a.Target==Plane.Media&&a.Scene is {Elements:[{Type:ShapeType.Image or ShapeType.Video} e]} scene:
    if(e is not {X:0,Y:0,W:1920,H:1080,Rotation:0,Opacity:1})notes.Add("Backgrounds that did not fill the screen fill it after this export.");
    if(MediaFile(e.Value,e.ScaleMode,e.FlipHorizontal,e.FlipVertical,kit,notes,play(e.Value,true)) is Writer file){var body=new Writer().M(5,file).I(10,0);if(e.Type==ShapeType.Image)body.M(6,new Writer());else {var p=play(e.Value,true);var own=new Writer().I(1,Mode(p));if(p.ClearAtEnd)own.I(2,2);if(p.Plays>0)own.I(4,(ulong)p.Plays);marks(body.M(7,own),p,!nested);}yield return Step(2,20,body,scene.Name);}
    break;
   case ActionKind.StartMediaPlaylist when Find(d.MediaPlaylists,a.Argument,m=>m.Id) is {Audio:true,Folder:null,Items:[var only]} list:
    if(MediaFile(only.Path,"Fit",false,false,kit,notes,tune(list,only.Path)) is Writer sound){var p=tune(list,only.Path);var own=new Writer().I(1,Mode(p));if(p.Plays>0)own.I(3,(ulong)p.Plays);if(list.Effects)own.I(4,1);yield return Step(2,20,marks(new Writer().M(5,sound).M(8,own),p,!nested),list.Name);}break;
   case ActionKind.StopMediaPlaylist when a.Argument is "Audio" or "Effects":yield return Step(5,26,new Writer().I(2,a.Argument=="Audio"?1UL:8));break;
   case ActionKind.ClearPlanes:
    if(a.Target==Plane.All){yield return Step(5,26,new Writer().I(2,0));notes.Add("Clear everything also stops sound in ProPresenter.");break;}
    foreach(var (plane,layer) in new[]{(Plane.Media,2UL),(Plane.Input,3UL),(Plane.Prop,4UL),(Plane.Slide,5UL),(Plane.Message,7UL)})if(a.Target.HasFlag(plane))yield return Step(5,26,new Writer().I(2,layer));
    if(a.Target.HasFlag(Plane.Announcement))yield return Step(5,26,new Writer().I(2,5).I(4,1));break;
   case ActionKind.SetLook when !string.IsNullOrEmpty(a.Argument):yield return Step(18,37,new Writer().M(1,Named(a.Argument!)),a.Argument!);break;
   case ActionKind.SetStage when !string.IsNullOrEmpty(a.Argument):yield return Step(1,27,new Writer().M(4,new Writer().M(1,Named((d.Displays??[]).FirstOrDefault(x=>x.Id==a.Screen)?.Name??"Stage")).M(2,Named(a.Argument!))),a.Argument!);break;
   case ActionKind.ClearProfile when Find(d.ClearProfiles,a.Argument,c=>c.Id) is ClearProfile clear:yield return Step(24,41,new Writer().M(1,Named(clear.Name,clear.Id)),clear.Name);break;
   case ActionKind.StartNamedTimer or ActionKind.PauseNamedTimer or ActionKind.ResumeNamedTimer or ActionKind.ResetNamedTimer or ActionKind.StopNamedTimer when Find(d.NamedTimers,a.Argument,t=>t.Id) is NamedTimer timer:
    var body2=new Writer().I(2,a.Kind switch{ActionKind.PauseNamedTimer=>1UL,ActionKind.ResetNamedTimer=>2,ActionKind.StopNamedTimer=>4,_=>0}).M(4,Named(timer.Name,timer.Id));
    if(timer.Mode==NamedTimerMode.Countdown)body2.M(10,new Writer().M(1,new Writer().D(1,timer.Seconds)));else if(timer.Mode==NamedTimerMode.CountUp)body2.M(10,new Writer().M(3,new Writer()));else notes.Add($"Set the time of day for the timer {timer.Name} again in ProPresenter.");
    yield return Step(3,25,body2,timer.Name);break;
   case ActionKind.ShowOverlay or ActionKind.HideOverlay when Find(d.Overlays,a.Argument,o=>o.Id) is OverlayTemplate {ClearToLogo:false} o&&(o.Layer==Plane.Prop||o.Layer==Plane.Message&&a.Kind==ActionKind.ShowOverlay):
    if(o.Layer==Plane.Message){var said=new Writer().M(1,Named(o.Name,o.Id));foreach(var f in a.Fields??[]){int eq=f.IndexOf('=');said.M(3,new Writer().M(2,new Writer().S(1,f[(eq+1)..])).S(5,f[..eq]));}yield return Step(8,30,said,o.Name);}
    else{var prop=new Writer().M(3,Named(o.Name,o.Id));if(a.Kind==ActionKind.HideOverlay)prop.M(5,new Writer());else{var when=new Writer();if(a.Seconds>0)when.I(1,1).D(3,a.Seconds);prop.M(4,when);}yield return Step(6,28,prop,o.Name);}break;
   case ActionKind.SendDevice when Find(d.DeviceCommands,a.Argument,c=>c.Id) is DeviceCommand{Protocol:DeviceProtocol.MidiOut} midi&&midi.Payload.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries) is var lines&&lines.All(l=>l.StartsWith("note ")):
    foreach(var line in lines){var n=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(ulong.Parse).ToArray();yield return Step(4,32,new Writer().M(1,Named(midi.Host)).M(5,new Writer().I(1,n[2]==0?1UL:0).I(2,n[0]-1).I(3,n[1]).I(4,n[2])),midi.Name);}break;
   default:notes.Add("Left out because ProPresenter files have no match we know of: "+Words(a.Kind)+".");break;
  }
 }
 static T? Find<T>(T[]? all,string? id,Func<T,Guid> key) where T:class=>Guid.TryParse(id,out var g)?(all??[]).FirstOrDefault(x=>key(x)==g):null;
 static string Words(ActionKind k)=>string.Concat(k.ToString().Select((c,i)=>i>0&&char.IsUpper(c)?" "+char.ToLowerInvariant(c):c.ToString())).ToLowerInvariant();
 /// <summary>The outline of an object as points from 0 to 1, with the shape type that goes with it.</summary>
 static Writer Outline(ShapeType type,double round){
  Writer at(double x,double y)=>new Writer().D(1,x).D(2,y);var path=new Writer().I(1,1);
  void corner(double x,double y)=>path.M(2,new Writer().M(1,at(x,y)).M(2,at(x,y)).M(3,at(x,y)));void bend(double x,double y,double ax,double ay,double bx,double by)=>path.M(2,new Writer().M(1,at(x,y)).M(2,at(ax,ay)).M(3,at(bx,by)).I(4,1));
  const double k=.2761423749;var shape=new Writer();
  switch(type){
   case ShapeType.Ellipse:bend(.5,0,.5-k,0,.5+k,0);bend(1,.5,1,.5-k,1,.5+k);bend(.5,1,.5+k,1,.5-k,1);bend(0,.5,0,.5+k,0,.5-k);shape.I(1,2);break;
   case ShapeType.Triangle:corner(.5,0);corner(1,1);corner(0,1);shape.I(1,3);break;
   case ShapeType.Diamond:corner(.5,0);corner(1,.5);corner(.5,1);corner(0,.5);shape.I(1,5);break;
   case ShapeType.Star:for(int i=0;i<10;i++){double r=i%2==0?.5:.2,t=-Math.PI/2+i*Math.PI/5;corner(.5+r*Math.Cos(t),.5+r*Math.Sin(t));}shape.I(1,6).M(4,new Writer().D(1,.4).I(2,5));break;
   case ShapeType.Arrow:corner(0,.25);corner(.6,.25);corner(.6,0);corner(1,.5);corner(.6,1);corner(.6,.75);corner(0,.75);shape.I(1,9).M(5,new Writer().M(1,at(.6,.25)));break;
   default:corner(0,0);corner(1,0);corner(1,1);corner(0,1);if(round>0)shape.I(1,11).M(2,new Writer().D(1,round));else shape.I(1,1);break;
  }
  return path.M(3,shape);
 }
 static Writer? Shade(Decoration d){
  if(d.ShadowColor==null)return null;double far=Math.Sqrt(d.ShadowX*d.ShadowX+d.ShadowY*d.ShadowY),angle=Math.Atan2(-d.ShadowY,d.ShadowX)*180/Math.PI;if(angle<0)angle+=360;
  return new Writer().D(2,angle).D(3,far).D(4,d.ShadowSoftness).M(5,Color(d.ShadowColor)).D(6,1).I(7,1);
 }
}
/// <summary>Writes playlists, their songs, slide actions and media as one .proPlaylist file, or songs and media as one .proBundle.</summary>
public static class NativePlaylist{
 public const int MaxDocuments=300;const long MaxMedia=8_000_000_000;
 public sealed record Prepared(NativeBundle.Document[] Documents,byte[]? Data,(string Path,string Name)[] Media,string[] Notes);
 static string Clean(string s){s=string.Concat(s.Normalize().Select(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c)?'_':c)).Trim(' ','.');if(s.Length>100)s=s[..100].Trim();return s==""?"Presentation":s;}
 static (Dictionary<Guid,string> Names,NativeBundle.Document[] Documents) Songs(IEnumerable<Presentation> songs,NativeExportKit kit,bool notes,ISet<string> said){
  var names=new Dictionary<Guid,string>();var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var made=new List<NativeBundle.Document>();long total=0;
  foreach(var p in songs.DistinctBy(p=>p.Id)){
   if(made.Count==MaxDocuments)throw new InvalidDataException($"Choose playlists with {MaxDocuments} presentations or fewer.");if(p.Cues.Length is 0 or >3000)throw new InvalidDataException($"\"{p.Title}\" needs 1 to 3,000 slides before it can be exported.");
   if(!notes&&p.Cues.Any(c=>c.Notes.Length>0))said.Add("Private slide notes were left out.");var export=NativeExport.Write(notes?p:p with{Cues=p.Cues.Select(c=>c with{Notes=""}).ToArray()},kit);
   if(export.Bytes.Length>NativeBundle.MaxDocumentBytes||(total+=export.Bytes.Length)>400_000_000)throw new InvalidDataException("These presentations are too large to export together.");foreach(var w in export.Warnings)said.Add(w);
   var title=Clean(p.Title);var name=title+".pro";for(int n=2;!used.Add(name);n++)name=$"{title} ({n}).pro";names[p.Id]=name;made.Add(new(name,export.Bytes));
  }
  return(names,made.ToArray());
 }
 static Prepared Pack(NativeBundle.Document[] docs,byte[]? data,NativeExportKit kit,HashSet<string> said,bool media){
  if(!media&&kit.Media.Count>0)said.Add($"{kit.Media.Count} picture, video or sound file(s) are named but not included.");
  var files=media?kit.Media.Select(m=>(m.Key,m.Value)).ToArray():[];if(files.Sum(f=>new FileInfo(f.Key).Length)>MaxMedia)throw new InvalidDataException("The pictures and videos in this export are larger than 8 GB. Export fewer playlists, or leave the media out.");
  return new(docs,data,files,said.ToArray());
 }
 public static Prepared Bundle(Workspace d,IEnumerable<Presentation> songs,bool notes=false,bool media=true){
  var said=new HashSet<string>();var kit=new NativeExportKit(d);var (_,docs)=Songs(songs,kit,notes,said);if(docs.Length==0)throw new InvalidDataException("Choose at least one presentation.");return Pack(docs,null,kit,said,media);
 }
 public static Prepared Prepare(Workspace d,IReadOnlyCollection<Guid> playlists,bool notes=false,bool media=true){
  var said=new HashSet<string>();var kit=new NativeExportKit(d);var chosen=d.Playlists.Where(p=>playlists.Contains(p.Id)).ToArray();if(chosen.Length is 0 or >200)throw new InvalidDataException("Choose 1 to 200 playlists.");
  var plans=chosen.Select(p=>(Plan:p,Entries:Rundown.ResolveEntries(d,p))).ToArray();if(plans.Any(p=>p.Entries.Length>2000))throw new InvalidDataException("A playlist can have up to 2,000 items.");
  var (names,docs)=Songs(plans.SelectMany(p=>p.Entries).Select(e=>d.Library.Single(s=>s.Id==e.PresentationId)),kit,notes,said);
  if(plans.Any(p=>!string.IsNullOrWhiteSpace(p.Plan.SmartQuery)))said.Add("Smart playlists were saved as the songs they hold today.");if(plans.Any(p=>p.Plan.StartsAt!=""||p.Entries.Any(e=>e.PlannedSeconds>0||e.Note!="")))said.Add("Start times, planned lengths and item notes have no place in a ProPresenter playlist.");
  var data=NativeExport.Playlists(d,plans,names,said);return Pack(docs,data,kit,said,media);
 }
 /// <summary>Writes beside the target first, so a failed export never leaves a half file under the chosen name.</summary>
 public static void Write(Prepared p,string file,CancellationToken stop=default)=>Write(p,new ReviewedExport(file),stop);
 public static void Write(Prepared p,ReviewedExport destination,CancellationToken stop=default){
  destination.Write(output=>{
   using(var zip=new System.IO.Compression.ZipArchive(output,System.IO.Compression.ZipArchiveMode.Create,true)){
    Stream open(string name)=>zip.CreateEntry(name,System.IO.Compression.CompressionLevel.NoCompression).Open();
    if(p.Data!=null)using(var s=open("data"))s.Write(p.Data);foreach(var doc in p.Documents)using(var s=open(doc.Name))s.Write(doc.Bytes);
    var buffer=new byte[1<<20];foreach(var (path,name) in p.Media){using var from=File.OpenRead(path);using var to=open(name);int n;while((n=from.Read(buffer))>0){stop.ThrowIfCancellationRequested();to.Write(buffer,0,n);}}
   }
  },stop);
 }
}
public static partial class NativeExport{
 internal static byte[] Playlists(Workspace d,(Playlist Plan,Entry[] Entries)[] plans,Dictionary<Guid,string> files,ISet<string> notes){
  Writer playlist(Playlist p,Entry[] entries){
   var items=new Writer();
   Writer entry(Entry e){
    var song=d.Library.Single(s=>s.Id==e.PresentationId);var link=new Writer().M(1,Address(12,files[song.Id]));if(e.ArrangementId is Guid a&&song.Arrangements.FirstOrDefault(x=>x.Id==a) is Arrangement order)link.M(2,U(a)).S(5,order.Name);
    return new Writer().M(1,U(e.Id)).S(2,song.Title).M(4,link);}
   var lines=string.IsNullOrWhiteSpace(p.SmartQuery)?ServicePlanner.Lines(p):entries.Select(e=>new PlanLine(null,e)).ToArray();bool under=false;
   foreach(var line in lines){
    if(line.Header is PlaylistSection s){under=true;items.M(1,new Writer().M(1,U(s.Id)).S(2,s.Name).M(3,new Writer().M(1,Color(s.Color))));}
    else if(line.Entry is Entry e){if(under&&e.Section==null)notes.Add("Items outside a section follow the section above them in ProPresenter.");items.M(1,entry(e));}
    else if(line.Slot is PlaylistPlaceholder hold)items.M(1,new Writer().M(1,U(hold.Id)).S(2,hold.Name).M(8,new Writer()));
   }
   return new Writer().M(1,U(p.Id)).S(2,p.Name).I(3,1).M(13,items);
  }
  Writer folder(string path,int depth){
   var list=new Writer();foreach(var p in plans.Where(p=>(p.Plan.Folder??"").Equals(path,StringComparison.OrdinalIgnoreCase)))list.M(1,playlist(p.Plan,p.Entries));
   foreach(var name in plans.Select(p=>(p.Plan.Folder??"").Split('/',StringSplitOptions.RemoveEmptyEntries)).Where(f=>f.Length>depth&&string.Join('/',f[..depth]).Equals(path,StringComparison.OrdinalIgnoreCase)).Select(f=>f[depth]).Distinct(StringComparer.OrdinalIgnoreCase))
    list.M(1,new Writer().M(1,U(Guid.NewGuid())).S(2,name).I(3,2).M(12,folder(path==""?name:path+"/"+name,depth+1)));
   return list;
  }
  return new Writer().M(1,new Writer().I(1,2).I(3,1)).I(2,1).M(3,new Writer().M(1,U(Guid.NewGuid())).S(2,"PLAYLIST").I(3,4).M(12,folder("",0))).Get();
 }
}
