using System.Text.RegularExpressions;
namespace Studio.Core;
/// <summary>A change of slide used when the slide itself does not name one.</summary>
public sealed record SlideTransition(TransitionKind Kind,double Seconds=.6){
 public bool Valid=>Enum.IsDefined(Kind)&&double.IsFinite(Seconds)&&Seconds is >=0 and <=10;
 /// <summary>The slide decides first, then its presentation, then the workspace. A slide marked as a hard cut always cuts.</summary>
 public static SlideTransition For(Workspace d,Presentation? p,Cue c)=>c.Transition!=TransitionKind.Cut||c.HardCut?new(c.Transition,c.TransitionSeconds):p?.Transition??d.Transition??new(TransitionKind.Cut,c.TransitionSeconds);
}
public sealed record GroupPreset(string Name,string Color,string? Hotkey=null){
 public bool Valid=>!string.IsNullOrWhiteSpace(Name)&&Name.Length<=60&&Regex.IsMatch(Color??"","^#[0-9A-Fa-f]{6}$")&&(Hotkey==null||CueHotkeys.Valid(Hotkey));
 static string Plain(string name)=>Regex.Replace(name.Trim(),@"\s*\d+$","");
 public bool Matches(string name)=>string.Equals(name.Trim(),Name,StringComparison.OrdinalIgnoreCase)||Plain(Name)==Name&&string.Equals(Plain(name),Name,StringComparison.OrdinalIgnoreCase);
 /// <summary>The color for a group name: an exact preset first, then the same kind without its number.</summary>
 public static string ColorOf(Workspace d,string name){var all=d.GroupPresets??Defaults;return (all.FirstOrDefault(g=>g.Name.Equals(name.Trim(),StringComparison.OrdinalIgnoreCase))??all.FirstOrDefault(g=>g.Matches(name)))?.Color??SongText.Color(name.Trim());}
 /// <summary>Gives every group in the library the color of its preset. Groups without a preset stay as they are.</summary>
 public static Workspace Recolor(Workspace d){
  var all=d.GroupPresets??Defaults;string? color(string n)=>(all.FirstOrDefault(g=>g.Name.Equals(n.Trim(),StringComparison.OrdinalIgnoreCase))??all.FirstOrDefault(g=>g.Matches(n)))?.Color;
  return d with{Library=d.Library.Select(p=>p.Groups.Any(g=>color(g.Name) is string c&&c!=g.Color)?p with{Groups=p.Groups.Select(g=>g with{Color=color(g.Name)??g.Color}).ToArray()}:p).ToArray()};
 }
 public static readonly GroupPreset[] Defaults=[new("Verse","#3972BD","V"),new("Verse 1","#3972BD"),new("Verse 2","#3F67B0"),new("Verse 3","#465CA3"),new("Verse 4","#4D5196"),new("Pre-Chorus","#7A5BB5","P"),new("Chorus","#A8508E","C"),new("Bridge","#7E5AA8","B"),new("Tag","#4B8C6B","T"),new("Intro","#D19B43","I"),new("Interlude","#A97C35"),new("Instrumental","#8C7A4A"),new("Ending","#B5523F","E"),new("Blank","#5F7185")];
}
/// <summary>A slot in a service to fill later. It sits after one entry, or first when After is empty.</summary>
public sealed record PlaylistPlaceholder(Guid Id,string Name,Guid? After=null){public bool Valid=>Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=100;}
/// <summary>One slide design inside a theme. Its text boxes are places for the words of a real slide.</summary>
public sealed record ThemeSlide(string Name,Scene Visual);

