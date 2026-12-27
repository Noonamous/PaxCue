using System.Text.Json;
namespace Studio.Core;
public sealed record SongUse(DateOnly Day,string Title,string Ccli,string Author);
/// <summary>A local list of which songs were shown on which day, for copyright reporting. Kept on this computer only.</summary>
public static class SongUsage{
 public static SongUse[] Add(SongUse[] list,SongUse use)=>use.Ccli.Trim()==""||list.Any(x=>x.Day==use.Day&&x.Ccli==use.Ccli)?list:[..list.TakeLast(19_999),use];
 public static SongUse[] Read(string path){try{return File.Exists(path)&&new FileInfo(path).Length<8_000_000?JsonSerializer.Deserialize<SongUse[]>(File.ReadAllBytes(path))??[]:[];}catch(JsonException){return [];}}
 public static void Write(string path,SongUse[] list){Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+".writing";File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(list));File.Move(temp,path,true);}
 static string Q(string v)=>"\""+(v.Length>0&&"=+-@\t\r".Contains(v[0])?"'":"")+v.Replace("\"","\"\"")+"\"";
 public static string Report(IEnumerable<SongUse> list,DateOnly from,DateOnly to)=>"CCLI song number,Title,Author,Services,Dates\r\n"+string.Concat(list.Where(x=>x.Day>=from&&x.Day<=to).GroupBy(x=>x.Ccli).OrderBy(g=>g.First().Title).Select(g=>string.Join(",",Q(g.Key),Q(g.Last().Title),Q(g.Last().Author),g.Count(),Q(string.Join("; ",g.Select(x=>x.Day.ToString("yyyy-MM-dd")).Order())))+"\r\n"));
}
public static class MediaCleanup{
 public sealed record Unused(string Path,long Bytes);
 /// <summary>Files Presenter Studio copied in itself that none of these workspaces mention. Files elsewhere are never listed.</summary>
 public static Unused[] Find(string folder,IEnumerable<string> workspaceTexts){
  if(!Directory.Exists(folder))return [];var used=string.Join("\n",workspaceTexts);folder=Path.GetFullPath(folder);
  return Directory.EnumerateFiles(folder,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System}).Take(50_000).Where(f=>{var tail=Path.GetRelativePath(folder,f);var json=JsonSerializer.Serialize(tail).Trim('"');return !used.Contains(json,StringComparison.OrdinalIgnoreCase)&&!used.Contains(tail.Replace('\\','/'),StringComparison.OrdinalIgnoreCase);}).Select(f=>new Unused(f,new FileInfo(f).Length)).OrderByDescending(f=>f.Bytes).ToArray();
 }
}
