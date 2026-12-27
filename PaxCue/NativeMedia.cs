using System.IO;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Finds the pictures, videos and sounds a ProPresenter file refers to: inside the same archive, beside the file, or where it says they are on this computer. It never opens a network address.</summary>
internal sealed class NativeMedia(NativeArchive? archive,string? folder,string? beside,IReadOnlyDictionary<string,string>? links=null){
 const long MaxFile=2_000_000_000,MaxTotal=8_000_000_000;readonly Dictionary<string,string?> known=new(StringComparer.OrdinalIgnoreCase);readonly List<string> missing=[],unsupported=[];long total;
 public static bool IsImage(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp";
 public static bool IsAudio(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".mp3" or ".m4a" or ".wma";
 static bool Supported(string path)=>Workspace.LocalMedia(@"C:\x"+Path.GetExtension(path));
 /// <summary>The path text in a native file address, decoded, or an empty string.</summary>
 public static string Name(NativeImport.Wire? url){
  if(url==null)return "";var local=url.Msg(4)?.Str(2)??"";if(local!="")return local;var outside=url.Msg(5)?.Str(3)??"";if(outside!="")return outside;
  var text=url.Str(1);if(text=="")text=url.Str(2);if(text.StartsWith("file:",StringComparison.OrdinalIgnoreCase)){text=text[5..].TrimStart('/');try{text=Uri.UnescapeDataString(text);}catch(UriFormatException){}}return text;
 }
 public string? Find(NativeImport.Wire? url){
  var name=Name(url);if(name==""){if(url!=null)Miss("a file without a name");return null;}
  var key=(url!.Msg(4)?.Int(1)??0)+"|"+name;string leaf=Path.GetFileName(name.Replace('\\','/').TrimEnd('/'));string? found=null;if(known.TryGetValue(key,out var was)){if(was==null)(Supported(leaf)?missing:unsupported).Add(leaf);return was;}
  if(!Supported(leaf))unsupported.Add(leaf);else{found=FromArchive(name,leaf)??OnDisk(url,name)??links?.GetValueOrDefault(leaf);if(found==null)Miss(leaf);}
  return known[key]=found;
 }
 /// <summary>For files that only give a path: inside the same archive, beside the file, or at that place on this computer.</summary>
 public string? FindFile(string name){
  string leaf=Path.GetFileName(name.Replace('\\','/').TrimEnd('/'));if(leaf=="")return null;if(known.TryGetValue(name,out var was)){if(was==null)(Supported(leaf)?missing:unsupported).Add(leaf);return was;}if(!Supported(leaf)){unsupported.Add(leaf);return known[name]=null;}
  var found=FromArchive(name,leaf);if(found==null&&beside!=null&&File.Exists(Path.Combine(beside,leaf)))found=Path.Combine(beside,leaf);if(found==null&&Workspace.LocalMedia(name)&&File.Exists(name))found=name;found??=links?.GetValueOrDefault(leaf);if(found==null)Miss(leaf);return known[name]=found;
 }
 void Miss(string name){if(!missing.Contains(name))missing.Add(name);}
 string? FromArchive(string name,string leaf){
  if(archive==null)return null;static string clean(string s)=>s.Replace('\\','/').TrimStart('/');var wanted=clean(name);
  var same=archive.Items.Where(i=>Path.GetFileName(clean(i.Name)).Equals(leaf,StringComparison.OrdinalIgnoreCase)).ToArray();
  // Two different files can share a name. Take the one whose whole path matches, or none.
  var item=same.Length==1?same[0]:same.Where(i=>("/"+clean(i.Name)).EndsWith("/"+wanted,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray() is [var only]?only:null;if(item==null)return null;
  if(folder==null)return null;if(item.Length<1||item.Length>MaxFile||(total+=item.Length)>MaxTotal)throw new InvalidDataException($"{leaf} is empty, or the pictures and videos in this file are too large to bring in at once.");
  Directory.CreateDirectory(folder);if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace<item.Length+500_000_000)throw new IOException("There is not enough free disk space for the pictures and videos in this file.");
  var safe=string.Concat(leaf.Select(c=>char.IsControl(c)||Path.GetInvalidFileNameChars().Contains(c)?'_':c)).TrimStart('.');if(Path.GetFileNameWithoutExtension(safe).Length>100)safe=safe[..100]+Path.GetExtension(safe);
  var stem=Path.GetFileNameWithoutExtension(safe);var target=Path.Combine(folder,safe);for(int n=2;File.Exists(target);n++)target=Path.Combine(folder,$"{stem} ({n}){Path.GetExtension(safe)}");
  var partial=target+".partial";try{using(var output=File.Create(partial))archive.Copy(item,output);File.Move(partial,target);}finally{if(File.Exists(partial))File.Delete(partial);}
  return target;
 }
 string? OnDisk(NativeImport.Wire url,string name){
  static string? under(string? root,string relative){
   if(string.IsNullOrEmpty(root))return null;try{var full=Path.GetFullPath(Path.Combine(root,relative.TrimStart('/','\\')));return full.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Workspace.LocalMedia(full)&&File.Exists(full)?full:null;}catch(Exception e) when(e is ArgumentException or NotSupportedException or IOException){return null;}
  }
  static string special(Environment.SpecialFolder f)=>Environment.GetFolderPath(f);var home=special(Environment.SpecialFolder.UserProfile);
  if(url.Msg(4) is NativeImport.Wire local)return local.Int(1) switch{
   2=>under(home,name),3=>under(special(Environment.SpecialFolder.MyDocuments),name),4=>under(Path.Combine(home,"Downloads"),name),5=>under(special(Environment.SpecialFolder.MyMusic),name),6=>under(special(Environment.SpecialFolder.MyPictures),name),7=>under(special(Environment.SpecialFolder.MyVideos),name),
   9=>under(special(Environment.SpecialFolder.CommonDocuments),name),10=>under(Path.Combine(special(Environment.SpecialFolder.MyDocuments),"ProPresenter"),name),11=>under(special(Environment.SpecialFolder.DesktopDirectory),name),12=>under(beside,name),_=>null}??Direct(url);
  return Direct(url);
 }
 static string? Direct(NativeImport.Wire url){
  var text=url.Str(1);if(text.StartsWith("file:",StringComparison.OrdinalIgnoreCase)){if(!Uri.TryCreate(text,UriKind.Absolute,out var u)||!u.IsFile||u.IsUnc)return null;text=u.LocalPath;}
  return Workspace.LocalMedia(text)&&File.Exists(text)?text:null;
 }
 /// <summary>Adds one line about files that were not found and clears the list, so each song reports its own.</summary>
 public void Report(ISet<string> notes){
  static string some(List<string> l)=>l.Distinct().ToArray() is var a?string.Join(", ",a.Take(6))+(a.Length>6?$" and {a.Length-6} more":""):"";
  if(missing.Count>0)notes.Add("Not found on this computer or in the file: "+some(missing)+".");if(unsupported.Count>0)notes.Add("File types we cannot play: "+some(unsupported)+".");missing.Clear();unsupported.Clear();
 }
}