/// <summary>Objects that arrive on a later click. Objects with the same number arrive together; a line-by-line object takes one click for each line.</summary>
public static class Builds{
 public static int Lines(Element e)=>e.Type==ShapeType.Text?Math.Max(1,e.Value.Split('\n').Count(l=>l.Trim().Length>0)):1;
 static IEnumerable<(int Order,int First,int Last)> Groups(Scene s){int next=1;foreach(var g in s.Elements.Where(e=>e.Build>0).GroupBy(e=>e.Build).OrderBy(g=>g.Key)){int n=g.Max(e=>e.BuildLines?Lines(e):1);yield return(g.Key,next,next+n-1);next+=n;}}
 // A routed theme can omit a shape or an empty box that consumes a click. Keep the
 // source timing for the rendered copy only. Draft scenes keep their own order.
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Scene,Dictionary<int,int>> routeTiming=new();
 internal static Scene Routed(Scene source,Scene projected){
  if(source.Elements.Any(e=>e.Build>0))routeTiming.Add(projected,Groups(source).ToDictionary(g=>g.Order,g=>g.First));
  return projected;
 }
 static int FirstStep(Scene s,int group)=>routeTiming.TryGetValue(s,out var starts)&&starts.TryGetValue(group,out var first)?first:Groups(s).First(g=>g.Order==group).First;
 public static int Count(Scene? s)=>s==null||s.Elements.All(e=>e.Build==0)?0:Groups(s).Last().Last;
 /// <summary>How many lines of this object show at a step. 0 hides it; int.MaxValue shows all of it.</summary>
 public static int Shown(Scene s,Element e,int step){
  if(e.Build==0)return int.MaxValue;int first=FirstStep(s,e.Build);if(step<first)return 0;if(!e.BuildLines)return int.MaxValue;int lines=step-first+1;return lines>=Lines(e)?int.MaxValue:lines;
 }
 /// <summary>The step that brought this object, or its newest line, on.</summary>
 public static int Arrived(Scene s,Element e){return e.Build==0?0:FirstStep(s,e.Build);}
 /// <summary>The words up to and including that many written lines.</summary>
 public static string First(string value,int lines){if(lines==int.MaxValue)return value;int seen=0,at=0;while(at<value.Length){int end=value.IndexOf('\n',at);if(end<0)end=value.Length;if(value.AsSpan(at,end-at).Trim().Length>0&&++seen==lines)return value[..end];at=end+1;}return value;}
}

/// <summary>Capitals and list marks are drawn, not typed, so the saved words, chords and styles keep their places.</summary>
public static class TextShape{
 const string Ordinary="0123456789+-=()abcdefghijklmnoprstuvwxyz",High="⁰¹²³⁴⁵⁶⁷⁸⁹⁺⁻⁼⁽⁾ᵃᵇᶜᵈᵉᶠᵍʰⁱʲᵏˡᵐⁿᵒᵖʳˢᵗᵘᵛʷˣʸᶻ";
 const string LowFrom="0123456789+-=()aehijklmnoprstuvx",Low="₀₁₂₃₄₅₆₇₈₉₊₋₌₍₎ₐₑₕᵢⱼₖₗₘₙₒₚᵣₛₜᵤᵥₓ";
 /// <summary>Raised, lowered or ordinary characters for verse numbers, ordinals and formulas. One character stays one character, so chords and styles do not move. Null when a character has no such form.</summary>
 public static string? Shift(string text,int direction){
  var made=new char[text.Length];for(int i=0;i<text.Length;i++){
   char c=text[i];int back=High.IndexOf(c);if(back>=0)c=Ordinary[back];else if((back=Low.IndexOf(c))>=0)c=LowFrom[back];if(direction==0||char.IsWhiteSpace(c)){made[i]=c;continue;}
   var (from,to)=direction>0?(Ordinary,High):(LowFrom,Low);int at=from.IndexOf(char.ToLowerInvariant(c));if(at<0)return null;made[i]=to[at];
  }return new(made);
 }
 public static readonly string[] Cases=["As typed","CAPITALS","lower case","Each Word"],Lists=["None","Bullets","Dashes","Numbers"];
 public static (string Text,TextStyleSpan[]? Spans) Of(Element e,string value){
  var d=e.Decoration;var spans=e.Binding=="None"?e.TextStyles:null;if(d==null||d.Case==null&&d.List==null)return(value,spans);
  var chars=value.ToCharArray();if(d.Case!=null)for(int i=0;i<chars.Length;i++)chars[i]=d.Case=="CAPITALS"||d.Case=="Each Word"&&char.IsLetter(chars[i])&&(i==0||!char.IsLetterOrDigit(chars[i-1])&&chars[i-1] is not ('\'' or '’'))?char.ToUpperInvariant(chars[i]):d.Case=="lower case"?char.ToLowerInvariant(chars[i]):chars[i];
  var text=new string(chars);if(d.List==null)return(text,spans);
  var output=new System.Text.StringBuilder();var moved=new List<(int At,int Added)>();int at=0,number=0;foreach(var line in text.Split('\n')){if(output.Length>0||at>0)output.Append('\n');var mark=line.Trim().Length==0?"":d.List=="Numbers"?++number+".  ":d.List=="Dashes"?"–  ":"•  ";moved.Add((at,mark.Length));output.Append(mark).Append(line);at+=line.Length+1;}
  return(output.ToString(),spans?.Select(s=>{int start=s.Start+moved.Where(m=>m.At<=s.Start).Sum(m=>m.Added),end=s.Start+s.Length+moved.Where(m=>m.At<s.Start+s.Length).Sum(m=>m.Added);return s with{Start=start,Length=end-start};}).ToArray());
 }
}

