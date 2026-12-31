#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    async Task<string> VerifyToolbarSettings()
    {
        if(!verify||outputs.Count!=0||preferenceStore!=null||activeEditorMode!=null||savedWorkspace!=null)
            throw new InvalidOperationException("This check requires an isolated fixture and an idle operator.");
        string folder=VerificationFiles.Folder;
        using var log=new StreamWriter(Path.Combine(folder,"operator-settings.txt")){AutoFlush=true};
        int checks=0;
        void Need(bool pass,string name){
            log.WriteLine((pass?"PASS  ":"FAIL  ")+name);checks++;
            if(!pass)throw new InvalidOperationException(name);
        }
        async Task Settle()
        {
            UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            await Task.Delay(50);UpdateLayout();settingsView?.UpdateLayout();
        }
        var home=Path.Combine(folder,"Preferences");
        string path=Path.Combine(home,"session.json");
        var store=preferenceStore=new(path);
        var show=DesignService(folder);var order=show.Playlists[0];
        LoadWorkspace(show,order.Id);ShowPlaylistDetail();PickView(0);
        // Let first-render bin preferences run before defining our starting state.
        await Settle();if(mediaVisible)ToggleMedia();
        SetNextBar(true);
        sessionPrefs=sessionPrefs with{Theme=OperatorAppearance.Current,ClassicEditor=true,SetupComplete=true};
        store.Write(sessionPrefs);
        Width=1520;Height=900;await Settle();
        var initial=ToolbarPreferences.Defaults(IsClassicToolbar);
        var legacy=new SessionPreferences();
        Need(legacy.Toolbar==null&&legacy.ClassicToolbar==null&&ToolbarProfile.Position=="Top"&&
            ToolbarProfile.Buttons!.SequenceEqual(initial),"Legacy profiles have a top toolbar with a complete default order");
        var malformed=new ToolbarPreferences("Floating",["Deleted","Show",null!,"Show","Edit"]).Normalize(IsClassicToolbar);
        Need(malformed.Position=="Top"&&malformed.Buttons!.Length==initial.Length&&malformed.Buttons.Distinct().Count()==initial.Length&&
            malformed.Buttons.Take(2).SequenceEqual(new[]{"Show","Edit"}),"Bad, missing, repeated and unknown IDs are normalized");
        var entry=order.Entries[2];
        int start=Array.FindIndex(engine.Sequence.ToArray(),o=>o.Entry==entry.Id);
        engine.Take(start);await Settle();var live=engine.State;
        void Held(string context)=>Need(live.TakeSerial==engine.State.TakeSerial&&ReferenceEquals(live.Current,engine.State.Current)&&
            live.Layers.SequenceEqual(engine.State.Layers)&&live.Chart==engine.State.Chart&&live.AudienceBlack==engine.State.AudienceBlack&&
            outputs.Count==0&&!deviceRouter.Armed,context+" held live frame, private chart, serial and outputs");
        void Click(Button b)
        {
            Need(b.IsEnabled&&b.Shown(),"Enabled "+AutomationProperties.GetName(b));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
        }
        async Task SelectPage(string name)
        {
            if(settingsView==null)SessionSettings();
            await Settle();
            var page=Within<TabItem>(settingsView!).Single(i=>Equals(i.Tag,name));page.IsSelected=true;await Settle();
        }
        var system=Within<Menu>(this).First(m=>m.Items.OfType<MenuItem>().Any(i=>Equals(i.Header,T("File"))));
        Rect Bounds(FrameworkElement e)=>e.TransformToAncestor(this).TransformBounds(new Rect(e.RenderSize));
        void Inspect(string where)
        {
            Rect window=new(0,0,ActualWidth+1,ActualHeight+1);
            Need(system.IsEnabled&&system.IsVisible&&system.Items.OfType<MenuItem>().All(i=>i.IsEnabled),where+" all menu headings enabled");
            var screen=workspaceCommands.Where(kv=>kv.Value.Visibility==Visibility.Visible).Select(kv=>kv.Value).ToArray();
            Need(screen.Length==initial.Length,where+" all toolbar commands exist");
            foreach(var b in screen)
            {
                var r=Bounds(b);string name=AutomationProperties.GetName(b);
                var parent=Bounds((FrameworkElement)b.Parent);parent.Inflate(1,1);
                Need(b.IsEnabled&&b.IsVisible&&window.Contains(r)&&parent.Contains(r)&&r.Width>=24&&r.Height>=30,
                    $"{where} {name} accessible at {r} inside {parent}");
                var hit=InputHitTest(new Point(r.X+r.Width/2,r.Y+r.Height/2)) as DependencyObject;
                Need(hit!=null&&(ReferenceEquals(hit,b)||b.IsAncestorOf(hit)),where+" hit target "+name);
                if(activeEditorMode!=null)Need(!Bounds(activeEditorMode).IntersectsWith(new Rect(r.X+2,r.Y+2,r.Width-4,r.Height-4)),
                    where+" editor clears "+name);
            }
            var ordered=screen.OrderBy(b=>VerticalToolbar?Bounds(b).Top:Bounds(b).Left).ToArray();
            Need(ordered.SequenceEqual(ToolbarProfile.Buttons!.Select(id=>workspaceCommands[id])),where+" visual command order");
            Need(ordered.Zip(ordered.Skip(1),(a,b)=>VerticalToolbar?Bounds(a).Bottom<=Bounds(b).Top+1:Bounds(a).Right<=Bounds(b).Left+1).All(x=>x),
                where+" no overlapping commands");
            Need(Bounds(healthTool!).Right<=ActualWidth+1&&Bounds(liveTool!).Right<=ActualWidth+1,where+" output status and capture stay readable");
        }
        var original=File.ReadAllBytes(path);
        await SelectPage("Toolbar");
        var edge=Named<ListBox>(settingsView!,T("Toolbar position"));
        var buttons=Named<ListBox>(settingsView!,T("Button order"));
        Need(buttons.Items.Count==initial.Length&&edge.SelectedIndex==0,"Toolbar editor follows the current profile");
        edge.SelectedIndex=1;buttons.SelectedIndex=2;
        Press(settingsView!,"Move earlier");await Settle();
        SaveWindow("toolbar-settings.png",settingsView!);
        Need(Equals(((ListBoxItem)buttons.Items[1]).Tag,initial[2]),"Moved a button earlier");
        Press(settingsView!,"Move later");await Settle();
        Need(Equals(((ListBoxItem)buttons.Items[2]).Tag,initial[2]),"Moved a button later");
        await SelectPage("Workspace");SaveWindow("workspace-settings.png",settingsView!);
        var field=Named<TextBox>(settingsView!,T("Default show folder"));
        field.Text=Path.Combine(folder,"Missing folder");
        Press(settingsView!,"Apply");await Settle();
        Need(settingsView!=null&&original.SequenceEqual(File.ReadAllBytes(path))&&ToolbarProfile.Position=="Top",
            "Invalid folder blocks all changes, keeps settings open and leaves stored bytes alone");
        SaveWindow("folder-error.png",settingsView!);
        field.Text="";await SelectPage("Streaming");SaveWindow("streaming-settings.png",settingsView!);
        Press(settingsView!,"Cancel");await Settle();
        Need(original.SequenceEqual(File.ReadAllBytes(path)),"Cancel preserved the profile");
        await SelectPage("Toolbar");
        edge=Named<ListBox>(settingsView!,T("Toolbar position"));
        buttons=Named<ListBox>(settingsView!,T("Button order"));
        edge.SelectedIndex=1;buttons.SelectedIndex=1;Press(settingsView!,"Move earlier");await Settle();
        settingsView!.Width=536;settingsView.Height=420;await Settle();SaveWindow("toolbar-compact.png",settingsView);
        await SelectPage("Workspace");
        var chosen=Directory.CreateDirectory(Path.Combine(folder,"Sunday shows")).FullName;
        Named<TextBox>(settingsView!,T("Default show folder")).Text=chosen;
        Press(settingsView!,"Apply");await Settle();
        Need(settingsView==null&&WorkspaceDirectory()==chosen&&store.Read().WorkspaceFolder==chosen&&
            ToolbarProfile.Position=="Left"&&ToolbarProfile.Buttons![0]==initial[1],"Choice applied to the real toolbar and workspace dialogs");
        Need(store.Read().Theme==OperatorAppearance.Current&&store.Read().NextBar&&store.Read().ClassicEditor,"Unrelated preferences held");
        Held("Applying preferences");

        foreach(var position in new[]{"Left","Right","Bottom","Top"})
        {
            var item=toolbarShell!.ContextMenu!.Items.OfType<MenuItem>().Single(i=>Equals(i.Tag,position));
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));
            await Settle();
            var prefs=store.Read();
            var profile=(IsClassicToolbar?prefs.ClassicToolbar:prefs.Toolbar)!;
            Need(profile.SameAs(ToolbarProfile)&&profile.Position==position&&profile.Buttons![0]==initial[1],
                position+" position shortcut saved immediately with the customized order");
            foreach(var (width,height) in new[]{(1520,900),(1060,640)})
            {
                Width=width;Height=height;await Settle();
                string where=position+"-"+width;Inspect(where);
                SaveWhole("toolbar-"+where.ToLowerInvariant()+".png");
                SetCaptureStatus(true,true,new TimeSpan(1,12,21));FitToolbar(ActualWidth);UpdateLayout();
                Inspect(where+" capture");SyncToolbar();UpdateLayout();
                Held(where);
            }
            Click(workspaceCommands["Edit"]);await Settle();
            Need(activeEditorMode!=null&&modeName=="Edit",position+" opened the editor");
            Inspect(position+" Edit");
            Click(workspaceCommands["Show"]);await Settle();
            Need(activeEditorMode==null,position+" returned from Edit");
            Held(position+" Edit");
        }
        Width=1520;Height=900;await Settle();
        var shortcut=toolbarShell!.ContextMenu!.Items.OfType<MenuItem>().Last();
        shortcut.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,shortcut));await Settle();
        Need(Named<ListBox>(settingsView!,T("Toolbar position")).SelectedIndex==0,"Shortcut opens Toolbar directly");
        Press(settingsView!,"Reset toolbar");Press(settingsView!,"Apply");await Settle();
        Need(ToolbarProfile.Position=="Top"&&ToolbarProfile.Buttons!.SequenceEqual(initial)&&WorkspaceDirectory()==chosen,
            "Reset restores only the active toolbar");
        Click(workspaceCommands["Edit"]);await Settle();
        var editor=activeEditorMode!;
        Within<TabItem>(editor).Single(t=>Equals(t.Header,"Presentation")).IsSelected=true;await Settle();
        var title=Named<TextBox>(editor,"Title");
        string valid=title.Text;title.Text=" ";await Settle();
        var priorMedia=mediaVisible;
        Click(workspaceCommands["Media"]);await Settle();
        Need(ReferenceEquals(activeEditorMode,editor)&&title.Text==" "&&priorMedia==mediaVisible,"Invalid edit keeps the field, editor and drawer intact");
        var file=system.Items.OfType<MenuItem>().Single(i=>Equals(i.Header,T("File")));
        var prefsItem=file.Items.OfType<MenuItem>().Single(i=>AutomationProperties.GetName(i)==T("Workspace preferences…"));
        Need(Equals(prefsItem.Header,T("Settings")+"…")&&prefsItem.InputGestureText=="Ctrl+,","Settings keeps its shortcut and accessible command name");
        prefsItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,prefsItem));await Settle();
        Need(settingsView!=null&&ReferenceEquals(editor,activeEditorMode),"File > preferences works with an unfinished draft");
        Press(settingsView!,"Cancel");await Settle();
        title.Text=valid+" • rehearsal";
        Click(workspaceCommands["Media"]);await Settle();
        Need(activeEditorMode==null&&mediaVisible&&doc.Library.Any(p=>p.Title==title.Text),"Valid edit committed to the draft before opening Media");
        Held("Editing and navigating");
        Click(workspaceCommands["Media"]);await Settle();
        Click(workspaceCommands["Chart"]);await Settle();Inspect("Chart");
        if(workspaceCommands.TryGetValue("Library",out var libraryButton))Click(libraryButton);
        else NavigateLibraryManager();
        await Settle();
        Need(chartMode==null&&(library.Shown()||libraryManager!=null),"Library opened from Chart");
        if(workspaceCommands.TryGetValue("Plan",out var plan))Click(plan);else NavigatePlanner();
        await Settle();
        Need(planner!=null,"Plan opened from Library");Inspect("Plan");SaveWhole("plan-navigation.png");
        Click(workspaceCommands["Show"]);await Settle();
        Need(planner==null&&activeEditorMode==null,"Show leaves Plan cleanly");
        Held("Library, Media, Chart, Plan and Show");
        return $"{OperatorAppearance.Current}: {checks} operator checks. Four dock positions, command order, compact capture, menus, reset, saved folder, editor validation and live isolation.";
    }
}
#endif
