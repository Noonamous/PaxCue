namespace PresenterStudio;

public partial class MainWindow
{
    const string DeskPhrases="""
Appearance|Apariencia|Apparence|Darstellung|Aparência
Toolbar|Barra de herramientas|Barre d’outils|Werkzeugleiste|Barra de ferramentas
Workspace|Espacio de trabajo|Espace de travail|Arbeitsbereich|Área de trabalho
Toolbar position|Posición de la barra|Position de la barre|Position der Werkzeugleiste|Posição da barra
Toolbar settings…|Configurar la barra…|Régler la barre…|Werkzeugleiste anpassen…|Configurar barra…
Button order|Orden de botones|Ordre des boutons|Reihenfolge der Schaltflächen|Ordem dos botões
Reset toolbar|Restablecer barra|Réinitialiser|Zurücksetzen|Redefinir barra
Default show folder|Carpeta de presentaciones|Dossier de présentations|Standardordner für Shows|Pasta de apresentações
Choose a show folder|Elige una carpeta de presentaciones|Choisissez un dossier de présentations|Show-Ordner wählen|Escolha uma pasta de apresentações
Open and Save As start here. Leave blank to use the last folder.|Abrir y Guardar como empiezan aquí. Deja en blanco para usar la última carpeta.|Ouvrir et Enregistrer sous démarrent ici. Laissez vide pour utiliser le dernier dossier.|Öffnen und Speichern unter starten hier. Für den letzten Ordner leer lassen.|Abrir e Salvar como começam aqui. Deixe em branco para usar a última pasta.
Choose an existing folder on a local drive, or clear the field to use the last folder.|Elige una carpeta local existente o borra el campo para usar la última.|Choisissez un dossier local existant ou effacez le champ pour utiliser le dernier.|Vorhandenen lokalen Ordner wählen oder das Feld leeren, um den letzten zu verwenden.|Escolha uma pasta local existente ou limpe o campo para usar a última.
This sets the controls you see. Audience and stage content stay the same.|Cambia los controles. El público y el escenario siguen viendo lo mismo.|Seules vos commandes changent. Les écrans du public et de la scène restent identiques.|Nur die Bedienelemente ändern sich. Publikum und Bühne sehen weiterhin dasselbe.|Isso altera os controles. O público e o palco continuam vendo o mesmo conteúdo.
PaxCue applies your choices when you finish setup. Screens start off.|PaxCue aplica los cambios al finalizar. Las pantallas se inician apagadas.|PaxCue applique vos choix à la fin. Les écrans restent éteints au démarrage.|PaxCue übernimmt Ihre Auswahl zum Abschluss. Die Ausgaben bleiben beim Start aus.|O PaxCue aplica suas escolhas ao concluir. As telas começam desligadas.
Changes to the theme or language take effect the next time you open PaxCue.|El tema o idioma se aplica al volver a abrir PaxCue.|La langue et le thème changent à la prochaine ouverture de PaxCue.|Design und Sprache werden beim nächsten Start von PaxCue übernommen.|O tema e o idioma são aplicados ao abrir o PaxCue novamente.
Get started|Comenzar|Commencer|Los geht’s|Começar
Skip setup|Omitir configuración|Passer la configuration|Einrichtung überspringen|Pular configuração
Bring earlier settings…|Importar ajustes…|Importer les réglages…|Einstellungen importieren…|Importar ajustes…
Import from ProPresenter…|Importar de ProPresenter…|Importer depuis ProPresenter…|Aus ProPresenter importieren…|Importar do ProPresenter…
PaxCue setup|Configuración de PaxCue|Configuration de PaxCue|PaxCue einrichten|Configuração do PaxCue
Skip this step|Omitir este paso|Passer cette étape|Schritt überspringen|Pular esta etapa
Your workspace|Tu espacio de trabajo|Votre espace de travail|Ihr Arbeitsbereich|Sua área de trabalho
Choose where to open and save shows. Preferences and recovery drafts stay beside PaxCue.|Elige dónde abrir y guardar presentaciones. Los ajustes y borradores se conservan junto a PaxCue.|Choisissez où ouvrir et enregistrer les présentations. Réglages et brouillons restent près de PaxCue.|Wählen Sie den Ordner für Shows. Einstellungen und Sicherungen bleiben bei PaxCue.|Escolha onde abrir e salvar apresentações. Preferências e rascunhos ficam junto ao PaxCue.
Reopen my last saved workspace at startup|Volver a abrir mi último espacio al iniciar|Rouvrir mon dernier espace au démarrage|Letzten Arbeitsbereich beim Start öffnen|Reabrir a última área de trabalho ao iniciar
Displays|Pantallas|Écrans|Bildschirme|Telas
Choose your displays|Elige tus pantallas|Choisissez vos écrans|Bildschirme wählen|Escolha as telas
Refresh displays|Actualizar pantallas|Actualiser les écrans|Bildschirme aktualisieren|Atualizar telas
Test for 5s|Probar 5 s|Tester 5 s|5 s testen|Testar 5 s
Use this screen only|Usar solo esta pantalla|Utiliser uniquement cet écran|Nur diesen Bildschirm verwenden|Usar só esta tela
Finish|Finalizar|Terminer|Abschließen|Concluir
{0} of 4     {1}|{0} de 4     {1}|{0} sur 4     {1}|{0} von 4     {1}|{0} de 4     {1}
PaxCue will restart to apply these choices.|PaxCue se reiniciará para aplicar estos cambios.|PaxCue va redémarrer pour appliquer vos choix.|PaxCue startet neu, um die Auswahl zu übernehmen.|O PaxCue vai reiniciar para aplicar as escolhas.
Open rehearsal|Abrir ensayo|Ouvrir la répétition|Probe öffnen|Abrir ensaio
Save settings|Guardar ajustes|Enregistrer les réglages|Einstellungen speichern|Salvar ajustes
Show the media bin on startup|Mostrar multimedia al iniciar|Afficher les médias au démarrage|Medien beim Start anzeigen|Mostrar mídia ao iniciar
Use the classic slide editor|Usar el editor clásico|Utiliser l’éditeur classique|Klassischen Folieneditor verwenden|Usar o editor clássico
Capture settings|Ajustes de captura|Réglages de capture|Aufnahmeeinstellungen|Ajustes de captura
Drag a button to its new position, or select it and press Ctrl + an arrow key.|Arrastra un botón o selecciónalo y pulsa Ctrl y una flecha.|Faites glisser un bouton ou sélectionnez-le et appuyez sur Ctrl et une flèche.|Schaltfläche ziehen oder auswählen und Strg und eine Pfeiltaste drücken.|Arraste um botão ou selecione-o e pressione Ctrl e uma seta.
Audience, Stage and capture controls stay together. Each theme remembers its own toolbar.|Público, escenario y captura se mantienen juntos. Cada tema recuerda su propia barra.|Public, scène et capture restent groupés. Chaque thème conserve sa barre d’outils.|Publikum, Bühne und Aufnahme bleiben zusammen. Jedes Design speichert seine Werkzeugleiste.|Público, palco e captura ficam juntos. Cada tema mantém sua própria barra.
Changes to startup and Bible tools apply next time you open PaxCue.|Los ajustes de inicio y de la Biblia se aplican al volver a abrir PaxCue.|Les réglages de démarrage et de la Bible s’appliquent à la prochaine ouverture de PaxCue.|Änderungen am Start und an den Bibelwerkzeugen gelten ab dem nächsten Start.|Os ajustes de início e da Bíblia serão aplicados ao reabrir o PaxCue.
Leave this off to start with Sunday rehearsal. Neither option resumes a live cue.|Déjalo desactivado para empezar con el ensayo del domingo. Ninguna opción vuelve a emitir una diapositiva.|Laissez cette case vide pour commencer par la répétition du dimanche. Aucune option ne relance le direct.|Ausgeschaltet beginnt PaxCue mit der Sonntagsprobe. Keine der Optionen startet eine Live-Ausgabe.|Deixe desativado para começar com o ensaio de domingo. Nenhuma opção retoma a exibição ao vivo.
Keep a separate copy|Guarda una copia aparte|Gardez une copie séparée|Separate Kopie aufbewahren|Guarde uma cópia separada
Keep the primary screen for the operator. Assign other screens for Sunday rehearsal, or leave them unused. Saved shows keep their own routes.|Reserva la pantalla principal para el operador. Asigna las demás al ensayo o déjalas sin usar. Las presentaciones guardadas conservan sus salidas.|Gardez l’écran principal pour la régie. Affectez les autres à la répétition ou laissez-les libres. Les présentations conservent leurs sorties.|Der Hauptbildschirm bleibt für die Bedienung. Weitere Bildschirme für die Probe zuweisen oder ungenutzt lassen. Gespeicherte Shows behalten ihre Ausgaben.|Mantenha a tela principal para o operador. Atribua as demais ao ensaio ou deixe-as sem uso. Apresentações salvas mantêm suas saídas.
{0} role|Función de {0}|Rôle de {0}|Funktion für {0}|Função de {0}
Test {0} for five seconds|Probar {0} durante cinco segundos|Tester {0} pendant cinq secondes|{0} fünf Sekunden testen|Testar {0} por cinco segundos
Test shows only a calibration pattern on the selected display. It closes after five seconds. Changing steps stops it immediately.|La prueba solo muestra un patrón en la pantalla seleccionada. Termina a los cinco segundos o al cambiar de paso.|Le test affiche seulement une mire sur l’écran choisi. Il s’arrête au bout de cinq secondes ou dès que vous changez d’étape.|Der Test zeigt nur ein Testbild auf dem gewählten Bildschirm. Er endet nach fünf Sekunden oder beim Schrittwechsel.|O teste exibe apenas um padrão na tela selecionada. Termina após cinco segundos ou ao mudar de etapa.
Rehearse on this screen|Ensayar en esta pantalla|Répéter sur cet écran|Auf diesem Bildschirm proben|Ensaiar nesta tela
No extended display detected. Use the local previews, or connect a display and choose Extend in Windows.|No se detectó una pantalla extendida. Usa las vistas locales o conecta una pantalla y elige Extender en Windows.|Aucun écran étendu détecté. Utilisez les aperçus ou branchez un écran et choisissez Étendre dans Windows.|Kein erweiterter Bildschirm erkannt. Vorschau verwenden oder einen Bildschirm anschließen und in Windows Erweitern wählen.|Nenhuma tela estendida detectada. Use a prévia ou conecte uma tela e escolha Estender no Windows.
What should the team see?|¿Qué debe ver el equipo?|Que doit voir l’équipe ?|Was soll das Team sehen?|O que a equipe deve ver?
Choose the stage view for Sunday rehearsal. Only this window shows the sample below.|Elige la vista del escenario para el ensayo. Solo esta ventana muestra el ejemplo.|Choisissez la vue de scène pour la répétition. L’exemple reste dans cette fenêtre.|Bühnenansicht für die Sonntagsprobe wählen. Das Beispiel ist nur in diesem Fenster sichtbar.|Escolha a tela do palco para o ensaio. Só esta janela mostra o exemplo abaixo.
Try next cue|Probar la siguiente señal|Essayer la suite|Nächsten Einsatz testen|Testar próxima deixa
Chord cues stay on stage. The audience sees only the words.|Los acordes quedan en el escenario. El público solo ve la letra.|Les accords restent sur scène. Le public ne voit que les paroles.|Akkorde bleiben auf der Bühne. Das Publikum sieht nur den Text.|Os acordes ficam no palco. O público só vê a letra.
Show speaker notes on stage. Keep them off audience screens.|Muestra las notas del orador solo en el escenario.|Affichez les notes de l’orateur uniquement sur scène.|Sprechernotizen nur auf der Bühne zeigen.|Mostre as notas do apresentador apenas no palco.
Keep the current words large and easy to read.|Muestra el texto actual en letra grande y legible.|Affichez le texte actuel en gros caractères.|Den aktuellen Text groß und gut lesbar anzeigen.|Mostre o texto atual em letras grandes e legíveis.
Show the current words and the next cue together.|Muestra el texto actual y la siguiente señal juntos.|Affichez le texte actuel et la suite ensemble.|Aktuellen Text und nächsten Einsatz zusammen zeigen.|Mostre o texto atual e a próxima deixa juntos.
Ready to rehearse|Todo listo para ensayar|Prêt pour la répétition|Bereit für die Probe|Tudo pronto para ensaiar
Review your settings|Revisa tus ajustes|Vérifiez vos réglages|Einstellungen prüfen|Confira seus ajustes
Sunday rehearsal is a fictional service. Try a slide, then use Next to move through the order. Screens stay off until you turn them on.|El ensayo es un servicio de ejemplo. Prueba una diapositiva y pulsa Siguiente para avanzar. Las pantallas siguen apagadas hasta que las actives.|La répétition utilise un exemple. Essayez une diapositive et avancez avec Suivant. Les écrans restent éteints jusqu’à leur activation.|Die Sonntagsprobe ist ein Beispiel. Eine Folie testen und mit Weiter fortfahren. Die Ausgaben bleiben aus, bis Sie sie einschalten.|O ensaio usa um culto de exemplo. Teste um slide e avance com Próximo. As telas ficam desligadas até você ativá-las.
These choices apply next time you open Sunday rehearsal. Your current work stays unchanged.|Se aplicará la próxima vez que abras el ensayo. Tu trabajo actual no cambia.|Ces choix s’appliquent à la prochaine répétition. Votre travail reste intact.|Die Auswahl gilt für die nächste Sonntagsprobe. Ihre aktuelle Arbeit bleibt unverändert.|Essas escolhas valem para o próximo ensaio. Seu trabalho atual não muda.
Operator theme and language|Tema e idioma del operador|Thème et langue de la régie|Design und Sprache|Tema e idioma do operador
Applies next time you open PaxCue.|Se aplica al volver a abrir PaxCue.|S’applique à la prochaine ouverture de PaxCue.|Gilt ab dem nächsten Start von PaxCue.|Vale ao reabrir o PaxCue.
On startup|Al iniciar|Au démarrage|Beim Start|Ao iniciar
Reopen the last saved workspace when available.|Volver a abrir el último espacio guardado si está disponible.|Rouvrir le dernier espace enregistré si disponible.|Letzten gespeicherten Arbeitsbereich öffnen, falls verfügbar.|Reabrir a última área de trabalho salva, se disponível.
Open Sunday rehearsal in standby.|Abrir el ensayo del domingo en espera.|Ouvrir la répétition en attente.|Sonntagsprobe in Bereitschaft öffnen.|Abrir o ensaio de domingo em espera.
Rehearsal displays|Pantallas de ensayo|Écrans de répétition|Bildschirme für die Probe|Telas de ensaio
Operator previews only|Solo vistas del operador|Aperçus de régie uniquement|Nur Bedienvorschau|Somente prévias do operador
Import a chart…|Importar una partitura…|Importer une grille…|Akkordblatt importieren…|Importar cifra…
Current + next|Actual y siguiente|Actuel et suivant|Aktuell und weiter|Atual e próximo
Current only|Solo actual|Actuel uniquement|Nur aktuell|Só o atual
Chords + lyrics|Acordes y letra|Accords et paroles|Akkorde und Text|Acordes e letra
Nashville + lyrics|Nashville y letra|Nashville et paroles|Nashville und Text|Nashville e letra
Roman + lyrics|Números romanos y letra|Chiffres romains et paroles|Römische Zahlen und Text|Romanos e letra
Chords only|Solo acordes|Accords seuls|Nur Akkorde|Só acordes
Numbers only|Solo números|Chiffres seuls|Nur Zahlen|Só números
Could not save setup. Check write access to the Preferences folder and close any app using it. Then try again.|No se pudo guardar. Comprueba que puedes escribir en Preferences y cierra los programas que la estén usando. Vuelve a intentarlo.|Enregistrement impossible. Vérifiez l’accès en écriture à Preferences et fermez les applications qui utilisent ce dossier. Réessayez.|Einrichtung konnte nicht gespeichert werden. Schreibzugriff auf Preferences prüfen und andere Programme schließen. Dann erneut versuchen.|Não foi possível salvar. Confira a permissão de escrita em Preferences e feche os aplicativos que usam essa pasta. Tente novamente.
Displays changed. Review the updated list.|Las pantallas cambiaron. Revisa la lista.|Les écrans ont changé. Vérifiez la liste.|Bildschirme geändert. Liste prüfen.|As telas mudaram. Confira a lista.
Displays changed. Check the assignments again.|Las pantallas cambiaron. Revisa las asignaciones.|Les écrans ont changé. Vérifiez les affectations.|Bildschirme geändert. Zuweisung prüfen.|As telas mudaram. Confira as atribuições.
Showing the test pattern for five seconds.|Mostrando el patrón de prueba durante cinco segundos.|Mire affichée pendant cinq secondes.|Testbild wird fünf Sekunden angezeigt.|Exibindo o padrão de teste por cinco segundos.
Test ended. Outputs are still off.|Prueba finalizada. Las salidas siguen apagadas.|Test terminé. Les sorties restent éteintes.|Test beendet. Ausgaben bleiben aus.|Teste concluído. As saídas continuam desligadas.
""";
}
