using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 static IEnumerable<string> EnumerateMediaFolder(string root){
  // A selected folder is an explicit search scope; avoid junctions/symlinks, large
  // disk-wide scans, and reading file content. Limit depth and number of candidates.
  var pending=new Queue<(string Path,int Depth)>();pending.Enqueue((Path.GetFullPath(root),0));int seen=0,dirs=0;
  while(pending.Count>0&&dirs++<2000&&seen<30000){var (path,depth)=pending.Dequeue();IEnumerable<string> files,children;
   try{files=Directory.GetFiles(path);children=depth<5?Directory.GetDirectories(path):[];}catch(UnauthorizedAccessException){continue;}catch(IOException){continue;}
   foreach(var file in files){if(seen++>=30000)yield break;if(Workspace.LocalMedia(file))yield return file;}
   foreach(var child in children)try{if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)pending.Enqueue((child,depth+1));}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 void RelinkMissingMedia(){
  var lost=WorkspacePackage.AssetPaths(doc).Where(p=>!File.Exists(p)).ToArray();if(lost.Length==0){state.Text="No missing media references.";return;}
  var original=doc;var session=mediaSession;
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Relink missing media",panel,780,650);
  var summary=TransferTitle("");panel.Children.Add(summary);
  panel.Children.Add(Note("Only the draft changes. Existing media files and live output stay unchanged."));
  var searches=new WrapPanel();panel.Children.Add(searches);
  var list=TransferList("Missing media",206);panel.Children.Add(list);
  var target=TransferInfo("");target.Margin=new Thickness(0,6,0,8);target.MinHeight=32;panel.Children.Add(target);
  var note=TransferInfo("");note.MinHeight=18;
#if !MAC
  System.Windows.Automation.AutomationProperties.SetLiveSetting(note,System.Windows.Automation.AutomationLiveSetting.Polite);
#endif
  bool scanning=false;
  bool current()=>ReferenceEquals(original,doc)&&mediaSession==session;
  Button apply=null!,undo=null!,choose=null!;
  void inspect(){
   int i=list.SelectedIndex;
   var proposal=i>=0?map.GetValueOrDefault(lost[i]):null;
   choose.IsEnabled=!scanning&&i>=0;
   undo.IsEnabled=!scanning&&proposal!=null;
   apply.IsEnabled=!scanning&&map.Count>0&&current();
   target.Text=proposal==null?T("No replacement selected."):T("Replacement")+"\n"+proposal;
   target.Foreground=proposal==null?TextMuted:TextMain;
  }
  void refresh(int index){
   list.ItemsSource=lost.Select(path=>new TransferFile(path,map.ContainsKey(path)?T("Matched"):T("Missing"))).ToArray();
   list.SelectedIndex=Math.Clamp(index,0,lost.Length-1);
   list.ScrollIntoView(list.SelectedItem);
   summary.Text=map.Count+" "+T("of")+" "+lost.Length+" "+T("files matched");
   inspect();
  }
  async Task scan(string? folder){
   if(scanning||!current())return;
   int index=list.SelectedIndex;
   scanning=true;searches.IsEnabled=false;inspect();
   note.Foreground=TextMuted;note.Text=T("Looking for matching files…");
   try{
    // Never enumerate a media folder on the operator's dispatcher. Keep the
    // existing exact-name, unique-candidate rule and recheck the source draft.
    var (matches,warning)=await Task.Run(()=>{
     if(folder!=null)return (MediaRelink.Find(original,EnumerateMediaFolder(folder)),"");
     var result=MediaSearch.Scan(original.SearchFolders??[]);
     string issue=string.Join("\n",result.Warnings.Take(3));
     if(result.Truncated)issue=(issue+"\n"+T("Search limit reached.")).Trim();
     return (MediaRelink.Find(original,result.Paths),issue);
    });
    if(!w.IsLoaded)return;
    if(!current()){note.Foreground=Warn;note.Text=T("The workspace changed. Reopen media relinking.");return;}
    foreach(var m in matches)if(m.Candidates.Length==1&&!map.Values.Contains(m.Candidates[0],StringComparer.OrdinalIgnoreCase))map[m.Missing]=m.Candidates[0];
    refresh(index);
    int ambiguous=matches.Count(m=>m.Candidates.Length>1);
    note.Foreground=ambiguous>0||warning!=""?Warn:TextMuted;
    note.Text=((ambiguous>0?T("Multiple matches. Choose these replacements individually."):map.Count==0?T("No matching files found."):"")+"\n"+warning).Trim();
   }catch(Exception e){if(w.IsLoaded){note.Text=e.Message;note.Foreground=Bad;}}
   finally{if(w.IsLoaded){scanning=false;searches.IsEnabled=true;inspect();}}
  }
  searches.Children.Add(Mini("Find in folder…",()=>{
   using var picker=new System.Windows.Forms.FolderBrowserDialog{Description=T("Select a folder containing your media")};
   if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)_=scan(picker.SelectedPath);
  }));
  if((original.SearchFolders??[]).Any(f=>f.Enabled))searches.Children.Add(Mini("Find in saved folders",()=>_=scan(null)));
  choose=Mini("Choose file…",()=>{
   int i=list.SelectedIndex;if(i<0||scanning)return;
   var f=new OpenFileDialog{Filter="Same media format|*"+Path.GetExtension(lost[i])};if(f.ShowDialog(w)!=true)return;
   if(!string.Equals(Path.GetExtension(f.FileName),Path.GetExtension(lost[i]),StringComparison.OrdinalIgnoreCase)){
    note.Foreground=Bad;note.Text=T("Select the same file format.");return;
   }
   map[lost[i]]=f.FileName;note.Text="";refresh(i);
  });
  undo=Mini("Remove match",()=>{int i=list.SelectedIndex;if(i<0||scanning)return;map.Remove(lost[i]);note.Text="";refresh(i);});
  panel.Children.Add(new WrapPanel{Children={choose,undo}});panel.Children.Add(note);
  apply=Primary(Btn("Apply matches to draft",()=>{
   if(scanning||map.Count==0)return;
   if(!current()){note.Foreground=Warn;note.Text=T("The workspace changed. Reopen media relinking.");return;}
   try{Rebase(MediaRelink.Apply(doc,map));w.Close();}catch(Exception e){note.Foreground=Bad;note.Text=e.Message;}
  }));
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;
  panel.Children.Add(TransferActions(apply,cancel));
  list.SelectionChanged+=(_,_)=>inspect();refresh(0);w.ShowDialog();
 }
}
