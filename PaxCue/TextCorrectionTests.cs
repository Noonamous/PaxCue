using Studio.Core;
namespace PresenterStudio;
public static class TextCorrectionTests{
 public static void Run(Action<bool,string> need){
  var doc=Workspace.Demo();var p=doc.Library[0];var cue=p.Cues[0];
  var t=new Element(Guid.NewGuid(),ShapeType.Text,"red red hymn redbird RED",100,100,1720,400,Chords:[new(4,7,"G"),new(8,12,"D/F#")],TextStyles:[new(0,7,new(Color:"#00FF00")),new(8,4,new(Bold:true))]);
  var locked=t with{Id=Guid.NewGuid(),Value="red",Chords=null,TextStyles=null,Locked=true};var dynamic=t with{Id=Guid.NewGuid(),Value="red",Chords=null,TextStyles=null,Binding="Stage message"};
  var nextCue=cue with{Visual=cue.Visual with{Elements=[t,locked,dynamic]},Notes="red private",Actions=[new CueAction(ActionKind.SetStageMessage,Argument:"red")]};
  var next=p with{Cues=p.Cues.Select(c=>c.Id==cue.Id?nextCue:c).ToArray()};doc=doc with{Library=doc.Library.Select(x=>x.Id==p.Id?next:x).ToArray()};
  var plan=TextCorrection.Plan(doc,[p.Id,p.Id],new("red","blue",WholeWord:true));var edited=plan.Revised.Library[0].Cues[0].Visual.Elements[0];
  need(plan.Rows.Length==1&&plan.Replaced==2&&plan.Skipped==2&&edited.Value=="blue red hymn redbird blue","whole-word case-insensitive corrections with repeated presentation deduplication");
  need(edited.Chords!.SequenceEqual(new ChordMark[]{new(5,8,"G"),new(9,13,"D/F#")}),"protected existing chords shift exactly with earlier replacements");
  need(edited.TextStyles!.SequenceEqual(new TextStyleSpan[]{new(0,8,new(Color:"#00FF00")),new(9,4,new(Bold:true))}),"rich-text spans preserve styling and shift unrelated ranges");
  var after=plan.Revised.Library[0].Cues[0];
  need(after.Visual.Elements[1]==locked&&after.Visual.Elements[2]==dynamic&&after.Notes==nextCue.Notes&&after.Actions.SequenceEqual(nextCue.Actions)&&after.Id==cue.Id&&plan.Revised.Playlists.SequenceEqual(doc.Playlists)&&plan.Revised.Library[0].Arrangements.SequenceEqual(next.Arrangements),"locked and dynamic boxes, notes, actions, cue identity and arrangement unchanged");
  var unchanged=TextCorrection.Plan(doc,[p.Id],new("zz","x"));need(unchanged.Rows.Length==0&&ReferenceEquals(unchanged.Revised,doc),"no matches no draft change");
  var cs=TextCorrection.Plan(doc,[p.Id],new("red","",MatchCase:true,WholeWord:true));need(cs.Replaced==1&&cs.Revised.Library[0].Cues[0].Visual.Elements[0].Chords![0].Start==1,"case-sensitive deletion shifts later chord without rewriting anchor");
  var e2=t with{Value="cat café cat_2 cat😀 cat",Chords=[new(0,0,"A")],TextStyles=null};var unicodeCue=nextCue with{Visual=nextCue.Visual with{Elements=[e2]}};var unicode=doc with{Library=doc.Library.Select(x=>x.Id==p.Id?x with{Cues=x.Cues.Select(c=>c.Id==cue.Id?unicodeCue:c).ToArray()}:x).ToArray()};
  var u=TextCorrection.Plan(unicode,[p.Id],new("cat","dog",WholeWord:true));need(u.Replaced==2&&u.Skipped==1&&u.Revised.Library[0].Cues[0].Visual.Elements[0].Value=="cat café cat_2 dog😀 dog","Unicode word boundaries and zero-length chord anchor protected");
  bool invalid=false;try{TextCorrection.Plan(doc,[p.Id],new("", "x"));}catch(System.IO.InvalidDataException){invalid=true;}need(invalid,"empty search rejected");
  var engine=new Engine(doc);engine.Take(0);var live=engine.State;engine.LoadDraft(plan.Revised,doc.Playlists[0].Id);need(engine.State==live,"previewed correction leaves live snapshot unchanged");
 }
}
