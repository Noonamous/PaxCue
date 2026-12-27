using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// The song order strip, picture tiles, and the small windows for placeholders, playlist folders, song groups and macros.
public partial class MainWindow{
 (Workspace Draft,Playlist Service,Entry[] Entries)? smartOrder;
 Entry? OrderEntry(){
  if(smartOrder is {} prior&&(!ReferenceEquals(prior.Draft,doc)||prior.Service.Id!=playlist))smartOrder=null;
  if(browsing||doc.Playlists.FirstOrDefault(p=>p.Id==playlist) is not Playlist pl)return null;
  // A live change need not run the entire library query and regenerate every smart
  // entry id. Both the source library and playlist are immutable within this draft.
  var all=pl.Entries;
  if(!string.IsNullOrWhiteSpace(pl.SmartQuery)){
   smartOrder??=(doc,pl,Rundown.ResolveEntries(doc,pl));
   all=smartOrder.Value.Entries;
  }
  return (setList.SelectedItem is SetRow s?all.FirstOrDefault(e=>e.Id==s.Entry.Id):null)??all.FirstOrDefault(e=>e.Id==engine.State.Current?.Entry)??all.FirstOrDefault();
 }
 void ScrollToGroup(int group){
  for(int i=0;i<engine.Sequence.Count&&i<cueCards.Count;i++){var o=engine.Sequence[i];if(o.GroupIndex!=group||!browsing&&o.Entry!=orderEntry)continue;var card=(CueCard)cueCards[i];Realize(card);groupStack.UpdateLayout();card.BringIntoView(new Rect(0,-30,Math.Max(1,card.ActualWidth),CardHeight*1.9));return;}
  throw new InvalidOperationException("That part has no slides.");
 }
 // ---- Picture tiles ---------------------------------------------------------------------
 // A tile keeps the same name for screen readers as the plain button it replaced.
 Button Tile(string text,Action run,string? tip,Scene? picture,Brush? color=null){
  var b=Mini(text,run,tip);b.Width=104;b.Height=84;b.Padding=new Thickness(3);b.Margin=new Thickness(0,0,5,5);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.VerticalContentAlignment=VerticalAlignment.Stretch;
  var face=new DockPanel();var words=new TextBlock{Text=text,FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis,TextAlignment=TextAlignment.Center,Width=94,Margin=new Thickness(1,4,1,1)};DockPanel.SetDock(words,Dock.Bottom);face.Children.Add(words);
  if(picture!=null){var surface=new Surface{Checker=true};surface.Preview(picture);face.Children.Add(new Border{Child=surface,ClipToBounds=true,Width=96,Height=54,Background=System.Windows.Media.Brushes.Black});}else{var tone=color??Tone("#5F7185");var mark=Icon("\uE945",20,Luminance(tone)>.42?Brushes.Black:Brushes.White);mark.HorizontalAlignment=HorizontalAlignment.Center;mark.VerticalAlignment=VerticalAlignment.Center;face.Children.Add(new Border{Background=tone,CornerRadius=new CornerRadius(3),Width=96,Height=54,Child=mark});}
  b.Content=face;return b;
 }
 static WrapPanel Tiles(StackPanel into){if(into.Children.Count>0&&into.Children[^1] is WrapPanel last)return last;var w=new WrapPanel{Margin=new Thickness(0,0,-6,4)};into.Children.Add(w);return w;}

