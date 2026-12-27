using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public static class PptxThemeTests{
 static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main",A="http://schemas.openxmlformats.org/drawingml/2006/main",R="http://schemas.openxmlformats.org/package/2006/relationships";
 public static void Run(Action<bool,string> need){
  var root=Path.Combine(VerificationFiles.Folder,"Theme-proof-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  var p=Workspace.Demo().Library[0];var sample=p.Cues[0];
  var first=new Element(Guid.NewGuid(),ShapeType.Text,"Inherited title",240,180,1440,300,"#FFFFFF",88,"Center",Font:"Arial",Decoration:new Decoration(Vertical:"Center",AutoFit:false));
  var second=first with{Id=Guid.NewGuid(),Value="Explicit title",X=100,Y=600,W=770,H=180,Color="#EEDD44",Size=64,Font="Segoe UI",Align="Left"};
  p=p with{Cues=[sample with{Visual=new Scene("Theme fixture",[first,second],"#000000")}],Groups=[p.Groups[0] with{CueIds=[sample.Id]}],Arrangements=[]};
  var source=Path.Combine(root,"source.pptx");PptxExport.Write(p,source);
  string deck(string label,bool external=false,bool ambiguous=false,bool missing=false,bool invalid=false){
   var file=Path.Combine(root,label+".pptx");
   using var input=ZipFile.OpenRead(source);using var output=ZipFile.Open(file,ZipArchiveMode.Create);
   foreach(var entry in input.Entries){
    using var fr=entry.Open();using var to=output.CreateEntry(entry.FullName).Open();
    var name=entry.FullName;
    if(name=="ppt/slides/slide1.xml"){
     var x=XDocument.Load(fr);var c=x.Root!.Element(P+"cSld")!;
     c.Element(P+"bg")?.Remove();var shapes=c.Descendants(P+"sp").ToArray();
     foreach(var s in shapes)s.Element(P+"nvSpPr")!.Element(P+"nvPr")!.Add(new XElement(P+"ph",new XAttribute("type","title"),new XAttribute("idx","3")));
     shapes[0].Element(P+"spPr")!.RemoveNodes();
     var body=shapes[0].Element(P+"txBody")!;body.Element(A+"bodyPr")!.RemoveAttributes();body.Element(A+"bodyPr")!.RemoveNodes();
     foreach(var pp in body.Descendants(A+"pPr").ToArray())pp.Remove();
     foreach(var rp in body.Descendants(A+"rPr").ToArray())rp.Remove();
     x.Root!.Element(P+"clrMapOvr")?.Remove();
     x.Root!.Add(new XElement(P+"clrMapOvr",new XElement(A+"overrideClrMapping",new XAttribute("accent1","accent2"))));
     x.Save(to);
    }else if(name=="ppt/slideLayouts/slideLayout1.xml"){
     var x=XDocument.Load(fr);var tree=x.Root!.Element(P+"cSld")!.Element(P+"spTree")!;
     var shape=XElement.Parse($@"<p:sp xmlns:p='{P}' xmlns:a='{A}'><p:nvSpPr><p:cNvPr id='2' name='Title placeholder'/><p:cNvSpPr/><p:nvPr><p:ph type='title' idx='3'/></p:nvPr></p:nvSpPr><p:spPr><a:xfrm><a:off x='1524000' y='1143000'/><a:ext cx='9144000' cy='1905000'/></a:xfrm><a:noFill/></p:spPr><p:txBody><a:bodyPr anchor='ctr' lIns='0' rIns='0' tIns='0' bIns='0'><a:noAutofit/></a:bodyPr><a:lstStyle/><a:p><a:r><a:t>TEMPLATE PROMPT MUST NEVER APPEAR</a:t></a:r></a:p></p:txBody></p:sp>");
     tree.Add(shape);if(ambiguous)tree.Add(new XElement(shape));x.Save(to);
    }else if(name=="ppt/slideMasters/slideMaster1.xml"){
     if(invalid){using var w=new StreamWriter(to);w.Write("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///C:/fake.txt'>]><a>&x;</a>");continue;}
     var x=XDocument.Load(fr);var cs=x.Root!.Element(P+"cSld")!;
     cs.Element(P+"bg")?.Remove();cs.AddFirst(new XElement(P+"bg",new XElement(P+"bgPr",new XElement(A+"solidFill",new XElement(A+"schemeClr",new XAttribute("val","bg1"))))));
     x.Root!.Element(P+"txStyles")?.Remove();
     x.Root!.Add(XElement.Parse($@"<p:txStyles xmlns:p='{P}' xmlns:a='{A}'><p:titleStyle><a:lvl1pPr algn='ctr'><a:defRPr sz='4400' b='1'><a:solidFill><a:schemeClr val='accent1'><a:lumMod val='50000'/></a:schemeClr></a:solidFill><a:latin typeface='+mj-lt'/></a:defRPr></a:lvl1pPr></p:titleStyle></p:txStyles>"));
     x.Save(to);
    }else if(name=="ppt/theme/theme1.xml"){
     var x=XDocument.Load(fr);var theme=x.Root!.Element(A+"themeElements")!;var colors=theme.Element(A+"clrScheme")!;
     void set(string n,string rgb){var c=colors.Element(A+n)!;c.RemoveNodes();c.Add(new XElement(A+"srgbClr",new XAttribute("val",rgb)));}
     set("lt1","18304A");set("accent1","FF5500");set("accent2","00CC88");
     theme.Element(A+"fontScheme")!.Element(A+"majorFont")!.Element(A+"latin")!.SetAttributeValue("typeface","Arial");
     x.Save(to);
    }else if(name=="ppt/slides/_rels/slide1.xml.rels"&&(external||missing)){
     var x=XDocument.Load(fr);var link=x.Root!.Elements(R+"Relationship").Single(e=>((string)e.Attribute("Type")!).EndsWith("/slideLayout"));
     link.SetAttributeValue("Target",external?"https://example.invalid/external.xml":"../slideLayouts/missing.xml");if(external)link.SetAttributeValue("TargetMode","External");x.Save(to);
    }else fr.CopyTo(to);
   }
   return file;
  }
  ImportResult read(string file)=>PptxImport.Read(file,Path.Combine(root,"assets"));
  var result=read(deck("inherited"));var scene=result.Presentation.Cues[0].Visual;
  var inherited=scene.Elements.Single(e=>e.Value=="Inherited title");var direct=scene.Elements.Single(e=>e.Value=="Explicit title");
  bool close(double a,double b)=>Math.Abs(a-b)<.01;
  need(close(inherited.X,240)&&close(inherited.Y,180)&&close(inherited.W,1440)&&close(inherited.H,300),"layout placeholder geometry and inherited text insets");
  need(inherited.Color=="#006644"&&inherited.Font=="Arial"&&inherited.Bold&&close(inherited.Size,88)&&inherited.Align=="Center"&&inherited.Decoration?.Vertical=="Center"&&inherited.Decoration.AutoFit==false,"master text style and slide theme remapping/luminance");
  need(scene.Background=="#18304A"&&scene.Elements.Length==2&&scene.Elements.All(e=>!e.Value.Contains("TEMPLATE PROMPT")),"inherited master background without prompt artwork");
  need(direct.Color=="#EEDD44"&&direct.Font=="Segoe UI"&&!direct.Bold&&close(direct.Size,64)&&close(direct.X,100)&&direct.Align=="Left","explicit local geometry and style override inheritance");
  var surface=new Surface();surface.Measure(new Size(640,360));surface.Arrange(new Rect(0,0,640,360));surface.Preview(scene);surface.UpdateLayout();var bmp=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);bmp.Render(surface);var pixels=new byte[640*360*4];bmp.CopyPixels(pixels,640*4,0);
  bool contains(byte b,byte g,byte r)=>Enumerable.Range(0,pixels.Length/4).Any(i=>Math.Abs(pixels[i*4]-b)<4&&Math.Abs(pixels[i*4+1]-g)<4&&Math.Abs(pixels[i*4+2]-r)<4);
  need(pixels[0]==0x4A&&pixels[1]==0x30&&pixels[2]==0x18&&contains(0x44,0x66,0)&&contains(0x44,0xDD,0xEE),"actual rendered inherited background and text colors");
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(Path.Combine(VerificationFiles.Folder,"pptx-theme-proof.png")))encoder.Save(f);
  foreach(var variant in new[]{deck("external",external:true),deck("missing",missing:true),deck("ambiguous",ambiguous:true)}){
   var skipped=read(variant);need(skipped.Presentation.Cues[0].Visual.Elements.All(e=>e.Value!="Inherited title")&&skipped.Presentation.Cues[0].Visual.Elements.Any(e=>e.Value=="Explicit title")&&skipped.Warnings.Any(w=>w.Contains("placeholder",StringComparison.OrdinalIgnoreCase)||w.Contains("slideLayout")),"unresolved placeholder safe omission "+Path.GetFileName(variant));
  }
  bool rejected=false;try{read(deck("DTD",invalid:true));}catch(System.Xml.XmlException){rejected=true;}need(rejected,"template DTD rejected");
 }
}
