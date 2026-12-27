namespace Studio.Core;
// A bounded UTF-16 range with optional overrides of the element's base style.
public sealed record TextRunStyle(string? Color=null,string? Font=null,double? Size=null,bool? Bold=null,bool? Italic=null,bool? Underline=null,bool? Strike=null){
 public bool Valid=>(Color==null||(Color.Length is 7 or 9)&&Color[0]=='#'&&Color[1..].All(Uri.IsHexDigit))&&(Font==null||!string.IsNullOrWhiteSpace(Font)&&Font.Length<=128)&&(!Size.HasValue||double.IsFinite(Size.Value)&&Size.Value is >=1 and <=500);
 public bool Empty=>Color==null&&Font==null&&Size==null&&Bold==null&&Italic==null&&Underline==null&&Strike==null;
}
public sealed record TextStyleSpan(int Start,int Length,TextRunStyle Style){public int End=>Start+Length;}
public static class RichText{
 public static bool Boundary(string text,int index)=>index>=0&&index<=text.Length&&!(index>0&&index<text.Length&&char.IsHighSurrogate(text[index-1])&&char.IsLowSurrogate(text[index]));
 public static bool Valid(string text,TextStyleSpan[]? spans){
  if(spans==null)return true;if(spans.Length>2000)return false;int end=0;
  foreach(var s in spans){if(s==null||s.Style==null||!s.Style.Valid||s.Style.Empty||s.Start<end||s.Length<=0||s.Start<0||s.Start>text.Length||s.Length>text.Length-s.Start||!Boundary(text,s.Start)||!Boundary(text,s.End))return false;end=s.End;}
  return true;
 }
 public static TextStyleSpan[] Compact(IEnumerable<TextStyleSpan> spans){
  var list=new List<TextStyleSpan>();foreach(var s in spans.Where(s=>s.Length>0&&!s.Style.Empty).OrderBy(s=>s.Start)){
   if(list.Count>0&&list[^1].End==s.Start&&list[^1].Style==s.Style)list[^1]=list[^1] with{Length=list[^1].Length+s.Length};else list.Add(s);
  }
  if(list.Count>2000)throw new InvalidDataException("Text has too many separately formatted ranges.");
  return list.ToArray();
 }
 public static TextStyleSpan[] Apply(string text,TextStyleSpan[]? spans,int start,int length,TextRunStyle? style){
  if(!Valid(text,spans)||length<=0||start<0||start>text.Length||length>text.Length-start||!Boundary(text,start)||!Boundary(text,start+length)||style?.Valid==false)throw new InvalidDataException("Invalid text selection or formatting.");
  int end=start+length;var result=new List<TextStyleSpan>();
  foreach(var s in spans??[]){
   if(s.Start<start)result.Add(s with{Length=Math.Min(s.End,start)-s.Start});
   if(s.End>end){int at=Math.Max(end,s.Start);result.Add(s with{Start=at,Length=s.End-at});}
  }
  if(style is {Empty:false})result.Add(new(start,length,style));
  return Compact(result);
 }
 public static TextStyleSpan[] Slice(TextStyleSpan[]? spans,int start,int length){
  int end=start+length;return Compact((spans??[]).Select(s=>new TextStyleSpan(Math.Max(s.Start,start)-start,Math.Min(s.End,end)-Math.Max(s.Start,start),s.Style)).Where(s=>s.Length>0));
 }
 // Preserve unchanged prefixes/suffixes and shift their indices. New or rewritten
 // characters inherit their surrounding style only when that edited range was
 // entirely inside one explicit old span; never retarget unrelated formatting.
 public static TextStyleSpan[] Remap(string oldText,string newText,TextStyleSpan[]? spans){
  if(spans==null||spans.Length==0)return [];
  if(oldText==newText)return spans;
  int prefix=0;while(prefix<oldText.Length&&prefix<newText.Length&&oldText[prefix]==newText[prefix])prefix++;
  while(!Boundary(oldText,prefix)||!Boundary(newText,prefix))prefix--;
  int suffix=0;while(suffix<oldText.Length-prefix&&suffix<newText.Length-prefix&&oldText[oldText.Length-suffix-1]==newText[newText.Length-suffix-1])suffix++;
  while(!Boundary(oldText,oldText.Length-suffix)||!Boundary(newText,newText.Length-suffix))suffix--;
  int oldEnd=oldText.Length-suffix,newEnd=newText.Length-suffix,delta=newText.Length-oldText.Length;
  var result=new List<TextStyleSpan>();
  foreach(var s in spans){
   if(s.Start<prefix)result.Add(s with{Length=Math.Min(s.End,prefix)-s.Start});
   if(s.End>oldEnd){int a=Math.Max(s.Start,oldEnd);result.Add(s with{Start=a+delta,Length=s.End-a});}
  }
  var inherited=spans.FirstOrDefault(s=>s.Start<=prefix&&s.End>=oldEnd&&(oldEnd>prefix||s.Start<prefix&&s.End>prefix));
  if(inherited!=null&&newEnd>prefix)result.Add(new(prefix,newEnd-prefix,inherited.Style));
  return Compact(result);
 }
 // Enumerate contiguous base/override segments inside a line, preserving indices.
 public static IEnumerable<(string Text,TextRunStyle? Style)> Segments(string text,TextStyleSpan[]? spans,int start,int length){
  int end=start+length,at=start;
  foreach(var s in spans??[]){
   if(s.End<=start||s.Start>=end)continue;
   int a=Math.Max(s.Start,start),b=Math.Min(s.End,end);
   if(a>at)yield return(text[at..a],null);
   yield return(text[a..b],s.Style);at=b;
  }
  if(at<end)yield return(text[at..end],null);
 }
}
