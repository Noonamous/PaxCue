using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;

// What the operator is told about the sound that the recording and each destination really get, see SoundLevel. It is only said and shown. Nothing is stopped, muted or changed by it.
public partial class MainWindow{
 const string SoundRowName="Captured audio",NoInputSound="No sound from the local input.",NothingHeard="No sound was recorded.";
 /// <summary>The same one for all files of a recording. Null for one without sound, and when none runs.</summary>
 SoundLevel? recordingLevel;
 /// <summary>Of everything that is being recorded or sent with sound.</summary>
 IEnumerable<SoundLevel> SoundLevels=>streamRoutes.Select(route=>route.Level).Append(recordingLevel).OfType<SoundLevel>();
 /// <summary>All destinations get the same sound. The one that has had none for the longest time speaks for them.</summary>
 SoundLevel? StreamLevel=>streamRoutes.Select(route=>route.Level).OfType<SoundLevel>().MaxBy(level=>level.Quiet);
 /// <summary>For something that begins now. Null if it was chosen without sound.</summary>
 SoundLevel? NewLevel(bool app,bool input)=>!app&&!input?null:new(input,input&&SoundLevels.Any(level=>level.Heard));
 /// <summary>PaxCue's own sound alone is only missing while a song plays. Most of a service has none.</summary>
 bool SoundExpected(SoundLevel level)=>level.Input?!audioInput.Muted:media.SongHeard;
 /// <summary>How much sound has passed since the end of the last picture, in seconds: at least that of the pictures that are due now, and more as the desk is late. See PcmFanout.</summary>
 /// <param name="before">So many pictures are in the recording or were sent.</param>
 static double SoundSince(int due,int before,int fps,double running)=>Math.Max(due/(double)fps,running-before/(double)fps);
 void Hear(SoundLevel? level,byte[] mix,byte[] own){if(level!=null)level.Add(mix,own,SoundExpected(level));}
 static string Lasting(TimeSpan time)=>time.TotalHours>=1?(int)time.TotalHours+time.ToString(@"\:mm\:ss"):time.ToString(@"m\:ss");
 /// <summary>What is to be said about one level. With a time no sound arrives although one was chosen. Without one it is muted on purpose.</summary>
 readonly record struct SoundState(SoundLevel Of,string Word,string Advice,TimeSpan? Time=null){
  internal bool Missing=>Time!=null;
  internal string Fact=>Time is {} time?string.Format(T("No sound for {0}"),Lasting(time)):Word;
  internal string All=>Missing?Fact+". "+Advice:Advice;
 }
 /// <param name="Apart">Only one of them has no sound although it should. Then it is said which.</param>
 readonly record struct SoundPair(SoundState? Sent,SoundState? Taped,bool Apart){
  bool Stream=>Taped is not {} tape||Sent is {Missing:true} sent&&!(tape.Time>sent.Time);
  /// <summary>What matters most of both: the longer silence, else a mute.</summary>
  internal SoundState? Most=>Stream?Sent:Taped;
  internal string About=>Apart?T(Stream?"Streaming":"Recording")+": ":"";
 }
 SoundState? SoundSays(SoundLevel? level){
  if(level==null)return null;
  if(level.Silent)return new(level,T("No sound"),T(
   !level.Input?"PaxCue is playing. Check its volume here and in Windows.":
   audioInput.Gain<.005?"Capture gain is at 0%.":"Check the mixing desk, the cable and the chosen input."),level.Quiet);
  if(level.Input)return InputMuteOwner(audioInput) is {} owner?new(level,T("Input muted"),owner):null;
  return media.Muted||media.Volume<.005?new(level,T("PaxCue muted"),T("PaxCue is muted or its volume is at 0%.")):null;
 }
 SoundPair SoundNow()=>SoundNow(recorder!=null&&!RecordingInterrupted,StreamSending);
 SoundPair SoundNow(bool recording,bool streaming){
  var sent=streaming?SoundSays(StreamLevel):null;var taped=recording?SoundSays(recordingLevel):null;
  // If the other one has had no sound for a while either, both lack it, even if that is not remarkable there yet.
  return new(sent,taped,recording&&streaming&&(sent is {Missing:true}&&recordingLevel is not {Still:true}||taped is {Missing:true}&&StreamLevel is not {Still:true}));
 }
 /// <summary>Without the length of the silence, for what stands still while it is read.</summary>
 static string SoundSentence(SoundPair sound)=>sound.Most is {} most?sound.About+most.Word+". "+most.Advice:"";
 /// <summary>The level of which it was last said that no sound arrives.</summary>
 SoundLevel? soundMissed;
 /// <summary>Twice a second. The line at the bottom says once that no sound arrives, and once that it is back. After a mute, a stop or the end of a song it says nothing.</summary>
 void WatchSound(){
  var sound=SoundNow();
  if(sound.Most is {Missing:true} missing){if(soundMissed==null)SayForRecording(SoundSentence(sound),true);soundMissed=missing.Of;return;}
  if(soundMissed is {Sounds:true} back&&SoundExpected(back)&&SoundLevels.Contains(back))SayForRecording(T("Sound is back."),false);
  soundMissed=null;
 }
 /// <summary>For the line of one destination: a word if something else stands there too, else all of it.</summary>
 (string Word,string All,bool Warns) SoundNote(SoundLevel? level)=>
  SoundSays(level) is {} said?(said.Fact,said.All,said.Missing):
  level?.TooLoud==true?(T("Too loud"),T("Too loud")+". "+T("Turn down the mixing desk or the capture gain."),true):
  level?.Unheard==true?(T(NoInputSound),T(NoInputSound),false):("","",false);
 /// <summary>For the status window: what is to be said about the sound, else what its queues have lost. The level is a bar beside it.</summary>
 HealthItem SoundRow(bool chosen,long missing,long dropped){
  if(!chosen)return new(SoundRowName,T("Off"),"",TextMuted);
  string lost=$"{missing/192d:N0} ms {T("missing")}    {dropped/192d:N0} ms {T("dropped")}";bool loses=missing+dropped>=19_200;var sound=SoundNow(); // From a tenth of a second on, as at the end of a recording.
  // Too loud comes and goes. It is no alert here, so that their number stands still.
  var (value,detail,ink)=sound.Most is {} said?(said.Fact,sound.About+said.Advice,said.Missing?Warn:TextMain):
   SoundLevels.Any(level=>level.TooLoud)?(T("Too loud"),T("Turn down the mixing desk or the capture gain."),TextMain):
   (lost,T(SoundLevels.Any(level=>level.Unheard)?NoInputSound:"Local recording and stream audio queues"),Good);
  return new(SoundRowName,value,detail+(loses&&value!=lost?"    "+lost:""),loses?Warn:ink,sound.Most?.Of??recordingLevel??StreamLevel);
 }
 /// <summary>What a screen reader gets instead of the bar.</summary>
 static string SoundWord(SoundLevel level)=>T(level.Level>0?"Sound coming in":"No sound");
 /// <summary>How loud it is, in steps, so that it is not drawn anew all the time.</summary>
 sealed class LevelBar:DrawnElement{
  const int Steps=24;int step;bool loud;
  internal LevelBar(){Width=150;Height=6;HorizontalAlignment=HorizontalAlignment.Left;VerticalAlignment=VerticalAlignment.Center;}
  internal void Show(SoundLevel? level){
   Visibility=level==null?Visibility.Hidden:Visibility.Visible;if(level==null)return;
   int next=(int)Math.Ceiling(level.Level*Steps);if(next==step&&level.TooLoud==loud)return;
   (step,loud)=(next,level.TooLoud);InvalidateVisual();
  }
  protected override void OnRender(DrawingContext d){
   double round=ActualHeight/2;d.DrawRoundedRectangle(Ui.Edge,null,new Rect(0,0,ActualWidth,ActualHeight),round,round);
   if(step>0)d.DrawRoundedRectangle(loud?Warn:Good,null,new Rect(0,0,Math.Max(ActualHeight,ActualWidth*step/Steps),ActualHeight),round,round);
  }
 }
 /// <summary>The level of one destination, with a word before it, because a bar near a running time looks like progress.</summary>
 sealed class SoundLine:StackPanel{
  readonly TextBlock word=Ui.Words("Sound",12,TextMuted);readonly LevelBar bar=new();
  internal SoundLine(){Orientation=Orientation.Horizontal;Margin=new Thickness(0,3,0,0);word.Margin=new Thickness(0,0,8,0);Children.Add(word);Children.Add(bar);}
  /// <param name="who">The destination, for a screen reader.</param>
  /// <param name="chosen">Its stream has sound. Then the place stays free also while nothing is sent, so that nothing moves.</param>
  internal void Show(SoundLevel? level,string who,bool chosen){
   Visibility=!chosen?Visibility.Collapsed:level==null?Visibility.Hidden:Visibility.Visible;bar.Show(level);
   if(level!=null)AutomationProperties.SetName(word,who+SoundWord(level));
  }
 }

