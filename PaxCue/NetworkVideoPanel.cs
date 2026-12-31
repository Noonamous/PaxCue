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
  string? ffmpeg=null;
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Network video input",panel,690,680);
  var mode=ProductionField(new ComboBox{ItemsSource=new[]{T("Pull video"),T("Listen on local or private IPv4")},SelectedIndex=0},"Connection");
  var size=VideoWishChoice();
  panel.Children.Add(ProductionPair("Connection",mode,"Picture size",size,200));
  var experimental=ExperimentalSrtChoice();panel.Children.Add(experimental);
  panel.Children.Add(Label("Source URL"));var url=ProductionField(new PasswordBox{MinHeight=30},"Source URL");
  panel.Children.Add(url);
  var safety=ProductionStatus();
  panel.Children.Add(safety);
  var listener=Note("Use a local or private IPv4 address and port. Public and wildcard addresses are blocked.");
  listener.Visibility=Visibility.Collapsed;panel.Children.Add(listener);
  void modeChanged(){
   bool receive=mode.SelectedIndex==1;listener.Visibility=receive?Visibility.Visible:Visibility.Collapsed;
   string tip=experimental.IsChecked==true?
    (receive?"srt://127.0.0.1:9000?mode=listener":"srt://127.0.0.1:9000?mode=caller"):
    (receive?"rtmp://127.0.0.1:1935/live/presenter":"RTMP, RTMPS, RTSP, HLS (.m3u8)");
   ProductionField(url,"Source URL",tip);
  }
  mode.SelectionChanged+=(_,_)=>modeChanged();modeChanged();
  var status=ProductionStatus(networkVideo.Status);var feedback=ProductionStatus("",Warn);
  var image=ProductionField(new Image{Height=234,Stretch=Stretch.Uniform},"Preview");
  panel.Children.Add(new Border{Background=Brushes.Black,Child=image});panel.Children.Add(status);
  var session=new VideoPreviewSession(this,VideoSource.Network);
  var preview=ProductionButton("Start preview",feedback,()=>{
   if(!session.CanPreview)throw new InvalidOperationException(session.Notice);
   bool listen=mode.SelectedIndex==1,srt=experimental.IsChecked==true;
   var endpoint=NetworkVideoEndpoint.Parse(url.Password,listen);
   ExperimentalSrt.CheckSelection(endpoint,srt);
#if MAC
   ffmpeg??=FfmpegLocator.Find(AppPlaces.Home);
#else
   ffmpeg??=FfmpegLocator.Find(AppPlaces.Home,StreamingEncoder.Local);
#endif
   if(ffmpeg==null){
    var pick=new OpenFileDialog{Filter="Standalone FFmpeg|"+ExternalTool.FileName("ffmpeg")};
    if(pick.ShowDialog(w)!=true)return;
    ffmpeg=pick.FileName;
   }
#if !MAC
   if(!StreamingEncoder.Select(ffmpeg).Available){ffmpeg=null;throw new System.IO.InvalidDataException(StreamingEncoder.LocalOnly);}
#endif
   string warning=srt?T(ExperimentalSrt.Warning)+"\n\n"+(SrtEndpoint.HasEncryption(endpoint)?"":T("This connection is unencrypted.")+" "):"";
   if(MessageBox.Show(w,warning+(listen?"Start a video-only network receiver on ":"Connect preview to ")+StreamEndpoint.HostLabel(endpoint)+"? "+(listen?"Private/local interface only. No firewall changes. ":"")+"This replaces any previous network preview.",
    srt?ExperimentalSrt.Label:"Confirm network video preview",MessageBoxButton.YesNo,srt?MessageBoxImage.Warning:MessageBoxImage.Question,MessageBoxResult.No,
    yes:srt?"Preview SRT anyway":null,no:srt?"Cancel":null)!=MessageBoxResult.Yes)return;
   var approval=ExperimentalSrt.Confirmed(endpoint,listen?ExperimentalSrt.Operation.Listen:ExperimentalSrt.Operation.Pull,srt);
   session.Preview(()=>networkVideo.Start(ffmpeg,endpoint.AbsoluteUri,listen,approval,videoWish));url.Clear();
   experimental.IsChecked=false;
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
   preview.IsEnabled=size.IsEnabled=session.CanPreview;
   take.IsEnabled=session.CanTake;clear.IsEnabled=session.CanClear;
   bool srt=experimental.IsChecked==true;
   safety.Text=preview.IsEnabled?(srt?T(ExperimentalSrt.Warning)+" ":string.Empty)+T(networkVideo.Run?.Smaller==true?"This source delivers a smaller picture. It is not enlarged.":"Video only. Credentials stay in this session."):session.Notice;
   safety.Foreground=preview.IsEnabled&&!srt?TextMuted:Warn;
  }
  void selectMode(){feedback.Text="";modeChanged();draw();}
  experimental.Checked+=(_,_)=>selectMode();experimental.Unchecked+=(_,_)=>selectMode();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=(_,_)=>draw();draw();timer.Start();
  w.Closed+=(_,_)=>{timer.Stop();url.Clear();session.Close();};
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
}
