using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
public partial class MainWindow{
 sealed record DashboardTile(Surface Surface,DisplayProfile? Profile,TextBlock Status,string Title);
 const int DashboardPageSize=6;
 Window? outputDashboard;
 TextBlock? dashboardSignal;
 readonly List<DashboardTile> dashboardTiles=[];
 UniformGrid? dashboardGrid;
 StackPanel? dashboardPaging;
 TextBlock? dashboardPageLabel;
 Button? dashboardBack,dashboardForward;
 DisplayProfile[]? displayedProfiles;
 int dashboardPage;
 void ShowOutputDashboard(){
  if(outputDashboard!=null){outputDashboard.Activate();return;}
  var panel=new DockPanel{Margin=new Thickness(13,6,13,14),Background=Base};
  var header=new DockPanel{Margin=new Thickness(6,2,6,8)};DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
  dashboardPaging=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(dashboardPaging,Dock.Right);header.Children.Add(dashboardPaging);
  void changePage(int by){dashboardPage+=by;displayedProfiles=null;DrawDashboard(engine.State);}
  dashboardBack=Mini("Previous screens",()=>changePage(-1),T("Previous screens"));
  dashboardForward=Mini("Next screens",()=>changePage(1),T("Next screens"));
  dashboardPageLabel=Small("",13,TextMain);dashboardPageLabel.Margin=new Thickness(8,0,12,4);
  dashboardPaging.Children.Add(dashboardBack);dashboardPaging.Children.Add(dashboardPageLabel);dashboardPaging.Children.Add(dashboardForward);
  dashboardSignal=Ui.Words("",18,TextMain,true);dashboardSignal.Margin=new Thickness(0,0,20,0);
  DockPanel.SetDock(dashboardSignal,Dock.Left);header.Children.Add(dashboardSignal);
  var intro=Note("Check the signal at each display.");intro.Margin=new Thickness(0,6,8,3);
  intro.ToolTip=T("Open outputs keep their settings until closed.");header.Children.Add(intro);
  dashboardGrid=new UniformGrid{Columns=2};panel.Children.Add(dashboardGrid);dashboardPage=0;
  var w=new Window{Title="PaxCue · "+T("Output dashboard"),Owner=this,Width=Math.Min(1300,SystemParameters.WorkArea.Width),
   Height=Math.Min(850,SystemParameters.WorkArea.Height),Background=Base,Foreground=TextMain,Content=panel,ShowActivated=false,Resources=Resources};
  WindowFrame.Dress(w);w.PreviewKeyDown+=MonitorSafetyKey;outputDashboard=w;
  if(verify){w.Opacity=0;w.ShowInTaskbar=false;}
  w.Closed+=(_,_)=>{
   ClearDashboardTiles();dashboardGrid=null;displayedProfiles=null;dashboardPaging=null;dashboardPageLabel=null;
   dashboardSignal=null;dashboardBack=dashboardForward=null;outputDashboard=null;
  };
  DrawDashboard(engine.State);w.Show();
 }
 void ClearDashboardTiles(){
  foreach(var tile in dashboardTiles)ReleaseMonitor(tile.Surface);
  dashboardTiles.Clear();dashboardGrid?.Children.Clear();
 }
 void SetDashboardPage(){
  if(dashboardGrid==null)return;
  ClearDashboardTiles();displayedProfiles=previewScreens;
  int pages=Math.Max(1,(previewScreens.Length+DashboardPageSize-1)/DashboardPageSize);
  dashboardPage=Math.Clamp(dashboardPage,0,pages-1);
  dashboardPaging!.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
  dashboardPageLabel!.Text=$"{dashboardPage+1} / {pages}";
  dashboardBack!.IsEnabled=dashboardPage>0;dashboardForward!.IsEnabled=dashboardPage+1<pages;
  void tile(string name,bool stage,DisplayProfile? profile=null){
   var box=new DockPanel{Background=Brushes.Black};
   var shell=new Border{Margin=new Thickness(6),BorderBrush=Ui.Line,BorderThickness=new Thickness(1),Child=box};
   dashboardGrid.Children.Add(shell);
   var header=new DockPanel{Background=Ui.Panel,LastChildFill=true,MinHeight=38};DockPanel.SetDock(header,Dock.Top);box.Children.Add(header);
   var status=Small("",13);status.Margin=new Thickness(6,5,12,5);status.FontWeight=FontWeights.SemiBold;DockPanel.SetDock(status,Dock.Right);header.Children.Add(status);
   string kind=profile==null||profile.OutputStyle=="Program"&&monitorNames.ContainsKey(profile.Id)
    ?"":T(stage?"Stage":profile.OutputStyle=="Program"?"Audience":profile.OutputStyle);
   string description=kind==""?name:name+", "+kind;
   if(kind!=""){
    var type=Small(kind,12);type.Margin=new Thickness(6,6,12,6);
    DockPanel.SetDock(type,Dock.Right);header.Children.Add(type);
   }
   var label=Ui.Words("",15,TextMain,true);label.Text=name;label.Margin=new Thickness(12,6,6,6);
   label.ToolTip=description;header.Children.Add(label);
   var surf=new Surface(stage);DesignPreview.Quality(surf);System.Windows.Automation.AutomationProperties.SetName(surf,description);box.Children.Add(surf);
   dashboardTiles.Add(new(surf,profile,status,description));
  }
  tile(T("Audience program"),false);tile(T("Stage confidence"),true);
  foreach(var profile in previewScreens.Skip(dashboardPage*DashboardPageSize).Take(DashboardPageSize))tile(MonitorName(profile),profile.Stage,profile);
 }
 void DrawDashboard(Snapshot snapshot){
  if(dashboardGrid==null)return;
  if(dashboardSignal!=null){
   var signal=DeskSignal();
   if(dashboardSignal.Text!=signal.Label){dashboardSignal.Text=signal.Label;dashboardSignal.Foreground=signal.Ink;dashboardSignal.ToolTip=signal.Detail;}
  }
  if(!ReferenceEquals(displayedProfiles,previewScreens))SetDashboardPage();
  foreach(var tile in dashboardTiles){
   var status=MonitorPicture(tile.Surface,snapshot,tile.Profile);
   AnnounceMonitor(tile.Status,tile.Title,status);
  }
 }
 void InvalidateDashboard(){foreach(var tile in dashboardTiles)if(!tile.Surface.Off)tile.Surface.InvalidateVisual();}
 void OpenAssignedOutputs(){
  var screens=ConnectedScreens.Where(x=>!x.Primary).ToArray();var chosen=OutputBatch.Plan(doc.Displays??[],screens.Select(s=>s.DeviceName),destinations.Values);
  if(MessageBox.Show(this,"Open all these explicitly assigned non-primary monitor outputs now?\n\n"+string.Join("\n",chosen.Select(p=>p.Name+" → "+p.Device))+"\n\nCurrent live program will be shown according to each route. Missing or conflicting monitor assignments are rejected.","Open assigned outputs",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  var before=outputs.Keys.ToHashSet();
  try{foreach(var p in chosen){var screen=screens.Single(s=>string.Equals(s.DeviceName,p.Device,StringComparison.OrdinalIgnoreCase));Plane? mask=p.Look is string look?doc.Looks.Single(x=>x.Name==look).For(p.Id):null;OpenOutput(p.Stage,screen,mask,p);}}
  catch{foreach(var w in outputs.Keys.Where(w=>!before.Contains(w)).ToArray())w.Close();throw;}
 }
}
