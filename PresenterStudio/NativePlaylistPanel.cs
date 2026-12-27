using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 System.Threading.CancellationTokenSource? nativeExport;
 // Copying videos into the file can take minutes, so it stays off the thread that draws the live screens.
 async Task WriteNative(NativePlaylist.Prepared ready,string file){
  if(!CanWriteWorkspace()||!ExportPathAllowed(file,ready.Data==null?".proBundle":".proPlaylist"))return;
  if(nativeExport!=null){state.Text="An export is already running.";return;}var stop=nativeExport=new();state.Text="Exporting. You can keep running the service.";
  try{var destination=new ReviewedExport(file);await Task.Run(()=>NativePlaylist.Write(ready,destination,stop.Token));state.Text=$"Exported {Path.GetFileName(file)}: {ready.Documents.Length} presentation(s) and {ready.Media.Length} media file(s).";}
  catch(OperationCanceledException){state.Text="Export cancelled. Nothing was saved.";}catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){state.Text="Export failed: "+e.Message;}finally{nativeExport=null;stop.Dispose();}
 }
 void ExportNativePlaylist(){
  if(!CanWriteWorkspace()||!WorkspaceReady(false))return;
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Export to ProPresenter",panel,680,610);
  panel.Children.Add(Note("Choose playlists to save together in one ProPresenter file. Song order, sections and supported slide actions are included."));
  var list=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath="Name",Height=Math.Clamp(doc.Playlists.Count(p=>!p.Template)*32+10,70,154),Margin=new Thickness(0,4,0,10),ItemsSource=doc.Playlists.Where(p=>!p.Template).ToArray()};System.Windows.Automation.AutomationProperties.SetName(list,"Playlists");list.SelectedItem=doc.Playlists.FirstOrDefault(p=>p.Id==playlist&&!p.Template);panel.Children.Add(list);
  var media=new CheckBox{Content=T("Include pictures, videos and sounds"),IsChecked=true,Foreground=TextMain,Margin=new Thickness(0,2,0,6)};var notes=new CheckBox{Content=T("Include private slide notes"),IsChecked=false,Foreground=TextMain,Margin=new Thickness(0,2,0,6)};panel.Children.Add(media);panel.Children.Add(notes);panel.Children.Add(TransferPrivacy(notes));
  var review=new StackPanel();panel.Children.Add(new ScrollViewer{Content=review,MinHeight=110,MaxHeight=175,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});NativePlaylist.Prepared? ready=null;
  var save=Primary(Btn("Export…",()=>{if(ready==null)return;var f=new SaveFileDialog{Filter="ProPresenter playlist|*.proPlaylist",FileName=(list.SelectedItems.Count==1&&list.SelectedItem is Playlist selected?selected.Name:"Playlists").Replace('/','-')+".proPlaylist"};if(f.ShowDialog(w)!=true)return;w.Close();_=WriteNative(ready,f.FileName);}));
  void look(){
   review.Children.Clear();ready=null;var ids=list.SelectedItems.OfType<Playlist>().Select(p=>p.Id).ToArray();
   if(ids.Length==0)review.Children.Add(Note("Pick at least one playlist."));
   else try{ready=NativePlaylist.Prepare(doc,ids,notes.IsChecked==true,media.IsChecked==true);review.Children.Add(TransferInfo(TransferCount(ready.Documents.Length,"presentation","presentations")+"      "+TransferCount(ready.Media.Length,"media file","media files"),TextMain));
    foreach(var n in ready.Notes)review.Children.Add(Note(n));
    review.Children.Add(Note("Open the file in ProPresenter before the service. Only PaxCue readback has been verified."));
   }
   catch(Exception e) when(e is InvalidDataException or IOException){review.Children.Add(TransferInfo(e.Message,Bad));}
   save.IsEnabled=ready!=null;
  }
  list.SelectionChanged+=(_,_)=>look();foreach(var box in new[]{media,notes}){box.Checked+=(_,_)=>look();box.Unchecked+=(_,_)=>look();}look();
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;panel.Children.Add(TransferActions(save,cancel));
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
}
