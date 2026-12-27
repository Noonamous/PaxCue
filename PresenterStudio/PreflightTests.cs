using System.IO;
using Studio.Core;
namespace PresenterStudio;
public static class PreflightTests{
 public static void Run(Action<bool,string> need){
  var folder=Path.Combine(VerificationFiles.Folder,"Readiness-proof-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  string bad=Path.Combine(folder,"broken.png"),empty=Path.Combine(folder,"empty.wav"),missing=Path.Combine(folder,"linked-missing.png"),unused=Path.Combine(folder,"unused.wav");
  File.WriteAllText(bad,"This is not a raster");File.WriteAllBytes(empty,[]);
  var d=Workspace.Demo();var p=d.Library[0];var c=p.Cues[2];
  var deck=new MediaPlaylist(Guid.NewGuid(),"Fixture audio",true,false,[new(Guid.NewGuid(),empty)]);
  var nextDeck=new MediaPlaylist(Guid.NewGuid(),"Fixture visual",false,false,[new(Guid.NewGuid(),missing)]);
  var a=new CueAction(ActionKind.StartMediaPlaylist,Argument:deck.Id.ToString());
  var b=new CueAction(ActionKind.StartMediaPlaylist,Argument:nextDeck.Id.ToString());
  var t=c.Visual.Elements[0] with{TextStyles=[new TextStyleSpan(0,3,new(Font:"MissingFixtureTypeface"))]};
  var cue=c with{Visual=c.Visual with{Elements=[t,new Element(Guid.NewGuid(),ShapeType.Image,bad,20,20,100,100)]},Actions=[a]};
  var orphan=new Cue(Guid.NewGuid(),"Unused orphan",new Scene("Unused",[new Element(Guid.NewGuid(),ShapeType.Image,Path.Combine(folder,"orphan.png"),0,0,100,100)]),[]);
  p=p with{Cues=p.Cues.Select(x=>x.Id==c.Id?cue:x).Append(orphan).ToArray()};
  d=d with{Library=d.Library.Select(x=>x.Id==p.Id?p:x).ToArray(),MediaPaths=[empty,missing,unused],MediaPlaylists=[deck,nextDeck],MediaProfiles=[new(empty,Markers:[new(Guid.NewGuid(),0,[b],"Start visual")]),new(missing,Markers:[new(Guid.NewGuid(),0,[a],"Cycle to audio")])],Displays=[new(Guid.NewGuid(),"Missing physical",false,"ABSENT"),new(Guid.NewGuid(),"Duplicate physical",false,"ABSENT")]};
  d.Validate();
  var current=PreflightReport.Analyze(d,[],["Segoe UI"],DateTimeOffset.Now,d.Playlists[0].Id);
  need(current.Any(i=>i.MediaPath==bad&&i.Area=="Media file"&&i.CueId==c.Id&&i.Detail.Contains("#3, #5")),"corrupt raster locates repeated cue positions once");
  need(current.Any(i=>i.MediaPath==empty&&i.Detail.Contains("empty file")&&i.CueId==c.Id)&&current.Any(i=>i.MediaPath==missing&&i.Area=="Missing media"&&i.CueId==c.Id),"cue-linked deck and recursive marker action media checked");
  need(current.Count(i=>i.MediaPath==empty)==1&&current.Count(i=>i.MediaPath==missing)==1,"cyclic media dependencies stop after one check per cue");
  need(current.Any(i=>i.Area=="Font"&&i.Detail.Contains("MissingFixtureTypeface")&&i.PresentationId==p.Id&&i.CueId==c.Id),"uninstalled mixed-run font locates exact cue");
  need(current.All(i=>i.MediaPath!=unused&&i.CueId!=orphan.Id)&&current.Any(i=>i.Area=="Rehearsal"&&i.Detail.Contains("unrelated library cues")),"current playlist scope excludes unused orphan and bin media explicitly");
  var all=PreflightReport.Analyze(d,[],["Segoe UI"],DateTimeOffset.Now);
  need(all.Any(i=>i.MediaPath==unused)&&all.Any(i=>i.CueId==orphan.Id),"whole workspace includes unused missing assets");
  need(current.Any(i=>i.Area=="Screen"&&i.Detail.Contains("Duplicate physical"))&&current.Count(i=>i.Area=="Screen"&&i.Detail.Contains("non-primary"))==2,"venue display assignments guarded in either scope");
  need(PreflightReport.Analyze(d,[],[],DateTimeOffset.Now,Guid.NewGuid()).Single().Area=="Playlist","removed scope fails closed");
  var engine=new Engine(d);engine.Take(0);var live=engine.State;PreflightReport.Analyze(d,[],["Segoe UI"],DateTimeOffset.Now,d.Playlists[0].Id);need(engine.State==live,"readiness analysis does not take cues or execute media markers");
 }
}