 const string CaptureSoundPhrases="""
No sound|Sin sonido|Aucun son|Kein Ton|Nenhum som
No sound for {0}|Lleva {0} sin sonido|Déjà {0} sans son|Schon {0} ohne Ton|Nenhum som há {0}
Input muted|Entrada silenciada|Entrée coupée|Eingang stumm|Entrada silenciada
PaxCue muted|PaxCue silenciado|Son de PaxCue coupé|PaxCue stumm|PaxCue silenciado
PaxCue is muted or its volume is at 0%.|PaxCue está silenciado o su volumen está al 0 %.|Le son de PaxCue est coupé ou à 0 %.|PaxCue ist stumm oder seine Lautstärke steht auf 0 %.|O PaxCue está silenciado ou com o volume em 0%.
Check the mixing desk, the cable and the chosen input.|Revisa la mesa de mezclas, el cable y la entrada elegida.|Vérifiez la table de mixage, le câble et l’entrée choisie.|Mischpult, Kabel und gewählten Eingang prüfen.|Verifique a mesa de som, o cabo e a entrada escolhida.
Capture gain is at 0%.|La ganancia de captura está al 0 %.|Le gain de capture est à 0 %.|Der Aufnahmepegel steht auf 0 %.|O ganho de captura está em 0%.
PaxCue is playing. Check its volume here and in Windows.|PaxCue está reproduciendo. Revisa su volumen aquí y en Windows.|PaxCue joue de la musique. Vérifiez son volume ici et dans Windows.|PaxCue spielt. Die Lautstärke hier und in Windows prüfen.|O PaxCue está tocando. Verifique o volume aqui e no Windows.
Sound is back.|Vuelve a haber sonido.|Le son est revenu.|Der Ton ist wieder da.|O som voltou.
Sound|Sonido|Son|Ton|Som
Sound coming in|Llega sonido|Le son arrive|Ton kommt an|Som chegando
Too loud|Demasiado alto|Trop fort|Zu laut|Alto demais
Turn down the mixing desk or the capture gain.|Baja el nivel de la mesa de mezclas o la ganancia de captura.|Baissez le niveau de la table de mixage ou le gain de capture.|Mischpult oder Aufnahmepegel herunterregeln.|Abaixe o volume da mesa de som ou o ganho de captura.
No sound from the local input.|Ningún sonido de la entrada local.|Aucun son de l’entrée locale.|Kein Ton vom lokalen Eingang.|Nenhum som da entrada local.
No sound was recorded.|No se grabó ningún sonido.|Aucun son n’a été enregistré.|Es wurde kein Ton aufgenommen.|Nenhum som foi gravado.
No audio selected. The recording will be silent.|Sin audio seleccionado. La grabación será silenciosa.|Aucun son sélectionné. L’enregistrement sera muet.|Kein Ton ausgewählt. Die Aufnahme bleibt stumm.|Nenhum áudio selecionado. A gravação será silenciosa.
To record speech, first enable the local audio input.|Para grabar la voz, activa antes la entrada de audio local.|Pour enregistrer la parole, activez d’abord l’entrée audio locale.|Für Sprache zuerst den lokalen Audioeingang aktivieren.|Para gravar a fala, ative antes a entrada de áudio local.
MP4 without sound|MP4 sin sonido|MP4 sans son|MP4 ohne Ton|MP4 sem som
MP4 with PaxCue's sound (experimental)|MP4 con el sonido de PaxCue (experimental)|MP4 avec le son de PaxCue (expérimental)|MP4 mit dem Ton von PaxCue (experimentell)|MP4 com o som do PaxCue (experimental)
MP4 with the local audio input|MP4 con la entrada de audio local|MP4 avec l’entrée audio locale|MP4 mit dem lokalen Audioeingang|MP4 com a entrada de áudio local
MP4 with PaxCue's sound and the local audio input|MP4 con el sonido de PaxCue y la entrada de audio local|MP4 avec le son de PaxCue et l’entrée audio locale|MP4 mit dem Ton von PaxCue und dem lokalen Audioeingang|MP4 com o som do PaxCue e a entrada de áudio local
AVI without sound (large file)|AVI sin sonido (archivo grande)|AVI sans son (fichier volumineux)|AVI ohne Ton (große Datei)|AVI sem som (arquivo grande)
Recording and streaming from slides|Grabar y transmitir desde diapositivas|Enregistrement et diffusion depuis les diapositives|Aufnahme und Stream über Folien|Gravação e transmissão pelos slides
The video encoder is missing from this copy of PaxCue.|Falta el codificador de vídeo en esta copia de PaxCue.|L’encodeur vidéo manque dans cette copie de PaxCue.|In dieser Kopie von PaxCue fehlt der Video-Encoder.|Falta o codificador de vídeo nesta cópia do PaxCue.
Open this audio input? PaxCue only measures it. Nothing is played, recorded or sent yet. It replaces the input that is open now.|¿Abrir esta entrada de audio? PaxCue solo la mide. Aún no se reproduce, graba ni transmite nada. Sustituye a la entrada abierta ahora.|Ouvrir cette entrée audio ? PaxCue la mesure seulement. Rien n’est encore joué, enregistré ni diffusé. Elle remplace l’entrée ouverte actuellement.|Diesen Audioeingang öffnen? PaxCue misst ihn nur. Noch wird nichts wiedergegeben, aufgenommen oder gesendet. Er ersetzt den jetzt geöffneten Eingang.|Abrir esta entrada de áudio? O PaxCue apenas a mede. Nada é reproduzido, gravado ou enviado ainda. Ela substitui a entrada aberta agora.
The audio devices could not be listed.|No se pudieron buscar los dispositivos de audio.|Impossible de rechercher les appareils audio.|Die Audiogeräte ließen sich nicht auflisten.|Não foi possível procurar os dispositivos de áudio.
Select an input device first.|Elige primero un dispositivo de entrada.|Choisissez d’abord un périphérique d’entrée.|Zuerst ein Eingabegerät auswählen.|Escolha primeiro um dispositivo de entrada.
Capture gain (independent of audience playback)|Ganancia de captura (independiente de lo que oye el público)|Gain de capture (indépendant de ce que le public entend)|Aufnahmepegel (unabhängig von dem, was das Publikum hört)|Ganho de captura (independente do que o público ouve)
Selected local audio input disconnected|Se desconectó la entrada de audio local elegida|L’entrée audio locale choisie s’est déconnectée|Der gewählte lokale Audioeingang wurde getrennt|A entrada de áudio local escolhida foi desconectada
Capture could not keep time at the chosen quality. Use a lower resolution.|La captura no pudo seguir el ritmo con la calidad elegida. Usa una resolución menor.|La capture n’a pas pu suivre à la qualité choisie. Utilisez une résolution plus basse.|Die Aufnahme kam bei der gewählten Qualität nicht mit. Eine niedrigere Auflösung verwenden.|A captura não acompanhou na qualidade escolhida. Use uma resolução menor.
Slides may no longer record or stream with this input. Allow it again.|Las diapositivas ya no pueden grabar ni transmitir con esta entrada. Permítelo de nuevo.|Les diapositives ne peuvent plus enregistrer ni diffuser avec cette entrée. Autorisez-les à nouveau.|Folien dürfen mit diesem Eingang nicht mehr aufnehmen oder streamen. Neu erlauben.|Os slides não podem mais gravar nem transmitir com esta entrada. Permita de novo.
""";
}
