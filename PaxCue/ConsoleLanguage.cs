namespace PresenterStudio;

public partial class MainWindow{
 static void SelectTestLanguage(){
  var args=Environment.GetCommandLineArgs();
  if(!args.Contains("--verify"))return;
  if(args.Contains("--spanish"))UseLanguage("es");
  else foreach(var id in new[]{"es","fr","de","pt"})if(args.Contains("--ui-"+id)){UseLanguage(id);break;}
 }
 const string ConsolePhrases="""
Countdown|Cuenta atrás|Décompte|Countdown|Contagem
This cue is disabled.|Esta señal está desactivada.|Cette diapositive est désactivée.|Diese Folie ist deaktiviert.|Este slide está desativado.
The service order changed. Choose the cue again.|El orden cambió. Elige la señal de nuevo.|Le déroulement a changé. Sélectionnez à nouveau la diapositive.|Der Ablauf hat sich geändert. Folie erneut auswählen.|A ordem mudou. Selecione o slide novamente.
Stopped|Detenido|Arrêté|Gestoppt|Parado
Apply changes|Aplicar cambios|Appliquer|Änderungen anwenden|Aplicar alterações
Companion and other controllers|Companion y otros controladores|Companion et autres contrôleurs|Companion und andere Controller|Companion e outros controladores
Controller status|Estado del controlador|État du contrôleur|Controllerstatus|Estado do controlador
This computer only|Solo este equipo|Cet ordinateur uniquement|Nur dieser Computer|Apenas este computador
In Companion, choose ProPresenter and use 127.0.0.1 with this port.|En Companion, elige ProPresenter y usa 127.0.0.1 con este puerto.|Dans Companion, choisissez ProPresenter et utilisez 127.0.0.1 avec ce port.|In Companion ProPresenter auswählen und 127.0.0.1 mit diesem Port verwenden.|No Companion, escolha ProPresenter e use 127.0.0.1 com esta porta.
Local programs can read private notes and stage messages, edit the service and take slides without a password.|Sin contraseña, los programas locales pueden leer notas privadas y mensajes de escenario, editar el servicio y mostrar diapositivas.|Sans mot de passe, les applications locales peuvent lire les notes privées et les messages de scène, modifier le déroulé et diffuser les diapositives.|Lokale Programme können ohne Passwort private Notizen und Bühnenmeldungen lesen, den Ablauf bearbeiten und Folien einblenden.|Sem senha, os programas locais podem ler notas privadas e mensagens de palco, editar o culto e exibir slides.
Saved network access is off. Turn on local access to replace the saved address.|El acceso de red guardado está desactivado. Activa el acceso local para reemplazar la dirección guardada.|L’accès réseau enregistré est désactivé. Activez l’accès local pour remplacer l’adresse enregistrée.|Der gespeicherte Netzwerkzugriff ist aus. Lokalen Zugriff einschalten, um die gespeicherte Adresse zu ersetzen.|O acesso à rede salvo está desativado. Ative o acesso local para substituir o endereço salvo.
Port|Puerto|Port|Port|Porta
Clear saved address|Borrar dirección guardada|Effacer l’adresse enregistrée|Gespeicherte Adresse löschen|Apagar endereço salvo
Retry|Reintentar|Réessayer|Erneut versuchen|Tentar novamente
Copied|Copiado|Copié|Kopiert|Copiado
Enter a port from 1024 to 65535.|Indica un puerto entre 1024 y 65535.|Saisissez un port entre 1024 et 65535.|Port von 1024 bis 65535 eingeben.|Digite uma porta de 1024 a 65535.
Cannot open this local port. Try another port.|No se puede abrir este puerto local. Prueba otro.|Impossible d’ouvrir ce port local. Essayez un autre port.|Dieser lokale Port ist nicht verfügbar. Anderen Port wählen.|Não foi possível abrir esta porta local. Tente outra porta.
The controller is off for now. Clear the saved address before restarting. Check that Preferences is writable.|El controlador está apagado por ahora. Comprueba que se puede escribir en Preferences y borra la dirección guardada antes de reiniciar.|Le contrôleur est temporairement désactivé. Vérifiez les droits d’écriture dans Preferences et effacez l’adresse avant de redémarrer.|Der Controller ist vorläufig aus. Schreibzugriff auf Preferences prüfen und die gespeicherte Adresse vor dem Neustart löschen.|O controlador está desativado por enquanto. Verifique a permissão de gravação em Preferences e apague o endereço salvo antes de reiniciar.
Local access stays on after restart until you turn it off.|El acceso local seguirá activo al reiniciar hasta que lo desactives.|L’accès local reste actif après le redémarrage jusqu’à sa désactivation.|Der lokale Zugriff bleibt auch nach einem Neustart aktiv, bis Sie ihn ausschalten.|O acesso local continua ativo ao reiniciar até ser desativado.
Controller unavailable. It will retry at startup.|Control no disponible. Se reintentará al iniciar.|Contrôleur indisponible. Nouvel essai au démarrage.|Steuerung nicht verfügbar. Neuer Versuch beim Start.|Controle indisponível. Outra tentativa ao iniciar.
Cannot open the controller address. Check the network and port.|No se pudo abrir la dirección. Revisa la red y el puerto.|Adresse inaccessible. Vérifiez le réseau et le port.|Adresse nicht erreichbar. Netzwerk und Port prüfen.|Endereço indisponível. Verifique a rede e a porta.
Connect this computer to a private network.|Conecta este equipo a una red privada.|Connectez cet ordinateur à un réseau privé.|Diesen Computer mit einem privaten Netzwerk verbinden.|Conecte este computador a uma rede privada.
Settings are saved on this computer.|Configuración guardada en este equipo.|Paramètres enregistrés sur cet ordinateur.|Einstellungen werden lokal gespeichert.|Configurações salvas neste computador.
Network controllers can run the show without a password. Use a trusted network.|La red permite el control sin contraseña. Usa una red de confianza.|Le contrôle réseau fonctionne sans mot de passe. Utilisez un réseau de confiance.|Steuerung im Netzwerk ohne Kennwort. Nur vertrauenswürdige Netzwerke verwenden.|Controle pela rede sem senha. Use uma rede confiável.
Use a private, password-protected network. Links are unencrypted and anyone with a link can respond for that volunteer.|Usa una red privada con contraseña. Los enlaces no se cifran y permiten responder por el voluntario.|Utilisez un réseau privé protégé. Les liens ne sont pas chiffrés et permettent de répondre pour le bénévole.|Privates Netzwerk mit Kennwort verwenden. Links sind unverschlüsselt und erlauben Antworten im Namen der Person.|Use uma rede privada com senha. Os links não são criptografados e permitem responder pelo voluntário.
Volunteers can respond, sign up and practice from their phones while PaxCue is open.|Con PaxCue abierto, los voluntarios pueden responder, inscribirse y practicar desde el móvil.|Avec PaxCue ouvert, les bénévoles peuvent répondre, s’inscrire et répéter sur leur téléphone.|Bei geöffnetem PaxCue können Freiwillige am Handy antworten, sich anmelden und üben.|Com o PaxCue aberto, os voluntários podem responder, se inscrever e ensaiar no celular.
Active|Activo|Actif|Aktiv|Ativo
Text|Texto|Texte|Text|Texto
Art|Arte|Visuels|Grafik|Arte
News|Avisos|Infos|Infos|Avisos
Page|Página|Page|Seite|Página
Time|Tiempo|Temps|Zeit|Tempo
Capture|Capturar|Capture|Aufnahme|Captura
Start streaming…|Iniciar transmisión…|Démarrer la diffusion…|Stream starten…|Iniciar transmissão…
Stop streaming|Detener transmisión|Arrêter la diffusion|Stream beenden|Parar transmissão
Stop streaming before changing the connection.|Detén la transmisión antes de cambiar la conexión.|Arrêtez la diffusion avant de changer la connexion.|Beenden Sie den Stream, bevor Sie die Verbindung ändern.|Pare a transmissão antes de mudar a conexão.
Recording and streaming|Grabación y transmisión|Enregistrement et diffusion|Aufnahme und Stream|Gravação e transmissão
Recording + streaming|Grabación y emisión|Enregistrement et direct|Aufnahme und Stream|Gravando e transmitindo
Turn the stage screens on or off|Encender o apagar las pantallas de escenario|Allumer ou éteindre les écrans de scène|Bühnenanzeigen ein- oder ausschalten|Ligar ou desligar as telas do palco
Turn the audience screens on or off|Encender o apagar las pantallas del público|Allumer ou éteindre les écrans du public|Publikumsanzeigen ein- oder ausschalten|Ligar ou desligar as telas do público
Selected|Seleccionado|Sélectionné|Ausgewählt|Selecionado
Standby|En espera|En attente|Bereit|Em espera
Add media|Añadir medios|Ajouter un média|Medien hinzufügen|Adicionar mídia
Service order|Orden del servicio|Déroulement|Ablauf|Ordem do culto
This service is empty|El servicio está vacío|Le service est vide|Der Ablauf ist leer|O culto está vazio
Clear filter|Borrar filtro|Effacer le filtre|Filter löschen|Limpar filtro
No matching service items|No hay coincidencias|Aucun résultat|Keine Treffer im Ablauf|Nenhum item encontrado
No matching media|No hay medios coincidentes|Aucun média trouvé|Keine passenden Medien|Nenhuma mídia encontrada
Nothing live yet|Sin emisión|En attente de diffusion|Noch nichts live|Nada ao vivo
Slide cleared|Diapositiva borrada|Diapositive effacée|Folie ausgeblendet|Slide apagado
Plan service|Planificar servicio|Planifier|Ablauf planen|Planejar culto
Video input…|Entrada de vídeo…|Entrée vidéo…|Videoeingang…|Entrada de vídeo…
Network video…|Vídeo de red…|Vidéo réseau…|Netzwerkvideo…|Vídeo em rede…
Imported into All media. The linked folder is unchanged.|Se importó en Todos los medios. La carpeta vinculada no ha cambiado.|Import dans Tous les médias. Le dossier lié reste inchangé.|In Alle Medien importiert. Der verknüpfte Ordner bleibt unverändert.|Importado em Todas as mídias. A pasta vinculada não mudou.
Media imported|Medios importados|Médias importés|Medien importiert|Mídia importada
Drop media here|Suelte archivos aquí|Déposez les médias ici|Medien hier ablegen|Solte mídia aqui
Playback source|Fuente de reproducción|Source de lecture|Wiedergabequelle|Fonte de reprodução
Clip position|Posición del clip|Position du clip|Clipposition|Posição do clipe
Play clip|Reproducir clip|Lire le clip|Clip abspielen|Reproduzir clipe
Pause clip|Pausar clip|Suspendre le clip|Clip pausieren|Pausar clipe
Muted|Silenciado|Son coupé|Stumm|Sem som
Continue|Continuar|Continuer|Weiter|Continuar
Create song|Crear canción|Créer le chant|Lied erstellen|Criar música
Paste chart|Pegar cifrado|Coller la grille|Akkorde einfügen|Colar cifra
Place chords above the words or inside [brackets].|Coloca los acordes encima de la letra o entre [corchetes].|Placez les accords au-dessus des paroles ou entre [crochets].|Akkorde über den Text oder in [Klammern] setzen.|Coloque os acordes acima da letra ou entre [colchetes].
Add chart|Añadir cifrado|Ajouter la grille|Akkorde hinzufügen|Adicionar cifra
Keep recovery copy|Conservar copia de recuperación|Garder la copie de secours|Sicherung behalten|Manter cópia de recuperação
Show on audience|Mostrar al público|Afficher au public|Für Publikum anzeigen|Mostrar ao público
Allow recording…|Permitir grabación…|Autoriser l’enregistrement…|Aufnahme erlauben…|Permitir gravação…
Change folder…|Cambiar carpeta…|Changer de dossier…|Ordner ändern…|Mudar pasta…
Revoke permission|Retirar permiso|Retirer l’autorisation|Freigabe aufheben|Revogar permissão
Recording settings…|Ajustes de grabación…|Réglages d’enregistrement…|Aufnahmeeinstellungen…|Configurações de gravação…
Choose a recording folder to allow slides to start recording.|Elige una carpeta para permitir que las diapositivas inicien la grabación.|Choisissez un dossier pour autoriser le démarrage depuis les diapositives.|Ordner auswählen, um Aufnahmen per Folie zu erlauben.|Escolha uma pasta para permitir que os slides iniciem a gravação.
Pause|Pausa|Pause|Pause|Pausar
Resume|Reanudar|Reprendre|Fortsetzen|Retomar
Reset|Restablecer|Réinitialiser|Zurücksetzen|Redefinir
Count up|Ascendente|Chronomètre|Hochzählen|Contagem progressiva
Count down|Cuenta atrás|Compte à rebours|Countdown|Contagem regressiva
Time of day|Hora del día|Heure de la journée|Uhrzeit|Horário
Timer name|Nombre del temporizador|Nom du minuteur|Timername|Nome do temporizador
Timer mode|Modo del temporizador|Mode du minuteur|Timermodus|Modo do temporizador
New timer|Nuevo temporizador|Nouveau minuteur|Neuer Timer|Novo temporizador
Target time|Hora de destino|Heure cible|Zielzeit|Horário final
Continue after zero|Continuar después de cero|Continuer après zéro|Nach null weiterzählen|Continuar após zero
Overtime color|Color al exceder el tiempo|Couleur du dépassement|Farbe bei Überziehung|Cor do tempo excedido
Warn with seconds left|Avisar a falta de (s)|Alerte avant la fin (s)|Restzeitwarnung (s)|Avisar quando faltar (s)
Warn after seconds|Avisar después de (s)|Alerte au bout de (s)|Warnen nach (s)|Avisar após (s)
Zero disables the warning.|Cero desactiva el aviso.|Zéro désactive l’alerte.|Null deaktiviert die Warnung.|Zero desativa o aviso.
Save timer|Guardar temporizador|Enregistrer le minuteur|Timer speichern|Salvar temporizador
No timers|Sin temporizadores|Aucun minuteur|Keine Timer|Sem temporizadores
Paused|En pausa|En pause|Pausiert|Pausado
Running|En marcha|En cours|Läuft|Em execução
Save or discard your timer changes first.|Guarda o descarta los cambios del temporizador.|Enregistrez ou annulez les modifications du minuteur.|Timeränderungen erst speichern oder verwerfen.|Salve ou descarte as alterações no temporizador.
Enter a name of up to 80 characters.|Escribe un nombre de hasta 80 caracteres.|Saisissez un nom de 80 caractères maximum.|Namen mit bis zu 80 Zeichen eingeben.|Digite um nome com até 80 caracteres.
Enter 1 to 86400 seconds.|Introduce de 1 a 86400 segundos.|Saisissez entre 1 et 86400 secondes.|1 bis 86400 Sekunden eingeben.|Digite de 1 a 86400 segundos.
Use local time from 00:00 to 23:59.|Usa la hora local de 00:00 a 23:59.|Heure locale de 00:00 à 23:59.|Ortszeit von 00:00 bis 23:59 eingeben.|Use a hora local de 00:00 a 23:59.
Enter 0 to 86400 seconds.|Introduce de 0 a 86400 segundos.|Saisissez entre 0 et 86400 secondes.|0 bis 86400 Sekunden eingeben.|Digite de 0 a 86400 segundos.
Enter a color in #RRGGBB format.|Usa el formato #RRGGBB.|Utilisez le format #RRGGBB.|Farbe im Format #RRGGBB eingeben.|Use o formato #RRGGBB.
Timer edits apply on the next start.|Los cambios se aplicarán al próximo inicio.|Les modifications s’appliqueront au prochain démarrage.|Änderungen gelten ab dem nächsten Start.|As alterações valem para a próxima execução.
Start again|Reiniciar|Relancer|Neu starten|Reiniciar
Take a minute off|Restar un minuto a|Retirer une minute à|Eine Minute abziehen von|Subtrair um minuto de
Add a minute to|Sumar un minuto a|Ajouter une minute à|Eine Minute hinzufügen zu|Adicionar um minuto a
Choose color|Elegir color|Choisir une couleur|Farbe wählen|Escolher cor
Resolution and frame rate|Resolución y fotogramas por segundo|Résolution et fréquence d’images|Auflösung und Bildrate|Resolução e taxa de quadros
Stage output may include private notes and upcoming slides.|La salida de escenario puede incluir notas privadas y próximas diapositivas.|La sortie scène peut contenir des notes privées et les prochaines diapositives.|Die Bühnenausgabe kann private Notizen und kommende Folien enthalten.|A saída de palco pode incluir notas privadas e os próximos slides.
Stop recording before changing settings.|Detén la grabación antes de cambiar los ajustes.|Arrêtez l’enregistrement avant de modifier les réglages.|Beenden Sie die Aufnahme, bevor Sie die Einstellungen ändern.|Pare a gravação antes de mudar as configurações.
Choose audio when saving an MP4. Silent AVI recordings stop at 1.8 GB.|Elige el audio al guardar un MP4. Las grabaciones AVI sin audio terminan al llegar a 1,8 GB.|Choisissez l’audio en enregistrant le MP4. Les AVI muets s’arrêtent à 1,8 Go.|Ton beim Speichern als MP4 auswählen. Stumme AVI-Aufnahmen enden bei 1,8 GB.|Escolha o áudio ao salvar um MP4. Gravações AVI sem áudio param em 1,8 GB.
Check the recording output again.|Vuelve a comprobar la salida de grabación.|Vérifiez à nouveau la sortie d’enregistrement.|Aufnahmeausgabe erneut prüfen.|Confira a saída de gravação novamente.
Live stream|Transmisión en directo|Diffusion en direct|Livestream|Transmissão ao vivo
No macros|Sin macros|Aucune macro|Keine Makros|Sem macros
1 action|1 acción|1 action|1 Aktion|1 ação
actions|acciones|actions|Aktionen|ações
Delete macro|Eliminar macro|Supprimer la macro|Makro löschen|Excluir macro
New macro…|Nueva macro…|Nouvelle macro…|Neues Makro…|Nova macro…
Show file path|Ver ruta del archivo|Afficher le chemin|Dateipfad anzeigen|Mostrar caminho do arquivo
Hide file path|Ocultar ruta del archivo|Masquer le chemin|Dateipfad ausblenden|Ocultar caminho do arquivo
Its shortcuts and MIDI bindings will also be removed.|También se eliminarán sus atajos y asignaciones MIDI.|Les raccourcis et affectations MIDI seront aussi supprimés.|Zugehörige Tastenkürzel und MIDI-Zuweisungen werden ebenfalls entfernt.|Os atalhos e mapeamentos MIDI também serão removidos.
copy|copia|copie|Kopie|cópia
Audience blackout|Público en negro|Noir public|Publikum schwarz|Público em preto
""";
}
