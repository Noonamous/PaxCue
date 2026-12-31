using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
public partial class MainWindow:Window{
 Workspace doc=Workspace.Demo();Engine engine;Guid playlist;
 readonly ListBox library=new(){Background=Ui.Field,Foreground=Brushes.White};
 readonly Surface audiencePreview=new(),stagePreview=new(true);
 readonly TextBlock state=new(){Foreground=Brushes.LightSkyBlue,TextWrapping=TextWrapping.Wrap};
 readonly TextBlock title=new(){FontSize=22,FontWeight=FontWeights.SemiBold};readonly ComboBox playlists=new(),looks=new(),layouts=new();
 readonly Dictionary<Window,Surface> outputs=new(); readonly Dictionary<Window,Plane?> masks=new(); readonly Dictionary<Window,string> destinations=new();
 readonly bool verify=Environment.GetCommandLineArgs().Contains("--verify");
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
 bool refreshing, easyView, tableView; double cardWidth=220;
 public MainWindow(){
  InitializeComponent();
#if !PAX_CLASSIC && !MAC
  if(!verify)FitOperatorArea(SystemParameters.WorkArea);
#endif
  if(!verify)PaxIdentity.Start(this);PrepareWorkspaceStartup();if(!verify)PrepareRehearsal();audiencePreview.Bus=media;media.Status+=s=>state.Text=s;media.PlaybackFailure+=message=>{decoderErrors++;lastDecoderError=message;};engine=new(doc);media.MarkerReached+=marker=>Attempt(()=>engine.Execute(marker.Actions));playlist=InitialPlaylist();engine.LoadDraft(doc,playlist);committedPlaylist=playlist;if(!verify&&startupDemo!=null&&sessionPrefs.RehearsalStage is string layout&&BuiltinLayouts.Contains(layout))engine.Execute(new CueAction(ActionKind.SetStage,Argument:layout));engine.Changed+=s=>{rehearsalTiming?.Mark("published");
#if !MAC
   ObserveCaptureControls();
#endif
   TrackUsage(s);Draw();};Build();InitializeDecks();InitLiveInput();Refresh();InitAutomation();InitWorkspaceSession();InitServiceGuard();InitStreaming();if(!verify&&sessionPrefs.SundayView)SetSundayView(true);if(!verify&&sessionPrefs.Buttons)SetButtons(true);ResumeShowApi();ResumeLighting();recordTimer.Tick+=(_,_)=>RecordFrame();
  timer.Tick+=(_,_)=>{engine.ExpireStageMessage();engine.ExpireOverlays();stagePreview.InvalidateVisual();audiencePreview.InvalidateVisual();multiAudience?.InvalidateVisual();multiStage?.InvalidateVisual();InvalidateDashboard();foreach(var s in outputs.Values)s.InvalidateVisual();UpdateTransport();UpdateNamedTimers();UpdateStageMessageStatus();WatchSound();UpdateStatusLine();SampleHealth();RecoveryTick();GuardTick();};timer.Start();
  SystemEvents.DisplaySettingsChanging+=DisplayChanging;SystemEvents.DisplaySettingsChanged+=DisplayChanged;
  WebPages.Shared.Status+=m=>Dispatcher.BeginInvoke(()=>{state.Text=m;});
  Closed+=(_,_)=>{WebPages.Shared.Dispose();StopLink();StopVolunteerPage();SetButtons(false);StopShowApi();StopLighting();StopCitp();StopLtc();StopNdi();StopTimecode();recordingClosing=true;streamShutdown=true;AbortStream();StopRecording();StopAudioInput();deviceRouter.Dispose();programAudio.Dispose();inputPulse.Stop();networkVideo.Dispose();liveInput.Dispose();midiGeneration++;midiInput?.Dispose();localControl?.Dispose();webControl?.Dispose();StopRemotePicture();timer.Stop();timelineTimer.Stop();StopAutomation();media.Dispose();SystemEvents.DisplaySettingsChanging-=DisplayChanging;SystemEvents.DisplaySettingsChanged-=DisplayChanged;foreach(var w in outputs.Keys.ToArray())w.Close();LeaveProfile(TimeSpan.FromSeconds(2));};
  if(welcomeDue)ContentRendered+=FirstWelcome;
  if(verify){LetMouseThrough();Opacity=0;ShowInTaskbar=false;ShowActivated=false;Loaded+=(_,_)=>Verify();}
 }
 static TextBlock Label(string t,int size=12)=>new(){Text=T(t),FontSize=size,Margin=new Thickness(0,8,0,4),Foreground=size>13?TextMain:TextMuted,TextWrapping=TextWrapping.Wrap};
 Button Btn(string t,Action f){var b=new Button{Content=T(t)};b.Click+=(_,_)=>Attempt(f);return b;}
 void Attempt(Action a){try{a();}catch(Exception e){state.Text=e.Message;state.Foreground=Warn;}}
 void EditSelectedSlide(){if(engine.Sequence.Count==0)return;var i=engine.Cursor>=0?engine.Cursor:0;EditVisualCue(engine.Sequence[i]);}
 void Refresh(){
  if((remoteSequence!=null&&!ReferenceEquals(remoteSequence,engine.Sequence))||(remoteOverlaySource!=null&&!ReferenceEquals(remoteOverlaySource,doc.Overlays)))ReleaseRemoteCache();
  refreshing=true;title.Text=doc.Playlists.Single(x=>x.Id==playlist).Name;RefreshCollectionChoice();var shown=Selected?.Id;var songs=FilteredLibrary();library.ItemsSource=SongRows(songs);ShowLibraryCount(songs.Length);SelectSong(library.Visibility==Visibility.Visible?shown:null);
  playlists.ItemsSource=doc.Playlists;playlists.SelectedItem=doc.Playlists.Single(x=>x.Id==playlist);
  looks.ItemsSource=doc.Looks;looks.SelectedItem=doc.Looks.FirstOrDefault(x=>x.Name==engine.State.Look)??doc.Looks[0];
  RefreshExtras();RefreshLayouts();RefreshPreviewChoices();UpdateClearGroupButton();refreshing=false;browsing=false;RefreshCues();
 }
 void Draw(){
  var s=engine.State;SyncDeviceRequests(s);SyncCaptureRequests(s);ObserveAutoFollow();SyncLiveInput(s);SyncAutomationStop(s);media.Sync(s,doc.MediaProfiles);QueueMediaRequests(s);DrawPreviews(s);
  foreach(var route in outputs)route.Value.Draw(ForRoute(route.Key,s),masks.GetValueOrDefault(route.Key));DrawMultiview(s);DrawDashboard(s);
  if(!s.AudienceBlack)WebPages.Shared.Sync(s.Layers.Values.SelectMany(l=>l.Elements).Where(e=>e.Type==ShapeType.Web).Select(e=>e.Value));SyncConsole(s);SyncLink(s);
 }
 void Rebase(Workspace v)=>Rebase(v,null);
 void Rebase(Workspace v,OrderShift? shift){RequireEditing();if(v.Playlists.Length<doc.Playlists.Length)KeepSongHistory();v=LivingPictures.Keep(DraftChange.RemapPointers(doc,v,shift));v.Validate();history.Commit(new(doc,committedPlaylist,shift?.Reverse()));ApplyDraft(v,playlist,shift);}
 // In the service list with no row chosen, commands act on what is live, then on the first song.
 Presentation? Selected=>library.Visibility==Visibility.Visible?Song(library.SelectedItem):setList.SelectedItem is SetRow row?doc.Library.FirstOrDefault(p=>p.Id==row.Entry.PresentationId):engine.Cursor>=0&&engine.Cursor<engine.Sequence.Count?doc.Library.FirstOrDefault(p=>p.Id==engine.Sequence[engine.Cursor].Presentation):Song(library.SelectedItem);

