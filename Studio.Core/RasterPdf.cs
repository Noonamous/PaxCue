using System.Text;
using System.Globalization;
namespace Studio.Core;
// Original minimal PDF 1.4 writer for a bounded set of full-page JPEG images.
public static class RasterPdf{
 public sealed record Page(byte[] Jpeg,int Width,int Height);
 public static void Write(Stream output,IReadOnlyList<Page> pages){
  if(!output.CanWrite||!output.CanSeek||output.Position!=0||pages.Count is <1 or >1000)throw new ArgumentException("Choose a new seekable PDF output and 1-1000 pages");
  var offsets=new List<long>{0};
  void text(string s)=>output.Write(Encoding.ASCII.GetBytes(s));
  void obj(int n){if(n!=offsets.Count)throw new InvalidOperationException("PDF object numbering");offsets.Add(output.Position);text(n+" 0 obj\n");}
  void end()=>text("\nendobj\n");
  text("%PDF-1.4\n");output.Write(new byte[]{37,226,227,207,211,10});
  obj(1);text("<< /Type /Catalog /Pages 2 0 R >>");end();
  obj(2);text("<< /Type /Pages /Count "+pages.Count+" /Kids ["+string.Join(" ",Enumerable.Range(0,pages.Count).Select(i=>(3+3*i)+" 0 R"))+"] >>");end();
  for(int i=0;i<pages.Count;i++){
   var page=pages[i];if(page.Width is <1 or >10000||page.Height is <1 or >10000||page.Jpeg.Length is <10 or >30_000_000||page.Jpeg[0]!=255||page.Jpeg[1]!=216)throw new InvalidDataException("Invalid JPEG page");
   int id=3+i*3;
   obj(id);text("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Image "+(id+1)+" 0 R >> >> /Contents "+(id+2)+" 0 R >>");end();
   obj(id+1);text("<< /Type /XObject /Subtype /Image /Width "+page.Width+" /Height "+page.Height+" /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+page.Jpeg.Length+" >>\nstream\n");output.Write(page.Jpeg);text("\nendstream");end();
   const string draw="q\n612 0 0 792 0 0 cm\n/Image Do\nQ\n";
   obj(id+2);text("<< /Length "+Encoding.ASCII.GetByteCount(draw)+" >>\nstream\n"+draw+"endstream");end();
  }
  long xref=output.Position;text("xref\n0 "+offsets.Count+"\n0000000000 65535 f \n");
  foreach(long offset in offsets.Skip(1))text(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
  text("trailer\n<< /Size "+offsets.Count+" /Root 1 0 R >>\nstartxref\n"+xref+"\n%%EOF\n");
 }
}
