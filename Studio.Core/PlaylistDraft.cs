namespace Studio.Core;
public static class PlaylistDraft{
 // insertionIndex counts entries, not section headers, so callers that predate sections keep working.
 static int Line(Playlist p,int insertionIndex){
  var lines=ServicePlanner.Lines(p);if(insertionIndex>=p.Entries.Length)return lines.Length;
  var id=p.Entries[Math.Max(0,insertionIndex)].Id;return Array.FindIndex(lines,l=>l.Entry?.Id==id);
 }
 public static Playlist Move(Playlist p,Guid id,int insertionIndex){
  if(!string.IsNullOrWhiteSpace(p.SmartQuery))throw new InvalidOperationException("Freeze a smart playlist before reordering.");
  if(p.Entries.All(x=>x.Id!=id))throw new InvalidDataException("Playlist entry not found");
  return ServicePlanner.Move(p,[id],Line(p,insertionIndex));
 }
 public static Playlist Insert(Playlist p,Presentation presentation,int insertionIndex){
  if(!string.IsNullOrWhiteSpace(p.SmartQuery))throw new InvalidOperationException("Freeze a smart playlist before editing.");
  return ServicePlanner.Insert(p,[presentation],Line(p,insertionIndex));
 }
}
