using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public static class PptxGroupTests{
 static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main",A="http://schemas.openxmlformats.org/drawingml/2006/main";
 static XElement X(XName name,params object[] values)=>new(name,values);
 static XAttribute At(string name,object val)=>new(name,val);
 static long Emu(double px)=>(long)Math.Round(px*6350);
 static XElement Group(double x,double y,double w,double h,double cx,double cy,double cw,double ch,double rot=0,bool flip=false)=>X(P+"grpSp",X(P+"nvGrpSpPr",X(P+"cNvPr",At("id",90),At("name","Group")),X(P+"cNvGrpSpPr"),X(P+"nvPr")),X(P+"grpSpPr",X(A+"xfrm",At("rot",(int)(rot*60000)),At("flipH",flip?"1":"0"),X(A+"off",At("x",Emu(x)),At("y",Emu(y))),X(A+"ext",At("cx",Emu(w)),At("cy",Emu(h))),X(A+"chOff",At("x",Emu(cx)),At("y",Emu(cy))),X(A+"chExt",At("cx",Emu(cw)),At("cy",Emu(ch))))));
 public static void Run(Action<bool,string> need){
  var folder=Path.Combine(VerificationFiles.Folder,"Groups-proof-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  var source=Path.Combine(folder,"source.pptx");
  var image=Path.Combine(VerificationFiles.Folder,"image-framing-proof.png");
  var items=new Element[]{
   new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,1920,1080,"#222222"),
   new(Guid.NewGuid(),ShapeType.Rectangle,"",120,130,100,50,"#FF0000"),
   new(Guid.NewGuid(),ShapeType.Rectangle,"",10,10,50,20,"#00FF00"),
   new(Guid.NewGuid(),ShapeType.Text,"Group text",100,200,160,70,"#FFFFFF",28,Decoration:new Decoration(AutoFit:false)),
   new(Guid.NewGuid(),ShapeType.Image,image,160,210,80,40,ScaleMode:"Stretch",Crop:new ImageCrop(10000,0,0,0))
  };
  var original=Workspace.Demo().Library[0];var cue=original.Cues[0] with{Visual=new Scene("Grouped art",items,"#000000")};var p=original with{Cues=[cue],Groups=[original.Groups[0] with{CueIds=[cue.Id]}],Arrangements=[]};PptxExport.Write(p,source);
  string mutate(string name,bool flip=false,bool shear=false,bool invalid=false,bool deep=false){
   var dest=Path.Combine(folder,name+".pptx");using var input=ZipFile.OpenRead(source);using var output=ZipFile.Open(dest,ZipArchiveMode.Create);
   foreach(var entry in input.Entries){using var fr=entry.Open();using var to=output.CreateEntry(entry.FullName).Open();if(entry.FullName!="ppt/slides/slide1.xml"){fr.CopyTo(to);continue;}
    var xml=XDocument.Load(fr);var tree=xml.Descendants(P+"spTree").Single();var shapes=tree.Elements().Where(e=>e.Name==P+"sp"||e.Name==P+"pic").ToArray();
    foreach(var s in shapes.Skip(1))s.Remove();
    var outer=Group(300,200,800,shear?300:600,100,100,invalid?0:400,300,flip:flip);var inner=Group(200,150,200,100,0,0,200,100,90);
    inner.Add(shapes[2]);outer.Add(shapes[1],inner,shapes[3],shapes[4]);tree.Add(outer);
    if(deep){var node=inner;for(int i=0;i<17;i++){var next=Group(0,0,100,100,0,0,100,100);node.Add(next);node=next;}}
    xml.Save(to);
   }return dest;
  }
  ImportResult read(string f)=>PptxImport.Read(f,Path.Combine(folder,"assets"));
  bool close(double a,double b)=>Math.Abs(a-b)<.01;
  var result=read(mutate("nested"));var scene=result.Presentation.Cues[0].Visual;var e=scene.Elements;
  need(e.Length==5&&e[0].ObjectGroup==null&&e.Skip(1).All(x=>x.ObjectGroup.HasValue)&&e.Skip(1).Select(x=>x.ObjectGroup).Distinct().Count()==1,"nested group source paint order and outer editable membership");
  need(e[1].Color=="#FF0000"&&close(e[1].X,340)&&close(e[1].Y,260)&&close(e[1].W,200)&&close(e[1].H,100),"group child-offset and scale applied to direct object");
  need(e[2].Color=="#00FF00"&&close(e[2].X,710)&&close(e[2].Y,250)&&close(e[2].W,100)&&close(e[2].H,40)&&close(e[2].Rotation,90),"nested 90 degree rotation plus outer scale applied to object center");
  need(e[3].Value=="Group text"&&close(e[3].Size,56)&&close(e[3].W,320)&&close(e[3].H,140),"group typography and bounds scale");
  need(e[4].Crop==items[4].Crop&&File.ReadAllBytes(e[4].Value).SequenceEqual(File.ReadAllBytes(image)),"group image original bytes and crop preserved");
  var reflected=read(mutate("reflected",flip:true));var pic=reflected.Presentation.Cues[0].Visual.Elements.Last();
  need(pic.Type==ShapeType.Image&&pic.FlipVertical&&close(Math.Abs(pic.Rotation),180)&&reflected.Warnings.Any(w=>w.Contains("Reflected non-image")),"group reflection represented for pictures with explicit text/shape limitation");
  // Compare actual rendered pixels to independently hand-calculated flat geometry.
  var expected=scene with{Elements=[e[0],items[1] with{X=340,Y=260,W=200,H=100},items[2] with{X=710,Y=250,W=100,H=40,Rotation=90},items[3] with{X=300,Y=400,W=320,H=140,Size=56},items[4] with{X=420,Y=420,W=160,H=80,ScaleMode="Fill"}]};
  byte[] Render(Scene s,bool save=false){var surf=new Surface();surf.Measure(new Size(640,360));surf.Arrange(new Rect(0,0,640,360));surf.Preview(s);surf.UpdateLayout();var bmp=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);bmp.Render(surf);var data=new byte[640*360*4];bmp.CopyPixels(data,640*4,0);if(save){var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using var f=File.Create(Path.Combine(VerificationFiles.Folder,"pptx-group-proof.png"));png.Save(f);}return data;}
  need(Render(scene,true).SequenceEqual(Render(expected)),"actual nested editable group WPF pixels match independently built flat scene");
  var regroup=Path.Combine(folder,"regrouped.pptx");var exported=PptxExport.Write(result.Presentation,regroup);var back=read(regroup).Presentation.Cues[0].Visual;
  need(back.Elements.Skip(1).All(x=>x.ObjectGroup.HasValue)&&back.Elements.Skip(1).Select(x=>x.ObjectGroup).Distinct().Count()==1&&Render(back).SequenceEqual(Render(scene))&&!exported.Any(w=>w.Contains("group flattened")),"contiguous editable group exported and reimported with identical paint pixels");
  var interleaved=e.Select((x,i)=>x with{ObjectGroup=i is 1 or 3?e[1].ObjectGroup:null}).ToArray();
  var mixed=result.Presentation with{Cues=[result.Presentation.Cues[0] with{Visual=scene with{Elements=interleaved}}]};var split=Path.Combine(folder,"interleaved.pptx");var omitted=PptxExport.Write(mixed,split);var flat=read(split).Presentation.Cues[0].Visual;
  need(flat.Elements.All(x=>x.ObjectGroup==null)&&omitted.Any(w=>w.Contains("Interleaved"))&&Render(flat).SequenceEqual(Render(scene)),"interleaved group flattened without reordering overlapping artwork");
  var anisotropic=read(mutate("nonuniform",shear:true));need(anisotropic.Warnings.Any(w=>w.Contains("Nonuniform group text scaling")),"nonuniform group typography explicitly warns");
  var skipped=read(mutate("invalid",invalid:true));need(skipped.Presentation.Cues[0].Visual.Elements.Length==1&&skipped.Warnings.Any(w=>w.Contains("group transform omitted")),"zero child extent omits invalid group safely");
  bool rejected=false;try{read(mutate("deep",deep:true));}catch(InvalidDataException){rejected=true;}need(rejected,"excessive nested group depth rejected");
 }
}
