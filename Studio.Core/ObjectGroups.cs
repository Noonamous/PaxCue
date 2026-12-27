namespace Studio.Core;
// Editor-only metadata, never a rendering or live-output permission.
public static class ObjectGroups{
 public static Element[] Expand(Scene scene,IEnumerable<Guid> ids){
  var requested=ids.ToHashSet();var members=scene.Elements.Where(e=>requested.Contains(e.Id)).ToArray();
  if(members.Length!=requested.Count||members.Length==0)throw new InvalidDataException("Choose existing objects.");
  var groups=members.Where(e=>e.ObjectGroup.HasValue).Select(e=>e.ObjectGroup!.Value).ToHashSet();
  return scene.Elements.Where(e=>requested.Contains(e.Id)||e.ObjectGroup is Guid g&&groups.Contains(g)).ToArray();
 }
 public static void Editable(IEnumerable<Element> items){if(items.Any(e=>e.Locked))throw new InvalidOperationException("Unlock selected objects before editing.");}
 public static Scene Mark(Scene scene,IEnumerable<Guid> ids,string operation){
  var items=Expand(scene,ids);var selection=items.Select(e=>e.Id).ToHashSet();Guid? group=null;
  if(operation is "Group" or "Ungroup"){Editable(items);if(operation=="Group"){if(items.Length<2)throw new InvalidOperationException("Select at least two objects.");group=Guid.NewGuid();}}
  var next=scene with{Elements=scene.Elements.Select(e=>!selection.Contains(e.Id)?e:operation switch{
   "Group" or "Ungroup"=>e with{ObjectGroup=group},"Lock"=>e with{Locked=true},"Unlock"=>e with{Locked=false},_=>throw new InvalidDataException("Unknown object operation")
  }).ToArray()};Workspace.ValidateScene(next);return next;
 }
 public static Element[] Copy(IEnumerable<Element> elements){
  var groups=new Dictionary<Guid,Guid>();Guid? map(Guid? id){if(id is not Guid key)return null;if(!groups.TryGetValue(key,out var value))groups[key]=value=Guid.NewGuid();return value;}
  return elements.Select(e=>e with{Id=Guid.NewGuid(),ObjectGroup=map(e.ObjectGroup)}).ToArray();
 }
 public static Scene Move(Scene scene,Guid id,double dx,double dy,bool snap){
  var items=Expand(scene,[id]);Editable(items);if(!double.IsFinite(dx)||!double.IsFinite(dy))throw new InvalidDataException("Invalid move offset.");
  if(items.Length==1){var moved=SceneAuthor.Move(items[0],dx,dy,snap);return scene with{Elements=scene.Elements.Select(e=>e.Id==id?moved:e).ToArray()};}
  // Snap the selected anchor once, preserving all member offsets. Bound the group using its union.
  var anchor=items.Single(e=>e.Id==id);double q(double v)=>snap?Math.Round(v/16)*16:v;
  dx=q(anchor.X+dx)-anchor.X;dy=q(anchor.Y+dy)-anchor.Y;
  var left=items.Min(e=>e.X);var right=items.Max(e=>e.X+e.W);var top=items.Min(e=>e.Y);var bottom=items.Max(e=>e.Y+e.H);
  dx=Math.Clamp(dx,Math.Min(0,32-right),Math.Max(0,1888-left));dy=Math.Clamp(dy,Math.Min(0,32-bottom),Math.Max(0,1048-top));
  var set=items.Select(e=>e.Id).ToHashSet();return scene with{Elements=scene.Elements.Select(e=>set.Contains(e.Id)?e with{X=e.X+dx,Y=e.Y+dy}:e).ToArray()};
 }
}