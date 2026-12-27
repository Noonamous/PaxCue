using System.IO;

namespace PresenterStudio;

// The release runner passes an opaque id, never an arbitrary filesystem path.
// Only test artifacts go into this directory. Runtime helpers and supplied
// inputs still resolve beside the actual operator binary and the test assets.
// Existing stand-alone --verify commands retain their original output location.
internal static class VerificationFiles{
 internal static readonly string Folder=SelectFolder();
 static string SelectFolder(){
  var args=Environment.GetCommandLineArgs();
  const string key="--evidence-id=";
  var arg=args.FirstOrDefault(x=>x.StartsWith(key,StringComparison.Ordinal));
  if(!args.Contains("--verify")||arg==null)return AppContext.BaseDirectory;
  if(!Guid.TryParseExact(arg[key.Length..],"N",out var id)||id==Guid.Empty)throw new ArgumentException("Expected a fresh verification ID");
  var dir=Path.Combine(AppContext.BaseDirectory,"rehearsal-"+id.ToString("N"));
  if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("A verification ID cannot be reused");
  var actual=Directory.CreateDirectory(dir);
  if((actual.Attributes&FileAttributes.ReparsePoint)!=0||actual.EnumerateFileSystemInfos().Any())
   throw new IOException("Use a new local verification folder");
  return actual.FullName;
 }
}
