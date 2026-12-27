using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// dotnet PresenterStudio.dll --verify --alive            the look, at rest
// dotnet PresenterStudio.dll --verify --alive --motion   the same with movement on, and what it costs
public partial class MainWindow{
 void SaveWhole(string name,Window? w=null,double scale=1){
  w??=this;var root=(FrameworkElement)VisualTreeHelper.GetChild(w,0);w.UpdateLayout();
#if !MAC
  AuditControlLayout(name,root);
#endif
  var b=new RenderTargetBitmap((int)(root.ActualWidth*scale),(int)(root.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);b.Render(root);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(b));using var f=File.Create(Path.Combine(VerificationFiles.Folder,name));e.Save(f);
 }
 async Task<string> VerifyAlive(){
  async Task settle(int ms=0){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);if(ms>0)await Task.Delay(ms);UpdateLayout();}
  var old=doc;var was=playlist;var lines=new List<string>();
  try{
   var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);await settle(500);if(!mediaVisible)ToggleMedia();await settle(400);SaveWhole("alive-start.png");
   Must(serviceLine.Shown()&&litCard==null,"the service line shows and nothing is lit before a take");
   bool marked(int index)=>litCard is {Realized:true,FooterState:3} card&&card.Index==index&&index==engine.Cursor&&card.BorderBrush==Accent&&card.Tag1?.Text==LiveLabel&&CardPlace(card) is Rect r&&r.Width>0&&r.Height>0;
   engine.Take(3);await settle(900);Must(marked(3),"the live card matches the engine and carries the live label");SaveWhole("alive-live.png");
   int far=engine.Sequence.Count-1;var previous=litCard;
   engine.Take(4);await settle(120);Must(marked(4)&&previous!.BorderBrush!=Accent,"a quick take immediately replaces the live marker");SaveWhole("alive-moving.png");
   await settle(700);Must(marked(4),"a take stays marked");engine.Take(far);await settle(700);
   Must(marked(far)&&cueCards.Count(c=>c.BorderBrush==Accent)==1,"a distant take has a single, realized live mark");
   ManualBlack();await settle(300);Must(litCard==null&&programStatus.Text==T("Blackout"),"no light while the audience is black");SaveWhole("alive-black.png");ManualBlack();var live=engine.State;ShowSlide(0);await settle(300);Must(ReferenceEquals(live,engine.State),"the service line never takes a slide");
   if(Motion.On){
    // Processor time of the whole app: at rest with a slide live, and during quick takes.
    async Task<double> load(Func<Task> work){using var p=Process.GetCurrentProcess();var c=p.TotalProcessorTime;var t=Stopwatch.StartNew();await work();p.Refresh();return (p.TotalProcessorTime-c).TotalMilliseconds/t.Elapsed.TotalMilliseconds*100;}
    engine.Take(1);await settle(1500);lines.Add($"live and at rest {await load(()=>Task.Delay(5000)):0.0}% of one core");lines.Add($"a take every 400 ms {await load(async()=>{for(int i=0;i<12;i++){engine.Take(i%6);await Task.Delay(400);}}):0.0}% of one core");
    var gaps=new List<double>();TimeSpan last=default;void frame(object? o,EventArgs e){var at=((RenderingEventArgs)e).RenderingTime;if(last!=default&&at!=last)gaps.Add((at-last).TotalMilliseconds);last=at;}CompositionTarget.Rendering+=frame;for(int i=0;i<10;i++){engine.Take(i%6);await Task.Delay(300);}CompositionTarget.Rendering-=frame;gaps.Sort();lines.Add($"frames while taking: middle {gaps[gaps.Count/2]:0.0} ms, slowest 1 in 20 {gaps[(int)(gaps.Count*.95)]:0.0} ms");
   }
   return "living style verified. "+string.Join("; ",lines);
  }finally{LoadWorkspace(old,was);}
 }
}
