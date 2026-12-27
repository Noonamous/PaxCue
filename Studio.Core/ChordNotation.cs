using System.Text.RegularExpressions;
namespace Studio.Core;
public enum ChordDisplay{Letters,Nashville,Roman}
public static class ChordNotation{
 static readonly Regex Symbol=new(@"^([A-G])([#b♯♭]{0,2})((?:(?:maj|min|dim|aug|sus|add|omit|no|alt|m|M)|[0-9#+b♯♭Δø°o()\-\+])*)$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
 static readonly string[] Letters=["C","D","E","F","G","A","B"];
 static readonly int[] Natural=[0,2,4,5,7,9,11];
 static readonly int[] MajorIntervals=[0,2,4,5,7,9,11];
 static readonly string[] Roman=["I","II","III","IV","V","VI","VII"];
 static readonly string[] Sharp=["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"],Flat=["C","Db","D","Eb","E","F","Gb","G","Ab","A","Bb","B"];
 static (int Letter,int Semitone,string Suffix)? Parse(string label){
  if(label.Length>64)return null;var m=Symbol.Match(label);if(!m.Success)return null;
  int letter=Array.IndexOf(Letters,m.Groups[1].Value),alteration=0;
  foreach(char ch in m.Groups[2].Value)alteration+=ch is '#' or '♯'?1:-1;
  return(letter,(Natural[letter]+alteration+24)%12,m.Groups[3].Value);
 }
 public static bool IsChord(string label)=>Parse(label.Split('/')[0])!=null;
 public static string Transpose(string label,int semitones,bool flats){
  if(semitones is <-12 or >12)throw new ArgumentOutOfRangeException(nameof(semitones));if(semitones==0)return label;
  string convert(string part){var p=Parse(part);return p.HasValue?(flats?Flat:Sharp)[(p.Value.Semitone+semitones+24)%12]+p.Value.Suffix:part;}
  return string.Join("/",label.Split('/').Select(convert));
 }
 public static string TransposeKey(string key,int semitones,bool flats){
  int space=key.IndexOf(' ');return space>0?Transpose(key[..space],semitones,flats)+key[space..]:Transpose(key,semitones,flats);
 }
 public static string Format(string label,string? key,ChordDisplay format){
  if(format==ChordDisplay.Letters||string.IsNullOrWhiteSpace(key))return label;
  // Major-scale interval degrees relative to the stated tonic; minor quality
  // belongs to the chord symbol, e.g. Am in A minor is 1m; C is b3.
  var tonic=Parse(key.Trim().Replace(" major","",StringComparison.OrdinalIgnoreCase).Replace(" minor","m",StringComparison.OrdinalIgnoreCase));if(tonic==null)return label;
  string convert(string part,bool bass){
   var p=Parse(part);if(p==null)return part;
   int degree=(p.Value.Letter-tonic.Value.Letter+7)%7;
   int delta=((p.Value.Semitone-tonic.Value.Semitone-MajorIntervals[degree]+30)%12)-6;
   if(Math.Abs(delta)>2)return part;
   string prefix=delta<0?new string('b',-delta):new string('#',delta);
   string suffix=p.Value.Suffix;
   if(format==ChordDisplay.Nashville)return prefix+(degree+1)+suffix;
   string numeral=Roman[degree];
   if(!bass){
    if(suffix.StartsWith("min",StringComparison.Ordinal)){numeral=numeral.ToLowerInvariant();suffix=suffix[3..];}
    else if(suffix.StartsWith("m",StringComparison.Ordinal)&&!suffix.StartsWith("maj",StringComparison.Ordinal)){numeral=numeral.ToLowerInvariant();suffix=suffix[1..];}
    else if(suffix.StartsWith("dim",StringComparison.Ordinal)||suffix.StartsWith("ø")||suffix.StartsWith("°")||suffix.StartsWith("o"))numeral=numeral.ToLowerInvariant();
   }
   return prefix+numeral+suffix;
  }
  var parts=label.Split('/');return string.Join("/",parts.Select((part,i)=>convert(part,i>0)));
 }
}
public static class StageLayouts{
 public static string[] Builtins=>["Current + next","Current only","Notes","Chords + lyrics","Nashville + lyrics","Roman + lyrics","Chords only","Numbers only",..ChartStage.Layouts];
 public static bool Chords(string layout)=>layout is "Chords + lyrics" or "Nashville + lyrics" or "Roman + lyrics" or "Chords only" or "Numbers only";
 public static ChordDisplay Notation(string layout)=>layout is "Nashville + lyrics" or "Numbers only"?ChordDisplay.Nashville:layout=="Roman + lyrics"?ChordDisplay.Roman:ChordDisplay.Letters;
 public static bool Lyrics(string layout)=>layout is not ("Chords only" or "Numbers only");
 /// <summary>Every layout a slide or screen can ask for. A saved layout with a built-in name is that built-in, edited.</summary>
 public static string[] Names(Workspace d)=>[..Builtins,..(d.StageTemplates??[]).Select(t=>t.Name).Where(n=>!Builtins.Contains(n))];
 public static bool Edited(Workspace d,string name)=>Builtins.Contains(name)&&(d.StageTemplates??[]).Any(t=>t.Name==name);
 public static Scene Of(Workspace d,string name)=>(d.StageTemplates??[]).FirstOrDefault(t=>t.Name==name)?.Layout??Starting(name);
 public static Workspace Save(Workspace d,string name,Scene layout)=>d with{StageTemplates=(d.StageTemplates??[]).Any(t=>t.Name==name)?d.StageTemplates!.Select(t=>t.Name==name?t with{Layout=layout}:t).ToArray():[..(d.StageTemplates??[]),new(name,layout)]};
 /// <summary>Drops a saved layout. For an edited built-in this brings the original back.</summary>
 public static Workspace Remove(Workspace d,string name){
  if(!Builtins.Contains(name)&&Uses(d,name) is int n and >0)throw new InvalidOperationException($"{name} is still used in {n} place{(n==1?"":"s")}. Choose another layout there first.");
  return d with{StageTemplates=(d.StageTemplates??[]).Where(t=>t.Name!=name).ToArray()};
 }
 public static int Uses(Workspace d,string name)=>StepNames.Count(d,ActionKind.SetStage,name)+(d.Displays??[]).Count(x=>x.StageLayout==name);
 public static Workspace Rename(Workspace d,string from,string to){
  to=to.Trim();if(to=="")throw new InvalidOperationException("Name the stage layout.");if(Builtins.Contains(from))throw new InvalidOperationException("A built-in layout keeps its name. Duplicate it to make your own.");if(to==from)return d;if(Names(d).Contains(to,StringComparer.OrdinalIgnoreCase)&&!string.Equals(from,to,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Another stage layout already has that name.");
  return StepNames.Rename(d,ActionKind.SetStage,from,to) with{StageTemplates=(d.StageTemplates??[]).Select(t=>t.Name==from?t with{Name=to}:t).ToArray(),Displays=d.Displays?.Select(x=>x.StageLayout==from?x with{StageLayout=to}:x).ToArray()};
 }
 /// <summary>A built-in layout written out as ordinary objects, so every part of it can be moved, restyled or removed.</summary>
 public static Scene Starting(string name){
  if(ChartStage.Charted(name))return ChartStage.Starting(name);
  static Element words(string binding,string sample,double x,double y,double w,double h,double size,string color="#FFFFFF",string align="Left",string font="Segoe UI",bool bold=false,string vertical="Center",string? show=null)=>new(Guid.NewGuid(),ShapeType.Text,sample,x,y,w,h,color,size,align,1,font,bold,Binding:binding,Show:show,Decoration:vertical=="Center"?null:new Decoration(Vertical:vertical));
  static Element box(double y,double h,string color,string? show=null)=>new(Guid.NewGuid(),ShapeType.Rectangle,"",0,y,1920,h,color,Show:show);
  bool chords=Chords(name),both=name=="Current + next"||chords;string kind=name switch{"Chords + lyrics"=>"chords","Nashville + lyrics"=>"numbers","Roman + lyrics"=>"Roman","Chords only"=>"chord-only","Numbers only"=>"number-only",_=>"text"};
  string now=name=="Notes"?"Notes for this slide appear here":kind switch{"chords"=>"G              C\nLet the morning shine","numbers"=>"1              4\nLet the morning shine","Roman"=>"I              IV\nLet the morning shine","chord-only"=>"G    C    Em    D","number-only"=>"1    4    6m    5",_=>"Let the morning shine\nSing together"},next=kind switch{"chords"=>"Em             D\nAll the earth will sing","numbers"=>"6m             5\nAll the earth will sing","Roman"=>"vi             V\nAll the earth will sing","chord-only"=>"Em    D    C","number-only"=>"6m    5    4",_=>"All the earth will sing"};
  string font=chords?"Consolas":"Segoe UI";var parts=new List<Element>{box(0,85,"#142239"),words("Presentation","Song title",45,0,1100,85,38,"#87CEFA"),words("Current group","Verse 1",1165,0,460,85,38,"#87CEFA","Right")};
  if(chords)parts.Add(words("Current key","G",1645,0,230,85,38,"#F2B84B","Right",bold:true));
  parts.Add(words(name=="Notes"?"Notes":"Current "+kind,now,70,110,1780,both?530:820,chords?56:78,font:font));
  if(both){parts.Add(box(650,285,"#18263B"));parts.Add(words("None","NEXT",70,660,160,50,36,"#87CEFA"));parts.Add(words("Next group","Chorus",240,660,1610,50,36,"#87CEFA"));parts.Add(words("Next "+kind,next,70,720,1780,200,chords?42:54,font:font));}
  parts.Add(box(85,90,"#512A35","Stage message up"));parts.Add(words("Stage message","Message to the stage",30,85,1860,90,45,align:"Center",show:"Stage message up"));
  parts.Add(box(955,125,"#142239"));parts.Add(words("Clock","10:42 AM",70,955,800,125,48,"#90EE90"));parts.Add(words("Timer","00:05:00",1050,955,800,125,48,"#90EE90","Right"));return new(name,parts.ToArray(),"#000000");
 }
}
