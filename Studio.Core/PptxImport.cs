using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using System.Security.Cryptography;
namespace Studio.Core;
public static class PptxImport{
 static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main", A="http://schemas.openxmlformats.org/drawingml/2006/main", R="http://schemas.openxmlformats.org/officeDocument/2006/relationships", Rel="http://schemas.openxmlformats.org/package/2006/relationships";
 sealed class BoundedDeck:IDisposable{
  readonly ZipArchive archive;readonly Dictionary<string,ZipArchiveEntry> entries=new(StringComparer.Ordinal);long xmlBytes,cachedXmlBytes;readonly Dictionary<string,XDocument> xmlCache=new(StringComparer.Ordinal);
  internal BoundedDeck(string file){
   if(new FileInfo(file).Length>500_000_000)throw new IOException("PowerPoint file exceeds import limit");
   archive=ZipFile.OpenRead(file);
   try{
    if(archive.Entries.Count>20000)throw new InvalidDataException("PowerPoint package has too many entries");
    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
    foreach(var e in archive.Entries){
     var name=e.FullName;var seg=name.TrimEnd('/').Split('/');
     if(name.Length>1024||name.StartsWith('/')||name.Contains('\\')||name.Contains(':')||name.Any(char.IsControl)||seg.Any(s=>s is "" or "." or "..")||!names.Add(name.TrimEnd('/'))||((e.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("PowerPoint package has ambiguous or unsafe paths");
     if(e.Length<0||e.Length>2_000_000_000L-total)throw new InvalidDataException("PowerPoint package exceeds expanded size limit");total+=e.Length;
     if(name.EndsWith('/')){if(e.Length!=0)throw new InvalidDataException("Invalid directory entry");continue;}
     entries.Add(name,e);
    }
   }catch{archive.Dispose();throw;}
  }
  internal ZipArchiveEntry? GetEntry(string path)=>entries.GetValueOrDefault(path);
  internal byte[] Bytes(ZipArchiveEntry e,int max){
   if(e.Length<1||e.Length>max)throw new InvalidDataException("PowerPoint part size exceeds limit");
   var data=new byte[checked((int)e.Length)];using var input=e.Open();input.ReadExactly(data);if(input.ReadByte()!=-1)throw new InvalidDataException("PowerPoint part exceeds declared length");return data;
  }
  internal XDocument Xml(string path,bool cache=false){
   if(xmlCache.TryGetValue(path,out var cached))return cached;
   var e=GetEntry(path)??throw new InvalidDataException("Missing package part "+path);
   if(e.Length>10_000_000||e.Length>200_000_000-xmlBytes)throw new InvalidDataException("PowerPoint XML limit exceeded");xmlBytes+=e.Length;
   using var input=new MemoryStream(Bytes(e,10_000_000),false);using var reader=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=10_000_000});
   var result=XDocument.Load(reader);if(cache&&xmlCache.Count<128&&e.Length<=16_000_000-cachedXmlBytes){xmlCache.Add(path,result);cachedXmlBytes+=e.Length;}return result;
  }
  public void Dispose()=>archive.Dispose();
 }
 static XDocument Xml(BoundedDeck z,string path)=>z.Xml(path);
 static string Resolve(string source,string target){
  if(string.IsNullOrWhiteSpace(target)||target.Contains('\\')||target.Contains(':')||target.Contains('%'))throw new InvalidDataException("Invalid package relationship");
  var path=(target.StartsWith('/')?target.TrimStart('/'):source[..(source.LastIndexOf('/')+1)]+target);
  var stack=new List<string>();foreach(var v in path.Split('/')){if(v==".."&&stack.Count>0)stack.RemoveAt(stack.Count-1);else if(v=="..")throw new InvalidDataException("Escaping package path");else if(v is not ("" or "."))stack.Add(v);}
  return string.Join('/',stack);
 }
 static Dictionary<string,string> Relationships(BoundedDeck z,string source){
  int i=source.LastIndexOf('/');var rel=source[..(i+1)]+"_rels/"+source[(i+1)..]+".rels";
  if(z.GetEntry(rel)==null)return new();
  return Xml(z,rel).Descendants(Rel+"Relationship").Where(x=>!string.Equals((string?)x.Attribute("TargetMode"),"External",StringComparison.OrdinalIgnoreCase)).ToDictionary(x=>(string?)x.Attribute("Id")??"",x=>Resolve(source,(string?)x.Attribute("Target")??""));
 }
 static (string? Path,XElement? Root) TemplatePart(BoundedDeck z,string source,string type,XName expected,HashSet<string> warnings){
  int i=source.LastIndexOf('/');var rel=source[..(i+1)]+"_rels/"+source[(i+1)..]+".rels";
  if(z.GetEntry(rel)==null)return (null,null);
  var matches=z.Xml(rel,true).Descendants(Rel+"Relationship").Where(e=>(string?)e.Attribute("Type")=="http://schemas.openxmlformats.org/officeDocument/2006/relationships/"+type).Take(2).ToArray();
  if(matches.Length==0)return (null,null);
  if(matches.Length!=1||string.Equals((string?)matches[0].Attribute("TargetMode"),"External",StringComparison.OrdinalIgnoreCase)){warnings.Add("Ambiguous or external "+type+" reference was omitted.");return (null,null);}
  var target=Resolve(source,(string?)matches[0].Attribute("Target")??"");
  if(z.GetEntry(target)==null){warnings.Add("Missing "+type+" part omitted.");return (null,null);}
  var root=z.Xml(target,true).Root;if(root?.Name!=expected){warnings.Add("Invalid "+type+" part omitted.");return (null,null);}
  return (target,root);
 }
 static double N(XElement? x,string a,double fallback=0)=>double.TryParse((string?)x?.Attribute(a),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:fallback;
  static string Hex(XElement? e,string fallback)=>PptxStyle.Color(e,fallback);
 static string Notes(BoundedDeck z,Dictionary<string,string> links,HashSet<string> warnings){
  var note=links.Values.FirstOrDefault(v=>v.StartsWith("ppt/notesSlides/",StringComparison.OrdinalIgnoreCase)&&v.EndsWith(".xml",StringComparison.OrdinalIgnoreCase));
  if(note==null)return "";
  try{
   var xml=Xml(z,note);
   var text=string.Join("\n",xml.Descendants(P+"sp").Where(x=>(string?)x.Element(P+"nvSpPr")?.Element(P+"nvPr")?.Element(P+"ph")?.Attribute("type")=="body").Select(x=>PptxStyle.ParagraphText(x.Element(P+"txBody")?.Elements(A+"p")??[])));
   if(text.Length>20000){warnings.Add("Long speaker notes truncated at 20,000 characters.");return text[..20000];}return text;
  }catch(InvalidDataException){warnings.Add("Malformed or missing speaker notes omitted.");return "";}
 }
 public static ImportResult Read(string file,string assetsDirectory,bool backgrounds=true){
  if(new FileInfo(file).Length>500_000_000)throw new IOException("PowerPoint file exceeds import limit");
  using var z=new BoundedDeck(file);var pres=Xml(z,"ppt/presentation.xml");var rels=Relationships(z,"ppt/presentation.xml");var sz=pres.Root?.Element(P+"sldSz");
  double width=N(sz,"cx",12192000),height=N(sz,"cy",6858000);if(width<=0||height<=0)throw new InvalidDataException("Invalid slide size");
  var cues=new List<Cue>();var warnings=new HashSet<string>{"PowerPoint imports editable text, rectangles, common explicit styles, raster images and speaker notes. Common theme palettes, Latin fonts, placeholder inheritance and editable nested group placement supported; master artwork, complex style matrices, shear, per-run effects, charts, animations and transitions remain partial."};
  var totalBytes=0L;var mediaCache=new Dictionary<string,(string Path,(int W,int H) Dimensions)?>(StringComparer.Ordinal);var staged=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);assetsDirectory=Path.GetFullPath(assetsDirectory);
  var slideIds=pres.Descendants(P+"sldId").Take(501).ToArray();if(slideIds.Length>500)throw new InvalidDataException("PowerPoint slide count exceeds 500");foreach(var id in slideIds){
   string key=(string?)id.Attribute(R+"id")??"";if(!rels.TryGetValue(key,out var part))throw new InvalidDataException("Missing slide relationship");
   var xml=Xml(z,part);var sr=Relationships(z,part);
   var layout=TemplatePart(z,part,"slideLayout",P+"sldLayout",warnings);
   var master=layout.Path!=null?TemplatePart(z,layout.Path,"slideMaster",P+"sldMaster",warnings):(null,null);
   var theme=master.Item1!=null?TemplatePart(z,master.Item1,"theme",A+"theme",warnings):(null,null);
   var inherited=new PptxTheme(xml.Root,layout.Root,master.Item2,theme.Item2,warnings);
   var tree=xml.Root?.Element(P+"cSld")?.Element(P+"spTree");
   var bgPr=inherited.Background();var background=PptxStyle.ReadFill(bgPr,"#00000000",warnings,true);var bg=backgrounds?background.Color:"#00000000";var bgFx=backgrounds&&background.End!=null?new BackgroundEffect(background.End,Math.Clamp(N(bgPr?.Element(A+"gradFill")?.Element(A+"lin"),"ang",2700000)/60000,0,360)):null;
   List<Element> elements=[];
   var objects=PptxGroups.Expand(tree,width,height,warnings);foreach(var item in objects){
    int start=elements.Count;try{
    var s=inherited.Shape(item.Node);var sp=s.Element(P+"spPr");var tf=sp?.Element(A+"xfrm");if(tf==null||tf.Element(A+"off")==null||tf.Element(A+"ext")==null){if(s.Name==P+"sp"||s.Name==P+"pic")warnings.Add("Unresolved inherited or grouped object position omitted.");continue;}
    var offset=tf.Element(A+"off");var ext=tf.Element(A+"ext");
    double x=Math.Clamp(N(offset,"x")*1920/width,-7680,7680),y=Math.Clamp(N(offset,"y")*1080/height,-4320,4320),w=Math.Clamp(N(ext,"cx",width)*1920/width,1,7680),h=Math.Clamp(N(ext,"cy",height)*1080/height,1,4320),rot=Math.Clamp(N(tf,"rot")/60000,-360,360);
    if(s.Name==P+"pic"){
     var embed=(string?)s.Element(P+"blipFill")?.Element(A+"blip")?.Attribute(R+"embed");
     if(embed==null||!sr.TryGetValue(embed,out var media)){warnings.Add("Linked or missing image skipped.");continue;}
     if(!mediaCache.TryGetValue(media,out var image)){
      var me=z.GetEntry(media);var extension=Path.GetExtension(media).ToLowerInvariant();
      if(me==null||extension is not (".png" or ".jpg" or ".jpeg" or ".bmp")||me.Length<1||me.Length>30_000_000||me.Length>300_000_000-totalBytes){warnings.Add("Unsupported or oversized image skipped.");mediaCache[media]=null;continue;}
      var data=z.Bytes(me,30_000_000);totalBytes+=data.Length;
      var dimensions=RasterDimensions.Read(data);if(!dimensions.HasValue||dimensions.Value.W>16384||dimensions.Value.H>16384||(long)dimensions.Value.W*dimensions.Value.H>64_000_000){warnings.Add("Invalid or oversized image dimensions skipped.");mediaCache[media]=null;continue;}
      string target=Path.Combine(assetsDirectory,Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()+extension);staged.TryAdd(target,data);image=(target,dimensions.Value);mediaCache[media]=image;
     }
     if(!image.HasValue)continue;var path=image.Value.Path;
          var blip=s.Element(P+"blipFill");var alpha=blip?.Element(A+"blip")?.Element(A+"alphaModFix");double opacity=Math.Clamp(N(alpha,"amt",100000)/100000,0,1);
     ImageCrop? cropData=null;string scale="Stretch";
     if(blip?.Element(A+"srcRect") is XElement crop){
      int units(string name){var raw=(string?)crop.Attribute(name);if(raw==null)return 0;bool percent=raw.EndsWith('%');if(percent)raw=raw[..^1];if(!double.TryParse(raw,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var value)||!double.IsFinite(value))return int.MinValue;if(percent)value*=1000;return value<int.MinValue||value>int.MaxValue?int.MinValue:(int)Math.Round(value);}
      var candidate=new ImageCrop(units("l"),units("t"),units("r"),units("b"));
      if(candidate.Valid){cropData=candidate;scale="Fill";}
      else{scale="Fill";warnings.Add("Negative or extremely narrow image crop approximated by filling its frame.");}
     }
     bool flip(string name)=>(string?)tf.Attribute(name) is "1" or "true";
     if(blip?.Element(A+"tile")!=null||blip?.Element(A+"stretch")?.Element(A+"fillRect") is XElement fillRect&&fillRect.Attributes().Any(a=>a.Value!="0"))warnings.Add("Tiled or inset picture fill approximated.");
     elements.Add(new(Guid.NewGuid(),ShapeType.Image,path,x,y,w,h,Opacity:opacity,Rotation:rot,ScaleMode:scale,Crop:cropData,FlipHorizontal:flip("flipH"),FlipVertical:flip("flipV")));continue;
    }
    if((string?)tf.Attribute("flipH") is "1" or "true"||(string?)tf.Attribute("flipV") is "1" or "true")warnings.Add("Non-image shape flip omitted.");
    if(s.Name!=P+"sp"){if(s.Name!=P+"nvGrpSpPr"&&s.Name!=P+"grpSpPr")warnings.Add("Grouped/advanced object skipped.");continue;}
        var shapeFill=PptxStyle.ReadFill(sp,"#00000000",warnings);
    var shapeStyle=PptxStyle.ReadDecoration(sp,1920/width,warnings) with{CornerRadius=PptxStyle.ReadRadius(sp,w,h,warnings)};
    if(shapeFill.Color!="#00000000"||shapeFill.End!=null||shapeStyle.OutlineColor!=null||shapeStyle.ShadowColor!=null)
     elements.Add(new(Guid.NewGuid(),GraphicShapes.FromPreset((string?)sp?.Element(A+"prstGeom")?.Attribute("prst")),"",x,y,w,h,shapeFill.Color,Rotation:rot,GradientEnd:shapeFill.End,Decoration:shapeStyle));
    var body=s.Element(P+"txBody");if(body==null)continue;
        var paragraphs=body.Elements(A+"p").ToArray();var text=PptxStyle.ParagraphText(paragraphs);
    if(text.Length>20000){warnings.Add("Long text truncated at 20,000 characters.");text=text[..20000];}
    if(string.IsNullOrEmpty(text))continue;
        var runStyles=paragraphs.SelectMany(p=>p.Elements(A+"r")).Select(r=>r.Element(A+"rPr")).Where(a=>a!=null).ToArray();
    var pp=paragraphs.FirstOrDefault()?.Element(A+"pPr");
    var rp=runStyles.FirstOrDefault()??pp?.Element(A+"defRPr");

    double size=Math.Clamp(N(rp,"sz",3200)/100*12700*1920/width,8,500);
    string family=(string?)rp?.Element(A+"latin")?.Attribute("typeface")??"Segoe UI";
    if(family.StartsWith("+"))family="Segoe UI";
    string align=((string?)paragraphs.FirstOrDefault()?.Element(A+"pPr")?.Attribute("algn")) switch{"l"=>"Left","r"=>"Right",_=>"Center"};
        var bp=body.Element(A+"bodyPr");var textFill=PptxStyle.ReadFill(rp,"#FFFFFF",warnings);
    var style=PptxStyle.ReadDecoration(rp,1920/width,warnings) with{
     Vertical=((string?)bp?.Attribute("anchor")) switch{"t"=>"Top","b"=>"Bottom","ctr"=>"Center",_=>"Top"},
     AutoFit=bp?.Element(A+"noAutofit")==null,
     Underline=(string?)rp?.Attribute("u") is not (null or "none"),
     Strike=(string?)rp?.Attribute("strike") is not (null or "noStrike"),
     LineSpacing=pp?.Element(A+"lnSpc")?.Element(A+"spcPct") is XElement spc?Math.Clamp(N(spc,"val")/100000,0,3):pp?.Element(A+"lnSpc")?.Element(A+"spcPts") is XElement pts?Math.Clamp(N(pts,"val")/100*12700*1920/width/size,0,3):0
    };
    var spans=new List<TextStyleSpan>();int at=0;
    bool baseBold=PptxStyle.Flag(rp,"b"),baseItalic=PptxStyle.Flag(rp,"i");
    foreach(var paragraph in paragraphs){
     var paragraphDefault=paragraph.Element(A+"pPr")?.Element(A+"defRPr");
     foreach(var child in paragraph.Elements()){
      if(child.Name==A+"br"){at++;continue;}
      var words=child.Element(A+"t")?.Value;if(string.IsNullOrEmpty(words))continue;
      int length=Math.Min(words.Length,text.Length-at);if(length<=0)break;
      if(!RichText.Boundary(text,at+length))length--;
      if(length<=0)break;
      var character=child.Element(A+"rPr");
      string? attr(string name)=>(string?)character?.Attribute(name)??(string?)paragraphDefault?.Attribute(name);
      bool bval(string name,bool fallback)=>attr(name) is string a?a is "1" or "true":fallback;
      string? underline=attr("u"),strike=attr("strike");
      bool b=bval("b",baseBold),i=bval("i",baseItalic),u=underline!=null?underline!="none":style.Underline,st=strike!=null?strike!="noStrike":style.Strike;
      string fontName=(string?)character?.Element(A+"latin")?.Attribute("typeface")??(string?)paragraphDefault?.Element(A+"latin")?.Attribute("typeface")??family;
      if(fontName.StartsWith("+")||fontName.Length>128)fontName=family;
      var runSize=Math.Clamp(N(character,"sz",N(paragraphDefault,"sz",size*100/12700*width/1920))/100*12700*1920/width,8,500);
      XElement? fillParent=character?.Elements().Any(e=>e.Name==A+"solidFill"||e.Name==A+"gradFill"||e.Name==A+"noFill")==true?character:paragraphDefault;
      bool hasFill=fillParent?.Elements().Any(e=>e.Name==A+"solidFill"||e.Name==A+"gradFill"||e.Name==A+"noFill")==true;
      var color=hasFill?PptxStyle.ReadFill(fillParent,textFill.Color,warnings):textFill;
      if(color.End!=null&&color.End!=textFill.End)warnings.Add("Per-character gradient approximated by its first color.");
      if(character?.Element(A+"ln") is XElement ln&&!XNode.DeepEquals(ln,rp?.Element(A+"ln"))||character?.Element(A+"effectLst") is XElement fx&&!XNode.DeepEquals(fx,rp?.Element(A+"effectLst")))warnings.Add("Per-character outline/shadow approximated by the element style.");
      string? colorOverride=hasFill&&(color.Color!=textFill.Color||color.End!=textFill.End)?color.Color:null;
      var overrides=new TextRunStyle(colorOverride,fontName==family?null:fontName,Math.Abs(runSize-size)<.01?null:runSize,b==baseBold?null:b,i==baseItalic?null:i,u==style.Underline?null:u,st==style.Strike?null:st);
      if(!overrides.Empty&&spans.Count<2000)spans.Add(new(at,length,overrides));else if(!overrides.Empty)warnings.Add("More than 2,000 character styles; later ranges approximated.");
      at+=words.Length;
     }
     at++;
    }
    double left=Math.Clamp(N(bp,"lIns",91440)*1920/width,0,w-1),right=Math.Clamp(N(bp,"rIns",91440)*1920/width,0,w-left-1),top=Math.Clamp(N(bp,"tIns",45720)*1080/height,0,h-1),bottom=Math.Clamp(N(bp,"bIns",45720)*1080/height,0,h-top-1);
    // The imported text object's rotation is about its own center; rotate the inset-center offset with its original shape.
    var rad=rot*Math.PI/180;double dx=(left-right)/2,dy=(top-bottom)/2,nw=w-left-right,nh=h-top-bottom;
    double tx=x+w/2+dx*Math.Cos(rad)-dy*Math.Sin(rad)-nw/2,ty=y+h/2+dx*Math.Sin(rad)+dy*Math.Cos(rad)-nh/2;
    elements.Add(new(Guid.NewGuid(),ShapeType.Text,text,tx,ty,nw,nh,textFill.Color,size,align,Font:family,Bold:PptxStyle.Flag(rp,"b"),Italic:PptxStyle.Flag(rp,"i"),Rotation:rot,GradientEnd:textFill.End,Decoration:style,TextStyles:spans.Count==0?null:RichText.Compact(spans)));
    }finally{
     if(item.Group.HasValue)for(int n=elements.Count-1;n>=start;n--){
      var transformed=PptxGroups.Apply(elements[n],item,warnings);
      if(transformed==null)elements.RemoveAt(n);else elements[n]=transformed;
     }
    }
   }
   var groupCounts=elements.Where(e=>e.ObjectGroup.HasValue).GroupBy(e=>e.ObjectGroup!.Value).ToDictionary(g=>g.Key,g=>g.Count());
   for(int n=0;n<elements.Count;n++)if(elements[n].ObjectGroup is Guid g&&groupCounts[g]<2)elements[n]=elements[n] with{ObjectGroup=null};
   if(elements.Count>400)throw new InvalidDataException("Converted slide exceeds 400 editable objects");var title="Slide "+(cues.Count+1);var visual=new Scene(title,elements.ToArray(),bg,bgFx);Workspace.ValidateScene(visual);cues.Add(new(Guid.NewGuid(),title,visual,[],Notes(z,sr,warnings)));
  }
  if(cues.Count==0)throw new InvalidDataException("Presentation contains no readable slides");
  CommitImages(staged,assetsDirectory);var name=Path.GetFileNameWithoutExtension(file);return new(new(Guid.NewGuid(),name,cues.ToArray(),[new(Guid.NewGuid(),"Slides","#3972BD",cues.Select(c=>c.Id).ToArray())],[]),warnings.ToArray());
 }
 static void CommitImages(Dictionary<string,byte[]> staged,string directory){
  if(staged.Count==0)return;
  Directory.CreateDirectory(directory);var created=new List<string>();
  try{
   foreach(var pair in staged){
    if(File.Exists(pair.Key)){
     using var existing=File.OpenRead(pair.Key);if(existing.Length!=pair.Value.Length||!SHA256.HashData(existing).SequenceEqual(SHA256.HashData(pair.Value)))throw new IOException("Existing imported image conflicts with the expected hash. Choose a new destination.");
     continue;
    }
    string tmp=pair.Key+"."+Guid.NewGuid().ToString("N")+".writing";
    try{using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){output.Write(pair.Value);output.Flush(true);}File.Move(tmp,pair.Key,false);created.Add(pair.Key);}finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
  }catch{foreach(var path in created)if(Path.GetDirectoryName(path)==directory&&File.Exists(path))File.Delete(path);throw;}
 }
}
