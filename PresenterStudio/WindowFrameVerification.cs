using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
namespace PresenterStudio;
// Asks the real windows what Windows itself would ask them: where the bar, the edges and the buttons are.
public partial class MainWindow{
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int t,uint flags);
 [DllImport("user32.dll",EntryPoint="SendMessageW")]static extern IntPtr AskWindow(IntPtr w,int m,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll",EntryPoint="GetWindowRect")]static extern bool WindowRect(IntPtr w,out FrameRect r);
 [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr w,IntPtr dc,uint flags);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int WindowBits(IntPtr w,int which);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetWindowBits(IntPtr w,int which,int bits);
 static readonly List<string> undressed=[];
 // Hidden test windows let the mouse through, so a check can run while somebody works in another copy.
 static void LetMouseThrough()=>EventManager.RegisterClassHandler(typeof(Window),LoadedEvent,new RoutedEventHandler((o,_)=>{if(o is Window w&&w.Title is not ""and not "Screen test"&&w.WindowStyle!=WindowStyle.None&&!WindowFrame.Dressed(w))undressed.Add(w.Title);if(o is Window{Opacity:<1} hidden){w=hidden;var h=new WindowInteropHelper(w).Handle;if(h!=IntPtr.Zero)SetWindowBits(h,-20,WindowBits(h,-20)|0x20);}}));
 [StructLayout(LayoutKind.Sequential)]struct FrameRect{public int L,T,R,B;}
 async Task<string> VerifyWindowFrame(Func<Task> settle){
  bool seen=Environment.GetCommandLineArgs().Contains("--seen");
  static int hit(Window w,Point p)=>(int)AskWindow(new WindowInteropHelper(w).Handle,0x84,IntPtr.Zero,(IntPtr)(((int)p.Y&0xFFFF)<<16|(int)p.X&0xFFFF));
  static Point middle(FrameworkElement e)=>e.PointToScreen(new Point(e.ActualWidth/2,e.ActualHeight/2));
  static FrameRect rect(Window w){WindowRect(new WindowInteropHelper(w).Handle,out var r);return r;}
  // Pictures come from the window itself, placed behind every other window, so nothing appears over whatever the person is doing.
  async Task picture(Window w,string name){
   if(!seen)return;SetWindowPos(new WindowInteropHelper(w).Handle,1,0,0,0,0,0x13);w.Opacity=1;await settle();await Task.Delay(500);
   var r=rect(w);using(var bmp=new System.Drawing.Bitmap(r.R-r.L,r.B-r.T)){using(var g=System.Drawing.Graphics.FromImage(bmp)){var dc=g.GetHdc();PrintWindow(new WindowInteropHelper(w).Handle,dc,2);g.ReleaseHdc(dc);}bmp.Save(Path.Combine(VerificationFiles.Folder,name));}
   w.Opacity=0;await settle();
  }
  await settle();Must(WindowFrame.Dressed(this),"the main window has the new bar");Must(undressed.Count==0,"every window has the new bar, but not: "+string.Join(", ",undressed));Must(Environment.OSVersion.Version.Build<22000||WindowFrame.Tint(new WindowInteropHelper(this).Handle),"Windows accepts the round corners");Button max=WindowFrame.Key(this,"Max")!,close=WindowFrame.Key(this,"Close")!;var menu=Within<Menu>(this).First();
  var box=rect(this);Must(hit(this,middle(max))==9,"snap layouts find the maximize button");Must(hit(this,middle(close))==1&&hit(this,middle(menu))==1,"close and the menus take clicks");
  var free=max.PointToScreen(new Point(-120,max.ActualHeight/2));Must(hit(this,free)==2,"the bar drags the window");Must(hit(this,middle(Host))==1,"the content takes clicks");
  Must(hit(this,new Point((box.L+box.R)/2,box.T+2))==12&&hit(this,new Point(box.L+3,(box.T+box.B)/2))==10&&hit(this,new Point(box.R-3,(box.T+box.B)/2))==11&&hit(this,new Point((box.L+box.R)/2,box.B-3))==15&&hit(this,new Point(box.R-3,box.B-3))==17,"every edge resizes");
  await picture(this,"frame-main.png");
  // The frame sends the maximize button its clicks as window messages.
  var handle=new WindowInteropHelper(this).Handle;AskWindow(handle,0xA1,9,IntPtr.Zero);AskWindow(handle,0xA2,9,IntPtr.Zero);await settle();Must(WindowState==WindowState.Maximized,"the button maximizes");
  var screen=System.Windows.Forms.Screen.FromHandle(handle);var top=max.PointToScreen(new Point(0,0));var foot=Host.PointToScreen(new Point(Host.ActualWidth,Host.ActualHeight));
  Must(Math.Abs(top.Y-screen.WorkingArea.Top)<=1&&Math.Abs(foot.X-screen.WorkingArea.Right)<=1&&Math.Abs(foot.Y-screen.WorkingArea.Bottom)<=1,$"maximized fills the screen beside the taskbar: {top} {foot} {screen.WorkingArea}");
  int corner=hit(this,new Point(screen.WorkingArea.Right-4,screen.WorkingArea.Top+1));Must(corner==1,$"close reaches the corner when maximized: {corner}, row1 {string.Join(",",Enumerable.Range(0,12).Select(i=>hit(this,new Point(2548+i,1))))} col {string.Join(",",Enumerable.Range(0,12).Select(i=>hit(this,new Point(2536,i))))} close at {close.PointToScreen(new Point())} size {close.RenderSize}");
  max.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));await settle();var after=rect(this);Must(WindowState==WindowState.Normal&&after.Equals(box),"restore returns to the same place");
  // Questions.
  var (ask,answer)=MessageBox.Make(this,"Save your workspace changes before continuing?","Unsaved workspace",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.None,yes:"Save",no:"Discard");ask.Opacity=0;ask.ShowActivated=false;ask.Show();await settle();
  Must(ask.ActualHeight is >110 and <230,"a question is as tall as its words: "+ask.ActualHeight);await picture(ask,"frame-question.png");Press(ask,"Close window");Must(answer()==MessageBoxResult.Cancel,"closing a question cancels it");
  (ask,answer)=MessageBox.Make(this,"Turn it on?","Question",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);ask.Opacity=0;ask.ShowActivated=false;ask.Show();Must(Within<Button>(ask).Single(b=>b.IsDefault).Content.Equals(T("No")),"the safe answer is the default");Press(ask,"Yes");Must(answer()==MessageBoxResult.Yes,"yes answers yes");
  // A sheet, a tool window, and full screen on the Stage view, which must lose the bar completely.
  var form=new StackPanel{Margin=new Thickness(20)};form.Children.Add(Label("Name"));form.Children.Add(new TextBox{Text="Sunday morning"});form.Children.Add(Primary(Btn("OK",()=>{})));var sheet=Dialog("New service…",form,510,300);sheet.Opacity=0;sheet.ShowActivated=false;sheet.Show();await settle();Must(!WindowFrame.Key(sheet,"Max")!.Shown()&&((FrameworkElement)sheet.Content).ActualHeight+38<=sheet.ActualHeight+1,"sheets only close");await picture(sheet,"frame-sheet.png");sheet.Close();
  OpenThemeGallery();await settle();await picture(themeWindow!,"frame-tool.png");themeWindow!.Close();
  var song=doc.Library[0];var stage=new ChartStageView(()=>engine.State,[(song,song.Groups.Select(g=>g.Id).ToArray(),null)],0,0,"Chords"){Opacity=0,ShowInTaskbar=false,ShowActivated=false,Owner=this,Resources=Resources};stage.Show();await settle();var small=rect(stage);stage.Full();await settle();var full=rect(stage);var whole=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(stage).Handle).Bounds;
  Must(!WindowFrame.Key(stage,"Close")!.Shown()&&full.L<=whole.Left&&full.T<=whole.Top&&full.R>=whole.Right&&full.B>=whole.Bottom&&((FrameworkElement)stage.Content).PointToScreen(new Point()).Y<=whole.Top,"full screen has no bar and covers the taskbar");stage.Full();await settle();Must(WindowFrame.Key(stage,"Close")!.Shown()&&rect(stage).Equals(small),"the bar comes back after full screen");stage.Close();
  return "window bar, edges, maximize, questions and full screen verified on real windows";
 }
}
