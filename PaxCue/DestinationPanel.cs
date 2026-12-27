using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void PresentationDestination(){
  if(Selected is not Presentation p)return;
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Presentation destination",panel,470,300);
  var title=Ui.Words("",16,TextMain,true);title.Text=p.Title;title.ToolTip=p.Title;panel.Children.Add(title);
  panel.Children.Add(Label("Layer"));
  var combo=new ComboBox{ItemsSource=new[]{Plane.Slide,Plane.Announcement},SelectedItem=p.Destination};panel.Children.Add(ProductionField(combo,"Layer"));
  panel.Children.Add(Note("Announcements keep the song and stage lyrics visible."));
  panel.Children.Add(ProductionActions(Mini("Cancel",w.Close),Primary(Mini("Save destination",()=>{Replace(p with{Destination=(Plane)combo.SelectedItem});w.Close();}))));w.ShowDialog();
 }
}