/// <summary>Blanks in a saved message, written [[Name]]. [[Clock]] and [[Timer: Name]] keep counting while the message is up.</summary>
public static partial class MessageFields{
 [GeneratedRegex(@"\[\[([^\[\]\r\n]{1,80})\]\]")] private static partial Regex Mark();
 static bool Live(string name)=>name.Equals("Clock",StringComparison.OrdinalIgnoreCase)||name.StartsWith("Timer:",StringComparison.OrdinalIgnoreCase);
 public static string[] Names(Scene s)=>s.Elements.Where(e=>e.Type==ShapeType.Text).SelectMany(e=>Mark().Matches(e.Value)).Select(m=>m.Groups[1].Value.Trim()).Where(n=>!Live(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 public static bool Ticks(Element e)=>e.Type==ShapeType.Text&&(e.Binding is "Clock" or "Timer" or "Named timer" or "Text file" or "RSS feed"||e.Value.Contains("[[")&&Mark().Matches(e.Value).Any(m=>Live(m.Groups[1].Value.Trim())));
 /// <summary>Fills the blanks. A blank that was left empty disappears instead of showing its name to the room.</summary>
 public static Scene Fill(Scene s,string[]? fields){
  if(Names(s).Length==0)return s;var given=(fields??[]).Select(f=>f.Split('=',2)).Where(p=>p.Length==2).GroupBy(p=>p[0].Trim(),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Last()[1],StringComparer.OrdinalIgnoreCase);
  return s with{Elements=s.Elements.Select(e=>{if(e.Type!=ShapeType.Text)return e;var text=Mark().Replace(e.Value,m=>Live(m.Groups[1].Value.Trim())?m.Value:given.GetValueOrDefault(m.Groups[1].Value.Trim(),""));if(text.Length>20000)text=text[..20000];return text==e.Value?e:e with{Value=text,TextStyles=null,Chords=null};}).ToArray()};
 }
 public static string Now(string value,Snapshot s,DateTimeOffset now)=>!value.Contains("[[")?value:Mark().Replace(value,m=>{var n=m.Groups[1].Value.Trim();if(n.Equals("Clock",StringComparison.OrdinalIgnoreCase))return now.ToLocalTime().ToString("h:mm tt");if(!Live(n))return "";var name=n[6..].Trim();return (s.NamedTimerStates??[]).FirstOrDefault(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase))?.Format(now)??"";});
}

/// <summary>Puts the words of a slide into the text boxes of a theme's own slide design.</summary>
public static class ThemeLayouts{
 static Element[] Boxes(Scene s)=>s.Elements.Where(e=>e.Type==ShapeType.Text&&e.Binding=="None").ToArray();
 public static ThemeSlide? Choose(Theme t,Scene s,string? name=null){var all=t.Slides??[];if(all.Length==0)return null;int n=Boxes(s).Count(b=>b.Value.Trim().Length>0);return name!=null?all.FirstOrDefault(x=>x.Name==name):all.FirstOrDefault(x=>Boxes(x.Visual).Length==n)??all.OrderBy(x=>Math.Abs(Boxes(x.Visual).Length-n)).First();}
 /// <summary>Words, chords and identity come from the slide; place and look come from the design. Extra words go into the last box.</summary>
 public static Scene Apply(Scene s,Theme t,string? name=null){
  if(Choose(t,s,name) is not ThemeSlide design)return SceneAuthor.ApplyTheme(s,t);
  var words=Boxes(s).Where(b=>b.Value.Trim().Length>0).ToArray();var slots=Boxes(design.Visual);if(slots.Length==0)return SceneAuthor.ApplyTheme(s,t);var output=new List<Element>();int slot=0;
  foreach(var e in design.Visual.Elements){
   if(e.Type!=ShapeType.Text||e.Binding!="None"){output.Add(e with{ObjectGroup=null});continue;}
   int i=slot++;if(i>=words.Length)continue;
   var group=i==slots.Length-1&&words.Length>slots.Length?words[i..]:[words[i]];
   // Keep the familiar joined paragraph for ordinary text. Independently timed
   // or conditional words need separate objects even in a one-box design.
   if(group.Length>1&&!group.Any(x=>x.Build>0||x.Hidden||x.Show!=null||x.Opacity==0||x.Chords is {Length:>0}||x.TextStyles is {Length:>0})&&group.Sum(x=>x.Value.Length+1)<=20001)
    group=[group[0] with{Value=string.Join("\n",group.Select(x=>x.Value))}];
   int total=group.Length==1?1:group.Sum(Builds.Lines),used=0;
   foreach(var own in group){
    int rows=group.Length==1?1:Builds.Lines(own);
    var kept=own.TextStyles?.Select(x=>x with{Style=new TextRunStyle(Bold:x.Style.Bold,Italic:x.Style.Italic,Underline:x.Style.Underline,Strike:x.Style.Strike)}).Where(x=>x.Style!=new TextRunStyle()).ToArray();
    output.Add(e with{Id=own.Id,Value=own.Value,Y=e.Y+e.H*used/total,H=e.H*rows/total,Chords=own.Chords,TextStyles=kept is {Length:>0}?kept:null,ObjectGroup=null,
     Build=own.Build,BuildLines=own.BuildLines,Show=own.Show??e.Show,Hidden=e.Hidden||own.Hidden,Opacity=own.Opacity==0?0:e.Opacity,
     Animation=own.Animation=="None"?e.Animation:own.Animation,AnimationSeconds=own.AnimationSeconds,Exit=own.Exit,ExitSeconds=own.ExitSeconds,Reading=own.Reading});
    used+=rows;
   }
  }
  var ids=new HashSet<Guid>();for(int i=0;i<output.Count;i++)if(!ids.Add(output[i].Id))output[i]=output[i] with{Id=Guid.NewGuid()};
  return s with{Elements=[..output],Background=t.ApplyBackground?design.Visual.Background:s.Background,BackgroundEffect=t.ApplyBackground?design.Visual.BackgroundEffect:s.BackgroundEffect};
 }
}
/// <summary>A stage layout chosen for one stage screen while the show runs.</summary>
public sealed record StageScreen(Guid Display,string Layout,Scene? Scene);
