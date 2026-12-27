namespace Studio.Core;
public sealed record RelinkMatch(string Missing,string[] Candidates);
public static class MediaRelink{
 public static RelinkMatch[] Find(Workspace d,IEnumerable<string> supplied){
  var paths=supplied.Where(Workspace.LocalMedia).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).Take(30000).ToArray();
  var byName=paths.GroupBy(Path.GetFileName,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key!,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
  return WorkspacePackage.AssetPaths(d).Where(x=>!File.Exists(x)).Select(x=>new RelinkMatch(x,byName.GetValueOrDefault(Path.GetFileName(x),[]))).ToArray();
 }
 public static Workspace Apply(Workspace d,IReadOnlyDictionary<string,string> requested){
  var existing=WorkspacePackage.AssetPaths(d).ToHashSet(StringComparer.OrdinalIgnoreCase);var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var (old,dest) in requested){
   if(!existing.Contains(old)||File.Exists(old)||!Workspace.LocalMedia(dest)||!File.Exists(dest)||!string.Equals(Path.GetExtension(old),Path.GetExtension(dest),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Relink requires a missing referenced file and existing same-format replacement.");
   map.Add(old,dest);
  }
  // Reject conflating two distinct lost sources automatically; operator can resolve separately if necessary.
  if(map.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=map.Count)throw new InvalidDataException("Two different missing media references point to the same replacement.");
  var changed=WorkspacePackage.RewriteAssets(d,p=>map.GetValueOrDefault(p,p));changed.Validate();return changed;
 }
}
