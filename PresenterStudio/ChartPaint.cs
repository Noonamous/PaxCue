using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Draws chart lines the same way everywhere: stage screens, the Chart page, the performance view and paper.
// Every chord starts exactly over its syllable, and words only move apart when two chords would touch.
public sealed record ChartInk(Brush Word,Brush Chord,Brush Bar,Brush Cue){
 public static readonly ChartInk Stage=Of("#FFFFFF","#FFD75E","#8E97A6","#8FD0C4"),Quiet=Of("#7D8592","#A8925A","#565D68","#5F8079"),Page=Of("#ECEFF4","#FFD75E","#7D8696","#8FD0C4"),Paper=Of("#111111","#8A3F00","#777777","#2E6B60");
 static ChartInk Of(string a,string b,string c,string d){static Brush make(string s){var x=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));x.Freeze();return x;}return new(make(a),make(b),make(c),make(d));}
}
public sealed class ChartRow{
 public readonly List<(FormattedText Text,double X)> Above=[],Words=[];public double Width,Lift,Drop;public double Height=>Lift+Drop;
 public void Draw(DrawingContext d,double x,double y){foreach(var (t,at) in Above)d.DrawText(t,new Point(x+at,y));foreach(var (t,at) in Words)d.DrawText(t,new Point(x+at,y+Lift));}
}
public static class ChartPaint{
 static readonly Typeface words=new(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),strong=new(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),aside=new(new FontFamily("Segoe UI"),FontStyles.Italic,FontWeights.SemiBold,FontStretches.Normal);
 public static FormattedText Text(string s,Typeface face,double size,Brush ink)=>new(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,size,ink,1){Trimming=TextTrimming.None};
 public static FormattedText Strong(string s,double size,Brush ink)=>Text(s,strong,size,ink);
 public static FormattedText Regular(string s,double size,Brush ink)=>Text(s,words,size,ink);
 sealed class Piece{public ChartRun Run=null!;public bool Break;}
 /// <summary>One chart line as rows that fit the width. A long line continues below, chords and words together.</summary>
 public static List<ChartRow> Rows(ChartLine line,double size,double width,ChartInk ink,double chordScale=.82){
  var rows=new List<ChartRow>();if(line.Empty)return rows;var pieces=new List<Piece>();bool open=false;
  foreach(var run in ChartMusic.Runs(line)){
   if(run.Word==""){pieces.Add(new(){Run=run,Break=line.Band?run.Kind!=ChartMark.Bar:open||pieces.Count==0});open=true;continue;}
   int at=0;bool first=true;while(at<run.Word.Length){int end=run.Word.IndexOf(' ',at);end=end<0?run.Word.Length:end+1;pieces.Add(new(){Run=new(first?run.Label:"",run.Word[at..end],run.Kind),Break=open});open=run.Word[end-1]==' ';at=end;first=false;}
  }
  double small=line.Band?size:size*chordScale,gap=size*.24;var probe=Regular("Ag",size,ink.Word);bool any=line.Tokens.Length>0;double lift=!any||line.Band?0:small*1.1,drop=line.Band?size*1.3:Math.Min(probe.Height,size*1.26);
  ChartRow fresh()=>new(){Lift=lift,Drop=drop};var row=fresh();double x=0,chordEnd=double.NegativeInfinity;
  for(int i=0;i<pieces.Count;){
   int j=i+1;while(j<pieces.Count&&!pieces[j].Break)j++;
   // Lay out one unbreakable stretch, then start again on a new row if it runs past the edge.
   for(int attempt=0;;attempt++){
    double px=x,pc=chordEnd;var above=new List<(FormattedText,double)>();var under=new List<(FormattedText,double)>();
    for(int k=i;k<j;k++){
     var r=pieces[k].Run;
     if(r.Label!=""){var t=Text(r.Label,r.Kind==ChartMark.Cue?aside:strong,r.Kind==ChartMark.Cue?small*.8:small,r.Kind==ChartMark.Chord?ink.Chord:r.Kind==ChartMark.Bar?ink.Bar:ink.Cue);double start=Math.Max(px,pc+gap);px=start;above.Add((t,start));pc=start+t.WidthIncludingTrailingWhitespace;if(r.Word=="")px=pc+gap;}
     if(r.Word!=""){var t=Regular(r.Word,size,ink.Word);under.Add((t,px));px+=t.WidthIncludingTrailingWhitespace;}
    }
    double right=Math.Max(under.Count>0?under[^1].Item2+under[^1].Item1.Width:0,above.Count>0?above[^1].Item2+above[^1].Item1.Width:0);
    if(right>width&&attempt==0&&(row.Above.Count>0||row.Words.Count>0)){rows.Add(row);row=fresh();x=0;chordEnd=double.NegativeInfinity;continue;}
    row.Above.AddRange(above);row.Words.AddRange(under);row.Width=Math.Max(row.Width,right);x=px;chordEnd=pc;break;
   }
   i=j;
  }
  rows.Add(row);return rows;
 }
 public static double Height(IEnumerable<ChartRow> rows,double size)=>rows.Sum(r=>r.Height+size*.16);
 // ---- Stage screens ----
 sealed record Block(ChartLine[] Lines,bool Now);
 static (double Height,bool Wrapped,double Widest) Measure(Block[] blocks,double size,double width){
  double h=0,w=0;bool wrapped=false;foreach(var b in blocks){foreach(var l in b.Lines){var rows=Rows(l,size,width,ChartInk.Stage);wrapped|=rows.Count>1;h+=Height(rows,size);w=Math.Max(w,rows.Max(r=>r.Width));}h+=size*.3;}return(h,wrapped,w);
 }
 /// <summary>Largest size that fits. Smaller text is worth it to keep lines whole, but not tiny text.</summary>
 static double Fit(Block[] blocks,double most,double width,double height,out bool fits){
  double least=Math.Min(most,30);double best(bool whole){double lo=least,hi=most;bool ok(double s){var m=Measure(blocks,s,width);return m.Height<=height&&m.Widest<=width&&!(whole&&m.Wrapped);}if(ok(hi))return hi;if(!ok(lo))return 0;for(int i=0;i<8;i++){double mid=(lo+hi)/2;if(ok(mid))lo=mid;else hi=mid;}return lo;}
  double folded=best(false),whole=best(true);fits=folded>0;return whole>=folded*.62&&whole>0?whole:folded>0?folded:least;
 }
 static Block[] Blocks(Element e,Snapshot? s){
  if(s==null)return [new(e.Value.Split('\n').Select(ChartMusic.Parse).ToArray(),true)];
  if(e.Binding.StartsWith("Next"))return [new(ChartStage.Lines(s.Next,e.Binding),true)];
  if(!s.Layers.TryGetValue(Plane.Slide,out var live)||s.Current==null)return [];
  var now=s.Current with{Cue=s.Current.Cue with{Visual=live}};var part=s.Chart?.Section??[];if(!part.Any(o=>o.CueIndex==now.CueIndex&&o.CueId==now.CueId))part=[now];
  return part.Select(o=>o.CueIndex==now.CueIndex&&o.CueId==now.CueId?new Block(ChartStage.Lines(now,e.Binding),true):new(ChartStage.Lines(o,e.Binding),false)).Where(b=>b.Lines.Length>0).ToArray();
 }
 public static Drawing Stage(Element e,Snapshot? s){
  var made=new DrawingGroup();using(var d=made.Open()){
   if(e.Binding=="Song order")Order(d,e,s);
   else{
    var blocks=Blocks(e,s);if(blocks.Length>0){
     double size=Fit(blocks,e.Size,e.W,e.H,out bool fits);
     // A very long part keeps the live lines on screen and lets the ones already sung go first.
     while(!fits&&blocks.Length>1&&!blocks[0].Now){blocks=blocks[1..];size=Fit(blocks,e.Size,e.W,e.H,out fits);}while(!fits&&blocks.Length>1&&!blocks[^1].Now){blocks=blocks[..^1];size=Fit(blocks,e.Size,e.W,e.H,out fits);}
     var word=Paint(e.Color);double tall=Measure(blocks,size,e.W).Height,y=e.Y+(e.Binding.StartsWith("Next")?0:Math.Max(0,(e.H-tall)/2));d.PushClip(new RectangleGeometry(new Rect(e.X,e.Y,e.W,e.H)));
     foreach(var b in blocks){double top=y;var ink=b.Now?ChartInk.Stage with{Word=word}:ChartInk.Quiet;foreach(var l in b.Lines)foreach(var r in Rows(l,size,e.W,ink)){r.Draw(d,e.X+(e.Align=="Center"?(e.W-r.Width)/2:e.Align=="Right"?e.W-r.Width:0),y);y+=r.Height+size*.16;}y+=size*.3;}
     d.Pop();
    }
   }
  }
  made.Freeze();return made;
 }
 static Brush Paint(string color){try{var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));b.Freeze();return b;}catch(FormatException){return Brushes.White;}}
 static void Order(DrawingContext d,Element e,Snapshot? s){
  var names=s==null?e.Value.Split("   ",StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries):s.Chart?.Order??(s.Current is Occurrence one?[one.Section]:[]);var colors=s==null?[]:s.Chart?.Colors??(s.Current is Occurrence c?[c.Color]:[]);int at=s==null?1:s.Chart?.At??0;if(names.Length==0)return;
  double pad=e.Size*.5,gap=e.Size*.35;var texts=names.Select((n,i)=>Text(n,i==at?strong:words,e.Size,i==at?Brushes.White:ChartInk.Page.Bar)).ToArray();var wide=texts.Select(t=>t.Width+pad*2).ToArray();double total=wide.Sum()+gap*(wide.Length-1),before=wide.Take(at).Sum()+gap*at,shift=total<=e.W?0:Math.Clamp(before+wide[Math.Min(at,wide.Length-1)]/2-e.W/2,0,total-e.W),x=e.X-shift;
  d.PushClip(new RectangleGeometry(new Rect(e.X,e.Y,e.W,e.H)));
  for(int i=0;i<names.Length;i++){var box=new Rect(x,e.Y,wide[i],e.H);var tone=Paint(i<colors.Length?colors[i]:"#5B8DEF");if(i==at)d.DrawRoundedRectangle(tone,null,box,8,8);else{d.PushOpacity(.8);d.DrawRoundedRectangle(Paint("#1F242D"),null,box,8,8);d.DrawRectangle(tone,null,new Rect(x+8,e.Y+e.H-4,wide[i]-16,3));d.Pop();}
   if(i==at)texts[i].SetForegroundBrush(Dark(tone)?Brushes.White:Brushes.Black);d.DrawText(texts[i],new Point(x+pad,e.Y+(e.H-texts[i].Height)/2));x+=wide[i]+gap;}
  d.Pop();
 }
 public static bool Dark(Brush b)=>b is not SolidColorBrush{Color:var c}||.299*c.R+.587*c.G+.114*c.B<150;
}
