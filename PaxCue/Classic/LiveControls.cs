using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Preview, layer clears and the controls used during a service. Everything here acts on the
// live program directly; anything that edits a preset opens its own window.
public partial class MainWindow{
 // A vertical scrollbar can narrow the preview just enough to make the
 // scrollbar disappear. Calculate size during this measure pass, not in a
 // later SizeChanged event that feeds the old height into the next pass.
#if !MAC
 sealed class SixteenByNine:Grid{
  protected override Size MeasureOverride(Size available){
   if(!double.IsFinite(available.Width))return base.MeasureOverride(available);
   var desired=new Size(available.Width,Math.Min(available.Height,Math.Round(available.Width*9/16)));
   base.MeasureOverride(desired);
   return desired;
  }
 }
#endif
 static Grid PreviewBox(){
#if MAC
  var host=new Grid{Background=Brushes.Black,ClipToBounds=true};
  host.SizeChanged+=(_,e)=>{if(e.WidthChanged&&host.ActualWidth>0)host.Height=Math.Round(host.ActualWidth*9/16);};
  return host;
#else
  return new SixteenByNine{Background=Brushes.Black,ClipToBounds=true};
#endif
 }

 FrameworkElement? livePanel;Button? programAudioClear;
 static TextBlock LiveCaption(string name,double size){
  string label=T(name);
  var caption=new TextBlock{Text=label,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,4,0,0),HorizontalAlignment=HorizontalAlignment.Stretch,TextAlignment=TextAlignment.Center};
  var brief=name switch{"Message" or "Messages"=>T("Text"),"Props"=>T("Art"),"Notices"=>T("News"),"Slide"=>T("Page"),"Timers"=>T("Time"),"Stage"=>T("Stage"),_=>label};
  if(brief!=label&&brief.Length<label.Length){
   caption.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));double minimum=caption.DesiredSize.Width+2;
   caption.SizeChanged+=(_,e)=>{if(e.WidthChanged)caption.Text=e.NewSize.Width<minimum?brief:label;};
  }
  return caption;
 }
 readonly StackPanel timerRows=new(),stageRows=new(),overlayRows=new(),lookRows=new(),macroRows=new();readonly TextBlock serviceTimer=new(){FontSize=24,FontFamily=Ui.Display,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center};
 sealed record TimerCell(Guid Id,string Name,TextBlock Value,Button Run,Button[] ActiveCommands){
  public string? ActionLabel;
 }
 readonly List<TimerCell> timerCells=[];readonly List<(string Name,Button Button)> lookButtons=[];object? controlsFor;Button? followButton,calendarButton,muteButton,stopCountdown;
 readonly WrapPanel countdownAdjust=new();

 // ---- Library rows ----------------------------------------------------------------------
 sealed record SongRow(Presentation Song,string Snippet){public string Title=>Song.Title;public string Identity=>LibrarySearch.Identity(Song);public override string ToString()=>Title+", "+Identity;}
 static Presentation? Song(object? row)=>(row as SongRow)?.Song;
 SongRow[] SongRows(Presentation[] songs){var terms=LibrarySearch.Parse(searchBox.Text);return songs.Select(p=>new SongRow(p,terms.Length==0?"":LibrarySearch.Snippet(p,terms))).ToArray();}
 void SelectSong(Guid? id){var was=refreshing;var rows=library.Items.OfType<SongRow>();refreshing=true;library.SelectedItem=rows.FirstOrDefault(r=>r.Song.Id==id)??rows.FirstOrDefault();refreshing=was;if(library.SelectedItem!=null)library.ScrollIntoView(library.SelectedItem);if(!was&&library.Visibility==Visibility.Visible&&Selected!=null)BrowseSelected();}
 void ShowLibraryCount(int shown)=>detailTitle.Text=shown==doc.Library.Length?$"{shown:N0} presentation{(shown==1?"":"s")}":shown==0?"No matches. Try fewer words.":$"{shown:N0} of {doc.Library.Length:N0}";

 FrameworkElement BuildLivePanel(){
  var right=new DockPanel();
  // The picture runs from edge to edge, with what it is doing written on it.
  var previewHost=PreviewBox();previewHost.Children.Add(audiencePreview);previewHost.Children.Add(stagePreview);nothingMark=Icon("\uE768",24,TextMuted);nothingOn.Children.Add(nothingMark);nothingOn.Children.Add(nothingWords);previewHost.Children.Add(nothingOn);stagePreview.Visibility=Visibility.Collapsed;AutomationProperties.SetName(audiencePreview,"Audience preview");AutomationProperties.SetName(stagePreview,"Stage preview");DockPanel.SetDock(previewHost,Dock.Top);right.Children.Add(previewHost);
  // One button per layer. A lit button means that layer is on screen, and a press takes it off.
  var layers=new UniformGrid{Rows=1};var layerBar=FullOnly(new Border{Child=layers,Background=Ui.Glass,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1)});
  void clear(string glyph,string word,string tip,Plane plane,Action? special=null){var b=IconButton(glyph,tip,special??(()=>engine.Execute(new CueAction(ActionKind.ClearPlanes,plane))),14);var mark=(TextBlock)b.Content;mark.ClearValue(TextBlock.ForegroundProperty);b.Content=null;b.Content=new StackPanel{Children={mark,LiveCaption(word,10.5)}};b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Foreground=TextMuted;b.Width=double.NaN;b.Height=46;b.Margin=new Thickness(1,2,1,2);layers.Children.Add(b);if(plane!=Plane.None)clearLayers.Add((b,plane));else programAudioClear=b;}
  clear("\uE8D6","Audio","Stop all audio",Plane.None,StopProgramAudio);clear("\uE724","Message","Clear audience messages",Plane.Message);clear("\uE81E","Props","Clear props",Plane.Prop);clear("\uE789","Notices","Clear announcements",Plane.Announcement);clear("\uE8E4","Slide","Clear slide layer (F9)",Plane.Slide,ManualClear);clear("\uE91B","Media","Clear media layer",Plane.Media);clear("\uE714","Input","Clear and stop live video input",Plane.Input,StopLiveInput);
  var head=new DockPanel{Margin=new Thickness(6,3,6,3)};var headTools=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(headTools,Dock.Right);head.Children.Add(headTools);
  programStatus.VerticalAlignment=VerticalAlignment.Center;programStatus.FontSize=12;programStatus.FontWeight=FontWeights.SemiBold;var tag=new StackPanel{Orientation=Orientation.Horizontal};tag.Children.Add(liveDot);tag.Children.Add(programStatus);liveTag.Child=tag;headTools.Children.Add(liveTag);headTools.Children.Add(FullOnly(IconButton("\uE7E8","Black out the audience (F8)",ManualBlack)));headTools.Children.Add(FullOnly(IconButton("\uE894","Clear everything",PerformClearGroup)));headTools.Children.Add(FullOnly(IconButton("\uE7F4","Open and close screens",ScreensPanel)));
  previewSelect=new ComboBox{ItemsSource=new[]{T("Audience"),T("Stage")},SelectedIndex=0,MinWidth=112,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(previewSelect,"Preview");previewSelect.SelectionChanged+=(_,_)=>{if(fillingPreview)return;int at=previewSelect.SelectedIndex;previewScreen=at>1&&at-2<previewScreens.Length?previewScreens[at-2].Id:null;bool stageOn=at==1||PreviewProfile is {Stage:true};audiencePreview.Visibility=stageOn?Visibility.Collapsed:Visibility.Visible;stagePreview.Visibility=stageOn?Visibility.Visible:Visibility.Collapsed;DrawPreviews(engine.State);SyncLight(engine.State);};head.Children.Add(previewSelect);var headBar=new Border{Background=Bench,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1),Child=head};DockPanel.SetDock(headBar,Dock.Top);right.Children.Add(headBar);DockPanel.SetDock(layerBar,Dock.Top);right.Children.Add(layerBar);right.Children.Add(FullOnly(BuildNextDeck()));
  var playing=new StackPanel();transport.Visibility=Visibility.Collapsed;playing.Children.Add(MakeTransport());playing.Children.Add(transport);transport.Margin=new Thickness(10,2,10,5);deckStatus.Margin=new Thickness(10,3,10,5);playing.Children.Add(deckStatus);var playBar=FullOnly(new Border{Child=playing});DockPanel.SetDock(playBar,Dock.Top);right.Children.Add(playBar);
  var tab=FullOnly(new TabControl{Background=Brushes.Transparent});var under=new Grid();under.Children.Add(tab);under.Children.Add(BuildSundaySide());right.Children.Add(under);
  StackPanel section(string name,string glyph){var p=new StackPanel{Margin=new Thickness(12,4,12,12)};var mark=Icon(glyph,15);mark.ClearValue(TextBlock.ForegroundProperty);var page=new TabItem{Header=new StackPanel{Children={mark,LiveCaption(name,11)}},ToolTip=T(name),Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false}};AutomationProperties.SetName(page,name);tab.Items.Add(page);return p;}
  Grid entry(FrameworkElement box,params Button[] buttons){var g=new Grid{Margin=new Thickness(0,0,-4,2)};g.ColumnDefinitions.Add(new());box.Margin=new Thickness(0,0,4,4);g.Children.Add(box);foreach(var b in buttons){Grid.SetColumn(b,g.ColumnDefinitions.Count);g.ColumnDefinitions.Add(new(){Width=GridLength.Auto});g.Children.Add(b);}return g;}
  void link(StackPanel p,string text,Action run){var b=Mini(text,run);b.Background=Brushes.Transparent;b.HorizontalAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,4,0,0);p.Children.Add(b);}
  void enter(TextBox box,Action run)=>box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&!box.AcceptsReturn){Attempt(run);e.Handled=true;}};

  var timers=section("Timers","\uE916");var minutes=new TextBox{Text="5:00",Width=62};AutomationProperties.SetName(minutes,"Countdown length");minutes.ToolTip="Minutes, or minutes:seconds";
  var countdown=new Grid{Margin=new Thickness(0,10,-4,0)};
  countdown.ColumnDefinitions.Add(new());countdown.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var label=new TextBlock{Text=T("Countdown"),TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,4),ToolTip=T("Service countdown")};
  countdown.Children.Add(label);serviceTimer.Margin=new Thickness(0,0,4,4);serviceTimer.Visibility=Visibility.Collapsed;
  serviceTimer.TextTrimming=TextTrimming.CharacterEllipsis;countdown.Children.Add(serviceTimer);
  var startRow=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(startRow,1);countdown.Children.Add(startRow);
  minutes.Margin=new Thickness(0,0,4,4);minutes.HorizontalContentAlignment=HorizontalAlignment.Center;startRow.Children.Add(minutes);
  void start(){int s=ServicePlanner.ParseLength(minutes.Text);if(s<=0)throw new System.IO.InvalidDataException("Enter a countdown length such as 5 or 5:30.");engine.Execute(new CueAction(ActionKind.StartTimer,Argument:"Service starts",Seconds:s));}
  enter(minutes,start);
  var startCountdown=Mini("Start",start,"Start the service countdown");startRow.Children.Add(startCountdown);
  startRow.Children.Add(stopCountdown=Mini("Stop",()=>engine.Execute(new CueAction(ActionKind.StopTimer)),"Stop the service countdown"));
  timers.Children.Add(countdown);
  countdownState=running=>{
   label.Visibility=minutes.Visibility=startCountdown.Visibility=running?Visibility.Collapsed:Visibility.Visible;
   serviceTimer.Visibility=stopCountdown.Visibility=countdownAdjust.Visibility=running?Visibility.Visible:Visibility.Collapsed;
   if(!running&&stopCountdown.IsKeyboardFocusWithin)minutes.Focus();
  };
  countdownState(false);
  foreach(var (caption,by) in new[]{("−5 min",-300),("−1 min",-60),("+1 min",60),("+5 min",300)})
   countdownAdjust.Children.Add(Mini(caption,()=>{if(engine.State.TimerDeadline!=null)engine.Execute(new CueAction(ActionKind.AdjustTimer,Argument:"",Seconds:by));},(by<0?"Take ":"Add ")+Math.Abs(by/60)+" min "+(by<0?"off":"to")+" the countdown"));
  timers.Children.Add(countdownAdjust);
  timers.Children.Add(Heading("Named timers"));timers.Children.Add(timerRows);link(timers,"Edit timers…",NamedTimerPanel);
  timers.Children.Add(Heading("Automation"));followButton=Mini("Arm",ToggleAutoFollow,"Arm or disarm cue auto-advance");timers.Children.Add(entry(autoFollowStatus,followButton));calendarButton=Mini("Arm",ToggleCalendar,"Arm or disarm the calendar");calendarStatus.VerticalAlignment=autoFollowStatus.VerticalAlignment=VerticalAlignment.Center;timers.Children.Add(entry(calendarStatus,calendarButton));link(timers,"Edit calendar…",CalendarEditor);

  var stage=section("Stage","\uE720");stage.Children.Add(Heading("Stage layout"));layouts.ItemsSource=BuiltinLayouts;layouts.SelectedIndex=0;layouts.SelectionChanged+=(_,_)=>{if(!refreshing&&layouts.SelectedItem is string l)Attempt(()=>engine.Execute(new CueAction(ActionKind.SetStage,Argument:l)));};stage.Children.Add(entry(layouts,Mini("Design…",StageDesigner,"Design stage layouts")));
  stage.Children.Add(stageScreenRows);stage.Children.Add(Heading("Private message to stage"));var note=new TextBox{MaxLength=500};AutomationProperties.SetName(note,"Private stage message");void send(){var text=note.Text.Trim();if(text.Length==0)throw new System.IO.InvalidDataException("Type a stage message first.");engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:text));note.Clear();}enter(note,send);
  stage.Children.Add(entry(note,Mini("Send",send,"Send to stage only"),Mini("Clear",()=>engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:"")),"Clear the stage message")));stage.Children.Add(stageMessageStatus);stage.Children.Add(stageRows);link(stage,"Edit message presets…",StageMessagePanel);

  var message=section("Messages","\uE724");message.Children.Add(Heading("Message to the audience"));var say=new TextBox{MaxLength=500};AutomationProperties.SetName(say,"Audience message");void show(){var text=say.Text.Trim();if(text.Length==0)throw new System.IO.InvalidDataException("Type a message first.");ShowAudienceMessage(text);}enter(say,show);
  message.Children.Add(entry(say,Mini("Show",show,"Show on the audience screen"),Mini("Clear",()=>engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Message)),"Clear the audience message")));message.Children.Add(Heading("Saved messages"));message.Children.Add(overlayRows);link(message,"Edit messages…",OverlayPanel);
  var props=section("Props","\uE81E");props.Children.Add(Heading("Saved props and logos"));props.Children.Add(propRows);var picture=Mini("Show an image…",()=>ImagePlane(Plane.Prop),"Show an image on the prop layer");picture.HorizontalAlignment=HorizontalAlignment.Left;props.Children.Add(picture);link(props,"Edit props, messages and logo…",OverlayPanel);

  var audio=section("Audio","\uE8D6");  audio.Children.Add(Heading("Program volume"));var volume=new Slider{Minimum=0,Maximum=1,Value=media.Volume,VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetName(volume,"Program volume");volume.ValueChanged+=(_,_)=>media.SetVolume(volume.Value,media.Muted);muteButton=Mini("Mute",()=>{media.SetVolume(media.Volume,!media.Muted);SyncLiveControls(engine.State);},"Mute program audio");audio.Children.Add(entry(volume,muteButton));
  var stops=new WrapPanel();stops.Children.Add(Mini("Play / pause audio",()=>media.TogglePause(true)));stops.Children.Add(Mini("Stop audio",StopProgramAudio));audio.Children.Add(stops);link(audio,"Mixer…",AudioMixerPanel);link(audio,"Media playlists…",MediaPlaylistEditor);audio.Children.Add(Heading("Stream"));audio.Children.Add(streamStatus);

  looks.SelectionChanged+=(_,_)=>{if(!refreshing&&looks.SelectedItem is Look l)Attempt(()=>engine.Execute(new CueAction(ActionKind.SetLook,Argument:l.Name)));};

  var macros=section("Macros","\uE945");macros.Children.Add(macroRows);link(macros,"Edit macros…",MacrosPanel);macros.Children.Add(Heading("Timeline"));macros.Children.Add(timelineStatus);macros.Children.Add(timelineScrub);timelineScrub.Width=double.NaN;timelineScrub.Margin=new Thickness(0,4,0,6);var tl=new WrapPanel();tl.Children.Add(Mini("Run…",TimelineTransport,"Choose and run a timeline"));tl.Children.Add(Mini("Pause / resume",()=>{if(runner?.Phase==RunPhase.Running)runner.Pause();else runner?.Resume();}));tl.Children.Add(Mini("Stop",StopAutomation,"Stop all automation (F10)"));macros.Children.Add(tl);link(macros,"Edit timeline…",TimelineEditor);macros.Children.Add(Heading("Network devices"));macros.Children.Add(entry(deviceOutputStatus,Mini("Arm / disarm",ArmDevices)));link(macros,"Device presets…",DeviceOutputPanel);
  foreach(var (name,at) in new[]{("Audio",0),("Stage",1),("Timers",2)}){var page=tab.Items.OfType<TabItem>().Single(t=>AutomationProperties.GetName(t)==name);tab.Items.Remove(page);tab.Items.Insert(at,page);}tab.SelectedIndex=2;livePanel=right;return right;
 }
 // ---- What comes next --------------------------------------------------------------------
 readonly Surface nextFace=new();readonly TextBlock nextName=new(){FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis},nextWords=new(){FontSize=11.5,Foreground=TextMuted,Margin=new Thickness(0,3,0,0),TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,MaxHeight=32};readonly TextBlock nextHint=Small("Next",11,Ui.Sky);
 FrameworkElement BuildNextDeck(){
  nextHint.Text=T("Next");var row=new DockPanel{Height=74};var back=IconButton("\uE892","Take the previous slide (Left, Page Up)",ManualPrevious,16);back.Width=40;back.Height=74;back.Margin=new Thickness(0);DockPanel.SetDock(back,Dock.Left);row.Children.Add(back);
  var face=new DockPanel();var shot=new Border{Width=112,Height=63,Background=Brushes.Black,Margin=new Thickness(6,0,10,0),Child=nextFace};DockPanel.SetDock(shot,Dock.Left);face.Children.Add(shot);var arrow=Icon("\uE893",18);arrow.Margin=new Thickness(6,0,12,0);DockPanel.SetDock(arrow,Dock.Right);face.Children.Add(arrow);
  var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};words.Children.Add(nextHint);words.Children.Add(nextName);words.Children.Add(nextWords);face.Children.Add(words);
  var go=Btn("",ManualNext);go.Content=face;go.Height=74;go.Padding=new Thickness(0);go.Margin=new Thickness(0);go.HorizontalContentAlignment=HorizontalAlignment.Stretch;go.ToolTip="Take the next slide (Right, Page Down)";AutomationProperties.SetName(go,"Take the next slide");row.Children.Add(go);
  var bar=new Border{Child=row,BorderBrush=Divider,BorderThickness=new Thickness(0,0,0,1)};DockPanel.SetDock(bar,Dock.Top);return bar;
 }
 void ShowNext(Occurrence? next){
  // A repeated slide can belong to a different section with its own key,
  // color and motion. Reuse the picture only for the very same occurrence.
  if(ReferenceEquals(next,nextFace.Song)&&nextName.Text!="")return;
  var cue=next?.Cue;nextHint.Visibility=cue!=null?Visibility.Visible:Visibility.Collapsed;
  if(cue==null){nextFace.Song=null;nextFace.Behind=null;nextFace.Preview(new Scene("End",[],"#000000"));nextName.Text=T("End of service");nextWords.Text="";nextName.ToolTip=nextWords.ToolTip=null;return;}
  nextFace.Preview(cue,next);nextName.Text=next!.Section;nextWords.Text=string.Join("  ",cue.Visual.Elements.Where(PublicCueWords).Select(e=>e.Value.Replace('\n',' ').Replace("\r",""))).Trim();if(nextWords.Text==""&&cue.Name!=nextName.Text)nextWords.Text=cue.Name;nextWords.ToolTip=nextWords.Text;nextName.ToolTip=next!.Title;
 }
 /// <summary>An empty place that says what can go there, and does it.</summary>
 Button AddTile(string text,Action run,string glyph="\uE710"){
  var b=Tool(glyph,text,run);
  b.Foreground=Ui.Sky;b.BorderThickness=new Thickness(0);
  ((TextBlock)((StackPanel)b.Content).Children[0]).Foreground=Ui.Sky;
  return b;
 }
 void ShowAudienceMessage(string text)=>engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Message,new Scene("Message",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,1920,170,"#D9101216"),new(Guid.NewGuid(),ShapeType.Text,text,80,20,1760,130,"#FFFFFF",56)])));
 readonly TextBlock calendarStatus=new(){FontSize=12,Foreground=TextMuted,TextWrapping=TextWrapping.Wrap};
 // Rebuilt only when the presets themselves change, never on a cue.
 void RefreshLiveControls(){
  var key=(doc.NamedTimers,doc.StageMessages,doc.Overlays,doc.Looks,doc.Macros,doc.Displays,doc.StageTemplates);if(controlsFor is ValueTuple<NamedTimer[]?,StageMessagePreset[]?,OverlayTemplate[]?,Look[],Macro[],DisplayProfile[]?,StageTemplate[]?> was&&was.Equals(key))return;controlsFor=key;BuildStageScreens();
  timerRows.Children.Clear();timerCells.Clear();stageRows.Children.Clear();overlayRows.Children.Clear();propRows.Children.Clear();lookRows.Children.Clear();lookButtons.Clear();macroRows.Children.Clear();
  Button wide(string text,Action run,string? tip=null){var b=Mini(text,run,tip);b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,0,0,4);b.MinHeight=30;return b;}
  foreach(var t in doc.NamedTimers??[]){
   var row=new StackPanel{Margin=new Thickness(0,0,0,6)};
   var info=new DockPanel{Margin=new Thickness(0,0,0,2)};var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left};
   var value=new TextBlock{FontSize=13,Foreground=TextMuted,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,4,0)};
   DockPanel.SetDock(value,Dock.Right);info.Children.Add(value);
   row.Children.Add(info);row.Children.Add(buttons);
   void run(ActionKind k)=>engine.Execute(new CueAction(k,Argument:t.Id.ToString()));
   void by(int seconds){if((engine.State.NamedTimerStates??[]).Any(x=>x.Id==t.Id)){engine.Execute(new CueAction(ActionKind.AdjustTimer,Argument:t.Id.ToString(),Seconds:seconds));UpdateNamedTimers();}else throw new InvalidOperationException("Start "+t.Name+" first.");}
   var go=IconButton("\uE768",T("Start")+" "+t.Name,()=>{
    var current=engine.State.NamedTimerStates?.FirstOrDefault(x=>x.Id==t.Id);
    run(TimerAction(current,DateTimeOffset.UtcNow));UpdateNamedTimers();
   });
   var active=new[]{IconButton("\uE949",T("Take a minute off")+" "+t.Name,()=>by(-60)),IconButton("\uE948",T("Add a minute to")+" "+t.Name,()=>by(60)),
    IconButton("\uE72C",T("Reset")+" "+t.Name,()=>{if(engine.State.NamedTimerStates?.Any(x=>x.Id==t.Id)==true)run(ActionKind.ResetNamedTimer);UpdateNamedTimers();}),
    IconButton("\uE71A",T("Stop")+" "+t.Name,()=>{run(ActionKind.StopNamedTimer);UpdateNamedTimers();})};
   buttons.Children.Add(go);foreach(var button in active)buttons.Children.Add(button);
   var name=Small("",12,TextMain);name.Text=t.Name;name.ToolTip=t.Name;info.Children.Add(name);timerRows.Children.Add(row);timerCells.Add(new(t.Id,t.Name,value,go,active));
  }
  timerRows.Visibility=timerCells.Count==0?Visibility.Collapsed:Visibility.Visible;
  foreach(var m in doc.StageMessages??[])stageRows.Children.Add(wide(m.Name,()=>engine.Execute(m.Action()),m.Text+(m.Seconds>0?$"  ({m.Seconds}s)":"")));
  overlayButtons.Clear();foreach(var (rows,mine) in new[]{(overlayRows,true),(propRows,false)}){var of=(doc.Overlays??[]).Where(o=>(o.Layer==Plane.Message)==mine).ToArray();foreach(var set in of.GroupBy(o=>o.Collection).OrderBy(g=>g.Key)){if(set.Key!="")rows.Children.Add(Label(set.Key));foreach(var o in set){var b=Tile(o.Name+(o.ClearToLogo?"  (clear to logo)":o.AutoClearSeconds>0?$"  ({o.AutoClearSeconds:0.#} s)":""),()=>ToggleOverlay(o),o.ClearToLogo?"Clear everything and show this logo":"Show or take down, on the "+o.Layer+" layer",o.Visual);AutomationProperties.SetName(b,o.Name);if(MessageFields.Names(o.Visual).Length>0){b.HorizontalAlignment=HorizontalAlignment.Left;rows.Children.Add(b);}else Tiles(rows).Children.Add(b);overlayButtons.Add((o.Id,b));AddBlanks(rows,o);}}Tiles(rows).Children.Add(AddTile(mine?"New message":"New prop or logo",OverlayPanel));}
  foreach(var l in doc.Looks){var b=wide(l.Name,()=>engine.Execute(new CueAction(ActionKind.SetLook,Argument:l.Name)),"Take the look "+l.Name);lookRows.Children.Add(b);lookButtons.Add((l.Name,b));}
  foreach(var set in doc.Macros.GroupBy(m=>m.Collection)){if(set.Key!="")macroRows.Children.Add(Label(set.Key));foreach(var m in set){var b=Tile(m.Name,()=>{PauseForManual();engine.Execute(m.Actions);},m.Actions.Length==1?"Run 1 action":$"Run {m.Actions.Length} actions",null,m.Color==null?null:ToneOr(m.Color,"#5F7185"));AutomationProperties.SetName(b,m.Name);var menu=new ContextMenu();menu.Items.Add(Item("Edit macro…",()=>{RequireEditing();ActionEditor(null,m);}));b.ContextMenu=menu;Tiles(macroRows).Children.Add(b);}}Tiles(macroRows).Children.Add(AddTile("New macro",()=>{RequireEditing();ActionEditor(null,null);}));
  UpdateNamedTimers();
 }
 void TriggerOverlay(OverlayTemplate o){if(o.ClearToLogo){StopAutomation();engine.ClearToLogo(o.Visual);engine.Execute(new CueAction(ActionKind.StopMediaPlaylist));StopProgramAudio();}else engine.Execute(new CueAction((engine.State.ActiveOverlays??[]).Any(x=>x.Id==o.Id)?ActionKind.HideOverlay:ActionKind.ShowOverlay,Argument:o.Id.ToString()));}
 readonly List<(Guid Id,Button Button)> overlayButtons=[];
 void SyncLiveControls(Snapshot s){
  if(timerCells.Count>0||countdownActive!=s.TimerDeadline.HasValue)UpdateLiveTimers();
  foreach(var (id,b) in overlayButtons){bool on=(s.ActiveOverlays??[]).Any(x=>x.Id==id);b.Background=on?Tone("#7A4A1C"):Raised;b.BorderBrush=on?Accent:Tone("#434956");}
  foreach(var (name,b) in lookButtons){bool on=name==s.Look;b.Background=on?Tone("#7A4A1C"):Raised;b.BorderBrush=on?Accent:Tone("#434956");}
  SyncStageScreens(s);if(!Equals(layouts.SelectedItem,s.StageLayout)&&layouts.Items.Contains(s.StageLayout)){var was=refreshing;refreshing=true;layouts.SelectedItem=s.StageLayout;refreshing=was;}
  if(muteButton!=null){muteButton.Content=media.Muted?"Unmute":"Mute";muteButton.Background=media.Muted?Tone("#A33C32"):Raised;}
 }
 bool countdownActive;Action<bool>? countdownState;
 static ActionKind TimerAction(TimerRuntime? timer,DateTimeOffset now){
  if(timer==null||timer.Mode!=NamedTimerMode.CountUp&&!timer.Overrun&&timer.Value(now)<=0)return ActionKind.StartNamedTimer;
  return timer.Running?ActionKind.PauseNamedTimer:ActionKind.ResumeNamedTimer;
 }
 void UpdateLiveTimers(){
  var now=DateTimeOffset.UtcNow;var s=engine.State;if(countdownActive!=s.TimerDeadline.HasValue){countdownActive=s.TimerDeadline.HasValue;countdownState?.Invoke(countdownActive);}
  if(s.TimerDeadline is DateTimeOffset end)serviceTimer.Text=ClipClock(Math.Ceiling((end-now).TotalSeconds));
  foreach(var cell in timerCells){
   TimerRuntime? t=null;
   if(s.NamedTimerStates is {} timers)foreach(var clock in timers)if(clock.Id==cell.Id){t=clock;break;}
   cell.Value.Text=t?.Format(now)??T("Stopped");
   cell.Value.Foreground=t?.Alert(now) is string tone?ToneOr(tone,"#FF6257"):t?.Running==true?TextMain:TextMuted;
   var action=TimerAction(t,now);
   string label=T(action==ActionKind.PauseNamedTimer?"Pause":action==ActionKind.ResumeNamedTimer?"Resume":t==null?"Start":"Start again");
   if(cell.ActionLabel==label)continue;
   cell.ActionLabel=label;
   if(cell.Run.Content is TextBlock icon)icon.Text=action==ActionKind.PauseNamedTimer?"\uE769":"\uE768";
   cell.Run.ToolTip=label+" "+cell.Name;AutomationProperties.SetName(cell.Run,(string)cell.Run.ToolTip);
   foreach(var button in cell.ActiveCommands)button.IsEnabled=t!=null;
  }
  if(followButton!=null)followButton.Content=T(autoFollow.Armed?"Disarm":"Arm");if(calendarButton!=null)calendarButton.Content=T(calendarArmed?"Disarm":"Arm");calendarStatus.Text=T(calendarArmed?"Calendar is armed":"Calendar is off");calendarStatus.Foreground=calendarArmed?Warn:TextMuted;
 }

 // ---- Media drawer ----------------------------------------------------------------------
 Border BuildMediaDrawer(){
  var split=new Grid();mediaNavColumn=new(){Width=new GridLength(256)};split.ColumnDefinitions.Add(mediaNavColumn);split.ColumnDefinitions.Add(new(){Width=new GridLength(1)});split.ColumnDefinitions.Add(new());split.Background=Ui.Glass;split.Children.Add(BuildMediaNav());var gap=new Border{Background=Ui.Rim};Grid.SetColumn(gap,1);split.Children.Add(gap);var box=new DockPanel();Grid.SetColumn(box,2);split.Children.Add(box);
  var header=new DockPanel{MinHeight=36,Margin=new Thickness(10,0,6,0)};var headBar=new Border{Background=Bench,Child=header};DockPanel.SetDock(headBar,Dock.Top);box.Children.Add(headBar);var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(actions,Dock.Right);header.Children.Add(actions);header.Children.Add(mediaTitle);
  foreach(var b in new[]{Mini("Take",()=>TakeMedia(),"Take the chosen item as background or audio"),Mini("Take as prop",()=>TakeMedia(true),"Show in front of slides"),Mini("Run playlist",()=>{if(currentMediaBin is Guid id)engine.Execute(new CueAction(ActionKind.StartMediaPlaylist,Argument:id.ToString()));else MediaPlaylistEditor();},"Play the chosen media playlist in order"),Mini("Stop",()=>engine.Execute(new CueAction(ActionKind.StopMediaPlaylist)),"Stop media playlists")}){b.Margin=new Thickness(0,0,4,0);actions.Children.Add(b);}
  actions.Children.Add(IconButton("\uE710","Import media",ImportMedia));actions.Children.Add(IconButton("\uE946","Media inspector",MediaInspector));actions.Children.Add(IconButton("\uE711","Hide media",ToggleMedia,11));
  mediaBins.SelectionChanged+=(_,_)=>{if(!refreshing&&mediaBins.SelectedItem is MediaPlaylist p)ChooseMediaBin(p.Id);};
  mediaList.Background=Brushes.Transparent;mediaList.BorderThickness=new Thickness(0);mediaList.Height=double.NaN;AutomationProperties.SetName(mediaList,"Media items");mediaList.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));ScrollViewer.SetHorizontalScrollBarVisibility(mediaList,ScrollBarVisibility.Disabled);mediaList.ItemTemplate=(DataTemplate)this.FindResource("MediaTile");
  mediaList.MouseDoubleClick+=(_,e)=>{
   if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(mediaList,source) is ListBoxItem{IsSelected:true})
    Attempt(()=>TakeMedia());
  };
  var content=new Grid{Background=Ui.Deep};content.Children.Add(mediaList);SetupMediaDrag(content);var empty=new WrapPanel{Margin=new Thickness(6,4,6,4),VerticalAlignment=VerticalAlignment.Center};
  empty.Children.Add(AddTile("Import media",ImportMedia,"\uE896"));empty.Children.Add(AddTile("Living backgrounds",LivingForSelected,"\uE790"));empty.Children.Add(AddTile("Video input",LiveInputPanel,"\uE722"));
  var ask=Small("Drop media here",12);ask.Margin=new Thickness(20,0,0,0);ask.VerticalAlignment=VerticalAlignment.Center;empty.Children.Add(ask);
  content.Children.Add(empty);
  var mediaActions=actions.Children.OfType<Button>().ToArray();stopMediaDecks=mediaActions[3];
  void sync(){
   bool any=mediaList.HasItems;
   empty.Visibility=any?Visibility.Collapsed:Visibility.Visible;
   // Stop remains available for a playing deck, regardless of the view filter.
   foreach(int index in new[]{0,1,2,4})mediaActions[index].Visibility=any?Visibility.Visible:Visibility.Collapsed;
   mediaActions[5].Visibility=any||LibraryPaths().Length>0?Visibility.Visible:Visibility.Collapsed;
   SyncDeckStop();
  }((System.Collections.Specialized.INotifyCollectionChanged)mediaList.Items).CollectionChanged+=(_,_)=>sync();sync();
  box.Children.Add(content);SyncMediaNav();return new Border{Child=split};
 }
 Button? stopMediaDecks;
 void SyncDeckStop(){
  if(stopMediaDecks==null)return;
  stopMediaDecks.Visibility=audioDeck.Running||visualDeck.Running?Visibility.Visible:Visibility.Collapsed;
 }
 void FilterMedia(string kind){mediaKind=kind;currentMediaBin=null;mediaBins.SelectedIndex=-1;mediaList.ItemsSource=(doc.MediaPaths??[]).Where(p=>kind=="all"||kind=="audio"&&MediaPlaylistRun.IsAudio(p)||kind=="image"&&MediaPlaylistRun.IsImage(p)||kind=="video"&&!MediaPlaylistRun.IsAudio(p)&&!MediaPlaylistRun.IsImage(p)).Select(x=>new MediaItem(x)).ToArray();}
}
