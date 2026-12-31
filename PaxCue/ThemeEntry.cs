extern alias classic;
using System.IO;
using System.Windows;
using Studio.Core;
namespace PresenterStudio;

/// <summary>
/// Choose the native WPF visual tree once, before any Window, Surface, device or
/// session exists. Both use the same process, launcher, Studio.Core and worker.
/// No visual change tears down the running operator or constructs a second engine.
/// </summary>
internal static class ThemeEntry
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (!WindowsRuntime.IsSupported()) return WindowsRuntime.Refuse();
        OperatorWeb.UsePax = OperatorAppearance.Startup(AppPlaces.Home,args)=="Pax";
        if(!OperatorWeb.UsePax)
        {
            var classicApp=new classic::PresenterStudio.App();
            return classicApp.Run();
        }
        var app=new App();
        app.InitializeComponent();
        return app.Run();
    }
}
