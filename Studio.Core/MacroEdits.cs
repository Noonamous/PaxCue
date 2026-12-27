namespace Studio.Core;
// Shortcuts and MIDI notes point at a macro by name, so a rename or removal has to carry them along.
public static class MacroEdits{
 public static Workspace Save(Workspace d,string? was,Macro macro){
  macro=macro with{Name=macro.Name.Trim(),Collection=(macro.Collection??"").Trim()};if(macro.Name.Length is 0 or >100)throw new InvalidDataException("Give the macro a name of 1-100 characters.");
  if(d.Macros.Any(m=>m.Name==macro.Name&&m.Name!=was))throw new InvalidDataException("There is already a macro named "+macro.Name+".");
  if(was==null)return d with{Macros=[..d.Macros,macro]};if(d.Macros.All(m=>m.Name!=was))throw new InvalidDataException("That macro no longer exists.");
  return d with{Macros=d.Macros.Select(m=>m.Name==was?macro:m).ToArray(),Shortcuts=d.Shortcuts?.Select(s=>s.Macro==was?s with{Macro=macro.Name}:s).ToArray(),MidiBindings=d.MidiBindings?.Select(b=>b.Macro==was?b with{Macro=macro.Name}:b).ToArray()};
 }
 public static Workspace Remove(Workspace d,string name)=>d with{Macros=d.Macros.Where(m=>m.Name!=name).ToArray(),Shortcuts=d.Shortcuts?.Where(s=>!(s.Command=="macro"&&s.Macro==name)).ToArray(),MidiBindings=d.MidiBindings?.Where(b=>!(b.Command=="macro"&&b.Macro==name)).ToArray()};
 public static Workspace Move(Workspace d,string name,int by){var list=d.Macros.ToList();int from=list.FindIndex(m=>m.Name==name),to=from+by;if(from<0||to<0||to>=list.Count)return d;var m=list[from];list.RemoveAt(from);list.Insert(to,m);return d with{Macros=list.ToArray()};}
}
