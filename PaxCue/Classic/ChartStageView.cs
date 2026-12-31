using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Big chords on this screen, for whoever plays from it. It only reads the set, so turning its pages never moves the service.</summary>
sealed class ChartStageView:Window{
 sealed record Leaf(int Part,ChartLine[] Lines,double Size);
 readonly Func<Snapshot> state;readonly (Presentation Song,Guid[] Order,Guid? Entry)[] set;readonly ChartText board=new();readonly WrapPanel tabs=new();readonly TextBlock title=new(){FontSize=25,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center},facts=new(){FontSize=20,FontWeight=FontWeights.SemiBold,Foreground=ChartInk.Stage.Chord,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,18,0)},next=new(){FontSize=20,Foreground=Ui.Soft,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center},count=new(){FontSize=16,Foreground=Ui.Soft,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,0,0)};
 readonly Border room=new(){Background=Brushes.Transparent,Padding=new Thickness(36,16,36,10),Cursor=Cursors.Hand};readonly CheckBox follow=new(){VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,8,0)};readonly DispatcherTimer watch=new(){Interval=TimeSpan.FromMilliseconds(100)};readonly ComboBox read=new(){Width=130,Margin=new Thickness(8,0,4,0)};
 readonly Button previousSong,nextSong;
 readonly List<(Button Button,SolidColorBrush Tone)> parts=[];
 int tabsFor=-1,highlighted=-1;
 Leaf[] leaves=[];int song,leaf;double zoom=1;long seen=-1;string how;readonly string[] ways=["Chords","Capo","Numbers"];
 internal int SongAt=>song;internal int PartAt=>leaves.Length==0?0:leaves[leaf].Part;internal int LeafAt=>leaf;internal int Leaves=>leaves.Length;internal ChartText Board=>board;internal CheckBox Follow=>follow;internal string Facts=>facts.Text;
 internal ChartStageView(Func<Snapshot> state,(Presentation,Guid[],Guid?)[] set,int first,int part,string reading){
  this.state=state;this.set=set;song=Math.Clamp(first,0,set.Length-1);how=reading;Title=Ui.T("Stage");AutomationProperties.SetName(this,Ui.T("Stage view"));Background=Ui.C("#0B0C0F");Foreground=Ui.Text;Width=Math.Min(1180,SystemParameters.WorkArea.Width);Height=Math.Min(760,SystemParameters.WorkArea.Height);MinWidth=560;MinHeight=380;WindowStartupLocation=WindowStartupLocation.CenterOwner;
  WindowFrame.Dress(this);var root=new DockPanel();Content=root;var head=new DockPanel{Background=Ui.Panel,LastChildFill=true};DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,10,8)};DockPanel.SetDock(tools,Dock.Right);head.Children.Add(tools);
  Button tool(string glyph,string tip,Action run){var b=Ui.Named(new Button{Content=Ui.Glyph(glyph,16),Width=40,Height=36,Margin=new Thickness(2,0,2,0),Background=Brushes.Transparent,BorderBrush=Brushes.Transparent},tip);b.Click+=(_,_)=>{run();Focus();};tools.Children.Add(b);return b;}
  previousSong=tool("\uE892","Previous song (Ctrl+Left)",()=>Jump(song-1));nextSong=tool("\uE893","Next song (Ctrl+Right)",()=>Jump(song+1));AutomationProperties.SetName(read,"Read as");read.ItemsSource=new[]{Ui.T("Chords"),Ui.T("Capo chords"),Ui.T("Numbers")};read.SelectedIndex=Math.Max(0,Array.IndexOf(ways,how));read.SelectionChanged+=(_,_)=>{if(read.SelectedIndex<0)return;how=ways[read.SelectedIndex];Lay();};tools.Children.Add(read);
  tool("\uE71F","Smaller (Ctrl+Minus)",()=>Zoom(.9));tool("\uE8A3","Larger (Ctrl+Plus)",()=>Zoom(1/.9));follow.Content=Ui.T("Follow live");follow.Foreground=Ui.Text;follow.ToolTip=Ui.T("Turn pages with the slides going live (L)");follow.Click+=(_,_)=>{seen=-1;Look();Focus();};tools.Children.Add(follow);tool("\uE740","Full screen (F)",Full);
  var details=new DockPanel{Margin=new Thickness(20,0,4,0)};DockPanel.SetDock(facts,Dock.Right);details.Children.Add(facts);details.Children.Add(title);head.Children.Add(details);
  facts.TextTrimming=TextTrimming.CharacterEllipsis;
  head.SizeChanged+=(_,_)=>{
   bool small=head.ActualWidth<930;
   DockPanel.SetDock(tools,small?Dock.Bottom:Dock.Right);tools.HorizontalAlignment=small?HorizontalAlignment.Left:HorizontalAlignment.Right;
   tools.Margin=small?new Thickness(14,6,8,6):new Thickness(0,8,10,8);details.Margin=small?new Thickness(20,8,4,0):new Thickness(20,0,4,0);
   title.FontSize=small?20:24;facts.FontSize=small?16:18;facts.MaxWidth=Math.Max(168,head.ActualWidth*.28);
  };
  var orderBox=new ScrollViewer{Content=tabs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=86,Focusable=false,Margin=new Thickness(20,10,16,0)};
  AutomationProperties.SetName(orderBox,Ui.T("Chart order"));DockPanel.SetDock(orderBox,Dock.Top);root.Children.Add(orderBox);
  var foot=new DockPanel{Margin=new Thickness(36,8,24,14)};DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);DockPanel.SetDock(count,Dock.Right);foot.Children.Add(count);foot.Children.Add(next);
  board.Ink=ChartInk.Stage;board.HorizontalAlignment=HorizontalAlignment.Left;board.VerticalAlignment=VerticalAlignment.Center;room.Child=board;AutomationProperties.SetName(room,"Chart page. Tap the left third to go back, anywhere else to go on.");root.Children.Add(room);
  room.MouseLeftButtonUp+=(_,e)=>{Focus();if(e.GetPosition(room).X<room.ActualWidth/3)Back();else Next();};room.SizeChanged+=(_,_)=>Lay();Loaded+=(_,_)=>{Lay(part);Focus();watch.Start();};watch.Tick+=(_,_)=>Look();Closed+=(_,_)=>watch.Stop();
 }
 // ---- Pages ----
 void Lay(int? toPart=null){
  if(room.ActualWidth<80||room.ActualHeight<60)return;int part=toPart??PartAt;
  int line=toPart.HasValue?0:leaves.Take(leaf).Where(l=>l.Part==part).Sum(l=>l.Lines.Length);
  var (p,order,_)=set[song];var d=SongCharts.Open(p);var by=d.Sections.ToDictionary(s=>s.Id);bool capo=how=="Capo"&&d.Capo>0,numbers=how=="Numbers";double w=room.ActualWidth-72,h=room.ActualHeight-26,basic=Math.Clamp(this.ActualWidth/32,24,44)*zoom;var made=new List<Leaf>();
  for(int i=0;i<order.Length;i++){
   var lines=by[order[i]].Lines.Select(l=>d.Line(l,capo,numbers)).Where(l=>!l.Empty).ToArray();if(lines.Length==0){made.Add(new(i,[],basic));continue;}
   // A short part grows to fill the screen; a long one turns pages instead of shrinking.
   double size=basic*1.55;double tall(ChartLine[] some,double at)=>some.Sum(l=>ChartPaint.Height(ChartPaint.Rows(l,at,w,ChartInk.Stage),at));bool folds(double at)=>lines.Any(l=>ChartPaint.Rows(l,at,w,ChartInk.Stage).Count>1);while(size>basic&&(tall(lines,size)>h||folds(size)))size=Math.Max(basic,size*.95);
   // A single wrapped line can exceed a page at high zoom. Fit it before placing page breaks.
   while(size>12&&lines.Any(l=>tall([l],size)>h))size=Math.Max(12,size*.9);
   var page=new List<ChartLine>();double used=0;foreach(var l in lines){double one=tall([l],size);if(page.Count>0&&used+one>h){made.Add(new(i,page.ToArray(),size));page.Clear();used=0;}page.Add(l);used+=one;}if(page.Count>0)made.Add(new(i,page.ToArray(),size));
  }
  leaves=made.ToArray();leaf=Math.Max(0,Array.FindIndex(leaves,x=>x.Part==part));
  while(leaf+1<leaves.Length&&leaves[leaf+1].Part==part&&line>=leaves[leaf].Lines.Length){line-=leaves[leaf].Lines.Length;leaf++;}
  Show_();
 }
 void Show_(){
  var (p,order,_)=set[song];var names=p.Groups.ToDictionary(g=>g.Id);
  if(tabsFor!=song){
   tabsFor=song;highlighted=-1;tabs.Children.Clear();parts.Clear();
   var d=SongCharts.Open(p);title.Text=p.Title;title.ToolTip=p.Title;
   facts.Text=string.Join("    ",new[]{d.Target==""?"":Ui.T("Key")+" "+d.Target,d.Capo>0&&d.Target!=""?$"{Ui.T("Capo")} {d.Capo} ({d.Shape})":"",d.Tempo!=""?d.Tempo+" BPM":""}.Where(x=>x!=""));
   facts.ToolTip=facts.Text;previousSong.IsEnabled=song>0;nextSong.IsEnabled=song+1<set.Length;
   previousSong.Visibility=nextSong.Visibility=set.Length>1?Visibility.Visible:Visibility.Collapsed;
   for(int i=0;i<order.Length;i++){
    int to=i;var g=names[order[i]];var tone=Ui.C(ColorPicker.Parse(g.Color) is Color c?$"#{c.R:X2}{c.G:X2}{c.B:X2}":"#5B8DEF");
    var label=new TextBlock{Text=g.Name,FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};
    var b=new Button{Content=label,Background=Ui.Panel,BorderBrush=tone,BorderThickness=new Thickness(0,0,0,2),Padding=new Thickness(13,5,13,5),Margin=new Thickness(0,0,6,6),ToolTip=g.Name,Foreground=Ui.Soft};
    AutomationProperties.SetName(b,$"{g.Name}, part {i+1}");
    b.Click+=(_,_)=>{follow.IsChecked=false;leaf=Math.Max(0,Array.FindIndex(leaves,x=>x.Part==to));Show_();Focus();};
    tabs.Children.Add(b);parts.Add((b,tone));
   }
  }
  if(leaves.Length==0){board.Lines=[];next.Text="";count.Text="";return;}
  var now=leaves[leaf];board.Size=now.Size;board.Lines=now.Lines;
  if(highlighted!=now.Part){
   if(highlighted>=0&&highlighted<parts.Count){
    var last=parts[highlighted].Button;last.Background=Ui.Panel;last.Foreground=Ui.Soft;AutomationProperties.SetItemStatus(last,"");
   }
   highlighted=now.Part;var (active,color)=parts[now.Part];
   active.Background=color;active.Foreground=ChartPaint.Dark(color)?Brushes.White:Brushes.Black;
   AutomationProperties.SetItemStatus(active,Ui.T("Selected"));
   Dispatcher.BeginInvoke(()=>{if(active.IsVisible)active.BringIntoView();});
  }
  if(leaf+1<leaves.Length){var n=leaves[leaf+1];var first=n.Lines.FirstOrDefault();next.Text=Ui.T("Next")+":  "+(n.Part==now.Part?"":names[order[n.Part]].Name+"   ")+(first==null?"":first.Band?ChartMusic.Write(first).Replace("[","").Replace("]",""):first.Text);}else next.Text=song+1<set.Length?Ui.T("Next song")+":  "+set[song+1].Song.Title:Ui.T("End of the set");
  count.Text=string.Format(Ui.T("Page {0} of {1}"),leaf+1,leaves.Length)+(set.Length>1?"      "+string.Format(Ui.T("Song {0} of {1}"),song+1,set.Length):"");
  next.ToolTip=next.Text;
 }
 internal void Next(){follow.IsChecked=false;if(leaf+1<leaves.Length){leaf++;Show_();}else if(song+1<set.Length){song++;Lay(0);}}
 internal void Back(){follow.IsChecked=false;if(leaf>0){leaf--;Show_();}else if(song>0){song--;Lay(0);leaf=Math.Max(0,leaves.Length-1);Show_();}}
 internal void Jump(int to){if(to<0||to>=set.Length)return;follow.IsChecked=false;song=to;Lay(0);}
 void Zoom(double by){zoom=Math.Clamp(zoom*by,.5,2.6);Lay();}
 internal void Full(){if(WindowStyle==WindowStyle.None){WindowStyle=WindowStyle.SingleBorderWindow;WindowFrame.Chrome(this);ResizeMode=ResizeMode.CanResize;WindowState=WindowState.Normal;}else{WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowFrame.Chrome(this);ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;}}
 // ---- Following the service ----
 internal void Look(){
  if(follow.IsChecked!=true)return;var s=state();if(s.TakeSerial==seen||s.Current is not Occurrence o)return;seen=s.TakeSerial;int to=Array.FindIndex(set,x=>x.Entry!=null&&x.Entry==o.Entry);if(to<0)to=Array.FindIndex(set,x=>x.Entry==null&&x.Song.Id==o.Presentation);if(to<0)return;
  if(to!=song){song=to;Lay(o.GroupIndex);}int first=Array.FindIndex(leaves,x=>x.Part==o.GroupIndex);if(first<0)return;leaf=first;
  // A part on several pages opens at the page that holds the live slide.
  var p=set[song].Song;var g=p.Groups.FirstOrDefault(x=>x.Id==o.Group);if(g!=null){int before=g.CueIds.Take(o.CueIndex).Sum(id=>SongCharts.Read(p.Cues.First(c=>c.Id==id).Visual).Length);while(leaf+1<leaves.Length&&leaves[leaf+1].Part==o.GroupIndex&&before>=leaves[leaf].Lines.Length){before-=leaves[leaf].Lines.Length;leaf++;}}Show_();
 }
 protected override void OnPreviewKeyDown(KeyEventArgs e){
  if(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true} or ComboBoxItem||
    Keyboard.Modifiers==ModifierKeys.None&&(Keyboard.FocusedElement is ComboBox&&e.Key is Key.Up or Key.Down or Key.Space or Key.Enter||
    Keyboard.FocusedElement is Button or CheckBox&&e.Key is Key.Enter or Key.Space)){base.OnPreviewKeyDown(e);return;}
  bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;Action? run=e.Key switch{Key.Right when ctrl=>()=>Jump(song+1),Key.Left when ctrl=>()=>Jump(song-1),Key.OemPlus or Key.Add when ctrl=>()=>Zoom(1/.9),Key.OemMinus or Key.Subtract when ctrl=>()=>Zoom(.9),Key.Right or Key.Down or Key.PageDown or Key.Space or Key.Enter or Key.N=>Next,Key.Left or Key.Up or Key.PageUp or Key.Back or Key.P=>Back,Key.Home=>()=>{follow.IsChecked=false;leaf=0;Show_();},Key.End=>()=>{follow.IsChecked=false;leaf=Math.Max(0,leaves.Length-1);Show_();},Key.F or Key.F11=>Full,Key.L=>()=>{follow.IsChecked=follow.IsChecked!=true;seen=-1;Look();},Key.Escape=>()=>{if(WindowStyle==WindowStyle.None)Full();else Close();},_=>null};
  if(run!=null){run();e.Handled=true;}else base.OnPreviewKeyDown(e);
 }
}
