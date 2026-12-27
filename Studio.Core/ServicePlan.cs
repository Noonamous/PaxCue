namespace Studio.Core;
public sealed record PlanRow(string Title,string Ccli,string[] Sequence,string Notes);
public sealed record PlanPreview(Workspace Workspace,Playlist Playlist,string[] Warnings);
public static class ServicePlan{
 public static PlanRow[] Read(TextReader reader){
  var header=reader.ReadLine()?.TrimStart('\uFEFF').Split('\t')??[];
  if(header.Length!=4||!header.SequenceEqual(new[]{"Title","CCLI","Sequence","Notes"},StringComparer.OrdinalIgnoreCase))throw new InvalidDataException("Expected tab-separated Title, CCLI, Sequence, Notes header.");
  var rows=new List<PlanRow>();int total=0;while(reader.ReadLine() is string line){
   total+=line.Length;if(total>1_000_000||rows.Count>=500)throw new InvalidDataException("Service plan exceeds limit");if(string.IsNullOrWhiteSpace(line))continue;
   var cells=line.Split('\t');if(cells.Length!=4||string.IsNullOrWhiteSpace(cells[0]))throw new InvalidDataException("Every row requires four tab-separated fields and a title.");
   var seq=cells[2].Split('|',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);if(seq.Length>100||cells.Any(x=>x.Length>2000))throw new InvalidDataException("A plan row is too long.");
   rows.Add(new(cells[0].Trim(),cells[1].Trim(),seq,cells[3]));
  }if(rows.Count==0)throw new InvalidDataException("Empty service plan");return rows.ToArray();
 }
 public static PlanPreview Prepare(Workspace doc,string title,PlanRow[] rows){
  var library=doc.Library.ToList();var entries=new List<Entry>();var warnings=new List<string>();
  foreach(var row in rows){
   var matches=library.Where(p=>row.Ccli!=""?string.Equals(p.Metadata?.Ccli,row.Ccli,StringComparison.OrdinalIgnoreCase):string.Equals(p.Title,row.Title,StringComparison.OrdinalIgnoreCase)).ToArray();
   if(matches.Length>1)throw new InvalidDataException("Ambiguous local song: "+row.Title+". Resolve duplicate titles or provide a unique CCLI identifier.");
   Presentation p;
   if(matches.Length==0){
    if(row.Sequence.Length>0)throw new InvalidDataException("Missing song with explicit sequence: "+row.Title+". Import this song first.");
    // A placeholder deliberately takes a transparent blank cue instead of putting a private plan note on the audience screen.
    var c=new Cue(Guid.NewGuid(),"Unlinked service item",new Scene("Blank placeholder",[]),[],row.Notes);p=new(Guid.NewGuid(),row.Title,[c],[new(Guid.NewGuid(),"Unlinked service item","#D19B43",[c.Id])],[],row.Ccli==""?null:new SongMetadata(Ccli:row.Ccli));
    library.Add(p);warnings.Add("Blank placeholder: "+row.Title);
   }else p=matches[0];
   Guid? arrangement=null;
   if(row.Sequence.Length>0){
    var seq=row.Sequence.Select(s=>{var gs=p.Groups.Where(g=>g.Name.Equals(s,StringComparison.OrdinalIgnoreCase)).ToArray();if(gs.Length!=1)throw new InvalidDataException("Missing or ambiguous section "+s+" in "+p.Title);return gs[0].Id;}).ToArray();
    var existing=p.Arrangements.FirstOrDefault(a=>a.GroupIds.SequenceEqual(seq));if(existing!=null)arrangement=existing.Id;
    else{var a=new Arrangement(Guid.NewGuid(),"Service plan "+title,seq);var index=library.FindIndex(x=>x.Id==p.Id);p=p with{Arrangements=[..p.Arrangements,a]};library[index]=p;arrangement=a.Id;}
   }else arrangement=p.Arrangements.FirstOrDefault()?.Id;
   if(matches.Length==1&&!string.IsNullOrWhiteSpace(row.Notes))warnings.Add("Plan notes not added to existing song: "+row.Title);
   entries.Add(new(Guid.NewGuid(),p.Id,arrangement));
  }
  var playlist=new Playlist(Guid.NewGuid(),title,entries.ToArray());var workspace=doc with{Library=library.ToArray(),Playlists=[..doc.Playlists,playlist]};workspace.Validate();return new(workspace,playlist,warnings.ToArray());
 }
}
