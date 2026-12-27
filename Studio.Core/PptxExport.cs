using System.IO.Compression;
using System.Xml.Linq;
using System.Globalization;
namespace Studio.Core;
public static class PptxExport{
 static XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main",A="http://schemas.openxmlformats.org/drawingml/2006/main",R="http://schemas.openxmlformats.org/officeDocument/2006/relationships",Rel="http://schemas.openxmlformats.org/package/2006/relationships",CT="http://schemas.openxmlformats.org/package/2006/content-types";
 const string RelBase="http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
 const string ContentBase="application/vnd.openxmlformats-officedocument.presentationml.";
 static XElement X(XName n,params object[] values)=>new(n,values);
 static XAttribute At(string n,object value)=>new(n,value);
 static long Emu(double px)=>(long)Math.Round(px*6350);
 static XElement RelItem(string id,string type,string target)=>X(Rel+"Relationship",At("Id",id),At("Type",RelBase+type),At("Target",target));
 static XElement Override(string part,string type)=>X(CT+"Override",At("PartName","/"+part),At("ContentType",ContentBase+type+".xml"));
 static XElement Group()=>X(P+"nvGrpSpPr",X(P+"cNvPr",At("id",1),At("name","")),X(P+"cNvGrpSpPr"),X(P+"nvPr"));
 static XElement GroupTransform()=>X(P+"grpSpPr",X(A+"xfrm",X(A+"off",At("x",0),At("y",0)),X(A+"ext",At("cx",0),At("cy",0)),X(A+"chOff",At("x",0),At("y",0)),X(A+"chExt",At("cx",0),At("cy",0))));
 static XElement EmptyTree()=>X(P+"spTree",Group(),GroupTransform());
 static XElement Fill(string color){var h=color.TrimStart('#');if(h.Length is not (6 or 8)||!h.All(Uri.IsHexDigit))h="FFFFFF";if(h.Length==8&&h[..2]=="00")return X(A+"noFill");var c=X(A+"srgbClr",At("val",h[^6..]));if(h.Length==8)c.Add(X(A+"alpha",At("val",int.Parse(h[..2],NumberStyles.HexNumber)*100000/255)));return X(A+"solidFill",c);}
 static XElement Transform(Element e)=>X(A+"xfrm",At("rot",(int)Math.Round(e.Rotation*60000)),e.FlipHorizontal?At("flipH",1):null!,e.FlipVertical?At("flipV",1):null!,X(A+"off",At("x",Emu(e.X)),At("y",Emu(e.Y))),X(A+"ext",At("cx",Emu(e.W)),At("cy",Emu(e.H))));
 static XElement Geometry()=>X(A+"prstGeom",At("prst","rect"),X(A+"avLst"));
 static XElement TextBody(Element e){
  var d=e.Decoration??new Decoration();
  var body=X(A+"bodyPr",At("wrap","square"),At("anchor",d.Vertical=="Top"?"t":d.Vertical=="Bottom"?"b":"ctr"),At("lIns",0),At("rIns",0),At("tIns",0),At("bIns",0),d.AutoFit?X(A+"normAutofit"):X(A+"noAutofit"));
  var text=X(P+"txBody",body,X(A+"lstStyle"));
  int index=0;
  foreach(var line in e.Value.Split('\n')){
   var paragraph=X(A+"pPr",At("algn",e.Align=="Left"?"l":e.Align=="Right"?"r":"ctr"));
   if(d.LineSpacing>0)paragraph.Add(X(A+"lnSpc",X(A+"spcPct",At("val",(int)Math.Round(d.LineSpacing*100000)))));
   var p=X(A+"p",paragraph);
   XElement run(string words,TextRunStyle? style){
    bool bold=style?.Bold??e.Bold,italic=style?.Italic??e.Italic,underline=style?.Underline??d.Underline,strike=style?.Strike??d.Strike;
    double fontSize=style?.Size??e.Size;
    var formatting=X(A+"rPr",At("lang","en-US"),At("sz",(int)Math.Clamp(Math.Round(fontSize*50),100,400000)),At("b",bold?1:0),At("i",italic?1:0),At("u",underline?"sng":"none"),At("strike",strike?"sngStrike":"noStrike"),PptxStyle.Outline(d,e.Opacity),PptxStyle.Fill(style?.Color??e.Color,style?.Color==null?e.GradientEnd:null,e.Opacity),PptxStyle.Effects(d,e.Opacity),X(A+"latin",At("typeface",style?.Font??e.Font)));
    return X(A+"r",formatting,X(A+"t",new XAttribute(XNamespace.Xml+"space","preserve"),words.Replace("\r","")));
   }
   if(line.Length==0)p.Add(run("",null));
   else foreach(var segment in RichText.Segments(e.Value,e.TextStyles,index,line.Length))p.Add(run(segment.Text,segment.Style));
   p.Add(X(A+"endParaRPr",At("lang","en-US")));text.Add(p);index+=line.Length+1;
  }
  return text;
 }
 static XElement Shape(Element e,int id){
  var d=e.Decoration??new Decoration();
  var sp=X(P+"spPr",Transform(e),PptxStyle.Geometry(e),GraphicShapes.IsGraphic(e.Type)?PptxStyle.Fill(e.Color,e.GradientEnd,e.Opacity):X(A+"noFill"),GraphicShapes.IsGraphic(e.Type)?PptxStyle.Outline(d,e.Opacity):X(A+"ln",X(A+"noFill")),GraphicShapes.IsGraphic(e.Type)?PptxStyle.Effects(d,e.Opacity):X(A+"effectLst"));
  var s=X(P+"sp",X(P+"nvSpPr",X(P+"cNvPr",At("id",id),At("name","Object "+id)),X(P+"cNvSpPr",At("txBox",e.Type==ShapeType.Text?1:0)),X(P+"nvPr")),sp);
  if(e.Type==ShapeType.Text)s.Add(TextBody(e));return s;
 }
 static XElement Picture(Element e,int id,string rel,int cropX,int cropY){
  var blip=X(A+"blip",new XAttribute(R+"embed",rel));if(e.Opacity<1)blip.Add(X(A+"alphaModFix",At("amt",(int)Math.Round(e.Opacity*100000))));
  return X(P+"pic",X(P+"nvPicPr",X(P+"cNvPr",At("id",id),At("name","Picture "+id)),X(P+"cNvPicPr"),X(P+"nvPr")),X(P+"blipFill",blip,e.Crop is ImageCrop custom?X(A+"srcRect",At("l",custom.Left),At("r",custom.Right),At("t",custom.Top),At("b",custom.Bottom)):cropX>0||cropY>0?X(A+"srcRect",At("l",cropX),At("r",cropX),At("t",cropY),At("b",cropY)):null!,X(A+"stretch",X(A+"fillRect"))),X(P+"spPr",Transform(e),Geometry()));
 }
 // Speaker notes are kept in notes parts, not on the audience slide.
 static XElement NoteBody(string words,bool master){
  var element=new Element(Guid.NewGuid(),ShapeType.Text,words,60,780,960,600,"#000000",28,"Left",Decoration:new Decoration(Vertical:"Top",AutoFit:false));
  return X(P+"sp",X(P+"nvSpPr",X(P+"cNvPr",At("id",2),At("name","Speaker notes")),X(P+"cNvSpPr",At("txBox",1)),X(P+"nvPr",X(P+"ph",At("type","body"),At("idx",1)))),master?X(P+"spPr",Transform(element),Geometry(),X(A+"noFill"),X(A+"ln",X(A+"noFill"))):X(P+"spPr"),TextBody(element));
 }
 public static string[] Write(Presentation p,string path)=>Write(p,new ReviewedExport(path,mustBeNew:true));
 public static string[] Write(Presentation p,ReviewedExport destination,CancellationToken stop=default){
  string[] warnings=[];
  destination.Write(output=>warnings=WriteSlides(p,output,stop),stop);
  return warnings;
 }
 static string[] WriteSlides(Presentation p,Stream file,CancellationToken stop){
  if(p.Cues.Length==0||p.Cues.Length>500)throw new InvalidDataException("Choose a presentation with 1–500 slides");
  var warnings=new HashSet<string>{"Timing, actions, media playback, chord metadata, transitions and custom stage layouts are omitted."};
  using var z=new ZipArchive(file,ZipArchiveMode.Create,true);
  void xml(string name,XElement root){using var s=z.CreateEntry(name).Open();new XDocument(new XDeclaration("1.0","UTF-8","yes"),root).Save(s);}
  var types=X(CT+"Types",X(CT+"Default",At("Extension","rels"),At("ContentType","application/vnd.openxmlformats-package.relationships+xml")),X(CT+"Default",At("Extension","xml"),At("ContentType","application/xml")),Override("ppt/presentation.xml","presentation.main+xml".Replace("+xml","")),Override("ppt/slideMasters/slideMaster1.xml","slideMaster"),Override("ppt/slideLayouts/slideLayout1.xml","slideLayout"));
  // Explicit OOXML content types.
  foreach(var x in types.Elements(CT+"Override"))x.SetAttributeValue("ContentType",((string)x.Attribute("ContentType")!).Replace(".xml","+xml"));
  var themeOverride=X(CT+"Override",At("PartName","/ppt/theme/theme1.xml"),At("ContentType","application/vnd.openxmlformats-officedocument.theme+xml"));types.Add(themeOverride);
  foreach(var (ext,mime) in new[]{("png","image/png"),("jpg","image/jpeg"),("jpeg","image/jpeg"),("bmp","image/bmp")})types.Add(X(CT+"Default",At("Extension",ext),At("ContentType",mime)));
  xml("_rels/.rels",X(Rel+"Relationships",RelItem("rId1","officeDocument","ppt/presentation.xml")));
    var presLinks=X(Rel+"Relationships",RelItem("rIdMaster","slideMaster","slideMasters/slideMaster1.xml"));
  bool hasNotes=p.Cues.Any(c=>!string.IsNullOrWhiteSpace(c.Notes));
  if(hasNotes){presLinks.Add(RelItem("rIdNotesMaster","notesMaster","notesMasters/notesMaster1.xml"));types.Add(X(CT+"Override",At("PartName","/ppt/notesMasters/notesMaster1.xml"),At("ContentType",ContentBase+"notesMaster+xml")));}
  var slideIds=X(P+"sldIdLst");
  long imageBytes=0;
  for(int i=0;i<p.Cues.Length;i++){
   stop.ThrowIfCancellationRequested();
   var scene=p.Cues[i].Visual;Workspace.ValidateScene(scene);int index=i+1;var slidePath=$"ppt/slides/slide{index}.xml";types.Add(X(CT+"Override",At("PartName","/"+slidePath),At("ContentType",ContentBase+"slide+xml")));
   presLinks.Add(RelItem("rId"+index,"slide",$"slides/slide{index}.xml"));slideIds.Add(X(P+"sldId",At("id",256+i),new XAttribute(R+"id","rId"+index)));
   var tree=EmptyTree();var links=X(Rel+"Relationships",RelItem("rIdLayout","slideLayout","../slideLayouts/slideLayout1.xml"));int id=2;
   var emitted=new Dictionary<Guid,XElement>();
   void add(Element e,XElement node){tree.Add(node);emitted.Add(e.Id,node);}
   foreach(var e in scene.Elements){
    if(e.Hidden||e.Opacity<=0||e.Binding!="None"){warnings.Add("Hidden objects and live text fields are omitted.");continue;}
    if(e.Locked)warnings.Add("Editor locks are not represented in PPTX export.");
    if(e.Type==ShapeType.Text||GraphicShapes.IsGraphic(e.Type))add(e,Shape(e,id));
    else if(e.Type==ShapeType.Image&&File.Exists(e.Value)){
     var ext=Path.GetExtension(e.Value).TrimStart('.').ToLowerInvariant();var len=new FileInfo(e.Value).Length;if(len>30_000_000||imageBytes+len>300_000_000){warnings.Add("An oversized image was omitted.");continue;}imageBytes+=len;
     var media=$"slide{index}-image{id}.{ext}";using(var dst=z.CreateEntry("ppt/media/"+media).Open())using(var src=File.OpenRead(e.Value))src.CopyTo(dst);var rel="rIdImage"+id;links.Add(RelItem(rel,"image","../media/"+media));var dims=RasterDimensions.Read(e.Value);if(dims==null&&e.ScaleMode!="Stretch")warnings.Add("Unknown raster dimensions; image exported as stretched frame.");var fit=dims.HasValue?RasterDimensions.Place(e,dims.Value):(e,0,0);add(e,Picture(fit.Item1,id,rel,fit.Item2,fit.Item3));
    }else warnings.Add(e.Type==ShapeType.Path?"Freehand and pen drawings are left out of PowerPoint files.":e.Type==ShapeType.Web?"Live web pages are left out of PowerPoint files.":"A missing image or video object was omitted.");
    id++;
   }
   int groups=0;
   foreach(var group in scene.Elements.Select((e,n)=>(e,n)).Where(x=>x.e.ObjectGroup.HasValue).GroupBy(x=>x.e.ObjectGroup!.Value)){
    var members=group.ToArray();
    // Grouping an interleaved set changes paint order in OOXML. Preserve original visual order instead.
    if(members[^1].n-members[0].n+1!=members.Length||members.Any(x=>!emitted.ContainsKey(x.e.Id))||scene.Elements.Length+groups>=400){warnings.Add("Interleaved, incomplete or excessive object group flattened to preserve paint order.");continue;}
    var nodes=members.Select(x=>emitted[x.e.Id]).ToArray();
    var bounds=members.Select(x=>ObjectPlacement.RenderBounds(x.e)).ToArray();
    long left=Emu(bounds.Min(b=>b.Left)),top=Emu(bounds.Min(b=>b.Top)),cw=Math.Max(1,Emu(bounds.Max(b=>b.Right))-left),ch=Math.Max(1,Emu(bounds.Max(b=>b.Bottom))-top);
    var wrapper=X(P+"grpSp",X(P+"nvGrpSpPr",X(P+"cNvPr",At("id",id++),At("name","Object group")),X(P+"cNvGrpSpPr"),X(P+"nvPr")),X(P+"grpSpPr",X(A+"xfrm",X(A+"off",At("x",left),At("y",top)),X(A+"ext",At("cx",cw),At("cy",ch)),X(A+"chOff",At("x",left),At("y",top)),X(A+"chExt",At("cx",cw),At("cy",ch)))));
    nodes[0].AddBeforeSelf(wrapper);foreach(var node in nodes){node.Remove();wrapper.Add(node);}groups++;
   }
   var bg=scene.BackgroundEffect?.EndColor!=null?PptxStyle.Fill(scene.Background,scene.BackgroundEffect.EndColor,angle:scene.BackgroundEffect.Angle):Fill(scene.Background);if(scene.BackgroundEffect is BackgroundEffect fx&&(fx.Animated||fx.Vignette>0))warnings.Add("Animated backgrounds and vignettes exported as static gradient/solid backgrounds.");if(bg.Name==A+"noFill")bg=Fill("#000000");xml(slidePath,X(P+"sld",X(P+"cSld",X(P+"bg",X(P+"bgPr",bg,X(A+"effectLst"))),tree),X(P+"clrMapOvr",X(A+"masterClrMapping"))));
      if(!string.IsNullOrWhiteSpace(p.Cues[i].Notes)){
    links.Add(RelItem("rIdNotes","notesSlide",$"../notesSlides/notesSlide{index}.xml"));
    var notePath=$"ppt/notesSlides/notesSlide{index}.xml";types.Add(X(CT+"Override",At("PartName","/"+notePath),At("ContentType",ContentBase+"notesSlide+xml")));
    var noteTree=EmptyTree();noteTree.Add(NoteBody(p.Cues[i].Notes,false));
    xml(notePath,X(P+"notes",X(P+"cSld",noteTree),X(P+"clrMapOvr",X(A+"masterClrMapping"))));
    xml($"ppt/notesSlides/_rels/notesSlide{index}.xml.rels",X(Rel+"Relationships",RelItem("rIdSlide","slide",$"../slides/slide{index}.xml"),RelItem("rIdMaster","notesMaster","../notesMasters/notesMaster1.xml")));
   }
   xml($"ppt/slides/_rels/slide{index}.xml.rels",links);
  }
  xml("ppt/presentation.xml",X(P+"presentation",X(P+"sldMasterIdLst",X(P+"sldMasterId",At("id",2147483648L),new XAttribute(R+"id","rIdMaster"))),hasNotes?X(P+"notesMasterIdLst",X(P+"notesMasterId",new XAttribute(R+"id","rIdNotesMaster"))):null!,slideIds,X(P+"sldSz",At("cx",12192000),At("cy",6858000),At("type","screen16x9")),X(P+"notesSz",At("cx",6858000),At("cy",9144000))));
  xml("ppt/_rels/presentation.xml.rels",presLinks);
  var map=X(P+"clrMap",At("bg1","lt1"),At("tx1","dk1"),At("bg2","lt2"),At("tx2","dk2"),At("accent1","accent1"),At("accent2","accent2"),At("accent3","accent3"),At("accent4","accent4"),At("accent5","accent5"),At("accent6","accent6"),At("hlink","hlink"),At("folHlink","folHlink"));
    if(hasNotes){
   var nt=EmptyTree();nt.Add(NoteBody("",true));
   xml("ppt/notesMasters/notesMaster1.xml",X(P+"notesMaster",X(P+"cSld",nt),new XElement(map),X(P+"notesStyle",X(A+"lvl1pPr",X(A+"defRPr",At("sz",1400))))));
   xml("ppt/notesMasters/_rels/notesMaster1.xml.rels",X(Rel+"Relationships",RelItem("rIdTheme","theme","../theme/theme1.xml")));
  }
  xml("ppt/slideMasters/slideMaster1.xml",X(P+"sldMaster",X(P+"cSld",EmptyTree()),map,X(P+"sldLayoutIdLst",X(P+"sldLayoutId",At("id",2147483649L),new XAttribute(R+"id","rIdLayout"))),X(P+"txStyles",X(P+"titleStyle"),X(P+"bodyStyle"),X(P+"otherStyle"))));
  xml("ppt/slideMasters/_rels/slideMaster1.xml.rels",X(Rel+"Relationships",RelItem("rIdLayout","slideLayout","../slideLayouts/slideLayout1.xml"),RelItem("rIdTheme","theme","../theme/theme1.xml")));
  xml("ppt/slideLayouts/slideLayout1.xml",X(P+"sldLayout",At("type","blank"),At("preserve",1),X(P+"cSld",At("name","Blank"),EmptyTree()),X(P+"clrMapOvr",X(A+"masterClrMapping"))));
  xml("ppt/slideLayouts/_rels/slideLayout1.xml.rels",X(Rel+"Relationships",RelItem("rIdMaster","slideMaster","../slideMasters/slideMaster1.xml")));
  var scheme=X(A+"clrScheme",At("name","Studio"));foreach(var (name,hex) in new[]{("dk1","000000"),("lt1","FFFFFF"),("dk2","142033"),("lt2","E2E8F0"),("accent1","4272A5"),("accent2","D19B43"),("accent3","25A297"),("accent4","A8508E"),("accent5","3972BD"),("accent6","8FACC9"),("hlink","2683C6"),("folHlink","954F72")})scheme.Add(X(A+name,X(A+"srgbClr",At("val",hex))));
  XElement Font(string name)=>X(A+name,X(A+"latin",At("typeface","Segoe UI")),X(A+"ea",At("typeface","")),X(A+"cs",At("typeface","")));
  XElement ThemeFill()=>X(A+"solidFill",X(A+"schemeClr",At("val","phClr")));
  xml("ppt/theme/theme1.xml",X(A+"theme",At("name","Presenter Studio"),X(A+"themeElements",scheme,X(A+"fontScheme",At("name","Studio"),Font("majorFont"),Font("minorFont")),X(A+"fmtScheme",At("name","Studio"),X(A+"fillStyleLst",ThemeFill(),ThemeFill(),ThemeFill()),X(A+"lnStyleLst",Enumerable.Range(1,3).Select(n=>X(A+"ln",At("w",n*12700),ThemeFill(),X(A+"prstDash",At("val","solid"))))),X(A+"effectStyleLst",Enumerable.Range(1,3).Select(n=>X(A+"effectStyle",X(A+"effectLst")))),X(A+"bgFillStyleLst",ThemeFill(),ThemeFill(),ThemeFill())))));
  xml("[Content_Types].xml",types);return warnings.ToArray();
 }
}
