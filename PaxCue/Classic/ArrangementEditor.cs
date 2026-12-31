using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Parts of a song on the left, the order they are sung in on the right. Works on a private copy:
// Cancel leaves the song alone and Save is one undo step.
public partial class MainWindow{
 Window? arrangementWindow,screensWindow;
 static readonly string[] PartColors=["#3F7CAC","#B0514F","#8067A8","#4B8C6B","#C98B3C","#2B9CBA","#B0508F","#6E7278"];
 Window Sheet(string title,UIElement content,double width,double height){
  var w=new Window{Title=T(title),Owner=this,Width=width,Height=Math.Min(height,SystemParameters.WorkArea.Height),MinWidth=Math.Min(width,680),MinHeight=440,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Resources=Resources,Content=content};WindowFrame.Dress(w);
  w.PreviewKeyDown+=(_,e)=>{var key=e.Key==Key.System?e.SystemKey:e.Key;if(key is Key.F8 or Key.F9 or Key.F10)e.Handled=DispatchOperatorKey(key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);else if(key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})){w.Close();e.Handled=true;}};return w;
 }
 void Present(Window w){if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();}
 void GroupEditor(){
  if(Selected is not Presentation original)return;
  var entry=!browsing&&library.Visibility!=Visibility.Visible&&OrderEntry() is Entry row&&row.PresentationId==original.Id?row:null;
  GroupEditor(original,entry);
 }
 void GroupEditor(Presentation original,Entry? entry){
  if(arrangementWindow is {} open){open.Activate();return;}
  bool unchanged()=>ReferenceEquals(doc.Library.FirstOrDefault(p=>p.Id==original.Id),original);
  if(!unchanged())throw new InvalidOperationException(T("This presentation changed. Reopen its arrangement."));
  var work=original;int part=0,at=-1;
  // Null on a real service entry means Master, even when other orders exist.
  Guid? chosen=entry==null?original.Arrangements.FirstOrDefault()?.Id:entry.ArrangementId;bool drawing=false;
  var dock=new DockPanel{Margin=new Thickness(20)};var w=Sheet(T("Parts and order")+" ("+original.Title+")",dock,940,660);arrangementWindow=w;w.Closed+=(_,_)=>arrangementWindow=null;
  var bottom=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(bottom,Dock.Bottom);dock.Children.Add(bottom);var actions=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(actions,Dock.Right);bottom.Children.Add(actions);var status=new TextBlock{Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,12,0)};bottom.Children.Add(status);
  void say(string s,bool warn=false){status.Text=s;status.Foreground=warn?Warn:TextMuted;}
  Button act(string label,Action run,string? tip=null)=>Mini(label,()=>{try{run();}catch(Exception e) when(e is InvalidDataException or InvalidOperationException or ArgumentException){say(e.Message,true);}},tip);
  Button icon(string glyph,string name,Action run)=>IconButton(glyph,name,()=>{try{run();}catch(Exception e) when(e is InvalidDataException or InvalidOperationException){say(e.Message,true);}},11);
  var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(330)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(24)});grid.ColumnDefinitions.Add(new());dock.Children.Add(grid);
  TextBlock heading(string s)=>new(){Text=T(s),FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
  var left=new DockPanel();grid.Children.Add(left);var leftHead=new DockPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(leftHead,Dock.Top);left.Children.Add(leftHead);Action redraw=()=>{};var newPart=act("New part",()=>{work=work with{Groups=[..work.Groups,new(Guid.NewGuid(),"New part",PartColors[work.Groups.Length%PartColors.Length],[])]};part=work.Groups.Length-1;redraw();});DockPanel.SetDock(newPart,Dock.Right);leftHead.Children.Add(newPart);leftHead.Children.Add(heading("Parts"));
  var details=new StackPanel{Margin=new Thickness(0,10,0,0)};var detailScroll=new ScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=290};
  left.SizeChanged+=(_,e)=>{if(e.HeightChanged)detailScroll.MaxHeight=Math.Max(110,e.NewSize.Height*.56);};
  DockPanel.SetDock(detailScroll,Dock.Bottom);left.Children.Add(detailScroll);var parts=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};AutomationProperties.SetName(parts,"Song parts");left.Children.Add(parts);
  var right=new DockPanel();Grid.SetColumn(right,2);grid.Children.Add(right);var rightHead=new DockPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(rightHead,Dock.Top);right.Children.Add(rightHead);var orderTools=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(orderTools,Dock.Right);rightHead.Children.Add(orderTools);rightHead.Children.Add(heading("Song order"));
  var pickRow=new DockPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(pickRow,Dock.Top);right.Children.Add(pickRow);var pick=new ComboBox{Width=190,ItemTemplate=NamedTemplate("Name"),Margin=new Thickness(0,0,8,0)};AutomationProperties.SetName(pick,"Saved song orders");pickRow.Children.Add(pick);var title=new TextBox{ToolTip=T("Song order name")};AutomationProperties.SetName(title,"Song order name");pickRow.Children.Add(title);
  var moves=new WrapPanel{Margin=new Thickness(0,8,0,0)};DockPanel.SetDock(moves,Dock.Bottom);right.Children.Add(moves);var chips=new WrapPanel();var empty=Note("");right.Children.Add(new Border{Background=Base,CornerRadius=new CornerRadius(4),Padding=new Thickness(8),Child=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Content=new StackPanel{Children={chips,empty}}}});
  Arrangement? current()=>work.Arrangements.FirstOrDefault(a=>a.Id==chosen);
  void keep(Arrangement a)=>work=work with{Arrangements=work.Arrangements.Any(x=>x.Id==a.Id)?work.Arrangements.Select(x=>x.Id==a.Id?a:x).ToArray():[..work.Arrangements,a]};
  void make(string name,Guid[] order){var n=name;int k=2;while(work.Arrangements.Any(a=>a.Name.Equals(n,StringComparison.OrdinalIgnoreCase)))n=name+" "+k++;var a=new Arrangement(Guid.NewGuid(),n,order);keep(a);chosen=a.Id;at=-1;draw();}
  Guid[] order()=>current()?.GroupIds??work.Groups.Select(g=>g.Id).ToArray();
  // Changing the written order starts a saved one, so the parts themselves never move.
  void set(IEnumerable<Guid> next,int select){var ids=next.ToArray();if(current() is Arrangement a)keep(a with{GroupIds=ids});else{make("Song order",ids);}at=Math.Clamp(select,-1,ids.Length-1);draw();}
  void move(int from,int to){var x=order().ToList();if(from<0||to<0||from>=x.Count||to>=x.Count||from==to)return;var id=x[from];x.RemoveAt(from);x.Insert(to,id);set(x,to);}
  void addPart(Guid id){var x=order().ToList();int where=at<0?x.Count:at+1;x.Insert(where,id);set(x,where);}
  void remove(){if(at<0)return;var x=order().ToList();if(x.Count==1)throw new InvalidOperationException("A song order needs at least one part.");x.RemoveAt(at);set(x,Math.Min(at,x.Count-1));}
  void edit(Func<Group,Group> change){int i=part;work=work with{Groups=work.Groups.Select((g,n)=>n==i?change(g):g).ToArray()};draw();}
  void draw(){
   drawing=true;var by=work.Groups.ToDictionary(g=>g.Id);var cues=work.Cues.ToDictionary(c=>c.Id);part=Math.Clamp(part,0,Math.Max(0,work.Groups.Length-1));
   parts.Items.Clear();foreach(var g in work.Groups){var row=new DockPanel{MinHeight=26};var strip=new Border{Width=9,Height=9,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center,Background=ToneOr(g.Color,"#4A4A50"),Margin=new Thickness(0,0,10,0)};DockPanel.SetDock(strip,Dock.Left);row.Children.Add(strip);var add=icon("\uE710","Add "+g.Name+" to the order",()=>addPart(g.Id));DockPanel.SetDock(add,Dock.Right);row.Children.Add(add);var n=Small(g.CueIds.Length==1?"1 slide":g.CueIds.Length+" slides",11);DockPanel.SetDock(n,Dock.Right);row.Children.Add(n);row.Children.Add(Small(g.Name,13,TextMain));var item=new ListBoxItem{Content=row};AutomationProperties.SetName(item,g.Name);parts.Items.Add(item);}
   parts.SelectedIndex=work.Groups.Length==0?-1:part;details.Children.Clear();
   if(work.Groups.Length>0){var g=work.Groups[part];var name=new TextBox{Text=g.Name};AutomationProperties.SetName(name,"Part name");name.LostKeyboardFocus+=(_,_)=>{if(name.Text.Trim()!=""&&name.Text.Trim()!=work.Groups.FirstOrDefault(x=>x.Id==g.Id)?.Name){work=work with{Groups=work.Groups.Select(x=>x.Id==g.Id?x with{Name=name.Text.Trim()}:x).ToArray()};Dispatcher.BeginInvoke(draw);}};details.Children.Add(name);
    var colors=new WrapPanel{Margin=new Thickness(0,8,0,8)};foreach(var c in PartColors){var b=new Button{Width=26,Height=26,MinHeight=26,Padding=new Thickness(0),ToolTip=c,Margin=new Thickness(0,0,6,0),Background=Tone(c),BorderThickness=new Thickness(2),BorderBrush=c.Equals(g.Color,StringComparison.OrdinalIgnoreCase)?Brushes.White:Tone(c)};AutomationProperties.SetName(b,"Part color "+c);b.Click+=(_,_)=>edit(x=>x with{Color=c});colors.Children.Add(b);}details.Children.Add(colors);
    for(int i=0;i<g.CueIds.Length;i++){int k=i;var c=cues[g.CueIds[i]];var row=new DockPanel{Background=Rail,Margin=new Thickness(0,0,0,2)};var tools=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(tools,Dock.Right);row.Children.Add(tools);var up=icon("\uE70E","Move "+c.Name+" up",()=>edit(x=>{var ids=x.CueIds.ToArray();(ids[k-1],ids[k])=(ids[k],ids[k-1]);return x with{CueIds=ids};}));up.IsEnabled=k>0;tools.Children.Add(up);
     var to=MenuButton("\uE8DE","Move "+c.Name+" to another part",work.Groups.Where(x=>x.Id!=g.Id).Select<Group,(string Label,Action? Run)>(x=>(x.Name,(Action?)(()=>{work=work with{Groups=work.Groups.Select(y=>y.Id==g.Id?y with{CueIds=y.CueIds.Where((_,n)=>n!=k).ToArray()}:y.Id==x.Id?y with{CueIds=[..y.CueIds,c.Id]}:y).ToArray()};draw();}))).ToArray());to.IsEnabled=work.Groups.Length>1;tools.Children.Add(to);
     var words=Small(string.Join("  ",c.Visual.Elements.Where(PublicCueWords).Select(e=>e.Value.Replace("\r","").Replace("\n","  "))) is {Length:>0} t?t:c.Name,12,TextMain);words.Margin=new Thickness(8,0,4,0);words.ToolTip=words.Text;row.Children.Add(words);details.Children.Add(row);}
    var loose=work.Cues.Where(c=>!work.Groups.Any(x=>x.CueIds.Contains(c.Id))).ToArray();foreach(var c in loose)details.Children.Add(act("Add unused slide: "+c.Name,()=>edit(x=>x with{CueIds=[..x.CueIds,c.Id]})));
    var drop=act("Delete part",()=>{if(work.Arrangements.Any(a=>a.GroupIds.Contains(g.Id)))throw new InvalidOperationException($"{g.Name} is still used in a song order. Remove it there first.");if(g.CueIds.Any(id=>!work.Groups.Any(x=>x.Id!=g.Id&&x.CueIds.Contains(id))))throw new InvalidOperationException($"Move the slides in {g.Name} to another part first, so no slide is lost.");work=work with{Groups=work.Groups.Where(x=>x.Id!=g.Id).ToArray()};draw();});drop.HorizontalAlignment=HorizontalAlignment.Left;drop.Margin=new Thickness(0,8,0,0);details.Children.Add(drop);}
   var options=new[]{new Arrangement(Guid.Empty,"As written",[])}.Concat(work.Arrangements).ToArray();pick.ItemsSource=options;pick.SelectedItem=options.FirstOrDefault(a=>a.Id==chosen)??options[0];title.Text=current()?.Name??"As written";title.Visibility=current()==null?Visibility.Collapsed:Visibility.Visible;
   chips.Children.Clear();var ids=order();at=Math.Min(at,ids.Length-1);for(int i=0;i<ids.Length;i++){int k=i;var g=by[ids[i]];var face=new TextBlock{Text=g.Name,FontSize=13,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    var chip=new Button{Content=face,Margin=new Thickness(0,0,6,6),Padding=new Thickness(12,6,12,6),AllowDrop=true,Background=CueTone(ToneOr(g.Color,"#4A4A50")),BorderBrush=k==at?FocusBlue:Brushes.Transparent,ToolTip="Drag to move. Alt+Left and Alt+Right also move it, Delete removes it."};AutomationProperties.SetName(chip,$"{k+1}. {g.Name}");Point down=default;
    chip.Click+=(_,_)=>{at=k;draw();(chips.Children[k] as Button)?.Focus();};chip.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(chip);chip.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed)return;var d=e.GetPosition(chip)-down;if(Math.Abs(d.X)<6&&Math.Abs(d.Y)<6)return;DragGhost.Run(chip,chip,new DataObject("presenter-part",k),DragDropEffects.Move);e.Handled=true;};
    chip.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("presenter-part")?DragDropEffects.Move:DragDropEffects.None;if(e.Data.GetData("presenter-part") is int from&&from!=k)DropMark.Show(chip,from<k?DropSide.Right:DropSide.Left);else DropMark.Clear();e.Handled=true;};chip.DragLeave+=(_,_)=>DropMark.Clear();chip.Drop+=(_,e)=>{DropMark.Clear();if(e.Data.GetData("presenter-part") is int from){e.Handled=true;Dispatcher.BeginInvoke(()=>move(from,k));}};
    chip.PreviewKeyDown+=(_,e)=>{var key=e.Key==Key.System?e.SystemKey:e.Key;int dir=key==Key.Left?-1:key==Key.Right?1:0;if(dir!=0&&Keyboard.Modifiers==ModifierKeys.Alt){move(k,k+dir);e.Handled=true;}else if(key==Key.Delete){at=k;try{remove();}catch(InvalidOperationException x){say(x.Message,true);}e.Handled=true;}else return;if(at>=0&&at<chips.Children.Count)(chips.Children[at] as Button)?.Focus();};chips.Children.Add(chip);}
   empty.Text=ids.Length==0?"This song has no parts yet. Choose New part to start.":"";foreach(var b in moves.Children.OfType<Button>()){
    var name=AutomationProperties.GetName(b);
    b.IsEnabled=at>=0&&name switch{"Move left"=>at>0,"Move right"=>at+1<ids.Length,"Remove"=>ids.Length>1,_=>true};
   }
   say($"{ids.Sum(id=>by[id].CueIds.Length)} slides in this order"+(current()==null?".  Changing it saves a new song order.":"."));drawing=false;
  }
  redraw=draw;orderTools.Children.Add(act("New",()=>make("Song order",work.Groups.Select(g=>g.Id).ToArray())));orderTools.Children.Add(act("Duplicate",()=>make((current()?.Name??"Song order")+" copy",order())));
  orderTools.Children.Add(act("Delete",()=>{if(current() is not Arrangement a)throw new InvalidOperationException("The written order always stays available.");int used=doc.Playlists.Count(p=>p.Entries.Any(e=>e.ArrangementId==a.Id));if(used>0)throw new InvalidOperationException($"{a.Name} is used by {used} service{(used==1?"":"s")}. Choose another order there first.");work=work with{Arrangements=work.Arrangements.Where(x=>x.Id!=a.Id).ToArray()};chosen=work.Arrangements.FirstOrDefault()?.Id;at=-1;draw();}));
  moves.Children.Add(act("Move left",()=>move(at,at-1)));moves.Children.Add(act("Move right",()=>move(at,at+1)));moves.Children.Add(act("Repeat",()=>addPart(order()[at])));moves.Children.Add(act("Remove",remove));
  parts.SelectionChanged+=(_,_)=>{if(!drawing&&parts.SelectedIndex>=0&&parts.SelectedIndex!=part){part=parts.SelectedIndex;Dispatcher.BeginInvoke(draw);}};pick.SelectionChanged+=(_,_)=>{if(!drawing&&pick.SelectedItem is Arrangement a){chosen=a.Id==Guid.Empty?null:a.Id;at=-1;draw();}};title.TextChanged+=(_,_)=>{if(!drawing&&current() is Arrangement a&&title.Text.Trim()!="")keep(a with{Name=title.Text.Trim()});};
  actions.Children.Add(Mini("Cancel",w.Close));actions.Children.Add(Primary(act("Save song order",()=>{if(work!=original){if(!unchanged())throw new InvalidOperationException(T("This presentation changed. Reopen its arrangement."));Replace(work);state.Text="Saved the parts and order of "+work.Title+".";}w.Close();})));draw();Present(w);
 }
 // Everything about screens in one place: what is open, what is connected, and the saved setups.
 void OpenSavedScreen(DisplayProfile p){
  if(!p.Enabled)throw new InvalidOperationException("Enable the profile before opening");
  var screen=p.Device==""?null:ConnectedScreens.SingleOrDefault(s=>!s.Primary&&s.DeviceName==p.Device);
  if(p.Device!=""&&screen==null)throw new InvalidOperationException("Assigned monitor not available");
  if(screen!=null&&destinations.Values.Contains(screen.DeviceName))throw new InvalidOperationException("Monitor already assigned");
  var mask=p.Look==null?null:(Plane?)doc.Looks.FirstOrDefault(l=>l.Name==p.Look)?.For(p.Id);if(p.Look!=null&&mask==null)throw new InvalidOperationException("Missing look preset");
  OpenOutput(p.Stage,screen,mask,p);
 }
 void ScreensPanel(){
  var dock=new DockPanel{Margin=new Thickness(20,14,14,12)};var w=Sheet("Screens",dock,740,652);screensWindow=w;w.Closed+=(_,_)=>screensWindow=null;
  var status=new TextBlock{Foreground=Warn,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
  LiveRegions.Region(status,System.Windows.Automation.AutomationLiveSetting.Assertive);
  var foot=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(foot,Dock.Bottom);dock.Children.Add(foot);
  var close=Mini("Done",w.Close);DockPanel.SetDock(close,Dock.Right);foot.Children.Add(close);foot.Children.Add(status);
  var list=new StackPanel{Margin=new Thickness(0,0,8,0)};
  dock.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false});
  Button act(string label,Action run,string? tip=null)=>Mini(label,()=>{
   try{run();status.Text="";}catch(Exception e) when(e is InvalidOperationException or InvalidDataException or ArgumentException){status.Text=e.Message;return;}
   if(screensWindow==w)draw();
  },tip);
  void next(Action action){w.Close();action();}
  static string friendly(string device)=>T("Display")+" "+device.Replace(@"\\.\DISPLAY","");
  void heading(string name,params Button[] commands){
   var h=new DockPanel{Margin=new Thickness(0,list.Children.Count==0?0:14,0,6)};
   var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(tools,Dock.Right);
   foreach(var b in commands)tools.Children.Add(b);h.Children.Add(tools);
   h.Children.Add(new TextBlock{Text=T(name),FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
   list.Children.Add(h);
  }
  void row(string name,string detail,string state,Brush ink,params Button[] buttons){
   var line=new DockPanel{Margin=new Thickness(0,0,0,2),Background=Ui.Shade};
   var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,0,4,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(tools,Dock.Right);
   foreach(var b in buttons){b.Margin=new Thickness(0,0,5,0);tools.Children.Add(b);}
   line.Children.Add(tools);
   if(state.Length>0){var signal=Small(state,12,ink);signal.Margin=new Thickness(6,0,6,0);DockPanel.SetDock(signal,Dock.Right);line.Children.Add(signal);}
   var words=new StackPanel{Margin=new Thickness(10,7,6,7),VerticalAlignment=VerticalAlignment.Center};
   words.Children.Add(new TextBlock{Text=name,ToolTip=name,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=TextMain,TextTrimming=TextTrimming.CharacterEllipsis});
   if(detail!="")words.Children.Add(new TextBlock{Text=detail,FontSize=12,TextWrapping=TextWrapping.Wrap,Foreground=TextMuted,Margin=new Thickness(0,2,0,0)});
   line.Children.Add(words);list.Children.Add(line);
  }
  void draw(){
   var saved=doc.Displays??[];list.Children.Clear();
   if(outputs.Count>0){
    var listTools=new List<Button>();
    if(outputs.Count>1){bool all=outputs.Values.All(x=>x.Off);listTools.Add(act(all?"Turn every picture on":"Turn every picture off",()=>{foreach(var o in outputs.Keys.ToArray())if(outputs[o].Off==all)ToggleScreen(o);}));}
    heading("Open now",listTools.ToArray());
    foreach(var o in outputs.Keys.ToArray()){
     bool off=outputs[o].Off;var name=profileWindows.GetValueOrDefault(o)?.Name??o.Title;
     var detail=destinations.TryGetValue(o,out var device)?friendly(device):T("Window on this computer");
     var picture=act(off?"Turn picture on":"Turn picture off",()=>ToggleScreen(o),off?"Restore the picture on this screen":"The screen stays black and keeps its signal");
     AutomationProperties.SetName(picture,T(off?"Turn picture on":"Turn picture off")+"    "+name);
     row(name,detail,off?"Picture off":"Open",off?Warn:Good,picture,act("Close",o.Close,"Close "+name));
    }
   }
   var screens=ConnectedScreens;
   heading("Connected screens",act("Refresh",()=>{}));
   if(verify)row("Rehearsal display","1920 × 1080","Operator screen",TextMuted);
   foreach(var s in screens){
    var size=$"{s.Bounds.Width} × {s.Bounds.Height}";var name=friendly(s.DeviceName);
    if(s.Primary)row(name,size,"Operator screen",TextMuted);
    else if(destinations.Values.Contains(s.DeviceName))row(name,size,"In use",Good);
    else row(name,size,"",TextMuted,act("Use for audience",()=>OpenOutput(false,s)),act("Use for stage",()=>OpenOutput(true,s)));
   }
   if(screens.Length<2)list.Children.Add(Note("Connect another display, choose Extend in Windows settings, then select Refresh."));
   var savedTools=new List<Button>();
   if(saved.Length==0)savedTools.Add(Primary(act("Set up screens…",()=>next(SetUpScreens))));
   else savedTools.Add(act("Set up screens…",()=>next(SetUpScreens)));
   savedTools.Add(act("Edit saved screens…",()=>next(OutputProfiles)));
   if(saved.Any(p=>p.Enabled&&p.Device!=""))savedTools.Add(Primary(act("Open all assigned…",()=>next(OpenAssignedOutputs))));
   heading("Saved screens",savedTools.ToArray());
   if(saved.Length==0)list.Children.Add(Note("Save a display assignment with its look, layout and margins."));
   foreach(var p in saved){
    bool open=profileWindows.Values.Any(x=>x.Id==p.Id);var role=T(p.Stage?"Stage":"Audience");
    var target=p.Device==""?T("Window"):friendly(p.Device);
    var layout=p.Stage?p.StageLayout??T("Follows the stage layout"):p.Look??T("Follows the live look");
    var detail=role+" ("+target+")    "+layout;
    if(open||!p.Enabled)row(p.Name,detail,open?"Open":"Disabled",open?Good:TextMuted);
    else row(p.Name,detail,"",TextMuted,act("Open",()=>OpenSavedScreen(p),"Open "+p.Name));
   }
   heading("Rehearse and check");var check=new WrapPanel();list.Children.Add(check);
   check.Children.Add(act("Audience window",()=>OpenOutput(false,null)));check.Children.Add(act("Stage window",()=>OpenOutput(true,null)));
   check.Children.Add(act("Test pattern",()=>{var s=new Surface(){TestPattern=true};var test=new Window{Title=T("Output test pattern"),Width=960,Height=600,Owner=this,Background=Base,Content=s};WindowFrame.Dress(test);test.Show();}));
   check.Children.Add(act("Multiview",ShowMultiview));check.Children.Add(act("Output dashboard",ShowOutputDashboard));check.Children.Add(act("NDI…",()=>next(NdiPanel)));
   list.Children.Add(Note("Disconnected outputs stay closed until you reopen them."));
  }
  draw();Present(w);
 }
}