 // ---- Placeholders ----------------------------------------------------------------------
 sealed record SlotRow(Guid Id,string Label,Brush Color,string Detail){public bool IsHeader=>false;public bool IsSlot=>true;public string Number=>"";public bool Live=>false;public Scene? Picture=>null;public double Share=>0;public override string ToString()=>Label+", to be filled";}
 int LineAfterSelection(){var lines=ServicePlanner.Lines(doc.Playlists.Single(p=>p.Id==playlist));var id=setList.SelectedItem switch{SetRow s=>s.Entry.Id,HeaderRow h=>h.Id,SlotRow l=>l.Id,_=>Guid.Empty};int at=Array.FindIndex(lines,l=>l.Id==id);return at<0?lines.Length:at+1;}
 void AddPlaceholder(){if(Prompt("Name the placeholder","Offering song") is string n)EditCurrentPlaylist(p=>ServicePlanner.AddPlaceholder(p,n,LineAfterSelection()));}
 void AddServiceHeader(){if(Prompt("Name the header","New section") is string n)EditCurrentPlaylist(p=>ServicePlanner.AddSection(p,n,LineAfterSelection()));}
 void FillPlaceholder(Guid slot,Guid song){EditCurrentPlaylist(p=>ServicePlanner.FillPlaceholder(p,slot,doc.Library.Single(x=>x.Id==song)));state.Text="Placeholder filled with "+doc.Library.Single(x=>x.Id==song).Title+".";}
 void ChooseForPlaceholder(SlotRow slot){
  RequireEditing();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Fill "+slot.Label,panel,480,560);var search=new TextBox();AutomationProperties.SetName(search,"Find a presentation");panel.Children.Add(search);var list=new ListBox{Height=340,Margin=new Thickness(0,8,0,8),ItemTemplate=(DataTemplate)this.FindResource("SongRow")};AutomationProperties.SetName(list,"Presentations");panel.Children.Add(list);
  void fill(){var terms=LibrarySearch.Parse(search.Text);list.ItemsSource=LibrarySearch.Find(doc,search.Text).Select(p=>new SongRow(p,terms.Length==0?"":LibrarySearch.Snippet(p,terms))).ToArray();if(list.Items.Count==1)list.SelectedIndex=0;}search.TextChanged+=(_,_)=>fill();fill();
  void use(){if(list.SelectedItem is not SongRow r)throw new InvalidOperationException("Choose a presentation in the list.");FillPlaceholder(slot.Id,r.Song.Id);w.Close();}
  list.MouseDoubleClick+=(_,_)=>Attempt(use);search.KeyDown+=(_,e)=>{if(e.Key==Key.Down){list.Focus();e.Handled=true;}};var ok=Primary(Mini("Use this presentation",use));ok.IsDefault=true;ok.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(ok);w.Loaded+=(_,_)=>search.Focus();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 void FillSlotMenu(ContextMenu menu,SlotRow slot){
  menu.Items.Clear();menu.Items.Add(Item("Choose a presentation…",()=>ChooseForPlaceholder(slot)));menu.Items.Add(Item("Rename placeholder…",()=>{if(Prompt("Placeholder name",slot.Label) is string n)EditCurrentPlaylist(p=>ServicePlanner.RenamePlaceholder(p,slot.Id,n));}));
  menu.Items.Add(Item("Move up",()=>EditCurrentPlaylist(p=>ServicePlanner.Nudge(p,[slot.Id],-1))));menu.Items.Add(Item("Move down",()=>EditCurrentPlaylist(p=>ServicePlanner.Nudge(p,[slot.Id],1))));menu.Items.Add(new Separator());menu.Items.Add(Item("Remove placeholder",()=>EditCurrentPlaylist(p=>ServicePlanner.Remove(p,[slot.Id]))));
 }

 // ---- Playlist folders ------------------------------------------------------------------
 readonly HashSet<string> closedFolders=new(StringComparer.OrdinalIgnoreCase);
 NavItem[] PlaylistNav(){
  var rows=new List<NavItem>();var all=ServicePlanner.Folders(doc);
  NavItem row(Studio.Core.Playlist p,int depth)=>new(p.Name,p.Template?"\uE8A5":string.IsNullOrWhiteSpace(p.SmartQuery)?"\uE8FD":"\uE945",p.Id){Depth=depth};
  void folder(string path,int depth){
   bool shut=closedFolders.Contains(path);rows.Add(new(path[(path.LastIndexOf('/')+1)..],shut?"\uE8B7":"\uE838",null,"folder"){Depth=depth,Path=path});if(shut)return;
   foreach(var f in all.Where(f=>f.StartsWith(path+"/",StringComparison.OrdinalIgnoreCase)&&f.IndexOf('/',path.Length+1)<0))folder(f,depth+1);foreach(var p in doc.Playlists.Where(p=>string.Equals(p.Folder,path,StringComparison.OrdinalIgnoreCase)))rows.Add(row(p,depth+1));
  }
  foreach(var f in all.Where(f=>!f.Contains('/')))folder(f,0);foreach(var p in doc.Playlists.Where(p=>string.IsNullOrEmpty(p.Folder)))rows.Add(row(p,0));return rows.ToArray();
 }
 void ToggleFolder(string path){if(!closedFolders.Remove(path))closedFolders.Add(path);SyncNav();}
 void MoveToFolder(Guid list,string folder){RequireEditing();var next=ServicePlanner.SetFolder(doc,list,folder);closedFolders.Remove(ServicePlanner.CleanFolder(folder));Rebase(next);}
 void FillNavMenu(ContextMenu menu,NavItem n){
  menu.Items.Clear();if(n.Kind=="folder"){menu.Items.Add(Item(closedFolders.Contains(n.Path)?"Open folder":"Close folder",()=>ToggleFolder(n.Path)));menu.Items.Add(Item("Rename folder…",()=>{if(Prompt("Folder name",n.Name) is string name&&name.Trim()!=""){RequireEditing();Rebase(ServicePlanner.RenameFolder(doc,n.Path,name.Replace('/','-')));}}));menu.Items.Add(Item("Remove folder and keep its playlists",()=>{RequireEditing();Rebase(ServicePlanner.RenameFolder(doc,n.Path,""));}));return;}
  if(doc.Playlists.FirstOrDefault(x=>x.Id==n.Id) is not Studio.Core.Playlist p)return;
  menu.Items.Add(Item("Rename playlist…",()=>{if(Prompt("Playlist name",p.Name) is string name&&!string.IsNullOrWhiteSpace(name)){RequireEditing();Rebase(ServicePlanner.WithPlaylist(doc,p with{Name=name.Trim()}));}}));
  menu.Items.Add(Sub("Move to folder",new object[]{Item("No folder",()=>MoveToFolder(p.Id,""),string.IsNullOrEmpty(p.Folder))}.Concat(ServicePlanner.Folders(doc).Select(f=>(object)Item(f.Replace("/","  ›  "),()=>MoveToFolder(p.Id,f),string.Equals(f,p.Folder,StringComparison.OrdinalIgnoreCase)))).Append(new Separator()).Append(Item("New folder…",()=>{if(Prompt("Name the folder","2026") is string f&&f.Trim()!="")MoveToFolder(p.Id,f);}))));
 }

 // ---- Song groups -----------------------------------------------------------------------
 GroupPreset[] Presets=>doc.GroupPresets??GroupPreset.Defaults;
 static readonly string[] PresetColors=["#3972BD","#465CA3","#7A5BB5","#A8508E","#B5523F","#D19B43","#8C7A4A","#4B8C6B","#2F8F8F","#5F7185","#C2487A","#6D4C41"];
 WrapPanel Swatches(string? now,Action<string?> pick,bool none=false){
  var row=new WrapPanel();void draw(){row.Children.Clear();foreach(var c in none?[null,..PresetColors]:(string?[])[..PresetColors]){var b=Mini("",()=>{now=c;pick(c);draw();},c==null?"No color":"Color "+c);b.Width=26;b.Height=26;b.MinHeight=26;b.Padding=new Thickness(0);b.Background=c==null?Raised:Tone(c);b.BorderThickness=new Thickness(2);b.BorderBrush=string.Equals(c,now,StringComparison.OrdinalIgnoreCase)?Brushes.White:Brushes.Transparent;if(c==null)b.Content=Icon("\uE711",10);row.Children.Add(b);}}draw();return row;
 }
 void GroupPresetPanel(){
  RequireEditing();var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Song groups",panel,560,680);var work=Presets.ToList();int at=0;
  panel.Children.Add(Note("Names and colors offered for song groups. A key jumps to the next group of that kind while the Show screen has focus. A slide's own hot key wins."));
  var list=new ListBox{Height=230,HorizontalContentAlignment=HorizontalAlignment.Stretch};AutomationProperties.SetName(list,"Song groups");panel.Children.Add(list);var tools=new WrapPanel{Margin=new Thickness(0,8,0,0)};panel.Children.Add(tools);var detail=new StackPanel();panel.Children.Add(detail);var hint=Small("",12,Warn);hint.TextWrapping=TextWrapping.Wrap;
  bool busy=false;void rows(){busy=true;list.Items.Clear();foreach(var g in work){var row=new DockPanel();var key=Small(g.Hotkey??"",12,TextMain);DockPanel.SetDock(key,Dock.Right);row.Children.Add(key);var swatch=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(3),Background=ToneOr(g.Color,"#5F7185"),Margin=new Thickness(0,0,9,0)};DockPanel.SetDock(swatch,Dock.Left);row.Children.Add(swatch);row.Children.Add(Small(g.Name,13,TextMain));var item=new ListBoxItem{Content=row};AutomationProperties.SetName(item,g.Name);list.Items.Add(item);}at=Math.Clamp(at,0,Math.Max(0,work.Count-1));list.SelectedIndex=work.Count==0?-1:at;busy=false;}
  void form(){detail.Children.Clear();if(work.Count==0)return;var g=work[at];detail.Children.Add(Label("Name"));var name=new TextBox{Text=g.Name,MaxLength=60};AutomationProperties.SetName(name,"Group name");name.TextChanged+=(_,_)=>{work[at]=work[at] with{Name=name.Text.Trim()};rows();};detail.Children.Add(name);detail.Children.Add(Label("Key (one letter or number, blank for none)"));var key=new TextBox{Text=g.Hotkey??"",MaxLength=1,Width=60,HorizontalAlignment=HorizontalAlignment.Left};AutomationProperties.SetName(key,"Group key");key.TextChanged+=(_,_)=>{work[at]=work[at] with{Hotkey=key.Text.Trim()==""?null:key.Text.Trim().ToUpperInvariant()};rows();};detail.Children.Add(key);detail.Children.Add(Label("Color"));detail.Children.Add(Swatches(g.Color,c=>{work[at]=work[at] with{Color=c!};rows();}));}
  list.SelectionChanged+=(_,_)=>{if(busy||list.SelectedIndex<0)return;at=list.SelectedIndex;form();};
  tools.Children.Add(Mini("Add",()=>{work.Add(new("New group","#5F7185"));at=work.Count-1;rows();form();},"Add a group"));tools.Children.Add(Mini("Remove",()=>{if(work.Count==0)return;work.RemoveAt(at);rows();form();},"Remove this group"));tools.Children.Add(Mini("Move up",()=>{if(at<=0)return;(work[at-1],work[at])=(work[at],work[at-1]);at--;rows();}));tools.Children.Add(Mini("Move down",()=>{if(at>=work.Count-1)return;(work[at+1],work[at])=(work[at],work[at+1]);at++;rows();}));tools.Children.Add(Mini("Back to the standard list",()=>{work=GroupPreset.Defaults.ToList();at=0;rows();form();}));
  var recolor=new CheckBox{Content="Also recolor these groups in every song",Margin=new Thickness(0,14,0,4)};panel.Children.Add(recolor);panel.Children.Add(hint);
  var ok=Primary(Mini("Save",()=>{try{var next=doc with{GroupPresets=work.ToArray()};next.Validate();Rebase(recolor.IsChecked==true?GroupPreset.Recolor(next):next);w.Close();state.Text="Song groups saved.";}catch(InvalidDataException){hint.Text="Each group needs its own name, and each key can be used once.";}},"Save song groups"));ok.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(ok);rows();form();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }

