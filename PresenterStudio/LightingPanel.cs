using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// A lighting desk can run the show, see the media pictures, and share its timecode as sound. All three stay off until someone turns them on.
public partial class MainWindow{
 LightingReceiver? lighting;LightingReader? lightingReader;int lightingRun;CitpServer? citp;
 int deskMedia,deskAudio,deskProps,deskMacros;readonly System.Diagnostics.Stopwatch deskClock=System.Diagnostics.Stopwatch.StartNew();
 void StopLighting(){lightingRun++;lighting?.Dispose();lighting=null;lightingReader=null;}
 void StartLighting(LightingInput setup,int? port=null){StopLighting();int run=lightingRun;lightingReader=new(setup);deskMedia=deskAudio=deskProps=deskMacros=0;lighting=new(setup,f=>Dispatcher.BeginInvoke(()=>{if(run==lightingRun&&lightingReader is LightingReader r)HandleDesk(r.Push(f,deskClock.Elapsed.TotalSeconds));}),port);}
 void HandleDesk(DeskChange[] changes){
  // Choices come before actions, whatever order the channels are in.
  foreach(var c in changes.OrderBy(c=>c.Control is DeskControl.Playlist?0:c.Control is DeskControl.Item?1:c.Control is DeskControl.MediaPlaylist or DeskControl.AudioPlaylist or DeskControl.PropCollection or DeskControl.MacroCollection or DeskControl.Transition or DeskControl.TransitionLength?2:3))
   try{Desk(c);}catch(Exception e) when(e is InvalidOperationException or InvalidDataException or IOException or ArgumentException){state.Text="Lighting desk: "+e.Message;}
 }
 void Desk(DeskChange c){
  int n=c.Value-1;bool within(int count)=>n>=0&&n<count;NamedTimer? timer()=>within(doc.NamedTimers?.Length??0)?doc.NamedTimers![n]:null;
  switch(c.Control){
   case DeskControl.Playlist:if(within(doc.Playlists.Length))OpenForNetwork(doc.Playlists[n].Id);break;
   case DeskControl.Item:{var rows=setList.Items.OfType<SetRow>().ToArray();if(within(rows.Length))setList.SelectedItem=rows[n];break;}
   case DeskControl.Slide:{var run=FocusedSlides();if(!within(run.Length))break;PauseForManual();int at=engine.Sequence.ToList().FindIndex(o=>ReferenceEquals(o,run[n]));if(at>=0)engine.Take(at);else engine.TakeLoose(run,n);break;}
   case DeskControl.MediaPlaylist:deskMedia=n;break;case DeskControl.AudioPlaylist:deskAudio=n;break;case DeskControl.PropCollection:deskProps=n;break;case DeskControl.MacroCollection:deskMacros=n;break;
   case DeskControl.Media:case DeskControl.Audio:{bool audio=c.Control==DeskControl.Audio;var all=ApiMedia(audio);int list=audio?deskAudio:deskMedia;if(list>=0&&list<all.Length&&within(all[list].Paths.Length))ApiAct("GET",[audio?"audio":"media","playlist",all[list].Id.ToString(),n.ToString(),"trigger"],null);break;}
   case DeskControl.Prop:{var sets=Overlay(Plane.Prop).GroupBy(o=>o.Collection??"").ToArray();if(deskProps>=0&&deskProps<sets.Length&&within(sets[deskProps].Count()))engine.Execute(new CueAction(ActionKind.ShowOverlay,Argument:sets[deskProps].ElementAt(n).Id.ToString()));break;}
   case DeskControl.Macro:{var sets=MacroSets();if(deskMacros>=0&&deskMacros<sets.Length&&within(sets[deskMacros].Count())){PauseForManual();engine.Execute(sets[deskMacros].ElementAt(n).Actions);}break;}
   case DeskControl.Transition:if(within(Enum.GetValues<TransitionKind>().Length))Rebase(doc with{Transition=new((TransitionKind)n,doc.Transition?.Seconds??.6)});break;
   case DeskControl.TransitionLength:Rebase(doc with{Transition=new(doc.Transition?.Kind??TransitionKind.Dissolve,Math.Clamp(c.Value/10.0,.1,5))});break;
   case DeskControl.TimerStart:if(timer() is NamedTimer a)ApiAct("GET",["timer",a.Id.ToString(),"start"],null);break;case DeskControl.TimerStop:if(timer() is NamedTimer b)ApiAct("GET",["timer",b.Id.ToString(),"stop"],null);break;case DeskControl.TimerReset:if(timer() is NamedTimer r)ApiAct("GET",["timer",r.Id.ToString(),"reset"],null);break;
   case DeskControl.Control:
    void clear(Plane p)=>engine.Execute(new CueAction(ActionKind.ClearPlanes,p));void transport(Action<bool,Guid?> act){var on=Carrier("presentation")!.Value;if(on.Clip!=null)act(false,on.Clip);}bool playing(bool x,Guid? y)=>media.InspectSingle(x,y).Playing;
    switch(c.Action){
     case DeskAction.ClearAll:PauseForManual();clear(Plane.All);StopProgramAudio();break;case DeskAction.ClearSlide:ManualClear();break;case DeskAction.ClearMedia:clear(Plane.Media);break;case DeskAction.ClearMessages:clear(Plane.Message);break;case DeskAction.ClearProps:clear(Plane.Prop);break;case DeskAction.ClearAudio:ApiAct("GET",["clear","layer","audio"],null);break;
     case DeskAction.ClearLogo:if((doc.Overlays??[]).FirstOrDefault(o=>o.ClearToLogo) is OverlayTemplate logo)TriggerOverlay(logo);else throw new InvalidOperationException("No logo has been set up.");break;
     case DeskAction.ToBeginning:transport(media.RestartSingle);break;case DeskAction.Toggle:transport(media.ToggleSingle);break;case DeskAction.Play:transport((x,y)=>{if(!playing(x,y))media.ToggleSingle(x,y);});break;case DeskAction.Pause:transport((x,y)=>{if(playing(x,y))media.ToggleSingle(x,y);});break;
     case DeskAction.Previous:ManualPrevious();break;case DeskAction.Next:ManualNext();break;
     case DeskAction.TimelineStart:ApiAct("GET",["presentation","active","timeline","play"],null);break;case DeskAction.TimelineStop:runner?.Pause();break;case DeskAction.TimelineToBeginning:ApiAct("GET",["presentation","active","timeline","rewind"],null);break;
    }break;
  }
 }
 void StopCitp(){citp?.Dispose();citp=null;}
 void StartCitp(string address,int list,bool announce=true){
  StopCitp();var all=ApiMedia(false);if(list<0||list>=all.Length||all[list].Paths.Length==0)throw new InvalidOperationException("Choose a media playlist that has pictures or video.");var paths=all[list].Paths.Take(255).ToArray();
  var server=new CitpServer("Presenter Studio",all[list].Name,paths.Select(p=>new CitpItem(Path.GetFileNameWithoutExtension(p),File.Exists(p)?File.GetLastWriteTimeUtc(p):DateTime.UnixEpoch)).ToArray(),(i,w,h,jpeg)=>Dispatcher.InvokeAsync(()=>DeskPicture(paths[i],w,h,jpeg),DispatcherPriority.Background).Task,address==""?null:IPAddress.Parse(address));server.Start(announce);citp=server;
 }
 static byte[]? DeskPicture(string path,int w,int h,bool jpeg){
  if(MediaThumb(path) is not BitmapSource image)return null;var v=new DrawingVisual();using(var d=v.RenderOpen()){d.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));double k=Math.Min(w/(double)image.PixelWidth,h/(double)image.PixelHeight);d.DrawImage(image,new Rect((w-image.PixelWidth*k)/2,(h-image.PixelHeight*k)/2,image.PixelWidth*k,image.PixelHeight*k));}
  var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(v);if(jpeg)return ReviewPack.Encode(bmp,false);var plain=new FormatConvertedBitmap(bmp,PixelFormats.Bgr24,null,0);var raw=new byte[w*h*3];plain.CopyPixels(raw,w*3,0);return raw;
 }
 void ResumeLighting(){if(verify||sessionPrefs.Lighting is not LightingInput l)return;try{StartLighting(l);}catch(Exception e) when(e is System.Net.Sockets.SocketException or ArgumentException){state.Text="Lighting desk input did not start: "+e.Message;}}
 void LightingPanel(){
  var layout=new Grid{Margin=new Thickness(20,12,20,14)};
  var w=Dialog("Lighting desk",layout,Math.Min(856,SystemParameters.WorkArea.Width),686);
  layout.ColumnDefinitions.Add(new(){Width=new GridLength(1.48,GridUnitType.Star)});layout.ColumnDefinitions.Add(new());
  var panel=new StackPanel{Margin=new Thickness(0,0,24,0)};layout.Children.Add(panel);
  var chart=new StackPanel();Grid.SetColumn(chart,1);layout.Children.Add(chart);
  var saved=sessionPrefs.Lighting??new LightingInput();
  var status=ProductionField(ProductionStatus(),"Desk status");
  status.FontSize=16;status.FontWeight=FontWeights.SemiBold;panel.Children.Add(status);
  string[] places=["This computer only",..PrivateAddresses().Select(a=>a.ToString())];
  var kind=new ComboBox{ItemsSource=new[]{"Art-Net","sACN (E1.31)"},SelectedIndex=saved.Sacn?1:0};
  var listen=new ComboBox{ItemsSource=places,SelectedItem=places.Contains(saved.Listen)?saved.Listen:places[0]};
  var universe=new TextBox{Text=saved.Universe.ToString()};var address=new TextBox{Text=saved.Address.ToString()};
  panel.Children.Add(ProductionPair("Connection",kind,"Listen on",listen));
  panel.Children.Add(ProductionPair("Universe",universe,"First channel",address));
  var only=ProductionField(new TextBox{Text=saved.Only},"Allow only this desk address (optional)");
  panel.Children.Add(Label("Allow only this desk address (optional)"));panel.Children.Add(only);
  var feedback=ProductionStatus();
  void show(){status.Text=lighting==null?T("Off"):lighting.Frames==0?T("On")+". "+T("Waiting for the desk"):T("On")+". "+T("Receiving from the desk");status.Foreground=lighting==null?TextMuted:Tone("#46C267");}
  var row=new WrapPanel{Margin=new Thickness(0,12,0,8)};panel.Children.Add(row);
  row.Children.Add(Primary(ProductionButton("Turn on",feedback,()=>{
   if(!int.TryParse(universe.Text.Trim(),out int u)||!int.TryParse(address.Text.Trim(),out int a))throw new InvalidOperationException("Enter numbers for the universe and the first channel.");var pick=new LightingInput(u,a,kind.SelectedIndex==1,listen.SelectedIndex<=0?"":(string)listen.SelectedItem,only.Text.Trim());if(!pick.Valid)throw new InvalidOperationException("Check the universe, the first channel (1 to 496) and the desk address. sACN universes start at 1.");
   try{StartLighting(pick);}catch(System.Net.Sockets.SocketException){show();throw new InvalidOperationException("Another program is already listening for lighting data on this computer.");}sessionPrefs=sessionPrefs with{Lighting=pick};StorePreferences();show();})));
  row.Children.Add(ProductionButton("Turn off",feedback,()=>{StopLighting();sessionPrefs=sessionPrefs with{Lighting=null};StorePreferences();show();}));
  panel.Children.Add(Note("Turning on only learns where the faders are. A slide is taken when a channel changes after that."));
  chart.Children.Add(Heading("Channels"));
  var channels=new List<TextBlock>();
  foreach(string action in LightingInput.Chart){
   var channel=new DockPanel{MinHeight=25};
   var number=Ui.Words("",12,TextMuted,true);number.Width=38;number.VerticalAlignment=VerticalAlignment.Top;
   channels.Add(number);DockPanel.SetDock(number,Dock.Left);channel.Children.Add(number);
   var label=Ui.Words(action,12,TextMain);label.TextWrapping=TextWrapping.Wrap;label.VerticalAlignment=VerticalAlignment.Top;channel.Children.Add(label);chart.Children.Add(channel);
  }
  void previewChannels(){
   bool valid=int.TryParse(address.Text.Trim(),out int first)&&first is >=1 and <=496;
   for(int i=0;i<channels.Count;i++)channels[i].Text=valid?(first+i).ToString():"";
  }
  address.TextChanged+=(_,_)=>previewChannels();previewChannels();
  panel.Children.Add(Heading("Media pictures on the desk"));
  panel.Children.Add(Note("CITP sends playlist names and pictures to the desk. Stop it before the service."));
  var lists=ProductionField(new ComboBox{ItemsSource=ApiMedia(false).Select(m=>m.Name).ToArray(),SelectedIndex=0},"Media playlist");
  panel.Children.Add(lists);
  var pictures=ProductionStatus("",TextMuted);panel.Children.Add(pictures);
  void showPictures()=>pictures.Text=citp==null?T("Off"):T("On")+". "+citp.Pictures+" "+T("pictures sent");
  var send=ProductionButton("Send pictures",feedback,()=>{StartCitp(listen.SelectedIndex<=0?"":(string)listen.SelectedItem,lists.SelectedIndex);showPictures();});
  send.IsEnabled=lists.Items.Count>0;
  panel.Children.Add(ProductionActions(send,ProductionButton("Stop pictures",feedback,()=>{StopCitp();showPictures();}),Mini("Close",w.Close)));
  panel.Children.Add(feedback);
  show();showPictures();var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};poll.Tick+=(_,_)=>{show();showPictures();};poll.Start();w.Closed+=(_,_)=>poll.Stop();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 // Timecode carried as sound.
 AudioInputBus? ltcInput;PcmFanout.Feed? ltcFeed;LtcDecoder? ltcReader;string timecodeSource="MIDI";
 void StopLtc(){ltcFeed?.Dispose();ltcFeed=null;ltcReader=null;ltcInput?.Dispose();ltcInput=null;if(timecodeSource=="Audio"&&mtcChase){mtcChase=false;runner?.Pause();}}
 void StartLtc(string ffmpeg,CaptureAudioDevice device){StopLtc();ltcInput=new();ltcInput.Start(ffmpeg,device);ltcReader=new();}
 int ltcChannel;
 void PollLtc(){
  if(ltcReader==null||ltcInput==null)return;if(ltcFeed==null){if(ltcInput.Ready)ltcFeed=ltcInput.Subscribe();return;}
  while(ltcFeed is {Buffered:>=1920})ReadLtc(ltcFeed.Pull(1920));
 }
 void ReadLtc(byte[] pcm){for(int i=ltcChannel*2;i+1<pcm.Length;i+=4)if(ltcReader!.Push(BitConverter.ToInt16(pcm,i)) is MtcTime t){timecodeSource="Audio";ReceiveTimecode(t);}}
 void LtcPanel(){
  string? ffmpeg=AudioInputBus.Tool();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Timecode from sound",panel,560,470);
  var device=new ComboBox{ItemTemplate=NamedTemplate("Name")};
  var side=new ComboBox{ItemsSource=new[]{"Left","Right"},SelectedIndex=ltcChannel};
  side.SelectionChanged+=(_,_)=>ltcChannel=Math.Max(0,side.SelectedIndex);
  panel.Children.Add(ProductionPair("Audio input",device,"Channel",side,114));
  panel.Children.Add(Note("LTC reads timecode from the selected channel. Audio is never played or saved."));
  var feedback=ProductionStatus("",Warn);
  var status=new TextBlock{FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=TextMain,Margin=new Thickness(0,12,0,8)};AutomationProperties.SetName(status,"Timecode");panel.Children.Add(status);var row=new WrapPanel();panel.Children.Add(row);
  var find=ProductionField(new Button{Content=T("Find audio inputs")},"Find audio inputs");find.Click+=(_,_)=>findInputs();row.Children.Add(find);
  async void findInputs(){
   if(ffmpeg==null){feedback.Text=T("The media tools that come with the app are missing.");return;}
   find.IsEnabled=false;feedback.Text="";
   try{
    device.ItemsSource=await AudioInputBus.EnumerateAsync(ffmpeg);device.SelectedIndex=device.Items.Count>0?0:-1;
    if(device.Items.Count==0)feedback.Text=T("No audio inputs found.");
   }catch(Exception e) when(e is IOException or TimeoutException or System.ComponentModel.Win32Exception or InvalidOperationException){feedback.Text=T("Audio inputs could not be listed.");}
   finally{find.IsEnabled=true;}
  }
  var start=Primary(ProductionButton("Listen",feedback,()=>{if(ffmpeg==null||device.SelectedItem is not CaptureAudioDevice d)throw new InvalidOperationException("Find and choose an audio input first.");StartLtc(ffmpeg,d);}));
  start.IsEnabled=false;device.SelectionChanged+=(_,_)=>start.IsEnabled=device.SelectedItem is CaptureAudioDevice;row.Children.Add(start);
  var stop=ProductionButton("Stop",feedback,StopLtc);row.Children.Add(stop);
  row.Children.Add(ProductionButton("Timeline follows this",feedback,()=>{ChaseTimecode();w.Close();}));
  panel.Children.Add(Note("The timeline pauses if the timecode stops or jumps. Taking a slide by hand also stops following."));panel.Children.Add(feedback);
  void show(){
   status.Text=ltcInput==null?T("Off"):Fresh?Stamp(latestMtc!):T("Listening, no timecode yet");
   stop.IsEnabled=ltcInput!=null;
  }
  show();var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};poll.Tick+=(_,_)=>show();poll.Start();w.Closed+=(_,_)=>poll.Stop();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 static string Stamp(MtcTime t)=>$"{t.Hours:00}:{t.Minutes:00}:{t.Seconds:00}{(t.RateCode==2?";":":")}{t.Frames:00}";
 bool Fresh=>latestMtc!=null&&mtcClock.Elapsed.TotalSeconds-lastMtcClock<=1;
}
