using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow{
 internal sealed partial class PlannerMode{
  readonly TextBlock sourceCount=Ui.Words("",12,Ui.Soft);
  readonly Grid planHead=ColumnLine(16,54,28,-1,52);
  readonly ScrollViewer inspection=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
  Guid? priorInspection;
  internal PlannerMode(MainWindow owner){
   m=owner;work=opened=m.doc;current=m.playlist;
   var (mode,body,tools,st)=m.OpenMode("Plan service");status=st;
   tools.Children.Add(m.IconButton("\uE7A7","Undo (Ctrl+Z)",Undo));
   tools.Children.Add(m.IconButton("\uE7A6","Redo (Ctrl+Y)",Redo));
   var cancel=m.Mini("Cancel",m.CloseMode);cancel.Margin=new Thickness(8,0,6,0);tools.Children.Add(cancel);
   var save=Primary(m.Mini("Save plan",Save,"Save plan (Ctrl+S)"));save.Margin=new Thickness(0);tools.Children.Add(save);
   cancel.MinHeight=save.MinHeight=32;cancel.Padding=save.Padding=new Thickness(16,0,16,1);
   var grid=new Grid{Margin=new Thickness(16,4,16,10)};body.Children.Add(grid);
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(274)});
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(332)});
   var center=new DockPanel{Margin=new Thickness(14,0,14,0)};Grid.SetColumn(center,1);grid.Children.Add(center);
   grid.SizeChanged+=(_,e)=>{
    if(!e.WidthChanged)return;
    double w=e.NewSize.Width;
    grid.ColumnDefinitions[0].Width=new GridLength(Math.Clamp(Math.Round(w*.195),216,325));
    grid.ColumnDefinitions[2].Width=new GridLength(Math.Clamp(Math.Round(w*.235),280,383));
    var gap=w<1200?8:14;
    center.Margin=new Thickness(gap,0,gap,0);
   };

   var left=new DockPanel();
   grid.Children.Add(new Rounded(left,Ui.House,10){BorderThickness=new Thickness(0)});
   var source=new StackPanel{Margin=new Thickness(12,12,12,8)};
   DockPanel.SetDock(source,Dock.Top);left.Children.Add(source);
   var sourceHead=new DockPanel{Margin=new Thickness(0,0,0,10)};
   DockPanel.SetDock(sourceCount,Dock.Right);sourceHead.Children.Add(sourceCount);
   sourceHead.Children.Add(Ui.Words("Library",17,Ui.Text,true));source.Children.Add(sourceHead);
   LiveRegions.Region(sourceCount);
   source.Children.Add(m.ShelfSearch(search,"Search library"));
   search.ToolTip=T("Try a title, a lyric, or ccli:12345");
   var addBar=new Border{Padding=new Thickness(12,8,12,10)};
   add=m.Mini("Add to plan",()=>AddSongs(),"Add the chosen songs (Enter or double-click)");
   add.MinHeight=34;add.Margin=new Thickness(0);add.FontWeight=FontWeights.SemiBold;
   addBar.Child=add;DockPanel.SetDock(addBar,Dock.Bottom);left.Children.Add(addBar);
   StretchList(songs);songs.Background=Brushes.Transparent;
   songs.ItemTemplate=PlanLibraryRow();songs.ItemContainerStyle=(Style)m.FindResource("RowItem");
   AutomationProperties.SetName(songs,"Library songs");var results=new Grid{Margin=new Thickness(4,0,4,0)};
   results.Children.Add(songs);left.Children.Add(results);
   noMatches.Margin=new Thickness(12);noMatches.IsHitTestVisible=false;results.Children.Add(noMatches);
   songs.SelectionChanged+=(_,_)=>{ClearSourceWarning();UpdateActions();};
   search.TextChanged+=(_,_)=>{ClearSourceWarning();FillSongs();};
   search.KeyDown+=(_,e)=>{
    if(e.Key==Key.Enter){if(!e.IsRepeat)m.Attempt(()=>AddSongs());e.Handled=true;}
    else if(e.Key==Key.Down&&songs.Items.Count!=0){
     if(songs.SelectedIndex<0)songs.SelectedIndex=0;
     songs.ScrollIntoView(songs.SelectedItem);songs.UpdateLayout();
     if(songs.ItemContainerGenerator.ContainerFromItem(songs.SelectedItem) is ListBoxItem first)first.Focus();
     e.Handled=true;
    }
   };
   songs.MouseDoubleClick+=(_,e)=>{if(ItemsControl.ContainerFromElement(songs,(DependencyObject)e.OriginalSource) is ListBoxItem)m.Attempt(()=>AddSongs());};
   songs.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){if(!e.IsRepeat)m.Attempt(()=>AddSongs());e.Handled=true;}};

   var pick=new DockPanel{Margin=new Thickness(0,0,0,4)};DockPanel.SetDock(pick,Dock.Top);center.Children.Add(pick);
   var more=m.MenuButton("\uE712","Service actions",
    ("New service",NewService),("New service from this one",()=>FromThis(false)),
    ("New from Sunday template",()=>AddService(ServicePlanner.Instantiate(work,ServicePlanner.SundayTemplate(),
      ServicePlanner.UniqueName(work,"Sunday "+NextSunday().ToString("MMMM d"))),"Created from the Sunday template.")),
    ("Save a copy as a template",()=>FromThis(true)),("",null),("Delete this service",DeleteService));
   services.ItemTemplate=m.ServiceNames();services.MinHeight=38;services.FontSize=15;
   AutomationProperties.SetName(services,"Service");
   summary.Margin=new Thickness(10,0,0,0);summary.MaxWidth=252;summary.FontSize=13;
   DockPanel.SetDock(summary,Dock.Right);pick.Children.Add(summary);
   DockPanel.SetDock(more,Dock.Right);pick.Children.Add(more);
   var settings=m.IconButton("\uE713","Service name and start time",()=>Select(),15);
   settings.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(settings,Dock.Right);pick.Children.Add(settings);
   pick.Children.Add(services);
   pick.SizeChanged+=(_,e)=>summary.MaxWidth=Math.Clamp(e.NewSize.Width-255,130,255);
   services.SelectionChanged+=(_,_)=>{
    if(filling||services.SelectedItem is not Playlist p)return;
    if(!FlushEdits()){filling=true;try{services.SelectedItem=Current;}finally{filling=false;}return;}
    current=p.Id;Refresh([]);
   };

   planHead.Margin=new Thickness(8,0,10,2);
   ColumnTitle(planHead,1,"Start",HorizontalAlignment.Right);ColumnTitle(planHead,2,"#",HorizontalAlignment.Center);
   ColumnTitle(planHead,3,"Service order",offset:4);ColumnTitle(planHead,4,"Length",HorizontalAlignment.Right);
   DockPanel.SetDock(planHead,Dock.Top);center.Children.Add(planHead);
   var foot=new WrapPanel{Margin=new Thickness(0,8,0,6)};
   var footBar=new Border{Child=foot,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,1,0,0)};
   DockPanel.SetDock(footBar,Dock.Bottom);center.Children.Add(footBar);
   section=m.Mini("Add section",()=>AddSection(),"Add a section header above the selection");
   placeholder=m.Mini("Add placeholder",AddPlaceholder,"Add a place to fill later");
   up=m.IconButton("\uE70E","Move up",()=>Nudge(-1));up.ToolTip=T("Move up")+" (Alt+Up)";
   down=m.IconButton("\uE70D","Move down",()=>Nudge(1));down.ToolTip=T("Move down")+" (Alt+Down)";
   duplicate=m.Mini("Duplicate",Duplicate,"Duplicate (Ctrl+D)");remove=m.Mini("Remove",Remove,"Remove (Delete)");
   foreach(var button in new[]{section,placeholder,up,down,duplicate,remove}){
    button.MinHeight=32;button.Margin=new Thickness(0,0,4,4);foot.Children.Add(button);
   }
   var host=new Grid();center.Children.Add(host);host.Children.Add(plan);StretchList(plan);
   AutomationProperties.SetName(plan,"Service plan");plan.ItemTemplate=(DataTemplate)m.FindResource("PlanRow");
   plan.ItemContainerStyle=(Style)m.FindResource("PlanItem");plan.AllowDrop=true;
   empty=new StackPanel{MaxWidth=340,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   empty.Children.Add(Ui.Words("Start this service",19,Ui.Text,true));
   empty.Children.Add(StaffHint("Drag songs here or start with Sunday sections."));
   var template=m.Mini("Add Sunday sections",()=>Change(p=>ServicePlanner.SundaySections.Select((name,i)=>(name,i))
    .Aggregate(p,(x,s)=>ServicePlanner.AddSection(x,s.name,int.MaxValue,ServicePlanner.Palette[s.i]))));
   template.MinHeight=34;template.Margin=new Thickness(0,10,0,0);empty.Children.Add(template);host.Children.Add(empty);
   plan.SelectionChanged+=(_,_)=>{
    if(filling)return;
    if(!FlushEdits()){SetSelection(inspected);return;}
    Inspect();
   };plan.PreviewKeyDown+=PlanKeys;
   plan.PreviewMouseLeftButtonDown+=(_,e)=>{dragStart=e.GetPosition(plan);var hit=ItemsControl.ContainerFromElement(plan,(DependencyObject)e.OriginalSource) as ListBoxItem;pressed=hit?.Content;
    // Keep a multiple selection when a drag begins on one of its rows.
    if(hit is{IsSelected:true}&&plan.SelectedItems.Count>1&&Keyboard.Modifiers==ModifierKeys.None){hit.Focus();e.Handled=true;}};
   plan.PreviewMouseLeftButtonUp+=(_,_)=>{if(!dragging&&pressed!=null&&plan.SelectedItems.Count>1&&Keyboard.Modifiers==ModifierKeys.None&&plan.SelectedItems.Contains(pressed)){var one=pressed;plan.SelectedItems.Clear();plan.SelectedItems.Add(one);}pressed=null;};
   plan.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||pressed==null||!Moved(e.GetPosition(plan)))return;dragging=true;try{DragGhost.Run(plan,plan.ItemContainerGenerator.ContainerFromItem(pressed) as FrameworkElement,new DataObject(PlanDrag,string.Join(",",Ids())),DragDropEffects.Move,Ids().Length);}finally{dragging=false;pressed=null;}};
   object? song=null;songs.PreviewMouseLeftButtonDown+=(_,e)=>{dragStart=e.GetPosition(songs);song=(ItemsControl.ContainerFromElement(songs,(DependencyObject)e.OriginalSource) as ListBoxItem)?.Content;};songs.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||song==null||!Moved(e.GetPosition(songs)))return;var held=songs.ItemContainerGenerator.ContainerFromItem(song) as FrameworkElement;song=null;DragGhost.Run(songs,held,new DataObject(SongDrag,"1"),DragDropEffects.Copy,Math.Max(1,songs.SelectedItems.Count));};
   plan.DragOver+=(_,e)=>{e.Effects=Smart?DragDropEffects.None:e.Data.GetDataPresent(PlanDrag)?DragDropEffects.Move:e.Data.GetDataPresent(SongDrag)?DragDropEffects.Copy:DragDropEffects.None;if(e.Effects!=DragDropEffects.None){DropMark.Line(plan,DropLine(plan,e));DropMark.Scroll(plan,e);}else DropMark.Clear();e.Handled=true;};plan.DragLeave+=(_,_)=>DropMark.Clear();
   plan.Drop+=(_,e)=>{DropMark.Clear();int line=DropLine(plan,e);if(e.Data.GetDataPresent(PlanDrag)){var ids=Ids();m.Attempt(()=>Change(p=>ServicePlanner.Move(p,ids,line),ids));}else if(e.Data.GetDataPresent(SongDrag))m.Attempt(()=>AddSongs(line));e.Handled=true;};
   var planMenu=new ContextMenu();m.FillMenu(planMenu,[("Move up\tAlt+Up",()=>Nudge(-1)),("Move down\tAlt+Down",()=>Nudge(1)),("Duplicate\tCtrl+D",Duplicate),("Add section above",()=>AddSection()),("",null),("Remove\tDelete",Remove)]);plan.ContextMenu=planMenu;

   inspection.Content=inspector;
   var side=new Rounded(inspection,Ui.House,10){BorderThickness=new Thickness(0)};Grid.SetColumn(side,2);grid.Children.Add(side);
   mode.PreviewKeyDown+=(_,e)=>{
    if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){m.Attempt(Save);e.Handled=true;}
    else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){search.Focus();search.SelectAll();e.Handled=true;}
    else if(Keyboard.FocusedElement is not TextBox&&Keyboard.Modifiers==ModifierKeys.Control&&e.Key is Key.Z or Key.Y){if(e.Key==Key.Z)Undo();else Redo();e.Handled=true;}
   };

   FillSongs();Refresh([]);status.Text=T("Plan edits stay off live output.");plan.Focus();
  }
 }
}
