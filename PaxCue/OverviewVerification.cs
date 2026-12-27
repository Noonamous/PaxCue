using System.Windows;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 string VerifyOverviews(){
  var live=engine.State;var original=doc;var previousPlaylist=playlist;
  try{
   var first=new DisplayProfile(Guid.NewGuid(),"Preview alpha",false,OutputStyle:OutputStyles.AlphaKey);
   var second=new DisplayProfile(Guid.NewGuid(),"Preview straight",false,OutputStyle:OutputStyles.StraightFill);
   LoadWorkspace(original with{Displays=[first,second]},previousPlaylist);var unchanged=engine.State;
   ShowRundownOverview();if(rundownWindow?.Shown()!=true||rundownList?.Items.Count!=Rundown.Expand(doc,doc.Playlists.Single(p=>p.Id==playlist)).Length||engine.State!=unchanged)throw new InvalidOperationException("Full playlist overview did not show actual ordered occurrences or changed live");
   rundownWindow.UpdateLayout();if(rundownWindow.Content is FrameworkElement content)SaveVisual("rundown-overview.png",content);rundownWindow.Close();
   ShowOutputDashboard();if(outputDashboard?.Shown()!=true||dashboardTiles.Count!=4||engine.State!=unchanged||outputs.Count!=0)throw new InvalidOperationException("Logical dashboard preview changed live or physical routes");
   outputDashboard.UpdateLayout();if(outputDashboard.Content is FrameworkElement visual)SaveVisual("output-dashboard.png",visual);outputDashboard.Close();
   return "actual full playlist rundown and four-tile logical output dashboard opened and rendered; live state and physical routes unchanged";
  }finally{rundownWindow?.Close();outputDashboard?.Close();LoadWorkspace(original,previousPlaylist);if(engine.State!=live)throw new InvalidOperationException("Overview changed live program");}
 }
}
