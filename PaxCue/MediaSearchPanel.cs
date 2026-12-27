using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void MediaSearchPanel(){
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Saved media search folders",panel,720,710);
  panel.Children.Add(Note("Search folders stay on this computer. Scanning never moves or deletes files."));
  var records=(doc.SearchFolders??[]).ToList();
  var folders=ProductionField(new ListBox{Height=90,DisplayMemberPath="Name"},"Saved media search folders");panel.Children.Add(folders);
  var folderLabel=Label("");panel.Children.Add(folderLabel);
  var recursive=new CheckBox{Content=T("Include subfolders (max depth 5)"),Foreground=TextMain,IsChecked=true};
  var enabled=new CheckBox{Content=T("Enabled for search"),Foreground=TextMain,IsChecked=true};
  panel.Children.Add(new WrapPanel{Children={enabled,recursive}});
  var hint=ProductionStatus();var feedback=ProductionStatus();
  var filter=ProductionField(new TextBox{Margin=new Thickness(0,2,0,6)},"Filter discovered filenames");
  var found=ProductionField(new ListBox{Height=184,SelectionMode=SelectionMode.Extended},"Media");
  var scan=ProductionField(new Button{Content=T("Scan enabled folders")},"Scan enabled folders");
  string[] paths=[];bool refreshing=false,scanning=false,closed=false;
  var delay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(145)};
  w.Closed+=(_,_)=>{closed=true;delay.Stop();};
  void invalidateResults(){
   delay.Stop();paths=[];found.ItemsSource=null;filter.IsEnabled=false;
   scan.IsEnabled=records.Any(x=>x.Enabled)&&!scanning;
   hint.Text=T(records.Count==0?"Add a local folder to find media.":"Scan enabled folders to discover supported media.");
  }
  void redraw(int i=0){refreshing=true;folders.ItemsSource=null;folders.ItemsSource=records.ToArray();folders.SelectedIndex=Math.Min(i,records.Count-1);refreshing=false;showFolder();invalidateResults();}
  void showFolder(){enabled.IsEnabled=recursive.IsEnabled=folders.SelectedItem!=null;if(folders.SelectedItem is not MediaSearchFolder f){folderLabel.Text="";return;}refreshing=true;folderLabel.Text=f.Path;recursive.IsChecked=f.Recursive;enabled.IsChecked=f.Enabled;refreshing=false;}
  void update(){if(refreshing||folders.SelectedIndex<0)return;int i=folders.SelectedIndex;records[i]=records[i] with{Recursive=recursive.IsChecked==true,Enabled=enabled.IsChecked==true};redraw(i);}
  folders.SelectionChanged+=(_,_)=>{if(!refreshing)showFolder();};recursive.Checked+=(_,_)=>update();recursive.Unchecked+=(_,_)=>update();enabled.Checked+=(_,_)=>update();enabled.Unchecked+=(_,_)=>update();
  var tools=ProductionActions();panel.Children.Add(tools);
  tools.Children.Add(ProductionButton("Add folder",feedback,()=>{using var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Choose a local media folder (not a drive root)"};if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;var path=Path.GetFullPath(pick.SelectedPath).TrimEnd('\\');var f=new MediaSearchFolder(Guid.NewGuid(),Path.GetFileName(path),path);if(!f.Valid||records.Any(x=>string.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase))||records.Count>=32)throw new InvalidDataException("Choose a unique non-root local folder (up to 32).");records.Add(f);redraw(records.Count-1);}));
  tools.Children.Add(ProductionButton("Remove folder",feedback,()=>{if(folders.SelectedIndex>=0){records.RemoveAt(folders.SelectedIndex);redraw();}}));
  tools.Children.Add(ProductionButton("Save search folders",feedback,()=>{Rebase(doc with{SearchFolders=records.ToArray()});feedback.Text=T("Saved");state.Text="Saved "+records.Count+" local media search folders."; }));
  panel.Children.Add(ProductionLine(hint,scan));
  panel.Children.Add(Label("Filter discovered filenames"));panel.Children.Add(filter);panel.Children.Add(found);
  var import=Primary(ProductionButton("Import selected media",feedback,()=>{
   var selected=found.SelectedItems.Cast<string>().ToArray();
   if(selected.Length>500)throw new InvalidDataException("Select up to 500 at a time.");
   ImportMediaPaths(selected);feedback.Text=state.Text;
  }));
  import.IsEnabled=false;
  found.SelectionChanged+=(_,_)=>import.IsEnabled=!scanning&&found.SelectedItems.Count>0;
  void applyFilter(){
   var text=filter.Text.Trim();
   found.ItemsSource=text.Length==0?paths:paths.Where(p=>Path.GetFileName(p).Contains(text,StringComparison.OrdinalIgnoreCase)).ToArray();
  }
  delay.Tick+=(_,_)=>{delay.Stop();applyFilter();found.IsEnabled=true;};
  filter.TextChanged+=(_,_)=>{
   delay.Stop();found.IsEnabled=import.IsEnabled=false;delay.Start();
  };
  scan.Click+=async(_,_)=>{
   if(scanning)return;
   scanning=true;scan.IsEnabled=filter.IsEnabled=import.IsEnabled=tools.IsEnabled=folders.IsEnabled=false;
   recursive.IsEnabled=enabled.IsEnabled=false;delay.Stop();found.IsEnabled=false;
   feedback.Text="";hint.Text=T("Scanning selected folder metadata…");
   try{
    var selectedFolders=records.ToArray();var result=await Task.Run(()=>MediaSearch.Scan(selectedFolders));if(closed)return;
    paths=result.Paths;applyFilter();
    hint.Text=string.Format(T("{0} supported files found"),paths.Length)+(result.Truncated?" "+T("Scan limit reached."):"")+" "+string.Join(" ",result.Warnings.Take(4));
   }catch(Exception ex){if(!closed){hint.Text=ex.Message;paths=[];found.ItemsSource=null;}}
   finally{
    scanning=false;
    if(!closed){
     scan.IsEnabled=tools.IsEnabled=folders.IsEnabled=true;filter.IsEnabled=paths.Length>0;
     found.IsEnabled=true;import.IsEnabled=found.SelectedItems.Count>0;showFolder();
    }
   }
  };
  panel.Children.Add(feedback);panel.Children.Add(ProductionActions(import,Mini("Close",w.Close)));redraw();w.ShowDialog();
 }
}
