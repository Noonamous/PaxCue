using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
namespace PresenterStudio;
/// <summary>
/// The app's own title bar and rounded corners, the same on every window. Windows still owns the frame, so
/// dragging, snapping, resizing, the shadow and Alt+Space work as they do everywhere else.
/// Full-screen outputs are never dressed.
/// </summary>
static class WindowFrame{
 public static readonly DependencyProperty SlotProperty=DependencyProperty.RegisterAttached("Slot",typeof(object),typeof(WindowFrame));
 public static readonly DependencyProperty InsetProperty=DependencyProperty.RegisterAttached("Inset",typeof(Thickness),typeof(WindowFrame));
 public static readonly DependencyProperty CaptionProperty=DependencyProperty.RegisterAttached("Caption",typeof(string),typeof(WindowFrame),new PropertyMetadata(""));
 public static object GetSlot(Window w)=>w.GetValue(SlotProperty);public static void SetSlot(Window w,object? v)=>w.SetValue(SlotProperty,v);
 public static Thickness GetInset(Window w)=>(Thickness)w.GetValue(InsetProperty);public static void SetInset(Window w,Thickness v)=>w.SetValue(InsetProperty,v);
 public static string GetCaption(Window w)=>(string)w.GetValue(CaptionProperty);public static void SetCaption(Window w,string v)=>w.SetValue(CaptionProperty,v);
 public static readonly DependencyProperty BackdropProperty=DependencyProperty.RegisterAttached("Backdrop",typeof(object),typeof(WindowFrame));
 public static object GetBackdrop(Window w)=>w.GetValue(BackdropProperty);public static void SetBackdrop(Window w,object? v)=>w.SetValue(BackdropProperty,v);
 static readonly ResourceDictionary look=new(){Source=new Uri("/PaxCue;component/WindowFrame.xaml",UriKind.Relative)};
 internal static bool Dressed(Window w)=>ReferenceEquals(w.Template,look["Frame"]);
 internal static Button? Key(Window w,string part){w.ApplyTemplate();return w.Template.FindName("PART_"+part,w) as Button;}

