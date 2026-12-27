using Studio.Core;
using System.IO;
namespace PresenterStudio;
public static class SlideStyleTests{
 public static void Run(Action<bool,string> need){
  var model=new Element(Guid.NewGuid(),ShapeType.Text,"source",100,200,1300,400,"#FFAA33",90,"Left",.8,"Arial",true,true,15,Animation:"Fade in",AnimationSeconds:2,Decoration:new Decoration(OutlineColor:"#222222",OutlineWidth:3));
  var source=new Cue(Guid.NewGuid(),"Source",new Scene("Source",[model],"#234567",new BackgroundEffect("#112233")),[],"Source note");
  var lyric=new Element(Guid.NewGuid(),ShapeType.Text,"Test song",40,50,500,200,Chords:[new(0,4,"G")],TextStyles:[new(0,4,new TextRunStyle(Bold:true))]);
  var graphic=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,300,250);
  var target=new Cue(Guid.NewGuid(),"Target",new Scene("Target",[lyric,graphic],"#000000"),[new CueAction(ActionKind.StartTimer,Seconds:30)],"Private note",TransitionKind.WipeLeft,1.5,"A");
  var locked=target with{Id=Guid.NewGuid(),Name="Locked",Visual=target.Visual with{Elements=[lyric with{Locked=true},graphic]}};
  var grouped=target with{Id=Guid.NewGuid(),Name="Grouped",Visual=ObjectGroups.Mark(target.Visual,[lyric.Id,graphic.Id],"Group")};
  var ambiguous=target with{Id=Guid.NewGuid(),Name="Ambiguous",Visual=target.Visual with{Elements=[lyric,graphic,lyric with{Id=Guid.NewGuid(),Value="Two boxes",Chords=null,TextStyles=null}]}};
  var group=new Group(Guid.NewGuid(),"Verse","#333333",[source.Id,target.Id,locked.Id,grouped.Id,ambiguous.Id]);
  var p=new Presentation(Guid.NewGuid(),"Song",[source,target,locked,grouped,ambiguous],[group],[new(Guid.NewGuid(),"Repeat",[group.Id,group.Id])]);
  var plan=SlideStyleTransfer.Plan(p,source.Id,model.Id,[target.Id,target.Id,locked.Id,grouped.Id,ambiguous.Id,source.Id],new(true,true,false,true));
  var t=plan.Revised.Cues[1];var edited=t.Visual.Elements[0];
  need(plan.Changed==2&&plan.Slides.Length==4&&ReferenceEquals(plan.Revised.Cues[0],source)&&plan.Revised.Arrangements==p.Arrangements,"style transfer deduplicates repeated target, excludes source, preserves arrangement");
  need(edited.Font==model.Font&&edited.Color==model.Color&&edited.Decoration==model.Decoration&&edited.Opacity==model.Opacity&&edited.Size==model.Size&&edited.X==model.X&&edited.Rotation==model.Rotation&&edited.Animation==model.Animation,"style geometry animation transfer matches source");
  need(edited.Id==lyric.Id&&edited.Value==lyric.Value&&edited.Chords==lyric.Chords&&edited.TextStyles==lyric.TextStyles&&t.Visual.Elements[1]==graphic&&t.Notes==target.Notes&&t.Actions==target.Actions&&t.Hotkey==target.Hotkey&&t.Transition==target.Transition,"style transfer preserves lyrics, chord indices, spans, identity, other objects and cue properties");
  need(ReferenceEquals(plan.Revised.Cues[2],locked)&&plan.Slides[1].Status.Contains("locked")&&ReferenceEquals(plan.Revised.Cues[4],ambiguous)&&plan.Slides[3].Status.Contains("box count"),"locked and ambiguous skipped explicitly");
  var groupedResult=plan.Revised.Cues[3].Visual.Elements[0];need(groupedResult.X==lyric.X&&groupedResult.ObjectGroup==grouped.Visual.Elements[0].ObjectGroup&&groupedResult.Color==model.Color&&plan.Slides[2].Status.Contains("Geometry skipped"),"geometry cannot break grouped arrangement");
  var bgOnly=SlideStyleTransfer.Plan(p,source.Id,model.Id,[locked.Id,ambiguous.Id],new(false,false,true));need(bgOnly.Changed==2&&bgOnly.Revised.Cues[2].Visual.BackgroundEffect==source.Visual.BackgroundEffect&&bgOnly.Revised.Cues[2].Visual.Elements==locked.Visual.Elements,"background-only copy never edits locked elements");
  var clear=SlideStyleTransfer.Plan(p,source.Id,model.Id,[target.Id],new(ClearMixedStyles:true));need(clear.Revised.Cues[1].Visual.Elements[0].TextStyles==null&&lyric.TextStyles!=null,"clear overrides explicitly and only in revised scene");
  var equal=SlideStyleTransfer.Plan(plan.Revised,source.Id,model.Id,[target.Id],new(true,true,false,true));need(equal.Changed==0&&ReferenceEquals(equal.Revised,plan.Revised),"no-op transfer leaves presentation identity intact");
  var multi=p with{Cues=[source with{Visual=source.Visual with{Elements=[model with{Id=Guid.NewGuid()},model]}},target,locked,grouped,ambiguous]};
  var ordinal=SlideStyleTransfer.Plan(multi,source.Id,model.Id,[target.Id,ambiguous.Id],new(Match:TextBoxMatch.SameOrdinal));need(ordinal.Changed==1&&ordinal.Revised.Cues[4].Visual.Elements[0]==lyric&&ordinal.Revised.Cues[4].Visual.Elements[2].Color==model.Color,"explicit ordinal match requires equal box count and changes only corresponding box");
  bool reject(Action f){try{f();return false;}catch(InvalidDataException){return true;}}
  need(reject(()=>SlideStyleTransfer.Plan(p,source.Id,model.Id,[source.Id],new()))&&reject(()=>SlideStyleTransfer.Plan(p,source.Id,model.Id,[Guid.NewGuid()],new()))&&reject(()=>SlideStyleTransfer.Plan(p,source.Id,model.Id,[target.Id],new(false,false,false,false))),"invalid target or empty operation rejected");
  // Use the regular demo workspace with original library for live-isolation checks; apply a modified first cue in draft.
  var demo=Workspace.Demo();var engine=new Engine(demo);engine.Take(0);var live=engine.State;var first=demo.Library[0];var firstCue=first.Cues[0];var firstText=SlideStyleTransfer.TextBoxes(firstCue.Visual)[0];
  var sourceEdited=firstCue with{Visual=firstCue.Visual with{Elements=firstCue.Visual.Elements.Select(e=>e.Id==firstText.Id?e with{Color="#FFD000"}:e).ToArray()}};
  var editedPresentation=first with{Cues=first.Cues.Select(c=>c.Id==firstCue.Id?sourceEdited:c).ToArray()};var draftPlan=SlideStyleTransfer.Plan(editedPresentation,firstCue.Id,firstText.Id,first.Cues.Skip(1).Select(c=>c.Id),new());
  var draft=demo with{Library=demo.Library.Select(x=>x.Id==first.Id?draftPlan.Revised:x).ToArray()};engine.LoadDraft(draft,demo.Playlists[0].Id);need(ReferenceEquals(engine.State,live),"batch style commit does not change already live slide");
 }
}