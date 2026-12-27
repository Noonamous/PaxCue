namespace Studio.Core;
public sealed record MediaSearchFolder(Guid Id,string Name,string Path,bool Recursive=true,bool Enabled=true){
 public bool Valid {get{try{return Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=100&&LocalPath.Is(Path)&&(LocalPath.Here(Path)?System.IO.Path.GetFullPath(Path):Path).TrimEnd('\\','/').Length>2;}catch{return false;}}}
}
public sealed record MediaScan(string[] Paths,string[] Warnings,bool Truncated);
public static class MediaSearch{
 // Bounded explicit directory scopes, metadata only. No link traversal or
 // drive-root scans; no files copied, modified or opened.
 public static MediaScan Scan(IEnumerable<MediaSearchFolder> folders){
  var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var warnings=new List<string>();int entries=0,dirs=0;bool truncated=false;
  foreach(var folder in folders.Where(f=>f.Enabled)){
   if(!folder.Valid){warnings.Add("Invalid search folder: "+folder.Name);continue;}
   var root=Path.GetFullPath(folder.Path);var queue=new Queue<(string Dir,int Depth)>();queue.Enqueue((root,0));
   while(queue.Count>0){
    if(++dirs>2000||entries>=30000){truncated=true;break;}
    var (directory,depth)=queue.Dequeue();
    try{
     if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0){warnings.Add("Skipped linked folder: "+folder.Name);continue;}
     foreach(var p in Directory.EnumerateFileSystemEntries(directory)){
      if(++entries>30000){truncated=true;break;}
      FileAttributes attrs;try{attrs=File.GetAttributes(p);}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
      if((attrs&FileAttributes.ReparsePoint)!=0)continue;
      if((attrs&FileAttributes.Directory)!=0){if(folder.Recursive&&depth<5)queue.Enqueue((p,depth+1));else if(folder.Recursive)truncated=true;continue;}
      if(Workspace.LocalMedia(p))files.Add(p);
     }
    }catch(IOException){if(depth==0)warnings.Add("Search folder unavailable: "+folder.Name);}catch(UnauthorizedAccessException){if(depth==0)warnings.Add("Search folder inaccessible: "+folder.Name);}
   }
   if(entries>=30000||dirs>2000)break;
  }
  return new(files.OrderBy(Path.GetFileName,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray(),warnings.Distinct().ToArray(),truncated);
 }
}
