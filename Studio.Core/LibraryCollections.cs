namespace Studio.Core;
public sealed record LibraryCollection(Guid Id,string Name,Guid[] Presentations);
public static class LibraryCollections{
 public static Presentation[] Filter(Workspace doc,Guid? collection,string query){
  var matches=SearchIndex.Find(doc,query);if(collection==null)return matches;
  var chosen=(doc.LibraryCollections??[]).FirstOrDefault(x=>x.Id==collection);
  return chosen==null?matches:matches.Where(p=>chosen.Presentations.Contains(p.Id)).ToArray();
 }
 public static Workspace Assign(Workspace doc,Guid collection,Guid presentation,bool include){
  if(!doc.Library.Any(p=>p.Id==presentation))throw new InvalidDataException("Presentation not found");
  if(!(doc.LibraryCollections??[]).Any(x=>x.Id==collection))throw new InvalidDataException("Library not found");
  var changed=doc with{LibraryCollections=(doc.LibraryCollections??[]).Select(x=>x.Id==collection?x with{Presentations=include?x.Presentations.Append(presentation).Distinct().ToArray():x.Presentations.Where(id=>id!=presentation).ToArray()}:x).ToArray()};changed.Validate();return changed;
 }
}
