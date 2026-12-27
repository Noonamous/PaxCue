namespace Studio.Core;
/// <summary>Small one-step edits behind the slide menu. Each returns a new draft presentation and never touches live state.</summary>
public static class SlideEdits{
 static Presentation Map(Presentation p,IEnumerable<Guid> ids,Func<Cue,Cue> edit){
  var set=ids.ToHashSet();if(set.Count==0||set.Any(id=>p.Cues.All(c=>c.Id!=id)))throw new InvalidDataException("That slide is no longer in this presentation.");
  return p with{Cues=p.Cues.Select(c=>set.Contains(c.Id)?edit(c):c).ToArray()};
 }
 public static Presentation Transition(Presentation p,IEnumerable<Guid> ids,TransitionKind kind,double seconds){
  if(!Enum.IsDefined(kind)||!double.IsFinite(seconds)||seconds<0||seconds>10)throw new InvalidDataException("Choose a transition between 0 and 10 seconds.");return Map(p,ids,c=>c with{Transition=kind,TransitionSeconds=seconds,HardCut=kind==TransitionKind.Cut});
 }
 /// <summary>Lets the presentation, or the show, choose how these slides arrive.</summary>
 public static Presentation DefaultTransition(Presentation p,IEnumerable<Guid> ids)=>Map(p,ids,c=>c with{Transition=TransitionKind.Cut,HardCut=false});
 public static Presentation Color(Presentation p,IEnumerable<Guid> ids,string? color)=>Map(p,ids,c=>c with{Color=color});
 /// <summary>Shows ordinary text one line at each click, or all at once.</summary>
 public static Presentation LineByLine(Presentation p,IEnumerable<Guid> ids,bool on)=>Map(p,ids,c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Type==ShapeType.Text&&!e.Locked&&e.Binding=="None"?e with{Build=on?Math.Max(1,e.Build):0,BuildLines=on}:e).ToArray()}});
 /// <summary>Sets the entrance of ordinary text boxes. Locked text and pictures keep theirs.</summary>
 public static Presentation Animate(Presentation p,IEnumerable<Guid> ids,string name,double seconds){
  if(!Motions.Valid(name)||!double.IsFinite(seconds)||seconds<.05||seconds>120)throw new InvalidDataException("Choose an animation between 0.05 and 120 seconds.");
  return Map(p,ids,c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Type==ShapeType.Text&&!e.Locked?e with{Animation=name,AnimationSeconds=seconds}:e).ToArray()}});
 }
 /// <summary>Turned-off slides stay in the song but no button, key, timer or remote can take them.</summary>
 public static Presentation Enable(Presentation p,IEnumerable<Guid> ids,bool on)=>Map(p,ids,c=>c with{Disabled=!on});
 public static Presentation Leave(Presentation p,IEnumerable<Guid> ids,string name,double seconds){
  if(!Motions.ValidExit(name)||!double.IsFinite(seconds)||seconds<.05||seconds>30)throw new InvalidDataException("Choose an exit between 0.05 and 30 seconds.");
  return Map(p,ids,c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Type==ShapeType.Text&&!e.Locked?e with{Exit=name,ExitSeconds=seconds}:e).ToArray()}});
 }
 public static Presentation Repeat(Presentation p,IEnumerable<Guid> ids,string name,double seconds){
  if(!Motions.Loops.Contains(name)||!double.IsFinite(seconds)||seconds<.5||seconds>120)throw new InvalidDataException("Choose a movement between 0.5 and 120 seconds.");
  return Map(p,ids,c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>e.Type==ShapeType.Text&&!e.Locked?e with{Loop=name,LoopSeconds=seconds}:e).ToArray()}});
 }
 /// <summary>Removes slides everywhere they appear, with any group left empty.</summary>
 public static Presentation Remove(Presentation p,IEnumerable<Guid> ids){
  var set=ids.ToHashSet();if(p.Cues.All(c=>set.Contains(c.Id)))throw new InvalidOperationException("A presentation needs at least one slide.");
  var groups=p.Groups.Select(g=>g with{CueIds=g.CueIds.Where(id=>!set.Contains(id)).ToArray()}).Where(g=>g.CueIds.Length>0).ToArray();var left=groups.Select(g=>g.Id).ToHashSet();
  return p with{Cues=p.Cues.Where(c=>!set.Contains(c.Id)).ToArray(),Groups=groups,Arrangements=p.Arrangements.Select(a=>a with{GroupIds=a.GroupIds.Where(left.Contains).ToArray()}).ToArray()};
 }
 public static Presentation Style(Presentation p,IEnumerable<Guid> ids,Theme theme,string? layout=null)=>Map(p,ids,c=>c with{Visual=ThemeLayouts.Apply(c.Visual,theme,layout)});
 /// <summary>Puts a moving background on slides, or takes it off. Picture or video that sat behind the slide gives way to it.</summary>
 public static Presentation Living(Presentation p,IEnumerable<Guid> ids,LivingUse? use){
  if(use is{Valid:false})throw new InvalidDataException("That background cannot be used.");return Map(p,ids,c=>use==null?c.Visual.BackgroundEffect?.Living==null?c:c with{Visual=c.Visual with{BackgroundEffect=Plain(c.Visual.BackgroundEffect)}}:SlidePicture.Clear(c) with{Visual=c.Visual with{BackgroundEffect=(c.Visual.BackgroundEffect??new()) with{Living=use}}});
 }
 public static BackgroundEffect? Plain(BackgroundEffect? e)=>e==null||e with{Living=null} is var left&&left==new BackgroundEffect()?null:left;
 /// <summary>Gives every slide and theme that uses a saved background its newest version. How each slide uses it stays the same.</summary>
 public static Workspace Renew(Workspace d,LivingDesign made){
  Scene fresh(Scene s)=>s.BackgroundEffect?.Living is LivingUse u&&u.Design.Id==made.Id&&u.Design.Mark!=made.Mark?s with{BackgroundEffect=s.BackgroundEffect with{Living=u with{Design=made}}}:s;
  Cue cue(Cue c)=>fresh(c.Visual) is var v&&ReferenceEquals(v,c.Visual)?c:c with{Visual=v};
  Theme look(Theme t)=>t with{BackgroundEffect=t.BackgroundEffect?.Living is LivingUse u&&u.Design.Id==made.Id?t.BackgroundEffect with{Living=u with{Design=made}}:t.BackgroundEffect,Slides=t.Slides?.Select(x=>x with{Visual=fresh(x.Visual)}).ToArray()};
  return d with{Library=d.Library.Select(p=>p.Cues.Any(c=>!ReferenceEquals(cue(c),c))?p with{Cues=p.Cues.Select(cue).ToArray()}:p).ToArray(),Themes=d.Themes?.Select(look).ToArray(),Backgrounds=(d.Backgrounds??[]).Any(b=>b.Id==made.Id)?d.Backgrounds!.Select(b=>b.Id==made.Id?made:b).ToArray():[..d.Backgrounds??[],made]};
 }
 /// <summary>The look of a slide as a theme, or null when it has no text to copy from.</summary>
 public static Theme? LookOf(Scene s,string name)=>s.Elements.FirstOrDefault(x=>x.Type==ShapeType.Text) is Element e?new(name,s.Background,e.Font,e.Color,e.Size,e.Align,e.Bold,e.Italic,e.GradientEnd,e.Decoration,BackgroundEffect:s.BackgroundEffect):null;
 public static Presentation Hotkey(Presentation p,Guid id,string? key){
  key=string.IsNullOrWhiteSpace(key)?null:key.Trim().ToUpperInvariant();if(key!=null&&!CueHotkeys.Valid(key))throw new InvalidDataException("Use one letter or number as the hot key.");
  if(key!=null&&p.Cues.FirstOrDefault(c=>c.Id!=id&&string.Equals(c.Hotkey,key,StringComparison.OrdinalIgnoreCase)) is Cue taken)throw new InvalidDataException($"{key} is already the hot key for {taken.Name}. Clear it there first.");
  return Map(p,[id],c=>c with{Hotkey=key});
 }
 public static Presentation Rename(Presentation p,Guid id,string name){if(string.IsNullOrWhiteSpace(name)||name.Length>200)throw new InvalidDataException("Enter a slide name.");return Map(p,[id],c=>c with{Name=name.Trim()});}
 public static Presentation AddActions(Presentation p,Guid id,params CueAction[] actions)=>Map(p,[id],c=>c with{Actions=[..c.Actions,..actions.Select(a=>a.Scene==null?a:a with{Scene=a.Scene with{Elements=ObjectGroups.Copy(a.Scene.Elements)}})]});
 public static Presentation RemoveAction(Presentation p,Guid id,int index)=>Map(p,[id],c=>index<0||index>=c.Actions.Length?throw new InvalidDataException("That action is no longer there."):c with{Actions=c.Actions.Where((_,i)=>i!=index).ToArray()});
 public static Presentation Words(Presentation p,Guid id,IReadOnlyDictionary<Guid,string> text)=>Map(p,[id],c=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(e=>{
  if(!text.TryGetValue(e.Id,out var words)||words==e.Value)return e;if(e.Type!=ShapeType.Text||e.Locked)throw new InvalidDataException("Only unlocked text can be edited here.");
  return e with{Value=words,Chords=ChordSong.Remap(e.Value,words,e.Chords),TextStyles=RichText.Remap(e.Value,words,e.TextStyles)};}).ToArray()}});
 /// <summary>Splits a group at this slide. Every order that used the old group plays both parts, so nothing drops out of a service.</summary>
 public static Presentation StartGroup(Presentation p,Guid group,int index,string name,string color){
  var g=p.Groups.Single(x=>x.Id==group);if(string.IsNullOrWhiteSpace(name))throw new InvalidDataException("Enter a group name.");if(index<=0||index>=g.CueIds.Length)throw new InvalidOperationException($"This slide already starts {g.Name}.");
  var made=new Group(Guid.NewGuid(),name.Trim(),color,g.CueIds[index..]);
  return p with{Groups=p.Groups.SelectMany(x=>x.Id==group?[x with{CueIds=x.CueIds[..index]},made]:new[]{x}).ToArray(),Arrangements=p.Arrangements.Select(a=>a with{GroupIds=a.GroupIds.SelectMany(id=>id==group?[id,made.Id]:new[]{id}).ToArray()}).ToArray()};
 }
 /// <summary>Moves one slide to the end of another group. A group left empty is removed.</summary>
 public static Presentation MoveToGroup(Presentation p,Guid group,int index,Guid target){
  var from=p.Groups.Single(x=>x.Id==group);var to=p.Groups.Single(x=>x.Id==target);if(group==target)return p;if(index<0||index>=from.CueIds.Length)throw new InvalidDataException("That slide is no longer in this group.");
  var cue=from.CueIds[index];if(to.CueIds.Contains(cue))throw new InvalidOperationException($"This slide is already in {to.Name}.");
  foreach(var a in p.Arrangements)if(a.GroupIds.Contains(group)&&!a.GroupIds.Contains(target))throw new InvalidOperationException($"{to.Name} is not part of the {a.Name} order, so this slide would disappear from it. Add {to.Name} to that order first.");
  bool empty=from.CueIds.Length==1;var groups=p.Groups.Select(x=>x.Id==group?x with{CueIds=x.CueIds.Where((_,i)=>i!=index).ToArray()}:x.Id==target?x with{CueIds=[..x.CueIds,cue]}:x).Where(x=>!empty||x.Id!=group).ToArray();
  return p with{Groups=groups,Arrangements=empty?p.Arrangements.Select(a=>a with{GroupIds=a.GroupIds.Where(id=>id!=group).ToArray()}).ToArray():p.Arrangements};
 }
}

/// <summary>The picture or video a slide brings up behind itself.</summary>
public static class SlidePicture{
 static bool Plain(CueAction a)=>a is{Kind:ActionKind.SetPlane,Target:Plane.Media};
 /// <summary>What the slide's own steps leave behind it when it is taken, or null.</summary>
 public static Scene? Behind(Cue c){Scene? s=null;foreach(var a in c.Actions)if(Plain(a))s=a.Scene;else if(a.Kind==ActionKind.ClearPlanes&&(a.Target&Plane.Media)!=0)s=null;return s;}
 public static Cue Clear(Cue c)=>c.Actions.Any(Plain)?c with{Actions=c.Actions.Where(a=>!Plain(a)).ToArray()}:c;
 /// <summary>Makes a picture or video the background: it replaces the last one, and a color or theme that would hide it becomes see-through.</summary>
 public static Cue Put(Cue c,Scene picture)=>Clear(c) with{Visual=Open(c.Visual),Actions=[..Clear(c).Actions,new CueAction(ActionKind.SetPlane,Plane.Media,picture)]};
 public static Scene Open(Scene s)=>s with{Background="#00000000",BackgroundEffect=null};
}
