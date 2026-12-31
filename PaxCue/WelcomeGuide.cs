using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    bool welcomeDue;
    Workspace? startupDemo;
    WelcomeGuide? welcome;

    // Detect a new portable profile before any UI defaults are persisted.
    // A missing field in an older session is not a new installation.
    void CheckWelcome()
    {
        string home = AppPlaces.Home;
        try
        {
            bool prior = File.Exists(Path.Combine(home, "Preferences", "session.json"));
            bool work = sessionPrefs.Recent is { Length: > 0 } ||
                Directory.EnumerateFiles(home, "*.presenter.json").Any() ||
                new[] { "Recovery", "ImportedMedia", "Team" }.Any(n => Directory.Exists(Path.Combine(home, n)));
            welcomeDue = !work && (!prior || sessionPrefs.SetupComplete == false);
            if (welcomeDue) sessionPrefs = sessionPrefs with { SetupComplete = false };
            // Only a genuinely new profile gets the one-step transport and a closed media bin.
            if (!prior && !work) sessionPrefs = sessionPrefs with { NextBar = true, HideMedia = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { welcomeDue = false; }
    }

    static Workspace WithRehearsalScreens(Workspace demo, SessionPreferences prefs, FoundScreen[] monitors)
    {
        var choices = (prefs.RehearsalScreens ?? [])
            .Where(c => c is { Role: ScreenRole.Stage or ScreenRole.Audience } &&
                monitors.Any(d => !d.Primary && d.Device == c.Device))
            .DistinctBy(c => c.Device, StringComparer.OrdinalIgnoreCase)
            .Select(c => new ScreenChoice(c.Device, c.Role, "")).ToArray();
        var empty = demo with { Displays = null };
        return choices.Length == 0 ? empty : ScreenSetup.Apply(empty, choices, false);
    }

    void PrepareRehearsal()
    {
        if (savedWorkspace != null || startupIssue != null) return;
        if (sessionPrefs.RehearsalScreens is { Length: > 0 })
        {
            try { doc = WithRehearsalScreens(doc, sessionPrefs, FindScreens()); }
            catch (Exception e) { startupIssue = "Check rehearsal screens in Help > PaxCue setup. " + e.Message; }
        }
        startupDemo = doc;
    }

    void FirstWelcome(object? sender, EventArgs args)
    {
        ContentRendered -= FirstWelcome;
        if (IsVisible && welcomeDue && ReferenceEquals(doc, startupDemo)) Attempt(() => OpenWelcome(true));
    }

    void OpenWelcome(bool first)
    {
        RequireEditing();
        if (welcome != null) { welcome.Sheet.Activate(); return; }
        if (outputs.Count > 0 || destinations.Count > 0 || screenGuide != null || activeEditorMode != null ||
            recorder != null || recordingOpening || recordingEnding || streamOpening || streamEnding || !engine.State.AudienceBlack)
            throw new InvalidOperationException("Return to standby and close active screens and editors before setup.");
        welcome = new WelcomeGuide(this, first, FindScreens);
        Present(welcome.Sheet);
    }

    sealed class WelcomeGuide
    {
        readonly MainWindow desk;
        readonly bool first;
        readonly Func<FoundScreen[]> detect;
        readonly SessionPreferences original;
        internal readonly Window Sheet;
        readonly StackPanel body = new();
        readonly Grid root = new() { Background = Ui.Ground };
        readonly UniformGrid progress = new() { Rows = 1, Columns = 4 };
        readonly WrapPanel actions = new() { HorizontalAlignment = HorizontalAlignment.Right };
        readonly TextBlock status = RawText("", 13, Ui.Bad);
        readonly TextBlock stepName = RawText("", 14, Ui.Soft, true);
        readonly Image brand = PaxIdentity.Signature(34);
        readonly ScrollViewer scroll;
        readonly DispatcherTimer timeout = new() { Interval = TimeSpan.FromSeconds(5) };
        readonly Dictionary<string, Window> tests = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, ScreenRole> roles = new(StringComparer.OrdinalIgnoreCase);
        FoundScreen[] monitors = [];
        internal int Step { get; private set; }
        bool restore, committed;
        string layout, theme, language, folder;
        bool themeChanged, languageChanged;
        // Preview translations only inside the wizard. Cancel leaves the
        // running operator and the global language dictionary untouched.
        Dictionary<string,string> phrases;
        string Local(string key)=>phrases.GetValueOrDefault(key,key);
        Button? focus, leave;
        internal int TestCount => tests.Count;

        internal WelcomeGuide(MainWindow owner, bool fresh, Func<FoundScreen[]> screens)
        {
            desk = owner; first = fresh; detect = screens; original = desk.sessionPrefs;
            restore = original.RestoreLast;
            theme = original.Theme ?? OperatorAppearance.Current;
            language = original.Language;
            phrases = ReadPhrases(language);
            folder = original.WorkspaceFolder ?? "";
            layout = BuiltinLayouts.Contains(original.RehearsalStage ?? "") ? original.RehearsalStage! : "Current + next";
            ResetRoles();
            var area = SystemParameters.WorkArea;
            Sheet = desk.Sheet("PaxCue setup", root, 760, 600);
            Sheet.MinWidth = Math.Min(490, area.Width);
            Sheet.MinHeight = Math.Min(340, area.Height);
            Sheet.Width = Math.Min(760, area.Width);
#if PAX_CLASSIC
            Sheet.WindowStartupLocation = WindowStartupLocation.CenterScreen;
#else
            PlaceOperatorWindow(Sheet,area);
#endif
            Sheet.Icon = ((Window)owner).Icon;
            Sheet.UseLayoutRounding = true;
            Sheet.Closed += (_, _) => {
                SystemEvents.DisplaySettingsChanged -= Changed;
                StopTests();
                desk.welcome = null;
                if (first && !committed) Skip();
            };
            Sheet.Loaded += (_, _) => focus?.Focus();
            Sheet.Deactivated += (_, _) => StopTests();
            SystemEvents.DisplaySettingsChanged += Changed;
            timeout.Tick += (_, _) => { StopTests(); status.Text = Local("Test ended. Outputs are still off."); };
            foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
                root.RowDefinitions.Add(new RowDefinition { Height = h });
            var top = new DockPanel { Margin = new Thickness(32, 19, 28, 12) };
            var skip = Button(first ? "Skip setup" : "Cancel", Sheet.Close);
            leave = skip; skip.TabIndex = 90;
            DockPanel.SetDock(skip, Dock.Right); top.Children.Add(skip);
            var heading = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brand.Margin = new Thickness(0);
            brand.HorizontalAlignment = HorizontalAlignment.Left;
            heading.Children.Add(brand);
            heading.Children.Add(stepName);
            progress.Margin = new Thickness(0, 9, 0, 0);
            progress.Width = 180;
            progress.HorizontalAlignment = HorizontalAlignment.Left;
            heading.Children.Add(progress); top.Children.Add(heading);
            root.Children.Add(top);
            body.Margin = new Thickness(32, 8, 32, 16);
            scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            Grid.SetRow(scroll, 1); root.Children.Add(scroll);
            var foot = new StackPanel { Background = Ui.House };
            foot.Children.Add(new Border { Background = Ui.Line, Height = 1 });
            status.Margin = new Thickness(28, 8, 28, 0);
            status.MinHeight = 0;
            var statusStyle = new Style(typeof(TextBlock));
            var empty = new Trigger { Property = TextBlock.TextProperty, Value = "" };
            empty.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
            statusStyle.Triggers.Add(empty);
            status.Style = statusStyle;
            LiveRegions.Region(status);
            foot.Children.Add(status);
            actions.Margin = new Thickness(10, 14, 24, 14);
            foot.Children.Add(actions);
            Grid.SetRow(foot, 2); root.Children.Add(foot);
            Go(0);
        }

        void Skip()
        {
            // Neither Back, closing the sheet nor skipping commits draft choices.
            var safe = desk.sessionPrefs with { SetupComplete = true };
            desk.sessionPrefs = safe;
            desk.welcomeDue = false;
            try { desk.preferenceStore?.Write(safe); desk.state.Text = "Setup skipped. Open Help > PaxCue setup whenever you’re ready."; }
            catch (Exception e) { desk.state.Text = "Setup skipped for now. Could not remember this choice. " + e.Message; }
        }

        void ResetRoles()
        {
            roles.Clear();
            foreach (var c in original.RehearsalScreens ?? [])
                if (c is { Device.Length: > 0, Role: ScreenRole.Audience or ScreenRole.Stage }) roles[c.Device] = c.Role;
        }
        void Changed(object? sender, EventArgs args) => Sheet.Dispatcher.BeginInvoke(new Action(() => {
            if (!Sheet.IsVisible) return;
            StopTests();
            if (Step >= 2) { Go(2); status.Text = Local("Displays changed. Check the assignments again."); }
        }));
        void StopTests()
        {
            timeout.Stop();
            foreach (var w in tests.Values.ToArray()) w.Close();
            tests.Clear();
        }
        void Run(Action action)
        {
            status.Text = "";
            try { action(); }
            catch (Exception e) { StopTests(); status.Text = e.Message; }
        }
        TextBlock Words(string text, double size, Brush? colour = null, bool bold = false) =>
            RawText(Local(text), size, colour, bold);
        static TextBlock RawText(string text, double size, Brush? colour, bool bold = false) => new() {
            Text = text, Foreground = colour ?? Ui.Text, FontSize = size, FontFamily = Ui.Face,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        Button Button(string text, Action run, bool primary = false)
        {
            var button = desk.Mini(text, () => Run(run));
            button.FontSize = 14; button.MinHeight = 36;
            button.Padding = new Thickness(primary ? 19 : 12, 6, primary ? 19 : 12, 6);
            button.Margin = new Thickness(4, 3, 4, 3);
            if (!primary) { button.Background = Brushes.Transparent; button.BorderBrush = Ui.Edge; }
            if (primary) Primary(button);
            button.Content=Local(text);
            AutomationProperties.SetName(button, Local(text));
            return button;
        }
        void WriteChoices(SessionPreferences preferences)
        {
            if (desk.preferenceStore == null) throw new InvalidOperationException(Local("The preferences folder is unavailable."));
            try { desk.preferenceStore.Write(preferences); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                throw new IOException(Local("Could not save setup. Check write access to the Preferences folder and close any app using it. Then try again."),e);
            }
        }
        void Title(string title, string description)
        {
            var h = Words(title, 29, Ui.Text, true);
            h.FontFamily = Ui.Display;
            h.Margin = new Thickness(0, 0, 0, 7);
            AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level1);
            body.Children.Add(h);
            var line = Words(description, 15, Ui.Soft);
            line.Margin = new Thickness(0, 0, 0, Step==4 ? 11 : 20);
            body.Children.Add(line);
        }
        void Line(string symbol, string title, string hint)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var icon = Ui.Glyph(symbol, 19, Ui.Sky);
            icon.Width = 38; icon.Margin = new Thickness(0, 0, 9, 0);
            DockPanel.SetDock(icon, Dock.Left); row.Children.Add(icon);
            var words = new StackPanel();
            words.Children.Add(Words(title, 15, Ui.Text, true));
            words.Children.Add(Words(hint, 13, Ui.Soft));
            row.Children.Add(words); body.Children.Add(row);
        }
        internal void Go(int step)
        {
            StopTests(); Step = step; status.Text = "";
            if(leave!=null){
                var label=Local(first?"Skip setup":"Cancel");leave.Content=label;
                AutomationProperties.SetName(leave,label);
            }
            body.Children.Clear(); actions.Children.Clear(); progress.Children.Clear();
            string[] names = ["Welcome", "Workspace", "Displays", "Stage", "Finish"];
            brand.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
            stepName.Visibility = step == 0 ? Visibility.Collapsed : Visibility.Visible;
            stepName.Text = string.Format(Local("{0} of 4     {1}"),step,Local(names[step]));
            progress.Visibility = step == 0 ? Visibility.Collapsed : Visibility.Visible;
            for (int i = 0; i < 4; i++) progress.Children.Add(new Border { Height = 3, Background = i < step ? Ui.Sky : Ui.Edge, Margin = new Thickness(0, 0, 4, 0) });
            if (step == 0) actions.Children.Add(Button("Bring earlier settings…", ChooseEarlier));
            if (step == 0 && first) actions.Children.Add(Button("Import from ProPresenter…", () => {
                if (!Pristine) throw new InvalidOperationException(Local("Return to standby before finishing setup."));
                desk.RequireEditing();
                var prefs = desk.sessionPrefs with { Theme=theme, Language=language, SetupComplete=true };
                WriteChoices(prefs);
                committed = true; desk.sessionPrefs = prefs; desk.welcomeDue = false;
                Sheet.Close();
                desk.FinishSetupActivation(first, true, original, prefs, desk.ImportProPresenter);
            }));
            if (step > 0) actions.Children.Add(Button("Back", () => Go(step - 1)));
            if (step is > 0 and < 4) actions.Children.Add(Button("Skip this step", () => {
                if (step == 1) { restore = original.RestoreLast; folder = original.WorkspaceFolder ?? ""; }
                if (step == 2) ResetRoles();
                if (step == 3) layout = original.RehearsalStage ?? "Current + next";
                Go(step + 1);
            }));
            switch (step)
            {
                case 0: Intro(); break;
                case 1: WorkspacePage(); break;
                case 2: Displays(); break;
                case 3: Stage(); break;
                case 4: Summary(); break;
            }
            focus = Button(step == 0 ? "Get started" : step == 4 ? (first ? "Open rehearsal" : "Save settings") : "Next",
                () => {
                    if (step == 1) folder = ValidateShowFolder(folder,Local) ?? "";
                    if (step == 4) Finish(null); else Go(step + 1);
                }, true);
            focus.IsDefault = true;
            actions.Children.Add(focus);
            scroll.ScrollToTop();
            if (Sheet.IsLoaded) focus.Focus();
        }
        void ChooseEarlier()
        {
            var pick = new OpenFolderDialog { Title = Local("Choose the earlier PaxCue folder") };
            if (pick.ShowDialog(Sheet) == true) Earlier(PriorSettings.Read(pick.FolderName, AppPlaces.Home));
        }
        // Say exactly what will come over before anything is written.
        internal void Earlier(PriorSettings found)
        {
            StopTests(); Step = 0; status.Text = "";
            body.Children.Clear(); actions.Children.Clear(); progress.Visibility = Visibility.Collapsed;
            brand.Visibility = Visibility.Collapsed;
            stepName.Visibility = Visibility.Visible;
            stepName.Text = "Earlier settings";
            Title("Bring your settings over", "The earlier folder is only read. Nothing in it is changed or removed.");
            var recent = found.Preferences.Recent ?? [];
            var imported = EarlierChoices(found);
            string chosen = Languages().FirstOrDefault(l => l.Id == imported.Language)?.Name ?? "English";
            Line("\uE8B7", recent.Length == 0 ? "No recent shows" : recent.Length == 1 ? "1 recent show" : $"{recent.Length} recent shows",
                (recent.Length == 0 ? "Open your show from File after setup." : string.Join(", ", recent.Take(4).Select(r => System.IO.Path.GetFileName(r.Path).Replace(".presenter.json", "")))
                + (recent.Length > 4 ? $", and {recent.Length - 4} more" : "") + ". The files stay where they are.")
                + (found.Missing.Length > 0 ? $" {found.Missing.Length} could not be found and will be left out." : ""));
            Line("\uE713", "Language, views and rehearsal screens", $"{imported.Theme}  /  {chosen}. " + (found.Preferences.RestoreLast ? "Reopens the last saved workspace at startup." : "Starts with Sunday rehearsal.") +
                (found.Songs.Length > 0 ? " Song usage history is included." : ""));
            if (found.Inside.Length > 0)
                Line("\uE7BA", "Keep the earlier folder", (found.Inside.Length == 1 ? "1 show is" : $"{found.Inside.Length} shows are") +
                    " saved inside it. Use File > Save as to copy it elsewhere before deleting that folder.");
            if (found.Drafts > 0)
                Line("\uE777", "Recovery drafts stay there", "Open the earlier PaxCue if you still need an unsaved draft.");
            if (found.LeftBehind)
                Line("\uE72E", "Set up connections again", "Network control, lighting input and people are not copied, so nothing starts listening by surprise.");
            actions.Children.Add(Button("Back", () => Go(0)));
            focus = Button("Use these settings", () => UseEarlier(found), true);
            focus.IsDefault = true; actions.Children.Add(focus);
            scroll.ScrollToTop();
            if (Sheet.IsLoaded) focus.Focus();
        }
        SessionPreferences EarlierChoices(PriorSettings found)
        {
            var imported = found.Onto(desk.sessionPrefs);
            return imported with { Theme=themeChanged?theme:imported.Theme, Language=languageChanged?language:imported.Language };
        }
        void UseEarlier(PriorSettings found)
        {
            desk.RequireEditing();
            var prefs = EarlierChoices(found);
            bool activate = first && Pristine && desk.SetupNeedsActivation(original,prefs);
            WriteChoices(prefs);
            if (found.Songs.Length > 0)
                desk.BringSongs(found); // Without this the settings are still good, so it only says it.
            committed = true; desk.sessionPrefs = prefs; desk.welcomeDue = false;
            if (activate)
            {
                Sheet.Close();
                desk.FinishSetupActivation(first, true, original, prefs);
                return;
            }
            body.Children.Clear(); actions.Children.Clear();
            brand.Visibility = Visibility.Collapsed;
            stepName.Visibility = Visibility.Visible;
            stepName.Text = "Earlier settings";
            leave!.Visibility = Visibility.Collapsed;
            Title("Settings are ready", "Restart PaxCue to use the saved language and views. Your shows can be opened now.");
            var close = Button("Close", Sheet.Close); actions.Children.Add(close); focus = close;
            if (Pristine && prefs.Recent is { Length: > 0 } shows)
            {
                Line("\uE8B7", System.IO.Path.GetFileName(shows[0].Path).Replace(".presenter.json", ""), "Your most recent show. It opens in standby.");
                focus = Button("Open this show", () => { Sheet.Close(); desk.Dispatcher.BeginInvoke(new Action(() => desk.Attempt(() => desk.OpenWorkspacePath(shows[0].Path)))); }, true);
                actions.Children.Add(focus);
            }
            focus.IsDefault = true; close.IsCancel = true; focus.Focus();
        }
        void Intro()
        {
            var list = desk.ThemeChoice(body,theme,setup:true,previewLanguage:Local);
            list.SelectionChanged += (_,_) => { theme = SelectedTheme(list); themeChanged = true; };
            var languages = LanguageChoiceBox(body,language,Local);
            string displayed=language;
            void Preview()
            {
                if(languages.IsDropDownOpen||languages.SelectedItem is not LanguageChoice choice||displayed==choice.Id)return;
                language=choice.Id;languageChanged=true;phrases=ReadPhrases(language);
                // Rebuild this page after the native combo has finished handling
                // the key or pointer gesture. Keep focus on the language choice.
                Sheet.Dispatcher.BeginInvoke(new Action(()=>{
                    if(Step!=0||!Sheet.IsVisible||!body.IsAncestorOf(languages))return;
                    Go(0);
                    Within<ComboBox>(body).FirstOrDefault()?.Focus();
                }));
            }
            languages.SelectionChanged+=(_,_)=>Preview();
            languages.DropDownClosed+=(_,_)=>Preview();
            var note = Words(first ? "PaxCue applies your choices when you finish setup. Screens start off."
                                   : "Changes to the theme or language take effect the next time you open PaxCue.", 14, Ui.Soft);
            note.Margin = new Thickness(0,7,0,0);
            body.Children.Add(note);
        }
        void WorkspacePage()
        {
            Title("Your workspace", "Choose where to open and save shows. Preferences and recovery drafts stay beside PaxCue.");
            var path = desk.ShowFolderPicker(body,Sheet,folder,Local);
            path.TextChanged += (_,_) => { folder=path.Text;status.Text=""; };
            var box = new CheckBox { Content = Local("Reopen my last saved workspace at startup"), FontSize = 15, Foreground = Ui.Text,
                IsChecked = restore, Margin = new Thickness(0, 5, 0, 7) };
            box.Checked += (_, _) => restore = true;
            box.Unchecked += (_, _) => restore = false;
            body.Children.Add(box);
            body.Children.Add(Words("Leave this off to start with Sunday rehearsal. Neither option resumes a live cue.", 14, Ui.Soft));
            Line("\uE74E", "Keep a separate copy", "Before upgrading, use File > Save as to keep a copy outside this folder.");
        }
        void Displays()
        {
            monitors = detect();
            Title("Choose your displays", "Keep the primary screen for the operator. Assign other screens for Sunday rehearsal, or leave them unused. Saved shows keep their own routes.");
            foreach (var (screen, i) in monitors.Select((screen, i) => (screen, i)))
            {
                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
                string label = string.Format(Local("Screen {0}"),i+1);
                if (!screen.Primary)
                {
                    var role = new ComboBox { ItemsSource = new[] { Local("Not used"), Local("Audience"), Local("Stage") },
                        SelectedIndex = (int)roles.GetValueOrDefault(screen.Device), MinWidth = 112, FontSize = 14, MinHeight = 32, Height = 32,
                        VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(8,0,9,0) };
                    Ui.Named(role,string.Format(Local("{0} role"),label));
                    var test = Button("Test for 5s", () => Test(screen));
                    test.Height = test.MinHeight = 32;
                    test.VerticalAlignment = VerticalAlignment.Center;
                    test.VerticalContentAlignment = VerticalAlignment.Center;
                    test.Margin = new Thickness(0);
                    test.Padding = new Thickness(12,0,12,0);
                    test.IsEnabled = role.SelectedIndex > 0;
                    AutomationProperties.SetName(test,string.Format(Local("Test {0} for five seconds"),label));
                    role.SelectionChanged += (_, _) => {
                        StopTests();
                        roles[screen.Device] = (ScreenRole)role.SelectedIndex;
                        test.IsEnabled = role.SelectedIndex > 0;
                    };
                    DockPanel.SetDock(test, Dock.Right); row.Children.Add(test);
                    DockPanel.SetDock(role, Dock.Right); row.Children.Add(role);
                }
                var text = Words($"{label}    {screen.Width} × {screen.Height}" + (screen.Primary ? "     "+Local("Operator") : ""), 14, Ui.Text, true);
                text.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(text);
                body.Children.Add(row);
            }
            if (!monitors.Any(s => !s.Primary))
                Line("\uE7F4", "Rehearse on this screen", "No extended display detected. Use the local previews, or connect a display and choose Extend in Windows.");
            else
                body.Children.Add(Words("Test shows only a calibration pattern on the selected display. It closes after five seconds. Changing steps stops it immediately.", 13, Ui.Soft));
            var controls = new WrapPanel { Margin = new Thickness(-4, 13, 0, 0) };
            controls.Children.Add(Button("Refresh displays", () => Go(2)));
            if (monitors.Any(s => !s.Primary))
                controls.Children.Add(Button("Use this screen only", () => { roles.Clear(); Go(2); }));
            body.Children.Add(controls);
        }
        bool SameMonitors() => detect().SequenceEqual(monitors);
        internal void Test(FoundScreen screen)
        {
            StopTests();
            var role = roles.GetValueOrDefault(screen.Device);
            if (Step != 2 || !monitors.Contains(screen) || screen.Primary || role == ScreenRole.NotUsed ||
                desk.outputs.Count != 0 || !SameMonitors() || !desk.engine.State.AudienceBlack)
                throw new InvalidOperationException("Check your display selection again before testing.");
            ScreenGuide.ShowTest(desk, Sheet, tests, StopTests, screen, new Surface(role == ScreenRole.Stage) {
                TestPattern = true, TestLabel = "PaxCue   /   " + role });
            timeout.Start();
            status.Text = Local("Showing the test pattern for five seconds.");
        }

        void Stage()
        {
            Title("What should the team see?", "Choose the stage view for Sunday rehearsal. Only this window shows the sample below.");
            var layouts=BuiltinLayouts.Take(8).ToArray();
            var choices = new ComboBox { ItemsSource = layouts.Select(Local).ToArray(), SelectedIndex = Array.IndexOf(layouts,layout),
                FontSize = 15, MinHeight = 36, Margin = new Thickness(0, 0, 0, 12) };
            Ui.Named(choices, Local("Stage layout")); body.Children.Add(choices);
            var panel = new Grid();
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            var example = Workspace.Demo();
            example.Library[0] = example.Library[0] with { Metadata = new SongMetadata(Key: "C") };
            static Scene Sample(string text, string start, string end, int at)
            {
                var scene = Scene.Text(text);
                scene.Elements[0] = scene.Elements[0] with { Chords = [new(0,1,start),new(at,at+1,end)] };
                return scene;
            }
            var cues = example.Library[0].Cues;
            cues[1] = cues[1] with { Visual = Sample("Morning on the water", "C", "G", 15), Notes = "Wait for the count." };
            cues[2] = cues[2] with { Visual = Sample("Meet us by the shore", "F", "C", 15) };
            var rehearsal = new Engine(example);
            rehearsal.Take(1);
            if (rehearsal.State.AudienceBlack) rehearsal.Blackout();
            var preview = new Surface(true) { Width = 480, Height = 270 };
#if !PAX_CLASSIC
            DesignPreview.Quality(preview);
#endif
            var previewBox = new Viewbox { Child = preview, Stretch = Stretch.Uniform, MaxHeight = 193 };
            panel.Children.Add(previewBox);
            var side = new StackPanel { Margin = new Thickness(20, 2, 0, 0) };
            side.Children.Add(Words("Stage preview", 15, Ui.Text, true));
            var explanation = Words("", 14, Ui.Soft);
            explanation.Margin = new Thickness(0, 7, 0, 12); side.Children.Add(explanation);
            int cue = 1;
            side.Children.Add(Button("Try next cue", () => { cue = cue == 1 ? 2 : 1; rehearsal.Take(cue); Update(); }));
            Grid.SetColumn(side, 1); panel.Children.Add(side); body.Children.Add(panel);
            void Update()
            {
                rehearsal.Execute(new CueAction(ActionKind.SetStage, Argument: layout));
                preview.Draw(rehearsal.State);
                explanation.Text = Local(StageLayouts.Chords(layout) ? "Chord cues stay on stage. The audience sees only the words." :
                    layout == "Notes" ? "Show speaker notes on stage. Keep them off audience screens." :
                    layout == "Current only" ? "Keep the current words large and easy to read." : "Show the current words and the next cue together.");
                AutomationProperties.SetName(preview, layout + " preview, cue " + cue);
            }
            choices.SelectionChanged += (_, _) => { if (choices.SelectedIndex>=0) { layout = layouts[choices.SelectedIndex]; Update(); } };
            Update();
        }
        bool Pristine => ReferenceEquals(desk.doc, desk.startupDemo) && !desk.documentDirty &&
            desk.savedWorkspace == null && desk.engine.State.Current == null && desk.engine.State.TakeSerial == 0;
        void Summary()
        {
            Title(first ? "Ready to rehearse" : "Review your settings", Pristine ?
                "Sunday rehearsal is a fictional service. Try a slide, then use Next to move through the order. Screens stay off until you turn them on." :
                "These choices apply next time you open Sunday rehearsal. Your current work stays unchanged.");
            var chosen = Languages().FirstOrDefault(l=>l.Id==language)?.Name ?? "English";
            bool restart = desk.SetupNeedsActivation(original,original with { Theme=theme,Language=language });
            Line("\uE790", $"{theme}   /   {chosen}", restart
                ? (first && Pristine ? "PaxCue will restart to apply these choices." : "Applies next time you open PaxCue.")
                : "Operator theme and language");
            Line("\uE8B7", "On startup", restore ? "Reopen the last saved workspace when available." : "Open Sunday rehearsal in standby.");
            string list = string.Join("    ·    ", monitors.Select((s, i) => (screen: s, number: i + 1))
                .Where(x => !x.screen.Primary && roles.GetValueOrDefault(x.screen.Device) != ScreenRole.NotUsed)
                .Select(x => string.Format(Local("Screen {0}"),x.number)+"   "+Local(roles[x.screen.Device].ToString())));
            Line("\uE7F4", "Rehearsal displays", list.Length == 0 ? "Operator previews only" : list);
            Line("\uE8A1", "Stage layout", layout);
            if (Pristine)
            {
                var row = new WrapPanel { Margin = new Thickness(-4, 6, 0, 0) };
                row.Children.Add(Button("ProPresenter…", () => Finish(desk.ImportProPresenter)));
                row.Children.Add(Button("Import a chart…", () => Finish(desk.ChartImport)));
                row.Children.Add(Button("New presentation…", () => Finish(desk.NewPresentation)));
                body.Children.Add(row);
            }
        }
        void Finish(Action? after)
        {
            if (committed || Step != 4) return;
            desk.RequireEditing();
            if (!SameMonitors()) { Go(2); status.Text = Local("Displays changed. Review the updated list."); return; }
            if (desk.outputs.Count != 0 || !desk.engine.State.AudienceBlack || desk.activeEditorMode != null)
                throw new InvalidOperationException("Return to standby before finishing setup.");
            var prefs = desk.sessionPrefs with { SetupComplete = true, RestoreLast = restore, RehearsalStage = layout,
                Theme = theme, Language = language, WorkspaceFolder = ValidateShowFolder(folder,Local),
                RehearsalScreens = roles.Where(p => p.Value != ScreenRole.NotUsed).Select(p => new ScreenChoice(p.Key, p.Value, "")).ToArray() };
            var draft = Pristine ? WithRehearsalScreens(desk.doc, prefs, monitors) : null;
            draft?.Validate();
            WriteChoices(prefs);
            committed = true; desk.sessionPrefs = prefs; desk.welcomeDue = false;
            if (draft != null)
            {
                desk.engine.LoadDraft(draft, desk.playlist);
                desk.startupDemo = desk.doc = desk.cleanDocument = draft;
                desk.engine.Execute(new CueAction(ActionKind.SetStage, Argument: layout));
                desk.Refresh(); desk.RefreshDocumentTitle();
            }
            desk.state.Text = "Setup saved. Revisit Help > PaxCue setup at any time.";
            Sheet.Close();
            desk.FinishSetupActivation(first, draft != null, original, prefs, draft != null ? after : null);
        }
    }
}
