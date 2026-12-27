namespace Studio.Core;
public sealed class SceneAuthor{
 Scene current;readonly Stack<Scene> undo=new(),redo=new();
 public Scene Current=>current;
 public SceneAuthor(Scene initial){Workspace.ValidateScene(initial);current=initial;}
 public void Commit(Scene next){Workspace.ValidateScene(next);if(ReferenceEquals(current,next))return;undo.Push(current);redo.Clear();current=next;}
 public void Change(Element e){var before=Get(e.Id);ObjectGroups.Editable([before]);if(before.ObjectGroup!=e.ObjectGroup||before.Locked!=e.Locked)throw new InvalidOperationException("Use group/lock controls.");if(before.ObjectGroup.HasValue&&(before.X!=e.X||before.Y!=e.Y||before.W!=e.W||before.H!=e.H||before.Rotation!=e.Rotation))throw new InvalidOperationException("Ungroup before changing individual geometry.");Commit(current with{Elements=current.Elements.Select(x=>x.Id==e.Id?e:x).ToArray()});}
 public Element Get(Guid id)=>current.Elements.Single(x=>x.Id==id);
 public void Add(Element e)=>Commit(current with{Elements=[..current.Elements,e]});
 public void Delete(Guid id){var items=ObjectGroups.Expand(current,[id]);ObjectGroups.Editable(items);var ids=items.Select(e=>e.Id).ToHashSet();Commit(current with{Elements=current.Elements.Where(x=>!ids.Contains(x.Id)).ToArray()});}
 public void Duplicate(Guid id)=>Commit(ObjectPlacement.Offset(current,[id],32,32,true));
 public void Reorder(Guid id,int direction){var e=Get(id);ObjectGroups.Editable([e]);if(e.ObjectGroup.HasValue)throw new InvalidOperationException("Ungroup to reorder individual layers.");var a=current.Elements.ToList();var i=a.FindIndex(x=>x.Id==id);var j=i+direction;if(i<0||j<0||j>=a.Count)return;if(a[j].Locked||a[j].ObjectGroup.HasValue)throw new InvalidOperationException("Unlock or ungroup the adjacent layer before reordering.");(a[i],a[j])=(a[j],a[i]);Commit(current with{Elements=a.ToArray()});}
 public bool Undo(){if(undo.Count==0)return false;redo.Push(current);current=undo.Pop();return true;}
 public bool Redo(){if(redo.Count==0)return false;undo.Push(current);current=redo.Pop();return true;}
 public static Element Move(Element e,double dx,double dy,bool snap)=>e with{X=Quant(Math.Clamp(e.X+dx,-e.W+32,1888),snap),Y=Quant(Math.Clamp(e.Y+dy,-e.H+32,1048),snap)};
 public static Element Resize(Element e,double dx,double dy,bool snap)=>e with{W=Math.Max(32,Quant(Math.Clamp(e.W+dx,32,3840),snap)),H=Math.Max(32,Quant(Math.Clamp(e.H+dy,32,2160),snap))};
 static double Quant(double n,bool snap)=>snap?Math.Round(n/16)*16:n;
 public static Scene ApplyTheme(Scene s,Theme t)=>s with{Background=t.ApplyBackground?t.Background:s.Background,BackgroundEffect=t.ApplyBackground?t.BackgroundEffect:s.BackgroundEffect,Elements=s.Elements.Select(e=>e.Type==ShapeType.Text&&!e.Locked?e with{Color=t.Color,Font=t.Font,Size=t.Size,Align=t.Align,Bold=t.Bold,Italic=t.Italic,GradientEnd=t.GradientEnd,Decoration=t.Decoration}:e).ToArray()};
}