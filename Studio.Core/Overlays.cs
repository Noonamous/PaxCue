namespace Studio.Core;
/// <summary>A prop, message or announcement that is up now. Several can share a layer; each may take itself down.</summary>
public sealed record ActiveOverlay(Guid Id,string Name,Plane Layer,Scene Visual,DateTimeOffset? Until=null);
/// <summary>A cue asked to start or stop a recording or stream. The window decides whether that was allowed this session.</summary>
public sealed record CaptureRequest(long Serial,ActionKind Kind);
public static class OverlayStack{
 static Guid Unique(Guid overlay,Guid element){var a=overlay.ToByteArray();var b=element.ToByteArray();for(int i=0;i<16;i++)a[i]=(byte)(a[i]*31^b[i]);return new(a);}
 /// <summary>One scene for a layer. Only the newest overlay plays its entrance; the ones already up stay still.</summary>
 public static Scene? Compose(IEnumerable<ActiveOverlay> active,Plane layer,Guid? arriving){
  var list=active.Where(o=>o.Layer==layer).ToArray();if(list.Length==0)return null;var used=new HashSet<Guid>();var elements=new List<Element>();
  foreach(var o in list)foreach(var e in o.Visual.Elements){var x=o.Id==arriving||e.Animation is "None" or "Scroll"?e:e with{Animation="None"};if(!used.Add(x.Id)){x=x with{Id=Unique(o.Id,x.Id)};if(!used.Add(x.Id))x=x with{Id=Guid.NewGuid()};}elements.Add(x);}
  if(elements.Count>400)throw new InvalidDataException("Too many objects are up on that layer. Take one down first.");
  var back=list.Select(o=>o.Visual).FirstOrDefault(v=>v.Background!="#00000000");return new(string.Join(" + ",list.Select(o=>o.Name)),elements.ToArray(),back?.Background??"#00000000",back?.BackgroundEffect);
 }
}
