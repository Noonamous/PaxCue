using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// The backgrounds people here have made, and putting one on slides. The beginnings can only be opened and changed,
// so whatever ends up behind the words was made by somebody.
public partial class MainWindow{
 Window? livingWindow;LivingMaker? livingMaker;
 internal sealed record LivingPlace(string Label,Action<LivingUse?> Put);
 void LivingForSelected(){var o=engine.Cursor>=0&&engine.Cursor<engine.Sequence.Count?engine.Sequence[engine.Cursor]:engine.Sequence.FirstOrDefault();if(Selected is Presentation p&&o?.Presentation!=p.Id)o=engine.Sequence.FirstOrDefault(x=>x.Presentation==p.Id);LivingPanel(o??throw new InvalidOperationException("Add a song or slide first."));}
 void LivingPanel(Occurrence o){
  RequireEditing();if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");var c=CueOf(o);var p=SongOf(o);
  void put(LivingUse? use,Guid[] ids,string where)=>Edit(o,x=>SlideEdits.Living(x,ids,use),(use==null?"The moving background is off ":use.Design.Name+" is on ")+where+". The live screen changes when you next take a slide.");
  OpenLiving(c.Visual,o,c.Visual.BackgroundEffect?.Living,[new("Use on the whole song",u=>put(u,SongOf(o).Cues.Select(x=>x.Id).ToArray(),"every slide in "+p.Title)),new("Use on this group",u=>put(u,SongOf(o).Groups.Single(g=>g.Id==o.Group).CueIds,o.Section)),new("Use on this slide",u=>put(u,[o.CueId],"this slide"))],this);
 }
 internal void OpenLiving(Scene slide,Occurrence? song,LivingUse? now,LivingPlace[] places,Window owner){
  RequireEditing();livingWindow?.Close();if(livingWindow!=null)return;var sample=slide.Elements.Any(e=>e.Type==ShapeType.Text&&!string.IsNullOrWhiteSpace(e.Value))?slide:slide with{Elements=[..slide.Elements,Scene.Text("Let the morning shine\nSing together").Elements[0]]};
  var root=new DockPanel{Margin=new Thickness(18,16,16,16)};
  var w=new Window{
   Title=T("Living backgrounds"),Owner=owner,Width=Math.Min(1220,SystemParameters.WorkArea.Width),
   Height=Math.Min(800,SystemParameters.WorkArea.Height),MinWidth=860,MinHeight=520,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.Ground,Foreground=TextMain,
   FontFamily=FontFamily,FontSize=13,ShowInTaskbar=false,Resources=Resources,Content=root
  };
  WindowFrame.Dress(w);
  livingWindow=w;
  var side=new StackPanel();
  var put=new StackPanel();
  GalleryDetails(root,side,put);
  var head=new DockPanel{Margin=new Thickness(4,0,6,14)};
  DockPanel.SetDock(head,Dock.Top);
  root.Children.Add(head);
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  DockPanel.SetDock(row,Dock.Right);
  head.Children.Add(row);
  var search=GallerySearch(w,head,"Find a background");
  var shelfRow=new WrapPanel{Margin=new Thickness(4,0,4,10)};
  DockPanel.SetDock(shelfRow,Dock.Top);
  root.Children.Add(shelfRow);
  var page=new StackPanel();
  var list=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
  root.Children.Add(list);
  var preview=new Surface{Alive=true,Own=true,Song=song};
  AutomationProperties.SetName(preview,T("Background preview"));
  side.Children.Add(new DesignPreview(preview));
  var title=new TextBlock{FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,12,0,3),TextTrimming=TextTrimming.CharacterEllipsis};
  side.Children.Add(title);
  var by=Small("",13);
  side.Children.Add(by);
  var hint=Note("");
  LiveRegions.Region(hint);
  hint.Margin=new Thickness(0,6,0,8);
  side.Children.Add(hint);
  var actions=new WrapPanel{Margin=new Thickness(0,2,0,0)};
  side.Children.Add(actions);
  var settings=new StackPanel{Margin=new Thickness(0,10,0,0)};
  side.Children.Add(settings);
  var surfaces=new List<Surface>();LivingDesign? chosen=null;bool starter=false;string? invalidSpeed=null;
  var mood=new ComboBox{ItemsSource=LivingMood.Names.Select(T).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(LivingMood.Names,now?.Mood))};AutomationProperties.SetName(mood,T("Mood"));var match=new CheckBox{Content=T("Use this slide's colors"),IsChecked=now?.MatchTheme==true,Margin=new Thickness(0,10,0,2)};match.IsEnabled=LivingColor.Read(slide.Background)!=null;if(!match.IsEnabled){match.IsChecked=false;match.ToolTip=T("This slide has no background color to follow.");}
  var strong=new Slider{Minimum=.1,Maximum=1,Value=now?.Strength??1};AutomationProperties.SetName(strong,T("Brightness"));double known=LivingMood.Tempo(song?.Pace);var pace=new TextBox{Width=64,Text=now?.Bpm>0?now.Bpm.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture):""};AutomationProperties.SetName(pace,T("Song speed"));
  settings.Children.Add(Small("Mood",12));mood.Margin=new Thickness(0,4,0,0);settings.Children.Add(mood);settings.Children.Add(match);var brightness=new DockPanel{Margin=new Thickness(0,6,0,0)};
  var level=Ui.Words(strong.Value.ToString("P0"),12,Ui.Text);DockPanel.SetDock(level,Dock.Right);brightness.Children.Add(level);brightness.Children.Add(Small("Brightness",12));
  settings.Children.Add(brightness);strong.Margin=new Thickness(0,3,0,6);settings.Children.Add(strong);settings.Children.Add(Small("Song speed",12));
  var beat=new DockPanel{Margin=new Thickness(0,4,0,0)};
  var speed=new Grid();speed.Children.Add(pace);beat.Children.Add(speed);
  var tempo=Ui.Words((known>0?known:LivingRecipe.UsualTempo).ToString("0.#"),12,Ui.Soft);
  tempo.IsHitTestVisible=false;tempo.Margin=new Thickness(10,0,0,0);
  speed.Children.Add(tempo);
  pace.ToolTip=known>0?T("Empty follows the song")+$" ({known:0.#} BPM)":T("No speed set for this song. 72 BPM is used.");var taps=new List<double>();var tap=Mini("Tap the beat",()=>{double at=Environment.TickCount64/1000d;if(taps.Count>0&&at-taps[^1]>2.5)taps.Clear();taps.Add(at);if(taps.Count>8)taps.RemoveAt(0);if(taps.Count>2)pace.Text=Math.Clamp(Math.Round(60*(taps.Count-1)/(taps[^1]-taps[0])),30,240).ToString("0");});var unit=Ui.Words("BPM",12,Ui.Soft);unit.Margin=new Thickness(6,0,12,0);beat.Children.Add(unit);tap.Margin=new Thickness(0);tap.HorizontalAlignment=HorizontalAlignment.Left;beat.Children.Add(tap);settings.Children.Add(beat);
  double typed(){if(pace.Text.Trim()=="")return 0;if(double.TryParse(pace.Text.Trim(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var v)&&v is >=30 and <=240)return v;throw new InvalidDataException(T("Song speed is a number from 30 to 240."));}
  LivingUse use()=>new(chosen??throw new InvalidOperationException("Choose a background first."),LivingMood.Names[Math.Max(0,mood.SelectedIndex)],match.IsChecked==true,Math.Round(strong.Value,3),starter?0:typed());
  void render(){
   tempo.Visibility=pace.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   level.Text=strong.Value.ToString("P0");
   try{
    preview.Behind=chosen==null&&song!=null?SlidePicture.Behind(song.Cue):null;
    // The removal preview must show the same stationary background as the saved slide.
    var effect=chosen==null?SlideEdits.Plain(sample.BackgroundEffect):(sample.BackgroundEffect??new()) with{Living=use()};
    preview.Preview(sample with{BackgroundEffect=effect});
    if(invalidSpeed!=null&&hint.Text==invalidSpeed)hint.Text="";
    invalidSpeed=null;pace.ClearValue(TextBox.BorderBrushProperty);
   }catch(Exception e){
    hint.Text=e.Message;
    if(e is InvalidDataException){invalidSpeed=e.Message;pace.BorderBrush=Ui.Bad;}
   }
  }
  void attempt(Action a){try{a();}catch(Exception e){hint.Text=e.Message;}}
  void make(LivingDesign start){
   if(livingMaker!=null){livingMaker.Activate();return;}var m=livingMaker=new LivingMaker(w,Resources,start,sample,song,verify);if(verify){m.Opacity=0;m.ShowActivated=false;}
   m.Closed+=(_,_)=>livingMaker=null;m.PreviewKeyDown+=(_,e)=>{if(e.Key is Key.F8 or Key.F9)e.Handled=DispatchOperatorKey(e.Key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);};
   m.Keep=d=>{int used=doc.Library.SelectMany(x=>x.Cues).Count(x=>x.Visual.BackgroundEffect?.Living is LivingUse u&&u.Design.Id==d.Id&&u.Design.Mark!=d.Mark);Rebase(SlideEdits.Renew(doc,d));show(d,false);fill();hint.Text=used>0?$"Saved, and {used} slide{(used==1?"":"s")} that use it now have the new version.":T("Saved with your backgrounds.");};
   m.Show();
  }
  static LivingDesign copy(LivingDesign d,string name,string by)=>d with{Id=Guid.NewGuid(),Name=name,MadeBy=by,Layers=d.Layers.Select(l=>l with{Id=Guid.NewGuid()}).ToArray()};
  string maker()=>(doc.Backgrounds??[]).LastOrDefault(b=>b.MadeBy!="")?.MadeBy??"";
  void show(LivingDesign? d,bool beginning){
   // Starters have no editable sliders. Use their recipe key so switching templates
   // cannot show a leftover frame from the currently saved moving background.
   chosen=d;starter=beginning;preview.Own=!starter;title.Text=d==null?T("No moving background"):beginning?T(d.Name):d.Name;title.ToolTip=title.Text;
   by.Text=d==null||beginning||d.MadeBy==""?"":T("Made by")+" "+d.MadeBy;by.ToolTip=by.Text;by.TextTrimming=TextTrimming.CharacterEllipsis;
   by.Visibility=by.Text==""?Visibility.Collapsed:Visibility.Visible;
   hint.Text=d==null?T("Choose a background to preview it on this slide."):"";
   actions.Children.Clear();put.Children.Clear();settings.Visibility=d!=null&&!beginning?Visibility.Visible:Visibility.Collapsed;
   if(d!=null&&beginning){
    var customize=Primary(Mini("Make it yours",()=>make(copy(d,T(d.Name),maker()))));
    customize.ToolTip=T("Open it, change it with your own hand, and save it under your name.");customize.MinHeight=36;put.Children.Add(customize);
    hint.Text=d.Layers.Any(l=>l.Kind=="Strings")?T("Drag points, change the light and motion, or save a still. Your live slide stays unchanged while you design."):T("Start with a copy. Paint new layers, try a palette or choose a still frame.");
   }
   if(d!=null&&!beginning){
    bool kept=(doc.Backgrounds??[]).Any(b=>b.Id==d.Id);actions.Children.Add(Mini("Change it",()=>make(d)));actions.Children.Add(Mini("Make a copy",()=>make(copy(d,d.Name.Length>70?d.Name:d.Name+" 2",maker()))));actions.Children.Add(Mini("Save as a file…",()=>attempt(()=>{var f=new Microsoft.Win32.SaveFileDialog{Filter="Living background|*"+LivingFile.Extension,FileName=string.Concat(d.Name.Split(Path.GetInvalidFileNameChars()))};if(f.ShowDialog(w)==true){LivingFile.Write(f.FileName,d);hint.Text=T("Saved. Open it on another computer from this window.");}})));
    if(kept)actions.Children.Add(Mini("Remove",()=>attempt(()=>{Rebase(doc with{Backgrounds=doc.Backgrounds!.Where(b=>b.Id!=d.Id).ToArray()});show(null,false);fill();hint.Text=T("Removed from this list. Slides that use it keep it. Undo brings it back.");})));
    var local=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(-3,0,-3,0)};
    foreach(var x in places){
     var b=Mini(x.Label,()=>attempt(()=>{x.Put(use());w.Close();}));
     if(put.Children.Count==0){
      b.MinHeight=36;b.Margin=new Thickness(0,0,0,7);
      put.Children.Add(Primary(b));
     }else{
      b.MinHeight=33;b.Margin=new Thickness(3,0,3,0);
      if(b.Content is string label)b.Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
      local.Children.Add(b);
     }
    }
    if(local.Children.Count>0)put.Children.Add(local);
   }
   if(d==null&&now!=null)foreach(var x in places)put.Children.Add(Mini(x.Label.Replace("Use on","Turn it off on"),()=>attempt(()=>{x.Put(null);w.Close();})));
   put.Visibility=put.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
   render();foreach(var t in Within<Button>(page))if(t.Tag is LivingDesign k)MarkPreview(t,k.Id==d?.Id);
  }
  Button tile(LivingDesign d,bool beginning){
   var s=new Surface();s.Preview(new Scene(d.Name,[]){BackgroundEffect=new(Living:new(d))});surfaces.Add(s);
   var b=PreviewChoice(s,beginning?T(d.Name):d.Name,(beginning?"Begin with ":"Background ")+d.Name,beginning?null:d.MadeBy==""?T("Made here"):T("Made by")+" "+d.MadeBy);
   b.Tag=d;b.Click+=(_,_)=>show(d,beginning);b.MouseDoubleClick+=(_,_)=>make(beginning?copy(d,T(d.Name),maker()):d);b.MouseEnter+=(_,_)=>s.Alive=true;b.MouseLeave+=(_,_)=>s.Alive=b.IsKeyboardFocusWithin;
   b.GotKeyboardFocus+=(_,_)=>s.Alive=true;b.LostKeyboardFocus+=(_,_)=>s.Alive=b.IsMouseOver;return b;
  }
  var allStarts=LivingStarts.All();var starts=allStarts.Skip(9).Concat(allStarts.Take(9));
  int scope=0;
  var openFile=Mini("Open from a file…",()=>attempt(()=>{
   var f=new Microsoft.Win32.OpenFileDialog{Filter="Living background|*"+LivingFile.Extension};
   if(f.ShowDialog(w)==true){
    var d=Bring(f.FileName);
    search.Clear();
    show(d,false);
    fill();
    hint.Text=T("Added to your backgrounds.");
   }
  }));
  var fresh=Mini("Paint a new one",()=>make(LivingStarts.Blank() with{MadeBy=maker()}));
  foreach(var action in new[]{openFile,fresh}){
   action.MinHeight=32;
   action.Margin=new Thickness(6,0,0,0);
   row.Children.Add(action);
  }
  var sources=Segments("Backgrounds",["All","Made here","Design starters"],scope,i=>{
   scope=i;
   list.ScrollToTop();
   fill();
  });
  sources.Margin=new Thickness(0,0,12,4);
  shelfRow.Children.Add(sources);
  if(now!=null){
   var none=Mini("No moving background",()=>show(null,false));
   none.MinHeight=30;
   shelfRow.Children.Add(none);
  }
  void fill(){
   page.Children.Clear();
   foreach(var s in surfaces)s.StopRenderingTimers();
   surfaces.Clear();
   var saved=doc.Backgrounds??[];
   bool matches(LivingDesign d)=>GalleryMatch(search,d.Name,T(d.Name),d.MadeBy);
   var shelf=PreviewShelf(206,3);
   if(scope!=2){
    if(now!=null&&saved.All(b=>b.Id!=now.Design.Id)&&matches(now.Design))shelf.Children.Add(tile(now.Design,false));
    foreach(var d in saved.Reverse().Where(matches))shelf.Children.Add(tile(d,false));
   }
   if(scope!=1)foreach(var d in starts.Where(matches))shelf.Children.Add(tile(d,true));
   if(shelf.Children.Count>0)page.Children.Add(shelf);
   else if(search.Text.Trim().Length>0)page.Children.Add(NoGalleryResults(search));
   else page.Children.Add(Note("Paint a new background or save a design starter to see it here."));
   foreach(var t in Within<Button>(page))if(t.Tag is LivingDesign k)MarkPreview(t,k.Id==chosen?.Id);
  }
  search.TextChanged+=(_,_)=>{list.ScrollToTop();fill();};
  mood.SelectionChanged+=(_,_)=>render();match.Click+=(_,_)=>render();strong.ValueChanged+=(_,_)=>render();pace.TextChanged+=(_,_)=>render();
  w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&Keyboard.FocusedElement is not ComboBox{IsDropDownOpen:true}){w.Close();e.Handled=true;}else if(e.Key is Key.F8 or Key.F9)e.Handled=DispatchOperatorKey(e.Key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);};
  // A painting in progress is asked about before this window goes, and keeps it open when the answer is no.
  w.Closing+=(_,e)=>{if(livingMaker is LivingMaker m){m.Activate();m.Close();e.Cancel=livingMaker!=null;}};
  w.Closed+=(_,_)=>{if(livingWindow==w)livingWindow=null;preview.StopRenderingTimers();foreach(var s in surfaces)s.StopRenderingTimers();};fill();show(now?.Design,false);if(verify){w.Opacity=0;w.ShowActivated=false;}w.Show();
 }
 LivingDesign Bring(string path){var d=LivingFile.Read(path);if((doc.Backgrounds??[]).FirstOrDefault(b=>b.Id==d.Id) is LivingDesign same){if(same.Mark==d.Mark)return same;d=d with{Id=Guid.NewGuid()};}Rebase(doc with{Backgrounds=[..doc.Backgrounds??[],d]});return d;}
}
public sealed partial class VisualEditor{
 void EditLiving(){
  CommitWords();CommitFields();if(Owner is not MainWindow main&&(main=(hostedOwner as MainWindow)!)==null)throw new InvalidOperationException("Open the slide from the main window to use a living background.");
  main.OpenLiving(author.Current,preview.Song,author.Current.BackgroundEffect?.Living,[new("Use on this slide",use=>{author.Commit(author.Current with{BackgroundEffect=use==null?SlideEdits.Plain(author.Current.BackgroundEffect):(author.Current.BackgroundEffect??new()) with{Living=use}});Refresh();})],hostedOwner??this);
 }
}