 // ---- Macros ----------------------------------------------------------------------------
 void MacrosPanel(){
  RequireEditing();var panel=new StackPanel{Margin=new Thickness(18,6,18,14)};var w=Dialog("Macros",panel,624,540);
  var list=Ui.Named(new ListBox{Height=234},"Macros");panel.Children.Add(list);
  var empty=Label("No macros");panel.Children.Add(empty);
  var feedback=ProductionStatus("",Warn);feedback.Visibility=Visibility.Collapsed;
  var tools=new WrapPanel{Margin=new Thickness(0,10,0,0)};panel.Children.Add(tools);
  var add=Primary(MiniFace("New macro…"));var open=MiniFace("Edit…","Edit this macro");var copy=MiniFace("Duplicate");
  var up=MiniFace("Move up");var down=MiniFace("Move down");var remove=MiniFace("Delete","Delete this macro");
  foreach(var b in new[]{add,open,copy,up,down,remove})tools.Children.Add(b);
  panel.Children.Add(feedback);
  var confirm=new WrapPanel();panel.Children.Add(confirm);var cancel=MiniFace("Cancel");var delete=MiniFace("Delete macro");confirm.Children.Add(cancel);confirm.Children.Add(delete);
  Macro? pending=null;
  Macro? chosen()=>list.SelectedItem is ListBoxItem{Tag:Macro m}?m:null;
  void sync(){
   var selected=chosen()!=null;
   empty.Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
   list.Visibility=list.Items.Count==0?Visibility.Collapsed:Visibility.Visible;
   open.IsEnabled=copy.IsEnabled=remove.IsEnabled=selected;
   up.IsEnabled=selected&&list.SelectedIndex>0;
   down.IsEnabled=selected&&list.SelectedIndex+1<list.Items.Count;
   confirm.Visibility=pending==null?Visibility.Collapsed:Visibility.Visible;
   tools.Visibility=pending==null?Visibility.Visible:Visibility.Collapsed;
   feedback.Visibility=pending!=null||!string.IsNullOrEmpty(feedback.Text)?Visibility.Visible:Visibility.Collapsed;
  }
  void clear(){pending=null;feedback.Text="";sync();}
  void draw(int pick){
   list.Items.Clear();
   foreach(var m in doc.Macros){
    var row=new DockPanel{Margin=new Thickness(2,4,2,4)};
    var color=new Border{Width=13,Height=13,CornerRadius=new CornerRadius(3),Background=ToneOr(m.Color??"#5F7185","#5F7185"),Margin=new Thickness(0,0,10,0)};
    DockPanel.SetDock(color,Dock.Left);row.Children.Add(color);
    var count=Small(m.Actions.Length==1?"1 action":m.Actions.Length+" "+T("actions"),12);count.Margin=new Thickness(12,0,0,0);count.VerticalAlignment=VerticalAlignment.Center;
    DockPanel.SetDock(count,Dock.Right);row.Children.Add(count);
    var info=new StackPanel();row.Children.Add(info);
    var name=Small("",13,TextMain);name.Text=m.Name;info.Children.Add(name);
    if(!string.IsNullOrWhiteSpace(m.Collection)){var collection=Small("",12);collection.Text=m.Collection;info.Children.Add(collection);}
    var item=new ListBoxItem{Content=row,Tag=m,ToolTip=m.Name};AutomationProperties.SetName(item,m.Name);list.Items.Add(item);
   }
   if(list.Items.Count>0){list.SelectedIndex=Math.Clamp(pick,0,list.Items.Count-1);list.ScrollIntoView(list.SelectedItem);}
   clear();
  }
  void edit(Macro? m){
   int pick=list.SelectedIndex;int before=doc.Macros.Length;ActionEditor(null,m);
   draw(doc.Macros.Length>before?doc.Macros.Length-1:pick);
  }
  void mutate(Func<Workspace> change,int next){
   try{Rebase(change());draw(next);}
   catch(Exception ex){pending=null;feedback.Text=ex.Message;sync();}
  }
  void move(int delta){if(chosen() is Macro m)mutate(()=>MacroEdits.Move(doc,m.Name,delta),list.SelectedIndex+delta);}
  list.SelectionChanged+=(_,_)=>clear();
  add.Click+=(_,_)=>Attempt(()=>edit(null));open.Click+=(_,_)=>{if(chosen() is Macro m)Attempt(()=>edit(m));};
  copy.Click+=(_,_)=>{
   if(chosen() is not Macro m)return;
   string stem=m.Name[..Math.Min(m.Name.Length,86)]+" "+T("copy");string value=stem;
   for(int i=2;doc.Macros.Any(x=>x.Name==value);i++)value=stem+" "+i;
   mutate(()=>MacroEdits.Save(doc,null,m with{Name=value}),doc.Macros.Length);
  };
  up.Click+=(_,_)=>move(-1);down.Click+=(_,_)=>move(1);
  remove.Click+=(_,_)=>{
   if(chosen() is not Macro m)return;
   pending=m;feedback.Text=T("Delete macro")+" “"+m.Name+"”? "+T("Its shortcuts and MIDI bindings will also be removed.");sync();cancel.Focus();
  };
  cancel.Click+=(_,_)=>clear();
  delete.Click+=(_,_)=>{
   if(pending is not Macro m||!ReferenceEquals(chosen(),m)||!doc.Macros.Any(x=>ReferenceEquals(x,m))){draw(list.SelectedIndex);return;}
   mutate(()=>MacroEdits.Remove(doc,m.Name),list.SelectedIndex);
  };
  list.MouseDoubleClick+=(_,_)=>{if(pending==null&&chosen() is Macro m)Attempt(()=>edit(m));};
  list.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&!e.IsRepeat&&pending==null&&chosen() is Macro m){e.Handled=true;Attempt(()=>edit(m));}};
  draw(0);if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
}
