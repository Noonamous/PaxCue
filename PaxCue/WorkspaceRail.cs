using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // The same command instances move between docks. Focus, editor state
    // and live indicators never depend on rebuilding the presentation view.
    Border? modeRail,brandSlot;
    Button? workspaceMenu,saveTool,undoTool,redoTool,libraryTool,mediaTool;
    TextBlock? workspaceName;
    readonly List<Button> railCommands=[];
    readonly List<UIElement> foldAtNarrow=[];
    StackPanel? headerActions;
    DockPanel? headerLine, toolbarRoot, titleBar, documentTools;
    Menu? titleMenu;
    Button? planTool;
    FrameworkElement? navContent;
    bool foldersOpen;

    void BuildModeRail(DockPanel root)
    {
        var stack=new DockPanel{LastChildFill=false,Margin=new Thickness(5,7,5,6)};
        modeRail=FullOnly(new Border{Width=72,Background=Ui.House,Child=stack});
        AutomationProperties.SetName(modeRail,T("Workspace tools"));
        toolbarRoot=root;AttachToolbarMenu(modeRail);
        Button command(string code,string name,Action action,bool view=false)
        {
            var b=Tool(code,name,action);
            var content=(StackPanel)b.Content;
            content.Orientation=Orientation.Vertical;
            var symbol=(TextBlock)content.Children[0];
            symbol.FontSize=17;symbol.Foreground=Ui.Soft;
            var label=(TextBlock)content.Children[1];
            label.FontSize=11.5;label.Margin=new Thickness(0,3,0,0);
            label.Foreground=Ui.Text;label.TextAlignment=TextAlignment.Center;
            label.TextTrimming=TextTrimming.CharacterEllipsis;
            b.Margin=new Thickness(0,1,0,1);b.Padding=new Thickness(1,0,1,0);
            b.Height=52;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            Ui.Round(b,11);
            workspaceCommands.Add(name,b);
            if(view)modeTools[name]=b;
            return b;
        }
        void view(string icon,string label)=>command(icon,label,()=>GoTo(label),true);
        view("\uE8AE","Show");
        view("\uE70F","Edit");
        view("\uE8D2","Reflow");
        view("\uE8D6","Chart");
        if(!sessionPrefs.HideChurchTools)view("\uE82D","Bible");
        libraryTool=command("\uE8F1","Library",()=>{
            bool leaving=activeEditorMode!=null;
            if(!LeaveOpenView())return;
            if(!leaving&&library.Visibility==Visibility.Visible){ShowPlaylistDetail();return;}
            ShowLibraryDetail();searchBox.Focus();
        });
        mediaTool=command("\uE8B9","Media",NavigateMedia);
        planTool=command("\uE8FD","Plan",NavigatePlanner);
        Button? more=null;
        more=command("\uE712","More",()=>RailMenu(more!,[
            ("Search…\tCtrl+F",QuickSearch),("Themes…",ThemesEditor),("Living backgrounds…",LivingForSelected),
            ("Library manager…\tCtrl+L",()=>OpenLibraryManager()),("Team and scheduling…",OpenTeam),
            ("",null),("Preflight check…",Preflight),("Full playlist rundown",ShowRundownOverview),
            ("Multiview",ShowMultiview),("Output dashboard",ShowOutputDashboard),
            ("",null),("Timeline builder…",TimelineEditor),("Calendar…",CalendarEditor),("Announcement deck…",AnnouncementDeck),
            ("Keyboard shortcuts…",()=>ShortcutPanel())]));
        var settings=command("\uE713","Settings",SessionSettings);
        settings.ToolTip=T("Workspace preferences")+"   Ctrl+,";
        AutomationProperties.SetAcceleratorKey(settings,"Ctrl+,");
        command("\uE897","Help",KeysHelp);
        MarkTool("Show");
    }
    void RailMenu(Button anchor,(string Label,Action? Run)[] items)
    {
        var menu=new ContextMenu{PlacementTarget=anchor,Placement=ToolbarPlacement(anchor)};
        FillDeskMenu(menu,"More",items);menu.IsOpen=true;
    }
    void StyleRail(Button b,bool active)
    {
        var fill=active?Tone("#1B242D"):Brushes.Transparent;
        if(b.Background==fill)return;
        b.Background=fill;
        var children=((StackPanel)b.Content).Children;
        ((TextBlock)children[0]).Foreground=active?Ui.Sky:Ui.Soft;
        ((TextBlock)children[1]).Foreground=active?Ui.Sky:Ui.Text;
        AutomationProperties.SetItemStatus(b,active?T("Selected"):"");
    }
    void SyncRail()
    {
        bool separate=activeEditorMode!=null&&modeName=="Show";
        bool shelf=!separate&&library.Visibility==Visibility.Visible&&modeName=="Show";
        foreach(var (key,button) in modeTools)StyleRail(button,key==modeName&&!shelf&&!separate);
        if(planTool!=null)StyleRail(planTool,planner!=null);
        if(libraryTool!=null)StyleRail(libraryTool,shelf);
        if(mediaTool!=null)StyleRail(mediaTool,mediaVisible&&activeEditorMode==null);
    }
    void ArrangeToolbar()
    {
        if(modeRail?.Child is not DockPanel stack||headerLine==null||toolbarRoot==null||
            titleBar==null||documentTools==null||toolbarShell==null)return;
        var profile=ToolbarProfile;
        toolbarEdge=Enum.Parse<Dock>(profile.Position);
        (modeRail.Parent as Panel)?.Children.Remove(modeRail);
        (documentTools.Parent as Panel)?.Children.Remove(documentTools);
        stack.Children.Clear();railCommands.Clear();
        foreach(var id in profile.Buttons!)
        {
            if(!workspaceCommands.TryGetValue(id,out var button))continue;
            DockPanel.SetDock(button,VerticalToolbar?Dock.Top:Dock.Left);
            stack.Children.Add(button);railCommands.Add(button);
        }
        DockPanel.SetDock(toolbarShell,toolbarEdge==Dock.Bottom?Dock.Bottom:Dock.Top);
        if(VerticalToolbar)
        {
            modeRail.Background=Ui.House;
            DockPanel.SetDock(modeRail,toolbarEdge);toolbarRoot.Children.Insert(0,modeRail);
            stack.Margin=new Thickness(5,7,5,6);
            headerLine.Children.Add(documentTools);documentTools.Margin=new Thickness(0);
        }
        else
        {
            modeRail.Background=Brushes.Transparent;
            modeRail.Width=double.NaN;stack.Margin=new Thickness(0);
            headerLine.Children.Add(modeRail);
            documentTools.Margin=new Thickness(14,0,0,0);
            titleBar.Children.Add(documentTools);
        }
        FitToolbar(ActualWidth>0?ActualWidth:Width);
        if(IsLoaded){UpdateLayout();FitOpenMode();SyncRail();}
    }

    void FitRail(double space,double width,bool small)
    {
        if(modeRail==null||brandSlot==null||railCommands.Count==0)return;
        double side=small?60:72;
        brandSlot.Width=VerticalToolbar?side:54;
        if(VerticalToolbar)modeRail.Width=side;
        double height=VerticalToolbar
            ?Math.Clamp(Math.Floor(Math.Max(530,ActualHeight-62)/railCommands.Count)-3,41,small?47:54)
            :Math.Max(41,toolbarShell!.Height-8);
        double each=VerticalToolbar?double.NaN:Math.Clamp(Math.Floor(space/railCommands.Count),44,width<1440?63:69);
        foreach(var b in railCommands)
        {
            b.Height=height;b.Width=each;
            b.VerticalAlignment=VerticalAlignment.Center;
            var group=(StackPanel)b.Content;
            var text=(TextBlock)group.Children[1];
            text.FontSize=height<45||each<54?11:height<52?11.5:12;
            text.Margin=new Thickness(0,height>=50?4:2,0,0);
            ((TextBlock)group.Children[0]).FontSize=height<46?16:18;
        }
    }
    Button WorkspaceMenu()
    {
        var group=new DockPanel{LastChildFill=true,VerticalAlignment=VerticalAlignment.Center};
        var chevron=Ui.Glyph("\uE70D",12,Ui.Soft);chevron.Margin=new Thickness(10,4,1,0);
        DockPanel.SetDock(chevron,Dock.Right);group.Children.Add(chevron);
        workspaceName=Ui.Words("",29,Ui.Text,true);
        workspaceName.FontFamily=Ui.Display;
        group.Children.Add(workspaceName);
        var b=MenuTool("","Workspace",menu=>FillDeskMenu(menu,"File",[
            ("New workspace",NewWorkspace),("Open workspace…\tCtrl+O",Open),("Open recent…",OpenRecent),
            ("",null),("Save workspace\tCtrl+S",Save),("Save workspace as…",SaveAs),
            ("Restore recovery draft…",RestoreRecovery),("",null),("Workspace preferences…\tCtrl+,",SessionSettings)
        ]));
        b.Content=group;b.Margin=new Thickness(0,0,5,0);
        b.Padding=new Thickness(2,0,6,0);b.Height=46;
        b.HorizontalAlignment=HorizontalAlignment.Left;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        Ui.Round(b,10);
        return b;
    }
    void SyncWorkspaceName()
    {
        if(workspaceName==null||workspaceMenu==null)return;
        var label=doc.Name+(documentDirty?" *":"");
        if(workspaceName.Text!=label){
            workspaceName.Text=label;
            workspaceMenu.ToolTip=label;
            AutomationProperties.SetHelpText(workspaceMenu,label);
        }
        if(saveTool?.Content is TextBlock glyph)glyph.Foreground=documentDirty?Ui.Sky:Ui.Soft;
        if(undoTool!=null)undoTool.IsEnabled=activeEditorMode==null&&history.CanUndo;
        if(redoTool!=null)redoTool.IsEnabled=activeEditorMode==null&&history.CanRedo;
    }

    void SetFoldersOpen(bool open)
    {
        foldersOpen=open;
        if(navContent!=null)navContent.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        if(navRow!=null)navRow.Height=GridLength.Auto;
        if(navSplit!=null)navSplit.Height=new GridLength(open?1:0);
        if(foldersChevron!=null)foldersChevron.Text=open?"\uE70E":"\uE70D";
    }
    TextBlock? foldersChevron;
    Button ServiceFolders()
    {
        var g=new DockPanel();
        foldersChevron=Ui.Glyph("\uE70D",10,Ui.Soft);
        foldersChevron.Margin=new Thickness(6,1,2,0);
        DockPanel.SetDock(foldersChevron,Dock.Right);g.Children.Add(foldersChevron);
        itemCount.FontFamily=Ui.Display;itemCount.FontSize=16;
        itemCount.TextTrimming=TextTrimming.CharacterEllipsis;g.Children.Add(itemCount);
        var b=Btn("",()=>SetFoldersOpen(!foldersOpen));
        b.Content=g;b.HorizontalAlignment=HorizontalAlignment.Left;
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Margin=new Thickness(0);b.Padding=new Thickness(2,2,3,2);
        b.Background=b.BorderBrush=Brushes.Transparent;
        return Ui.Named(b,"Browse playlists and collections");
    }
}
