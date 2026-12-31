using System.Windows;
using System.Windows.Media;

namespace PresenterStudio;

public partial class MainWindow
{
    // The primary Windows work area is reserved for the operator. Do not
    // cascade the console or a startup panel onto a connected room display.
    internal static Rect OperatorBounds(Rect work,double width,double height)
    {
        double w=Math.Min(work.Width,width),h=Math.Min(work.Height,height);
        return new Rect(work.Left+Math.Floor((work.Width-w)/2),
            work.Top+Math.Floor((work.Height-h)/2),w,h);
    }
    internal static void PlaceOperatorWindow(Window window,Rect work)
    {
        if(work.IsEmpty||work.Width<=0||work.Height<=0)return;
        var rectangle=OperatorBounds(work,window.Width,window.Height);
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Width=rectangle.Width;window.Height=rectangle.Height;
        window.Left=rectangle.Left;window.Top=rectangle.Top;
    }

    // A laptop set to 125% or 150% may have less than 640 logical pixels
    // above the taskbar. Keep the full keyboard-accessible desk reachable
    // in that case. WPF lays out real controls and rasterizes the text at
    // the destination DPI. No output Window, capture or slide is transformed.
    const double MinimumDeskWidth=1060,MinimumDeskHeight=640;
    void FitOperatorArea(Rect work)
    {
        if(work.IsEmpty||work.Width<=0||work.Height<=0)return;
        MinWidth=Math.Min(work.Width,MinimumDeskWidth);
        MinHeight=Math.Min(work.Height,MinimumDeskHeight);
        PlaceOperatorWindow(this,work);
    }
    void FitOperatorContent()
    {
        if(ActualWidth<=0||ActualHeight<=38)return;
        double scale=Math.Min(1,Math.Min(ActualWidth/MinimumDeskWidth,(ActualHeight-38)/(MinimumDeskHeight-38)));
        if(scale>=1)
        {
            if(Host.LayoutTransform!=Transform.Identity)Host.LayoutTransform=Transform.Identity;
            return;
        }
        if(Host.LayoutTransform is ScaleTransform former&&Math.Abs(former.ScaleX-scale)<.00001)return;
        var fit=new ScaleTransform(scale,scale);
        fit.Freeze();Host.LayoutTransform=fit;
    }
}
