using Studio.Core;
namespace PresenterStudio;

/// <summary>
/// No file is written without end. Before an MP4 is as long as one can be, or as large as its drive takes, the recording goes on in a new file, see RecordingParts.
/// Only a drive that is almost full ends a recording, and so does an AVI at its size. It is closed while that is still possible, so it is whole, and that is no fault.
/// The desk says so ten minutes before, and afterwards it says why. A stream beside it goes on.
/// </summary>
public partial class MainWindow{
 internal const string LongestReached="The recording limit is reached",DriveFull="The drive is almost full",FileFull="This drive takes no file over 4 GB";
 const string EndsSoon="This recording will end by itself soon. Start a new one at a good moment.",
  FullSoon="The drive is almost full. The recording will end by itself before the drive is full. Save the next one on another drive.",
  NoRoom="The drive is almost full. Choose another drive.";
 // Checks use another drive and another length. The drive is asked about the place of the recording and about the file that is being written, if there is one yet.
 Func<string,string?,RecordingRoom.Look?> askDrive=RecordingRoom.Read;TimeSpan askDriveEvery=RecordingRoom.Every;int longestRecording=EncoderReady.LongestSeconds;
 RecordingRoom? recordingRoom;
 /// <summary>What has been said about the end of this recording, and the picture at which there was last a reason to.</summary>
 readonly HashSet<string> recordingSaid=[];int recordingSaidAt;

