using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow{
 // A private edit session. Groups own their words and colors. Visits only say
 // when to use a group. Keep both identities so moving a repeated chorus does
 // not mark its first occurrence as live, even through Undo and Redo.
 sealed class SongOrderEditor{
  readonly MainWindow m;
  readonly Presentation original;
  readonly Entry? target;
  readonly Guid service;
  readonly Window window;
  readonly Dictionary<Guid,Cue> cues;
  readonly Dictionary<Guid,int[]> origins=[];
  Presentation work;
  Guid? chosen;
  int part,at=-1;
  bool drawing;
  const string DragFormat="PaxCue/SongOrderVisit";
  sealed record Visit(SongOrderEditor Owner,Presentation At,int Index);

  readonly ListBox parts=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch};
  readonly ListBox slides=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Brushes.Transparent};
  readonly StackPanel settings=new();
  readonly WrapPanel colors=new(),chips=new(),moves=new();
  readonly TextBox partName=new(){MinHeight=34,FontSize=14};
  readonly TextBox title=new(){MinHeight=34,Visibility=Visibility.Collapsed,MaxLength=80};
  readonly ComboBox picker=new(){MinHeight=34,FontSize=14,ItemTemplate=NamedTemplate("Name")};
  readonly TextBlock status=new(){Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
  readonly TextBlock position=Small("",13),partHeading=Ui.Words("",17,Ui.Text,true),usage=Small("",13);
  readonly TextBlock empty=Ui.Words("",14,Ui.Soft),songDetail=Small("",13);
  readonly Button rename,deleteOrder,back,forward,repeat,cut;
  readonly CheckBox useHere=new(){Content=T("Use in this service"),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Center};
  readonly ScrollViewer rail;
  Group? SelectedPart=>part>=0&&part<work.Groups.Length?work.Groups[part]:null;
  Arrangement? Current=>work.Arrangements.FirstOrDefault(a=>a.Id==chosen);
  Guid[] Order=>Current?.GroupIds??work.Groups.Select(g=>g.Id).ToArray();
  static void Top(DockPanel p,FrameworkElement el){DockPanel.SetDock(el,Dock.Top);p.Children.Add(el);}
  static void Right(DockPanel p,FrameworkElement el){DockPanel.SetDock(el,Dock.Right);p.Children.Add(el);}
  static void Bottom(DockPanel p,FrameworkElement el){DockPanel.SetDock(el,Dock.Bottom);p.Children.Add(el);}
  static StackPanel Line()=>new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  static TextBlock HeadingText(string text)=>Ui.Words(text,17,Ui.Text,true);
  static TextBlock Label(string text)=>new(){Text=T(text),Foreground=Ui.Soft,FontSize=13,Margin=new Thickness(0,0,0,6)};
  void Say(string text,bool warn=false){status.Text=text;status.Foreground=warn?Ui.Bad:Ui.Soft;}
  void Run(Action run){
   if(m.arrangementWindow!=window)return;
   try{run();}catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or ArgumentException){Say(ex.Message,true);}
  }
  Button ActionButton(string name,Action run){
   var b=m.Mini(name,()=>Run(run));b.MinHeight=32;b.FontSize=13;b.Margin=new Thickness(0,0,5,0);b.Padding=new Thickness(12,2,12,3);
   return b;
  }
  Button Tool(string glyph,string name,Action run){
   var b=m.IconButton(glyph,name,()=>Run(run),14);b.Width=b.Height=32;return b;
  }
  internal SongOrderEditor(MainWindow host,Presentation source,Entry? entry){
   m=host;original=work=source;target=entry;service=m.playlist;cues=source.Cues.ToDictionary(c=>c.Id);
   chosen=entry==null?source.Arrangements.FirstOrDefault()?.Id:entry.ArrangementId;
   foreach(var saved in source.Arrangements)origins[saved.Id]=Enumerable.Range(0,saved.GroupIds.Length).ToArray();
   var dock=new DockPanel{Margin=new Thickness(20,10,20,16)};
   window=m.Sheet(T("Parts and order"),dock,998,Math.Clamp(432+source.Groups.Length*46,590,740));
   window.MinHeight=510;
   var heading=new DockPanel{Margin=new Thickness(0,0,0,14)};
   var name=Ui.Words("",24,Ui.Text,true);name.Text=source.Title;name.FontFamily=Ui.Display;name.ToolTip=source.Title;
   songDetail.Margin=new Thickness(12,0,0,0);Right(heading,songDetail);heading.Children.Add(name);Top(dock,heading);

   var footer=new DockPanel{Margin=new Thickness(0,14,0,0)};
   var actions=Line();actions.Children.Add(useHere);actions.Children.Add(ActionButton("Cancel",window.Close));
   var save=Primary(ActionButton("Save song order",Save));save.MinHeight=36;save.Margin=new Thickness(3,0,0,0);actions.Children.Add(save);
   Right(footer,actions);status.Margin=new Thickness(0,0,10,0);footer.Children.Add(status);Bottom(dock,footer);
   LiveRegions.Region(status);
   var columns=new Grid();columns.ColumnDefinitions.Add(new(){Width=new GridLength(30,GridUnitType.Star),MinWidth=205,MaxWidth=330});
   columns.ColumnDefinitions.Add(new(){Width=new GridLength(20)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(70,GridUnitType.Star)});
   dock.Children.Add(columns);
   var left=new DockPanel();columns.Children.Add(left);
   var available=new DockPanel{Margin=new Thickness(0,0,0,10)};
   var add=ActionButton("New part",NewPart);add.Margin=new Thickness(0);
   Right(available,add);available.Children.Add(HeadingText("Parts"));Top(left,available);
   settings.Margin=new Thickness(0,12,0,0);
   settings.Children.Add(Label("Part name"));settings.Children.Add(partName);
   colors.Margin=new Thickness(0,10,0,4);settings.Children.Add(colors);
   var delete=ActionButton("Delete part",DeletePart);delete.HorizontalAlignment=HorizontalAlignment.Left;delete.Foreground=Ui.Bad;
   delete.Background=delete.BorderBrush=Brushes.Transparent;delete.Padding=new Thickness(0,0,8,0);settings.Children.Add(delete);
   Bottom(left,settings);left.Children.Add(parts);
   AutomationProperties.SetName(parts,"Song parts");AutomationProperties.SetName(partName,"Part name");
   parts.SelectionChanged+=(_,_)=>{
    if(drawing||parts.SelectedIndex<0||part==parts.SelectedIndex)return;
    part=parts.SelectedIndex;at=-1;Draw();
   };
   partName.TextChanged+=(_,_)=>{
    if(drawing||SelectedPart is not Group g)return;
    string text=partName.Text.Trim();if(text.Length==0||text==g.Name)return;
    Change(g with{Name=text});UpdatePartName(g.Id,text);
   };
   var right=new DockPanel();Grid.SetColumn(right,2);columns.Children.Add(right);
   var orderHead=new DockPanel{Margin=new Thickness(0,0,0,10)};
   var orderActions=Line();
   orderActions.Children.Add(ActionButton("New",()=>Make("Song order",work.Groups.Select(g=>g.Id).ToArray())));
   orderActions.Children.Add(ActionButton("Duplicate",()=>Make((Current?.Name??"Song order")+" copy",Order)));
   deleteOrder=ActionButton("Delete",DeleteOrder);deleteOrder.Margin=new Thickness(0);orderActions.Children.Add(deleteOrder);
   Right(orderHead,orderActions);orderHead.Children.Add(HeadingText("Song order"));Top(right,orderHead);
   var selector=new DockPanel{Margin=new Thickness(0,0,0,10)};
   rename=Tool("\uE70F","Rename arrangement",Rename);rename.Margin=new Thickness(6,0,0,0);Right(selector,rename);
   var field=new Grid();field.Children.Add(picker);field.Children.Add(title);selector.Children.Add(field);
   AutomationProperties.SetName(picker,"Saved song orders");AutomationProperties.SetName(title,"Song order name");
   picker.SelectionChanged+=(_,_)=>{
    if(drawing||picker.SelectedItem is not Arrangement a)return;
    chosen=a.Id==Guid.Empty?null:a.Id;at=-1;useHere.IsChecked=false;Draw();
   };
   title.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;if(!e.IsRepeat)Run(Rename);}};
   Top(right,selector);
   var flow=new StackPanel();flow.Children.Add(chips);flow.Children.Add(empty);
   rail=new ScrollViewer{Content=flow,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
     HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,MaxHeight=118};
   AutomationProperties.SetName(chips,T("Song order"));KeyboardNavigation.SetTabNavigation(chips,KeyboardNavigationMode.Once);
   Top(right,rail);
   var moveRow=new DockPanel{Margin=new Thickness(0,3,0,14)};
   back=Tool("\uE76B","Move left",()=>Move(at,at-1));
   forward=Tool("\uE76C","Move right",()=>Move(at,at+1));
   repeat=ActionButton("Repeat",()=>Add(Order[at]));cut=ActionButton("Remove",Remove);cut.Margin=new Thickness(0);
   foreach(var b in new[]{back,forward,repeat,cut})moves.Children.Add(b);
   Right(moveRow,moves);moveRow.Children.Add(position);Top(right,moveRow);
   Top(right,new Border{Height=1,Background=Ui.Line});
   var partHead=new DockPanel{Margin=new Thickness(0,14,0,8)};
   usage.Margin=new Thickness(8,0,0,0);Right(partHead,usage);partHead.Children.Add(partHeading);Top(right,partHead);
   AutomationProperties.SetName(slides,T("Slides in this part"));ScrollViewer.SetHorizontalScrollBarVisibility(slides,ScrollBarVisibility.Disabled);
   VirtualizingPanel.SetIsVirtualizing(slides,true);right.Children.Add(slides);
   window.SizeChanged+=(_,_)=>{
    rail.MaxHeight=window.ActualHeight<590?84:Math.Clamp(window.ActualHeight*.2,110,215);
    usage.MaxWidth=window.ActualWidth<780?130:240;songDetail.MaxWidth=window.ActualWidth*.45;
   };
  }
  internal void Show(){
   m.arrangementWindow=window;
   window.Closed+=(_,_)=>{if(m.arrangementWindow==window)m.arrangementWindow=null;};
   Draw();m.Present(window);
  }
  void Change(Group updated)=>work=work with{Groups=work.Groups.Select(g=>g.Id==updated.Id?updated:g).ToArray()};
  void Keep(Arrangement a)=>work=work with{Arrangements=work.Arrangements.Any(x=>x.Id==a.Id)?
    work.Arrangements.Select(x=>x.Id==a.Id?a:x).ToArray():[..work.Arrangements,a]};
  void Make(string stem,Guid[] ids){
   ApplyName();string name=stem;int suffix=2;
   while(work.Arrangements.Any(a=>a.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))name=stem+" "+suffix++;
   var saved=new Arrangement(Guid.NewGuid(),name,ids);
   Keep(saved);chosen=saved.Id;at=-1;useHere.IsChecked=false;Draw();
  }
  void ApplyName(){
   if(title.Visibility!=Visibility.Visible||Current is not Arrangement a)return;
   var text=title.Text.Trim();
   if(text.Length==0)throw new InvalidOperationException(T("Enter an arrangement name."));
   if(work.Arrangements.Any(x=>x.Id!=a.Id&&x.Name.Equals(text,StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException(T("Choose a different arrangement name."));
   if(a.Name!=text)Keep(a with{Name=text});
   title.Visibility=Visibility.Collapsed;picker.Visibility=Visibility.Visible;
   rename.Content=Icon("\uE70F",14);rename.ToolTip=T("Rename arrangement");AutomationProperties.SetName(rename,"Rename arrangement");
  }
  void Rename(){
   if(Current is not Arrangement a)return;
   if(title.Shown()){ApplyName();Draw();picker.Focus();return;}
   picker.Visibility=Visibility.Collapsed;title.Text=a.Name;title.Visibility=Visibility.Visible;
   rename.Content=Icon("\uE73E",14);rename.ToolTip=T("Apply name");AutomationProperties.SetName(rename,"Apply name");
   title.Focus();title.SelectAll();
  }
  void DeleteOrder(){
   ApplyName();if(Current is not Arrangement a)return;
   int used=m.doc.Playlists.Count(p=>p.Entries.Any(e=>e.PresentationId==original.Id&&e.ArrangementId==a.Id));
   if(used>0)throw new InvalidOperationException($"{a.Name} is used by {used} service{(used==1?"":"s")}. Choose another order there first.");
   work=work with{Arrangements=work.Arrangements.Where(x=>x.Id!=a.Id).ToArray()};
   chosen=work.Arrangements.FirstOrDefault()?.Id;at=-1;useHere.IsChecked=false;Draw();
  }
  void Alter(Action<List<Guid>,List<int>> change,int select){
   ApplyName();var ids=Order.ToList();
   var track=Current!=null&&origins.TryGetValue(Current.Id,out var saved)?saved.ToList():Enumerable.Repeat(-1,ids.Count).ToList();
   change(ids,track);
   if(Current is Arrangement a){Keep(a with{GroupIds=ids.ToArray()});origins[a.Id]=track.ToArray();}
   else Make("Song order",ids.ToArray());
   at=Math.Clamp(select,-1,ids.Count-1);
   if(at>=0)part=Array.FindIndex(work.Groups,g=>g.Id==ids[at]);
   Draw();FocusVisit();
  }
  void Move(int from,int to){
   if(from<0||to<0||from>=Order.Length||to>=Order.Length||from==to)return;
   Alter((ids,track)=>{
    var id=ids[from];int origin=track[from];ids.RemoveAt(from);track.RemoveAt(from);ids.Insert(to,id);track.Insert(to,origin);
   },to);
  }
  void Add(Guid id){
   int index=at<0?Order.Length:at+1;
   Alter((ids,track)=>{ids.Insert(index,id);track.Insert(index,-1);},index);
  }
  void Remove(){
   if(at<0)return;
   if(Order.Length<=1)throw new InvalidOperationException(T("A song order needs at least one part."));
   Alter((ids,track)=>{ids.RemoveAt(at);track.RemoveAt(at);},Math.Min(at,Order.Length-2));
  }
  void NewPart(){
   work=work with{Groups=[..work.Groups,new(Guid.NewGuid(),T("New part"),PartColors[work.Groups.Length%PartColors.Length],[])]};
   part=work.Groups.Length-1;at=-1;Draw();partName.Focus();partName.SelectAll();
  }
  void DeletePart(){
   if(SelectedPart is not Group g)return;
   if(work.Arrangements.Any(a=>a.GroupIds.Contains(g.Id)))
    throw new InvalidOperationException($"{g.Name} is still used in a song order. Remove it there first.");
   if(g.CueIds.Any(id=>!work.Groups.Any(x=>x.Id!=g.Id&&x.CueIds.Contains(id))))
    throw new InvalidOperationException($"Move the slides in {g.Name} to another part first, so no slide is lost.");
   work=work with{Groups=work.Groups.Where(x=>x.Id!=g.Id).ToArray()};at=-1;Draw();
  }

  void Draw(){
   drawing=true;
   try{
    var by=work.Groups.ToDictionary(g=>g.Id);
    var ids=Order;part=Math.Clamp(part,0,Math.Max(0,work.Groups.Length-1));at=Math.Min(at,ids.Length-1);
    var options=new[]{new Arrangement(Guid.Empty,T("As written"),[])}.Concat(work.Arrangements).ToArray();
    picker.ItemsSource=options;picker.SelectedItem=options.FirstOrDefault(a=>a.Id==chosen)??options[0];
    rename.IsEnabled=deleteOrder.IsEnabled=Current!=null;
    useHere.Visibility=target!=null&&target.ArrangementId!=chosen?Visibility.Visible:Visibility.Collapsed;
    DrawParts();
    chips.Children.Clear();
    for(int i=0;i<ids.Length;i++)VisitButton(i,by[ids[i]]);
    empty.Text=ids.Length==0?T(work.Groups.Length==0?"Create a part to begin.":"Add a part to this order."):"";
    empty.Visibility=ids.Length==0?Visibility.Visible:Visibility.Collapsed;
    MarkVisit();DrawSlides();
    int n=ids.Sum(id=>by[id].CueIds.Length);
    songDetail.Text=$"{work.Groups.Length} {T(work.Groups.Length==1?"part":"parts")}   ·   {n} {T(n==1?"slide in order":"slides in order")}";
    var usedIn=m.doc.Playlists.Where(p=>p.Entries.Any(e=>e.PresentationId==work.Id&&e.ArrangementId==chosen)).ToArray();
    Say(Current==null?T("Editing the written order creates a saved arrangement."):
     usedIn.Length>1?$"{usedIn.Length} services use this order. Duplicate to edit a copy.":
     target!=null&&target.ArrangementId!=chosen?T("This order is saved separately unless you use it in the service."):
     usedIn.Length==1?T("Used in")+" "+usedIn[0].Name:"");
   }finally{drawing=false;}
  }
  void DrawParts(){
   parts.Items.Clear();
   foreach(var group in work.Groups){
    var row=new DockPanel{MinHeight=34};
    var tone=ToneOr(group.Color,"#4A4A50");
    var mark=new Border{Background=tone,Width=14,Height=22,CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,9,0),
     VerticalAlignment=VerticalAlignment.Center,ToolTip=group.Color};
    row.Children.Add(mark);
    var add=Tool("\uE710","Add "+group.Name+" to the order",()=>Add(group.Id));
    Right(row,add);
    int n=group.CueIds.Length;
    Right(row,Small($"{n} {T(n==1?"slide":"slides")}",12));
    var label=Ui.Words("",14,Ui.Text,true);label.Text=group.Name;label.Margin=new Thickness(0,0,6,0);label.ToolTip=group.Name;row.Children.Add(label);
    var item=new ListBoxItem{Content=row,Tag=label};
    AutomationProperties.SetName(item,group.Name);parts.Items.Add(item);
   }
   parts.SelectedIndex=work.Groups.Length==0?-1:part;
   if(parts.SelectedItem is {} selected)parts.ScrollIntoView(selected);
   settings.Visibility=SelectedPart==null?Visibility.Collapsed:Visibility.Visible;
   if(SelectedPart is not Group g)return;
   partName.Text=g.Name;
   colors.Children.Clear();
   foreach(var color in PartColors.Append(g.Color).Distinct(StringComparer.OrdinalIgnoreCase)){
    var tone=ToneOr(color,"#4A4A50");bool active=color.Equals(g.Color,StringComparison.OrdinalIgnoreCase);
    var swatch=new Button{Background=tone,BorderThickness=new Thickness(0),Content=active?Icon("\uE73E",13,CueInk(tone)):null,
     Padding=new Thickness(0),Width=27,MinHeight=27,Height=27,Margin=new Thickness(0,0,6,6),ToolTip=color};
    AutomationProperties.SetName(swatch,"Part color "+color);AutomationProperties.SetItemStatus(swatch,active?T("Selected"):"");
    swatch.Click+=(_,_)=>Run(()=>{
     if(SelectedPart?.Id!=g.Id)return;
     Change(SelectedPart with{Color=color});Draw();
     colors.Children.OfType<Button>().FirstOrDefault(b=>Equals(b.ToolTip,color))?.Focus();
    });
    colors.Children.Add(swatch);
   }
  }
  void UpdatePartName(Guid id,string text){
   if(parts.SelectedItem is ListBoxItem item&&item.Tag is TextBlock label){
    label.Text=text;label.ToolTip=text;AutomationProperties.SetName(item,text);
    var add=((DockPanel)item.Content).Children.OfType<Button>().Single();
    add.ToolTip="Add "+text+" to the order";AutomationProperties.SetName(add,(string)add.ToolTip);
   }
   var ids=Order;
   for(int index=0;index<ids.Length;index++)if(ids[index]==id&&chips.Children[index] is Button chip){
    ((TextBlock)chip.Content).Text=text;AutomationProperties.SetName(chip,$"{index+1}. {text}");
   }
   partHeading.Text=text;partHeading.ToolTip=text;
  }
  void SelectVisit(int index){
   if(index<0||index>=chips.Children.Count)return;
   at=index;var id=Order[index];
   if(SelectedPart?.Id!=id){
    part=Array.FindIndex(work.Groups,g=>g.Id==id);drawing=true;
    try{DrawParts();DrawSlides();}finally{drawing=false;}
   }
   MarkVisit();FocusVisit();
  }
  void MarkVisit(){
   int length=chips.Children.Count;
   for(int i=0;i<length;i++){
    var b=(Button)chips.Children[i];
    b.BorderBrush=i==at?Ui.Text:Brushes.Transparent;
    AutomationProperties.SetItemStatus(b,i==at?T("Selected"):"");
   }
   position.Text=at<0?T("Select a part in the order"):$"{T("Part")} {at+1} {T("of")} {length}";
   back.IsEnabled=at>0;forward.IsEnabled=at>=0&&at+1<length;
   repeat.IsEnabled=at>=0;cut.IsEnabled=at>=0&&length>1;
  }
  void FocusVisit(){
   if(at>=0&&at<chips.Children.Count&&chips.Children[at] is Button button){button.Focus();button.BringIntoView();}
  }
  void VisitButton(int k,Group group){
   var tone=ToneOr(group.Color,"#4A4A50");var ink=CueInk(tone);
   var label=Ui.Words("",14,ink,true);label.Text=group.Name;label.MaxWidth=174;
   var chip=new Button{Content=label,Tag=group.Id,Background=tone,Foreground=ink,BorderThickness=new Thickness(2),
    Padding=new Thickness(12,0,12,1),Margin=new Thickness(0,0,6,6),Height=36,AllowDrop=true,
    ToolTip=group.Name+"\n"+T("Drag or press Alt+Left or Alt+Right to move. Delete removes this visit.")};
   AutomationProperties.SetName(chip,$"{k+1}. {group.Name}");AutomationProperties.SetHelpText(chip,(string)chip.ToolTip);
   chip.Click+=(_,_)=>Run(()=>SelectVisit(k));
   Point? down=null;
   chip.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(chip);
   chip.PreviewMouseLeftButtonUp+=(_,_)=>down=null;
   chip.PreviewMouseMove+=(_,e)=>{
    if(e.LeftButton!=MouseButtonState.Pressed||down is not Point start||!DragDistance(start,e.GetPosition(chip)))return;
    down=null;e.Handled=true;chip.ReleaseMouseCapture();
    try{DragGhost.Run(chip,chip,new DataObject(DragFormat,new Visit(this,work,k)),DragDropEffects.Move);}
    finally{DropMark.Clear();}
   };
   bool valid(Visit v)=>v.Owner==this&&ReferenceEquals(work,v.At)&&k!=v.Index&&v.Index>=0&&v.Index<chips.Children.Count;
   chip.DragOver+=(_,e)=>{
    if(e.Data.GetData(DragFormat) is Visit v&&valid(v)){
     e.Effects=DragDropEffects.Move;DropMark.Show(chip,v.Index<k?DropSide.Right:DropSide.Left);
    }else{e.Effects=DragDropEffects.None;DropMark.Clear();}
    e.Handled=true;
   };
   chip.DragLeave+=(_,_)=>DropMark.Clear();
   chip.Drop+=(_,e)=>{
    DropMark.Clear();e.Handled=true;
    if(e.Data.GetData(DragFormat) is not Visit v||!valid(v)){e.Effects=DragDropEffects.None;return;}
    e.Effects=DragDropEffects.Move;
    window.Dispatcher.BeginInvoke(()=>{if(valid(v))Run(()=>Move(v.Index,k));});
   };
   chip.PreviewKeyDown+=(_,e)=>{
    var key=e.Key==Key.System?e.SystemKey:e.Key;int step=key==Key.Left?-1:key==Key.Right?1:0;
    if(step!=0&&Keyboard.Modifiers==ModifierKeys.Alt){e.Handled=true;if(!e.IsRepeat)Run(()=>Move(k,k+step));}
    else if(Keyboard.Modifiers==ModifierKeys.None){
     if(key==Key.Delete){e.Handled=true;if(!e.IsRepeat)Run(()=>{at=k;Remove();});}
     if(step!=0||key is Key.Home or Key.End){
      e.Handled=true;int next=key==Key.Home?0:key==Key.End?chips.Children.Count-1:k+step;SelectVisit(next);
     }
    }
   };
   chips.Children.Add(chip);
  }
  void DrawSlides(){
   slides.Items.Clear();usage.Text="";
   if(SelectedPart is not Group group){partHeading.Text=T("Slides");return;}
   partHeading.Text=group.Name;partHeading.ToolTip=group.Name;
   int uses=Order.Count(id=>group.Id==id);
   usage.Text=uses==0?T("Outside this order"):uses==1?T("Used once"):$"{T("Used")} {uses} {T("times")}";
   for(int i=0;i<group.CueIds.Length;i++){
    int index=i;var cue=cues[group.CueIds[i]];
    var row=new ListBoxItem{MinHeight=78,HorizontalContentAlignment=HorizontalAlignment.Stretch};
    AutomationProperties.SetName(row,$"{index+1}. {cue.Name}");
    // Only make vector previews and move menus for rows inside the viewport.
    row.Loaded+=(_,_)=>row.Content??=SlideRow(group,index,cue);
    row.Unloaded+=(_,_)=>row.Content=null;
    slides.Items.Add(row);
   }
   var assigned=work.Groups.SelectMany(g=>g.CueIds).ToHashSet();
   var loose=work.Cues.Where(c=>!assigned.Contains(c.Id)).ToArray();
   if(group.CueIds.Length==0&&loose.Length==0)
    slides.Items.Add(new ListBoxItem{Content=Ui.Words("Move a slide here from another part.",14,Ui.Soft),IsEnabled=false});
   foreach(var cue in loose)slides.Items.Add(ActionButton("Add unused slide: "+cue.Name,()=>{
    if(SelectedPart is not Group into||into.Id!=group.Id||work.Groups.Any(g=>g.CueIds.Contains(cue.Id)))return;
    Change(into with{CueIds=[..into.CueIds,cue.Id]});Draw();
   }));
  }
  FrameworkElement SlideRow(Group group,int index,Cue cue){
   var row=new DockPanel();
   var tile=new Surface{Checker=true,SnapsToDevicePixels=true};
   DesignPreview.Quality(tile);
   var occurrence=new Occurrence(target?.Id??work.Id,work.Id,group.Id,Math.Max(0,at),index,cue.Id,
     work.Title,group.Name,group.Color,cue,work.Metadata?.Key??"",work.Chart?.Capo??0,work.Chart?.Tempo??"");
   tile.Preview(cue,occurrence);
   var preview=new Rounded(tile,Brushes.Black,6){Width=112,Height=63,BorderThickness=new Thickness(0),Margin=new Thickness(0,0,12,0)};
   row.Children.Add(preview);
   var controls=Line();
   void move(int to){
    if(SelectedPart is not Group current||group.Id!=current.Id||to<0||to>=current.CueIds.Length||current.CueIds.ElementAtOrDefault(index)!=cue.Id)return;
    var ids=current.CueIds.ToArray();(ids[index],ids[to])=(ids[to],ids[index]);Change(current with{CueIds=ids});Draw();
    slides.SelectedIndex=to;slides.ScrollIntoView(slides.Items[to]);
   }
   var up=Tool("\uE70E","Move "+cue.Name+" up",()=>move(index-1));up.IsEnabled=index>0;
   var down=Tool("\uE70D","Move "+cue.Name+" down",()=>move(index+1));down.IsEnabled=index+1<group.CueIds.Length;
   controls.Children.Add(up);controls.Children.Add(down);
   var to=m.MenuButton("\uE8DE","Move "+cue.Name+" to another part",
    work.Groups.Where(g=>g.Id!=group.Id).Select<Group,(string Label,Action? Run)>(other=>(other.Name,()=>Run(()=>{
     if(SelectedPart is not Group current||current.Id!=group.Id||current.CueIds.ElementAtOrDefault(index)!=cue.Id||
      work.Groups.FirstOrDefault(g=>g.Id==other.Id) is not Group destination)return;
     Change(current with{CueIds=current.CueIds.Where((_,n)=>n!=index).ToArray()});
     Change(destination with{CueIds=[..destination.CueIds,cue.Id]});Draw();
    }))).ToArray());
   to.IsEnabled=work.Groups.Length>1;controls.Children.Add(to);Right(row,controls);
   var words=string.Join(" ",cue.Visual.Elements.Where(PublicCueWords).Select(e=>e.Value));
   var text=new TextBlock{Text=words.Length==0?cue.Name:words,FontSize=14,Foreground=Ui.Text,
    TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.Wrap,MaxHeight=58,VerticalAlignment=VerticalAlignment.Center};
   text.ToolTip=text.Text;row.Children.Add(text);return row;
  }

  void Save(){
   ApplyName();
   if(SelectedPart!=null&&string.IsNullOrWhiteSpace(partName.Text))
    throw new InvalidOperationException(T("Enter a part name."));
   if(!ReferenceEquals(m.doc.Library.FirstOrDefault(p=>p.Id==original.Id),original)||
     target!=null&&(m.playlist!=service||m.doc.Playlists.FirstOrDefault(p=>p.Id==service)?.Entries.FirstOrDefault(e=>e.Id==target.Id)!=target))
    throw new InvalidOperationException(T("This song or service changed. Reopen the arrangement before saving."));
   var next=m.doc;
   if(work!=original)next=next with{Library=next.Library.Select(p=>p.Id==original.Id?work:p).ToArray()};
   if(target!=null&&target.ArrangementId!=chosen&&useHere.IsChecked==true){
    var plan=next.Playlists.Single(p=>p.Id==service);
    next=ServicePlanner.WithPlaylist(next,ServicePlanner.EditEntries(plan,[target.Id],e=>e with{ArrangementId=chosen}));
   }
   if(!ReferenceEquals(m.doc,next)){
    // Track the live entry first. A filtered library selection and a different
    // browsing row must never determine the destination of this edit.
    var live=m.engine.Located(m.engine.State.Current);
    var source=m.doc.Playlists.FirstOrDefault(p=>p.Id==service)?.Entries;
    var entry=source?.FirstOrDefault(e=>e.PresentationId==original.Id&&e.Id==live?.Entry)??target;
    OrderShift? shift=null;
    if(entry!=null&&next.Playlists.FirstOrDefault(p=>p.Id==service)?.Entries.FirstOrDefault(e=>e.Id==entry.Id) is Entry after){
     var beforeIds=ServicePlanner.Sequence(original,entry);var afterIds=ServicePlanner.Sequence(work,after);
     var track=entry.ArrangementId is Guid id&&after.ArrangementId==id?origins.GetValueOrDefault(id):null;
     if(track!=null&&(!beforeIds.SequenceEqual(afterIds)||track.Where((origin,index)=>origin!=index).Any()))
      shift=OrderShift.From(service,entry.Id,beforeIds,afterIds,track);
    }
    m.Rebase(next,shift);
    m.state.Text=m.engine.BetweenGroups?T("Live slide held. Next resumes at the cut."):"Saved the parts and order of "+work.Title+".";
   }
   window.Close();
  }
 }
}
