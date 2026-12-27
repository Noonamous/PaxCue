using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PresenterStudio;

public partial class MainWindow{
 // Use document names as literal content, even when they match a translated command.
 static TextBlock TransferTitle(string title)=>new(){
  Text=title,FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=TextMain,
  TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,6)
 };
 static TextBlock TransferInfo(string text,Brush? ink=null)=>new(){
  Text=text,FontSize=12,Foreground=ink??TextMuted,TextWrapping=TextWrapping.Wrap,
  Margin=new Thickness(0,0,0,8)
 };
 static WrapPanel TransferActions(params Button[] buttons){
  var row=new WrapPanel{Margin=new Thickness(0,12,0,0)};
  foreach(var b in buttons){
   b.MinHeight=30;b.Margin=new Thickness(0,0,6,4);
   row.Children.Add(b);
  }
  return row;
 }
 static string TransferCount(int count,string singular,string plural)=>count+" "+T(count==1?singular:plural);
 static string TransferBytes(long count)=>count switch{
  <1000=>count+" B",<1_000_000=>$"{count/1000d:0.#} KB",<1_000_000_000=>$"{count/1_000_000d:0.#} MB",_=>$"{count/1_000_000_000d:0.##} GB"
 };
 // A full path can be longer than the window. Keep the filename first, and
 // expose the full, selectable row to keyboard and accessibility clients.
 sealed record TransferFile(string Path,string Size=""){
  public string Name=>System.IO.Path.GetFileName(Path);
  public string Folder=>System.IO.Path.GetDirectoryName(Path)??"";
  public override string ToString()=>Size==""?Path:Path+"    "+Size;
 }
 static ListBox TransferList(string title,double height){
  var list=new ListBox{Height=height,Margin=new Thickness(0,4,0,4),HorizontalContentAlignment=HorizontalAlignment.Stretch};
  System.Windows.Automation.AutomationProperties.SetName(list,T(title));
#if !MAC
  var row=new FrameworkElementFactory(typeof(DockPanel));
  row.SetValue(FrameworkElement.MarginProperty,new Thickness(2,3,2,3));
  row.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding(nameof(TransferFile.Path)));
  var size=new FrameworkElementFactory(typeof(TextBlock));
  size.SetValue(DockPanel.DockProperty,Dock.Right);
  size.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
  size.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(TransferFile.Size)));
  size.SetValue(TextBlock.ForegroundProperty,TextMuted);row.AppendChild(size);
  var lines=new FrameworkElementFactory(typeof(StackPanel));
  lines.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,12,0));
  foreach(var text in new[]{nameof(TransferFile.Name),nameof(TransferFile.Folder)}){
   var part=new FrameworkElementFactory(typeof(TextBlock));
   part.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(text));
   part.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
   part.SetValue(TextBlock.FontSizeProperty,text==nameof(TransferFile.Name)?13d:12d);
   part.SetValue(TextBlock.ForegroundProperty,text==nameof(TransferFile.Name)?TextMain:TextMuted);
   if(text==nameof(TransferFile.Name))part.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
   lines.AppendChild(part);
  }
  row.AppendChild(lines);
  list.ItemTemplate=new DataTemplate{VisualTree=row};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  System.Windows.Controls.TextSearch.SetTextPath(list,nameof(TransferFile.Name));
