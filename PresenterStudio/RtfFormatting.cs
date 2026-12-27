using System.IO;
using Studio.Core;
namespace PresenterStudio;
internal static class RtfFormatting{
 sealed record FormattedRun(int Start,int Length,string Font,double Size,string? Color,bool Bold,bool Italic,bool Underline,bool Strike);
 public sealed record Data(string Plain,string? Alignment,TextStyleSpan[] Styles);
 // The words come with a style for every stretch of letters. The native base style is kept when a
 // property is the same everywhere; variation comes from the stretches, checked against the same plain text.
 public static Data Read(byte[]? rtf,Element baseline,double scale,HashSet<string> warnings){
  if(rtf==null||rtf.Length==0)return new("",null,[]);
  if(rtf.Length>1_000_000)throw new InvalidDataException("RTF exceeds size limit");
  var all=new List<FormattedRun>();var words=new System.Text.StringBuilder();var alignments=new HashSet<string>();bool opening=true;
  foreach(var paragraph in RtfText.Read(rtf)){
   if(paragraph.Align!=null)alignments.Add(paragraph.Align is "Left" or "Right"?paragraph.Align:"Center");if(!opening)words.Append('\n');opening=false;
   foreach(var run in paragraph.Runs){var size=run.Points/.75*scale;if(!double.IsFinite(size))size=baseline.Size;all.Add(new(words.Length,run.Text.Length,run.Font,Math.Clamp(size,1,500),run.Color??"#FF000000",run.Bold,run.Italic,run.Underline,run.Strike));words.Append(run.Text);}
  }
  string plain=words.ToString().TrimEnd('\n');
  if(plain.Length>20000){int end=20000;while(!RichText.Boundary(plain,end))end--;plain=plain[..end];warnings.Add("Native text longer than 20,000 characters truncated.");}
  if(all.Count>2000){
   warnings.Add("Complex native RTF structure retained as plain text with its base style.");return new(plain,null,[]);
  }
  var result=new List<TextStyleSpan>();var first=all.FirstOrDefault();
  if(first!=null){
   bool fonts=all.Any(r=>r.Font!=first.Font),sizes=all.Any(r=>Math.Abs(r.Size-first.Size)>.1),colors=all.Any(r=>r.Color!=first.Color),bolds=all.Any(r=>r.Bold!=first.Bold),italics=all.Any(r=>r.Italic!=first.Italic),underlines=all.Any(r=>r.Underline!=first.Underline),strikes=all.Any(r=>r.Strike!=first.Strike);
   // Underline/strike are not available in the protobuf base adapter, so
   // preserve uniform true values as well as mixed values.
   foreach(var r in all){
    int n=Math.Min(r.Length,plain.Length-r.Start);if(n<=0)continue;if(!RichText.Boundary(plain,r.Start)||!RichText.Boundary(plain,r.Start+n))continue;
    string? color=colors?r.Color:null;if(color==baseline.Color||color=="#FF"+baseline.Color.TrimStart('#'))color=null;
    var style=new TextRunStyle(color,fonts&&r.Font!=baseline.Font&&r.Font.Length<=128?r.Font:null,sizes&&Math.Abs(r.Size-baseline.Size)>.1?r.Size:null,bolds&&r.Bold!=baseline.Bold?r.Bold:null,italics&&r.Italic!=baseline.Italic?r.Italic:null,(underlines||r.Underline)&&r.Underline!=(baseline.Decoration?.Underline??false)?r.Underline:null,(strikes||r.Strike)&&r.Strike!=(baseline.Decoration?.Strike??false)?r.Strike:null);
    if(!style.Empty)result.Add(new(r.Start,n,style));
   }
  }
  if(alignments.Count>1)warnings.Add("Mixed native paragraph alignment approximated by its base alignment.");
  return new(plain,alignments.Count==1?alignments.First():null,RichText.Compact(result));
 }
}
