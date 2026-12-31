using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly LiveInputBus liveInput=new(AppPlaces.Helper("LiveCamera"));
 readonly DispatcherTimer inputPulse=new(){Interval=TimeSpan.FromMilliseconds(50)};
 bool liveWasTaken;
 enum VideoSource{Camera,Network,Ndi}
 VideoSource videoSource;
 long videoGeneration;
 bool networkSelected{
  get=>videoSource!=VideoSource.Camera;
  set=>videoSource=value?VideoSource.Network:VideoSource.Camera;
 }
 BitmapSource? PreviewFrame()=>networkSelected?networkVideo.Latest:liveInput.Latest;
 // Every rendered surface, including captures, must wait for an explicit take.
 BitmapSource? CurrentInput()=>liveWasTaken?PreviewFrame():null;
 bool InputOnAir=>liveWasTaken||HasLiveInput(engine.State);
 // Network URLs and NDI share a decoder. Dialogs may only close the exact
 // preview they started, never a later preview or a feed taken live.
 sealed class VideoPreviewSession(MainWindow host,VideoSource source){
  long generation=host.videoGeneration;
  bool owned;
  bool Current=>generation==host.videoGeneration&&source==host.videoSource;
  public bool Live=>Current&&host.InputOnAir;
  public bool CanPreview=>!host.InputOnAir&&(Current||!host.InputRunning());
  public bool CanClear=>Current&&(host.InputOnAir||host.InputRunning());
  public bool CanTake=>Current&&!host.InputOnAir&&host.InputRunning()&&host.PreviewFrame()!=null;
  public BitmapSource? Frame=>Current?host.PreviewFrame():null;
  public string Notice{
   get{
    if(!host.InputOnAir)return CanPreview?"":T("Stop the other video preview before starting this one.");
    var name=host.videoSource switch{VideoSource.Camera=>T("Camera"),VideoSource.Network=>T("Network video input"),_=>"NDI"};
    return name+"    "+T("Live")+"   "+T(Current?"Clear this input before starting another preview.":"Use Input on the main screen to clear live video before previewing another source.");
   }
  }
  public void Preview(Action start){
   if(!CanPreview)throw new InvalidOperationException(Notice);
   host.StopInputSources();
   start();
   host.videoSource=source;generation=host.videoGeneration;owned=true;
  }
  public void Take(){
   if(!CanTake)throw new InvalidOperationException(T("Wait for a valid preview frame before taking the input."));
   host.TakeLiveInput();
  }
  public void Clear(){if(CanClear)host.StopLiveInput();}
  public void Close(){if(owned&&Current&&!host.InputOnAir)host.StopInputSources();}
 }
 void InitLiveInput(){
  audiencePreview.LiveFrame=CurrentInput;
  inputPulse.Tick+=(_,_)=>{
   if(!liveWasTaken)return;
   if(!InputRunning()){StopLiveInput();return;}
   FollowLiveInput();
  };inputPulse.Start();
 }
 BitmapSource? followedInput;int followedPicture;
 // The bitmap on the screens is changed in place, so they follow it by themselves. They are drawn again only when another bitmap takes its place,
 // or where a copy of the finished picture was made, and never for a picture that they have already shown.
 void FollowLiveInput(){
  var now=CurrentInput();int picture=LiveSource?.Pictures.Shown??0;
  if(ReferenceEquals(now,followedInput)&&picture==followedPicture)return;
  bool other=!ReferenceEquals(now,followedInput);followedInput=now;followedPicture=picture;
  void follow(Surface? face){if(face is {Off:false}&&(other||face.LiveComposed))face.InvalidateVisual();}
  follow(audiencePreview);follow(multiAudience);
  foreach(var face in outputs.Values)follow(face);
  foreach(var tile in dashboardTiles)follow(tile.Surface);
 }
 LiveRun? LiveSource=>networkSelected?networkVideo.Run:liveInput.Run;
 // Asked for before a preview starts. Both windows share it until PaxCue is closed.
 VideoWish videoWish=VideoWish.Standard;
 ComboBox VideoWishChoice(){
  var choice=new ComboBox{ItemsSource=VideoWish.All,ItemTemplate=NamedTemplate("Label"),SelectedItem=videoWish};
  choice.SelectionChanged+=(_,_)=>{if(choice.SelectedItem is VideoWish wish)videoWish=wish;};
  return choice;
 }
 bool HasLiveInput(Snapshot s)=>s.Layers.GetValueOrDefault(Plane.Input)?.Elements.Any(e=>e.Type==ShapeType.LiveInput)==true;
 void SyncLiveInput(Snapshot s){if(liveWasTaken&&!HasLiveInput(s)){liveWasTaken=false;StopInputSources();}}
 void TakeLiveInput(){
  if(PreviewFrame()==null||!InputRunning())throw new InvalidOperationException("Wait for a valid preview frame before taking the input.");
  liveWasTaken=true;engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Input,new Scene("Live video input",[new(Guid.NewGuid(),ShapeType.LiveInput,"",0,0,1920,1080,ScaleMode:"Fit")])));
 }
 void StopLiveInput(){liveWasTaken=false;StopInputSources();if(HasLiveInput(engine.State))engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Input));}
 const string InputSafetyPhrases="""
Input off|Entrada desactivada|Entrée désactivée|Eingang aus|Entrada desligada
Opening the camera|Abriendo la cámara|Ouverture de la caméra|Kamera wird geöffnet|Abrindo a câmera
Camera active|Cámara activa|Caméra active|Kamera aktiv|Câmera ativa
Starting the test pattern|Iniciando la imagen de prueba|Démarrage de la mire|Testbild wird gestartet|Iniciando a imagem de teste
Input stopped|Entrada detenida|Entrée arrêtée|Eingang gestoppt|Entrada interrompida
The input stopped.|La entrada se detuvo.|L’entrée s’est arrêtée.|Der Eingang wurde gestoppt.|A entrada parou.
Network video off|Vídeo en red desactivado|Vidéo réseau désactivée|Netzwerkvideo aus|Vídeo em rede desligado
Waiting for incoming network video|Esperando vídeo entrante|En attente d’une vidéo entrante|Wartet auf eingehendes Video|Aguardando vídeo de entrada
Connecting to the video source|Conectando con la fuente de vídeo|Connexion à la source vidéo|Verbindung zur Videoquelle|Conectando à fonte de vídeo
Network video active|Vídeo en red activo|Vidéo réseau active|Netzwerkvideo aktiv|Vídeo em rede ativo
Network video disconnected.|Vídeo en red desconectado.|Vidéo réseau déconnectée.|Netzwerkvideo getrennt.|Vídeo em rede desconectado.
No network video arrived. Check the address and the source.|No llegó ningún vídeo. Comprueba la dirección y la fuente.|Aucune vidéo reçue. Vérifiez l’adresse et la source.|Kein Video empfangen. Adresse und Quelle prüfen.|Nenhum vídeo recebido. Verifique o endereço e a fonte.
The NDI source stopped.|La fuente NDI se detuvo.|La source NDI s’est arrêtée.|Die NDI-Quelle wurde gestoppt.|A fonte NDI parou.
Standard|Estándar|Standard|Standard|Padrão
This source delivers a smaller picture. It is not enlarged.|Esta fuente entrega una imagen más pequeña. No se amplía.|Cette source fournit une image plus petite. Elle n’est pas agrandie.|Diese Quelle liefert ein kleineres Bild. Es wird nicht vergrößert.|Esta fonte fornece uma imagem menor. Ela não é ampliada.
Camera preview is video only.|La vista previa de la cámara no incluye audio.|L’aperçu de la caméra est sans son.|Kameravorschau ohne Ton.|A prévia da câmera não inclui áudio.
Video only. Credentials stay in this session.|Solo vídeo. Las credenciales duran solo esta sesión.|Vidéo seule. Les identifiants restent limités à cette session.|Nur Video. Zugangsdaten gelten nur für diese Sitzung.|Somente vídeo. As credenciais valem apenas nesta sessão.
Network video input|Entrada de vídeo en red|Entrée vidéo réseau|Netzwerkvideoeingang|Entrada de vídeo em rede
Receive an NDI source|Recibir una fuente NDI|Recevoir une source NDI|NDI-Quelle empfangen|Receber uma fonte NDI
Stop the other video preview before starting this one.|Detén la otra vista previa de vídeo antes de iniciar esta.|Arrêtez l’autre aperçu vidéo avant de démarrer celui-ci.|Zuerst die andere Videovorschau stoppen.|Pare a outra prévia de vídeo antes de iniciar esta.
Clear this input before starting another preview.|Quita esta entrada antes de iniciar otra vista previa.|Effacez cette entrée avant de lancer un autre aperçu.|Diesen Eingang vor einer neuen Vorschau ausblenden.|Limpe esta entrada antes de iniciar outra prévia.
Use Input on the main screen to clear live video before previewing another source.|En la pantalla principal, pulsa Entrada para quitar el vídeo en vivo antes de probar otra fuente.|Sur l’écran principal, utilisez Entrée pour couper la vidéo en direct avant de tester une autre source.|Vor einer anderen Vorschau das Livebild mit „Eingang“ auf dem Hauptbildschirm ausblenden.|Na tela principal, use Entrada para limpar o vídeo ao vivo antes de testar outra fonte.
Wait for a valid preview frame before taking the input.|Espera a ver una imagen antes de poner la entrada en vivo.|Attendez une image de l’aperçu avant de diffuser l’entrée.|Vor dem Einblenden auf ein gültiges Vorschaubild warten.|Aguarde uma imagem na prévia antes de exibir a entrada.
Stop the enabled input before starting another preview or meter test.|Detén la entrada activa antes de iniciar otra vista previa o prueba de nivel.|Arrêtez l’entrée activée avant un nouvel aperçu ou test de niveau.|Aktiven Eingang vor einer neuen Vorschau oder einem Pegeltest stoppen.|Pare a entrada ativa antes de iniciar outra prévia ou teste de nível.
Stop the other audio preview before starting this one.|Detén la otra vista previa de audio antes de iniciar esta.|Arrêtez l’autre aperçu audio avant de démarrer celui-ci.|Zuerst die andere Audiovorschau stoppen.|Pare a outra prévia de áudio antes de iniciar esta.
Stopping this input will interrupt capture. End the recording or stream before changing inputs.|Detener esta entrada interrumpirá la captura. Finaliza la grabación o la transmisión antes de cambiar de entrada.|L’arrêt de cette entrée interrompt la capture. Terminez l’enregistrement ou la diffusion avant de changer d’entrée.|Ein Stopp unterbricht die Aufnahme. Vor einem Eingangswechsel Aufnahme oder Stream beenden.|Parar esta entrada interrompe a captura. Encerre a gravação ou transmissão antes de mudar de entrada.
Stopping this input will interrupt capture. Stop it now?|Detener esta entrada interrumpirá la captura. ¿Detenerla ahora?|L’arrêt de cette entrée interrompt la capture. Arrêter maintenant ?|Ein Stopp unterbricht die Aufnahme. Eingang jetzt stoppen?|Parar esta entrada interrompe a captura. Parar agora?
Preview a ready input first.|Primero comprueba la vista previa de la entrada.|Lancez d’abord l’aperçu d’une entrée prête.|Zuerst die Vorschau eines bereiten Eingangs starten.|Primeiro, verifique a prévia de uma entrada pronta.
""";
 void LiveInputPanel(){
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Local video input",panel,654,622);
  var devices=ProductionField(new ComboBox{ItemTemplate=NamedTemplate("Name")},"Camera");
  var status=ProductionStatus(liveInput.Status);var feedback=ProductionStatus("",Warn);
  var find=ProductionField(new Button{Content=T("Find cameras")},"Find cameras");
  find.Click+=async(_,_)=>{
   find.IsEnabled=false;feedback.Text="";feedback.Foreground=Warn;
   try{
    devices.ItemsSource=await liveInput.EnumerateAsync();devices.SelectedIndex=devices.Items.Count>0?0:-1;
    if(devices.Items.Count==0)feedback.Text=T("No cameras found.");
   }catch(Exception e){feedback.Text=e.Message;}finally{find.IsEnabled=true;}
  };
  var size=VideoWishChoice();
  panel.Children.Add(ProductionPair("Camera",ProductionLine(devices,find),"Picture size",size,200));
  var guidance=ProductionStatus();panel.Children.Add(guidance);
  var image=ProductionField(new Image{Height=244,Stretch=Stretch.Uniform},"Preview");
  panel.Children.Add(new Border{Background=Brushes.Black,Child=image});panel.Children.Add(status);
  var session=new VideoPreviewSession(this,VideoSource.Camera);
  var preview=ProductionButton("Start selected preview",feedback,()=>{
   if(devices.SelectedItem is not CameraDevice d){feedback.Text=T("Select a camera.");return;}
   session.Preview(()=>liveInput.Start(d,false,videoWish));
  });
  var synthetic=ProductionButton("Synthetic test pattern",feedback,()=>session.Preview(()=>liveInput.Start(null,true,videoWish)));
  var take=Primary(ProductionButton("Take input live",feedback,session.Take));
  var clear=ProductionButton("Clear / stop camera",feedback,session.Clear);
  panel.Children.Add(ProductionActions(preview,synthetic,take,clear,Mini("Close",w.Close)));
  panel.Children.Add(feedback);
  panel.Children.Add(Note("Closing stops a preview. Live video continues until you clear the input."));
  void draw(){
   var frame=session.Frame;if(!ReferenceEquals(image.Source,frame))image.Source=frame;
   bool on=session.Live;
   string text=(on?T("Live")+"    ":"")+liveInput.Status;
   if(status.Text!=text)status.Text=text;
   status.Foreground=on?Good:TextMain;
   synthetic.IsEnabled=size.IsEnabled=session.CanPreview;
   preview.IsEnabled=synthetic.IsEnabled&&devices.SelectedItem is CameraDevice;
   take.IsEnabled=session.CanTake;clear.IsEnabled=session.CanClear;
   guidance.Text=synthetic.IsEnabled?T(liveInput.Run?.Smaller==true?"This source delivers a smaller picture. It is not enlarged.":"Camera preview is video only."):session.Notice;
   guidance.Foreground=synthetic.IsEnabled?TextMuted:Warn;
  }
  devices.SelectionChanged+=(_,_)=>draw();
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};poll.Tick+=(_,_)=>draw();draw();poll.Start();
  w.Closed+=(_,_)=>{poll.Stop();session.Close();};
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
}
