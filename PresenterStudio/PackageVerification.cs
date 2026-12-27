using System.IO;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 sealed class InlineProgress(Action<WorkspacePackage.PackageProgress> report):IProgress<WorkspacePackage.PackageProgress>{public void Report(WorkspacePackage.PackageProgress value)=>report(value);}
 string VerifyPortableTransfer(){
  if(!verify||packageOperation!=null||importOperation!=null||nativeExport!=null)throw new InvalidOperationException("Portable rehearsal needs an idle verification window");
  var oldPerson=person;var wasSunday=sundayView;
  var before=engine.State;var oldRequire=requireNewWorkspaceFile;var saved=savedWorkspace;var clean=cleanDocument;var oldDoc=doc;var oldPlaylist=playlist;var prefs=sessionPrefs;
  var root=Path.Combine(VerificationFiles.Folder,"Portable-transfer-proof-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  string media=Path.Combine(root,"synthetic.wav");File.WriteAllBytes(media,[1,2,3,4,5,6,7,8]);
  var synthetic=Workspace.Demo() with{Name="Portable rehearsal",MediaPaths=[media]};
  var file=Path.Combine(root,"Rehearsal.presenter.zip");
  WorkspacePackage.Export(synthetic,file);var summary=WorkspacePackage.Inspect(file);
  if(!ReviewPackage(summary)||engine.State!=before)throw new InvalidOperationException("Portable review changed live program.");
  var receipt=WorkspacePackage.ImportWithReceipt(file,root,summary.ManifestHash);
  try{
   var snapshot=ImportedSnapshot(receipt);
   var runner=new OperatorAccount("Package runner",OperatorRole.RunService,new string('0',32),new string('0',64));
   var replacement=Workspace.Demo() with{Name="Different active service"};
   void require(bool ok,string why){if(!ok)throw new InvalidOperationException("Portable handoff failed - "+why);}
   void detached(string label,Func<bool> confirm,Action? beforeHandoff=null){
    using var stop=new CancellationTokenSource();var request=BeginPackageTransfer(true,stop);
    try{
     beforeHandoff?.Invoke();var expected=doc;int prompts=0;
     bool ask(){prompts++;bool answer=confirm();expected=doc;return answer;}
     bool adopted=AdoptPackageCopy(request,receipt,snapshot,ask);
     require(!adopted&&prompts==(beforeHandoff==null?1:0)&&ReferenceEquals(expected,doc)&&savedWorkspace==saved&&engine.State==before,label);
     require(File.Exists(snapshot.Path)&&state.Text.Contains(receipt.Directory,StringComparison.Ordinal),label+" lost the detached copy or its location");
    }finally{EndPackageTransfer(request);person=oldPerson;sessionPrefs=prefs;sundayView=wasSunday;}
   }
   // A workspace switch during extraction must cancel the import, bypass any
   // leave prompt and keep the newly opened show. A finished copy stays on disk.
   detached("stale workspace",()=>true,()=>{
    LoadWorkspace(replacement,replacement.Playlists[0].Id);
    require(packageOperation?.IsCancellationRequested==true&&ReferenceEquals(doc,replacement),"workspace switch did not stop import");
   });
   detached("cancelled leave",()=>false);
   detached("cancel during prompt",()=>{CancelPackageTransfer();return true;});
   detached("operator changed during prompt",()=>{person=runner;sessionPrefs=prefs with{People=[runner]};return true;});
   detached("full view lost during prompt",()=>{sundayView=true;return true;});
   detached("edit during prompt",()=>{Rebase(doc with{Name="Keep the operator edit"});return true;});
   require(doc.Name=="Keep the operator edit","latest edit discarded");
   byte[] original=File.ReadAllBytes(snapshot.Path);
   try{
    detached("destination changed during prompt",()=>{File.AppendAllText(snapshot.Path," ");return true;});
    require(File.ReadAllBytes(snapshot.Path).SequenceEqual(original.Append((byte)' ')),"changed destination was overwritten");
   }finally{File.WriteAllBytes(snapshot.Path,original);}
   using(var stop=new CancellationTokenSource()){
    var export=BeginPackageTransfer(false,stop);
    try{
     require(PackageStillCurrent(export),"valid export blocked");
     sundayView=true;require(!PackageStillCurrent(export),"lost permission still permits export");sundayView=wasSunday;
     LoadWorkspace(replacement,replacement.Playlists[0].Id);
     require(!stop.IsCancellationRequested&&!PackageStillCurrent(export),"workspace switch cancelled an approved export or allowed stale review");
     CancelPendingWrites();require(stop.IsCancellationRequested,"permission change failed to stop export");
    }finally{EndPackageTransfer(export);}
   }
   using(var stop=new CancellationTokenSource()){
    var request=BeginPackageTransfer(true,stop);
    try{
     require(AdoptPackageCopy(request,receipt,snapshot,()=>ConfirmLeave()),"confirmed copy did not open");
     require(!stop.IsCancellationRequested&&packageOperation==null&&savedWorkspace?.Hash==WorkspaceFiles.Hash(snapshot.Path),"copy adoption cancelled itself or lost its saved identity");
    }finally{EndPackageTransfer(request);}
   }
   if(engine.State!=before||savedWorkspace?.Path!=Path.Combine(receipt.Directory,"workspace.presenter.json")||doc.MediaPaths?.Length!=1||!File.ReadAllBytes(doc.MediaPaths[0]).SequenceEqual(File.ReadAllBytes(media)))throw new InvalidOperationException("Portable import adoption did not preserve live or media.");
   return "portable review, manifest, media, workspace switch, cancel, permission loss, draft edits, destination change, export isolation and verified copy adoption";
  }finally{person=oldPerson;sundayView=wasSunday;requireNewWorkspaceFile=oldRequire;savedWorkspace=saved;cleanDocument=clean;sessionPrefs=prefs;LoadWorkspace(oldDoc,oldPlaylist);RefreshDocumentTitle();}
 }
}
