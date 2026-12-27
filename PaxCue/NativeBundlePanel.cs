using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void ExportNativeBundle(){
  if(!CanWriteWorkspace()||!WorkspaceReady(false))return;
  var panel=new StackPanel{Margin=new Thickness(20)};
  var w=Dialog("Export native presentation bundle",panel,720,640);
  panel.Children.Add(Note("A ProPresenter bundle includes editable slides, pictures, videos, groups, arrangements, chords and supported actions. Keep your original workspace."));
  var list=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath="Title",Height=Math.Clamp(doc.Library.Length*33+10,92,176),ItemsSource=doc.Library};
  System.Windows.Automation.AutomationProperties.SetName(list,T("Presentations"));
  var pick=Btn("Select current playlist",selectPlaylist);
  var heading=new DockPanel{Margin=new Thickness(0,4,0,4)};
  DockPanel.SetDock(pick,Dock.Right);heading.Children.Add(pick);heading.Children.Add(Small("Presentations",13,TextMain));
  panel.Children.Add(heading);panel.Children.Add(list);
  if(Selected is Presentation current)list.SelectedItem=current;
  void selectPlaylist(){
   var inSet=Rundown.ResolveEntries(doc,doc.Playlists.Single(p=>p.Id==playlist)).Select(e=>e.PresentationId).ToHashSet();list.SelectedItems.Clear();
   foreach(var p in doc.Library.Where(p=>inSet.Contains(p.Id)))list.SelectedItems.Add(p);
  }
  var notes=new CheckBox{Content=T("Include private slide notes"),IsChecked=false,Foreground=TextMain,Margin=new Thickness(0,10,0,3)};
  panel.Children.Add(notes);
  var privacy=TransferPrivacy(notes);panel.Children.Add(privacy);
  var detail=new TextBox{MinHeight=98,MaxHeight=156,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  System.Windows.Automation.AutomationProperties.SetName(detail,T("Export details"));panel.Children.Add(detail);
  NativePlaylist.Prepared? prepared=null;
  var save=Primary(Btn("Save reviewed .proBundle",()=>{
   if(prepared==null)return;
   var f=new SaveFileDialog{Filter="Native presentation bundle|*.proBundle",FileName="PaxCue export.proBundle"};
   if(f.ShowDialog(w)!=true)return;var ready=prepared;w.Close();_=WriteNative(ready,f.FileName);
  }));save.IsEnabled=false;
  var review=Btn("Review selection",()=>{
   prepared=null;save.IsEnabled=false;
   try{prepared=NativePlaylist.Bundle(doc,list.SelectedItems.OfType<Presentation>(),notes.IsChecked==true);}
   catch(Exception ex){detail.Text=ex.Message;detail.Foreground=Bad;return;}
   detail.Foreground=TextMain;
   detail.Text=string.Join("\n",prepared.Documents.Select(d=>d.Name))+
    (prepared.Notes.Length==0?"":"\n\n"+string.Join("\n",prepared.Notes));save.IsEnabled=true;
  });
  void invalidate(){
   prepared=null;save.IsEnabled=false;review.IsEnabled=list.SelectedItems.Count>0;
   detail.Foreground=TextMuted;
   detail.Text=T(review.IsEnabled?"Review the selected files and omissions before saving.":"Select at least one presentation.");
  }
  list.SelectionChanged+=(_,_)=>invalidate();notes.Checked+=(_,_)=>invalidate();notes.Unchecked+=(_,_)=>invalidate();invalidate();
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;
  panel.Children.Add(TransferActions(review,save,cancel));
  if(verify){w.Opacity=0;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();var before=engine.State;list.SelectedItems.Clear();foreach(var p in doc.Library.Take(2))list.SelectedItems.Add(p);review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(prepared?.Documents.Length!=2||!save.IsEnabled||engine.State!=before)throw new InvalidOperationException("Native bundle UI did not prepare selected docs without live change.");w.UpdateLayout();SaveWindow("native-bundle-review.png",w);notes.IsChecked=true;if(save.IsEnabled||prepared!=null)throw new InvalidOperationException("Changed notes choice did not invalidate review.");w.Close();}else w.ShowDialog();
 }
}
