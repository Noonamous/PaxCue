using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
/// <summary>Chart lines on a page of the app, wrapped to the room there is.</summary>
sealed class ChartText:DrawnElement{
 ChartLine[] lines=[];double size=19;ChartInk ink=ChartInk.Page;List<ChartRow> rows=[];double laid=-1;
 public ChartLine[] Lines{get=>lines;set{lines=value;Fresh();}}public double Size{get=>size;set{size=value;Fresh();}}public ChartInk Ink{get=>ink;set{ink=value;Fresh();}}public IReadOnlyList<ChartRow> Rows=>rows;
 void Fresh(){laid=-1;AutomationProperties.SetName(this,string.Join(". ",lines.Select(ChartMusic.Write)));InvalidateMeasure();InvalidateVisual();}
 protected override Size MeasureOverride(Size room){double w=double.IsInfinity(room.Width)?4000:room.Width;if(w!=laid){rows=lines.SelectMany(l=>ChartPaint.Rows(l,size,w,ink)).ToList();laid=w;}return new(Math.Min(w,rows.Select(r=>r.Width).DefaultIfEmpty(0).Max()),ChartPaint.Height(rows,size));}
 protected override void OnRender(DrawingContext d){double y=0;foreach(var r in rows){r.Draw(d,0,y);y+=r.Height+size*.16;}}
 protected override AutomationPeer OnCreateAutomationPeer()=>new Peer(this);sealed class Peer(ChartText t):FrameworkElementAutomationPeer(t){protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Text;protected override string GetClassNameCore()=>"ChartText";}
}
// The Chart view: the same songs and slides as Show, read and edited the way a band does. Changes are ordinary
// draft edits, so Undo works, other screens follow, and nothing live moves until a slide is taken.
public partial class MainWindow{
 ChartMode? chartMode;static string ChartFiles=>T("Charts and Stage Chart sets")+"|*.pdf;*.json;*.stagechart;*.cho;*.chordpro;*.crd;*.pro;*.usr;*.xml;*.txt|PDF|*.pdf|Stage Chart Studio|*.stagechart|Stage Chart|*.json";
 void ChartPanel(){RequireEditing();if(activeEditorMode==null)chartMode=new ChartMode(this);}
 // Ctrl+S is allowed after the current fields have been successfully committed to the draft.
 // Other editors, incomplete fields and replacement remain subject to the workspace guard.
 bool ChartReadyForSave=>activeEditorMode!=null&&modeName=="Chart"&&chartMode is {Dirty:false};
 void ChartImport(){RequireEditing();if(activeEditorMode==null)chartMode=new ChartMode(this);chartMode?.Import();}
 Presentation Colored(Presentation p)=>p.Chart==null?p:p with{Groups=p.Groups.Select(g=>g with{Color=GroupPreset.ColorOf(doc,g.Name)}).ToArray()};
 sealed record ChartRowItem(Guid Song,Guid? Entry,string Title,string Detail){public override string ToString()=>Detail==""?Title:Title+", "+Detail;}
 sealed partial class ChartMode{
  readonly MainWindow m;readonly TextBlock status;readonly ListBox songs=new(){BorderThickness=new Thickness(0),Background=Panel};readonly TextBox search=new();readonly StackPanel page=new(){Margin=new Thickness(18,12,18,32)},side=new(){Margin=new Thickness(14,0,14,10)};readonly ScrollViewer scroll,sideScroll;
  readonly Button reviewImport,stageView,printPages;
  readonly DockPanel inspector=new();readonly StackPanel sideHead=new(){Margin=new Thickness(16,14,16,0)};
  readonly WrapPanel editActions=new(){Margin=new Thickness(14,9,10,11)};
  readonly Border importFoot;
  readonly StackPanel noMatches=new(){Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Top};
  readonly List<Button> orderButtons=[];
  readonly DispatcherTimer previewDelay=new(){Interval=TimeSpan.FromMilliseconds(100)};Action? pendingPreview;
  string[] notices=[];
  internal IReadOnlyList<string> ImportNotices=>notices;
  int lastLive=-1;
  Guid[] visibleOrder=[];
  readonly ListBox source;readonly DispatcherTimer watch=new(){Interval=TimeSpan.FromMilliseconds(200)};readonly List<(int At,Border Card,Button Take,Border Live)> cards=[];Workspace? shown;Guid lastList;long lastTake=-1;bool filling;
  Guid song;Guid? entry;int at;int sideTab;bool open=true;Action? pending;
  internal string Reading{get;private set;}="Chords";internal Guid Song=>song;internal Guid? Entry=>entry;internal int At=>at;internal ListBox Songs=>songs;internal StackPanel Page=>page;internal DockPanel Side=>inspector;internal string Status=>status.Text;internal TextBox? LineBox{get;private set;}internal bool Dirty=>pending!=null;
  internal Presentation? Now=>m.doc.Library.FirstOrDefault(p=>p.Id==song);Playlist Service=>m.doc.Playlists.Single(p=>p.Id==m.playlist);bool Fixed=>!string.IsNullOrWhiteSpace(Service.SmartQuery);bool InService=>source.SelectedIndex==0;
  bool narrow;Guid readingSong;
  internal ChartMode(MainWindow main){
   m=main;var first=m.Selected?.Id;var firstEntry=(m.setList.SelectedItem as SetRow)?.Entry.Id;var (mode,body,tools,where)=m.OpenMode("Chart",true,!m.compact);status=where;m.MarkTool("Chart");m.modeSave=Close;m.modeSong=null;
   reviewImport=m.Mini("Review",Problems,T("Chart import details"));
   reviewImport.Margin=new Thickness(4,0,6,0);reviewImport.Foreground=Warn;
   reviewImport.Visibility=Visibility.Collapsed;tools.Children.Add(reviewImport);
   tools.Children.Add(m.IconButton("\uE7A7","Undo (Ctrl+Z)",()=>Do(m.UndoDraft)));tools.Children.Add(m.IconButton("\uE7A6","Redo (Ctrl+Y)",()=>Do(m.RedoDraft)));
   stageView=m.Mini("Stage",Perform,"Big chords for playing from this screen (F11)");
   AutomationProperties.SetName(stageView,T("Big chords for playing from this screen (F11)"));
   AutomationProperties.SetAcceleratorKey(stageView,"F11");stageView.Margin=new Thickness(8,0,6,0);tools.Children.Add(stageView);tools.Children.Add(printPages=m.IconButton("\uE749","Print or save chart pages (Ctrl+P)",Print));
   tools.Children.Add(m.MenuButton("\uE712","Chart options",("Import charts…",Import),("New song…",NewSong),("Paste a chart…",Paste),("",null),("Chart pages…",Print),("Save as chart text…",SaveText),("Save for Stage Chart Studio…",SaveStudio),("Save set for Stage Chart…",SaveSet),("Song for ProPresenter…",SaveNative),("Service for ProPresenter…",SaveService),("",null),("Show charts on the stage screen",()=>OnStage())));tools.Children.Add(m.IconButton("\uE711","Close Chart",Close,11));
   var grid=new Grid();body.Children.Add(grid);
   // Songs
   var left=new DockPanel{Margin=new Thickness(10,0,8,0)};var top=new StackPanel{Margin=new Thickness(3,14,5,10)};DockPanel.SetDock(top,Dock.Top);left.Children.Add(top);source=m.Segments("Songs from",["Service","Library"],0,_=>{if(!filling){FillSongs();}});source.HorizontalAlignment=HorizontalAlignment.Left;source.Margin=new Thickness(0,0,0,10);top.Children.Add(source);top.Children.Add(m.FilterBox(search,"Find a song","Find a song"));search.ToolTip=T("Search by title, artist or writer");search.TextChanged+=(_,_)=>FillSongs();
   search.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&search.Text.Length>0){search.Clear();e.Handled=true;}};
   importFoot=new Border{Padding=new Thickness(4,10,4,14)};var bring=m.Mini("Import charts…",Import,"Bring in PDF charts, or a set saved by Stage Chart");bring.Margin=new Thickness(0);importFoot.Child=bring;DockPanel.SetDock(importFoot,Dock.Bottom);left.Children.Add(importFoot);
   songs.ItemTemplate=RowTemplate();AutomationProperties.SetName(songs,"Songs");ScrollViewer.SetHorizontalScrollBarVisibility(songs,ScrollBarVisibility.Disabled);var songList=new Grid();left.Children.Add(songList);songList.Children.Add(songs);
   noMatches.Children.Add(Note("No matching songs"));noMatches.Children.Add(m.Mini("Clear filter",()=>{search.Clear();search.Focus();}));songList.Children.Add(noMatches);
   songs.SizeChanged+=(_,e)=>{if(e.HeightChanged&&songs.SelectedItem is ChartRowItem selected&&e.NewSize.Height>0)songs.ScrollIntoView(selected);};
   songs.SelectionChanged+=(_,_)=>{if(filling||songs.SelectedItem is not ChartRowItem r)return;if(!Settle()){Pick();return;}song=r.Song;entry=r.Entry;at=0;Draw();};
   // Chart and details
   scroll=new(){Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,Background=Ui.Ground};Grid.SetColumn(scroll,1);grid.Children.Add(scroll);
   sideScroll=new(){Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};DockPanel.SetDock(sideHead,Dock.Top);DockPanel.SetDock(editActions,Dock.Bottom);
   inspector.Children.Add(sideHead);inspector.Children.Add(editActions);inspector.Children.Add(sideScroll);ArrangeStudio(grid,tools,left);
   grid.AllowDrop=true;grid.DragOver+=(_,e)=>{if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;e.Effects=DragDropEffects.Copy;DropMark.Show(scroll,DropSide.Whole);e.Handled=true;};grid.DragLeave+=(_,_)=>DropMark.Clear();grid.Drop+=(_,e)=>{DropMark.Clear();if(e.Data.GetData(DataFormats.FileDrop) is string[] files){e.Handled=true;m.Dispatcher.BeginInvoke(()=>Read(files));}};
   previewDelay.Tick+=(_,_)=>FlushAudienceSamples();
   mode.PreviewKeyDown+=Keys_;watch.Tick+=(_,_)=>Look();mode.Unloaded+=(_,_)=>{previewDelay.Stop();pendingPreview=null;watch.Stop();open=false;};
   if(!m.browsing&&(Service.Entries.FirstOrDefault(e=>e.Id==firstEntry)??Service.Entries.FirstOrDefault(e=>e.PresentationId==first)) is Entry e0){entry=e0.Id;song=e0.PresentationId;}
   else if(first is Guid f){song=f;if(Service.Entries.FirstOrDefault(e=>e.PresentationId==f) is Entry held)entry=held.Id;else{filling=true;source.SelectedIndex=1;filling=false;}}
   FillSongs();if(Now==null&&songs.Items.OfType<ChartRowItem>().FirstOrDefault() is ChartRowItem top1){song=top1.Song;entry=top1.Entry;Pick();}Draw();watch.Start();songs.Focus();
  }
  static DataTemplate RowTemplate(){
   var box=new FrameworkElementFactory(typeof(StackPanel));box.SetValue(FrameworkElement.MarginProperty,new Thickness(4,4,2,4));
#if !MAC
   box.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding());
