using System.IO;
using Studio.Core;
namespace PresenterStudio;
// Message fill-ins, timer changes, clears and their order from ProPresenter files, and our own mask, transport and input steps.
public static partial class FeatureTests{
 static void NativeSteps(Action<bool,string> need){
  var folder=Path.Combine(Path.GetTempPath(),"ps-steps-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  bool refused(Action a){try{a();return false;}catch(InvalidDataException){return true;}}
  try{
   ImportResult read(string name,params Pb[] steps){var file=Path.Combine(folder,name+".pro");File.WriteAllBytes(file,Show(name,steps,steps.Select((_,i)=>"s"+i).ToArray()).Done);return NativeImport.FileRead(file,Path.Combine(folder,"in")).Songs.Single();}
   Pb token(string name,string text)=>new Pb().M(2,new Pb().S(1,text)).S(5,name);Pb say(string name,params Pb[] values){var m=new Pb().M(1,Named(name));foreach(var v in values)m.M(3,v);return Act(30,m);}
   var parents=new OverlayTemplate(Guid.NewGuid(),"Parent call",Plane.Message,new Scene("Parent call",[new(Guid.NewGuid(),ShapeType.Text,"Child [[Number]] to [[Room]]",0,0,1920,200)]));var logo=new OverlayTemplate(Guid.NewGuid(),"Logo",Plane.Prop,Scene.Text("Logo"));
   var clock=new NamedTimer(Guid.NewGuid(),"Sermon",NamedTimerMode.Countdown,600);var demo=Workspace.Demo() with{Overlays=[parents,logo],NamedTimers=[clock]};var notes=new HashSet<string>();
   // Message words.
   var song=read("Words",Step("s0",[Slide(Lyric("One")),say("parent call",token("number","42 = B"),token("Room","Nursery"),token("Desk","Front"),new Pb().S(5,"Time").M(4,new Pb()))]));
   var (d,p)=NativeLinks.Attach(demo,song,notes);d=d with{Library=[..d.Library,p]};d.Validate();var shown=p.Cues[0].Actions.Single(a=>a.Kind==ActionKind.ShowOverlay);
   need(shown.Argument==parents.Id.ToString()&&shown.Fields!.SequenceEqual(["number=42 = B","Room=Nursery"])&&notes.Any(n=>n.Contains("Desk"))&&song.Warnings.Any(w=>w.Contains("timer or clock")),"message words come in by name, and a word without a place is named");
   var live=new Engine(d);live.Execute(shown);need(live.State.Layers[Plane.Message].Elements.Any(e=>e.Value=="Child 42 = B to Nursery"),"imported message shows its words");
   // Out and back in.
   var kit=new NativeExportKit(d);var out1=NativeExport.Write(p,kit);var file=Path.Combine(folder,"back.pro");File.WriteAllBytes(file,out1.Bytes);notes=[];var again=NativeLinks.Attach(demo,NativeImport.FileRead(file,Path.Combine(folder,"in2")).Songs.Single(),notes).Song;
   need(again.Cues[0].Actions.Single(a=>a.Kind==ActionKind.ShowOverlay).Fields!.SequenceEqual(shown.Fields!),"message words survive export and import");
   // Timer changes, sound effects, and the documented way to clear to a logo.
   Pb timer(int kind,double by=0)=>Act(25,new Pb().I(2,(ulong)kind).M(4,Named("Sermon")).D(11,by));Pb group(string name)=>Act(41,new Pb().M(1,Named(name)));Pb prop=Act(28,new Pb().M(3,Named("Logo")).M(4,new Pb()));
   song=read("Steps",Step("s0",[Slide(Lyric("One")),timer(5,90),timer(5,-30),timer(5),timer(0),Act(26,new Pb().I(2,8))]),Step("s1",[Slide(Lyric("Two")),group("Clear All"),prop]),Step("s2",[group("Clear All"),prop]),Step("s3",[Slide(Lyric("Three")),Act(26,new Pb().I(2,6)),Act(29,new Pb().M(3,Named("Circle"))),Act(38,new Pb().I(1,1)),Act(42,new Pb().M(2,new Pb()))]));
   notes=[];(d,p)=NativeLinks.Attach(demo,song,notes);d=d with{Library=[..d.Library,p]};d.Validate();
   need(p.Cues[0].Actions.Where(a=>a.Kind is ActionKind.AdjustTimer or ActionKind.StartNamedTimer).Select(a=>(a.Kind,a.Seconds)).SequenceEqual([(ActionKind.AdjustTimer,90),(ActionKind.AdjustTimer,-30),(ActionKind.StartNamedTimer,0)]),"timer changes keep their amount and never start the timer");
   need(p.Cues[0].Actions.Any(a=>a is {Kind:ActionKind.StopMediaPlaylist,Argument:"Effects"}),"clearing sound effects comes in");
   var wipe=p.Cues[1].Actions;need(wipe[0] is {Kind:ActionKind.ClearPlanes,Target:Plane.All&~Plane.Slide}&&wipe[^1].Kind==ActionKind.ShowOverlay&&p.Cues[2].Actions[0].Target==Plane.All,"clear all then logo keeps that order, and a slide keeps its own words");
   var show=new Engine(d);show.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,Scene.Text("Background")));show.Execute(p.Cues[2].Actions);need(show.State.Layers.Keys.SequenceEqual([Plane.Prop]),"clear to logo leaves only the logo");
   need(p.Cues[3].Actions.Length==0&&new[]{"clear logo","Mask steps","Audio input steps","Play, pause"}.All(w=>song.Warnings.Any(n=>n.Contains(w,StringComparison.OrdinalIgnoreCase))),"steps the file does not fully describe are named with the reason: "+string.Join(" | ",song.Warnings));
   // A clear group that comes first must not wipe the background after it.
   var none=new ClearProfile(Guid.NewGuid(),"Fresh start",Plane.Media);var picture=Path.Combine(folder,"hills.png");File.WriteAllBytes(picture,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jA1sAAAAASUVORK5CYII="));
   var c1=new Cue(Guid.NewGuid(),"One",Scene.Text("One"),[new(ActionKind.ClearProfile,Argument:none.Id.ToString()),new(ActionKind.SetPlane,Plane.Media,new Scene("Hills",[new(Guid.NewGuid(),ShapeType.Image,picture,0,0,1920,1080)]))]);var ordered=new Presentation(Guid.NewGuid(),"Ordered",[c1],[new(Guid.NewGuid(),"Verse","#3972BD",[c1.Id])],[]);var with=demo with{ClearProfiles=[none],Library=[..demo.Library,ordered],MediaPaths=[..demo.MediaPaths??[],picture]};with.Validate();
   var pack=Path.Combine(folder,"Ordered.proBundle");NativePlaylist.Write(NativePlaylist.Bundle(with,[ordered]),pack);var came=NativeLinks.Attach(with,NativeImport.FileRead(pack,Path.Combine(folder,"in3")).Songs.Single(),new HashSet<string>()).Song;
   need(came.Cues[0].Actions.Select(a=>a.Kind).SequenceEqual([ActionKind.ClearProfile,ActionKind.SetPlane]),"imported steps keep the order the file had");
  }finally{Directory.Delete(folder,true);}
  // Masks from a slide: one screen, every screen, none, and back to the look's own mask.
  var circle=new StageTemplate("Circle",new Scene("Circle",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,960,1080,"#FFFFFF")],"#00000000"));var other=new StageTemplate("Other",Scene.Text("x"));
  DisplayProfile hall=new(Guid.NewGuid(),"Hall",false),side=new(Guid.NewGuid(),"Side",false),stage=new(Guid.NewGuid(),"Stage",true);var basis=Workspace.Demo();var look=new Look("Masked",Plane.All,0,[new(side.Id,Plane.All,Mask:other)]);
  var w=basis with{Masks=[circle,other],Displays=[hall,side,stage],Looks=[..basis.Looks,look],Macros=[..basis.Macros,new("Mask it",[new(ActionKind.SetMask,Argument:"Circle")])]};w.Validate();var e=new Engine(w);e.Execute(new CueAction(ActionKind.SetLook,Argument:"Masked"));
  Scene? on(DisplayProfile s,Plane? kept=null)=>OutputProjection.Apply(e.State,s,null,kept).ScreenMask;void mask(string name,Guid? at=null)=>e.Execute(new CueAction(ActionKind.SetMask,Argument:name,Screen:at));
  mask("Circle",hall.Id);need(on(hall)==circle.Layout&&on(side)==other.Layout&&e.State.ScreenMask==null,"a mask step changes only its screen");
  mask("Circle");need(on(hall)==circle.Layout&&on(side)==circle.Layout&&on(hall,Plane.All)==null,"a mask step for every screen, except a screen that keeps its own look");
  mask("",side.Id);need(on(side)==null&&on(hall)==circle.Layout,"a screen can drop its mask");e.Execute(new CueAction(ActionKind.SetLook,Argument:"Masked"));need(on(hall)==null&&on(side)==other.Layout,"choosing a look brings its own masks back");
  need(refused(()=>w.ValidateAction(new(ActionKind.SetMask,Argument:"Gone")))&&refused(()=>w.ValidateAction(new(ActionKind.SetMask,Argument:"Circle",Screen:stage.Id)))&&refused(()=>w.ValidateAction(new(ActionKind.SetLook,Argument:"Masked",Screen:hall.Id)))&&refused(()=>w.ValidateAction(new(ActionKind.ControlMedia,Argument:"Rewind")))&&refused(()=>w.ValidateAction(new(ActionKind.ControlMedia,Argument:MediaSteps.JumpVideo,Seconds:-1))),"steps with a missing mask, wrong screen or unknown command are refused");
  var renamed=MaskSteps.Rename(w,"Circle","Round") with{Masks=[circle with{Name="Round"},other]};renamed.Validate();need(MaskSteps.Uses(renamed,"Round")&&!MaskSteps.Uses(renamed,"Circle"),"renaming a mask keeps the steps that use it");
  e.Execute(new CueAction(ActionKind.MuteInput));need(e.State.CaptureRequests!.Single().Kind==ActionKind.MuteInput,"audio input step is asked for once");e.Execute(new CueAction(ActionKind.ControlMedia,Argument:MediaSteps.JumpAudio,Seconds:75));need(e.State.MediaRequests!.Single() is {PlaylistId:null,StopKind:MediaSteps.JumpAudio,Seconds:75}&&e.State.CaptureRequests!.Length==0,"jump step carries its time");
  var file2=System.Text.Json.JsonSerializer.Serialize(w);need(System.Text.Json.JsonSerializer.Deserialize<Workspace>(file2)!.Macros[^1].Actions.Single() is {Kind:ActionKind.SetMask,Argument:"Circle"},"mask step saves and loads");
 }
}
