namespace PresenterStudio;
public partial class MainWindow
{
    // Theme names stay consistent between languages, the launcher and session.json.
    const string OperatorPhrases="""
Advance the service and keep this draft open.|Avanza sin cerrar el borrador.|Passer à la suite en gardant le brouillon ouvert.|Weiter zum nächsten Einsatz. Der Entwurf bleibt geöffnet.|Avançar sem fechar o rascunho.
Take the previous cue and keep this draft open.|Vuelve al paso anterior sin cerrar el borrador.|Revenir au repère précédent en gardant le brouillon ouvert.|Zum vorherigen Einsatz. Der Entwurf bleibt geöffnet.|Voltar ao passo anterior sem fechar o rascunho.
Settings|Ajustes|Réglages|Optionen|Ajustes
Operator theme|Tema del operador|Thème de la régie|Bedienoberfläche|Tema do operador
Reset theme|Restablecer tema|Réinitialiser le thème|Design zurücksetzen|Redefinir tema
Select Classic. Apply preferences to keep it.|Selecciona Classic y aplica las preferencias para conservarlo.|Sélectionnez Classic, puis appliquez les préférences pour le conserver.|Classic wählen und die Einstellungen übernehmen.|Escolha Classic e aplique as preferências para mantê-lo.
The theme changes the controls. Audience and stage pictures stay the same.|El tema cambia los controles. Las imágenes del público y del escenario siguen igual.|Le thème change les commandes. Les images de la salle et de la scène restent identiques.|Das Design ändert nur die Bedienung. Publikums- und Bühnenbild bleiben gleich.|O tema muda os controles. As imagens do público e do palco permanecem iguais.
{0} will open next time you start PaxCue. You can finish this service and save your edits first.|{0} se usará al reiniciar PaxCue. Antes puedes terminar el servicio y guardar los cambios.|{0} sera actif au prochain démarrage de PaxCue. Vous pouvez terminer le service et enregistrer vos modifications.|{0} wird beim nächsten Start von PaxCue aktiv. Sie können erst den Gottesdienst beenden und Ihre Änderungen speichern.|{0} será usado na próxima vez que abrir o PaxCue. Você pode concluir o culto e salvar as alterações antes.
{0} will open the next time you start PaxCue.|{0} se usará al reiniciar PaxCue.|{0} sera actif au prochain démarrage de PaxCue.|{0} wird beim nächsten Start von PaxCue aktiv.|{0} será usado na próxima vez que abrir o PaxCue.
Preferences saved.|Preferencias guardadas.|Préférences enregistrées.|Einstellungen gespeichert.|Preferências salvas.
Outputs, input devices, playback and automation always start off.|Las salidas, entradas, reproducción y automatización se inician desactivadas.|Sorties, entrées, lecture et automatisation restent désactivées au démarrage.|Ausgänge, Eingänge, Wiedergabe und Automatik bleiben beim Start aus.|Saídas, entradas, reprodução e automação sempre começam desativadas.
Could not save settings. Check write access to the Preferences folder and try again.|No se pudo guardar. Comprueba el acceso de escritura a la carpeta Preferences y vuelve a intentarlo.|Échec de l’enregistrement. Vérifiez le droit d’écriture dans le dossier Preferences et réessayez.|Speichern fehlgeschlagen. Schreibzugriff auf den Ordner Preferences prüfen und erneut versuchen.|Falha ao salvar. Confira o acesso de gravação à pasta Preferences e tente novamente.
Rehearsal|Ensayo|Répétition|Probe|Ensaio
Screen lost|Pantalla perdida|Écran perdu|Anzeige fehlt|Tela perdida
Output on|Salida activa|Sortie active|Ausgabe ein|Saída ativa
Local preview|Vista local|Aperçu local|Vorschau|Prévia local
Groups|Grupos|Groupes|Gruppen|Grupos
Workspace tools|Herramientas del espacio|Outils de travail|Werkzeuge|Ferramentas
A display disconnected. Confirm the destination before reopening.|Se desconectó una pantalla. Confirma el destino antes de volver a abrirla.|Un écran a été déconnecté. Vérifiez la destination avant de le rouvrir.|Ein Bildschirm wurde getrennt. Ziel vor dem erneuten Öffnen prüfen.|Uma tela foi desconectada. Confirme o destino antes de abrir novamente.
Audience and stage screens are off. Open output status.|Las pantallas del público y del escenario están apagadas. Ver estado.|Les écrans de la salle et de la scène sont éteints. Afficher l’état des sorties.|Publikums- und Bühnenbildschirme sind aus. Ausgabestatus anzeigen.|As telas do público e do palco estão desligadas. Ver estado das saídas.
Review lyrics|Revisar letra|Vérifier les paroles|Liedtext prüfen|Revisar letra
1 stage-only phrase|1 frase solo para el escenario|1 phrase réservée à la scène|1 Satz nur für die Bühne|1 frase só no palco
{0} stage-only phrases|{0} frases solo para el escenario|{0} phrases réservées à la scène|{0} Sätze nur für die Bühne|{0} frases só no palco
Which words should the audience see?|¿Qué palabras debe ver el público?|Quels mots le public doit-il voir ?|Was soll das Publikum sehen?|Quais palavras o público deve ver?
Check only sung responses. Unchecked words stay on stage. Save the part to keep your changes.|Marca solo las respuestas cantadas. Las demás frases quedan en el escenario. Guarda la parte para conservar los cambios.|Cochez uniquement les réponses chantées. Les autres mots restent sur scène. Enregistrez la section pour conserver les modifications.|Nur gesungene Antworten markieren. Der Rest bleibt auf der Bühne. Zum Übernehmen den Abschnitt speichern.|Marque apenas as respostas cantadas. As demais frases ficam no palco. Salve a parte para manter as alterações.
Use selected words|Usar selección|Utiliser la sélection|Auswahl verwenden|Usar seleção
Words in parentheses stay on stage. In Chart, choose Review lyrics to include a sung response.|Las palabras entre paréntesis quedan en el escenario. En el cifrado, usa Revisar letra para incluir una respuesta cantada.|Les mots entre parenthèses restent sur scène. Dans la grille, sélectionnez Vérifier les paroles pour ajouter une réponse chantée.|Text in Klammern bleibt auf der Bühne. Im Akkordblatt über Liedtext prüfen eine gesungene Antwort freigeben.|Palavras entre parênteses ficam no palco. Na cifra, use Revisar letra para incluir uma resposta cantada.
Part saved. Unchecked words stay on stage.|Parte guardada. Las palabras sin marcar quedan en el escenario.|Section enregistrée. Les mots non cochés restent sur scène.|Abschnitt gespeichert. Unmarkierte Wörter bleiben auf der Bühne.|Parte salva. As palavras não marcadas ficam no palco.
Line {0}|Línea {0}|Ligne {0}|Zeile {0}|Linha {0}
{0} selected|{0} seleccionadas|Sélection de {0}|{0} ausgewählt|{0} selecionadas
Save as…|Guardar como…|Enregistrer sous…|Speichern unter…|Salvar como…
Merge library…|Combinar biblioteca…|Fusionner la bibliothèque…|Bibliothek zusammenführen…|Mesclar biblioteca…
Restore draft…|Recuperar borrador…|Restaurer le brouillon…|Entwurf wiederherstellen…|Restaurar rascunho…
Plan template…|Plantilla del plan…|Modèle de plan…|Ablaufvorlage…|Modelo de plano…
Draw live…|Dibujar en vivo…|Dessiner en direct…|Live zeichnen…|Desenhar ao vivo…
Find and replace…|Buscar y reemplazar…|Rechercher et remplacer…|Suchen und ersetzen…|Localizar e substituir…
Transitions and motion…|Transiciones y movimiento…|Transitions et mouvement…|Übergänge und Bewegung…|Transições e movimento…
Rundown|Orden del servicio|Conducteur|Ablauf|Roteiro
Health|Estado del sistema|État du système|Systemstatus|Estado do sistema
From template…|Desde plantilla…|À partir d’un modèle…|Aus Vorlage…|Usar modelo…
Copy service…|Copiar servicio…|Copier le service…|Gottesdienst kopieren…|Copiar culto…
Team schedule…|Turnos del equipo…|Planning de l’équipe…|Einsatzplan…|Escala da equipe…
Collections…|Colecciones…|Collections…|Sammlungen…|Coleções…
Duplicates…|Duplicados…|Doublons…|Duplikate…|Duplicatas…
Inspector…|Inspector…|Inspecteur…|Inspektor…|Inspetor…
Relink files…|Volver a vincular archivos…|Relier les fichiers…|Dateien neu verknüpfen…|Revincular arquivos…
Search folders…|Carpetas de búsqueda…|Dossiers de recherche…|Suchordner…|Pastas de busca…
Manage screens…|Gestionar pantallas…|Gérer les écrans…|Bildschirme verwalten…|Gerenciar telas…
Screen setup…|Configurar pantallas…|Configurer les écrans…|Bildschirme einrichten…|Configurar telas…
Setup…|Configuración inicial…|Configuration initiale…|Ersteinrichtung…|Configuração inicial…
Edit live words…|Editar letra en vivo…|Modifier le texte en direct…|Live-Text bearbeiten…|Editar texto ao vivo…
Previous / Next|Anterior / Siguiente|Précédent / Suivant|Zurück / Weiter|Anterior / Próximo
Delete playlist…|Eliminar lista…|Supprimer la liste…|Playlist löschen…|Excluir lista…
Song details…|Detalles de la canción…|Détails du chant…|Lieddetails…|Detalhes da música…
Preflight…|Comprobaciones…|Vérifications…|Vorabprüfung…|Verificação…
Rehearsal book / images…|Libro de ensayo / imágenes…|Livret de répétition / images…|Probenheft / Bilder…|Caderno de ensaio / imagens…
Open assigned screens…|Abrir pantallas asignadas…|Ouvrir les écrans attribués…|Zugewiesene Bildschirme öffnen…|Abrir telas atribuídas…
Apply|Aplicar|Appliquer|Anwenden|Aplicar
Drag to reorder or use Ctrl + arrows.|Arrastra para reordenar o usa Ctrl + flechas.|Réorganisez par glisser-déposer ou avec Ctrl + flèches.|Ziehen oder mit Strg + Pfeiltasten verschieben.|Arraste para reordenar ou use Ctrl + setas.
Before upgrading, use File > Save as to keep a copy outside this folder.|Antes de actualizar, usa Archivo > Guardar como para guardar una copia fuera de esta carpeta.|Avant la mise à jour, utilisez Fichier > Enregistrer sous pour garder une copie hors de ce dossier.|Vor dem Update über Datei > Speichern unter eine Kopie außerhalb dieses Ordners speichern.|Antes de atualizar, use Arquivo > Salvar como para salvar uma cópia fora desta pasta.
Stop all automation (F10)|Detener toda la automatización (F10)|Arrêter toute l’automatisation (F10)|Alle Automatik stoppen (F10)|Parar toda a automação (F10)
Timeline running|Línea de tiempo en marcha|Chronologie en cours|Zeitleiste läuft|Linha do tempo em execução
Auto-advance armed|Avance automático listo|Avance automatique armée|Automatischer Wechsel aktiv|Avanço automático armado
Calendar armed|Calendario activado|Calendrier armé|Kalender aktiv|Calendário armado
Timeline interrupted|Línea de tiempo interrumpida|Chronologie interrompue|Zeitleiste unterbrochen|Linha do tempo interrompida
Timeline paused|Línea de tiempo en pausa|Chronologie en pause|Zeitleiste pausiert|Linha do tempo em pausa
Go to this group|Ir a este grupo|Aller à ce groupe|Zu dieser Gruppe|Ir para este grupo
Drag to insert or click to append.|Arrastra para insertar o haz clic para añadir al final.|Glissez pour insérer ou cliquez pour ajouter à la fin.|Zum Einfügen ziehen oder zum Anhängen klicken.|Arraste para inserir ou clique para adicionar ao final.
Edits create a new order|Al editar se crea otro orden|La modification crée un nouvel ordre|Bearbeiten erstellt eine neue Reihenfolge|Alterações criam uma nova ordem
Click to locate. Drag or press Alt+Left or Alt+Right to move. Delete removes this visit.|Haz clic para localizar. Arrastra o pulsa Alt+Izquierda o Alt+Derecha para mover. Supr quita esta aparición.|Cliquez pour localiser. Faites glisser ou utilisez Alt+Gauche ou Alt+Droite pour déplacer. Suppr retire cette occurrence.|Zum Suchen klicken. Zum Verschieben ziehen oder Alt+Links bzw. Alt+Rechts drücken. Entf entfernt dieses Vorkommen.|Clique para localizar. Arraste ou use Alt+Esquerda ou Alt+Direita para mover. Delete remove esta ocorrência.
Big chords for playing from this screen (F11)|Acordes grandes en esta pantalla (F11)|Accords en grand sur cet écran (F11)|Große Akkorde auf diesem Bildschirm (F11)|Acordes grandes nesta tela (F11)
Audience slides|Diapositivas del público|Diapositives du public|Folien fürs Publikum|Slides do público
Lines|Líneas|Lignes|Zeilen|Linhas
""";
}