#endif
   foreach(var (path,size,ink) in new[]{("Title",14d,TextMain),("Detail",12d,TextMuted)}){var t=new FrameworkElementFactory(typeof(TextBlock));t.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(path));t.SetValue(TextBlock.FontSizeProperty,size);
    if(path=="Title")t.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
    t.SetValue(TextBlock.ForegroundProperty,ink);t.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);box.AppendChild(t);}return new(){VisualTree=box};
  }
  void Do(Action a){try{status.Foreground=TextMuted;a();}catch(Exception e) when(e is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException){Say(e.Message,true);}}
  void Say(string text,bool wrong=false){status.Text=T(text);status.Foreground=wrong?Warn:TextMuted;}
  void Close(){if(!Settle())throw new InvalidOperationException(status.Text);open=false;watch.Stop();m.CloseMode();}
  /// <summary>Keeps lines still being typed before moving on. False means they need fixing first.</summary>
  bool Settle(){if(pending==null)return true;try{pending();return true;}catch(Exception e) when(e is InvalidDataException or InvalidOperationException){Say(e.Message,true);return false;}}
  void Look(){
   if(!open||m.chartMode!=this){watch.Stop();return;}
   if(!ReferenceEquals(shown,m.doc)||lastList!=m.playlist){if(pending!=null)return;FillSongs();Draw();return;}
   if(m.engine.State.TakeSerial!=lastTake||LiveAt()!=lastLive)MarkLive();
  }
  // ---- Songs ----
  void FillSongs(){
   filling=true;var words=search.Text.Trim();var by=m.doc.Library.ToDictionary(p=>p.Id);bool fits(Presentation p)=>words==""||p.Title.Contains(words,StringComparison.OrdinalIgnoreCase)||(p.Metadata?.Artist??"").Contains(words,StringComparison.OrdinalIgnoreCase)||(p.Metadata?.Author??"").Contains(words,StringComparison.OrdinalIgnoreCase);
   ChartRowItem row(Presentation p,Guid? e)=>new(p.Id,e,p.Title,Line(p));songs.ItemsSource=InService?Rundown.ResolveEntries(m.doc,Service).Where(e=>by.ContainsKey(e.PresentationId)&&fits(by[e.PresentationId])).Select(e=>row(by[e.PresentationId],Fixed?null:e.Id)).ToArray():m.doc.Library.Where(fits).OrderBy(p=>p.Title,StringComparer.CurrentCultureIgnoreCase).Select(p=>row(p,null)).ToArray();
   noMatches.Visibility=words!=""&&songs.Items.Count==0?Visibility.Visible:Visibility.Collapsed;filling=false;Pick();
  }
  static string Line(Presentation p){var key=ChartMusic.NormalizeKey(p.Metadata?.Key);int capo=p.Chart?.Capo??0;return key==""?p.Metadata?.Artist??"":T("Key")+" "+key+(capo>0?$"    {T("Capo")} {capo} ({ChartMusic.Shape(key,capo)})":"");}
  void Pick(){filling=true;var all=songs.Items.OfType<ChartRowItem>().ToArray();songs.SelectedItem=all.FirstOrDefault(r=>r.Song==song&&r.Entry==entry)??all.FirstOrDefault(r=>r.Song==song);if(songs.SelectedItem!=null)songs.ScrollIntoView(songs.SelectedItem);filling=false;}
  internal void Open(Guid id,Guid? inEntry=null){if(!Settle())return;filling=true;source.SelectedIndex=inEntry!=null?0:Service.Entries.Any(e=>e.PresentationId==id)?0:1;filling=false;song=id;entry=inEntry??Service.Entries.FirstOrDefault(e=>e.PresentationId==id)?.Id;if(Fixed)entry=null;at=0;search.Text="";FillSongs();Draw();}
  internal Guid[] Order(Presentation p)=>entry is Guid e&&Service.Entries.FirstOrDefault(x=>x.Id==e&&x.PresentationId==p.Id) is Entry held?ServicePlanner.Sequence(p,held):p.Arrangements.FirstOrDefault()?.GroupIds??p.Groups.Select(g=>g.Id).ToArray();
  // ---- Changes ----
  internal void Put(Presentation p,string said){Commit(m.doc with{Library=m.doc.Library.Select(x=>x.Id==p.Id?p:x).ToArray()},said);}
  void Commit(Workspace next,string said){pending=null;m.Rebase(next);Say(said);FillSongs();Draw();}
  internal void SetKey(string key)=>Do(()=>{if(!Settle()||Now is not Presentation p)return;var d=SongCharts.Open(p);if(ChartMusic.NormalizeKey(key) is not{Length:>0} to||to==d.Target)return;Put(SongCharts.Save(p,d.Key==""?d with{Key=to,Target=to}:d with{Target=to}),d.Key==""?$"{p.Title} is written in {to}.":$"{p.Title} is now in {to}.");});
  internal void SetCapo(int capo)=>Do(()=>{if(!Settle()||Now is not Presentation p)return;var d=SongCharts.Open(p);if(d.Capo==capo)return;if(d.Target==""&&capo>0)throw new InvalidOperationException("Choose the song's key first, so the capo chords can be worked out.");if(capo>0&&Reading=="Chords")Reading="Capo";if(capo==0&&Reading=="Capo")Reading="Chords";Put(SongCharts.Save(p,d with{Capo=capo}),capo==0?"No capo.":$"Capo {capo}: play {ChartMusic.Shape(d.Target,capo)}. The song still sounds in {d.Target}.");});
  void SetLines(int lines)=>Do(()=>{if(!Settle()||Now is not Presentation p)return;var d=SongCharts.Open(p);if(d.Lines!=lines)Put(SongCharts.Save(p,d with{Lines=lines}),$"Slides now hold up to {lines} lines.");});
  internal void SetReading(string how){if(!Settle())return;Reading=how;Draw();}
  internal void SetPhraseBreaks(bool enabled)=>Do(()=>{
   if(!Settle()||Now is not Presentation p)return;
   var d=SongCharts.Open(p);if(enabled==d.SplitLongLines)return;
   var saved=SongCharts.Save(p,d with{SplitLongLines=enabled});
   Put(saved,T("Slides updated"));
  });
  internal void SetOrder(Guid[] order,int now,string said)=>Do(()=>{if(!Settle()||Now is not Presentation p)return;at=now;Commit(Reorder(m.doc,p.Id,order),said);});
  Workspace Reorder(Workspace d,Guid id,Guid[] order){
   if(entry is Guid e)return ServicePlanner.SetSequence(d,m.playlist,e,order);if(order.Length==0)throw new InvalidDataException("A song needs at least one group in its order.");
   var p=d.Library.Single(x=>x.Id==id);var changed=p.Arrangements.Length>0?p with{Arrangements=p.Arrangements.Select((a,i)=>i==0?a with{GroupIds=order}:a).ToArray()}:p with{Arrangements=[new(Guid.NewGuid(),"Song order",order)]};return d with{Library=d.Library.Select(x=>x.Id==id?changed:x).ToArray()};
  }
  void AddPart(Presentation p,ChartSection part,int where,string said,bool replace=false){
   var d=SongCharts.Open(p);var order=Order(p).ToList();var saved=SongCharts.Save(p,d with{Sections=[..d.Sections,part]});if(replace)order[where]=part.Id;else order.Insert(where,part.Id);var next=m.doc with{Library=m.doc.Library.Select(x=>x.Id==p.Id?saved:x).ToArray()};
   // Services that play the song as written keep their order; only this one gets the new part.
   if(entry is Guid){foreach(var pl in next.Playlists.Where(x=>string.IsNullOrWhiteSpace(x.SmartQuery)).ToArray())if(pl.Entries.Any(e=>e.PresentationId==p.Id&&e.ArrangementId==null&&e.Id!=entry)){var kept=next.Library.Single(x=>x.Id==p.Id);var was=p.Groups.Select(g=>g.Id).ToArray();var a=kept.Arrangements.FirstOrDefault(x=>x.GroupIds.SequenceEqual(was));if(a==null){a=new(Guid.NewGuid(),"As written before "+part.Name,was);kept=kept with{Arrangements=[..kept.Arrangements,a]};next=next with{Library=next.Library.Select(x=>x.Id==p.Id?kept:x).ToArray()};}next=ServicePlanner.WithPlaylist(next,ServicePlanner.EditEntries(pl,pl.Entries.Where(e=>e.PresentationId==p.Id&&e.ArrangementId==null&&e.Id!=entry).Select(e=>e.Id),e=>e with{ArrangementId=a.Id}));}}
   at=where;Commit(Reorder(next,p.Id,order.ToArray()),said);
  }
  string Free(Presentation p,string name){var root=System.Text.RegularExpressions.Regex.Replace(name,@" \(\d+\)$","");for(int i=1;;i++){var n=i==1?root:$"{root} ({i})";if(p.Groups.All(g=>!g.Name.Equals(n,StringComparison.OrdinalIgnoreCase)))return n;}}
  internal void Separate(int i)=>Do(()=>{if(!Settle()||Now is not Presentation p)return;var order=Order(p);var s=SongCharts.Open(p).Sections.Single(x=>x.Id==order[i]);var name=Free(p,s.Name);AddPart(p,s with{Id=Guid.NewGuid(),Name=name},i,$"{name} is now its own part. Change it without changing {s.Name}.",true);});
  internal void NewPart(string name)=>Do(()=>{if(!Settle()||Now is not Presentation p)return;name=Free(p,name);AddPart(p,new(Guid.NewGuid(),name,GroupPreset.ColorOf(m.doc,name),[]),Math.Min(Order(p).Length,at+1),name+" added. Type its lines at the right.");sideTab=0;DrawSide();LineBox?.Focus();});
  // ---- Chart page ----
  internal void Draw(){
   shown=m.doc;lastList=m.playlist;
   bool switched=readingSong!=song||readingEntry!=entry;
   if(switched){readingEntry=entry;followChart=true;}
   if(readingSong!=song){
    readingSong=song;
    if(Now?.Chart is {PreferNumbers:true,Key.Length:>0})Reading="Numbers";
    else if(Reading=="Capo"&&!(Now?.Chart?.Capo>0))Reading="Chords";
   }
   double was=switched?0:scroll.VerticalOffset;
   DrawPage();DrawSide();
   if(switched&&scroll.VerticalOffset>0)revealOffset=0;
   scroll.ScrollToVerticalOffset(was);
  }
  ComboBox Choice(Panel to,string label,object[] items,int index,double width,Action<int> set){var t=Small(label=="Lines per slide"?"Lines":label,12);t.ToolTip=T(label);t.Margin=new Thickness(0,0,6,0);to.Children.Add(t);var c=new ComboBox{ItemsSource=items,SelectedIndex=index,Width=width,ToolTip=T(label),Margin=new Thickness(0,0,10,0)};AutomationProperties.SetName(c,label);c.SelectionChanged+=(_,_)=>{if(c.SelectedIndex>=0&&c.SelectedIndex!=index)m.Dispatcher.BeginInvoke(()=>set(c.SelectedIndex));};to.Children.Add(c);return c;}
  internal static string[] KeyList(string target)=>target==""?[..ChartMusic.Choices("C"),..ChartMusic.Choices("Am")]:ChartMusic.Choices(target);
  void DrawPage(){
   page.Children.Clear();cards.Clear();orderButtons.Clear();visibleOrder=[];
   var selected=Now;
   NameChart(selected);
   stageView.Visibility=printPages.Visibility=importFoot.Visibility=details.Visibility=inspector.Visibility=selected==null?Visibility.Collapsed:Visibility.Visible;
   Grid.SetColumnSpan(scroll,selected==null?2:1);
   if(selected is not Presentation p){Welcome();MarkLive();return;}
   var d=SongCharts.Open(p);var meta=p.Metadata;
   var title=new DockPanel();
   if(d.Capo>0&&d.Target!=""){
    var play=Small("",14,Ui.Sky);
    play.Text=string.Format(T("Play {0}"),d.Shape);
    play.FontWeight=FontWeights.SemiBold;
    play.Margin=new Thickness(12,0,0,0);
    DockPanel.SetDock(play,Dock.Right);
    title.Children.Add(play);
   }
   title.Children.Add(new TextBlock{Text=p.Title,FontSize=narrow?23:28,FontWeight=FontWeights.SemiBold,Foreground=TextMain,TextWrapping=TextWrapping.Wrap});
   page.Children.Add(title);
   void info(double size,Thickness margin,params string[] fields){
    var row=new WrapPanel{Margin=margin};
    foreach(var field in fields.Where(x=>!string.IsNullOrWhiteSpace(x)))row.Children.Add(new TextBlock{Text=field,FontSize=size,Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,14,0)});
    if(row.Children.Count>0)page.Children.Add(row);
   }
   info(13,new Thickness(0,2,0,0),meta?.Artist is{Length:>0} a?a:meta?.Author??"",d.Tempo==""?"":d.Tempo+" BPM",d.Meter);
   var bar=new WrapPanel{Margin=new Thickness(0,narrow?9:12,0,0)};page.Children.Add(bar);StackPanel pair(){var x=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};bar.Children.Add(x);return x;}
   var keys=KeyList(d.Target);int k=Array.FindIndex(keys,x=>ChartMusic.SameKey(x,d.Target));Choice(pair(),"Key",keys,k,72,i=>SetKey(keys[i]));Choice(pair(),"Capo",Enumerable.Range(0,12).Select(i=>(object)(i==0?T("None"):i.ToString())).ToArray(),d.Capo,72,SetCapo);
   Choice(pair(),"Lines per slide",Enumerable.Range(1,6).Cast<object>().ToArray(),Math.Clamp(d.Lines,1,6)-1,54,i=>SetLines(i+1));
   var ways=d.Capo>0?new[]{"Chords","Capo","Numbers"}:["Chords","Numbers"];var how=m.Segments("Read as",ways.Select(w=>w=="Capo"&&!narrow?"Capo chords":w).ToArray(),Math.Max(0,Array.IndexOf(ways,Reading)),i=>{if(ways[i]!=Reading)m.Dispatcher.BeginInvoke(()=>SetReading(ways[i]));});how.Margin=new Thickness(0,0,narrow?6:10,8);how.IsEnabled=d.Target!="";bar.Children.Add(how);
   var split=new CheckBox{Content=T("Split long lines"),Foreground=TextMain,IsChecked=d.SplitLongLines,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(1,0,0,0),
    ToolTip=T("Give lyrics over 40 characters a slide of their own. Break between words and keep the editor line intact.")};
   AutomationProperties.SetName(split,T("Split long lines"));
   split.Click+=(_,_)=>{SetPhraseBreaks(split.IsChecked==true);split.IsChecked=Now?.Chart?.SplitLongLines==true;};pair().Children.Add(split);
   var order=Order(p);visibleOrder=order;at=Math.Clamp(at,0,Math.Max(0,order.Length-1));DrawOrder(p,order);
   if(d.Target==""&&p.Cues.Any(c=>SongCharts.Words(c.Visual)?.Chords?.Length>0))page.Children.Add(Note("Choose the key this song is written in to change keys, use a capo or see numbers."));
   var sections=d.Sections.ToDictionary(s=>s.Id);bool capo=Reading=="Capo"&&d.Capo>0,numbers=Reading=="Numbers";
   for(int i=0;i<order.Length;i++){
    int where=i;var s=sections[order[i]];var card=new Border{CornerRadius=new CornerRadius(0,9,9,0),BorderThickness=new Thickness(3,0,0,0),Padding=narrow?new Thickness(12,6,8,9):new Thickness(14,8,12,11),Margin=new Thickness(0,0,0,6),Cursor=Cursors.Hand,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Focusable=true,FocusVisualStyle=(Style)m.FindResource("OperatorFocus")};var inside=new DockPanel();card.Child=inside;
    var head=new DockPanel{Margin=new Thickness(0,0,0,6)};DockPanel.SetDock(head,Dock.Top);inside.Children.Add(head);var tools=new Grid{Height=30};DockPanel.SetDock(tools,Dock.Right);head.Children.Add(tools);
    var take=m.Mini("Take live",()=>Take(where),"Take the first slide of "+s.Name);take.Margin=new Thickness(0);take.MinHeight=26;take.Padding=new Thickness(9,1,9,2);tools.Children.Add(take);
    var liveBadge=new Border{Background=Brushes.Transparent,CornerRadius=new CornerRadius(4),Padding=new Thickness(9,3,9,4),Visibility=Visibility.Collapsed,HorizontalAlignment=HorizontalAlignment.Right,
     Child=new TextBlock{Text=LiveLabel,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=Ui.Live,VerticalAlignment=VerticalAlignment.Center}};
    AutomationProperties.SetName(liveBadge,LiveLabel+", "+s.Name);tools.Children.Add(liveBadge);
    var partName=new TextBlock{Text=s.Name,ToolTip=s.Name,FontWeight=FontWeights.SemiBold,FontSize=16,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,8,0)};
    var marker=new Border{Width=12,Height=12,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center,
     Margin=new Thickness(0,0,9,0),Background=ToneOr(s.Color,"#5B8DEF")};
    head.Children.Add(marker);
    head.Children.Add(partName);
    var lines=s.Lines.Select(l=>d.Line(l,capo,numbers)).Where(l=>!l.Empty).ToArray();if(lines.Length>0)inside.Children.Add(new ChartText{Lines=lines,Size=narrow?17:19,Ink=DeskInk});else inside.Children.Add(Small("No lines yet. Select this part to type them.",12));
    AutomationProperties.SetName(card,s.Name+", part "+(i+1));card.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==1||e.ClickCount==2){Select(where,e.ClickCount==2);e.Handled=true;}};card.KeyDown+=(_,e)=>{if(e.OriginalSource==card&&(e.Key is Key.Enter or Key.Space)){Select(where,true);e.Handled=true;}};card.ContextMenu=PartMenu(p,order,i);
    page.Children.Add(card);cards.Add((i,card,take,liveBadge));
   }
   if(order.Length==0)page.Children.Add(Note("This song has no parts yet. Add one to begin."));
   info(12,new Thickness(2,8,0,0),meta?.Copyright??"",meta?.Publisher??"",meta?.Ccli is{Length:>0} c?"CCLI Song # "+c:"");MarkLive();
  }
  void Welcome(){
   var box=new StackPanel{MaxWidth=460,Margin=new Thickness(0,60,0,0),HorizontalAlignment=HorizontalAlignment.Center};box.Children.Add(new TextBlock{Text=T("Bring in your charts"),FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=TextMain,Margin=new Thickness(0,0,0,6)});box.Children.Add(Note("Import a chart or start with a blank song."));
   var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};row.Children.Add(Primary(m.Mini("Import charts…",Import)));row.Children.Add(m.Mini("New song…",NewSong));row.Children.Add(m.Mini("Paste a chart…",Paste));box.Children.Add(row);page.Children.Add(box);
  }
  void DrawOrder(Presentation p,Guid[] order){
   var by=p.Groups.ToDictionary(g=>g.Id);
   var orderBar=new DockPanel{Margin=new Thickness(0,3,0,5)};
   var strip=new WrapPanel();
   AutomationProperties.SetName(strip,T("Song order"));
   // Show whole visits, including repeated parts. Only unusually long orders
   // need a dedicated scroll area, leaving room for the chart underneath.
   FrameworkElement run=strip;
   if(order.Length>12){
    var overflow=new ScrollViewer{Content=strip,MaxHeight=105,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
     VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
    overflow.Loaded+=(_,_)=>{
     if(at<0||at>=strip.Children.Count)return;
     var button=(Button)strip.Children[at];
     double bottom=button.TranslatePoint(new Point(0,button.ActualHeight),strip).Y;
     if(bottom>overflow.ViewportHeight)overflow.ScrollToVerticalOffset(bottom-overflow.ViewportHeight+3);
    };
    run=overflow;
   }
   page.Children.Add(orderBar);
   for(int i=0;i<order.Length;i++){
    int here=i;var g=by[order[i]];var tone=ToneOr(g.Color,"#5B8DEF");var chip=new Button{
     Content=new TextBlock{Text=g.Name,FontSize=13,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=CueInk(tone)},
     Background=tone,BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(2),
     MinHeight=30,MaxWidth=194,Padding=new Thickness(narrow?6:8,1,narrow?6:8,2),Margin=new Thickness(0,0,5,4),
     AllowDrop=!Fixed||!InService,ToolTip="Go to "+g.Name+". Drag to move it. Right-click for more.",ContextMenu=PartMenu(p,order,i)};AutomationProperties.SetName(chip,$"Go to {g.Name}, part {i+1}");
    chip.Click+=(_,_)=>{Select(here,false);cards.FirstOrDefault(c=>c.At==here).Card?.BringIntoView();};Point down=default;chip.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(chip);
    chip.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||!DragDistance(down,e.GetPosition(chip)))return;DragGhost.Run(chip,chip,new DataObject(OrderDrag,here),DragDropEffects.Move);e.Handled=true;};
    chip.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(OrderDrag)?DragDropEffects.Move:DragDropEffects.None;if(e.Data.GetData(OrderDrag) is int held&&held!=here)DropMark.Show(chip,held<here?DropSide.Right:DropSide.Left);else DropMark.Clear();e.Handled=true;};chip.DragLeave+=(_,_)=>DropMark.Clear();
    chip.Drop+=(_,e)=>{DropMark.Clear();e.Handled=true;if(e.Data.GetData(OrderDrag) is int from&&from!=here)m.Dispatcher.BeginInvoke(()=>Move(from,here));};strip.Children.Add(chip);orderButtons.Add(chip);
   }
   var add=m.IconButton("\uE710","Add a part",()=>{},11);var menu=new ContextMenu{PlacementTarget=add,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};foreach(var g in p.Groups)menu.Items.Add(m.Item(g.Name,()=>Again(g.Id)));if(p.Groups.Length>0)menu.Items.Add(new Separator());
   menu.Items.Add(Sub(T("New part"),new[]{"Intro","Verse","Pre-Chorus","Chorus","Bridge","Instrumental","Tag","Ending"}.Select(n=>(object)m.Item(n,()=>NewPart(n=="Verse"?NextVerse(p):n)))));add.Click+=(_,_)=>menu.IsOpen=true;
   DockPanel.SetDock(add,Dock.Right);
   add.VerticalAlignment=VerticalAlignment.Top;
   orderBar.Children.Add(add);
   orderBar.Children.Add(run);
  }
  static string NextVerse(Presentation p){for(int i=1;;i++)if(p.Groups.All(g=>!g.Name.Equals("Verse "+i,StringComparison.OrdinalIgnoreCase)))return "Verse "+i;}
  internal void Again(Guid group){if(Now is Presentation p){var order=Order(p).ToList();int to=Math.Min(order.Count,at+1);order.Insert(to,group);SetOrder(order.ToArray(),to,p.Groups.Single(g=>g.Id==group).Name+" added to the order.");}}
  internal void Move(int from,int to){if(Now is Presentation p){var order=Order(p).ToList();if(from<0||to<0||from>=order.Count||to>=order.Count||from==to)return;var id=order[from];order.RemoveAt(from);order.Insert(to,id);SetOrder(order.ToArray(),to,p.Groups.Single(g=>g.Id==id).Name+" moved.");}}
  internal void Remove(int i){if(Now is Presentation p){var order=Order(p);SetOrder(order.Where((_,x)=>x!=i).ToArray(),Math.Max(0,i-1),p.Groups.Single(g=>g.Id==order[i]).Name+" left out. It stays in the song, ready to add back.");}}
  ContextMenu PartMenu(Presentation p,Guid[] order,int i){
   var menu=new ContextMenu();var g=p.Groups.Single(x=>x.Id==order[i]);menu.Items.Add(m.Item(T("Edit lines"),()=>Select(i,true)));menu.Items.Add(m.Item(T("Repeat"),()=>SetOrder([..order[..(i+1)],order[i],..order[(i+1)..]],i+1,g.Name+" repeats.")));menu.Items.Add(m.Item(T("Make a separate copy"),()=>Separate(i)));
   var up=m.Item(T("Move earlier"),()=>Move(i,i-1));up.IsEnabled=i>0;var down=m.Item(T("Move later"),()=>Move(i,i+1));down.IsEnabled=i<order.Length-1;menu.Items.Add(up);menu.Items.Add(down);menu.Items.Add(new Separator());var drop=m.Item(T("Leave out"),()=>Remove(i));drop.IsEnabled=order.Length>1;menu.Items.Add(drop);return menu;
  }
  internal void Select(int i,bool type){if(!Settle())return;StopFollowingChart();at=i;if(type)sideTab=0;StylePick();DrawSide();if(type)LineBox?.Focus();}
  void StylePick(){
   int current=LiveAt();foreach(var (i,card,_,_) in cards){
    bool live=current==i;
    card.BorderBrush=live?Ui.Live:i==at?Ui.Sky:Ui.Line;
    card.Background=i==at?Ui.Panel:Brushes.Transparent;
    string state=live?LiveLabel:i==at?T("Selected"):"";AutomationProperties.SetItemStatus(card,state);
    if(i<orderButtons.Count){var chip=orderButtons[i];
     chip.BorderBrush=live?Ui.Live:i==at?Ui.Text:Brushes.Transparent;AutomationProperties.SetItemStatus(chip,state);}
   }
  }
  // ---- Live ----
  int LiveAt(){
   var s=m.engine.State;
   return !s.AudienceBlack&&s.Layers.ContainsKey(Plane.Slide)&&m.engine.Located(s.Current) is Occurrence o&&o.Presentation==song&&
    (entry==null||o.Entry==entry)&&o.GroupIndex>=0&&o.GroupIndex<visibleOrder.Length&&visibleOrder[o.GroupIndex]==o.Group?o.GroupIndex:-1;
  }
  // Resolve an occurrence only inside the displayed service entry. The card may
  // have been rebuilt or its underlying arrangement edited since the last take.
  bool Available(Occurrence o)=>!o.Cue.Disabled&&o.Entry==entry&&o.Presentation==song&&o.GroupIndex>=0&&
   o.GroupIndex<visibleOrder.Length&&o.Group==visibleOrder[o.GroupIndex];
  internal void Take(int part)=>Do(()=>{
   if(!open||m.chartMode!=this||part==LiveAt()||part<0||part>=visibleOrder.Length)return;
   var expected=visibleOrder[part];
   if(!Settle()||!ReferenceEquals(shown,m.doc)||lastList!=m.playlist||m.browsing||entry==null||
      part>=visibleOrder.Length||visibleOrder[part]!=expected||part==LiveAt())return;
   var sequence=m.engine.Sequence;
   for(int i=0;i<sequence.Count;i++)if(sequence[i].GroupIndex==part&&Available(sequence[i])){
    m.ManualTake(i);
    if(LiveAt()==part)followChart=true;
    MarkLive();return;
   }
   throw new InvalidOperationException("Add this song to the service to take it live.");
  });
  void MarkLive(){
   lastTake=m.engine.State.TakeSerial;lastLive=LiveAt();
   // One scan for the eligible parts, including on the compact/expanded resize path.
   var available=new HashSet<int>();
   if(!m.browsing&&entry!=null)
    foreach(var cue in m.engine.Sequence)if(Available(cue))available.Add(cue.GroupIndex);
   foreach(var (i,card,take,badge) in cards){
    bool live=i==lastLive;
    badge.Visibility=live?Visibility.Visible:Visibility.Collapsed;
    take.IsEnabled=!live&&available.Contains(i);
    take.Visibility=take.IsEnabled?Visibility.Visible:Visibility.Collapsed;
#if !MAC
    if(live)take.Visibility=Visibility.Hidden; // reserve the control's width when the live marker replaces it
#endif
    string label=T("Take live")+", "+AutomationProperties.GetName(card);
    AutomationProperties.SetName(take,label);take.ToolTip=label;
   }
   StylePick();
   RevealLivePart();
  }
  void OnStage()=>Do(()=>{var name=Reading=="Numbers"?"Chart numbers":Now?.Chart?.Capo>0?"Chart + capo":"Chart";m.engine.Execute(new CueAction(ActionKind.SetStage,Argument:name));Say($"The stage screen now shows the {name} layout.");});
  // ---- Part and song details ----
  void DrawSide(){
   previewDelay.Stop();pendingPreview=null;sideHead.Children.Clear();editActions.Children.Clear();side.Children.Clear();sideScroll.ScrollToTop();LineBox=null;pending=null;if(Now is not Presentation p)return;ListBox? tabs=null;tabs=m.Segments("Chart details",["Part","Song"],sideTab,i=>{if(i==sideTab)return;m.Dispatcher.BeginInvoke(()=>{if(!Settle()){if(tabs!=null)tabs.SelectedIndex=sideTab;return;}sideTab=i;DrawSide();});});tabs.HorizontalAlignment=HorizontalAlignment.Left;tabs.Margin=new Thickness(0,0,0,4);sideHead.Children.Add(tabs);if(sideTab==0)DrawPart(p);else DrawFacts(p);
  }
  TextBox Field(string label,string value,double? width=null){side.Children.Add(Label(label));var t=new TextBox{Text=value,TextWrapping=TextWrapping.Wrap};if(width is double w){t.Width=w;t.HorizontalAlignment=HorizontalAlignment.Left;}AutomationProperties.SetName(t,label);side.Children.Add(t);return t;}
  void DrawPart(Presentation p){
   var order=Order(p);if(order.Length==0)return;var d=SongCharts.Open(p);var s=d.Sections.Single(x=>x.Id==order[at]);var name=Field("Part name",s.Name);var before=s.Lines.Select(l=>ChartMusic.Write(ChartMusic.Move(ChartMusic.Parse(l),d.Key,d.Target))).ToArray();
   side.Children.Add(Label(d.Target==""?"Lines":string.Format(T("Lines, with chords in {0}"),d.Target)));var box=LineBox=new TextBox{Text=string.Join("\n",before),AcceptsReturn=true,FontFamily=new FontFamily("Consolas"),FontSize=14,MinHeight=120,MaxHeight=264,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top};AutomationProperties.SetName(box,"Chart lines");side.Children.Add(box);
   var nudge=new DockPanel{Margin=new Thickness(0,6,0,0)};var later=m.IconButton("\uE76C","Move the chord at the cursor one letter right (Alt+Right)",()=>Nudge(1));var sooner=m.IconButton("\uE76B","Move the chord at the cursor one letter left (Alt+Left)",()=>Nudge(-1));DockPanel.SetDock(sooner,Dock.Left);DockPanel.SetDock(later,Dock.Left);nudge.Children.Add(sooner);nudge.Children.Add(later);
   var faces=new StackPanel();nudge.Children.Add(PreviewJump(faces));
   var tip=Small("Move chord",12);tip.Margin=new Thickness(8,0,0,0);nudge.Children.Add(tip);side.Children.Add(nudge);
   box.ToolTip=T("Type [G]word to put G over that word. A line with only chords and bars is for the band, and the audience never sees it.");AutomationProperties.SetHelpText(box,(string)box.ToolTip);
   if(order.Count(x=>x==s.Id)>1){var repeated=Note("Changes apply to every repeat.");repeated.Foreground=Ui.Sky;repeated.ToolTip=T("This part is used more than once, and every copy changes together. Right-click it to make a separate copy.");side.Children.Add(repeated);}
   var keep=Primary(m.Mini("Save part",()=>Settle(),"Save part (Ctrl+Enter)"));var drop=m.Mini("Cancel",()=>{pending=null;DrawSide();Say("");});keep.IsEnabled=drop.IsEnabled=false;editActions.Children.Add(keep);editActions.Children.Add(drop);
   var review=ReviewControl(box,before);
   side.Children.Add(Label("Audience",14));
   side.Children.Add(faces);
   string[] prepare(){
    var lines=review.Draft.Prepare(box.Text);
    review.Refresh(lines);return lines;
   }
   void validate(){
    foreach(var line in box.Text.Replace("\r","").Split('\n'))if(ChartMusic.BadBrackets(line))throw new InvalidDataException("Close each chord bracket, like [G]: "+line.Trim());if(name.Text.Trim()=="")throw new InvalidDataException("Give this part a name.");
    }
   Presentation made(){
    validate();
    // Lines nobody touched keep the exact chord names they were written with.
    var now=prepare();var spare=before.Select((l,i)=>(l,i)).ToList();var lines=now.Select(l=>{int k=spare.FindIndex(x=>x.l==l);if(k>=0){var raw=s.Lines[spare[k].i];spare.RemoveAt(k);return raw;}return d.Key==""?l:ChartMusic.Write(ChartMusic.Move(ChartMusic.Parse(l),d.Target,d.Key));}).ToArray();
    var title=name.Text.Trim();return SongCharts.Save(p,d with{Sections=d.Sections.Select(x=>x.Id==s.Id?x with{Name=title,Color=title==s.Name?x.Color:GroupPreset.ColorOf(m.doc,title),Lines=lines}:x).ToArray()});
   }
   var original=string.Join("\n",before);
   void updatePreview(Presentation current){
    var cues=current.Cues.ToDictionary(c=>c.Id);var group=current.Groups.Single(x=>x.Id==s.Id);
    faces.Children.Clear();
    foreach(var id in group.CueIds){
     var c=cues[id];bool blank=string.IsNullOrWhiteSpace(SongCharts.Words(c.Visual)?.Value);
     var cell=AudienceSample(c,blank);
     faces.Children.Add(cell);
    }
   }
   void invalid(Exception error){Say(error.Message,true);faces.Children.Clear();faces.Children.Add(Note(error.Message));}
   void look(){
    // Updating a draft and checking brackets are immediate. Only expensive slide layout waits for typing to pause.
    previewDelay.Stop();pendingPreview=null;
    bool dirty=name.Text!=s.Name||box.Text.Replace("\r","")!=original;
    keep.IsEnabled=drop.IsEnabled=dirty;pending=dirty?()=>{
     var next=made();var held=prepare().Any(row=>ChartAudience.Reviewable(row).Any());
     Put(next,held?T("Part saved. Unchecked words stay on stage."):name.Text.Trim()+" saved.");
    }:null;
    if(!dirty){review.Refresh(before);Say("");updatePreview(p);return;}
    try{validate();}catch(InvalidDataException e){invalid(e);return;}
    Say("Not saved yet.");
    pendingPreview=()=>{
     if(!ReferenceEquals(box,LineBox))return;
     try{updatePreview(made());}catch(Exception e) when(e is InvalidDataException or InvalidOperationException){invalid(e);}
    };
    previewDelay.Start();
   }
   review.Draft.Reviewed=()=>{review.Refresh(review.Draft.Prepare(box.Text));look();};
   name.TextChanged+=(_,_)=>look();box.TextChanged+=(_,_)=>look();box.PreviewKeyDown+=(_,e)=>{var key=e.Key==Key.System?e.SystemKey:e.Key;if(Keyboard.Modifiers==ModifierKeys.Alt&&(key is Key.Left or Key.Right)){Nudge(key==Key.Left?-1:1);e.Handled=true;}else if(key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){Settle();e.Handled=true;}};updatePreview(p);
  }
  internal void Nudge(int by){if(LineBox is not TextBox box)return;box.Focus();var text=box.Text;if(ChartMusic.Nudge(text,box.CaretIndex,by) is not (string,int) made){Say("Put the cursor in a chord first, then move it.",true);return;}if(made.Item1==text){Say("That chord cannot move any further that way.",true);return;}box.Text=made.Item1;box.CaretIndex=made.Item2;}
  void DrawFacts(Presentation p){
   var d=SongCharts.Open(p);var meta=p.Metadata??new SongMetadata();var title=Field("Title",p.Title);var artist=Field("Artist",meta.Artist);var writer=Field("Writer",meta.Author);
   side.Children.Add(Label("Key it was written in"));string[] all=[..ChartMusic.Choices("C"),..ChartMusic.Choices("Am")];var key=new ComboBox{ItemsSource=all,SelectedIndex=Array.FindIndex(all,x=>ChartMusic.SameKey(x,d.Key)),Width=90,HorizontalAlignment=HorizontalAlignment.Left};AutomationProperties.SetName(key,"Key it was written in");side.Children.Add(key);key.ToolTip=T("Change this only if the key was read wrongly. The chords stay as they were written.");AutomationProperties.SetHelpText(key,(string)key.ToolTip);
   var timing=new Grid{Margin=new Thickness(0,0,0,2)};timing.ColumnDefinitions.Add(new());timing.ColumnDefinitions.Add(new());side.Children.Add(timing);
   TextBox timeField(string label,string text,int column){
    var field=new TextBox{Text=text};AutomationProperties.SetName(field,label);
    var group=new StackPanel{Margin=new Thickness(column==1?4:0,0,column==0?4:0,0)};Grid.SetColumn(group,column);
    timing.Children.Add(group);group.Children.Add(Label(label));group.Children.Add(field);return field;
   }
   var speed=timeField("Tempo",d.Tempo,0);var meter=timeField("Time signature",d.Meter,1);var ccli=Field("CCLI song number",meta.Ccli,140);var owner=Field("Copyright",meta.Copyright);
   var keep=Primary(m.Mini("Save details",()=>Settle(),"Save song details"));editActions.Children.Add(keep);var cancel=m.Mini("Cancel",()=>{pending=null;DrawSide();Say("");});editActions.Children.Add(cancel);var used=m.doc.Playlists.Where(x=>!x.Template&&x.Entries.Any(e=>e.PresentationId==p.Id)).Select(x=>x.Name).ToArray();if(used.Length>1)side.Children.Add(Note("Used in "+string.Join(", ",used.Take(5))+(used.Length>5?$" and {used.Length-5} more":"")+". The key, capo and words are the same everywhere."));
   void save(){
    if(title.Text.Trim()=="")throw new InvalidDataException("Give the song a title.");var written=key.SelectedItem as string??d.Key;var next=d with{Tempo=speed.Text.Trim(),Meter=meter.Text.Trim()};if(written!=""&&!ChartMusic.SameKey(written,d.Key))next=next with{Key=written,Target=written};
    Put(SongCharts.Save(p with{Title=title.Text.Trim(),Metadata=meta with{Artist=artist.Text.Trim(),Author=writer.Text.Trim(),Ccli=ccli.Text.Trim(),Copyright=owner.Text.Trim()}},next),"Song details saved.");
   }
   void touched(){pending=save;keep.IsEnabled=cancel.IsEnabled=true;}keep.IsEnabled=cancel.IsEnabled=false;foreach(var t in new[]{title,artist,writer,speed,meter,ccli,owner})t.TextChanged+=(_,_)=>touched();key.SelectionChanged+=(_,_)=>touched();
  }
  // ---- Bringing songs in ----
  internal void Import(){if(!m.CanImport()||!Settle())return;var f=new OpenFileDialog{Multiselect=true,Filter=ChartFiles};if(f.ShowDialog(m)==true)Read(f.FileNames);}
  void Read(string[] files){
   if(!open||!m.CanImport())return;
   _=m.ReadDocuments(files,true,read=>Do(()=>Bring(read)),(text,warning)=>{if(open)Say(text,warning);else m.state.Text=text;},()=>open);
  }
  /// <summary>Adds what was read to the library and the open service in one undo step.</summary>
  public void Bring(ImportRead read,bool? replace=null){
   if(!m.CanImport()||!Settle())return; // A second edit can be in progress while the files are read.
   var session=m.mediaSession;
   var original=m.doc;var existing=read.ReviewTitles(original);
   var how=replace!=null?new ImportChoice(true,replace.Value):read.Songs.Count==0?new(true,false):m.AskImport(false,existing,read.Separate);if(how==null||!ReferenceEquals(original,m.doc)||!open||session!=m.mediaSession||m.importOperation?.IsCancellationRequested==true||!m.CanImport()){Say("Import cancelled. Nothing changed.");return;}
   var notes=new HashSet<string>();if(read.Separate.Length>0)notes.Add(T("Repeated titles were kept as separate presentations."));var next=m.doc;var placed=new List<Guid>();var map=new Dictionary<Guid,Guid>();
   foreach(var s in read.Songs){(next,var p,_)=NativeLinks.AttachAll(next,s,notes);p=m.Colored(p);next=m.PlaceImport(next,read,p,how.Replace,map);placed.Add(map[p.Id]);}
   var planned=read.Plans.SelectMany(x=>x.Items).Select(i=>i.Presentation).OfType<Guid>().ToHashSet();int count=next.Playlists.Length;next=NativeLinks.AddPlans(next,read.Plans,map,notes);var loose=map.Where(x=>!planned.Contains(x.Key)&&!read.StudioSongs.Contains(x.Key)).Select(x=>x.Value).Distinct().ToArray();
   if(InService&&!Fixed&&loose.Length>0){var pl=next.Playlists.Single(x=>x.Id==m.playlist);var fresh=loose.Where(id=>pl.Entries.All(e=>e.PresentationId!=id)).ToArray();if(fresh.Length>0)next=ServicePlanner.WithPlaylist(next,ServicePlanner.Insert(pl,fresh.Select(id=>next.Library.Single(p=>p.Id==id)),int.MaxValue));}
   if(placed.Count==0){ReportImport(T("No charts added."),read.Failures.DefaultIfEmpty("Nothing was found in those files."));return;}
   bool studio=read.StudioSongs.Count>0;int added=next.Playlists.Length-count;
   if(added>0&&!studio)m.playlist=next.Playlists[count].Id;
   try{if(!ReferenceEquals(next,m.doc)){m.Rebase(next);read.Assets.Accept();}}catch{if(added>0&&!studio)m.playlist=m.committedPlaylist;throw;}
   Open(placed[0]);
   var said=studio?string.Format(T("Imported {0} charts and {1} sets."),placed.Count,added):
    placed.Count==1?T("Chart ready."):string.Format(T("{0} charts ready"),placed.Count);
   ReportImport(said,read.Failures.Concat(read.Songs.SelectMany(s=>s.Warnings)).Concat(read.Notes).Concat(notes));
   if(read.Failures.Count>0&&!m.verify)Problems();
  }
  void ReportImport(string summary,IEnumerable<string> details){
   notices=details.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
   reviewImport.Content=string.Format(T("Review ({0})"),notices.Length);
   reviewImport.Visibility=notices.Length==0?Visibility.Collapsed:Visibility.Visible;
   reviewImport.ToolTip=T("Chart import details");
   Say(summary,notices.Length!=0);
  }
  void Problems(){
   if(notices.Length==0)return;
   var panel=new StackPanel{Margin=new Thickness(20)};var w=m.Dialog("Chart import details",panel,560,420);
   foreach(var notice in notices){var line=Note(notice);line.TextWrapping=TextWrapping.Wrap;panel.Children.Add(line);}
   panel.Children.Add(m.Btn("Done",w.Close));
   if(m.verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();m.SaveWindow("chart-import-details.png",w);w.Close();}
   else w.ShowDialog();
  }
  internal void Add(Presentation p,string said){p=m.Colored(p);var next=m.doc with{Library=[..m.doc.Library,p]};if(InService&&!Fixed)next=ServicePlanner.WithPlaylist(next,ServicePlanner.Insert(next.Playlists.Single(x=>x.Id==m.playlist),[p],int.MaxValue));pending=null;m.Rebase(next);Open(p.Id);Say(said);}
  void NewSong()=>Do(()=>{if(!Settle()||m.Prompt("Song title",T("New song"),action:"Create song") is not string title||title.Trim()=="")return;var c=new Cue(Guid.NewGuid(),"Verse 1",Scene.Text(""),[]);Add(new(Guid.NewGuid(),title.Trim(),[c],[new(Guid.NewGuid(),"Verse 1","#3972BD",[c.Id])],[],null,Chart:new()),"Type the first part at the right.");LineBox?.Focus();});
  void Paste()=>Do(()=>{if(!Settle()||m.Prompt("Paste chart","",true,"Add chart","Place chords above the words or inside [brackets].") is not string text||text.Trim()=="")return;bool held=false;var added=SongCharts.FromText(ChartPdf.Plain(text),text.Trim().Split('\n')[0].Trim(),held:_=>held=true);Add(added,"The pasted chart is ready.");if(held)ReportImport(T("Chart added. Review the stage-only words."),[ChartAudience.Guidance]);});
  // ---- Saving copies ----
  (Presentation Song,Guid[] Order)[] Set(){var by=m.doc.Library.ToDictionary(p=>p.Id);return InService?Rundown.ResolveEntries(m.doc,Service).Select(e=>(by[e.PresentationId],ServicePlanner.Sequence(by[e.PresentationId],e))).ToArray():Now is Presentation p?[(p,Order(p))]:[];}
  static string Safe(string s){var t=string.Concat(s.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'-':c)).Trim();return t==""?"Chart":t;}
  void SaveFile(string filter,string name,Func<byte[]> make)=>Do(()=>{
   if(!m.CanWriteWorkspace()||!Settle())return;
   var f=new SaveFileDialog{Filter=filter,FileName=name,OverwritePrompt=true};if(f.ShowDialog(m)!=true||!m.CanWriteWorkspace())return;
   string[] extensions=name.EndsWith(".cho",StringComparison.OrdinalIgnoreCase)?[".cho",".txt"]:[".json"];
   if(!m.ExportPathAllowed(f.FileName,extensions)){Say(m.state.Text,true);return;}
   var destination=new ReviewedExport(f.FileName);
   destination.Write(output=>output.Write(make()));Say(string.Format(T("Saved {0}."),Path.GetFileName(f.FileName)));
  });
  internal (Presentation Song,Guid[] Order,string Note)[] StudioSet(){
   var set=Set();var entries=InService?Rundown.ResolveEntries(m.doc,Service):[];
   return set.Select((x,i)=>{
    var pass=x.Song;
    if(pass.Id==song&&pass.Chart is SongChart chart)pass=pass with{Chart=chart with{PreferNumbers=Reading=="Numbers"}};
    return (pass,x.Order,InService?entries[i].Note:"");
   }).ToArray();
  }
  async void SaveStudio(){
   if(!m.CanWriteWorkspace()||!Settle())return;
   if(m.nativeExport!=null){Say(T("Wait for the current transfer to finish."),true);return;}
   try{
    var set=StudioSet();var title=InService?Service.Name:Need().Title;
    bool include=false;
    if(set.Any(x=>!string.IsNullOrWhiteSpace(x.Note))){
     var reply=MessageBox.Show(m,T("Include private service notes in this file? Anyone with the file can read them."),"Stage Chart Studio",MessageBoxButton.YesNoCancel,MessageBoxImage.None,MessageBoxResult.No);
     if(reply is not (MessageBoxResult.Yes or MessageBoxResult.No))return;include=reply==MessageBoxResult.Yes;
    }
    var dialog=new SaveFileDialog{Filter="Stage Chart Studio|*.stagechart",FileName=Safe(title)+".stagechart"};
    if(dialog.ShowDialog(m)!=true||!m.CanWriteWorkspace())return;
    var path=dialog.FileName;
    if(!m.ExportPathAllowed(path,".stagechart")){Say(m.state.Text,true);return;}
    var destination=new ReviewedExport(path);Say("Saving Stage Chart Studio file…");
    using var stop=m.nativeExport=new CancellationTokenSource();
    try{await Task.Run(()=>destination.Write(output=>output.Write(StageChartStudio.Write(title,set,include)),stop.Token));}
    finally{if(ReferenceEquals(m.nativeExport,stop))m.nativeExport=null;}
    string message=string.Format(T("Saved {0}."),Path.GetFileName(path));
    if(open)Say(message);else m.state.Text=message;
   }catch(OperationCanceledException){if(open)Say(T("Export cancelled. Nothing was saved."));else m.state.Text=T("Export cancelled. Nothing was saved.");}
   catch(Exception e){if(open)Say(e.Message,true);else m.state.Text=e.Message;}
  }
  Presentation Need()=>Now??throw new InvalidOperationException("Choose a song first.");
  void SaveText()=>Do(()=>{if(!Settle())return;var p=Need();SaveFile("ChordPro text|*.cho|Text|*.txt",Safe(p.Title)+".cho",()=>System.Text.Encoding.UTF8.GetBytes(SongCharts.Text(p,Order(p))));});
  void SaveSet()=>Do(()=>{if(!Settle())return;SaveFile("Stage Chart set|*.json",Safe(InService?Service.Name:Need().Title)+".json",()=>System.Text.Encoding.UTF8.GetBytes(SongCharts.Backup(InService?Service.Name:Need().Title,Set())));});
  void SaveNative()=>Do(()=>{if(!Settle())return;var p=Need();m.ExportNativeSong(p,Order(p));});
  void SaveService()=>Do(()=>{if(!m.CanWriteWorkspace()||!Settle())return;var ready=NativePlaylist.Prepare(m.doc,[m.playlist]);var f=new SaveFileDialog{Filter="ProPresenter playlist|*.proPlaylist",FileName=Safe(Service.Name)+".proPlaylist"};if(f.ShowDialog(m)==true&&m.CanWriteWorkspace()){if(!m.ExportPathAllowed(f.FileName,".proPlaylist")){Say(m.state.Text,true);return;}_=m.WriteNative(ready,f.FileName);Say("Exporting. You can keep running the service.");}});
  void Print()=>Do(()=>{if(Settle())m.ChartPagesPanel(Need(),Order(Need()),Set(),Reading,InService);});
  internal ChartStageView? Performing{get;private set;}
  internal void Perform()=>Do(()=>{
   if(!Settle())return;Need();var set=Set();if(set.Length==0)return;int first=InService?Math.Max(0,songs.Items.OfType<ChartRowItem>().Count()==set.Length?songs.SelectedIndex:Array.FindIndex(set,x=>x.Song.Id==song)):0;var entries=InService?Rundown.ResolveEntries(m.doc,Service).Select(e=>(Guid?)e.Id).ToArray():[null];
   Performing=new ChartStageView(()=>m.engine.State,set.Select((x,i)=>(x.Song,x.Order,entries[i])).ToArray(),first,at,Reading){Owner=m,Resources=m.Resources,FontFamily=m.FontFamily};Performing.Closed+=(_,_)=>Performing=null;Performing.Show();
  });
  internal bool TrySaveShortcut(Key key,ModifierKeys modifiers,bool repeat){
   if(!open||m.chartMode!=this||key!=Key.S||modifiers!=ModifierKeys.Control)return false;
   if(!repeat&&m.CanWriteWorkspace()&&Settle()&&m.SaveWorkspace(false))Say("Workspace saved.");
   return true;
  }
  void Keys_(object sender,KeyEventArgs e){
   var key=e.Key==Key.System?e.SystemKey:e.Key;
   if(SongNavigation(key,Keyboard.Modifiers)||TrySaveShortcut(key,Keyboard.Modifiers,e.IsRepeat)){e.Handled=true;return;}
   bool ctrl=Keyboard.Modifiers==ModifierKeys.Control,typing=Keyboard.FocusedElement is TextBox;Action? run=ctrl&&key==Key.P?Print:key==Key.F11?Perform:null;
   if(run==null&&!typing)run=ctrl&&key==Key.Z?()=>Do(m.UndoDraft):ctrl&&key==Key.Y?()=>Do(m.RedoDraft):null;
   if(run==null&&key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true}or ComboBoxItem))run=pending!=null?()=>{pending=null;DrawSide();Say("");if(narrow)browse.Focus();else songs.Focus();}:typing?()=>{if(narrow)browse.Focus();else songs.Focus();}:()=>Do(Close);
   if(run==null&&!typing&&Keyboard.Modifiers==ModifierKeys.None&&Keyboard.FocusedElement is not(ComboBox or ComboBoxItem)&&m.engine.State.Current!=null&&!m.browsing&&(key is Key.Right or Key.PageDown or Key.Left or Key.PageUp))run=()=>Do(key is Key.Right or Key.PageDown?m.ManualNext:m.ManualPrevious);
   if(run!=null){run();e.Handled=true;}
  }
 }
}
