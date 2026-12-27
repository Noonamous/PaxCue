namespace Studio.Core;
public static class OutputBatch{
 public static DisplayProfile[] Plan(IEnumerable<DisplayProfile> profiles,IEnumerable<string> available,IEnumerable<string> assigned){
  var displayNames=available.ToHashSet(StringComparer.OrdinalIgnoreCase);var occupied=assigned.ToHashSet(StringComparer.OrdinalIgnoreCase);
  var selected=profiles.Where(p=>p.Enabled&&!string.IsNullOrWhiteSpace(p.Device)).ToArray();
  if(selected.Length==0)throw new InvalidDataException("No enabled profiles assigned to non-primary monitors.");
  if(selected.Select(p=>p.Device).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=selected.Length)throw new InvalidDataException("Duplicate monitor assignment.");
  foreach(var p in selected){if(!displayNames.Contains(p.Device))throw new InvalidDataException("Monitor unavailable: "+p.Name);if(occupied.Contains(p.Device))throw new InvalidDataException("Monitor already open: "+p.Name);}
  return selected;
 }
}