 /// <summary>The most that a recording takes, in bytes a second. An MP4 of still slides takes far less.</summary>
 internal static long RecordingRate(int width,int height,int fps,bool mp4,bool audio)=>
  mp4?EncoderReady.VideoBits(width)/8+(audio?EncoderReady.SoundBytes:0):(long)((width*3+3)&~3)*height*fps;
 long RecordingRate(bool mp4)=>RecordingRate(captureWidth,captureHeight,captureFps,mp4,recordingWithAudio);
 /// <summary>What the drive said is some seconds old, and it is asked again some seconds later. As much as is written in both has to fit.</summary>
 double DriveWait=>2*askDriveEvery.TotalSeconds;
 /// <summary>Whether the drive may not take so many more seconds, or not even all that is still to come if the recording ends with this file. Never so if the drive does not answer.</summary>
 bool DriveShort(double seconds)=>recorder is {} writer&&recordingRoom?.Last is {} drive&&drive.Short(writer.Splits&&noNextFile==null?seconds:Math.Min(seconds,(double)writer.Left/captureFps),RecordingRate(writer is not AviWriter));
 bool FileShort(double seconds)=>recorder is {} writer&&recordingRoom?.Last is {} drive&&drive.FileShort(seconds,RecordingRate(writer is not AviWriter));
 /// <summary>Why the recording has to end now. Null as long as it can go on. At the longest time as many pictures stay free as a normal stop may still hand over.</summary>
 string? RecordingOver()=>recorder is not {} writer?null:DriveShort(DriveWait)?DriveFull:writer.Left<=CaptureStop.Most?LongestReached:FileShort(DriveWait)?FileFull:null;
 /// <param name="Timed">The time left is certain. For a drive it is not, since a picture that moves takes far more than one that does not: its last ten minutes can be hours, so the running time stays in sight.</param>
 readonly record struct RecordingEnd(string Label,string Advice,bool Timed,bool LastMinute);
 /// <summary>In the last ten minutes of a recording that ends by itself: a word for it, and what to do. A new file is no end, unless it could not be opened.</summary>
 RecordingEnd? RecordingEndsSoon(){
  if(recorder is not {} writer)return null;
  if(DriveShort(600))return new(T("Low space"),T(FullSoon),false,DriveShort(60));
  if(writer.Splits&&noNextFile==null)return null;
  int minutes=writer.Left/captureFps/60;string advice=(noNextFile!=null?T("No new file could be opened")+": "+noNextFile+" ":"")+T(EndsSoon);
  if(minutes>10)return noNextFile!=null?new(T("Check recording"),advice,false,true):null; // The largest file is almost reached. When, depends on the pictures.
  return new(minutes==0?T("Less than 1 min left"):minutes==1?T("1 min left"):string.Format(T("{0} min left"),minutes),advice,true,minutes==0);
 }
 /// <summary>After every picture. If the recording ends, that is in the same step, so nothing is due and missing in it.</summary>
 void KeepRecordingLimits(){
  if(recorder is not {} writer)return;
  if(RecordingOver() is {} over){
   recordingNotes.Add(new("Recording ended",EndedBy(over,false),DateTime.Now,over));
   StopRecording();return;
  }
  if(nextFile==null&&writer.Frames>=nextFileFrom&&NextFileDue(writer))ContinueInNewFile();
  // Each reason is said once, and once more in the last minute. A drive can get room again: after a minute without a reason the next one is new.
  if(RecordingEndsSoon() is {} soon){recordingSaidAt=writer.Frames;if(recordingSaid.Add(SaidKey(soon)))SayForRecording(soon.Advice,true);}
  else if(writer.Frames-recordingSaidAt>60*captureFps)recordingSaid.Clear();
 }
 /// <summary>Why a recording ended by itself. That it is saved is only added when all of its files are closed and whole.</summary>
 string EndedBy(string over,bool whole)=>T(over)+"."+(whole?" "+T("The recording up to then is saved."):"")+(over!=DriveFull&&noNextFile!=null?" "+T("No new file could be opened")+": "+noNextFile:"");
 void RecordingIsWhole(){for(int i=0;i<recordingNotes.Count;i++)if(recordingNotes[i] is {Limit:{} over,Past:false} note)recordingNotes[i]=note with{Text=EndedBy(over,true)};}
 static string SaidKey(RecordingEnd end)=>end.Advice+(end.LastMinute?"!":"");
 void SayForRecording(string words,bool warn){state.Text=words;if(warn)state.Foreground=Warn;}
 /// <summary>What is said when a recording begins that will end by itself soon, or for which the drive may not last. Empty otherwise.</summary>
 string RoomAtStart(IProgramRecorder writer){
  recordingSaid.Clear();recordingSaidAt=0;
  if(RecordingEndsSoon() is {} soon){recordingSaid.Add(SaidKey(soon));return "    "+soon.Advice;}
  if(recordingRoom?.Last is not {} drive)return "";
  return (writer.Splits&&drive.Largest<long.MaxValue?"    "+T("This drive takes no file over 4 GB, so the recording goes on in new files."):"")+(RoomFor(drive,writer is not AviWriter) is {} room?"    "+room:"");
 }
 /// <summary>How long a drive lasts at least. Null if that is as long as the longest file.</summary>
 string? RoomFor(RecordingRoom.Look drive,bool mp4){
  double minutes=Math.Floor((drive.Free-RecordingRoom.Reserve)/60d/RecordingRate(mp4));
  return minutes*60>=longestRecording?null:string.Format(T("Room for at least {0} min."),Math.Max(0,minutes));
 }
 /// <summary>Not even a minute fits, nor a whole AVI.</summary>
 bool NoRoomFor(RecordingRoom.Look drive,bool mp4)=>drive.Short(60,RecordingRate(mp4))&&(mp4||drive.Free-RecordingRoom.Reserve<AviWriter.Largest);
 /// <summary>For the window in which slides are allowed to record: what their folder has room for. Empty if that is as much as the longest file takes.</summary>
 (string Text,bool Warns) FolderRoom(RecordingRoom.Look? drive)=>drive is not {} seen?(T("Recording folder is unavailable. Choose it again."),true):NoRoomFor(seen,true)?(T(NoRoom),true):(RoomFor(seen,true)??"",false);
 /// <summary>For the status window: what is free on the drive of the running recording. Empty if it does not say.</summary>
 string RecordingFree()=>recordingRoom?.Last is {} drive?"    "+string.Format(T("{0} GB free"),(drive.Free/1e9).ToString(drive.Free<100_000_000_000?"0.0":"0")):"";
 /// <summary>For the status window: what is wrong with a recording that runs. Empty if nothing is.</summary>
 string RecordingRemarks()=>(RecordingEndsSoon() is {} soon?"    "+soon.Label+". "+soon.Advice:"")+string.Concat(recordingNotes.Select(note=>"    "+(note.Past?note.At.ToString("t")+" "+T(note.Title)+": ":"")+note.Text));
 /// <summary>For the quality window: how much room a recording takes, and when it goes on in a new file.</summary>
 string RecordingSizeNote(int width,int height,int fps)=>string.Format(T("An MP4 takes up to about {0} GB an hour. After {1} hours, or at 4 GB on a drive that takes no larger file, the recording goes on in a new file."),
  (RecordingRate(width,height,fps,true,true)*3600/1e9).ToString("0.0"),EncoderReady.LongestSeconds/3600);

