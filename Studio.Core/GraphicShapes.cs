namespace Studio.Core;
public static class GraphicShapes{
 public static ShapeType[] Types=>[ShapeType.Rectangle,ShapeType.Ellipse,ShapeType.Triangle,ShapeType.Diamond,ShapeType.Arrow,ShapeType.Star];
 public static bool IsGraphic(ShapeType type)=>type is ShapeType.Rectangle or ShapeType.Ellipse or ShapeType.Triangle or ShapeType.Diamond or ShapeType.Arrow or ShapeType.Star;
 public static bool HasFill(ShapeType type)=>IsGraphic(type)||type==ShapeType.Path;
 public static string Preset(ShapeType type)=>type switch{ShapeType.Ellipse=>"ellipse",ShapeType.Triangle=>"triangle",ShapeType.Diamond=>"diamond",ShapeType.Arrow=>"rightArrow",ShapeType.Star=>"star5",_=>"rect"};
 public static ShapeType FromPreset(string? name)=>name switch{"ellipse"=>ShapeType.Ellipse,"triangle"=>ShapeType.Triangle,"diamond"=>ShapeType.Diamond,"rightArrow"=>ShapeType.Arrow,"star5"=>ShapeType.Star,_=>ShapeType.Rectangle};
 public static (double X,double Y)[] Polygon(ShapeType type)=>type switch{
  ShapeType.Triangle=>[(.5,0),(1,1),(0,1)],
  ShapeType.Diamond=>[(.5,0),(1,.5),(.5,1),(0,.5)],
  ShapeType.Arrow=>[(0,.25),(.57,.25),(.57,0),(1,.5),(.57,1),(.57,.75),(0,.75)],
  ShapeType.Star=>Enumerable.Range(0,10).Select(i=>{double t=-Math.PI/2+i*Math.PI/5,r=i%2==0?.5:.21;return(.5+Math.Cos(t)*r,.5+Math.Sin(t)*r);}).ToArray(),
  _=>[]
 };
}
