using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
internal static class ReviewPack{
 internal static BitmapSource Thumbnail(Scene scene,int width=960,int height=540){
  Workspace.ValidateScene(scene);var surface=new Surface();surface.Measure(new Size(width,height));surface.Arrange(new Rect(0,0,width,height));surface.Preview(scene);surface.UpdateLayout();
  var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);bitmap.Freeze();surface.StopRenderingTimers();return bitmap;
 }
 internal static byte[] Encode(BitmapSource bmp,bool png){BitmapEncoder encoder=png?new PngBitmapEncoder():new JpegBitmapEncoder{QualityLevel=88};encoder.Frames.Add(BitmapFrame.Create(bmp));using var ms=new MemoryStream();encoder.Save(ms);return ms.ToArray();}
 static string Cell(string value){
  // Prevent exported text from becoming a spreadsheet executable formula.
  if(value.Length>0&&("=+-@\t\r\n".Contains(value[0])||value.TrimStart() is string trimmed&&trimmed.Length>0&&"=+-@".Contains(trimmed[0])))value="'"+value;
  return "\""+value.Replace("\"","\"\"")+"\"";
 }
 static string Lyric(Occurrence o)=>string.Join("\n",o.Cue.Visual.Elements.Where(e=>e.Type==ShapeType.Text).Select(e=>e.Value));
 public static void Write(string path,string title,IReadOnlyList<Occurrence> cues,bool notes,bool images){
  if(cues.Count is <1 or >600)throw new InvalidDataException("Choose a service with 1-600 cue occurrences.");
  string pending=path+"."+Guid.NewGuid().ToString("N")+".partial";long imageBytes=0;
  try{
   using(var file=new FileStream(pending,FileMode.CreateNew))
   using(var zip=new ZipArchive(file,ZipArchiveMode.Create)){
    var pages=new List<RasterPdf.Page>();const int pageWidth=1224,pageHeight=1584,perPage=3;int total=(cues.Count+perPage-1)/perPage;
    var csv=new StringBuilder("Cue,Presentation,Section,Slide,Key,Lyrics,Notes\r\n");
    void entry(string name,byte[] data){using var dest=zip.CreateEntry(name,CompressionLevel.Fastest).Open();dest.Write(data);}
    var flags=0;
    for(int start=0;start<cues.Count;start+=perPage){
     var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){
      dc.DrawRectangle(Brushes.White,null,new Rect(0,0,pageWidth,pageHeight));
      var ink=new SolidColorBrush(Color.FromRgb(20,29,43));var muted=new SolidColorBrush(Color.FromRgb(75,87,101));var accent=new SolidColorBrush(Color.FromRgb(31,99,153));var line=new Pen(new SolidColorBrush(Color.FromRgb(215,222,230)),2);
      void text(string value,double x,double y,double width,double height,double size,Brush brush,bool bold=false){
       var t=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,brush,1){MaxTextWidth=width,MaxTextHeight=height,Trimming=TextTrimming.CharacterEllipsis};
       dc.PushClip(new RectangleGeometry(new Rect(x,y,width,height)));dc.DrawText(t,new Point(x,y));dc.Pop();
      }
      text("PAXCUE  /  REHEARSAL BOOK",60,44,1104,38,26,accent,true);
      text(title,60,90,1104,78,44,ink,true);
      dc.DrawLine(line,new Point(60,186),new Point(1164,186));
      for(int i=start;i<Math.Min(start+perPage,cues.Count);i++){
       var o=cues[i];var y=212+(i-start)*426;bool dynamic=o.Cue.Visual.BackgroundEffect?.Animated==true||o.Cue.Visual.Elements.Any(e=>e.Type is ShapeType.Video or ShapeType.LiveInput||e.Animation!="None")||o.Cue.Actions.Length>0;
       if(dynamic)flags++;
       text($"{i+1:000}  /  {o.Title}  /  {o.Section}",60,y,1104,46,32,ink,true);
       var thumbnail=Thumbnail(o.Cue.Visual);dc.DrawImage(thumbnail,new Rect(60,y+58,464,261));
       dc.DrawRectangle(null,line,new Rect(60,y+58,464,261));
       text(o.Cue.Name+(string.IsNullOrWhiteSpace(o.Key)?"":"   |   Key "+o.Key),548,y+62,616,48,27,accent,true);
       string lyric=Lyric(o);
       text(string.IsNullOrWhiteSpace(lyric)?"[No static text]":lyric,548,y+122,616,notes?99:186,25,ink);
       if(notes&&!string.IsNullOrWhiteSpace(o.Cue.Notes)){text("NOTES  (full text in CSV)",548,y+233,616,34,20,accent,true);text(o.Cue.Notes,548,y+267,616,94,23,muted);}
       if(dynamic)text("Static preview: media, transitions and actions not executed.",60,y+331,464,62,21,muted);
       dc.DrawLine(line,new Point(60,y+409),new Point(1164,y+409));
       csv.Append(string.Join(",",new[]{(i+1).ToString(CultureInfo.InvariantCulture),o.Title,o.Section,o.Cue.Name,o.Key,lyric,notes?o.Cue.Notes:""}.Select(Cell))).Append("\r\n");
       if(images){var bytes=Encode(thumbnail,true);imageBytes+=bytes.Length;if(imageBytes>500_000_000)throw new InvalidDataException("Slide image export exceeds 500 MB. Turn off image export.");entry($"slides/{i+1:0000}.png",bytes);}
      }
      text("STATIC DRAFT / NOT LIVE PROGRAM",60,1517,840,32,21,muted,true);text($"Page {start/perPage+1} of {total}",960,1517,204,32,21,muted);
     }
     var page=new RenderTargetBitmap(pageWidth,pageHeight,96,96,PixelFormats.Pbgra32);page.Render(visual);var jpg=Encode(page,false);pages.Add(new(jpg,pageWidth,pageHeight));
    }
    using var pdf=new MemoryStream();RasterPdf.Write(pdf,pages);entry("Rehearsal book.pdf",pdf.ToArray());
    entry("Cue list.csv",new byte[]{239,187,191}.Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray());
    entry("READ ME.txt",Encoding.UTF8.GetBytes($"Exported {cues.Count} occurrences in their actual requested order.\r\nPDF is raster artwork; CSV contains complete static lyric text{(notes?" and operator notes":" (operator notes excluded)")}. Images, when selected, are 960x540 static slide previews. {flags} cues have moving media, animation or actions; these are not executed or captured. A missing or live-only visual may be blank. Review before the service. No program output was changed.\r\n"));
   }
   File.Move(pending,path,true);
  }finally{if(File.Exists(pending))File.Delete(pending);}
 }
}
