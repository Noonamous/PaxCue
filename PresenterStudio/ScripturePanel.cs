using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
// The Bible view: find a passage, see it as slides, and show any verse at once without adding it to the service.
public partial class MainWindow{
 string BibleFolder=>verify?Path.Combine(VerificationFiles.Folder,"Scripture-test"):Path.Combine(AppPlaces.Home,"Scripture");
 BibleMode? bibleMode;
 void BiblePanel(){RequireEditing();if(activeEditorMode==null)bibleMode=new BibleMode(this);}
 sealed class BibleMode{
  readonly MainWindow m;readonly BibleStore store;readonly TextBlock status;readonly StackPanel content=new(){Margin=new Thickness(12,10,8,14)};readonly WrapPanel cards=new();readonly TextBlock heading=new(){FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(2,0,0,8)};readonly ListBox found=new(){Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new Thickness(0)};
  readonly ComboBox[] pick=[new(),new(),new()];readonly ComboBox book=new();readonly Button back,ahead,save,saveAdd,more;
  readonly Border findBar,optionBar;readonly ScrollViewer results;readonly WrapPanel extras=new();
  bool filling,writingQuery;BibleStyle style;BibleVersion[] versions=[];
  public readonly TextBox Query=new();public BiblePassage? Passage{get;private set;}public Occurrence[] Run{get;private set;}=[];public bool Ready{get;private set;}
  public IReadOnlyList<CueCard> Cards=>cards.Children.OfType<CueCard>().ToArray();public ListBox Found=>found;
  sealed record Hit(Verse Verse){
   public string Reference=>$"{Verse.Book} {Verse.Chapter}:{Verse.Number}";
   public string Words=>Verse.Text;
   public override string ToString()=>Reference+"   "+Words;
  }
  static DataTemplate HitRow(){
   var row=new FrameworkElementFactory(typeof(StackPanel));row.SetValue(FrameworkElement.MarginProperty,new Thickness(4,5,4,5));
   foreach(var name in new[]{"Reference","Words"}){
    var text=new FrameworkElementFactory(typeof(TextBlock));text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(name));
    text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);text.SetValue(TextBlock.ForegroundProperty,name=="Reference"?TextMuted:TextMain);
    text.SetValue(TextBlock.FontSizeProperty,name=="Reference"?12d:14d);row.AppendChild(text);
   }
   return new(){VisualTree=row};
  }
  BibleVersion[] Chosen=>pick.Select(p=>p.SelectedItem as BibleVersion).OfType<BibleVersion>().DistinctBy(v=>v.Id).ToArray();
  public BibleMode(MainWindow main){
   m=main;store=new(m.BibleFolder);style=(m.sessionPrefs.Bible??new()).Normalize();var (mode,body,tools,where)=m.OpenMode("Bible",true,true);status=where;m.MarkTool("Bible");m.modeSave=m.CloseMode;m.modeSong=null;
   save=m.Mini("Save As…",()=>Keep(false),"Save these slides in the library");saveAdd=m.Mini("Add to service",()=>Keep(true),"Save these slides and add them to the open service");foreach(var b in new[]{save,saveAdd}){b.Margin=new Thickness(0,0,6,0);tools.Children.Add(b);}tools.Children.Add(more=m.MenuButton("\uE712","Bible options",("Import a translation…",Import)));tools.Children.Add(m.IconButton("\uE711","Close Bible",m.CloseMode,11));
   var find=new DockPanel{Margin=new Thickness(10,7,10,7)};findBar=new Border{Background=Panel,Child=find};DockPanel.SetDock(findBar,Dock.Top);body.Children.Add(findBar);
   void left(FrameworkElement e,string name,double width){e.Width=width;e.Margin=new Thickness(0,0,6,0);AutomationProperties.SetName(e,name);DockPanel.SetDock(e,Dock.Left);find.Children.Add(e);}
   left(pick[0],"Translation",m.compact?120:150);left(book,"Book",m.compact?110:140);var move=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(move,Dock.Right);find.Children.Add(move);
   var go=Primary(m.Mini("Find",Find));go.Margin=new Thickness(6,0,8,0);move.Children.Add(go);move.Children.Add(back=m.IconButton("\uE76B","Previous passage",()=>Step(-1)));move.Children.Add(ahead=m.IconButton("\uE76C","Next passage",()=>Step(1)));find.Children.Add(m.FilterBox(Query,"Passage or words","Passage or words"));
   Query.ToolTip=T("John 3:16-18, or words to search for");
   var options=new WrapPanel{Margin=new Thickness(10,0,10,4)};optionBar=new Border{Background=Panel,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1),Child=options};DockPanel.SetDock(optionBar,Dock.Top);body.Children.Add(optionBar);
   void option(string label,object[] items,int at,double width,Action<int> set){
    var pair=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,12,4)};
    var t=Small(label,12);t.Margin=new Thickness(0,0,6,0);pair.Children.Add(t);
    var c=new ComboBox{ItemsSource=items,SelectedIndex=at,Width=width};AutomationProperties.SetName(c,label);
    c.SelectionChanged+=(_,_)=>{if(filling||c.SelectedIndex<0)return;set(c.SelectedIndex);Remember();Draw();};pair.Children.Add(c);options.Children.Add(pair);
   }
   void check(string label,bool on,Func<bool,BibleStyle> set){var c=new CheckBox{Content=T(label),IsChecked=on,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,4)};c.Click+=(_,_)=>{style=set(c.IsChecked==true);Remember();Draw();};options.Children.Add(c);}
   option("Verses per slide",Enumerable.Range(1,12).Cast<object>().ToArray(),style.VersesPerSlide-1,58,i=>style=style with{VersesPerSlide=i+1});var themes=(m.doc.Themes??[]).Select(t=>t.Name).ToArray();
   if(themes.Length>0)option("Theme",[T("Plain"),..themes],Math.Max(0,Array.IndexOf(themes,style.Theme)+1),130,i=>style=style with{Theme=i==0?"":themes[i-1]});
   check("Verse numbers",style.Numbers,on=>style=style with{Numbers=on});check("Reference",style.Reference,on=>style=style with{Reference=on});check("Translation name",style.VersionName,on=>style=style with{VersionName=on});
   // Keep the label and the first available selector on one row at compact widths.
   var firstExtra=new StackPanel{Orientation=Orientation.Horizontal};var also=Small("Also show",12);also.Margin=new Thickness(0,0,6,4);firstExtra.Children.Add(also);
   extras.Children.Add(firstExtra);AutomationProperties.SetName(extras,T("Alternate translations"));options.Children.Add(extras);
   for(int i=1;i<3;i++){var c=pick[i];c.Width=m.compact?120:140;c.Margin=new Thickness(0,0,8,4);AutomationProperties.SetName(c,i==1?"Second translation":"Third translation");c.ToolTip=T("Show another translation on the same slide");if(i==1)firstExtra.Children.Add(c);else extras.Children.Add(c);}
   foreach(var c in pick){c.ItemTemplate=NamedTemplate("Name");c.SelectionChanged+=(_,_)=>{if(filling)return;Remember();FillBooks();if(Query.Text.Trim()!="")Find();};}
   book.SelectionChanged+=(_,_)=>{if(filling||book.SelectedItem is not string b)return;Query.Text=b+" 1:1";Query.Focus();Query.Select(b.Length+1,3);};
   body.Children.Add(results=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false});found.ItemTemplate=HitRow();AutomationProperties.SetName(found,T("Verse results"));found.SelectionChanged+=(_,_)=>{if(found.SelectedItem is Hit h){WriteQuery(h.Reference);Find();}};ScrollViewer.SetHorizontalScrollBarVisibility(found,ScrollBarVisibility.Disabled);
   Query.TextChanged+=(_,_)=>{
    if(writingQuery||!Ready||versions.Length==0)return;
    if(Passage!=null||content.Children.Contains(found)||status.Text!=""){ResetResults();Draw();}
   };
   Query.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Find();e.Handled=true;}};
   // Arrow keys and clickers move through the verses, except while typing.
   mode.PreviewKeyDown+=(_,e)=>{if(Keyboard.FocusedElement is TextBox or ComboBox or ComboBoxItem)return;if(e.Key==Key.Escape){m.CloseMode();e.Handled=true;return;}Action? go2=e.Key is Key.Right or Key.PageDown?m.ManualNext:e.Key is Key.Left or Key.PageUp?m.ManualPrevious:null;if(go2==null||!m.engine.LooseLive)return;m.Attempt(go2);e.Handled=true;};
   m.bibleMode=this;Buttons();Load();
  }
  void WriteQuery(string words){writingQuery=true;try{Query.Text=words;}finally{writingQuery=false;}}
  void ResetResults(){
   // Never leave an old passage actionable after changing the query. An already live verse belongs to the engine.
   Passage=null;Run=[];cards.Children.Clear();found.ItemsSource=null;content.Children.Clear();results.ScrollToTop();status.Text="";Buttons();
  }
  async void Load(){
   Ready=false;Buttons();status.Text=T("Reading translations…");string? error=null;
   try{versions=await Task.Run(store.ReadAll);}catch(Exception e){error=e.Message;}
   if(m.bibleMode!=this)return;
   filling=true;var none=new BibleVersion(Guid.Empty,T("None"),"",[]);
   for(int i=0;i<3;i++){pick[i].ItemsSource=i==0?versions:[none,..versions];var was=(style.Versions??[]).ElementAtOrDefault(i);pick[i].SelectedItem=versions.FirstOrDefault(v=>v.Id==was)??(i==0?versions.FirstOrDefault():none);pick[i].Visibility=versions.Length>i?Visibility.Visible:Visibility.Collapsed;}
   extras.Visibility=versions.Length>1?Visibility.Visible:Visibility.Collapsed;
   filling=false;FillBooks();Ready=true;ResetResults();
   if(versions.Length==0){
    var note=Note("Import a translation you may use to find passages and prepare slides.");note.FontSize=14;note.Foreground=TextMain;note.Margin=new Thickness(0,18,0,12);content.Children.Add(note);
    var b=Primary(m.Btn("Import a translation…",Import));b.HorizontalAlignment=HorizontalAlignment.Left;b.ToolTip="Zefania, OSIS, OpenSong, USFM, USX, TSV, ZIP";content.Children.Add(b);
   }else{if(!string.IsNullOrWhiteSpace(Query.Text))Find();else Draw();Query.Focus();}
   if(error!=null)status.Text=error;Buttons();
  }
  BibleVersion[] Used()=>Chosen.Where(v=>v.Id!=Guid.Empty).ToArray();
  void FillBooks(){filling=true;book.ItemsSource=Used().FirstOrDefault() is BibleVersion v?BiblePassage.Books(v):[];filling=false;}
  void Remember(){style=style with{Versions=pick.Select(p=>p.SelectedItem is BibleVersion v?v.Id:Guid.Empty).Where(id=>id!=Guid.Empty).Distinct().ToArray()};m.sessionPrefs=m.sessionPrefs with{Bible=style};m.StorePreferences();}
  void Buttons(){
   findBar.Visibility=optionBar.Visibility=more.Visibility=Ready&&versions.Length>0?Visibility.Visible:Visibility.Collapsed;
   save.Visibility=saveAdd.Visibility=Ready&&Run.Length>0?Visibility.Visible:Visibility.Collapsed;
   var first=Used().FirstOrDefault();back.IsEnabled=first!=null&&Passage?.Beside(first,-1)!=null;ahead.IsEnabled=first!=null&&Passage?.Beside(first,1)!=null;save.IsEnabled=saveAdd.IsEnabled=Run.Length>0;}
  void Try(Action a){try{a();}catch(Exception e) when(e is InvalidDataException or InvalidOperationException or IOException){status.Text=e.Message;}}
  public void Find()=>Try(()=>{
   ResetResults();var first=Used().FirstOrDefault()??throw new InvalidOperationException("Import a translation first.");var words=Query.Text.Trim();if(words=="")throw new InvalidDataException("Type a passage or some words.");
   if(BiblePassage.LooksLikeReference(words)){Passage=BiblePassage.Find(first,words);Draw();return;}
   var hits=Scripture.Search(first,words).Select(h=>new Hit(h.Verse)).ToArray();found.ItemsSource=hits;
   if(hits.Length is 0 or 100){heading.Text=T(hits.Length==0?"No matching verses":"First 100 verses");content.Children.Add(heading);}
   content.Children.Add(found);Buttons();
  });
  public void Step(int direction)=>Try(()=>{if(Used().FirstOrDefault() is not BibleVersion v||Passage?.Beside(v,direction) is not BiblePassage next)return;Passage=next;WriteQuery(next.Reference);Draw();});
  void Draw()=>Try(()=>{
   var used=Used();if(used.Length==0)return;if(Passage==null){if(content.Children.Contains(found))return;content.Children.Clear();content.Children.Add(Note("Find a passage to preview slides."));Buttons();return;}
   // Slides already on screen stay as they are. Only the choices here change.
   Run=[];cards.Children.Clear();content.Children.Clear();results.ScrollToTop();Buttons();
   var cues=Passage.Slides(used,style,(m.doc.Themes??[]).FirstOrDefault(t=>t.Name==style.Theme));Run=BiblePassage.Loose(Passage.Reference,cues);content.Children.Add(cards);
   for(int i=0;i<Run.Length;i++){
    cards.Children.Add(m.LooseCard(Run,i));
   }
   filling=true;book.SelectedItem=book.Items.OfType<string>().FirstOrDefault(b=>b.Equals(Passage.Book,StringComparison.OrdinalIgnoreCase));filling=false;status.Text=Passage.Reference;Buttons();
  });
  public void Sync(){foreach(var c in Cards)m.StyleLoose(c);}
  void Import()=>Try(()=>{
   var f=new OpenFileDialog{Multiselect=true,Filter="Bible files|*.xml;*.osis;*.usx;*.usfm;*.sfm;*.zip;*.tsv;*.txt"};if(f.ShowDialog(m)!=true)return;var name=m.Prompt("Translation name",Path.GetFileNameWithoutExtension(f.FileName));if(string.IsNullOrWhiteSpace(name))return;var copyright=m.Prompt("Copyright notice shown on slides","");if(copyright==null)return;
   var v=BibleFormats.Import(name,copyright,f.FileNames);store.Save(v);if(versions.Length==0)style=style with{Versions=[v.Id]};Load();
  });
  void Keep(bool add)=>Try(()=>{if(Passage==null||Run.Length==0)return;var title=m.verify?Passage.Reference:m.Prompt("Save as",Passage.Reference);if(!string.IsNullOrWhiteSpace(title))Keep(title,add);});
  void Keep(string title,bool add){
   var p=BiblePassage.Save(title,Run.Select(o=>o.Cue).ToArray());var next=m.doc with{Library=[..m.doc.Library,p]};
   if(add){var list=next.Playlists.Single(x=>x.Id==m.playlist);if(!string.IsNullOrWhiteSpace(list.SmartQuery))throw new InvalidOperationException("A smart playlist fills itself. Open another playlist first.");next=ServicePlanner.WithPlaylist(next,ServicePlanner.Insert(list,[p],ServicePlanner.Lines(list).Count()));}
   m.Rebase(next);status.Text=add?$"Saved {p.Title} and added it to the service.":$"Saved {p.Title} in the library.";
  }
 }
 // The same card as the service grid, for slides that belong to no playlist.
 CueCard LooseCard(Occurrence[] run,int index){
  var card=new CueCard{FocusVisualStyle=(Style)this.FindResource("OperatorFocus"),Background=Tone("#0C0E11"),Margin=new Thickness(0,0,8,8),BorderThickness=new Thickness(2),Cursor=Cursors.Hand};Bind(card,run[index],index);GuardCuePress(card,true);card.Take=()=>Attempt(()=>{PauseForManual();engine.TakeLoose(run,index);});card.Width=cardWidth;card.Height=Math.Round((cardWidth-4)*9/16)+24;Realize(card);StyleLoose(card);return card;
 }
 void StyleLoose(CueCard card){
  var s=engine.State;bool live=!s.AudienceBlack&&s.Layers.ContainsKey(Plane.Slide)&&ReferenceEquals(s.Current,card.Cue),next=engine.LooseLive&&ReferenceEquals(s.Next,card.Cue);card.BorderBrush=live?Accent:card.Edge;if(card.Tag1==null)return;
  card.Tag1.Text=live?LiveLabel:next?T("Next"):"";card.Tag1.Visibility=live||next?Visibility.Visible:Visibility.Collapsed;card.Tag1.Background=live?Accent:Tone("#EA161B22");card.Tag1.Foreground=live?System.Windows.Media.Brushes.Black:TextMain;
 }
}
