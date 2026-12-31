#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // One script for both compiled desks. No physical output, global input, external
    // editor, clipboard, imported service, real clock trigger or user profile.
    async Task<string> VerifyThemeParity()
    {
        if(!verify||savedWorkspace!=null||activeEditorMode!=null||VerificationFiles.Folder==AppContext.BaseDirectory)
            throw new InvalidOperationException("Use an isolated verification profile.");
        using var log=new StreamWriter(Path.Combine(VerificationFiles.Folder,"parity.tsv")){AutoFlush=true};
        log.WriteLine("Test\tResult\tDetail");
        var failures=new List<string>();
        int checks=0;
        void Check(string name,bool ok,string detail="")
        {
            log.WriteLine($"{name}\t{(ok?"PASS":"FAIL")}\t{detail.Replace('\t',' ').Replace('\n',' ')}");
            if(!ok)failures.Add(name);
            checks++;
        }
        async Task Settle()
        {
            UpdateLayout();
            await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            await Task.Delay(70);
            UpdateLayout();
        }
        bool Safe()=>outputs.Count==0&&destinations.Count==0&&physicalRoutes.Count==0&&!deviceRouter.Armed&&
                     recorder==null&&liveStream==null&&ndi==null&&!audioInput.Running&&!media.AudioPlaying&&
                     media.VideoCount==0&&!mtcChase&&!calendarArmed;
        void Shot(string label)
        {
            if(!Safe())throw new InvalidOperationException("Unexpected route or playback.");
            SaveWhole(label+".png",this);
        }
        static void Activate(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
        static bool KeyOn(UIElement e,Key k)
        {
            var key=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(e)!,0,k)
                {RoutedEvent=UIElement.PreviewKeyDownEvent};
            e.RaiseEvent(key);
            return key.Handled;
        }
        static string Name(FrameworkElement element)=>AutomationProperties.GetName(element);
        static string Command(MenuItem item)=>Name(item) is {Length:>0} text?text:item.Header?.ToString()??"";
        var sample=DesignService(VerificationFiles.Folder);
        var list=sample.Playlists[0];
        var song=list.Entries[2];
        LoadWorkspace(sample,list.Id); ShowPlaylistDetail(); PickView(0);
        Width=1366;Height=768;
        await Settle();
        if(mediaVisible)ToggleMedia();
        SetNextBar(true);
        var top=Within<Menu>(this).First(m=>m.Items.OfType<MenuItem>().Any(t=>Command(t)=="File"));
        MenuItem Branch(ItemsControl parent,string key)=>parent.Items.OfType<MenuItem>().Single(t=>Command(t)==key);
        using(var inventory=new StreamWriter(Path.Combine(VerificationFiles.Folder,"commands.tsv")))
        {
            inventory.WriteLine("Path\tVisible\tAccessible\tShortcut\tEnabled");
            void Walk(ItemsControl parent,string path)
            {
                foreach(var item in parent.Items.OfType<MenuItem>())
                {
                    var next=path+Command(item);
                    inventory.WriteLine($"{next}\t{item.Header}\t{Command(item)}\t{item.InputGestureText}\t{item.IsEnabled}");
                    if(item.HasItems)Walk(item,next+"/");
                }
            }
            Walk(top,"");
        }
        var file=Branch(top,"File");
        foreach(var direction in new[]{"Import","Export"})
        {
            var items=Branch(file,direction).Items.OfType<MenuItem>().ToArray();
            Check(direction+" commands",items.Length==7&&items.All(i=>i.IsEnabled&&Command(i).Length>0),string.Join(" | ",items.Select(Command)));
        }
        Check("File shortcuts",Branch(file,"Open workspace…").InputGestureText=="Ctrl+O"&&
            Branch(file,"Save workspace").InputGestureText=="Ctrl+S"&&Branch(file,"Workspace preferences…").InputGestureText=="Ctrl+,");
        Check("Service navigation",Branch(Branch(top,"Service"),"Plan this service…").InputGestureText=="Ctrl+P"&&
            Branch(Branch(top,"Library"),"Library manager…").InputGestureText=="Ctrl+L");
        var captions=new (string Key,string Caption)[]{("New workspace","New"),("Open workspace…","Open…"),
            ("Save workspace","Save"),("Save workspace as…","Save as…"),("Workspace preferences…","Settings…")};
        Check("File captions and full names",captions.All(pair=>Equals(Branch(file,pair.Key).Header,pair.Caption)&&
            Name(Branch(file,pair.Key))==pair.Key));
        Check("File accelerators",new[]{"Open workspace…","Save workspace","Workspace preferences…"}.All(k=>
            AutomationProperties.GetAcceleratorKey(Branch(file,k))==Branch(file,k).InputGestureText));
        // On the hidden desktop nothing has the keyboard until a control in the window takes it, as an operator's first click would. A menu alone does not get it.
        bool given=false;
        if(MenuRehearsal.PrivateDesktop())
        {
            Opacity=1;
            given=((CueCard)cueCards[0]).Focus();
            await Settle();
        }
        foreach(var section in new[]{file,Branch(top,"Screens")})
        {
            try
            {
                // A top-level MenuItem closes on focus loss. Exercise the actual
                // focused Down action, never force a detached popup to remain open.
                bool focused=section.Focus();
                var down=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(section)!,Environment.TickCount,Key.Down)
                    {RoutedEvent=Keyboard.KeyDownEvent};
                section.RaiseEvent(down);
                bool opened=section.IsSubmenuOpen;
                await Settle();
                var flyout=section.Template.FindName("PART_Popup",section) as Popup;
                bool shown=flyout is {IsOpen:true,Child:FrameworkElement {ActualWidth:>0,ActualHeight:>0}};
                string details=$"slide {given}, window active {IsActive}, enabled {section.IsEnabled}, visible {section.IsVisible}, focus {focused}, Down {down.Handled}, opened {opened}, still open {section.IsSubmenuOpen}, popup {flyout?.IsOpen}, size {flyout?.Child?.RenderSize}";
                Check(Command(section)+" menu visible",focused&&down.Handled&&opened&&section.IsSubmenuOpen&&shown,details);
                if(shown)
                {
                    var surface=(FrameworkElement)flyout!.Child;
                    SaveVisual("menu-"+Command(section)+".png",surface);
                    var (fits,why)=MenuFit(section,surface);
                    Check(Command(section)+" menu fits",fits&&engine.State.TakeSerial==0,$"takes {engine.State.TakeSerial}, {why}");
                }
            }
            finally {section.IsSubmenuOpen=false;await Settle();}
        }
        var initialWords=words;
        try
        {
            foreach(var locale in new[]{"es","fr","de","pt"})
            {
                words=ReadPhrases(locale);
                var changed=new[]{"Open workspace…","Save workspace as…","Workspace preferences…","Plan this service…"};
                Check(locale+" menu and chart vocabulary",changed.All(key=>DeskCaption(key).EndsWith('…')&&DeskCaption(key)!=key)&&
                    new[]{"Audience slides","Lines","Stage","Audience","Apply","Apply preferences","Stop all automation (F10)"}.All(k=>words.ContainsKey(k)));
            }
        }
        finally {words=initialWords;}
        var service=engine.Sequence.ToArray();
        int start=Array.FindIndex(service,o=>o.Entry==song.Id);
        Check("Standby",Safe()&&engine.State.AudienceBlack&&engine.State.TakeSerial==0&&start==3);
        setList.SelectedItem=setList.Items.OfType<SetRow>().Single(x=>x.Entry.Id==song.Id);
        ((CueCard)cueCards[start]).ActivateFromKeyboard(ModifierKeys.None,false);
        await Settle();
        var held=engine.State;
        bool Held()=>ReferenceEquals(held.Current,engine.State.Current)&&held.TakeSerial==engine.State.TakeSerial&&
                     held.Chart==engine.State.Chart&&held.Layers.SequenceEqual(engine.State.Layers)&&!engine.State.AudienceBlack;
        Check("Chart take",held.Current?.Entry==song.Id&&held.StageLayout=="Chart"&&held.Chart?.Section.Length==2);
        // Exercise the actual portable writer, review parser and importer under a
        // private evidence folder. Never adopt a new show over the held cue.
        string destination=Path.Combine(VerificationFiles.Folder,"Portable");
        Directory.CreateDirectory(destination);
        string package=Path.Combine(destination,"Synthetic.presenter.zip");
        WorkspacePackage.Export(sample,package);
        var reviewed=WorkspacePackage.Inspect(package);
        Check("Portable export",reviewed.Cues>0&&reviewed.Presentations==sample.Library.Length&&
            reviewed.DeviceCommands==0&&reviewed.AssignedScreens==0&&Held(),reviewed.Label);
        var received=WorkspacePackage.ImportWithReceipt(package,destination,reviewed.ManifestHash);
        var restored=received.Document;
        restored.Validate();
        var returned=Rundown.Expand(restored,restored.Playlists[0]);
        Check("Portable import and order",returned.Select(c=>(c.Title,c.Section,c.Color,c.GroupIndex,c.CueIndex,c.CueId))
            .SequenceEqual(service.Select(c=>(c.Title,c.Section,c.Color,c.GroupIndex,c.CueIndex,c.CueId)))&&Held()&&Safe(),
            returned.Length+" occurrences");
        previewSelect!.SelectedIndex=1; await Settle();
        Check("Stage monitor",stagePreview.Shown()&&!audiencePreview.Shown()&&Held());
        previewSelect.SelectedIndex=0; await Settle();
        Check("Audience monitor",audiencePreview.Shown()&&!stagePreview.Shown()&&Held());
        if(!orderBar!.Shown())Activate(arrangeButton!);
        await Settle();
        Check("Repeated sequence",orderCells.Count==6&&groupChoices.Children.Count==4);
        var first=orderCells[0].Chip; var last=orderCells[^1].Chip;
        first.Focus();
        bool end=KeyOn(first,Key.End);
        Check("Visit End",end&&last.IsKeyboardFocused&&Held(),Name(last));
        last.Focus();
        bool home=KeyOn(last,Key.Home);
        Check("Visit Home",home&&first.IsKeyboardFocused&&Held(),Name(first));
        var choices=groupChoices.Children.OfType<Button>().ToArray();
        choices[0].Focus();
        bool moved=KeyOn(choices[0],Key.Right);
        Check("Group arrow",moved&&choices[1].IsKeyboardFocused&&Held());
        choices[0].Focus();
        bool groupEnd=KeyOn(choices[0],Key.End);
        Check("Group End",groupEnd&&choices[^1].IsKeyboardFocused&&Held());
        last.Focus();Activate(last);await Settle();
        var target=service.First(x=>x.Entry==song.Id&&x.GroupIndex==5);
        var card=(CueCard)cueCards[Array.IndexOf(service,target)];
        bool marked=cueHighlight.Visibility==Visibility.Visible&&CardPlace(card) is Rect area&&
            cueHighlight.RenderTransform is TranslateTransform at&&Math.Abs(at.X-area.X+2)<1&&Math.Abs(at.Y-area.Y+2)<1&&
            Math.Abs(cueHighlight.Width-area.Width-4)<2&&Math.Abs(cueHighlight.Height-area.Height-4)<2;
        Check("Locate final chorus",marked&&last.IsKeyboardFocused&&Held(),Name(last));
        Shot("locate");
        bool escaped=KeyOn(last,Key.Escape);
        Check("Dismiss location",escaped&&cueHighlight.Visibility!=Visibility.Visible&&Held());
        ShowSlide(start);setList.Focus();await Settle();
        // An untriggered auto-follow flag exercises the normal state indicator without a scheduled take.
        autoFollow.Arm(engine);
        try
        {
            UpdateStatusLine();await Settle();
            var stop=Within<Button>(Host).FirstOrDefault(b=>b.Shown()&&Name(b)=="Stop all automation (F10)");
            Check("Visible automation stop",stop!=null&&stop.IsEnabled&&Name(stop).Contains("F10")&&
                AutomationProperties.GetItemStatus(stop).Length>0&&TimedAutomationActive);
            Shot("automation");
            if(stop!=null)Activate(stop);
            Check("Stop without take",!TimedAutomationActive&&Held());
        }
        finally {StopAutomation();UpdateStatusLine();}
        autoFollow.Arm(engine);
        Check("F10 without take",DispatchOperatorKey(Key.F10,ModifierKeys.None,false,OperatorInputFocus.Show)&&!TimedAutomationActive&&Held());
        StopAutomation();
        GoTo("Chart");chartMode!.Open(song.PresentationId,song.Id);await Settle();
        var pane=chartMode.Side;
        var stage=Within<Button>(activeEditorMode!).FirstOrDefault(b=>Name(b).Contains("F11"));
        Check("Stage control",stage!=null&&stage.IsEnabled&&stage.Shown()&&Name(stage).Contains("F11"),stage?.Content?.ToString()??"");
        var preview=Within<Button>(pane).FirstOrDefault(b=>Name(b)=="Audience slides");
        Check("Chart preview action",preview!=null&&preview.Shown()&&preview.IsEnabled);
        Check("Chart menu access",top.Items.OfType<MenuItem>().All(i=>i.IsEnabled&&i.Shown()));
        Check("Chart labels and F11",Equals(stage?.Content,"Stage")&&AutomationProperties.GetAcceleratorKey(stage!)=="F11"&&
            Within<TextBlock>(pane).Any(t=>t.Text=="Audience"&&t.Shown()));
        Shot("chart");
        if(preview!=null)Activate(preview);
        await Settle();
        Check("Chart preview keyboard focus",Keyboard.FocusedElement is FrameworkElement focus&&
              Name(focus).StartsWith("Audience slides, ")&&focus.IsKeyboardFocused&&Held());
        Shot("chart-preview");
        bool find=chartMode.SongNavigation(Key.F,ModifierKeys.Control);await Settle();
        var search=Keyboard.FocusedElement as TextBox;
        Check("Chart search shortcut",find&&search!=null&&Name(search)=="Find a song"&&Held(),search==null?"":Name(search));
        if(search!=null&&Name(search)=="Find a song")search.Text="First";
        bool cleared=chartMode.SongNavigation(Key.Escape,ModifierKeys.None);await Settle();
        Check("Escape clears search",cleared&&search?.Text==""&&chartMode!=null&&Held());
        GoTo("Show"); await Settle();
        Check("Return to show",activeEditorMode==null&&Held());
        foreach(var (group,command,mode) in new[]{("Service","Plan this service…","plan"),("Library","Library manager…","library"),("View","Show","show")})
        {
            var item=Branch(Branch(top,group),command);
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));await Settle();
            bool open=mode switch{"plan"=>planner!=null,"library"=>libraryManager!=null,_=>activeEditorMode==null};
            Check("Menu "+mode,open&&Held()&&top.Items.OfType<MenuItem>().All(x=>x.IsEnabled));
        }
        Check("No accidental take or external routes",Safe()&&!TimedAutomationActive&&Held());
        // Two intentional local takes, after the navigation-only checks. A manual
        // scroll must stay put until the next take. No display or stream is opened.
        GoTo("Chart");chartMode!.Open(song.PresentationId,song.Id);await Settle();
        var page=chartMode.Page;
        var reader=Within<ScrollViewer>(activeEditorMode!).Single(v=>ReferenceEquals(v.Content,page));
        var finalCard=Within<Border>(page).Single(b=>Name(b)=="Chorus, part 6");
        var take=Within<Button>(finalCard).Single(b=>Name(b)=="Take live, Chorus, part 6");
        setList.Focus();Activate(take);await Settle();
        double offset=reader.VerticalOffset;
        var topOfCard=finalCard.TranslatePoint(new Point(),reader).Y;
        Check("Follow local chart take",engine.State.TakeSerial==held.TakeSerial+1&&engine.State.Current?.GroupIndex==5&&
            engine.State.Current?.Entry==song.Id&&offset>0&&topOfCard>=-1&&topOfCard<reader.ViewportHeight&&Safe(),
            $"offset {offset:0}, card {topOfCard:0}, viewport {reader.ViewportHeight:0}");
        Shot("chart-follow");
        reader.ScrollToHome();await Settle();await Settle();
        Check("Manual chart scroll holds",reader.VerticalOffset==0&&engine.State.TakeSerial==held.TakeSerial+1&&Safe());
        chartMode.Take(4);await Settle();
        Check("Resume chart following",reader.VerticalOffset>0&&engine.State.Current?.GroupIndex==4&&
              engine.State.TakeSerial==held.TakeSerial+2&&Safe());
        Check("No external routes",Safe()&&!TimedAutomationActive);
        if(failures.Count>0)throw new InvalidOperationException("Theme parity failures: "+string.Join(", ",failures));
        return $"{checks} paired operator checks passed with no external output.";
    }
}
#endif
