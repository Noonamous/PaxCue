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
 readonly ComboBox orderPick=new(){Width=142,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,4,0)};
 readonly List<(int Group,Button Chip,Brush Edge)> orderCells=[];
 readonly List<Button> orderRemove=[];
 readonly TextBlock orderInfo=Small("",11),heldInfo=Small("",12,Accent);
 Border? orderBar;Button? arrangeButton;Button orderMenu=null!;
 ScrollViewer orderView=null!,groupView=null!;
 Guid orderEntry;bool orderBusy,orderOpen=true;object? orderFor;
 sealed record StripModel(Guid Service,Entry Entry,Presentation Song,Guid[] Order,bool Locked);
 StripModel? stripModel;
 sealed record OrderOffer(StripModel Model,Guid Group,int From);
 Button BuildOrderToggle(){
  var b=Mini("Arrange",()=>{orderOpen=!orderOpen;SyncOrderStrip();},"Show or hide groups and arrangement");
  b.Margin=new Thickness(4,0,3,0);b.Padding=new Thickness(8,0,8,0);b.FontWeight=FontWeights.SemiBold;
  AutomationProperties.SetName(b,"Show or hide arrangement");return arrangeButton=b;
 }
 ScrollViewer OrderRail(StackPanel row,string label){
  var view=new ScrollViewer{Content=row,Background=Brushes.Transparent,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
   VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,Margin=new Thickness(5,3,4,3),PanningMode=PanningMode.HorizontalOnly};
  AutomationProperties.SetName(view,label);
  view.PreviewMouseWheel+=(_,e)=>{if(view.ScrollableWidth<=0)return;view.ScrollToHorizontalOffset(view.HorizontalOffset-e.Delta/2d);e.Handled=true;};
  return view;
 }
 void AddOrderRail(DockPanel row,ScrollViewer view){
  var arrows=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  var left=IconButton("\uE76B","Scroll left",()=>view.ScrollToHorizontalOffset(view.HorizontalOffset-view.ViewportWidth*.75),11);
  var right=IconButton("\uE76C","Scroll right",()=>view.ScrollToHorizontalOffset(view.HorizontalOffset+view.ViewportWidth*.75),11);
  left.Width=right.Width=22;arrows.Children.Add(left);arrows.Children.Add(right);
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
  var block=new StackPanel();var top=new DockPanel{MinHeight=34};var bottom=new DockPanel{MinHeight=35};
  var caption=Small("Groups",12,TextMain);caption.FontWeight=FontWeights.SemiBold;caption.Margin=new Thickness(11,0,7,0);top.Children.Add(caption);
  orderInfo.Margin=new Thickness(6,0,10,0);orderInfo.TextTrimming=TextTrimming.CharacterEllipsis;DockPanel.SetDock(orderInfo,Dock.Right);top.Children.Add(orderInfo);
  top.SizeChanged+=(_,e)=>{orderInfo.MaxWidth=Math.Max(0,e.NewSize.Width*.31);};
  AddOrderRail(top,groupView=OrderRail(groupChoices,"Available groups"));
  block.Children.Add(new Border{Child=top,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1)});
  bottom.Children.Add(orderPick);orderPick.ItemTemplate=NamedTemplate("Name");AutomationProperties.SetName(orderPick,"Song order for this service");
  orderPick.SelectionChanged+=(_,_)=>{
   if(orderBusy||orderPick.SelectedItem is not Arrangement a||stripModel is not {} model)return;
   Attempt(()=>SwitchOrder(model,a.Id==Guid.Empty?null:a.Id));
   if(ReferenceEquals(model,stripModel)){orderBusy=true;try{orderPick.SelectedItem=orderPick.Items.OfType<Arrangement>().FirstOrDefault(x=>x.Id==(model.Entry.ArrangementId??Guid.Empty));}finally{orderBusy=false;}}
  };
  orderMenu=IconButton("\uE712","Arrangement options",()=>{if(orderMenu.ContextMenu is {} menu){menu.PlacementTarget=orderMenu;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;}});
  bottom.Children.Add(orderMenu);AutomationProperties.SetName(orderChips,"Song order");
  AddOrderRail(bottom,orderView=OrderRail(orderChips,"Arrangement sequence"));WireOrderDrop();
  block.Children.Add(bottom);
  orderBar=new Border{Child=block,Background=Ui.Glass,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1)};
  heldInfo.Margin=new Thickness(10,3,8,4);heldInfo.Visibility=Visibility.Collapsed;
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

 Button PartChip(string name,SolidColorBrush tone){
  return new Button{Content=new TextBlock{Text=name,FontSize=12,Foreground=TextMain,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=130},
   Background=tone,BorderBrush=tone,BorderThickness=new Thickness(2),Height=28,MinWidth=34,Padding=new Thickness(8,0,8,1),
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0),ToolTip=name};
 }
 void AddVisit(StripModel m,int at,Studio.Core.Group g){
  var tone=CueTone(ToneOr(g.Color,"#4A4A50"));var chip=PartChip(g.Name,tone);var slot=new Grid{Margin=new Thickness(2,0,2,0)};
  chip.Margin=new Thickness(0);slot.Children.Add(chip);orderChips.Children.Add(slot);orderCells.Add((at,chip,tone));
  AutomationProperties.SetName(chip,$"Go to {g.Name}, part {at+1}");
  chip.Click+=(_,_)=>Attempt(()=>{if(ReferenceEquals(stripModel,m))ScrollToGroup(at);});
  VisitKeys(slot,chip,m,at);
  if(m.Locked){chip.ToolTip=g.Name+"\n"+T("Go to this group");return;}
  chip.Padding=new Thickness(8,0,23,1);
  chip.ToolTip=g.Name+"\n"+T("Click to locate. Drag or press Alt+Left or Alt+Right to move. Delete removes this visit.");
  AutomationProperties.SetHelpText(chip,(string)chip.ToolTip);
  OrderDragSource(chip,new(m,g.Id,at));
  var remove=IconButton("\uE711",$"Remove {g.Name}, part {at+1}",()=>EditOrder(m,at,-1),10);
  remove.Width=23;remove.Height=26;remove.Margin=new Thickness(0,0,1,0);remove.HorizontalAlignment=HorizontalAlignment.Right;
  slot.Children.Add(remove);orderRemove.Add(remove);
  void reveal(){
   bool visible=slot.IsMouseOver||slot.IsKeyboardFocusWithin||slot.AreAnyTouchesOver;
   remove.Opacity=visible?1:0;remove.IsHitTestVisible=visible;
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
  arrangeButton.IsEnabled=available;arrangeButton.Background=available&&orderOpen?Tone("#264365"):Brushes.Transparent;
  arrangeButton.Foreground=available&&orderOpen?Ui.Sky:TextMain;
  AutomationProperties.SetItemStatus(arrangeButton,available&&orderOpen?"Expanded":"Collapsed");
  heldInfo.Text=T("Live slide removed from order. Output held until the next take.");
  heldInfo.Visibility=engine.BetweenGroups&&!engine.State.AudienceBlack?Visibility.Visible:Visibility.Collapsed;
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
  orderInfo.Text=T(locked?"Select an editable service":shared?"Edits make a service copy":entry.ArrangementId==null?"Edits create a new order":"Drag to insert or click to append.");
  AutomationProperties.SetHelpText(orderPick,orderInfo.Text);
  orderInfo.ToolTip=song.Title+"  ·  "+orderInfo.Text;
  orderBusy=true;
  try{
   var saved=new[]{new Arrangement(Guid.Empty,"Master",[])}.Concat(song.Arrangements).ToArray();
   orderPick.ItemsSource=saved;var selected=saved.FirstOrDefault(a=>a.Id==entry.ArrangementId)??saved[0];
   orderPick.SelectedItem=selected;orderPick.ToolTip=song.Title+"  ·  "+selected.Name;orderPick.IsEnabled=!locked;
  }finally{orderBusy=false;}
  orderMenu.IsEnabled=!locked;var menu=orderMenu.ContextMenu=new ContextMenu();
  menu.Items.Add(Item("New arrangement…",()=>NameOrder(m,"New")));menu.Items.Add(Item("Duplicate…",()=>NameOrder(m,"Duplicate")));
  var rename=Item("Rename…",()=>NameOrder(m,"Rename"));rename.IsEnabled=!shared&&entry.ArrangementId!=null;menu.Items.Add(rename);
  menu.Items.Add(new Separator());menu.Items.Add(Item("Groups and arrangements…",()=>{if(OrderValid(m))GroupEditor(m.Song,m.Entry);}));
  groupChoices.Children.Clear();orderChips.Children.Clear();orderCells.Clear();orderRemove.Clear();
  foreach(var group in song.Groups){
   var color=ToneOr(group.Color,"#4A4A50");var b=PartChip(group.Name,CueTone(color));
   b.IsEnabled=!locked;b.BorderBrush=Hush(color,.8);b.BorderThickness=new Thickness(1);b.Tag=new OrderOffer(m,group.Id,-1);
   b.ToolTip=group.Name+"  ·  "+string.Format(T("{0} slides"),group.CueIds.Length)+"\n"+(locked?orderInfo.Text:T("Drag to insert or click to append."));
   GroupKeys(b,groupChoices.Children.Count);
   AutomationProperties.SetHelpText(b,(string)b.ToolTip);
   AutomationProperties.SetName(b,"Append "+group.Name);b.Click+=(_,_)=>Attempt(()=>EditOrder(m,-1,order.Length,group.Id));
   OrderDragSource(b,(OrderOffer)b.Tag);groupChoices.Children.Add(b);
  }
  var parts=song.Groups.ToDictionary(g=>g.Id);
  for(int i=0;i<order.Length;i++)AddVisit(m,i,parts[order[i]]);
  if(order.Length==0)orderChips.Children.Add(Small("Empty order  ·  Drop a group here or select one above",12));
  StyleOrder(engine.State);
 }
 void StyleOrder(Snapshot s){
  var current=engine.Located(s.Current);
  bool on=!s.AudienceBlack&&s.Layers.ContainsKey(Plane.Slide)&&current!=null&&(browsing?current.Presentation==Selected?.Id:current.Entry==orderEntry);
  foreach(var (group,chip,edge) in orderCells){
   var line=on&&current!.GroupIndex==group?Accent:edge;
   if(chip.BorderBrush!=line){chip.BorderBrush=line;AutomationProperties.SetItemStatus(chip,line==Accent?LiveLabel:"");
    if(line==Accent&&!orderView.IsKeyboardFocusWithin&&!orderView.IsMouseOver&&orderView.Shown())chip.BringIntoView();}
  }
 }
}
