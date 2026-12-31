using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
#if PAX_CLASSIC
    static bool IsClassicToolbar=>true;
#else
    static bool IsClassicToolbar=>false;
#endif
    readonly Dictionary<string,Button> workspaceCommands=new();
    Dock toolbarEdge=Dock.Top;
    bool VerticalToolbar=>toolbarEdge is Dock.Left or Dock.Right;
    PlacementMode ToolbarPlacement(Button button)
    {
        if(!workspaceCommands.ContainsValue(button))return toolbarEdge==Dock.Bottom?PlacementMode.Top:PlacementMode.Bottom;
        return toolbarEdge switch{Dock.Left=>PlacementMode.Right,Dock.Right=>PlacementMode.Left,
            Dock.Bottom=>PlacementMode.Top,_=>PlacementMode.Bottom};
    }
    static readonly string[] toolbarPositions=["Top","Left","Right","Bottom"];
    ToolbarPreferences ToolbarProfile =>
        ((IsClassicToolbar?sessionPrefs.ClassicToolbar:sessionPrefs.Toolbar)??new()).Normalize(IsClassicToolbar);
    static SessionPreferences WithToolbar(SessionPreferences prefs,ToolbarPreferences profile)
    {
        profile=profile.Normalize(IsClassicToolbar);
        return IsClassicToolbar?prefs with{ClassicToolbar=profile}:prefs with{Toolbar=profile};
    }

    // Only placement is a shortcut menu choice. Reordering belongs in Settings,
    // where edits can be tried and cancelled together without changing the desk.
    void AttachToolbarMenu(FrameworkElement host)
    {
        var menu=new ContextMenu();
        AutomationProperties.SetName(menu,T("Toolbar position"));
        foreach(var position in toolbarPositions)
        {
            var item=new MenuItem{Header=T(position),Tag=position,IsCheckable=true};
            item.Click+=(_,_)=>Attempt(()=>MoveToolbar(position));
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var customize=new MenuItem{Header=T("Toolbar settings…")};
        customize.Click+=(_,_)=>Attempt(()=>PreferencesAt("Toolbar"));
        menu.Items.Add(customize);
        menu.Opened+=(_,_)=>{
            foreach(var choice in menu.Items.OfType<MenuItem>().Where(m=>m.IsCheckable))
                choice.IsChecked=Equals(choice.Tag,ToolbarProfile.Position);
        };
        host.ContextMenu=menu;
    }
    void MoveToolbar(string position)
    {
        if(!toolbarPositions.Contains(position)||ToolbarProfile.Position==position)return;
        var prefs=WithToolbar(sessionPrefs,ToolbarProfile with{Position=position});
        if(preferenceStore!=null)preferenceStore.Write(prefs);
        else if(!verify)throw new IOException(T("The preferences folder is not available."));
        sessionPrefs=prefs;
        ArrangeToolbar();
    }

    Func<ToolbarPreferences> ToolbarChoices(StackPanel body)
    {
        var initial=ToolbarProfile;
        var order=initial.Buttons!.ToList();
        var position=new ListBox{BorderThickness=new Thickness(0),Background=Ui.House,Margin=new Thickness(0,10,0,18),
            Padding=new Thickness(3),SelectionMode=SelectionMode.Single};
        AutomationProperties.SetName(position,T("Toolbar position"));
        void grid(ListBox group,int columns)
        {
            var layout=new FrameworkElementFactory(typeof(UniformGrid));
            layout.SetValue(UniformGrid.ColumnsProperty,columns);
            group.ItemsPanel=new ItemsPanelTemplate(layout);
            ScrollViewer.SetHorizontalScrollBarVisibility(group,ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(group,ScrollBarVisibility.Disabled);
        }
        grid(position,4);
        foreach(var edge in toolbarPositions)
        {
            var option=new ListBoxItem{Content=T(edge),Tag=edge,Height=36,MinWidth=0,Padding=new Thickness(4,0,4,0),
                HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
            option.SetResourceReference(StyleProperty,"SegmentItem");
            AutomationProperties.SetName(option,T(edge));
            position.Items.Add(option);
        }
        position.SelectedIndex=Array.IndexOf(toolbarPositions,initial.Position);
        int edgeIndex=position.SelectedIndex;
        position.SelectionChanged+=(_,_)=>{
            if(position.SelectedIndex<0)position.SelectedIndex=edgeIndex;
            edgeIndex=position.SelectedIndex;
        };
        body.Children.Add(Ui.Words("Toolbar position",20,Ui.Text,true));body.Children.Add(position);

        var heading=new DockPanel();
        var buttons=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),
            Margin=new Thickness(-4,7,-4,8),Padding=new Thickness(0),SelectionMode=SelectionMode.Single};
        AutomationProperties.SetName(buttons,T("Button order"));
        grid(buttons,4);
        var reset=MiniFace("Reset toolbar");
        reset.Height=32;reset.Margin=new Thickness(0);reset.Background=Brushes.Transparent;reset.BorderBrush=Ui.Edge;
        AutomationProperties.SetName(reset,T("Reset toolbar"));
        DockPanel.SetDock(reset,Dock.Right);heading.Children.Add(reset);
        heading.Children.Add(Ui.Words("Button order",17,Ui.Text,true));body.Children.Add(heading);
        var hint=Note("Drag to reorder or use Ctrl + arrows.");
        hint.Margin=new Thickness(0,6,0,2);
        hint.TextWrapping=TextWrapping.Wrap;body.Children.Add(hint);
        AutomationProperties.SetHelpText(buttons,T("Drag a button to its new position, or select it and press Ctrl + an arrow key."));
        body.Children.Add(buttons);

        var commands=new WrapPanel();
        var earlier=MiniFace("Move earlier");
        var later=MiniFace("Move later");
        foreach(var (button,caption) in new[]{(earlier,"Move earlier"),(later,"Move later")})
        {
            button.Background=Brushes.Transparent;button.BorderBrush=Ui.Edge;
            button.Height=34;button.Margin=new Thickness(0,0,9,0);button.Padding=new Thickness(14,0,14,0);
            AutomationProperties.SetName(button,T(caption));commands.Children.Add(button);
        }
        var status=Note("");status.VerticalAlignment=VerticalAlignment.Center;
        status.Margin=new Thickness(4,0,0,0);LiveRegions.Region(status);
        commands.Children.Add(status);body.Children.Add(commands);
        var safety=Note("Audience, Stage and capture controls stay together. Each theme remembers its own toolbar.");
        safety.Margin=new Thickness(0,15,0,0);body.Children.Add(safety);

        void Describe()
        {
            int pos=buttons.SelectedIndex;
            earlier.IsEnabled=pos>0;later.IsEnabled=pos>=0&&pos+1<order.Count;
            if(pos>=0)status.Text=$"{T(order[pos])}    {pos+1} / {order.Count}";
        }
        void MoveBy(int amount)=>Move(buttons.SelectedIndex,buttons.SelectedIndex+amount);
        void Move(int from,int to)
        {
            if(from<0||from>=order.Count||to<0||to>=order.Count||to==from)return;
            var id=order[from];order.RemoveAt(from);order.Insert(to,id);Render(to,true);
        }
        Point origin=default;
        int pressed=-1;
        ListBoxItem? hovering=null;
        void Hover(ListBoxItem? target)
        {
            if(hovering==target)return;
            if(hovering?.Content is Border prior)prior.BorderBrush=Ui.Edge;
            hovering=target;
            if(hovering?.Content is Border current)current.BorderBrush=Ui.Sky;
        }
        void Render(int selected,bool focus)
        {
            pressed=-1;Hover(null);buttons.Items.Clear();
            for(int i=0;i<order.Count;i++)
            {
                int index=i;
                var line=new DockPanel();
                var number=Ui.Words((i+1).ToString(),12,Ui.Soft);
                number.Width=25;DockPanel.SetDock(number,Dock.Left);line.Children.Add(number);
                var grip=Ui.Glyph("\uE700",11,Ui.Soft);
                grip.Margin=new Thickness(4,0,0,0);DockPanel.SetDock(grip,Dock.Right);line.Children.Add(grip);
                line.Children.Add(Ui.Words(order[i],14,Ui.Text,true));
                var content=new Border{BorderBrush=Ui.Edge,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),
                    Padding=new Thickness(10,0,10,0),Height=44,Child=line};
                var item=new ListBoxItem{Tag=order[i],Content=content,Margin=new Thickness(4),Padding=new Thickness(0),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=T(order[i])};
                AutomationProperties.SetName(item,T(order[i]));
                AutomationProperties.SetPositionInSet(item,i+1);AutomationProperties.SetSizeOfSet(item,order.Count);
                item.PreviewMouseLeftButtonDown+=(_,e)=>{origin=e.GetPosition(buttons);pressed=index;};
                buttons.Items.Add(item);
            }
            buttons.SelectedIndex=selected;Describe();
            if(focus)((ListBoxItem)buttons.Items[selected]).Focus();
        }
        // Capture only an internal reorder. No shell drag payload can add a command.
        buttons.PreviewMouseMove+=(_,e)=>{
            if(pressed<0||e.LeftButton!=MouseButtonState.Pressed)return;
            var delta=e.GetPosition(buttons)-origin;
            if(!buttons.IsMouseCaptured&&Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&
                Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            if(!buttons.IsMouseCaptured)buttons.CaptureMouse();
            var hit=buttons.InputHitTest(e.GetPosition(buttons)) as DependencyObject;
            Hover(hit==null?null:ItemsControl.ContainerFromElement(buttons,hit) as ListBoxItem);e.Handled=true;
        };
        buttons.PreviewMouseLeftButtonUp+=(_,e)=>{
            var from=pressed;var target=hovering;
            pressed=-1;Hover(null);
            if(buttons.IsMouseCaptured)buttons.ReleaseMouseCapture();
            if(target==null)return;
            Move(from,buttons.Items.IndexOf(target));e.Handled=true;
        };
        buttons.LostMouseCapture+=(_,_)=>{if(!buttons.IsMouseCaptureWithin){pressed=-1;Hover(null);}};
        reset.Click+=(_,_)=>{
            position.SelectedIndex=0;order=ToolbarPreferences.Defaults(IsClassicToolbar).ToList();Render(0,true);
        };
        earlier.Click+=(_,_)=>MoveBy(-1);
        later.Click+=(_,_)=>MoveBy(1);
        buttons.SelectionChanged+=(_,_)=>Describe();
        buttons.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape&&hovering!=null){pressed=-1;Hover(null);buttons.ReleaseMouseCapture();e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control||e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))return;
            MoveBy(e.Key is Key.Left or Key.Up?-1:1);e.Handled=true;
        };
        Render(0,false);
        return ()=>new(toolbarPositions[edgeIndex],order.ToArray());
    }
}
