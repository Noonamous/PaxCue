using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 readonly TextBlock automaticStatus=Ui.Words("",12,Ui.Live,true);
 Button? automationStop;
 void BuildAutomationStop(DockPanel footer){
  var stop=IconButton("\uE71A","Stop all automation (F10)",StopAutomation,12);
  AutomationProperties.SetName(stop,T("Stop all automation (F10)"));
  AutomationProperties.SetAcceleratorKey(stop,"F10");
  automationStop=stop;stop.Content=automaticStatus;stop.Width=double.NaN;stop.MinHeight=21;stop.Padding=new Thickness(5,0,5,0);
  stop.Visibility=Visibility.Collapsed;stop.Margin=new Thickness(0,0,12,0);
  DockPanel.SetDock(stop,Dock.Left);footer.Children.Add(stop);
 }
 void SyncAutomationStatus(){
  if(automationStop!=null){
   var active=TimedAutomationActive;
   automationStop.Visibility=active?Visibility.Visible:Visibility.Collapsed;
   if(active){
    string title=mtcChase?T("Timecode"):runner?.Phase==RunPhase.Running?T("Timeline running"):
     autoFollow.Armed?T("Auto-advance armed"):calendarArmed?T("Calendar armed"):
     runner?.Phase==RunPhase.Interrupted?T("Timeline interrupted"):T("Timeline paused");
    automaticStatus.Text=title+"    "+T("Stop")+"  F10";
    automaticStatus.Foreground=runner?.Phase==RunPhase.Interrupted?Bad:Warn;
    AutomationProperties.SetItemStatus(automationStop,title);
   }
  }
 }

 static string AutomationSeconds(double value)=>value.ToString("G",CultureInfo.CurrentCulture);
 static double ReadAutomationSeconds(TextBox field,double minimum,double maximum,string error){
  if((double.TryParse(field.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out var value)||
      double.TryParse(field.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out value))&&
      double.IsFinite(value)&&value>=minimum&&value<=maximum)return value;
  field.Focus();field.SelectAll();throw new InvalidDataException(T(error));
 }
 static string AutomationClock(double value){
  int total=(int)Math.Clamp(value,0,86400);
  return total>=3600?$"{total/3600}:{total/60%60:00}:{total%60:00}":$"{total/60}:{total%60:00}";
 }
 // Include the service position so repeated choruses remain distinguishable.
 static (Occurrence Cue,string Label)[] AutomationCues(Workspace opened,Playlist service)=>
  Rundown.Expand(opened,service).Select((c,i)=>(Cue:c,Label:$"{i+1}. "+string.Join(", ",new[]{c.Title,c.Section,c.Cue.Name}.Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct())))
   .Where(row=>!row.Cue.Cue.Disabled).ToArray();
 static FrameworkElement AutomationList(ListBox list,TextBlock empty){
  var host=new Grid();host.Children.Add(list);
  empty.Margin=new Thickness(14);empty.VerticalAlignment=VerticalAlignment.Center;empty.HorizontalAlignment=HorizontalAlignment.Center;
  empty.IsHitTestVisible=false;host.Children.Add(empty);return host;
 }
 bool TimedAutomationActive=>calendarArmed||mtcChase||autoFollow.Armed||runner?.Phase is RunPhase.Running or RunPhase.Paused or RunPhase.Interrupted;
 TextBlock AutomationNotice(){
  var note=Note("Saving stops automation. Live slides stay on screen.");
  note.Visibility=TimedAutomationActive?Visibility.Visible:Visibility.Collapsed;note.Foreground=Warn;return note;
 }
 void RequireSameAutomationDraft(Workspace opened){
  if(!ReferenceEquals(doc,opened))throw new InvalidOperationException(T("The service changed. Reopen this window before saving."));
 }
 bool checkingAutomation;
 void ShowAutomationDialog(Window window,string file,Action? inspect=null){
  if(!verify){window.ShowDialog();return;}
  window.ShowActivated=false;window.Opacity=0;
  try{
   window.Show();window.UpdateLayout();
#if !MAC
   if(automationFixture!=null){SaveWindow(file+"-active.png",window);automationFixture(file,window);return;}
#endif
   SaveWindow(file+".png",window);if(checkingAutomation)inspect?.Invoke();
  }
  finally{window.Close();}
 }
 void VerifyAutomationDialogs(){
  if(!verify||engine.Sequence.Count==0)throw new InvalidOperationException("A sample service is required.");
  var before=doc;var selected=playlist;var live=engine.State;var phase=runner?.Phase;var armed=calendarArmed;var follow=autoFollow.Armed;
  checkingAutomation=true;
  try{
   TimelineEditor();TimelineTransport();CalendarEditor();EditCueTiming(engine.Sequence[0]);
   Must(ReferenceEquals(doc,before)&&playlist==selected&&ReferenceEquals(engine.State,live),"automation previews preserve the draft and live output");
   Must(runner?.Phase==phase&&calendarArmed==armed&&autoFollow.Armed==follow,"opening and cancelling an automation dialog never arms or stops playback");
  }finally{checkingAutomation=false;}
 }
 const string AutomationDesignPhrases="""
Timeline builder|Editor de secuencia|Éditeur de chronologie|Zeitleiste bearbeiten|Editor de linha do tempo
Timeline transport|Control de secuencia|Lecture de la chronologie|Wiedergabesteuerung|Controle da linha do tempo
New timeline|Nueva secuencia|Nouvelle chronologie|Neue Zeitleiste|Nova linha do tempo
Repeat timeline|Repetir secuencia|Répéter la chronologie|Zeitleiste wiederholen|Repetir linha do tempo
No timeline loaded|Sin secuencia cargada|Aucune chronologie chargée|Keine Zeitleiste geladen|Nenhuma linha do tempo carregada
Markers|Marcadores|Repères|Marken|Marcadores
Marker time in seconds|Tiempo de marcador en segundos|Position du repère en secondes|Markenzeit in Sekunden|Tempo do marcador em segundos
Position in seconds|Posición en segundos|Position en secondes|Position in Sekunden|Posição em segundos
Seek without playing|Ir sin reproducir|Aller sans lire|Ohne Wiedergabe springen|Ir sem reproduzir
Pauses playback and skips earlier markers.|Pausa y omite marcadores anteriores.|Suspend la lecture et ignore les repères précédents.|Hält an und überspringt frühere Marken.|Pausa e ignora os marcadores anteriores.
Allow live playback|Permitir emisión en directo|Autoriser la diffusion en direct|Live-Wiedergabe erlauben|Permitir reprodução ao vivo
Save and run|Guardar e iniciar|Enregistrer et lancer|Speichern und starten|Salvar e iniciar
Discard edits|Descartar cambios|Annuler les modifications|Änderungen verwerfen|Descartar edições
Update time|Actualizar tiempo|Modifier le temps|Zeit ändern|Alterar tempo
Add macro|Añadir macro|Ajouter une macro|Makro hinzufügen|Adicionar macro
Create timeline…|Crear secuencia…|Créer une chronologie…|Zeitleiste erstellen…|Criar linha do tempo…
Following timecode|Siguiendo código de tiempo|Synchronisé au timecode|Folgt dem Timecode|Seguindo o código de tempo
Missing service|Servicio no encontrado|Culte introuvable|Gottesdienst fehlt|Culto não encontrado
Calendar is armed|Calendario activado|Calendrier armé|Kalender scharf|Calendário armado
Disarm|Desactivar|Désarmer|Deaktivieren|Desarmar
Arm calendar|Activar calendario|Armer le calendrier|Kalender aktivieren|Armar calendário
Local calendar|Calendario local|Calendrier local|Lokaler Kalender|Calendário local
Scheduled slides|Diapositivas programadas|Diapositives planifiées|Geplante Folien|Slides agendados
Schedule slide|Programar diapositiva|Planifier la diapositive|Folie planen|Agendar slide
Save schedule|Guardar programación|Enregistrer le planning|Zeitplan speichern|Salvar agenda
Local time (YYYY-MM-DD HH:MM:SS)|Hora local (AAAA-MM-DD HH:MM:SS)|Heure locale (AAAA-MM-JJ HH:MM:SS)|Ortszeit (JJJJ-MM-TT HH:MM:SS)|Hora local (AAAA-MM-DD HH:MM:SS)
Cue timing|Tiempo de diapositiva|Durée de la diapositive|Folienzeit|Tempo do slide
Advance automatically|Avanzar automáticamente|Avancer automatiquement|Automatisch weiter|Avançar automaticamente
Repeat this item|Repetir este elemento|Répéter cet élément|Eintrag wiederholen|Repetir este item
Then|Después|Ensuite|Danach|Em seguida
Seconds on screen|Segundos en pantalla|Secondes à l’écran|Anzeigedauer in Sekunden|Segundos na tela
Save timing|Guardar duración|Enregistrer la durée|Dauer speichern|Salvar duração
Arm auto-advance|Activar avance automático|Armer l’avance automatique|Auto-Wechsel aktivieren|Armar avanço automático
Running|En curso|En cours|Läuft|Em execução
Paused|En pausa|En pause|Pausiert|Em pausa
Completed|Completado|Terminé|Beendet|Concluído
Interrupted|Interrumpido|Interrompu|Unterbrochen|Interrompido
Add a slide or macro at the time it should run.|Añade una diapositiva o macro en el momento deseado.|Ajoutez une diapositive ou une macro à l’instant voulu.|Folie oder Makro zum gewünschten Zeitpunkt einfügen.|Adicione um slide ou macro no momento desejado.
Choose a macro with actions.|Elige una macro con acciones.|Choisissez une macro avec des actions.|Makro mit Aktionen wählen.|Escolha uma macro com ações.
A timeline holds up to 3000 markers.|Admite hasta 3000 marcadores.|Limite de 3000 repères.|Höchstens 3000 Marken je Zeitleiste.|Limite de 3000 marcadores.
Enter a duration above 0 and up to 86400 seconds.|Usa más de 0 y hasta 86400 segundos.|Durée supérieure à 0 et au plus 86400 secondes.|Dauer größer als 0 bis 86400 Sekunden eingeben.|Digite mais de 0 até 86400 segundos.
Enter a time within the timeline.|Indica un tiempo dentro de la secuencia.|Choisissez un temps dans la chronologie.|Zeit innerhalb der Zeitleiste eingeben.|Digite um tempo dentro da linha do tempo.
Name the timeline.|Ponle nombre a la secuencia.|Nommez la chronologie.|Zeitleiste benennen.|Dê um nome à linha do tempo.
This service has no enabled slides.|Este servicio no tiene diapositivas activas.|Ce culte n’a aucune diapositive active.|Keine aktiven Folien in diesem Gottesdienst.|Este culto não tem slides ativos.
Create a macro to add its actions here.|Crea una macro para añadir sus acciones.|Créez une macro pour ajouter ses actions ici.|Ein Makro erstellen, um dessen Aktionen einzufügen.|Crie uma macro para adicionar suas ações aqui.
Add a marker before running this timeline.|Añade un marcador antes de iniciar.|Ajoutez un repère avant la lecture.|Vor dem Start eine Marke setzen.|Adicione um marcador antes de iniciar.
A timeline slide is disabled. Remove its marker or enable the slide.|Hay una diapositiva desactivada. Actívala o quita su marcador.|Une diapositive est désactivée. Activez-la ou retirez son repère.|Eine Folie ist deaktiviert. Marke entfernen oder Folie aktivieren.|Um slide está desativado. Remova o marcador ou ative o slide.
Starts live playback and repeats the timeline.|Inicia la emisión y repite la secuencia.|Démarre la diffusion en boucle.|Startet die Live-Wiedergabe in Schleife.|Inicia a reprodução ao vivo e repete a linha do tempo.
Starts live playback and replaces active automation.|Inicia en directo y sustituye la automatización activa.|Lance le direct et remplace l’automatisation active.|Startet die Live-Wiedergabe und ersetzt aktive Automation.|Inicia ao vivo e substitui a automação ativa.
Build a timeline to run slides and macros at set times.|Crea una secuencia para programar diapositivas y macros.|Créez une chronologie pour programmer les diapositives et macros.|Zeitleiste für zeitgesteuerte Folien und Makros erstellen.|Crie uma linha do tempo para programar slides e macros.
Use the local date and time in YYYY-MM-DD HH:MM:SS format.|Usa la hora local con formato AAAA-MM-DD HH:MM:SS.|Utilisez l’heure locale au format AAAA-MM-JJ HH:MM:SS.|Ortszeit im Format JJJJ-MM-TT HH:MM:SS eingeben.|Use a hora local no formato AAAA-MM-DD HH:MM:SS.
Choose a time outside the daylight saving change.|Elige una hora fuera del cambio horario.|Évitez la période de changement d’heure.|Eine Zeit außerhalb der Zeitumstellung wählen.|Escolha um horário fora da mudança de horário de verão.
Choose a future time.|Elige una hora futura.|Choisissez une heure future.|Einen späteren Zeitpunkt wählen.|Escolha um horário futuro.
Add a slide to schedule it for this computer.|Añade una diapositiva para programarla en este equipo.|Planifiez une diapositive sur cet ordinateur.|Eine Folie zur Planung auf diesem Gerät hinzufügen.|Adicione um slide para agendar neste computador.
A new entry is now in the past. Remove it or choose a later time.|La hora de una entrada nueva ya pasó. Quítala o elige otra hora.|L’heure d’une entrée est passée. Supprimez-la ou reportez-la.|Zeitpunkt bereits vorbei. Eintrag entfernen oder später planen.|O horário de uma nova entrada passou. Remova ou adie a entrada.
This slide is already scheduled at that time.|La diapositiva ya está programada para esa hora.|Cette diapositive est déjà prévue à cette heure.|Die Folie ist bereits für diese Zeit geplant.|Este slide já está agendado para esse horário.
Saving leaves the calendar off. Arm it in Timers for this session. Missed entries are skipped.|Al guardar queda desactivado. Actívalo en Temporizadores para esta sesión. Las entradas pasadas se omiten.|Le calendrier reste désarmé. Armez-le dans Minuteries pour cette session. Les entrées passées sont ignorées.|Nach dem Speichern im Bereich Timer für diese Sitzung aktivieren. Verpasste Einträge werden übersprungen.|Ao salvar, o calendário fica desarmado. Arme em Temporizadores para esta sessão. Entradas passadas são ignoradas.
Schedule a future slide before arming the calendar.|Programa una diapositiva futura antes de activar el calendario.|Planifiez une diapositive avant d’armer le calendrier.|Vor der Aktivierung eine künftige Folie planen.|Agende um slide futuro antes de armar o calendário.
Start scheduled slides for this session? This stops the timeline and auto-advance and can change live output.|¿Activar las diapositivas programadas? Se detienen la secuencia y el avance automático. Puede cambiar la salida en directo.|Armer les diapositives planifiées pour cette session ? La chronologie et l’avance automatique s’arrêtent. Le direct peut changer.|Geplante Folien für diese Sitzung aktivieren? Zeitleiste und Auto-Wechsel stoppen. Die Live-Ausgabe kann sich ändern.|Ativar os slides agendados nesta sessão? A linha do tempo e o avanço automático param. A saída ao vivo pode mudar.
No upcoming slides.|No hay diapositivas próximas.|Aucune diapositive à venir.|Keine künftigen Folien.|Nenhum slide agendado.
Calendar disarmed after clock jump or sleep.|Calendario desactivado por suspensión o cambio de hora.|Calendrier désarmé après veille ou saut d’horloge.|Kalender nach Zeitsprung oder Ruhezustand deaktiviert.|Calendário desarmado após suspensão ou mudança do relógio.
Scheduled slide is missing or disabled.|La diapositiva programada falta o está desactivada.|Diapositive planifiée absente ou désactivée.|Geplante Folie fehlt oder ist deaktiviert.|O slide agendado está ausente ou desativado.
Arm auto-advance in Timers. Each slide needs its own timing.|Activa el avance en Temporizadores. Cada diapositiva requiere su duración.|Armez l’avance dans Minuteries. Chaque diapositive a sa propre durée.|Auto-Wechsel unter Timer aktivieren. Jede Folie braucht eine Dauer.|Arme o avanço em Temporizadores. Cada slide requer sua duração.
After the last slide, return to the first slide of this item.|Tras la última, vuelve a la primera diapositiva de este elemento.|Après la dernière, revenir à la première diapositive de cet élément.|Nach der letzten Folie zur ersten dieses Eintrags zurückkehren.|Após o último slide, voltar ao primeiro deste item.
Skip disabled slides and continue into the next item.|Omite las diapositivas desactivadas y pasa al siguiente elemento.|Ignorer les diapositives désactivées et passer à l’élément suivant.|Deaktivierte Folien überspringen und beim nächsten Eintrag fortfahren.|Pular slides desativados e prosseguir para o próximo item.
Enter 0.5 to 3600 seconds.|Indica de 0,5 a 3600 segundos.|Saisissez de 0,5 à 3600 secondes.|0,5 bis 3600 Sekunden eingeben.|Digite de 0,5 a 3600 segundos.
Set timing on a slide before arming auto-advance.|Define la duración de una diapositiva antes de activar el avance automático.|Réglez une durée avant d’armer l’avance automatique.|Vor dem Aktivieren die Dauer einer Folie festlegen.|Defina a duração de um slide antes de armar o avanço automático.
Arm auto-advance for this session? Taking a timed slide can repeat its actions. The timeline, calendar and timecode chase will stop.|¿Activar el avance automático durante esta sesión? Una diapositiva temporizada puede repetir sus acciones. Se detendrán la secuencia, el calendario y la sincronización de tiempo.|Armer l’avance automatique pour cette session ? Une diapositive minutée peut répéter ses actions. La chronologie, le calendrier et le suivi du timecode s’arrêtent.|Auto-Wechsel für diese Sitzung aktivieren? Zeitgesteuerte Folien können Aktionen wiederholen. Zeitleiste, Kalender und Timecode-Synchronisation stoppen.|Armar o avanço automático nesta sessão? Um slide com duração definida pode repetir ações. A linha do tempo, o calendário e a sincronização de tempo vão parar.
Armed. Take a timed slide.|Activo. Muestra una diapositiva temporizada.|Armé. Lancez une diapositive minutée.|Aktiv. Zeitgesteuerte Folie anzeigen.|Armado. Exiba um slide com duração.
Armed. This slide has no timing.|Activo. Esta diapositiva no tiene duración.|Armé. Cette diapositive n’a pas de durée.|Aktiv. Diese Folie hat keine Dauer.|Armado. Este slide não tem duração.
Saving stops automation. Live slides stay on screen.|Guardar detiene la automatización. Las diapositivas siguen en pantalla.|Enregistrer arrête l’automatisation. Les diapositives restent affichées.|Speichern stoppt die Automation. Live-Folien bleiben sichtbar.|Salvar interrompe a automação. Os slides permanecem na tela.
The service changed. Reopen this window before saving.|El servicio cambió. Vuelve a abrir esta ventana.|Le culte a changé. Rouvrez cette fenêtre avant d’enregistrer.|Der Gottesdienst hat sich geändert. Fenster vor dem Speichern erneut öffnen.|O culto mudou. Reabra a janela antes de salvar.
Auto-advance stopped (blackout)|Avance detenido por pantalla negra|Avance arrêtée par le noir|Auto-Wechsel wegen Schwarzbild gestoppt|Avanço parado por tela preta
Auto-advance stopped (slide clear)|Avance detenido al quitar la diapositiva|Avance arrêtée à l’effacement|Auto-Wechsel nach Ausblenden gestoppt|Avanço parado ao limpar o slide
Auto-advance stopped (calendar armed)|Avance detenido por calendario|Avance arrêtée par le calendrier|Auto-Wechsel wegen Kalender gestoppt|Avanço parado pelo calendário
Auto-advance stopped (other automation active)|Avance detenido por otra automatización|Avance arrêtée par une autre automatisation|Auto-Wechsel wegen anderer Automation gestoppt|Avanço parado por outra automação
Auto-advance paused after error|Avance pausado por error|Avance suspendue après erreur|Auto-Wechsel wegen Fehler pausiert|Avanço pausado após erro
Update the marker time or add a new marker before saving.|Actualiza el tiempo o añade un marcador antes de guardar.|Modifiez le repère ou ajoutez-en un avant d’enregistrer.|Vor dem Speichern Zeit ändern oder eine Marke hinzufügen.|Atualize o tempo ou adicione um marcador antes de salvar.
""";
}
