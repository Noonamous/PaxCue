using System.Windows.Input;
using System.Windows;

namespace PresenterStudio;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
#if !MAC
    // The selected WPF desk owns this process. Do not change the worker executable,
    // child processes, pool maximums or the runtime's I/O completion minimum.
    internal static (bool Ready, string Detail) CaptureWorkers { get; private set; } =
        (false, "Startup worker minimum not checked.");

    static (bool Ready, string Detail) ConfigureCaptureWorkers()
    {
        const int floor = 16;
        try
        {
            System.Threading.ThreadPool.GetMinThreads(out int before, out int io);
            bool change = before < floor;
            bool accepted = !change || System.Threading.ThreadPool.SetMinThreads(floor, io);
            System.Threading.ThreadPool.GetMinThreads(out int workers, out int actualIO);
            bool ready = accepted && workers >= Math.Max(before, floor) && actualIO == io;
            string action = !change ? "unchanged" : accepted ? "accepted" : "refused";
            return (ready, $"Worker minimum {before} -> {workers} (floor {floor}, {action}). I/O minimum {io} -> {actualIO}.");
        }
        catch (Exception error) when (error is NotSupportedException or System.Security.SecurityException)
        {
            return (false, "Cannot configure the worker minimum: " + error.GetType().Name);
        }
    }
#endif

    protected override void OnStartup(StartupEventArgs e)
    {
#if !MAC
        CaptureWorkers = ConfigureCaptureWorkers();
        if (!CaptureWorkers.Ready) System.Diagnostics.Trace.TraceWarning(CaptureWorkers.Detail);
#endif
        // Register once for every WPF tool, modal sheet and detached output, including
        // child windows created after the show has started. Ordinary typing stays local.
        EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent,
            new KeyEventHandler((sender, key) =>
            {
                if (sender is MainWindow || Current.MainWindow is not MainWindow console) return;
                console.MonitorSafetyKey(sender, key);
            }));
        // WPF fires Button.Click for each Enter keydown. One press must not
        // take several slides or turn a blackout back off after a quick reply.
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Button), Keyboard.PreviewKeyDownEvent,
            new KeyEventHandler((_, key) =>
            {
                if (key.Key == Key.Enter && key.IsRepeat) key.Handled = true;
            }));
#if !MAC
        // Checks run in their own evidence folder and must fail loudly.
        if (!e.Args.Contains("--verify"))
        {
            var start = SingleDesk.Enter(Studio.Core.AppPlaces.Home);
            if (start == SingleDesk.Start.AlreadyOpen) Environment.Exit(0);
            if (start == SingleDesk.Start.NotAnswering && System.Windows.MessageBox.Show(
                PresenterStudio.MainWindow.T("PaxCue is already open from this folder but is not answering. Open another copy anyway? Screens may already be in use."),
                "PaxCue", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) Environment.Exit(0);
            DispatcherUnhandledException += (_, fault) =>
                fault.Handled = PresenterStudio.MainWindow.OpenDesk?.IsLoaded == true && PresenterStudio.MainWindow.OpenDesk.ContainFault(fault.Exception, "window");
            AppDomain.CurrentDomain.UnhandledException += (_, fault) =>
                PresenterStudio.MainWindow.OpenDesk?.SaveLastChance(fault.ExceptionObject as Exception, "background");
            SessionEnding += (_, leaving) => leaving.Cancel = PresenterStudio.MainWindow.OpenDesk?.HoldSignOut() == true;
        }
#endif
        base.OnStartup(e);
#if PAX_CLASSIC
        // Construct the selected window once. Its own InitializeComponent
        // resolves the compiled XAML in the Classic view assembly.
        var desk = new MainWindow();
        MainWindow = desk;
        desk.Show();
#endif
    }
}

