using System.Threading;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 Surface? pictureSurface;byte[]? pictureCache;long pictureRevision=-1;DateTimeOffset pictureTime;
 async Task<byte[]> CaptureRemotePicture(CancellationToken cancel){
  return await Dispatcher.InvokeAsync(()=>{
   cancel.ThrowIfCancellationRequested();var now=DateTimeOffset.UtcNow;var snapshot=engine.State;
   // Shared bounded cache. A take or blackout invalidates cached pixels immediately;
   // repeated requests for moving media share at most ~4 renders per second.
   if(pictureCache!=null&&pictureRevision==snapshot.Revision&&now-pictureTime<TimeSpan.FromMilliseconds(250))return pictureCache;
   pictureSurface??=new Surface{Bus=media,LiveFrame=CurrentInput};
   pictureSurface.Draw(snapshot);pictureSurface.Measure(new Size(640,360));pictureSurface.Arrange(new Rect(0,0,640,360));pictureSurface.UpdateLayout();pictureSurface.InvalidateVisual();pictureSurface.UpdateLayout();
   var frame=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);frame.Render(pictureSurface);
   var encoder=new JpegBitmapEncoder{QualityLevel=80};encoder.Frames.Add(BitmapFrame.Create(frame));
   using var ms=new MemoryStream();encoder.Save(ms);pictureCache=ms.ToArray();pictureRevision=snapshot.Revision;pictureTime=now;return pictureCache;
  },DispatcherPriority.Background,cancel).Task;
 }
 void StopRemotePicture(){pictureSurface?.StopRenderingTimers();pictureSurface=null;pictureCache=null;pictureRevision=-1;}
}
