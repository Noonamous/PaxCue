namespace Studio.Core;
public sealed record MonitorBounds(int X,int Y,int Width,int Height){public bool Valid=>Width>0&&Height>0;}
public sealed record MonitorIdentity(string Device,bool Primary,MonitorBounds Bounds);
public sealed record RoutePlacement(string Device,MonitorBounds Bounds);
public static class OutputTopology{
 // Windows display names/rectangles are not hardware serial numbers. On any
 // topology event, physical stage routes are conservatively closed and require
 // explicit reopening; audience routes only survive exact unchanged placement.
 public static bool IsCorrect(MonitorIdentity expected,IEnumerable<MonitorIdentity> displays,RoutePlacement? actual){
  if(expected.Primary||!expected.Bounds.Valid||actual==null)return false;
  var candidates=displays.Where(m=>string.Equals(m.Device,expected.Device,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
  return candidates.Length==1&&!candidates[0].Primary&&candidates[0].Bounds==expected.Bounds&&string.Equals(actual.Device,expected.Device,StringComparison.OrdinalIgnoreCase)&&actual.Bounds==expected.Bounds;
 }
 public static bool CanRetain(MonitorIdentity expected,bool stage,IEnumerable<MonitorIdentity> displays,RoutePlacement? actual,int assignments)=>!stage&&assignments==1&&IsCorrect(expected,displays,actual);
}