namespace Studio.Core;
public enum ObjectPlacementMode{Left,Center,Right,Top,Middle,Bottom,HorizontalGap,VerticalGap}
public static class ObjectPlacement{
 public sealed record Bounds(double Left,double Top,double Width,double Height){
  public double Right=>Left+Width;public double Bottom=>Top+Height;
 }
 public static Bounds RenderBounds(Element e){
  var a=e.Rotation*Math.PI/180;var c=Math.Abs(Math.Cos(a));var s=Math.Abs(Math.Sin(a));double w=e.W*c+e.H*s,h=e.W*s+e.H*c;
  return new(e.X+(e.W-w)/2,e.Y+(e.H-h)/2,w,h);
 }
 static Bounds Union(IEnumerable<Bounds> bounds){var b=bounds.ToArray();return new(b.Min(x=>x.Left),b.Min(x=>x.Top),b.Max(x=>x.Right)-b.Min(x=>x.Left),b.Max(x=>x.Bottom)-b.Min(x=>x.Top));}
 public static Scene Apply(Scene scene,IEnumerable<Guid> ids,ObjectPlacementMode mode,bool slide=false){
  var selected=ObjectGroups.Expand(scene,ids);ObjectGroups.Editable(selected);
  var items=selected.GroupBy(e=>(Grouped:e.ObjectGroup.HasValue,Id:e.ObjectGroup??e.Id)).Select(g=>(members:g.ToArray(),b:Union(g.Select(RenderBounds)))).ToArray();
  var gap=mode is ObjectPlacementMode.HorizontalGap or ObjectPlacementMode.VerticalGap;
  if(gap&&items.Length<3)throw new InvalidDataException("Select at least 3 objects or groups for equal spacing.");
  if(!gap&&!slide&&items.Length<2)throw new InvalidDataException("Choose 2+ objects/groups or align to the slide.");
  var bounds=slide?new Bounds(0,0,1920,1080):Union(items.Select(x=>x.b));
  var moved=new Dictionary<Guid,Element>();
  void move(Element[] members,double dx,double dy){foreach(var e in members)moved[e.Id]=e with{X=e.X+dx,Y=e.Y+dy};}
  if(gap){
   bool horizontal=mode==ObjectPlacementMode.HorizontalGap;
   var ordered=items.OrderBy(x=>horizontal?x.b.Left:x.b.Top).ToArray();
   var spacing=((horizontal?bounds.Width:bounds.Height)-items.Sum(x=>horizontal?x.b.Width:x.b.Height))/(items.Length-1);
   if(spacing<-.001)throw new InvalidDataException("Selected bounds are too tight for non-overlapping equal gaps. Increase spacing or distribute across the slide.");
   double pos=horizontal?bounds.Left:bounds.Top;
   foreach(var x in ordered){move(x.members,horizontal?pos-x.b.Left:0,horizontal?0:pos-x.b.Top);pos+=(horizontal?x.b.Width:x.b.Height)+spacing;}
  }else foreach(var x in items){
   var b=x.b;
   var delta=mode switch{
    ObjectPlacementMode.Left=>(bounds.Left-b.Left,0d),
    ObjectPlacementMode.Center=>(bounds.Left+bounds.Width/2-b.Left-b.Width/2,0d),
    ObjectPlacementMode.Right=>(bounds.Right-b.Right,0d),
    ObjectPlacementMode.Top=>(0d,bounds.Top-b.Top),
    ObjectPlacementMode.Middle=>(0d,bounds.Top+bounds.Height/2-b.Top-b.Height/2),
    ObjectPlacementMode.Bottom=>(0d,bounds.Bottom-b.Bottom),
    _=>throw new InvalidDataException("Unknown object alignment")
   };move(x.members,delta.Item1,delta.Item2);
  }
  var next=scene with{Elements=scene.Elements.Select(e=>moved.GetValueOrDefault(e.Id,e)).ToArray()};Workspace.ValidateScene(next);return next;
 }
 public static Scene Offset(Scene scene,IEnumerable<Guid> ids,double x,double y,bool duplicate){
  var items=ObjectGroups.Expand(scene,ids);ObjectGroups.Editable(items);var selection=items.Select(e=>e.Id).ToHashSet();
  if(!double.IsFinite(x)||!double.IsFinite(y)||Math.Abs(x)>7680||Math.Abs(y)>4320)throw new InvalidDataException("Invalid object offset.");
  var next=scene with{Elements=duplicate?[..scene.Elements,..ObjectGroups.Copy(items).Select(e=>e with{X=e.X+x,Y=e.Y+y})]:scene.Elements.Select(e=>selection.Contains(e.Id)?e with{X=e.X+x,Y=e.Y+y}:e).ToArray()};Workspace.ValidateScene(next);return next;
 }
}