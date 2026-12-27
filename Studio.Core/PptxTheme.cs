using System.Globalization;
using System.Xml.Linq;
namespace Studio.Core;
// Resolve the common editable subset of DrawingML theme and placeholder inheritance.
// Never import template prompts, non-placeholder master artwork or external relationships.
internal sealed class PptxTheme{
 static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main", A=PptxStyle.A;
 readonly XElement? slide,layout,master,theme;
 readonly HashSet<string> warnings;
 readonly Dictionary<string,string> map=new(StringComparer.Ordinal){{"bg1","lt1"},{"bg2","lt2"},{"tx1","dk1"},{"tx2","dk2"}};
 readonly Dictionary<string,string> palette=new(StringComparer.Ordinal);
 internal PptxTheme(XElement? slide,XElement? layout,XElement? master,XElement? theme,HashSet<string> warnings){
  this.slide=slide;this.layout=layout;this.master=master;this.theme=theme;this.warnings=warnings;
  foreach(var key in new[]{"accent1","accent2","accent3","accent4","accent5","accent6","hlink","folHlink"})map[key]=key;
  void apply(XElement? x){if(x==null)return;foreach(var a in x.Attributes())if(!a.IsNamespaceDeclaration&&map.ContainsKey(a.Name.LocalName))map[a.Name.LocalName]=a.Value;}
  apply(master?.Element(P+"clrMap"));var lm=layout?.Element(P+"clrMapOvr")?.Element(A+"overrideClrMapping");
  var sm=slide?.Element(P+"clrMapOvr");if(sm?.Element(A+"masterClrMapping")==null)apply(lm);apply(sm?.Element(A+"overrideClrMapping"));
  foreach(var e in theme?.Element(A+"themeElements")?.Element(A+"clrScheme")?.Elements()??[]){
   var color=e.Elements().FirstOrDefault();var hex=(string?)color?.Attribute(color.Name==A+"sysClr"?"lastClr":"val");
   if(color!=null&&(color.Name==A+"srgbClr"||color.Name==A+"sysClr")&&hex?.Length==6&&hex.All(Uri.IsHexDigit))palette[e.Name.LocalName]=hex;
  }
  if(new[]{layout,master}.Any(root=>Tree(root)?.Elements().Any(e=>e.Name==P+"sp"&&Placeholder(e)==null||e.Name==P+"pic"||e.Name==P+"grpSp") == true))warnings.Add("Non-placeholder master/layout artwork is not imported.");
 }
 static XElement? Tree(XElement? root)=>root?.Element(P+"cSld")?.Element(P+"spTree");
 static XElement? Placeholder(XElement? s)=>s?.Elements().FirstOrDefault(e=>e.Name==P+"nvSpPr"||e.Name==P+"nvPicPr")?.Element(P+"nvPr")?.Element(P+"ph");
 static string Kind(XElement? ph)=>(string?)ph?.Attribute("type")??"obj";
 static string Index(XElement? ph)=>(string?)ph?.Attribute("idx")??"0";
 XElement? Match(XElement? root,XElement? ph,bool byType){
  if(ph==null||root==null)return null;
  var choices=Tree(root)?.Elements().Where(e=>e.Name==P+"sp"||e.Name==P+"pic").Where(e=>Placeholder(e)!=null).ToArray()??[];
  var matches=choices.Where(e=>byType?Kind(Placeholder(e))==Kind(ph):Index(Placeholder(e))==Index(ph)).Take(2).ToArray();
  if(matches.Length==0&&!byType)matches=choices.Where(e=>Kind(Placeholder(e))==Kind(ph)).Take(2).ToArray();
  if(matches.Length==0&&byType&&Kind(ph) is "obj" or "subTitle")matches=choices.Where(e=>Kind(Placeholder(e))=="body").Take(2).ToArray();
  if(matches.Length==1)return matches[0];
  if(matches.Length>1)warnings.Add("Ambiguous template placeholder was not inherited.");
  return null;
 }
 static bool Fill(XElement e)=>e.Name.Namespace==A&&e.Name.LocalName is "noFill" or "solidFill" or "gradFill" or "blipFill" or "pattFill" or "grpFill";
 static bool Geometry(XElement e)=>e.Name==A+"prstGeom"||e.Name==A+"custGeom";
 static bool Fit(XElement e)=>e.Name.Namespace==A&&e.Name.LocalName is "noAutofit" or "normAutofit" or "spAutoFit";
 static bool Choice(XElement a,XElement b)=>a.Name==b.Name||Fill(a)&&Fill(b)||Geometry(a)&&Geometry(b)||Fit(a)&&Fit(b)||a.Name.Namespace==A&&b.Name.Namespace==A&&a.Name.LocalName is "effectLst" or "effectDag"&&b.Name.LocalName is "effectLst" or "effectDag";
 // Merge only the supported property hierarchy. Preserve explicit zero/false/noFill.
 static XElement Merge(XName name,params XElement?[] parents){
  var result=new XElement(name);
  foreach(var parent in parents.Where(x=>x!=null)){
   foreach(var a in parent!.Attributes().Where(a=>!a.IsNamespaceDeclaration))result.SetAttributeValue(a.Name,a.Value);
   foreach(var child in parent.Elements()){
    if(child.DescendantsAndSelf().Take(2049).Count()>2048)throw new InvalidDataException("PowerPoint inherited property exceeds complexity limit");
    var old=result.Elements().FirstOrDefault(e=>Choice(e,child));
    if(old==null)result.Add(new XElement(child));
    else if(old.Name==child.Name&&(child.Name==A+"defRPr"||child.Name==A+"ln"||child.Name==A+"xfrm"))old.ReplaceWith(Merge(child.Name,old,child));
    else old.ReplaceWith(new XElement(child));
   }
  }
  return result;
 }
 static XElement? Body(XElement? s)=>s?.Element(P+"txBody");
 XElement? Level(XElement? text,int lvl)=>text?.Element(A+("lvl"+(lvl+1)+"pPr"));
 XElement? TemplateParagraph(XElement? s,int lvl)=>Body(s)?.Elements(A+"p").Select(p=>p.Element(A+"pPr")).FirstOrDefault(p=>p!=null&&PptxStyle.N(p,"lvl")==lvl);
 internal XElement Shape(XElement original){
  if(original.Name!=P+"sp"&&original.Name!=P+"pic")return original;
  var shape=new XElement(original);var ph=Placeholder(original);
  var l=Match(layout,ph,false);var m=Match(master,Placeholder(l)??ph,true);
  var sp=Merge(P+"spPr",m?.Element(P+"spPr"),l?.Element(P+"spPr"),original.Element(P+"spPr"));
  shape.Element(P+"spPr")?.Remove();shape.Add(sp);
  var body=Body(shape);
  if(body!=null){
   var bp=Merge(A+"bodyPr",Body(m)?.Element(A+"bodyPr"),Body(l)?.Element(A+"bodyPr"),body.Element(A+"bodyPr"));
   body.Element(A+"bodyPr")?.Remove();body.AddFirst(bp);
   var kind=Kind(Placeholder(l)??ph);
   var masterStyles=master?.Element(P+"txStyles")?.Element(P+(ph==null?"otherStyle":kind is "title" or "ctrTitle"?"titleStyle":kind is "body" or "obj" or "subTitle"?"bodyStyle":"otherStyle"));
   int materialized=0;
   foreach(var p in body.Elements(A+"p")){
    var pp=p.Element(A+"pPr");int lvl=(int)Math.Clamp(PptxStyle.N(pp,"lvl"),0,8);
    var fontRef=original.Element(P+"style")?.Element(A+"fontRef")??l?.Element(P+"style")?.Element(A+"fontRef")??m?.Element(P+"style")?.Element(A+"fontRef");
    XElement? baseFont=null;
    if(fontRef!=null){
     baseFont=new XElement(A+"defRPr");
     var idx=(string?)fontRef.Attribute("idx");
     if(idx is "major" or "minor")baseFont.Add(new XElement(A+"latin",new XAttribute("typeface",idx=="major"?"+mj-lt":"+mn-lt")));
     if(fontRef.Elements().FirstOrDefault(e=>e.Name.Namespace==A&&e.Name.LocalName.EndsWith("Clr")) is XElement c)baseFont.Add(new XElement(A+"solidFill",new XElement(c)));
    }
    var baseP=new XElement(A+"pPr",baseFont);
    var effective=Merge(A+"pPr",baseP,masterStyles?.Element(A+"defPPr"),Level(masterStyles,lvl),Body(m)?.Element(A+"lstStyle")?.Element(A+"defPPr"),Level(Body(m)?.Element(A+"lstStyle"),lvl),TemplateParagraph(m,lvl),Body(l)?.Element(A+"lstStyle")?.Element(A+"defPPr"),Level(Body(l)?.Element(A+"lstStyle"),lvl),TemplateParagraph(l,lvl),body.Element(A+"lstStyle")?.Element(A+"defPPr"),Level(body.Element(A+"lstStyle"),lvl),pp);
    materialized+=effective.DescendantsAndSelf().Count();if(materialized>250000)throw new InvalidDataException("PowerPoint inherited text styles exceed complexity limit");
    pp?.Remove();p.AddFirst(effective);
    foreach(var run in p.Elements().Where(e=>e.Name==A+"r"||e.Name==A+"fld")){
     var rp=run.Element(A+"rPr");var merged=Merge(A+"rPr",effective.Element(A+"defRPr"),rp);materialized+=merged.DescendantsAndSelf().Count();if(materialized>250000)throw new InvalidDataException("PowerPoint inherited text styles exceed complexity limit");rp?.Remove();run.AddFirst(merged);
    }
   }
  }
  if(shape.Element(P+"style") is XElement style&&style.Elements().Any(e=>e.Name!=A+"fontRef"&&(string?)e.Attribute("idx") is not (null or "0")))warnings.Add("Theme style-matrix shape effects may be approximated.");
  Normalize(shape);return shape;
 }
 internal XElement? Background(){
  var bg=new[]{slide,layout,master}.Select(root=>root?.Element(P+"cSld")?.Element(P+"bg")).FirstOrDefault(x=>x!=null);
  if(bg==null)return null;
  XElement? pr=bg.Element(P+"bgPr");
  if(pr==null&&bg.Element(P+"bgRef") is XElement reference){
   int idx=(int)Math.Clamp(PptxStyle.N(reference,"idx"),0,100000);
   var fmt=theme?.Element(A+"themeElements")?.Element(A+"fmtScheme");
   var fill=idx>=1001?fmt?.Element(A+"bgFillStyleLst")?.Elements().ElementAtOrDefault(idx-1001):idx>=1?fmt?.Element(A+"fillStyleLst")?.Elements().ElementAtOrDefault(idx-1):null;
   if(fill!=null){
    pr=new XElement(P+"bgPr",new XElement(fill));
    var ph=ResolveColor(reference.Elements().FirstOrDefault(e=>e.Name.Namespace==A&&e.Name.LocalName.EndsWith("Clr")),null);
    Normalize(pr,ph);return pr;
   }
   warnings.Add("Unresolved background theme reference approximated.");
  }
  if(pr==null)return null;var copy=new XElement(pr);Normalize(copy);return copy;
 }
 string? ResolveColor(XElement? c,string? ph){
  if(c==null)return null;
  var val=(string?)c.Attribute("val");
  if(c.Name==A+"schemeClr")val=val=="phClr"?ph:val==null?null:palette.GetValueOrDefault(map.GetValueOrDefault(val,val));
  else if(c.Name==A+"sysClr")val=(string?)c.Attribute("lastClr");
  else if(c.Name!=A+"srgbClr")return null;
  if(val?.Length!=6||!val.All(Uri.IsHexDigit))return null;
  return val;
 }
 void Normalize(XElement e,string? ph=null){
  foreach(var latin in e.Descendants(A+"latin").ToArray()){
   var type=(string?)latin.Attribute("typeface");if(type is not ("+mj-lt" or "+mn-lt"))continue;
   var name=(string?)theme?.Element(A+"themeElements")?.Element(A+"fontScheme")?.Element(A+(type=="+mj-lt"?"majorFont":"minorFont"))?.Element(A+"latin")?.Attribute("typeface");
   if(!string.IsNullOrWhiteSpace(name)&&name.Length<=128)latin.SetAttributeValue("typeface",name);else warnings.Add("Unresolved theme Latin font uses Segoe UI.");
  }
  foreach(var c in e.Descendants().Where(x=>x.Name==A+"schemeClr"||x.Name==A+"sysClr"||x.Name==A+"srgbClr").ToArray()){
   var hex=ResolveColor(c,ph);if(hex==null){warnings.Add("Unresolved theme color approximated.");continue;}
   double r=int.Parse(hex[..2],NumberStyles.HexNumber)/255.0,g=int.Parse(hex.Substring(2,2),NumberStyles.HexNumber)/255.0,b=int.Parse(hex[4..],NumberStyles.HexNumber)/255.0,alpha=1;
   foreach(var t in c.Elements()){
    double v=Math.Clamp(PptxStyle.N(t,"val",100000)/100000,-1,1);
    switch(t.Name.LocalName){
     case "tint": r=r*v+1-v;g=g*v+1-v;b=b*v+1-v;break;
     case "shade":r*=v;g*=v;b*=v;break;
     case "alpha":alpha=v;break;
     case "alphaMod":alpha*=v;break;
     case "alphaOff":alpha+=v;break;
     case "lumMod":case "lumOff":
      var max=Math.Max(r,Math.Max(g,b));var min=Math.Min(r,Math.Min(g,b));var oldL=(max+min)/2;
      var newL=Math.Clamp(t.Name.LocalName=="lumMod"?oldL*v:oldL+v,0,1);
      var oldC=1-Math.Abs(2*oldL-1);var newC=1-Math.Abs(2*newL-1);
      if(oldC<1e-9)r=g=b=newL;else{r=newL+(r-oldL)*newC/oldC;g=newL+(g-oldL)*newC/oldC;b=newL+(b-oldL)*newC/oldC;}break;
     default:warnings.Add("Unsupported DrawingML color transform omitted.");break;
    }
    r=Math.Clamp(r,0,1);g=Math.Clamp(g,0,1);b=Math.Clamp(b,0,1);alpha=Math.Clamp(alpha,0,1);
   }
   string ch(double x)=>((int)Math.Round(x*255)).ToString("X2");
   c.ReplaceWith(new XElement(A+"srgbClr",new XAttribute("val",ch(r)+ch(g)+ch(b)),alpha<1?new XElement(A+"alpha",new XAttribute("val",(int)Math.Round(alpha*100000))):null));
  }
 }
}