 /// <summary>Call before the window opens. A sheet is a small question or form and only has a close button.</summary>
 internal static void Dress(Window w,FrameworkElement? slot=null,bool sheet=false){
  w.Template=(ControlTemplate)look["Frame"];if(slot!=null)SetSlot(w,slot);if(GetBackdrop(w)==null)SetBackdrop(w,new Border{Background=Ui.House});Chrome(w);
  w.SetBinding(CaptionProperty,new System.Windows.Data.Binding(nameof(Window.Title)){Source=w,Converter=ShortTitle.Only});
  Button min=Key(w,"Min")!,max=Key(w,"Max")!,close=Key(w,"Close")!;
  if((sheet||!w.ShowInTaskbar)&&w.Template.FindName("Caption",w) is TextBlock caption){
   caption.FontFamily=Ui.Display;caption.FontSize=17;
   AutomationProperties.SetHeadingLevel(caption,System.Windows.Automation.AutomationHeadingLevel.Level1);
  }
  if(sheet||!w.ShowInTaskbar)min.Visibility=Visibility.Collapsed;if(sheet||w.ResizeMode is ResizeMode.NoResize or ResizeMode.CanMinimize)max.Visibility=Visibility.Collapsed;
  void name(Button b,string text){AutomationProperties.SetName(b,Ui.T(text));b.ToolTip=Ui.T(text);}
  void fit(){bool big=w.WindowState==WindowState.Maximized;name(max,big?"Restore window":"Maximize window");SetInset(w,big&&w.WindowStyle!=WindowStyle.None?Overhang(w):new Thickness());}
  name(min,"Minimize window");name(close,"Close window");fit();
  min.Click+=(_,_)=>w.WindowState=WindowState.Minimized;max.Click+=(_,_)=>Toggle(w);close.Click+=(_,_)=>w.Close();
  w.StateChanged+=(_,_)=>fit();w.DpiChanged+=(_,_)=>fit();
  w.SourceInitialized+=(_,_)=>{
   var handle=new WindowInteropHelper(w).Handle;Tint(handle);HwndSource.FromHwnd(handle)?.AddHook((IntPtr h,int m,IntPtr wp,IntPtr lp,ref bool done)=>MaxKey(w,max,h,m,wp,lp,ref done));
   // A window sized to its content is first measured with the old frame. Measure again without it.
   if(w.SizeToContent!=SizeToContent.Manual)w.InvalidateMeasure();
  };
 }
 /// <summary>Turns the frame off for full screen and back on again. Call it when WindowStyle has changed.</summary>
 internal static void Chrome(Window w)=>WindowChrome.SetWindowChrome(w,w.WindowStyle==WindowStyle.None?null:new WindowChrome{CaptionHeight=38,CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0,0,0,1),UseAeroCaptionButtons=false,ResizeBorderThickness=new Thickness(5)});
 // Windows places a maximized window a few pixels past every edge of the screen, to hide its frame there.
 static Thickness Overhang(Window w){var dpi=VisualTreeHelper.GetDpi(w);double x=(GetSystemMetrics(32)+GetSystemMetrics(92))/dpi.DpiScaleX,y=(GetSystemMetrics(33)+GetSystemMetrics(92))/dpi.DpiScaleY;return new Thickness(x,y,x,y);}
 static void Toggle(Window w)=>w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 internal static bool Tint(IntPtr handle){
  // Documented window attributes: dark frame, round corners, frame color. Windows 10 ignores the last two.
  bool set(int attribute,int value){try{return DwmSetWindowAttribute(handle,attribute,ref value,4)==0;}catch(DllNotFoundException){return false;}}
  var edge=Ui.Edge.Color;set(20,1);bool round=set(33,2);set(34,edge.R|edge.G<<8|edge.B<<16);return round;
 }
 // Windows 11 shows its snap layouts only over a button that reports itself as the maximize button,
 // and then sends the mouse to the frame instead of to the button.
 static IntPtr MaxKey(Window w,Button max,IntPtr h,int m,IntPtr wp,IntPtr lp,ref bool done){
  const int HitMax=9;void face(string? tag){if(!Equals(max.Tag,tag))max.Tag=tag;}
  switch(m){
   case 0x84:
    if(max.IsVisible&&PresentationSource.FromVisual(max)!=null){var p=max.PointFromScreen(new Point((short)(lp.ToInt64()&0xFFFF),(short)(lp.ToInt64()>>16&0xFFFF)));if(p.X>=0&&p.Y>=0&&p.X<max.ActualWidth&&p.Y<max.ActualHeight){done=true;return HitMax;}}
    face(null);break;
   case 0xA0:if(wp==HitMax){if(max.Tag==null){face("Hot");var t=new TrackMouse{Size=Marshal.SizeOf<TrackMouse>(),Flags=0x12,Window=h};TrackMouseEvent(ref t);}}else face(null);break;
   case 0x2A2:face(null);break;
   case 0xA1:case 0xA3:if(wp==HitMax){face("Down");done=true;}break;
   case 0xA2:if(wp==HitMax){bool pressed=Equals(max.Tag,"Down");face(null);done=true;if(pressed)Toggle(w);}break;
  }
  return IntPtr.Zero;
 }
 [StructLayout(LayoutKind.Sequential)]struct TrackMouse{public int Size;public uint Flags;public IntPtr Window;public uint Hover;}
 [DllImport("user32.dll")]static extern bool TrackMouseEvent(ref TrackMouse t);
 [DllImport("user32.dll")]static extern int GetSystemMetrics(int index);
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
 /// <summary>The taskbar keeps the full title. The bar inside the app does not repeat the app's name.</summary>
 sealed class ShortTitle:System.Windows.Data.IValueConverter{
  internal static readonly ShortTitle Only=new();
  public object Convert(object? value,Type t,object? p,System.Globalization.CultureInfo c){var s=value as string??"";const string app="PaxCue";if(s.StartsWith("PaxCue  |  ",StringComparison.Ordinal))return "";return s.StartsWith(app+" - ",StringComparison.Ordinal)||s.StartsWith(app+" | ",StringComparison.Ordinal)||s.StartsWith(app+" · ",StringComparison.Ordinal)||s.StartsWith(app+" • ",StringComparison.Ordinal)?s[app.Length..].TrimStart(' ','-','|','·','•'):s;}
  public object ConvertBack(object? value,Type t,object? p,System.Globalization.CultureInfo c)=>throw new NotSupportedException();
 }
}
