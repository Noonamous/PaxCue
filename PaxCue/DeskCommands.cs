using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // Command identities drive navigation, filtering and assistive technology.
    // Only the operator-facing caption changes. Never shorten user content.
    static string DeskCaption(string key)
    {
        string caption=key switch
        {
            "Bible passages…"=>"Bible…",
            "Copy this service…"=>"Copy service…",
            "Delete this playlist…"=>"Delete playlist…",
            "Draw on the live screen…"=>"Draw live…",
            "Duplicate presentation"=>"Duplicate",
            "Find a presentation"=>"Find…",
            "Find and replace slide text…"=>"Find and replace…",
            "Full playlist rundown"=>"Rundown",
            "Import media…"=>"Import…",
            "Manage collections…"=>"Collections…",
            "Media inspector…"=>"Inspector…",
            "Media playlists…"=>"Playlists…",
            "Media search folders…"=>"Search folders…",
            "Merge another workspace's library…"=>"Merge library…",
            "New service from template…"=>"From template…",
            "New workspace"=>"New",
            "Open all assigned screens…"=>"Open assigned screens…",
            "Open and close screens…"=>"Manage screens…",
            "Open workspace…"=>"Open…",
            "PaxCue setup…"=>"Setup…",
            "Performance and health"=>"Health",
            "Plan service"=>"Plan",
            "Plan this service…"=>"Plan…",
            "Preflight check…"=>"Preflight…",
            "Previous and Next bar"=>"Previous / Next",
            "Quick edit the live slide…"=>"Edit live words…",
            "Rehearsal book / slide images…"=>"Rehearsal book / images…",
            "Relink missing media…"=>"Relink files…",
            "Restore recovery draft…"=>"Restore draft…",
            "Review duplicates…"=>"Duplicates…",
            "Save workspace"=>"Save",
            "Save workspace as…"=>"Save as…",
            "Service plan template…"=>"Plan template…",
            "Set up saved screens…"=>"Saved screens…",
            "Set up your screens…"=>"Screen setup…",
            "Song chart"=>"Chart",
            "Song information…"=>"Song details…",
            "Team and scheduling…"=>"Team schedule…",
            "Transitions and text animation…"=>"Transitions and motion…",
            "Workspace preferences…"=>"Settings…",
            _=>key
        };
        if(caption==key||words.ContainsKey(caption))return T(caption);
        string stem=caption.TrimEnd('…');
        if(words.ContainsKey(stem))return T(stem)+caption[stem.Length..];
        // Preserve a custom translation when the new caption has no entry.
        return words.ContainsKey(key)?T(key):caption;
    }

    void FillMenu(ItemsControl menu,(string Label,Action? Run)[] items,bool desk=false)
    {
        foreach(var (label,run) in items)
        {
            if(run==null){menu.Items.Add(new Separator());continue;}
            var parts=label.Split('\t');
            string key=parts[0];
            if(sessionPrefs.HideChurchTools&&ChurchTools.Contains(key))continue;
            var item=new MenuItem{Header=desk?DeskCaption(key):T(key),InputGestureText=parts.Length>1?parts[1]:""};
            if(desk)
            {
                string full=T(key);
                AutomationProperties.SetName(item,full);
                if(!Equals(item.Header,full))AutomationProperties.SetHelpText(item,full);
                if(item.InputGestureText.Length>0)AutomationProperties.SetAcceleratorKey(item,item.InputGestureText);
            }
            item.Click+=(_,_)=>Attempt(run);
            menu.Items.Add(item);
        }
    }

    // Both native desks populate one command tree in their own frame.
    void PopulateDeskMenu(Menu menu)
    {
        MenuItem group(string name,params (string,Action?)[] items){var m=new MenuItem{Header=T(name)};FillDeskMenu(m,name,items);menu.Items.Add(m);return m;}
        void sub(MenuItem parent,string name,int at,params (string,Action?)[] items){var m=new MenuItem{Header=T(name)};FillDeskMenu(m,name,items);parent.Items.Insert(at,m);}
        var file=group("File",("New workspace",NewWorkspace),
            ("Open workspace…\tCtrl+O",Open),
            ("Open recent…",OpenRecent),
            ("",null),
            ("Save workspace\tCtrl+S",Save),
            ("Save workspace as…",SaveAs),
            ("",null),
            ("Merge another workspace's library…",MergeWorkspaceLibraries),
            ("Restore recovery draft…",RestoreRecovery),
            ("Cancel import or native export",CancelDocumentTransfer),
            ("Cancel portable transfer",CancelPackageTransfer),
            ("",null),
            ("People…",PeoplePanel),
            ("Workspace preferences…\tCtrl+,",SessionSettings));
        sub(file,"Import",7,("Presentations and playlists…",ImportPresentations),
            ("Song charts…",ChartImport),
            ("PDF pages…",ImportPdfPages),
            ("Service plan…",()=>ImportServicePlan()),
            ("Planning Center…",PlanningCenterPanel),
            ("Portable show…",ImportPackage),
            ("From ProPresenter…",ImportProPresenter));
        sub(file,"Export",8,("Editable PowerPoint…",ExportPowerPoint),
            ("ProPresenter playlist…",ExportNativePlaylist),
            ("Native .pro…",ExportNativePresentation),
            ("Native .proBundle…",()=>ExportNativeBundle()),
            ("Rehearsal book / slide images…",ExportReviewPack),
            ("Portable show…",ExportPackage),
            ("Service plan template…",ExportServicePlanTemplate));
        group("Edit",("Undo\tCtrl+Z",UndoDraft),
            ("Redo\tCtrl+Y",RedoDraft),
            ("",null),
            ("Edit slide",EditSelectedSlide),
            ("Quick edit the live slide…\tCtrl+E",QuickEditLive),
            ("Update live slide",UpdateLiveSlide),
            ("Draw on the live screen…",LiveDrawing),
            ("Reflow lyrics",Reflow),
            ("Song chart",ChartPanel),
            ("Add slide",AddSlide),
            ("Groups and arrangements…",GroupEditor),
            ("Song groups…",GroupPresetPanel),
            ("",null),
            ("Find and replace slide text…",()=>TextCorrectionPanel()),
            ("Copy slide appearance…",()=>{if(engine.Sequence.Count>0)SlideStylePanel(engine.Sequence[Math.Max(0,engine.Cursor)]);}),
            ("Themes…",ThemesEditor),
            ("Living backgrounds…",LivingForSelected),
            ("Transitions and text animation…",MotionForSelected),
            ("Default transition…",DefaultTransitionPanel),
            ("",null),
            ("Song information…",SongMetadataEditor),
            ("Transpose chords…",TransposeSong),
            ("Presentation destination…",PresentationDestination));
        group("View",("Show",ShowPlaylistDetail),
            ("Song chart",ChartPanel),
            ("Sunday view",()=>SetSundayView(true)),
            ("Plan service\tCtrl+P",()=>OpenPlanner()),
            ("Library manager\tCtrl+L",()=>OpenLibraryManager()),
            ("",null),
            ("Slide thumbnails",()=>PickView(0)),
            ("Large text",()=>PickView(1)),
            ("Outline",()=>PickView(2)),
            ("",null),
            ("Media bin",ToggleMedia),
            ("Previous and Next bar",()=>SetNextBar(!nextBar)),
            ("Full playlist rundown",ShowRundownOverview),
            ("Output dashboard",ShowOutputDashboard),
            ("Multiview",ShowMultiview),
            ("Performance and health",ShowHealth));
        group("Service",("Plan this service…\tCtrl+P",()=>OpenPlanner()),
            ("New service…",NewPlaylist),
            ("New service from template…",NewFromTemplate),
            ("Copy this service…",CopyPlaylist),
            ("Smart playlist…",SmartPlaylist),
            ("",null),
            ("Team and scheduling…",OpenTeam),
            ("Volunteer page…",VolunteerPagePanel),
            ("",null),
            ("Import service plan…",()=>ImportServicePlan()),
            ("Start / finish rehearsal timing",RehearsalTiming),
            ("Bible passages…",BiblePanel),
            ("Announcement deck…",AnnouncementDeck),
            ("",null),
            ("Song usage report…",SongReportPanel),
            ("Session usage report…",ExportUsage),
            ("Delete this playlist…",DeletePlaylist));
        group("Library",("Library manager…\tCtrl+L",()=>OpenLibraryManager()),
            ("Find a presentation\tCtrl+F",QuickSearch),
            ("",null),
            ("New presentation…",NewPresentation),
            ("Duplicate presentation",DuplicateSelectedPresentation),
            ("Add to a collection…",AddSelectedToCollection),
            ("Manage collections…",LibraryCollectionsEditor),
            ("",null),
            ("Shared library folder…",SharedLibraryPanel),
            ("Review duplicates…",()=>OpenLibraryManager(true)));
        group("Media",("Import media…",ImportMedia),
            ("Media inspector…",MediaInspector),
            ("Media playlists…",MediaPlaylistEditor),
            ("Import presets…",MediaPresets),
            ("Relink missing media…",RelinkMissingMedia),
            ("Media search folders…",MediaSearchPanel),
            ("Unused media…",MediaCleanupPanel),
            ("",null),
            ("Program audio mixer…",AudioMixerPanel),
            ("Direct audio output…",AudioOutputPanel),
            ("Local audio input…",AudioInputPanel),
            ("Local video input…",LiveInputPanel),
            ("Network video input…",NetworkVideoPanel),
            ("",null),
            ("Start / stop recording",()=>{if(recorder!=null||recordingStart!=null)EndRecording();else StartRecording();}),
            ("Recording quality…",RecordingSettings),
            ("Recording and streaming from slides…",CueCapturePanel),
            ("Start / stop streaming",()=>{if(liveStream!=null||streamOpening)EndStreaming();else StreamingPanel();}),
            ("Stream destinations…",()=>ShowStreamDestinations()));
        group("Screens",("Open and close screens…",ScreensPanel),
            ("Set up your screens…",SetUpScreens),
            ("Open all assigned screens…",OpenAssignedOutputs),
            ("Set up saved screens…",OutputProfiles),
            ("Output dashboard",ShowOutputDashboard),
            ("Multiview",ShowMultiview),
            ("NDI…",NdiPanel),
            ("",null),
            ("Looks…",LookEditor),
            ("Screen masks…",MaskPanel),
            ("Stage designer…",StageDesigner),
            ("Clear groups…",ClearProfilePanel),
            ("Props, messages and logo…",OverlayPanel));
        group("Automation",("Timeline builder…",TimelineEditor),
            ("Timeline transport…",TimelineTransport),
            ("Named timers…",NamedTimerPanel),
            ("Calendar…",CalendarEditor),
            ("Arm / disarm calendar",ToggleCalendar),
            ("Arm / disarm cue auto-advance",ToggleAutoFollow),
            ("",null),
            ("Macros…",MacrosPanel),
            ("Keyboard shortcuts…",()=>ShortcutPanel()),
            ("MIDI / timecode…",MidiPanel),
            ("Send timecode…",TimecodePanel),
            ("Timecode from sound…",LtcPanel),
            ("Lighting desk…",LightingPanel),
            ("Remote control…",ControlPanel),
            ("Companion and controllers…",NetworkControlPanel),
            ("Link computers…",LinkPanel),
            ("Network devices…",DeviceOutputPanel),
            ("",null),
            ("Stop all automation\tF10",StopAutomation));
        group("Help",("Preflight check…",Preflight),
            ("Performance and health",ShowHealth),
            ("Keys and quick start",KeysHelp),
            ("",null),
            ("PaxCue setup…",()=>OpenWelcome(false)),
            ("About PaxCue",AboutPax));
    }
}
