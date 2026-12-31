namespace Studio.Core;
public sealed record MonitorBounds(int X,int Y,int Width,int Height){public bool Valid=>Width>0&&Height>0;}
public sealed record MonitorIdentity(string Device,bool Primary,MonitorBounds Bounds);
public sealed record RoutePlacement(string Device,MonitorBounds Bounds);
/// <summary>An output that had to close, with what is needed to know the same screen again. Hardware is Windows' id for the monitor and its connector.</summary>
public sealed record LostScreen(MonitorIdentity Monitor,string Hardware);
public static class OutputTopology{
 // DISPLAY2 can come back as somebody else's monitor. Reopening in one step needs the
 // same monitor on the same connector, at the same place and size, and nothing on it yet.
 public static bool Returned(LostScreen lost,IEnumerable<LostScreen> present,IEnumerable<string> occupied){
  if(lost.Hardware==""||lost.Monitor.Primary)return false;var same=present.Where(p=>string.Equals(p.Hardware,lost.Hardware,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
  return same.Length==1&&same[0].Monitor==lost.Monitor&&!occupied.Contains(lost.Monitor.Device,StringComparer.OrdinalIgnoreCase);
 }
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