using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Smaller windows and helpers for slide defaults, screen masks, message blanks and one stage screen at a time.
public partial class MainWindow{
 sealed record NoChoice(string Name);sealed record StageChoice(Guid? Id,string Name);

 // ---- Transitions -----------------------------------------------------------------------
 // The first name means the slide leaves the choice to its presentation, and then to the show.
 static readonly string[] TransitionNames=["Use the default",..Motions.Transitions.Select(t=>t.Name)];
 static string TransitionName(Cue c)=>c.Transition==TransitionKind.Cut&&!c.HardCut?TransitionNames[0]:Motions.Label(c.Transition);
 static Cue WithTransition(Cue c,string name){int i=Array.IndexOf(TransitionNames,name);return i<=0?c with{Transition=TransitionKind.Cut,HardCut=false}:c with{Transition=Motions.Transitions[i-1].Kind,HardCut=Motions.Transitions[i-1].Kind==TransitionKind.Cut};}
 static Presentation SetTransition(Presentation p,Guid[] ids,string name,double seconds){int i=Array.IndexOf(TransitionNames,name);return i<=0?SlideEdits.DefaultTransition(p,ids):SlideEdits.Transition(p,ids,Motions.Transitions[i-1].Kind,seconds);}
 void DefaultTransitionPanel(){
  RequireEditing();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Default transition",panel,470,430);var song=Selected;
  (ComboBox Kind,TextBox Seconds) row(string heading,SlideTransition? now,string none){
   var names=new[]{none}.Concat(Motions.Transitions.Select(t=>t.Name)).ToArray();
   var k=new ComboBox{ItemsSource=names,SelectedItem=now==null?none:Motions.Label(now.Kind)};
   var s=new TextBox{Text=(now?.Seconds??.6).ToString("0.##",CultureInfo.InvariantCulture)};
   panel.Children.Add(ProductionPair(heading,k,"Seconds",s,88));
   ProductionField(k,heading,"Used by every slide that does not choose its own transition. A slide set to Cut always cuts.");
   ProductionField(s,heading+" seconds","Enter 0 to 10 seconds.");
   void sync()=>s.IsEnabled=k.SelectedIndex>0;
   k.SelectionChanged+=(_,_)=>sync();sync();return(k,s);
  }
  var show=row("Whole show",doc.Transition,"Cut");var own=song==null?default:row("Only "+song.Title,song.Transition,"Same as the show");var hint=ProductionStatus("",Warn);panel.Children.Add(hint);
  SlideTransition? read((ComboBox Kind,TextBox Seconds) r){if(r.Kind.SelectedIndex<=0)return null;var t=new SlideTransition(Motions.Transitions[r.Kind.SelectedIndex-1].Kind,double.Parse(r.Seconds.Text,CultureInfo.InvariantCulture));return t.Valid?t:throw new InvalidDataException("Enter 0 to 10 seconds.");}
  var ok=Primary(Mini("Save",()=>{try{var next=doc with{Transition=read(show)};if(song!=null){var t=read(own);next=next with{Library=next.Library.Select(p=>p.Id==song.Id?p with{Transition=t}:p).ToArray()};}Rebase(next);w.Close();state.Text="Default transition saved. It is used from the next slide you take.";}catch(Exception e){hint.Text=e.Message;}},"Save the default transition"));var actions=ProductionActions(Mini("Cancel",w.Close),ok);actions.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(actions);
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }

