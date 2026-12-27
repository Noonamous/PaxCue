using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void AudioOutputPanel(){
  var helper=AppPlaces.Helper("RenderAudio");
  if(!File.Exists(helper)){state.Text="Independent WASAPI output adapter unavailable.";return;}
  string? ffmpeg=FfmpegLocator.Find(AppPlaces.Home);
  if(ffmpeg==null){var pick=new OpenFileDialog{Filter="Standalone FFmpeg|"+ExternalTool.FileName("ffmpeg")};if(pick.ShowDialog(this)!=true)return;ffmpeg=pick.FileName;}
  var panel=new StackPanel{Margin=new Thickness(20,16,20,16)};var w=Dialog("Direct audio output routing",panel,660,430);
  panel.Children.Add(Note("Routes direct audio and playlists for this session. Video audio stays on the default device."));
  var endpoints=ProductionField(new ComboBox{ItemTemplate=NamedTemplate("Name")},"Available audio outputs");
  var status=ProductionStatus(media.DirectRouteStatus);var feedback=ProductionStatus("",Warn);
  var find=ProductionField(new Button{Content=T("Find output devices")},"Find output devices");
  find.Click+=async(_,_)=>{
   find.IsEnabled=false;feedback.Text="";feedback.Foreground=Warn;
   try{
    endpoints.ItemsSource=await DirectAudioRoute.Enumerate(helper);endpoints.SelectedIndex=endpoints.Items.Count>0?0:-1;
    if(endpoints.Items.Count==0)feedback.Text=T("No audio outputs found.");
   }catch(Exception ex){feedback.Text=ex.Message;}finally{find.IsEnabled=true;}
  };
  panel.Children.Add(Label("Available audio outputs"));panel.Children.Add(ProductionLine(endpoints,find));panel.Children.Add(status);
  var select=Primary(ProductionButton("Use selected output",feedback,()=>{
   if(endpoints.SelectedItem is not RenderEndpoint endpoint)throw new InvalidOperationException("Choose an output device first.");
   if(MessageBox.Show(w,"Route direct audio to "+endpoint.Name+"? A currently playing clip will restart from its current position on this endpoint. Other audio remains on its existing device. If the endpoint fails, playback stays muted instead of switching unexpectedly.","Confirm selected render device",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   media.ConfigureDirectOutput(new DirectRouteSettings(ffmpeg,helper,endpoint));status.Text=media.DirectRouteStatus;
  }));
  select.IsEnabled=false;endpoints.SelectionChanged+=(_,_)=>select.IsEnabled=endpoints.SelectedItem is RenderEndpoint;
  var restore=ProductionButton("Use Windows default",feedback,()=>{
   if(media.DirectRoute!=null&&MessageBox.Show(w,"Restore direct audio to the Windows default device? Currently playing audio may move immediately.","Restore default output",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   media.ConfigureDirectOutput(null);status.Text=media.DirectRouteStatus;
  });
  panel.Children.Add(Note("Check the speakers and clip timing during rehearsal. A failed output stays muted."));
  panel.Children.Add(feedback);panel.Children.Add(ProductionActions(select,restore,Mini("Close",w.Close)));
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};poll.Tick+=(_,_)=>status.Text=media.DirectRouteStatus;poll.Start();w.Closed+=(_,_)=>poll.Stop();w.ShowDialog();
 }
}
