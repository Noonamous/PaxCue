using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly NetworkVideoBus networkVideo=new();
 bool InputRunning()=>networkSelected?networkVideo.Running:liveInput.Running;
 void StopInputSources(){videoGeneration++;liveInput.Stop();networkVideo.Stop();videoSource=VideoSource.Camera;}
 void NetworkVideoPanel(){
  string? ffmpeg=FfmpegLocator.Find(AppPlaces.Home);
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Network video input",panel,690,680);
  var mode=ProductionField(new ComboBox{ItemsSource=new[]{T("Pull from an RTMP, RTSP, SRT or HLS (.m3u8) address"),T("Receive incoming RTMP or SRT on selected local/private IPv4")},SelectedIndex=0},"Connection");
  panel.Children.Add(Label("Connection"));panel.Children.Add(mode);
  panel.Children.Add(Label("Source URL"));var url=ProductionField(new PasswordBox{MinHeight=30},"Source URL");
  panel.Children.Add(url);
  var safety=ProductionStatus();
  panel.Children.Add(safety);
  var listener=Note("Use a local or private IPv4 address and port. Public and wildcard addresses are blocked.");
  listener.Visibility=Visibility.Collapsed;panel.Children.Add(listener);
  void modeChanged(){
   bool receive=mode.SelectedIndex==1;listener.Visibility=receive?Visibility.Visible:Visibility.Collapsed;
   string tip=receive?"rtmp://127.0.0.1:1935/live/presenter   srt://127.0.0.1:9000?mode=listener":"RTMP, RTSP, SRT, HLS (.m3u8)";
   ProductionField(url,"Source URL",tip);
  }
  mode.SelectionChanged+=(_,_)=>modeChanged();modeChanged();
  var status=ProductionStatus(networkVideo.Status);var feedback=ProductionStatus("",Warn);
  var image=ProductionField(new Image{Height=234,Stretch=Stretch.Uniform},"Preview");
  panel.Children.Add(new Border{Background=Brushes.Black,Child=image});panel.Children.Add(status);
  var session=new VideoPreviewSession(this,VideoSource.Network);
  var preview=ProductionButton("Start preview",feedback,()=>{
   if(!session.CanPreview)throw new InvalidOperationException(session.Notice);
   bool listen=mode.SelectedIndex==1;var endpoint=NetworkVideoEndpoint.Parse(url.Password,listen);
   if(ffmpeg==null){
    var pick=new OpenFileDialog{Filter="Standalone FFmpeg|"+ExternalTool.FileName("ffmpeg")};
    if(pick.ShowDialog(w)!=true)return;
    ffmpeg=pick.FileName;
   }
   if(MessageBox.Show(w,(listen?"Start a video-only network receiver on ":"Connect preview to ")+StreamEndpoint.HostLabel(endpoint)+"? "+(listen?"Private/local interface only. No firewall changes. ":"")+"This replaces any previous network preview.","Confirm network video preview",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   session.Preview(()=>networkVideo.Start(ffmpeg,endpoint.AbsoluteUri,listen));url.Clear();
  });
  var take=Primary(ProductionButton("Take input live",feedback,session.Take));
  var clear=ProductionButton("Clear / stop input",feedback,session.Clear);
  panel.Children.Add(ProductionActions(preview,take,clear,Mini("Close",w.Close)));panel.Children.Add(feedback);
  void draw(){
   var frame=session.Frame;if(!ReferenceEquals(image.Source,frame))image.Source=frame;
   bool on=session.Live;
   string text=videoSource==VideoSource.Ndi?"":(on?T("Live")+"    ":"")+networkVideo.Status;
   if(status.Text!=text)status.Text=text;
   status.Foreground=on?Good:TextMain;
   preview.IsEnabled=session.CanPreview;
   take.IsEnabled=session.CanTake;clear.IsEnabled=session.CanClear;
   safety.Text=preview.IsEnabled?T("Video only. Credentials stay in this session."):session.Notice;
   safety.Foreground=preview.IsEnabled?TextMuted:Warn;
  }
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=(_,_)=>draw();draw();timer.Start();
  w.Closed+=(_,_)=>{timer.Stop();session.Close();};w.ShowDialog();
 }
}
