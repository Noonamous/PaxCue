namespace PresenterStudio;
public partial class MainWindow{
 const string StreamDestinationPhrases="""
Streaming service|Servicio de transmisión|Service de diffusion|Streamingdienst|Serviço de transmissão
Other server|Otro servidor|Autre serveur|Anderer Server|Outro servidor
Video quality / target bitrate|Calidad de vídeo / tasa de bits|Qualité vidéo / débit cible|Videoqualität / Ziel-Bitrate|Qualidade do vídeo / taxa de bits
Stream key|Clave de transmisión|Clé de diffusion|Streamschlüssel|Chave de transmissão
Stream key (session only)|Clave de transmisión (solo esta sesión)|Clé de diffusion (cette session)|Streamschlüssel (nur diese Sitzung)|Chave de transmissão (só esta sessão)
Destination {0}|Destino {0}|Destination {0}|Ziel {0}|Destino {0}
Add destination|Añadir destino|Ajouter une destination|Ziel hinzufügen|Adicionar destino
Add destination…|Añadir destino…|Ajouter une destination…|Ziel hinzufügen…|Adicionar destino…
Enter a stream key or a full RTMP or RTMPS address for each destination.|Escribe una clave de transmisión o una dirección RTMP o RTMPS completa para cada destino.|Saisissez une clé de diffusion ou une adresse RTMP ou RTMPS complète pour chaque destination.|Für jedes Ziel einen Streamschlüssel oder eine vollständige RTMP- oder RTMPS-Adresse eingeben.|Digite uma chave de transmissão ou um endereço RTMP ou RTMPS completo para cada destino.
Enter the full address, or choose the service that this key is for.|Escribe la dirección completa o elige el servicio de esta clave.|Saisissez l’adresse complète ou choisissez le service de cette clé.|Die vollständige Adresse eingeben oder den Dienst wählen, zu dem dieser Schlüssel gehört.|Digite o endereço completo ou escolha o serviço desta chave.
Choose a valid RTMP/RTMPS (app and key) or SRT endpoint.|Elige una dirección RTMP/RTMPS válida (aplicación y clave) o SRT.|Choisissez une adresse RTMP/RTMPS (application et clé) ou SRT valide.|Eine gültige RTMP-/RTMPS-Adresse (App und Schlüssel) oder SRT-Adresse wählen.|Escolha um endereço RTMP/RTMPS válido (aplicativo e chave) ou SRT.
A stream key has no spaces. Copy it again.|Una clave de transmisión no tiene espacios. Cópiala de nuevo.|Une clé de diffusion ne contient pas d’espace. Copiez-la à nouveau.|Ein Streamschlüssel hat keine Leerzeichen. Bitte neu kopieren.|Uma chave de transmissão não tem espaços. Copie de novo.
Give each destination its own name.|Da a cada destino un nombre propio.|Donnez un nom différent à chaque destination.|Jedem Ziel einen eigenen Namen geben.|Dê um nome próprio a cada destino.
Both destinations have the same address and key.|Los dos destinos tienen la misma dirección y clave.|Les deux destinations ont la même adresse et la même clé.|Beide Ziele haben dieselbe Adresse und denselben Schlüssel.|Os dois destinos têm o mesmo endereço e a mesma chave.
SRT is experimental and sends to one destination only.|SRT es experimental y solo transmite a un destino.|SRT est expérimental et n’a qu’une destination.|SRT ist experimentell und sendet nur an ein Ziel.|O SRT é experimental e transmite só para um destino.
PaxCue streams to two destinations at most.|PaxCue transmite a dos destinos como máximo.|PaxCue diffuse vers deux destinations au maximum.|PaxCue sendet an höchstens zwei Ziele.|O PaxCue transmite para no máximo dois destinos.
The destination did not answer. Check the address, the key and the network.|El destino no respondió. Revisa la dirección, la clave y la red.|La destination n’a pas répondu. Vérifiez l’adresse, la clé et le réseau.|Das Ziel hat nicht geantwortet. Adresse, Schlüssel und Netzwerk prüfen.|O destino não respondeu. Verifique o endereço, a chave e a rede.
Two destinations use two encoders and need about {0} Mbps of upload.|Dos destinos usan dos codificadores y necesitan unos {0} Mbps de subida.|Deux destinations utilisent deux encodeurs et demandent environ {0} Mbit/s en envoi.|Zwei Ziele brauchen zwei Encoder und etwa {0} Mbit/s Upload.|Dois destinos usam dois codificadores e precisam de cerca de {0} Mbps de upload.
If one destination fails, the other one goes on. Start the failed one again by hand.|Si un destino falla, el otro continúa. Vuelve a iniciar a mano el que falló.|Si une destination échoue, l’autre continue. Relancez à la main celle qui a échoué.|Fällt ein Ziel aus, läuft das andere weiter. Das ausgefallene von Hand neu starten.|Se um destino falhar, o outro continua. Inicie de novo manualmente o que falhou.
Send {0} to:|Transmitir {0} a:|Diffuser {0} vers :|{0} senden an:|Transmitir {0} para:
Let slides and macros send {0} to:|Permitir que diapositivas y macros transmitan {0} a:|Autoriser les diapositives et macros à diffuser {0} vers :|Folien und Makros dürfen {0} senden an:|Permitir que slides e macros transmitam {0} para:
PaxCue's own sound is included.|Incluye el sonido de PaxCue.|Le son de PaxCue est inclus.|Der Ton von PaxCue ist dabei.|Inclui o som do PaxCue.
The selected local audio input is included.|Incluye la entrada de audio local elegida.|L’entrée audio locale choisie est incluse.|Der gewählte lokale Audioeingang ist dabei.|Inclui a entrada de áudio local escolhida.
Confirm live stream|Confirmar transmisión en directo|Confirmer la diffusion en direct|Livestream bestätigen|Confirmar transmissão ao vivo
Slides can now start the stream to {0} until this workspace is closed.|Las diapositivas ya pueden iniciar la transmisión a {0} hasta que se cierre este espacio de trabajo.|Les diapositives peuvent maintenant lancer la diffusion vers {0} jusqu’à la fermeture de cet espace de travail.|Folien können den Stream an {0} jetzt starten, bis dieser Arbeitsbereich geschlossen wird.|Os slides já podem iniciar a transmissão para {0} até este espaço de trabalho ser fechado.
Slides can now start the stream to {0} only.|Las diapositivas ya solo pueden iniciar la transmisión a {0}.|Les diapositives ne peuvent plus lancer la diffusion que vers {0}.|Folien können den Stream jetzt nur noch an {0} starten.|Agora os slides só podem iniciar a transmissão para {0}.
Slides may no longer start the stream. Set it up again to allow them.|Las diapositivas ya no pueden iniciar la transmisión. Configúrala de nuevo para permitirlo.|Les diapositives ne peuvent plus lancer la diffusion. Configurez-la à nouveau pour l’autoriser.|Folien dürfen den Stream nicht mehr starten. Zum Erlauben neu einrichten.|Os slides não podem mais iniciar a transmissão. Configure de novo para permitir.
Stream destinations|Destinos de transmisión|Destinations de diffusion|Streamziele|Destinos da transmissão
Stream destinations…|Destinos de transmisión…|Destinations de diffusion…|Streamziele…|Destinos da transmissão…
Connecting|Conectando|Connexion|Verbindet|Conectando
Connecting / waiting for encoder progress|Conectando / esperando al codificador|Connexion / attente de l’encodeur|Verbindet / wartet auf den Encoder|Conectando / aguardando o codificador
Starting PaxCue's sound…|Iniciando el sonido de PaxCue…|Démarrage du son de PaxCue…|Ton von PaxCue wird gestartet…|Iniciando o som do PaxCue…
Encoder sending program frames|El codificador envía fotogramas del programa|L’encodeur envoie les images du programme|Encoder sendet Programmbilder|O codificador envia quadros do programa
Encoder reporting program frames|El codificador confirma fotogramas del programa|L’encodeur signale des images du programme|Encoder meldet Programmbilder|O codificador informa quadros do programa
Finishing live stream…|Terminando la transmisión…|Fin de la diffusion…|Stream wird beendet…|Encerrando a transmissão…
Stream ended|Transmisión terminada|Diffusion terminée|Stream beendet|Transmissão encerrada
encoded frames|fotogramas codificados|images encodées|codierte Bilder|quadros codificados
app audio|audio de la app|son de l’app|App-Ton|áudio do app
silent|sin sonido|sans son|ohne Ton|sem som
Sending|Enviando|Envoi en cours|Sendet|Enviando
Ended|Terminado|Terminé|Beendet|Encerrado
Not connected|Sin conexión|Non connecté|Nicht verbunden|Sem conexão
Start again…|Iniciar de nuevo…|Relancer…|Neu starten…|Iniciar de novo…
Stop all|Detener todo|Tout arrêter|Alle stoppen|Parar tudo
No destination is left. Choose Start streaming… to set up a stream.|No queda ningún destino. Elige Iniciar transmisión… para configurar una.|Aucune destination. Choisissez Démarrer la diffusion… pour en configurer une.|Kein Ziel mehr vorhanden. Mit „Stream starten…“ einen Stream einrichten.|Nenhum destino restante. Escolha Iniciar transmissão… para configurar uma.
This is what this computer sends. Check picture and sound at each destination.|Esto es lo que envía este equipo. Revisa imagen y sonido en cada destino.|Voici ce qu’envoie cet ordinateur. Vérifiez l’image et le son à chaque destination.|Das sendet dieser Computer. Bild und Ton an jedem Ziel prüfen.|Isto é o que este computador envia. Verifique imagem e som em cada destino.
The stream changed. Check the destinations again.|La transmisión cambió. Vuelve a revisar los destinos.|La diffusion a changé. Revérifiez les destinations.|Der Stream hat sich geändert. Die Ziele erneut prüfen.|A transmissão mudou. Verifique os destinos de novo.
{0} is still being sent.|{0} se sigue enviando.|{0} est toujours diffusé.|{0} wird weiter gesendet.|{0} continua sendo enviado.
Check stream|Revisar transmisión|Vérifier la diffusion|Stream prüfen|Verificar transmissão
Check recording|Revisar grabación|Vérifier l’enregistrement|Aufnahme prüfen|Verificar gravação
Check capture|Revisar captura|Vérifier la capture|Aufzeichnung prüfen|Verificar captura
Stream interrupted.|Transmisión interrumpida.|Diffusion interrompue.|Stream unterbrochen.|Transmissão interrompida.
Stream interrupted. Check the receiver.|Transmisión interrumpida. Revisa el receptor.|Diffusion interrompue. Vérifiez le récepteur.|Stream unterbrochen. Empfänger prüfen.|Transmissão interrompida. Verifique o receptor.
Stream encoder stopped or connection failed; endpoint not logged.|El codificador se detuvo o falló la conexión. La dirección no se registró.|L’encodeur s’est arrêté ou la connexion a échoué. L’adresse n’a pas été journalisée.|Encoder gestoppt oder Verbindung fehlgeschlagen. Die Adresse wurde nicht protokolliert.|O codificador parou ou a conexão falhou. O endereço não foi registrado.
Stream could not start. Check encoder and destination; endpoint not logged.|No se pudo iniciar la transmisión. Revisa el codificador y el destino. La dirección no se registró.|La diffusion n’a pas pu démarrer. Vérifiez l’encodeur et la destination. L’adresse n’a pas été journalisée.|Der Stream konnte nicht starten. Encoder und Ziel prüfen. Die Adresse wurde nicht protokolliert.|Não foi possível iniciar a transmissão. Verifique o codificador e o destino. O endereço não foi registrado.
Selected audio input is no longer ready.|La entrada de audio elegida ya no está lista.|L’entrée audio choisie n’est plus prête.|Der gewählte Audioeingang ist nicht mehr bereit.|A entrada de áudio escolhida não está mais pronta.
Encoder stop unconfirmed. Check the destination now.|No se confirmó la parada del codificador. Revisa el destino ahora.|Arrêt de l’encodeur non confirmé. Vérifiez la destination maintenant.|Encoder-Stopp nicht bestätigt. Das Ziel jetzt prüfen.|Parada do codificador não confirmada. Verifique o destino agora.
Black and silence written locally. Check picture and sound at the receiver.|Se escribió negro y silencio en este equipo. Revisa imagen y sonido en el receptor.|Noir et silence écrits localement. Vérifiez l’image et le son au récepteur.|Schwarzbild und Stille lokal geschrieben. Bild und Ton am Empfänger prüfen.|Preto e silêncio gravados localmente. Verifique imagem e som no receptor.
Safety output incomplete. Check picture and sound at the receiver.|Salida de seguridad incompleta. Revisa imagen y sonido en el receptor.|Sortie de sécurité incomplète. Vérifiez l’image et le son au récepteur.|Sicherheitsausgabe unvollständig. Bild und Ton am Empfänger prüfen.|Saída de segurança incompleta. Verifique imagem e som no receptor.
Receiver picture and sound unconfirmed. Check the destination now.|Imagen y sonido sin confirmar en el receptor. Revisa el destino ahora.|Image et son non confirmés au récepteur. Vérifiez la destination maintenant.|Bild und Ton am Empfänger nicht bestätigt. Das Ziel jetzt prüfen.|Imagem e som não confirmados no receptor. Verifique o destino agora.
Waiting for protected frame.|Esperando la imagen protegida.|En attente de l’image protégée.|Wartet auf das geschützte Bild.|Aguardando o quadro protegido.
Protection queued locally.|Protección en cola en este equipo.|Protection en file d’attente locale.|Schutz lokal eingereiht.|Proteção na fila local.
Control written locally. Check the receiver.|Control escrito en este equipo. Revisa el receptor.|Commande écrite localement. Vérifiez le récepteur.|Steuerung lokal geschrieben. Empfänger prüfen.|Controle gravado localmente. Verifique o receptor.
""";
}
