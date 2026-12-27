using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 RundownBoard? rundownBoard;
 Window? rundownWindow=>rundownBoard?.Window;
 ListBox? rundownList=>rundownBoard?.List;

 void ShowRundownOverview(){
  if(rundownBoard!=null){rundownBoard.Window.Activate();return;}
  var board=new RundownBoard(this);
  rundownBoard=board;
  board.Window.Closed+=(_,_)=>rundownBoard=null;
  board.Window.Show();
 }

 // Planning notes and timing belong to the operator. Keep them off Occurrence, Surface and the live snapshot.
 sealed record RundownItem(Entry Entry,string Section,string Start,string Length,Plane Destination);

 sealed class RundownRow(int index,Occurrence cue,RundownItem item,string part,string lyrics):INotifyPropertyChanged{
  public int Index=>index;
  public Occurrence Occurrence=>cue;
  public RundownItem Item=>item;
  public string Lyrics=>lyrics;
  public bool HasNotes=>!string.IsNullOrWhiteSpace(item.Entry.Note)||!string.IsNullOrWhiteSpace(cue.Cue.Notes);
  // Lead with the occurrence so a long title cannot hide which chorus is selected.
  public string Part=>part;
  public string Title=>$"{index+1}    {part}"+(part==cue.Title?"":"    "+cue.Title);
  public string Timing=>Join(item.Section,item.Start,item.Length);
  public string Detail=>Join(item.Destination==Plane.Announcement?T("Announcement cue"):"",Timing,cue.Cue.Name==cue.Section||cue.Cue.Name==cue.Title?"":cue.Cue.Name);
  // Use the same thumbnail, selection and live treatments as the Show service list.
  public string Label=>(cue.Cue.Disabled?T("Off")+"   ":Revised?T("Revised draft")+"   ":"")+Title;
  public string Number=>cue.Cue.Disabled?"":cue.Cue.Follow is { } f?$"{f.Seconds:0.#} s":HasNotes?T("Notes"):"";
  public Scene Picture=>cue.Cue.Visual;
  public Brush Color=>ToneOr(cue.Color,"#5F7185");
  public bool IsHeader=>false;
  public bool IsSlot=>false;
  public double Share=>0;
  public Occurrence? Held{get;private set;}
  public bool Revised=>Held is { } live&&(!ReferenceEquals(live.Cue,cue.Cue)||live.Key!=cue.Key||live.Capo!=cue.Capo||live.Section!=cue.Section||live.Title!=cue.Title);
  public bool Live=>Held!=null&&!Revised;
  public event PropertyChangedEventHandler? PropertyChanged;
  public override string ToString()=>Join(Label,Detail,Number);
  public static string Join(params string?[] parts)=>string.Join("    ",parts.Where(s=>!string.IsNullOrWhiteSpace(s)));
  public void Mark(Occurrence? held){
   if(ReferenceEquals(Held,held))return;
   Held=held;
   PropertyChanged?.Invoke(this,new(nameof(Live)));
   PropertyChanged?.Invoke(this,new(nameof(Label)));
  }
  public bool Matches(string text){
   bool has(string? s)=>s?.Contains(text,StringComparison.OrdinalIgnoreCase)==true;
   return text.Length==0||has(Title)||has(Detail)||has(Lyrics)||has(item.Entry.Note)||has(cue.Cue.Notes)||has(cue.Key);
  }
 }

 sealed class RundownBoard{
  readonly MainWindow owner;
  readonly DispatcherTimer poll=new(){Interval=TimeSpan.FromMilliseconds(200)};
  readonly TextBlock title=Ui.Words("",18,TextMain,true),count=Ui.Words("",12,TextMuted);
  readonly TextBlock program=Ui.Words("",13,Accent,true),status=Ui.Words("",12,Ui.Sky,true);
  readonly TextBlock heading=Ui.Words("",16,TextMain,true),facts=Ui.Words("",12,TextMuted);
  readonly StackPanel detail=new();
  readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
  readonly Surface preview=new();
  internal readonly Window Window;
  internal readonly ListBox List=new(){BorderThickness=new Thickness(0),Background=Base};
  internal readonly TextBox Search=new(){MinHeight=31,MaxLength=400};
  internal readonly CheckBox NotesOnly=new(){Content=T("Notes only"),VerticalAlignment=VerticalAlignment.Center};
  internal readonly CheckBox Locked=new(){Content=T("Lock takes here"),VerticalAlignment=VerticalAlignment.Center};
  internal readonly Button Take,Jump,Previous,Next;
  readonly Button clear;
  Workspace? document;
  Guid service;
  Snapshot? snapshot;
  Occurrence[] order=[];
  RundownRow[] rows=[];
  readonly Dictionary<CuePointer,RundownRow> byPointer=[];
  RundownRow? slide,announcement;
  bool updating;
  internal RundownRow? Selected=>List.SelectedItem as RundownRow;
  internal string Status=>status.Text;
  internal string Program=>program.Text;
  bool Changed=>!ReferenceEquals(document,owner.doc)||service!=owner.playlist;

  public RundownBoard(MainWindow owner){
   this.owner=owner;
   var root=new DockPanel{Background=Base};
   Window=new Window{
    Title=T("Full playlist rundown"),Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Width=Math.Min(1100,SystemParameters.WorkArea.Width),Height=Math.Min(730,SystemParameters.WorkArea.Height),
    MinWidth=760,MinHeight=500,Background=Base,Foreground=TextMain,FontFamily=owner.FontFamily,FontSize=12,
    Content=root,ShowActivated=false,Resources=owner.Resources
   };
   if(owner.verify){Window.Opacity=0;Window.ShowInTaskbar=false;}
   WindowFrame.Dress(Window);
   Jump=owner.Btn("Go to live",JumpToProgram);
   Jump.ToolTip=T("Find the current cue without taking it");
   var bar=new DockPanel{Margin=new Thickness(16,9,12,9)};
   DockPanel.SetDock(Jump,Dock.Right);bar.Children.Add(Jump);
   var info=new StackPanel{Margin=new Thickness(0,0,12,0)};
   program.Margin=new Thickness(0,3,0,0);info.Children.Add(title);info.Children.Add(program);bar.Children.Add(info);
   var top=owner.Bar(bar,Ui.Glass);DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);

   var grid=new Grid();
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(56,GridUnitType.Star),MinWidth=350});
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(1)});
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(44,GridUnitType.Star),MinWidth=306});
   var divide=Splitter(true);Grid.SetColumn(divide,1);grid.Children.Add(divide);root.Children.Add(grid);
   var left=new DockPanel{Background=Base};grid.Children.Add(left);
   var filter=new StackPanel{Margin=new Thickness(13,10,12,10)};
   DockPanel.SetDock(filter,Dock.Top);left.Children.Add(filter);
   var label=new DockPanel{Margin=new Thickness(0,0,0,6)};
   DockPanel.SetDock(NotesOnly,Dock.Right);label.Children.Add(NotesOnly);
   label.Children.Add(Ui.Words("Find a cue, section or note (Ctrl+F)",12,TextMuted));filter.Children.Add(label);
   var find=new DockPanel();
   clear=owner.IconButton("\uE711",T("Clear search"),()=>{ClearFilters();Search.Focus();});
   clear.Margin=new Thickness(6,0,0,0);clear.Height=31;clear.Width=31;DockPanel.SetDock(clear,Dock.Right);find.Children.Add(clear);
   AutomationProperties.SetName(Search,T("Search service cues and notes"));find.Children.Add(Search);filter.Children.Add(find);
   count.Margin=new Thickness(13,8,12,8);DockPanel.SetDock(count,Dock.Bottom);left.Children.Add(count);
   List.ItemTemplate=(DataTemplate)owner.FindResource("ServiceRow");
   List.ItemContainerStyle=(Style)owner.FindResource("ServiceItem");
   AutomationProperties.SetName(List,T("Service cues"));left.Children.Add(List);

   var right=new DockPanel{Background=Panel};Grid.SetColumn(right,2);grid.Children.Add(right);
   var controls=new StackPanel{Margin=new Thickness(13,10,13,11)};
   var nav=new DockPanel{Margin=new Thickness(0,0,0,7)};
   var steps=new StackPanel{Orientation=Orientation.Horizontal};
   Previous=owner.IconButton("\uE76B",T("Previous preview"),()=>Move(-1));
   Next=owner.IconButton("\uE76C",T("Next preview"),()=>Move(1));
   foreach(var b in new[]{Previous,Next}){b.Width=36;b.Height=29;steps.Children.Add(b);}
   DockPanel.SetDock(steps,Dock.Right);nav.Children.Add(steps);
   Locked.ToolTip=T("This window can preview cues without taking them. Safety keys still work.");
   nav.Children.Add(Locked);controls.Children.Add(nav);
   Take=Primary(owner.Btn("Take selected cue live",Commit));Take.Height=37;Take.Margin=new Thickness(0);controls.Children.Add(Take);
   var foot=new Border{BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0),Child=controls};
   DockPanel.SetDock(foot,Dock.Bottom);right.Children.Add(foot);
   var inspector=new StackPanel{Margin=new Thickness(14,11,14,10)};
   status.Margin=new Thickness(0,0,0,4);inspector.Children.Add(status);
   heading.Margin=new Thickness(0,0,0,3);inspector.Children.Add(heading);
   facts.Margin=new Thickness(0,0,0,9);inspector.Children.Add(facts);
   DockPanel.SetDock(inspector,Dock.Top);right.Children.Add(inspector);
   var page=new StackPanel{Margin=new Thickness(14,0,14,10)};
   var picture=PreviewBox();
   AutomationProperties.SetName(preview,T("Draft preview"));picture.Children.Add(preview);page.Children.Add(picture);
   page.Children.Add(detail);scroll.Content=page;right.Children.Add(scroll);

   Search.TextChanged+=(_,_)=>FilterChanged();
   NotesOnly.Checked+=(_,_)=>FilterChanged();NotesOnly.Unchecked+=(_,_)=>FilterChanged();
   Locked.Checked+=(_,_)=>UpdateControls();Locked.Unchecked+=(_,_)=>UpdateControls();
   List.SelectionChanged+=(_,_)=>{if(!updating)ShowSelection();};
   Window.PreviewKeyDown+=OnKey;
   poll.Tick+=(_,_)=>Refresh();
   Window.Closed+=(_,_)=>{poll.Stop();preview.StopRenderingTimers();};
   Refresh();poll.Start();
  }

  static string LyricsOf(Occurrence cue)=>string.Join("\n",cue.Cue.Visual.Elements.Where(PublicCueWords).Select(e=>e.Value));

  // Rebuild only when the document or service changes. A timer tick or a new live cue must not
  // reconstruct hundreds of thumbnails, shift keyboard focus, or move the operator's selection.
  void BuildRows(Workspace source,Playlist plan){
   var resolved=plan with{Entries=Rundown.ResolveEntries(source,plan),SmartQuery=null};
   var starts=ServicePlanner.Schedule(resolved).ToDictionary(s=>s.Entry);
   var kinds=source.Library.ToDictionary(p=>p.Id,p=>p.Destination);
   var entries=new Dictionary<Guid,RundownItem>();
   string section="";
   foreach(var line in ServicePlanner.Lines(resolved)){
    if(line.Header is { } h)section=h.Name;
    if(line.Entry is not { } e)continue;
    var time=starts[e.Id].At;
    entries[e.Id]=new(e,section,time is { } at?at.ToString(at.Second==0?"HH:mm":"HH:mm:ss"):"",
      ServicePlanner.Length(e.PlannedSeconds),kinds[e.PresentationId]);
   }
   order=Rundown.Expand(source,resolved);
   var parts=new Dictionary<(Guid Entry,int GroupIndex),string>();
   foreach(var repeats in order.GroupBy(o=>(o.Entry,o.Group))){
    var indices=repeats.DistinctBy(o=>o.GroupIndex).ToArray();
    for(int i=0;i<indices.Length;i++){
     var o=indices[i];
     parts[(o.Entry,o.GroupIndex)]=indices.Length==1?o.Section:$"{o.Section}  {i+1}/{indices.Length}";
    }
   }
   byPointer.Clear();
   var words=new Dictionary<(Guid,Guid),string>();
   rows=order.Select((o,i)=>{
    if(!words.TryGetValue((o.Presentation,o.CueId),out string? text))words[(o.Presentation,o.CueId)]=text=LyricsOf(o);
    var row=new RundownRow(i,o,entries[o.Entry],parts[(o.Entry,o.GroupIndex)],text);
    byPointer.Add(CuePointer.From(o),row);return row;
   }).ToArray();
   title.Text=plan.Name;title.ToolTip=plan.Name;
  }

  RundownRow? Remap(RundownRow? old,Occurrence[] before){
   if(old==null)return null;
   var previous=old.Occurrence;
   var pointer=DraftChange.RemapOccurrence(before,order,CuePointer.From(previous));
   if(pointer.CueId==Guid.Empty||!byPointer.TryGetValue(pointer,out var row))return null;
   return row.Occurrence.Presentation==previous.Presentation&&row.Occurrence.Group==previous.Group?row:null;
  }

  RundownRow? Locate(Occurrence? cue,Plane plane,Snapshot current){
   if(cue==null||!byPointer.TryGetValue(CuePointer.From(cue),out var row)||row.Occurrence.Presentation!=cue.Presentation||
      row.Occurrence.Group!=cue.Group||row.Item.Destination!=plane)return null;
   var sequence=owner.engine.Sequence;
   if(row.Index<sequence.Count&&ReferenceEquals(sequence[row.Index],cue))return row;
   // The window may have opened after a draft edit. Never infer which repeat is on air
   // from its old number alone, especially when another entry is being browsed.
   if(plane==Plane.Slide){
    var group=order.Where(o=>o.Entry==cue.Entry).ToArray();
    if(group.Length!=current.SlideCount||current.SlideNumber<1||current.SlideNumber>group.Length||
       !Destinations.Same(group[current.SlideNumber-1],cue))return null;
    if(current.Chart is { } chart&&!chart.Order.SequenceEqual(group.DistinctBy(o=>o.GroupIndex).Select(o=>o.Section)))return null;
   }else if(order.Count(o=>o.Entry==cue.Entry&&o.CueId==cue.CueId)!=1)return null;
   return row;
  }

  static bool Visible(Snapshot s,Plane plane)=>!s.AudienceBlack&&(s.LookMask&plane)!=0&&s.Layers.ContainsKey(plane);
  RundownRow? OnAir=>snapshot is {Current:not null} s&&Visible(s,Plane.Slide)?slide:announcement?.Held!=null?announcement:null;

  internal void Refresh(){
   var current=owner.engine.State;
   bool rebuild=Changed;
   if(!rebuild&&ReferenceEquals(snapshot,current))return;
   var old=snapshot;var before=order;var prior=Selected;
   bool sameService=service==owner.playlist;
   if(rebuild){
    document=owner.doc;service=owner.playlist;
    BuildRows(document,document.Playlists.Single(p=>p.Id==service));
   }
   bool track=old!=null&&sameService;
   RundownRow? position(Occurrence? cue,Occurrence? held,RundownRow? row,Plane plane){
    if(cue==null)return null;
    if(!track||!ReferenceEquals(cue,held))return Locate(cue,plane,current);
    if(!rebuild)return row;
    var mapped=Remap(row,before);return mapped?.Item.Destination==plane?mapped:null;
   }
   var main=position(current.Current,old?.Current,slide,Plane.Slide);
   var notice=position(current.AnnouncementCurrent,old?.AnnouncementCurrent,announcement,Plane.Announcement);
   if(main!=slide)slide?.Mark(null);
   if(notice!=announcement)announcement?.Mark(null);
   slide=main;announcement=notice;snapshot=current;
   bool mainUp=Visible(current,Plane.Slide)&&current.Current!=null;
   bool noticeUp=Visible(current,Plane.Announcement)&&current.AnnouncementCurrent!=null;
   main?.Mark(mainUp?current.Current:null);
   notice?.Mark(noticeUp?current.AnnouncementCurrent:null);
   var held=mainUp?current.Current:noticeUp?current.AnnouncementCurrent:null;
   if(held==null)program.Text=T(current.AudienceBlack?"Audience black":"No live cue");
   else{
    var part=OnAir is { } row&&row.Occurrence.Section==held.Section?row.Part:held.Section;
    var name=held.Cue.Name;
    program.Text=RundownRow.Join(LiveLabel,held.Title,part==held.Title?"":part,name==held.Section||name==held.Title?"":name);
   }
   program.ToolTip=program.Text;
   program.Foreground=held==null?TextMuted:Accent;
   Jump.IsEnabled=OnAir!=null;
   if(rebuild){
    var choice=sameService?Remap(prior,before):null;
    ApplyFilter(old==null?OnAir??rows.FirstOrDefault():choice,false);
    if(old!=null&&prior!=null&&choice==null)WarnSelection();
   }else if(!ReferenceEquals(old?.Current,current.Current)||!ReferenceEquals(old?.AnnouncementCurrent,current.AnnouncementCurrent)||
              old?.AudienceBlack!=current.AudienceBlack||old?.LookMask!=current.LookMask||
              old!=null&&(Visible(old,Plane.Slide)!=mainUp||Visible(old,Plane.Announcement)!=noticeUp)){
    ShowSelection(false);
   }
  }

  void ApplyFilter(RundownRow? chosen,bool fallback){
   var text=Search.Text.Trim();bool notes=NotesOnly.IsChecked==true;
   var visible=text.Length==0&&!notes?rows:rows.Where(r=>(!notes||r.HasNotes)&&r.Matches(text)).ToArray();
   updating=true;
   try{
    List.ItemsSource=visible;
    List.SelectedItem=chosen!=null&&visible.Contains(chosen)?chosen:fallback?visible.FirstOrDefault():null;
   }finally{updating=false;}
   clear.IsEnabled=notes||Search.Text.Length!=0;
   count.Text=visible.Length==rows.Length?$"{T("Service cues")}    {rows.Length}":$"{visible.Length} {T("of")} {rows.Length}";
   count.ToolTip=T("Select to preview");
   if(Selected!=null)List.ScrollIntoView(Selected);
   ShowSelection();
  }

  void FilterChanged(){
   if(updating)return;
   Refresh();ApplyFilter(Selected,true);
  }

  void ClearFilters(RundownRow? target=null){
   Refresh();updating=true;
   try{if(Search.Text.Length!=0)Search.Text="";NotesOnly.IsChecked=false;}finally{updating=false;}
   ApplyFilter(target??Selected,true);
  }

  void JumpToProgram(){
   Refresh();
   if(OnAir is { } row)ClearFilters(row);
  }

  // Preview navigation never borrows live Previous/Next, so it cannot run actions or pause automation.
  void Move(int delta){
   Refresh();
   int index=List.SelectedIndex+delta;
   if(index<0||index>=List.Items.Count)return;
   List.SelectedIndex=index;
   if(Selected!=null)List.ScrollIntoView(Selected);
  }

  void UpdateControls(){
   Previous.IsEnabled=List.SelectedIndex>0;
   Next.IsEnabled=List.SelectedIndex+1<List.Items.Count;
   bool locked=Locked.IsChecked==true;
   Take.IsEnabled=!locked&&Selected is {Occurrence.Cue.Disabled:false};
   Take.Background=Take.BorderBrush=Take.IsEnabled?Ui.Blue:Ui.Control;
   Take.Content=T(locked?"Preview only":Selected?.Occurrence.Cue.Disabled==true?"Cue turned off":"Take selected cue live");
  }

  void ShowSelection(bool reset=true){
   UpdateControls();
   if(reset)scroll.ScrollToTop();
   detail.Children.Clear();
   if(Selected is not { } row){
    status.Text="";scroll.Visibility=Visibility.Collapsed;
    heading.Text=T(List.Items.Count==0?"No matching cues":"Choose a cue");heading.ToolTip=null;
    facts.Text="";facts.ToolTip=null;
    preview.Song=null;preview.Behind=null;preview.Preview(new Scene("Blank",[],"#000000"));return;
   }
   var o=row.Occurrence;
   scroll.Visibility=Visibility.Visible;
   status.Text=T(row.Revised?"Revised draft. Live cue unchanged.":row.Live?"Live cue":o.Cue.Disabled?"Cue turned off":"Draft preview");
   status.Foreground=row.Revised||o.Cue.Disabled?Warn:row.Live?Accent:Ui.Sky;
   heading.Text=row.Title;heading.ToolTip=row.Title;
   facts.Text=RundownRow.Join(row.Detail,o.Key==""?"":T("Key")+" "+o.Key);facts.ToolTip=facts.Text;
   if(reset||!ReferenceEquals(preview.Song,o))preview.Preview(o.Cue,o);

   void section(string label,string text,Brush ink){
    if(string.IsNullOrWhiteSpace(text))return;
    var caption=Ui.Words(label,12,ink,true);caption.Margin=new Thickness(0,13,0,4);
    detail.Children.Add(caption);
    detail.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=14,Foreground=TextMain});
   }
   if(row.Revised&&row.Held!=null)section("Live cue text",LyricsOf(row.Held),Accent);
   section("Private service note",row.Item.Entry.Note,Warn);
   section("Slide notes",o.Cue.Notes,Warn);
   if(row.Revised)section("Draft text",row.Lyrics,Ui.Sky);
   if(o.Cue.Follow==null&&o.Cue.Actions.Length==0)return;
   var actions=RundownRow.Join(o.Cue.Follow is { } f?$"{T("Timed cue")}  {f.Seconds:0.#} s":"",o.Cue.Actions.Length==0?"":$"{T("Cue actions")}  {o.Cue.Actions.Length}");
   var summary=Note("");summary.Text=actions;summary.Margin=new Thickness(0,13,0,4);detail.Children.Add(summary);
  }

  void WarnSelection(){
   status.Text=T("Service changed. Select again.");status.Foreground=Warn;
  }

  void Commit(){
   if(Locked.IsChecked==true||Selected is not { } row||row.Occurrence.Cue.Disabled)return;
   // The draft can change in another window between painting this row and receiving the click.
   // Do not retarget a stale click, even if the revised cue has the same IDs at the same index.
   if(Changed){
    Refresh();List.SelectedItem=null;WarnSelection();return;
   }
   if(owner.browsing)owner.SetlistView();
   var sequence=owner.engine.Sequence;
   if(Changed||row.Index>=sequence.Count||sequence[row.Index]!=row.Occurrence||sequence[row.Index].Cue.Disabled){
    List.SelectedItem=null;WarnSelection();return;
   }
   owner.ManualTake(row.Index);Refresh();
  }

  void OnKey(object? sender,KeyEventArgs e){
   var key=e.Key==Key.System?e.SystemKey:e.Key;
   if(key is Key.F8 or Key.F9 or Key.F10){
    e.Handled=owner.DispatchOperatorKey(key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);
    Refresh();return;
   }
   if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.F){
    Search.Focus();Search.SelectAll();e.Handled=true;return;
   }
   if(Keyboard.Modifiers!=ModifierKeys.None)return;
   if(key==Key.Escape){
    if(clear.IsEnabled)ClearFilters();else Window.Close();
    e.Handled=true;
   }else if(e.OriginalSource==Search&&key is Key.Down or Key.Up){
    Move(key==Key.Down?1:-1);e.Handled=true;
   }else if(e.IsRepeat&&key is Key.Space or Key.Enter&&e.OriginalSource==Take)e.Handled=true;
  }
 }
}
