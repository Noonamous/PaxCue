using System.IO;
using System.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 static readonly string ContentHome=Environment.GetCommandLineArgs().Contains("--verify")
  ?Path.Combine(VerificationFiles.Folder,"isolated-data-"+Guid.NewGuid().ToString("N")):AppPlaces.Home;

 // Importers extract to a unique, flat directory. Track only files they actually created.
 // Cancellation never deletes a source, an unrelated file, a changed item or a directory tree.
 sealed class ImportAssets:IDisposable{
  sealed record Copied(string Path,long Length,DateTime Created,DateTime Modified);
  readonly List<(string Directory,Copied[] Files)> staged=[];
  static bool Regular(string path)=>(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
  static string Allocate(){
   string dir=Path.Combine(ImportedMediaFolder,Guid.NewGuid().ToString("N"));
   if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("Import folder already exists");
   if(Directory.Exists(ImportedMediaFolder)&&!Regular(ImportedMediaFolder))throw new IOException("Choose a local import folder.");
   return dir;
  }
  void Track(string dir,bool success,HashSet<string>? owned=null){
   if(!Directory.Exists(dir)||!Regular(dir))return;
   var files=new DirectoryInfo(dir).GetFiles().Where(f=>(owned==null||owned.Contains(f.FullName))&&(f.Attributes&FileAttributes.ReparsePoint)==0)
    .Select(f=>new Copied(f.FullName,f.Length,f.CreationTimeUtc,f.LastWriteTimeUtc)).ToArray();
   if(success)staged.Add((dir,files));else Discard(dir,files);
  }
  public T Read<T>(Func<string,T> extract){
   var dir=Allocate();bool success=false;
   try{var result=extract(dir);success=true;return result;}
   finally{Track(dir,success);}
  }
  // PDF work does not depend on WPF. Keep conversion and up to 200 file checks
  // off the dispatcher and only adopt the files returned by a successful import.
  public Task<ImportResult> ReadPdf(string file,string renderer,CancellationToken token)=>Task.Run(async()=>{
   var dir=Allocate();
   var result=await PdfPageImport.Read(file,renderer,dir,token).ConfigureAwait(false);
   Track(dir,true,result.Presentation.Cues.Select(c=>c.Visual.Elements.Single().Value).ToHashSet());
   return result;
  },token);
  public void Accept()=>staged.Clear();
  static void Discard(string dir,Copied[] files){
   try{
    if(!Directory.Exists(dir)||Path.GetDirectoryName(dir)!=ImportedMediaFolder||!Regular(ImportedMediaFolder)||!Regular(dir))return;
    foreach(var item in files){
     var f=new FileInfo(item.Path);
     if(f.DirectoryName==dir&&f.Exists&&Regular(f.FullName)&&f.Length==item.Length&&f.CreationTimeUtc==item.Created&&f.LastWriteTimeUtc==item.Modified)f.Delete();
    }
    if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  public void Dispose(){foreach(var (dir,files) in staged)Discard(dir,files);staged.Clear();}
 }
 CancellationTokenSource? importOperation;
 bool CanImport(){
  if(MayEdit&&!sundayView){
   // Committing a draft would stop the timeline and disarm triggered devices.
   if(!autoFollow.Armed&&!calendarArmed&&!mtcChase&&!deviceRouter.Armed&&runner?.Phase is not (RunPhase.Running or RunPhase.Paused or RunPhase.Interrupted))return true;
   state.Text=T("Stop automation and disarm device cues before importing. Your place is unchanged.");return false;
  }
  state.Text=T("Importing requires Full view and permission to edit.");return false;
 }
 void CancelPendingWrites(){
  importOperation?.Cancel();nativeExport?.Cancel();packageOperation?.Cancel();
 }
 bool ExportPathAllowed(string path,params string[] extensions){
  string full=Path.GetFullPath(path);
  if(!extensions.Contains(Path.GetExtension(full),StringComparer.OrdinalIgnoreCase)||
   full.EndsWith(".presenter.json",StringComparison.OrdinalIgnoreCase)||
   full.Equals(savedWorkspace?.Path,StringComparison.OrdinalIgnoreCase)||
   (sessionPrefs.Recent??[]).Any(r=>full.Equals(r.Path,StringComparison.OrdinalIgnoreCase))||
   full.Equals(PreferenceFile("session.json"),StringComparison.OrdinalIgnoreCase)||
   full.Equals(PreferenceFile("song-usage.json"),StringComparison.OrdinalIgnoreCase)){
   state.Text=T("Choose a separate export file with the selected extension.");return false;
  }
  return true;
 }
 void CancelDocumentTransfer(){
  if(importOperation==null&&nativeExport==null){state.Text=T("No pending import or native export.");return;}
  importOperation?.Cancel();nativeExport?.Cancel();
  state.Text=T("Cancelling after the current file…");
 }
 void ImportInBackground(string[] files)=>_=ReadDocuments(files,false,read=>FinishImport(files,read,null,null),(text,_)=>state.Text=text);
 async Task ReadDocuments(string[] files,bool charts,Action<ImportRead> finish,Action<string,bool> say,Func<bool>? stillOpen=null,ProSelection? migration=null){
  if(!CanImport()){say(state.Text,true);return;}
  if(importOperation!=null){say(T("An import is already running."),true);return;}
  using var stop=importOperation=new CancellationTokenSource();
  var session=mediaSession;var selected=playlist;
  ImportRead? read=null;
  try{
   say(T("Reading files. You can keep running the service."),false);
   var done=new TaskCompletionSource<ImportRead>(TaskCreationOptions.RunContinuationsAsynchronously);
   var worker=new Thread(()=>{
    try{done.TrySetResult(ReadImports(files,charts,stop.Token,migration));}
    catch(Exception ex){done.TrySetException(ex);}
   }){IsBackground=true,Name="Presenter document import"};
   if(OperatingSystem.IsWindows())worker.SetApartmentState(ApartmentState.STA);
   worker.Start();
   // A small cached import can complete before the dispatcher reaches the
   // await. Always let the initiating operator command finish before checking
   // the workspace, cancellation and permission again and offering a draft.
   read=await done.Task.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.ForceYielding);
   if(session!=mediaSession||stillOpen?.Invoke()==false||charts&&selected!=playlist){
    state.Text=T("The workspace or service changed. Import cancelled.");say(state.Text,true);return;
   }
   stop.Token.ThrowIfCancellationRequested();
   if(!CanImport()){say(state.Text,true);return;}
   finish(read);
  }catch(OperationCanceledException){say(T("Import cancelled. Nothing changed."),false);}
  catch(Exception e){say(e.Message,true);}
  finally{
   try{if(read!=null)await Task.Run(read.Dispose);}
   finally{if(ReferenceEquals(importOperation,stop))importOperation=null;}
  }
 }
}