 const string RecordingLimitPhrases="""
The recording limit is reached|Se alcanzó el límite de grabación|La limite d’enregistrement est atteinte|Die Aufnahmegrenze ist erreicht|O limite de gravação foi atingido
The drive is almost full|La unidad está casi llena|Le lecteur est presque plein|Das Laufwerk ist fast voll|A unidade está quase cheia
This drive takes no file over 4 GB|Esta unidad no admite archivos de más de 4 GB|Ce lecteur n’accepte pas de fichier de plus de 4 Go|Dieses Laufwerk lässt keine Datei über 4 GB zu|Esta unidade não aceita arquivos com mais de 4 GB
This recording will end by itself soon. Start a new one at a good moment.|Esta grabación terminará sola pronto. Inicia otra en un buen momento.|Cet enregistrement s’arrêtera bientôt de lui-même. Lancez-en un autre au bon moment.|Diese Aufnahme endet bald von selbst. In einem passenden Moment eine neue starten.|Esta gravação vai terminar sozinha em breve. Inicie outra em um bom momento.
The drive is almost full. The recording will end by itself before the drive is full. Save the next one on another drive.|La unidad está casi llena. La grabación terminará sola antes de que se llene. Guarda la siguiente en otra unidad.|Le lecteur est presque plein. L’enregistrement s’arrêtera de lui-même avant que le lecteur soit plein. Enregistrez le suivant sur un autre lecteur.|Das Laufwerk ist fast voll. Die Aufnahme endet von selbst, bevor es voll ist. Die nächste auf einem anderen Laufwerk speichern.|A unidade está quase cheia. A gravação vai terminar sozinha antes que ela encha. Salve a próxima em outra unidade.
The drive is almost full. Choose another drive.|La unidad está casi llena. Elige otra unidad.|Le lecteur est presque plein. Choisissez un autre lecteur.|Das Laufwerk ist fast voll. Ein anderes Laufwerk wählen.|A unidade está quase cheia. Escolha outra unidade.
Continue in a new file|Continuar en un archivo nuevo|Continuer dans un nouveau fichier|In neuer Datei fortsetzen|Continuar em um novo arquivo
{0} is saved. The recording goes on in {1}.|{0} está guardado. La grabación sigue en {1}.|{0} est sauvegardé. L’enregistrement continue dans {1}.|{0} ist gespeichert. Die Aufnahme geht in {1} weiter.|{0} está salvo. A gravação segue em {1}.
No new file could be opened|No se pudo abrir un archivo nuevo|Aucun nouveau fichier n’a pu être ouvert|Es ließ sich keine neue Datei öffnen|Não foi possível abrir um novo arquivo
The recording goes on in the same file.|La grabación sigue en el mismo archivo.|L’enregistrement continue dans le même fichier.|Die Aufnahme geht in derselben Datei weiter.|A gravação segue no mesmo arquivo.
This drive takes no file over 4 GB, so the recording goes on in new files.|Esta unidad no admite archivos de más de 4 GB, así que la grabación sigue en archivos nuevos.|Ce lecteur n’accepte pas de fichier de plus de 4 Go : l’enregistrement continue dans de nouveaux fichiers.|Dieses Laufwerk lässt keine Datei über 4 GB zu, darum geht die Aufnahme in neuen Dateien weiter.|Esta unidade não aceita arquivos com mais de 4 GB, então a gravação segue em novos arquivos.
An MP4 takes up to about {0} GB an hour. After {1} hours, or at 4 GB on a drive that takes no larger file, the recording goes on in a new file.|Un MP4 ocupa como máximo unos {0} GB por hora. Tras {1} horas, o a los 4 GB en una unidad que no admite archivos mayores, la grabación sigue en un archivo nuevo.|Un MP4 prend au plus environ {0} Go par heure. Après {1} heures, ou à 4 Go sur un lecteur qui n’accepte pas de fichier plus gros, l’enregistrement continue dans un nouveau fichier.|Eine MP4 braucht höchstens etwa {0} GB pro Stunde. Nach {1} Stunden, oder bei 4 GB auf einem Laufwerk, das keine größere Datei zulässt, geht die Aufnahme in einer neuen Datei weiter.|Um MP4 ocupa no máximo cerca de {0} GB por hora. Após {1} horas, ou aos 4 GB em uma unidade que não aceita arquivos maiores, a gravação segue em um novo arquivo.
Low space|Poco espacio|Peu d’espace|Wenig Platz|Pouco espaço
{0} min left|Quedan {0} min|Reste {0} min|Noch {0} min|Restam {0} min
1 min left|Queda 1 min|Reste 1 min|Noch 1 min|Resta 1 min
Less than 1 min left|Queda menos de 1 min|Reste moins de 1 min|Weniger als 1 min|Resta menos de 1 min
Room for at least {0} min.|Hay espacio para {0} min como mínimo.|De la place pour au moins {0} min.|Platz für mindestens {0} min.|Há espaço para pelo menos {0} min.
{0} GB free|{0} GB libres|{0} Go libres|{0} GB frei|{0} GB livres
{0} files|{0} archivos|{0} fichiers|{0} Dateien|{0} arquivos
Recording ended|Grabación terminada|Enregistrement terminé|Aufnahme beendet|Gravação encerrada
Ended by itself|Terminó sola|Arrêté de lui-même|Von selbst beendet|Terminou sozinha
The recording up to then is saved.|La grabación hasta ese momento está guardada.|L’enregistrement jusque-là est sauvegardé.|Die Aufnahme bis dahin ist gespeichert.|A gravação até esse momento está salva.
Recording did not start|La grabación no se inició|L’enregistrement n’a pas démarré|Aufnahme nicht gestartet|A gravação não começou
Stream did not start|La transmisión no se inició|La diffusion n’a pas démarré|Stream nicht gestartet|A transmissão não começou
Did not start|No se inició|N’a pas démarré|Nicht gestartet|Não começou
Starting recording…|Iniciando la grabación…|Démarrage de l’enregistrement…|Aufnahme wird gestartet…|Iniciando a gravação…
The recording did not start. No recording was made.|La grabación no se inició. No se grabó nada.|L’enregistrement n’a pas démarré. Rien n’a été enregistré.|Die Aufnahme wurde nicht gestartet. Es wurde nichts aufgenommen.|A gravação não começou. Nada foi gravado.
Wait until the last recording is closed.|Espera a que se cierre la grabación anterior.|Attendez que l’enregistrement précédent soit fermé.|Warten, bis die letzte Aufnahme abgeschlossen ist.|Aguarde o fechamento da gravação anterior.
Closing the recording file…|Cerrando el archivo de grabación…|Fermeture du fichier d’enregistrement…|Die Aufnahmedatei wird abgeschlossen…|Fechando o arquivo de gravação…
Recording saved|Grabación guardada|Enregistrement sauvegardé|Aufnahme gespeichert|Gravação salva
Recording stopped early|La grabación se detuvo antes de tiempo|Enregistrement arrêté trop tôt|Aufnahme vorzeitig beendet|Gravação interrompida antes do fim
The recording file could not be closed|No se pudo cerrar el archivo de grabación|Le fichier d’enregistrement n’a pas pu être fermé|Die Aufnahmedatei konnte nicht abgeschlossen werden|Não foi possível fechar o arquivo de gravação
{0} s of sound missing|Faltan {0} s de sonido|{0} s de son manquent|{0} s Ton fehlen|Faltam {0} s de som
Check the saved recording before continuing.|Revisa la grabación guardada antes de continuar.|Vérifiez l’enregistrement sauvegardé avant de continuer.|Vor dem Weitermachen die gespeicherte Aufnahme prüfen.|Verifique a gravação salva antes de continuar.
Stopped early. Check the saved recording.|Se detuvo antes de tiempo. Revisa la grabación guardada.|Arrêté trop tôt. Vérifiez l’enregistrement sauvegardé.|Vorzeitig beendet. Die gespeicherte Aufnahme prüfen.|Interrompida antes do fim. Verifique a gravação salva.
Capture fell behind|La captura se retrasó|La capture a pris du retard|Erfassung kam nicht mit|A captura ficou para trás
Capture interrupted|Captura interrumpida|Capture interrompue|Erfassung unterbrochen|Captura interrompida
Capture queue full|Cola de captura llena|File de capture pleine|Warteschlange der Erfassung voll|Fila de captura cheia
Protection unconfirmed|Protección sin confirmar|Protection non confirmée|Schutz nicht bestätigt|Proteção não confirmada
Writer failed|Falló la escritura|Échec de l’écriture|Schreiben fehlgeschlagen|Falha na escrita
The recording helper gave an answer that does not belong to this recording. Reinstall PaxCue.|El módulo de grabación dio una respuesta que no corresponde a esta grabación. Reinstala PaxCue.|Le module d’enregistrement a donné une réponse qui ne correspond pas à cet enregistrement. Réinstallez PaxCue.|Das Aufnahmemodul hat eine Antwort gegeben, die nicht zu dieser Aufnahme gehört. PaxCue neu installieren.|O módulo de gravação deu uma resposta que não pertence a esta gravação. Reinstale o PaxCue.
The recording helper does not belong to this version of PaxCue. Reinstall PaxCue.|El módulo de grabación no corresponde a esta versión de PaxCue. Reinstala PaxCue.|Le module d’enregistrement ne correspond pas à cette version de PaxCue. Réinstallez PaxCue.|Das Aufnahmemodul gehört nicht zu dieser PaxCue-Version. PaxCue neu installieren.|O módulo de gravação não pertence a esta versão do PaxCue. Reinstale o PaxCue.
The recording helper ended before its file was open. Try again.|El módulo de grabación terminó antes de abrir su archivo. Inténtalo de nuevo.|Le module d’enregistrement s’est arrêté avant d’ouvrir son fichier. Réessayez.|Das Aufnahmemodul endete, bevor seine Datei offen war. Noch einmal versuchen.|O módulo de gravação terminou antes de abrir o arquivo. Tente novamente.
The recording helper could not open its file|El módulo de grabación no pudo abrir su archivo|Le module d’enregistrement n’a pas pu ouvrir son fichier|Das Aufnahmemodul konnte seine Datei nicht öffnen|O módulo de gravação não conseguiu abrir o arquivo
The recording helper did not open its file in time. Try again.|El módulo de grabación no abrió su archivo a tiempo. Inténtalo de nuevo.|Le module d’enregistrement n’a pas ouvert son fichier à temps. Réessayez.|Das Aufnahmemodul hat seine Datei nicht rechtzeitig geöffnet. Noch einmal versuchen.|O módulo de gravação não abriu o arquivo a tempo. Tente novamente.
Windows media encoder not installed|El codificador multimedia de Windows no está instalado|L’encodeur multimédia de Windows n’est pas installé|Der Medienencoder von Windows ist nicht installiert|O codificador de mídia do Windows não está instalado
Cannot start media encoder|No se puede iniciar el codificador multimedia|Impossible de démarrer l’encodeur multimédia|Der Medienencoder lässt sich nicht starten|Não é possível iniciar o codificador de mídia
MP4 encoder unavailable|El codificador MP4 no está disponible|L’encodeur MP4 n’est pas disponible|Der MP4-Encoder ist nicht verfügbar|O codificador MP4 não está disponível
Encoder could not keep up; recording stopped before losing additional frames.|El codificador no dio abasto. La grabación se detuvo antes de perder más imágenes.|L’encodeur n’a pas suivi. L’enregistrement s’est arrêté avant de perdre d’autres images.|Der Encoder kam nicht mit. Die Aufnahme wurde beendet, bevor weitere Bilder verloren gingen.|O codificador não acompanhou. A gravação parou antes de perder mais imagens.
Encoder input flush timed out|El codificador no aceptó a tiempo las últimas imágenes|L’encodeur n’a pas accepté à temps les dernières images|Der Encoder hat die letzten Bilder nicht rechtzeitig angenommen|O codificador não aceitou a tempo as últimas imagens
Encoder finalization timed out|El codificador no terminó a tiempo|L’encodeur n’a pas terminé à temps|Der Encoder wurde nicht rechtzeitig fertig|O codificador não terminou a tempo
MP4 finalization failed|No se pudo terminar el archivo MP4|Le fichier MP4 n’a pas pu être terminé|Die MP4-Datei ließ sich nicht abschließen|Não foi possível concluir o arquivo MP4
Disk could not keep up; recording stopped before losing additional frames.|El disco no dio abasto. La grabación se detuvo antes de perder más imágenes.|Le disque n’a pas suivi. L’enregistrement s’est arrêté avant de perdre d’autres images.|Das Laufwerk kam nicht mit. Die Aufnahme wurde beendet, bevor weitere Bilder verloren gingen.|O disco não acompanhou. A gravação parou antes de perder mais imagens.
AVI frame writer unavailable|No se puede seguir escribiendo el archivo AVI|Impossible de continuer à écrire le fichier AVI|Die AVI-Datei lässt sich nicht weiter schreiben|Não é possível continuar a gravar o arquivo AVI
AVI finalization failed; partial retained at|No se pudo terminar el archivo AVI. Lo grabado está en|Le fichier AVI n’a pas pu être terminé. La partie enregistrée se trouve dans|Die AVI-Datei ließ sich nicht abschließen. Das Aufgenommene liegt unter|Não foi possível concluir o arquivo AVI. O que foi gravado está em
The recording destination is already in use. Choose a new file.|El destino de la grabación ya está en uso. Elige un archivo nuevo.|La destination de l’enregistrement est déjà utilisée. Choisissez un nouveau fichier.|Das Aufnahmeziel ist schon belegt. Eine neue Datei wählen.|O destino da gravação já está em uso. Escolha um novo arquivo.
The recording destination changed during setup. Choose a different file.|El destino de la grabación cambió durante la preparación. Elige otro archivo.|La destination de l’enregistrement a changé pendant la préparation. Choisissez un autre fichier.|Das Aufnahmeziel hat sich beim Einrichten geändert. Eine andere Datei wählen.|O destino da gravação mudou durante a preparação. Escolha outro arquivo.
Choose a regular recording file, not a link.|Elige un archivo de grabación normal, no un enlace.|Choisissez un fichier d’enregistrement normal, pas un lien.|Eine gewöhnliche Aufnahmedatei wählen, keine Verknüpfung.|Escolha um arquivo de gravação comum, não um link.
Recording destination changed. The completed recording is at|El destino de la grabación cambió. La grabación completa está en|La destination de l’enregistrement a changé. L’enregistrement complet se trouve dans|Das Aufnahmeziel hat sich geändert. Die vollständige Aufnahme liegt unter|O destino da gravação mudou. A gravação completa está em
A file appeared at the recording destination. The completed recording is at|Apareció un archivo en el destino de la grabación. La grabación completa está en|Un fichier est apparu à la destination de l’enregistrement. L’enregistrement complet se trouve dans|Am Aufnahmeziel ist eine andere Datei aufgetaucht. Die vollständige Aufnahme liegt unter|Apareceu um arquivo no destino da gravação. A gravação completa está em
Application audio adapter unavailable|El módulo de sonido de PaxCue no está disponible|Le module de son de PaxCue n’est pas disponible|Das Tonmodul von PaxCue ist nicht verfügbar|O módulo de som do PaxCue não está disponível
Cannot start app audio helper|No se puede iniciar el módulo de sonido de PaxCue|Impossible de démarrer le module de son de PaxCue|Das Tonmodul von PaxCue lässt sich nicht starten|Não é possível iniciar o módulo de som do PaxCue
App audio ended|El sonido de PaxCue terminó|Le son de PaxCue s’est arrêté|Der Ton von PaxCue endete|O som do PaxCue terminou
Choose the file extension matching the selected recording format.|Elige la extensión de archivo que corresponde al formato de grabación.|Choisissez l’extension de fichier qui correspond au format d’enregistrement.|Die Dateiendung wählen, die zum Aufnahmeformat passt.|Escolha a extensão de arquivo que corresponde ao formato de gravação.
Stop recording and wait for finalization before changing quality.|Detén la grabación y espera a que se cierre antes de cambiar la calidad.|Arrêtez l’enregistrement et attendez sa fermeture avant de changer la qualité.|Vor dem Ändern der Qualität die Aufnahme stoppen und warten, bis sie abgeschlossen ist.|Pare a gravação e aguarde o fechamento antes de mudar a qualidade.
Wait for recording finalization before closing PaxCue.|Espera a que se cierre la grabación antes de cerrar PaxCue.|Attendez la fermeture de l’enregistrement avant de fermer PaxCue.|Vor dem Schließen von PaxCue warten, bis die Aufnahme abgeschlossen ist.|Aguarde o fechamento da gravação antes de fechar o PaxCue.
Wait for stream connection or finalization before closing.|Espera a que la transmisión se conecte o termine antes de cerrar.|Attendez que la diffusion soit connectée ou terminée avant de fermer.|Vor dem Schließen warten, bis der Stream verbunden oder beendet ist.|Aguarde a transmissão conectar ou terminar antes de fechar.
A slide with Stop recording and then Start recording closes the file and begins a new one.|Una diapositiva con Detener grabación y después Iniciar grabación cierra el archivo y empieza otro.|Une diapositive avec Arrêter l’enregistrement puis Démarrer l’enregistrement ferme le fichier et en commence un autre.|Eine Folie mit „Aufnahme stoppen“ und danach „Aufnahme starten“ schließt die Datei ab und beginnt eine neue.|Um slide com Parar gravação e depois Iniciar gravação fecha o arquivo e começa outro.
""";
}
