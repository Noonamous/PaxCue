#if !MAC
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;

// The executable is a local choice. A show cannot supply a path, permission,
// probe arguments or a destination to the setup workflow.
internal static class StreamingEncoder{
 internal const string DownloadPage="https://ffmpeg.org/download.html";
 internal const string LocalOnly="Choose ffmpeg.exe on a local drive. Extract the ZIP first.";
 internal const string NotFound="No copy found. Extract the ZIP, then browse to bin\\ffmpeg.exe.";
 internal const string Ambiguous="Several copies found. Browse to the one you trust.";
 internal const string Changed="FFmpeg was moved or replaced. Browse to a trusted copy and check it again.";
 internal const string Failed="FFmpeg could not run. Extract the entire ZIP and select bin\\ffmpeg.exe.";
 internal const string Incomplete="This build needs libx264, AAC and a streaming protocol. Try the Windows essentials build.";
 internal const string Timeout="FFmpeg did not respond. Try again or choose a new copy.";
 internal const string SaveFailed="Could not save the encoder. Check that the Preferences folder is writable.";
 internal const string Saved="Selected on this PC",Found="Found on this PC",Missing="Setup needed";
 internal sealed record Choice(string Path,string? Digest=null,string Source=Found,string? Problem=null){
  internal bool Available=>Path.Length>0&&Problem==null;
 }
 internal sealed record Checked(string Path,string Digest,string[] Outputs){
  internal string Description=>MainWindow.T("FFmpeg is ready")+"   ·   "+string.Join(" / ",Outputs.Select(x=>x=="srt"?MainWindow.T(ExperimentalSrt.Label):x.ToUpperInvariant()));
 }
 sealed record Preference(string Path,string Digest);
 // A portable Preferences folder can move to a different Windows account.
 // A copied or edited preference must not authorize a binary on that PC.
 static readonly byte[] Purpose=Encoding.UTF8.GetBytes("PaxCue.StreamingEncoder.v1");
 internal static readonly Choice Empty=new("",null,Missing);

