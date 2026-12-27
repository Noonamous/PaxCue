namespace Studio.Core;
public sealed record TextCorrectionOptions(string Find,string Replacement,bool MatchCase=false,bool WholeWord=false);
public sealed record TextCorrectionRow(Guid PresentationId,Guid CueId,string Label,Scene Before,Scene After,int Replaced,int Skipped,string Status){public string ReviewLabel=>Label+"  |  "+Status;}
public sealed record TextCorrectionPlan(Workspace Original,Workspace Revised,TextCorrectionRow[] Rows){
 public int Replaced=>Rows.Sum(r=>r.Replaced);public int Skipped=>Rows.Sum(r=>r.Skipped);
}
public static class TextCorrection{
 static bool Word(string s,int index){
  if(index<0||index>=s.Length)return false;
  if(char.IsLowSurrogate(s[index])&&index>0&&char.IsHighSurrogate(s[index-1]))index--;
  var c=System.Globalization.CharUnicodeInfo.GetUnicodeCategory(s,index);
  return c is System.Globalization.UnicodeCategory.UppercaseLetter or System.Globalization.UnicodeCategory.LowercaseLetter or System.Globalization.UnicodeCategory.TitlecaseLetter or System.Globalization.UnicodeCategory.ModifierLetter or System.Globalization.UnicodeCategory.OtherLetter or System.Globalization.UnicodeCategory.DecimalDigitNumber or System.Globalization.UnicodeCategory.LetterNumber or System.Globalization.UnicodeCategory.OtherNumber or System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark or System.Globalization.UnicodeCategory.ConnectorPunctuation;
 }
 static bool WellFormed(string s){for(int i=0;i<s.Length;i++){if(char.IsHighSurrogate(s[i])){if(++i>=s.Length||!char.IsLowSurrogate(s[i]))return false;}else if(char.IsLowSurrogate(s[i]))return false;}return true;}
 static TextStyleSpan[] ReplaceStyle(TextStyleSpan[]? spans,int start,int end,int length){
  if(spans==null||spans.Length==0)return [];
  var result=new List<TextStyleSpan>();int delta=length-(end-start);
  foreach(var s in spans){
   if(s.End<=start){result.Add(s);continue;}
   if(s.Start>=end){result.Add(s with{Start=s.Start+delta});continue;}
   if(s.Start<start)result.Add(s with{Length=start-s.Start});
   if(s.End>end)result.Add(s with{Start=start+length,Length=s.End-end});
  }
  var inherited=spans.FirstOrDefault(s=>s.Start<=start&&s.End>=end);
  if(inherited!=null&&length>0)result.Add(new(start,length,inherited.Style));
  return RichText.Compact(result);
 }
 public static TextCorrectionPlan Plan(Workspace source,IEnumerable<Guid> presentations,TextCorrectionOptions options){
  if(string.IsNullOrEmpty(options.Find)||options.Find.Length>256||options.Replacement.Length>1000||!WellFormed(options.Find)||!WellFormed(options.Replacement))throw new InvalidDataException("Enter 1-256 search characters and at most 1,000 replacement characters.");
  var set=presentations.ToHashSet();if(set.Count==0||set.Any(id=>!source.Library.Any(p=>p.Id==id)))throw new InvalidDataException("Select existing presentations.");
  if(source.Library.Where(p=>set.Contains(p.Id)).Sum(p=>p.Cues.Length)>5000)throw new InvalidDataException("Select a narrower scope (at most 5,000 slides).");
  var rows=new List<TextCorrectionRow>();var library=new Dictionary<Guid,Presentation>();int hits=0;
  foreach(var p in source.Library.Where(p=>set.Contains(p.Id))){
   var cues=new Dictionary<Guid,Cue>();
   foreach(var cue in p.Cues){
    var result=new List<Element>();int replaced=0,skips=0;var reasons=new HashSet<string>();
    foreach(var e in cue.Visual.Elements){
     if(e.Type!=ShapeType.Text||e.Binding!="None"){result.Add(e);continue;}
     var found=new List<(int Start,int End)>();int at=0;
     while(at<=e.Value.Length-options.Find.Length){
      int n=e.Value.IndexOf(options.Find,at,options.MatchCase?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase);if(n<0)break;
      int end=n+options.Find.Length;at=end;
      if(!RichText.Boundary(e.Value,n)||!RichText.Boundary(e.Value,end)||options.WholeWord&&(Word(e.Value,n-1)||Word(e.Value,end)))continue;
      if(++hits>5000)throw new InvalidDataException("More than 5,000 matches. Select a narrower scope.");
      if(string.Equals(e.Value[n..end],options.Replacement,StringComparison.Ordinal))continue;
      if(e.Locked){skips++;reasons.Add("locked text");continue;}
      // An anchored chord at a match start or within the replaced range must be reviewed manually.
      if((e.Chords??[]).Any(m=>m.Start<end&&m.End>n||m.Start>=n&&m.Start<end)){skips++;reasons.Add("chord anchor");continue;}
      found.Add((n,end));
     }
     if(found.Count==0){result.Add(e);continue;}
     long target=(long)e.Value.Length+(long)found.Count*(options.Replacement.Length-options.Find.Length);
     if(target>20000){skips+=found.Count;reasons.Add("text length limit");result.Add(e);continue;}
     string value=e.Value;var styles=e.TextStyles;var chords=e.Chords;
     try{
      foreach(var edit in found.AsEnumerable().Reverse()){
       int d=options.Replacement.Length-(edit.End-edit.Start);value=value[..edit.Start]+options.Replacement+value[edit.End..];
       styles=styles==null?null:ReplaceStyle(styles,edit.Start,edit.End,options.Replacement.Length);
       chords=chords?.Select(m=>m.Start>=edit.End?m with{Start=m.Start+d,End=m.End+d}:m).ToArray();
      }
      if(!RichText.Valid(value,styles))throw new InvalidDataException("Rich text range invalid");
     }catch(InvalidDataException){skips+=found.Count;reasons.Add("formatting range limit");result.Add(e);continue;}
     result.Add(e with{Value=value,TextStyles=styles,Chords=chords});replaced+=found.Count;
    }
    if(replaced==0&&skips==0)continue;
    var after=replaced>0?cue.Visual with{Elements=result.ToArray()}:cue.Visual;
    Workspace.ValidateScene(after);
    var status=$"{replaced} replacement(s)"+(skips>0?$"; {skips} skipped ({string.Join(", ",reasons)})":"");
    rows.Add(new(p.Id,cue.Id,p.Title+" / "+cue.Name,cue.Visual,after,replaced,skips,status));
    if(replaced>0)cues.Add(cue.Id,cue with{Visual=after});
   }
   if(cues.Count>0)library.Add(p.Id,p with{Cues=p.Cues.Select(c=>cues.GetValueOrDefault(c.Id,c)).ToArray()});
  }
  var revised=library.Count==0?source:source with{Library=source.Library.Select(p=>library.GetValueOrDefault(p.Id,p)).ToArray()};
  revised.Validate();return new(source,revised,rows.ToArray());
 }
}
