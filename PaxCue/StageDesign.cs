using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Live controls remain in reach as the operator scrolls through draft fields.
 Window StageSheet(string caption,FrameworkElement body,FrameworkElement actions,double width,double height,Func<bool>? interceptEscape=null){
  var root=new DockPanel{Margin=new Thickness(20,10,20,14)};
  DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
  root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false});
  var area=SystemParameters.WorkArea;
  var w=new Window{Title=T(caption),Owner=this,Width=Math.Min(width,area.Width),Height=Math.Min(height,area.Height),
   MinWidth=Math.Min(620,area.Width),MinHeight=Math.Min(390,area.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Content=root,Resources=Resources};
  WindowFrame.Dress(w,sheet:true);
  w.PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})){e.Handled=true;if(interceptEscape?.Invoke()!=true)w.Close();}
   else if(e.Key is Key.F8 or Key.F9 or Key.F10||e.Key==Key.System&&e.SystemKey==Key.F10)
    e.Handled=DispatchOperatorKey(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);
  };
  return w;
 }
 static Grid StageColumns(FrameworkElement fields,FrameworkElement preview){
  var grid=new Grid();
  grid.ColumnDefinitions.Add(new(){Width=new GridLength(11,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new(){Width=new GridLength(10,GridUnitType.Star)});
  grid.Children.Add(fields);preview.Margin=new Thickness(20,0,0,0);
  Grid.SetColumn(preview,1);grid.Children.Add(preview);return grid;
 }
 static void StageCaption(Button button,string text){
  string label=T(text);
  if(!Equals(button.Content,label)){button.Content=label;ProductionField(button,text);}
 }
 bool ConfirmClearToLogo(Window owner,OverlayTemplate o)=>o.ClearToLogo&&StageConfirm(owner,"Clear to this logo",
  T("This clears all layers, stops timers, audio and automation, and ends blackout. Show this logo?")+"\n"+o.Name);
 bool StageConfirm(Window owner,string caption,string text)=>!verify&&
  MessageBox.Show(owner,text,T(caption),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
#if !MAC
 string VerifyStagePanels(){
  if(!verify)throw new InvalidOperationException("An isolated verification window is required.");
  var source=doc;var service=playlist;
  try{
   var privateScreen=Guid.NewGuid();
   var visual=new Scene("Welcome desk",[
    new(Guid.NewGuid(),ShapeType.Rectangle,"",110,758,1700,244,"#123952"),
    new(Guid.NewGuid(),ShapeType.Text,"Welcome desk     [[Location]]",166,775,1588,200,"#FFFFFF",69,"Left")]);
   var fixture=SampleService() with{
    StageMessages=[],Displays=[new(privateScreen,"Musicians",true)],
    Overlays=[new(Guid.NewGuid(),"Welcome desk",Plane.Message,visual,Collection:"Welcome"),
     new(Guid.NewGuid(),"House logo",Plane.Prop,Scene.Text("Welcome"),ClearToLogo:true)]};
   LoadWorkspace(fixture,fixture.Playlists[0].Id);
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetStage,Argument:"Current + next"),
    new CueAction(ActionKind.SetStage,Argument:"Notes",Screen:privateScreen),new CueAction(ActionKind.SetStageMessage,Argument:""));
   engine.Take(0);var before=engine.State;
   StageDesigner();
   var designer=stageLayoutWindow??throw new InvalidOperationException("Stage layouts did not open.");
   try{
    designer.Width=704;designer.Height=494;designer.UpdateLayout();
    SaveWindow("stage-layouts-compact.png",designer);
    Press(designer,"New…");Press(designer,"Cancel");
    Must(engine.State==before&&doc==fixture,"opening and cancelling a stage layout touched the show");
   }finally{designer.Close();}
   ShowStageLayoutAgain("Current only",true);
   Must(engine.State.StageLayout=="Current only"&&engine.State.StageScreens?.SingleOrDefault(x=>x.Display==privateScreen)?.Layout=="Notes"&&
    engine.State.Current==before.Current&&engine.State.Layers.SequenceEqual(before.Layers),"stage default replaced a screen override or audience cue");
   StageMessagePanel();OverlayPanel();
   Must(engine.State.Current==before.Current&&engine.State.Layers.SequenceEqual(before.Layers),"stage and overlay actions left an unexpected layer");
   return "Stage preview and cancel, individual screen assignment, private message validation and expiry controls, overlay fields, stale take-down and countdown guards verified.";
  }finally{
   engine.Execute(new CueAction(ActionKind.SetStage,Argument:"Current + next"));
   LoadWorkspace(source,service);
  }
 }
#endif
 const string StageDesignPhrases="""
No private stage message|Sin mensaje de escenario|Aucun message de scène|Keine Bühnennachricht|Nenhuma mensagem no palco
Announcement|Anuncio|Annonce|Ankündigung|Anúncio
Another stage layout already has that name.|Ya existe un diseño de escenario con ese nombre.|Ce nom de disposition existe déjà.|Dieser Layoutname ist bereits vergeben.|Já existe um layout de palco com esse nome.
Audience countdown…|Cuenta atrás para el público…|Décompte pour le public…|Publikums-Countdown…|Contagem regressiva para o público…
Auto-clear (seconds)|Retirar tras (segundos)|Retrait après (secondes)|Ausblenden nach (s)|Remover após (segundos)
Choose a design to create an overlay.|Elige un diseño para crear una superposición.|Choisissez un modèle pour créer une incrustation.|Ein Layout für die Einblendung wählen.|Escolha um modelo para criar uma sobreposição.
Choose another layout on linked slides and screens before deleting this one.|Cambia el diseño de las diapositivas y pantallas vinculadas antes de eliminar este.|Changez la disposition des diapositives et écrans liés avant de supprimer celle-ci.|Zuerst für verknüpfte Folien und Bildschirme ein anderes Layout wählen.|Escolha outro layout nos slides e telas vinculados antes de excluir este.
Clear all announcements…|Quitar todos los anuncios…|Effacer toutes les annonces…|Alle Ankündigungen ausblenden…|Limpar todos os anúncios…
This clears all layers, stops timers, audio and automation, and ends blackout. Show this logo?|Se quitarán todas las capas y se detendrán los temporizadores, el audio y la automatización. También se quitará la pantalla negra. ¿Mostrar este logo?|Tous les calques seront effacés, les minuteries, le son et l’automatisation arrêtés et le noir levé. Afficher ce logo ?|Alle Ebenen werden geleert, Timer, Ton und Automatik gestoppt und die Verdunkelung aufgehoben. Dieses Logo zeigen?|Isso limpa todas as camadas, para temporizadores, áudio e automação e encerra a tela preta. Exibir este logotipo?
Clear all messages…|Quitar todos los mensajes…|Effacer tous les messages…|Alle Meldungen ausblenden…|Limpar todas as mensagens…
Clear all props…|Quitar todos los elementos…|Effacer tous les éléments…|Alle Einblendungen ausblenden…|Limpar todos os elementos…
Clear layer|Quitar capa|Effacer le calque|Ebene ausblenden|Limpar camada
Clear to logo…|Quitar todo y mostrar el logo…|Afficher le logo seul…|Nur Logo anzeigen…|Limpar e exibir logotipo…
Clear to this logo|Quitar todo y mostrar este logo|Afficher uniquement ce logo|Nur dieses Logo anzeigen|Limpar e exibir este logotipo
Collection|Colección|Collection|Sammlung|Coleção
Countdown seconds|Cuenta atrás en segundos|Décompte en secondes|Countdown in Sekunden|Contagem em segundos
Create design…|Crear diseño…|Créer le modèle…|Layout erstellen…|Criar modelo…
In use|En uso|Utilisé|In Verwendung|Em uso
Delete this stage layout?|¿Eliminar este diseño de escenario?|Supprimer cette disposition de scène ?|Dieses Bühnenlayout löschen?|Excluir este layout de palco?
Deleted. Undo brings it back.|Eliminado. Usa Deshacer para recuperarlo.|Supprimé. Utilisez Annuler pour le rétablir.|Gelöscht. Mit Rückgängig wiederherstellen.|Excluído. Use Desfazer para restaurar.
Duplicated. Choose Edit to change it.|Copia creada. Pulsa Editar para cambiarla.|Copie créée. Choisissez Modifier pour la changer.|Kopie erstellt. Zum Ändern Bearbeiten wählen.|Cópia criada. Escolha Editar para alterá-la.
Edit design…|Editar diseño…|Modifier le modèle…|Layout bearbeiten…|Editar modelo…
Edited|Editado|Modifié|Bearbeitet|Editado
Enter 0 to 3600 seconds.|Introduce de 0 a 3600 segundos.|Saisissez de 0 à 3600 secondes.|0 bis 3600 Sekunden eingeben.|Digite de 0 a 3600 segundos.
Enter a message and a duration from 0 to 3600 seconds.|Escribe un mensaje y una duración de 0 a 3600 segundos.|Saisissez un message et une durée de 0 à 3600 secondes.|Nachricht und Dauer von 0 bis 3600 Sekunden eingeben.|Digite uma mensagem e uma duração de 0 a 3600 segundos.
Enter a name and 0 to 86400 seconds.|Introduce un nombre y de 0 a 86400 segundos.|Saisissez un nom et une durée de 0 à 86400 secondes.|Namen und 0 bis 86400 Sekunden eingeben.|Digite um nome e de 0 a 86400 segundos.
Enter a name and a message.|Escribe un nombre y un mensaje.|Saisissez un nom et un message.|Namen und Nachricht eingeben.|Digite um nome e uma mensagem.
Fill in every field before showing this overlay.|Completa todos los campos antes de mostrar esta superposición.|Renseignez tous les champs avant d’afficher cette incrustation.|Vor dem Einblenden alle Felder ausfüllen.|Preencha todos os campos antes de exibir esta sobreposição.
Individual screen assignments keep their names and use the saved versions.|Las pantallas con diseño propio usan la versión guardada del mismo diseño.|Les écrans avec une disposition dédiée utiliseront la version enregistrée de celle-ci.|Einzeln zugewiesene Bildschirme zeigen die gespeicherte Version ihres Layouts.|Telas com layout próprio usarão a versão salva desse mesmo layout.
My stage layout|Mi diseño de escenario|Ma disposition de scène|Mein Bühnenlayout|Meu layout de palco
New…|Nuevo…|Nouveau…|Neu…|Novo…
On stage|En el escenario|Sur scène|Auf der Bühne|No palco
Overlay|Superposición|Incrustation|Einblendung|Sobreposição
Overlay preview|Vista previa de superposición|Aperçu de l’incrustation|Vorschau der Einblendung|Prévia da sobreposição
Overlay text|Texto superpuesto|Texte de l’incrustation|Einblendungstext|Texto da sobreposição
Preset saved.|Ajuste guardado.|Préréglage enregistré.|Vorgabe gespeichert.|Predefinição salva.
Private stage messages|Mensajes privados al escenario|Messages privés de scène|Private Bühnennachrichten|Mensagens privadas do palco
Prop|Elemento|Élément|Einblendung|Elemento
Props, messages & logo|Elementos, mensajes y logotipo|Éléments, messages et logo|Einblendungen, Meldungen und Logo|Elementos, mensagens e logotipo
Remove a preset before saving another.|Elimina un ajuste antes de guardar otro.|Supprimez un préréglage avant d’en enregistrer un autre.|Vor dem Speichern eine Vorgabe entfernen.|Remova uma predefinição antes de salvar outra.
Remove overlay from draft|Quitar del borrador|Retirer du brouillon|Aus Entwurf entfernen|Remover do rascunho
Remove this saved overlay?|¿Quitar esta superposición guardada?|Retirer cette incrustation enregistrée ?|Gespeicherte Einblendung entfernen?|Remover esta sobreposição salva?
Remove this saved preset?|¿Quitar este ajuste guardado?|Retirer ce préréglage ?|Diese Vorgabe entfernen?|Remover esta predefinição?
Renamed everywhere it is used.|Nombre actualizado en todos sus usos.|Nom mis à jour partout.|Name überall aktualisiert.|Nome atualizado em todos os locais.
Replaces audience messages and the service countdown.|Reemplaza los mensajes al público y la cuenta atrás del servicio.|Remplace les messages au public et le décompte de la célébration.|Ersetzt Publikumsmeldungen und Gottesdienst-Countdown.|Substitui as mensagens ao público e a contagem do culto.
Restore original|Restaurar original|Restaurer l’original|Original wiederherstellen|Restaurar original
Restore the original stage layout?|¿Restaurar el diseño de escenario original?|Restaurer la disposition de scène d’origine ?|Ursprüngliches Bühnenlayout wiederherstellen?|Restaurar o layout de palco original?
Save changes before showing this overlay.|Guarda los cambios antes de mostrar esta superposición.|Enregistrez les modifications avant d’afficher cette incrustation.|Vor dem Einblenden die Änderungen speichern.|Salve as alterações antes de exibir esta sobreposição.
Saved.|Guardado.|Enregistré.|Gespeichert.|Salvo.
Saved overlays|Superposiciones guardadas|Incrustations enregistrées|Gespeicherte Einblendungen|Sobreposições salvas
Saved. The stage is still showing the earlier version.|Guardado. El escenario sigue mostrando la versión anterior.|Enregistré. La scène affiche encore la version précédente.|Gespeichert. Die Bühne zeigt noch die vorige Version.|Salvo. O palco ainda mostra a versão anterior.
Service starts in|El servicio empieza en|Début de la célébration dans|Gottesdienst beginnt in|O culto começa em
Show countdown|Mostrar cuenta atrás|Afficher le décompte|Countdown anzeigen|Exibir contagem
Show on stage…|Mostrar en escenario…|Afficher sur scène…|Auf Bühne zeigen…|Exibir no palco…
Show only one prop at a time|Mostrar un elemento a la vez|Afficher un seul élément à la fois|Nur eine Einblendung gleichzeitig anzeigen|Exibir um elemento por vez
Stage displays and authorized text monitors can see this message.|Este mensaje se ve en las pantallas de escenario y en los monitores de texto autorizados.|Ce message apparaît sur les écrans de scène et les moniteurs de texte autorisés.|Bühnenanzeigen und autorisierte Textmonitore zeigen diese Nachricht.|Esta mensagem aparece nas telas de palco e nos monitores de texto autorizados.
Stage layout name|Nombre del diseño de escenario|Nom de la disposition de scène|Name des Bühnenlayouts|Nome do layout de palco
Stage preview|Vista previa del escenario|Aperçu de scène|Bühnenvorschau|Prévia do palco
Stage updated.|Escenario actualizado.|Scène mise à jour.|Bühne aktualisiert.|Palco atualizado.
Switch to another stage layout before renaming or deleting this one.|Cambia de diseño antes de renombrar o eliminar este.|Changez de disposition avant de renommer ou supprimer celle-ci.|Vor dem Umbenennen oder Löschen ein anderes Bühnenlayout wählen.|Mude de layout antes de renomear ou excluir este.
Take down|Retirar|Masquer|Ausblenden|Retirar
Take down the overlay before editing it.|Retira la superposición antes de editarla.|Masquez l’incrustation avant de la modifier.|Vor dem Bearbeiten ausblenden.|Retire a sobreposição antes de editá-la.
The layer changed. Check it and try again.|La capa ha cambiado. Revísala e inténtalo de nuevo.|Le calque a changé. Vérifiez-le et réessayez.|Ebene geändert. Prüfen und erneut versuchen.|A camada mudou. Verifique e tente novamente.
The original layout is back.|Diseño original restaurado.|Disposition d’origine restaurée.|Originallayout wiederhergestellt.|Layout original restaurado.
The stage selection changed. Check the screens and try again.|La selección de escenario cambió. Revisa las pantallas e inténtalo de nuevo.|La sélection de scène a changé. Vérifiez les écrans et réessayez.|Bühnenauswahl geändert. Bildschirme prüfen und erneut versuchen.|A seleção de palco mudou. Verifique as telas e tente novamente.
This clears all layers and stops timers, audio and automation.|Quita todas las capas y detiene temporizadores, audio y automatización.|Efface tous les calques et arrête les minuteries, le son et l’automatisation.|Blendet alle Ebenen aus und stoppt Timer, Ton und Automatik.|Limpa todas as camadas e para temporizadores, áudio e automação.
This removes every item on this layer.|Quita todos los elementos de esta capa.|Retire tous les éléments de ce calque.|Entfernt alle Elemente dieser Ebene.|Remove todos os itens desta camada.
Until cleared|Hasta que se quite|Jusqu’à effacement|Bis zum Ausblenden|Até limpar
Update available|Cambio pendiente|Mise à jour prête|Änderung bereit|Alteração pendente
Update stage screens…|Actualizar escenario…|Actualiser la scène…|Bühne aktualisieren…|Atualizar palco…
Update the stage screens using this layout?|¿Actualizar las pantallas con este diseño?|Actualiser les écrans de scène utilisant cette disposition ?|Bühnenanzeigen mit diesem Layout aktualisieren?|Atualizar as telas de palco que usam este layout?
Use 0 to keep the message until cleared.|Usa 0 para mantener el mensaje hasta quitarlo.|Saisissez 0 pour garder le message jusqu’à effacement.|0 hält die Nachricht bis zum Ausblenden sichtbar.|Use 0 para manter a mensagem até limpá-la.
Use 0 to keep the overlay until cleared.|Usa 0 para mantener la superposición hasta quitarla.|Saisissez 0 pour garder l’incrustation jusqu’à effacement.|0 hält die Einblendung bis zum Ausblenden sichtbar.|Use 0 para manter a sobreposição até limpá-la.
Use [[Name]] for a fill-in field, [[Clock]] for the time or [[Timer: Sermon]] for a timer.|Usa [[Nombre]] como campo, [[Clock]] para la hora o [[Timer: Sermon]] para un temporizador.|Utilisez [[Nom]] pour un champ, [[Clock]] pour l’heure ou [[Timer: Sermon]] pour une minuterie.|[[Name]] für ein Eingabefeld, [[Clock]] für die Uhrzeit oder [[Timer: Sermon]] für einen Timer.|Use [[Nome]] para um campo, [[Clock]] para a hora ou [[Timer: Sermon]] para um temporizador.
Use this layout as the stage default?|¿Usar este diseño de escenario por defecto?|Utiliser cette disposition par défaut sur scène ?|Dieses Layout als Bühnenstandard verwenden?|Usar este layout como padrão do palco?
copy|copia|copie|Kopie|cópia
Blackout is on. This overlay may appear when it ends.|La pantalla está en negro. Esta superposición puede aparecer al volver la imagen.|L’écran est noir. Cette incrustation peut apparaître au retour de l’image.|Die Ausgabe ist schwarz. Diese Einblendung kann nach dem Aufblenden erscheinen.|A tela está preta. Esta sobreposição poderá aparecer quando a imagem voltar.
""";
}
