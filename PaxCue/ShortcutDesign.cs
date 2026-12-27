using System.Windows;
using System.Windows.Controls;
namespace PresenterStudio;

public partial class MainWindow{
 // The window intercepts emergency keys before the focused field can see them.
 static readonly object ShortcutCaptureTag=new();
 static bool IsShortcutCapture(object? source)=>source is TextBox box&&ReferenceEquals(box.Tag,ShortcutCaptureTag);
 // Keep the decision in the editor, including when closing by Escape or the window frame.
 Action DraftFooter(Window w,Panel parent,FrameworkElement actions,Func<bool> changed){
  var host=new Grid{MinHeight=36,Margin=new Thickness(0,8,0,0)};
  var confirm=new DockPanel{Visibility=Visibility.Collapsed};
  bool accepted=false;
  void finish(){accepted=true;w.Close();}
  void keep(){confirm.Visibility=Visibility.Collapsed;actions.Visibility=Visibility.Visible;}
  var choices=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
  var resume=Mini("Keep editing",keep);
  choices.Children.Add(resume);choices.Children.Add(Mini("Discard changes",finish));
  DockPanel.SetDock(choices,Dock.Right);confirm.Children.Add(choices);
  var question=Small("Discard unsaved changes?",13,Warn);
  question.TextWrapping=TextWrapping.Wrap;question.Margin=new Thickness(0,0,10,4);
  confirm.Children.Add(question);host.Children.Add(actions);host.Children.Add(confirm);parent.Children.Add(host);
  w.Closing+=(_,e)=>{
   if(accepted||!changed())return;
   e.Cancel=true;actions.Visibility=Visibility.Collapsed;confirm.Visibility=Visibility.Visible;
   resume.Focus();
  };
  return finish;
 }
 const string ShortcutDesignPhrases="""
Assignments|Asignaciones|Affectations|Zuweisungen|Atribuições
New shortcut|Nuevo atajo|Nouveau raccourci|Neues Kürzel|Novo atalho
Key combination|Combinación de teclas|Combinaison de touches|Tastenkombination|Combinação de teclas
Press a key here|Pulsa una tecla aquí|Appuyez sur une touche ici|Hier eine Taste drücken|Pressione uma tecla aqui
Function keys, Ctrl or Ctrl+Shift with a letter or number, and clicker keys are supported.|Usa teclas de función, Ctrl o Ctrl+Mayús con letra o número y teclas del mando.|Touches de fonction, Ctrl ou Ctrl+Maj avec une lettre ou un chiffre, ou télécommande.|Funktionstasten, Strg oder Strg+Umschalt mit Buchstabe oder Zahl und Fernbedienung.|Teclas de função, Ctrl ou Ctrl+Shift com letra ou número e teclas do controle.
Reserved or unsupported key. Nothing changed.|Tecla reservada o no admitida. Sin cambios.|Touche réservée ou non prise en charge. Aucune modification.|Reservierte oder ungültige Taste. Keine Änderung.|Tecla reservada ou incompatível. Nada mudou.
This key is already assigned. Edit its shortcut instead.|Tecla ya asignada. Edita su atajo.|Touche déjà affectée. Modifiez son raccourci.|Taste bereits belegt. Vorhandenes Kürzel bearbeiten.|Tecla já atribuída. Edite o atalho existente.
Clicker keys work only in Show.|Las teclas del mando solo funcionan en Mostrar.|La télécommande fonctionne seulement en diffusion.|Fernbedienungstasten funktionieren nur in der Show.|As teclas do controle só funcionam em Exibir.
Assign|Asignar|Affecter|Zuweisen|Atribuir
Apply shortcut|Aplicar atajo|Appliquer le raccourci|Kürzel übernehmen|Aplicar atalho
Save shortcuts|Guardar atajos|Enregistrer les raccourcis|Kürzel speichern|Salvar atalhos
Apply or reset the current shortcut first.|Primero aplica o restablece el atajo actual.|Appliquez ou réinitialisez le raccourci en cours.|Aktuelles Kürzel zuerst übernehmen oder zurücksetzen.|Aplique ou redefina o atalho atual primeiro.
Choose a key combination.|Elige una combinación de teclas.|Choisissez une combinaison de touches.|Tastenkombination wählen.|Escolha uma combinação de teclas.
Choose a slide in the playlist.|Elige una diapositiva de la lista.|Choisissez une diapositive dans la liste.|Eine Folie in der Wiedergabeliste auswählen.|Escolha um slide na lista.
Choose an enabled slide.|Elige una diapositiva activa.|Choisissez une diapositive activée.|Eine aktivierte Folie auswählen.|Escolha um slide ativo.
Choose a macro.|Elige una macro.|Choisissez une macro.|Makro auswählen.|Escolha uma macro.
No macros available.|No hay macros disponibles.|Aucune macro disponible.|Keine Makros verfügbar.|Nenhuma macro disponível.
Unsaved changes|Cambios sin guardar|Modifications non enregistrées|Ungespeicherte Änderungen|Alterações não salvas
Keep editing|Seguir editando|Continuer|Weiter bearbeiten|Continuar editando
Discard changes|Descartar cambios|Ignorer les modifications|Änderungen verwerfen|Descartar alterações
Discard unsaved changes?|¿Descartar los cambios sin guardar?|Ignorer les modifications non enregistrées ?|Ungespeicherte Änderungen verwerfen?|Descartar alterações não salvas?
This item changed elsewhere. Reopen it before saving.|El elemento cambió. Ábrelo de nuevo antes de guardar.|Cet élément a changé. Rouvrez-le avant d’enregistrer.|Element wurde geändert. Vor dem Speichern erneut öffnen.|O item mudou. Abra-o novamente antes de salvar.
Previous slide|Diapositiva anterior|Diapositive précédente|Vorige Folie|Slide anterior
Next slide|Diapositiva siguiente|Diapositive suivante|Nächste Folie|Próximo slide
Take slide|Mostrar diapositiva|Diffuser la diapositive|Folie zeigen|Exibir slide
Toggle blackout|Activar o quitar negro|Activer ou quitter le noir|Schwarzbild umschalten|Alternar tela preta
Run macro|Ejecutar macro|Lancer une macro|Makro ausführen|Executar macro
Stop automation|Detener automatización|Arrêter l’automatisation|Automatik stoppen|Parar automação
Save macro|Guardar macro|Enregistrer la macro|Makro speichern|Salvar macro
Save slide actions|Guardar acciones|Enregistrer les actions|Aktionen speichern|Salvar ações
Add action|Añadir acción|Ajouter une action|Aktion hinzufügen|Adicionar ação
No actions|Sin acciones|Aucune action|Keine Aktionen|Nenhuma ação
Actions|Acciones|Actions|Aktionen|Ações
Disabled|Desactivado|Désactivé|Deaktiviert|Desativado
Edit macro|Editar macro|Modifier la macro|Makro bearbeiten|Editar macro
Slide actions and notes|Acciones y notas de la diapositiva|Actions et notes de la diapo|Folienaktionen und Notizen|Ações e notas do slide
Macro name|Nombre de macro|Nom de la macro|Makroname|Nome da macro
Collection (optional)|Colección (opcional)|Collection (facultative)|Sammlung (optional)|Coleção (opcional)
Hot key|Tecla rápida|Touche rapide|Schnelltaste|Tecla de atalho
Notes for the stage|Notas para el escenario|Notes pour la scène|Bühnennotizen|Notas para o palco
Use the default|Usar valor predeterminado|Utiliser le réglage par défaut|Standard verwenden|Usar o padrão
Use one letter or number as the hot key.|Usa una letra o un número como tecla rápida.|Utilisez une lettre ou un chiffre comme raccourci.|Eine Taste mit Buchstabe oder Ziffer wählen.|Use uma letra ou um número como atalho.
Enter 0 to 10 seconds for the transition.|Indica entre 0 y 10 segundos para la transición.|Saisissez entre 0 et 10 secondes pour la transition.|Für den Übergang 0 bis 10 Sekunden eingeben.|Informe de 0 a 10 segundos para a transição.
Give the slide a name.|Ponle un nombre a la diapositiva.|Donnez un nom à la diapo.|Einen Foliennamen eingeben.|Dê um nome ao slide.
Give the macro a name of 1-100 characters.|Usa un nombre de 1 a 100 caracteres.|Donnez à la macro un nom de 1 à 100 caractères.|Makronamen mit 1 bis 100 Zeichen eingeben.|Use um nome de 1 a 100 caracteres.
Use 100 actions or fewer.|Usa como máximo 100 acciones.|Utilisez au maximum 100 actions.|Höchstens 100 Aktionen verwenden.|Use no máximo 100 ações.
Add an action|Añadir una acción|Ajouter une action|Aktion hinzufügen|Adicionar uma ação
Remove this action|Quitar esta acción|Retirer cette action|Diese Aktion entfernen|Remover esta ação
Clear these layers|Borrar estas capas|Effacer ces calques|Diese Ebenen leeren|Limpar estas camadas
Live video|Vídeo en directo|Vidéo en direct|Livevideo|Vídeo ao vivo
Announcements|Anuncios|Annonces|Ankündigungen|Anúncios
""";
}
