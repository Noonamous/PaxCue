using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace PresenterStudio;

public partial class MainWindow{
 // Keep long names intact for assistive technology and pointer users, even in a narrow pane.
 static TextBlock StaffText(string text, double size=13, Brush? ink=null, bool strong=false){
  var label=new TextBlock{Text=text,FontSize=size,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
   Foreground=ink??TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  if(text.Length>0)label.ToolTip=text;
  return label;
 }
 static TextBlock StaffHeading(string text){
  var label=StaffText(T(text),15,TextMain,true);
  label.Margin=new Thickness(0,12,0,8);
  return label;
 }
 static Button StaffRow(Button b,UIElement body){
  b.Background=Brushes.Transparent;
  b.BorderBrush=Brushes.Transparent;
  b.HorizontalAlignment=HorizontalAlignment.Stretch;
  b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  b.MinHeight=32;
  b.Padding=new Thickness(6,3,6,3);
  b.Margin=new Thickness(0);
  b.Content=body;
  return b;
 }
 static Border StaffMark(Brush ink)=>new(){Width=9,Height=9,CornerRadius=new CornerRadius(2),
  Background=ink,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
 static TextBlock StaffHint(string text){
  var note=Note(text);note.Margin=new Thickness(0,2,0,12);return note;
 }
 static Button StaffAction(Button b){
  b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.Foreground=Ui.Sky;b.Margin=new Thickness(0);return b;
 }
 static Grid StaffPair(FrameworkElement left,FrameworkElement right,double ratio=1){
  var row=new Grid();
  row.ColumnDefinitions.Add(new(){Width=new GridLength(ratio,GridUnitType.Star)});
  row.ColumnDefinitions.Add(new(){Width=new GridLength(12)});row.ColumnDefinitions.Add(new());
  Grid.SetColumn(right,2);row.Children.Add(left);row.Children.Add(right);return row;
 }
 static StackPanel StaffInput(string label,FrameworkElement field){
  var pair=new StackPanel();pair.Children.Add(Label(label));pair.Children.Add(field);
  if(AutomationProperties.GetName(field)=="")AutomationProperties.SetName(field,T(label));
  return pair;
 }
 WrapPanel StaffFooter(Window window,Button action){
  var row=new WrapPanel{Margin=new Thickness(0,14,0,0),HorizontalAlignment=HorizontalAlignment.Right};
  row.Children.Add(Mini("Cancel",window.Close));row.Children.Add(Primary(action));return row;
 }
 const string StaffDesignPhrases="""
No upcoming services|No hay servicios próximos|Aucun service à venir|Keine anstehenden Gottesdienste|Nenhum culto agendado
Choose a date to start scheduling volunteers.|Elige una fecha para programar voluntarios.|Choisissez une date pour planifier les bénévoles.|Wähle ein Datum für die Einsatzplanung.|Escolha uma data para agendar os voluntários.
Add people or import a spreadsheet to start scheduling.|Añade personas o importa una hoja de cálculo para empezar.|Ajoutez des personnes ou importez un tableur pour commencer.|Füge Personen hinzu oder importiere eine Tabelle.|Adicione pessoas ou importe uma planilha para começar.
Away today|Ausente hoy|Absent aujourd’hui|Heute abwesend|Ausente hoje
Inactive|Inactivo|Inactif|Inaktiv|Inativo
No matches|Sin resultados|Aucun résultat|Keine Treffer|Nenhum resultado
{0} open|{0} vacantes|{0} à pourvoir|{0} offen|{0} vagas
{0} pending|{0} pendientes|{0} en attente|{0} ausstehend|{0} pendentes
{0} confirmed|{0} confirmaciones|{0} confirmations|{0} zugesagt|{0} confirmações
{0} declined|{0} rechazos|{0} refus|{0} abgesagt|{0} recusas
Needed|Necesarios|Requis|Bedarf|Necessários
Tags|Etiquetas|Étiquettes|Tags|Etiquetas
Separate tags with commas|Separa las etiquetas con comas|Séparez les étiquettes par des virgules|Tags durch Kommas trennen|Separe as etiquetas com vírgulas
Monthly limit|Límite mensual|Limite mensuelle|Monatslimit|Limite mensal
Leave blank for no limit|Deja en blanco para no limitar|Laissez vide pour ne pas limiter|Leer lassen für kein Limit|Deixe em branco para não limitar
Changes save automatically|Los cambios se guardan solos|Enregistrement automatique|Änderungen werden automatisch gespeichert|As alterações são salvas automaticamente
Set up your team|Configura tu equipo|Organisez votre équipe|Team einrichten|Configure sua equipe
Email opens a draft in your mail app. You decide when to send it.|El correo abre un borrador en tu aplicación. Tú decides cuándo enviarlo.|Un brouillon s’ouvre dans votre messagerie. Vous décidez quand l’envoyer.|Ein Entwurf wird im E-Mail-Programm geöffnet. Du entscheidest, wann du ihn sendest.|Um rascunho é aberto no seu aplicativo de e-mail. Você decide quando enviar.
Only this service changes key. Musicians see transposed chords.|El tono cambia solo en este servicio. Los músicos verán los acordes transpuestos.|Seul ce service change de tonalité. Les musiciens voient les accords transposés.|Nur dieser Gottesdienst ändert die Tonart. Musiker sehen die transponierten Akkorde.|O tom muda apenas neste culto. Os músicos veem os acordes transpostos.
Only this service changes key.|El tono cambia solo aquí.|La tonalité ne change qu’ici.|Die Tonart ändert sich nur hier.|O tom muda só aqui.
Enter a key such as G, Bb or F#m.|Introduce una tonalidad como G, Bb o F#m.|Saisissez une tonalité comme G, Bb ou F#m.|Gib eine Tonart ein, etwa G, Bb oder F#m.|Digite um tom como G, Bb ou F#m.
No leader|Sin líder|Sans responsable|Keine Leitung|Sem líder
sign-up on|inscripción abierta|inscription ouverte|Anmeldung offen|inscrição aberta
Find a song|Buscar canción|Rechercher un chant|Lied suchen|Buscar música
Add a song to the library to track its use.|Añade una canción a la biblioteca para ver su uso.|Ajoutez un chant à la bibliothèque pour suivre son utilisation.|Füge der Bibliothek ein Lied hinzu, um seine Verwendung zu sehen.|Adicione uma música à biblioteca para acompanhar o uso.
Show more|Mostrar más|Afficher plus|Mehr anzeigen|Ver mais
Times used|Usos|Utilisations|Einsätze|Usos
Last used|Último uso|Dernier usage|Zuletzt genutzt|Último uso
Next planned|Próximo uso|Prochaine date|Nächster Termin|Próxima data
Last key|Último tono|Tonalité|Letzte Tonart|Último tom
Who served|Quién sirvió|Participants|Einsätze|Quem serviu
Said yes|Sí|Oui|Zusage|Sim
No answer|Sin respuesta|En attente|Offen|Sem resposta
Said no|No|Non|Absage|Não
Last served|Última vez|Dernière fois|Letzter Einsatz|Última vez
Open spots in the next eight weeks|Vacantes en las próximas ocho semanas|Postes à pourvoir dans les huit prochaines semaines|Offene Einsätze in den nächsten acht Wochen|Vagas nas próximas oito semanas
No one was scheduled during these dates.|No se programó a nadie en estas fechas.|Personne n’était prévu à ces dates.|Für diesen Zeitraum wurde niemand eingeteilt.|Ninguém foi escalado nestas datas.
Choose an end date on or after the start date.|La fecha final debe ser igual o posterior a la inicial.|La date de fin doit être égale ou postérieure à la date de début.|Das Enddatum darf nicht vor dem Startdatum liegen.|A data final deve ser igual ou posterior à inicial.
Export CSV…|Exportar CSV…|Exporter en CSV…|CSV exportieren…|Exportar CSV…
Library songs|Canciones de la biblioteca|Chants de la bibliothèque|Lieder in der Bibliothek|Músicas da biblioteca
Search library|Buscar en la biblioteca|Rechercher dans la bibliothèque|Bibliothek durchsuchen|Buscar na biblioteca
Import service plan|Importar plan de servicio|Importer le plan du service|Ablauf importieren|Importar plano de culto
Paste one item per line. End section names with a colon.|Pega un elemento por línea. Termina cada sección con dos puntos.|Collez un élément par ligne. Terminez les titres de section par deux points.|Füge ein Element pro Zeile ein. Beende Abschnittsnamen mit einem Doppelpunkt.|Cole um item por linha. Termine os nomes de seção com dois pontos.
Tables can include Title, CCLI, Sequence, Notes and Length.|Las tablas pueden incluir Title, CCLI, Sequence, Notes y Length.|Les tableaux peuvent inclure Title, CCLI, Sequence, Notes et Length.|Tabellen können Title, CCLI, Sequence, Notes und Length enthalten.|As tabelas podem incluir Title, CCLI, Sequence, Notes e Length.
Matched songs and unresolved items will appear here.|Aquí aparecerán las coincidencias y los elementos pendientes.|Les chants trouvés et les éléments à vérifier apparaîtront ici.|Gefundene Lieder und offene Einträge erscheinen hier.|As músicas encontradas e os itens pendentes aparecerão aqui.
Name the new service.|Pon nombre al nuevo servicio.|Nommez le nouveau service.|Benenne den neuen Gottesdienst.|Dê um nome ao novo culto.
Use|Usar|Utiliser|Verwenden|Usar
Not found|No encontrado|Introuvable|Nicht gefunden|Não encontrado
Skipped|Omitido|Ignoré|Übersprungen|Ignorado
Choose|Elegir|Choisir|Auswählen|Escolher
{0} items ready|{0} elementos listos|{0} éléments prêts|{0} Elemente bereit|{0} itens prontos
{0} of {1} items need a choice.|{0} de {1} elementos por resolver.|{0} éléments sur {1} à vérifier.|{0} von {1} Elementen erfordern eine Auswahl.|{0} de {1} itens exigem uma escolha.
1 item|1 elemento|1 élément|1 Element|1 item
{0} items|{0} elementos|{0} éléments|{0} Elemente|{0} itens
ends {0}|fin {0}|fin à {0}|Ende {0}|fim às {0}
Start this service|Inicia este servicio|Préparez ce service|Gottesdienst vorbereiten|Inicie este culto
Add part|Añadir parte|Ajouter une partie|Teil hinzufügen|Adicionar parte
Choose a presentation in the library to fill this slot.|Elige una presentación de la biblioteca para ocupar este lugar.|Choisissez une présentation dans la bibliothèque pour cet emplacement.|Wähle für diesen Platz eine Präsentation aus der Bibliothek.|Escolha uma apresentação na biblioteca para esta posição.
Choose one presentation in the library list first.|Elige una presentación de la biblioteca.|Choisissez une présentation dans la bibliothèque.|Wähle zuerst eine Präsentation aus der Bibliothek.|Escolha uma apresentação na biblioteca.
Drag songs here or start with Sunday sections.|Arrastra canciones aquí o añade las secciones del domingo.|Faites glisser des chants ici ou ajoutez les sections du dimanche.|Ziehe Lieder hierher oder beginne mit den Sonntagsabschnitten.|Arraste músicas aqui ou comece com as seções de domingo.
Keeps the position, length and note.|Conserva la posición, duración y nota.|Conserve la place, la durée et la note.|Behält Position, Länge und Notiz bei.|Mantém a posição, duração e nota.
Moving a section moves its items. Removing the section keeps them.|Mover una sección mueve su contenido. Eliminarla lo conserva.|Déplacer une section déplace son contenu. La supprimer conserve les éléments.|Beim Verschieben folgen die Elemente. Beim Löschen des Abschnitts bleiben sie erhalten.|Mover uma seção move seus itens. Remover a seção mantém os itens.
Order changes apply to this service only.|El orden solo cambia en este servicio.|L’ordre ne change que pour ce service.|Die Reihenfolge ändert sich nur für diesen Gottesdienst.|A ordem muda apenas neste culto.
Plan edits stay off live output.|Los cambios del plan no afectan a la salida en vivo.|Les modifications du plan n’affectent pas le direct.|Änderungen am Ablauf wirken sich nicht auf die Live-Ausgabe aus.|As edições no plano não afetam a saída ao vivo.
Use as a template|Usar como plantilla|Utiliser comme modèle|Als Vorlage verwenden|Usar como modelo
Compare songs|Comparar canciones|Comparer les chants|Lieder vergleichen|Comparar músicas
Ctrl or Shift selects several.|Usa Ctrl o Mayús para seleccionar varias.|Utilisez Ctrl ou Maj pour sélectionner plusieurs chants.|Mit Strg oder Umschalt mehrere auswählen.|Use Ctrl ou Shift para selecionar várias músicas.
Different CCLI numbers prevent merging.|Los números CCLI distintos impiden combinar.|Des numéros CCLI différents empêchent la fusion.|Verschiedene CCLI-Nummern verhindern das Zusammenführen.|Números CCLI diferentes impedem a mesclagem.
Keep one copy. Playlists will use it with their existing group order.|Conserva una copia. Las listas mantendrán su orden de grupos.|Gardez une copie. Les listes conserveront leur ordre de groupes.|Eine Kopie bleibt. Playlists behalten ihre Gruppenreihenfolge.|Mantenha uma cópia. As listas preservarão a ordem dos grupos.
{0} of {1} songs|{0} de {1} canciones|{0} chants sur {1}|{0} von {1} Liedern|{0} de {1} músicas
{0} slides|{0} diapositivas|{0} diapositives|{0} Folien|{0} slides
{0} songs|{0} canciones|{0} chants|{0} Lieder|{0} músicas
{0} songs selected|{0} canciones elegidas|{0} chants sélectionnés|{0} Lieder gewählt|{0} músicas selecionadas
{0} to review|{0} por revisar|{0} à vérifier|{0} zu prüfen|{0} para revisar
Removing a library or member keeps its presentations and playlist references.|Quitar una biblioteca o un elemento conserva las presentaciones y las referencias de las listas.|Retirer une bibliothèque ou un élément conserve les présentations et les références des listes.|Beim Entfernen bleiben die Präsentationen und ihre Playlist-Verweise erhalten.|Remover uma biblioteca ou item mantém as apresentações e as referências nas listas.
Match title, lyrics, groups or metadata|Buscar por título, letra, grupos o metadatos|Rechercher par titre, paroles, groupes ou métadonnées|Titel, Liedtext, Gruppen oder Metadaten suchen|Buscar por título, letra, grupos ou metadados
Access|Acceso|Accès|Zugriff|Acesso
Everyone can edit until you add a person. The first person needs full access.|Todos pueden editar hasta que añadas una persona. La primera necesita acceso completo.|Tout le monde peut modifier avant l’ajout d’une personne. La première doit avoir un accès complet.|Bis zur ersten Person können alle bearbeiten. Die erste Person benötigt Vollzugriff.|Todos podem editar até você adicionar uma pessoa. A primeira precisa de acesso total.
Open the same service on each computer. Only matching slides advance. Closing PaxCue ends the link.|Abre el mismo servicio en cada equipo. Solo avanzan las diapositivas coincidentes. Cerrar PaxCue termina el enlace.|Ouvrez le même service sur chaque ordinateur. Seules les diapositives identiques avancent. Fermer PaxCue met fin à la liaison.|Öffne auf allen Rechnern denselben Gottesdienst. Nur passende Folien schalten weiter. Das Schließen von PaxCue beendet die Verbindung.|Abra o mesmo culto em cada computador. Só os slides correspondentes avançam. Fechar o PaxCue encerra a conexão.
This computer’s address|Dirección de este equipo|Adresse de cet ordinateur|Adresse dieses Computers|Endereço deste computador
This computer is not on a private network.|Este equipo no está en una red privada.|Cet ordinateur n’est pas connecté à un réseau privé.|Dieser Computer ist nicht in einem privaten Netzwerk.|Este computador não está em uma rede privada.
That PIN is not right.|El PIN es incorrecto.|Code PIN incorrect.|Die PIN ist falsch.|PIN incorreto.
Not linked|Sin conexión|Non connecté|Nicht verbunden|Sem conexão
A forgotten PIN requires resetting local preferences. Close PaxCue and back up Preferences before removing session.json.|Si olvidas el PIN, restablece las preferencias locales. Cierra PaxCue y haz una copia de Preferences antes de quitar session.json.|En cas d’oubli du PIN, réinitialisez les préférences locales. Fermez PaxCue et sauvegardez Preferences avant de retirer session.json.|Eine vergessene PIN erfordert das Zurücksetzen der lokalen Einstellungen. Schließe PaxCue und sichere Preferences vor dem Entfernen von session.json.|Esquecer o PIN exige redefinir as preferências locais. Feche o PaxCue e faça backup de Preferences antes de remover session.json.
Device commands, output settings, calendars, timelines, macros and global media profiles stay in the source workspace.|Los comandos de dispositivo, salidas, calendarios, líneas de tiempo, macros y perfiles globales de medios se quedan en el espacio de origen.|Les commandes des appareils, les sorties, calendriers, chronologies, macros et profils multimédias globaux restent dans l’espace source.|Gerätebefehle, Ausgabeeinstellungen, Kalender, Zeitachsen, Makros und globale Medienprofile bleiben im Quellarbeitsbereich.|Comandos de dispositivos, saídas, calendários, linhas do tempo, macros e perfis globais de mídia ficam no espaço de origem.
Presentations are copied into the draft. Live output and device settings stay unchanged. Check media paths before presenting.|Las presentaciones se copian al borrador. La salida en vivo y los dispositivos no cambian. Comprueba las rutas de medios antes de presentar.|Les présentations sont copiées dans le brouillon. La sortie en direct et les appareils restent inchangés. Vérifiez les chemins des médias.|Präsentationen werden in den Entwurf kopiert. Live-Ausgabe und Geräteeinstellungen bleiben unverändert. Prüfe vor dem Start die Medienpfade.|As apresentações são copiadas para o rascunho. A saída ao vivo e os dispositivos não mudam. Confira os caminhos de mídia antes de apresentar.
{0} named timers converted to static text.|{0} temporizadores con nombre convertidos a texto fijo.|{0} minuteurs nommés convertis en texte fixe.|{0} benannte Timer in statischen Text umgewandelt.|{0} temporizadores nomeados convertidos em texto fixo.
{0} presentations, {1} playlists, {2} libraries|{0} presentaciones, {1} listas, {2} bibliotecas|{0} présentations, {1} listes, {2} bibliothèques|{0} Präsentationen, {1} Playlists, {2} Bibliotheken|{0} apresentações, {1} listas, {2} bibliotecas
{0} workspace actions omitted.|{0} acciones del espacio omitidas.|{0} actions de l’espace ignorées.|{0} Arbeitsbereichsaktionen ausgelassen.|{0} ações do espaço omitidas.
1 replacement|1 sustitución|1 remplacement|1 Ersetzung|1 substituição
Each presentation changes once. Locked boxes, dynamic text and chord anchors stay protected.|Cada presentación cambia una vez. Los cuadros bloqueados, el texto dinámico y los anclajes de acordes están protegidos.|Chaque présentation change une fois. Les zones verrouillées, le texte dynamique et les ancrages d’accords restent protégés.|Jede Präsentation ändert sich einmal. Gesperrte Felder, dynamischer Text und Akkordanker bleiben geschützt.|Cada apresentação muda uma vez. Caixas bloqueadas, texto dinâmico e âncoras de acordes ficam protegidos.
Live output is unchanged.|La salida en vivo no cambia.|La sortie en direct reste inchangée.|Live-Ausgabe unverändert.|A saída ao vivo não muda.
Replace with (blank removes text)|Reemplazar con (en blanco elimina el texto)|Remplacer par (vide pour supprimer le texte)|Ersetzen durch (leer löscht den Text)|Substituir por (em branco remove o texto)
{0} protected|{0} protegidas|{0} protégés|{0} geschützt|{0} protegidas
{0} replacements|{0} sustituciones|{0} remplacements|{0} Ersetzungen|{0} substituições
Before|Antes|Avant|Vorher|Antes
After|Después|Après|Nachher|Depois
Options changed. Review again before applying.|Las opciones cambiaron. Revisa antes de aplicar.|Options modifiées. Vérifiez à nouveau avant d’appliquer.|Optionen geändert. Vor dem Anwenden erneut prüfen.|As opções mudaram. Revise novamente antes de aplicar.
No changes or protected matches found.|No hay cambios ni coincidencias protegidas.|Aucune modification ni correspondance protégée.|Keine Änderungen oder geschützten Treffer gefunden.|Nenhuma alteração ou ocorrência protegida encontrada.
""";
}
