using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public static class ImageFramingTests{
 public static void Run(Action<bool,string> need){
  var path=Path.Combine(VerificationFiles.Folder,"image-framing-proof.png");const int width=400,height=200;
  var pixels=new byte[width*height*4];for(int y=0;y<height;y++)for(int x=0;x<width;x++){
   var shade=y<height/2?(x<width/2?Colors.Red:Colors.Lime):(x<width/2?Colors.Blue:Colors.Yellow);int offset=(y*width+x)*4;pixels[offset]=shade.B;pixels[offset+1]=shade.G;pixels[offset+2]=shade.R;pixels[offset+3]=255;
  }
  var src=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(src));using(var file=File.Create(path))encoder.Save(file);
  var crop=new ImageCrop(25000,0,0,25000);var frame=crop.SourceFrame(0,0,1920,1080);need(crop.Valid&&Math.Abs(frame.X+640)<.001&&Math.Abs(frame.W-2560)<.001&&Math.Abs(frame.H-1440)<.001,"asymmetric crop maps source-relative frame");
  var elt=new Element(Guid.NewGuid(),ShapeType.Image,path,0,0,1920,1080,ScaleMode:"Fill",Crop:crop);var scene=new Scene("Framing",[elt],"#000000");
  bool invalid=false;try{Workspace.ValidateScene(scene with{Elements=[elt with{Crop=new(100001,0,0,0)}]});}catch(InvalidDataException){invalid=true;}
  need(invalid&&!new ImageCrop(60000,0,40000,0).Valid&&!new ImageCrop(-1).Valid,"pathological crop rejected");
  byte[] Render(Scene s){var surface=new Surface();surface.Measure(new Size(320,180));surface.Arrange(new Rect(0,0,320,180));surface.Preview(s);surface.UpdateLayout();var bm=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);bm.Render(surface);var data=new byte[320*180*4];bm.CopyPixels(data,320*4,0);return data;}
  bool color(byte[] data,int x,int y,Color c){int i=(y*320+x)*4;return Math.Abs(data[i]-c.B)<15&&Math.Abs(data[i+1]-c.G)<15&&Math.Abs(data[i+2]-c.R)<15;}
  var original=Render(scene);need(color(original,32,36,Colors.Red)&&color(original,256,36,Colors.Lime)&&color(original,32,162,Colors.Blue)&&color(original,256,162,Colors.Yellow),"actual asymmetric crop WPF pixels");
  var flipped=scene with{Elements=[elt with{FlipHorizontal=true,FlipVertical=true}]};var reverse=Render(flipped);need(color(reverse,32,36,Colors.Yellow)&&color(reverse,256,36,Colors.Blue)&&color(reverse,32,162,Colors.Lime)&&color(reverse,256,162,Colors.Red),"actual two-axis flip after custom crop pixels");
  var rotated=scene with{Elements=[elt with{Rotation=180}]};var turn=Render(rotated);need(color(turn,32,36,Colors.Yellow)&&color(turn,256,162,Colors.Red),"crop rotates with image frame");
  var doc=Workspace.Demo();var p=doc.Library[0];var cue=p.Cues[0];var updated=p with{Cues=p.Cues.Select(c=>c.Id==cue.Id?c with{Visual=flipped}:c).ToArray()};
  var root=Path.Combine(VerificationFiles.Folder,"Crop-proof-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var fileName=Path.Combine(root,"asymmetric.pptx");PptxExport.Write(updated,fileName);
  var read=PptxImport.Read(fileName,Path.Combine(root,"assets"));var back=read.Presentation.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image);
  need(back.Crop==crop&&back.FlipHorizontal&&back.FlipVertical&&Math.Abs(back.W-1920)<.01&&Math.Abs(back.H-1080)<.01&&File.ReadAllBytes(back.Value).SequenceEqual(File.ReadAllBytes(path)),"editable PPTX asymmetric crop and flip source bytes roundtrip");
  need(Render(read.Presentation.Cues[0].Visual).SequenceEqual(reverse),"PPTX reopened crop rendered identically");
  string mutate(string label,string left){var dest=Path.Combine(root,label+".pptx");using var input=ZipFile.OpenRead(fileName);using var output=ZipFile.Open(dest,ZipArchiveMode.Create);foreach(var entry in input.Entries){using var from=entry.Open();using var to=output.CreateEntry(entry.FullName).Open();if(entry.FullName=="ppt/slides/slide1.xml"){var xml=XDocument.Load(from);XNamespace a="http://schemas.openxmlformats.org/drawingml/2006/main";xml.Descendants(a+"srcRect").Single().SetAttributeValue("l",left);xml.Save(to);}else from.CopyTo(to);}return dest;}
  var percent=PptxImport.Read(mutate("percent","25%"),Path.Combine(root,"assets"));need(percent.Presentation.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image).Crop==crop,"DrawingML percentage string crop supported");
  var invalidBack=PptxImport.Read(mutate("negative","-20000"),Path.Combine(root,"assets"));need(invalidBack.Presentation.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image).Crop==null&&invalidBack.Warnings.Any(w=>w.Contains("Negative or extremely narrow")),"negative crop fails to safe fill with warning");
  var workspace=doc with{Library=doc.Library.Select(x=>x.Id==p.Id?updated:x).ToArray()};var save=Path.Combine(root,"crop.presenter.json");workspace.Write(save);var saved=Workspace.Read(save).Library[0].Cues[0].Visual.Elements[0];need(saved.Crop==crop&&saved.FlipHorizontal&&saved.FlipVertical,"workspace crop and flips persist");
 }
}