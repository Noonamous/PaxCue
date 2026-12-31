using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 sealed record TakeChoice(int Number,Occurrence Cue,string Label);
 sealed record ShortcutCommand(string Value,string Label){public override string ToString()=>Label;}
 sealed record ShortcutDraft(string Key,string Command,Guid? Playlist,CuePointer? Target,string? Macro);
 void ShortcutPanel()=>ShortcutPanel(false);
 void ShortcutPanel(bool verification){
  RequireEditing();
  var original=doc;var keys=(original.Shortcuts??[]).ToList();var panel=new StackPanel{Margin=new Thickness(20,14,20,12)};
  var w=Dialog("Keyboard shortcuts",panel,Math.Min(886,SystemParameters.WorkArea.Width),650);
  w.MinWidth=Math.Min(710,SystemParameters.WorkArea.Width);
  var body=new Grid();body.ColumnDefinitions.Add(new(){Width=new GridLength(10,GridUnitType.Star)});
  body.ColumnDefinitions.Add(new(){Width=new GridLength(11,GridUnitType.Star)});panel.Children.Add(body);
  var left=new StackPanel();var edit=new StackPanel{Margin=new Thickness(20,0,0,0)};Grid.SetColumn(edit,1);
  body.Children.Add(OperatorPane(left));body.Children.Add(edit);
  var list=new ListBox{Height=268,Background=Ui.Clear,BorderThickness=new Thickness(0)};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  AutomationProperties.SetName(list,T("Assignments"));
  var header=new DockPanel{Margin=new Thickness(0,0,0,6)};
  var heading=Ui.Words("Assignments",17,Ui.Text,true);header.Children.Add(heading);
  left.Children.Add(header);
  var host=new Grid();host.Children.Add(list);
  var empty=Small("Choose a key combination.",13);empty.Margin=new Thickness(16);empty.HorizontalAlignment=HorizontalAlignment.Center;
  empty.TextWrapping=TextWrapping.Wrap;empty.IsHitTestVisible=false;host.Children.Add(empty);left.Children.Add(host);
  var status=Small("",13);status.MinHeight=34;status.TextWrapping=TextWrapping.Wrap;status.Margin=new Thickness(0,6,0,0);
  LiveRegions.Region(status);panel.Children.Add(status);
  var field=new Grid();var captureTitle=Ui.Words("Key combination",17,Ui.Text,true);
  captureTitle.Margin=new Thickness(0,3,0,9);edit.Children.Add(captureTitle);edit.Children.Add(field);
  var gesture=new TextBox{Tag=ShortcutCaptureTag,IsReadOnly=true,MinHeight=40,FontSize=17,FontWeight=FontWeights.SemiBold,Padding=new Thickness(12,6,12,6),ToolTip=T("Function keys, Ctrl or Ctrl+Shift with a letter or number, and clicker keys are supported.")};
  AutomationProperties.SetName(gesture,T("Key combination"));AutomationProperties.SetHelpText(gesture,(string)gesture.ToolTip);
  var placeholder=Small("Press a key here",13);placeholder.Margin=new Thickness(10,0,0,0);placeholder.IsHitTestVisible=false;
  field.Children.Add(gesture);field.Children.Add(placeholder);
  var keycaps=new List<(Border Frame, TextBlock Text)>();
  int marked=-1;
  var conflict=Note((string)gesture.ToolTip);
  conflict.Margin=new Thickness(0,6,0,0);conflict.MinHeight=36;
  edit.Children.Add(conflict);LiveRegions.Region(conflict);
  AutomationProperties.SetLabeledBy(gesture,captureTitle);
  var commands=new ShortcutCommand[]{new("next",T("Next slide")),new("previous",T("Previous slide")),new("take",T("Take slide")),new("blackout",T("Toggle blackout")),new("clear-slide",T("Clear slide")),new("stop",T("Stop automation")),new("macro",T("Run macro"))};
  var command=new ComboBox{ItemsSource=commands,SelectedIndex=0};AutomationProperties.SetName(command,T("Command"));
  edit.Children.Add(Label("Command"));edit.Children.Add(command);
  var targets=new StackPanel();edit.Children.Add(targets);targets.Children.Add(Label("Playlist"));
  var playlistsBox=new ComboBox{ItemsSource=original.Playlists,DisplayMemberPath="Name"};AutomationProperties.SetName(playlistsBox,T("Playlist"));
  var takes=new ComboBox{DisplayMemberPath="Label"};AutomationProperties.SetName(takes,T("Slide"));
  targets.Children.Add(playlistsBox);targets.Children.Add(Label("Slide"));targets.Children.Add(takes);
  var macros=new StackPanel();edit.Children.Add(macros);macros.Children.Add(Label("Macro"));
  var macro=new ComboBox{ItemsSource=original.Macros.Select(m=>m.Name).ToArray(),IsEnabled=original.Macros.Length>0};
  AutomationProperties.SetName(macro,T("Macro"));macros.Children.Add(macro);
  OperatorField(command);OperatorField(playlistsBox);OperatorField(takes);OperatorField(macro);
  var tools=new WrapPanel{Margin=new Thickness(0,14,0,0)};edit.Children.Add(tools);
  int selected=-1;bool filling=true;ShortcutDraft baseline=null!;
  var cache=new Dictionary<Guid,TakeChoice[]>();
  Button add=null!,reset=null!,remove=null!,save=null!;Action finish=null!;
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
  var fresh=Mini("New shortcut",()=>{if(canSwitch()){load(-1);gesture.Focus();}});
  DockPanel.SetDock(fresh,Dock.Right);header.Children.Insert(0,fresh);
  remove=Mini("Remove",()=>{if(canSwitch()&&selected>=0){keys.RemoveAt(selected);refresh();load(-1);}});
  add=Mini("Assign",()=>apply());reset=Mini("Reset",()=>load(selected));tools.Children.Add(add);tools.Children.Add(reset);
  remove.Margin=new Thickness(0,8,0,0);remove.HorizontalAlignment=HorizontalAlignment.Left;left.Children.Add(remove);
  save=Primary(Mini("Save shortcuts",saveAll));var cancel=Mini("Cancel",w.Close);
  foreach(var action in new[]{cancel,save}){
   action.MinHeight=34;action.Padding=new Thickness(14,6,14,7);
   action.Margin=new Thickness(8,0,0,0);actions.Children.Add(action);
  }
  finish=DraftFooter(w,panel,actions,changed);
  string currentCommand()=>(command.SelectedItem as ShortcutCommand)?.Value??"";
  ShortcutDraft draft(){
   string id=currentCommand();
   return new(gesture.Text,id,id=="take"?(playlistsBox.SelectedItem as Playlist)?.Id:null,
    id=="take"&&takes.SelectedItem is TakeChoice choice?CuePointer.From(choice.Cue):null,id=="macro"?macro.SelectedItem as string:null);
  }
  bool changed()=>fieldsChanged()||!keys.SequenceEqual(original.Shortcuts??[]);
  bool fieldsChanged()=>draft()!=baseline;
  void report(string message,bool problem=true){status.Text=T(message);status.Foreground=problem?Ui.Bad:TextMuted;}
  bool canSwitch(){if(!fieldsChanged())return true;report("Apply or reset the current shortcut first.");return false;}
  // Expand on demand, once per playlist. Selection and repainting must not repeatedly
  // build the entire rundown for each assigned shortcut.
  TakeChoice[] choices(Playlist p){
   if(cache.TryGetValue(p.Id,out var known))return known;
   return cache[p.Id]=Rundown.Expand(original,p).Select((o,i)=>{
    var label=CueName(o);return new TakeChoice(i+1,o,$"{i+1}. {o.Title}"+(label==o.Title?"":"    "+label)+(o.Cue.Disabled?"    "+T("Disabled"):""));
   }).ToArray();
  }
  TakeChoice? exact(Shortcut k){
   if(k.Target==null||k.Target.CueId==Guid.Empty||original.Playlists.FirstOrDefault(x=>x.Id==k.PlaylistId) is not Playlist p)return null;
   return choices(p).FirstOrDefault(t=>k.Target.Matches(t.Cue));
  }
  void targetChoices(CuePointer? pointer=null){
   var rows=playlistsBox.SelectedItem is Playlist p?choices(p):Array.Empty<TakeChoice>();
   takes.ItemsSource=rows;takes.SelectedItem=pointer?.CueId is Guid id&&id!=Guid.Empty?rows.FirstOrDefault(t=>pointer.Matches(t.Cue)):null;
  }
  void fields(){
   targets.Visibility=currentCommand()=="take"?Visibility.Visible:Visibility.Collapsed;
   macros.Visibility=currentCommand()=="macro"?Visibility.Visible:Visibility.Collapsed;
  }
  // Explain the clash without selecting a different row or replacing pending
  // fields. Apply and Save still go through the original conflict checks.
  void showConflict(){
   var captured=ShortcutRules.Canonical(gesture.Text);
   int other=-1;
   if(captured!=null){
    for(int i=0;i<keys.Count;i++)if(i!=selected&&ShortcutRules.Canonical(keys[i].Gesture)==captured){other=i;break;}
   }
   if(marked>=0&&marked<keycaps.Count){
    keycaps[marked].Frame.BorderBrush=Ui.Edge;
    keycaps[marked].Text.Foreground=Ui.Text;
   }
   marked=other;
   var hint=(string)gesture.ToolTip;
   if(other>=0&&other<keycaps.Count){
    keycaps[other].Frame.BorderBrush=Ui.Bad;
    keycaps[other].Text.Foreground=Ui.Bad;
    var taken=(ListBoxItem)list.Items[other];
    list.ScrollIntoView(taken);
    conflict.Text=AutomationProperties.GetName(taken);
    conflict.Foreground=gesture.Foreground=Ui.Bad;
    AutomationProperties.SetHelpText(gesture,T("This key is already assigned. Edit its shortcut instead.")+" "+conflict.Text);
   }else{
    conflict.Text=hint;conflict.Foreground=Ui.Soft;gesture.Foreground=Ui.Text;
    AutomationProperties.SetHelpText(gesture,hint);
   }
  }
  void update(){
   if(filling)return;
   showConflict();
   placeholder.Visibility=gesture.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   bool pending=fieldsChanged();add.IsEnabled=reset.IsEnabled=pending;remove.IsEnabled=selected>=0&&!pending;
   save.IsEnabled=changed();add.Content=T(selected<0?"Assign":"Apply shortcut");
   if(currentCommand()=="macro"&&!macro.IsEnabled)report("No macros available.");
   else if(currentCommand()=="take"&&takes.SelectedItem is TakeChoice t&&t.Cue.Cue.Disabled)report("Choose an enabled slide.");
   else if(ShortcutRules.PlainKeys.Contains(gesture.Text.ToUpperInvariant()))report("Clicker keys work only in Show.",false);
   else report(changed()?"Unsaved changes":"",false);
  }
  void load(int index){
   filling=true;selected=index;list.SelectedIndex=index;
   var k=index<0?null:keys[index];
   gesture.Text=k?.Gesture??"";command.SelectedIndex=Array.FindIndex(commands,c=>c.Value==(k?.Command??"next"));
   playlistsBox.SelectedItem=original.Playlists.FirstOrDefault(p=>p.Id==(k?.PlaylistId??playlist))??(k?.PlaylistId==null?original.Playlists.FirstOrDefault():null);
   takes.ItemsSource=null;if(k?.Command=="take")targetChoices(k.Target);
   macro.SelectedItem=k?.Macro;fields();baseline=draft();filling=false;update();
   if(k!=null){
    list.ScrollIntoView(list.SelectedItem);
    if(ShortcutRules.Problem(original,k,keys) is string error)report(k.Command=="take"&&exact(k)==null?"Choose a slide in the playlist.":error);
   }
  }
  void refresh(){
   filling=true;list.Items.Clear();keycaps.Clear();marked=-1;
   foreach(var k in keys){
    var take=k.Command=="take"?exact(k):null;
    var problem=k.Command=="take"?(take==null||take.Cue.Cue.Disabled||ShortcutRules.Canonical(k.Gesture)==null||keys.Count(x=>ShortcutRules.Canonical(x.Gesture)==ShortcutRules.Canonical(k.Gesture))>1):ShortcutRules.Problem(original,k,keys)!=null;
    var verb=commands.FirstOrDefault(x=>x.Value==k.Command)?.Label??k.Command;
    var detail=take?.Label??k.Macro??"";
    var row=new Grid{Margin=new Thickness(0,3,0,3)};
    row.ColumnDefinitions.Add(new(){Width=new GridLength(116)});row.ColumnDefinitions.Add(new());
    var key=Ui.Words("",13,Ui.Text,true);key.Text=k.Gesture;
    var cap=new Border{Child=key,Padding=new Thickness(8,3,8,4),Background=Ui.House,BorderBrush=Ui.Edge,
     BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),VerticalAlignment=VerticalAlignment.Center,
     HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,8,0)};
    keycaps.Add((cap,key));row.Children.Add(cap);
    var right=new StackPanel();Grid.SetColumn(right,1);row.Children.Add(right);
    right.Children.Add(Ui.Words(verb,14,Ui.Text,true));
    if(detail!=""){
     var line=new DockPanel{Margin=new Thickness(0,3,0,0)};
     if(take!=null)line.Children.Add(new Border{Width=9,Height=9,CornerRadius=new CornerRadius(3),
      Background=ToneOr(take.Cue.Color,"#41454B"),Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center});
     var info=Small("",13);info.Text=detail;info.TextWrapping=TextWrapping.Wrap;info.MaxHeight=40;
     line.Children.Add(info);right.Children.Add(line);
    }
    if(problem)right.Children.Add(Small("Disabled",12,Warn));
    var description=string.Join(", ",new[]{k.Gesture,verb,detail,problem?T("Disabled"):""}.Where(x=>x!=""));
    var item=new ListBoxItem{Content=row,ToolTip=description};AutomationProperties.SetName(item,description);list.Items.Add(item);
   }
   empty.Visibility=keys.Count==0?Visibility.Visible:Visibility.Collapsed;filling=false;
  }
  bool apply(){
   var key=ShortcutRules.Canonical(gesture.Text);if(key==null){report("Choose a key combination.");return false;}
   if(keys.Where((_,i)=>i!=selected).Any(k=>ShortcutRules.Canonical(k.Gesture)==key)){report("This key is already assigned. Edit its shortcut instead.");return false;}
   var cmd=currentCommand();var now=draft();
   if(cmd=="take"&&now.Target==null){report("Choose a slide in the playlist.");return false;}
   if(cmd=="take"&&takes.SelectedItem is TakeChoice t&&t.Cue.Cue.Disabled){report("Choose an enabled slide.");return false;}
   if(cmd=="macro"&&string.IsNullOrWhiteSpace(now.Macro)){report("Choose a macro.");return false;}
   var next=new Shortcut(key,cmd,cmd=="take"&&takes.SelectedItem is TakeChoice pick?pick.Number:1,now.Macro,now.Playlist,now.Target);
   var proposed=keys.ToList();int at=selected<0?keys.Count:selected;
   if(at==proposed.Count)proposed.Add(next);else proposed[at]=next;
   if(ShortcutRules.Problem(original,next,proposed) is string problem){report(problem);return false;}
   keys=proposed;refresh();load(at);return true;
  }
  void saveAll(){
   if(!ReferenceEquals(original,doc)){report("This item changed elsewhere. Reopen it before saving.");return;}
   if(fieldsChanged()&&!apply())return;
   try{if(changed())Rebase(original with{Shortcuts=keys.ToArray()});finish();}
   catch(Exception ex) when(ex is System.IO.InvalidDataException or InvalidOperationException){report(ex.Message);}
  }
  void capture(Key key,ModifierKeys mods){
   var value=Gesture(key,mods)??(mods==ModifierKeys.None?PlainKey(key):null);
   if(value==null){report("Reserved or unsupported key. Nothing changed.");return;}
   gesture.Text=value;update();
  }
  gesture.PreviewKeyDown+=(_,e)=>{
   if(e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.Tab)return;
   if(e.Key==Key.Escape){e.Handled=true;command.Focus();return;}
   e.Handled=true;if(!e.IsRepeat)capture(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers);
  };
  command.SelectionChanged+=(_,_)=>{if(filling)return;fields();if(currentCommand()=="take"&&takes.ItemsSource==null)targetChoices();update();};
  playlistsBox.SelectionChanged+=(_,_)=>{if(!filling){targetChoices();update();}};
  takes.SelectionChanged+=(_,_)=>update();macro.SelectionChanged+=(_,_)=>update();
  list.SelectionChanged+=(_,_)=>{
   if(filling||list.SelectedIndex<0)return;
   if(canSwitch())load(list.SelectedIndex);
   else{filling=true;list.SelectedIndex=selected;filling=false;}
  };
  list.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){gesture.Focus();e.Handled=true;}};
  w.KeyDown+=(_,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!e.IsRepeat&&save.IsEnabled)saveAll();}};
  refresh();load(-1);
  if(!verification){w.ShowDialog();return;}
  w.Opacity=0;w.ShowInTaskbar=false;w.ShowActivated=false;w.Show();w.UpdateLayout();
  var live=engine.State;
  capture(Key.F6,ModifierKeys.None);var retained=gesture.Text;
