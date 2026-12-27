using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
// Team mode: who serves, when, in what key, and who has said yes. Each change is saved to the team file
// straight away with its own undo. It never edits a live slide.
public partial class MainWindow{
 TeamFile? team;TeamStore? teamStore;readonly Stack<TeamFile> teamUndo=new(),teamRedo=new();TeamServer? teamServer;TeamMode? teamMode;
 string TeamPath=>Path.Combine(ContentHome,"Team","team.json");
 TeamFile TeamData{get{if(team==null){teamStore=new(TeamPath);team=teamStore.Read();}return team;}}
 void SaveTeam(TeamFile next,bool byVolunteer=false){if(!byVolunteer)RequireEditing();var before=TeamData;if(ReferenceEquals(next,before))return;next=TeamPlanner.Remember(next,doc);teamStore!.Write(next);if(!byVolunteer){teamUndo.Push(before);teamRedo.Clear();}else{teamUndo.Clear();teamRedo.Clear();}team=next;}
 void OpenTeam(){if(teamMode!=null)return;RequireEditing();teamMode=new TeamMode(this);}
 // Song history has to outlive the order of service it came from, so it is copied just before one is deleted.
 void KeepSongHistory(){try{var kept=TeamPlanner.Remember(TeamData,doc);if(!ReferenceEquals(kept,TeamData))SaveTeam(kept,true);}catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){}}
 void ServingSummary(Panel to,Guid list){
  TeamFile f;try{f=TeamData;}catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){return;}to.Children.Add(Heading("Who is serving"));if(f.Services.FirstOrDefault(s=>s.Playlist==list) is not DatedService s){to.Children.Add(Note("This service has no date yet. Save the plan, then choose Team to give it a date and schedule people."));return;}
  to.Children.Add(Note(s.Date.ToString("dddd, MMMM d")+(TeamPlanner.Open(f,s).Sum(o=>o.Missing) is >0 and var n?$". {n} open.":". Every spot is filled.")));foreach(var a in s.People.Where(a=>a.Status!=ReplyStatus.Declined)){var line=Small(TeamPlanner.Position(f,a.Position).Position.Name+":  "+f.People.Single(p=>p.Id==a.Person).Name+(a.Status==ReplyStatus.Waiting?"  (no answer yet)":""),12,a.Status==ReplyStatus.Waiting?TextMuted:TextMain);line.Margin=new Thickness(0,0,0,3);to.Children.Add(line);}
 }
 // ---- Volunteer page -------------------------------------------------------------------
 void StopVolunteerPage(){teamServer?.Dispose();teamServer=null;}
 void StartVolunteerPage(System.Net.IPAddress address,int port){StopVolunteerPage();_=TeamData;teamServer=new(address,port,(code,what,body)=>Dispatcher.InvokeAsync(()=>Volunteer(code,what,body)).Task,(code,id)=>Dispatcher.InvokeAsync(()=>VolunteerDesk.Who(TeamData,code) is TeamPerson p?VolunteerDesk.File(doc,TeamData,p.Id,id,DateOnly.FromDateTime(DateTime.Now)):null).Task);}
 (int,object) Volunteer(string code,string what,System.Text.Json.JsonElement body){
  if(VolunteerDesk.Who(TeamData,code) is not TeamPerson p)return(403,new{Message="This link is not valid any more. Ask for a new one."});var today=DateOnly.FromDateTime(DateTime.Now);
  try{if(what!="me"){var (next,done)=VolunteerDesk.Act(TeamData,p.Id,what,body,today);SaveTeam(next,true);state.Text=done+".";teamMode?.Reload();}return(200,VolunteerDesk.Page(doc,TeamData,p.Id,today,LiveItem()));}
  catch(Exception e) when(e is InvalidDataException or InvalidOperationException or IOException){return(409,new{Message=e.Message});}
 }
 (Guid,LiveNow)? LiveItem(){
  if(engine.State.Current is not {} c||doc.Playlists.FirstOrDefault(p=>p.Id==playlist) is not Playlist pl||!engine.State.Layers.ContainsKey(Plane.Slide))return null;var entries=Rundown.ResolveEntries(doc,pl);int at=Array.FindIndex(entries,e=>e.Id==c.Entry);if(at<0)return null;string title(Entry e)=>doc.Library.FirstOrDefault(x=>x.Id==e.PresentationId)?.Title??"";int spent=itemEntry==c.Entry?(int)(DateTimeOffset.UtcNow-itemSince).TotalSeconds:0;
  return(pl.Id,new(title(entries[at]),at+1<entries.Length?title(entries[at+1]):"",spent,entries[at].PlannedSeconds,BehindSeconds(pl,entries,at,spent)));
 }
 int BehindSeconds(Playlist pl,Entry[] entries,int at,int spent){if(!TimeOnly.TryParseExact(pl.StartsAt,"HH:mm",out var start)||entries[at].PlannedSeconds==0)return 0;double due=start.ToTimeSpan().TotalSeconds+entries.Take(at).Sum(e=>e.PlannedSeconds)+Math.Min(spent,entries[at].PlannedSeconds);double off=DateTime.Now.TimeOfDay.TotalSeconds-due;return Math.Abs(off)>3*3600?0:(int)off;}
 Window? volunteerWindow;
 void VolunteerPagePanel(){
  RequireEditing();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Volunteer page",panel,600,560);volunteerWindow=w;w.Closed+=(_,_)=>volunteerWindow=null;
  panel.Children.Add(Note("Volunteers can respond, sign up and practice from their phones while PaxCue is open."));
  var warning=Note("Use a private, password-protected network. Links are unencrypted and anyone with a link can respond for that volunteer.");
  warning.Foreground=Warn;panel.Children.Add(warning);
  var address=Label("This computer's address");panel.Children.Add(address);
  var pick=new ComboBox{ItemsSource=PrivateAddresses(),SelectedIndex=0};
  AutomationProperties.SetName(pick,T("This computer's address"));panel.Children.Add(pick);
  var status=Note("");status.Margin=new Thickness(0,10,0,4);panel.Children.Add(status);
  AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
  var row=new WrapPanel{Margin=new Thickness(0,10,0,6)};panel.Children.Add(row);
  Button on=null!,off=null!;
  void show(){
   bool running=teamServer!=null,available=pick.SelectedItem is System.Net.IPAddress;
   status.Text=running?T("On")+"    "+teamServer!.Url:available?"":T("Connect this computer to a private network.");
   status.Foreground=running?Good:Warn;status.Visibility=status.Text==""?Visibility.Collapsed:Visibility.Visible;
   address.Visibility=pick.Visibility=on.Visibility=running?Visibility.Collapsed:Visibility.Visible;
   on.IsEnabled=available;off.Visibility=running?Visibility.Visible:Visibility.Collapsed;
  }
  row.Children.Add(on=Primary(Btn("Turn on",()=>{
   if(pick.SelectedItem is not System.Net.IPAddress a)return;
   try{StartVolunteerPage(a,TeamServer.StandardPort);}
   catch(System.Net.Sockets.SocketException){show();status.Visibility=Visibility.Visible;status.Foreground=Warn;status.Text=T("Cannot open the volunteer page. Check the network and close other copies of PaxCue.");return;}
   show();
  })));
  row.Children.Add(off=Btn("Turn off",()=>{StopVolunteerPage();show();}));row.Children.Add(Btn("Close",w.Close));
  on.ToolTip=T("Windows may ask to allow PaxCue on private networks the first time.");
  show();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("volunteer-page.png",w);w.Close();}else w.ShowDialog();
 }
 internal sealed class TeamMode{
  readonly MainWindow m;readonly TextBlock status;readonly ContentControl page=new(){Focusable=false};readonly ListBox tabs;int tab;Guid? service,person,group;bool items,past;DateOnly from=DateOnly.FromDateTime(DateTime.Today.AddMonths(-3)),to=DateOnly.FromDateTime(DateTime.Today);string find="";int weekStart;
  static DateOnly Today=>DateOnly.FromDateTime(DateTime.Now);TeamFile F=>m.TeamData;internal string Status=>status.Text;internal ContentControl Content=>page;internal Window? Sheet;
  internal TeamMode(MainWindow owner){
   m=owner;_=F;var (mode,body,tools,st)=m.OpenMode("Team");status=st;tools.Children.Add(m.IconButton("\uE7A7","Undo (Ctrl+Z)",Undo));tools.Children.Add(m.IconButton("\uE7A6","Redo (Ctrl+Y)",Redo));var web=m.Mini("Volunteer page…",m.VolunteerPagePanel);web.Margin=new Thickness(8,0,6,0);tools.Children.Add(web);var done=m.Mini("Done",m.CloseMode);done.Margin=new Thickness(0);tools.Children.Add(done);
   tabs=m.Segments("Team view",["Services","Several weeks","People","Teams","Songs","Reports"],0,i=>Show(i));tabs.Margin=new Thickness(12,8,12,8);tabs.HorizontalAlignment=HorizontalAlignment.Left;var bar=m.Bar(tabs,Panel);DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);body.Children.Add(page);
   mode.PreviewKeyDown+=(_,e)=>{if(Keyboard.FocusedElement is TextBox||Keyboard.Modifiers!=ModifierKeys.Control)return;if(e.Key==Key.Z){m.Attempt(Undo);e.Handled=true;}else if(e.Key==Key.Y){m.Attempt(Redo);e.Handled=true;}};
   service=(F.Services.FirstOrDefault(s=>s.Playlist==m.playlist)??Coming().FirstOrDefault())?.Id;status.Text=T("Changes save automatically");Show(0);
  }
  internal void Pick(int i)=>tabs.SelectedIndex=i;
  internal void Select(Guid? s=null,Guid? p=null,Guid? t=null,bool? list=null){service=s??service;person=p??person;group=t??group;items=list??items;Show(tab);}
  void Show(int i){tab=i;page.Content=i switch{0=>Services(),1=>Weeks(),2=>PeoplePage(),3=>TeamsPage(),4=>SongsPage(),_=>Reports()};}
  internal void Reload(){double at=Scroll()?.VerticalOffset??0;Show(tab);page.UpdateLayout();Scroll()?.ScrollToVerticalOffset(at);}
  ScrollViewer? Scroll()=>Within<ScrollViewer>(page).FirstOrDefault(s=>Equals(s.Tag,"main"));
  internal void Commit(TeamFile next,string said){m.SaveTeam(next);status.Text=said;Reload();}
  void Undo(){m.RequireEditing();if(m.teamUndo.TryPop(out var x)){var now=F;m.teamStore!.Write(x);m.teamRedo.Push(now);m.team=x;status.Text="Undone.";Reload();}}
  void Redo(){m.RequireEditing();if(m.teamRedo.TryPop(out var x)){var now=F;m.teamStore!.Write(x);m.teamUndo.Push(now);m.team=x;status.Text="Redone.";Reload();}}
  IEnumerable<DatedService> Coming()=>F.Services.Where(s=>s.Date>=Today).OrderBy(s=>s.Starts);
  // ---- Small building blocks
  static ScrollViewer Scrolled(UIElement e,bool main=false)=>new(){Content=e,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Tag=main?"main":null};
  TextBox Field(Panel to,string label,string value,Action<string> apply,string? tip=null,bool lines=false){
   to.Children.Add(Label(label));var box=new TextBox{Text=value,ToolTip=tip,AcceptsReturn=lines,TextWrapping=lines?TextWrapping.Wrap:TextWrapping.NoWrap,MinHeight=lines?64:0,VerticalContentAlignment=lines?VerticalAlignment.Top:VerticalAlignment.Center};AutomationProperties.SetName(box,label);to.Children.Add(box);bool busy=false;
   void commit(){if(busy||box.Text==value)return;busy=true;try{var was=value;value=box.Text;try{apply(box.Text);box.ClearValue(Control.BorderBrushProperty);box.ToolTip=tip;}catch{value=was;throw;}}catch(Exception e){status.Text=e.Message;box.BorderBrush=Bad;box.ToolTip=e.Message;}finally{busy=false;}}
   box.LostKeyboardFocus+=(_,_)=>box.Dispatcher.BeginInvoke(commit);box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&!lines){commit();e.Handled=true;}};return box;
  }
  ComboBox Choice(Panel to,string label,string[] options,int at,Action<int> apply){if(label!="")to.Children.Add(Label(label));var c=new ComboBox{ItemsSource=options,SelectedIndex=at};AutomationProperties.SetName(c,label);to.Children.Add(c);c.SelectionChanged+=(_,_)=>{if(c.SelectedIndex>=0)c.Dispatcher.BeginInvoke(()=>m.Attempt(()=>apply(c.SelectedIndex)));};return c;}
  CheckBox Tick(Panel to,string label,bool on,Action<bool> apply){var c=new CheckBox{Content=label,IsChecked=on,Foreground=TextMain,Margin=new Thickness(0,4,12,4)};c.Click+=(_,_)=>m.Attempt(()=>apply(c.IsChecked==true));to.Children.Add(c);return c;}
  static Grid Split(double left,double right){var g=new Grid();if(left>0)g.ColumnDefinitions.Add(new(){Width=new GridLength(left)});g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});if(right>0)g.ColumnDefinitions.Add(new(){Width=new GridLength(right)});return g;}
  static void Put(Grid g,UIElement e,int col){Grid.SetColumn(e,col);g.Children.Add(e);}
  FrameworkElement Side(UIElement content)=>new Border{Background=Panel,BorderBrush=Divider,BorderThickness=new Thickness(1,0,0,0),Child=Scrolled(content)};
  static Brush Shade(ReplyStatus s)=>s==ReplyStatus.Accepted?Good:s==ReplyStatus.Declined?Bad:Warn;static string Word(ReplyStatus s)=>s==ReplyStatus.Accepted?"yes":s==ReplyStatus.Declined?"said no":"no answer yet";
  static string CountText(int value,string pattern)=>T(pattern).Replace("{0}",value.ToString());
  FrameworkElement ListPane(string name,(Guid Id,string Title,string Detail,Brush? Mark)[] rows,Guid? at,Action<Guid> pick,params UIElement[] foot){
   var d=new DockPanel{Background=Panel,LastChildFill=rows.Length>0};
   var bottom=new WrapPanel{Margin=new Thickness(10,8,6,4)};
   foreach(var f in foot)bottom.Children.Add(f);
   var bar=new Border{Child=bottom,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0)};
   DockPanel.SetDock(bar,Dock.Bottom);d.Children.Add(bar);
   if(rows.Length==0){
    var empty=Note("No matches");empty.Margin=new Thickness(12,14,12,0);
    if(name=="People"&&find!="")d.Children.Add(empty);
    return d;
   }
   var list=new ListBox{Background=Panel,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
   ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);AutomationProperties.SetName(list,T(name));
   foreach(var r in rows){
    var line=new DockPanel();
    if(r.Mark!=null)line.Children.Add(StaffMark(r.Mark));
    var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
    var title=StaffText(r.Title,13,TextMain,true);words.Children.Add(title);
    var detail=StaffText(r.Detail,12,TextMuted);
    if(r.Detail!=""){detail.Margin=new Thickness(0,2,0,0);words.Children.Add(detail);}
    line.Children.Add(words);
    var item=new ListBoxItem{Content=line,Tag=r.Id,Padding=new Thickness(14,8,12,8),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    AutomationProperties.SetName(item,r.Title);AutomationProperties.SetHelpText(item,r.Detail);
    item.Selected+=(_,_)=>detail.Foreground=TextMain;
    item.Unselected+=(_,_)=>detail.Foreground=TextMuted;
    list.Items.Add(item);if(r.Id==at)list.SelectedItem=item;
   }
   list.Loaded+=(_,_)=>{if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);};
   list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is ListBoxItem{Tag:Guid id})list.Dispatcher.BeginInvoke(()=>m.Attempt(()=>{
    bool restore=list.IsKeyboardFocusWithin;
    pick(id);
    if(restore&&page.Content is FrameworkElement view){
     view.UpdateLayout();
     if(Within<ListBox>(view).FirstOrDefault(x=>AutomationProperties.GetName(x)==T(name))?.SelectedItem is ListBoxItem chosen)chosen.Focus();
    }
   }));};
   d.Children.Add(list);return d;
  }
  Window Open(string title,double width,double height,Func<StackPanel,Window,bool> fill){var p=new StackPanel{Margin=new Thickness(20)};var w=m.Dialog(title,p,width,height);Sheet=w;w.Closed+=(_,_)=>Sheet=null;fill(p,w);if(m.verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();return w;}
  // A person's own mail program opens with the words filled in. Nothing is sent from here.
  internal Action<string> Launch=place=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(place){UseShellExecute=true});
  // ---- Services
  FrameworkElement Services(){
   var shown=(past?F.Services.OrderByDescending(s=>s.Starts):Coming()).ToArray();
   if(shown.All(s=>s.Id!=service))service=shown.FirstOrDefault()?.Id;
   Button dateAction()=>m.Mini("Add a date…",AddDate,"Put one of your services on a date");
   Button several()=>m.Mini("Create several…",CreateSeveral,"Make the next few weeks from a service type");
   Button filter()=>m.Mini(past?"Show coming":"Show all",()=>{past=!past;Show(0);});
   if(service is not Guid now){
    bool first=F.People.Length==0;
    var empty=new StackPanel{MaxWidth=520,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    empty.Children.Add(StaffText(T(first?"Set up your team":"No upcoming services"),20,TextMain,true));
    empty.Children.Add(StaffHint(first?"Add people or import a spreadsheet to start scheduling.":"Choose a date to start scheduling volunteers."));
    var go=new WrapPanel();empty.Children.Add(go);
    if(first){
     go.Children.Add(Primary(m.Mini("Add people",()=>Pick(2))));go.Children.Add(m.Mini("Import people…",ImportPeople));
     if(F.Teams.Length==0)go.Children.Add(m.Mini("Add usual teams",UsualTeams));
    }
    go.Children.Add(first?dateAction():Primary(dateAction()));
    if(F.Kinds.Length>0)go.Children.Add(several());
    if(F.Services.Length>0)go.Children.Add(filter());
    return empty;
   }
   var g=Split(m.compact?222:262,m.compact?280:318);
   var actions=new List<UIElement>{dateAction(),several()};
   if(past||shown.Length<F.Services.Length)actions.Add(filter());
   Put(g,ListPane("Dated services",shown.Select(row=>{
    int open=TeamPlanner.Open(F,row).Sum(o=>o.Missing),wait=row.People.Count(a=>a.Status==ReplyStatus.Waiting);
    var facts=new List<string>();
    if(!row.Name.Contains(row.Date.ToString("MMMM d"),StringComparison.CurrentCultureIgnoreCase))facts.Add(row.Date.ToString("ddd, MMM d"));
    if(open>0)facts.Add(CountText(open,"{0} open"));
    if(wait>0)facts.Add(CountText(wait,"{0} pending"));
    return(row.Id,row.Name,string.Join(", ",facts),(Brush?)null);
   }).ToArray(),service,id=>{service=id;Show(0);},actions.ToArray()),0);
   var s=TeamPlanner.Service(F,now);var center=new DockPanel();
   var view=m.Segments("Service detail",["Who is serving","Songs and items"],items?1:0,i=>{items=i==1;Show(0);});
   view.Margin=new Thickness(14,12,14,4);view.HorizontalAlignment=HorizontalAlignment.Left;
   DockPanel.SetDock(view,Dock.Top);center.Children.Add(view);
   center.Children.Add(Scrolled(items?Items(s):Serving(s),true));Put(g,center,1);Put(g,Side(Details(s)),2);return g;
  }
  StackPanel Serving(DatedService s){
   var p=new StackPanel{Margin=new Thickness(14,4,14,20)};if(F.Teams.Length==0){p.Children.Add(Note("There are no teams yet."));var row=new WrapPanel();row.Children.Add(m.Mini("Add usual teams",UsualTeams));row.Children.Add(m.Mini("Make a team",()=>Pick(3)));p.Children.Add(row);return p;}
   var openings=TeamPlanner.Open(F,s).Select(x=>x.Team.Id).ToHashSet();
   foreach(var t in F.Teams){
    var positions=t.Positions.Select(o=>o.Id).ToHashSet();
    var on=s.People.Where(a=>positions.Contains(a.Position)).ToArray();
    var head=new DockPanel{Margin=new Thickness(0,14,0,6)};
    if(openings.Contains(t.Id)){
     var fill=StaffAction(m.Mini("Fill open spots",()=>{var (f,n,left)=TeamPlanner.Fill(F,s.Id,t.Id);Commit(f,Filled(n,left));},$"Fill open {t.Name} spots"));
     DockPanel.SetDock(fill,Dock.Right);head.Children.Add(fill);
    }
    head.Children.Add(StaffMark(ToneOr(t.Color,"#5F7185")));
    var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
    label.Children.Add(StaffText(t.Name,15,TextMain,true));
    var counts=new List<string>();
    void count(ReplyStatus value,string pattern){int n=on.Count(a=>a.Status==value);if(n>0)counts.Add(CountText(n,pattern));}
    count(ReplyStatus.Accepted,"{0} confirmed");count(ReplyStatus.Waiting,"{0} pending");count(ReplyStatus.Declined,"{0} declined");
    if(counts.Count>0)label.Children.Add(StaffText(string.Join(", ",counts),12,TextMuted));
    head.Children.Add(label);p.Children.Add(head);
    foreach(var o in t.Positions){
     var need=s.Needs.FirstOrDefault(n=>n.Position==o.Id);int want=need?.Count??0,have=on.Count(a=>a.Position==o.Id&&a.Status!=ReplyStatus.Declined);
     var line=new Grid{MinHeight=38};
     line.ColumnDefinitions.Add(new(){Width=new GridLength(m.compact?110:148)});
     line.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
     line.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
     var role=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,6,4)};
     role.Children.Add(StaffText(o.Name));
     if(need?.SignUp==true)role.Children.Add(StaffText(T("sign-up on"),12,Good));
     Put(line,role,0);
     var chips=new WrapPanel{Margin=new Thickness(0,3,0,3),VerticalAlignment=VerticalAlignment.Center};Put(line,chips,1);
     foreach(var a in on.Where(a=>a.Position==o.Id).OrderBy(a=>a.Status))chips.Children.Add(Chip(s,a));
     if(have<want){
      var add=StaffAction(m.Mini(CountText(want-have,"{0} open"),()=>{},$"Choose someone for {o.Name}"));
      add.Foreground=Bad;add.Click+=(_,_)=>Choose(add,s,o.Id);chips.Children.Add(add);
     }
     var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0)};void set(int n)=>Commit(TeamPlanner.With(F,s with{Needs=[..s.Needs.Where(x=>x.Position!=o.Id),new(o.Id,n,need?.SignUp==true)]}),$"{o.Name} needs {n}.");var less=m.IconButton("\uE738",$"Need one fewer {o.Name}",()=>set(want-1),10);less.IsEnabled=want>0;tools.Children.Add(less);tools.Children.Add(new TextBlock{Text=want.ToString(),Width=18,TextAlignment=TextAlignment.Center,Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,ToolTip="How many are needed"});tools.Children.Add(m.IconButton("\uE710",$"Need one more {o.Name}",()=>set(want+1),10));
     Button more=null!;more=m.IconButton("\uE712",$"More for {o.Name}",()=>{var menu=new ContextMenu{PlacementTarget=more};menu.Items.Add(Item("Choose someone…",()=>Choose(more,s,o.Id)));var sign=Item(need?.SignUp==true?"Stop letting people sign up":"Let people sign up",()=>Commit(TeamPlanner.With(F,s with{Needs=[..s.Needs.Where(x=>x.Position!=o.Id),new(o.Id,Math.Max(1,want),need?.SignUp!=true)]}),need?.SignUp==true?"Sign-up closed.":"Volunteers on this team can now take this spot from the volunteer page."));menu.Items.Add(sign);menu.IsOpen=true;});tools.Children.Add(more);
     Put(line,tools,2);
     p.Children.Add(new Border{Child=line,BorderThickness=new Thickness(0,1,0,0),BorderBrush=Divider});
    }
   }return p;
  }
  static string Filled(int n,OpenSpot[] left)=>(n==0?"Nobody free was found.":$"Filled {n}. No one has been told yet.")+(left.Length>0?" Still open: "+string.Join(", ",left.Select(o=>o.Position.Name))+".":"");
  MenuItem Item(string text,Action run,bool on=true){var i=new MenuItem{Header=text.Replace("_","__"),IsEnabled=on};i.Click+=(_,_)=>m.Attempt(run);return i;}
  internal void Choose(FrameworkElement at,DatedService s,Guid position){var menu=ChooseMenu(s,position);menu.PlacementTarget=at;menu.IsOpen=true;}
  internal ContextMenu ChooseMenu(DatedService s,Guid position){
   var menu=new ContextMenu{MaxHeight=460};var found=TeamPlanner.Candidates(F,s,position);foreach(var c in found.Take(60))menu.Items.Add(Item(c.Person.Name+"   "+(c.Problems.Length>0?string.Join(", ",c.Problems):c.LastServed is DateOnly d?"last served "+d.ToString("MMM d"):"has not served yet"),()=>Commit(TeamPlanner.Assign(F,s.Id,position,c.Person.Id),c.Person.Name+" is scheduled. They have not been told yet."+(c.Problems.Length>0?" Note: "+string.Join(", ",c.Problems)+".":""))));
   if(found.Length==0)menu.Items.Add(Item("Nobody on this team does this yet",()=>{},false));var others=F.People.Where(p=>p.Active&&found.All(c=>c.Person.Id!=p.Id)&&s.People.All(a=>a.Person!=p.Id||a.Position!=position)).OrderBy(p=>p.Name).Take(200).ToArray();if(others.Length>0){menu.Items.Add(new Separator());var any=new MenuItem{Header="Someone else"};foreach(var p in others)any.Items.Add(Item(p.Name,()=>{var (why,_)=TeamPlanner.Problems(F,s,p.Id,position);Commit(TeamPlanner.Assign(F,s.Id,position,p.Id),p.Name+" is scheduled."+(why.Length>0?" Note: "+string.Join(", ",why)+".":""));}));menu.Items.Add(any);}return menu;
  }
  internal Button Chip(DatedService s,Assignment a){
   var who=F.People.Single(p=>p.Id==a.Person);var b=m.Mini(who.Name,()=>{},$"{who.Name}, {Word(a.Status)}"+(a.Reason!=""?": "+a.Reason:""));StaffRow(b,Words(who.Name,a.Status));
   b.MinHeight=28;b.HorizontalAlignment=HorizontalAlignment.Left;
   void menu(){var x=new ContextMenu{PlacementTarget=b};void to(string t,ReplyStatus r)=>x.Items.Add(Item(t,()=>Commit(TeamPlanner.Reply(F,s.Id,a.Id,r),$"{who.Name}: {Word(r)}."),a.Status!=r));to("Said yes",ReplyStatus.Accepted);to("Said no",ReplyStatus.Declined);to("No answer yet",ReplyStatus.Waiting);x.Items.Add(new Separator());
    if(s.Times.Length>1){var t=new MenuItem{Header="Which times"};foreach(var time in s.Times.OrderBy(q=>q.Starts)){var on=a.Times==null||a.Times.Contains(time.Id);var i=Item(TeamShare.When(time),()=>{var next=(a.Times??s.Times.Select(q=>q.Id)).ToHashSet();if(on)next.Remove(time.Id);else next.Add(time.Id);if(next.Count==0)throw new InvalidOperationException("Leave at least one time, or remove them instead.");Commit(TeamPlanner.Change(F,s.Id,a.Id,q=>q with{Times=next.Count==s.Times.Length?null:next.ToArray()}),"Times changed for "+who.Name+".");});i.IsChecked=on;t.Items.Add(i);}x.Items.Add(t);}
    x.Items.Add(Item("Open "+who.Name,()=>{person=who.Id;Pick(2);}));x.Items.Add(Item("Remove from this service",()=>Commit(TeamPlanner.Unassign(F,s.Id,a.Id),who.Name+" removed. Ctrl+Z brings them back.")));x.IsOpen=true;}
   b.Click+=(_,_)=>menu();return b;
  }
  static DockPanel Words(string name,ReplyStatus s){
   var p=new DockPanel();
   p.Children.Add(Icon(s==ReplyStatus.Accepted?"\uE73E":s==ReplyStatus.Declined?"\uE711":"\uE9CE",12,Shade(s)));
   var text=StaffText(name,13,s==ReplyStatus.Declined?TextMuted:TextMain);
   text.ToolTip=null;text.Margin=new Thickness(7,0,0,0);
   if(s==ReplyStatus.Declined)text.TextDecorations=TextDecorations.Strikethrough;
   p.Children.Add(text);return p;
  }
  StackPanel Details(DatedService s){
   var p=new StackPanel{Margin=new Thickness(14,10,14,16)};void save(DatedService n,string said="Saved.")=>Commit(TeamPlanner.With(F,n),said);
   var quick=new WrapPanel();
   bool open=TeamPlanner.Open(F,s).Length>0;
   if(open)quick.Children.Add(Primary(m.Mini("Fill all open spots",()=>{var (f,n,left)=TeamPlanner.Fill(F,s.Id);Commit(f,Filled(n,left));})));
   if(s.People.Any(a=>a.Status!=ReplyStatus.Declined)){
    var invite=m.Mini("Invite and remind…",()=>Invite(s));quick.Children.Add(open?invite:Primary(invite));
   }
   if(quick.Children.Count>0)p.Children.Add(quick);
   Field(p,"Name",s.Name,v=>save(s with{Name=v.Trim()}));
   p.Children.Add(Label("Date"));var date=new DatePicker{SelectedDate=s.Date.ToDateTime(TimeOnly.MinValue)};AutomationProperties.SetName(date,"Service date");p.Children.Add(date);date.SelectedDateChanged+=(_,_)=>{if(date.SelectedDate is DateTime d&&DateOnly.FromDateTime(d)!=s.Date)date.Dispatcher.BeginInvoke(()=>m.Attempt(()=>save(TeamPlanner.MoveTo(s,DateOnly.FromDateTime(d)),s.People.Length>0?"Moved. Everyone needs to answer again for the new date.":"Moved.")));};Field(p,"Series",s.Series,v=>save(s with{Series=v.Trim()}));
   p.Children.Add(Heading("Times"));foreach(var t in s.Times.OrderBy(t=>t.Starts)){var row=new DockPanel{Margin=new Thickness(0,0,0,3),Background=Rail};var drop=m.IconButton("\uE711","Remove "+t.Name,()=>save(s with{Times=s.Times.Where(x=>x.Id!=t.Id).ToArray(),People=s.People.Select(a=>a.Times==null?a:a with{Times=a.Times.Where(x=>x!=t.Id).ToArray() is{Length:>0} left?left:null}).ToArray()}),10);DockPanel.SetDock(drop,Dock.Right);row.Children.Add(drop);var edit=m.IconButton("\uE70F","Change "+t.Name,()=>EditTime(s,t),11);DockPanel.SetDock(edit,Dock.Right);row.Children.Add(edit);var words=new StackPanel{Margin=new Thickness(8,4,0,4)};words.Children.Add(Small(t.Name,12,TextMain));words.Children.Add(Small(t.Starts.ToString("ddd, MMM d, h:mm tt")+$", {t.Minutes} min"+(t.Teams!=null?", "+string.Join(", ",F.Teams.Where(x=>t.Teams.Contains(x.Id)).Select(x=>x.Name)):""),12));row.Children.Add(words);p.Children.Add(row);}
   var times=new WrapPanel{Margin=new Thickness(0,4,0,0)};times.Children.Add(m.Mini("Add service time",()=>EditTime(s,new(Guid.NewGuid(),ServiceTimeKind.Service,"Second service",s.Starts.AddHours(2),75))));times.Children.Add(m.Mini("Add rehearsal",()=>EditTime(s,new(Guid.NewGuid(),ServiceTimeKind.Rehearsal,"Rehearsal",s.Date.AddDays(-3).ToDateTime(new TimeOnly(19,0)),90))));p.Children.Add(times);
   p.Children.Add(Heading("Notes"));string note(Guid t)=>(s.Notes??[]).FirstOrDefault(n=>n.Team==t)?.Text??"";DatedService noted(Guid t,string v)=>s with{Notes=[..(s.Notes??[]).Where(n=>n.Team!=t),..(v.Trim()==""?[]:new[]{new TeamNote(t,v.Trim())})]};Field(p,"For everyone",note(Guid.Empty),v=>save(noted(Guid.Empty,v)),lines:true);foreach(var t in F.Teams.Where(t=>note(t.Id)!=""))Field(p,"For "+t.Name,note(t.Id),v=>save(noted(t.Id,v)),lines:true);if(F.Teams.Any(t=>note(t.Id)=="")){Button add=null!;add=m.Mini("Add a note for one team",()=>{var x=new ContextMenu{PlacementTarget=add};foreach(var t in F.Teams.Where(t=>note(t.Id)==""))x.Items.Add(Item(t.Name,()=>save(noted(t.Id,"Note for "+t.Name))));x.IsOpen=true;});add.HorizontalAlignment=HorizontalAlignment.Left;add.Margin=new Thickness(0,6,0,0);p.Children.Add(add);}
   var act=new WrapPanel{Margin=new Thickness(0,10,0,0)};p.Children.Add(act);act.Children.Add(m.Mini("Copy people from…",()=>CopyFrom(s)));act.Children.Add(m.Mini("Print…",()=>Print(s)));act.Children.Add(m.Mini("Open the order",()=>{if(m.doc.Playlists.All(x=>x.Id!=s.Playlist))throw new InvalidOperationException("That order of service was deleted.");m.CloseMode();m.playlist=s.Playlist;m.Refresh();m.OpenPlanner();}));act.Children.Add(m.Mini("Save as a service type…",()=>SaveKind(s)));var remove=m.Mini("Take off the calendar",()=>{Commit(F with{Services=F.Services.Where(x=>x.Id!=s.Id).ToArray()},"Removed from the calendar. The order of service is untouched. Ctrl+Z brings it back.");});remove.HorizontalAlignment=HorizontalAlignment.Left;remove.Margin=new Thickness(0,16,0,0);p.Children.Add(remove);return p;
  }
  static (DateOnly,TimeOnly) Read(DatePicker d,TextBox t){if(d.SelectedDate is not DateTime day)throw new InvalidDataException("Choose a date.");if(!TimeOnly.TryParse(t.Text,out var at))throw new InvalidDataException("Enter a time such as 10:00 AM.");return(DateOnly.FromDateTime(day),at);}
  void EditTime(DatedService s,ServiceTime t)=>Open("Time",440,460,(p,w)=>{
   p.Children.Add(Label("Name"));var name=new TextBox{Text=t.Name,MaxLength=100};AutomationProperties.SetName(name,"Time name");p.Children.Add(name);p.Children.Add(Label("Kind"));var kind=new ComboBox{ItemsSource=new[]{"Service","Rehearsal","Other"},SelectedIndex=(int)t.Kind};p.Children.Add(kind);p.Children.Add(Label("Date"));var date=new DatePicker{SelectedDate=t.Starts.Date};p.Children.Add(date);p.Children.Add(Label("Starts"));var clock=new TextBox{Text=t.Starts.ToString("h:mm tt")};p.Children.Add(clock);p.Children.Add(Label("Minutes"));var length=new TextBox{Text=t.Minutes.ToString()};p.Children.Add(length);
   p.Children.Add(Label("Who comes"));var all=new WrapPanel();p.Children.Add(all);var picks=F.Teams.Select(x=>{var c=new CheckBox{Content=x.Name,IsChecked=t.Teams==null||t.Teams.Contains(x.Id),Foreground=TextMain,Margin=new Thickness(0,4,12,4),Tag=x.Id};all.Children.Add(c);return c;}).ToArray();
   p.Children.Add(Primary(m.Btn("Save time",()=>{var (d,at)=Read(date,clock);if(!int.TryParse(length.Text,out int min))throw new InvalidDataException("Enter the length in minutes.");var on=picks.Where(c=>c.IsChecked==true).Select(c=>(Guid)c.Tag).ToArray();if(picks.Length>0&&on.Length==0)throw new InvalidDataException("Choose at least one team.");var n=new ServiceTime(t.Id,(ServiceTimeKind)kind.SelectedIndex,name.Text.Trim(),d.ToDateTime(at),min,on.Length==picks.Length?null:on);var next=s with{Times=s.Times.Any(x=>x.Id==t.Id)?s.Times.Select(x=>x.Id==t.Id?n:x).ToArray():[..s.Times,n]};TeamPlanner.With(F,next).Validate();w.Close();Commit(TeamPlanner.With(F,next),"Time saved.");})));return true;});
  internal void AddDate()=>Open("Put a service on a date",460,360,(p,w)=>{
   var lists=m.doc.Playlists.Where(x=>!x.Template).ToArray();if(lists.Length==0)throw new InvalidOperationException("Make a service first.");p.Children.Add(Label("Order of service"));var pick=new ComboBox{ItemsSource=lists,ItemTemplate=NamedTemplate("Name"),SelectedItem=lists.FirstOrDefault(x=>x.Id==m.playlist&&F.Services.All(s=>s.Playlist!=x.Id))??lists.FirstOrDefault(x=>F.Services.All(s=>s.Playlist!=x.Id))??lists[0]};p.Children.Add(pick);p.Children.Add(Label("Date"));var date=new DatePicker{SelectedDate=NextSunday()};p.Children.Add(date);p.Children.Add(Note("Each position starts with the number of people its team usually needs."));
   p.Children.Add(Primary(m.Btn("Add",()=>{if(date.SelectedDate is not DateTime d)throw new InvalidDataException("Choose a date.");var s=TeamPlanner.FromPlaylist(F,(Playlist)pick.SelectedItem,DateOnly.FromDateTime(d));service=s.Id;w.Close();Commit(TeamPlanner.With(F,s),"Added. Choose who serves, or fill open spots.");})));return true;});
  void SaveKind(DatedService s)=>Open("Save as a service type",460,400,(p,w)=>{
   p.Children.Add(Note("Keeps the weekday, times and number of people needed, so the next few weeks can be made in one step."));p.Children.Add(Label("Name"));var name=new TextBox{Text=s.Kind!=""?s.Kind:s.Date.DayOfWeek+" service",MaxLength=100};AutomationProperties.SetName(name,"Service type name");p.Children.Add(name);var templates=m.doc.Playlists.Where(x=>x.Template).ToArray();p.Children.Add(Label("Start each one from"));var pick=new ComboBox{ItemsSource=new[]{"An empty order"}.Concat(templates.Select(t=>t.Name)).ToArray(),SelectedIndex=templates.Length>0?1:0};p.Children.Add(pick);
   p.Children.Add(Primary(m.Btn("Save type",()=>{var k=TeamPlanner.KindFrom(s,name.Text,pick.SelectedIndex>0?templates[pick.SelectedIndex-1].Id:null);var old=F.Kinds.FirstOrDefault(x=>x.Name.Equals(k.Name,StringComparison.OrdinalIgnoreCase));if(old!=null)k=k with{Id=old.Id};var next=F with{Kinds=[..F.Kinds.Where(x=>x.Id!=k.Id),k],Services=F.Services.Select(x=>x.Id==s.Id?x with{Kind=k.Name}:x).ToArray()};next.Validate();w.Close();Commit(next,k.Name+" saved. Use Create several to make more.");})));return true;});
  internal void CreateSeveral()=>Open("Create several services",460,380,(p,w)=>{
   if(F.Kinds.Length==0){p.Children.Add(Note("Open a service that looks the way you like and choose Save as a service type. Then you can make the next few weeks here."));p.Children.Add(m.Btn("Close",w.Close));return true;}
   p.Children.Add(Label("Service type"));var kind=new ComboBox{ItemsSource=F.Kinds,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};p.Children.Add(kind);p.Children.Add(Label("How many"));var count=new TextBox{Text="4"};AutomationProperties.SetName(count,"How many");p.Children.Add(count);p.Children.Add(Label("Starting from"));var date=new DatePicker{SelectedDate=DateTime.Today};p.Children.Add(date);var fill=new CheckBox{Content="Fill the teams too",IsChecked=true,Foreground=TextMain,Margin=new Thickness(0,8,0,8)};p.Children.Add(fill);
   p.Children.Add(Primary(m.Btn("Create",()=>{if(!int.TryParse(count.Text,out int n)||date.SelectedDate is not DateTime d)throw new InvalidDataException("Enter how many, and a first date.");var (work,file,made)=TeamPlanner.Upcoming(m.doc,F,((ServiceKind)kind.SelectedItem).Id,DateOnly.FromDateTime(d),n);int people=0;if(fill.IsChecked==true)foreach(var s in made){var r=TeamPlanner.Fill(file,s.Id);file=r.File;people+=r.Filled;}file.Validate();m.Rebase(work);service=made[0].Id;w.Close();Commit(file,$"Created {made.Length} services"+(people>0?$" and filled {people} spots. No one has been told yet.":"."));})));return true;});
  void CopyFrom(DatedService s)=>Open("Copy people from another service",460,320,(p,w)=>{var from=F.Services.Where(x=>x.Id!=s.Id&&x.People.Length>0).OrderByDescending(x=>x.Starts).Take(60).ToArray();if(from.Length==0){p.Children.Add(Note("No other service has anyone scheduled yet."));p.Children.Add(m.Btn("Close",w.Close));return true;}var pick=new ComboBox{ItemsSource=from,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};p.Children.Add(pick);p.Children.Add(Note("People who are away or already busy are left out."));p.Children.Add(Primary(m.Btn("Copy",()=>{var (f,skipped)=TeamPlanner.CopyPeople(F,((DatedService)pick.SelectedItem).Id,s.Id);w.Close();Commit(f,"Copied."+(skipped.Length>0?" Left out "+string.Join("; ",skipped)+".":""));})));return true;});
  void Print(DatedService s)=>Open("Print",460,300,(p,w)=>{var pick=new ComboBox{ItemsSource=new[]{"Everyone"}.Concat(F.Teams.Select(t=>t.Name)).ToArray(),SelectedIndex=0};p.Children.Add(Label("Print for"));p.Children.Add(pick);p.Children.Add(Note("Saves a page you can open in a browser to print or save as PDF. Phone numbers and email addresses are left out."));p.Children.Add(Primary(m.Btn("Save page…",()=>{var f=new SaveFileDialog{Filter="Web page|*.html",FileName=string.Concat(s.Name.Split(Path.GetInvalidFileNameChars()))+".html"};if(f.ShowDialog(w)!=true)return;File.WriteAllText(f.FileName,TeamShare.Print(m.doc,F,s,pick.SelectedIndex>0?F.Teams[pick.SelectedIndex-1].Id:null));w.Close();Launch(f.FileName);})));return true;});
  internal void Invite(DatedService s)=>Open("Invite and remind",660,620,(p,w)=>{
   p.Children.Add(StaffHint("Email opens a draft in your mail app. You decide when to send it."));var list=new StackPanel();p.Children.Add(list);var say=Note("");
   void told(IEnumerable<Guid> who){var set=who.ToHashSet();m.SaveTeam(TeamPlanner.With(F,TeamPlanner.Service(F,s.Id) with{People=TeamPlanner.Service(F,s.Id).People.Select(a=>set.Contains(a.Person)?a with{Told=DateTime.Now}:a).ToArray()}));draw();Reload();}
   (string,string) words(Guid id){if(m.teamServer!=null)Coded(id);return TeamShare.Invite(F,TeamPlanner.Service(F,s.Id),id,m.teamServer?.Link(F.People.Single(x=>x.Id==id).Code));}
   void draw(){list.Children.Clear();var now=TeamPlanner.Service(F,s.Id);foreach(var g in now.People.Where(a=>a.Status!=ReplyStatus.Declined).GroupBy(a=>a.Person).OrderBy(g=>g.All(a=>a.Status==ReplyStatus.Accepted)).ThenBy(g=>g.Max(a=>a.Told)??DateTime.MinValue)){var who=F.People.Single(x=>x.Id==g.Key);var row=new DockPanel{Background=Rail,Margin=new Thickness(0,0,0,3)};var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,4,0,0)};DockPanel.SetDock(tools,Dock.Right);row.Children.Add(tools);
     var mail=m.Mini(g.All(a=>a.Status==ReplyStatus.Accepted)?"Remind":"Email",()=>{var (t,b)=words(who.Id);Launch(TeamShare.Mail([who.Email],t,b));told([who.Id]);},"Email "+who.Name);mail.IsEnabled=who.Email!="";tools.Children.Add(mail);tools.Children.Add(m.Mini("Copy",()=>{var (_,b)=words(who.Id);Clipboard.SetText(b);say.Text="Copied. Paste it into a text message.";told([who.Id]);},"Copy the message for "+who.Name));
     tools.Children.Add(m.Mini("Calendar file",()=>{var f=new SaveFileDialog{Filter="Calendar|*.ics",FileName=string.Concat((who.Name+" "+now.Name).Split(Path.GetInvalidFileNameChars()))+".ics"};if(f.ShowDialog(w)==true)File.WriteAllText(f.FileName,TeamShare.Calendar(F,[now],who.Id,DateTime.UtcNow));},"Calendar file for "+who.Name));
     var text=new StackPanel{Margin=new Thickness(10,5,0,5)};text.Children.Add(Small(who.Name,13,TextMain));var when=g.Max(a=>a.Told);text.Children.Add(Small(string.Join(", ",g.Select(a=>TeamPlanner.Position(F,a.Position).Position.Name))+", "+(g.All(a=>a.Status==ReplyStatus.Accepted)?"said yes":when==null?"not asked yet":"asked "+when.Value.ToString("MMM d"))+(who.Email==""?", no email address":""),12,g.All(a=>a.Status==ReplyStatus.Accepted)?Good:TextMuted));row.Children.Add(text);list.Children.Add(row);}
    if(list.Children.Count==0)list.Children.Add(Note("Nobody is scheduled yet."));}
   draw();var foot=new WrapPanel{Margin=new Thickness(0,8,0,0)};p.Children.Add(foot);foot.Children.Add(m.Mini("One message to everyone…",()=>{var now=TeamPlanner.Service(F,s.Id);var who=now.People.Where(a=>a.Status!=ReplyStatus.Declined).Select(a=>a.Person).Distinct().ToArray();var body=now.Name+"\n\n"+string.Join("\n",now.Times.OrderBy(t=>t.Starts).Select(TeamShare.When))+"\n\n"+((now.Notes??[]).FirstOrDefault(n=>n.Team==Guid.Empty)?.Text??"");Launch(TeamShare.Mail(F.People.Where(x=>who.Contains(x.Id)).Select(x=>x.Email).Where(e=>e!=""),now.Name,body));},"Addresses go in the hidden copy line"));foot.Children.Add(m.Mini("Close",w.Close));p.Children.Add(say);return true;});
  void Coded(Guid id){var p=F.People.Single(x=>x.Id==id);if(p.Code=="")m.SaveTeam(TeamPlanner.With(F,p with{Code=TeamPlanner.NewCode()}));}
  StackPanel Items(DatedService s){
   var p=new StackPanel{Margin=new Thickness(14,4,14,20)};if(m.doc.Playlists.FirstOrDefault(x=>x.Id==s.Playlist) is not Playlist pl){p.Children.Add(Note("This order of service was deleted. The people and songs from it are still on record."));foreach(var x in s.Songs??[])p.Children.Add(Small(x.Title+(x.Key!=""?"   "+x.Key:""),13,TextMain));return p;}
   pl=pl with{Entries=Rundown.ResolveEntries(m.doc,pl)};var lib=m.doc.Library.ToDictionary(x=>x.Id);var people=F.People.Where(x=>x.Active||s.Items.Any(i=>i.Leader==x.Id)).OrderBy(x=>x.Name).ToArray();
   Grid itemGrid()=>Table([0,m.compact?54:66,m.compact?126:166,60]);
   var head=itemGrid();head.Margin=new Thickness(0,12,0,2);
   Put(head,StaffText(T("Order of service"),12,TextMuted,true),0);Put(head,StaffText(T("Key"),12,TextMuted,true),1);Put(head,StaffText(T("Led by"),12,TextMuted,true),2);
   p.Children.Add(head);
   foreach(var l in ServicePlanner.Lines(pl)){
    if(l.Header is PlaylistSection h){p.Children.Add(Heading(h.Name));continue;}var e=l.Entry!;var song=lib[e.PresentationId];var i=s.Items.FirstOrDefault(x=>x.Entry==e.Id)??new(e.Id);var row=itemGrid();
    var words=new StackPanel{Margin=new Thickness(0,6,6,6),VerticalAlignment=VerticalAlignment.Center};words.Children.Add(StaffText(song.Title));int files=F.Songs.FirstOrDefault(x=>x.Song==song.Id)?.Files?.Length??0;var extra=string.Join(", ",new[]{ServicePlanner.Length(e.PlannedSeconds),files>0?files==1?"1 file":files+" files":"",string.Join("; ",(i.Notes??[]).Select(n=>n.Text.Replace('\n',' ')))}.Where(x=>x!=""));if(extra!="")words.Children.Add(StaffText(extra,12,TextMuted));Put(row,words,0);
    var key=new TextBox{Text=TeamShare.Key(song,i),MaxLength=12,Margin=new Thickness(0,4,6,4),ToolTip=T("Only this service changes key. Musicians see transposed chords."),VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(key,"Key for "+song.Title);Put(row,key,1);var was=key.Text;void setKey(){var next=key.Text.Trim();if(next==was)return;if(next!=""&&!ChordNotation.IsChord(next.Split(' ')[0])){key.BorderBrush=Bad;key.ToolTip=T("Enter a key such as G, Bb or F#m.");throw new InvalidDataException("Enter a key such as G, Bb or F#m.");}was=next;Commit(TeamPlanner.With(F,TeamPlanner.WithItem(TeamPlanner.Service(F,s.Id),e.Id,x=>x with{Key=was==(song.Metadata?.Key??"")?"":was})),song.Title+(was==""?" uses its usual key.":" is in "+was+"."));}key.TextChanged+=(_,_)=>{key.ClearValue(Control.BorderBrushProperty);key.ToolTip=T("Only this service changes key. Musicians see transposed chords.");};key.LostKeyboardFocus+=(_,_)=>key.Dispatcher.BeginInvoke(()=>m.Attempt(setKey));key.KeyDown+=(_,k)=>{if(k.Key==Key.Enter){m.Attempt(setKey);k.Handled=true;}};
    var lead=new ComboBox{ItemsSource=new[]{"No leader"}.Concat(people.Select(x=>x.Name)).ToArray(),SelectedIndex=i.Leader is Guid g?Array.FindIndex(people,x=>x.Id==g)+1:0,Margin=new Thickness(0,4,6,4),VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(lead,"Who leads "+song.Title);Put(row,lead,2);lead.SelectionChanged+=(_,_)=>lead.Dispatcher.BeginInvoke(()=>m.Attempt(()=>Commit(TeamPlanner.With(F,TeamPlanner.WithItem(TeamPlanner.Service(F,s.Id),e.Id,x=>x with{Leader=lead.SelectedIndex>0?people[lead.SelectedIndex-1].Id:null})),"Saved.")));
    var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};tools.Children.Add(m.IconButton("\uE70B","Notes for "+song.Title,()=>ItemNotes(s,e.Id,song.Title)));tools.Children.Add(m.IconButton("\uE723","Rehearsal files for "+song.Title,()=>Files(song)));Put(row,tools,3);p.Children.Add(new Border{Child=row,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1)});
   }return p;
  }
  void ItemNotes(DatedService s,Guid entry,string title)=>Open("Notes for "+title,520,560,(p,w)=>{var old=s.Items.FirstOrDefault(i=>i.Entry==entry)?.Notes??[];var boxes=new List<(Guid,TextBox)>();foreach(var (id,name) in new[]{(Guid.Empty,"Everyone")}.Concat(F.Teams.Select(t=>(t.Id,t.Name)))){p.Children.Add(Label(name));var b=new TextBox{Text=old.FirstOrDefault(n=>n.Team==id)?.Text??"",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=44,MaxLength=4000,VerticalContentAlignment=VerticalAlignment.Top};AutomationProperties.SetName(b,"Note for "+name);p.Children.Add(b);boxes.Add((id,b));}p.Children.Add(Primary(m.Btn("Save notes",()=>{w.Close();Commit(TeamPlanner.With(F,TeamPlanner.WithItem(TeamPlanner.Service(F,s.Id),entry,x=>x with{Notes=boxes.Select(b=>new TeamNote(b.Item1,b.Item2.Text.Trim())).ToArray()})),"Notes saved.");})));return true;});
  internal void Files(Presentation song)=>Open("Practice details for "+song.Title,600,620,(p,w)=>{
   var info=F.Songs.FirstOrDefault(x=>x.Song==song.Id)??new(song.Id);var files=(info.Files??[]).ToList();var row=new WrapPanel();p.Children.Add(row);TextBox small(string label,string v,double width){var c=new StackPanel{Width=width,Margin=new Thickness(0,0,10,0)};c.Children.Add(Label(label));var b=new TextBox{Text=v};AutomationProperties.SetName(b,label);c.Children.Add(b);row.Children.Add(c);return b;}var bpm=small("Beats per minute",info.Bpm>0?info.Bpm.ToString():"",120);var meter=small("Time signature",info.Meter,110);p.Children.Add(Label("Notes for musicians"));var note=new TextBox{Text=info.Notes,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=54,MaxLength=4000,VerticalContentAlignment=VerticalAlignment.Top};p.Children.Add(note);
   p.Children.Add(Heading("Recordings, charts and links"));var list=new StackPanel();p.Children.Add(list);void draw(){list.Children.Clear();if(files.Count==0)list.Children.Add(Note("Nothing added yet. Files stay where they are on this computer."));foreach(var f in files.ToArray()){var d=new DockPanel{Background=Rail,Margin=new Thickness(0,0,0,3)};var drop=m.IconButton("\uE711","Remove "+f.Name,()=>{files.Remove(f);draw();},10);DockPanel.SetDock(drop,Dock.Right);d.Children.Add(drop);var open=m.Mini("Open",()=>{if(!f.Web&&!File.Exists(f.Place))throw new IOException("That file has moved or been deleted.");Launch(f.Place);},"Open "+f.Name);DockPanel.SetDock(open,Dock.Right);open.Margin=new Thickness(0,4,4,4);d.Children.Add(open);var t=Small(f.Name+(!f.Web&&!File.Exists(f.Place)?"  (file is missing)":""),13,TextMain);t.Margin=new Thickness(10,0,0,0);t.ToolTip=f.Place;d.Children.Add(t);list.Children.Add(d);}}draw();
   var add=new WrapPanel{Margin=new Thickness(0,6,0,0)};p.Children.Add(add);add.Children.Add(m.Mini("Add files…",()=>{var f=new OpenFileDialog{Multiselect=true,Filter="Recordings and charts|"+string.Join(";",SongFiles.Sound.Concat(SongFiles.Paper).Select(x=>"*"+x))};if(f.ShowDialog(w)!=true)return;foreach(var x in f.FileNames){if(!SongFiles.Local(x))throw new InvalidDataException("Choose a recording or chart stored on this computer.");files.Add(new(Guid.NewGuid(),Path.GetFileNameWithoutExtension(x),x));}draw();}));var link=new TextBox{Width=250,ToolTip="A secure link, such as https://…"};AutomationProperties.SetName(link,"Link address");var hint=Small("Link");hint.Margin=new Thickness(8,0,6,0);add.Children.Add(hint);add.Children.Add(link);link.Margin=new Thickness(0,0,6,0);add.Children.Add(m.Mini("Add link",()=>{var a=link.Text.Trim();if(!a.StartsWith("https://")||!Uri.TryCreate(a,UriKind.Absolute,out var u))throw new InvalidDataException("Enter a link that starts with https://");files.Add(new(Guid.NewGuid(),u.Host,a));link.Clear();draw();}));
   p.Children.Add(Primary(m.Btn("Save details",()=>{int beats=0;if(bpm.Text.Trim()!=""&&!int.TryParse(bpm.Text,out beats))throw new InvalidDataException("Enter beats per minute as a number.");var f=TeamPlanner.With(F,new SongInfo(song.Id,beats,meter.Text.Trim(),note.Text.Trim(),files.ToArray()));f.Validate();w.Close();Commit(f,"Practice details saved for "+song.Title+".");})));return true;});
  // ---- Several weeks
  FrameworkElement Weeks(){
   var d=new DockPanel{Margin=new Thickness(14,10,14,0)};
   var all=Coming().ToArray();int show=m.compact?4:6;
   weekStart=Math.Clamp(weekStart,0,Math.Max(0,all.Length-1));
   var cols=all.Skip(weekStart).Take(show).ToArray();
   var bar=new WrapPanel{Margin=new Thickness(0,0,0,6)};DockPanel.SetDock(bar,Dock.Top);d.Children.Add(bar);
   if(all.Length>show){
    var back=m.Mini("Earlier",()=>{weekStart-=show;Show(1);});back.IsEnabled=weekStart>0;bar.Children.Add(back);
    var next=m.Mini("Later",()=>{weekStart+=show;Show(1);});next.IsEnabled=weekStart+show<all.Length;bar.Children.Add(next);
   }
   // Resolve vacancies once per date, outside the position-by-service loop.
   var vacant=cols.Select(s=>TeamPlanner.Open(F,s).ToDictionary(o=>o.Position.Id,o=>o.Missing)).ToArray();
   if(vacant.Any(x=>x.Count>0))bar.Children.Add(Primary(m.Mini("Fill all open spots shown",()=>{
    var f=F;int n=0;var left=new List<OpenSpot>();
    foreach(var s in cols){var r=TeamPlanner.Fill(f,s.Id);f=r.File;n+=r.Filled;left.AddRange(r.Left);}
    Commit(f,Filled(n,left.DistinctBy(o=>o.Position.Id).ToArray()));
   })));
   bar.Children.Add(m.Mini("Create several…",CreateSeveral,"Make several services"));
   if(cols.Length==0||F.Teams.Length==0){
    var empty=new StackPanel{Margin=new Thickness(0,14,0,0),HorizontalAlignment=HorizontalAlignment.Left};
    empty.Children.Add(StaffHint(F.Teams.Length==0?"Make a team first.":"No upcoming services"));
    empty.Children.Add(Primary(F.Teams.Length==0?m.Mini("Make a team",()=>Pick(3)):m.Mini("Add a date…",AddDate)));
    d.Children.Add(empty);return d;
   }
   Grid columns(){
    var g=new Grid();
    g.ColumnDefinitions.Add(new(){Width=new GridLength(m.compact?126:164)});
    foreach(var _ in cols)g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
    return g;
   }
   var dates=columns();DockPanel.SetDock(dates,Dock.Top);d.Children.Add(dates);
   for(int c=0;c<cols.Length;c++){
    var s=cols[c];var when=s.Date.ToString("ddd, MMM d");
    if(cols.Count(x=>x.Date==s.Date)>1)when+=", "+s.Starts.ToString("h:mm tt");
    var date=StaffRow(m.Mini(when,()=>{service=s.Id;Pick(0);},"Open "+s.Name),StaffText(when,13,TextMain,true));
    date.Padding=new Thickness(9,4,6,4);date.Background=Rail;date.Margin=new Thickness(0,0,3,2);Put(dates,date,c+1);
   }
   var grid=columns();grid.Margin=new Thickness(0,0,0,16);
   int row=0;void add(){grid.RowDefinitions.Add(new(){Height=GridLength.Auto});}
   void put(UIElement e,int c,int span=1){Grid.SetRow(e,row);Grid.SetColumnSpan(e,span);Put(grid,e,c);}
   foreach(var t in F.Teams){
    add();var h=new DockPanel{Margin=new Thickness(0,12,0,6)};
    h.Children.Add(StaffMark(ToneOr(t.Color,"#5F7185")));h.Children.Add(StaffText(t.Name,15,TextMain,true));
    put(h,0,cols.Length+1);row++;
    foreach(var o in t.Positions){
     add();put(StaffText(o.Name),0);
     for(int c=0;c<cols.Length;c++){
      var s=cols[c];var cell=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
      int open=vacant[c].GetValueOrDefault(o.Id);
      foreach(var a in s.People.Where(a=>a.Position==o.Id&&a.Status!=ReplyStatus.Declined)){
       var chip=Chip(s,a);chip.HorizontalAlignment=HorizontalAlignment.Stretch;cell.Children.Add(chip);
      }
      if(open>0||cell.Children.Count==0){
       var plus=StaffAction(m.Mini(open>0?CountText(open,"{0} open"):"",()=>{},$"Choose {o.Name} for {s.Date:MMM d}"));
       plus.HorizontalAlignment=HorizontalAlignment.Stretch;
       plus.HorizontalContentAlignment=HorizontalAlignment.Left;
       plus.Foreground=Bad;
       if(open==0)plus.Content=Icon("\uE710",12,TextMuted);
       plus.Click+=(_,_)=>Choose(plus,s,o.Id);cell.Children.Add(plus);
      }
      put(new Border{BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0),Margin=new Thickness(0,0,3,0),Padding=new Thickness(0,2,0,2),Child=cell},c+1);
     }
     row++;
    }
   }
   var scroll=Scrolled(grid,true);
   scroll.ScrollChanged+=(_,_)=>{
    var gap=Math.Max(0,scroll.ActualWidth-scroll.ViewportWidth);
    if(Math.Abs(gap-dates.Margin.Right)>0.5)dates.Margin=new Thickness(0,0,gap,0);
   };
   d.Children.Add(scroll);return d;
  }
  // ---- People
  FrameworkElement PeoplePage(){
   if(person==null||F.People.All(p=>p.Id!=person))person=F.People.OrderBy(p=>p.Name).FirstOrDefault()?.Id;var g=Split(m.compact?240:290,0);var left=new DockPanel{Background=Panel};var findLabel=Label("Find by name, tag or team");findLabel.Margin=new Thickness(10,8,8,0);DockPanel.SetDock(findLabel,Dock.Top);left.Children.Add(findLabel);var box=new TextBox{Text=find,Margin=new Thickness(8,4,8,4)};AutomationProperties.SetName(box,"Find a person");DockPanel.SetDock(box,Dock.Top);left.Children.Add(box);var host=new ContentControl{Focusable=false};left.Children.Add(host);
   void rows(){bool hit(TeamPerson p)=>find.Trim()==""||p.Name.Contains(find.Trim(),StringComparison.CurrentCultureIgnoreCase)||(p.Tags??[]).Any(t=>t.Contains(find.Trim(),StringComparison.CurrentCultureIgnoreCase))||F.Teams.Any(t=>t.Name.Contains(find.Trim(),StringComparison.CurrentCultureIgnoreCase)&&TeamPlanner.Belongs(F,t,p.Id));host.Content=ListPane("People",F.People.Where(hit).OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).Select(p=>(p.Id,p.Name,string.Join(", ",new[]{!p.Active?T("Inactive"):TeamPlanner.Away(F,p.Id,Today)!=null?T("Away today"):""}.Concat(F.Teams.Where(t=>TeamPlanner.Belongs(F,t,p.Id)).Select(t=>t.Name)).Where(x=>x!="")),(Brush?)null)).ToArray(),person,id=>{person=id;Show(2);},Primary(m.Mini("Add person",()=>{var p=new TeamPerson(Guid.NewGuid(),"New person");person=p.Id;find="";Commit(TeamPlanner.With(F,p),"Added. Enter their name.");})),m.Mini("Import…",ImportPeople,"Bring in a spreadsheet"),m.Mini("Export…",ExportPeople,"Save a spreadsheet"));}
   box.TextChanged+=(_,_)=>{find=box.Text;rows();};rows();Put(g,left,0);if(person is not Guid id){Put(g,new Border{Padding=new Thickness(20),Child=Note("Add people one at a time, or import a spreadsheet with names, email addresses and phone numbers. A Planning Center people export works as it is.")},1);return g;}
   var who=F.People.Single(p=>p.Id==id);void save(TeamPerson n)=>Commit(TeamPlanner.With(F,n),"Saved.");var body=new Grid{Margin=new Thickness(18,8,18,20)};body.ColumnDefinitions.Add(new());body.ColumnDefinitions.Add(new(){Width=new GridLength(24)});body.ColumnDefinitions.Add(new());var a=new StackPanel();var b=new StackPanel();Put(body,a,0);Put(body,b,2);
   Field(a,"Name",who.Name,v=>save(who with{Name=v.Trim()}));Field(a,"Email",who.Email,v=>save(who with{Email=v.Trim()}));Field(a,"Phone",who.Phone,v=>save(who with{Phone=v.Trim()}));Field(a,"Tags",string.Join(", ",who.Tags??[]),v=>save(who with{Tags=v.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()}),T("Separate tags with commas"));Field(a,"Monthly limit",who.MostPerMonth>0?who.MostPerMonth.ToString():"",v=>save(who with{MostPerMonth=v.Trim()==""?0:int.TryParse(v,out int n)?n:throw new InvalidDataException("Enter a number.")}),T("Leave blank for no limit"));Field(a,"Household",who.Household,v=>save(who with{Household=v.Trim()}),"Give family members the same household name");
   if(who.Household!="")Choice(a,"With their household",["No preference","Serve on the same day","Serve on different days"],(int)who.Family,i=>save(who with{Family=(FamilyWish)i}));Field(a,"Private notes",who.Notes,v=>save(who with{Notes=v.Trim()}),lines:true);Tick(a,"Can be scheduled",who.Active,v=>save(who with{Active=v}));
   b.Children.Add(Heading("Teams"));if(F.Teams.Length==0)b.Children.Add(Note("No teams yet."));foreach(var t in F.Teams){b.Children.Add(Small(t.Name+(TeamPlanner.Tagged(t,who)?"  (by tag, any position)":""),12));var pos=new WrapPanel{Margin=new Thickness(0,0,0,6)};b.Children.Add(pos);var mine=t.Members.FirstOrDefault(x=>x.Person==id);foreach(var o in t.Positions)Tick(pos,o.Name,mine?.Positions.Contains(o.Id)==true,on=>{var now=F.Teams.Single(x=>x.Id==t.Id);var was=now.Members.FirstOrDefault(x=>x.Person==id)??new(id,[]);var set=on?was.Positions.Append(o.Id).Distinct().ToArray():was.Positions.Where(x=>x!=o.Id).ToArray();Commit(TeamPlanner.With(F,now with{Members=[..now.Members.Where(x=>x.Person!=id),..(set.Length>0||was.Leader?new[]{was with{Positions=set}}:[])]}),"Saved.");});}
   b.Children.Add(Heading("Days away"));foreach(var x in F.Away.Where(x=>x.Person==id).OrderBy(x=>x.From)){var line=new DockPanel{Background=Rail,Margin=new Thickness(0,0,0,3)};var drop=m.IconButton("\uE711","Remove days away",()=>Commit(F with{Away=F.Away.Where(y=>y.Id!=x.Id).ToArray()},"Removed."),10);DockPanel.SetDock(drop,Dock.Right);line.Children.Add(drop);var t=Small((x.From==x.To?x.From.ToString("MMM d, yyyy"):x.From.ToString("MMM d")+" to "+x.To.ToString("MMM d, yyyy"))+(x.EveryWeeks>0?$", every {(x.EveryWeeks==1?"week":x.EveryWeeks+" weeks")}":"")+(x.Reason!=""?"  "+x.Reason:""),12,TextMain);t.Margin=new Thickness(8,5,0,5);line.Children.Add(t);b.Children.Add(line);}var away=m.Mini("Add days away…",()=>AddAway(id));away.HorizontalAlignment=HorizontalAlignment.Left;b.Children.Add(away);
   b.Children.Add(Heading("Coming up"));var coming=Coming().Where(s=>s.People.Any(x=>x.Person==id)).ToArray();if(coming.Length==0)b.Children.Add(Note("Not scheduled."));foreach(var s in coming.Take(12))foreach(var x in s.People.Where(x=>x.Person==id))b.Children.Add(Small(s.Date.ToString("MMM d")+"  "+TeamPlanner.Position(F,x.Position).Position.Name+", "+Word(x.Status),12,Shade(x.Status)));
   b.Children.Add(Heading("Private link"));b.Children.Add(Note(m.teamServer==null?"Turn on the volunteer page to give "+who.Name.Split(' ')[0]+" a link.":"Opens their own schedule on the church network."));var links=new WrapPanel();b.Children.Add(links);if(m.teamServer!=null)links.Children.Add(m.Mini("Copy link",()=>{Coded(id);Clipboard.SetText(m.teamServer!.Link(F.People.Single(x=>x.Id==id).Code));status.Text="Copied. Send it only to "+who.Name+".";}));if(who.Code!="")links.Children.Add(m.Mini("Cancel old link",()=>Commit(TeamPlanner.With(F,who with{Code=""}),"The old link no longer works.")));
   var drop2=m.Mini("Remove this person",()=>Commit(TeamPlanner.RemovePerson(F,id),who.Name+" and their schedule were removed. Ctrl+Z brings them back."));drop2.Margin=new Thickness(0,18,0,0);drop2.HorizontalAlignment=HorizontalAlignment.Left;b.Children.Add(drop2);Put(g,Scrolled(body,true),1);return g;
  }
  void AddAway(Guid id)=>Open("Days away",440,440,(p,w)=>{p.Children.Add(Label("First day"));var a=new DatePicker{SelectedDate=DateTime.Today};p.Children.Add(a);p.Children.Add(Label("Last day"));var b=new DatePicker{SelectedDate=DateTime.Today};p.Children.Add(b);a.SelectedDateChanged+=(_,_)=>{if(b.SelectedDate<a.SelectedDate)b.SelectedDate=a.SelectedDate;};p.Children.Add(Label("Repeats"));var every=new ComboBox{ItemsSource=new[]{"Does not repeat","Every week","Every 2 weeks","Every 3 weeks","Every 4 weeks"},SelectedIndex=0};p.Children.Add(every);p.Children.Add(Label("Reason, if they want to give one"));var why=new TextBox{MaxLength=300};p.Children.Add(why);p.Children.Add(Primary(m.Btn("Add",()=>{if(a.SelectedDate is not DateTime x||b.SelectedDate is not DateTime y)throw new InvalidDataException("Choose both days.");var f=F with{Away=[..F.Away,new(Guid.NewGuid(),id,DateOnly.FromDateTime(x),DateOnly.FromDateTime(y),why.Text.Trim(),every.SelectedIndex)]};f.Validate();var hits=f.Services.Where(s=>s.Date>=Today&&s.People.Any(q=>q.Person==id&&q.Status!=ReplyStatus.Declined)&&TeamPlanner.Away(f,id,s.Date)!=null).ToArray();w.Close();Commit(f,hits.Length>0?"Saved. They are already scheduled for "+string.Join(", ",hits.Select(s=>s.Name))+".":"Saved.");})));return true;});
  void ImportPeople(){var f=new OpenFileDialog{Filter="Spreadsheet (CSV)|*.csv;*.tsv;*.txt"};if(f.ShowDialog(m)==true)ImportPeople(f.FileName);}
  internal void ImportPeople(string path){if(new FileInfo(path).Length>10_000_000)throw new InvalidDataException("That file is over 10 MB.");var (f,added,updated,skipped)=PeopleImport.Merge(F,File.ReadAllText(path));Commit(f,$"Added {added} and updated {updated}."+(skipped.Length>0?$" {skipped.Length} need a look: "+string.Join("; ",skipped.Take(3))+".":"")+" Ctrl+Z undoes it.");}
  void ExportPeople(){var f=new SaveFileDialog{Filter="Spreadsheet (CSV)|*.csv",FileName="People.csv"};if(f.ShowDialog(m)!=true)return;File.WriteAllText(f.FileName,TeamPlanner.Csv(new[]{new[]{"Name","Email","Phone","Household","Tags","Teams"}}.Concat(F.People.OrderBy(p=>p.Name).Select(p=>new[]{p.Name,p.Email,p.Phone,p.Household,string.Join("|",p.Tags??[]),string.Join("|",F.Teams.Where(t=>TeamPlanner.Belongs(F,t,p.Id)).Select(t=>t.Name))}))),new System.Text.UTF8Encoding(true));status.Text="Saved. That file has contact details in it, so keep it somewhere safe.";}
  // ---- Teams
  internal void UsualTeams(){VolunteerTeam t(string name,string color,params (string,int)[] p)=>new(Guid.NewGuid(),name,color,p.Select(x=>new TeamPosition(Guid.NewGuid(),x.Item1,x.Item2)).ToArray(),[]);var add=new[]{t("Band","#B0628F",("Worship leader",1),("Vocals",2),("Acoustic guitar",1),("Electric guitar",0),("Bass",1),("Drums",1),("Keys",1)),t("Tech","#4F8FBF",("Presentation",1),("Sound",1),("Lights",0),("Camera",0),("Stream",0)),t("Welcome","#4B9E86",("Greeter",2),("Usher",2),("Prayer",1))}.Where(x=>F.Teams.All(y=>!y.Name.Equals(x.Name,StringComparison.OrdinalIgnoreCase))).ToArray();if(add.Length==0)throw new InvalidOperationException("Those teams are already here.");Commit(F with{Teams=[..F.Teams,..add]},"Added "+string.Join(", ",add.Select(x=>x.Name))+". Rename or remove anything you do not need.");}
  FrameworkElement TeamsPage(){
   if(group==null||F.Teams.All(t=>t.Id!=group))group=F.Teams.FirstOrDefault()?.Id;var g=Split(m.compact?225:270,0);Put(g,ListPane("Teams",F.Teams.Select(t=>(t.Id,t.Name,Detail:$"{F.People.Count(p=>TeamPlanner.Belongs(F,t,p.Id))} people, {t.Positions.Length} positions",Mark:(Brush?)ToneOr(t.Color,"#5F7185"))).ToArray(),group,id=>{group=id;Show(3);},Primary(m.Mini("Add team",()=>{var t=new VolunteerTeam(Guid.NewGuid(),"New team",ServicePlanner.Palette[F.Teams.Length%ServicePlanner.Palette.Length],[],[]);group=t.Id;Commit(TeamPlanner.With(F,t),"Added. Name it and add positions.");})),m.Mini("Add usual teams",UsualTeams)),0);
   if(group is not Guid id){Put(g,new Border{Padding=new Thickness(20),Child=Note("A team has positions, such as Drums or Greeter, and people who can fill them.")},1);return g;}
   var team=F.Teams.Single(t=>t.Id==id);void save(VolunteerTeam n)=>Commit(TeamPlanner.With(F,n),"Saved.");var body=new Grid{Margin=new Thickness(18,8,18,20)};body.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});body.ColumnDefinitions.Add(new(){Width=new GridLength(24)});body.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});var a=new StackPanel();var b=new StackPanel();Put(body,a,0);Put(body,b,2);
   Field(a,"Team name",team.Name,v=>save(team with{Name=v.Trim()}));var colors=new WrapPanel{Margin=new Thickness(0,8,0,0)};a.Children.Add(colors);foreach(var c in ServicePlanner.Palette){var s=m.Mini("",()=>save(team with{Color=c}),"Team color "+c);s.Width=28;s.Background=Tone(c);if(c==team.Color){s.BorderBrush=Brushes.White;s.Padding=new Thickness(0);s.Content=Icon("\uE73E",13,Brushes.White);AutomationProperties.SetItemStatus(s,T("Selected"));}colors.Children.Add(s);}
   var positions=new DockPanel{Margin=new Thickness(0,14,0,6)};var needed=Small("Needed",12);needed.Margin=new Thickness(0,0,30,0);DockPanel.SetDock(needed,Dock.Right);positions.Children.Add(needed);positions.Children.Add(StaffText(T("Positions"),14,TextMain,true));a.Children.Add(positions);foreach(var o in team.Positions){var line=new DockPanel{Margin=new Thickness(0,0,0,3)};var drop=m.IconButton("\uE711","Remove "+o.Name,()=>Commit(TeamPlanner.RemovePosition(F,o.Id),o.Name+" removed from every service. Ctrl+Z brings it back."),10);DockPanel.SetDock(drop,Dock.Right);line.Children.Add(drop);var n=new TextBox{Text=o.Needed.ToString(),Width=44,ToolTip="Usually needed"};AutomationProperties.SetName(n,"How many "+o.Name);DockPanel.SetDock(n,Dock.Right);line.Children.Add(n);var name=new TextBox{Text=o.Name,Margin=new Thickness(0,0,6,0)};AutomationProperties.SetName(name,"Position name "+o.Name);line.Children.Add(name);a.Children.Add(line);
    void keep(){if(name.Text.Trim()==o.Name&&n.Text.Trim()==o.Needed.ToString())return;if(!int.TryParse(n.Text,out int want))throw new InvalidDataException("Enter how many are usually needed.");var now=F.Teams.Single(t=>t.Id==id);if(now.Positions.FirstOrDefault(x=>x.Id==o.Id) is TeamPosition cur&&(cur.Name!=name.Text.Trim()||cur.Needed!=want))save(now with{Positions=now.Positions.Select(x=>x.Id==o.Id?x with{Name=name.Text.Trim(),Needed=want}:x).ToArray()});}
    foreach(var q in new[]{name,n}){q.LostKeyboardFocus+=(_,_)=>q.Dispatcher.BeginInvoke(()=>m.Attempt(keep));q.KeyDown+=(_,k)=>{if(k.Key==Key.Enter){m.Attempt(keep);k.Handled=true;}};}}
   var plus=m.Mini("Add position",()=>save(team with{Positions=[..team.Positions,new(Guid.NewGuid(),"New position")]}));plus.HorizontalAlignment=HorizontalAlignment.Left;a.Children.Add(plus);a.Children.Add(Heading("How this team works"));Tick(a,"Split the team between service times",team.Split,v=>save(team with{Split=v}));if(team.Split)a.Children.Add(Note("Enter each member's preferred service names on the right."));Field(a,"Everyone with these tags belongs",string.Join(", ",team.Tags??[]),v=>save(team with{Tags=v.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries) is{Length:>0} x?x:null}),"Leave blank to choose people yourself");
   var gone=m.Mini("Remove this team",()=>Commit(TeamPlanner.RemoveTeam(F,id),team.Name+" removed from every service. Ctrl+Z brings it back."));gone.Margin=new Thickness(0,18,0,0);gone.HorizontalAlignment=HorizontalAlignment.Left;a.Children.Add(gone);
   b.Children.Add(Heading("Members"));foreach(var x in team.Members.Select(x=>(M:x,P:F.People.Single(p=>p.Id==x.Person))).OrderBy(x=>x.P.Name)){var card=new StackPanel{Margin=new Thickness(0,6,0,6)};b.Children.Add(new Border{Child=card,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0)});var top=new DockPanel();card.Children.Add(top);void put(TeamMember n)=>save(team with{Members=team.Members.Select(y=>y.Person==x.M.Person?n:y).ToArray()});var drop=m.IconButton("\uE711","Take "+x.P.Name+" off the team",()=>save(team with{Members=team.Members.Where(y=>y.Person!=x.M.Person).ToArray()}),10);DockPanel.SetDock(drop,Dock.Right);top.Children.Add(drop);var lead=new WrapPanel();DockPanel.SetDock(lead,Dock.Right);top.Children.Add(lead);Tick(lead,"Leader",x.M.Leader,v=>put(x.M with{Leader=v}));var n=StaffText(x.P.Name,13,TextMain,true);n.VerticalAlignment=VerticalAlignment.Center;top.Children.Add(n);var pos=new WrapPanel{Margin=new Thickness(0,0,0,4)};card.Children.Add(pos);foreach(var o in team.Positions)Tick(pos,o.Name,x.M.Positions.Contains(o.Id),v=>put(x.M with{Positions=v?[..x.M.Positions,o.Id]:x.M.Positions.Where(y=>y!=o.Id).ToArray()}));if(team.Split){var t=new StackPanel{Margin=new Thickness(10,0,10,8)};card.Children.Add(t);Field(t,"Prefers these services",string.Join(", ",x.M.Times??[]),v=>put(x.M with{Times=v.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries) is{Length:>0} y?y:null}),"Use the names from the service's times, such as Early service");}}
   if(team.Tags is{Length:>0}){var by=F.People.Where(p=>TeamPlanner.Tagged(team,p)).Select(p=>p.Name).ToArray();b.Children.Add(Note(by.Length==0?"Nobody has those tags yet.":"By tag: "+string.Join(", ",by)));}var free=F.People.Where(p=>team.Members.All(x=>x.Person!=p.Id)).OrderBy(p=>p.Name).ToArray();if(free.Length>0){Button add=null!;add=m.Mini("Add member…",()=>{var menu=new ContextMenu{PlacementTarget=add,MaxHeight=460};foreach(var p in free)menu.Items.Add(Item(p.Name,()=>save(team with{Members=[..team.Members,new(p.Id,team.Positions.Length==1?[team.Positions[0].Id]:[])]})));menu.IsOpen=true;});add.HorizontalAlignment=HorizontalAlignment.Left;b.Children.Add(add);}else if(F.People.Length==0)b.Children.Add(Note("Add people first."));Put(g,Scrolled(body,true),1);return g;
  }
  // ---- Songs and reports
  static Grid Table(double[] widths){var g=new Grid();foreach(var w in widths)g.ColumnDefinitions.Add(new(){Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(Math.Max(0,w))});return g;}
  static Grid StaffColumns(double[] widths,bool header,params string[] cells){
   var g=Table(widths);
   for(int c=0;c<cells.Length;c++){
    if(widths[c]<0)continue;
    var word=StaffText(header?T(cells[c]):cells[c],header?12:13,header?TextMuted:TextMain,header);
    word.Margin=new Thickness(0,4,10,4);Put(g,word,c);
   }
   return g;
  }
  int songSort,songLimit=60;
  string songFind="";
  FrameworkElement SongsPage(){
   var d=new DockPanel{Margin=new Thickness(18,10,18,10)};
   var top=new DockPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(top,Dock.Top);d.Children.Add(top);
   var sort=m.Segments("Sort songs",["By name","Most used","Not used lately"],songSort,i=>{songSort=i;Show(4);});
   DockPanel.SetDock(sort,Dock.Right);top.Children.Add(sort);
   var label=StaffText(T("Find a song"),12,TextMuted);label.Margin=new Thickness(0,0,8,0);top.Children.Add(label);
   var box=new TextBox{Text=songFind,MaxWidth=320,Margin=new Thickness(0,0,14,0),HorizontalAlignment=HorizontalAlignment.Left,MinWidth=220};
   AutomationProperties.SetName(box,T("Find a song"));top.Children.Add(box);
   var lib=m.doc.Library.ToDictionary(p=>p.Id);
   var rows=TeamPlanner.SongHistory(TeamPlanner.Remember(F,m.doc),m.doc,Today);
   rows=songSort==1?rows.OrderByDescending(r=>r.Times).ToArray():songSort==2?rows.OrderBy(r=>r.Last??DateOnly.MinValue).ToArray():rows;
   var repeated=rows.GroupBy(r=>r.Title,StringComparer.CurrentCultureIgnoreCase).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
   bool history=rows.Any(r=>r.Last!=null),scheduled=rows.Any(r=>r.Next!=null),keys=rows.Any(r=>r.LastKey!="");
   double[] widths=[0,history?108:-1,history?138:-1,scheduled?138:-1,keys?104:-1,104];
   var header=StaffColumns(widths,true,"Song","Times used","Last used","Next planned","Last key");
   header.Margin=new Thickness(6,4,6,4);DockPanel.SetDock(header,Dock.Top);d.Children.Add(header);
   var list=new StackPanel();var scroll=Scrolled(list,true);d.Children.Add(scroll);
   scroll.ScrollChanged+=(_,_)=>header.Margin=new Thickness(6,4,6+Math.Max(0,scroll.ActualWidth-scroll.ViewportWidth),4);
   bool matches(SongUseRow r){
    string find=songFind.Trim();
    if(find==""||r.Title.Contains(find,StringComparison.CurrentCultureIgnoreCase))return true;
    return lib[r.Song].Metadata is {} meta&&(meta.Ccli.Contains(find,StringComparison.OrdinalIgnoreCase)||meta.Author.Contains(find,StringComparison.CurrentCultureIgnoreCase)||meta.Artist.Contains(find,StringComparison.CurrentCultureIgnoreCase));
   }
   void draw(){
    list.Children.Clear();int shown=0;
    foreach(var r in rows.Where(matches)){
     if(shown==songLimit){
      var more=m.Mini("Show more",()=>{songLimit+=60;draw();});more.HorizontalAlignment=HorizontalAlignment.Left;more.Margin=new Thickness(6,10,0,6);list.Children.Add(more);break;
     }
     shown++;
     var song=lib[r.Song];
     var line=StaffColumns(widths,false,r.Title,r.Times.ToString(),r.Last?.ToString("MMM d, yyyy")??"",r.Next?.ToString("MMM d, yyyy")??"",r.LastKey);
     if((!history||repeated.Contains(r.Title))&&song.Metadata is {} meta){
      var detail=string.Join(", ",new[]{meta.Author!=""?meta.Author:meta.Artist,meta.Ccli==""?"":"CCLI "+meta.Ccli,meta.Key==""?"":T("Key")+" "+meta.Key}.Where(x=>x!=""));
      if(detail!=""){
       line.Children.RemoveAt(0);
       var title=new StackPanel{Margin=new Thickness(0,4,10,4)};
       title.Children.Add(StaffText(r.Title));title.Children.Add(StaffText(detail,12,TextMuted));Put(line,title,0);
      }
     }
     var practice=StaffText(T("Practice…"),12,Ui.Sky,true);practice.HorizontalAlignment=HorizontalAlignment.Right;Put(line,practice,5);
     var button=StaffRow(m.Mini("Practice…",()=>Files(song),"Practice details for "+r.Title),line);
     AutomationProperties.SetHelpText(button,string.Join(", ",line.Children.OfType<TextBlock>().Select(t=>t.Text).Where(t=>t!="")));
     list.Children.Add(new Border{Child=button,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0)});
    }
    if(shown==0)list.Children.Add(StaffHint(songFind.Trim()==""?"Add a song to the library to track its use.":"No matches"));
   }
   box.TextChanged+=(_,_)=>{songFind=box.Text;songLimit=60;scroll.ScrollToTop();draw();};
   box.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&box.Text!=""){box.Clear();e.Handled=true;}};
   draw();return d;
  }
  FrameworkElement Reports(){
   var d=new Grid{Margin=new Thickness(18,8,18,10)};
   d.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
   d.ColumnDefinitions.Add(new(){Width=new GridLength(28)});
   d.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
   var vacancies=new DockPanel();Put(d,vacancies,0);
   var title=StaffHeading("Open spots in the next eight weeks");DockPanel.SetDock(title,Dock.Top);vacancies.Children.Add(title);
   var open=new StackPanel();vacancies.Children.Add(Scrolled(open));
   var upcoming=Coming().Where(s=>s.Date<=Today.AddDays(56)).ToArray();
   foreach(var s in upcoming){
    var spots=TeamPlanner.Open(F,s);if(spots.Length==0)continue;
    var roles=string.Join(", ",spots.Select(o=>o.Position.Name+(o.Missing>1?" ("+o.Missing+")":"")));
    var line=new StackPanel{Margin=new Thickness(0,5,0,5)};
    var head=new DockPanel();
    var count=StaffText(CountText(spots.Sum(o=>o.Missing),"{0} open"),12,Bad,true);
    count.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(count,Dock.Right);head.Children.Add(count);
    head.Children.Add(StaffText(s.Name,13,TextMain,true));line.Children.Add(head);
    var details=StaffText((s.Name.Contains(s.Date.ToString("MMMM d"),StringComparison.CurrentCultureIgnoreCase)?"":s.Date.ToString("MMM d")+", ")+roles,12,TextMuted);
    details.TextWrapping=TextWrapping.Wrap;details.Margin=new Thickness(0,3,0,0);line.Children.Add(details);
    var button=StaffRow(m.Mini(s.Name,()=>{service=s.Id;Pick(0);},"Open "+s.Name),line);
    AutomationProperties.SetHelpText(button,roles);
    open.Children.Add(new Border{Child=button,BorderThickness=new Thickness(0,1,0,0),BorderBrush=Divider});
   }
   if(open.Children.Count==0)open.Children.Add(StaffHint(upcoming.Length==0?"No upcoming services":"Every spot is filled."));
   var history=new DockPanel();Put(d,history,2);
   var heading=StaffHeading("Who served");DockPanel.SetDock(heading,Dock.Top);history.Children.Add(heading);
   var top=new WrapPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(top,Dock.Top);history.Children.Add(top);
   void day(string name,DateOnly v,Action<DateOnly> set){
    var c=new StackPanel{Margin=new Thickness(0,0,12,0)};var caption=Label(name);caption.Margin=new Thickness(0,0,0,4);c.Children.Add(caption);
    var x=new DatePicker{SelectedDate=v.ToDateTime(TimeOnly.MinValue),Width=130};AutomationProperties.SetName(x,T(name));
    x.SelectedDateChanged+=(_,_)=>{if(x.SelectedDate is DateTime t)x.Dispatcher.BeginInvoke(()=>{set(DateOnly.FromDateTime(t));Show(5);});};
    c.Children.Add(x);top.Children.Add(c);
   }
   day("From",from,v=>from=v);day("To",to,v=>to=v);
   if(from>to){var error=StaffHint("Choose an end date on or after the start date.");error.Foreground=Bad;history.Children.Add(error);return d;}
   var served=TeamPlanner.Served(F,from,to);
   var save=m.Mini("Export CSV…",()=>{
    var f=new SaveFileDialog{Filter="Spreadsheet (CSV)|*.csv",FileName="Serving report.csv"};
    if(f.ShowDialog(m)!=true)return;
    File.WriteAllText(f.FileName,TeamPlanner.Csv(new[]{new[]{"Name","Said yes","No answer","Said no","Last served"}}.Concat(served.Select(r=>new[]{r.Name,r.Accepted.ToString(),r.Waiting.ToString(),r.Declined.ToString(),r.Last?.ToString("yyyy-MM-dd")??""}))),new System.Text.UTF8Encoding(true));
    status.Text="Saved.";
   },"Save as a spreadsheet…");save.VerticalAlignment=VerticalAlignment.Bottom;save.Margin=new Thickness(0);top.Children.Add(save);
   if(!served.Any(r=>r.Accepted+r.Waiting+r.Declined>0)){
    history.Children.Add(StaffHint("No one was scheduled during these dates."));return d;
   }
   double[] widths=[0,78,88,78,118];var names=StaffColumns(widths,true,"Name","Said yes","No answer","Said no","Last served");
   DockPanel.SetDock(names,Dock.Top);history.Children.Add(names);
   var list=new StackPanel();var scroll=Scrolled(list,true);history.Children.Add(scroll);
   scroll.ScrollChanged+=(_,_)=>names.Margin=new Thickness(0,0,Math.Max(0,scroll.ActualWidth-scroll.ViewportWidth),0);
   foreach(var r in served){
    var row=StaffColumns(widths,false,r.Name,r.Accepted.ToString(),r.Waiting.ToString(),r.Declined.ToString(),r.Last?.ToString("MMM d, yyyy")??"");
    row.MinHeight=34;
    list.Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,1,0,0),BorderBrush=Divider});
   }
   return d;
  }
 }
}
