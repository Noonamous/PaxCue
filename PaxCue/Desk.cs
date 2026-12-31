using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
/// <summary>The few things about windows and screens that only Windows itself can do. The Mac version has its own.</summary>
static class SystemDesk{
 /// <summary>Turns something to read upward, taking the room it needs that way.</summary>
 /// <summary>On Windows the menus stay in the title bar. A Mac shows them at the top of the screen.</summary>
 internal static void Menus(Window w,System.Windows.Controls.DockPanel bar){}
 internal static UIElement Upright(FrameworkElement e){e.LayoutTransform=new System.Windows.Media.RotateTransform(-90);return e;}
 /// <summary>Shows only the rows that pass, or all of them.</summary>
 internal static void Filter(System.Windows.Controls.ItemsControl list,Predicate<object>? keep)=>list.Items.Filter=keep;
 /// <summary>Puts a window exactly over a whole screen, without bringing it to the front of the keyboard.</summary>
 internal static void Cover(Window w,Forms.Screen screen)=>w.SourceInitialized+=(_,_)=>{var b=screen.Bounds;SetWindowPos(new WindowInteropHelper(w).Handle,IntPtr.Zero,b.X,b.Y,b.Width,b.Height,0x14);};
 /// <summary>Where a window really is now, or nothing when that cannot be told.</summary>
 internal static RoutePlacement? Placement(Window window){
  try{var handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero||!GetWindowRect(handle,out var native))return null;var screen=Forms.Screen.FromHandle(handle);return new(screen.DeviceName,new(native.Left,native.Top,native.Right-native.Left,native.Bottom-native.Top));}catch{return null;}
 }
 /// <summary>Calls back whenever the pointer may have moved during a drag, until it is disposed.</summary>
 internal static IDisposable WhileDragging(UIElement source,Action moved){
  GiveFeedbackEventHandler feedback=(_,e)=>{moved();e.UseDefaultCursors=true;e.Handled=true;};QueryContinueDragEventHandler going=(_,_)=>moved();source.GiveFeedback+=feedback;source.QueryContinueDrag+=going;return new Ending(()=>{source.GiveFeedback-=feedback;source.QueryContinueDrag-=going;});
 }
 sealed class Ending(Action end):IDisposable{public void Dispose()=>end();}
 /// <summary>The mouse goes through this window to whatever is under it.</summary>
 internal static void PassThrough(Window w){var h=new WindowInteropHelper(w).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x20|0x80|0x08000000);}
 /// <summary>Keeps a window beside the pointer, over everything.</summary>
 internal static void Follow(Window w,Point at){if(!GetCursorPos(out var p))return;var h=new WindowInteropHelper(w).Handle;if(h==IntPtr.Zero)return;double s=VisualTreeHelper.GetDpi(w).DpiScaleX;SetWindowPos(h,new IntPtr(-1),p.X-(int)(at.X*s),p.Y-(int)(at.Y*s),0,0,0x0001|0x0010|0x0200);}
 /// <summary>Asks for a printer and prints the pages, made to fit its paper. False when nothing was printed.</summary>
 internal static bool Print(Func<Size,List<DrawingVisual>> pages,string name,Size chosen){var d=new System.Windows.Controls.PrintDialog();if(d.ShowDialog()!=true)return false;var s=new Size(d.PrintableAreaWidth,d.PrintableAreaHeight);d.PrintDocument(new ChartPages.Sheets(pages(s),s),name);return true;}
 /// <summary>Asks Windows not to sleep or turn screens off while this is on. The request ends with the program.</summary>
 internal static bool StayAwake(bool on)=>SetThreadExecutionState(on?0x80000003:0x80000000)!=0;
 internal static bool ScreenSaverOn(){
  try{int active=0;if(!SystemParametersInfo(0x10,0,ref active,0)||active==0)return false;using var desk=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");return desk?.GetValue("SCRNSAVE.EXE") is string{Length:>0};}
  catch(Exception e) when(e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException){return false;}
 }
 /// <summary>The monitor and connector behind a display name. DISPLAY2 alone can mean a different screen after a cable moves.</summary>
 internal static string MonitorHardware(string device){
  var found=new DisplayDevice{Size=Marshal.SizeOf<DisplayDevice>()};return EnumDisplayDevices(device,0,ref found,1)?found.Id:"";
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct DisplayDevice{public int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Text;public int Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Key;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="EnumDisplayDevicesW")]static extern bool EnumDisplayDevices(string device,uint index,ref DisplayDevice found,uint flags);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]static extern bool SystemParametersInfo(uint action,uint first,ref int value,uint change);
 [DllImport("kernel32.dll")]static extern uint SetThreadExecutionState(uint flags);
 [StructLayout(LayoutKind.Sequential)]struct Spot{public int X,Y;}
 [StructLayout(LayoutKind.Sequential)]struct NativeRect{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")]static extern bool GetCursorPos(out Spot p);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int t,uint flags);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
}