#if !MAC
  var source=PresentationSource.FromVisual(gesture)??throw new InvalidOperationException("Detached shortcut field.");
  foreach(var reserved in new[]{Key.F8,Key.F9,Key.F10}){
   var attempt=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,reserved){RoutedEvent=UIElement.PreviewKeyDownEvent};
   gesture.RaiseEvent(attempt);
   if(!attempt.Handled||gesture.Text!=retained||engine.State!=live||status.Text!=T("Reserved or unsupported key. Nothing changed."))throw new InvalidOperationException("Reserved key affected output during capture.");
  }
#else
  capture(Key.F8,ModifierKeys.None);if(gesture.Text!=retained)throw new InvalidOperationException("Reserved shortcut captured.");
#endif
  command.SelectedIndex=Array.FindIndex(commands,c=>c.Value=="take");
  takes.SelectedItem=takes.Items.OfType<TakeChoice>().Where(t=>!t.Cue.Cue.Disabled).OrderBy(t=>Math.Abs(t.Number-3)).First();
  add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(keys.SingleOrDefault(k=>k.Gesture=="F6") is not Shortcut binding||binding.Target==null||engine.State!=live)throw new InvalidOperationException("Shortcut panel did not create an occurrence-bound draft.");
  w.UpdateLayout();
#if !MAC
  SaveWindow("operator-shortcuts.png",w);
  fresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));capture(Key.F6,ModifierKeys.None);
  int total=keys.Count;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!w.Shown()||keys.Count!=total||!keys.Contains(binding)||!ReferenceEquals(original,doc)||engine.State!=live||status.Text!=T("This key is already assigned. Edit its shortcut instead."))throw new InvalidOperationException("Conflicting gesture silently replaced the shortcut.");
  SaveWindow("operator-shortcut-conflict.png",w);
  list.SelectedIndex=keys.IndexOf(binding);
  if(list.SelectedIndex!=-1||gesture.Text!="F6"||currentCommand()!="next")throw new InvalidOperationException("Unapplied shortcut edit was discarded.");
  reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  w.Close();w.UpdateLayout();
  if(!w.Shown()||engine.State!=live||!ReferenceEquals(original,doc))throw new InvalidOperationException("Unsaved shortcuts were silently discarded or applied.");
  Press(w,"Keep editing");
