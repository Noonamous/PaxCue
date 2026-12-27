namespace Studio.Core;
/// <summary>Where the app keeps what belongs to the person using it. On Windows that is the folder around the program, as it always was.
/// A Mac app may not write beside itself, so there it is the person's own Application Support folder.</summary>
public static class AppPlaces{
 public static string Home{get;}=OperatingSystem.IsWindows()?Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..")):Make();
 static string Make(){var p=Environment.GetEnvironmentVariable("PRESENTER_STUDIO_HOME") is {Length:>0} set?Path.GetFullPath(set):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","Application Support","Presenter Studio");Directory.CreateDirectory(p);return p;}
 /// <summary>A small program that comes with the app, such as the video encoder.</summary>
 /// <remarks>The Mac app hears its own clips by itself, so its sound recorder is the app's own library.</remarks>
 public static string Helper(string name)=>Path.Combine(AppContext.BaseDirectory,OperatingSystem.IsWindows()?name+".exe":name=="ProcessAudio"?"libPresenterMac.dylib":name);
}
