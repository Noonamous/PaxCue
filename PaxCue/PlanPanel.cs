using System.Windows.Input;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Reads an outline the operator already has. Local text only: no account, no network.
 void ImportServicePlan(string? text=null,string? name=null){
  var dock=new DockPanel{Margin=new Thickness(20)};var w=new Window{Title=T("Import service plan"),Owner=this,Width=960,Height=Math.Min(720,SystemParameters.WorkArea.Height),MinWidth=760,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Panel,Foreground=TextMain,FontFamily=FontFamily,FontSize=12,ShowInTaskbar=false,Resources=Resources,Content=dock};WindowFrame.Dress(w);planImport=w;w.Closed+=(_,_)=>planImport=null;
  var top=new DockPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);var open=Mini("Open a file…",()=>{});DockPanel.SetDock(open,Dock.Right);top.Children.Add(open);var title=new TextBox{Text=name??ServicePlanner.UniqueName(doc,"Sunday "+NextSunday().ToString("MMMM d")),Width=280,HorizontalAlignment=HorizontalAlignment.Left};AutomationProperties.SetName(title,"Service name");var named=new StackPanel{Orientation=Orientation.Horizontal};var serviceName=Small("Service name",12);serviceName.Margin=new Thickness(0,0,10,0);named.Children.Add(serviceName);named.Children.Add(title);top.Children.Add(named);
  var bottom=new DockPanel{Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(bottom,Dock.Bottom);dock.Children.Add(bottom);var buttons=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(buttons,Dock.Right);bottom.Children.Add(buttons);var status=new TextBlock{Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};bottom.Children.Add(status);
  AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
  var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});dock.Children.Add(grid);
  var left=new DockPanel{Margin=new Thickness(0,0,20,0)};grid.Children.Add(left);
  var help=StaffHint("Paste one item per line. End section names with a colon.");
  help.ToolTip=T("Tables can include Title, CCLI, Sequence, Notes and Length.");
  DockPanel.SetDock(help,Dock.Top);left.Children.Add(help);
  var input=new TextBox{AcceptsReturn=true,AcceptsTab=true,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top,MaxLength=2_000_000,Text=text??""};AutomationProperties.SetName(input,"Order of service");AutomationProperties.SetHelpText(input,help.Text+" "+help.ToolTip);left.Children.Add(input);
  var review=new StackPanel{Margin=new Thickness(0,0,8,0)};var scroll=new ScrollViewer{Content=review,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Stretch};Grid.SetColumn(scroll,1);grid.Children.Add(scroll);PlanReviewRow[] rows=[];
  var create=Primary(Mini("Create service",()=>{var plan=ServiceImport.Build(doc,title.Text,rows);var prior=playlist;playlist=plan.Playlist.Id;try{Rebase(plan.Workspace);}catch{playlist=prior;throw;}w.Close();state.Text=$"Created {plan.Playlist.Name}."+(plan.Warnings.Length>0?" "+string.Join("; ",plan.Warnings.Take(3)):"");}));buttons.Children.Add(Mini("Cancel",w.Close));buttons.Children.Add(create);
  int choosing=-1;
  void refreshStatus(){
   int pending=rows.Count(r=>!r.Resolved),items=rows.Count(r=>r.Status!=PlanStatus.Section);
   create.IsEnabled=items>0&&pending==0&&!string.IsNullOrWhiteSpace(title.Text);
   status.Foreground=pending>0?Warn:TextMuted;
   status.Text=items==0?"":string.IsNullOrWhiteSpace(title.Text)?T("Name the new service."):
    pending>0?T("{0} of {1} items need a choice.").Replace("{0}",pending.ToString()).Replace("{1}",items.ToString()):
    T("{0} items ready").Replace("{0}",items.ToString());
  }
  title.TextChanged+=(_,_)=>refreshStatus();
  void draw(){
   review.Children.Clear();for(int i=0;i<rows.Length;i++){
    int at=i;var r=rows[i];void set(PlanReviewRow next){rows[at]=next;choosing=-1;draw();}
    if(r.Status==PlanStatus.Section){review.Children.Add(StaffHeading(r.Item.Title));continue;}
    var card=new StackPanel{Margin=new Thickness(0,8,0,8)};
    var problem=r.Problem;var line=new DockPanel();
    string label=r.Decision==PlanDecision.Skip?"Skipped":r.Decision==PlanDecision.Placeholder?"Blank placeholder":problem==null?"":r.Status==PlanStatus.Missing?"Not found":"Choose";
    if(label!=""){
     var mark=StaffText(T(label),12,problem!=null?Warn:TextMuted,true);
     mark.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(mark,Dock.Right);line.Children.Add(mark);
    }
    line.Children.Add(StaffText(r.Item.Title,13,TextMain,true));card.Children.Add(line);
    var facts=string.Join(", ",new[]{r.Song is Presentation s&&r.Decision==PlanDecision.Use?
     (s.Title!=r.Item.Title?s.Title+", ":"")+LibrarySearch.Identity(s).Replace("  ·  ",", "):"",
     !r.DefaultOrder&&r.Item.Sequence is {Length:>0} q?string.Join(", ",q):"",ServicePlanner.Length(r.Item.Seconds),r.Item.Notes}.Where(x=>x!=""));
    if(facts!="")card.Children.Add(StaffText(facts,12,TextMuted));
    if(problem!=null&&r.Decision!=PlanDecision.None)card.Children.Add(new TextBlock{Text=problem,Foreground=Warn,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)});
    if(problem!=null||r.Status!=PlanStatus.Matched||r.Decision!=PlanDecision.Use){
     var choose=new WrapPanel{Margin=new Thickness(0,6,0,0)};
     foreach(var c in r.Candidates.Where(c=>c.Id!=r.Choice||r.Decision!=PlanDecision.Use).Take(6)){
      var labelText=T("Use")+" "+(c.Title==r.Item.Title?"":c.Title+", ")+LibrarySearch.Identity(c).Replace("  ·  ",", ");
      var candidate=Mini(labelText,()=>set(ServiceImport.Choose(r,c)),labelText);
      candidate.HorizontalAlignment=HorizontalAlignment.Stretch;candidate.HorizontalContentAlignment=HorizontalAlignment.Left;
      card.Children.Add(candidate);
     }
     if(problem!=null&&r.Song!=null&&r.Item.Sequence is {Length:>0})choose.Children.Add(Mini("Use its normal order",()=>set(r with{DefaultOrder=true})));
     choose.Children.Add(Mini("Find in library…",()=>{choosing=at;draw();}));
     if(r.Decision!=PlanDecision.Placeholder)choose.Children.Add(Mini("Blank placeholder",()=>set(r with{Decision=PlanDecision.Placeholder})));
     if(r.Decision!=PlanDecision.Skip)choose.Children.Add(Mini("Skip",()=>set(r with{Decision=PlanDecision.Skip})));
     card.Children.Add(choose);
     if(choosing==at)card.Children.Add(PlanSongPicker(r.Item.Title,p=>set(ServiceImport.Choose(r,p)),()=>{choosing=-1;draw();}));
    }
    review.Children.Add(new Border{Child=card,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Divider});
   }
   refreshStatus();
  }
  void read(){
   choosing=-1;
   if(string.IsNullOrWhiteSpace(input.Text)){
    rows=[];draw();review.Children.Add(StaffHint("Matched songs and unresolved items will appear here."));return;
   }
   try{rows=ServiceImport.Review(doc,ServiceImport.Parse(input.Text));draw();}
   catch(InvalidDataException e){rows=[];draw();status.Foreground=Bad;status.Text=e.Message;}
  }
  open.Click+=(_,_)=>Attempt(()=>{var f=new OpenFileDialog{Filter="Service plan|*.txt;*.csv;*.tsv|All files|*.*"};if(f.ShowDialog(w)!=true)return;if(new FileInfo(f.FileName).Length>2_000_000)throw new IOException("That file is too large for a service plan.");input.Text=File.ReadAllText(f.FileName);title.Text=ServicePlanner.UniqueName(doc,Path.GetFileNameWithoutExtension(f.FileName));});
  input.TextChanged+=(_,_)=>read();read();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 Window? planImport;
 // Keep the row and its context visible while looking up a replacement.
 FrameworkElement PlanSongPicker(string query,Action<Presentation> choose,Action cancel){
  var panel=new StackPanel{Margin=new Thickness(0,6,0,0)};
  var box=new TextBox{Text=query,Margin=new Thickness(0,0,0,6)};
  AutomationProperties.SetName(box,T("Search library"));panel.Children.Add(box);
  var list=new ListBox{ItemTemplate=(DataTemplate)this.FindResource("SongRow"),MaxHeight=168};
  AutomationProperties.SetName(list,T("Library songs"));panel.Children.Add(list);
  var empty=StaffHint("No matches");panel.Children.Add(empty);
  var buttons=new WrapPanel{Margin=new Thickness(0,6,0,0)};panel.Children.Add(buttons);
  var use=Mini("Use this song",()=>{if(Song(list.SelectedItem) is Presentation p)choose(p);});
  use.IsEnabled=false;buttons.Children.Add(use);buttons.Children.Add(Mini("Cancel",cancel));
  list.SelectionChanged+=(_,_)=>use.IsEnabled=Song(list.SelectedItem)!=null;
  void fill(){
   var terms=LibrarySearch.Parse(box.Text);
   list.ItemsSource=LibrarySearch.Find(doc,box.Text).Select(p=>new SongRow(p,LibrarySearch.Snippet(p,terms))).ToArray();
   empty.Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
  }
  box.TextChanged+=(_,_)=>fill();
  list.MouseDoubleClick+=(_,e)=>{
   if(ItemsControl.ContainerFromElement(list,(DependencyObject)e.OriginalSource) is ListBoxItem&&Song(list.SelectedItem) is Presentation p)choose(p);
  };
  // Enter belongs to the focused control. In particular, never override the Cancel button.
  panel.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;cancel();}};
  void accept(KeyEventArgs e){if(e.Key==Key.Enter&&Song(list.SelectedItem) is Presentation p){e.Handled=true;choose(p);}}
  list.PreviewKeyDown+=(_,e)=>accept(e);
  box.PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.Down&&list.Items.Count>0){e.Handled=true;list.SelectedIndex=0;list.Focus();}
   else accept(e);
  };
  fill();panel.Loaded+=(_,_)=>{box.Focus();box.SelectAll();panel.BringIntoView();};return panel;
 }




 void ExportServicePlanTemplate(){
  var f=new SaveFileDialog{FileName="Service-plan.tsv",Filter="TSV|*.tsv"};if(f.ShowDialog(this)!=true)return;
  File.WriteAllText(f.FileName,"Title\tCCLI\tSequence\tNotes\nWelcome\t\t\tService opening\nSong title\t\tVerse 1|Chorus|Verse 2|Chorus\t\n",new System.Text.UTF8Encoding(true));state.Text="Service plan template exported.";
 }
}
