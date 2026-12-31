using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    ListBox? previewRoles;
    Button? nextInlineBack, nextInlineGo,monitorBlack;
    Border? nextSectionMark;
    TextBlock? inlineAdvance;
    bool aligningMonitor;

    // The monitor selector is deliberately local. Selecting a screen here cannot
    // switch an output on, send a cue, change a route, or remove the blackout.
    FrameworkElement MonitorHeading()
    {
        var head=new DockPanel{Margin=new Thickness(10,8,8,7),MinHeight=30};
        Button? more=null;
        more=IconButton("\uE712","Preview and screen controls",()=>{
            var menu=new ContextMenu{PlacementTarget=more,Placement=PlacementMode.Bottom};
            for(int i=0;i<previewScreens.Length;i++){
                var item=previewScreens[i];
                var choice=new MenuItem{Header=MonitorName(item).Replace("_","__"),IsChecked=previewScreen==item.Id};
                choice.Click+=(_,_)=>{
                    // A stale popup must not show a different destination after
                    // the draft or the live route changes while the popup is open.
                    int index=Array.FindIndex(previewScreens,p=>p.Id==item.Id&&p.Stage==item.Stage);
                    if(index>=0)previewSelect!.SelectedIndex=index+2;
                };
                menu.Items.Add(choice);
            }
            if(menu.Items.Count>0)menu.Items.Add(new Separator());
            FillMenu(menu,[("Open and close screens",ScreensPanel),("Output dashboard",ShowOutputDashboard),
                ("Multiview",ShowMultiview),("",null),("Black out the audience\tF8",ManualBlack),("Clear everything",PerformClearGroup)]);
            menu.IsOpen=true;
        },16);
        DockPanel.SetDock(more,Dock.Right);head.Children.Add(FullOnly(more));
        programStatus.VerticalAlignment=VerticalAlignment.Center;
        var tag=new StackPanel{Orientation=Orientation.Horizontal};
        tag.Children.Add(liveDot);tag.Children.Add(programStatus);
        liveTag.Child=tag;liveTag.CornerRadius=new CornerRadius(12);
        liveTag.Padding=new Thickness(9,3,9,3);liveTag.Margin=new Thickness(5,0,2,0);
        DockPanel.SetDock(liveTag,Dock.Right);head.Children.Add(liveTag);

        var selector=new Grid();
        previewSelect=new ComboBox{ItemsSource=new[]{T("Audience"),T("Stage")},SelectedIndex=0,
            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(previewSelect,"Preview");
        previewSelect.SelectionChanged+=(_,_)=>{
            if(fillingPreview)return;
            int at=previewSelect.SelectedIndex;
            previewScreen=at>1&&at-2<previewScreens.Length?previewScreens[at-2].Id:null;
            bool stage=at==1||PreviewProfile is {Stage:true};
            audiencePreview.Visibility=stage?Visibility.Collapsed:Visibility.Visible;
            stagePreview.Visibility=stage?Visibility.Visible:Visibility.Collapsed;
            SyncMonitorChoice();DrawPreviews(engine.State);SyncLight(engine.State);
        };
        selector.Children.Add(previewSelect);
        previewRoles=Segments("Monitor preview",["Audience","Stage"],0,index=>{
            if(!aligningMonitor)previewSelect.SelectedIndex=index;
        });
        previewRoles.HorizontalAlignment=HorizontalAlignment.Left;
        selector.Children.Add(previewRoles);head.Children.Add(selector);SyncMonitorChoice();
        return head;
    }
    void SyncMonitorChoice()
    {
        if(previewRoles==null||previewSelect==null)return;
        int index=previewSelect.SelectedIndex;
        aligningMonitor=true;
        try{
            previewRoles.Visibility=index>1?Visibility.Collapsed:Visibility.Visible;
            previewSelect.Visibility=index>1?Visibility.Visible:Visibility.Collapsed;
            if(index is 0 or 1)previewRoles.SelectedIndex=index;
            previewSelect.ToolTip=previewSelect.SelectedItem;
        }finally{aligningMonitor=false;}
    }

    static void RoundMonitor(FrameworkElement monitor,double radius)
    {
        monitor.SizeChanged+=(_,e)=>{
            var clip=new RectangleGeometry(new Rect(e.NewSize),radius,radius);clip.Freeze();
            monitor.Clip=clip;
        };
    }

    FrameworkElement LayerCommands()
    {
        var line=new DockPanel{Margin=new Thickness(10,5,10,5)};
        var name=Ui.Words("Clear",12,Ui.Soft,true);
        name.Margin=new Thickness(1,0,6,0);
        name.ToolTip=T("Clear a layer from the live picture");
        line.Children.Add(name);
        monitorBlack=IconButton("\uE7E8","Black out the audience (F8)",ManualBlack,15);
        monitorBlack.Width=32;monitorBlack.Height=31;
        monitorBlack.Margin=new Thickness(4,0,0,0);monitorBlack.BorderBrush=Ui.Edge;
        DockPanel.SetDock(monitorBlack,Dock.Right);line.Children.Add(monitorBlack);
        var layers=new UniformGrid{Rows=1};
        void clear(string glyph,string tip,Plane plane,Action? special=null){
            var b=IconButton(glyph,tip,special??(()=>engine.Execute(new CueAction(ActionKind.ClearPlanes,plane))),15);
            ((TextBlock)b.Content).ClearValue(TextBlock.ForegroundProperty);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Foreground=TextMuted;b.Width=double.NaN;b.Height=31;
            b.Margin=new Thickness(1,0,1,0);Ui.Round(b,8);
            layers.Children.Add(b);
            if(plane!=Plane.None)clearLayers.Add((b,plane));else programAudioClear=b;
        }
        clear("\uE8D6","Stop all audio",Plane.None,StopProgramAudio);
        clear("\uE724","Clear audience messages",Plane.Message);
        clear("\uE81E","Clear props",Plane.Prop);
        clear("\uE789","Clear announcements",Plane.Announcement);
        clear("\uE8E4","Clear slide layer (F9)",Plane.Slide,ManualClear);
        clear("\uE91B","Clear media layer",Plane.Media);
        clear("\uE714","Clear and stop live video input",Plane.Input,StopLiveInput);
        line.Children.Add(layers);
        return line;
    }
    void MonitorTop(DockPanel right)
    {
        void top(FrameworkElement child){DockPanel.SetDock(child,Dock.Top);right.Children.Add(child);}
        top(MonitorHeading());
        var monitor=PreviewBox();monitor.Margin=new Thickness(12,0,12,0);RoundMonitor(monitor,8);
        DesignPreview.Quality(audiencePreview);DesignPreview.Quality(stagePreview);DesignPreview.Quality(nextFace);
        monitor.Children.Add(audiencePreview);monitor.Children.Add(stagePreview);
        nothingMark=Icon("\uE768",24,TextMuted);nothingOn.Children.Add(nothingMark);
        nothingOn.Children.Add(nothingWords);monitor.Children.Add(nothingOn);
        stagePreview.Visibility=Visibility.Collapsed;
        AutomationProperties.SetName(audiencePreview,"Audience preview");AutomationProperties.SetName(stagePreview,"Stage preview");
        top(monitor);
        top(FullOnly(LayerCommands()));
        top(FullOnly(BuildNextDeck()));
    }

    FrameworkElement BuildNextDeck()
    {
        nextHint.Text=T("Next");nextHint.FontSize=12;
        var row=new DockPanel{Margin=new Thickness(8,0,8,7)};
        var back=nextInlineBack=IconButton("\uE892","Take the previous slide (Left, Page Up)",ManualPrevious,15);
        back.Width=30;back.Height=56;back.Margin=new Thickness(0,0,2,0);
        DockPanel.SetDock(back,Dock.Left);row.Children.Add(back);
        var face=new DockPanel();
        var shot=new Border{Width=94,Height=53,Background=Brushes.Black,Margin=new Thickness(5,0,10,0),Child=nextFace};
        RoundMonitor(shot,6);
        DockPanel.SetDock(shot,Dock.Left);face.Children.Add(shot);
        inlineAdvance=Icon("\uE893",16,Ui.Sky);inlineAdvance.Margin=new Thickness(5,0,10,0);
        DockPanel.SetDock(inlineAdvance,Dock.Right);face.Children.Add(inlineAdvance);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var chapter=new DockPanel();
        nextHint.Margin=new Thickness(0,0,8,0);chapter.Children.Add(nextHint);
        nextSectionMark=new Border{Width=10,Height=10,CornerRadius=new CornerRadius(3),Margin=new Thickness(0,2,5,0)};
        chapter.Children.Add(nextSectionMark);chapter.Children.Add(nextName);
        words.Children.Add(chapter);words.Children.Add(nextWords);
        nextWords.FontSize=12;nextWords.MaxHeight=34;face.Children.Add(words);
        var go=nextInlineGo=Btn("",ManualNext);go.Content=face;go.Height=64;go.Padding=new Thickness(0);
        go.Margin=new Thickness(0);go.Background=Ui.House;go.BorderBrush=Brushes.Transparent;Ui.Round(go,10);
        go.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        go.ToolTip=T("Take the next slide (Right, Page Down)");AutomationProperties.SetName(go,"Take the next slide");
        row.Children.Add(go);
        return row;
    }
    void FitAdvance()
    {
        // The editor owns its arrows. The transport remains a deliberate manual take.
        bool editing=activeEditorMode!=null;
        void describe(Button? button,string ordinary,string inEditor)
        {
            if(button==null)return;
            var help=T(editing?inEditor:ordinary);
            button.ToolTip=help;
            AutomationProperties.SetHelpText(button,help);
        }
        const string next="Advance the service and keep this draft open.";
        const string back="Take the previous cue and keep this draft open.";
        describe(stepForward,"Take the next cue (Right, Page Down)",next);
        describe(stepBack,"Take the previous cue (Left, Page Up)",back);
        describe(nextInlineGo,"Take the next slide (Right, Page Down)",next);
        describe(nextInlineBack,"Take the previous slide (Left, Page Up)",back);
        if(stepForward!=null&&advanceKey!=null)
        {
            stepForward.Background=editing?Ui.Sky:Ui.Text;
            stepForward.BorderBrush=stepForward.Background;
            advanceKey.Visibility=editing?Visibility.Collapsed:Visibility.Visible;
        }
        if(nextInlineBack==null||nextInlineGo==null||inlineAdvance==null)return;
        bool primary=transportBar?.Visibility!=Visibility.Visible;
        nextInlineBack.Visibility=primary?Visibility.Visible:Visibility.Collapsed;
        nextInlineGo.BorderBrush=primary?Ui.Edge:Brushes.Transparent;
        inlineAdvance.Foreground=primary?Ui.Sky:Ui.Soft;
    }
}
