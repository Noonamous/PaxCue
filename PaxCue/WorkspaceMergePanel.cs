using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void MergeWorkspaceLibraries(){
  var file=new OpenFileDialog{Filter="PaxCue workspace|*.presenter.json"};if(file.ShowDialog(this)!=true)return;
  var source=WorkspaceFiles.Open(file.FileName).Document;
  var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Merge another workspace library",panel,680,430);
  panel.Children.Add(StaffText(source.Name,16,TextMain,true));
  panel.Children.Add(StaffHint("Presentations are copied into the draft. Live output and device settings stay unchanged. Check media paths before presenting."));
  var sets=new CheckBox{Content=T("Import playlists (smart sets become fixed lists)"),Foreground=TextMain,IsChecked=true};panel.Children.Add(sets);
  var collections=new CheckBox{Content=T("Import library collections"),Foreground=TextMain,IsChecked=true};panel.Children.Add(collections);
  var preview=StaffHeading("");panel.Children.Add(preview);
  var warning=Note("");warning.Foreground=Warn;panel.Children.Add(warning);
  System.Windows.Automation.AutomationProperties.SetLiveSetting(preview,System.Windows.Automation.AutomationLiveSetting.Polite);
  panel.Children.Add(StaffHint("Device commands, output settings, calendars, timelines, macros and global media profiles stay in the source workspace."));
  MergeResult result(){return WorkspaceMerge.Libraries(doc,source,sets.IsChecked==true,collections.IsChecked==true);}
  void show(){
   var r=result();
   preview.Text=T("{0} presentations, {1} playlists, {2} libraries").Replace("{0}",r.Presentations.ToString()).Replace("{1}",r.Playlists.ToString()).Replace("{2}",r.Collections.ToString());
   var changes=new List<string>();
   if(r.RemovedActions>0)changes.Add(T("{0} workspace actions omitted.").Replace("{0}",r.RemovedActions.ToString()));
   if(r.StaticBindings>0)changes.Add(T("{0} named timers converted to static text.").Replace("{0}",r.StaticBindings.ToString()));
   warning.Text=string.Join(" ",changes);warning.Visibility=changes.Count==0?Visibility.Collapsed:Visibility.Visible;
  }
  sets.Checked+=(_,_)=>show();sets.Unchecked+=(_,_)=>show();collections.Checked+=(_,_)=>show();collections.Unchecked+=(_,_)=>show();show();
  panel.Children.Add(StaffFooter(w,Mini("Merge into current draft",()=>{var r=result();Rebase(r.Workspace);w.Close();state.Text="Merged "+r.Presentations+" independent presentations; live output unchanged.";})));w.ShowDialog();
 }
}