 // Reject relative paths, alternate streams, shares, removable drives and links
 // before testing the executable. Avoid probing network PATH entries at startup.
 internal static bool Local(string path){
  try{
   if(!LocalPath.Windows(path)||path.AsSpan(2).Contains(':')||!LocalPath.Fixed(path))return false;
   var part=Path.GetPathRoot(path)!;
   foreach(var name in Path.GetFullPath(path)[part.Length..].Split(Path.DirectorySeparatorChar,StringSplitOptions.RemoveEmptyEntries)){
    part=Path.Combine(part,name);
    if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)return false;
   }
   return true;
  }catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException){return false;}
 }
 internal static Choice Select(string path){
  if(!ExternalTool.Is(path,"ffmpeg")||!Local(path)||!File.Exists(path))return Empty with{Problem=LocalOnly};
  return new(Path.GetFullPath(path));
 }
 internal static Choice Automatic(string home){
  var path=FfmpegLocator.Find(home,Local);
  // A local discovery is only a suggestion, even beside the executable.
  // Only the operator's checked, saved preference can skip the setup guide.
  return path==null?Empty:Select(path);
 }
 internal static string Downloads=>Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")??"","Downloads");
 // Only the Find button checks the standard release ZIP extraction layouts.
 // Never walk unrelated folders, run discoveries or choose between versions.
 internal static Choice FromDownloads(string root){
  var missing=Empty with{Problem=NotFound};
  if(!Local(root))return missing;
  try{
   var locations=new[]{root,Path.Combine(root,"ffmpeg-release-essentials")};
   var entries=new EnumerationOptions{RecurseSubdirectories=false,IgnoreInaccessible=true,
    AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System};
   var candidates=locations.Where(Local)
    .SelectMany(parent=>Directory.EnumerateDirectories(parent,"ffmpeg-*-essentials_build",entries))
    .Take(17).ToArray();
   if(candidates.Length>16)return Empty with{Problem=Ambiguous};
   var builds=candidates.Select(folder=>Select(Path.Combine(folder,"bin","ffmpeg.exe")))
    .Where(choice=>choice.Available).Take(2).ToArray();
   return builds.Length switch{0=>missing,1=>builds[0],_=>Empty with{Problem=Ambiguous}};
  }catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException){return missing;}
 }
 internal static Choice Detect(string file,string home){
  if(!File.Exists(file))return Automatic(home);
  try{
   if(Local(file)&&new FileInfo(file).Length is >0 and <=8192){
    var plain=ProtectedData.Unprotect(File.ReadAllBytes(file),Purpose,DataProtectionScope.CurrentUser);
    var p=JsonSerializer.Deserialize<Preference>(plain);
    if(p is {Path.Length:>0,Digest.Length:64}&&p.Digest.All(char.IsAsciiHexDigit)&&Select(p.Path) is {Available:true} choice)
     return choice with{Digest=p.Digest,Source=Saved};
   }
  }catch(Exception e) when(e is IOException or JsonException or ArgumentException or UnauthorizedAccessException or CryptographicException){}
  return Empty with{Problem=Changed};
 }
 internal static void Remember(string file,Checked encoder){
  string? temp=null;
  try{
   var parent=Directory.CreateDirectory(Path.GetDirectoryName(file)!).FullName;
   if(!Local(parent)||File.Exists(file)&&!Local(file))throw new IOException();
   var plain=JsonSerializer.SerializeToUtf8Bytes(new Preference(encoder.Path,encoder.Digest));
   var data=ProtectedData.Protect(plain,Purpose,DataProtectionScope.CurrentUser);
   if(data.Length>8192)throw new IOException();
   var pending=file+"."+Guid.NewGuid().ToString("N")+".writing";
   using(var writer=File.Open(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    temp=pending;writer.Write(data);writer.Flush(true);
   }
   File.Move(temp,file,true);temp=null;
  }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException){throw new IOException(SaveFailed);}
  finally{if(temp!=null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }

 // Block replacement while matching the file and starting the process.
 internal static async Task<FileStream> HoldAsync(string path,string? expected,CancellationToken token=default){
  if(!Select(path).Available)throw new InvalidDataException(Changed);
  var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);
  try{
   if(expected!=null&&!expected.Equals(Convert.ToHexString(await SHA256.HashDataAsync(file,token).ConfigureAwait(false)),StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException(Changed);
   return file;
  }catch{file.Dispose();throw;}
 }
 internal static async Task<Checked> CheckAsync(Choice choice,CancellationToken stop){
  if(!choice.Available)throw new InvalidDataException(choice.Problem??LocalOnly);
  using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);
  limit.CancelAfter(TimeSpan.FromSeconds(15));
  try{
   var token=limit.Token;
   using var file=await HoldAsync(choice.Path,choice.Digest,token).ConfigureAwait(false);
   string digest=choice.Digest??Convert.ToHexString(await SHA256.HashDataAsync(file,token).ConfigureAwait(false));
   var codecs=await Probe(choice.Path,"-encoders",token).ConfigureAwait(false);
   var protocols=await Probe(choice.Path,"-protocols",token).ConfigureAwait(false);
   return new(choice.Path,digest,Capabilities(codecs,protocols));
  }catch(OperationCanceledException) when(!stop.IsCancellationRequested){throw new InvalidDataException(Timeout);}
  catch(Exception e) when(e is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or InvalidOperationException){
   throw new InvalidDataException(Failed);
  }
 }
 internal static string[] Capabilities(string codecs,string protocols){
  var encoders=codecs.Split('\n').Select(x=>x.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
   .Where(x=>x.Length>=2).Select(x=>x[1]).ToHashSet(StringComparer.Ordinal);
  var output=protocols.Split('\n').Select(x=>x.Trim()).SkipWhile(x=>x!="Output:").Skip(1).ToHashSet(StringComparer.Ordinal);
  var enabled=new[]{"rtmp","rtmps","srt"}.Where(output.Contains).ToArray();
  if(!encoders.Contains("libx264")||!encoders.Contains("aac")||enabled.Length==0)throw new InvalidDataException(Incomplete);
  return enabled;
 }
 static async Task<string> Probe(string path,string option,CancellationToken token){
  var start=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(path)!,
   RedirectStandardError=true,RedirectStandardOutput=true};
  start.Environment.Remove("FFREPORT");
  start.ArgumentList.Add("-hide_banner");start.ArgumentList.Add("-nostdin");start.ArgumentList.Add(option);
  token.ThrowIfCancellationRequested();
  using var process=Process.Start(start)??throw new IOException();
  try{
   var errors=process.StandardError.BaseStream.CopyToAsync(Stream.Null,token);
   var text=new StringBuilder();var buffer=new char[4096];
   int count;
   while((count=await process.StandardOutput.ReadAsync(buffer.AsMemory(),token).AsTask().WaitAsync(token).ConfigureAwait(false))>0){
    if(text.Length+count>512*1024)throw new IOException();
    text.Append(buffer,0,count);
   }
   await Task.WhenAll(errors,process.WaitForExitAsync(token)).WaitAsync(token).ConfigureAwait(false);
   if(process.ExitCode!=0)throw new IOException();
   return text.ToString();
  }finally{if(!process.HasExited)try{process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
 }
}
#endif
