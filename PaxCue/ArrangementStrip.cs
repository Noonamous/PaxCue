using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow{
 const string OrderDrag="PresenterStudio/OrderChip"; // chart editor
 const string StripDrag="PaxCue/ServiceOrder";
 readonly StackPanel orderChips=new(){Orientation=Orientation.Horizontal},groupChoices=new(){Orientation=Orientation.Horizontal};
 readonly ComboBox orderPick=new(){Width=130,MinHeight=30,FontSize=13,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0)};
 readonly List<(int Group,Button Chip,Brush Edge)> orderCells=[];
 readonly List<Button> orderRemove=[];
 readonly List<TextBlock> orderLiveMarks=[];
 readonly TextBlock orderInfo=Small("",13,Ui.Text),heldInfo=Small("",13,Accent);
 Border? orderBar;Button? arrangeButton;Button orderMenu=null!;
 ScrollViewer orderView=null!,groupView=null!;
 Guid orderEntry;bool orderBusy,orderOpen=true,compactOrder;object? orderFor;
 sealed record StripModel(Guid Service,Entry Entry,Presentation Song,Guid[] Order,bool Locked);
 StripModel? stripModel;
 sealed record OrderOffer(StripModel Model,Guid Group,int From);
 Button BuildOrderToggle(){
  var b=Mini("Arrange",()=>{orderOpen=!orderOpen;SyncOrderStrip();},"Show or hide groups and arrangement");
  b.Margin=new Thickness(4,0,3,0);b.Padding=new Thickness(10,0,10,0);b.FontWeight=FontWeights.SemiBold;b.MinHeight=30;
  AutomationProperties.SetName(b,"Show or hide arrangement");return arrangeButton=b;
 }
 ScrollViewer OrderRail(StackPanel row,string label){
  var view=new ScrollViewer{Content=row,Background=Brushes.Transparent,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
   VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,Margin=new Thickness(4,2,0,2),PanningMode=PanningMode.HorizontalOnly};
  AutomationProperties.SetName(view,T(label));KeyboardNavigation.SetTabNavigation(row,KeyboardNavigationMode.Once);
  view.PreviewMouseWheel+=(_,e)=>{if(view.ScrollableWidth<=0)return;view.ScrollToHorizontalOffset(view.HorizontalOffset-e.Delta/2d);e.Handled=true;};
  return view;
 }
 void AddOrderRail(DockPanel row,ScrollViewer view){
  var arrows=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  var left=IconButton("\uE76B","Scroll left",()=>view.ScrollToHorizontalOffset(view.HorizontalOffset-view.ViewportWidth*.75),11);
  var right=IconButton("\uE76C","Scroll right",()=>view.ScrollToHorizontalOffset(view.HorizontalOffset+view.ViewportWidth*.75),11);
  left.Width=right.Width=26;arrows.Children.Add(left);arrows.Children.Add(right);
  DockPanel.SetDock(arrows,Dock.Right);row.Children.Add(arrows);row.Children.Add(view);
  arrows.Visibility=Visibility.Collapsed;
  view.ScrollChanged+=(_,_)=>{
   // Include the space taken by the buttons so they disappear when the row fits.
   bool needs=view.ExtentWidth>view.ViewportWidth+(arrows.IsVisible?arrows.ActualWidth:0)+1;
   arrows.Visibility=needs?Visibility.Visible:Visibility.Collapsed;
   left.IsEnabled=view.HorizontalOffset>0;right.IsEnabled=view.HorizontalOffset<view.ScrollableWidth;
  };
 }
 FrameworkElement BuildOrderStrip(){
  var block=new StackPanel{Margin=new Thickness(CardGap,0,CardGap,4)};
  var top=new DockPanel{MinHeight=34};var bottom=new DockPanel{MinHeight=36};
  // The strip edits the chosen service item even after scrolling to another
  // presentation. Name the target beside the controls that will change it.
  orderInfo.FontWeight=FontWeights.SemiBold;orderInfo.Margin=new Thickness(2,0,2,0);
  top.Children.Add(orderInfo);AddOrderRail(top,groupView=OrderRail(groupChoices,"Available groups"));
  block.Children.Add(top);
  var picker=new StackPanel{Orientation=Orientation.Horizontal};
  bottom.Children.Add(picker);picker.Children.Add(orderPick);orderPick.ItemTemplate=NamedTemplate("Name");AutomationProperties.SetName(orderPick,"Song order for this service");
  orderPick.SelectionChanged+=(_,_)=>{
   if(orderBusy||orderPick.SelectedItem is not Arrangement a||stripModel is not {} model)return;
   Attempt(()=>SwitchOrder(model,a.Id==Guid.Empty?null:a.Id));
   if(ReferenceEquals(model,stripModel)){orderBusy=true;try{orderPick.SelectedItem=orderPick.Items.OfType<Arrangement>().FirstOrDefault(x=>x.Id==(model.Entry.ArrangementId??Guid.Empty));}finally{orderBusy=false;}}
  };
  orderMenu=IconButton("\uE712","Arrangement options",()=>{if(orderMenu.ContextMenu is {} menu){menu.PlacementTarget=orderMenu;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;}});
  orderMenu.Width=30;orderMenu.Margin=new Thickness(0);
  picker.Children.Add(orderMenu);AutomationProperties.SetName(orderChips,T("Song order"));
  AddOrderRail(bottom,orderView=OrderRail(orderChips,"Arrangement sequence"));WireOrderDrop();
  void align(double width){
   // A compact desk needs the full lower rail for the song's visits. Put the
   // picker beside the source groups, keeping jump targets in a stable row.
   bool narrow=width<636;
   if(narrow!=compactOrder){
    (compactOrder?top:bottom).Children.Remove(picker);
    (narrow?top:bottom).Children.Insert(0,picker);
    compactOrder=narrow;
    orderView.Margin=new Thickness(narrow?0:4,2,0,2);
   }
   orderPick.Width=Math.Clamp(Math.Floor(width*.21),80,narrow?112:142);
   orderInfo.Width=narrow?double.NaN:orderPick.Width+orderMenu.Width;
   orderInfo.MaxWidth=narrow?Math.Max(80,width*.27):double.PositiveInfinity;
   ShowOrderTarget();
  }
  block.SizeChanged+=(_,e)=>align(e.NewSize.Width);align(640);
  block.Children.Add(bottom);
  orderBar=new Border{Child=block,Background=Ui.Ground};
  heldInfo.Margin=new Thickness(CardGap,2,CardGap,5);heldInfo.Visibility=Visibility.Collapsed;
  heldInfo.TextWrapping=TextWrapping.Wrap;LiveRegions.Region(heldInfo);
  var host=new StackPanel();host.Children.Add(orderBar);host.Children.Add(heldInfo);host.Children.Add(LiveRevisionBar());return FullOnly(host);
 }
 bool OrderValid(StripModel model)=>ReferenceEquals(stripModel,model)&&!model.Locked&&orderOpen&&model.Service==playlist&&!browsing&&OrderEntry()?.Id==model.Entry.Id;
 void ChangeOrder(StripModel model,Workspace next,int[]? origins,int focus=-1){
  if(!OrderValid(model)||ReferenceEquals(next,doc))return;
  var e=next.Playlists.Single(p=>p.Id==playlist).Entries.Single(x=>x.Id==model.Entry.Id);
  var song=next.Library.Single(x=>x.Id==e.PresentationId);
  var shift=OrderShift.From(playlist,e.Id,model.Order,ServicePlanner.Sequence(song,e),origins);
  Rebase(next,shift);
  state.Text=engine.BetweenGroups?"Live slide held. Next resumes at the cut.":"Arrangement updated. Live output unchanged.";
  if(focus>=0&&orderEntry==e.Id){
   if(orderCells.Count>0){var c=orderCells[Math.Min(focus,orderCells.Count-1)].Chip;c.Focus();c.BringIntoView();}
   else groupChoices.Children.OfType<Button>().FirstOrDefault()?.Focus();
  }
 }
 void SwitchOrder(StripModel m,Guid? id){
  if(!OrderValid(m)||id==m.Entry.ArrangementId)return;
  var p=doc.Playlists.Single(x=>x.Id==playlist);
  ChangeOrder(m,ServicePlanner.WithPlaylist(doc,ServicePlanner.EditEntries(p,[m.Entry.Id],e=>e with{ArrangementId=id})),null);
 }
 void NameOrder(StripModel m,string action){
  if(!OrderValid(m))return;
  var current=m.Song.Arrangements.FirstOrDefault(x=>x.Id==m.Entry.ArrangementId);
  bool rename=action=="Rename";if(rename&&current==null)return;
  string seed=rename?current!.Name:action=="Duplicate"?(current?.Name??"Master")+" copy":"New arrangement";
  bool used(string n)=>n.Equals("Master",StringComparison.OrdinalIgnoreCase)||m.Song.Arrangements.Any(x=>(!rename||x.Id!=current?.Id)&&x.Name.Equals(n,StringComparison.OrdinalIgnoreCase));
  string initial=seed;if(!rename)for(int i=2;used(initial);i++)initial=seed+" "+i;
  var answer=Prompt(action+" arrangement",initial,false,action,action=="New"?"Starts in the original group order.":rename?"Rename this saved arrangement.":"Start with a separate copy of the current order.");
  if(answer!=null)SaveOrderName(m,action,answer);
 }
 void SaveOrderName(StripModel m,string action,string answer){
  if(!OrderValid(m))return;
  var name=answer.Trim();if(name.Length==0||name.Length>80)throw new InvalidOperationException("Enter an arrangement name of 1 to 80 characters.");
  var song=doc.Library.Single(p=>p.Id==m.Song.Id);bool rename=action=="Rename";
  var id=rename?m.Entry.ArrangementId??throw new InvalidOperationException("Duplicate Master first."):Guid.NewGuid();
  if(name.Equals("Master",StringComparison.OrdinalIgnoreCase)||song.Arrangements.Any(a=>a.Id!=id&&a.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Choose a different arrangement name.");
  var service=doc.Playlists.Single(p=>p.Id==playlist);
  if(rename&&doc.Playlists.SelectMany(p=>p.Entries).Count(e=>e.ArrangementId==id)>1)throw new InvalidOperationException("Duplicate this shared arrangement to rename it for this service.");
  var ids=action=="New"?song.Groups.Select(g=>g.Id).ToArray():m.Order.ToArray();
  Arrangement[] saved=rename?song.Arrangements.Select(a=>a.Id==id?a with{Name=name}:a).ToArray():[..song.Arrangements,new Arrangement(id,name,ids)];
  var draft=doc with{Library=doc.Library.Select(p=>p.Id==song.Id?p with{Arrangements=saved}:p).ToArray()};
  ChangeOrder(m,ServicePlanner.WithPlaylist(draft,ServicePlanner.EditEntries(service,[m.Entry.Id],e=>e with{ArrangementId=id})),null);
 }
 void EditOrder(StripModel model,int from,int gap,Guid? insert=null){
  if(!OrderValid(model))return;
  var order=model.Order.ToList();var origins=Enumerable.Range(0,order.Count).ToList();
  if(gap>order.Count||gap< -1||from< -1||from>=order.Count)return;
  Guid? group=insert;
  if(from>=0){
   group=order[from];order.RemoveAt(from);origins.RemoveAt(from);
   if(from<gap)gap--;
  }
  if(gap>=0&&group.HasValue){order.Insert(gap,group.Value);origins.Insert(gap,from);}
  if(order.SequenceEqual(model.Order))return;
  var next=ServicePlanner.SetSequence(doc,model.Service,model.Entry.Id,order.ToArray(),inline:true);
  ChangeOrder(model,next,origins.ToArray(),gap<0?from:gap);
 }
 void OrderDragSource(Button b,OrderOffer payload){
  Point? down=null;
  b.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(b);
  b.PreviewMouseLeftButtonUp+=(_,_)=>down=null;
  b.PreviewMouseMove+=(_,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed||down is not Point start||!DragDistance(start,e.GetPosition(b))||!OrderValid(payload.Model))return;
   down=null;e.Handled=true;b.ReleaseMouseCapture();
   try{DragGhost.Run(b,b,new DataObject(StripDrag,payload),payload.From<0?DragDropEffects.Copy:DragDropEffects.Move);}
   finally{EndOrderDrag();}
  };
 }
 int OrderGap(double x){
  foreach(var (index,chip,_) in orderCells){
   var slot=(FrameworkElement)chip.Parent;
   if(x<slot.TranslatePoint(new Point(slot.ActualWidth/2,0),orderChips).X)return index;
  }
  return orderCells.Count;
 }
 DispatcherTimer? orderPan;int panDirection;
 void EndOrderDrag(){orderPan?.Stop();panDirection=0;DropMark.Clear();}
 void MarkOrderGap(int gap){
  if(orderCells.Count==0){DropMark.Show(orderView,DropSide.Whole);return;}
  DropMark.Show((FrameworkElement)orderCells[Math.Min(gap,orderCells.Count-1)].Chip.Parent,gap==orderCells.Count?DropSide.Right:DropSide.Left);
 }
 void AcceptOrderDrop(OrderOffer offer,double x){
  if(!OrderValid(offer.Model))return;
  int gap=OrderGap(x);EditOrder(offer.Model,offer.From,gap,offer.Group);
 }
 void WireOrderDrop(){
  orderView.AllowDrop=true;
  orderPan=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
  orderPan.Tick+=(_,_)=>{
   if(!orderView.IsVisible){EndOrderDrag();return;}
   orderView.ScrollToHorizontalOffset(orderView.HorizontalOffset+panDirection*12);
  };
  void route(DragEventArgs e,bool drop){
   e.Handled=true;e.Effects=DragDropEffects.None;
   if(!e.Data.GetDataPresent(StripDrag,false)||e.Data.GetData(StripDrag,false) is not OrderOffer offer||!OrderValid(offer.Model)){EndOrderDrag();return;}
   var x=e.GetPosition(orderChips).X;
   e.Effects=offer.From<0?DragDropEffects.Copy:DragDropEffects.Move;
   if(drop){EndOrderDrag();Attempt(()=>AcceptOrderDrop(offer,x));return;}
   double edge=e.GetPosition(orderView).X;
   panDirection=edge<20?-1:edge>orderView.ActualWidth-20?1:0;
   if(panDirection==0)orderPan.Stop();else orderPan.Start();
   MarkOrderGap(OrderGap(x));
  }
  orderView.PreviewDragOver+=(_,e)=>route(e,false);
  orderView.PreviewDragLeave+=(_,_)=>EndOrderDrag();
  orderView.PreviewDrop+=(_,e)=>route(e,true);
 }

 Button PartChip(Studio.Core.Group g,bool source){
  var fill=ToneOr(g.Color,"#4A4A50");var ink=CueInk(fill);
  var label=new TextBlock{Text=g.Name,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=138,
    VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold,Foreground=source?Ui.Text:ink};
  var face=new StackPanel{Orientation=Orientation.Horizontal};
  if(source){
   // The add control and each visit use the very same brush as the slide name.
   face.Children.Add(new Border{Background=fill,Width=18,Height=18,CornerRadius=new CornerRadius(5),
    Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Center,Child=Icon("\uE710",11,ink)});
  }
  face.Children.Add(label);
  return new Button{Content=face,Background=source?Brushes.Transparent:fill,Foreground=source?Ui.Text:ink,
    BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(source?1:2),Height=30,MinHeight=30,
    Padding=new Thickness(7,0,7,1),VerticalAlignment=VerticalAlignment.Center,
    Margin=new Thickness(0,0,4,0),ToolTip=g.Name};
 }
 void AddVisit(StripModel m,int at,Studio.Core.Group g){
  var chip=PartChip(g,false);var slot=new Grid{Margin=new Thickness(2,0,2,0)};
  chip.Margin=new Thickness(0);slot.Children.Add(chip);orderChips.Children.Add(slot);
  orderCells.Add((at,chip,Brushes.Transparent));
  var marker=Icon("\uE768",11,chip.Foreground);
  marker.IsHitTestVisible=false;marker.HorizontalAlignment=HorizontalAlignment.Right;
  marker.Margin=new Thickness(0,0,6,0);marker.Visibility=Visibility.Collapsed;
  slot.Children.Add(marker);orderLiveMarks.Add(marker);
  chip.Padding=new Thickness(8,0,22,1);
  AutomationProperties.SetName(chip,$"Go to {g.Name}, part {at+1}");
  chip.Click+=(_,_)=>Attempt(()=>{if(ReferenceEquals(stripModel,m))ScrollToGroup(at);});
  VisitKeys(slot,chip,m,at);
  if(m.Locked){chip.ToolTip=g.Name+"\n"+T("Go to this group");return;}
  chip.ToolTip=g.Name+"\n"+T("Click to locate. Drag or press Alt+Left or Alt+Right to move. Delete removes this visit.");
  AutomationProperties.SetHelpText(chip,(string)chip.ToolTip);
  OrderDragSource(chip,new(m,g.Id,at));
  var remove=IconButton("\uE711",$"Remove {g.Name}, part {at+1}",()=>EditOrder(m,at,-1),10);
  if(remove.Content is TextBlock glyph)glyph.Foreground=chip.Foreground;
  remove.Foreground=chip.Foreground;
  remove.Width=23;remove.Height=26;remove.MinHeight=26;remove.Margin=new Thickness(0,0,1,0);
  remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Center;remove.IsTabStop=false;
  slot.Children.Add(remove);orderRemove.Add(remove);
  void reveal(){
   bool visible=slot.IsMouseOver||slot.IsKeyboardFocusWithin||slot.AreAnyTouchesOver;
   remove.Opacity=visible?1:0;remove.IsHitTestVisible=visible;
   marker.Opacity=visible?0:1;
  }
  slot.MouseEnter+=(_,_)=>reveal();slot.MouseLeave+=(_,_)=>reveal();slot.IsKeyboardFocusWithinChanged+=(_,_)=>reveal();slot.TouchEnter+=(_,_)=>reveal();slot.TouchLeave+=(_,_)=>reveal();reveal();
  var menu=chip.ContextMenu=new ContextMenu();
  menu.Items.Add(Item("Repeat "+g.Name,()=>EditOrder(m,-1,at+1,g.Id)));
  var left=Item("Move left",()=>EditOrder(m,at,at-1));left.IsEnabled=at>0;menu.Items.Add(left);
  var right=Item("Move right",()=>EditOrder(m,at,at+2));right.IsEnabled=at+1<m.Order.Length;menu.Items.Add(right);
  foreach(var (caption,gap) in new[]{("Insert before this",at),("Add after this",at+1)}){
   var sub=Sub(caption,[]);menu.Items.Add(sub);
   menu.Opened+=(_,_)=>{sub.Items.Clear();foreach(var group in m.Song.Groups)sub.Items.Add(Item(group.Name,()=>EditOrder(m,-1,gap,group.Id)));};
   menu.Closed+=(_,_)=>sub.Items.Clear();
  }
  menu.Items.Add(new Separator());menu.Items.Add(Item("Remove from this service",()=>EditOrder(m,at,-1)));
 }
 void SyncOrderStrip(){
  if(orderBar==null||arrangeButton==null)return;
  var entry=OrderEntry();var song=browsing?Selected:doc.Library.FirstOrDefault(p=>p.Id==entry?.PresentationId);
  bool available=song!=null&&song.Groups.Length>0&&(browsing||entry!=null);
  arrangeButton.IsEnabled=available;arrangeButton.Background=available&&orderOpen?Ui.Blue:Brushes.Transparent;
  arrangeButton.Foreground=available&&orderOpen?Ui.Sky:TextMain;
  AutomationProperties.SetItemStatus(arrangeButton,available&&orderOpen?"Expanded":"Collapsed");
  bool held=engine.BetweenGroups&&!engine.State.AudienceBlack;
  heldInfo.Visibility=held?Visibility.Visible:Visibility.Collapsed;
  heldInfo.Text=held?T("Live slide removed from order. Output held until the next take."):"";
  SyncLiveRevision();
  orderBar.Visibility=available&&orderOpen?Visibility.Visible:Visibility.Collapsed;
  if(!orderOpen||!available||song==null){ClearOrderLocation();stripModel=null;orderFor=null;return;}
  bool locked=entry==null||!string.IsNullOrWhiteSpace(doc.Playlists.First(p=>p.Id==playlist).SmartQuery);
  var key=(song.Id,song.Title,song.Groups,song.Arrangements,entry,browsing,playlist,locked,doc.Playlists);
  if(key.Equals(orderFor)){StyleOrder(engine.State);return;}
  ClearOrderLocation();orderFor=key;
  if(orderEntry!=entry?.Id){groupView.ScrollToLeftEnd();orderView.ScrollToLeftEnd();}
  orderEntry=entry?.Id??Guid.Empty;
  entry??=new Entry(song.Id,song.Id,song.Arrangements.FirstOrDefault()?.Id);
  var order=ServicePlanner.Sequence(song,entry);var m=stripModel=new StripModel(playlist,entry,song,order,locked);
  bool shared=entry.ArrangementId is Guid id&&doc.Playlists.SelectMany(p=>p.Entries).Count(e=>e.ArrangementId==id)>1;
  string hint=T(locked?"Select an editable service":shared?"Edits make a service copy":entry.ArrangementId==null?
    "Edits create a new order":"Drag to insert or click to append.");
  FindOrderHeading();orderInfo.ToolTip=song.Title+"\n"+hint;
  AutomationProperties.SetHelpText(orderInfo,hint);AutomationProperties.SetHelpText(orderPick,hint);
  orderBusy=true;
  try{
   var saved=new[]{new Arrangement(Guid.Empty,"Master",[])}.Concat(song.Arrangements).ToArray();
   orderPick.ItemsSource=saved;var selected=saved.FirstOrDefault(a=>a.Id==entry.ArrangementId)??saved[0];
   orderPick.SelectedItem=selected;orderPick.ToolTip=song.Title+"\n"+selected.Name+"\n"+hint;orderPick.IsEnabled=!locked;
   ToolTipService.SetShowOnDisabled(orderPick,true);
  }finally{orderBusy=false;}
  orderMenu.IsEnabled=!locked;var menu=orderMenu.ContextMenu=new ContextMenu();
  menu.Items.Add(Item("New arrangement…",()=>NameOrder(m,"New")));menu.Items.Add(Item("Duplicate…",()=>NameOrder(m,"Duplicate")));
  var rename=Item("Rename…",()=>NameOrder(m,"Rename"));rename.IsEnabled=!shared&&entry.ArrangementId!=null;menu.Items.Add(rename);
  menu.Items.Add(new Separator());menu.Items.Add(Item("Groups and arrangements…",()=>{if(OrderValid(m))GroupEditor(m.Song,m.Entry);}));
  groupChoices.Children.Clear();orderChips.Children.Clear();orderCells.Clear();orderRemove.Clear();orderLiveMarks.Clear();
  foreach(var group in song.Groups){
   int sourceIndex=groupChoices.Children.Count;
   var b=PartChip(group,true);b.IsEnabled=!locked;b.Tag=new OrderOffer(m,group.Id,-1);
   b.ToolTip=group.Name+"\n"+(locked?hint:T("Drag to insert or click to append."));
   AutomationProperties.SetHelpText(b,(string)b.ToolTip);
   GroupKeys(b,sourceIndex);
   AutomationProperties.SetName(b,"Append "+group.Name);b.Click+=(_,_)=>Attempt(()=>EditOrder(m,-1,order.Length,group.Id));
   OrderDragSource(b,(OrderOffer)b.Tag);groupChoices.Children.Add(b);
  }
  var parts=song.Groups.ToDictionary(g=>g.Id);
  for(int i=0;i<order.Length;i++)AddVisit(m,i,parts[order[i]]);
  if(order.Length==0)orderChips.Children.Add(Small(locked?"Empty order":"Drop a group here",13));
  StyleOrder(engine.State);
 }
 void FindOrderHeading(){
  chosenOrderHeading=stripModel==null?null:cueHeadings.FirstOrDefault(h=>
    h.Index<engine.Sequence.Count&&engine.Sequence[h.Index].Entry==stripModel.Entry.Id)?.Header;
  ShowOrderTarget();
 }
 void ShowOrderTarget(){
  if(stripModel is not {} model||cueScroll==null)return;
  // When the matching heading immediately follows the order strip, one song
  // name is enough. Once it scrolls away, keep the editing target explicit.
  double y=chosenOrderHeading==null?double.NaN:VisualTreeHelper.GetOffset(chosenOrderHeading).Y-cueScroll.VerticalOffset;
  bool immediate=y is >=-10 and <55&&chosenOrderHeading?.ActualHeight>0;
  string target=immediate?T("Groups"):model.Song.Title;
  if(orderInfo.Text!=target)orderInfo.Text=target;
  var show=compactOrder&&immediate?Visibility.Collapsed:Visibility.Visible;
  if(orderInfo.Visibility!=show)orderInfo.Visibility=show;
 }
 void StyleOrder(Snapshot s){
  var current=engine.Located(s.Current);
  bool on=!s.AudienceBlack&&s.Layers.ContainsKey(Plane.Slide)&&current!=null&&(browsing?current.Presentation==Selected?.Id:current.Entry==orderEntry);
  foreach(var (group,chip,edge) in orderCells){
   bool live=on&&current!.GroupIndex==group;
   var line=live?Accent:edge;if(chip.BorderBrush==line)continue;
   chip.BorderBrush=line;
   orderLiveMarks[group].Visibility=live?Visibility.Visible:Visibility.Collapsed;
   AutomationProperties.SetItemStatus(chip,live?LiveLabel:"");
   if(live&&!orderView.IsKeyboardFocusWithin&&!orderView.IsMouseOver&&orderView.Shown())chip.BringIntoView();
  }
 }
}
