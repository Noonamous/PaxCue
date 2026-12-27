namespace Studio.Core;
/// <summary>Decides whether a saved file path is a full path on a computer's own drive. The answer is the same on Windows and on a Mac, so a
/// workspace made on one opens on the other; its media then shows as missing and can be relinked.</summary>
public static class LocalPath{
 public static bool Windows(string? p)=>p is {Length:>=3}&&char.IsAsciiLetter(p[0])&&p[1]==':'&&p[2] is '\\' or '/';
 /// <summary>A path from a Mac. Two slashes at the start mean a network place, which is refused like a Windows share.</summary>
 public static bool Mac(string? p)=>p is {Length:>=2}&&p[0]=='/'&&p[1] is not ('/' or '\\');
 public static bool Is(string? p)=>(Windows(p)||Mac(p))&&!p!.Contains('\0');
 /// <summary>True only for a path this computer itself could open.</summary>
 public static bool Here(string? p)=>OperatingSystem.IsWindows()?Windows(p):Mac(p)&&!p!.Contains('\0');
 /// <summary>False for USB, network and other drives that can disappear.</summary>
 public static bool Fixed(string p)=>OperatingSystem.IsWindows()?new DriveInfo(Path.GetPathRoot(p)!).DriveType==DriveType.Fixed:!p.StartsWith("/Volumes/",StringComparison.Ordinal);
}
