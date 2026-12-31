using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// The slide right-click menu, quick edit, and the window that previews transitions and text animation.
// Every command is one undo step on the draft; only "Take slide" reaches the live program.
public partial class MainWindow{
 Theme? copiedLook;Window? quickEditWindow,motionWindow;
 Presentation SongOf(Occurrence o)=>doc.Library.FirstOrDefault(p=>p.Id==o.Presentation)??throw new InvalidOperationException("That presentation is no longer in the library.");
 Cue CueOf(Occurrence o)=>SongOf(o).Cues.FirstOrDefault(c=>c.Id==o.CueId)??throw new InvalidOperationException("That slide is no longer in the presentation.");
 void Edit(Occurrence o,Func<Presentation,Presentation> change,string? done=null){Rebase(doc with{Library=doc.Library.Select(p=>p.Id==o.Presentation?change(SongOf(o)):p).ToArray()});if(done!=null){state.Text=done;state.Foreground=TextMuted;}}
 static readonly (string Name,string Color)[] LabelColors=[("Blue","#3972BD"),("Purple","#7A5BB5"),("Pink","#C2487A"),("Red","#B5523F"),("Orange","#D19B43"),("Green","#4B8C6B"),("Teal","#2F8F8F"),("Gray","#5F7185")];
 MenuItem Item(string text,Action run,bool on=false,string key=""){var m=new MenuItem{Header=text,IsChecked=on,InputGestureText=key};AutomationProperties.SetName(m,text);m.Click+=(s,e)=>{e.Handled=true;Attempt(run);};return m;}
 static MenuItem Sub(string text,IEnumerable<object> items,string empty="None saved yet"){var m=new MenuItem{Header=text};AutomationProperties.SetName(m,text);foreach(var i in items)if(i is not Separator||m.Items.Count>0)m.Items.Add(i);if(m.Items.Count==0)m.Items.Add(new MenuItem{Header=empty,IsEnabled=false});return m;}
#if MAC
 static MenuItem Caption(string text)=>new(){Header=new TextBlock{Text=text,Foreground=TextMuted,FontSize=11},IsEnabled=false};
#else
 static MenuItem Caption(string text)=>new(){Header=text,FontSize=12,FontWeight=FontWeights.SemiBold,IsEnabled=false};
#endif
 void FillCardMenu(CueCard card,ContextMenu menu){
  if(ChosenSlides() is {Length:>1} many&&Chosen(card))FillManyMenu(menu,many);
  else FillCueMenu(menu,card.Cue,card.Index);
 }
 void FillCueMenu(ContextMenu menu,Occurrence o,int index){
  menu.Items.Clear();var p=SongOf(o);var c=CueOf(o);var group=p.Groups.Single(g=>g.Id==o.Group);var whole=p.Cues.Select(x=>x.Id).ToArray();Guid[] one=[c.Id];void add(object x)=>menu.Items.Add(x);void line()=>add(new Separator());
  var take=Item("Take slide",()=>{
   if(index<0||index>=engine.Sequence.Count||!ReferenceEquals(engine.Sequence[index],o))
    throw new InvalidOperationException(T("Slides changed. Open the menu again."));
   ManualTake(index);
  });
  // One command tree keeps the same accelerators, active state and hierarchy in both views.
  take.IsEnabled=!c.Disabled;
  var toggle=Item(c.Disabled?"Turn slide on":"Turn slide off",()=>Edit(o,x=>SlideEdits.Enable(x,one,c.Disabled),c.Name+(c.Disabled?" is on again.":" is off. Next and Previous skip it.")));
  var quick=Item("Quick edit words…",()=>QuickEdit(o));
  var edit=Item("Edit slide",()=>EditVisualCue(o));
  var theme=Sub("Theme",ThemeItems(o,c));
  var living=Item("Living background…",()=>LivingPanel(o),c.Visual.BackgroundEffect?.Living!=null);
  var transition=Sub("Transition",TransitionItems(o,c,one,whole));
  var animation=Sub("Text animation",AnimationItems(o,c,one,whole));
  var leave=Sub("How words leave",LeaveItems(o,c,one,whole));
  var repeat=Sub("Keep words moving",RepeatItems(o,c,one));
  bool lines=c.Visual.Elements.Any(e=>e.BuildLines);
  var build=Item("Show one line at a time",()=>Edit(o,x=>SlideEdits.LineByLine(x,one,!lines),lines?"All the words show at once again.":"Next brings on one line at a time."),lines);
  var copy=Item("Copy look",()=>{copiedLook=SlideEdits.LookOf(c.Visual,c.Name+" look")??throw new InvalidOperationException("This slide has no text to copy a look from.");state.Text="Copied the look of "+c.Name+". Paste it on any slide.";});
  var paste=Item("Paste look",()=>Edit(o,x=>SlideEdits.Style(x,one,copiedLook!)));paste.IsEnabled=copiedLook!=null;
  var groups=Sub("Group",GroupItems(o,p,group));
  var inherit=Swatch(Item("Same as the group",()=>Edit(o,x=>SlideEdits.Color(x,one,null)),c.Color==null),null);
  var label=Sub("Label color",new[]{inherit}.Concat(LabelColors.Select(k=>Swatch(Item(k.Name,()=>Edit(o,x=>SlideEdits.Color(x,one,k.Color))),k.Color))));
  var rename=Item("Rename slide…",()=>{if(Prompt("Slide name",c.Name) is string n)Edit(o,x=>SlideEdits.Rename(x,c.Id,n));});
  var key=Item("Hot key…",()=>{if(Prompt("Hot key for this slide (one letter or number, blank for none)",c.Hotkey??"") is string k)Edit(o,x=>SlideEdits.Hotkey(x,c.Id,k));},key:c.Hotkey??"");
  var timing=Item("Go to next automatically…",()=>EditCueTiming(o),c.Follow!=null);
  var actions=Sub("Add action",ActionItems((label,a)=>Edit(o,x=>SlideEdits.AddActions(x,c.Id,a),"Added to this slide: "+label+".")).Prepend(Caption("Runs when the slide is taken")).Concat([new Separator(),Item("All actions and notes…",()=>ActionEditor(o))]));
  var remove=c.Actions.Length==0?null:Sub($"Remove action ({c.Actions.Length})",c.Actions.Select((a,i)=>(object)Item(Describe(a),()=>{
   if(CueOf(o).Actions.ElementAtOrDefault(i)!=a)throw new InvalidOperationException("The actions changed. Open the menu again.");
   Edit(o,x=>SlideEdits.RemoveAction(x,c.Id,i));
  })));
  var duplicate=Item("Duplicate slide",()=>DuplicateSlide(o));
  var up=Item("Move earlier in group",()=>MoveSlide(o,-1));up.IsEnabled=o.CueIndex>0;
  var down=Item("Move later in group",()=>MoveSlide(o,1));down.IsEnabled=o.CueIndex<group.CueIds.Length-1;
  var delete=Item("Remove slide…",()=>DeleteSlide(o));
#if !MAC
  take.Icon=Ui.Glyph("\uE768",14,Ui.Sky);take.FontWeight=FontWeights.SemiBold;
  take.InputGestureText=c.Hotkey??"";
  toggle.Icon=Ui.Glyph(c.Disabled?"\uE7B3":"\uED1A");
  if(!take.IsEnabled)take.ToolTip=T("Turn the slide on to take it.");
  if(!paste.IsEnabled)paste.ToolTip=T("Copy a look from a slide first.");
  if(!up.IsEnabled)up.ToolTip=T("This is the first slide in its group.");
  if(!down.IsEnabled)down.ToolTip=T("This is the last slide in its group.");
  quick.Icon=Ui.Glyph("\uE8D2");edit.Icon=Ui.Glyph("\uE70F");
#endif
  add(take);add(toggle);line();add(quick);
  if(engine.LiveEdit is {} behind&&KeyOf(behind)==KeyOf(o))add(Item(T("Update live slide"),UpdateLiveSlide));
  add(edit);line();
#if MAC
  add(theme);add(living);add(transition);add(animation);add(leave);add(repeat);add(build);add(copy);add(paste);line();
  add(groups);add(label);add(rename);add(key);add(timing);add(actions);if(remove!=null)add(remove);line();
  add(duplicate);add(up);add(down);add(delete);
#else
  var look=Sub(T("Appearance"),[theme,living,new Separator(),copy,paste]);
  var motion=Sub(T("Motion"),[Item("Preview and choose…",()=>MotionPanel(o)),transition,new Separator(),animation,leave,repeat,build]);
  var when=Sub(T("Timing and actions"),[key,timing,new Separator(),actions]);
  if(remove!=null)when.Items.Add(remove);
  var organize=Sub(T("Rename and move"),[rename,up,down]);
  look.Icon=Ui.Glyph("\uE790");motion.Icon=Ui.Glyph("\uE786");when.Icon=Ui.Glyph("\uE823");
  duplicate.Icon=Ui.Glyph("\uE8C8");organize.Icon=Ui.Glyph("\uE8AC");delete.Icon=Ui.Glyph("\uE74D");
  var paletteName=LabelColors.FirstOrDefault(k=>string.Equals(k.Color,c.Color,StringComparison.OrdinalIgnoreCase)).Name;
  AutomationProperties.SetItemStatus(groups,group.Name);
  AutomationProperties.SetItemStatus(label,paletteName??c.Color??T("Group"));
  Swatch(inherit,group.Color);
  if(paletteName!=null)label.Items.OfType<MenuItem>().Single(i=>Equals(i.Header,paletteName)).IsChecked=true;
  else if(c.Color!=null){
   var custom=Swatch(Caption(T("Current color")),c.Color);
   AutomationProperties.SetItemStatus(custom,c.Color);
   custom.IsChecked=true;custom.Opacity=1;custom.ToolTip=T("This slide uses a custom label color.");
   label.Items.Insert(1,custom);
  }
  add(look);add(motion);add(Swatch(groups,group.Color));add(Swatch(label,c.Color??group.Color));add(when);line();
  add(duplicate);add(organize);add(delete);
#endif
 }
 IEnumerable<object> ThemeItems(Occurrence o,Cue c){
  MenuItem theme(Theme t){
   var m=Item(t.Name,()=>Edit(o,p=>SlideEdits.Style(p,[c.Id],t),t.Name+" applied to this slide."));
   var sample=new Border{Width=30,Height=19,CornerRadius=new CornerRadius(2),BorderBrush=Divider,BorderThickness=new Thickness(1),Background=t.ApplyBackground?ToneOr(t.Background,"#000000"):Tone("#5A6B70"),Child=new TextBlock{Text="Aa",FontSize=11,FontFamily=new FontFamily(t.Font),FontWeight=t.Bold?FontWeights.Bold:FontWeights.Normal,Foreground=ToneOr(t.Color,"#FFFFFF"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
#if MAC
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   sample.Margin=new Thickness(0,0,9,0);row.Children.Add(sample);
   row.Children.Add(new TextBlock{Text=t.Name,VerticalAlignment=VerticalAlignment.Center});m.Header=row;
#else
   m.Icon=sample; // Keep theme names in the same ellipsizing text column as other commands.
#endif
   return m;
  }
  yield return Item("Browse all themes…",()=>{SelectSlide(o);OpenThemeGallery();});yield return Item("Use this slide's look on the whole presentation",()=>{var look=SlideEdits.LookOf(CueOf(o).Visual,c.Name)??throw new InvalidOperationException("This slide has no text to copy a look from.");Edit(o,p=>SlideEdits.Style(p,p.Cues.Where(x=>x.Id!=c.Id).Select(x=>x.Id).DefaultIfEmpty(c.Id),look),"Every slide in "+o.Title+" now has this look.");});
  yield return new Separator();if(doc.Themes is {Length:>0} saved)yield return Sub("Saved",saved.Select(t=>t.Slides is {Length:>0} s?Sub(t.Name,new[]{theme(t)}.Concat(s.Select(x=>Item(x.Name,()=>Edit(o,p=>SlideEdits.Style(p,[c.Id],t,x.Name),t.Name+", "+x.Name+" applied to this slide."))))):theme(t)));foreach(var g in ThemeCatalog.All.GroupBy(x=>x.Category))yield return Sub(g.Key,g.Select(x=>theme(x.Look)));
 }
 static readonly double[] TransitionSpeeds=[.3,.6,1,1.5,2,3],AnimationSpeeds=[.5,1,1.5,2,3,5];
 static string Seconds(double s)=>s==1?"1 second":s.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" seconds";
 IEnumerable<object> TransitionItems(Occurrence o,Cue c,Guid[] one,Guid[] whole){
  yield return Item("Preview and choose…",()=>MotionPanel(o));yield return Item("Use on the whole presentation",()=>{var now=CueOf(o);Edit(o,p=>TransitionName(now)==TransitionNames[0]?SlideEdits.DefaultTransition(p,whole):SlideEdits.Transition(p,whole,now.Transition,now.TransitionSeconds),$"{TransitionName(now)} set on every slide in {o.Title}.");});yield return Item("Set the default…",DefaultTransitionPanel);yield return Item(TransitionNames[0],()=>Edit(o,p=>SlideEdits.DefaultTransition(p,one)),TransitionName(c)==TransitionNames[0]);
  yield return Sub("Speed",TransitionSpeeds.Select(s=>(object)Item(Seconds(s),()=>Edit(o,p=>SlideEdits.Transition(p,one,c.Transition,s)),Math.Abs(c.TransitionSeconds-s)<.001)));
  MenuItem pick((TransitionKind Kind,string Name,string Family) t)=>Item(t.Name,()=>Edit(o,p=>SlideEdits.Transition(p,one,t.Kind,c.TransitionSeconds>0?c.TransitionSeconds:.6)),TransitionName(c)==t.Name);
#if MAC
  foreach(var family in Motions.Transitions.GroupBy(t=>t.Family)){yield return new Separator();foreach(var t in family)yield return pick(t);}
#else
  yield return new Separator();
  foreach(var family in Motions.Transitions.GroupBy(t=>t.Family)){
   if(family.Key=="Simple"){foreach(var t in family)yield return pick(t);continue;}
   var options=Sub(T(family.Key),family.Select(pick));
   options.IsChecked=options.Items.OfType<MenuItem>().Any(i=>i.IsChecked);yield return options;
  }
#endif
 }
 IEnumerable<object> AnimationItems(Occurrence o,Cue c,Guid[] one,Guid[] whole){
  var first=c.Visual.Elements.FirstOrDefault(e=>e.Type==ShapeType.Text&&!e.Locked);if(first==null){yield return Caption("This slide has no unlocked text");yield break;}
  yield return Item("Preview and choose…",()=>MotionPanel(o));yield return Item("Use on the whole presentation",()=>Edit(o,p=>SlideEdits.Animate(p,whole,first.Animation,first.AnimationSeconds),(first.Animation=="None"?"No animation":first.Animation)+" set on every slide in "+o.Title+"."));
  yield return Sub("Speed",AnimationSpeeds.Select(s=>(object)Item(Seconds(s),()=>Edit(o,p=>SlideEdits.Animate(p,one,first.Animation,s)),Math.Abs(first.AnimationSeconds-s)<.001)));yield return new Separator();
  MenuItem pick(string n)=>Item(n,()=>Edit(o,p=>SlideEdits.Animate(p,one,n,first.AnimationSeconds)),first.Animation==n);yield return pick("None");foreach(var family in Motions.Names.Skip(1).GroupBy(Motions.Family))yield return Sub(family.Key,family.Select(pick));
 }
 static Element? FirstWords(Cue c)=>c.Visual.Elements.FirstOrDefault(e=>e.Type==ShapeType.Text&&!e.Locked);
 IEnumerable<object> LeaveItems(Occurrence o,Cue c,Guid[] one,Guid[] whole){
  if(FirstWords(c) is not Element e){yield return Caption("This slide has no unlocked text");yield break;}
  yield return Item("Use on the whole presentation",()=>Edit(o,p=>SlideEdits.Leave(p,whole,e.Exit,e.ExitSeconds),"Set on every slide in "+o.Title+"."));yield return Sub("Speed",new[]{.3,.6,1,1.5,2,3}.Select(s=>(object)Item(Seconds(s),()=>Edit(o,p=>SlideEdits.Leave(p,one,e.Exit,s)),Math.Abs(e.ExitSeconds-s)<.001)));yield return new Separator();
  MenuItem pick(string n)=>Item(n,()=>Edit(o,p=>SlideEdits.Leave(p,one,n,e.ExitSeconds)),e.Exit==n);
#if MAC
  foreach(var n in Motions.Exits)yield return pick(n);
#else
  yield return pick("None");
  foreach(var family in Motions.ExitMotions.GroupBy(t=>t.Family)){
   var options=Sub(T(family.Key),family.Select(t=>pick(t.Name)));
   options.IsChecked=options.Items.OfType<MenuItem>().Any(i=>i.IsChecked);yield return options;
  }
#endif
 }
 IEnumerable<object> RepeatItems(Occurrence o,Cue c,Guid[] one){
  if(FirstWords(c) is not Element e){yield return Caption("This slide has no unlocked text");yield break;}
  yield return Sub("Speed",new[]{1d,2,4,6,10,20}.Select(s=>(object)Item(Seconds(s),()=>Edit(o,p=>SlideEdits.Repeat(p,one,e.Loop,s)),Math.Abs(e.LoopSeconds-s)<.001)));yield return new Separator();foreach(var n in Motions.Loops)yield return Item(n,()=>Edit(o,p=>SlideEdits.Repeat(p,one,n,e.LoopSeconds)),e.Loop==n);
 }
 IEnumerable<object> GroupItems(Occurrence o,Presentation p,Group group){
  var start=Sub("Start a new group here",Presets.Select(g=>(object)Swatch(Item(g.Name,()=>NewGroup(o,g.Name)),g.Color)).Append(new Separator()).Append(Item("Other name…",()=>{if(Prompt("Name the new group","Verse") is string n)NewGroup(o,n);})));start.IsEnabled=o.CueIndex>0;if(!start.IsEnabled)start.ToolTip="This slide already starts "+group.Name+".";yield return start;
  var rename=Item("Rename "+group.Name+"…",()=>{if(Prompt("Group name",group.Name) is string n&&!string.IsNullOrWhiteSpace(n))Edit(o,x=>x with{Groups=x.Groups.Select(g=>g.Id==group.Id?g with{Name=n.Trim()}:g).ToArray()});});
#if !MAC
  Swatch(rename,group.Color);
#endif
  yield return rename;
  yield return Sub("Change to",Presets.Select(g=>(object)Swatch(Item(g.Name,()=>Edit(o,x=>x with{Groups=x.Groups.Select(y=>y.Id==group.Id?y with{Name=g.Name,Color=g.Color}:y).ToArray()},group.Name+" is now "+g.Name+".")),g.Color)));yield return Item("Edit the list of groups…",GroupPresetPanel);
  yield return Item("Groups and order…",()=>{SelectSlide(o);themeSlide=null;GroupEditor();});
  var others=p.Groups.Where(g=>g.Id!=group.Id).ToArray();
  if(others.Length==0)yield break;
  MenuItem move(Group g)=>Item(g.Name,()=>Edit(o,x=>SlideEdits.MoveToGroup(x,o.Group,o.CueIndex,g.Id),"Moved to the end of "+g.Name+"."));
  yield return new Separator();
#if MAC
  yield return Caption("Move this slide to");foreach(var g in others)yield return move(g);
#else
  var targets=others.Select(g=>Swatch(move(g),g.Color));
  if(others.Length>5)yield return Sub(T("Move this slide to"),targets);
  else{yield return Caption("Move this slide to");foreach(var target in targets)yield return target;}
#endif
 }
 void NewGroup(Occurrence o,string name)=>Edit(o,p=>SlideEdits.StartGroup(p,o.Group,o.CueIndex,name,GroupPreset.ColorOf(doc,name)),name.Trim()+" starts here.");
 static MenuItem Swatch(MenuItem m,string? color){m.Icon=new Border{Width=13,Height=13,CornerRadius=new CornerRadius(3),Background=color==null?Brushes.Transparent:ToneOr(color,"#5F7185"),BorderBrush=Divider,BorderThickness=new Thickness(color==null?1:0)};return m;}
 // A list that can be chosen from can also be changed from here, so an empty one is never a dead end.
 IEnumerable<object> Manage(params (string Label,Action Open)[] links)=>links.Select(x=>(object)Item(x.Label,()=>{RequireEditing();x.Open();})).Prepend(new Separator());
 IEnumerable<object> ActionItems(Action<string,CueAction[]> add){
  MenuItem act(string label,params CueAction[] a)=>Item(label,()=>add(label,a));
  yield return Sub("Clear",new object[]{act("Clear media",new CueAction(ActionKind.ClearPlanes,Plane.Media)),act("Clear props",new CueAction(ActionKind.ClearPlanes,Plane.Prop)),act("Clear messages",new CueAction(ActionKind.ClearPlanes,Plane.Message)),act("Clear announcements",new CueAction(ActionKind.ClearPlanes,Plane.Announcement)),act("Clear video input",new CueAction(ActionKind.ClearPlanes,Plane.Input)),act("Clear slide",new CueAction(ActionKind.ClearPlanes,Plane.Slide)),Item("Several layers…",()=>PickLayers(p=>add("Clear layers",[new CueAction(ActionKind.ClearPlanes,p)])))}.Concat((doc.ClearProfiles??[]).Select(x=>act(x.Name,new CueAction(ActionKind.ClearProfile,Argument:x.Id.ToString())))).Concat(Manage(("Edit clear groups…",ClearProfilePanel))));
  yield return Sub("Audience look",doc.Looks.Select(l=>(object)act(l.Name,new CueAction(ActionKind.SetLook,Argument:l.Name))).Concat(Manage(("Edit looks…",LookEditor))));
  var stageNames=StageLayouts.Names(doc);yield return Sub("Stage layout",stageNames.Select(l=>(object)act(l,new CueAction(ActionKind.SetStage,Argument:l))).Concat((doc.Displays??[]).Where(d=>d.Stage).Select(d=>Sub("Only on "+d.Name,stageNames.Select(l=>act(l+" on "+d.Name,new CueAction(ActionKind.SetStage,Argument:l,Screen:d.Id)))))).Concat([new Separator(),Sub("Edit a layout",stageNames.Select(l=>(object)Item(l+"…",()=>StageDesigner(l)))),Item("All stage layouts…",StageDesigner)]));
  yield return Sub("Timer",new[]{1,3,5,10,15,20,30}.Select(m=>(object)act($"Start {m} minute countdown",new CueAction(ActionKind.StartTimer,Argument:"Countdown",Seconds:m*60))).Concat(new[]{(1,"Add 1 minute"),(5,"Add 5 minutes"),(-1,"Take off 1 minute")}.Select(x=>(object)act(x.Item2,new CueAction(ActionKind.AdjustTimer,Seconds:x.Item1*60)))).Append(Item("Start another length…",()=>{if(Prompt("Countdown length","7:30") is string v){int s=ServicePlanner.ParseLength(v);if(s<=0)throw new System.IO.InvalidDataException("Enter a length such as 5 or 5:30.");add("Start countdown",[new CueAction(ActionKind.StartTimer,Argument:"Countdown",Seconds:s)]);}})).Append(act("Stop countdown",new CueAction(ActionKind.StopTimer))).Concat((doc.NamedTimers??[]).Select(t=>Sub(t.Name,new[]{("Start",ActionKind.StartNamedTimer),("Pause",ActionKind.PauseNamedTimer),("Resume",ActionKind.ResumeNamedTimer),("Reset",ActionKind.ResetNamedTimer),("Stop",ActionKind.StopNamedTimer)}.Select(x=>act(x.Item1+" "+t.Name,new CueAction(x.Item2,Argument:t.Id.ToString()))).Concat(new[]{(60,"Add 1 minute to "),(-60,"Take 1 minute off ")}.Select(x=>act(x.Item2+t.Name,new CueAction(ActionKind.AdjustTimer,Argument:t.Id.ToString(),Seconds:x.Item1))))))).Concat(Manage(("Edit timers…",NamedTimerPanel))));
  yield return Sub("Screen mask",(doc.Masks??[]).Select(m=>(object)Sub(m.Name,new[]{act("On every audience screen",new CueAction(ActionKind.SetMask,Argument:m.Name))}.Concat((doc.Displays??[]).Where(d=>!d.Stage).Select(d=>act("Only on "+d.Name,new CueAction(ActionKind.SetMask,Argument:m.Name,Screen:d.Id)))))).Append(act("No mask on any screen",new CueAction(ActionKind.SetMask,Argument:""))).Append(Item("Edit masks…",MaskPanel)));
  MenuItem jump(string label,string step)=>Item(label,()=>{if(Prompt("Jump to","1:30") is string v){int s=ServicePlanner.ParseLength(v);if(s<=0&&v.Trim() is not("0" or "0:00"))throw new System.IO.InvalidDataException("Enter a time such as 45 seconds as 0:45.");add(label.TrimEnd('…')+" "+TimeSpan.FromSeconds(Math.Max(0,s)).ToString(@"h\:mm\:ss"),[new CueAction(ActionKind.ControlMedia,Argument:step,Seconds:Math.Max(0,s))]);}});
  yield return Sub("Play, pause and jump",[act("Pause background video",new CueAction(ActionKind.ControlMedia,Argument:MediaSteps.PauseVideo)),act("Play background video",new CueAction(ActionKind.ControlMedia,Argument:MediaSteps.PlayVideo)),jump("Jump background video to…",MediaSteps.JumpVideo),act("Pause sound",new CueAction(ActionKind.ControlMedia,Argument:MediaSteps.PauseAudio)),act("Play sound",new CueAction(ActionKind.ControlMedia,Argument:MediaSteps.PlayAudio)),jump("Jump sound to…",MediaSteps.JumpAudio),act("Stop sound effects",new CueAction(ActionKind.StopMediaPlaylist,Argument:"Effects"))]);
  yield return Sub("Audio input",[act("Turn audio input sound on",new CueAction(ActionKind.UnmuteInput)),act("Turn audio input sound off",new CueAction(ActionKind.MuteInput))]);
  yield return Sub("Stage message",(doc.StageMessages??[]).Select(m=>(object)act(m.Name,m.Action())).Append(act("Clear stage message",new CueAction(ActionKind.SetStageMessage,Argument:""))).Concat(Manage(("Edit message presets…",StageMessagePanel))));
  yield return Sub("Prop or message",(doc.Overlays??[]).Where(x=>!x.ClearToLogo).Select(x=>(object)Sub(x.Name,[MessageFields.Names(x.Visual).Length==0?act("Show "+x.Name,new CueAction(ActionKind.ShowOverlay,Argument:x.Id.ToString())):Item("Show "+x.Name+"…",()=>{if(AskBlanks(x) is string[] f)add("Show "+x.Name,[new CueAction(ActionKind.ShowOverlay,Argument:x.Id.ToString(),Fields:f)]);}),act("Take down "+x.Name,new CueAction(ActionKind.HideOverlay,Argument:x.Id.ToString()))])).Concat(Manage(("Edit props and messages…",OverlayPanel))));
  yield return Sub("Recording and stream",[act("Start recording",new CueAction(ActionKind.StartRecording)),act("Stop recording",new CueAction(ActionKind.StopRecording)),act("Start stream",new CueAction(ActionKind.StartStream)),act("Stop stream",new CueAction(ActionKind.StopStream)),new Separator(),Item("Recording quality…",RecordingSettings),Item("Stream setup…",StreamingPanel)]);
  yield return Sub("Media playlist",(doc.MediaPlaylists??[]).Where(m=>m.Items.Length>0||m.Folder!=null).Select(m=>(object)act("Start "+m.Name,new CueAction(ActionKind.StartMediaPlaylist,Argument:m.Id.ToString()))).Append(act("Stop media playlists",new CueAction(ActionKind.StopMediaPlaylist))).Concat(Manage(("Edit media playlists…",MediaPlaylistEditor))));
  yield return Sub("Steps from a macro",doc.Macros.Where(m=>m.Actions.Length>0).Select(m=>(object)act(m.Name,m.Actions)).Concat(Manage(("Edit macros…",MacrosPanel))));yield return Sub("Network device",(doc.DeviceCommands??[]).Select(d=>(object)act(d.Name,new CueAction(ActionKind.SendDevice,Argument:d.Id.ToString()))).Concat(Manage(("Set up network devices…",DeviceOutputPanel))));
 }
 string Describe(CueAction a){
  string named<T>(IEnumerable<T>? list,Func<T,Guid> id,Func<T,string> name)=>(list??[]).Where(x=>id(x).ToString()==a.Argument).Select(name).FirstOrDefault()??"missing item";string timer()=>named(doc.NamedTimers,t=>t.Id,t=>t.Name);
  return a.Kind switch{ActionKind.SetPlane=>"Show "+(a.Scene?.Name??a.Target.ToString()),ActionKind.ClearPlanes=>"Clear "+string.Join(", ",new[]{(Plane.Input,"live video"),(Plane.Media,"media"),(Plane.Slide,"slide"),(Plane.Announcement,"announcements"),(Plane.Prop,"props"),(Plane.Message,"messages")}.Where(x=>a.Target.HasFlag(x.Item1)).Select(x=>x.Item2)),ActionKind.SetLook=>"Look: "+a.Argument,ActionKind.SetStage=>"Stage: "+a.Argument+(a.Screen is Guid at?" on "+((doc.Displays??[]).FirstOrDefault(d=>d.Id==at)?.Name??"a missing screen"):""),ActionKind.StartTimer=>"Start countdown, "+TimeSpan.FromSeconds(a.Seconds).ToString(@"h\:mm\:ss"),ActionKind.StopTimer=>"Stop countdown",ActionKind.SetStageMessage=>string.IsNullOrEmpty(a.Argument)?"Clear stage message":"Stage message: "+a.Argument,
   ActionKind.StartMediaPlaylist=>"Start "+named(doc.MediaPlaylists,m=>m.Id,m=>m.Name),ActionKind.StopMediaPlaylist=>a.Argument=="Effects"?"Stop sound effects":"Stop media playlists",ActionKind.ControlMedia=>a.Argument+(a.Argument!.StartsWith("Jump")?" to "+TimeSpan.FromSeconds(a.Seconds).ToString(@"h\:mm\:ss"):""),ActionKind.SetMask=>(a.Argument==""?"No mask":"Mask: "+a.Argument)+(a.Screen is Guid on?" on "+((doc.Displays??[]).FirstOrDefault(d=>d.Id==on)?.Name??"a missing screen"):""),ActionKind.MuteInput=>"Audio input sound off",ActionKind.UnmuteInput=>"Audio input sound on",ActionKind.StartNamedTimer=>"Start "+timer(),ActionKind.PauseNamedTimer=>"Pause "+timer(),ActionKind.ResumeNamedTimer=>"Resume "+timer(),ActionKind.ResetNamedTimer=>"Reset "+timer(),ActionKind.StopNamedTimer=>"Stop "+timer(),ActionKind.StopAllTimers=>"Stop all timers",ActionKind.ClearProfile=>"Clear group: "+named(doc.ClearProfiles,x=>x.Id,x=>x.Name),ActionKind.SendDevice=>"Device: "+named(doc.DeviceCommands,d=>d.Id,d=>d.Name),ActionKind.ShowOverlay=>"Show "+named(doc.Overlays,x=>x.Id,x=>x.Name),ActionKind.HideOverlay=>"Take down "+named(doc.Overlays,x=>x.Id,x=>x.Name),ActionKind.AdjustTimer=>(a.Seconds>0?"Add ":"Take off ")+TimeSpan.FromSeconds(Math.Abs(a.Seconds)).ToString(@"h\:mm\:ss")+(string.IsNullOrEmpty(a.Argument)?"":" on "+timer()),ActionKind.StartRecording=>"Start recording",ActionKind.StopRecording=>"Stop recording",ActionKind.StartStream=>"Start stream",ActionKind.StopStream=>"Stop stream",_=>a.Kind.ToString()};
 }
 // Points the song lists at this slide's presentation so a window opened from the menu edits what was clicked.
 void SelectSlide(Occurrence o){themeSlide=o.CueId;if(!browsing&&setList.Items.OfType<SetRow>().FirstOrDefault(r=>r.Entry.Id==o.Entry) is SetRow row)setList.SelectedItem=row;else SelectSong(o.Presentation);if(Selected?.Id!=o.Presentation)SelectSong(o.Presentation);}
 Guid? themeSlide;
 void QuickEdit(Occurrence o){RequireEditing();
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");quickEditWindow?.Close();var opened=CueOf(o);var boxes=opened.Visual.Elements.Where(e=>e.Type==ShapeType.Text&&!e.Locked).ToArray();if(boxes.Length==0)throw new InvalidOperationException("This slide has no unlocked text. Use Edit slide.");
  var panel=new StackPanel{Margin=new Thickness(18)};var w=Dialog("Quick edit",panel,560,640);quickEditWindow=w;panel.Children.Add(new TextBlock{Text=o.Title+(o.Title==o.Section||o.Section==""?"":"    "+o.Section),FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,0,8)});
  var fields=boxes.Select((e,i)=>{var t=new TextBox{Text=e.Value,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,FontSize=16,MinHeight=boxes.Length==1?130:64,MaxHeight=260,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,0,0,8)};AutomationProperties.SetName(t,boxes.Length==1?"Words":"Words "+(i+1));panel.Children.Add(t);return(e.Id,Box:t);}).ToArray();
  var note=Small("",12);note.TextWrapping=TextWrapping.Wrap;note.Text=opened.Visual.Elements.Any(e=>e.Chords is {Length:>0})?"Chords stay with their words. Check them if you rewrite a line.":"The live screen changes when you next take this slide.";bool live=LiveOccurrence() is {} shown&&KeyOf(shown)==KeyOf(o);if(live)note.Text=T("This slide is live. Save keeps the screen as it is until you update it.")+(opened.Visual.Elements.Any(e=>e.Chords is {Length:>0})?"\n"+note.Text:"");panel.Children.Add(note);
  bool save(){try{if(!ReferenceEquals(CueOf(o).Visual,opened.Visual))throw new InvalidOperationException("This slide changed since you opened it. Close this and try again.");var words=fields.ToDictionary(f=>f.Id,f=>f.Box.Text.Replace("\r\n","\n"));if(boxes.Any(b=>words[b.Id]!=b.Value))Edit(o,p=>SlideEdits.Words(p,o.CueId,words),"Saved the words on "+opened.Name+".");return true;}catch(Exception e){note.Text=e.Message;note.Foreground=Warn;return false;}}
  Occurrence? next=engine.Sequence.SkipWhile(x=>KeyOf(x)!=KeyOf(o)).Skip(1).FirstOrDefault(x=>x.CueId!=o.CueId&&x.Cue.Visual.Elements.Any(e=>e.Type==ShapeType.Text&&!e.Locked));
  void onward(){if(next!=null&&save()){w.Close();Attempt(()=>QuickEdit(next));}}
  void correct(){if(!save())return;w.Close();Attempt(UpdateLiveSlide);}
  var row=new WrapPanel{Margin=new Thickness(0,12,0,0)};panel.Children.Add(row);row.Children.Add(Primary(Mini("Save",()=>{if(save())w.Close();},"Save (Ctrl+Enter)")));var forward=Mini("Save and edit next",onward,"Save and edit the next slide (Ctrl+Down)");forward.IsEnabled=next!=null;row.Children.Add(forward);if(live)row.Children.Add(Mini("Save and update live",correct,"Save and correct the screen (Ctrl+Shift+Enter)"));row.Children.Add(Mini("Cancel",w.Close));
  w.PreviewKeyDown+=(_,e)=>{if(live&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.Enter){e.Handled=true;if(!e.IsRepeat)correct();return;}if(Keyboard.Modifiers!=ModifierKeys.Control)return;if(e.Key==Key.Enter){e.Handled=true;if(save())w.Close();}else if(e.Key==Key.Down){e.Handled=true;onward();}};
  w.Loaded+=(_,_)=>{fields[0].Box.Focus();fields[0].Box.CaretIndex=fields[0].Box.Text.Length;};w.Closed+=(_,_)=>{if(quickEditWindow==w)quickEditWindow=null;};if(verify){w.Opacity=0;w.ShowActivated=false;}w.Show();
 }
 void MotionPanel(Occurrence o){
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");motionWindow?.Close();var p=SongOf(o);var c=CueOf(o);int at=engine.Sequence.ToList().FindIndex(x=>KeyOf(x)==KeyOf(o));
  Scene from=at>0?engine.Sequence[at-1].Cue.Visual:p.Cues.FirstOrDefault(x=>x.Id!=c.Id)?.Visual??new Scene("Before",[],"#22303F");bool video=from.Elements.Concat(c.Visual.Elements).Any(e=>e.Type==ShapeType.Video);
  var root=new Grid{Margin=new Thickness(16)};root.ColumnDefinitions.Add(new(){Width=new GridLength(196)});root.ColumnDefinitions.Add(new(){Width=new GridLength(196)});root.ColumnDefinitions.Add(new());
  var w=new Window{Title="Transitions and text animation",Owner=this,Width=960,Height=560,MinWidth=820,MinHeight=460,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Resources=Resources,Content=root};WindowFrame.Dress(w);motionWindow=w;
  var text=c.Visual.Elements.FirstOrDefault(e=>e.Type==ShapeType.Text&&!e.Locked);
  (ListBox List,ComboBox Speed) column(int col,string heading,string[] names,string now,double[] speeds,double speed){
   var box=new DockPanel{Margin=new Thickness(0,0,12,0)};Grid.SetColumn(box,col);root.Children.Add(box);var h=new TextBlock{Text=heading,FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(h,Dock.Top);box.Children.Add(h);
   var choices=speeds.Append(speed).Distinct().Order().ToArray();var pace=new ComboBox{ItemsSource=choices.Select(Seconds).ToArray(),SelectedIndex=Array.IndexOf(choices,speed),Tag=choices,Margin=new Thickness(0,8,0,0)};AutomationProperties.SetName(pace,heading+" length");DockPanel.SetDock(pace,Dock.Bottom);box.Children.Add(pace);
   var list=new ListBox{ItemsSource=names,SelectedItem=now};AutomationProperties.SetName(list,heading);list.Loaded+=(_,_)=>list.ScrollIntoView(list.SelectedItem);box.Children.Add(list);return(list,pace);
  }
  var (transitions,transitionSpeed)=column(0,"Transition",TransitionNames,TransitionName(c),TransitionSpeeds,c.TransitionSeconds);var (animations,animationSpeed)=column(1,"Text animation",Motions.Names,text?.Animation??"None",AnimationSpeeds,text?.AnimationSeconds??1);animations.IsEnabled=animationSpeed.IsEnabled=text!=null;
  static double pace(ComboBox b)=>((double[])b.Tag)[Math.Max(0,b.SelectedIndex)];string kind()=>(string?)transitions.SelectedItem??TransitionNames[0];SlideTransition shown()=>SlideTransition.For(doc,p,WithTransition(c,kind()) with{TransitionSeconds=pace(transitionSpeed)});string entrance()=>(string?)animations.SelectedItem??"None";
  var side=new StackPanel();Grid.SetColumn(side,2);root.Children.Add(side);var preview=new Surface();side.SizeChanged+=(_,_)=>preview.Height=side.ActualWidth*9/16;side.Children.Add(preview);var note=Small(video?"Slides with video change with a cut, so the transition is not used here.":"Playing here only. Nothing goes to a screen.",12);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,8,0,8);side.Children.Add(note);
  void play(){try{var how=shown();var sample=SlideEdits.Transition(p,[c.Id],how.Kind,how.Seconds);if(text!=null)sample=SlideEdits.Animate(sample,[c.Id],entrance(),pace(animationSpeed));preview.Play(from,sample.Cues.Single(x=>x.Id==c.Id));}catch(Exception e){note.Text=e.Message;}}
  void apply(Guid[] ids,string where){try{var k=kind();var n=entrance();Edit(o,x=>{x=SetTransition(x,ids,k,pace(transitionSpeed));return text==null?x:SlideEdits.Animate(x,ids,n,pace(animationSpeed));},$"{k}{(n=="None"?"":" and "+n)} set on {where}.");note.Text=state.Text;}catch(Exception e){note.Text=e.Message;}}
  var row=new WrapPanel();side.Children.Add(row);row.Children.Add(Mini("Play again",play));row.Children.Add(Primary(Mini("Apply to this slide",()=>apply([c.Id],"this slide"))));row.Children.Add(Mini("Apply to this group",()=>apply(p.Groups.Single(g=>g.Id==o.Group).CueIds,o.Section)));row.Children.Add(Mini("Apply to presentation",()=>apply(p.Cues.Select(x=>x.Id).ToArray(),"every slide in "+p.Title)));row.Children.Add(Mini("Done",w.Close));
  foreach(var x in new Selector[]{transitions,animations,transitionSpeed,animationSpeed})x.SelectionChanged+=(_,_)=>play();
  w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){w.Close();e.Handled=true;}else if(e.Key is Key.F8 or Key.F9)e.Handled=DispatchOperatorKey(e.Key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);};
  w.Loaded+=(_,_)=>play();w.Closed+=(_,_)=>{preview.StopRenderingTimers();if(motionWindow==w)motionWindow=null;};if(verify){w.Opacity=0;w.ShowActivated=false;}w.Show();
 }
 void MotionForSelected(){if(engine.Sequence.Count==0)throw new InvalidOperationException("Add a slide first.");var o=engine.Sequence[Math.Max(0,engine.Cursor)];if(Selected is Presentation p&&p.Id!=o.Presentation)o=engine.Sequence.FirstOrDefault(x=>x.Presentation==p.Id)??o;MotionPanel(o);}
}
