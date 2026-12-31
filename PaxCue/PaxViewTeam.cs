using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // The Team workspace owns one date selection. Changing dates, tabs or panel
 // widths never constructs another editable copy of a person's schedule.
 internal sealed partial class TeamMode{
  readonly ContentControl tabCommands=new(){Focusable=false,VerticalContentAlignment=VerticalAlignment.Center};
  readonly HashSet<(Guid Team,Guid Person)> openMembers=[];
  const int Gutter=20;

  static Button ActionSize(Button b,bool main=false){
   b.FontSize=14;
   b.MinHeight=34;
   b.Padding=new Thickness(14,5,14,5);
   b.Margin=new Thickness(0);
   if(main){Primary(b);b.BorderThickness=new Thickness(0);}
   return Ui.Round(b,17);
  }
  Button ActionButton(string text,Action run,bool main=false,string? tip=null)=>ActionSize(m.Mini(text,run,tip),main);
  static Button Quiet(Button b){
   b.Background=b.BorderBrush=Brushes.Transparent;
   b.Padding=new Thickness(10,5,10,5);
   return b;
  }
  static Button Danger(Button b){
   b.Foreground=Bad;
   b.BorderBrush=Ui.Edge;
   b.Background=Brushes.Transparent;
   b.HorizontalAlignment=HorizontalAlignment.Left;
   b.Margin=new Thickness(0,20,0,0);
   b.MinHeight=32;
   return b;
  }
  static TextBlock Section(string label){
   var heading=Heading(label);
   heading.FontSize=17;
   heading.Margin=new Thickness(0,16,0,8);
   AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
   return heading;
  }
  static TextBlock Caption(string label)=>Label(label,13);
  static void OnRight(DockPanel row,UIElement e){
   DockPanel.SetDock(e,Dock.Right);
   row.Children.Add(e);
  }
  static void Above(DockPanel dock,UIElement e){
   DockPanel.SetDock(e,Dock.Top);
   dock.Children.Add(e);
  }

  ListBox Navigation(){
   var panel=new FrameworkElementFactory(typeof(StackPanel));
   panel.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
   var nav=new ListBox{
    Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),
    ItemsPanel=new ItemsPanelTemplate(panel),HorizontalAlignment=HorizontalAlignment.Left
   };
   AutomationProperties.SetName(nav,T("Team view"));
   ScrollViewer.SetVerticalScrollBarVisibility(nav,ScrollBarVisibility.Disabled);
   KeyboardNavigation.SetTabNavigation(nav,KeyboardNavigationMode.Once);
   foreach(var label in new[]{"Services","Several weeks","People","Teams","Songs","Reports"}){
    var word=StaffText(T(label),14,TextMuted,true);
    word.ToolTip=null;
    var edge=new Border{Child=word,BorderThickness=new Thickness(0,0,0,2),
     BorderBrush=Brushes.Transparent,Padding=new Thickness(12,0,12,0),Height=44,Background=Brushes.Transparent};
    var item=new ListBoxItem{Style=(Style)m.FindResource("SlideItem"),Content=edge};
    AutomationProperties.SetName(item,T(label));
    void paint(){
     word.Foreground=item.IsSelected?Ui.Sky:item.IsMouseOver?TextMain:TextMuted;
     edge.BorderBrush=item.IsSelected?Ui.Sky:Brushes.Transparent;
     edge.Background=item.IsMouseOver?Ui.Control:Brushes.Transparent;
    }
    item.Selected+=(_,_)=>paint();item.Unselected+=(_,_)=>paint();
    item.MouseEnter+=(_,_)=>paint();item.MouseLeave+=(_,_)=>paint();
    nav.Items.Add(item);
   }
   nav.SelectedIndex=0;
   nav.SelectionChanged+=(_,_)=>{if(nav.SelectedIndex>=0)m.Attempt(()=>Show(nav.SelectedIndex));};
   return nav;
  }

  ListBox Switch(string label,string[] names,int selected,Action<int> changed){
   ListBox? options=null;
   options=m.Segments(label,names,selected,index=>{
    bool restore=options?.IsKeyboardFocusWithin==true;
    changed(index);
    if(!restore)return;
    page.Dispatcher.BeginInvoke(()=>{
     var replacement=Within<ListBox>(page).FirstOrDefault(x=>AutomationProperties.GetName(x)==label);
     if(replacement?.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem item)item.Focus();
    });
   });
   var item=new Style(typeof(ListBoxItem),(Style)m.FindResource("SegmentItem"));
   item.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(12,6,12,6)));
   item.Setters.Add(new Setter(Control.FontSizeProperty,14d));
   item.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.SemiBold));
   options.ItemContainerStyle=item;
   return options;
  }

  static ContextMenu Anchored(FrameworkElement at)=>new(){
   PlacementTarget=at,Placement=PlacementMode.Bottom,VerticalOffset=4,MaxHeight=480
  };
  static void OpenMenu(FrameworkElement at,ContextMenu menu){
   menu.PlacementTarget=at;menu.Placement=PlacementMode.Bottom;menu.VerticalOffset=4;
   menu.IsOpen=true;
  }
  static string Availability(int open,int pending){
   var counts=new List<string>();
   if(open>0)counts.Add(CountText(open,"{0} open"));
   if(pending>0)counts.Add(CountText(pending,"{0} pending"));
   return counts.Count==0?T("Every spot is filled."):string.Join(", ",counts);
  }

  static TextBlock AvailabilityText(int open,int pending){
   var label=StaffText(Availability(open,pending),13,TextMuted);
   if(open>0){
    label.Inlines.Clear();
    label.Inlines.Add(new System.Windows.Documents.Run(CountText(open,"{0} open")){Foreground=Bad});
    if(pending>0)label.Inlines.Add(new System.Windows.Documents.Run(", "+CountText(pending,"{0} pending")));
   }
   return label;
  }

  // The linked order can have any name. Keep an actual date visible even
  // when several orders have the same name or belong to the same Sunday.
  static string DateTitle(DatedService s){
   var day=s.Date.ToString("ddd, MMM d");
   if(s.Name.Contains(s.Date.ToString("MMMM d"),StringComparison.CurrentCultureIgnoreCase))return s.Name;
   return day+"   "+s.Name;
  }
  FrameworkElement DateChoice(DatedService[] shown,DatedService selected){
   var row=new DockPanel{LastChildFill=true,Margin=new Thickness(10,0,0,0)};
   var add=m.IconButton("\uE710","Add a date…",AddDate,14);
   add.Width=34;add.MinHeight=34;
   OnRight(row,add);
   var title=DateTitle(selected);
   var button=Quiet(ActionButton("Dated services",()=>{},tip:title));
   button.HorizontalAlignment=HorizontalAlignment.Right;
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   AutomationProperties.SetName(button,T("Dated services"));
   AutomationProperties.SetItemStatus(button,title);
   var inner=new DockPanel();
   var glyph=Icon("\uE70D",11,TextMuted);glyph.Margin=new Thickness(10,0,0,0);OnRight(inner,glyph);
   inner.Children.Add(StaffText(title,15,TextMain,true));
   button.Content=inner;
   button.Click+=(_,_)=>m.Attempt(()=>{
    var menu=Anchored(button);
    foreach(var s in shown){
     var name=DateTitle(s);
     var detail=Availability(TeamPlanner.Open(F,s).Sum(o=>o.Missing),s.People.Count(a=>a.Status==ReplyStatus.Waiting));
     var item=Item(name,()=>{service=s.Id;Show(0);});
     item.IsChecked=s.Id==selected.Id;
     item.InputGestureText=detail;
     AutomationProperties.SetHelpText(item,detail);
     menu.Items.Add(item);
    }
    menu.Items.Add(new Separator());
    menu.Items.Add(Item(T("Add a date…"),AddDate));
    menu.Items.Add(Item(T("Create several…"),CreateSeveral));
    if(past||shown.Length<F.Services.Length)
     menu.Items.Add(Item(T(past?"Show coming":"Show all"),()=>{past=!past;Show(0);}));
    menu.IsOpen=true;
   });
   int open=TeamPlanner.Open(F,selected).Sum(o=>o.Missing);
   int pending=selected.People.Count(a=>a.Status==ReplyStatus.Waiting);
   var summary=AvailabilityText(open,pending);
   summary.Margin=new Thickness(0,0,6,0);
   row.Children.Add(summary);
   row.Children.Add(button);
   return row;
  }

  FrameworkElement EmptyService(){
   bool first=F.People.Length==0;
   var body=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
    Margin=new Thickness(24),MaxWidth=540};
   var title=StaffText(T(first?"Set up your team":"No upcoming services"),26,TextMain,true);
   title.FontFamily=Ui.Display;
   body.Children.Add(title);
   var hint=StaffHint(first?"Add people or import a spreadsheet to start scheduling.":"Choose a date to start scheduling volunteers.");
   hint.FontSize=15;hint.Margin=new Thickness(0,8,0,20);body.Children.Add(hint);
   var actions=new WrapPanel();
   Button addDate()=>ActionButton("Add a date…",AddDate,!first,"Put one of your services on a date");
   if(first){
    actions.Children.Add(ActionButton("Add people",()=>Pick(2),true));
    var import=Quiet(ActionButton("Import people…",ImportPeople));
    import.Margin=new Thickness(8,0,0,0);actions.Children.Add(import);
   }else actions.Children.Add(addDate());
   body.Children.Add(actions);
   var other=new WrapPanel{Margin=new Thickness(0,16,0,0)};
   void option(Button b){
    b=StaffAction(b);b.Padding=new Thickness(0,5,0,5);
    b.Margin=new Thickness(0,0,22,0);other.Children.Add(b);
   }
   if(first&&F.Teams.Length==0)option(ActionButton("Add usual teams",UsualTeams));
   if(first)option(addDate());
   if(F.Kinds.Length>0)option(ActionButton("Create several…",CreateSeveral));
   if(F.Services.Length>0)option(ActionButton(past?"Show coming":"Show all",()=>{past=!past;Show(0);}));
   if(other.Children.Count>0)body.Children.Add(other);
   return Scrolled(body);
  }

  void OpenOrder(DatedService s){
   if(m.doc.Playlists.All(x=>x.Id!=s.Playlist))throw new InvalidOperationException("That order of service was deleted.");
   m.CloseMode();m.playlist=s.Playlist;m.Refresh();m.OpenPlanner();
  }

  Button ServiceActions(DatedService s){
   Button anchor=null!;
   anchor=m.IconButton("\uE712","Service actions",()=>{
    var menu=Anchored(anchor);
    void command(string name,Action action)=>menu.Items.Add(Item(T(name),action));
    if(!items)command("Open the order",()=>OpenOrder(s));
    command("Copy people from…",()=>CopyFrom(s));
    command("Print…",()=>Print(s));
    menu.Items.Add(new Separator());
    command("Save as a service type…",()=>SaveKind(s));
    command("Create several…",CreateSeveral);
    menu.Items.Add(new Separator());
    var remove=Item(T("Take off the calendar"),()=>{
     Commit(F with{Services=F.Services.Where(x=>x.Id!=s.Id).ToArray()},
      "Removed from the calendar. The order of service is untouched. Ctrl+Z brings it back.");
    });
    remove.Foreground=Bad;
    menu.Items.Add(remove);
    menu.IsOpen=true;
   },16);
   anchor.Width=34;anchor.MinHeight=34;
   return anchor;
  }

  FrameworkElement ServiceTools(DatedService s){
   var tools=new DockPanel{Margin=new Thickness(0,0,0,4)};
   if(items){
    OnRight(tools,ActionButton("Open the order",()=>OpenOrder(s),true));
   }else{
    bool openings=TeamPlanner.Open(F,s).Length>0;
    if(openings)OnRight(tools,ActionButton("Fill all open spots",()=>{
     var (f,n,left)=TeamPlanner.Fill(F,s.Id);Commit(f,Filled(n,left));
    },true));
    if(s.People.Any(a=>a.Status!=ReplyStatus.Declined)){
     var invite=ActionButton("Invite and remind…",()=>Invite(s),!openings);
     if(openings){Quiet(invite);invite.Margin=new Thickness(4,0,6,0);}
     OnRight(tools,invite);
    }
   }
   var view=Switch("Service detail",["Who is serving","Songs and items"],items?1:0,i=>{
    items=i==1;Show(0);
   });
   view.HorizontalAlignment=HorizontalAlignment.Left;
   tools.Children.Add(view);
   return tools;
  }

  static UniformGrid RoleGrid(){
   var roles=new UniformGrid{Columns=2,Margin=new Thickness(0,4,0,6)};
   roles.SizeChanged+=(_,e)=>roles.Columns=Math.Max(1,(int)(e.NewSize.Width/139));
   return roles;
  }
 }
}
