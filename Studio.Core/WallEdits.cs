namespace Studio.Core;
public enum WallReach{Slide,Section,Song}
/// <summary>Edits that treat a whole song as one surface: lines of words that move between slides, and changes that ripple across them. Nothing here touches live state.</summary>
public static class WallEdits{
 /// <summary>Slides in song order, each once, with the section it belongs to.</summary>
 public static IEnumerable<(Cue Cue,Group? Group)> Order(Presentation p){
  var all=p.Cues.ToDictionary(c=>c.Id);var seen=new HashSet<Guid>();foreach(var g in p.Groups)foreach(var id in g.CueIds)if(all.TryGetValue(id,out var c)&&seen.Add(id))yield return(c,g);foreach(var c in p.Cues)if(seen.Add(c.Id))yield return(c,null);
 }
 /// <summary>Text a person typed, not a clock, a linked value or something locked away.</summary>
 public static bool Words(Element e)=>e.Type==ShapeType.Text&&e.Binding=="None"&&!e.Locked&&!e.Hidden;
 public static Presentation With(Presentation p,Guid cue,Scene s)=>p with{Cues=p.Cues.Select(c=>c.Id==cue?c with{Visual=s}:c).ToArray()};
 public static Presentation Cue(Presentation p,Guid cue,Func<Cue,Cue> edit)=>p with{Cues=p.Cues.Select(c=>c.Id==cue?edit(c):c).ToArray()};
 // ---- Lines of words ------------------------------------------------------------------------
 /// <summary>One kind of line ending, with chords and letter styles still over the same letters.</summary>
 public static Element Plain(Element e){
  if(!e.Value.Contains('\r'))return e;var to=new int[e.Value.Length+1];var b=new System.Text.StringBuilder();for(int i=0;i<e.Value.Length;i++){to[i]=b.Length;if(e.Value[i]=='\r'){if(i+1==e.Value.Length||e.Value[i+1]!='\n')b.Append('\n');}else b.Append(e.Value[i]);}to[^1]=b.Length;
  return Made(e,b.ToString(),(e.Chords??[]).Select(m=>m with{Start=to[m.Start],End=to[m.End]}),(e.TextStyles??[]).Select(s=>new TextStyleSpan(to[s.Start],to[s.End]-to[s.Start],s.Style)));
 }
 static Element Made(Element e,string text,IEnumerable<ChordMark> chords,IEnumerable<TextStyleSpan> styles){var c=chords.ToArray();var s=RichText.Compact(styles);return e with{Value=text,Chords=c.Length==0?null:c,TextStyles=s.Length==0?null:s};}
 public static (int Start,int Length)[] Lines(string text){var all=new List<(int,int)>();int at=0;foreach(var l in text.Split('\n')){all.Add((at,l.Length));at+=l.Length+1;}return all.ToArray();}
 static Element Cut(Element e,int start,int length){int end=start+length;return Made(e,e.Value.Substring(start,length),(e.Chords??[]).Where(m=>m.Start>=start&&m.Start<=end).Select(m=>m with{Start=m.Start-start,End=Math.Min(m.End,end)-start}),RichText.Slice(e.TextStyles,start,length));}
 static Element Join(Element look,IEnumerable<Element> parts){
  var text=new System.Text.StringBuilder();var chords=new List<ChordMark>();var styles=new List<TextStyleSpan>();bool first=true;
  foreach(var p in parts){if(!first)text.Append('\n');first=false;int at=text.Length;text.Append(p.Value);chords.AddRange((p.Chords??[]).Select(m=>m with{Start=m.Start+at,End=m.End+at}));styles.AddRange((p.TextStyles??[]).Select(s=>s with{Start=s.Start+at}));}
  if(text.Length>20000)throw new InvalidOperationException("These words are too long for one object.");return Made(look,text.ToString(),chords,styles);
 }
 static List<Element> Parts(Element e)=>Lines(e.Value).Select(l=>Cut(e,l.Start,l.Length)).ToList();
 /// <summary>Takes one line out. Its chords and letter styles go with it.</summary>
 public static (Element Kept,Element Line) Lift(Element e,int line){
  e=Plain(e);var parts=Parts(e);if(line<0||line>=parts.Count)throw new InvalidDataException("That line is no longer there.");var taken=parts[line];parts.RemoveAt(line);return(parts.Count==0?Made(e,"",[],[]):Join(e,parts),taken);
 }
 /// <summary>Puts a line in before the given line. It takes the look of its new home and keeps only its own letter styles.</summary>
 public static Element Drop(Element e,int before,Element line){
  e=Plain(e);if(e.Value.Length==0)return Made(e,line.Value,line.Chords??[],line.TextStyles??[]);var parts=Parts(e);parts.Insert(Math.Clamp(before,0,parts.Count),line);return Join(e,parts);
 }
 public static Element Reorder(Element e,int from,int before){if(before==from||before==from+1)return Plain(e);var (rest,line)=Lift(e,from);return Drop(rest,before>from?before-1:before,line);}
 /// <summary>Cuts words in two at the cursor. Spaces and empty lines at the cut are dropped.</summary>
 public static (Element Before,Element After) Split(Element e,int at){
  e=Plain(e);if(at<0||at>e.Value.Length||!RichText.Boundary(e.Value,at))throw new InvalidDataException("Put the cursor between two words.");int a=at,b=at;while(a>0&&char.IsWhiteSpace(e.Value[a-1]))a--;while(b<e.Value.Length&&char.IsWhiteSpace(e.Value[b]))b++;
  if(a==0||b==e.Value.Length)throw new InvalidOperationException("Put the cursor between two words, then split.");return(Cut(e,0,a),Cut(e,b,e.Value.Length-b));
 }
 // ---- Slides ----------------------------------------------------------------------------------
 public static Presentation Insert(Presentation p,Guid after,Cue made){
  int at=Array.FindIndex(p.Cues,c=>c.Id==after);if(at<0)throw new InvalidDataException("That slide is no longer in this presentation.");var home=Order(p).First(x=>x.Cue.Id==after).Group;
  return p with{Cues=[..p.Cues.Take(at+1),made,..p.Cues.Skip(at+1)],Groups=home==null?p.Groups:p.Groups.Select(g=>{if(g.Id!=home.Id)return g;var ids=g.CueIds.ToList();ids.Insert(ids.IndexOf(after)+1,made.Id);return g with{CueIds=ids.ToArray()};}).ToArray()};
 }
 /// <summary>A new slide with the same look. Without its words when it is meant to be blank.</summary>
 public static Cue Twin(Cue c,string name,bool blank)=>c with{Id=Guid.NewGuid(),Name=name,Hotkey=null,Follow=null,Notes=blank?"":c.Notes,Actions=blank?[]:c.Actions,Visual=c.Visual with{Elements=ObjectGroups.Copy(c.Visual.Elements).Select(e=>blank&&Words(e)?e with{Value="",Chords=null,TextStyles=null}:e).ToArray()}};
 public static Presentation Move(Presentation p,Guid id,Guid beside,bool after){
  if(id==beside)return p;var all=Order(p).ToArray();var home=all.First(x=>x.Cue.Id==id).Group;var to=all.First(x=>x.Cue.Id==beside).Group;
  if(home==null&&to==null){var list=p.Cues.ToList();var moving=list.Single(c=>c.Id==id);list.Remove(moving);list.Insert(list.FindIndex(c=>c.Id==beside)+(after?1:0),moving);return p with{Cues=list.ToArray()};}
  if(home==null||to==null)throw new InvalidOperationException("Put these slides in a group first.");if(home.Id!=to.Id&&home.CueIds.Length==1)throw new InvalidOperationException($"{home.Name} needs at least one slide.");if(home.Id!=to.Id&&to.CueIds.Contains(id))throw new InvalidOperationException($"This slide is already in {to.Name}.");
  return p with{Groups=p.Groups.Select(g=>{var ids=g.CueIds.ToList();if(g.Id==home.Id)ids.Remove(id);if(g.Id==to.Id)ids.Insert(ids.IndexOf(beside)+(after?1:0),id);return g with{CueIds=ids.ToArray()};}).ToArray()};
 }
 // ---- One change, many slides -----------------------------------------------------------------
 public static HashSet<Guid> Within(Presentation p,Guid cue,WallReach reach)=>reach switch{
  WallReach.Song=>p.Cues.Select(c=>c.Id).ToHashSet(),WallReach.Section when Order(p).First(x=>x.Cue.Id==cue).Group is Group g=>[..g.CueIds,cue],_=>[cue]};
 static bool Close(double a,double b)=>Math.Abs(a-b)<.6;
 static bool Same(Element a,Element b)=>Close(a.X,b.X)&&Close(a.Y,b.Y)&&Close(a.W,b.W)&&Close(a.H,b.H)&&Close(a.Rotation,b.Rotation);
 /// <summary>
 /// Takes what was just changed on one slide and makes the same change on others. Words never travel: the first text follows
 /// the first text, the second the second. A place only travels to text that stood in the same place, and a shape or picture only to its own twin.
 /// </summary>
 public static Presentation Spread(Presentation p,Guid cue,Scene before,Scene after,IReadOnlySet<Guid> to){
  p=With(p,cue,after);if(to.All(id=>id==cue)||ReferenceEquals(before,after))return p;var old=before.Elements.ToDictionary(e=>e.Id);var kept=after.Elements.Select(e=>e.Id).ToHashSet();var wordsBefore=before.Elements.Where(Words).Select(e=>e.Id).ToList();
  var changed=after.Elements.Where(e=>old.TryGetValue(e.Id,out var b)&&!ReferenceEquals(b,e)&&b!=e).Select(e=>(Before:old[e.Id],After:e)).ToArray();var added=after.Elements.Where(e=>!old.ContainsKey(e.Id)&&e.Type!=ShapeType.Text).ToArray();var gone=before.Elements.Where(e=>!kept.Contains(e.Id)&&e.Type!=ShapeType.Text).ToArray();
  bool twin(Element a,Element b)=>a.Type==b.Type&&a.Value==b.Value&&a.Color==b.Color&&Same(a,b);int firstWords=Array.FindIndex(after.Elements,e=>e.Type==ShapeType.Text);
  Scene edit(Scene s){
   var list=s.Elements.ToList();
   foreach(var (b,a) in changed){
    int at=b.Type==ShapeType.Text?wordsBefore.IndexOf(b.Id) is var n&&n>=0&&list.Where(Words).ElementAtOrDefault(n) is Element w?list.IndexOf(w):-1:list.FindIndex(x=>twin(b,x));if(at<0||list[at].Locked)continue;
    var o=list[at];var next=CanvasEdits.Follow(b,a,o);if(!Same(a,b)&&Same(b,o)&&o.ObjectGroup==null)next=next with{X=a.X,Y=a.Y,W=a.W,H=a.H,Rotation=a.Rotation};
    if(b.Type==ShapeType.Text&&b.Color!=a.Color&&a.TextStyles==null&&next.TextStyles!=null){var left=RichText.Compact(next.TextStyles.Select(x=>x with{Style=x.Style with{Color=null}}));next=next with{TextStyles=left.Length==0?null:left};}list[at]=next;
   }
   foreach(var g in gone){int at=list.FindIndex(x=>twin(g,x)&&!x.Locked&&x.ObjectGroup==null);if(at>=0)list.RemoveAt(at);}
   foreach(var a in added){var copy=a with{Id=Guid.NewGuid(),ObjectGroup=null};if(firstWords>=0&&Array.IndexOf(after.Elements,a)<firstWords)list.Insert(0,copy);else list.Add(copy);}
   return s with{Elements=list.ToArray(),Background=before.Background==after.Background?s.Background:after.Background,BackgroundEffect=before.BackgroundEffect==after.BackgroundEffect?s.BackgroundEffect:after.BackgroundEffect};
  }
  return p with{Cues=p.Cues.Select(c=>c.Id!=cue&&to.Contains(c.Id)?c with{Visual=edit(c.Visual)}:c).ToArray()};
 }
 // ---- Saving ----------------------------------------------------------------------------------
 public static int Changes(Presentation opened,Presentation mine){var was=opened.Cues.ToDictionary(c=>c.Id);return mine.Cues.Count(c=>!was.TryGetValue(c.Id,out var o)||o!=c)+opened.Cues.Count(c=>mine.Cues.All(x=>x.Id!=c.Id))+(Shape(opened,mine)&&opened.Cues.Length==mine.Cues.Length?1:0);}
 static bool Shape(Presentation a,Presentation b)=>!a.Cues.Select(c=>c.Id).SequenceEqual(b.Cues.Select(c=>c.Id))||a.Groups.Length!=b.Groups.Length||a.Groups.Zip(b.Groups).Any(x=>x.First.Id!=x.Second.Id||!x.First.CueIds.SequenceEqual(x.Second.CueIds));
 /// <summary>Puts the edits onto the newest copy of the song. Refuses, and loses nothing, when the two can no longer be told apart safely.</summary>
 public static Presentation Merge(Presentation opened,Presentation mine,Presentation? latest){
  if(latest==null)throw new InvalidOperationException("This presentation is no longer in the library, so nothing was saved.");if(ReferenceEquals(opened,latest))return mine;
  var was=opened.Cues.ToDictionary(c=>c.Id);bool shape=Shape(opened,mine);var now=latest.Cues.ToDictionary(c=>c.Id);
  if(shape&&Shape(opened,latest)||mine.Cues.Any(c=>was.TryGetValue(c.Id,out var o)&&o!=c&&!now.ContainsKey(c.Id)))throw new InvalidOperationException("The slides of this presentation were changed somewhere else while you were editing, so nothing was saved. Your edits are still here.");
  Cue pick(Cue c)=>was.TryGetValue(c.Id,out var o)?o==c?now.GetValueOrDefault(c.Id,c):now[c.Id] with{Visual=c.Visual!=o.Visual?c.Visual:now[c.Id].Visual,Actions=c.Actions!=o.Actions?c.Actions:now[c.Id].Actions,Name=c.Name!=o.Name?c.Name.Trim():now[c.Id].Name,Notes=c.Notes!=o.Notes?c.Notes:now[c.Id].Notes,Transition=c.Transition!=o.Transition?c.Transition:now[c.Id].Transition,TransitionSeconds=c.TransitionSeconds!=o.TransitionSeconds?c.TransitionSeconds:now[c.Id].TransitionSeconds,HardCut=c.HardCut!=o.HardCut?c.HardCut:now[c.Id].HardCut}:c;
  if(shape)return latest with{Cues=mine.Cues.Select(pick).ToArray(),Groups=mine.Groups,Arrangements=mine.Arrangements};var edited=mine.Cues.ToDictionary(c=>c.Id);return latest with{Cues=latest.Cues.Select(c=>edited.TryGetValue(c.Id,out var m)?pick(m):c).ToArray()};
 }
 // ---- In between ------------------------------------------------------------------------------
 /// <summary>A slide part of the way from one state to another, for showing a change as movement. Never saved.</summary>
 public static Scene Between(Scene a,Scene b,double t){
  if(t>=1)return b;var from=a.Elements.ToDictionary(e=>e.Id);double mix(double x,double y)=>x+(y-x)*t;
  return b with{Background=Blend(a.Background,b.Background,t),Elements=b.Elements.Select(e=>from.TryGetValue(e.Id,out var o)?ReferenceEquals(o,e)?e:e with{X=mix(o.X,e.X),Y=mix(o.Y,e.Y),W=mix(o.W,e.W),H=mix(o.H,e.H),Rotation=mix(o.Rotation,e.Rotation),Size=mix(o.Size,e.Size),Opacity=mix(o.Opacity,e.Opacity),Color=Blend(o.Color,e.Color,t)}:e with{Opacity=e.Opacity*t}).ToArray()};
 }
 public static string Blend(string a,string b,double t){
  static byte[]? read(string s)=>s.Length is 7 or 9&&s[0]=='#'&&s[1..].All(Uri.IsHexDigit)?Convert.FromHexString(s.Length==7?"FF"+s[1..]:s[1..]):null;if(a==b||read(a) is not byte[] x||read(b) is not byte[] y)return b;if(x[0]==0)x=[0,y[1],y[2],y[3]];if(y[0]==0)y=[0,x[1],x[2],x[3]];
  return "#"+Convert.ToHexString(x.Zip(y,(p,q)=>(byte)Math.Round(p+(q-p)*t)).ToArray());
 }
}
