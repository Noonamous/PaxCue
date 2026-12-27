using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void AudioMixerPanel(){
  var panel=new StackPanel{Margin=new Thickness(20,16,20,16)};var w=Dialog("Program audio mixer",panel,660,570);
  panel.Children.Add(Note("Changes affect live playback immediately and last for this session."));
  var buses=new[]{(Plane.None,"Audio playlist / direct audio"),(Plane.Input,"Input video"),(Plane.Media,"Media background"),(Plane.Slide,"Slide video"),(Plane.Announcement,"Announcement video"),(Plane.Prop,"Prop video"),(Plane.Message,"Message video")};
  foreach(var (bus,title) in buses){var level=media.BusLevel(bus);var row=new DockPanel{Margin=new Thickness(0,6,0,6)};var name=new TextBlock{Text=T(title),Width=188,TextWrapping=TextWrapping.Wrap,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(name,Dock.Left);row.Children.Add(name);
   var mute=new CheckBox{Content=T("Mute"),IsChecked=level.Muted,Foreground=TextMain,Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(mute,Dock.Right);row.Children.Add(mute);
   var percent=new TextBlock{Text=$"{level.Gain:P0}",Width=54,TextAlignment=TextAlignment.Right,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(percent,Dock.Right);row.Children.Add(percent);
   var slider=new Slider{Minimum=0,Maximum=1,Value=level.Gain,VerticalAlignment=VerticalAlignment.Center};row.Children.Add(slider);
   ProductionField(slider,T(title)+", "+T("Volume"));ProductionField(mute,T("Mute")+" "+T(title));
   void apply(){media.SetBusLevel(bus,slider.Value,mute.IsChecked==true);percent.Text=$"{slider.Value:P0}";}
   slider.ValueChanged+=(_,_)=>apply();mute.Checked+=(_,_)=>apply();mute.Unchecked+=(_,_)=>apply();panel.Children.Add(row);
  }
  panel.Children.Add(ProductionActions(
   Mini("Local audio input",()=>{w.Close();AudioInputPanel();}),
   Mini("Direct audio output",()=>{w.Close();AudioOutputPanel();},"Video audio stays on the default device."),
   Mini("Close mixer",w.Close)));
  w.ShowDialog();
 }
}
