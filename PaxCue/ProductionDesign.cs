using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
namespace PresenterStudio;

public partial class MainWindow{
 // Keep the visible label, keyboard focus target and screen reader name together.
 static TControl ProductionField<TControl>(TControl control,string label,string? tip=null) where TControl:FrameworkElement{
  AutomationProperties.SetName(control,T(label));
  if(tip!=null){
   control.ToolTip=T(tip);
   AutomationProperties.SetHelpText(control,T(tip));
  }
  return control;
 }
 static TextBlock ProductionStatus(string message="",Brush? ink=null){
  var t=Note(message);t.Foreground=ink??TextMain;t.MinHeight=18;t.Margin=new Thickness(0,5,0,5);
  LiveRegions.Region(t);
  return t;
 }
 // Keep local validation in the dialog. A modal window can hide the main status line.
 Button ProductionButton(string text,TextBlock feedback,Action run,string? tip=null){
  var button=Mini(text,()=>{
   feedback.Text="";feedback.Foreground=TextMain;
   try{run();}
   catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.IO.InvalidDataException or
    System.IO.IOException or FormatException or OverflowException or System.ComponentModel.Win32Exception or UnauthorizedAccessException){
    feedback.Text=T(e.Message);feedback.Foreground=Warn;
   }
  });
  return ProductionField(button,text,tip);
 }
 static Grid ProductionLine(FrameworkElement field,params Button[] actions){
  var row=new Grid();
  row.ColumnDefinitions.Add(new());row.Children.Add(field);
  foreach(var button in actions){
   button.Margin=new Thickness(8,0,0,0);button.VerticalAlignment=VerticalAlignment.Center;
   Grid.SetColumn(button,row.ColumnDefinitions.Count);row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
   row.Children.Add(button);
  }
  return row;
 }
 static WrapPanel ProductionActions(params Button[] items){
  var row=new WrapPanel{Margin=new Thickness(0,10,0,0)};
  foreach(var item in items)row.Children.Add(item);
  return row;
 }
 static Grid ProductionPair(string first,FrameworkElement a,string second,FrameworkElement b,double secondWidth=0,TextBlock? secondLabel=null){
  var row=new Grid();
  row.RowDefinitions.Add(new(){Height=GridLength.Auto});row.RowDefinitions.Add(new(){Height=GridLength.Auto});
  row.ColumnDefinitions.Add(new());
  row.ColumnDefinitions.Add(new(){Width=secondWidth>0?new GridLength(secondWidth+12):new GridLength(1,GridUnitType.Star)});
  void field(string label,FrameworkElement control,int column,TextBlock? caption=null){
   if(label.Length!=0||caption!=null){
    caption??=Label(label);caption.VerticalAlignment=VerticalAlignment.Bottom;
    if(column==1)caption.Margin=new Thickness(12,8,0,4);
    Grid.SetColumn(caption,column);row.Children.Add(caption);
   }
   control.VerticalAlignment=VerticalAlignment.Center;
   if(column==1)control.Margin=new Thickness(12,control.Margin.Top,control.Margin.Right,control.Margin.Bottom);
   Grid.SetRow(control,1);Grid.SetColumn(control,column);row.Children.Add(control);
   if(label.Length!=0)ProductionField(control,label);
  }
  field(first,a,0);field(second,b,1,secondLabel);
  return row;
 }
 const string ProductionDesignPhrases="""
Error|Error|Erreur|Fehler|Erro
Not used|Sin usar|Inutilisé|Nicht verwendet|Sem uso
Screen {0}|Pantalla {0}|Écran {0}|Bildschirm {0}|Tela {0}
Operator screen|Pantalla del operador|Écran de régie|Bedienbildschirm|Tela do operador
Find screens|Buscar pantallas|Détecter les écrans|Bildschirme suchen|Localizar telas
Check the picture|Comprobar imagen|Vérifier l’image|Bild prüfen|Verificar imagem
Show a number on each screen|Numerar las pantallas|Numéroter les écrans|Bildschirme nummerieren|Numerar telas
Hide the numbers|Ocultar números|Masquer les numéros|Nummern ausblenden|Ocultar números
Look again|Volver a buscar|Rechercher|Erneut suchen|Buscar de novo
Show test pattern|Mostrar patrón de prueba|Afficher la mire|Testbild anzeigen|Mostrar padrão de teste
The pictures look right|Las imágenes se ven bien|Valider les images|Bilder bestätigen|Confirmar imagens
Save layout|Guardar distribución|Enregistrer la disposition|Anordnung speichern|Salvar disposição
Save the show|Guardar presentación|Enregistrer le spectacle|Show speichern|Salvar apresentação
Switch to Sunday view|Vista de domingo|Vue du dimanche|Sonntagsansicht|Visão de domingo
Straighten…|Enderezar…|Redresser…|Ausrichten…|Alinhar…
Larger|Más grande|Plus grand|Größer|Maior
Back|Atrás|Retour|Zurück|Voltar
Assign each screen to the audience or stage.|Asigna cada pantalla al público o al escenario.|Affectez chaque écran au public ou à la scène.|Jeden Bildschirm dem Publikum oder der Bühne zuweisen.|Atribua cada tela ao público ou ao palco.
Stage shows the current and next words to the singers and speakers.|El escenario muestra el texto actual y el siguiente a los cantantes y oradores.|La scène affiche le texte actuel et le suivant aux chanteurs et aux intervenants.|Auf der Bühne sehen Sänger und Sprecher den aktuellen und den nächsten Text.|No palco, cantores e oradores veem o texto atual e o próximo.
Choose at least one screen for the audience or the stage.|Elige al menos una pantalla para el público o el escenario.|Sélectionnez au moins un écran pour le public ou la scène.|Mindestens einen Bildschirm für Publikum oder Bühne auswählen.|Escolha pelo menos uma tela para o público ou palco.
Check all four orange edges and the circle. Shrink the picture if any edge is missing.|Revisa los cuatro bordes naranjas y el círculo. Reduce la imagen si falta algún borde.|Vérifiez les quatre bords orange et le cercle. Réduisez l’image si un bord manque.|Alle vier orangefarbenen Ränder und den Kreis prüfen. Bei fehlenden Rändern das Bild verkleinern.|Confira as quatro bordas laranja e o círculo. Reduza a imagem se faltar uma borda.
Saving does not turn any screen on.|Al guardar no se encienden las pantallas.|L’enregistrement n’allume aucun écran.|Beim Speichern bleiben die Bildschirme aus.|Salvar não liga nenhuma tela.
Save the show to keep this layout.|Guarda la presentación para conservar esta distribución.|Enregistrez le spectacle pour conserver cette disposition.|Die Show speichern, um diese Anordnung zu behalten.|Salve a apresentação para manter esta disposição.
What screen {0} is for|Uso de la pantalla {0}|Rôle de l’écran {0}|Verwendung von Bildschirm {0}|Uso da tela {0}
Name for screen {0}|Nombre de pantalla {0}|Nom de l’écran {0}|Name für Bildschirm {0}|Nome da tela {0}
Picture size|Tamaño de la imagen|Taille de l’image|Bildgröße|Tamanho da imagem
Show the live program on the saved screens|Mostrar el programa en directo en las pantallas guardadas|Afficher le direct sur les écrans enregistrés|Liveprogramm auf den gespeicherten Bildschirmen zeigen|Mostrar o programa ao vivo nas telas salvas
Memory in use|Memoria en uso|Mémoire utilisée|Speichernutzung|Memória em uso
Make the picture smaller on {0} {1}|Reducir imagen en {0} {1}|Réduire l’image sur {0} {1}|Bild auf {0} {1} verkleinern|Reduzir imagem em {0} {1}
Make the picture larger on {0} {1}|Ampliar imagen en {0} {1}|Agrandir l’image sur {0} {1}|Bild auf {0} {1} vergrößern|Ampliar imagem em {0} {1}
Move the corners when the projector is at an angle|Ajusta las esquinas si el proyector está inclinado|Ajustez les coins si le projecteur est incliné|Bei schräg stehendem Projektor die Ecken anpassen|Ajuste os cantos se o projetor estiver inclinado
Projector position|Posición del proyector|Position du projecteur|Projektorposition|Posição do projetor
Whole picture|Imagen completa|Image entière|Gesamtes Bild|Imagem inteira
Left of two|Izquierda de dos|Gauche sur deux|Links von zwei|Esquerda de dois
Right of two|Derecha de dos|Droite sur deux|Rechts von zwei|Direita de dois
Left of three|Izquierda de tres|Gauche sur trois|Links von drei|Esquerda de três
Middle of three|Centro de tres|Milieu sur trois|Mitte von drei|Centro de três
Right of three|Derecha de tres|Droite sur trois|Rechts von drei|Direita de três
Band position|Posición de banda|Position de bande|Streifenposition|Posição da faixa
Overlap adjacent projectors by 10%. Keep text inside the visible band.|Superpón los proyectores contiguos un 10 %. Mantén el texto en la banda visible.|Superposez les projecteurs voisins de 10 %. Gardez le texte dans la bande visible.|Benachbarte Projektionen um 10 % überlappen. Text im sichtbaren Streifen halten.|Sobreponha as projeções em 10%. Mantenha o texto na faixa visível.
Color and gamma apply only to the audience program in SDR.|El color y la gamma solo se aplican al programa del público en SDR.|Les couleurs et le gamma concernent uniquement le programme public en SDR.|Farbe und Gamma gelten nur für das SDR-Publikumsbild.|Cor e gama se aplicam apenas ao programa do público em SDR.
Edge|Borde|Bord|Kante|Borda
Feather|Difuminado|Adoucissement|Weiche Kante|Suavização
Masks hide edges. Feathering softens them. Values are fractions of the screen.|Las máscaras ocultan bordes y el difuminado los suaviza. Los valores son fracciones de la pantalla.|Les masques cachent les bords et le fondu les adoucit. Les valeurs sont des fractions de l’écran.|Masken verdecken Kanten. Eine weiche Kante blendet sie aus. Werte als Bruchteile des Bildschirms.|Máscaras ocultam as bordas. A suavização as atenua. Os valores são frações da tela.
Horizontal|Horizontal|Horizontal|Horizontal|Horizontal
Vertical|Vertical|Vertical|Vertikal|Vertical
Top left|Superior izquierda|Haut gauche|Links oben|Superior esquerdo
Top right|Superior derecha|Haut droite|Rechts oben|Superior direito
Bottom left|Inferior izquierda|Bas gauche|Links unten|Inferior esquerdo
Bottom right|Inferior derecha|Bas droite|Rechts unten|Inferior direito
Bring the edges or corners back first.|Corrige primero los bordes o las esquinas.|Corrigez d’abord les bords ou les coins.|Zuerst Ränder oder Ecken zurücksetzen.|Ajuste primeiro as bordas ou os cantos.
Save draft calibration|Guardar calibración|Enregistrer le réglage|Kalibrierung speichern|Salvar calibração
Out point (seconds)|Salida (segundos)|Fin (secondes)|Ende (Sekunden)|Saída (segundos)
Leave blank to play to the end.|Deja en blanco para reproducir hasta el final.|Laissez vide pour lire jusqu’à la fin.|Leer lassen, um bis zum Ende abzuspielen.|Deixe em branco para reproduzir até o fim.
Speed (0.1–4)|Velocidad (0,1–4)|Vitesse (0,1–4)|Tempo (0,1–4)|Velocidade (0,1–4)
Plays (0 = unlimited)|Reproducciones (0 = sin límite)|Lectures (0 = illimité)|Wiederholungen (0 = unbegrenzt)|Reproduções (0 = ilimitado)
Enter a value from {0} to {1}.|Introduce un valor entre {0} y {1}.|Saisissez une valeur de {0} à {1}.|Einen Wert von {0} bis {1} eingeben.|Digite um valor entre {0} e {1}.
The out point must follow the in point.|El punto de salida debe ser posterior al de entrada.|La fin doit être après le début.|Das Ende muss nach dem Anfang liegen.|O ponto de saída deve vir depois da entrada.
Time (seconds)|Tiempo (segundos)|Temps (secondes)|Zeit (Sekunden)|Tempo (segundos)
Extend the clip to include the selected marker or remove it.|Ajusta el recorte para incluir el marcador seleccionado o elimínalo.|Ajustez les limites pour inclure le repère sélectionné ou supprimez-le.|Den Bereich auf die gewählte Marke erweitern oder die Marke entfernen.|Ajuste o corte para incluir o marcador selecionado ou remova-o.
Announcements keep the song and stage lyrics visible.|Los anuncios mantienen visibles la canción y la letra en el escenario.|Les annonces gardent les paroles visibles en salle et sur scène.|Bei Ankündigungen bleibt der Liedtext im Saal und auf der Bühne sichtbar.|Os anúncios mantêm a letra visível para o público e o palco.
Default layers|Capas predeterminadas|Calques par défaut|Standardebenen|Camadas padrão
Set up an audience screen to customize its layers, theme or mask.|Configura una pantalla para el público para personalizar sus capas, tema o máscara.|Configurez un écran public pour personnaliser ses calques, son thème ou son masque.|Für eigene Ebenen, Vorlagen oder Masken einen Publikumsbildschirm einrichten.|Configure uma tela do público para personalizar as camadas, o tema ou a máscara.
Save the draft, then take the look to update live outputs.|Guarda el borrador y aplica el aspecto para actualizar las salidas en directo.|Enregistrez le brouillon, puis appliquez l’apparence pour mettre à jour les sorties en direct.|Entwurf speichern und dann den Look für die Liveausgaben aufrufen.|Salve o rascunho e aplique o visual para atualizar as saídas ao vivo.
Choose separate layers for this screen.|Elige capas específicas para esta pantalla.|Choisissez des calques propres à cet écran.|Eigene Ebenen für diesen Bildschirm auswählen.|Escolha camadas próprias para esta tela.
Change the design of the same words on this screen.|Cambia el diseño del texto en esta pantalla.|Modifiez la présentation du texte sur cet écran.|Textgestaltung für diesen Bildschirm ändern.|Altere o estilo do texto nesta tela.
Only the part inside the mask stays visible.|Solo será visible la parte dentro de la máscara.|Seule la partie à l’intérieur du masque reste visible.|Nur das Innere der Maske bleibt sichtbar.|Somente a parte dentro da máscara fica visível.
CITP sends playlist names and pictures to the desk. Stop it before the service.|CITP envía nombres e imágenes de la lista a la mesa. Detén el envío antes del culto.|CITP envoie les noms et images de la liste à la console. Arrêtez l’envoi avant le culte.|CITP sendet Namen und Bilder der Liste ans Pult. Vor dem Gottesdienst ausschalten.|O CITP envia os nomes e imagens da lista à mesa. Pare antes do culto.
LTC reads timecode from the selected channel. Audio is never played or saved.|LTC lee el código de tiempo del canal elegido. El audio no se reproduce ni se guarda.|Le LTC lit le code temporel du canal choisi. Le son n’est ni joué ni enregistré.|LTC liest den Zeitcode vom gewählten Kanal. Audio wird weder abgespielt noch gespeichert.|LTC lê o código de tempo do canal selecionado. O áudio não é reproduzido nem salvo.
No MIDI output found. Connect one and reopen this window.|No hay salida MIDI. Conecta una y abre esta ventana de nuevo.|Aucune sortie MIDI. Connectez-en une et rouvrez cette fenêtre.|Kein MIDI-Ausgang. Gerät anschließen und dieses Fenster erneut öffnen.|Nenhuma saída MIDI encontrada. Conecte uma e reabra esta janela.
No audio inputs found.|No se encontraron entradas de audio.|Aucune entrée audio détectée.|Keine Audioeingänge gefunden.|Nenhuma entrada de áudio encontrada.
Saved presets|Ajustes guardados|Préréglages enregistrés|Gespeicherte Vorgaben|Predefinições salvas
Protocol|Protocolo|Protocole|Protokoll|Protocolo
Disarm outputs|Desarmar salidas|Désarmer les sorties|Ausgänge sperren|Desarmar saídas
Arm outputs…|Armar salidas…|Armer les sorties…|Ausgänge freigeben…|Armar saídas…
Device outputs armed|Salidas de dispositivos armadas|Sorties des appareils armées|Geräteausgänge freigegeben|Saídas de dispositivos armadas
Device outputs disarmed|Salidas de dispositivos desarmadas|Sorties des appareils désarmées|Geräteausgänge gesperrt|Saídas de dispositivos desarmadas
Commands can control equipment on this computer or a private network, over serial or MIDI.|Los comandos pueden controlar equipos locales o de la red privada por puerto serie o MIDI.|Les commandes peuvent contrôler des appareils sur cet ordinateur, sur un réseau privé, par port série ou MIDI.|Befehle steuern lokale Geräte oder Geräte im privaten Netzwerk, über serielle Anschlüsse oder MIDI.|Os comandos podem controlar dispositivos neste computador, na rede privada, por porta serial ou MIDI.
MIDI output name|Nombre de salida MIDI|Nom de la sortie MIDI|MIDI-Ausgangsname|Nome da saída MIDI
Serial port settings|Ajustes de puerto serie|Paramètres du port série|Serielle Schnittstelle|Configuração da porta serial
IP address|Dirección IP|Adresse IP|IP-Adresse|Endereço IP
Preview is silent. Choose this input separately for each recording or stream.|La vista previa es silenciosa. Elige la entrada para cada grabación o transmisión.|L’aperçu est silencieux. Sélectionnez cette entrée pour chaque enregistrement ou diffusion.|Die Vorschau ist stumm. Eingang für jede Aufnahme oder Übertragung separat auswählen.|A prévia é silenciosa. Escolha a entrada para cada gravação ou transmissão.
Capture gain|Ganancia de captura|Gain de capture|Aufnahmepegel|Ganho de captura
Sound delay|Retardo del sonido|Retard du son|Tonverzögerung|Atraso do som
Raise it if recordings and streams have the sound before the picture.|Auméntalo si en grabaciones y transmisiones el sonido llega antes que la imagen.|Augmentez-le si le son précède l’image dans les enregistrements et les diffusions.|Erhöhen, wenn in Aufnahmen und Streams der Ton vor dem Bild kommt.|Aumente se, nas gravações e transmissões, o som vier antes da imagem.
Input muted by operator|Entrada silenciada por el operador|Entrée coupée par l’opérateur|Eingang vom Bediener stummgeschaltet|Entrada silenciada pelo operador
Left peak before mute|Pico izquierdo antes de silenciar|Crête gauche avant coupure|Pegel links vor Stummschaltung|Pico esquerdo antes de silenciar
Right peak before mute|Pico derecho antes de silenciar|Crête droite avant coupure|Pegel rechts vor Stummschaltung|Pico direito antes de silenciar
Local input|Entrada local|Entrée locale|Lokaler Eingang|Entrada local
Audio input off|Entrada de audio apagada|Entrée audio désactivée|Audioeingang aus|Entrada de áudio desligada
Audio input disconnected|Entrada de audio desconectada|Entrée audio déconnectée|Audioeingang getrennt|Entrada de áudio desconectada
Synthetic audio preview starting|Iniciando prueba de audio sintético|Démarrage du test audio synthétique|Synthetischer Audiotest startet|Iniciando teste de áudio sintético
Opening explicitly selected audio input|Abriendo la entrada de audio elegida|Ouverture de l’entrée audio choisie|Gewählter Audioeingang wird geöffnet|Abrindo a entrada de áudio escolhida
Synthetic audio active (not played locally)|Prueba activa sin reproducción local|Test actif sans lecture locale|Audiotest aktiv ohne lokale Wiedergabe|Teste ativo sem reprodução local
Local input active (not played locally)|Entrada activa sin reproducción local|Entrée active sans lecture locale|Eingang aktiv ohne lokale Wiedergabe|Entrada ativa sem reprodução local
Enabled for capture|Habilitada para captura|Activée pour la capture|Zur Aufnahme aktiviert|Ativada para captura
Changes affect live playback immediately and last for this session.|Los cambios se aplican en directo y duran esta sesión.|Les modifications s’appliquent immédiatement au direct et durent pendant cette session.|Änderungen wirken sofort auf die Livewiedergabe und gelten für diese Sitzung.|As alterações afetam a reprodução ao vivo imediatamente e valem para esta sessão.
Volume|Volumen|Volume|Lautstärke|Volume
Video audio stays on the default device.|El audio de vídeo usa el dispositivo predeterminado.|Le son des vidéos utilise le périphérique par défaut.|Videoton bleibt auf dem Standardgerät.|O áudio do vídeo continua no dispositivo padrão.
Routes direct audio and playlists for this session. Video audio stays on the default device.|Dirige el audio directo y las listas durante esta sesión. El audio de vídeo usa el dispositivo predeterminado.|Route le son direct et les listes pour cette session. Le son des vidéos utilise la sortie par défaut.|Leitet direktes Audio und Listen für diese Sitzung um. Videoton bleibt auf dem Standardgerät.|Direciona áudio direto e listas nesta sessão. O áudio dos vídeos continua no dispositivo padrão.
No audio outputs found.|No hay salidas de audio.|Aucune sortie audio détectée.|Keine Audioausgänge gefunden.|Nenhuma saída de áudio encontrada.
Check the speakers and clip timing during rehearsal. A failed output stays muted.|Comprueba los altavoces y la sincronización en el ensayo. Si falla la salida, queda en silencio.|Vérifiez les haut-parleurs et le timing en répétition. En cas de panne, la sortie reste muette.|Lautsprecher und Timing bei der Probe prüfen. Ein ausgefallener Ausgang bleibt stumm.|Verifique os alto-falantes e a sincronização no ensaio. Uma saída com falha fica sem som.
Camera|Cámara|Caméra|Kamera|Câmera
No cameras found.|No se encontraron cámaras.|Aucune caméra trouvée.|Keine Kameras gefunden.|Nenhuma câmera encontrada.
Starting a preview replaces the current input. The camera captures video only.|La vista previa reemplaza la entrada actual. La cámara solo captura vídeo.|L’aperçu remplace l’entrée actuelle. La caméra capte uniquement la vidéo.|Die Vorschau ersetzt den aktuellen Eingang. Die Kamera nimmt nur Video auf.|A prévia substitui a entrada atual. A câmera captura apenas vídeo.
Closing stops a preview. Live video continues until you clear the input.|Al cerrar se detiene la vista previa. El vídeo en directo continúa hasta desactivar la entrada.|La fermeture arrête l’aperçu. La vidéo en direct continue jusqu’à la désactivation de l’entrée.|Schließen beendet die Vorschau. Livevideo läuft bis zum Löschen des Eingangs weiter.|Fechar interrompe a prévia. O vídeo ao vivo continua até limpar a entrada.
Source URL|URL de origen|URL source|Quell-URL|URL de origem
Starting a preview replaces the current input. Video only. Credentials stay in this session.|La vista previa reemplaza la entrada actual. Solo vídeo. Las credenciales duran esta sesión.|L’aperçu remplace l’entrée actuelle. Vidéo seule. Les identifiants restent dans la session.|Die Vorschau ersetzt den aktuellen Eingang. Nur Video. Anmeldedaten gelten für diese Sitzung.|A prévia substitui a entrada atual. Somente vídeo. Credenciais válidas nesta sessão.
Use a local or private IPv4 address and port. Public and wildcard addresses are blocked.|Usa una dirección IPv4 local o privada y un puerto. Se bloquean las direcciones públicas y comodines.|Utilisez une adresse IPv4 locale ou privée et un port. Les adresses publiques et génériques sont bloquées.|Lokale oder private IPv4-Adresse mit Port verwenden. Öffentliche und Platzhalteradressen sind gesperrt.|Use endereço IPv4 local ou privado e porta. Endereços públicos ou curinga são bloqueados.
The destination may be public. RTMP is unencrypted. Use RTMPS for privacy.|El destino puede ser público. RTMP no está cifrado. Usa RTMPS para mayor privacidad.|La destination peut être publique. RTMP est en clair. Utilisez RTMPS pour protéger la connexion.|Das Ziel kann öffentlich sein. RTMP ist unverschlüsselt. Für eine geschützte Verbindung RTMPS verwenden.|O destino pode ser público. RTMP não é criptografado. Use RTMPS para maior privacidade.
Presenter audio only (experimental)|Solo audio de Presenter (experimental)|Audio de Presenter seul (expérimental)|Nur Presenter-Audio (experimentell)|Somente áudio do Presenter (experimental)
Include enabled local audio input|Incluir entrada de audio local activa|Inclure l’entrée audio locale activée|Aktivierten lokalen Audioeingang einbinden|Incluir entrada de áudio local ativada
No audio selected. The stream will be silent.|Sin audio seleccionado. La transmisión será silenciosa.|Aucun son sélectionné. La diffusion sera muette.|Kein Ton ausgewählt. Der Stream bleibt stumm.|Nenhum áudio selecionado. A transmissão será silenciosa.
A capture or encoder failure stops the stream. Reconnect manually.|Un error de captura o codificación detiene la emisión. Vuelve a conectar manualmente.|Une panne de capture ou de codage arrête la diffusion. Reconnectez-vous manuellement.|Bei Aufnahme- oder Encoderfehlern stoppt der Stream. Manuell neu verbinden.|Falhas de captura ou codificação interrompem a transmissão. Reconecte manualmente.
Sound effects|Efectos de sonido|Effets sonores|Soundeffekte|Efeitos sonoros
Play effects over the current music.|Reproducir efectos sobre la música actual.|Jouer les effets par-dessus la musique.|Effekte über die laufende Musik spielen.|Reproduzir efeitos sobre a música atual.
Follow a folder|Seguir una carpeta|Suivre un dossier|Ordner folgen|Seguir uma pasta
Media type|Tipo de medio|Type de média|Medientyp|Tipo de mídia
Remove the items or create a new playlist before following a folder.|Quita los elementos o crea una lista nueva antes de seguir una carpeta.|Retirez les éléments ou créez une liste avant de suivre un dossier.|Vor der Ordnerauswahl Einträge entfernen oder eine neue Liste erstellen.|Remova os itens ou crie uma lista antes de seguir uma pasta.
The folder is read in name order when playback starts.|La carpeta se lee por nombre al iniciar la reproducción.|Le dossier est lu par nom au début de la lecture.|Der Ordner wird beim Start nach Namen gelesen.|A pasta é lida por nome no início da reprodução.
Import matching media or choose a folder.|Importa medios de este tipo o elige una carpeta.|Importez des médias de ce type ou choisissez un dossier.|Passende Medien importieren oder einen Ordner wählen.|Importe mídia compatível ou escolha uma pasta.
Search folders stay on this computer. Scanning never moves or deletes files.|Las carpetas de búsqueda se guardan en este equipo. La búsqueda no mueve ni elimina archivos.|Les dossiers de recherche restent sur cet ordinateur. L’analyse ne déplace ni ne supprime de fichiers.|Suchordner bleiben auf diesem Rechner. Die Suche verschiebt oder löscht keine Dateien.|As pastas de pesquisa ficam neste computador. A busca não move nem exclui arquivos.
Add a local folder to find media.|Añade una carpeta local para buscar medios.|Ajoutez un dossier local pour trouver des médias.|Lokalen Ordner für die Mediensuche hinzufügen.|Adicione uma pasta local para buscar mídia.
{0} supported files found|{0} archivos compatibles encontrados|{0} fichiers compatibles trouvés|{0} unterstützte Dateien gefunden|{0} arquivos compatíveis encontrados
Scan limit reached.|Se alcanzó el límite de búsqueda.|Limite de recherche atteinte.|Suchlimit erreicht.|Limite de busca atingido.
MIDI input armed|Entrada MIDI armada|Entrée MIDI armée|MIDI-Eingang aktiviert|Entrada MIDI armada
MIDI mappings|Asignaciones MIDI|Affectations MIDI|MIDI-Zuordnungen|Mapeamentos MIDI
A missing or discontinuous timecode signal pauses the timeline.|La línea de tiempo se pausa si el código de tiempo falta o salta.|La chronologie se met en pause si le code temporel manque ou saute.|Bei fehlendem oder springendem Zeitcode pausiert die Zeitleiste.|A linha do tempo pausa se o código de tempo faltar ou saltar.
Note|Nota|Note|Note|Nota
Choose a macro first.|Elige primero una macro.|Choisissez d’abord une macro.|Zuerst ein Makro wählen.|Escolha uma macro primeiro.
Add a marker to run a macro during playback.|Añade un marcador para ejecutar una macro durante la reproducción.|Ajoutez un repère pour lancer une macro pendant la lecture.|Eine Marke einfügen, um während der Wiedergabe ein Makro auszuführen.|Adicione um marcador para executar uma macro durante a reprodução.
Choose New look before changing its name. Existing cues keep their look.|Elige Nuevo aspecto antes de cambiar el nombre. Las señales guardan su aspecto.|Choisissez Nouvelle apparence avant de la renommer. Les repères gardent leur apparence.|Vor dem Umbenennen einen neuen Look wählen. Bestehende Cues behalten ihren Look.|Escolha Novo visual antes de renomear. As deixas mantêm o visual.
Timecode|Código de tiempo|Code temporel|Zeitcode|Código de tempo
Blackout|Apagón|Noir|Schwarzbild|Tela preta
Connection|Conexión|Connexion|Verbindung|Conexão
Publish URL|URL de publicación|URL de diffusion|Sende-URL|URL de publicação
Endpoint and key are never saved or logged.|El destino y la clave no se guardan ni registran.|L’adresse et la clé ne sont ni enregistrées ni journalisées.|Adresse und Schlüssel werden weder gespeichert noch protokolliert.|O destino e a chave não são salvos nem registrados.
Excludes microphone and desktop audio.|Excluye el micrófono y el audio del escritorio.|Exclut le micro et le son du bureau.|Ohne Mikrofon und Desktopton.|Exclui o microfone e o áudio da área de trabalho.
Preview the input and enable it for capture first.|Primero prueba la entrada y actívala para captura.|Vérifiez l’entrée et activez-la pour la capture.|Zuerst Eingang prüfen und für die Aufnahme aktivieren.|Teste a entrada e ative a captura primeiro.
Close the active outputs before testing. A test picture could cover the live program.|Cierra las salidas activas antes de probar. Una imagen de prueba podría cubrir el programa en directo.|Fermez les sorties actives avant le test. La mire pourrait masquer le direct.|Vor dem Test die aktiven Ausgänge schließen. Das Testbild könnte das Liveprogramm verdecken.|Feche as saídas ativas antes do teste. A imagem de teste pode cobrir o programa ao vivo.
Only the operator screen is connected|Solo está conectada la pantalla del operador|Seul l’écran de régie est connecté|Nur der Bedienbildschirm ist angeschlossen|Só a tela do operador está conectada
Connect and power on the display. In display settings, extend the desktop to that screen.|Conecta y enciende la pantalla. En la configuración de pantalla, extiende el escritorio a esa pantalla.|Branchez et allumez l’écran. Dans les réglages d’affichage, étendez le bureau à cet écran.|Bildschirm verbinden und einschalten. In den Anzeigeeinstellungen den Desktop auf diesen Bildschirm erweitern.|Conecte e ligue a tela. Nas configurações de exibição, estenda a área de trabalho até ela.
Disable disconnected screens|Desactivar pantallas desconectadas|Désactiver les écrans déconnectés|Getrennte Bildschirme deaktivieren|Desativar telas desconectadas
Open Windows display settings|Abrir configuración de pantalla de Windows|Ouvrir les paramètres d’affichage Windows|Windows-Anzeigeeinstellungen öffnen|Abrir configurações de tela do Windows
Still only one screen. Check the cable, power and input.|Solo hay una pantalla. Revisa el cable, la alimentación y la entrada.|Toujours un seul écran. Vérifiez le câble, l’alimentation et l’entrée.|Weiterhin nur ein Bildschirm. Kabel, Strom und Eingang prüfen.|Ainda há só uma tela. Confira o cabo, a energia e a entrada.
Close open screens|Cerrar pantallas abiertas|Fermer les écrans ouverts|Offene Bildschirme schließen|Fechar telas abertas
Input peak Left|Pico izquierdo|Crête gauche|Spitze links|Pico esquerdo
Input peak Right|Pico derecho|Crête droite|Spitze rechts|Pico direito
Keep enabled for capture|Mantener activa para captura|Garder active pour la capture|Für Aufnahme aktiviert lassen|Manter ativada para captura
Start selected preview|Iniciar vista previa|Démarrer l’aperçu|Vorschau starten|Iniciar prévia
Synthetic meter test|Prueba de nivel simulada|Test du niveau simulé|Pegeltest mit Testsignal|Teste de nível simulado
Synthetic test pattern|Patrón de prueba|Mire de test|Testbild|Padrão de teste
Mirror horizontally|Reflejar horizontalmente|Miroir horizontal|Horizontal spiegeln|Espelhar na horizontal
Mirror vertically|Reflejar verticalmente|Miroir vertical|Vertikal spiegeln|Espelhar na vertical
Save destination|Guardar destino|Enregistrer la destination|Ziel speichern|Salvar destino
Preview packet (do not send)|Previsualizar sin enviar|Aperçu sans envoi|Paketvorschau ohne Senden|Prévia sem enviar
Allow only this desk address (optional)|Aceptar solo esta mesa (opcional)|Limiter à cette adresse de console (facultatif)|Nur diese Pultadresse zulassen (optional)|Permitir apenas este endereço de mesa (opcional)
Channels|Canales|Canaux|Kanäle|Canais
Universe|Universo|Univers|Universum|Universo
Media pictures on the desk|Imágenes en la mesa|Images sur la console|Medienbilder am Pult|Imagens na mesa
The timeline pauses if the timecode stops or jumps. Taking a slide by hand also stops following.|La línea de tiempo se pausa si el código se detiene o salta. Lanzar una diapositiva a mano también detiene el seguimiento.|La chronologie se met en pause si le code s’arrête ou saute. Une projection manuelle arrête aussi le suivi.|Bei stehendem oder springendem Zeitcode pausiert die Zeitleiste. Manueller Folienaufruf beendet das Folgen.|A linha do tempo pausa se o código parar ou saltar. Mostrar um slide manualmente interrompe o acompanhamento.
Timeline follows this|Sincronizar línea de tiempo|Synchroniser la chronologie|Zeitleiste synchronisieren|Sincronizar linha do tempo
Turning on only learns where the faders are. A slide is taken when a channel changes after that.|Al activarse, se leen los faders. Los cambios posteriores de canal activan las diapositivas.|L’activation lit les curseurs. Les changements de canaux suivants déclenchent les diapositives.|Beim Aktivieren werden die Regler gelesen. Erst spätere Kanaländerungen lösen Folien aus.|Ao ativar, os faders são lidos. Mudanças de canal posteriores acionam os slides.
Save look (draft)|Guardar aspecto (borrador)|Enregistrer l’apparence (brouillon)|Look als Entwurf speichern|Salvar visual (rascunho)
In point (seconds)|Entrada (segundos)|Début (secondes)|Anfang (Sekunden)|Entrada (segundos)
Fade in (seconds)|Fundido de entrada (s)|Fondu d’entrée (s)|Einblenden (Sekunden)|Entrada gradual (s)
Fade out (seconds)|Fundido de salida (s)|Fondu de sortie (s)|Ausblenden (Sekunden)|Saída gradual (s)
Image / video scaling|Escala de imagen y vídeo|Échelle des images et vidéos|Bild- und Videoskalierung|Escala de imagem e vídeo
Playback action markers|Marcadores de acciones|Repères d’action|Aktionsmarken|Marcadores de ação
New playlist|Nueva lista|Nouvelle liste|Neue Wiedergabeliste|Nova lista
Repeat entire playlist|Repetir la lista completa|Répéter toute la liste|Ganze Liste wiederholen|Repetir toda a lista
Shuffle|Aleatorio|Aléatoire|Zufällig|Aleatório
Enabled for search|Incluir en la búsqueda|Inclure dans la recherche|In Suche einbeziehen|Incluir na busca
Filter discovered filenames|Filtrar nombres de archivo|Filtrer les noms des fichiers|Dateinamen filtern|Filtrar nomes dos arquivos
Include subfolders (max depth 5)|Incluir subcarpetas (5 niveles)|Inclure les sous-dossiers (5 niveaux)|Unterordner einbeziehen (5 Ebenen)|Incluir subpastas (5 níveis)
Save search folders|Guardar carpetas|Enregistrer les dossiers|Suchordner speichern|Salvar pastas de busca
Scan enabled folders|Explorar carpetas activas|Analyser les dossiers actifs|Aktive Ordner durchsuchen|Verificar pastas ativas
Add/replace mapping|Añadir o cambiar asignación|Ajouter ou remplacer l’affectation|Zuordnung hinzufügen oder ändern|Adicionar ou alterar mapeamento
Channel (1–16)|Canal (1–16)|Canal (1–16)|Kanal (1–16)|Canal (1–16)
Note (0–127)|Nota (0–127)|Note (0–127)|Note (0–127)|Nota (0–127)
Chase active timeline from latest MTC time|Sincronizar línea activa con MTC|Synchroniser la chronologie active avec le MTC|Aktive Zeitleiste an MTC koppeln|Sincronizar linha do tempo com MTC
Open MIDI input (session only)|Abrir entrada MIDI para esta sesión|Ouvrir l’entrée MIDI pour cette session|MIDI-Eingang für die Sitzung öffnen|Abrir entrada MIDI nesta sessão
Remove mapping|Quitar asignación|Retirer l’affectation|Zuordnung entfernen|Remover mapeamento
Save draft mappings|Guardar asignaciones|Enregistrer les affectations|Zuordnungen speichern|Salvar mapeamentos
Check the signal at each display.|Comprueba la señal en cada pantalla.|Vérifiez le signal sur chaque écran.|Signal an jedem Bildschirm prüfen.|Confira o sinal em cada tela.
Next screens|Pantallas siguientes|Écrans suivants|Nächste Bildschirme|Próximas telas
Previous screens|Pantallas anteriores|Écrans précédents|Vorherige Bildschirme|Telas anteriores
Start with a shape|Empezar con una forma|Commencer par une forme|Mit einer Form beginnen|Começar com uma forma
Output to stream|Salida que se va a emitir|Sortie à diffuser|Stream-Ausgang|Saída para transmissão
RTMP / RTMPS URL and stream key (session only)|URL RTMP / RTMPS y clave de transmisión (solo esta sesión)|URL RTMP / RTMPS et clé de diffusion (cette session)|RTMP- / RTMPS-URL und Streamschlüssel (nur diese Sitzung)|URL RTMP / RTMPS e chave de transmissão (só nesta sessão)
""";
}
