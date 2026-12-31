using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow
{
    Border? sideStrip;
    StackPanel? sideButtons;
    DockPanel? toolbarRoot;
    void RegisterClassicToolbar(DockPanel root,Button media)
    {
        toolbarRoot=root;
        foreach(var b in toolbarZones.Take(2).SelectMany(p=>p.Children.OfType<Button>()).Append(media))
        {
            string key=AutomationProperties.GetName(b);
            workspaceCommands.Add(key,b);
            AutomationProperties.SetName(b,T(key));
        }
        sideButtons=new StackPanel{Margin=new Thickness(4,4,4,4)};
        sideStrip=FullOnly(new Border{Background=Ui.House,Width=74,Child=sideButtons});
        AutomationProperties.SetName(sideStrip,T("Workspace tools"));
        AttachToolbarMenu(sideStrip);AttachToolbarMenu(toolbarShell!);
        ArrangeToolbar();
    }
    void ArrangeToolbar()
    {
        if(toolbarRoot==null||toolbarShell==null||sideStrip==null||sideButtons==null)return;
        var profile=ToolbarProfile;toolbarEdge=Enum.Parse<Dock>(profile.Position);
        var order=profile.Buttons!.Where(workspaceCommands.ContainsKey).Select(id=>workspaceCommands[id]).ToArray();
        toolbarRoot.Children.Remove(sideStrip);
        foreach(var button in order)(button.Parent as Panel)?.Children.Remove(button);
        foreach(var rule in toolbarZones.Take(2).SelectMany(zone=>zone.Children.OfType<Border>()))
            rule.Visibility=VerticalToolbar?Visibility.Collapsed:Visibility.Visible;
        DockPanel.SetDock(toolbarShell,toolbarEdge==Dock.Bottom?Dock.Bottom:Dock.Top);
        if(VerticalToolbar)
        {
            DockPanel.SetDock(sideStrip,toolbarEdge);
            toolbarRoot.Children.Insert(0,sideStrip);
        }
        for(int i=0;i<order.Length;i++)
        {
            var button=order[i];
            var content=(StackPanel)button.Content;
            var caption=(TextBlock)content.Children[1];
            content.Orientation=VerticalToolbar?Orientation.Vertical:Orientation.Horizontal;
            caption.TextTrimming=TextTrimming.CharacterEllipsis;
            caption.FontSize=VerticalToolbar?12:13;
            caption.Margin=VerticalToolbar?new Thickness(0,3,0,0):new Thickness(7,0,0,0);
            caption.Visibility=Visibility.Visible;
            button.Height=VerticalToolbar?50:34;
            button.Margin=VerticalToolbar?new Thickness(0,1,0,1):new Thickness(1,0,1,0);
            if(VerticalToolbar){button.Padding=new Thickness(1);sideButtons.Children.Add(button);}
            else if(i<2)toolbarZones[0].Children.Insert(i,button);
            else if(i==order.Length-1)toolbarZones[2].Children.Insert(0,button);
            else toolbarZones[1].Children.Insert(i-2,button);
        }
        FitToolbar(ActualWidth>0?ActualWidth:Width);
        if(IsLoaded){UpdateLayout();FitClassicOverlay();}
    }
    bool overlayBesidePreview;
    void FitClassicOverlay()
    {
        if(activeEditorMode is not Grid mode)return;
        double below=(transportBar?.ActualHeight??0)+(statusBar?.ActualHeight??0);
        double height=toolbarShell?.ActualHeight??0;
        double rail=VerticalToolbar?sideStrip?.Width??0:0;
        mode.Margin=new Thickness(toolbarEdge==Dock.Left?rail:0,toolbarEdge==Dock.Bottom?0:height,
            (toolbarEdge==Dock.Right?rail:0)+(overlayBesidePreview?rightColumn!.ActualWidth+1:0),
            below+(toolbarEdge==Dock.Bottom?height:0));
    }
}
