using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Plan mode. It works on its own copy of the workspace with its own undo, and saving is a single
// draft change, so nothing here can reach an output or half-apply.
public partial class MainWindow{
 /// <summary>Opens a full-screen mode above the workspace, leaving the live transport bar visible.</summary>
 (Grid Mode,DockPanel Body,StackPanel Tools,TextBlock Status) OpenMode(string heading,bool underToolbar=false,bool besideLive=false){
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the open editor first.");
  // Whatever covers the slides, the service can still be moved on, cleared or blacked out.
  if(transportBar is{IsVisible:false}){transportBar.Visibility=Visibility.Visible;UpdateLayout();}
  double below=(transportBar?.ActualHeight??0)+(statusBar?.ActualHeight??0);var mode=new Grid{Background=Ui.House,Margin=new Thickness(0,underToolbar?toolbarShell!.TranslatePoint(new Point(0,toolbarShell.ActualHeight),Host).Y:0,besideLive?rightColumn!.ActualWidth+1:0,below)};foreach(var e in modeLocked)if(underToolbar||e is Menu)e.IsEnabled=false;KeyboardNavigation.SetTabNavigation(mode,KeyboardNavigationMode.Cycle);
  var body=new DockPanel();mode.Children.Add(body);var header=new DockPanel{Margin=new Thickness(14,7,8,7)};var bar=Bar(header);DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);
  var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(tools,Dock.Right);header.Children.Add(tools);
  header.Children.Add(new TextBlock{Text=T(heading),FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0),TextTrimming=TextTrimming.CharacterEllipsis});
  var status=new TextBlock{Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
#if !MAC
  status.SetBinding(FrameworkElement.ToolTipProperty,new Binding("Text"){Source=status});
#endif
  header.Children.Add(status);AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
  activeEditorMode=mode;Host.Children.Add(mode);ShowTransport();
  if(besideLive&&livePanel!=null)livePanel.SizeChanged+=ResizeBesideLive;
  return (mode,body,tools,status);
 }
 void ResizeBesideLive(object? sender,SizeChangedEventArgs e){
  if(activeEditorMode is not Grid mode||!e.WidthChanged)return;
  var margin=mode.Margin;
  mode.Margin=new Thickness(margin.Left,margin.Top,rightColumn!.ActualWidth+1,margin.Bottom);
 }
 void CloseMode(){if(activeEditorMode==null)return;if(livePanel!=null)livePanel.SizeChanged-=ResizeBesideLive;Host.Children.Remove(activeEditorMode);activeEditorMode=null;planner=null;libraryManager=null;teamMode=null;modeSave=null;modeSong=null;bibleMode=null;chartMode=null;wall=null;foreach(var e in modeLocked)e.IsEnabled=true;MarkTool("Show");ShowTransport();setList.Focus();}
 void OpenPlanner(){if(planner!=null)return;var p=new PlannerMode(this);planner=p;}
 PlannerMode? planner;

 sealed record PlanRow(PlanLine Line,string Label,string Detail,string Start,string Length,string Number,Brush Color){
  public Guid Id=>Line.Id;public bool IsHeader=>Line.Header!=null;public override string ToString()=>(IsHeader?"Section ":"")+Label;
 }
 internal sealed class PlannerMode{
  readonly MainWindow m;readonly Workspace opened;Workspace work;Guid current;readonly Stack<(Workspace W,Guid P)> undo=new(),redo=new();bool filling;readonly TextBlock status;
  readonly ComboBox services=new(){MinWidth=128,FontWeight=FontWeights.SemiBold};readonly TextBox search=new();readonly ListBox songs=new(){SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0),Background=Panel};
  readonly ListBox plan=new(){SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0),Background=Base};readonly StackPanel inspector=new(){Margin=new Thickness(14,10,14,14)};readonly TextBlock summary=new(){Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  readonly StackPanel empty;Point dragStart;bool dragging;object? pressed;const string PlanDrag="PresenterStudio.PlanLines",SongDrag="PresenterStudio.PlanSongs";
  readonly TextBlock noMatches=StaffHint("No matches");
  readonly Button add,up,down,duplicate,remove,section,placeholder;
  Button? swap;
  internal Playlist Current=>work.Playlists.Single(p=>p.Id==current);internal Workspace Work=>work;internal ListBox PlanList=>plan;internal ListBox SongList=>songs;internal TextBox Search=>search;internal StackPanel Inspector=>inspector;internal string Status=>status.Text;
  bool Smart=>!string.IsNullOrWhiteSpace(Current.SmartQuery);
  internal PlannerMode(MainWindow owner){
   m=owner;work=opened=m.doc;current=m.playlist;var (mode,body,tools,st)=m.OpenMode("Plan service");status=st;
   tools.Children.Add(m.IconButton("\uE7A7","Undo (Ctrl+Z)",Undo));tools.Children.Add(m.IconButton("\uE7A6","Redo (Ctrl+Y)",Redo));
   var cancel=m.Mini("Cancel",m.CloseMode);cancel.Margin=new Thickness(8,0,6,0);tools.Children.Add(cancel);var save=Primary(m.Mini("Save plan",Save,"Save plan (Ctrl+S)"));save.Margin=new Thickness(0);tools.Children.Add(save);
   var grid=new Grid();body.Children.Add(grid);grid.ColumnDefinitions.Add(new(){Width=new GridLength(m.compact?230:290)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(m.compact?280:330)});
   // Library
   var left=new DockPanel{Background=Panel};grid.Children.Add(left);var top=new StackPanel{Margin=new Thickness(10,8,10,6)};DockPanel.SetDock(top,Dock.Top);left.Children.Add(top);var library=StaffText(T("Search library"),13,TextMain,true);library.Margin=new Thickness(0,2,0,6);top.Children.Add(library);top.Children.Add(search);AutomationProperties.SetName(search,"Search library");search.ToolTip="Try a title, a lyric, or ccli:12345";
   var addBar=new Border{BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(10,7,6,3)};add=m.Mini("Add to plan",()=>AddSongs(),"Add the chosen songs (Enter or double-click)");addBar.Child=add;DockPanel.SetDock(addBar,Dock.Bottom);left.Children.Add(addBar);
   songs.ItemTemplate=(DataTemplate)m.FindResource("SongRow");AutomationProperties.SetName(songs,"Library songs");var results=new Grid();results.Children.Add(songs);
   noMatches.Margin=new Thickness(12);noMatches.IsHitTestVisible=false;results.Children.Add(noMatches);left.Children.Add(results);
   songs.SelectionChanged+=(_,_)=>UpdateActions();search.TextChanged+=(_,_)=>FillSongs();search.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){m.Attempt(()=>AddSongs());e.Handled=true;}else if(e.Key==Key.Down){songs.Focus();e.Handled=true;}};songs.MouseDoubleClick+=(_,e)=>{if(ItemsControl.ContainerFromElement(songs,(DependencyObject)e.OriginalSource) is ListBoxItem)m.Attempt(()=>AddSongs());};songs.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){m.Attempt(()=>AddSongs());e.Handled=true;}};
   // Plan
   var center=new DockPanel();Grid.SetColumn(center,1);grid.Children.Add(center);var pick=new DockPanel{Margin=new Thickness(10,8,10,8)};var pickBar=m.Bar(pick,Panel);DockPanel.SetDock(pickBar,Dock.Top);center.Children.Add(pickBar);
   var more=m.MenuButton("\uE712","Service actions",("New service",NewService),("New service from this one",()=>FromThis(false)),("New from Sunday template",()=>AddService(ServicePlanner.Instantiate(work,ServicePlanner.SundayTemplate(),ServicePlanner.UniqueName(work,"Sunday "+NextSunday().ToString("MMMM d"))),"Created from the Sunday template.")),("Save a copy as a template",()=>FromThis(true)),("",null),("Delete this service",DeleteService));services.ItemTemplate=m.ServiceNames();AutomationProperties.SetName(services,"Service");
   summary.Margin=new Thickness(12,0,0,0);summary.MaxWidth=220;
   DockPanel.SetDock(summary,Dock.Right);pick.Children.Add(summary);
   DockPanel.SetDock(more,Dock.Right);pick.Children.Add(more);pick.Children.Add(services);
   services.SelectionChanged+=(_,_)=>{
    if(filling||services.SelectedItem is not Playlist p)return;
    if(!FlushEdits()){filling=true;try{services.SelectedItem=Current;}finally{filling=false;}return;}
    current=p.Id;Refresh([]);
   };
   var foot=new WrapPanel{Margin=new Thickness(10,7,6,3)};var footBar=new Border{Child=foot,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0),Background=Panel};DockPanel.SetDock(footBar,Dock.Bottom);center.Children.Add(footBar);
   section=m.Mini("Add section",()=>AddSection(),"Add a section header above the selection");
   placeholder=m.Mini("Add placeholder",AddPlaceholder,"Add a place to fill later");
   up=m.IconButton("\uE70E","Move up",()=>Nudge(-1));up.ToolTip=T("Move up")+" (Alt+Up)";
   down=m.IconButton("\uE70D","Move down",()=>Nudge(1));down.ToolTip=T("Move down")+" (Alt+Down)";
   duplicate=m.Mini("Duplicate",Duplicate,"Duplicate (Ctrl+D)");remove=m.Mini("Remove",Remove,"Remove (Delete)");
   up.Margin=new Thickness(6,0,0,4);down.Margin=new Thickness(0,0,6,4);
   foreach(var button in new[]{section,placeholder,up,down,duplicate,remove})foot.Children.Add(button);
   var host=new Grid();center.Children.Add(host);host.Children.Add(plan);AutomationProperties.SetName(plan,"Service plan");plan.ItemTemplate=(DataTemplate)m.FindResource("PlanRow");plan.ItemContainerStyle=(Style)m.FindResource("PlanItem");plan.AllowDrop=true;
   empty=new StackPanel{MaxWidth=340,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};empty.Children.Add(new TextBlock{Text=T("Start this service"),FontSize=18,Foreground=TextMain,Margin=new Thickness(0,0,0,4)});empty.Children.Add(StaffHint("Drag songs here or start with Sunday sections."));empty.Children.Add(m.Mini("Add Sunday sections",()=>Change(p=>ServicePlanner.SundaySections.Select((name,i)=>(name,i)).Aggregate(p,(x,s)=>ServicePlanner.AddSection(x,s.name,int.MaxValue,ServicePlanner.Palette[s.i])))));host.Children.Add(empty);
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
   // Inspector
   var side=new Border{Background=Panel,BorderBrush=Divider,BorderThickness=new Thickness(1,0,0,0),Child=new ScrollViewer{Content=inspector,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false}};Grid.SetColumn(side,2);grid.Children.Add(side);
   mode.PreviewKeyDown+=(_,e)=>{
    if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){m.Attempt(Save);e.Handled=true;}
    else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){search.Focus();search.SelectAll();e.Handled=true;}
    else if(Keyboard.FocusedElement is not TextBox&&Keyboard.Modifiers==ModifierKeys.Control&&e.Key is Key.Z or Key.Y){if(e.Key==Key.Z)Undo();else Redo();e.Handled=true;}
   };
   FillSongs();Refresh([]);status.Text=T("Plan edits stay off live output.");plan.Focus();
  }
  bool Moved(Point p)=>Math.Abs(p.X-dragStart.X)>=SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-dragStart.Y)>=SystemParameters.MinimumVerticalDragDistance;
  internal Guid[] Ids()=>plan.SelectedItems.OfType<PlanRow>().Select(r=>r.Id).ToArray();
  void SetSelection(Guid[] ids){
   filling=true;
   try{plan.SelectedItems.Clear();foreach(var r in plan.Items.OfType<PlanRow>().Where(r=>ids.Contains(r.Id)))plan.SelectedItems.Add(r);}
   finally{filling=false;}
  }
  internal void Select(params Guid[] ids){if(!FlushEdits())return;SetSelection(ids);Inspect();}
  void PlanKeys(object _,KeyEventArgs e){
   var key=e.Key==Key.System?e.SystemKey:e.Key;var mods=Keyboard.Modifiers;Action? run=mods==ModifierKeys.Alt&&key==Key.Up?()=>Nudge(-1):mods==ModifierKeys.Alt&&key==Key.Down?()=>Nudge(1):mods==ModifierKeys.None&&key==Key.Delete?Remove:mods==ModifierKeys.Control&&key==Key.D?Duplicate:null;
   if(run!=null){m.Attempt(run);e.Handled=true;}
  }
  void Commit(Workspace next,Guid[]? select=null){
   if(ReferenceEquals(next,work))return;next.Validate();undo.Push((work,current));redo.Clear();work=next;Refresh(select??Ids());status.Text=T("Unsaved changes");
  }
  internal void Change(Func<Playlist,Playlist> edit,Guid[]? select=null){if(!FlushEdits())return;var p=Current;var next=edit(p);if(!ReferenceEquals(next,p))Commit(ServicePlanner.WithPlaylist(work,next),select);}
  internal void Undo(){if(!FlushEdits())return;if(undo.TryPop(out var x)){redo.Push((work,current));(work,current)=x;Refresh(Ids());status.Text="Undone.";}}
  internal void Redo(){if(!FlushEdits())return;if(redo.TryPop(out var x)){undo.Push((work,current));(work,current)=x;Refresh(Ids());status.Text="Redone.";}}
  internal void Nudge(int d){var ids=Ids();if(ids.Length>0)Change(p=>ServicePlanner.Nudge(p,ids,d),ids);}
  internal void Duplicate(){if(!FlushEdits())return;var ids=Ids();if(ids.Length==0)return;var (p,made)=ServicePlanner.Duplicate(Current,ids);Commit(ServicePlanner.WithPlaylist(work,p),made);}
  internal void Remove(){if(!FlushEdits())return;
   var ids=Ids();if(ids.Length==0)return;int at=plan.SelectedIndex;Change(p=>ServicePlanner.Remove(p,ids),[]);if(plan.Items.Count>0)plan.SelectedIndex=Math.Min(at,plan.Items.Count-1);status.Text="Removed. Ctrl+Z brings it back.";
  }
  int After()=>plan.SelectedItems.Count==0?plan.Items.Count:plan.SelectedItems.OfType<PlanRow>().Max(r=>plan.Items.IndexOf(r))+1;
  internal void AddSongs(int line=-1){if(!FlushEdits())return;
   var chosen=songs.SelectedItems.OfType<SongRow>().Select(r=>r.Song).OrderBy(s=>Array.FindIndex(work.Library,x=>x.Id==s.Id)).ToArray();
   // Two songs with one title and nothing chosen: adding the first would be a guess.
   if(chosen.Length==0){var rows=songs.Items.OfType<SongRow>().ToArray();if(rows.Length==1)chosen=[rows[0].Song];else throw new InvalidOperationException(rows.Length==0?"No song matches that search.":$"{rows.Length} songs match. Choose the one you want in the list.");}
   var before=Current.Entries.Select(e=>e.Id).ToHashSet();var next=ServicePlanner.Insert(Current,chosen,line<0?After():line);Commit(ServicePlanner.WithPlaylist(work,next),next.Entries.Where(e=>!before.Contains(e.Id)).Select(e=>e.Id).ToArray());status.Text=chosen.Length==1?$"Added {chosen[0].Title}.":$"Added {chosen.Length} songs.";
  }
  internal void AddSection(string name="New section"){if(!FlushEdits())return;int at=plan.SelectedIndex<0?plan.Items.Count:plan.SelectedIndex;var before=(Current.Sections??[]).Select(s=>s.Id).ToHashSet();var next=ServicePlanner.AddSection(Current,name,at);Commit(ServicePlanner.WithPlaylist(work,next),next.Sections!.Where(s=>!before.Contains(s.Id)).Select(s=>s.Id).ToArray());inspector.Children.OfType<TextBox>().FirstOrDefault()?.Focus();inspector.Children.OfType<TextBox>().FirstOrDefault()?.SelectAll();}
  internal void AddPlaceholder(){if(!FlushEdits())return;int at=After();var before=(Current.Placeholders??[]).Select(s=>s.Id).ToHashSet();var next=ServicePlanner.AddPlaceholder(Current,"To be chosen",at);Commit(ServicePlanner.WithPlaylist(work,next),next.Placeholders!.Where(s=>!before.Contains(s.Id)).Select(s=>s.Id).ToArray());}
  void AddService(Playlist p,string message){if(!FlushEdits())return;undo.Push((work,current));redo.Clear();work=ServicePlanner.WithPlaylist(work,p);current=p.Id;Refresh([]);status.Text=message;}
  void NewService()=>AddService(new Playlist(Guid.NewGuid(),ServicePlanner.UniqueName(work,"New service"),[]),"New service added.");
  internal void FromThis(bool template){if(!FlushEdits())return;AddService(ServicePlanner.Instantiate(work,Current,ServicePlanner.UniqueName(work,template?Current.Name+" template":Current.Template?"Sunday "+NextSunday().ToString("MMMM d"):Current.Name+" copy"),template),template?"Saved as a template. Changing it will not change this service.":"A new, independent service with the same songs and orders.");}
  void DeleteService(){if(!FlushEdits())return;var next=ServicePlanner.RemovePlaylist(work,current);var name=Current.Name;undo.Push((work,current));redo.Clear();work=next;current=work.Playlists[0].Id;Refresh([]);status.Text=$"Deleted {name}. Ctrl+Z brings it back.";}
  internal void Save(){
   if(!FlushEdits())return;if(ReferenceEquals(work,opened)&&current==m.playlist){m.CloseMode();return;}
   if(!ReferenceEquals(m.doc,opened))throw new InvalidOperationException("The workspace changed while this plan was open. Cancel, then open Plan again.");
   var prior=m.playlist;m.playlist=current;try{if(ReferenceEquals(work,opened))m.Refresh();else m.Rebase(work);}catch{m.playlist=prior;throw;}m.CloseMode();m.ShowPlaylistDetail();m.state.Text="Plan saved to the draft. Live output did not change.";
  }
  // Keep all edits in this inspector until every field is valid. A second edit must never
  // hide the first error, or carry a value to a different service on a selection change.
  readonly List<(TextBox Box,Func<Playlist,Playlist> Apply,Action Accept)> fields=[];
  Guid[] inspected=[];
  bool flushing;
  TextBox? invalid;
  bool FlushEdits(bool focus=true){
   if(flushing||fields.Count==0)return true;
   flushing=true;
   try{
    var candidate=work;var next=Current;
    foreach(var field in fields){
     try{
      var edited=field.Apply(next);
      if(ReferenceEquals(edited,next))continue;
      candidate=ServicePlanner.WithPlaylist(work,edited);candidate.Validate();next=edited;
     }catch(Exception e) when(e is System.IO.InvalidDataException or InvalidOperationException or ArgumentException or FormatException or OverflowException){
      invalid=field.Box;invalid.ToolTip=e.Message;invalid.BorderBrush=Bad;
      status.Foreground=Bad;status.Text=e.Message;
      if(focus){invalid.BringIntoView();invalid.Focus();}
      return false;
     }
    }
    if(ReferenceEquals(candidate,work))return true;
    foreach(var field in fields)field.Accept();
    undo.Push((work,current));redo.Clear();work=candidate;
    // Do not replace a sibling textbox just as Tab transfers focus to it.
    Refresh(Ids(),keepInspector:true);status.Text=T("Unsaved changes");return true;
   }finally{flushing=false;}
  }
  void UpdateActions(){
   add.IsEnabled=!Smart&&songs.Items.Count>0;
   section.IsEnabled=placeholder.IsEnabled=!Smart;
   up.IsEnabled=down.IsEnabled=duplicate.IsEnabled=remove.IsEnabled=!Smart&&plan.SelectedItems.Count>0;
   if(swap!=null){
    swap.IsEnabled=songs.SelectedItems.Count==1;
    swap.ToolTip=swap.IsEnabled&&songs.SelectedItem is SongRow choice?choice.Song.Title:T("Choose one presentation in the library list first.");
   }
  }
  void FillSongs(){var terms=LibrarySearch.Parse(search.Text);songs.ItemsSource=LibrarySearch.Find(work,search.Text).Select(p=>new SongRow(p,terms.Length==0?"":LibrarySearch.Snippet(p,terms))).ToArray();noMatches.Visibility=songs.Items.Count==0?Visibility.Visible:Visibility.Collapsed;UpdateActions();}
  void Refresh(Guid[] select,bool keepInspector=false){
   filling=true;services.ItemsSource=work.Playlists;services.SelectedItem=Current;var pl=Current with{Entries=Rundown.ResolveEntries(work,Current)};var songsById=work.Library.ToDictionary(p=>p.Id);var times=ServicePlanner.Schedule(pl).ToDictionary(t=>t.Entry);int n=0;Brush color=Brushes.Transparent;
   var totals=pl.Entries.Where(e=>e.Section!=null).GroupBy(e=>e.Section!.Value).ToDictionary(g=>g.Key,g=>g.Sum(e=>e.PlannedSeconds));
   plan.ItemsSource=ServicePlanner.Lines(pl).Select(l=>{
    if(l.Header is PlaylistSection h){color=ToneOr(h.Color,"#5F7185");return new PlanRow(l,h.Name,"","",ServicePlanner.Length(totals.GetValueOrDefault(h.Id)),"",color);}
    if(l.Slot is PlaylistPlaceholder slot)return new PlanRow(l,slot.Name,T("Placeholder"),"","","",color);
    var e=l.Entry!;var s=songsById[e.PresentationId];var by=s.Groups.ToDictionary(g=>g.Id,g=>g.Name);var order=string.Join(", ",ServicePlanner.Sequence(s,e).Select(g=>by[g]));var t=times[e.Id];
    if(order==s.Title)order="";return new PlanRow(l,s.Title,e.Note==""?order:order==""?e.Note:e.Note+", "+order,t.At?.ToString("h:mm")??(t.OffsetSeconds>0?"+"+ServicePlanner.Length(t.OffsetSeconds):""),ServicePlanner.Length(e.PlannedSeconds),(++n).ToString(),color);
   }).ToArray();
   foreach(var r in plan.Items.OfType<PlanRow>().Where(r=>select.Contains(r.Id)))plan.SelectedItems.Add(r);if(plan.SelectedItem!=null)plan.ScrollIntoView(plan.SelectedItem);empty.Visibility=plan.Items.Count==0?Visibility.Visible:Visibility.Collapsed;filling=false;
   int total=pl.Entries.Sum(e=>e.PlannedSeconds);
   var end=TimeOnly.TryParseExact(pl.StartsAt,"HH:mm",out var start)&&total>0?", "+T("ends {0}").Replace("{0}",start.Add(TimeSpan.FromSeconds(total)).ToString("h:mm tt")):"";
   summary.Text=T(pl.Entries.Length==1?"1 item":"{0} items").Replace("{0}",pl.Entries.Length.ToString())+(total>0?", "+ServicePlanner.Length(total):"")+end;
   summary.ToolTip=summary.Text;if(!keepInspector)Inspect();else UpdateActions();
  }
  TextBox Field(string label,string value,Func<Playlist,string,Playlist> edit,string? tip=null){
   inspector.Children.Add(Label(label));var box=new TextBox{Text=value,ToolTip=tip};AutomationProperties.SetName(box,label);inspector.Children.Add(box);
   fields.Add((box,p=>box.Text==value?p:edit(p,box.Text),()=>value=box.Text));
   box.TextChanged+=(_,_)=>{
    if(invalid!=box)return;
    invalid=null;box.ToolTip=tip;box.ClearValue(Control.BorderBrushProperty);
    status.Foreground=TextMuted;status.Text=T(ReferenceEquals(work,opened)?"Plan edits stay off live output.":"Unsaved changes");
   };
   box.LostKeyboardFocus+=(_,_)=>FlushEdits(false);
   box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){FlushEdits();e.Handled=true;}};
   return box;
  }
  void Inspect(){
   fields.Clear();inspected=Ids();swap=null;UpdateActions();inspector.Children.Clear();var rows=plan.SelectedItems.OfType<PlanRow>().ToArray();
   if(Smart){inspector.Children.Add(Heading("Smart playlist"));inspector.Children.Add(Note("Its songs come from the search \""+Current.SmartQuery+"\". Freeze it to choose the order yourself."));inspector.Children.Add(m.Mini("Freeze and edit",()=>Commit(ServicePlanner.WithPlaylist(work,Current with{Entries=Rundown.ResolveEntries(work,Current),SmartQuery=null}))));return;}
   if(rows.Length==0){
    inspector.Children.Add(Heading(Current.Template?"Template":"Service"));Field("Name",Current.Name,(p,v)=>p with{Name=v.Trim()});
    Field("Start time",Current.StartsAt==""?"":TimeOnly.ParseExact(Current.StartsAt,"HH:mm").ToString("h:mm tt"),(p,v)=>{var text=v.Trim();if(text!=""&&!TimeOnly.TryParse(text,out _))throw new System.IO.InvalidDataException("Enter a time such as 10:00 AM.");return p with{StartsAt=text==""?"":TimeOnly.Parse(text).ToString("HH:mm")};},"Used to work out when each item begins. It never starts anything.");
    var t=new CheckBox{Content=T("Use as a template"),IsChecked=Current.Template,Margin=new Thickness(0,12,0,4)};t.Click+=(_,_)=>m.Attempt(()=>{if(!FlushEdits()){t.IsChecked=Current.Template;return;}Change(p=>p with{Template=t.IsChecked==true});});inspector.Children.Add(t);
    if(Current.Template)inspector.Children.Add(Primary(m.Mini("New service from template",()=>FromThis(false))));else m.ServingSummary(inspector,Current.Id);return;
   }
   if(rows.Length>1){
    var ids=rows.Where(r=>r.Line.Entry!=null).Select(r=>r.Id).ToArray();inspector.Children.Add(Heading($"{rows.Length} items selected"));
    if(ids.Length>0){Field("Set length for each","",(p,v)=>{int s=ServicePlanner.ParseLength(v);return ServicePlanner.EditEntries(p,ids,e=>e with{PlannedSeconds=s});},"Minutes, or minutes:seconds");}return;
   }
   if(rows[0].Line.Header is PlaylistSection h){
    inspector.Children.Add(Heading("Section"));Field("Name",h.Name,(p,v)=>ServicePlanner.EditSection(p,h.Id,s=>s with{Name=v.Trim()}));inspector.Children.Add(Label("Color"));var swatches=new WrapPanel();inspector.Children.Add(swatches);
    foreach(var c in ServicePlanner.Palette){var b=m.Mini("",()=>Change(p=>ServicePlanner.EditSection(p,h.Id,s=>s with{Color=c})),"Section color "+c);b.Width=30;b.Background=Tone(c);if(c.Equals(h.Color,StringComparison.OrdinalIgnoreCase)){b.BorderBrush=Brushes.White;b.Content=Icon("\uE73E",13,Brushes.White);b.Padding=new Thickness(0);AutomationProperties.SetItemStatus(b,T("Selected"));}swatches.Children.Add(b);}
    inspector.Children.Add(Note("Moving a section moves its items. Removing the section keeps them."));return;
   }
   if(rows[0].Line.Slot is PlaylistPlaceholder gap){
    inspector.Children.Add(Heading("Placeholder"));Field("Name",gap.Name,(p,v)=>ServicePlanner.RenamePlaceholder(p,gap.Id,v));inspector.Children.Add(Note("Choose a presentation in the library to fill this slot."));
    swap=m.Mini("Fill with chosen presentation",()=>{if(songs.SelectedItems.Count!=1||songs.SelectedItem is not SongRow r)throw new InvalidOperationException("Choose one presentation in the library list first.");Change(p=>ServicePlanner.FillPlaceholder(p,gap.Id,r.Song),[]);});inspector.Children.Add(swap);UpdateActions();return;
   }
   var entry=rows[0].Line.Entry!;var song=work.Library.Single(p=>p.Id==entry.PresentationId);inspector.Children.Add(new TextBlock{Text=song.Title,FontSize=15,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,2)});var identity=LibrarySearch.Identity(song).Replace("  ·  ",", ");
   if(identity!="")inspector.Children.Add(StaffText(identity,12,TextMuted));
   swap=m.Mini("Swap for chosen song",()=>{
    if(songs.SelectedItems.Count!=1||songs.SelectedItem is not SongRow r)throw new InvalidOperationException("Choose one song in the library list first.");
    Change(p=>ServicePlanner.Swap(p,entry.Id,r.Song),[entry.Id]);
   });
   swap.Margin=new Thickness(0,8,0,0);swap.HorizontalAlignment=HorizontalAlignment.Left;
   AutomationProperties.SetHelpText(swap,T("Keeps the position, length and note."));
   inspector.Children.Add(swap);UpdateActions();
   Field("Length",ServicePlanner.Length(entry.PlannedSeconds),(p,v)=>{int s=ServicePlanner.ParseLength(v);return ServicePlanner.EditEntries(p,[entry.Id],e=>e with{PlannedSeconds=s});},"Minutes, or minutes:seconds");Field("Note for this service",entry.Note,(p,v)=>ServicePlanner.EditEntries(p,[entry.Id],e=>e with{Note=v.Trim()}));
   if(song.Groups.Length>0){
    inspector.Children.Add(Heading("Song order"));var saved=new[]{new Arrangement(Guid.Empty,"As written",[])}.Concat(song.Arrangements).ToArray();var pick=new ComboBox{ItemsSource=saved,ItemTemplate=NamedTemplate("Name"),SelectedItem=saved.FirstOrDefault(a=>a.Id==entry.ArrangementId)??saved[0]};AutomationProperties.SetName(pick,"Saved song order");inspector.Children.Add(pick);
    pick.SelectionChanged+=(_,_)=>{
     if(filling||pick.SelectedItem is not Arrangement a)return;
     if(!FlushEdits()){
      filling=true;try{pick.SelectedItem=saved.FirstOrDefault(s=>s.Id==entry.ArrangementId)??saved[0];}finally{filling=false;}
      return;
     }
     m.Attempt(()=>Change(p=>ServicePlanner.EditEntries(p,[entry.Id],e=>e with{ArrangementId=a.Id==Guid.Empty?null:a.Id})));
    };
    var order=ServicePlanner.Sequence(song,entry);var groups=song.Groups.ToDictionary(g=>g.Id);void set(IEnumerable<Guid> next){if(FlushEdits())Commit(ServicePlanner.SetSequence(work,current,entry.Id,next.ToArray()),[entry.Id]);}
    var chips=new StackPanel{Margin=new Thickness(0,8,0,4)};inspector.Children.Add(chips);
    for(int i=0;i<order.Length;i++){
     int at=i;var g=groups[order[i]];var row=new DockPanel{Margin=new Thickness(0,1,0,1)};row.Children.Add(StaffMark(ToneOr(g.Color,"#4A4A50")));var tools=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(tools,Dock.Right);row.Children.Add(tools);
     tools.Children.Add(m.IconButton("\uE8EE",$"Repeat {g.Name}",()=>set([..order[..(at+1)],order[at],..order[(at+1)..]]),11));var up=m.IconButton("\uE70E",$"Move {g.Name} up",()=>{var x=order.ToArray();(x[at-1],x[at])=(x[at],x[at-1]);set(x);},10);up.IsEnabled=at>0;tools.Children.Add(up);var down=m.IconButton("\uE70D",$"Move {g.Name} down",()=>{var x=order.ToArray();(x[at+1],x[at])=(x[at],x[at+1]);set(x);},10);down.IsEnabled=at<order.Length-1;tools.Children.Add(down);var drop=m.IconButton("\uE711",$"Remove {g.Name}",()=>set(order.Where((_,x)=>x!=at)),10);drop.IsEnabled=order.Length>1;tools.Children.Add(drop);
     row.Children.Add(StaffText(g.Name));chips.Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Divider});
    }
    var addGroup=new WrapPanel{Margin=new Thickness(0,4,0,0)};foreach(var g in song.Groups)addGroup.Children.Add(m.Mini(g.Name,()=>set([..order,g.Id]),"Add "+g.Name+" to the end"));inspector.Children.Add(Label("Add part"));inspector.Children.Add(addGroup);inspector.Children.Add(Note("Order changes apply to this service only."));
   }

  }
 }
 DataTemplate ServiceNames(){var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new Binding{Converter=new ServiceName()});label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);return new DataTemplate{VisualTree=label};}
 sealed class ServiceName:IValueConverter{public object Convert(object v,Type t,object p,System.Globalization.CultureInfo c)=>v is Playlist x?x.Name+(x.Template?"  (template)":""):"";public object ConvertBack(object v,Type t,object p,System.Globalization.CultureInfo c)=>throw new NotSupportedException();}
}
