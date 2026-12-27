using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
public partial class MainWindow{
 readonly Dictionary<Window,DisplayProfile> profileWindows=new();readonly Dictionary<Window,Scene?> frozenStageScenes=new();
 Window? multiview;
 Surface? multiAudience,multiStage,multiNext;
 Snapshot ForRoute(Window w,Snapshot s)=>profileWindows.TryGetValue(w,out var route)?OutputProjection.Apply(s,route,frozenStageScenes.GetValueOrDefault(w),masks.GetValueOrDefault(w)):s;
 void OutputProfiles(){
  var records=(doc.Displays??[]).ToList();var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Output configuration",panel,650,740);
  var list=new ListBox{Height=130,DisplayMemberPath="Name"};panel.Children.Add(Label("Logical screens"));panel.Children.Add(list);
  var name=new TextBox{Text="Audience"};panel.Children.Add(Label("Screen name"));panel.Children.Add(name);
  var type=new ComboBox{ItemsSource=new[]{"Audience","Stage"},SelectedIndex=0};panel.Children.Add(type);
  var screens=ConnectedScreens.Where(x=>!x.Primary).ToArray();var devices=new ComboBox{ItemsSource=new[]{"Windowed rehearsal"}.Concat(screens.Select(x=>x.DeviceName)).ToArray(),SelectedIndex=0};panel.Children.Add(Label("Physical destination (primary display excluded)"));panel.Children.Add(devices);
  var look=new ComboBox{ItemsSource=new[]{"Follow live look"}.Concat(doc.Looks.Select(x=>x.Name)).ToArray(),SelectedIndex=0};panel.Children.Add(Label("Audience look"));panel.Children.Add(look);var style=new ComboBox{ItemsSource=OutputStyles.All,SelectedIndex=0};panel.Children.Add(Label("Audience output style (separate key/fill is software only; no SDI, genlock or hardware alpha)"));panel.Children.Add(style);
  var stage=new ComboBox{ItemsSource=new[]{"Follow live stage"}.Concat(StageLayouts.Names(doc)).ToArray(),SelectedIndex=0};panel.Children.Add(Label("Stage layout"));panel.Children.Add(stage);
  var margin=new TextBox{Text="0"};panel.Children.Add(Label("Safe margin (0–0.2)"));panel.Children.Add(margin);var rotate=new ComboBox{ItemsSource=new[]{0,90,180,270},SelectedIndex=0};panel.Children.Add(Label("Rotation"));panel.Children.Add(rotate);
  OutputCalibration? calibration=null;panel.Children.Add(Btn("Corners, edges, brightness and color…",()=>{if(EditOutputCalibration(calibration??new()) is OutputCalibration c)calibration=c;}));var enabled=new CheckBox{Content="Enabled when explicitly opened",IsChecked=true,Foreground=System.Windows.Media.Brushes.White};panel.Children.Add(enabled);
  void redraw(int i=0){list.ItemsSource=null;list.ItemsSource=records.ToArray();list.SelectedIndex=Math.Min(i,records.Count-1);}
  list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is DisplayProfile p){name.Text=p.Name;type.SelectedIndex=p.Stage?1:0;devices.SelectedItem=p.Device==""?"Windowed rehearsal":p.Device;look.SelectedItem=p.Look??"Follow live look";stage.SelectedItem=p.StageLayout??"Follow live stage";margin.Text=p.SafeMargin.ToString(System.Globalization.CultureInfo.InvariantCulture);rotate.SelectedItem=p.Rotate;enabled.IsChecked=p.Enabled;style.SelectedItem=p.OutputStyle;calibration=p.Calibration;}};
  var tools=new WrapPanel();panel.Children.Add(tools);
  tools.Children.Add(Btn("Add screen",()=>{records.Add(new(Guid.NewGuid(),"Screen "+(records.Count+1),false));redraw(records.Count-1);}));tools.Children.Add(Btn("Add software key/fill pair",()=>{int n=records.Count+1;records.Add(new(Guid.NewGuid(),"Key "+n,false,OutputStyle:OutputStyles.AlphaKey));records.Add(new(Guid.NewGuid(),"Fill "+n,false,OutputStyle:OutputStyles.PremultipliedFill));redraw(records.Count-2);}));
  tools.Children.Add(Btn("Apply settings",()=>{int i=list.SelectedIndex;if(i<0||devices.SelectedIndex<0)return;var p=records[i];records[i]=p with{Name=name.Text,Stage=type.SelectedIndex==1,Device=devices.SelectedIndex==0?"":(string)devices.SelectedItem,Look=look.SelectedIndex>0?(string)look.SelectedItem:null,StageLayout=stage.SelectedIndex>0?(string)stage.SelectedItem:null,SafeMargin=double.Parse(margin.Text,System.Globalization.CultureInfo.InvariantCulture),Rotate=(int)rotate.SelectedItem,Enabled=enabled.IsChecked==true,OutputStyle=type.SelectedIndex==1?"Program":(string)style.SelectedItem,Calibration=type.SelectedIndex==0&&!OutputStyles.SupportsCalibration((string)style.SelectedItem)?null:calibration is OutputCalibration c&&(type.SelectedIndex==1||style.SelectedItem is not "Program")?c with{RedGain=1,GreenGain=1,BlueGain=1,Gamma=1}:calibration};redraw(i);}));
  tools.Children.Add(Btn("Remove profile",()=>{if(list.SelectedIndex>=0){records.RemoveAt(list.SelectedIndex);redraw();}}));
  panel.Children.Add(Btn("Save routing profiles (no output change)",()=>{var assigned=records.Where(r=>r.Enabled&&r.Device!="").Select(r=>r.Device).ToArray();if(assigned.Distinct().Count()!=assigned.Length)throw new InvalidOperationException("Two enabled screens use the same physical destination");Rebase(doc with{Displays=records.ToArray(),Looks=doc.Looks.Select(l=>l with{Routes=(l.Routes??[]).Where(r=>records.Any(d=>!d.Stage&&d.Id==r.DisplayId)).ToArray()}).ToArray()});w.Close();}));
  panel.Children.Add(Label("Saving a route does not automatically enable an output. Open a saved profile explicitly."));redraw();w.ShowDialog();
 }
 // An open output owns a frozen profile. Keep it selectable even if someone edits
 // or disables the corresponding draft while a service is in progress.
 DisplayProfile[] previewScreens=[];
 DisplayProfile[]? savedPreviewScreens;
 int openPreviewCount=-1;
 readonly Dictionary<Guid,Window> monitoredWindows=new();
 readonly Dictionary<Surface,DisplayProfile?> monitoredProfiles=new();
 Guid? previewScreen;
 bool fillingPreview;
 DisplayProfile? PreviewProfile=>previewScreens.FirstOrDefault(p=>p.Id==previewScreen);
 Border? routeBadge;
 readonly TextBlock routeStatus=Small("",11);
 readonly Dictionary<Guid,string> monitorNames=new();
 string MonitorName(DisplayProfile profile)=>monitorNames.GetValueOrDefault(profile.Id,profile.Name);
 void PrepareMonitorNames(){
  monitorNames.Clear();
  var comparer=StringComparer.OrdinalIgnoreCase;
  var reserved=new HashSet<string>(comparer){"Audience","Stage",T("Audience"),T("Stage"),T("Audience program"),T("Stage confidence")};
  var used=new HashSet<string>(reserved,comparer);
  const string displayPrefix=@"\\.\DISPLAY";
  var names=previewScreens.GroupBy(p=>(p.Name??"").Trim(),comparer).ToArray();
  foreach(var group in names)used.Add(group.Key);
  foreach(var group in names){
   if(group.Count()==1&&group.Key.Length>0&&!reserved.Contains(group.Key))continue;
   foreach(var profile in group){
    var role=T(profile.Stage?"Stage":"Audience");
    var name=group.Key.Length==0||comparer.Equals(group.Key,role)?role:group.Key+", "+role;
    var destination=string.IsNullOrWhiteSpace(profile.Device)?T("Window"):profile.Device.StartsWith(displayPrefix,StringComparison.OrdinalIgnoreCase)?T("Display")+" "+profile.Device[displayPrefix.Length..]:profile.Device;
    var original=name+" ("+destination+")";var label=original;
    for(int i=2;!used.Add(label);i++)label=original+" "+i;
    monitorNames[profile.Id]=label;
   }
  }
 }
 // Monitor windows own keyboard focus while operators page through routes.
 // Only forward safety commands. Arrow and typing keys stay with the control.
 internal void MonitorSafetyKey(object? sender,KeyEventArgs e){
  if(IsShortcutCapture(e.OriginalSource))return;
  var key=e.Key==Key.System?e.SystemKey:e.Key;
  if(key is not (Key.F8 or Key.F9 or Key.F10))return;
  e.Handled=DispatchOperatorKey(key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);
  if(e.Handled)rundownBoard?.Refresh();
 }
 static void AnnounceMonitor(TextBlock label,string name,MonitorState state,bool showName=false){
  var full=name+"    "+state.Caption;
  label.Text=showName?full:state.Caption;label.Foreground=state.Ink;
  if(AutomationProperties.GetName(label)==full)return;
  AutomationProperties.SetLiveSetting(label,AutomationLiveSetting.Polite);
  AutomationProperties.SetName(label,full);
  AutomationProperties.SetItemStatus(label,state.Caption);
#if !MAC
  if(label.IsLoaded&&System.Windows.Automation.Peers.AutomationPeer.ListenerExists(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged))
   System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(label)?.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
#endif
 }
 readonly record struct MonitorState(string Caption,Brush Ink);
 MonitorState MonitorPicture(Surface face,Snapshot program,DisplayProfile? profile){
  Window? window=profile==null?null:monitoredWindows.GetValueOrDefault(profile.Id);
  bool off=window!=null&&outputs[window].Off;
  if(!monitoredProfiles.TryGetValue(face,out var previous)||previous!=profile||off!=face.Off){
   // Switching monitored routes is a cut. An outgoing slide, old mask or
   // transition from the previous selection cannot spill into this picture.
   face.StopRenderingTimers();
   monitoredProfiles[face]=profile;face.Off=off;
   face.Bus=media;face.LiveFrame=CurrentInput;face.SafeMargin=profile?.SafeMargin??0;
   face.OutputRotation=profile?.Rotate??0;face.OutputStyle=profile?.OutputStyle??"Program";face.Calibration=profile?.Calibration;
  }
  if(off){face.InvalidateVisual();return new(T("Picture off"),Warn);}
  Plane? mask=null;var shown=program;
  if(window!=null){mask=masks.GetValueOrDefault(window);shown=ForRoute(window,program);}
  else if(profile!=null){
   if(!profile.Stage&&profile.Look is string look)mask=doc.Looks.FirstOrDefault(l=>l.Name==look)?.For(profile.Id)??Plane.None;
   var scene=profile.StageLayout is string name?(doc.StageTemplates??[]).FirstOrDefault(t=>t.Name==name)?.Layout:null;
   shown=OutputProjection.Apply(program,profile.Freeze(doc),scene,mask);
  }
  face.Draw(shown,mask);
  var caption=T(profile==null?"Preview only":window==null?"Closed (preview)":destinations.ContainsKey(window)?"Display open":"Window open");
  return !face.IsStage&&shown.AudienceBlack?new(caption+"    "+T("Blackout"),Warn):new(caption,window!=null?Good:TextMuted);
 }
 void ReleaseMonitor(Surface? face){if(face==null)return;monitoredProfiles.Remove(face);face.StopRenderingTimers();}
 void DrawPreviews(Snapshot s){
  RefreshPreviewChoices();
  var chosen=PreviewProfile;
  var publicState=MonitorPicture(audiencePreview,s,chosen is {Stage:false}?chosen:null);
  var privateState=MonitorPicture(stagePreview,s,chosen is {Stage:true}?chosen:null);
  if(routeBadge==null&&audiencePreview.Parent is Grid host){
   routeBadge=new Border{Child=routeStatus,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
    Margin=new Thickness(6),Padding=new Thickness(6,3,6,3),Background=Rail,IsHitTestVisible=false,CornerRadius=new CornerRadius(3)};
   host.Children.Add(routeBadge);
  }
  if(routeBadge!=null){
   routeBadge.Visibility=chosen==null?Visibility.Collapsed:Visibility.Visible;
   if(chosen!=null)AnnounceMonitor(routeStatus,MonitorName(chosen),chosen.Stage?privateState:publicState);
  }
 }
 // The per-window picture button should not dispatch any cue, audio or device requests.
 void RefreshOutputMonitors(){var s=engine.State;DrawPreviews(s);DrawMultiview(s);DrawDashboard(s);}
 void RefreshPreviewChoices(){
  if(previewSelect==null||ReferenceEquals(savedPreviewScreens,doc.Displays)&&openPreviewCount==profileWindows.Count)return;
  savedPreviewScreens=doc.Displays;openPreviewCount=profileWindows.Count;monitoredWindows.Clear();
  foreach(var (window,profile) in profileWindows)monitoredWindows.TryAdd(profile.Id,window);
  var screens=new List<DisplayProfile>();var found=new HashSet<Guid>();
  foreach(var p in doc.Displays??[]){
   if(monitoredWindows.TryGetValue(p.Id,out var open))screens.Add(profileWindows[open]);
   else if(p.Enabled)screens.Add(p);
   found.Add(p.Id);
  }
  foreach(var (id,window) in monitoredWindows)if(!found.Contains(id))screens.Add(profileWindows[window]);
  if(screens.SequenceEqual(previewScreens))return;
  int at=previewSelect.SelectedIndex;bool wasStage=PreviewProfile?.Stage??at==1;
  previewScreens=screens.ToArray();PrepareMonitorNames();
  int kept=previewScreen is Guid id0?Array.FindIndex(previewScreens,d=>d.Id==id0&&d.Stage==wasStage):-1;
  // A removed audience route must never turn into a stage selection just because
  // the draft now reuses the ID for a private destination.
  fillingPreview=true;
  try{
   previewSelect.ItemsSource=new[]{T("Audience"),T("Stage")}.Concat(previewScreens.Select(MonitorName)).ToArray();
   previewSelect.SelectedIndex=kept>=0?kept+2:wasStage?1:0;
   previewScreen=kept>=0?previewScreens[kept].Id:null;
   audiencePreview.Visibility=wasStage?Visibility.Collapsed:Visibility.Visible;
   stagePreview.Visibility=wasStage?Visibility.Visible:Visibility.Collapsed;
   SetMultiChoices();
  }finally{fillingPreview=false;}
 }
 sealed record ScreenPicker(ComboBox Box,TextBlock Caption,bool Stage){
  public DisplayProfile[] Choices=[];
  public DisplayProfile? Selected=>Box.SelectedIndex>0&&Box.SelectedIndex<=Choices.Length?Choices[Box.SelectedIndex-1]:null;
 }
 ScreenPicker? audiencePicker,stagePicker;
 Occurrence? monitoredNext;
 void SetMultiChoices(){
  void fill(ScreenPicker? picker){
   if(picker==null)return;
   var id=picker.Selected?.Id;
   picker.Choices=previewScreens.Where(p=>p.Stage==picker.Stage).ToArray();
   picker.Box.ItemsSource=new[]{T(picker.Stage?"Stage":"Audience")}.Concat(picker.Choices.Select(MonitorName)).ToArray();
   picker.Box.SelectedIndex=Array.FindIndex(picker.Choices,d=>d.Id==id)+1;
  }
  fill(audiencePicker);fill(stagePicker);
 }
 void ShowMultiview(){
  if(multiview!=null){multiview.Activate();return;}
  var g=new Grid{Background=Base};
  for(int i=0;i<2;i++){g.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});}
  multiAudience=new Surface();multiStage=new Surface(true);multiNext=new Surface();
  TextBlock put(Surface face,string title,int row,int col){
   var p=new DockPanel{Margin=new Thickness(5),Background=System.Windows.Media.Brushes.Black};Grid.SetRow(p,row);Grid.SetColumn(p,col);g.Children.Add(p);
   var label=Small(title,12,TextMain);label.Margin=new Thickness(8,5,8,5);DockPanel.SetDock(label,Dock.Top);p.Children.Add(label);p.Children.Add(face);return label;
  }
  var audienceLabel=put(multiAudience,"Audience",0,0);var stageLabel=put(multiStage,"Stage",0,1);put(multiNext,"Next cue",1,0);
  var side=new StackPanel{Margin=new Thickness(18)};var scroll=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);g.Children.Add(scroll);
  side.Children.Add(Label("Output previews",16));
  ScreenPicker pick(string title,TextBlock caption,bool stage){
   side.Children.Add(Label(title));var box=new ComboBox();System.Windows.Automation.AutomationProperties.SetName(box,T(title));side.Children.Add(box);
   box.SelectionChanged+=(_,_)=>{if(!fillingPreview)DrawMultiview(engine.State);};return new(box,caption,stage);
  }
  audiencePicker=pick("Audience screen",audienceLabel,false);stagePicker=pick("Stage screen",stageLabel,true);
  side.Children.Add(Label("Open outputs keep their settings until closed."));side.Children.Add(Label("Check the signal at each display."));
  fillingPreview=true;try{SetMultiChoices();}finally{fillingPreview=false;}
  multiview=new Window{Title="PaxCue · "+T("Multiview"),Owner=this,Width=1100,Height=680,Content=g,Background=Base,Foreground=TextMain,ShowActivated=false,Resources=Resources};
  WindowFrame.Dress(multiview);multiview.PreviewKeyDown+=MonitorSafetyKey;
  if(verify){multiview.Opacity=0;multiview.ShowInTaskbar=false;}
  multiview.Closed+=(_,_)=>{
   ReleaseMonitor(multiAudience);ReleaseMonitor(multiStage);multiNext?.StopRenderingTimers();
   multiview=null;multiAudience=multiStage=multiNext=null;audiencePicker=stagePicker=null;monitoredNext=null;
  };
  multiview.Show();DrawMultiview(engine.State);
 }
 void DrawMultiview(Snapshot s){
  if(multiAudience==null||multiStage==null||multiNext==null||audiencePicker==null||stagePicker==null)return;
  void draw(Surface face,ScreenPicker picker){
   var choice=picker.Selected;var status=MonitorPicture(face,s,choice);
   AnnounceMonitor(picker.Caption,choice==null?T(picker.Stage?"Stage":"Audience"):MonitorName(choice),status,true);
   AutomationProperties.SetItemStatus(picker.Box,status.Caption);
  }
  draw(multiAudience,audiencePicker);draw(multiStage,stagePicker);
  if(!ReferenceEquals(monitoredNext,s.Next)){
   monitoredNext=s.Next;
   if(s.Next is Occurrence after)multiNext.Preview(after.Cue,after);
   else{multiNext.Behind=null;multiNext.Preview(new Scene("No next cue",[],"#000000"));}
  }
 }
 const string OutputPhrases="""
Window|Ventana|Fenêtre|Fenster|Janela
Display|Pantalla|Écran|Bildschirm|Tela
Output dashboard|Panel de salidas|Tableau des sorties|Ausgabeübersicht|Painel de saídas
Audience program|Programa del público|Programme public|Publikumsbild|Programa do público
Stage confidence|Monitor de escenario|Retour de scène|Bühnenmonitor|Retorno de palco
Audience screen|Pantalla del público|Écran du public|Publikumsanzeige|Tela do público
Stage screen|Pantalla del escenario|Écran de scène|Bühnenanzeige|Tela do palco
Next cue|Siguiente señal|Prochain repère|Nächster Einsatz|Próxima deixa
Output previews|Vistas previas de las salidas|Aperçu des sorties|Ausgabevorschau|Prévia das saídas
Check the signal at each display.|Comprueba la señal en cada pantalla.|Vérifiez le signal sur chaque écran.|Signal an jedem Bildschirm prüfen.|Confira o sinal em cada tela.
Open outputs keep their settings until closed.|Las salidas abiertas conservan sus ajustes hasta que se cierren.|Chaque sortie ouverte conserve ses réglages jusqu’à sa fermeture.|Geöffnete Ausgaben behalten ihre Einstellungen bis zum Schließen.|As saídas abertas mantêm seus ajustes até serem fechadas.
Previous screens|Pantallas anteriores|Écrans précédents|Vorherige Bildschirme|Telas anteriores
Next screens|Pantallas siguientes|Écrans suivants|Nächste Bildschirme|Próximas telas
Preview only|Solo vista previa|Aperçu seul|Nur Vorschau|Só prévia
Closed (preview)|Cerrada (vista previa)|Fermée (aperçu)|Geschlossen (Vorschau)|Fechada (prévia)
Window open|Ventana abierta|Fenêtre ouverte|Fenster geöffnet|Janela aberta
Display open|Pantalla abierta|Écran ouvert|Anzeige geöffnet|Tela aberta
Picture off|Imagen apagada|Image coupée|Bild aus|Imagem desligada
Blackout|Pantalla negra|Écran noir|Schwarzbild|Tela preta
Lyric banner|Banda de letras|Bandeau des paroles|Liedtextleiste|Faixa de letras
Green-key lyrics|Letras en croma verde|Paroles sur fond vert|Liedtext auf Grün|Letras em fundo verde
Alpha key (grayscale)|Alfa en escala de grises|Alpha en niveaux de gris|Alpha in Graustufen|Alfa em tons de cinza
Fill (premultiplied)|Relleno premultiplicado|Remplissage prémultiplié|Füllbild vormultipliziert|Preenchimento pré-multiplicado
Fill (straight)|Relleno directo|Remplissage direct|Füllbild direkt|Preenchimento direto
""";
}
