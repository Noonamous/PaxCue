using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
// Choosing several slides at once. Ctrl+click adds, Shift+click chooses a run, Escape lets go.
// Choosing never takes a slide; each command on the chosen slides is one undo step.
public partial class MainWindow{
 readonly HashSet<CueKey> chosenSlides=[];int chosenAnchor=-1;
 bool Chosen(CueCard c)=>chosenSlides.Contains(KeyOf(c.Cue));
 Occurrence[] ChosenSlides(){if(chosenSlides.Count==0)return [];var all=engine.Sequence.Where(o=>chosenSlides.Contains(KeyOf(o))).ToArray();if(all.Length!=chosenSlides.Count){chosenSlides.Clear();foreach(var o in all)chosenSlides.Add(KeyOf(o));}return all;}
 void ShowChosen(){foreach(CueCard c in cueCards)StyleCard(c,engine.State);int n=ChosenSlides().Length;state.Text=n==0?"No slides chosen.":n==1?"1 slide chosen. Right-click for commands, Esc to let go.":$"{n} slides chosen. Right-click for commands, Esc to let go.";}
 bool ClearChosen(){if(chosenSlides.Count==0)return false;chosenSlides.Clear();chosenAnchor=-1;ShowChosen();return true;}
 void ChooseSlide(int index,bool range){
  if(index<0||index>=engine.Sequence.Count)return;int from=chosenAnchor>=0&&chosenAnchor<engine.Sequence.Count?chosenAnchor:engine.Cursor>=0?engine.Cursor:index;
  if(range){chosenSlides.Clear();for(int i=Math.Min(from,index);i<=Math.Max(from,index);i++)chosenSlides.Add(KeyOf(engine.Sequence[i]));chosenAnchor=from;}
  else{var key=KeyOf(engine.Sequence[index]);if(!chosenSlides.Remove(key))chosenSlides.Add(key);chosenAnchor=index;}
  ShowChosen();
 }
 void EditMany(Occurrence[] slides,Func<Presentation,Guid[],Presentation> change,string done){
  var by=slides.GroupBy(o=>o.Presentation).ToDictionary(g=>g.Key,g=>g.Select(o=>o.CueId).Distinct().ToArray());
  Rebase(doc with{Library=doc.Library.Select(p=>by.TryGetValue(p.Id,out var ids)?change(p,ids):p).ToArray()});state.Text=done;
 }
 void FillManyMenu(ContextMenu menu,Occurrence[] slides){
  menu.Items.Clear();int n=slides.Select(o=>(o.Presentation,o.CueId)).Distinct().Count();string what=n==1?"1 slide":n+" slides";var cues=slides.Select(CueOf).ToArray();var first=cues[0];double speed=first.TransitionSeconds>0?first.TransitionSeconds:.6;
  menu.Items.Add(Caption(what+" chosen"));
  menu.Items.Add(Item("Turn off",()=>EditMany(slides,(p,ids)=>SlideEdits.Enable(p,ids,false),what+" turned off.")));menu.Items.Add(Item("Turn on",()=>EditMany(slides,(p,ids)=>SlideEdits.Enable(p,ids,true),what+" turned on.")));menu.Items.Add(new Separator());
  menu.Items.Add(Sub("Theme",(doc.Themes??[]).Concat(ThemeCatalog.All.Select(x=>x.Look)).Select(t=>(object)Item(t.Name,()=>EditMany(slides,(p,ids)=>SlideEdits.Style(p,ids,t),t.Name+" applied to "+what+".")))));
  menu.Items.Add(Sub("Transition",TransitionNames.Select(t=>(object)Item(t,()=>EditMany(slides,(p,ids)=>SetTransition(p,ids,t,speed),t+" set on "+what+".")))));
  menu.Items.Add(Sub("Text animation",Motions.Names.Select(a=>(object)Item(a,()=>EditMany(slides,(p,ids)=>SlideEdits.Animate(p,ids,a,1),a+" set on "+what+".")))));
  menu.Items.Add(Sub("How words leave",Motions.Exits.Select(a=>(object)Item(a,()=>EditMany(slides,(p,ids)=>SlideEdits.Leave(p,ids,a,.6),a+" set on "+what+".")))));
  menu.Items.Add(Sub("Keep words moving",Motions.Loops.Select(a=>(object)Item(a,()=>EditMany(slides,(p,ids)=>SlideEdits.Repeat(p,ids,a,4),a+" set on "+what+".")))));
  menu.Items.Add(Item("Show one line at a time",()=>EditMany(slides,(p,ids)=>SlideEdits.LineByLine(p,ids,true),"Next brings on one line at a time on "+what+".")));var paste=Item("Paste look",()=>EditMany(slides,(p,ids)=>SlideEdits.Style(p,ids,copiedLook!),"Look pasted on "+what+"."));paste.IsEnabled=copiedLook!=null;
#if !MAC
  if(!paste.IsEnabled)paste.ToolTip=T("Copy a look from a slide first.");
#endif
  menu.Items.Add(paste);menu.Items.Add(new Separator());
  menu.Items.Add(Item("Remove "+what+"…",()=>RemoveSlides(slides),key:"Delete"));menu.Items.Add(Item("Let go of these slides",()=>ClearChosen(),key:"Esc"));
 }
 void RemoveSlides(Occurrence[] slides){
  int n=slides.Select(o=>(o.Presentation,o.CueId)).Distinct().Count();if(n==0)return;
  if(!verify&&MessageBox.Show(this,$"Remove {n} chosen slide{(n==1?"":"s")} from the draft, everywhere they are used? What is live now does not change, and Undo brings them back.","Remove slides",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  if(!verify&&recovery!=null&&!FlushRecovery(true))throw new InvalidOperationException("Could not save a recovery copy first. Save the workspace and try again.");
  chosenSlides.Clear();EditMany(slides,SlideEdits.Remove,n==1?"Removed 1 slide.":$"Removed {n} slides.");
 }
}
