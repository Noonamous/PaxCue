using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
// Library mode: find, label, organize and de-duplicate songs. Each action is one undoable draft
// change; nothing deletes a song that a playlist still uses.
public partial class MainWindow{
 LibraryMode? libraryManager;
 void OpenLibraryManager(bool duplicates=false){if(libraryManager==null){var l=new LibraryMode(this);libraryManager=l;}if(duplicates)libraryManager.Show(4);}
 internal sealed partial class LibraryMode{
  readonly MainWindow m;readonly TextBlock status,count=new(){Foreground=TextMuted,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12};readonly TextBox search=new();readonly ListBox list=new(){SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0),Background=Base},views;readonly StackPanel side=new(){Margin=new Thickness(14,0,14,14)};
  readonly ComboBox tag=new(){MinWidth=132,MaxWidth=190,Margin=new Thickness(8,0,0,0)};readonly ListBox groups=new(){BorderThickness=new Thickness(0),Background=Base,Visibility=Visibility.Collapsed};bool filling;string notice="";
  readonly StackPanel empty=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  readonly TextBlock emptyLabel=StaffText("",15,TextMain,true);
  readonly ScrollViewer details=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
  readonly Button reset;
  Workspace? indexed,inspected;Guid[] inspectedIds=[];int inspectedView=-1;
  Dictionary<Guid,int> uses=[];DuplicateGroup[]? duplicates;
  internal ListBox List=>list;internal ListBox Groups=>groups;internal DockPanel Side=>detailsHost;internal TextBox Search=>search;
  internal LibraryMode(MainWindow owner){
   m=owner;var (mode,body,tools,st)=m.OpenMode("Library");status=st;tools.Children.Add(m.IconButton("\uE7A7","Undo (Ctrl+Z)",()=>{m.UndoDraft();Refresh();}));tools.Children.Add(m.IconButton("\uE7A6","Redo (Ctrl+Y)",()=>{m.RedoDraft();Refresh();}));var close=m.Mini("Done",m.CloseMode,"Close library (Esc)");close.Margin=new Thickness(8,0,0,0);tools.Children.Add(close);
   close.MinHeight=32;close.Padding=new Thickness(16,0,16,1);
   var grid=new Grid{Margin=new Thickness(16,4,16,10)};body.Children.Add(grid);
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(14)});
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(365)});
   grid.SizeChanged+=(_,e)=>{
    if(!e.WidthChanged)return;
    grid.ColumnDefinitions[2].Width=new GridLength(Math.Clamp(Math.Floor(e.NewSize.Width*.27),310,408));
   };
   var left=new DockPanel();grid.Children.Add(left);
   var top=new DockPanel{Margin=new Thickness(12,12,12,0)};
   var toolbar=new StackPanel();toolbar.Children.Add(top);
   var bar=new Rounded(toolbar,Ui.House,10){BorderThickness=new Thickness(0)};DockPanel.SetDock(bar,Dock.Top);left.Children.Add(bar);
   DockPanel.SetDock(tag,Dock.Right);AutomationProperties.SetName(tag,T("Filter by tag"));tag.MinHeight=36;top.Children.Add(tag);
   top.Children.Add(m.ShelfSearch(search,"Search by title, words, author or CCLI"));
   search.PreviewKeyDown+=(_,e)=>{
    if(e.Key is not (Key.Down or Key.Enter))return;
    var results=views?.SelectedIndex==4?groups:list;if(results.Items.Count==0)return;
    if(results.SelectedIndex<0)results.SelectedIndex=0;
    results.ScrollIntoView(results.SelectedItem);results.UpdateLayout();
    if(results.ItemContainerGenerator.ContainerFromItem(results.SelectedItem) is ListBoxItem row)row.Focus();
    e.Handled=true;
   };
   search.ToolTip="title: lyrics: author: ccli: key: section: tag: notes: \"exact phrase\" -exclude";
   var filters=new DockPanel{Margin=new Thickness(12,8,12,12)};
   toolbar.Children.Add(filters);
   views=m.Segments("Library view",["All","Untagged","No CCLI","Unused","Duplicates"],0,_=>{if(!filling)Refresh();});
   DockPanel.SetDock(views,Dock.Left);filters.Children.Add(views);count.HorizontalAlignment=HorizontalAlignment.Right;
   count.ToolTip=T("Ctrl or Shift selects several.");filters.Children.Add(count);
   SetupColumns(left);StretchList(list);StretchList(groups);
   list.ItemContainerStyle=groups.ItemContainerStyle=(Style)m.FindResource("RowItem");
   var host=new Grid();left.Children.Add(host);host.Children.Add(list);host.Children.Add(groups);AutomationProperties.SetName(list,"Songs");AutomationProperties.SetName(groups,"Possible duplicates");list.ItemTemplate=(DataTemplate)m.FindResource("LibraryRow");groups.ItemTemplate=(DataTemplate)m.FindResource("DuplicateRow");
   reset=m.Mini("Clear filters",()=>{
    filling=true;search.Clear();tag.SelectedIndex=0;views.SelectedIndex=0;filling=false;Refresh();search.Focus();
   });
   reset.HorizontalAlignment=HorizontalAlignment.Center;reset.Margin=new Thickness(0,12,0,0);
   empty.Children.Add(emptyLabel);empty.Children.Add(reset);host.Children.Add(empty);
   LiveRegions.Region(count);
   AutomationProperties.SetHelpText(list,T("Ctrl or Shift selects several."));
   details.Content=side;detailsHost.Children.Add(details);
   var edge=new Rounded(detailsHost,Ui.House,10){BorderThickness=new Thickness(0)};Grid.SetColumn(edge,2);grid.Children.Add(edge);
   search.TextChanged+=(_,_)=>{if(!filling)Refresh();};tag.SelectionChanged+=(_,_)=>{if(!filling)Refresh();};list.SelectionChanged+=(_,_)=>{if(!filling)Inspect();};groups.SelectionChanged+=(_,_)=>{if(!filling)Inspect();};
   mode.PreviewKeyDown+=(_,e)=>{bool typing=Keyboard.FocusedElement is TextBox;if(e.Key==Key.Escape&&search.IsKeyboardFocused&&search.Text!=""){search.Clear();e.Handled=true;}else if(e.Key==Key.Escape&&!typing){m.CloseMode();e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.Control){if(e.Key==Key.F){search.Focus();search.SelectAll();e.Handled=true;}else if(e.Key==Key.S){m.Attempt(m.Save);e.Handled=true;}else if(!typing&&e.Key is Key.Z or Key.Y){if(e.Key==Key.Z)m.UndoDraft();else m.RedoDraft();Refresh();e.Handled=true;}}};
   Refresh();search.Focus();
  }
  internal void Show(int view)=>views.SelectedIndex=view;
  sealed record Row(Presentation Song,string Title,string Detail,string Tags,string Uses){public Scene? Picture=>LibraryCover(Song);public override string ToString()=>Title+", "+Detail;}
  internal sealed record GroupRow(DuplicateGroup Group,string Label,string Detail,Brush Color){public override string ToString()=>Label+", "+Detail;}
  internal Guid[] Ids()=>list.SelectedItems.OfType<Row>().Select(r=>r.Song.Id).ToArray();
  internal void Select(params Guid[] ids){
   filling=true;list.SelectedItems.Clear();
   foreach(var r in list.Items.OfType<Row>().Where(r=>ids.Contains(r.Song.Id)))list.SelectedItems.Add(r);
   filling=false;Inspect();
   // The inspector now has fixed commands above a scrollable form. Realize the
   // scroll viewer before callers address fields in a just-opened library.
   if(!details.IsArrangeValid)details.UpdateLayout();
  }
  internal void Refresh(){
   if(filling)return;filling=true;var d=m.doc;var chosen=Ids().ToHashSet();var prior=(groups.SelectedItem as GroupRow)?.Group.Ids;
   // Text filtering changes frequently during a lookup. The library and playlist memberships do not.
   if(!ReferenceEquals(indexed,d)){
    var picked=tag.SelectedItem as string;
    var tags=new[]{T("Any tag")}.Concat(d.Library.SelectMany(p=>p.Tags??[]).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)).ToArray();
    tag.ItemsSource=tags;tag.SelectedItem=tags.Contains(picked)?picked:tags[0];
    uses=d.Playlists.SelectMany(p=>p.Entries.Select(e=>(e.PresentationId,p.Id))).Distinct().GroupBy(x=>x.PresentationId).ToDictionary(g=>g.Key,g=>g.Count());
    indexed=d;duplicates=null;
   }
   bool dup=views.SelectedIndex==4;captions.Visibility=dup?Visibility.Collapsed:Visibility.Visible;list.Visibility=dup?Visibility.Collapsed:Visibility.Visible;groups.Visibility=dup?Visibility.Visible:Visibility.Collapsed;
   tag.Visibility=dup||tag.Items.Count<2?Visibility.Collapsed:Visibility.Visible;
   if(dup){
    var found=duplicates??=LibraryMaintenance.Duplicates(d);var terms=LibrarySearch.Parse(search.Text);var by=d.Library.ToDictionary(p=>p.Id);var rows=found.Where(g=>g.Ids.Any(id=>LibrarySearch.Matches(by[id],terms))).Select(g=>new GroupRow(g,g.Label.Replace("  ·  ",", "),g.Kind switch{DuplicateKind.SameSong=>$"{g.Ids.Length} copies of the same song",DuplicateKind.SameTitle=>$"{g.Ids.Length} songs share this title. Compare them before merging",_=>"Different CCLI numbers, so these are different songs"},g.Kind==DuplicateKind.SameSong?Warn:g.Kind==DuplicateKind.SameTitle?FocusBlue:TextMuted)).ToArray();groups.ItemsSource=rows;groups.SelectedItem=rows.FirstOrDefault(r=>prior!=null&&r.Group.Ids.Intersect(prior).Any())??rows.FirstOrDefault();count.Text=rows.Length==0?"":T("{0} to review").Replace("{0}",rows.Length.ToString());
   }else{
    var filter=tag.SelectedIndex>0?tag.SelectedItem as string:null;
    var rows=LibrarySearch.Find(d,search.Text).Where(p=>(filter==null||(p.Tags??[]).Contains(filter,StringComparer.OrdinalIgnoreCase))&&views.SelectedIndex switch{1=>(p.Tags??[]).Length==0,2=>string.IsNullOrWhiteSpace(p.Metadata?.Ccli),3=>!uses.ContainsKey(p.Id),_=>true}).Select(p=>new Row(p,p.Title,LibrarySearch.Identity(p).Replace("  ·  ",", "),string.Join(", ",p.Tags??[]),uses.TryGetValue(p.Id,out var n)?$"In {n} playlist{(n==1?"":"s")}":"Not used")).ToArray();
    list.ItemsSource=Sorted(rows).ToArray();foreach(var r in rows.Where(r=>chosen.Contains(r.Song.Id)))list.SelectedItems.Add(r);if(list.SelectedItems.Count==0&&rows.Length>0)list.SelectedIndex=0;count.Text=rows.Length==0?"":rows.Length==d.Library.Length?T("{0} songs").Replace("{0}",rows.Length.ToString("N0")):T("{0} of {1} songs").Replace("{0}",rows.Length.ToString("N0")).Replace("{1}",d.Library.Length.ToString("N0"));
   }
   empty.Visibility=(dup?groups:list).Items.Count==0?Visibility.Visible:Visibility.Collapsed;
   emptyLabel.Text=T(d.Library.Length==0?"No presentations in this library":dup&&search.Text==""?"No possible duplicates found.":"No matches");
   bool filtered=search.Text!=""||tag.SelectedIndex>0||views.SelectedIndex>0;
   reset.Visibility=filtered?Visibility.Visible:Visibility.Collapsed;
   filling=false;Inspect();status.Foreground=Ui.Soft;status.Text=notice;
  }
  void Apply(Workspace next,string message){m.Rebase(next);notice=message+" Ctrl+Z undoes it.";Refresh();notice="";}
  void Inspect(){
   var currentIds=Ids();
   if(views.SelectedIndex!=4&&ReferenceEquals(inspected,m.doc)&&inspectedView==views.SelectedIndex&&inspectedIds.SequenceEqual(currentIds))return;
   inspected=m.doc;inspectedView=views.SelectedIndex;inspectedIds=currentIds;
   while(detailsHost.Children.Count>1)detailsHost.Children.RemoveAt(0);
   details.ScrollToTop();side.Children.Clear();if(views.SelectedIndex==4){Compare();return;}
   var ids=currentIds;if(ids.Length==0){if(list.Items.Count!=0)side.Children.Add(Note("Choose one or more songs to edit them."));return;}
   var chosen=m.doc.Library.Where(p=>ids.Contains(p.Id)).ToArray();var one=chosen.Length==1?chosen[0]:null;
   var head=new DockPanel{Margin=new Thickness(14,10,14,8)};
   DockPanel.SetDock(head,Dock.Top);detailsHost.Children.Insert(0,head);
   if(one!=null){ShowSong(one);var used=LibraryMaintenance.UsedIn(m.doc,one.Id);if(used.Length>0)side.Children.Add(Note("Used in "+string.Join(", ",used.Take(4))+(used.Length>4?$" and {used.Length-4} more":"")+"."));}
   else side.Children.Add(Note("Fields left blank stay as they are for each song."));
   var fields=new Dictionary<string,TextBox>();
   void field(string name,string value,string? tip=null,Panel? host=null){
    host??=side;host.Children.Add(FieldCaption(name));var b=new TextBox{Text=value,FontSize=14,MinHeight=32,ToolTip=tip==null?null:T(tip)};
    AutomationProperties.SetName(b,name);fields[name]=b;host.Children.Add(b);
   }
   void pair(string first,string a,string second,string b,double ratio=1){
    var left=new StackPanel();var right=new StackPanel();side.Children.Add(StaffPair(left,right,ratio));
    field(first,a,host:left);field(second,b,host:right);
   }
   if(one!=null){field("Title",one.Title);pair("CCLI song number",one.Metadata?.Ccli??"","Key",one.Metadata?.Key??"",2);}
   else field("Key","");
   pair("Author",one?.Metadata?.Author??"","Artist",one?.Metadata?.Artist??"");field("Copyright",one?.Metadata?.Copyright??"");
   field(one!=null?"Tags":"Add tags",one!=null?string.Join(", ",one.Tags??[]):"","Separate tags with commas");if(one==null)field("Remove tags","","Separate tags with commas");
   string[] split(string s)=>s.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
   void editMetadata(){
    if(!ReferenceEquals(inspected,m.doc))throw new InvalidOperationException(T("The library changed. Select the presentation again."));
    string? v(string n)=>one!=null||fields[n].Text.Trim().Length>0?fields[n].Text.Trim():null;var add=split(fields[one!=null?"Tags":"Add tags"].Text);var remove=one!=null?(one.Tags??[]).Where(t=>!add.Contains(t,StringComparer.OrdinalIgnoreCase)).ToArray():split(fields["Remove tags"].Text);
    var source=m.doc;if(one!=null){var title=fields["Title"].Text.Trim();if(title.Length==0)throw new System.IO.InvalidDataException("A song needs a title.");source=source with{Library=source.Library.Select(p=>p.Id==one.Id?p with{Title=title,Metadata=(p.Metadata??new()) with{Ccli=fields["CCLI song number"].Text.Trim()}}:p).ToArray()};}
    Apply(LibraryMaintenance.Edit(source,ids,new(Artist:v("Artist"),Author:v("Author"),Copyright:v("Copyright"),Key:v("Key"),AddTags:add,RemoveTags:remove)),one!=null?$"Saved {fields["Title"].Text.Trim()}.":$"Updated {ids.Length} songs.");
   }
   var save=Primary(m.Mini(one!=null?"Save changes":$"Apply to {chosen.Length} songs",()=>{
    try{editMetadata();}
    catch(Exception error) when(error is InvalidOperationException or System.IO.InvalidDataException or ArgumentException){
     status.Text=error.Message;status.Foreground=Ui.Bad;
     if(one!=null&&string.IsNullOrWhiteSpace(fields["Title"].Text)){fields["Title"].BringIntoView();fields["Title"].Focus();}
    }
   }));save.Margin=new Thickness(8,0,0,0);save.MinHeight=32;save.Padding=new Thickness(12,2,12,3);DockPanel.SetDock(save,Dock.Right);head.Children.Add(save);
   var header=Ui.Words("",17,Ui.Text,true);header.Text=one?.Title??T("{0} songs selected").Replace("{0}",chosen.Length.ToString());
   header.ToolTip=header.Text;head.Children.Add(header);
   save.IsEnabled=false;
   var originals=fields.ToDictionary(entry=>entry.Key,entry=>entry.Value.Text);
   foreach(var fieldBox in fields.Values)fieldBox.TextChanged+=(_,_)=>save.IsEnabled=fields.Any(entry=>entry.Value.Text!=originals[entry.Key]);

   var collections=m.doc.LibraryCollections??[];side.Children.Add(Heading("Collection"));var row=new WrapPanel();if(collections.Length>0){var pick=new ComboBox{ItemsSource=collections,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0,Width=150,Margin=new Thickness(0,0,4,4)};AutomationProperties.SetName(pick,"Collection");row.Children.Add(pick);
    row.Children.Add(m.Mini("Add",()=>{if(pick.SelectedItem is LibraryCollection c)Apply(LibraryMaintenance.Edit(m.doc,ids,new(AddCollection:c.Id)),$"Added to {c.Name}.");},"Add to collection"));row.Children.Add(m.Mini("Remove",()=>{if(pick.SelectedItem is LibraryCollection c)Apply(LibraryMaintenance.Edit(m.doc,ids,new(RemoveCollection:c.Id)),$"Removed from {c.Name}.");},"Remove from collection"));}
   row.Children.Add(m.Mini("Edit collections…",()=>{m.LibraryCollectionsEditor();Refresh();}));side.Children.Add(row);
   var service=m.doc.Playlists.Single(p=>p.Id==m.playlist);
   var insert=m.Mini("Add to current service",()=>{
    var pl=m.doc.Playlists.Single(p=>p.Id==m.playlist);
    Apply(ServicePlanner.WithPlaylist(m.doc,ServicePlanner.Insert(pl,chosen,int.MaxValue)),$"Added to {pl.Name}.");
   });
   insert.Margin=new Thickness(8,0,0,0);insert.MinHeight=32;insert.Background=Ui.Blue;insert.Foreground=Ui.Text;
   insert.IsEnabled=string.IsNullOrWhiteSpace(service.SmartQuery);
   insert.ToolTip=insert.IsEnabled?service.Name:T("Freeze this smart playlist in Plan before adding songs.");
   ToolTipService.SetShowOnDisabled(insert,true);
   var footer=new DockPanel{Margin=new Thickness(14,8,14,12)};
   DockPanel.SetDock(insert,Dock.Right);footer.Children.Add(insert);
   var destination=Ui.Words("",13,Ui.Soft);destination.Text=service.Name;destination.ToolTip=service.Name;
   footer.Children.Add(destination);DockPanel.SetDock(footer,Dock.Bottom);detailsHost.Children.Insert(1,footer);
   var act=new WrapPanel{Margin=new Thickness(0,12,0,0)};side.Children.Add(act);
   if(chosen.All(p=>LibraryMaintenance.UsedIn(m.doc,p.Id).Length==0)&&chosen.Length<m.doc.Library.Length)act.Children.Add(m.Mini(one!=null?"Delete song":$"Delete {chosen.Length} unused songs",()=>Apply(LibraryMaintenance.RemoveUnused(m.doc,ids),chosen.Length==1?$"Deleted {chosen[0].Title}.":$"Deleted {chosen.Length} songs."),"Only songs that no playlist uses can be deleted"));
  }
  void Compare(){
   if(groups.SelectedItem is not GroupRow r){side.Children.Add(Note("Songs that share a CCLI number or a title appear here."));return;}
   var by=m.doc.Library.ToDictionary(s=>s.Id);var songs=r.Group.Ids.Select(id=>by[id]).ToArray();
   var heading=Ui.Words("Compare songs",18,Ui.Text,true);heading.Margin=new Thickness(0,12,0,8);side.Children.Add(heading);
   var caution=StaffHint(r.Group.CanMerge?"Keep one copy. Playlists will use it with their existing group order.":"Different CCLI numbers prevent merging.");
   if(!r.Group.CanMerge)caution.Foreground=Warn;side.Children.Add(caution);
   foreach(var s in songs){
    var card=new StackPanel{Margin=new Thickness(0,10,0,8)};
    card.Children.Add(SongNameplate(s));
    var used=LibraryMaintenance.UsedIn(m.doc,s.Id);
    if(s.Groups.Length>0){
     var sequence=new WrapPanel{Margin=new Thickness(0,2,0,4)};
     foreach(var group in s.Groups.Take(8)){
      var part=GroupNameplate(group,12);part.MaxWidth=145;part.Margin=new Thickness(0,0,5,4);sequence.Children.Add(part);
     }
     if(s.Groups.Length>8)sequence.Children.Add(Small("+"+(s.Groups.Length-8),12));
     card.Children.Add(sequence);
    }
    card.Children.Add(StaffText(used.Length==0?T("Not used"):"Used in "+string.Join(", ",used),12,used.Length==0?TextMuted:TextMain));
    var first=s.Cues.SelectMany(c=>c.Visual.Elements).FirstOrDefault(e=>PublicCueWords(e)&&!string.IsNullOrWhiteSpace(e.Value));if(first!=null)card.Children.Add(new TextBlock{Text=first.Value,TextWrapping=TextWrapping.Wrap,MaxHeight=54,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,6,0,6),Foreground=TextMain});
    if(r.Group.CanMerge)card.Children.Add(m.Mini("Keep this one",()=>{var result=LibraryMaintenance.Merge(m.doc,s.Id,r.Group.Ids);Apply(result.Workspace,$"Merged {songs.Length-1} cop{(songs.Length==2?"y":"ies")} into {s.Title}; {result.Entries} service item{(result.Entries==1?"":"s")} updated."+(result.AutomationToRepair>0?$" {result.AutomationToRepair} timeline or shortcut target needs choosing again.":""));},$"Keep {s.Title}, {LibrarySearch.Identity(s)}"));
    side.Children.Add(new Border{Child=card,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0)});
   }
  }
 }
}
