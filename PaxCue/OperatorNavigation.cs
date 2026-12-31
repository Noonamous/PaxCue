using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace PresenterStudio;

public partial class MainWindow
{
    // Use the very same commit/validation path as the editor's Done action.
    // A rejected change leaves the view (and any invalid field) intact. A
    // successful change updates the undoable draft, never the on-air frame.
    bool LeaveOpenView()
    {
        if(activeEditorMode==null)return true;
        if(modeSave!=null)modeSave();
        else if(planner!=null)planner.Save();
        else if(teamMode!=null||libraryManager!=null)CloseMode(); // auto-saved views
        else throw new InvalidOperationException(T("Finish the open view first. Save or cancel your changes there, then try again."));
        return activeEditorMode==null;
    }
    Action NavigateTo(Action command)=>()=>{if(LeaveOpenView())command();};
    void NavigateMedia()
    {
        bool leaving=activeEditorMode!=null;
        if(!LeaveOpenView())return;
        if(!leaving||!mediaVisible)ToggleMedia();
        if(mediaVisible)mediaList.Focus();
    }

    // Menus, output controls, diagnostics and preferences remain usable over
    // a draft. Only actions that leave a view need to settle it first.
    void FillDeskMenu(ItemsControl menu,string category,(string Label,Action? Run)[] items)
    {
        var commands=new List<(string Label,Action? Run)>();
        foreach(var (label,run) in items)
        {
            if(run==null){commands.Add((label,null));continue;}
            string key=label.Split('\t')[0].TrimEnd('…');
            Action action=run;
            if(key=="Media bin")action=NavigateMedia;
            else if(key=="Show")action=()=>GoTo("Show");
            else if(key=="Song chart")action=()=>GoTo("Chart");
            else if(key=="Edit slide")action=()=>GoTo("Edit");
            else if(key=="Reflow lyrics")action=()=>GoTo("Reflow");
            else if(key=="Bible passages")action=()=>GoTo("Bible");
            else if(key is "Plan service" or "Plan this service")action=NavigatePlanner;
            else if(key=="Team and scheduling")action=NavigateTeam;
            else if(key=="Library manager")action=NavigateLibraryManager;
            else if(key is "Undo" or "Redo")
            {
                action=()=>{
                    if(activeEditorMode!=null)throw new InvalidOperationException(T("Use the open editor’s undo and redo controls."));
                    run();
                };
            }
            else if(category switch{
                "File"=>key is not ("Workspace preferences" or "Cancel import or native export" or "Cancel portable transfer"),
                "Import" or "Export" or "Library"=>true,
                "Edit"=>key is not ("Quick edit the live slide" or "Update live slide" or "Draw on the live screen"),
                "View"=>key is "Sunday view" or "Slide thumbnails" or "Large text" or "Outline",
                "Service"=>key is not ("Volunteer page" or "Start / finish rehearsal timing" or "Song usage report" or "Session usage report"),
                "Media"=>key is "Import media" or "Media inspector" or "Media playlists" or "Relink missing media" or "Unused media",
                "More"=>key is "Sunday view" or "Search" or "Themes" or "Living backgrounds" or "Announcement deck",
                "Help"=>key=="PaxCue setup",
                _=>false
            })action=NavigateTo(run);
            commands.Add((label,action));
        }
        FillMenu(menu,commands.ToArray(),desk:true);
    }
    void NavigatePlanner(){if(planner==null&&LeaveOpenView())OpenPlanner();}
    void NavigateTeam(){if(teamMode==null&&LeaveOpenView())OpenTeam();}
    void NavigateLibraryManager(){if(libraryManager==null&&LeaveOpenView())OpenLibraryManager();}
}
