using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // Runs at the end of the isolated --welcome pass, in both view assemblies.
    async Task VerifyManualSetupActivation()
    {
        if (!verify || outputs.Count != 0 || destinations.Count != 0 || physicalRoutes.Count != 0)
            throw new InvalidOperationException("The setup rehearsal requires an isolated desk.");
        var oldStore = preferenceStore;
        var oldPrefs = sessionPrefs;
        var oldDemo = startupDemo;
        var store = new SessionPreferenceStore(Path.Combine(VerificationFiles.Folder, "manual-setup", "session.json"));
        bool closeRequested = false;
        void ProtectDesk(object? sender, CancelEventArgs e) { closeRequested = true; e.Cancel = true; }
        Closing += ProtectDesk;
        try
        {
            preferenceStore = store;
            // Exercise migration using a synthetic, saved rehearsal. Only the
            // preference file is copied. The old workspace and profile stay put.
            var previous = Path.Combine(VerificationFiles.Folder, "earlier");
            Directory.CreateDirectory(previous);
            string profile = Path.Combine(previous, "Preferences", "session.json");
            var show = WorkspaceFiles.SaveAs(Path.Combine(previous, "Sunday.presenter.json"), doc, null, true);
            string other = OperatorAppearance.Current == "Classic" ? "Pax" : "Classic";
            new SessionPreferenceStore(profile).Write(
                new SessionPreferences(RestoreLast: true, Theme: other, Language: "es").Touch(show.Path, playlist));
            var bytes = File.ReadAllBytes(profile);
            startupDemo = doc;
            sessionPrefs = new SessionPreferences(SetupComplete: false, Theme: OperatorAppearance.Current);
            OpenWelcome(true);
            welcome!.Earlier(PriorSettings.Read(previous, AppPlaces.Home));
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            Within<Button>(welcome.Sheet).Single(b => b.Content as string == T("Use these settings"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            var imported = store.Read();
            if (welcome != null || !imported.RestoreLast || imported.Recent?.FirstOrDefault()?.Path != show.Path ||
                imported.Theme != other || imported.Language != "es" || imported.SetupComplete != true ||
                !bytes.SequenceEqual(File.ReadAllBytes(profile)) || WorkspaceFiles.Hash(show.Path) != show.Hash)
                throw new InvalidDataException("Earlier setup did not preserve the startup choice and original files.");

            sessionPrefs = new SessionPreferences(SetupComplete: true, Theme: OperatorAppearance.Current);
            var original = doc;
            var standby = engine.State;
            var countdown = new TimerRuntime(Guid.NewGuid(), "Doors", NamedTimerMode.Countdown, 60, 60, DateTimeOffset.UtcNow, true);
            if (!SetupRehearsalIdle(standby) ||
                SetupRehearsalIdle(standby with { TimerDeadline = DateTimeOffset.UtcNow.AddMinutes(5) }) ||
                SetupRehearsalIdle(standby with { NamedTimerStates = [countdown] }) ||
                SetupRehearsalIdle(standby with { AnnouncementCurrent = engine.Sequence[0] }) ||
                SetupRehearsalIdle(standby with { Drawing = Scene.Text("Rehearsal") }) ||
                SetupRehearsalIdle(standby with { StageMessage = "Private stage direction" }) ||
                SetupRehearsalIdle(standby with { CueSerial = 1 }))
                throw new InvalidDataException("Setup did not distinguish an idle desk from an active rehearsal.");
            if (!engine.Take(0) || engine.State.AudienceBlack) throw new InvalidDataException("No rehearsal cue.");
            bool refused = false;
            try { OpenWelcome(false); }
            catch (InvalidOperationException) { refused = true; }
            if (!refused || welcome != null) throw new InvalidDataException("Setup opened while a cue was visible.");

            // Blackout permits Help > Setup. The current cue and its successor
            // must survive the entire visit, including the queued activation.
            engine.Blackout();
            var before = engine.State;
            if (SetupRehearsalIdle(before)) throw new InvalidDataException("A cue under blackout is not idle.");
            var order = engine.Sequence;
            OpenWelcome(false);
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            var wizard = welcome!;
            Named<ListBox>(wizard.Sheet, T("Operator theme")).SelectedIndex = other == "Pax" ? 1 : 0;
            Named<ComboBox>(wizard.Sheet, T("Language")).SelectedIndex = 1;
            wizard.Go(2); // Capture the same display topology the finish page validates.
            wizard.Go(4);
            wizard.Sheet.UpdateLayout();
            var save = Within<Button>(wizard.Sheet).Single(b => b.Content as string == "Guardar ajustes");
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

            var saved = store.Read();
            if (saved.Theme != other || saved.Language != "es" ||
                !SetupNeedsActivation(oldPrefs, saved) || closeRequested || welcome != null || !IsLoaded ||
                !ReferenceEquals(doc, original) || !ReferenceEquals(engine.State, before) ||
                !ReferenceEquals(engine.Sequence, order) || outputs.Count != 0 || destinations.Count != 0)
                throw new InvalidDataException("Manual setup failed to stage preferences without changing the rehearsal.");
            engine.Blackout();
            if (engine.State.AudienceBlack || engine.State.Current != before.Current ||
                engine.State.Next != before.Next || engine.State.TakeSerial != before.TakeSerial)
                throw new InvalidDataException("Manual setup changed the cue under blackout.");
        }
        finally
        {
            Closing -= ProtectDesk;
            if (!engine.State.AudienceBlack) engine.Blackout();
            welcome?.Sheet.Close();
            startupDemo = oldDemo;
            preferenceStore = oldStore;
            sessionPrefs = oldPrefs;
        }
    }
}
