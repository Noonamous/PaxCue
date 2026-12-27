using System.Windows.Input;
using System.Windows;

namespace PresenterStudio;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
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
        base.OnStartup(e);
    }
}

