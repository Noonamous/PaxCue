using System.Diagnostics;
using System.IO;
using System.Windows;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // Existing Settings changes can already be queued. Compare with the language
    // used to construct the desk, not just the latest preference on disk.
    string? deskLanguage;

    bool SetupNeedsActivation(SessionPreferences previous, SessionPreferences saved) =>
        (saved.Theme ?? previous.Theme ?? OperatorAppearance.Current) != OperatorAppearance.Current ||
        saved.Language != (deskLanguage ?? previous.Language);

    // Called only after the wizard has committed its preferences and closed.
    // Leave the modal dispatcher frame before closing any other window.
    void FinishSetupActivation(bool first, bool pristine, SessionPreferences previous,
        SessionPreferences saved, Action? after = null)
    {
        bool activate = SetupNeedsActivation(previous, saved);
        if (!activate && after == null) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!IsVisible) return;
            bool idle = pristine;
#if !MAC
            idle = idle && SetupDeskIdle();
            if (activate && first && idle && RestartForSetup(saved, after)) return;
#endif
            if (activate)
            {
                state.Text = T("Changes to the theme or language take effect the next time you open PaxCue.");
                messageAt = DateTime.UtcNow.AddSeconds(15);
            }
            if (after != null && idle) Attempt(after);
        }));
    }

    // Even a black audience can have a presentation in progress or a message
    // on stage. Treat a cleared announcement as a prior take, too.
    static bool SetupRehearsalIdle(Snapshot frame) =>
        frame is { AudienceBlack: true, Current: null, AnnouncementCurrent: null, TakeSerial: 0, CueSerial: 0,
            Layers.Count: 0, Drawing: null, TimerDeadline: null, StageMessage: "" } &&
        frame.NamedTimerStates?.Any(timer => timer.Running) != true;

#if !MAC
    // This is stricter than the normal Close command. The operator never has to
    // answer a save prompt, disarm a device, or interrupt playback for a theme.
    bool SetupDeskIdle() =>
        !verify && SingleDesk.Held && !signingOut && !welcomeDue && !Dispatcher.HasShutdownStarted &&
        Application.Current.MainWindow == this && Application.Current.Windows.Count == 1 &&
        startupIssue == null && interrupted == null && activeEditorMode == null && screenGuide == null &&
        ReferenceEquals(doc, startupDemo) && !documentDirty && savedWorkspace == null &&
        SetupRehearsalIdle(engine.State) &&
        outputs.Count == 0 && destinations.Count == 0 && !NeedsAwake && !recordingEnding && !streamEnding &&
        cueRecording == null && cueStream == null && !TimedAutomationActive && !deviceRouter.Armed &&
        !CaptureProtected && !audioInput.Running && !liveInput.Running && !networkVideo.Running &&
        !visualDeck.Running && !audioDeck.Running && media.VideoCount == 0 && media.AudioToken == Guid.Empty &&
        !media.AudioPlaying && media.TailCount == 0 && media.EffectCount == 0 && !WebPages.Shared.Running &&
        importOperation == null && nativeExport == null && packageOperation == null &&
        showApi == null && lighting == null && timecode == null && ltcInput == null && citp == null &&
        midiInput == null && localControl == null && webControl == null && teamServer == null &&
        follower == null && leaders.Count == 0;

    bool RestartForSetup(SessionPreferences saved, Action? after)
    {
        // Reuse our installed dotnet host and normal entry assembly, even from
        // Classic. Never run a user-selected file or replay arbitrary parameters.
        var host = Environment.ProcessPath;
        var folder = AppContext.BaseDirectory;
        if (host == null || !Path.GetFileName(host).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(host)) return false;
        string[] files = ["PaxCue.dll", "PaxCue.Classic.dll", "Studio.Core.dll", "PaxCue.deps.json",
            "PaxCue.runtimeconfig.json", "PaxCue.Worker.dll", "PaxCue.Worker.deps.json", "PaxCue.Worker.runtimeconfig.json"];
        if (!files.All(file => File.Exists(Path.Combine(folder, file)))) return false;
        var persisted = preferenceStore?.Read();
        if (persisted?.SetupComplete != true || persisted.Theme != saved.Theme ||
            persisted.Language != saved.Language) return false;
        var launch = new ProcessStartInfo(host)
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true
        };
        launch.ArgumentList.Add(Path.Combine(folder, "PaxCue.dll"));
        if (after == ImportProPresenter) launch.ArgumentList.Add("--setup-import-pro");
        else if (after == ChartImport) launch.ArgumentList.Add("--setup-import-chart");
        else if (after == NewPresentation) launch.ArgumentList.Add("--setup-new-presentation");
        else if (after != null) return false;

        // Close is synchronous. Only a completed close releases the desk lock.
        // A cancelled close must never schedule a restart on a later service exit.
        bool closed = false;
        void ClosedForSetup(object? sender, EventArgs e) => closed = true;
        Closed += ClosedForSetup;
        try { Close(); }
        finally { Closed -= ClosedForSetup; }
        if (!closed) return false;
        if (SingleDesk.Held)
        {
            // The disk has not answered, so this copy still owns the profile. Do not start a second one over it.
            System.Windows.MessageBox.Show(T("Setup was saved. Open Launch PaxCue.cmd to continue."), "PaxCue", MessageBoxButton.OK, MessageBoxImage.Warning);
            return true;
        }
        try
        {
            using var started = Process.Start(launch);
            if (started == null) throw new InvalidOperationException("PaxCue could not start.");
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            System.Windows.MessageBox.Show(T("Setup was saved. Open Launch PaxCue.cmd to continue.") +
                "\n\n" + error.Message, "PaxCue", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        return true;
    }

    void InitSetupActivation()
    {
        deskLanguage = sessionPrefs.Language;
        if (welcomeDue || sessionPrefs.SetupComplete != true || !SingleDesk.Held) return;
        // A one-launch handoff can only open one of the three interactive setup
        // dialogs. It cannot supply a file, commit a change, or send a live cue.
        Action? after = Environment.GetCommandLineArgs() switch
        {
            [_, "--setup-import-pro"] => ImportProPresenter,
            [_, "--setup-import-chart"] => ChartImport,
            [_, "--setup-new-presentation"] => NewPresentation,
            _ => null
        };
        if (after == null) return;
        ContentRendered += ContinueSetup;
        void ContinueSetup(object? sender, EventArgs e)
        {
            ContentRendered -= ContinueSetup;
            if (IsVisible && SetupDeskIdle()) Attempt(after);
        }
    }
#endif
}
