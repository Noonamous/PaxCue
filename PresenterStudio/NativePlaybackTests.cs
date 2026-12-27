using System.IO;
using Studio.Core;
namespace PresenterStudio;
// Clip settings, markers, a layout for each stage screen, MIDI steps and timelines, written out and read back.
public static partial class FeatureTests{
 static void NativePlayback(Action<bool,string> need){
  var folder=Path.Combine(Path.GetTempPath(),"ps-play-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  try{
   string file(string n){var p=Path.Combine(folder,n);File.WriteAllBytes(p,[1,2,3]);return p;}string clip=file("walk.mp4"),song=file("song.mp3"),hit=file("hit.wav");var demo=Workspace.Demo();
   var left=new DisplayProfile(Guid.NewGuid(),"Band left",true);var right=new DisplayProfile(Guid.NewGuid(),"Pastor",true);var midi=new DeviceCommand(Guid.NewGuid(),"Lights",DeviceProtocol.MidiOut,"Desk MIDI",0,"note 3 60 100\nnote 1 5 0");
   var music=new MediaPlaylist(Guid.NewGuid(),"Song",true,false,[new(Guid.NewGuid(),song)]);var stab=new MediaPlaylist(Guid.NewGuid(),"Hit",true,false,[new(Guid.NewGuid(),hit)],Effects:true);
   var mark=new MediaMarker(Guid.NewGuid(),6.5,[new(ActionKind.SetLook,Argument:"Lyrics only"),new(ActionKind.ClearPlanes,Plane.Message)],"Drop");
   var video=new MediaProfile(clip,2.5,12.25,true,.4,Speed:1.5,FlipHorizontal:true,FadeIn:.5,FadeOut:2,Plays:3,ClearAtEnd:true,Markers:[mark]);
   var one=new Cue(Guid.NewGuid(),"One",Scene.Text("One"),[new(ActionKind.SetPlane,Plane.Media,new Scene("Walk",[new(Guid.NewGuid(),ShapeType.Video,clip,0,0,1920,1080)])),new(ActionKind.SetStage,Argument:"Notes",Screen:left.Id),new(ActionKind.SetStage,Argument:"Chords + lyrics",Screen:right.Id),new(ActionKind.SendDevice,Argument:midi.Id.ToString()),new(ActionKind.StartMediaPlaylist,Argument:stab.Id.ToString())]);
   var two=new Cue(Guid.NewGuid(),"Two",Scene.Text("Two"),[]);var g=new Group(Guid.NewGuid(),"Verse","#3972BD",[one.Id,two.Id]);var p=new Presentation(Guid.NewGuid(),"Timed",[one,two],[g],[]);
   var run=new Playlist(Guid.NewGuid(),"Timed run",[new(Guid.NewGuid(),p.Id)]);var d=demo with{Library=[..demo.Library,p],Playlists=[..demo.Playlists,run],Displays=[..demo.Displays??[],left,right],DeviceCommands=[..demo.DeviceCommands??[],midi],MediaPlaylists=[..demo.MediaPlaylists??[],music,stab],MediaPaths=[..demo.MediaPaths??[],clip,song,hit],MediaProfiles=[video,new(song,1,30,false,.8,FadeOut:3)]};
   var order=Rundown.Expand(d,run);d=d with{Timelines=[..d.Timelines??[],new(Guid.NewGuid(),"Song run",run.Id,42,true,[new(Guid.NewGuid(),0,null,[new(ActionKind.StartMediaPlaylist,Argument:music.Id.ToString())],"Start"),new(Guid.NewGuid(),1.5,CuePointer.From(order[0]),[],"First"),new(Guid.NewGuid(),20,CuePointer.From(order[1]),[],"Second")])]};d.Validate();
   var pack=Path.Combine(folder,"Timed.proBundle");NativePlaylist.Write(NativePlaylist.Bundle(d,[p]),pack);var read=NativeImport.FileRead(pack,Path.Combine(folder,"in")).Songs.Single();
   Workspace bring(Workspace into,HashSet<string> said,out Presentation got){(into,got,var time)=NativeLinks.AttachAll(into,read,said);into=into with{Library=[..into.Library,got]};into=NativeLinks.AddTimeline(into,got.Id,time!,said);into.Validate();return into;}
   // Into a workspace that has the same two stage screens but none of the media, MIDI or timeline.
   var notes=new HashSet<string>();var home=bring(demo with{Displays=[..demo.Displays??[],left,right]},notes,out var back);
   var brought=home.MediaProfiles!.Single(x=>Path.GetFileName(x.Path)=="walk.mp4");
   need(brought is {InSeconds:2.5,OutSeconds:12.25,Loop:true,Volume:.4,Speed:1.5,FadeIn:.5,FadeOut:2,Plays:3,ClearAtEnd:true},"clip trim, speed, volume, fades, repeats and end come back from a ProPresenter file: "+brought);
   var shown=back.Cues[0].Actions.Single(a=>a.Kind==ActionKind.SetPlane).Scene!.Elements[0];need(shown.FlipHorizontal^brought.FlipHorizontal,"a mirrored clip stays mirrored once");
   need(brought.Markers is [{At:6.5,Label:"Drop",Actions:[{Kind:ActionKind.SetLook,Argument:"Lyrics only"},{Kind:ActionKind.ClearPlanes}]}],"clip marker keeps its time and connects its look");
   need(back.Cues[0].Actions.Where(a=>a.Kind==ActionKind.SetStage).Select(a=>(a.Argument,a.Screen)).SequenceEqual([("Notes",(Guid?)left.Id),("Chords + lyrics",right.Id)]),"each stage screen keeps its own layout");
   var sent=back.Cues[0].Actions.Where(a=>a.Kind==ActionKind.SendDevice).Select(a=>home.DeviceCommands!.Single(c=>c.Id==Guid.Parse(a.Argument!))).ToArray();need(sent.Length==2&&sent.All(c=>c.Host=="Desk MIDI")&&sent[0].Payload=="note 3 60 100"&&sent[1].Payload=="note 1 5 0","MIDI notes keep device, channel, note and velocity");
   need(home.MediaPlaylists!.Any(m=>m.Effects&&Path.GetFileName(m.Items[0].Path)=="hit.wav")&&home.MediaProfiles!.Any(m=>Path.GetFileName(m.Path)=="song.mp3"&&m is {InSeconds:1,OutSeconds:30,Volume:.8,FadeOut:3}),"a sound effect stays an effect, and a song keeps its trim, volume and fade");
   var line=home.Timelines![^1];var ready=TimelineCompiler.Compile(home,line);need(line is {Duration:42,Loop:true}&&ready.Events.Select(e=>(e.At,e.TakeIndex)).SequenceEqual([(0,(int?)null),(1.5,0),(20,1)])&&ready.Events[0].Actions.Single().Kind==ActionKind.StartMediaPlaylist&&home.Playlists.Single(l=>l.Id==line.Playlist).Entries.Single().PresentationId==back.Id,"a presentation's timeline comes back, ready to run in its own playlist");
   // Into a workspace without those screens, with its own settings for nothing yet: named, never guessed.
   notes=[];home=bring(demo,notes,out back);need(back.Cues[0].Actions.All(a=>a.Kind!=ActionKind.SetStage)&&notes.Count(n=>n.Contains("stage screen"))==2,"layouts for unknown stage screens are named and left out");
   notes=[];var own=new MediaProfile(home.MediaProfiles!.Single(x=>Path.GetFileName(x.Path)=="walk.mp4").Path,Volume:.1);home=bring(demo with{MediaPaths=[..demo.MediaPaths??[],own.Path],MediaProfiles=[own]},notes,out back);need(home.MediaProfiles!.Contains(own)&&notes.Any(n=>n.Contains("already has other playback settings")),"playback settings the church already made are kept");
   need(DirectAudioRoute.Tempo(1).Length==0&&DirectAudioRoute.Tempo(4)[1]=="atempo=2,atempo=2"&&DirectAudioRoute.Tempo(.25)[1]=="atempo=0.5,atempo=0.5"&&DirectAudioRoute.Tempo(1.5)[1]=="atempo=1.5","speed steps for a chosen sound output");
  }finally{Directory.Delete(folder,true);}
 }
}
