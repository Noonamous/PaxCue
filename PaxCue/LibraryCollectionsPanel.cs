using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 Guid? libraryCollection;
 readonly ComboBox collectionChoice=new(){MinHeight=25};
 sealed record CollectionOption(Guid? Id,string Name);
 Presentation[] FilteredLibrary()=>LibraryCollections.Filter(doc,libraryCollection,searchBox.Text);
 void RefreshCollectionChoice(){
  var items=new[]{new CollectionOption(null,T("All presentations"))}.Concat((doc.LibraryCollections??[]).Select(x=>new CollectionOption(x.Id,x.Name))).ToArray();
  collectionChoice.ItemsSource=items;collectionChoice.ItemTemplate=NamedTemplate("Name");var selected=items.FirstOrDefault(x=>x.Id==libraryCollection)??items[0];libraryCollection=selected.Id;collectionChoice.SelectedItem=selected;
 }
 void LibraryCollectionsEditor(){
  var panel=new StackPanel{Margin=new Thickness(18)};var w=Dialog("Presentation libraries",panel,720,590);
  var names=new StackPanel();var items=new StackPanel();panel.Children.Add(StaffPair(names,items,0.82));
  var records=(doc.LibraryCollections??[]).ToList();var list=new ListBox{Height=178,DisplayMemberPath="Name"};
  names.Children.Add(StaffInput("Named libraries",list));
  var title=new TextBox();names.Children.Add(StaffInput("Library name",title));
  var members=new ListBox{Height=178,DisplayMemberPath="Title"};
  items.Children.Add(StaffInput("Presentations in selected library",members));
  var all=new ComboBox{ItemsSource=doc.Library,ItemTemplate=NamedTemplate("Title"),SelectedIndex=0};
  items.Children.Add(StaffInput("Add an existing presentation",all));
  void membersRefresh(){members.ItemsSource=list.SelectedItem is LibraryCollection c?doc.Library.Where(p=>c.Presentations.Contains(p.Id)).ToArray():Array.Empty<Presentation>();}
  void refresh(Guid? chosen=null){list.ItemsSource=null;list.ItemsSource=records.ToArray();list.SelectedItem=records.FirstOrDefault(x=>x.Id==chosen)??records.FirstOrDefault();membersRefresh();}
  list.SelectionChanged+=(_,_)=>{title.Text=(list.SelectedItem as LibraryCollection)?.Name??"";membersRefresh();};
  void edit(Func<LibraryCollection,LibraryCollection> f){if(list.SelectedItem is not LibraryCollection c)return;var n=f(c);records[records.FindIndex(x=>x.Id==c.Id)]=n;refresh(n.Id);}
  var tools=new WrapPanel{Margin=new Thickness(0,8,0,0)};names.Children.Add(tools);
  var create=Mini("New library",()=>{
   var n=new LibraryCollection(Guid.NewGuid(),"New library",[]);records.Add(n);refresh(n.Id);title.SelectAll();title.Focus();
  });
  var rename=Mini("Rename",()=>edit(c=>c with{Name=title.Text.Trim()}));
  var remove=Mini("Remove collection",()=>{if(list.SelectedItem is LibraryCollection c){records.RemoveAll(x=>x.Id==c.Id);refresh();}});
  tools.Children.Add(create);tools.Children.Add(rename);tools.Children.Add(remove);
  var assignments=new WrapPanel{Margin=new Thickness(0,8,0,0)};items.Children.Add(assignments);
  var add=Mini("Add selected",()=>{if(all.SelectedItem is Presentation p)edit(c=>c with{Presentations=c.Presentations.Append(p.Id).Distinct().ToArray()});});
  var drop=Mini("Remove member",()=>{if(members.SelectedItem is Presentation p)edit(c=>c with{Presentations=c.Presentations.Where(id=>id!=p.Id).ToArray()});});
  assignments.Children.Add(add);assignments.Children.Add(drop);
  void enable(){
   var selected=list.SelectedItem as LibraryCollection;
   title.IsEnabled=remove.IsEnabled=all.IsEnabled=selected!=null;
   rename.IsEnabled=selected!=null&&title.Text.Trim()!=""&&selected.Name!=title.Text.Trim();
   add.IsEnabled=selected!=null&&all.SelectedItem is Presentation p&&!selected.Presentations.Contains(p.Id);
   drop.IsEnabled=selected!=null&&members.SelectedItem!=null;
  }
  list.SelectionChanged+=(_,_)=>enable();members.SelectionChanged+=(_,_)=>enable();
  all.SelectionChanged+=(_,_)=>enable();title.TextChanged+=(_,_)=>enable();
  panel.Children.Add(Label("Removing a library or member keeps its presentations and playlist references."));
  panel.Children.Add(StaffFooter(w,Mini("Save libraries",()=>{var next=doc with{LibraryCollections=records.ToArray()};next.Validate();Rebase(next);w.Close();})));
  refresh();enable();w.ShowDialog();
 }
 void AddSelectedToCollection(){
  if(Selected is not Presentation p)return;var choices=doc.LibraryCollections??[];if(choices.Length==0){LibraryCollectionsEditor();return;}
  var panel=new StackPanel{Margin=new Thickness(12)};var w=Dialog("Add presentation to library",panel,440,250);var c=new ComboBox{ItemsSource=choices,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};panel.Children.Add(StaffText(p.Title,15,TextMain,true));panel.Children.Add(StaffInput("Library",c));
  panel.Children.Add(StaffFooter(w,Mini("Add membership",()=>{if(c.SelectedItem is LibraryCollection l){Rebase(LibraryCollections.Assign(doc,l.Id,p.Id,true));w.Close();}})));w.ShowDialog();
 }
 void SelectLibraryCollection(){library.Visibility=Visibility.Visible;setList.Visibility=Visibility.Collapsed;RefreshSearch();}
}