 // ---- Masks -----------------------------------------------------------------------------
 // Looks keep copies of their masks and themes. Saving one again updates every look that uses it.
 Look[] LooksWith(Theme t)=>doc.Looks.Select(l=>l.Routes?.Any(r=>r.Theme?.Name==t.Name)==true?l with{Routes=l.Routes.Select(r=>r.Theme?.Name==t.Name?r with{Theme=t}:r).ToArray()}:l).ToArray();
 Look[] LooksWith(StageTemplate m)=>doc.Looks.Select(l=>l.Routes?.Any(r=>r.Mask?.Name==m.Name)==true?l with{Routes=l.Routes.Select(r=>r.Mask?.Name==m.Name?r with{Mask=m}:r).ToArray()}:l).ToArray();
 static StageTemplate MaskOf(string name,params Element[] parts)=>new(name,new Scene(name,parts,"#00000000"));
 static Element MaskPart(ShapeType kind,double x,double y,double w,double h)=>new(Guid.NewGuid(),kind,"",x,y,w,h,"#FFFFFF");
 static StageTemplate[] StarterMasks()=>[MaskOf("Left half",MaskPart(ShapeType.Rectangle,0,0,960,1080)),MaskOf("Right half",MaskPart(ShapeType.Rectangle,960,0,960,1080)),MaskOf("Lower third",MaskPart(ShapeType.Rectangle,0,720,1920,360)),MaskOf("Circle",MaskPart(ShapeType.Ellipse,420,0,1080,1080)),MaskOf("Three panels",MaskPart(ShapeType.Rectangle,0,0,600,1080),MaskPart(ShapeType.Rectangle,660,0,600,1080),MaskPart(ShapeType.Rectangle,1320,0,600,1080)),MaskOf("Soft oval",MaskPart(ShapeType.Ellipse,160,90,1600,900) with{Decoration=new(SoftEdge:120)})];
 void MaskPanel(){
  RequireEditing();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Screen masks",panel,Math.Min(720,SystemParameters.WorkArea.Width),620);
  var list=ProductionField(new ListBox{DisplayMemberPath="Name"},"Masks","Only what you draw in a mask stays visible. Choose a mask for a screen in Looks.");
  var sample=ProductionField(new Surface{Margin=new Thickness(14,0,0,0)},"Preview");
  var split=new Grid{Height=230};split.ColumnDefinitions.Add(new(){Width=new GridLength(205)});split.ColumnDefinitions.Add(new());
  split.Children.Add(list);Grid.SetColumn(sample,1);split.Children.Add(sample);panel.Children.Add(split);
  void refresh(string? pick){list.ItemsSource=doc.Masks??[];list.SelectedItem=list.Items.OfType<StageTemplate>().FirstOrDefault(m=>m.Name==pick)??list.Items.OfType<StageTemplate>().FirstOrDefault();}
  list.SelectionChanged+=(_,_)=>sample.Preview(list.SelectedItem is StageTemplate choice?choice.Layout with{Background="#000000"}:new Scene("None",[],"#000000"));
  void keep(StageTemplate m,string? was=null){Rebase(doc with{Masks=(doc.Masks??[]).Where(x=>x.Name!=m.Name&&x.Name!=was).Append(m).ToArray(),Looks=LooksWith(m)});refresh(m.Name);}
  string free(string n){var used=(doc.Masks??[]).Select(m=>m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);for(int i=1;;i++){var t=i==1?n:n+" "+i;if(!used.Contains(t))return t;}}

  var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};panel.Children.Add(row);
  row.Children.Add(Mini("Edit…",()=>{if(list.SelectedItem is not StageTemplate m)throw new InvalidOperationException("Choose or add a mask first.");var editor=new VisualEditor(this,m.Layout);editor.ShowDialog();if(editor.Result is Scene s)keep(m with{Layout=s});},"Edit this mask"));
  row.Children.Add(Mini("Rename…",()=>{if(list.SelectedItem is not StageTemplate m||Prompt("Mask name",m.Name) is not string n||string.IsNullOrWhiteSpace(n)||n.Trim()==m.Name)return;var next=m with{Name=free(n.Trim())};var looks=doc.Looks.Select(l=>l with{Routes=l.Routes?.Select(r=>r.Mask?.Name==m.Name?r with{Mask=next}:r).ToArray()}).ToArray();Rebase(MaskSteps.Rename(doc,m.Name,next.Name) with{Masks=(doc.Masks??[]).Select(x=>x.Name==m.Name?next:x).ToArray(),Looks=looks});refresh(next.Name);},"Rename this mask"));
  row.Children.Add(Mini("Remove",()=>{if(list.SelectedItem is not StageTemplate m)return;if(doc.Looks.Any(l=>l.Routes?.Any(r=>r.Mask?.Name==m.Name)==true))throw new InvalidOperationException("A look still uses this mask. Choose another mask there first.");if(MaskSteps.Uses(doc,m.Name))throw new InvalidOperationException("A slide or macro still uses this mask. Remove that step first.");Rebase(doc with{Masks=(doc.Masks??[]).Where(x=>x.Name!=m.Name).ToArray()});refresh(null);},"Remove this mask"));
  void syncMask(){foreach(var button in row.Children.OfType<Button>())button.IsEnabled=list.SelectedItem is StageTemplate;}
  list.SelectionChanged+=(_,_)=>syncMask();
  panel.Children.Add(Heading("Start with a shape"));var starts=new WrapPanel();panel.Children.Add(starts);
  foreach(var m in StarterMasks())starts.Children.Add(Mini(m.Name,()=>keep(m with{Name=free(m.Name)}),"Add the mask "+m.Name));
  var footer=ProductionActions(Mini("Close",w.Close),Primary(Mini("Looks…",()=>{w.Close();OpenLookMatrix();})));
  footer.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(footer);syncMask();
  w.Closed+=(_,_)=>sample.StopRenderingTimers();refresh(null);if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }

 // ---- One stage screen at a time ----------------------------------------------------------
 readonly StackPanel stageScreenRows=new();readonly List<(Guid Id,ComboBox Box)> stageBoxes=[];
 void BuildStageScreens(){
  stageScreenRows.Children.Clear();stageBoxes.Clear();var names=StageLayouts.Names(doc);
  foreach(var d in (doc.Displays??[]).Where(d=>d.Stage&&d.Enabled&&d.StageLayout==null)){
   var g=new Grid{Margin=new Thickness(0,0,0,4)};g.ColumnDefinitions.Add(new(){Width=new GridLength(92)});g.ColumnDefinitions.Add(new());var label=Small(d.Name,12,TextMain);label.ToolTip=d.Name;g.Children.Add(label);var box=new ComboBox{ItemsSource=names,ToolTip="Layout on "+d.Name+" only"};AutomationProperties.SetName(box,"Stage layout on "+d.Name);Grid.SetColumn(box,1);g.Children.Add(box);
   box.SelectionChanged+=(_,_)=>{if(!refreshing&&box.SelectedItem is string l)Attempt(()=>engine.Execute(new CueAction(ActionKind.SetStage,Argument:l,Screen:d.Id)));};stageBoxes.Add((d.Id,box));stageScreenRows.Children.Add(g);
  }
  // With one screen the main chooser already does this.
  stageScreenRows.Visibility=stageBoxes.Count>1?Visibility.Visible:Visibility.Collapsed;SyncStageScreens(engine.State);
 }
 void SyncStageScreens(Snapshot s){var was=refreshing;refreshing=true;try{foreach(var (id,box) in stageBoxes){var now=(s.StageScreens??[]).FirstOrDefault(x=>x.Display==id)?.Layout??s.StageLayout;if(!Equals(box.SelectedItem,now)&&box.Items.Contains(now))box.SelectedItem=now;}}finally{refreshing=was;}}

 // ---- Message blanks ----------------------------------------------------------------------
 readonly Dictionary<Guid,(string Name,TextBox Box)[]> blankBoxes=[];
 void AddBlanks(StackPanel rows,OverlayTemplate o){
  var names=MessageFields.Names(o.Visual);if(names.Length==0){blankBoxes.Remove(o.Id);return;}var was=blankBoxes.GetValueOrDefault(o.Id)?.ToDictionary(x=>x.Name,x=>x.Box.Text)??[];
  var made=new List<(string,TextBox)>();foreach(var n in names){var g=new Grid{Margin=new Thickness(10,0,0,4)};g.ColumnDefinitions.Add(new(){Width=new GridLength(88)});g.ColumnDefinitions.Add(new());var label=Small(n,12);label.ToolTip=n;g.Children.Add(label);var box=new TextBox{MaxLength=300,Text=was.GetValueOrDefault(n,"")};AutomationProperties.SetName(box,o.Name+", "+n);Grid.SetColumn(box,1);g.Children.Add(box);box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){if(!e.IsRepeat)Attempt(()=>ShowWithBlanks(o));e.Handled=true;}};rows.Children.Add(g);made.Add((n,box));}
  blankBoxes[o.Id]=[..made];
 }
 static string[] Filled(IEnumerable<(string Name,TextBox Box)> boxes)=>boxes.Select(b=>b.Name+"="+b.Box.Text.Trim()).ToArray();
 void ShowWithBlanks(OverlayTemplate o){
  if(!blankBoxes.TryGetValue(o.Id,out var boxes)){ShowOverlayManually(o);return;}
  if(boxes.FirstOrDefault(b=>b.Box.Text.Trim()=="") is {Box:TextBox empty} missing){
   empty.Focus();throw new InvalidDataException("Fill in "+missing.Name+" first.");
  }
  var values=Filled(boxes);
  if(o.ClearToLogo){ShowOverlayManually(o,values);return;}
  engine.Execute(new CueAction(ActionKind.ShowOverlay,Argument:o.Id.ToString(),Fields:values));
 }
 void ShowOverlayManually(OverlayTemplate o,string[]? values=null){
  if(o.ClearToLogo){
   if(!ConfirmClearToLogo(this,o)||!ReferenceEquals(doc.Overlays?.FirstOrDefault(x=>x.Id==o.Id),o))return;
   if(values!=null)o=o with{Visual=MessageFields.Fill(o.Visual,values)};
  }
  TriggerOverlay(o);
 }
 void ToggleOverlay(OverlayTemplate o){
  if(blankBoxes.ContainsKey(o.Id)&&(o.ClearToLogo||!(engine.State.ActiveOverlays??[]).Any(x=>x.Id==o.Id)))ShowWithBlanks(o);
  else ShowOverlayManually(o);
 }
 string[]? AskBlanks(OverlayTemplate o){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog(o.Name,panel,430,Math.Min(620,190+MessageFields.Names(o.Visual).Length*62));var boxes=MessageFields.Names(o.Visual).Select(n=>{panel.Children.Add(Label(n));var b=new TextBox{MaxLength=300};AutomationProperties.SetName(b,n);panel.Children.Add(b);return(n,b);}).ToArray();string[]? result=null;
  var ok=Primary(Mini("Add",()=>{if(boxes.Any(x=>string.IsNullOrWhiteSpace(x.b.Text)))return;result=Filled(boxes);w.Close();}));ok.IsDefault=true;
  void validate()=>ok.IsEnabled=boxes.All(x=>!string.IsNullOrWhiteSpace(x.b.Text));
  foreach(var (_,box) in boxes)box.TextChanged+=(_,_)=>validate();validate();
  panel.Children.Add(ProductionActions(Mini("Cancel",w.Close),ok));w.ShowDialog();return result;
 }
}
