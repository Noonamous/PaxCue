using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow
{
    async Task<string> VerifyWelcome()
    {
        var savedPrefs = sessionPrefs;
        var savedStore = preferenceStore;
        var original = doc;
        string path = Path.Combine(VerificationFiles.Folder, "preferences", "session.json");
        var store = new SessionPreferenceStore(path);
        var primary = new FoundScreen("OPERATOR", 1440, 860, true);
        var room = new FoundScreen("ROOM", 1920, 1080, false);
        var band = new FoundScreen("BAND", 1920, 1080, false);
        FoundScreen[] connected = [primary];
        void Need(bool ok, string what) { if (!ok) throw new InvalidDataException("Setup: " + what); }
        WelcomeGuide Begin(bool first)
        {
            var w = welcome = new WelcomeGuide(this, first, () => connected);
            Present(w.Sheet);
            return w;
        }
        async Task Settle()
        {
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            welcome?.Sheet.UpdateLayout();
        }
        Button Key(string name) => Within<Button>(welcome!.Sheet).First(b => b.Content as string == name);
        async Task Click(string name)
        {
            Key(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
        }
        void Shot(string name)
        {
            var window = welcome!.Sheet;
            var content = (FrameworkElement)window.Content;
            Need(content.ActualWidth > 0 && content.ActualHeight > 0, "layout");
            foreach (var button in Within<Button>(content).Where(b => b.Content is string && b.IsVisible))
            {
                var pt = button.TranslatePoint(new Point(), content);
                Need(pt.X >= -1 && pt.X + button.ActualWidth <= content.ActualWidth + 1, "button width " + button.Content);
            }
            SaveVisual("setup-" + name + ".png", content);
        }
        try
        {
            preferenceStore = store;
            sessionPrefs = new SessionPreferences(SetupComplete:false);
            var w = Begin(true); await Settle();
            Shot("welcome"); await Click("Skip setup");
            Need(store.Read().SetupComplete == true && !store.Read().RestoreLast && ReferenceEquals(doc, original), "skip");
            byte[] before = File.ReadAllBytes(path);
            w = Begin(false); await Click("Get started");
            Within<CheckBox>(w.Sheet).First().IsChecked = true;
            Within<CheckBox>(w.Sheet).First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Click("Next"); Shot("single");
            await Click("Back"); Need(Within<CheckBox>(w.Sheet).First().IsChecked == true,"back");
            await Click("Cancel"); Need(before.SequenceEqual(File.ReadAllBytes(path)), "cancel");
            w = Begin(true); await Click("Get started"); await Click("Skip this step");
            Need(!Within<Button>(w.Sheet).Any(b=>b.Content as string=="Test for 5s"),"no external display");
            connected = [primary, room, band]; await Click("Refresh displays");
            var picks = Within<ComboBox>(w.Sheet).ToArray();
            Need(picks.Length == 2 && picks.All(p=>p.SelectedIndex==0), "all outputs off");
            picks[0].SelectedIndex=1; picks[1].SelectedIndex=2; await Settle();
            Shot("displays");
            Need(w.TestCount==0,"no implicit test");
            await Click("Test for 5s"); Need(w.TestCount==1&&outputs.Count==0,"deliberate test");
            await Click("Next"); Need(w.TestCount==0,"test stopped on navigation");
            Within<ComboBox>(w.Sheet).Single().SelectedItem="Chords + lyrics";
            await Settle(); Shot("stage"); await Click("Try next cue");
            w.Sheet.Width=510; w.Sheet.Height=405; await Settle(); Shot("compact");
            startupDemo=doc; w.Sheet.Width=760; w.Sheet.Height=562; await Click("Next"); Shot("finish"); startupDemo=null;
            connected=[primary]; await Click("Open rehearsal");
            Need(w.Step==2 && before.SequenceEqual(File.ReadAllBytes(path)), "changed topology");
            connected=[primary,room,band]; await Click("Refresh displays"); await Click("Next"); await Click("Next");
            await Click("Open rehearsal");
            var persisted=store.Read();
            var rehearsal=WithRehearsalScreens(Workspace.Demo(),persisted,connected);
            Need(persisted.RehearsalStage=="Chords + lyrics" && rehearsal.Displays is { Length:2 } screens &&
                 screens.Any(s=>s.Device=="ROOM"&&!s.Stage) && screens.Any(s=>s.Device=="BAND"&&s.Stage),"saved roles and layout");
            Need(WithRehearsalScreens(Workspace.Demo(),persisted,[primary]).Displays==null,"disconnected");
            Need(ReferenceEquals(doc,original)&&outputs.Count==0&&destinations.Count==0&&engine.State.AudienceBlack&&engine.State.Current==null,"existing workspace and output isolation");
            return "Setup passed: skip, cancel, back, individual skip, one screen, simulated displays, test isolation, hot unplug, stage, compact, persistence and live safety.";
        }
        finally
        {
            welcome?.Sheet.Close();
            sessionPrefs=savedPrefs; preferenceStore=savedStore;
        }
    }
}
