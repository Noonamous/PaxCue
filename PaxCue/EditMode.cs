using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 Grid? activeEditorMode;
 bool Discard(string what)=>verify||MessageBox.Show(this,$"Discard your changes to {what}?","Discard changes",MessageBoxButton.YesNo,MessageBoxImage.None,MessageBoxResult.No)==MessageBoxResult.Yes;
 // Every slide of the presentation can be edited in one visit. Saving is one undoable change.
 VisualEditor? classic;
 static void DraftPosition(TextBlock label,int position,int total,int changed){
  var number=string.Format(T("Slide {0} of {1}"),position,total);
  var count=string.Format(T("{0} changed"),changed);
  label.Text=changed>0?$"{position} / {total}   {count}":number;
  label.ToolTip=changed>0?number+"   "+count:number;
 }
 void OpenEditMode(Occurrence occurrence){
  if(activeEditorMode!=null)return;
  var p=doc.Library.Single(x=>x.Id==occurrence.Presentation);var cue=p.Cues.Single(c=>c.Id==occurrence.CueId);var authors=new Dictionary<Guid,SceneAuthor>();
  var (mode,body,tools,where)=OpenMode(p.Title,true);MarkTool("Edit");modeSong=p.Id;var details=new Dictionary<Guid,Cue>();var song=p;var editor=new VisualEditor(this,cue.Visual);classic=editor;authors[cue.Id]=editor.Author;editor.SetBehind(SlidePicture.Behind(cue),occurrence);
  var list=new ListBox{Background=Ui.Side,BorderThickness=new Thickness(0),AllowDrop=true};AutomationProperties.SetName(list,"Slides");ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);var surfaces=new Dictionary<Guid,Surface>();var names=new Dictionary<Guid,TextBlock>();var closed=new HashSet<Guid>();var past=new Stack<Presentation>();bool filled=false;Button? putBack=null;
  // Slides are listed in song order. Adding, moving and removing them is part of the same save as the artwork.
  IEnumerable<(Cue Cue,Group? Group)> order(){var seen=new HashSet<Guid>();foreach(var g in song.Groups)foreach(var id in g.CueIds)if(seen.Add(id)&&song.Cues.FirstOrDefault(c=>c.Id==id) is Cue c)yield return(c,g);foreach(var c in song.Cues)if(seen.Add(c.Id))yield return(c,null);}
  Scene shown(Cue c)=>authors.TryGetValue(c.Id,out var a)?ReferenceEquals(a,editor.Author)?editor.DraftPreview:a.Current:c.Visual;string nameOf(Cue c)=>details.TryGetValue(c.Id,out var d)?d.Name:c.Name;
  Scene? backOf(Cue c)=>SlidePicture.Behind(details.TryGetValue(c.Id,out var d)?d:c);
  void fill(){
   filled=false;list.Items.Clear();surfaces.Clear();names.Clear();Guid? group=null;int n=0;
   foreach(var (c,g) in order()){
    n++;var tone=ToneOr(g?.Color,"#4A4A50");var whole=new StackPanel();
    if(g!=null&&g.Id!=group){
     var arrow=Icon(closed.Contains(g.Id)?"\uE76C":"\uE70D",10,TextMuted);
     arrow.Margin=new Thickness(0,0,8,0);
     var headRow=new DockPanel();
     headRow.Children.Add(arrow);
     headRow.Children.Add(new Border{Width=11,Height=11,CornerRadius=new CornerRadius(3),Background=tone,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center});
     headRow.Children.Add(new TextBlock{Text=g.Name,FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=TextMain,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
     var id=g.Id;
     var toggle=Ui.Named(new Button{Content=headRow,HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(6,4,6,2),
      BorderThickness=new Thickness(0),Padding=new Thickness(6,4,6,4),Background=Brushes.Transparent},T("Show or hide the slides in")+" "+g.Name);
     AutomationProperties.SetItemStatus(toggle,closed.Contains(id)?T("Collapsed"):T("Expanded"));
     toggle.Click+=(_,_)=>{
      if(!closed.Remove(id))closed.Add(id);
      fill();
      list.Focus();
     };
     whole.Children.Add(toggle);
    }
    group=g?.Id;
    var face=new DockPanel{Margin=new Thickness(10,2,10,8)};
    var label=new DockPanel{Margin=new Thickness(4,3,4,0)};
    DockPanel.SetDock(label,Dock.Bottom);
    face.Children.Add(label);
    var number=Small(n.ToString(),12,TextMuted);
    number.Margin=new Thickness(0,0,9,0);
    label.Children.Add(number);
    var name=Small(nameOf(c),13,Ui.Text);
    name.TextTrimming=TextTrimming.CharacterEllipsis;
    VisualEditor.TextTip(name);
    label.Children.Add(name);
    names[c.Id]=name;
    var s=new Surface{Checker=true};
    surfaces[c.Id]=s;
    s.Behind=backOf(c);
    s.Preview(shown(c).Seen());
    var edge=new Border{BorderThickness=new Thickness(2),BorderBrush=Brushes.Transparent,CornerRadius=new CornerRadius(8),Padding=new Thickness(2),Child=new DesignPreview(s)};
    face.Children.Add(edge);
    if(g!=null&&closed.Contains(g.Id))face.Visibility=Visibility.Collapsed;
    whole.Children.Add(face);
    var item=new ListBoxItem{Content=whole,Tag=c.Id,Padding=new Thickness(0),Style=(Style)Resources["SlideItem"]};AutomationProperties.SetName(item,nameOf(c));item.Selected+=(_,_)=>{edge.BorderBrush=Ui.Sky;number.Foreground=name.Foreground=Ui.Sky;};item.Unselected+=(_,_)=>{edge.BorderBrush=Brushes.Transparent;number.Foreground=TextMuted;name.Foreground=Ui.Text;};list.Items.Add(item);
   }
   list.SelectedItem=list.Items.OfType<ListBoxItem>().First(i=>Equals(i.Tag,cue.Id));filled=true;if(putBack!=null)putBack.IsEnabled=past.Count>0;
  }
  // Slide and presentation details are part of the same save as the artwork.
  Cue original(Guid id)=>p.Cues.FirstOrDefault(x=>x.Id==id)??song.Cues.Single(x=>x.Id==id);Cue detail()=>details.GetValueOrDefault(cue.Id)??original(cue.Id);bool filling=false;
  bool slideChanged(Guid id)=>authors.TryGetValue(id,out var a)&&a.Current!=original(id).Visual||details.TryGetValue(id,out var d)&&d!=original(id);bool moved()=>!song.Cues.Select(c=>c.Id).SequenceEqual(p.Cues.Select(c=>c.Id))||song.Groups.Length!=p.Groups.Length||song.Groups.Zip(p.Groups).Any(x=>x.First.Id!=x.Second.Id||!x.First.CueIds.SequenceEqual(x.Second.CueIds));
  bool about()=>song with{Cues=p.Cues,Groups=p.Groups,Arrangements=p.Arrangements}!=p;int changes()=>song.Cues.Count(c=>slideChanged(c.Id))+(about()?1:0)+(moved()?1:0);
  TextBox text(Panel to,string label,string value,Action<string> set){to.Children.Add(Label(label));var b=new TextBox{Text=value};AutomationProperties.SetName(b,label);b.TextChanged+=(_,_)=>{if(filling)return;set(b.Text);place();};to.Children.Add(b);return b;}
  void setDetail(Func<Cue,Cue> change){details[cue.Id]=change(detail());place();}
  var slidePage=new StackPanel();var cueName=text(slidePage,"Slide name",cue.Name,t=>{setDetail(c=>c with{Name=t});names[cue.Id].Text=t;});
  slidePage.Children.Add(Label("Transition"));var transition=new ComboBox{ItemsSource=TransitionNames};AutomationProperties.SetName(transition,"Transition");transition.SelectionChanged+=(_,_)=>{if(filling||transition.SelectedItem is not string n)return;setDetail(c=>WithTransition(c,n));};slidePage.Children.Add(transition);
  var seconds=text(slidePage,"Transition seconds","",t=>{if(double.TryParse(t,System.Globalization.CultureInfo.InvariantCulture,out var n)&&n is>=0 and<=10)setDetail(c=>c with{TransitionSeconds=n});else editor.Say("Transition seconds must be between 0 and 10.");});
  var note=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=64,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};AutomationProperties.SetName(note,"Slide notes");note.TextChanged+=(_,_)=>{if(!filling)setDetail(c=>c with{Notes=note.Text});};
  var notePane=new DockPanel{Margin=new Thickness(10,6,10,6)};
  var noteHead=Label("Slide notes");noteHead.Margin=new Thickness(0,6,10,0);noteHead.MaxWidth=104;noteHead.TextWrapping=TextWrapping.Wrap;noteHead.VerticalAlignment=VerticalAlignment.Top;
  DockPanel.SetDock(noteHead,Dock.Left);notePane.Children.Add(noteHead);notePane.Children.Add(note);
  editor.SetSlide(slidePage,new Border{Background=Panel,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0),Child=notePane},note);
  var m=p.Metadata??new();var songPage=new StackPanel();void meta(Func<SongMetadata,SongMetadata> change)=>song=song with{Metadata=change(song.Metadata??new())};
  text(songPage,"Title",p.Title,t=>song=song with{Title=t});text(songPage,"Artist",m.Artist,t=>meta(x=>x with{Artist=t}));text(songPage,"Writer / author",m.Author,t=>meta(x=>x with{Author=t}));text(songPage,"Publisher",m.Publisher,t=>meta(x=>x with{Publisher=t}));text(songPage,"Copyright text",m.Copyright,t=>meta(x=>x with{Copyright=t}));text(songPage,"CCLI identifier",m.Ccli,t=>meta(x=>x with{Ccli=t}));text(songPage,"Song key",m.Key,t=>meta(x=>x with{Key=t}));
  songPage.Children.Add(Label("Show copyright on"));var policies=new[]{("None","No slides"),("First","First slide"),("Last","Last slide"),("All","Every slide")};var policy=new ComboBox{ItemsSource=policies.Select(x=>x.Item2).ToArray(),SelectedIndex=Math.Max(0,Array.FindIndex(policies,x=>x.Item1==m.CreditPolicy))};AutomationProperties.SetName(policy,"Show copyright on");policy.SelectionChanged+=(_,_)=>{meta(x=>x with{CreditPolicy=policies[policy.SelectedIndex].Item1});place();};songPage.Children.Add(policy);
  songPage.Children.Add(Label("Default transition"));var usual=new ComboBox{ItemsSource=TransitionNames,SelectedItem=p.Transition is SlideTransition st?Motions.Label(st.Kind):TransitionNames[0]};AutomationProperties.SetName(usual,"Default transition for this presentation");usual.SelectionChanged+=(_,_)=>{song=song with{Transition=usual.SelectedIndex<=0?null:new(Motions.Transitions[usual.SelectedIndex-1].Kind,song.Transition?.Seconds??.6)};place();};songPage.Children.Add(usual);text(songPage,"Default transition seconds",(p.Transition?.Seconds??.6).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture),t=>{if(song.Transition!=null&&double.TryParse(t,System.Globalization.CultureInfo.InvariantCulture,out var n)&&n is >=0 and <=10)song=song with{Transition=song.Transition with{Seconds=n}};});editor.SetPresentation(songPage);
  void showDetails(){filling=true;try{var c=detail();cueName.Text=c.Name;transition.SelectedItem=TransitionName(c);seconds.Text=c.TransitionSeconds.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);note.Text=c.Notes;}finally{filling=false;}}
  void place(){
   int n=order().Select((x,i)=>(x.Cue.Id,i)).First(x=>x.Id==cue.Id).i;
   int changed=changes();
   if(!slideChanged(cue.Id)&&!editor.DraftPreview.Elements.SequenceEqual(editor.Author.Current.Elements))changed++;
   DraftPosition(where,n+1,song.Cues.Length,changed);
  }
  void go(Cue next){if(!authors.TryGetValue(next.Id,out var a))authors[next.Id]=a=new SceneAuthor(next.Visual);var previous=cue;cue=next;editor.SetBehind(backOf(next),occurrence);editor.Load(a);if(surfaces.TryGetValue(previous.Id,out var old)&&authors.TryGetValue(previous.Id,out var was))old.Preview(was.Current.Seen());showDetails();place();}
  list.SelectionChanged+=(_,_)=>{if(!filled||list.SelectedItem is not ListBoxItem{Tag:Guid id}||id==cue.Id)return;
   if(!editor.TryCommitFields()){list.SelectedItem=list.Items.OfType<ListBoxItem>().FirstOrDefault(row=>row.Tag is Guid oldId&&oldId==cue.Id);return;}
   go(song.Cues.Single(c=>c.Id==id));};
  editor.DraftChanged+=()=>{
   if(!ReferenceEquals(activeEditorMode,mode)||!authors.TryGetValue(cue.Id,out var a)||!ReferenceEquals(a,editor.Author))return;
   if(surfaces.TryGetValue(cue.Id,out var s))s.Preview(editor.DraftPreview.Seen());
   place();
  };
  void change(Presentation next,Cue? open,string said){past.Push(song);song=next;if(open!=null)go(open);fill();place();editor.Say(said);list.ScrollIntoView(list.SelectedItem);}
  void insert(Cue made,string said){
   int at=Array.FindIndex(song.Cues,c=>c.Id==cue.Id)+1;var here=order().First(x=>x.Cue.Id==cue.Id).Group;Cue[] cues=[..song.Cues.Take(at),made,..song.Cues.Skip(at)];
   change(song with{Cues=cues,Groups=here==null?song.Groups:song.Groups.Select(g=>{if(g.Id!=here.Id)return g;var ids=g.CueIds.ToList();ids.Insert(ids.IndexOf(cue.Id)+1,made.Id);return g with{CueIds=ids.ToArray()};}).ToArray()},made,said);
  }
  Cue copy(string name,bool blank){editor.Settle();var now=detail();return now with{Id=Guid.NewGuid(),Name=name,Hotkey=null,Notes=blank?"":now.Notes,Actions=blank?[]:now.Actions,Visual=editor.Author.Current with{Elements=ObjectGroups.Copy(editor.Author.Current.Elements).Select(e=>blank&&e.Type==ShapeType.Text&&e.Binding=="None"?e with{Value="",Chords=null,TextStyles=null}:e).ToArray()}};}
  void addSlide()=>insert(copy("New slide",true),"Added a slide with the same look.");void twin()=>insert(copy(nameOf(detail()).Length>190?nameOf(detail()):nameOf(detail())+" copy",false),"Duplicated the slide.");
  void remove(){var all=order().Select(x=>x.Cue).ToArray();if(all.Length==1){editor.Say("A presentation needs at least one slide.");return;}editor.Settle();int at=Array.FindIndex(all,c=>c.Id==cue.Id);var next=all[at==all.Length-1?at-1:at+1];change(SlideEdits.Remove(song,[cue.Id]),next,"Removed the slide. Put it back with the arrow above the slides.");}
  void restore(){if(past.Count==0)return;editor.Settle();var gone=song;song=past.Pop();var open=song.Cues.FirstOrDefault(c=>c.Id==cue.Id)??song.Cues.FirstOrDefault(c=>gone.Cues.All(x=>x.Id!=c.Id))??song.Cues[0];song=song with{Title=gone.Title,Metadata=gone.Metadata,Transition=gone.Transition};if(open.Id!=cue.Id)go(open);else if(gone.Cues.Length<song.Cues.Length)go(song.Cues.First(c=>gone.Cues.All(x=>x.Id!=c.Id)));fill();place();editor.Say("Put back.");}
  void move(Guid id,Guid beside,bool after){
   if(id==beside)return;var all=order().ToArray();var home=all.First(x=>x.Cue.Id==id).Group;var to=all.First(x=>x.Cue.Id==beside).Group;if(home==null||to==null){editor.Say("Put these slides in a group first.");return;}if(home.Id!=to.Id&&home.CueIds.Length==1){editor.Say($"{home.Name} needs at least one slide.");return;}
   var groups=song.Groups.Select(g=>{var ids=g.CueIds.ToList();if(g.Id==home.Id)ids.Remove(id);if(g.Id==to.Id)ids.Insert(ids.IndexOf(beside)+(after?1:0),id);return g with{CueIds=ids.ToArray()};}).ToArray();change(song with{Groups=groups},null,"Moved the slide.");
  }
  const string slideDrag="PresenterStudio/EditorSlide";Point press=default;Guid? held=null;list.PreviewMouseLeftButtonDown+=(_,e)=>{press=e.GetPosition(list);held=surfaces.FirstOrDefault(x=>x.Value.IsMouseOver).Value is Surface over?surfaces.First(x=>x.Value==over).Key:null;};list.PreviewMouseLeftButtonUp+=(_,_)=>held=null;
  list.PreviewMouseMove+=(_,e)=>{if(held is not Guid id||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(list)-press).Length<6)return;held=null;DragGhost.Run(surfaces[id],surfaces[id],new DataObject(slideDrag,id.ToString()),DragDropEffects.Move);DropMark.Clear();};
  (Guid Id,Surface Face,bool After)? near(DragEventArgs e){(Guid,Surface,bool)? best=null;double far=double.MaxValue;foreach(var (id,s) in surfaces){if(!s.Shown())continue;double y=e.GetPosition(s).Y-s.ActualHeight/2;if(Math.Abs(y)<far){far=Math.Abs(y);best=(id,s,y>0);}}return best;}
  list.DragOver+=(_,e)=>{if(e.Data.GetDataPresent(slideDrag)){DropMark.Scroll(list,e);if(near(e) is { } n)DropMark.Show(n.Face,n.After?DropSide.Bottom:DropSide.Top);e.Effects=DragDropEffects.Move;}else e.Effects=DragDropEffects.None;e.Handled=true;};list.DragLeave+=(_,_)=>DropMark.Clear();list.Drop+=(_,e)=>{DropMark.Clear();if(e.Data.GetData(slideDrag) is string id&&near(e) is { } n)move(Guid.Parse(id),n.Id,n.After);e.Handled=true;};
  var nav=new DockPanel();var navHead=new DockPanel{Margin=new Thickness(12,6,6,4)};DockPanel.SetDock(navHead,Dock.Top);nav.Children.Add(navHead);var keys=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(keys,Dock.Right);navHead.Children.Add(keys);
  Button key(string glyph,string name,Action run){var b=IconButton(glyph,name,()=>{try{run();}catch(Exception e){editor.Say(e.Message);}});b.Width=28;b.Margin=new Thickness(1,0,1,0);b.Background=b.BorderBrush=Brushes.Transparent;keys.Children.Add(b);return b;}
  putBack=key("\uE7A7","Put the slides back as they were",restore);key("\uE74D","Remove this slide",remove);key("\uE8C8","Duplicate this slide",twin);key("\uE710","Add a slide",addSlide);var navTitle=Small(T("Slides"),16,TextMain);navTitle.FontWeight=FontWeights.SemiBold;navTitle.VerticalAlignment=VerticalAlignment.Center;navHead.Children.Add(navTitle);
  var listMenu=new ContextMenu();foreach(var (label,run) in new (string,Action)[]{("Add a slide",addSlide),("Duplicate this slide",twin),("Remove this slide",remove)}){var i=new MenuItem{Header=T(label)};i.Click+=(_,_)=>{try{run();}catch(Exception e){editor.Say(e.Message);}};listMenu.Items.Add(i);}list.ContextMenu=listMenu;
  list.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Delete){try{remove();}catch(Exception x){editor.Say(x.Message);}e.Handled=true;}else if(e.Key==Key.D&&Keyboard.Modifiers==ModifierKeys.Control){twin();e.Handled=true;}};
  nav.Children.Add(list);fill();editor.SetNavigator(nav);showDetails();place();list.Loaded+=(_,_)=>list.ScrollIntoView(list.SelectedItem);
  list.SizeChanged+=(_,e)=>{
   if(e.HeightChanged&&e.NewSize.Height>0&&list.SelectedItem!=null)
    list.ScrollIntoView(list.SelectedItem);
  };
  FrameworkElement? view=null;void complete(Scene? scene){
   int count=changes();
   // Cancel keeps the editor open when the operator decides not to discard.
   if(scene==null&&count>0&&!Discard(count==1?"this slide":$"{count} slides")){editor.Resume(complete);return;}
   if(scene==null||count==0){CloseMode();return;}
   bool rearranged=moved();var added=song.Cues.Where(c=>p.Cues.All(x=>x.Id!=c.Id)).Select(c=>c.Id).ToHashSet();var edits=song.Cues.Where(c=>slideChanged(c.Id)).Select(c=>c.Id).ToHashSet();var latest=doc.Library.FirstOrDefault(x=>x.Id==p.Id);if(latest==null||rearranged&&!latest.Cues.Select(c=>c.Id).SequenceEqual(p.Cues.Select(c=>c.Id))||edits.Any(id=>!added.Contains(id)&&latest.Cues.All(c=>c.Id!=id))){CloseMode();state.Text="An edited slide no longer exists, so nothing was saved.";return;}
   Cue saved(Cue c){if(!edits.Contains(c.Id))return c;if(authors.TryGetValue(c.Id,out var a))c=c with{Visual=a.Current};var was=original(c.Id);if(details.TryGetValue(c.Id,out var d))c=c with{Name=d.Name!=was.Name?d.Name.Trim():c.Name,Notes=d.Notes!=was.Notes?d.Notes:c.Notes,Transition=d.Transition!=was.Transition?d.Transition:c.Transition,HardCut=d.HardCut!=was.HardCut?d.HardCut:c.HardCut,TransitionSeconds=d.TransitionSeconds!=was.TransitionSeconds?d.TransitionSeconds:c.TransitionSeconds};return c;}
   try{if(string.IsNullOrWhiteSpace(song.Title))throw new InvalidOperationException("Enter a title for the presentation.");if(song.Cues.Any(c=>details.TryGetValue(c.Id,out var d)&&string.IsNullOrWhiteSpace(d.Name)))throw new InvalidOperationException("Every slide needs a name.");if(rearranged&&p.Cues.Any(c=>song.Cues.All(x=>x.Id!=c.Id))&&!verify&&recovery!=null&&!FlushRecovery(true))throw new InvalidOperationException("Could not save a recovery copy before removing slides. Save the workspace and try again.");
    var whole=rearranged?latest with{Cues=song.Cues.Select(c=>latest.Cues.FirstOrDefault(x=>x.Id==c.Id)??c).ToArray(),Groups=song.Groups,Arrangements=song.Arrangements}:latest;Replace(whole with{Cues=whole.Cues.Select(saved).ToArray(),Title=song.Title!=p.Title?song.Title.Trim():latest.Title,Metadata=song.Metadata!=p.Metadata?song.Metadata:latest.Metadata,Transition=song.Transition!=p.Transition?song.Transition:latest.Transition});}
   catch(Exception e){editor.Resume(complete);editor.Say(e.Message);return;}
   CloseMode();state.Text=edits.Count==0?rearranged?"Saved the new slide order.":"Saved the presentation details.":$"Saved {edits.Count} slide{(edits.Count==1?"":"s")} to the draft. Take the slide to show the change.";
  }
  var newer=Mini("New editor",()=>{var (song_,at)=(p.Id,cue.Id);editor.SaveNow();if(activeEditorMode==null)ChooseEditor(false,song_,at);},"Save and open the new editor");newer.Content=T("New editor");newer.Margin=new Thickness(0,0,6,0);tools.Children.Add(newer);view=editor.DetachForHost(this,complete);editor.MoveActions(tools);modeSave=editor.SaveNow;body.Children.Add(view);
 }
 void OpenReflowMode(Presentation? chosen=null){
  if(activeEditorMode!=null||(chosen??Selected) is not Presentation p)return;
  var list=p.Cues.ToList();var groupMap=p.Groups.ToDictionary(g=>g.Id,g=>g.CueIds.ToList());var steps=new Stack<(List<Cue> Cues,Dictionary<Guid,List<Guid>> Groups)>();bool touched=false;
  var (mode,body,tools,status)=OpenMode(p.Title,true,true);MarkTool("Reflow");modeSong=p.Id;modeSave=()=>finish(true);
  void remember(){steps.Push((list.ToList(),groupMap.ToDictionary(g=>g.Key,g=>g.Value.ToList())));touched=true;}
  void finish(bool save){
   if(!save&&touched&&!Discard("these lyrics"))return;
   if(save&&touched){var latest=doc.Library.Single(x=>x.Id==p.Id);if(!latest.Cues.Select(c=>c.Id).SequenceEqual(p.Cues.Select(c=>c.Id)))throw new InvalidOperationException("The song changed while Reflow was open. Cancel and open it again.");foreach(var c in list)Workspace.ValidateScene(c.Visual);var kept=list.Select(c=>c.Id).ToHashSet();Replace(latest with{Cues=list.ToArray(),Groups=latest.Groups.Select(g=>groupMap.TryGetValue(g.Id,out var ids)?g with{CueIds=ids.Where(kept.Contains).ToArray()}:g).ToArray()});}
   CloseMode();
  }
  var undo=IconButton("\uE7A7","Undo split or merge",()=>{});tools.Children.Add(undo);var cancel=Mini("Cancel",()=>finish(false));cancel.Margin=new Thickness(8,0,6,0);tools.Children.Add(cancel);var ok=Primary(Mini("Save & return to Show",()=>{try{finish(true);}catch(Exception e){status.Text=e.Message;}}));ok.Margin=new Thickness(0);tools.Children.Add(ok);mode.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){try{finish(true);}catch(Exception x){status.Text=x.Message;}e.Handled=true;}};
  var nav=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(16,10,16,6)};
  AutomationProperties.SetName(nav,T("Song order"));
  var navBar=new ScrollViewer{Background=Ui.Side,Content=nav,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
   VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
  navBar.PreviewMouseWheel+=(_,e)=>{
   if(navBar.ScrollableWidth<=0)return;
   navBar.ScrollToHorizontalOffset(navBar.HorizontalOffset-e.Delta);
   e.Handled=true;
  };
  DockPanel.SetDock(navBar,Dock.Top);
  body.Children.Add(navBar);
  var stack=new StackPanel{Margin=new Thickness(18,16,18,26)};var scroll=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};body.Children.Add(scroll);
  Element? lyric(Cue c){var t=c.Visual.Elements.Where(e=>e.Type==ShapeType.Text).ToArray();return t.Length==1&&!t[0].Locked?t[0]:null;}
  Cue withText(Cue c,Element el,string text,ChordMark[] marks,TextStyleSpan[]? styles)=>c with{Visual=c.Visual with{Elements=c.Visual.Elements.Select(x=>x.Id==el.Id?x with{Value=text,Chords=marks,TextStyles=styles}:x).ToArray()}};
  void split(Guid id,Guid element,string whole,int caret){
   if(caret<=0||caret>=whole.Length||whole[caret-1]!='\n'&&whole[caret]!='\n')throw new InvalidOperationException("Put the cursor at the end of a line, then split.");
   var a=ChordSong.ParseInline(whole[..caret].TrimEnd('\r','\n'));var b=ChordSong.ParseInline(whole[caret..].TrimStart('\r','\n'));if(a.Text.Trim()==""||b.Text.Trim()=="")throw new InvalidOperationException("Both slides need at least one line.");remember();
   var idx=list.FindIndex(x=>x.Id==id);var first=list[idx];var x=first.Visual.Elements.Single(e=>e.Id==element);
   var second=withText(first,x,b.Text,b.Marks,x.Value.EndsWith(b.Text,StringComparison.Ordinal)?RichText.Slice(x.TextStyles,x.Value.Length-b.Text.Length,b.Text.Length):RichText.Remap(x.Value,b.Text,x.TextStyles));
   list[idx]=withText(first,x,a.Text,a.Marks,x.Value.StartsWith(a.Text,StringComparison.Ordinal)?RichText.Slice(x.TextStyles,0,a.Text.Length):RichText.Remap(x.Value,a.Text,x.TextStyles));
   var nid=Guid.NewGuid();list.Insert(idx+1,new Cue(nid,first.Name+" cont.",second.Visual with{Elements=ObjectGroups.Copy(second.Visual.Elements)},[],Transition:TransitionKind.Cut));foreach(var ids in groupMap.Values){int at=ids.IndexOf(id);if(at>=0)ids.Insert(at+1,nid);}render();status.Text="Split into two slides.";
  }
  Cue? following(Cue c){foreach(var ids in groupMap.Values){int at=ids.IndexOf(c.Id);if(at>=0)return at+1<ids.Count?list.FirstOrDefault(x=>x.Id==ids[at+1]):null;}return null;}
  void merge(Cue c){
   var next=following(c)??throw new InvalidOperationException("There is no later slide in this group.");c=list.Single(x=>x.Id==c.Id);var a=lyric(c);var b=lyric(next);if(a==null||b==null)throw new InvalidOperationException("Only slides with one unlocked text box can be merged.");
   if(next.Actions.Length>0||next.Follow!=null||next.Hotkey!=null||!string.IsNullOrWhiteSpace(next.Notes)||p.Groups.Count(g=>groupMap[g.Id].Contains(next.Id))>1)throw new InvalidOperationException("The next slide has its own actions, timing, hot key or notes. Move those first.");
   remember();int shift=a.Value.Length+1;var text=a.Value+"\n"+b.Value;var marks=(a.Chords??[]).Concat((b.Chords??[]).Select(m=>m with{Start=m.Start+shift,End=m.End+shift})).ToArray();var styles=(a.TextStyles??[]).Concat((b.TextStyles??[]).Select(t=>t with{Start=t.Start+shift})).ToArray();var joined=withText(c,a,text,marks,styles.Length==0?null:styles);Workspace.ValidateScene(joined.Visual);
   list[list.FindIndex(x=>x.Id==c.Id)]=joined;list.RemoveAll(x=>x.Id==next.Id);foreach(var ids in groupMap.Values)ids.Remove(next.Id);render();status.Text="Merged two slides.";
  }
  void render(){
   double at=scroll.VerticalOffset;stack.Children.Clear();nav.Children.Clear();undo.IsEnabled=steps.Count>0;Guid? shown=null;StackPanel block=null!;int slideNumber=0;
   foreach(var c in list.ToArray()){
    var group=p.Groups.FirstOrDefault(g=>groupMap[g.Id].Contains(c.Id));
    if(shown!=(group?.Id??Guid.Empty)){
     shown=group?.Id??Guid.Empty;
     var tone=ToneOr(group?.Color,"#4A4A50");
     string called=group?.Name??T("Slides");
     var section=new StackPanel{Margin=new Thickness(0,0,0,15)};
     var header=new DockPanel{Margin=new Thickness(0,0,0,7)};
     header.Children.Add(new Border{Width=12,Height=12,CornerRadius=new CornerRadius(3),Background=tone,Margin=new Thickness(0,0,9,0),VerticalAlignment=VerticalAlignment.Center});
     header.Children.Add(new TextBlock{Text=called,FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=TextMain,TextTrimming=TextTrimming.CharacterEllipsis});
     section.Children.Add(header);
     stack.Children.Add(section);
     block=section;
     int count=group==null?1:groupMap[group.Id].Count;
     var jump=Mini("",()=>scroll.ScrollToVerticalOffset(Math.Max(0,section.TranslatePoint(new Point(),stack).Y)),"Go to "+called);
     jump.Content=new TextBlock{Text=called+"  ("+count+")",FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=CueInk(tone),TextTrimming=TextTrimming.CharacterEllipsis};
     jump.MaxWidth=220;
     jump.Background=jump.BorderBrush=tone;
     jump.MinHeight=31;
     jump.Margin=new Thickness(0,0,6,4);
     nav.Children.Add(jump);
    }
    var textElements=c.Visual.Elements.Where(e=>e.Type==ShapeType.Text).ToArray();
    var layout=new Grid{Margin=new Thickness(0,0,0,14)};
    layout.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
    layout.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star),MinWidth=178,MaxWidth=358});
    block.Children.Add(layout);
    var preview=new Surface();
    var screen=new DesignPreview(preview){Margin=new Thickness(8,0,0,0)};
    AutomationProperties.SetName(preview,T("Audience")+", "+c.Name);
    Grid.SetColumn(screen,1);
    layout.Children.Add(screen);
    preview.Preview(c);
    var edits=new StackPanel{Margin=new Thickness(0,0,10,0)};layout.Children.Add(edits);var strip=new DockPanel{MinHeight=34};edits.Children.Add(strip);var row=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(row,Dock.Right);strip.Children.Add(row);var heading=Small($"{++slideNumber}   {c.Name}",13,TextMuted);heading.ToolTip=c.Name;heading.Margin=new Thickness(0,0,8,0);strip.Children.Add(heading);if(textElements.Length==0){edits.Children.Add(Note("This slide has no text. Use Edit to add some."));continue;}
    foreach(var el in textElements){
     if(el.Locked)edits.Children.Add(Note("This text is locked. Unlock it in Edit first."));
     var input=new TextBox{IsReadOnly=el.Locked,Text=ChordSong.FormatInline(el),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=74,MaxLength=20000,FontSize=17,Padding=new Thickness(12,8,12,8),VerticalContentAlignment=VerticalAlignment.Top,Background=Ui.Field,Foreground=TextMain};AutomationProperties.SetName(input,$"Lyrics, {group?.Name} {c.Name}");edits.Children.Add(input);
     if(textElements.Length==1)screen.SizeChanged+=(_,_)=>input.MinHeight=Math.Max(74,screen.ActualHeight-strip.ActualHeight);
     void update(){if(el.Locked)return;int ix=list.FindIndex(x=>x.Id==c.Id);if(ix<0)return;var current=list[ix];var parsed=ChordSong.ParseInline(input.Text);var changed=current with{Visual=current.Visual with{Elements=current.Visual.Elements.Select(x=>x.Id==el.Id?x with{Value=parsed.Text,Chords=parsed.Marks,TextStyles=RichText.Remap(x.Value,parsed.Text,x.TextStyles)}:x).ToArray()}};Workspace.ValidateScene(changed.Visual);list[ix]=changed;touched=true;preview.Preview(changed.Visual);status.Text=T("Unsaved changes");}
     input.TextChanged+=(_,_)=>{try{update();}catch(Exception ex){status.Text=ex.Message;}};
     if(textElements.Length==1&&group!=null&&!el.Locked){
      void act(Action a){try{a();}catch(Exception e){status.Text=e.Message;}}
      row.Children.Add(Mini("Split at cursor",()=>act(()=>split(c.Id,el.Id,input.Text,input.CaretIndex)),"Split at cursor (Ctrl+Enter)"));if(following(c)!=null)row.Children.Add(Mini("Merge with next",()=>act(()=>merge(c))));input.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){act(()=>split(c.Id,el.Id,input.Text,input.CaretIndex));e.Handled=true;}};
     }
    }
   }
   var orders=p.Groups.ToDictionary(g=>g.Id,g=>g.Name);stack.Children.Add(Heading("Song orders"));foreach(var a in p.Arrangements)stack.Children.Add(Note(a.Name+": "+string.Join(", ",a.GroupIds.Select(g=>orders[g]))));if(p.Arrangements.Length==0)stack.Children.Add(Note("As written."));stack.Children.Add(Note("Splitting or merging inside a group updates every place that group repeats."));scroll.UpdateLayout();scroll.ScrollToVerticalOffset(at);
  }
  undo.Click+=(_,_)=>{if(steps.TryPop(out var x)){(list,groupMap)=x;render();}};render();status.Text=T("[G] Chords stay on stage");
  status.ToolTip=T("Edit lyrics here. Chords go in brackets, such as [G], and only show on stage.");
 }
}
