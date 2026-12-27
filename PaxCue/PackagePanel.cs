using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 const string PackageGuardPhrases="""
Copy saved separately. Open it manually if needed.|Copia guardada por separado. Ábrela manualmente si es necesario.|Copie enregistrée séparément. Ouvrez-la manuellement si nécessaire.|Kopie separat gespeichert. Bei Bedarf manuell öffnen.|Cópia salva separadamente. Abra-a manualmente se necessário.
The imported file changed before opening.|El archivo importado cambió antes de abrirse.|Le fichier importé a changé avant son ouverture.|Die importierte Datei wurde vor dem Öffnen geändert.|O arquivo importado mudou antes de ser aberto.
The show or operator changed. Import stopped.|La presentación o el operador ha cambiado. Se detuvo la importación.|Le spectacle ou l’opérateur a changé. Importation arrêtée.|Show oder Bediener hat gewechselt. Import angehalten.|A apresentação ou o operador mudou. Importação interrompida.
Portable import cancelled before extraction.|Importación portátil cancelada antes de la extracción.|Importation portable annulée avant l’extraction.|Portabler Import vor dem Entpacken abgebrochen.|Importação portátil cancelada antes da extração.
Portable workspace opened. Live output unchanged.|Se abrió el espacio portátil. La salida en vivo no cambió.|Espace de travail portable ouvert. La sortie en direct reste inchangée.|Portabler Arbeitsbereich geöffnet. Live-Ausgabe unverändert.|Espaço de trabalho portátil aberto. Saída ao vivo inalterada.
""";
 // A picker or a leave prompt can run the dispatcher. Validate the same operator,
 // workspace and transfer on both sides of every approval, including a clean show.
 sealed record PackageRequest(Workspace Show,long Session,OperatorAccount? Owner,bool Import,CancellationTokenSource Stop);
 PackageRequest? packageTransfer;
 CancellationTokenSource? packageOperation=>packageTransfer?.Stop;
 PackageRequest BeginPackageTransfer(bool import,CancellationTokenSource stop){
  if(packageTransfer!=null)throw new InvalidOperationException("A portable transfer is already active.");
  return packageTransfer=new(doc,mediaSession,person,import,stop);
 }
 void EndPackageTransfer(PackageRequest request){if(ReferenceEquals(packageTransfer,request))packageTransfer=null;}
 // Loading a show must never cancel an already approved export of a captured show.
 void CancelStalePackageImport(){if(packageTransfer is {Import:true} request)request.Stop.Cancel();}
 bool PackageStillCurrent(PackageRequest request){
  if(request.Session!=mediaSession||!ReferenceEquals(request.Show,doc)||!ReferenceEquals(request.Owner,person)){
   state.Text=T(request.Import?"The show or operator changed. Import stopped.":"The show changed. Start the export again to include the latest changes.");return false;
  }
  if(!ReferenceEquals(packageTransfer,request)||request.Stop.IsCancellationRequested){
   state.Text=T(request.Import?"Portable import cancelled before extraction.":"Export canceled. No file was written.");return false;
  }
  return (request.Import?CanImport():CanWriteWorkspace())&&WorkspaceReady(replacing:request.Import);
 }
 static SavedWorkspace ImportedSnapshot(WorkspacePackage.ImportReceipt receipt){
  // Match the bytes written by WorkspaceFiles.Save. A changed destination must
  // never substitute another workspace while the operator answers a save prompt.
  var hash=Convert.ToHexString(SHA256.HashData(WorkspaceFiles.Encode(receipt.Document,readable:true)));
  return new(Path.Combine(receipt.Directory,"workspace.presenter.json"),receipt.Document,hash);
 }
 string SeparateCopyNotice(WorkspacePackage.ImportReceipt receipt)=>T("Copy saved separately. Open it manually if needed.")+" "+receipt.Directory;
 bool AdoptPackageCopy(PackageRequest request,WorkspacePackage.ImportReceipt receipt,SavedWorkspace snapshot,Func<bool> confirmLeave){
  if(!PackageStillCurrent(request)||!confirmLeave()||!PackageStillCurrent(request)){
   state.Text=SeparateCopyNotice(receipt);return false;
  }
  if(WorkspaceFiles.Hash(snapshot.Path)!=snapshot.Hash){
   state.Text=T("The imported file changed before opening.")+" "+SeparateCopyNotice(receipt);return false;
  }
  EndPackageTransfer(request);AdoptSaved(snapshot);
  state.Text=T("Portable workspace opened. Live output unchanged.")+" "+receipt.Directory;return true;
 }
 void CancelPackageTransfer(){if(packageOperation==null)state.Text="No portable transfer running.";else{packageOperation.Cancel();state.Text="Cancelling portable transfer...";}}
 IProgress<WorkspacePackage.PackageProgress> PackageProgress(System.Threading.CancellationTokenSource operation)=>new Progress<WorkspacePackage.PackageProgress>(p=>{if(packageOperation==operation&&!operation.IsCancellationRequested)state.Text=$"{p.Phase}: {p.Done}/{p.Total}";});
 string LinkedContentWarning(int disconnected,int pages){
  string warning="";
  if(disconnected>0)warning+="\n"+string.Format(T("Linked text fields hidden and disconnected in this copy ({0}). Reconnect them on the destination computer."),disconnected);
  if(pages>0)warning+="\n"+string.Format(T("Web addresses remain in this show ({0}). Pages may connect when taken live."),pages);
  return warning;
 }
 bool ReviewPortableExport(WorkspacePackage.ExportReview review,bool confirmInCheck=false){
  var panel=new StackPanel{Margin=new Thickness(18)};
  var w=Dialog("Review portable export",panel,760,660);
  panel.Children.Add(TransferTitle(T("Media in this copy")+"    "+TransferBytes(review.MediaBytes)));
  panel.Children.Add(TransferInfo(T("Private notes and stage messages are included. Share this copy only with trusted operators."),Warn));
  if(review.Folders>0)panel.Children.Add(Note(string.Format(T("Folder playlists ({0}) become fixed lists of the files below. Later folder changes stay on this computer."),review.Folders)));
  string details=LinkedContentWarning(review.Disconnected,review.WebPages);
  if(details!="")panel.Children.Add(TransferInfo(details.TrimStart(),Warn));
  if(review.Files.Count>0){
   var files=TransferList("Files included in the copy",Math.Clamp(62*review.Files.Count+12,96,240));
   files.ItemsSource=review.Files.Select(f=>new TransferFile(f.Path,TransferBytes(f.Asset.Length))).ToArray();
   panel.Children.Add(files);
  }
  bool approved=false;
  var proceed=Primary(Btn("Export reviewed copy",()=>{approved=true;w.Close();}));var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;
  panel.Children.Add(TransferActions(proceed,cancel));
  if(verify){
   w.Opacity=0;w.ShowInTaskbar=false;w.ShowActivated=false;w.Show();w.UpdateLayout();
   if(confirmInCheck)SaveWindow("portable-export-review.png",w);
   (confirmInCheck?proceed:cancel).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(w.Shown()||approved!=confirmInCheck)throw new InvalidOperationException("Portable export review did not honor the selected action.");
  }else w.ShowDialog();
  return approved;
 }
 async void ExportPackage(){
  if(!CanWriteWorkspace()||!WorkspaceReady(replacing:false))return;
  if(packageOperation!=null){state.Text="A portable transfer is already active.";return;}
  using var operation=new CancellationTokenSource();var request=BeginPackageTransfer(false,operation);
  try{
   var captured=request.Show;
   bool hardware=false;
   if((captured.DeviceCommands??[]).Length>0||(captured.Displays??[]).Any(d=>!string.IsNullOrWhiteSpace(d.Device))){
    var choice=MessageBox.Show(this,"Keep this venue's physical screen assignments and private network device commands in the portable file?\n\nChoose No for a transferable show with hardware destinations and outgoing device actions removed. Logical screen layouts and looks remain. Choose Yes only for a trusted same-venue handoff.\n\nPrivate show notes and stage message presets remain in either file.","Portable show export privacy",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.No);
    if(choice==MessageBoxResult.Cancel)return;hardware=choice==MessageBoxResult.Yes;
   }
   if(!PackageStillCurrent(request))return;
   var progress=PackageProgress(operation);state.Text="Preparing portable export snapshot...";
   var review=await Task.Run(()=>WorkspacePackage.PrepareExport(captured,hardware,operation.Token,progress));
   if(!PackageStillCurrent(request))return;
   if(!ReviewPortableExport(review)){state.Text=T("Export canceled. No file was written.");return;}
   if(!PackageStillCurrent(request))return;
   var f=new SaveFileDialog{Filter="PaxCue portable workspace|*.presenter.zip",FileName="Service.presenter.zip",OverwritePrompt=true};
   if(f.ShowDialog(this)!=true){state.Text=T("Export canceled. No file was written.");return;}
   if(!PackageStillCurrent(request))return;
   var destination=f.FileName;
   if(!ExportPathAllowed(destination,".zip")){state.Text=T("Choose a separate ZIP file for the portable show.");return;}
   await Task.Run(()=>WorkspacePackage.ExportReviewed(review,destination,operation.Token,progress));
   state.Text="Portable workspace exported: "+f.FileName;
  }catch(OperationCanceledException){state.Text="Portable export cancelled; prior file unchanged.";}catch(Exception ex){state.Text="Portable export failed: "+T(ex.Message);MessageBox.Show(this,T(ex.Message),"Portable export failed",MessageBoxButton.OK,MessageBoxImage.Error);}finally{EndPackageTransfer(request);}
 }
 bool ReviewPackage(WorkspacePackage.PackageSummary summary){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Review portable show before importing",panel,680,480);
  panel.Children.Add(TransferTitle(summary.Label));
  var facts=new Grid{Margin=new Thickness(0,6,0,12)};
  facts.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
  facts.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
  void fact(int col,int row,string name,string value){
   if(facts.RowDefinitions.Count<=row)facts.RowDefinitions.Add(new(){Height=GridLength.Auto});
   var line=new DockPanel{Margin=new Thickness(0,0,18,5)};
   var detail=Small("",13,TextMain);detail.Text=value;detail.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(detail,Dock.Right);
   line.Children.Add(detail);line.Children.Add(Small(name,13));Grid.SetColumn(line,col);Grid.SetRow(line,row);facts.Children.Add(line);
  }
  fact(0,0,"Presentations",summary.Presentations.ToString());
  fact(0,1,"Playlists",summary.Playlists.ToString());
  fact(0,2,"Slides",summary.Cues.ToString());
  fact(1,0,"Media",TransferCount(summary.Assets,"file","files")+" ("+TransferBytes(summary.MediaBytes)+")");
  fact(1,1,"Device presets",summary.DeviceCommands.ToString());
  fact(1,2,"Assigned screens",summary.AssignedScreens.ToString());
  panel.Children.Add(facts);
  panel.Children.Add(TransferInfo(T("The copy may contain private notes. Opening it does not arm outputs or devices."),Warn));
  string warning=LinkedContentWarning(summary.Disconnected,summary.WebPages);
  if(warning!="")panel.Children.Add(TransferInfo(warning.TrimStart(),Warn));
  panel.Children.Add(Note("The manifest and references have been checked. Each media file must pass SHA-256 verification before the new folder is saved."));
  bool accept=false;
  var proceed=Primary(Btn("Choose destination for verified copy",()=>{accept=true;w.Close();}));
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;panel.Children.Add(TransferActions(proceed,cancel));
  if(verify){
   w.Opacity=0;w.ShowInTaskbar=false;w.ShowActivated=false;w.Show();w.UpdateLayout();
   SaveWindow("portable-show-review.png",w);
   proceed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(w.Shown()||!accept)throw new InvalidOperationException("Package review window did not confirm.");
  }else w.ShowDialog();
  return accept;
 }
 async void ImportPackage(){
  if(!CanImport()||!WorkspaceReady(replacing:true))return;
  if(packageOperation!=null){state.Text="A portable transfer is already active.";return;}
  using var operation=new CancellationTokenSource();var request=BeginPackageTransfer(true,operation);
  WorkspacePackage.ImportReceipt? receipt=null;
  try{
   var f=new OpenFileDialog{Filter="PaxCue portable workspace|*.presenter.zip"};
   if(f.ShowDialog(this)!=true||!PackageStillCurrent(request))return;
   string source=f.FileName;state.Text="Checking package manifest...";
   var summary=await Task.Run(()=>WorkspacePackage.Inspect(source));
   if(!PackageStillCurrent(request))return;
   if(!ReviewPackage(summary)){state.Text=T("Portable import cancelled before extraction.");return;}
   if(!PackageStillCurrent(request))return;
   using var folder=new System.Windows.Forms.FolderBrowserDialog{Description="Choose a destination for a new imported copy"};
   if(folder.ShowDialog()!=System.Windows.Forms.DialogResult.OK){state.Text=T("Portable import cancelled before extraction.");return;}
   if(!PackageStillCurrent(request))return;
   var destination=folder.SelectedPath;var progress=PackageProgress(operation);
   receipt=await Task.Run(()=>WorkspacePackage.ImportWithReceipt(source,destination,summary.ManifestHash,operation.Token,progress));
   if(!PackageStillCurrent(request)){state.Text=SeparateCopyNotice(receipt);return;}
   var snapshot=await Task.Run(()=>ImportedSnapshot(receipt));
   AdoptPackageCopy(request,receipt,snapshot,()=>ConfirmLeave());
  }catch(OperationCanceledException){
   state.Text=receipt==null?T("Import cancelled. Nothing changed."):SeparateCopyNotice(receipt);
  }catch(Exception ex){
   state.Text=(receipt==null?"Portable import failed: ":SeparateCopyNotice(receipt)+" ")+T(ex.Message);
   MessageBox.Show(this,state.Text,"Portable import failed",MessageBoxButton.OK,MessageBoxImage.Error);
  }finally{EndPackageTransfer(request);}
 }
}
