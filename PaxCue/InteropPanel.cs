using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 LocalControl? localControl;WebControl? webControl;
 // The prop endpoint has neither a value form nor a confirmation screen.
 // Never treat a destructive show reset as a normal toggle.
 OverlayTemplate[]? remoteOverlaySource;
 OverlayTemplate[] remoteOverlays=[];
 OverlayTemplate[] RemoteOverlays(){
  if(!ReferenceEquals(remoteOverlaySource,doc.Overlays)){
   remoteOverlaySource=doc.Overlays;
   remoteOverlays=(remoteOverlaySource??[]).Where(o=>!o.ClearToLogo&&MessageFields.Names(o.Visual).Length==0).ToArray();
  }
  return remoteOverlays;
 }
 IReadOnlyList<Occurrence>? remoteSequence;
 int remoteCursor;
 Occurrence? remoteLive,remoteNotices;
 RemoteCue[] remoteTiles=[];
 void ReleaseRemoteCache(){
  remoteSequence=null;remoteTiles=[];remoteLive=null;remoteNotices=null;
  remoteOverlaySource=null;remoteOverlays=[];
 }
 RemoteCue[] RemoteTiles(Snapshot snapshot){
  var live=!snapshot.AudienceBlack&&snapshot.Layers.ContainsKey(Plane.Slide)?snapshot.Current:null;
  var notices=!snapshot.AudienceBlack&&snapshot.Layers.ContainsKey(Plane.Announcement)?snapshot.AnnouncementCurrent:null;
  // Engine creates a fresh, read-only sequence on every edit. Polls between
  // edits and takes can share the same immutable tiles, including their keys.
  if(ReferenceEquals(engine.Sequence,remoteSequence)&&remoteCursor==engine.Cursor&&ReferenceEquals(live,remoteLive)&&ReferenceEquals(notices,remoteNotices))return remoteTiles;
  remoteSequence=engine.Sequence;remoteCursor=engine.Cursor;remoteLive=live;remoteNotices=notices;
  return remoteTiles=remoteSequence.Take(250).Select((o,i)=>new RemoteCue(i+1,o.Title,o.Section,o.Cue.Name,remoteCursor==i,
   Destinations.Same(o,live)||Destinations.Same(o,notices),o.Cue.Disabled,RemoteCue.KeyFor(o))).ToArray();
 }
 async Task<ControlReply> HandleRemote(ControlCommand cmd,System.Threading.CancellationToken cancel){
  return await Dispatcher.InvokeAsync(()=>{
   cancel.ThrowIfCancellationRequested();
   bool ok=true;string? takeError=null;
   switch(cmd.Command){
    case "status":break;
    case "take":{
     // Validate on the UI dispatcher immediately before taking. A keyed press must
     // not follow a playlist edit to a different slide at the same position.
     int index=cmd.Index.GetValueOrDefault();
     var target=index>=1&&index<=engine.Sequence.Count?engine.Sequence[index-1]:null;
     if(cmd.OccurrenceKey is string key&&(target==null||!String.Equals(key,RemoteCue.KeyFor(target),StringComparison.Ordinal)))
      takeError=T("The service order changed. Choose the cue again.");
     else if(target==null)takeError="No valid cue";
     else if(target.Cue.Disabled)takeError=T("This cue is disabled.");
     else ManualTake(index-1);
     ok=takeError==null;break;
    }
    case "next":PauseForManual();ok=engine.Next();break;
    case "previous":PauseForManual();ok=engine.Previous();break;
    case "blackout":ManualBlack();break;
    case "clear-slide":ManualClear();break;
    case "clear-all":PauseForManual();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All));break;
    case "macro":{var m=doc.Macros.FirstOrDefault(x=>x.Name==cmd.Name);if(ok=m!=null){PauseForManual();engine.Execute(m!.Actions);}break;}
    case "look":if(ok=doc.Looks.Any(x=>x.Name==cmd.Name))engine.Execute(new CueAction(ActionKind.SetLook,Argument:cmd.Name));break;
    case "prop":{var o=RemoteOverlays().FirstOrDefault(x=>x.Name==cmd.Name);if(ok=o!=null)TriggerOverlay(o!);break;}
    case "timer-start":if(ok=cmd.Seconds is >=1 and <=86400)engine.Execute(new CueAction(ActionKind.StartTimer,Argument:"Service starts",Seconds:(int)cmd.Seconds));break;
    case "timer-stop":engine.Execute(new CueAction(ActionKind.StopTimer));break;
    case "timer-add":{var t=string.IsNullOrEmpty(cmd.Name)?null:(engine.State.NamedTimerStates??[]).FirstOrDefault(x=>x.Name==cmd.Name);if(ok=Math.Abs(cmd.Seconds) is >=1 and <=86400&&(t!=null||string.IsNullOrEmpty(cmd.Name)&&engine.State.TimerDeadline!=null))engine.Execute(new CueAction(ActionKind.AdjustTimer,Argument:t?.Id.ToString()??"",Seconds:(int)cmd.Seconds));break;}
    case "message":if(string.IsNullOrWhiteSpace(cmd.Name))engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Message));else if(ok=cmd.Name.Length<=500)ShowAudienceMessage(cmd.Name.Trim());break;
    case "stage-message":if(ok=(cmd.Name?.Length??0)<=500)engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:cmd.Name?.Trim()??""));break;
    default:ok=false;break;
   }
      var snapshot=engine.State;string lyrics(Scene? scene){var str=scene==null?"":string.Join("\n",scene.Elements.Where(PublicCueWords).Select(e=>e.Value));return str.Length>8000?str[..8000]:str;}
   var timerText=string.Join("\n",(snapshot.NamedTimerStates??[]).Select(t=>t.Name+" "+t.Format(DateTimeOffset.UtcNow)));
   if(snapshot.TimerDeadline is DateTimeOffset deadline)timerText=string.Join("\n",new[]{timerText,snapshot.TimerName+" "+TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling((deadline-DateTimeOffset.UtcNow).TotalSeconds))).ToString(@"hh\:mm\:ss")}.Where(x=>x.Length>0));
   var remoteCues=RemoteTiles(snapshot);
   return new ControlReply(ok,ok?"OK":takeError??(cmd.Command is "next" or "previous"?"No valid cue":"Not available right now"),snapshot.Revision,snapshot.Current?.Cue.Name,snapshot.Next?.Cue.Name,snapshot.AudienceBlack,lyrics(snapshot.Layers.GetValueOrDefault(Plane.Slide)),lyrics(snapshot.Next?.Cue.Visual),timerText,remoteCues,StageMessage:snapshot.StageMessage,Macros:doc.Macros.Take(60).Select(m=>m.Name).ToArray(),Looks:doc.Looks.Take(30).Select(l=>l.Name).ToArray(),Props:RemoteOverlays().Take(60).Select(o=>o.Name).ToArray(),PropsUp:(snapshot.ActiveOverlays??[]).Select(o=>o.Name).ToArray(),Look:snapshot.Look);
  },DispatcherPriority.Normal,cancel).Task;
 }
 void ControlPanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Presenter remote and monitor",panel,750,740);
  var enablePicture=new CheckBox{Content=T("Include an audience picture token"),Foreground=TextMain,IsChecked=false,Margin=new Thickness(0,6,0,4)};
  enablePicture.ToolTip=T("This optional token shows a silent, low-rate preview of live audience output, including any camera already on screen.");
  var buttons=new CheckBox{Content=T("Allow Stream Deck and other programs on this computer to run the show"),IsChecked=buttonPipe!=null,Foreground=TextMain,Margin=new Thickness(0,4,0,4)};
  var addresses=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(x=>x.Address).Where(RemoteScope.PrivateV4).Distinct().ToArray();
  var choose=new ComboBox{ItemsSource=addresses,SelectedIndex=addresses.Length>0?0:-1,MinWidth=154,Margin=new Thickness(0,0,8,4)};
  System.Windows.Automation.AutomationProperties.SetName(choose,T("Private network address"));
  var status=TransferTitle("");panel.Children.Add(status);
  var details=new StackPanel();panel.Children.Add(details);
  var feedback=TransferInfo("");feedback.Visibility=Visibility.Collapsed;
