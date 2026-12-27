using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using Studio.Core;
namespace PresenterStudio;
// ProPresenter files built here field by field from the documented layout. No vendor file or code is used.
public static partial class FeatureTests{
 sealed class Pb{
  readonly MemoryStream m=new();void V(ulong x){while(x>=128){m.WriteByte((byte)(x&127|128));x>>=7;}m.WriteByte((byte)x);}
  public Pb I(int f,ulong v){V((ulong)f<<3);V(v);return this;}public Pb D(int f,double v){V((ulong)f<<3|1);var b=new byte[8];BinaryPrimitives.WriteDoubleLittleEndian(b,v);m.Write(b);return this;}public Pb F(int f,float v){V((ulong)f<<3|5);var b=new byte[4];BinaryPrimitives.WriteSingleLittleEndian(b,v);m.Write(b);return this;}
  public Pb B(int f,byte[] v){V((ulong)f<<3|2);V((ulong)v.Length);m.Write(v);return this;}public Pb S(int f,string v)=>B(f,Encoding.UTF8.GetBytes(v));public Pb M(int f,Pb v)=>B(f,v.Done);public byte[] Done=>m.ToArray();
 }
 static Pb Uid(string id)=>new Pb().S(1,id);static Pb Named(string name)=>new Pb().S(2,name);static Pb Rgb(float r,float g,float b)=>new Pb().F(1,r).F(2,g).F(3,b).F(4,1);
 static Pb Act(int field,Pb body)=>new Pb().I(6,1).M(field,body);
 static Pb Lyric(string text,int vertical=1)=>new Pb().M(1,new Pb().M(3,Box(100,100,800,300)).D(5,1).M(13,new Pb().M(3,new Pb().M(1,new Pb().S(9,"Arial").D(2,60)).M(3,Rgb(1,1,1))).I(6,(ulong)vertical).S(5,@"{\rtf1\ansi "+text+"}")));
 static Pb Box(double x,double y,double w,double h)=>new Pb().M(1,new Pb().D(1,x).D(2,y)).M(2,new Pb().D(1,w).D(2,h));
 static Pb Slide(params Pb[] objects){var s=new Pb().M(6,new Pb().D(1,1920).D(2,1080));foreach(var o in objects)s.M(1,o);return Act(23,new Pb().M(2,new Pb().M(1,s)));}
 static Pb Step(string id,Pb[] actions,Action<Pb>? more=null,bool on=true){var c=new Pb().M(1,Uid(id));foreach(var a in actions)c.M(10,a);if(on)c.I(12,1);more?.Invoke(c);return c;}
 static Pb Show(string title,Pb[] cues,string[] ids,Action<Pb>? more=null){var p=new Pb().S(3,title);foreach(var c in cues)p.M(13,c);foreach(var id in ids)p.M(12,new Pb().M(1,new Pb().M(1,Uid("g-"+id)).S(2,"Part "+id)).M(2,Uid(id)));more?.Invoke(p);return p;}
 // A ZIP64 archive whose directory offset is wrong, the way some ProPresenter exports are written.
 static void Shift(string path){
  var b=File.ReadAllBytes(path);int end=b.Length-22;int count=BitConverter.ToUInt16(b,end+10);uint size=BitConverter.ToUInt32(b,end+12),at=BitConverter.ToUInt32(b,end+16);
  using var f=File.Create(path);f.Write(b,0,end);var w=new BinaryWriter(f);w.Write(0x06064b50u);w.Write(44UL);w.Write((ushort)45);w.Write((ushort)45);w.Write(0u);w.Write(0u);w.Write((ulong)count);w.Write((ulong)count);w.Write((ulong)size+98);w.Write((ulong)at);
  w.Write(0x07064b50u);w.Write(0u);w.Write((ulong)end-98);w.Write(1u);w.Write(0x06054b50u);w.Write(0u);w.Write(ushort.MaxValue);w.Write(ushort.MaxValue);w.Write(uint.MaxValue);w.Write(uint.MaxValue);w.Write((ushort)0);w.Flush();
 }
 static void Native(Action<bool,string> need){
  var folder=Path.Combine(Path.GetTempPath(),"ps-native-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  bool refused(Action a){try{a();return false;}catch(Exception e) when(e is InvalidDataException or IOException){return true;}}
  try{
   var picture=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jA1sAAAAASUVORK5CYII=");
   Pb url(string path,int root=2)=>new Pb().M(4,new Pb().I(1,(ulong)root).S(2,path));
   Pb media(string path,int layer=0,int property=5)=>Act(20,new Pb().M(5,new Pb().M(2,url(path)).M(property,new Pb().M(1,new Pb().I(1,1)))).I(10,(ulong)layer));
   var song=Show("Bright Morning",[
    Step("a",[Slide(Lyric("First line",0)),media("Media/hills.png"),Act(27,new Pb().M(4,new Pb().M(1,Named("Stage")).M(2,Named("notes")))),Act(25,new Pb().I(2,0).M(4,Named("Sermon clock")).M(10,new Pb().M(1,new Pb().D(1,1500))))],c=>c.S(2,"Opening").M(8,new Pb().I(1,22)).I(3,1).I(5,3).D(13,4.5)),
    Step("b",[Slide(Lyric("Second line")),Act(37,new Pb().M(1,Named("Lyrics only"))),Act(40,new Pb().M(1,Named("Nobody has this"))),Act(26,new Pb().I(2,0)),new Pb().M(26,new Pb().I(2,2))],c=>c.M(8,new Pb().I(1,22))),
    Step("c",[Slide(new Pb().M(1,new Pb().M(3,Box(0,0,400,200)).D(5,1).M(8,new Pb().M(3,new Pb().I(1,2))).M(9,new Pb().M(1,Rgb(1,0,0)).I(4,1)).M(10,new Pb().D(2,6).M(3,Rgb(0,0,1)).I(5,1)).M(11,new Pb().D(2,315).D(3,10).M(5,Rgb(0,0,0)).I(7,1))))],on:false),
    Step("d",[Act(26,new Pb()),Act(20,new Pb().M(5,new Pb().M(2,url("Media/gone.mp4")).M(6,new Pb())))])
   ],["a","b","c","d"],p=>p.M(10,Uid("two")).M(11,new Pb().M(1,Uid("one")).S(2,"Short").M(3,Uid("g-a"))).M(11,new Pb().M(1,Uid("two")).S(2,"Full").M(3,Uid("g-a")).M(3,Uid("g-b")).M(3,Uid("g-a"))).M(18,new Pb().D(1,1.25).M(3,new Pb().S(3,"Dissolve"))).S(22,"D"));
   var head=new Pb().M(1,new Pb().M(1,Uid("h")).S(2,"Worship").M(3,new Pb().M(1,Rgb(1,0,0))));Pb entry(string title,string file,string order,string name="")=>new Pb().S(2,title).M(4,new Pb().M(1,url(file,12)).M(2,Uid(order)).S(5,name));
   var items=new Pb();foreach(var i in new[]{new Pb().S(2,"Worship").M(3,new Pb().M(1,Rgb(1,0,0))),entry("Bright Morning","Bright Morning.pro","two"),entry("Bright Morning","Bright Morning.pro","one"),entry("Not here","Elsewhere.pro",""),new Pb().S(2,"Slot").M(8,new Pb()),new Pb().S(2,"Hidden").I(9,1).M(3,new Pb()),new Pb().S(2,"Loop").M(5,Step("z",[media("Media/hills.png")]))})items.M(1,i);
   var data=new Pb().M(3,new Pb().S(2,"PLAYLIST").M(12,new Pb().M(1,new Pb().S(2,"Sunday 9 AM").M(13,items))));
   string pack(string name,Action<ZipArchive>? more=null){var path=Path.Combine(folder,name);using(var z=ZipFile.Open(path,ZipArchiveMode.Create)){void put(string n,byte[] b){using var s=z.CreateEntry(n,CompressionLevel.NoCompression).Open();s.Write(b);}put("data",data.Done);put("Bright Morning.pro",song.Done);put("Users/church/Media/hills.png",picture);put("../../escape.png",picture);more?.Invoke(z);}return path;}
   var file=pack("Sunday.proPlaylist");var media1=Path.Combine(folder,"media");var package=NativeImport.FileRead(file,media1);
   var read=package.Songs[0];var p1=read.Presentation;var first=p1.Cues[0];var second=p1.Cues[1];
   need(first.Name=="Opening"&&first.Hotkey=="V"&&second.Hotkey==null&&first.Follow is {Seconds:4.5,Mode:AutoFollowMode.NextCue}&&first.Transition==TransitionKind.Dissolve&&first.TransitionSeconds==1.25,"native cue name, hot key, timing and transition kept, and a repeated hot key goes to one slide");
   need(p1.Arrangements.Select(a=>a.Name).SequenceEqual(["Full","Short"])&&p1.Arrangements[0].GroupIds.Length==3&&p1.Metadata?.Key=="D","native chosen order comes first and song key kept");
   need(first.Visual.Elements.Single().Decoration?.Vertical=="Top"&&second.Visual.Elements.Single().Decoration==null,"native vertical text position kept");
   need(first.Actions.Single() is {Kind:ActionKind.SetPlane,Target:Plane.Media} back&&back.Scene!.Elements.Single() is {Type:ShapeType.Image,ScaleMode:"Fill"} shown&&Path.GetDirectoryName(shown.Value)==media1&&File.ReadAllBytes(shown.Value).SequenceEqual(picture),"native slide background copied out of the archive and shown on the media layer");
   need(!File.Exists(Path.Combine(folder,"escape.png"))&&Directory.GetFiles(media1).Length==1,"only files a slide uses leave the archive, and never outside the media folder");
   need(p1.Cues[2].Disabled&&!first.Disabled&&p1.Cues[2].Visual.Elements.Single() is {Type:ShapeType.Ellipse,Color:"#FFFF0000",Decoration:{OutlineColor:"#FF0000FF",OutlineWidth:6,ShadowX:7.07,ShadowY:7.07}},"native disabled slide, ellipse, outline and shadow kept");
   need(second.Actions.Any(a=>a.Kind==ActionKind.ClearPlanes&&a.Target==(Plane.All&~Plane.Slide))&&!second.Actions.Any(a=>a.Target==Plane.Media)&&p1.Cues[3].Actions.Any(a=>a.Kind==ActionKind.ClearPlanes&&a.Target==Plane.All),"native clear keeps the words of its own slide, and a turned-off action stays off");
   need(read.Warnings.Any(x=>x.Contains("gone.mp4"))&&read.Warnings.Any(x=>x.Contains("Hot key V"))&&read.Warnings.Any(x=>x.Contains("turned off")),"native missing media and left-out actions are named");
   var demo=Workspace.Demo();var notes=new HashSet<string>();var (linked,placedSong)=NativeLinks.Attach(demo,read,notes);var ready=linked with{Library=[..linked.Library,placedSong]};ready.Validate();
   need(placedSong.Cues[0].Actions.Any(a=>a.Kind==ActionKind.SetStage&&a.Argument=="Notes")&&placedSong.Cues[1].Actions.Any(a=>a.Kind==ActionKind.SetLook&&a.Argument=="Lyrics only"),"native stage layout and look matched by name");
   need(ready.NamedTimers!.Single() is {Name:"Sermon clock",Seconds:1500} clock&&placedSong.Cues[0].Actions.Any(a=>a.Kind==ActionKind.StartNamedTimer&&a.Argument==clock.Id.ToString()),"native timer created once and started by its slide");
   need(notes.Any(n=>n.Contains("Nobody has this"))&&placedSong.Cues.SelectMany(c=>c.Actions).All(a=>a.Kind!=ActionKind.StartStream),"native macro without a match is reported and left out");
   var doubled=demo with{NamedTimers=[new(Guid.NewGuid(),"Sermon clock",NamedTimerMode.CountUp),new(Guid.NewGuid(),"sermon clock",NamedTimerMode.CountUp)]};notes.Clear();need(!NativeLinks.Attach(doubled,read,notes).Song.Cues[0].Actions.Any(a=>a.Kind==ActionKind.StartNamedTimer)&&notes.Any(n=>n.Contains("Sermon clock")),"native timer name used twice is never guessed");
   var extra=package.Songs[1].Presentation;notes.Clear();ready=ready with{Library=[..ready.Library,extra]};var full=NativeLinks.AddPlans(ready,package.Plans,ready.Library.ToDictionary(p=>p.Id,p=>p.Id),notes);full.Validate();var plan=full.Playlists[^1];
   need(plan.Name=="Sunday 9 AM"&&plan.Sections!.Single() is {Name:"Worship",Color:"#FF0000"} part&&plan.Entries.Length==3&&plan.Entries.All(e=>e.Section==part.Id)&&plan.Entries[0].ArrangementId==p1.Arrangements[0].Id&&plan.Entries[1].ArrangementId==p1.Arrangements[1].Id&&plan.Entries[2].PresentationId==extra.Id,"native playlist keeps sections, order, a repeated song with two orders, and a media item");
   need(notes.Any(n=>n.Contains("Elsewhere"))&&plan.Placeholders!.Single() is {Name:"Slot"} slot&&slot.After==plan.Entries[1].Id,"native playlist items that cannot be matched are named");
   var again=NativeLinks.AddPlans(full with{Library=[..full.Library,p1 with{Id=Guid.NewGuid(),Title="Elsewhere"}]},package.Plans,new Dictionary<Guid,Guid>(),new HashSet<string>());need(again.Playlists[^1].Name!="Sunday 9 AM"&&again.Playlists[^1].Entries.Any(e=>again.Library.Single(p=>p.Id==e.PresentationId).Title=="Elsewhere"),"native playlist finds a song already in the library by its title and never replaces a playlist");
   var engine=new Engine(full);engine.LoadDraft(full,plan.Id);need(engine.Take(0)&&engine.State.StageLayout=="Notes"&&engine.State.Layers.ContainsKey(Plane.Media)&&engine.State.NamedTimerStates!.Single().Running,"an imported slide runs its background, stage layout and timer together");
   Shift(file);need(refused(()=>{using var z=ZipFile.OpenRead(file);_=z.Entries.Count;}),"the damaged-offset fixture is refused by the standard reader");
   using(var a=new NativeArchive(file))need(a.Repaired&&a.Items.Count==4,"archive with a wrong directory offset is read");
   var repaired=NativeImport.FileRead(file,Path.Combine(folder,"media2"));need(repaired.Songs[0].Presentation.Cues.Length==4&&repaired.Plans.Single().Items.Length==6&&repaired.Songs[0].Presentation.Cues[0].Actions.Length==1,"playlist from that archive is complete");
   var cut=Path.Combine(folder,"cut.proPlaylist");File.WriteAllBytes(cut,File.ReadAllBytes(file)[..^90]);need(refused(()=>NativeImport.FileRead(cut,media1)),"truncated playlist refused");File.WriteAllText(cut,"not a playlist");need(refused(()=>NativeImport.FileRead(cut,media1)),"file that is not an archive refused");
   var deep=new Pb().S(2,"x");for(int i=0;i<30;i++)deep=new Pb().M(12,new Pb().M(1,deep));using(var z=ZipFile.Open(Path.Combine(folder,"deep.proPlaylist"),ZipArchiveMode.Create)){using var s=z.CreateEntry("data").Open();s.Write(new Pb().M(3,deep).Done);}need(refused(()=>NativeImport.FileRead(Path.Combine(folder,"deep.proPlaylist"),media1)),"endlessly nested playlist refused");
   need(NativeImport.Read(new Pb().S(3,"Share").M(13,Step("a",[Act(20,new Pb().M(5,new Pb().M(2,new Pb().S(1,"file://server/share/a.png")).M(5,new Pb())))])).Done,"x") is {Presentation.Cues:[{Actions.Length:0}]} net&&net.Warnings.Any(n=>n.Contains("a.png")),"a picture on a network address is reported, not opened");
   var send=new Presentation(Guid.NewGuid(),"Out",[first with{Visual=Scene.Text("Top") with{Elements=[Scene.Text("Top").Elements[0] with{Decoration=new(Vertical:"Bottom")}]},Actions=[],Transition=TransitionKind.Cut},second with{Actions=[],Disabled=true,Hotkey="7",Transition=TransitionKind.Cut}],[new(Guid.NewGuid(),"All","#3972BD",[first.Id,second.Id])],[],new(Key:"Bb"));
   var home=NativeImport.Read(NativeExport.Write(send).Bytes,"x").Presentation;need(home.Cues[0].Hotkey=="V"&&home.Cues[1].Hotkey=="7"&&home.Cues[1].Disabled&&!home.Cues[0].Disabled&&home.Cues[0].Follow==first.Follow&&home.Metadata?.Key=="Bb"&&home.Cues[0].Visual.Elements[0].Decoration?.Vertical=="Bottom","native export keeps hot keys, turned-off slides, timing, key and text position");
   var real=new[]{Path.Combine(AppContext.BaseDirectory,"..","TestAssets","Offline-Soundcheck.proPlaylist"),Path.Combine(AppContext.BaseDirectory,"..","..","TestAssets","Offline-Soundcheck.proPlaylist")}.FirstOrDefault(File.Exists);
   if(real!=null){var set=NativeImport.FileRead(real,Path.Combine(folder,"media3"));need(set.Songs.Length==2&&set.Plans.Single() is {Name:"Offline Soundcheck",Items.Length:2} two&&two.Items.All(i=>i.Arrangement is Guid a&&set.Songs.Any(s=>s.Result(i,a)))&&set.Songs.Sum(s=>s.Presentation.Cues.Length)==11&&set.Songs.All(s=>s.Presentation.Metadata?.Key!=""),"synthetic playlist that ProPresenter's own reader accepted opens with both songs and their orders");}
  }finally{Directory.Delete(folder,true);}
 }
 static bool Result(this ImportResult s,NativePlanItem i,Guid order)=>s.Presentation.Id==i.Presentation&&s.Presentation.Arrangements.Any(a=>a.Id==order);
}
