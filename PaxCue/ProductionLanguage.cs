namespace PresenterStudio;

public partial class MainWindow{
 const string ProductionPhrases="""
No frames were recorded. The destination was left unchanged.|No se grabó ningún fotograma. El destino no cambió.|Aucune image enregistrée. La destination est inchangée.|Es wurden keine Bilder aufgenommen. Die Zieldatei blieb unverändert.|Nenhum quadro foi gravado. O destino não mudou.
Stop automation and disarm device cues before importing. Your place is unchanged.|Detén la automatización y desactiva las órdenes a dispositivos antes de importar. Se conserva tu posición.|Arrêtez les automatismes et désarmez les commandes des appareils avant l’importation. Votre position reste inchangée.|Vor dem Import die Automatisierung stoppen und Gerätebefehle deaktivieren. Die Position bleibt erhalten.|Pare a automação e desarme os comandos de dispositivos antes de importar. Sua posição foi mantida.
Import PDF as slides|Importar PDF como diapositivas|Importer un PDF en diapositives|PDF als Folien importieren|Importar PDF como slides
PDF document|Documento PDF|Document PDF|PDF-Dokument|Documento PDF
Finish live output and active automation before PDF conversion.|Detén las salidas en directo y la automatización antes de convertir un PDF.|Arrêtez la diffusion et les automatismes avant de convertir un PDF.|Vor der PDF-Konvertierung die Liveausgabe und aktive Automatisierung beenden.|Pare a saída ao vivo e a automação antes de converter um PDF.
Each page becomes a fitted image. Text stays in the image. Live output stays unchanged.|Cada página se ajusta como imagen. El texto queda en la imagen. La salida en directo no cambia.|Chaque page devient une image ajustée. Le texte reste dans l’image. La diffusion reste inchangée.|Jede Seite wird als eingepasstes Bild mit festem Text importiert. Die Liveausgabe bleibt unverändert.|Cada página vira uma imagem ajustada com o texto incorporado. A saída ao vivo não muda.
Preparing PDF.|Preparando el PDF.|Préparation du PDF.|PDF wird vorbereitet.|Preparando o PDF.
Cancelling conversion.|Cancelando la conversión.|Annulation de la conversion.|Konvertierung wird abgebrochen.|Cancelando a conversão.
PDF import cancelled.|Importación de PDF cancelada.|Importation PDF annulée.|PDF-Import abgebrochen.|Importação de PDF cancelada.
Imported {0} PDF pages. Live output unchanged.|Se importaron {0} páginas de PDF. La salida en directo no cambió.|{0} pages PDF importées. Diffusion inchangée.|{0} PDF-Seiten importiert. Liveausgabe unverändert.|{0} páginas de PDF importadas. Saída ao vivo inalterada.
PDF import failed|Error al importar el PDF|Échec de l’importation PDF|PDF-Import fehlgeschlagen|Falha na importação do PDF
PDF must contain 1-200 pages.|El PDF debe tener de 1 a 200 páginas.|Le PDF doit contenir de 1 à 200 pages.|Die PDF muss 1 bis 200 Seiten enthalten.|O PDF deve ter entre 1 e 200 páginas.
Choose a local PDF under 100 MB.|Elige un PDF local de menos de 100 MB.|Choisissez un PDF local de moins de 100 Mo.|Lokale PDF unter 100 MB auswählen.|Escolha um PDF local com menos de 100 MB.
PDF renderer rejected this document (encrypted, malformed or unsupported PDF).|El lector rechazó el PDF. Puede estar cifrado, dañado o ser incompatible.|Le lecteur a refusé le PDF. Il est peut-être chiffré, endommagé ou incompatible.|PDF nicht lesbar. Sie ist möglicherweise verschlüsselt, beschädigt oder nicht unterstützt.|O leitor recusou o PDF. Ele pode estar criptografado, corrompido ou ser incompatível.
The PDF renderer timed out.|El lector de PDF tardó demasiado.|Le lecteur PDF a dépassé le délai.|Zeitüberschreitung beim Lesen der PDF.|O leitor de PDF excedeu o tempo limite.
Audience program|Programa del público|Programme public|Publikumsbild|Programa do público
Stage confidence (may contain private notes)|Monitor de escenario (puede incluir notas privadas)|Retour scène (notes privées possibles)|Bühnenmonitor (kann private Notizen zeigen)|Retorno de palco (pode incluir notas privadas)
Private stage|Escenario privado|Scène privée|Private Bühne|Palco privado
Output changed. Review the destination before starting capture.|La salida cambió. Revisa el destino antes de capturar.|La sortie a changé. Vérifiez la destination avant la capture.|Ausgabe geändert. Vor der Aufnahme das Ziel prüfen.|A saída mudou. Confira o destino antes da captura.
This slide asks to start recording. Allow it first in Media > Recording and streaming from slides.|Esta diapositiva solicita grabar. Da permiso primero en Medios > Grabación y transmisión desde diapositivas.|Cette diapositive demande un enregistrement. Autorisez-le dans Médias > Enregistrement et diffusion depuis les diapositives.|Diese Folie fordert eine Aufnahme an. Zuerst unter Medien > Aufnahme und Streaming über Folien erlauben.|Este slide pede para gravar. Autorize antes em Mídia > Gravação e transmissão por slides.
This slide asks to start the stream. Allow it first in Media > Recording and streaming from slides.|Esta diapositiva solicita transmitir. Da permiso primero en Medios > Grabación y transmisión desde diapositivas.|Cette diapositive demande une diffusion. Autorisez-la dans Médias > Enregistrement et diffusion depuis les diapositives.|Diese Folie fordert einen Stream an. Zuerst unter Medien > Aufnahme und Streaming über Folien erlauben.|Este slide pede para transmitir. Autorize antes em Mídia > Gravação e transmissão por slides.
Recording folder is unavailable. Choose it again.|La carpeta de grabación no está disponible. Elígela de nuevo.|Le dossier d’enregistrement est indisponible. Sélectionnez-le à nouveau.|Aufnahmeordner nicht verfügbar. Bitte erneut wählen.|Pasta de gravação indisponível. Selecione novamente.
Choose a different recording folder.|Elige otra carpeta de grabación.|Choisissez un autre dossier d’enregistrement.|Einen anderen Aufnahmeordner wählen.|Escolha outra pasta de gravação.
Allow cues to start capture for this workspace only. Revoking permission cancels pending starts. It leaves active sessions running.|Permite capturas solo en este espacio. Revocar el permiso cancela los inicios pendientes y mantiene las sesiones activas.|Autorisez la capture dans cet espace uniquement. La révocation annule les démarrages en attente et laisse les sessions en cours actives.|Aufnahme nur für diesen Arbeitsbereich erlauben. Widerruf bricht ausstehende Starts ab. Laufende Sitzungen bleiben aktiv.|Autorize a captura só neste espaço. Revogar cancela inícios pendentes e mantém as sessões ativas.
Recording output|Salida de grabación|Sortie à enregistrer|Aufnahmeausgabe|Saída de gravação
Include PaxCue's sound|Incluir sonido de PaxCue|Inclure le son de PaxCue|Ton von PaxCue einschließen|Incluir som do PaxCue
Slides cannot start a recording.|Las diapositivas no pueden iniciar una grabación.|Les diapositives ne peuvent pas lancer d’enregistrement.|Folien können keine Aufnahme starten.|Os slides não podem iniciar gravações.
Recording allowed|Grabación permitida|Enregistrement autorisé|Aufnahme erlaubt|Gravação permitida
To allow streaming, set up a stream and choose Keep ready for slides.|Configura la transmisión y elige Mantener lista para diapositivas.|Configurez une diffusion et choisissez Garder prête pour les diapositives.|Stream einrichten und Für Folien bereithalten wählen.|Configure a transmissão e escolha Manter pronta para slides.
Where should recordings go?|¿Dónde se guardan las grabaciones?|Où conserver les enregistrements ?|Wo sollen Aufnahmen gespeichert werden?|Onde salvar as gravações?
Recording quality and output|Calidad y salida de grabación|Qualité et sortie d’enregistrement|Aufnahmequalität und Ausgabe|Qualidade e saída da gravação
Streaming off|Transmisión inactiva|Diffusion arrêtée|Stream aus|Transmissão desligada
Audience blackout|Público en negro|Noir public|Publikum schwarz|Público em preto
Captured audio|Audio capturado|Audio capturé|Aufnahmeton|Áudio capturado
Cue permissions|Permisos de señales|Autorisations des repères|Freigaben für Cues|Permissões de deixas
Cues can start capture|Las señales pueden iniciar la captura|Les repères peuvent lancer la capture|Cues dürfen die Aufnahme starten|As deixas podem iniciar a captura
Cues cannot start capture|Las señales no pueden iniciar la captura|Les repères ne peuvent pas lancer la capture|Cues dürfen keine Aufnahme starten|As deixas não podem iniciar a captura
Disarmed|Desactivado|Désarmé|Deaktiviert|Desativado
Draft|Borrador|Brouillon|Entwurf|Rascunho
Includes private stage output|Incluye la salida privada de escenario|Inclut le retour scène privé|Enthält private Bühnenausgabe|Inclui a saída privada de palco
Interface delay|Retardo de interfaz|Retard de l’interface|Oberflächenverzögerung|Atraso da interface
Local readings only. Check the projector and stream receiver separately.|Datos locales. Comprueba aparte el proyector y el receptor de la transmisión.|Mesures locales. Vérifiez séparément le projecteur et la réception du flux.|Lokale Messwerte. Projektor und Streamempfang separat prüfen.|Dados locais. Confira o projetor e a recepção da transmissão separadamente.
Local recording and stream audio queues|Colas locales de audio de grabación y transmisión|Files audio locales d’enregistrement et de diffusion|Lokaler Audiopuffer für Aufnahme und Stream|Filas de áudio locais de gravação e transmissão
Measuring…|Midiendo…|Mesure…|Messung läuft…|Medindo…
Media decoders|Decodificadores|Décodeurs multimédias|Mediendecoder|Decodificadores
No decoder errors|Sin errores de decodificación|Aucune erreur de décodage|Keine Decoderfehler|Sem erros de decodificação
No encoder running|Ningún codificador activo|Aucun encodeur actif|Kein Encoder aktiv|Nenhum codificador ativo
No local alerts|Sin alertas locales|Aucune alerte locale|Keine lokalen Warnungen|Sem alertas locais
No outputs open|Sin salidas abiertas|Aucune sortie ouverte|Keine Ausgaben geöffnet|Nenhuma saída aberta
No unsaved workspace changes|Sin cambios pendientes|Toutes les modifications sont enregistrées|Alle Änderungen gespeichert|Todas as alterações salvas
Outputs|Salidas|Sorties|Ausgaben|Saídas
Physical|Físicas|Physiques|Physisch|Físicas
Picture off|Imagen apagada|Image coupée|Bild aus|Imagem desligada
REC + STREAM|GRAB + DIRECTO|ENR + DIRECT|REC + STREAM|GRAV + AO VIVO
Recent delay and peak since reset|Retardo reciente y máximo desde el reinicio|Retard récent et pic depuis la remise à zéro|Aktuelle Verzögerung und Spitze seit Rücksetzung|Atraso recente e pico desde a redefinição
Recording|Grabación|Enregistrement|Aufnahme|Gravação
Recovery copy current|Copia de recuperación actual|Copie de secours à jour|Sicherung aktuell|Cópia de recuperação atual
Recovery copy pending|Copia de recuperación pendiente|Copie de secours en attente|Sicherung ausstehend|Cópia de recuperação pendente
Recovery inactive|Recuperación inactiva|Récupération inactive|Sicherung inaktiv|Recuperação inativa
Recovery write failed|No se pudo guardar la recuperación|Échec de la copie de secours|Sicherung fehlgeschlagen|Falha ao gravar a cópia
Review recovery drafts|Revisar borradores|Voir les brouillons de secours|Sicherungen prüfen|Revisar rascunhos
Review these items|Revisar estos elementos|Points à vérifier|Diese Punkte prüfen|Itens para revisar
Save a separate copy now.|Guarda otra copia ahora.|Enregistrez une copie séparée maintenant.|Jetzt separate Kopie speichern.|Salve uma cópia separada agora.
Saved|Guardado|Enregistré|Gespeichert|Salvo
Starting|Iniciando|Démarrage|Startet|Iniciando
Unsaved changes|Cambios sin guardar|Modifications non enregistrées|Ungespeicherte Änderungen|Alterações não salvas
Windowed|En ventana|Fenêtrées|Fenster|Em janela
Writing recovery copy…|Guardando copia de recuperación…|Copie de secours en cours…|Sicherung läuft…|Gravando cópia de recuperação…
Check status|Revisar estado|Vérifier l’état|Status prüfen|Verificar estado
audio|audio|audio|Audio|áudio
behind|de retraso|de retard|verspätet|em atraso
dropped|descartados|perdues|verworfen|descartados
effects|efectos|effets|Effekte|efeitos
encoded|codificados|encodées|codiert|codificados
frames|fotogramas|images|Bilder|quadros
missing|faltantes|manquantes|fehlend|ausentes
peak|máximo|pic|Spitze|pico
queued|en cola|en attente|in Warteschlange|na fila
video|vídeo|vidéo|Video|vídeo
This output is already open. Close it before applying new settings.|Esta salida ya está abierta. Ciérrala antes de aplicar nuevos ajustes.|Cette sortie est déjà ouverte. Fermez-la avant d’appliquer les nouveaux réglages.|Diese Ausgabe ist bereits geöffnet. Vor dem Übernehmen neuer Einstellungen schließen.|Esta saída já está aberta. Feche-a antes de aplicar novos ajustes.
Keep input muted. Slides cannot unmute it.|Mantener la entrada silenciada. Las diapositivas no pueden reactivarla.|Garder l’entrée en sourdine. Les diapositives ne peuvent pas la réactiver.|Eingang stumm halten. Folien können ihn nicht freischalten.|Manter a entrada silenciada. Os slides não podem reativá-la.
Muted by slide|Silenciada por la diapositiva|Son coupé par la diapositive|Durch Folie stummgeschaltet|Silenciada pelo slide
NDI devices are disabled during verification.|Los dispositivos NDI están desactivados durante la verificación.|Les appareils NDI sont désactivés pendant la vérification.|NDI-Geräte sind während der Prüfung deaktiviert.|Os dispositivos NDI ficam desativados durante a verificação.
Importing requires Full view and permission to edit.|Para importar, activa la vista completa con permiso de edición.|Pour importer, passez en vue complète avec les droits de modification.|Zum Importieren sind die vollständige Ansicht und Bearbeitungsrechte erforderlich.|Para importar, use a vista completa com permissão de edição.
Cancel import or native export|Cancelar importación o exportación de presentación|Annuler l’import ou l’export de présentation|Import oder Präsentationsexport abbrechen|Cancelar importação ou exportação da apresentação
No pending import or native export.|No hay importación ni exportación de presentación pendiente.|Aucun import ou export de présentation en attente.|Kein Import oder Präsentationsexport ausstehend.|Nenhuma importação ou exportação de apresentação pendente.
Cancelling after the current file…|Cancelando al terminar el archivo actual…|Annulation après le fichier en cours…|Abbruch nach der aktuellen Datei…|Cancelando após o arquivo atual…
An import is already running.|Ya hay una importación en curso.|Un import est déjà en cours.|Es läuft bereits ein Import.|Já há uma importação em andamento.
Reading files. You can keep running the service.|Leyendo archivos. Puedes seguir con el servicio.|Lecture des fichiers. Vous pouvez continuer la présentation.|Dateien werden gelesen. Die Veranstaltung kann weiterlaufen.|Lendo arquivos. Você pode continuar a apresentação.
The workspace or service changed. Import cancelled.|Cambió el espacio o el servicio. Importación cancelada.|L’espace ou la célébration a changé. Import annulé.|Arbeitsbereich oder Veranstaltung geändert. Import abgebrochen.|O espaço ou a apresentação mudou. Importação cancelada.
Import cancelled. Nothing changed.|Importación cancelada. No hubo cambios.|Import annulé. Aucun changement.|Import abgebrochen. Keine Änderungen.|Importação cancelada. Nada mudou.
Wait for the current transfer to finish.|Espera a que termine la transferencia actual.|Attendez la fin du transfert en cours.|Warten Sie, bis die Übertragung abgeschlossen ist.|Aguarde o término da transferência atual.
Exporting. You can keep running the service.|Exportando. Puedes seguir con el servicio.|Export en cours. Vous pouvez continuer la présentation.|Export läuft. Die Veranstaltung kann weiterlaufen.|Exportando. Você pode continuar a apresentação.
Export cancelled. Nothing was saved.|Exportación cancelada. No se guardó nada.|Export annulé. Aucun enregistrement.|Export abgebrochen. Nichts gespeichert.|Exportação cancelada. Nada foi salvo.
Choose a separate export file with the selected extension.|Elige otro archivo con la extensión seleccionada.|Choisissez un autre fichier avec l’extension sélectionnée.|Eine separate Datei mit der gewählten Endung auswählen.|Escolha outro arquivo com a extensão selecionada.
Repeated titles were kept as separate presentations.|Los títulos repetidos se conservaron como presentaciones separadas.|Les titres répétés restent dans des présentations distinctes.|Gleiche Titel bleiben getrennte Präsentationen.|Títulos repetidos foram mantidos em apresentações separadas.
Keep separate copies|Conservar copias separadas|Garder des copies distinctes|Getrennte Kopien behalten|Manter cópias separadas
These titles occur more than once. Each file will keep its own copy.|Estos títulos se repiten. Cada archivo conservará su propia copia.|Ces titres sont répétés. Chaque fichier aura sa propre copie.|Diese Titel kommen mehrfach vor. Jede Datei behält ihre eigene Kopie.|Estes títulos se repetem. Cada arquivo manterá sua própria cópia.
Review PowerPoint export|Revisar exportación de PowerPoint|Vérifier l’export PowerPoint|PowerPoint-Export prüfen|Revisar exportação do PowerPoint
Choose a presentation with 1 to 500 slides.|Elige una presentación de 1 a 500 diapositivas.|Choisissez une présentation de 1 à 500 diapositives.|Eine Präsentation mit 1 bis 500 Folien auswählen.|Escolha uma apresentação de 1 a 500 slides.
{0} slides   ·   {1} with notes   ·   {2} hidden or live objects|{0} diapositivas   ·   {1} con notas   ·   {2} objetos ocultos o en vivo|{0} diapositives   ·   {1} avec notes   ·   {2} objets masqués ou dynamiques|{0} Folien   ·   {1} mit Notizen   ·   {2} ausgeblendete oder Live-Objekte|{0} slides   ·   {1} com notas   ·   {2} objetos ocultos ou ao vivo
Editable PowerPoint|PowerPoint editable|PowerPoint modifiable|Bearbeitbares PowerPoint|PowerPoint editável
Slides keep editable text, supported shapes and embedded pictures.|Se conservan el texto editable, las formas compatibles y las imágenes incrustadas.|Les textes modifiables, formes compatibles et images intégrées sont conservés.|Bearbeitbarer Text, unterstützte Formen und eingebettete Bilder bleiben erhalten.|Os slides mantêm texto editável, formas compatíveis e imagens incorporadas.
Timing, actions, media playback, chord metadata, transitions and custom stage layouts are omitted.|Se omiten tiempos, acciones, reproducción, datos de acordes, transiciones y diseños de escenario personalizados.|Durées, actions, lecture multimédia, données d’accords, transitions et écrans de scène personnalisés sont exclus.|Zeiten, Aktionen, Medienwiedergabe, Akkorddaten, Übergänge und eigene Bühnenlayouts entfallen.|Tempos, ações, reprodução, dados de acordes, transições e layouts de palco personalizados são omitidos.
Choose PowerPoint file…|Elegir archivo de PowerPoint…|Choisir le fichier PowerPoint…|PowerPoint-Datei wählen…|Escolher arquivo do PowerPoint…
Choose a library presentation|Elige una presentación de la biblioteca|Choisissez une présentation dans la bibliothèque|Präsentation aus der Bibliothek auswählen|Escolha uma apresentação da biblioteca
""";
}