 void AddToSet(){if(Selected is not Presentation p)return;var list=doc.Playlists.Single(x=>x.Id==playlist);if(!string.IsNullOrWhiteSpace(list.SmartQuery))throw new InvalidOperationException("Freeze smart playlist before editing entries");var changed=list with{Entries=[..list.Entries,new(Guid.NewGuid(),p.Id,p.Arrangements.FirstOrDefault()?.Id)]};Rebase(doc with{Playlists=doc.Playlists.Select(x=>x.Id==playlist?changed:x).ToArray()});}
 void Replace(Presentation p){Rebase(doc with{Library=doc.Library.Select(x=>x.Id==p.Id?p:x).ToArray()});SelectSong(p.Id);}
 void AddSlide(){
  if(Selected is not Presentation p)return;var text=Prompt("Slide text",T("New slide"),true,"Add slide");if(text==null)return;
  var c=new Cue(Guid.NewGuid(),$"Slide {p.Cues.Length+1}",Scene.Text(text),[]);
  var groups=p.Groups.Length>0?p.Groups.Select((g,i)=>i==p.Groups.Length-1?g with{CueIds=[..g.CueIds,c.Id]}:g).ToArray():[new Group(Guid.NewGuid(),"Slides","#3972BD",[c.Id])];
  Replace(p with{Cues=[..p.Cues,c],Groups=groups});
 }
 // Repeats the chorus for the chosen entry only. Other services that share the song keep theirs.
 void RepeatGroup(){
  var pl=doc.Playlists.Single(x=>x.Id==playlist);var entry=(setList.SelectedItem as SetRow)?.Entry??pl.Entries.FirstOrDefault(e=>e.Id==engine.State.Current?.Entry)??pl.Entries.FirstOrDefault(e=>e.PresentationId==Selected?.Id);
  if(entry==null)throw new InvalidOperationException("Choose a song in the service first.");
  var p=doc.Library.Single(x=>x.Id==entry.PresentationId);var order=ServicePlanner.Sequence(p,entry);int at=Array.FindLastIndex(order,id=>p.Groups.Single(g=>g.Id==id).Name.Contains("chorus",StringComparison.OrdinalIgnoreCase));if(at<0)at=order.Length-1;if(at<0)return;
  var name=p.Groups.Single(g=>g.Id==order[at]).Name;Rebase(ServicePlanner.RepeatGroup(doc,playlist,entry.Id,at));state.Text=$"{name} repeats in {p.Title} for this service only.";
 }
 static bool SubmitPrompt(bool lines,Key key,ModifierKeys modifiers)=>key==Key.Enter&&modifiers==(lines?ModifierKeys.Control:ModifierKeys.None);
 (Window Window,TextBox Field,Func<string?> Result) MakePrompt(string caption,string initial,bool lines,string action,string? help=null){
  var panel=new StackPanel{Margin=new Thickness(20,10,20,16)};
  var w=Dialog(caption,panel,lines?570:480,lines?480:235);
  if(help!=null)panel.Children.Add(Label(help));
  var text=new TextBox{Text=initial,AcceptsReturn=lines,TextWrapping=lines?TextWrapping.Wrap:TextWrapping.NoWrap,MinHeight=lines?144:32,MaxHeight=lines?285:42,Margin=new Thickness(0,2,0,14)};
#if !MAC
  if(lines)text.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
#endif
  Ui.Named(text,caption);panel.Children.Add(text);
  string? result=null;
  void submit(){result=text.Text;w.Close();}
  var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(row);
  var cancel=Btn("Cancel",w.Close);cancel.IsCancel=true;row.Children.Add(cancel);
  var accept=Primary(Btn(action,submit));if(lines)accept.ToolTip="Ctrl+Enter";row.Children.Add(accept);
  w.Loaded+=(_,_)=>{text.Focus();text.SelectAll();};
  text.PreviewKeyDown+=(_,e)=>{if(SubmitPrompt(lines,e.Key,Keyboard.Modifiers)){e.Handled=true;if(!e.IsRepeat)submit();}};
  return(w,text,()=>result);
 }
 string? Prompt(string caption,string initial,bool lines=false,string action="Save",string? help=null){
  var p=MakePrompt(caption,initial,lines,action,help);p.Window.ShowDialog();return p.Result();
 }
 // Gives every simple dialog the same rhythm: neighbouring buttons share a row and fields never touch.
 static void Tidy(Panel panel){
  if(panel is not StackPanel{Orientation:Orientation.Vertical})return;WrapPanel? row=null;UIElement? last=null;
  foreach(var e in panel.Children.OfType<FrameworkElement>().ToArray()){
   if(e is Button b&&b.Content is string){if(row==null){row=new WrapPanel{Margin=new Thickness(0,8,0,2)};panel.Children.Insert(panel.Children.IndexOf(b),row);}panel.Children.Remove(b);b.Margin=new Thickness(0,0,6,6);row.Children.Add(b);last=row;continue;}
   row=null;if(last is Control or WrapPanel&&e is TextBox or ComboBox or ListBox or CheckBox or WrapPanel&&e.Margin.Top<4)e.Margin=new Thickness(e.Margin.Left,7,e.Margin.Right,e.Margin.Bottom);last=e;
  }
 }
 Window Dialog(string caption,Panel panel,double width,double height){
  var w=new Window{Title=T(caption),Owner=this,Width=width,SizeToContent=SizeToContent.Height,MaxHeight=Math.Min(height,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Resources=Resources};
#if !PAX_CLASSIC
  w.Width=Math.Min(width,SystemParameters.WorkArea.Width);
  w.FontSize=13;
  w.UseLayoutRounding=true;
  // Simple questions can expand to fit labels and validation text. Keep the
  // scroll viewer for smaller working areas and extended details.
  w.MaxHeight=Math.Min(Math.Ceiling(height*1.10),SystemParameters.WorkArea.Height);
  w.MinWidth=Math.Min(w.Width,Math.Min(480,SystemParameters.WorkArea.Width));
  w.MinHeight=Math.Min(w.MaxHeight,125);
#endif
  w.ContentRendered+=(_,_)=>{var fitted=w.ActualHeight;w.SizeToContent=SizeToContent.Manual;w.Height=Math.Min(Math.Ceiling(fitted)+1,SystemParameters.WorkArea.Height);w.MaxHeight=double.PositiveInfinity;};WindowFrame.Dress(w,sheet:true);panel.Loaded+=(_,_)=>Tidy(panel);w.PreviewKeyDown+=(_,e)=>{if(IsShortcutCapture(e.OriginalSource))return;if(e.Key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})){w.Close();e.Handled=true;}else if(e.Key is Key.F8 or Key.F9 or Key.F10||e.Key==Key.System&&e.SystemKey==Key.F10)e.Handled=DispatchOperatorKey(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);};return w;
 }
 void ImagePlane(Plane p){var f=new OpenFileDialog{Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp"};if(f.ShowDialog(this)!=true)return;var scene=new Scene("Image",[new(Guid.NewGuid(),ShapeType.Image,f.FileName,0,0,1920,1080)]);engine.Execute(new CueAction(ActionKind.SetPlane,p,scene));}
 void TextPlane(Plane p){var text=Prompt(p.ToString(),"",true,"Show on audience");if(text!=null)engine.Execute(new CueAction(ActionKind.SetPlane,p,new Scene(p.ToString(),[new(Guid.NewGuid(),ShapeType.Text,text,100,p==Plane.Message?35:730,1720,210,"#FFFFFF",48)])));}
 void Macros(){var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Macros",panel,450,340);foreach(var m in doc.Macros)panel.Children.Add(Btn(m.Name,()=>{engine.Execute(m.Actions);w.Close();}));w.ShowDialog();}
 void Save()=>SaveWorkspace(false);
 void Open(){var f=new OpenFileDialog{InitialDirectory=WorkspaceDirectory(),Filter="PaxCue|*.presenter.json"};if(f.ShowDialog(this)==true)OpenWorkspacePath(f.FileName);}
 void OpenOutput(bool stage,Forms.Screen? screen,Plane? routeMask=null,DisplayProfile? profile=null){
  if(verify&&screen!=null)throw new InvalidOperationException("A rehearsal cannot open a physical display.");
  if(profile!=null&&profileWindows.Values.Any(existing=>existing.Id==profile.Id))
   throw new InvalidOperationException(T("This output is already open. Close it before applying new settings."));
  if(profile!=null&&(profile.Stage!=stage||(!string.IsNullOrEmpty(profile.Device)&&(screen==null||!string.Equals(profile.Device,screen.DeviceName,StringComparison.OrdinalIgnoreCase)))))throw new InvalidOperationException("The exact saved route destination and type must match.");
  if(screen!=null&&(screen.Primary||destinations.Values.Contains(screen.DeviceName,StringComparer.OrdinalIgnoreCase)))throw new InvalidOperationException("Choose a free non-primary display.");
  var surf=new Surface(stage){Bus=media,LiveFrame=CurrentInput,SafeMargin=profile?.SafeMargin??0,OutputRotation=profile?.Rotate??0,OutputStyle=profile?.OutputStyle??"Program",Calibration=profile?.Calibration};var w=new Window{Title=stage?"Stage output":"Audience output",Width=850,Height=500,Content=surf,Background=Brushes.Black,Owner=this,ShowActivated=false};
  if(screen==null)WindowFrame.Dress(w);if(verify||screen!=null)w.Opacity=0;
  if(screen!=null){w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;w.WindowStartupLocation=WindowStartupLocation.Manual;SystemDesk.Cover(w,screen);}
  w.Closed+=(_,_)=>{outputs.Remove(w);screensOff.Remove(w);profileWindows.Remove(w);frozenStageScenes.Remove(w);masks.Remove(w);destinations.Remove(w);physicalRoutes.Remove(w);routeHardware.Remove(w);surf.StopRenderingTimers();Draw();};outputs.Add(w,surf);if(profile!=null){profileWindows.Add(w,profile.Freeze(doc));if(profile.Stage&&!string.IsNullOrWhiteSpace(profile.StageLayout))frozenStageScenes.Add(w,(doc.StageTemplates??[]).FirstOrDefault(t=>t.Name==profile.StageLayout)?.Layout);}masks.Add(w,routeMask);if(screen!=null){destinations.Add(w,screen.DeviceName);physicalRoutes.Add(w,(DescribeMonitor(screen),stage));routeHardware[w]=SystemDesk.MonitorHardware(screen.DeviceName);}surf.Draw(ForRoute(w,engine.State),routeMask);w.Show();if(screen!=null){var route=physicalRoutes[w];if(!OutputTopology.IsCorrect(route.Monitor,CurrentMonitors(),ObservePlacement(w))){w.Close();throw new InvalidOperationException("Output window could not be verified on the assigned display. It remained hidden.");}if(!verify)w.Opacity=1;}Draw();
 }
 void DisplayChanged(object? sender,EventArgs e)=>Dispatcher.BeginInvoke(new Action(()=>{try{if(!verify)HandleTopologyChange(CurrentMonitors(),ObservePlacement);}catch{CloseUnverifiedDisplays();}}));
 protected override void OnPreviewKeyDown(KeyEventArgs e){if(PreviewOperatorKey(e)){e.Handled=true;return;}base.OnPreviewKeyDown(e);}
}