#if !MAC
  System.Windows.Automation.AutomationProperties.SetLiveSetting(feedback,System.Windows.Automation.AutomationLiveSetting.Polite);
#endif
  var reveal=new CheckBox{Content=T("Show session tokens"),Foreground=TextMain,IsChecked=false,Margin=new Thickness(0,0,12,4)};
  var remote=Btn("Open browser remote",()=>{
   if(webControl!=null)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(webControl.Url){UseShellExecute=true});
  });
  void copied(string value,string caption){
   try{Clipboard.SetText(value);feedback.Text=T(caption);feedback.Foreground=Good;}
   catch(Exception ex){feedback.Text=ex.Message;feedback.Foreground=Bad;}
   feedback.Visibility=Visibility.Visible;
  }
  string all="";
  var copy=Btn("Copy all connection details",()=>{if(all!="")copied(all,"Copied all connection details, including operator access.");});
  copy.ToolTip=T("Includes every token. Share individual tokens to grant limited access.");
  var actions=new WrapPanel{Children={reveal,copy,remote}};panel.Children.Add(actions);panel.Children.Add(feedback);
  Button local=null!;
  local=Btn("Enable local TCP",()=>{
   if(localControl==null){var server=new LocalControl(HandleRemote);server.Start();localControl=server;}
   show();
  });
  void credential(string name,string purpose,string secret){
   var line=new DockPanel{Margin=new Thickness(0,0,0,4)};
   var copyToken=Mini("Copy",()=>copied(secret,"Token copied."),T("Copy token")+"    "+T(name));
   copyToken.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(copyToken,Dock.Right);line.Children.Add(copyToken);
   var role=Small(name,12,TextMain);role.Width=148;role.ToolTip=T(name);DockPanel.SetDock(role,Dock.Left);line.Children.Add(role);
   var text=TransferInfo(reveal.IsChecked==true?secret:T(purpose));text.Margin=new Thickness(0);text.VerticalAlignment=VerticalAlignment.Center;
   line.Children.Add(text);details.Children.Add(line);
  }
  void show(){
   details.Children.Clear();feedback.Visibility=Visibility.Collapsed;
   bool active=localControl!=null||webControl!=null;
   status.Text=T(active?"Active connections":"Browser and TCP sessions are off");
   remote.Visibility=webControl!=null?Visibility.Visible:Visibility.Collapsed;
   actions.Visibility=active?Visibility.Visible:Visibility.Collapsed;
   copy.Visibility=reveal.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
   local.IsEnabled=localControl==null;
   var parts=new List<string>();
   if(localControl!=null){
    var endpoint="127.0.0.1:"+localControl.Port;
    parts.Add($"Local TCP: {endpoint}\nToken: {localControl.Token}");
    details.Children.Add(TransferInfo("TCP    "+endpoint,TextMain));
    credential("Local TCP","Local control on this computer",localControl.Token);
   }
   if(webControl!=null){
    parts.Add($"Browser: {webControl.Url}\nOperator token: {webControl.Token}\nMonitor token: {webControl.MonitorToken}"+(webControl.ScreenToken!=null?"\nAudience picture token: "+webControl.ScreenToken:""));
    var url=webControl.Url;var address=new DockPanel();
    var copyUrl=Mini("Copy address",()=>copied(url,"Address copied."));DockPanel.SetDock(copyUrl,Dock.Right);
    address.Children.Add(copyUrl);address.Children.Add(Small(url,13,TextMain));details.Children.Add(address);
    credential("Operator","Can take cues and control the service",webControl.Token);
    credential("Text monitor","Read-only stage lyrics, timers and messages",webControl.MonitorToken);
    if(webControl.ScreenToken!=null)credential("Audience picture","Silent audience preview, including live cameras",webControl.ScreenToken);
   }
   all=string.Join("\n\n",parts);
  }
  reveal.Click+=(_,_)=>show();
  void browser(System.Net.IPAddress? ip=null){
   webControl?.Dispose();webControl=null;StopRemotePicture();reveal.IsChecked=false;
   var server=ip==null?new WebControl(HandleRemote,picture:enablePicture.IsChecked==true?CaptureRemotePicture:null):
    new WebControl(HandleRemote,ip,enablePicture.IsChecked==true?CaptureRemotePicture:null);
   try{server.Start();webControl=server;show();}
   catch(Exception ex){server.Dispose();show();feedback.Text=ex.Message;feedback.Foreground=Bad;feedback.Visibility=Visibility.Visible;}
  }
  panel.Children.Add(Heading("This computer"));
  panel.Children.Add(buttons);buttons.Click+=(_,_)=>{SetButtons(buttons.IsChecked==true);sessionPrefs=sessionPrefs with{Buttons=buttonPipe!=null};StorePreferences();};
  panel.Children.Add(Note("Only programs run by you on this computer can connect. This choice is remembered."));
  panel.Children.Add(Heading("Session access"));
  panel.Children.Add(enablePicture);panel.Children.Add(Note("The picture monitor can show a live camera. Enabling a browser session replaces existing browser tokens."));
  panel.Children.Add(new WrapPanel{Children={local,Btn("Enable local web remote",()=>browser())}});
  panel.Children.Add(Heading("Private network"));
  panel.Children.Add(TransferInfo(T("HTTP sends tokens and show content without encryption. Use an isolated, trusted network. Never expose this service to the internet."),Warn));
  var lan=Btn("Enable trusted LAN remote",()=>{
   if(choose.SelectedItem is not System.Net.IPAddress ip)return;
   if(MessageBox.Show(w,"Enable HTTP on the selected private network address? The token and show content are unencrypted on that local network. Use only a trusted, isolated LAN. This will not modify firewall rules or open public internet access.","Explicit LAN remote activation",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   browser(ip);
  });
  if(addresses.Length>0)panel.Children.Add(new WrapPanel{Children={choose,lan}});else panel.Children.Add(Note("No private IPv4 address available."));
  var disable=Btn("Disable all remote access",()=>{
   localControl?.Dispose();localControl=null;webControl?.Dispose();webControl=null;StopRemotePicture();SetButtons(false);StopShowApi();StopLighting();StopCitp();buttons.IsChecked=false;sessionPrefs=sessionPrefs with{Buttons=false,Network=null,Lighting=null};StorePreferences();StopLink();reveal.IsChecked=false;show();
  });
  var close=Btn("Close",w.Close);close.IsCancel=true;panel.Children.Add(TransferActions(disable,close));
  show();w.ShowDialog();
 }
 void ExportNativePresentation(){
  if(Selected is not Presentation p){state.Text="Choose a library presentation";return;}
  ExportNativeSong(p);
 }
 // One .pro document has no media archive. Use the standalone writer for both File and Chart.
 // Bound text can have private stage samples, so it must never turn into ordinary public lyrics.
 sealed record NativeSongCopy(byte[] Bytes,string[] Warnings);
 static NativeSongCopy PrepareNativeSong(Presentation song,Guid[]? order,bool includeNotes){
  if(song.Cues.Length is 0 or >3000)throw new InvalidDataException(T("Choose a presentation with 1 to 3,000 slides."));
  var warnings=new HashSet<string>();
  if(order!=null&&!order.SequenceEqual(song.Arrangements.FirstOrDefault()?.GroupIds??song.Groups.Select(g=>g.Id).ToArray())){
   var first=song.Arrangements.FirstOrDefault(a=>a.GroupIds.SequenceEqual(order))??new Arrangement(Guid.NewGuid(),T("Chart order"),order);
   song=song with{Arrangements=[first,..song.Arrangements.Where(a=>a.Id!=first.Id)]};
  }
  if(song.Arrangements.Length>1||song.Arrangements.FirstOrDefault() is Arrangement firstOrder&&song.Groups.Any(g=>!firstOrder.GroupIds.Contains(g.Id)))
   warnings.Add(T("All sections and arrangements are included, even sections outside the selected order."));
  if(song.Chart is SongChart chart&&(chart.Capo>0||chart.Tempo!=""||chart.Meter!=""))
   warnings.Add(T("Chords use the concert key. Capo, tempo and meter stay in PaxCue."));
  var cues=includeNotes?song.Cues:song.Cues.Select(c=>c with{Notes=""}).ToArray();
  var copy=NativeExport.Write(song with{Cues=cues});
  if(copy.Bytes.Length>NativeBundle.MaxDocumentBytes)throw new InvalidDataException(T("The .pro document exceeds 20 MB."));
  foreach(var issue in copy.Warnings)warnings.Add(T(issue));
  return new(copy.Bytes,warnings.ToArray());
 }
 NativeSongCopy? ReviewNativeSong(Presentation p,Guid[]? order,bool? verificationChoice=null){
  var panel=new StackPanel{Margin=new Thickness(18)};
  var window=Dialog("Review .pro export",panel,640,510);
  panel.Children.Add(TransferTitle(p.Title));
  panel.Children.Add(Note("A .pro file contains editable slides and chords."));
  var notes=new CheckBox{Content=T("Include private slide notes"),IsChecked=false,IsEnabled=p.Cues.Any(c=>!string.IsNullOrWhiteSpace(c.Notes)),
   Foreground=TextMain,Margin=new Thickness(0,8,0,10)};
  if(notes.IsEnabled){panel.Children.Add(notes);panel.Children.Add(TransferPrivacy(notes));}
  var details=new TextBox{MinHeight=76,MaxHeight=206,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  System.Windows.Automation.AutomationProperties.SetName(details,T("Export details"));panel.Children.Add(details);
  NativeSongCopy? prepared=null,selected=null;
  var choose=Primary(Btn("Choose .pro file…",()=>{if(prepared==null)return;selected=prepared;window.Close();}));
  var cancel=Btn("Cancel",window.Close);cancel.IsCancel=true;panel.Children.Add(TransferActions(choose,cancel));
  void review(){
   prepared=null;choose.IsEnabled=false;
   try{
    bool include=notes.IsChecked==true;
    prepared=PrepareNativeSong(p,order,include);
    details.Foreground=TextMain;
    // Keep the exported warning list intact. Two omissions can share one remedy in the review.
    var mediaNote=T("Pictures and videos are left out of a single .pro file. Export a bundle or playlist to include them.");
    var actionNote=T("Slide actions are left out of a single .pro file. Export a bundle or playlist to include them.");
    details.Text=prepared.Warnings.Contains(mediaNote)&&prepared.Warnings.Contains(actionNote)
     ?string.Join("\n\n",prepared.Warnings.Where(line=>line!=mediaNote&&line!=actionNote).Append(T("Use a bundle or playlist to include pictures, videos and slide actions.")))
     :string.Join("\n\n",prepared.Warnings);
    details.Visibility=prepared.Warnings.Length>0?Visibility.Visible:Visibility.Collapsed;
    choose.IsEnabled=true;
   }catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or ArgumentException){details.Foreground=Bad;details.Text=ex.Message;details.Visibility=Visibility.Visible;}
  }
  notes.Checked+=(_,_)=>review();notes.Unchecked+=(_,_)=>review();review();
  if(verify){
   window.Opacity=0;window.ShowInTaskbar=false;window.ShowActivated=false;window.Show();window.UpdateLayout();
   Must(notes.IsChecked==false&&prepared!=null&&choose.IsEnabled,"private notes must default off for a single .pro");
   if(verificationChoice==true){
    var previous=prepared;notes.IsChecked=true;
    Must(notes.IsEnabled&&prepared!=null&&!ReferenceEquals(previous,prepared),"the notes option must regenerate the reviewed .pro");
   }
   if(verificationChoice==false)SaveWindow("native-document-review.png",window);
   (verificationChoice==null?cancel:choose).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }else window.ShowDialog();
  return selected;
 }
 void ExportNativeSong(Presentation song,Guid[]? order=null){
  if(!CanWriteWorkspace()||!WorkspaceReady(false))return;
  var copy=ReviewNativeSong(song,order);if(copy==null)return;
  var title=string.Concat(song.Title.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'-':c)).Trim(' ','.');
  var f=new SaveFileDialog{Filter="ProPresenter|*.pro",FileName=(title==""?"Presentation":title)+".pro",OverwritePrompt=true};
  if(f.ShowDialog(this)!=true||!CanWriteWorkspace()||!WorkspaceReady(false))return;
  if(!ExportPathAllowed(f.FileName,".pro"))return;
  WriteExportFile(f.FileName,copy.Bytes);
  state.Text=string.Format(T("Saved {0}."),Path.GetFileName(f.FileName));
 }
 static void WriteExportFile(string target,byte[] bytes)=>new ReviewedExport(target).Write(output=>output.Write(bytes));
 void ImportPresentations(){
  if(!CanImport())return;
  var dlg=new OpenFileDialog{Multiselect=true,Filter="Presentations and playlists|*.pro;*.proBundle;*.proPlaylist;*.pro5;*.pro6;*.pro5x;*.pro6x;*.pro5pl;*.pro6pl;*.pro5plx;*.pro6plx;*.pptx;*.txt;*.cho;*.chordpro;*.crd;*.xml;*.usr;*.pdf;*.json;*.stagechart|"+T("Charts and Stage Chart sets")+"|*.pdf;*.json;*.stagechart|ProPresenter|*.pro;*.proBundle;*.proPlaylist;*.pro5;*.pro6;*.pro5x;*.pro6x;*.pro5pl;*.pro6pl;*.pro5plx;*.pro6plx|PowerPoint|*.pptx|Text|*.txt|ChordPro|*.cho;*.chordpro;*.crd|OpenLyrics, OpenSong and SongSelect|*.xml;*.usr;*.txt"};
  if(dlg.ShowDialog(this)!=true)return;
  ImportInBackground(dlg.FileNames);
 }
 void ImportFiles(string[] files,bool? backgrounds=null,bool? replace=null){
  if(!CanImport())return;
  using var read=ReadImports(files);FinishImport(files,read,backgrounds,replace);
 }
 sealed record ImportRead(List<ImportResult> Songs,List<NativePlan> Plans,List<string> Notes,List<string> Failures):IDisposable{
  public ProSelection? Migration;
  public Dictionary<Guid,string> SourceFolders {get;}=[];
  public ImportAssets Assets{get;}=new();
  public HashSet<Guid> PowerPointSongs{get;}=[];
  public ImportResult ForOptions(ImportResult item,bool backgrounds)=>!backgrounds&&PowerPointSongs.Contains(item.Presentation.Id)?WithoutBackground(item):item;
  public void Dispose()=>Assets.Dispose();
  public HashSet<Guid> StudioSongs{get;}=[];
  // Fix the replacement map against the reviewed library before mutating it. Two
  // sources titled alike must never replace each other midway through the batch.
  public Dictionary<Guid,Guid> Replacements{get;}=[];
  public string[] Separate{get;private set;}=[];
  public string[] ReviewTitles(Workspace original){
   Replacements.Clear();var replaceable=new List<string>();var separate=new List<string>();
   var library=original.Library.ToLookup(p=>LibraryMaintenance.TitleKey(p.Title));
   foreach(var group in Songs.GroupBy(s=>LibraryMaintenance.TitleKey(s.Presentation.Title))){
    var ordinary=group.Where(s=>!StudioSongs.Contains(s.Presentation.Id)).ToArray();
    if(ordinary.Length==0)continue;
    var targets=library[group.Key].Take(2).ToArray();
    var source=ordinary[0].Presentation;
    if(group.Count()>1||targets.Length>1||group.Key.Length==0){separate.Add(source.Title);continue;}
    if(targets.Length==1){
     Replacements.Add(source.Id,targets[0].Id);replaceable.Add(source.Title);
    }
   }
   Separate=separate.ToArray();
   return replaceable.ToArray();
  }
 }
 // A Studio backup can include different arrangements, capos or keys for the same title.
 // Never replace a song by title here. Only reuse a unique, unmodified import from an earlier run.
 Workspace PlaceImport(Workspace next,ImportRead read,Presentation song,bool replace,Dictionary<Guid,Guid> placed){
  if(read.StudioSongs.Contains(song.Id)){
   var copies=next.Library.Where(x=>StageChartStudio.Identical(x,song)&&!placed.ContainsValue(x.Id)).Take(2).ToArray();
   if(copies.Length==1){placed[song.Id]=copies[0].Id;return next;}
   replace=false;
  }
  if(replace&&read.Replacements.TryGetValue(song.Id,out var id)){
   placed.Add(song.Id,id);return LibraryReplace.Apply(next,id,song);
  }
  placed.Add(song.Id,song.Id);
  return next with{Library=[..next.Library,song]};
 }
 static ImportRead ReadImports(string[] files,bool chartMode=false,System.Threading.CancellationToken cancel=default,ProSelection? migration=null){
  var imports=new List<ImportResult>();var plans=new List<NativePlan>();var notes=new List<string>();var failures=new List<string>();
  var read=new ImportRead(imports,plans,notes,failures);long studioBytes=0;
  read.Migration=migration;
  if(migration==null&&files.Length>50)failures.Add("Only the first 50 files were read. Import the rest separately.");
  foreach(var file in files.Take(migration==null?50:ProSelection.Maximum)){
   if(cancel.IsCancellationRequested)break;
   try{
    var ext=Path.GetExtension(file).ToLowerInvariant();
    if(ext is ".pro" or ".probundle" or ".proplaylist"||OldPresentation.Handles(ext)){if(migration!=null) migration.Validate(file);
     var package=read.Assets.Read(folder=>NativeImport.FileRead(file,folder,migration?.Links));
     if(migration!=null){
      if(imports.Count+package.Songs.Length>3000){read.Failures.Add("Limit of 3,000 presentations exceeded. Select smaller folders.");read.Songs.Clear();read.Plans.Clear();read.Migration=null;break;}
      foreach(var item in package.Songs)read.SourceFolders[item.Presentation.Id]=migration.Library(file);
     }
     imports.AddRange(package.Songs);plans.AddRange(package.Plans);notes.AddRange(package.Warnings);}
    else if(ext==".pdf")imports.Add(new(ChartPdf.Read(file),[]));
    else if(ext==".stagechart"){
     using var stream=File.OpenRead(file);
     if((studioBytes+=stream.Length)>32_000_000)throw new InvalidDataException("Import up to 32 MB of Stage Chart Studio files at once.");
     using var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true),true);
     var package=StageChartStudio.Read(reader.ReadToEnd());
     if(read.StudioSongs.Count+package.Songs.Length>1000)throw new InvalidDataException("Import up to 1,000 charts at once.");
     imports.AddRange(package.Songs);plans.AddRange(package.Plans);notes.AddRange(package.Warnings);
     read.StudioSongs.UnionWith(package.Songs.Select(s=>s.Presentation.Id));
    }
    else if(ext==".json"){if(new FileInfo(file).Length>32_000_000)throw new IOException("That set is larger than 32 MB.");var (name,set)=SongCharts.Restore(File.ReadAllText(file));imports.AddRange(set.Select(p=>new ImportResult(p,[])));plans.Add(new(name,set.Select(p=>new NativePlanItem(p.Title,Presentation:p.Id,Arrangement:p.Arrangements.FirstOrDefault()?.Id)).ToArray()));}
    else if(ext==".pptx"){
     var deck=read.Assets.Read(folder=>PptxImport.Read(file,folder));imports.Add(deck);read.PowerPointSongs.Add(deck.Presentation.Id);
    }
    else if(ext is ".xml" or ".usr")imports.Add(new(SongFormats.Read(file),[]));
    else if(ext is ".cho" or ".chordpro" or ".crd" or ".txt"){
     using var reader=File.OpenText(file);
     if(reader.BaseStream.Length>2_000_000)throw new IOException("Text file too large");
     var words=reader.ReadToEnd();var title=Path.GetFileNameWithoutExtension(file);
     if(ext==".txt"&&SongFormats.LooksLikeSongSelect(words)){imports.Add(new(SongFormats.SongSelectText(words),[]));continue;}
     // Chart exports include section labels, band lines and settings that the plain slide importer cannot represent.
     bool chartFacts=System.Text.RegularExpressions.Regex.IsMatch(words,@"(?im)^\s*\{(?:comment|writer|capo|tempo|time)\s*:");
     if(chartMode||ext==".crd"||chartFacts&&(ext!=".txt"||System.Text.RegularExpressions.Regex.IsMatch(words,@"(?im)^\s*\{(?:title|key)\s*:"))){
      imports.Add(SongCharts.ReadChartText(words,title));continue;
     }
     if(ext!=".txt"){imports.Add(ChordSong.Import(new StringReader(words),title));continue;}
     var blocks=System.Text.RegularExpressions.Regex.Split(words.Trim(),@"\r?\n\s*\r?\n").Where(x=>!string.IsNullOrWhiteSpace(x)).Take(500).ToArray();
     if(blocks.Length==0)throw new InvalidDataException("Empty text file");
     var cues=blocks.Select((x,i)=>new Cue(Guid.NewGuid(),"Slide "+(i+1),Scene.Text(x),[])).ToArray();
     imports.Add(new(new(Guid.NewGuid(),Path.GetFileNameWithoutExtension(file),cues,[new(Guid.NewGuid(),"Imported slides","#3972BD",cues.Select(c=>c.Id).ToArray())],[]),[]));
    }else throw new InvalidDataException("Unsupported presentation or chart file type.");
   }catch(Exception e){failures.Add(Path.GetFileName(file)+": "+e.Message);}
  }
  return read;
 }
 void FinishImport(string[] files,ImportRead read,bool? backgrounds,bool? replace){
  if(!CanImport())return;var session=mediaSession;
  var imports=read.Songs;var failures=read.Failures;var notes=new HashSet<string>();int added=0;
  if(imports.Count>0||read.Plans.Count>0||read.Migration?.Media.Length>0){
   var original=doc;var existing=read.ReviewTitles(original);
   var options=backgrounds!=null||replace!=null?new ImportChoice(backgrounds??true,replace??false):AskImport(files.Any(f=>f.EndsWith(".pptx",StringComparison.OrdinalIgnoreCase)),existing,read.Separate);
   if(options==null||!ReferenceEquals(original,doc)||session!=mediaSession||importOperation?.IsCancellationRequested==true||!CanImport()){state.Text=T("Import cancelled. Nothing changed.");return;}if(!options.Backgrounds)imports=imports.Select(item=>read.ForOptions(item,false)).ToList();
   if(read.Separate.Length>0)notes.Add(T("Repeated titles were kept as separate presentations."));
   var was=playlist;
   try{
    // One undo step covers the songs, their actions, any new timers and the playlists.
    var next=doc;var placed=new Dictionary<Guid,Guid>();var timelines=new List<(Guid Song,NativeTimeline Time)>();
    foreach(var import in imports){
     (next,var song,var time)=NativeLinks.AttachAll(next,import,notes);song=Colored(song);if(time!=null)timelines.Add((song.Id,time));
     next=PlaceImport(next,read,song,options.Replace,placed);
    }
    if(read.Migration!=null)next=read.Migration.Organize(next,read.SourceFolders,placed,notes);
    next=NativeLinks.AddPlans(next,read.Plans,placed,notes);added=next.Playlists.Length-doc.Playlists.Length;
    if(added>0&&read.StudioSongs.Count==0)playlist=next.Playlists[doc.Playlists.Length].Id;
    foreach(var (made,time) in timelines)next=NativeLinks.AddTimeline(next,placed[made],time,notes);
    if(!ReferenceEquals(next,doc)){Rebase(next);read.Assets.Accept();}
    imports=imports.Where(i=>!read.StudioSongs.Contains(i.Presentation.Id)||placed[i.Presentation.Id]==i.Presentation.Id).ToList();
   }catch(InvalidDataException e){playlist=was;added=0;failures.Add(e.Message);imports=[];}
   catch{playlist=was;throw;}
  }
  var warnings=imports.SelectMany(i=>i.Warnings).Concat(read.Notes).Concat(notes).Distinct().ToArray();
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Import review",panel,680,500);
  string result=TransferCount(imports.Count,"presentation","presentations");
  if(added>0)result+="      "+TransferCount(added,"playlist","playlists");
  panel.Children.Add(TransferTitle(T("Imported")+"    "+result));
  panel.Children.Add(Note("Live output unchanged."));
  if(warnings.Length+failures.Count>0){
   var results=new StackPanel();
   if(failures.Count>0){
    var heading=Heading("Could not import");heading.Foreground=Bad;results.Children.Add(heading);
    foreach(var issue in failures)results.Children.Add(TransferInfo(issue,TextMain));
   }
   if(warnings.Length>0){
    results.Children.Add(Heading("Check before the service"));
    foreach(var issue in warnings){
     var display=issue.StartsWith("PowerPoint imports editable text,",StringComparison.Ordinal)&&issue.EndsWith("animations and transitions remain partial.",StringComparison.Ordinal)
      ?T("PowerPoint master artwork, complex styles, skew, text effects, charts, animations and transitions may look different."):issue;
     var line=TransferInfo(display,TextMain);
     if(display!=issue)line.ToolTip=issue;
     results.Children.Add(line);
    }
   }
   panel.Children.Add(new ScrollViewer{Content=results,MaxHeight=288,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  }
  panel.Children.Add(TransferActions(Primary(Btn("Done",w.Close))));
  if(verify){
   importReview=[..warnings,..failures];
   w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();
   SaveWindow("import-review.png",w);w.Close();return;
  }
  w.ShowDialog();
 }
 string[] importReview=[];
}