#else
  if(w.Content is FrameworkElement root)SaveVisual("operator-shortcuts.png",root);
#endif
  save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(w.Shown()||engine.State!=live||ShortcutRules.Find(doc,"F6")!=binding)throw new InvalidOperationException("Shortcut mapping save changed live or did not persist.");
 }
 string VerifyKeyboardSafety(){
  var original=doc;var oldPlaylist=playlist;engine.Take(0);var live=engine.State;
  var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(cueCards[0]);if(peer==null||peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)==null||!peer.GetName().Contains("Slide 1"))throw new InvalidOperationException("Accessible cue card lacks name or invoke pattern.");
  try{
   ShortcutPanel(true);var binding=ShortcutRules.Find(doc,"F6")??throw new InvalidOperationException("Missing verified shortcut.");
   if(DispatchOperatorKey(Key.F6,ModifierKeys.None,false,OperatorInputFocus.Editing)||engine.State!=live)throw new InvalidOperationException("Editing focus activated a live shortcut.");
   if(DispatchOperatorKey(Key.Right,ModifierKeys.None,false,OperatorInputFocus.Navigation)||engine.State!=live)throw new InvalidOperationException("List navigation took a slide.");
   var expected=ShortcutRules.ResolveTake(binding,playlist,false,engine.Sequence);
   if(!DispatchOperatorKey(Key.F6,ModifierKeys.None,false,OperatorInputFocus.Show)||engine.Cursor!=expected||engine.State.Current?.CueId!=binding.Target?.CueId)throw new InvalidOperationException("Exact occurrence shortcut did not take.");
   var after=engine.State;if(!DispatchOperatorKey(Key.F6,ModifierKeys.None,true,OperatorInputFocus.Show)||engine.State!=after)throw new InvalidOperationException("Repeated shortcut took again.");
#if !MAC
   var button=Named<Button>(livePanel!,"Black out the audience (F8)");
   if(!button.Shown()||!button.IsEnabled)throw new InvalidOperationException("Blackout button is unavailable.");
   TestHand.ButtonEnter(button,false);
   var held=engine.State;
   if(!held.AudienceBlack)throw new InvalidOperationException("The first Enter did not activate blackout.");
   TestHand.ButtonEnter(button,true);
   if(!ReferenceEquals(engine.State,held)||!engine.State.AudienceBlack)throw new InvalidOperationException("Holding Enter on Blackout changed program again.");
   TestHand.ButtonEnter(button,false);
   if(engine.State.AudienceBlack)throw new InvalidOperationException("A separate Enter did not release blackout.");
#endif
   if(!DispatchOperatorKey(Key.F8,ModifierKeys.None,false,OperatorInputFocus.Navigation)||!engine.State.AudienceBlack)throw new InvalidOperationException("Blackout key did not toggle.");
   var black=engine.State;if(!DispatchOperatorKey(Key.F8,ModifierKeys.None,true,OperatorInputFocus.Navigation)||engine.State!=black||!engine.State.AudienceBlack)throw new InvalidOperationException("Repeating blackout re-enabled audience.");
   return "actual shortcut capture and exact target modal, editing/list focus guard, single take and held-blackout prevention verified";
  }finally{LoadWorkspace(original,oldPlaylist);engine.Take(0);}
 }
}
