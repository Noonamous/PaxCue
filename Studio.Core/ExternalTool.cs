namespace Studio.Core;
/// <summary>Names and usual places of the optional separate tools (FFmpeg, Poppler) on Windows and on a Mac.</summary>
public static class ExternalTool{
 public static string FileName(string tool)=>OperatingSystem.IsWindows()?tool+".exe":tool;
 public static bool Is(string? path,string tool)=>Path.GetFileName(path??"").Equals(FileName(tool),StringComparison.OrdinalIgnoreCase);
 /// <summary>The other tool of a pair, which has to sit in the same folder.</summary>
 public static string Beside(string path,string tool)=>Path.Combine(Path.GetDirectoryName(path)!,FileName(tool));
 /// <summary>An app opened from the Dock does not see the Terminal's PATH, so a Mac also looks where the common installers put tools.</summary>
 public static IEnumerable<string> Folders(){
  if(OperatingSystem.IsMacOS())yield return AppContext.BaseDirectory;
  foreach(var part in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)){var p=part.Trim('"');if(!string.IsNullOrWhiteSpace(p)&&Path.IsPathFullyQualified(p))yield return p;}
  if(OperatingSystem.IsMacOS())foreach(var p in new[]{"/opt/homebrew/bin","/usr/local/bin","/opt/local/bin"})yield return p;
 }
 public static string? Find(string tool,params string[] companions){
  foreach(var folder in Folders())try{var p=Path.Combine(folder,FileName(tool));if(File.Exists(p)&&companions.All(c=>File.Exists(Beside(p,c))))return p;}catch{}
  return null;
 }
}
