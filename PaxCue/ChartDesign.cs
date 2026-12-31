namespace PresenterStudio;
public partial class MainWindow{
 const string ChartDesignPhrases="""
Slide {0} of {1}|Diapositiva {0} de {1}|Diapositive {0} sur {1}|Folie {0} von {1}|Slide {0} de {1}
{0} changed|Cambios en {0}|Modifications sur {0}|{0} geändert|Alterações em {0}
[G] Chords stay on stage|[G] Acordes solo en el escenario|[G] Accords sur scène uniquement|[G] Akkorde nur auf der Bühne|[G] Acordes só no palco
Edit lyrics here. Chords go in brackets, such as [G], and only show on stage.|Edita la letra aquí. Los acordes entre corchetes, como [G], solo se muestran en el escenario.|Modifiez les paroles ici. Les accords entre crochets, comme [G], ne sont visibles que sur scène.|Hier den Liedtext bearbeiten. Akkorde in Klammern wie [G] sind nur auf der Bühne sichtbar.|Edite a letra aqui. Os acordes entre colchetes, como [G], só aparecem no palco.
Prepare Bible slides|Preparar diapositivas bíblicas|Préparer des diapositives bibliques|Bibelfolien vorbereiten|Preparar slides bíblicos
Import a translation you have permission to display. Search for a passage, preview the slides and add them to a service.|Importa una traducción que tengas permiso de mostrar. Busca un pasaje, revisa las diapositivas y añádelas al servicio.|Importez une traduction que vous avez le droit de projeter. Recherchez un passage, vérifiez les diapositives et ajoutez-les au culte.|Importiere eine Übersetzung, die du anzeigen darfst. Suche eine Bibelstelle, prüfe die Folien und füge sie dem Gottesdienst hinzu.|Importe uma tradução que você tenha permissão para exibir. Busque uma passagem, confira os slides e adicione-os ao culto.
Find a passage|Buscar un pasaje|Rechercher un passage|Bibelstelle suchen|Buscar uma passagem
Enter a reference or search for words in this translation.|Escribe una referencia o busca palabras en esta traducción.|Saisissez une référence ou cherchez des mots dans cette traduction.|Bibelstelle eingeben oder Wörter in dieser Übersetzung suchen.|Digite uma referência ou busque palavras nesta tradução.
Check the spelling or try fewer words.|Revisa la ortografía o usa menos palabras.|Vérifiez l’orthographe ou utilisez moins de mots.|Prüfe die Schreibweise oder verwende weniger Wörter.|Verifique a ortografia ou use menos palavras.
Edit search|Editar búsqueda|Modifier la recherche|Suche bearbeiten|Editar busca
Book|Libro|Livre|Buch|Livro
Translation|Traducción|Traduction|Übersetzung|Tradução
Second translation|Segunda traducción|Deuxième traduction|Zweite Übersetzung|Segunda tradução
Third translation|Tercera traducción|Troisième traduction|Dritte Übersetzung|Terceira tradução
Translation name|Nombre de la traducción|Nom de la traduction|Übersetzungsname|Nome da tradução
Reference|Referencia|Référence|Bibelstelle|Referência
Verse numbers|Números de versículo|Numéros de verset|Versnummern|Números dos versículos
Verses per slide|Versículos por diapositiva|Versets par diapositive|Verse pro Folie|Versículos por slide
Plain|Sencillo|Simple|Schlicht|Simples
Show another translation on the same slide|Mostrar otra traducción en la misma diapositiva|Afficher une autre traduction sur la même diapositive|Weitere Übersetzung auf derselben Folie anzeigen|Exibir outra tradução no mesmo slide
Bible options|Opciones de la Biblia|Options de la Bible|Bibeloptionen|Opções da Bíblia
Close Bible|Cerrar Biblia|Fermer la Bible|Bibel schließen|Fechar Bíblia
Previous passage|Pasaje anterior|Passage précédent|Vorige Bibelstelle|Passagem anterior
Next passage|Pasaje siguiente|Passage suivant|Nächste Bibelstelle|Próxima passagem
Import a translation…|Importar una traducción…|Importer une traduction…|Übersetzung importieren…|Importar uma tradução…
Type a passage or some words.|Escribe un pasaje o algunas palabras.|Saisissez une référence ou quelques mots.|Gib eine Bibelstelle oder Wörter ein.|Digite uma passagem ou algumas palavras.
Save these slides in the library|Guardar estas diapositivas en la biblioteca|Enregistrer ces diapositives dans la bibliothèque|Diese Folien in der Bibliothek speichern|Salvar estes slides na biblioteca
Save these slides and add them to the open service|Guardar estas diapositivas y añadirlas al servicio abierto|Enregistrer ces diapositives et les ajouter au culte en cours|Diese Folien speichern und dem offenen Gottesdienst hinzufügen|Salvar estes slides e adicioná-los ao culto aberto
New song or presentation|Nueva canción o presentación|Nouveau chant ou présentation|Neues Lied oder neue Präsentation|Nova música ou apresentação
Audience preview|Vista del público|Aperçu du public|Publikumsansicht|Prévia do público
Author|Autor|Auteur|Autor|Autor
Paste lyrics here or leave this blank to start a presentation.|Pega la letra aquí o deja este campo vacío para crear una presentación.|Collez les paroles ici ou laissez ce champ vide pour créer une présentation.|Liedtext hier einfügen oder das Feld für eine Präsentation leer lassen.|Cole a letra aqui ou deixe este campo vazio para criar uma apresentação.
Start a part with Verse 1, Chorus or Bridge on its own line. Repeat a heading to repeat that part. Chords go in brackets, such as [G].|Escribe Verse 1, Chorus o Bridge en su propia línea para iniciar una parte. Repite el título para repetirla. Escribe los acordes entre corchetes, como [G].|Sur une ligne distincte, saisissez Verse 1, Chorus ou Bridge pour commencer une partie. Répétez le titre pour la rejouer. Mettez les accords entre crochets, comme [G].|Beginne einen Teil mit Verse 1, Chorus oder Bridge in einer eigenen Zeile. Wiederhole den Titel für die Wiederholung des Teils. Akkorde in Klammern wie [G] setzen.|Inicie cada parte com Verse 1, Chorus ou Bridge em uma linha separada. Repita o título para repetir a parte. Escreva os acordes entre colchetes, como [G].
The library already has {0} ({1}).|La biblioteca ya contiene {0} ({1}).|La bibliothèque contient déjà {0} ({1}).|Die Bibliothek enthält bereits {0} ({1}).|A biblioteca já contém {0} ({1}).
Give the song a title.|Escribe un título para la canción.|Donnez un titre au chant.|Gib dem Lied einen Titel.|Dê um título à música.
{0} in order|{0} en el orden|{0} dans l’ordre|{0} im Ablauf|{0} na ordem
Backdrop|Fondo|Fond|Kulisse|Fundo
Find a song (Ctrl+F)|Buscar una canción (Ctrl+F)|Rechercher un chant (Ctrl+F)|Lied suchen (Strg+F)|Buscar música (Ctrl+F)
Page setup|Configurar página|Mise en page|Seite einrichten|Configurar página
Songs|Canciones|Chants|Lieder|Músicas
Backgrounds|Fondos|Arrière-plans|Hintergründe|Fundos
Slides and objects|Diapositivas y objetos|Diapositives et objets|Folien und Objekte|Slides e objetos
Show or hide the slides in|Mostrar u ocultar las diapositivas de|Afficher ou masquer les diapositives de|Folien ein- oder ausblenden in|Mostrar ou ocultar os slides de
Expanded|Expandido|Développé|Ausgeklappt|Expandido
Collapsed|Contraído|Réduit|Eingeklappt|Recolhido
Find a theme|Buscar un tema|Rechercher un thème|Design suchen|Buscar tema
Theme preview|Vista previa del tema|Aperçu du thème|Designvorschau|Prévia do tema
Find a background|Buscar un fondo|Rechercher un arrière-plan|Hintergrund suchen|Buscar fundo
Background preview|Vista previa del fondo|Aperçu de l’arrière-plan|Hintergrundvorschau|Prévia do fundo
Choose a background to preview it on this slide.|Elige un fondo para verlo en esta diapositiva.|Choisissez un arrière-plan pour le prévisualiser sur cette diapositive.|Wähle einen Hintergrund für die Vorschau auf dieser Folie.|Escolha um fundo para visualizá-lo neste slide.
Paint a new background or save a design starter to see it here.|Pinta un nuevo fondo o guarda un diseño para verlo aquí.|Créez un arrière-plan ou enregistrez un modèle pour le retrouver ici.|Male einen Hintergrund oder speichere eine Vorlage, um sie hier zu sehen.|Pinte um fundo ou salve um modelo para vê-lo aqui.
Brushes|Pinceles|Pinceaux|Pinsel|Pincéis
Base colors|Colores base|Couleurs de base|Grundfarben|Cores de base
Harmony|Armonía|Harmonie|Harmonie|Harmonia
Match text boxes|Relacionar cuadros de texto|Associer les zones de texte|Textfelder zuordnen|Associar caixas de texto
Design starters|Diseños iniciales|Modèles|Vorlagen|Modelos iniciais
No matching songs|No hay canciones que coincidan|Aucun chant trouvé|Keine passenden Lieder|Nenhuma música encontrada
Search by title, artist or writer|Buscar por título, artista o autor|Rechercher un titre, un artiste ou un auteur|Titel, Interpret oder Autor suchen|Buscar título, artista ou autor
Import a chart or start with a blank song.|Importa una partitura o crea una canción vacía.|Importez une grille ou créez un chant vierge.|Akkordblatt importieren oder mit einem leeren Lied beginnen.|Importe uma cifra ou crie uma música em branco.
Changes apply to every repeat.|Los cambios se aplican a todas las repeticiones.|Les modifications s’appliquent à chaque reprise.|Änderungen gelten für jede Wiederholung.|As alterações valem para todas as repetições.
Slides updated|Diapositivas actualizadas|Diapositives mises à jour|Folien aktualisiert|Slides atualizados
Imported {0} charts and {1} sets.|Se importaron {0} partituras y {1} listas.|{0} grilles et {1} listes importées.|{0} Akkordblätter und {1} Listen importiert.|{0} cifras e {1} listas importadas.
Page {0} of {1}|Página {0} de {1}|Page {0} sur {1}|Seite {0} von {1}|Página {0} de {1}
Song {0} of {1}|Canción {0} de {1}|Chant {0} sur {1}|Lied {0} von {1}|Música {0} de {1}
Nashville and Roman numerals use the major scale of the selected key.|Los números Nashville y romanos usan la escala mayor de la tonalidad seleccionada.|Les notations Nashville et romaine utilisent la gamme majeure de la tonalité choisie.|Nashville-Zahlen und römische Ziffern beziehen sich auf die Durtonleiter der gewählten Tonart.|Os números de Nashville e romanos usam a escala maior do tom selecionado.
Current key|Tonalidad actual|Tonalité actuelle|Aktuelle Tonart|Tom atual
New key|Nueva tonalidad|Nouvelle tonalité|Neue Tonart|Novo tom
Semitones|Semitonos|Demi-tons|Halbtöne|Semitons
Preview notation|Notación de vista previa|Notation de l’aperçu|Notation der Vorschau|Notação da prévia
Prefer flat names|Preferir bemoles|Préférer les bémols|B-Tonarten bevorzugen|Preferir bemóis
Apply to draft|Aplicar al borrador|Appliquer au brouillon|Auf Entwurf anwenden|Aplicar ao rascunho
No chords to transpose|No hay acordes para transponer|Aucun accord à transposer|Keine Akkorde zum Transponieren|Nenhum acorde para transpor
Import a translation you may use to find passages and prepare slides.|Importa una traducción autorizada para buscar pasajes y preparar diapositivas.|Importez une traduction autorisée pour rechercher des passages et préparer des diapositives.|Eine zugelassene Übersetzung importieren, um Bibelstellen zu suchen und Folien vorzubereiten.|Importe uma tradução autorizada para buscar passagens e preparar slides.
Passage or words|Pasaje o palabras|Passage ou mots|Bibelstelle oder Wörter|Passagem ou palavras
No matching verses|No hay versículos coincidentes|Aucun verset trouvé|Keine passenden Verse|Nenhum versículo encontrado
Find a passage to preview slides.|Busca un pasaje para ver las diapositivas.|Recherchez un passage pour voir les diapositives.|Bibelstelle suchen, um die Folien anzuzeigen.|Busque uma passagem para ver os slides.
Verse results|Versículos encontrados|Versets trouvés|Gefundene Verse|Versículos encontrados
First 100 verses|Primeros 100 versículos|100 premiers versets|Erste 100 Verse|Primeiros 100 versículos
Reading translations…|Leyendo traducciones…|Lecture des traductions…|Übersetzungen werden geladen…|Carregando traduções…
Alternate translations|Otras traducciones|Autres traductions|Weitere Übersetzungen|Outras traduções
""";
}
