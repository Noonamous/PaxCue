using System.Globalization;
using System.Xml.Linq;
namespace Studio.Core;
// The independent renderer stores one text style and a two-stop, 45-degree fill per object.
// Explicit OOXML formatting round-trips within that supported subset.
internal static class PptxStyle{
 internal static readonly XNamespace A="http://schemas.openxmlformats.org/drawingml/2006/main";
 static XElement X(XName name,params object[] values)=>new(name,values);
 static XAttribute At(string name,object value)=>new(name,value);
 internal static double N(XElement? n,string key,double fallback=0)=>double.TryParse((string?)n?.Attribute(key),NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:fallback;
 internal static bool Flag(XElement? n,string key)=>(string?)n?.Attribute(key) is "1" or "true";
 internal static string Color(XElement? parent,string fallback){
  var rgb=parent?.Element(A+"srgbClr");
  if((string?)rgb?.Attribute("val") is not string hex||hex.Length!=6||!hex.All(Uri.IsHexDigit))return fallback;
  int opacity=(int)Math.Round(Math.Clamp(N(rgb.Element(A+"alpha"),"val",100000),0,100000)*255/100000);
  return "#"+(opacity==255?"":opacity.ToString("X2"))+hex.ToUpperInvariant();
 }
 internal static XElement Rgb(string color,double opacity=1){
  var h=color.TrimStart('#');if(h.Length is not (6 or 8)||!h.All(Uri.IsHexDigit))h="FFFFFF";
  var node=X(A+"srgbClr",At("val",h[^6..]));
  double alpha=(h.Length==8?int.Parse(h[..2],NumberStyles.HexNumber)/255.0:1)*Math.Clamp(opacity,0,1);
  if(alpha<1)node.Add(X(A+"alpha",At("val",(int)Math.Round(alpha*100000))));
  return node;
 }
 internal static XElement Fill(string color,string? end=null,double opacity=1,double angle=45){
  if(end!=null)return X(A+"gradFill",X(A+"gsLst",X(A+"gs",At("pos",0),Rgb(color,opacity)),X(A+"gs",At("pos",100000),Rgb(end,opacity))),X(A+"lin",At("ang",(int)Math.Round((angle%360+360)%360*60000)),At("scaled",0)));
  if(color.StartsWith("#00",StringComparison.Ordinal)&&color.Length==9||opacity==0)return X(A+"noFill");
  return X(A+"solidFill",Rgb(color,opacity));
 }
 internal static (string Color,string? End) ReadFill(XElement? parent,string fallback,HashSet<string> warnings,bool allowAngle=false){
  if(parent?.Element(A+"noFill")!=null)return ("#00000000",null);
  if(parent?.Element(A+"gradFill") is XElement grad){
   var stops=grad.Element(A+"gsLst")?.Elements(A+"gs").OrderBy(s=>N(s,"pos")).ToArray()??[];
   if(stops.Length>=2){
    if(stops.Length!=2||N(stops[0],"pos")!=0||N(stops[^1],"pos")!=100000||grad.Element(A+"lin")==null||!allowAngle&&N(grad.Element(A+"lin"),"ang",-1)!=2700000)warnings.Add("Complex gradients approximated as two-stop 45-degree fills.");
    return (Color(stops[0],fallback),Color(stops[^1],fallback));
   }
   warnings.Add("Unmapped gradient fill.");
  }
  if(parent?.Element(A+"solidFill") is XElement solid){
   if(solid.Element(A+"srgbClr")==null)warnings.Add("Theme/inherited colors approximated.");
   return (Color(solid,fallback),null);
  }
  return (fallback,null);
 }
 internal static XElement Outline(Decoration d,double opacity=1)=>d.OutlineColor!=null&&d.OutlineWidth>0?X(A+"ln",At("w",(long)Math.Round(d.OutlineWidth*6350)),Fill(d.OutlineColor,opacity:opacity)):X(A+"ln",X(A+"noFill"));
 internal static XElement Effects(Decoration d,double opacity=1){
  if(d.ShadowColor==null)return X(A+"effectLst");
  double angle=(Math.Atan2(d.ShadowY,d.ShadowX)*180/Math.PI+360)%360;
  return X(A+"effectLst",X(A+"outerShdw",At("blurRad",(long)Math.Round(d.ShadowSoftness*6350)),At("dist",(long)Math.Round(Math.Sqrt(d.ShadowX*d.ShadowX+d.ShadowY*d.ShadowY)*6350)),At("dir",(int)Math.Round(angle*60000)),At("rotWithShape",1),Rgb(d.ShadowColor,opacity)));
 }
 internal static Decoration ReadDecoration(XElement? attrs,double scale,HashSet<string> warnings){
  var ln=attrs?.Element(A+"ln");string? outline=null;double width=0;
  if(ln?.Element(A+"solidFill") is XElement sf){outline=Color(sf,"#000000");width=Math.Clamp(N(ln,"w",12700)*scale,0,40);}
  if(ln?.Element(A+"prstDash") is XElement dash&&(string?)dash.Attribute("val")!="solid")warnings.Add("Dashed outlines approximated by solid strokes.");
  var sh=attrs?.Element(A+"effectLst")?.Element(A+"outerShdw");
  double direction=N(sh,"dir")/60000*Math.PI/180,dist=N(sh,"dist")*scale;
  return new Decoration(outline,width,sh!=null?Color(sh,"#80000000"):null,Math.Clamp(Math.Cos(direction)*dist,-100,100),Math.Clamp(Math.Sin(direction)*dist,-100,100),Math.Clamp(N(sh,"blurRad")*scale,0,24));
 }
 internal static XElement Geometry(Element e){
  double r=e.Decoration?.CornerRadius??0;
  return r>0&&e.Type==ShapeType.Rectangle?X(A+"prstGeom",At("prst","roundRect"),X(A+"avLst",X(A+"gd",At("name","adj"),At("fmla","val "+((int)Math.Clamp(Math.Round(r/Math.Min(e.W,e.H)*100000),0,50000)).ToString(CultureInfo.InvariantCulture))))):X(A+"prstGeom",At("prst",GraphicShapes.Preset(e.Type)),X(A+"avLst"));
 }
 internal static double ReadRadius(XElement? sp,double w,double h,HashSet<string> warnings){
  var geometry=sp?.Element(A+"prstGeom");string? preset=(string?)geometry?.Attribute("prst");
  if(preset=="roundRect"){
   var f=geometry?.Element(A+"avLst")?.Elements(A+"gd").FirstOrDefault(e=>(string?)e.Attribute("name")=="adj")?.Attribute("fmla")?.Value;
   double adj=f!=null&&f.StartsWith("val ")&&double.TryParse(f[4..],NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n)?n:16667;
   return Math.Clamp(Math.Min(w,h)*Math.Clamp(adj,0,50000)/100000,0,500);
  }
  if(preset!=null&&preset!="rect"&&GraphicShapes.FromPreset(preset)==ShapeType.Rectangle||sp?.Element(A+"custGeom")!=null)warnings.Add("Unsupported shape geometry approximated by its bounds.");else if(preset!=null&&geometry?.Element(A+"avLst")?.Elements().Any()==true)warnings.Add("Custom shape adjustment handles approximated by default geometry.");
  return 0;
 }
 internal static string ParagraphText(IEnumerable<XElement> paragraphs)=>string.Join("\n",paragraphs.Select(p=>string.Concat(p.Elements().Select(e=>e.Name==A+"br"?"\n":e.Element(A+"t")?.Value??""))));
}