#endif
  return list;
 }
 static TextBlock TransferPrivacy(CheckBox include){
  var privacy=TransferInfo("");
  void update(){
   bool shared=include.IsChecked==true;
   privacy.Text=T(shared?"Anyone with this file can read the private slide notes.":"Private slide notes are omitted.");
   privacy.Foreground=shared?Warn:TextMuted;
  }
  include.Checked+=(_,_)=>update();include.Unchecked+=(_,_)=>update();update();
  return privacy;
 }
 const string RecoveryDesignPhrases="""
Newest drafts first|Borradores más recientes primero|Brouillons récents en premier|Neueste Entwürfe zuerst|Rascunhos mais recentes primeiro
Only the draft changes. Live output stays unchanged.|Solo cambia el borrador. La salida en vivo no cambia.|Seul le brouillon change. La sortie en direct reste inchangée.|Nur der Entwurf ändert sich. Die Live-Ausgabe bleibt gleich.|Só o rascunho muda. A saída ao vivo permanece igual.
No recent workspaces|No hay espacios recientes|Aucun espace récent|Keine letzten Arbeitsbereiche|Nenhum espaço de trabalho recente
Remove from recent|Quitar de recientes|Retirer des éléments récents|Aus Liste entfernen|Remover dos recentes
The file stays on this computer.|El archivo se conserva en este equipo.|Le fichier reste sur cet ordinateur.|Die Datei bleibt auf diesem Computer.|O arquivo permanece neste computador.
Browse for workspace…|Buscar espacio…|Parcourir les espaces…|Arbeitsbereich suchen…|Procurar espaço…
Reopen the last workspace at startup|Abrir el último espacio al iniciar|Rouvrir le dernier espace au démarrage|Letzten Arbeitsbereich beim Start öffnen|Reabrir o último espaço ao iniciar
The program starts blank. Outputs, input devices, media and automation stay off. Recover unsaved work from File.|El programa se inicia en blanco. Las salidas, entradas, medios y automatizaciones quedan desactivados. Recupera el trabajo sin guardar desde Archivo.|Le programme démarre vide. Les sorties, entrées, médias et automatisations restent désactivés. Récupérez les travaux non enregistrés depuis Fichier.|Das Programm startet leer. Ausgaben, Eingänge, Medien und Automatisierung bleiben aus. Nicht gespeicherte Arbeit unter Datei wiederherstellen.|O programa inicia em branco. Saídas, entradas, mídia e automação ficam desligadas. Recupere o trabalho não salvo em Arquivo.
Restart PaxCue to change the language. Untranslated controls stay in English.|Reinicia PaxCue para cambiar el idioma. Los controles sin traducir siguen en inglés.|Redémarrez PaxCue pour changer la langue. Les commandes non traduites restent en anglais.|PaxCue neu starten, um die Sprache zu ändern. Nicht übersetzte Funktionen bleiben auf Englisch.|Reinicie o PaxCue para mudar o idioma. Os controles sem tradução continuam em inglês.
Hide Bible, CCLI and chord tools|Ocultar herramientas de Biblia, CCLI y acordes|Masquer les outils Bible, CCLI et accords|Bibel-, CCLI- und Akkordwerkzeuge ausblenden|Ocultar ferramentas de Bíblia, CCLI e acordes
Recent workspaces|Espacios recientes|Espaces récents|Zuletzt verwendet|Espaços recentes
Workspace preferences|Preferencias de espacio|Préférences de l’espace|Arbeitsbereichseinstellungen|Preferências do espaço
Export native presentation bundle|Exportar paquete de presentaciones|Exporter un lot de présentations|Präsentationspaket exportieren|Exportar pacote de apresentações
A ProPresenter bundle includes editable slides, pictures, videos, groups, arrangements, chords and supported actions. Keep your original workspace.|El paquete de ProPresenter incluye diapositivas editables, imágenes, vídeos, grupos, arreglos, acordes y acciones compatibles. Conserva tu espacio original.|Le lot ProPresenter inclut les diapositives modifiables, images, vidéos, groupes, arrangements, accords et actions pris en charge. Gardez votre espace d’origine.|Das ProPresenter-Paket enthält bearbeitbare Folien, Bilder, Videos, Gruppen, Arrangements, Akkorde und unterstützte Aktionen. Original-Arbeitsbereich aufbewahren.|O pacote do ProPresenter inclui slides editáveis, imagens, vídeos, grupos, arranjos, acordes e ações compatíveis. Guarde o espaço original.
Presentations|Presentaciones|Présentations|Präsentationen|Apresentações
Select current playlist|Seleccionar lista actual|Sélectionner la liste actuelle|Aktuelle Playlist auswählen|Selecionar lista atual
Save reviewed .proBundle|Guardar .proBundle revisado|Enregistrer le .proBundle vérifié|Geprüftes .proBundle speichern|Salvar .proBundle revisado
Review selection|Revisar selección|Vérifier la sélection|Auswahl prüfen|Revisar seleção
Review the selected files and omissions before saving.|Revisa los archivos y las omisiones antes de guardar.|Vérifiez les fichiers sélectionnés et les omissions avant d’enregistrer.|Ausgewählte Dateien und Auslassungen vor dem Speichern prüfen.|Revise arquivos e omissões antes de salvar.
Select at least one presentation.|Selecciona al menos una presentación.|Sélectionnez au moins une présentation.|Mindestens eine Präsentation auswählen.|Selecione ao menos uma apresentação.
Export to ProPresenter|Exportar a ProPresenter|Exporter vers ProPresenter|Nach ProPresenter exportieren|Exportar para o ProPresenter
Choose playlists to save together in one ProPresenter file. Song order, sections and supported slide actions are included.|Selecciona listas para un solo archivo de ProPresenter. Se incluyen el orden de las canciones, las secciones y las acciones compatibles.|Sélectionnez les listes à enregistrer dans un fichier ProPresenter. L’ordre des chants, les sections et les actions prises en charge sont inclus.|Playlists für eine ProPresenter-Datei auswählen. Liedreihenfolge, Abschnitte und unterstützte Folienaktionen sind enthalten.|Selecione listas para salvar em um único arquivo do ProPresenter. A ordem das músicas, seções e ações compatíveis são incluídas.
Open the file in ProPresenter before the service. Only PaxCue readback has been verified.|Abre el archivo en ProPresenter antes del servicio. Solo se ha verificado su lectura en PaxCue.|Ouvrez le fichier dans ProPresenter avant le service. Seule la relecture dans PaxCue a été vérifiée.|Datei vor dem Gottesdienst in ProPresenter öffnen. Nur das Einlesen in PaxCue wurde geprüft.|Abra o arquivo no ProPresenter antes do culto. Apenas a leitura no PaxCue foi verificada.
Media in this copy|Medios de esta copia|Médias de cette copie|Medien in dieser Kopie|Mídias nesta cópia
Review portable show before importing|Revisar presentación portátil antes de importar|Vérifier la copie portable avant l’import|Portable Show vor dem Import prüfen|Revisar cópia portátil antes de importar
Device presets|Ajustes de dispositivos|Préréglages d’appareil|Gerätevorgaben|Predefinições de dispositivos
Assigned screens|Pantallas asignadas|Écrans affectés|Zugewiesene Anzeigen|Telas atribuídas
The copy may contain private notes. Opening it does not arm outputs or devices.|La copia puede contener notas privadas. Abrirla no activa salidas ni dispositivos.|La copie peut contenir des notes privées. Son ouverture n’active aucune sortie ni aucun appareil.|Die Kopie kann private Notizen enthalten. Beim Öffnen werden weder Ausgaben noch Geräte aktiviert.|A cópia pode conter notas privadas. Abri-la não ativa saídas nem dispositivos.
The manifest and references have been checked. Each media file must pass SHA-256 verification before the new folder is saved.|El manifiesto y las referencias se han comprobado. Cada medio debe superar la verificación SHA-256 antes de guardar la carpeta.|Le manifeste et les références ont été vérifiés. Chaque média doit passer le contrôle SHA-256 avant d’enregistrer le dossier.|Manifest und Verweise wurden geprüft. Vor dem Speichern des Ordners muss jede Mediendatei die SHA-256-Prüfung bestehen.|O manifesto e as referências foram conferidos. Cada mídia deve passar na verificação SHA-256 antes de salvar a pasta.
Choose destination for verified copy|Elegir destino de la copia verificada|Choisir le dossier de la copie vérifiée|Ziel für geprüfte Kopie wählen|Escolher destino da cópia verificada
with notes|con notas|avec notes|mit Notizen|com notas
hidden or live objects|objetos ocultos o en vivo|objets masqués ou en direct|versteckte oder Live-Objekte|objetos ocultos ou ao vivo
PowerPoint export review|Revisar exportación a PowerPoint|Vérifier l’export PowerPoint|PowerPoint-Export prüfen|Revisar exportação do PowerPoint
A .pro file contains editable slides and chords.|Un archivo .pro contiene diapositivas editables y acordes.|Un fichier .pro contient les diapositives modifiables et les accords.|Eine .pro-Datei enthält bearbeitbare Folien und Akkorde.|Um arquivo .pro contém slides editáveis e acordes.
Import review|Revisar importación|Vérifier l’import|Import prüfen|Revisar importação
Imported|Importado|Importé|Importiert|Importado
Live output unchanged.|Salida en vivo sin cambios.|Sortie en direct inchangée.|Live-Ausgabe unverändert.|Saída ao vivo inalterada.
Could not import|No se pudo importar|Échec de l’import|Import fehlgeschlagen|Falha ao importar
Check before the service|Revisar antes del servicio|À vérifier avant le service|Vor dem Gottesdienst prüfen|Verificar antes do culto
file|archivo|fichier|Datei|arquivo
files|archivos|fichiers|Dateien|arquivos
playlist|lista|liste|Playlist|lista
playlists|listas|listes|Playlists|listas
media file|archivo multimedia|fichier multimédia|Mediendatei|arquivo de mídia
media files|archivos multimedia|fichiers multimédias|Mediendateien|arquivos de mídia
Preflight check|Comprobación previa|Contrôle préalable|Vorabprüfung|Verificação prévia
Checks files, fonts, links and screen assignments. Nothing is played, taken or opened.|Comprueba archivos, fuentes, vínculos y pantallas sin reproducir, emitir ni abrir nada.|Vérifie les fichiers, polices, liens et écrans sans lecture, diffusion ni ouverture.|Prüft Dateien, Schriften, Links und Anzeigen ohne Wiedergabe oder Ausgabe.|Verifica arquivos, fontes, links e telas sem reproduzir, transmitir ou abrir nada.
Media has not been tested. The silent check leaves live output unchanged.|Medios sin comprobar. La prueba silenciosa no afecta a la salida en vivo.|Médias non testés. Le test silencieux préserve la sortie en direct.|Medien noch nicht geprüft. Der stumme Test lässt die Live-Ausgabe unverändert.|Mídias não testadas. O teste silencioso não altera a saída ao vivo.
Filter by slide, file, font or issue|Filtrar por diapositiva, archivo, fuente o problema|Filtrer par diapositive, fichier, police ou problème|Nach Folie, Datei, Schrift oder Problem filtern|Filtrar por slide, arquivo, fonte ou problema
Filter issues|Filtrar problemas|Filtrer les problèmes|Probleme filtern|Filtrar problemas
Checking…|Comprobando…|Vérification…|Prüfung läuft…|Verificando…
Checked at|Comprobado a las|Vérifié à|Geprüft um|Verificado às
Includes cue actions, linked media and shared resources. Other library items are excluded.|Incluye acciones, medios vinculados y recursos compartidos. Se excluye el resto de la biblioteca.|Inclut les actions, médias liés et ressources partagées. Les autres éléments de bibliothèque sont exclus.|Enthält Aktionen, verknüpfte Medien und gemeinsame Ressourcen. Andere Bibliothekseinträge sind ausgeschlossen.|Inclui ações, mídia vinculada e recursos compartilhados. Outros itens da biblioteca ficam de fora.
Files and headers checked. Run Test media to check decoding.|Se comprobaron archivos y cabeceras. Prueba los medios para comprobar la decodificación.|Fichiers et en-têtes vérifiés. Lancez le test des médias pour contrôler le décodage.|Dateien und Header geprüft. Medientest für die Dekodierung starten.|Arquivos e cabeçalhos verificados. Teste a mídia para verificar a decodificação.
Test playback, sound, displays, devices and the venue network before going live.|Antes de emitir, prueba la reproducción, el sonido, las pantallas, los dispositivos y la red del recinto.|Avant le direct, testez la lecture, le son, les écrans, les appareils et le réseau de la salle.|Vor dem Live-Betrieb Wiedergabe, Ton, Anzeigen, Geräte und Netzwerk vor Ort prüfen.|Antes da transmissão, teste a reprodução, o som, as telas, os dispositivos e a rede local.
Use a bundle or playlist to include pictures, videos and slide actions.|Utiliza un paquete o una lista para incluir imágenes, vídeos y acciones de diapositiva.|Utilisez un lot ou une liste pour inclure les images, vidéos et actions de diapositive.|Bilder, Videos und Folienaktionen als Paket oder Playlist exportieren.|Use um pacote ou uma lista para incluir imagens, vídeos e ações dos slides.
PowerPoint master artwork, complex styles, skew, text effects, charts, animations and transitions may look different.|Los gráficos del patrón de PowerPoint, los estilos complejos, la inclinación, los efectos de texto, los gráficos, las animaciones y las transiciones pueden verse distintos.|Les décors du masque PowerPoint, styles complexes, inclinaisons, effets de texte, graphiques, animations et transitions peuvent changer d’aspect.|PowerPoint-Mastergrafiken, komplexe Stile, Scherung, Texteffekte, Diagramme, Animationen und Übergänge können abweichen.|Imagens do slide mestre, estilos complexos, inclinação, efeitos de texto, gráficos, animações e transições do PowerPoint podem mudar de aparência.
Finding media files…|Buscando medios…|Recherche des médias…|Mediendateien suchen…|Buscando mídia…
This scope uses no media files.|Este ámbito no usa medios.|Aucun média utilisé pour cette sélection.|Keine Medien in dieser Auswahl.|Esta seleção não usa mídia.
Media test stopped before it finished.|La prueba de medios se detuvo antes de terminar.|Le test des médias a été arrêté avant la fin.|Medientest vorzeitig gestoppt.|O teste de mídia foi interrompido antes do fim.
The media test stopped.|Se detuvo la prueba de medios.|Le test des médias s’est arrêté.|Medientest gestoppt.|O teste de mídia parou.
Edit slide opens this exact slide as a draft.|Editar diapositiva abre esta diapositiva como borrador.|Modifier ouvre cette diapositive en brouillon.|Öffnet diese Folie als Entwurf.|Editar abre este slide como rascunho.
Relink media lets you choose a replacement file.|Vuelve a vincular los medios con un archivo de reemplazo.|Sélectionnez un fichier de remplacement pour le média.|Eine Ersatzdatei für das Medium wählen.|Escolha um arquivo substituto para a mídia.
Relink missing media|Volver a vincular medios|Relier les médias manquants|Fehlende Medien verknüpfen|Religar mídias ausentes
Only the draft changes. Existing media files and live output stay unchanged.|Solo cambia el borrador. Los medios y la salida en vivo no cambian.|Seul le brouillon change. Les médias existants et la sortie en direct restent inchangés.|Nur der Entwurf ändert sich. Medien und Live-Ausgabe bleiben unverändert.|Só o rascunho muda. Os arquivos de mídia e a saída ao vivo permanecem iguais.
Missing media|Medios ausentes|Médias manquants|Fehlende Medien|Mídia ausente
No replacement selected.|Sin reemplazo seleccionado.|Aucun remplacement sélectionné.|Keine Ersatzdatei gewählt.|Nenhum substituto selecionado.
Replacement|Reemplazo|Remplacement|Ersatzdatei|Substituto
Matched|Coincide|Trouvé|Gefunden|Encontrado
Missing|Ausente|Manquant|Fehlt|Ausente
files matched|archivos encontrados|fichiers trouvés|Dateien gefunden|arquivos encontrados
Looking for matching files…|Buscando archivos coincidentes…|Recherche de fichiers correspondants…|Passende Dateien suchen…|Buscando arquivos correspondentes…
Search limit reached.|Límite de búsqueda alcanzado.|Limite de recherche atteinte.|Suchlimit erreicht.|Limite de pesquisa atingido.
The workspace changed. Reopen media relinking.|Cambió el espacio. Vuelve a abrir la vinculación de medios.|L’espace a changé. Rouvrez la fenêtre de liaison.|Arbeitsbereich geändert. Medienverknüpfung erneut öffnen.|O espaço mudou. Reabra a vinculação de mídia.
Multiple matches. Choose these replacements individually.|Varias coincidencias. Elige cada reemplazo por separado.|Plusieurs résultats. Choisissez chaque remplacement séparément.|Mehrere Treffer. Ersatzdateien einzeln auswählen.|Várias correspondências. Escolha cada substituto individualmente.
No matching files found.|No hay archivos coincidentes.|Aucun fichier correspondant.|Keine passenden Dateien gefunden.|Nenhum arquivo correspondente.
Find in folder…|Buscar en carpeta…|Rechercher dans un dossier…|Im Ordner suchen…|Procurar na pasta…
Select a folder containing your media|Selecciona una carpeta con tus medios|Sélectionnez un dossier de médias|Medienordner auswählen|Selecione uma pasta de mídia
Find in saved folders|Buscar en carpetas guardadas|Chercher dans les dossiers enregistrés|Gespeicherte Ordner durchsuchen|Buscar nas pastas salvas
Choose file…|Elegir archivo…|Choisir un fichier…|Datei wählen…|Escolher arquivo…
Select the same file format.|Elige el mismo formato de archivo.|Choisissez le même format de fichier.|Gleiches Dateiformat auswählen.|Selecione o mesmo formato de arquivo.
Remove match|Quitar coincidencia|Retirer l’association|Zuordnung entfernen|Remover correspondência
Apply matches to draft|Aplicar al borrador|Appliquer au brouillon|Auf Entwurf anwenden|Aplicar ao rascunho
Export rehearsal book and slides|Exportar libro de ensayo y diapositivas|Exporter le cahier de répétition et les diapositives|Probenheft und Folien exportieren|Exportar caderno de ensaio e slides
The ZIP includes a PDF rehearsal book and a CSV cue list from the draft. Cue actions, video, animation and live inputs stay off.|El ZIP contiene el libro de ensayo en PDF y la lista de señales del borrador en CSV. Las acciones, vídeos, animaciones y entradas en vivo permanecen desactivados.|Le ZIP contient le cahier de répétition PDF et la liste de repères CSV du brouillon. Actions, vidéos, animations et entrées en direct restent désactivées.|Die ZIP-Datei enthält ein PDF-Probenheft und eine CSV-Ablaufliste aus dem Entwurf. Aktionen, Video, Animationen und Live-Eingänge bleiben aus.|O ZIP inclui o caderno de ensaio em PDF e a lista de deixas em CSV do rascunho. Ações, vídeos, animações e entradas ao vivo ficam desligados.
Current playlist|Lista actual|Liste actuelle|Aktuelle Playlist|Lista atual
Selected presentation (first arrangement)|Presentación seleccionada (primer arreglo)|Présentation sélectionnée (premier arrangement)|Ausgewählte Präsentation (erstes Arrangement)|Apresentação selecionada (primeiro arranjo)
Export scope|Contenido a exportar|Contenu à exporter|Exportumfang|Conteúdo a exportar
Include separate 960 × 540 PNG slide images|Incluir diapositivas PNG de 960 × 540 por separado|Inclure chaque diapositive en PNG de 960 × 540|Einzelne PNG-Folienbilder mit 960 × 540 einschließen|Incluir slides PNG separados de 960 × 540
The CSV contains all selected text. PDF excerpts can be cut short. Finish this export before the service.|El CSV contiene todo el texto seleccionado. Los extractos del PDF pueden recortarse. Finaliza la exportación antes del servicio.|Le CSV contient tout le texte sélectionné. Les extraits PDF peuvent être tronqués. Terminez l’export avant le service.|Die CSV-Datei enthält den gesamten ausgewählten Text. PDF-Auszüge können gekürzt sein. Export vor dem Gottesdienst abschließen.|O CSV contém todo o texto selecionado. Trechos do PDF podem ser cortados. Conclua a exportação antes do culto.
Choose export file…|Elegir archivo de exportación…|Choisir le fichier d’export…|Exportdatei wählen…|Escolher arquivo de exportação…
No cues selected for export.|No hay señales para exportar.|Aucun repère à exporter.|Keine Einsätze für Export ausgewählt.|Nenhuma deixa selecionada para exportar.
Presenter remote and monitor|Control remoto y monitor|Télécommande et moniteur|Fernsteuerung und Monitor|Controle remoto e monitor
Include an audience picture token|Incluir clave de imagen del público|Inclure un jeton d’image du public|Token für Publikumsbild einschließen|Incluir token de imagem do público
This optional token shows a silent, low-rate preview of live audience output, including any camera already on screen.|Esta clave opcional muestra una vista previa silenciosa y de baja frecuencia de la salida del público, incluidas las cámaras en pantalla.|Ce jeton facultatif affiche un aperçu silencieux à basse fréquence de la sortie du public, y compris les caméras à l’écran.|Dieses optionale Token zeigt eine stumme Vorschau mit geringer Bildrate einschließlich aktiver Kameras auf dem Publikumsbildschirm.|Este token opcional mostra uma prévia silenciosa de baixa frequência da saída do público, incluindo câmeras já exibidas.
Allow Stream Deck and other programs on this computer to run the show|Permitir que Stream Deck y otros programas locales controlen la presentación|Autoriser Stream Deck et les autres logiciels de cet ordinateur à piloter le spectacle|Stream Deck und anderen Programmen auf diesem Computer die Steuerung erlauben|Permitir que o Stream Deck e outros programas locais controlem a apresentação
Private network address|Dirección de red privada|Adresse de réseau privé|Private Netzwerkadresse|Endereço da rede privada
Show session tokens|Mostrar claves de sesión|Afficher les jetons de session|Sitzungstoken anzeigen|Mostrar tokens da sessão
Copy all connection details|Copiar todos los datos de conexión|Copier tous les détails de connexion|Alle Verbindungsdaten kopieren|Copiar todos os dados de conexão
Includes every token. Share individual tokens to grant limited access.|Incluye todas las claves. Comparte claves individuales para limitar el acceso.|Inclut tous les jetons. Partagez les jetons individuellement pour limiter l’accès.|Enthält alle Token. Für eingeschränkten Zugriff einzelne Token teilen.|Inclui todos os tokens. Compartilhe tokens individuais para limitar o acesso.
Enable local TCP|Activar TCP local|Activer TCP local|Lokales TCP aktivieren|Ativar TCP local
Copy token|Copiar clave|Copier le jeton|Token kopieren|Copiar token
Local TCP|TCP local|TCP local|Lokales TCP|TCP local
Operator|Operador|Opérateur|Bediener|Operador
Text monitor|Monitor de texto|Moniteur de texte|Textmonitor|Monitor de texto
Audience picture|Imagen del público|Image du public|Publikumsbild|Imagem do público
This computer|Este equipo|Cet ordinateur|Dieser Computer|Este computador
Only programs run by you on this computer can connect. This choice is remembered.|Solo se conectan programas de tu sesión en este equipo. Se guarda esta opción.|Seuls les logiciels lancés par vous sur cet ordinateur peuvent se connecter. Ce choix est mémorisé.|Nur von Ihnen auf diesem Computer gestartete Programme dürfen sich verbinden. Die Auswahl wird gespeichert.|Só os programas executados por você neste computador podem se conectar. Esta escolha é salva.
Session access|Acceso de sesión|Accès à la session|Sitzungszugriff|Acesso à sessão
The picture monitor can show a live camera. Enabling a browser session replaces existing browser tokens.|El monitor de imagen puede mostrar una cámara en vivo. Al activar una sesión web, las claves anteriores se sustituyen.|Le moniteur d’image peut montrer une caméra en direct. Activer une session web remplace les jetons du navigateur.|Der Bildmonitor kann eine Live-Kamera zeigen. Eine neue Browsersitzung ersetzt vorhandene Browsertoken.|O monitor de imagem pode mostrar uma câmera ao vivo. Ativar uma sessão no navegador substitui os tokens anteriores.
Enable local web remote|Activar control web local|Activer la télécommande web locale|Lokale Websteuerung aktivieren|Ativar controle web local
Private network|Red privada|Réseau privé|Privates Netzwerk|Rede privada
HTTP sends tokens and show content without encryption. Use an isolated, trusted network. Never expose this service to the internet.|HTTP transmite claves y contenido sin cifrar. Usa una red aislada de confianza. Nunca expongas este servicio a Internet.|HTTP transmet les jetons et le contenu sans chiffrement. Utilisez un réseau isolé et fiable. Ne publiez jamais ce service sur Internet.|HTTP überträgt Token und Inhalte unverschlüsselt. Nur ein isoliertes, vertrauenswürdiges Netzwerk verwenden. Diesen Dienst nie im Internet freigeben.|HTTP envia tokens e conteúdo sem criptografia. Use uma rede isolada e confiável. Nunca exponha este serviço à internet.
Enable trusted LAN remote|Activar control en red local de confianza|Activer sur le réseau local de confiance|Steuerung im vertrauten LAN aktivieren|Ativar controle na rede local confiável
No private IPv4 address available.|Sin dirección IPv4 privada disponible.|Aucune adresse IPv4 privée disponible.|Keine private IPv4-Adresse verfügbar.|Nenhum endereço IPv4 privado disponível.
Active connections|Conexiones activas|Connexions actives|Aktive Verbindungen|Conexões ativas
Browser and TCP sessions are off|Sesiones web y TCP desactivadas|Sessions web et TCP désactivées|Browser- und TCP-Sitzungen aus|Sessões do navegador e TCP desligadas
Local control on this computer|Control local en este equipo|Contrôle local sur cet ordinateur|Lokale Steuerung auf diesem Computer|Controle local neste computador
Can take cues and control the service|Puede emitir señales y controlar el servicio|Peut lancer des repères et piloter le service|Darf Einsätze auslösen und den Ablauf steuern|Pode disparar deixas e controlar o culto
Read-only stage lyrics, timers and messages|Letras, temporizadores y mensajes de escenario de solo lectura|Paroles, minuteries et messages de scène en lecture seule|Bühnentexte, Timer und Nachrichten nur lesbar|Letras, cronômetros e mensagens do palco somente para leitura
Silent audience preview, including live cameras|Vista previa silenciosa del público con cámaras en vivo|Aperçu silencieux du public avec caméras en direct|Stumme Publikumsvorschau mit Live-Kameras|Prévia silenciosa do público com câmeras ao vivo
Token copied.|Clave copiada.|Jeton copié.|Token kopiert.|Token copiado.
Address copied.|Dirección copiada.|Adresse copiée.|Adresse kopiert.|Endereço copiado.
Copied all connection details, including operator access.|Se copiaron todos los datos, incluido el acceso de operador.|Tous les détails, y compris l’accès opérateur, ont été copiés.|Alle Verbindungsdaten inklusive Bedienerzugriff kopiert.|Todos os dados foram copiados, incluindo acesso de operador.
""";
}
