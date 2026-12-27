using System.Xml.Linq;
namespace Studio.Core;
// Flatten DrawingML groups to editable scene objects, preserving outer group membership and depth-first paint order.
internal static class PptxGroups{
 static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main",A=PptxStyle.A;
 internal readonly record struct Matrix(double A,double B,double C,double D,double X,double Y){
  public static Matrix Identity=>new(1,0,0,1,0,0);
  public (double X,double Y) Map(double x,double y)=>(A*x+B*y+X,C*x+D*y+Y);
  public (double X,double Y) Vector(double x,double y)=>(A*x+B*y,C*x+D*y);
  public Matrix Then(Matrix inner)=>new(A*inner.A+B*inner.C,A*inner.B+B*inner.D,C*inner.A+D*inner.C,C*inner.B+D*inner.D,A*inner.X+B*inner.Y+X,C*inner.X+D*inner.Y+Y);
  public bool Bounded=>new[]{A,B,C,D}.All(v=>double.IsFinite(v)&&Math.Abs(v)<=10000)&&new[]{X,Y}.All(v=>double.IsFinite(v)&&Math.Abs(v)<=1e12);
 }
 internal readonly record struct Item(XElement Node,Matrix Transform,Guid? Group);
 static Matrix? Local(XElement node,double slideW,double slideH){
  var t=node.Element(P+"grpSpPr")?.Element(A+"xfrm");
  if(t==null)return null;
  double n(XElement? e,string a)=>PptxStyle.N(e,a,double.NaN);
  var off=t.Element(A+"off");var ext=t.Element(A+"ext");var child=t.Element(A+"chOff");var ce=t.Element(A+"chExt");
  var ox=n(off,"x");var oy=n(off,"y");var w=n(ext,"cx");var h=n(ext,"cy");var cx=n(child,"x");var cy=n(child,"y");var cw=n(ce,"cx");var ch=n(ce,"cy");
  if(new[]{ox,oy,w,h,cx,cy,cw,ch}.Any(v=>!double.IsFinite(v)||Math.Abs(v)>1e12)||new[]{w,h,cw,ch}.Any(v=>v<=0))return null;
  double angle=PptxStyle.N(t,"rot")/60000*Math.PI/180,sx=w/cw*(PptxStyle.Flag(t,"flipH")?-1:1),sy=h/ch*(PptxStyle.Flag(t,"flipV")?-1:1);
  double co=Math.Cos(angle),si=Math.Sin(angle),a=co*sx,b=-si*sy,c=si*sx,d=co*sy;
  double midx=cx+cw/2,midy=cy+ch/2,kx=1920/slideW,ky=1080/slideH;
  // Conjugate the EMU-space affine map into the scene's normalized 1920x1080 coordinates.
  var matrix=new Matrix(a,b*kx/ky,c*ky/kx,d,(ox+w/2-a*midx-b*midy)*kx,(oy+h/2-c*midx-d*midy)*ky);
  return matrix.Bounded?matrix:null;
 }
 internal static Item[] Expand(XElement? tree,double slideW,double slideH,HashSet<string> warnings){
  var result=new List<Item>();int visited=0;
  void visit(XElement container,Matrix transform,Guid? group,int depth){
   if(depth>16)throw new InvalidDataException("PowerPoint group nesting exceeds 16 levels");
   foreach(var node in container.Elements()){
    if(node.Name==P+"nvGrpSpPr"||node.Name==P+"grpSpPr")continue;
    if(++visited>400)throw new InvalidDataException("PowerPoint slide exceeds 400 objects including groups");
    if(node.Name==P+"grpSp"){
     var local=Local(node,slideW,slideH);
     if(local==null){warnings.Add("Malformed or excessive group transform omitted.");continue;}
     var next=transform.Then(local.Value);if(!next.Bounded){warnings.Add("Malformed or excessive nested group transform omitted.");continue;}
     if(group.HasValue)warnings.Add("Nested edit groups flattened into their outer group.");
     visit(node,next,group??Guid.NewGuid(),depth+1);
    }else result.Add(new(node,transform,group));
   }
  }
  if(tree!=null)visit(tree,Matrix.Identity,null,0);return result.ToArray();
 }
 internal static Element? Apply(Element e,Item item,HashSet<string> warnings){
  if(!item.Group.HasValue)return e;
  var matrix=item.Transform;var angle=e.Rotation*Math.PI/180;
  double co=Math.Cos(angle),si=Math.Sin(angle);
  var u=matrix.Vector(co,si);var v=matrix.Vector(-si,co);
  var sx=Math.Sqrt(u.X*u.X+u.Y*u.Y);var sy=Math.Sqrt(v.X*v.X+v.Y*v.Y);
  var center=matrix.Map(e.X+e.W/2,e.Y+e.H/2);var w=e.W*sx;var h=e.H*sy;
  if(new[]{sx,sy,center.X,center.Y,w,h}.Any(x=>!double.IsFinite(x))||sx<.00001||sy<.00001||w<.01||h<.01||w>7680||h>4320||Math.Abs(center.X)>100000||Math.Abs(center.Y)>100000){warnings.Add("Grouped object outside supported geometry bounds omitted.");return null;}
  if(Math.Abs((u.X*v.X+u.Y*v.Y)/(sx*sy))>.0001)warnings.Add("Sheared group object approximated by an editable rotated rectangle.");
  var flipped=u.X*v.Y-u.Y*v.X<0;
  if(flipped&&e.Type!=ShapeType.Image)warnings.Add("Reflected non-image group object approximated without mirrored artwork.");
  var scale=Math.Sqrt(sx*sy);
  if(e.Type==ShapeType.Text&&Math.Abs(sx-sy)>.0001)warnings.Add("Nonuniform group text scaling approximated by isotropic font size.");
  double size(double v)=>Math.Clamp(v*scale,8,500);
  var decoration=e.Decoration is Decoration d?d with{OutlineWidth=Math.Clamp(d.OutlineWidth*scale,0,40),ShadowX=Math.Clamp(d.ShadowX*scale,-100,100),ShadowY=Math.Clamp(d.ShadowY*scale,-100,100),ShadowSoftness=Math.Clamp(d.ShadowSoftness*scale,0,24),CornerRadius=Math.Clamp(d.CornerRadius*scale,0,500)}:null;
  var textStyles=e.TextStyles?.Select(s=>s.Style.Size is double n?s with{Style=s.Style with{Size=size(n)}}:s).ToArray();
  return e with{X=center.X-w/2,Y=center.Y-h/2,W=w,H=h,Rotation=Math.Atan2(u.Y,u.X)*180/Math.PI,Size=e.Type==ShapeType.Text?size(e.Size):e.Size,Decoration=decoration,TextStyles=textStyles,ObjectGroup=item.Group,FlipHorizontal=e.Type==ShapeType.Image&&e.FlipHorizontal,FlipVertical=e.Type==ShapeType.Image&&(e.FlipVertical^flipped)};
 }
}
