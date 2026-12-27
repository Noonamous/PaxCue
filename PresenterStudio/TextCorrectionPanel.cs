using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void TextCorrectionPanel(bool verification=false){
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");
  var original=doc;var chosen=Selected??doc.Library.FirstOrDefault();if(chosen==null)throw new InvalidOperationException("No presentations in this workspace.");
  var set=doc.Playlists.Single(p=>p.Id==playlist);var playlistIds=Rundown.ResolveEntries(doc,set).Select(e=>e.PresentationId).Distinct().ToArray();
  var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Find and replace slide text",panel,850,720);
  panel.Children.Add(StaffHint("Each presentation changes once. Locked boxes, dynamic text and chord anchors stay protected."));
  panel.Children.Add(Label("Scope"));var scope=new ComboBox{ItemsSource=new[]{"Selected presentation — "+chosen.Title,"Current playlist — "+set.Name,"Entire library"},SelectedIndex=0};System.Windows.Automation.AutomationProperties.SetName(scope,T("Scope"));panel.Children.Add(scope);
  var fields=new Grid{Margin=new Thickness(0,8,0,5)};fields.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});fields.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});panel.Children.Add(fields);
  TextBox field(string label,int column,int limit){
   var box=new TextBox{MaxLength=limit,MinHeight=29};
   var stack=StaffInput(label,box);stack.Margin=column==0?new Thickness(0,0,6,0):new Thickness(6,0,0,0);
   Grid.SetColumn(stack,column);fields.Children.Add(stack);return box;
  }
  var find=field("Find",0,256);var replacement=field("Replace with (blank removes text)",1,1000);
  var options=new WrapPanel();panel.Children.Add(options);CheckBox flag(string text){var c=new CheckBox{Content=T(text),Foreground=TextMain,Margin=new Thickness(3,4,15,5)};options.Children.Add(c);return c;}var matchCase=flag("Match case");var whole=flag("Whole words only");
  panel.Children.Add(Label("Review matching slides"));
  var list=new ListBox{MaxHeight=112,MinHeight=44};
  System.Windows.Automation.AutomationProperties.SetName(list,T("Review matching slides"));panel.Children.Add(list);
  var compare=new Grid{Margin=new Thickness(0,8,0,5)};compare.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});compare.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});panel.Children.Add(compare);
  Surface preview(string label,int column){var stack=new StackPanel{Margin=column==0?new Thickness(0,0,6,0):new Thickness(6,0,0,0)};stack.Children.Add(Label(label));var s=new Surface{Height=170};stack.Children.Add(s);Grid.SetColumn(stack,column);compare.Children.Add(stack);return s;}
  var before=preview("Before",0);var after=preview("After",1);
  var status=Note("");status.Margin=new Thickness(0,8,0,4);panel.Children.Add(status);
  System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
  var buttons=new WrapPanel{Margin=new Thickness(0,8,0,0),HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(buttons);TextCorrectionPlan? plan=null;Button? apply=null;
  void invalidate(){
   bool hadReview=plan!=null;plan=null;list.ItemsSource=null;if(apply!=null)apply.IsEnabled=false;
   status.Text=hadReview?T("Options changed. Review again before applying."):"";
   if(hadReview){before.Preview(new Scene("Before",[],"#222222"));after.Preview(new Scene("After",[],"#222222"));}
  }
  string changes(int count)=>count==1?T("1 replacement"):T("{0} replacements").Replace("{0}",count.ToString());
  void inspect(){
   if(plan==null||list.SelectedIndex<0||list.SelectedIndex>=plan.Rows.Length)return;
   var row=plan.Rows[list.SelectedIndex];before.Preview(row.Before);after.Preview(row.After);
   status.Text=changes(plan.Replaced)+(plan.Skipped>0?", "+T("{0} protected").Replace("{0}",plan.Skipped.ToString()):"")+". "+T("Live output is unchanged.");
  }
  list.SelectionChanged+=(_,_)=>inspect();
  var review=Mini("Review matches",()=>{
   try{
    var ids=scope.SelectedIndex switch{1=>playlistIds,2=>original.Library.Select(p=>p.Id).ToArray(),_=>new[]{chosen.Id}};
    plan=TextCorrection.Plan(original,ids,new(find.Text,replacement.Text,matchCase.IsChecked==true,whole.IsChecked==true));
    list.ItemsSource=plan.Rows.Select(row=>row.Label+", "+changes(row.Replaced)+(row.Skipped>0?", "+row.Status.Split(';').Last().Trim():"")).ToArray();
    list.SelectedIndex=0;apply!.IsEnabled=plan.Replaced>0;
    if(plan.Rows.Length==0)status.Text=T("No changes or protected matches found.");
   }catch(Exception e){invalidate();status.Text=e.Message;}
  });buttons.Children.Add(Mini("Cancel",w.Close));buttons.Children.Add(review);
  apply=Mini("Apply reviewed replacements",()=>{if(plan==null||plan.Replaced==0)return;if(!ReferenceEquals(doc,original)){invalidate();status.Text="Workspace changed. Reopen and review.";return;}Rebase(plan.Revised);w.Close();});apply.IsEnabled=false;buttons.Children.Add(Primary(apply));
  find.TextChanged+=(_,_)=>invalidate();replacement.TextChanged+=(_,_)=>invalidate();scope.SelectionChanged+=(_,_)=>invalidate();foreach(var c in new[]{matchCase,whole}){c.Checked+=(_,_)=>invalidate();c.Unchecked+=(_,_)=>invalidate();}
  review.IsEnabled=false;find.TextChanged+=(_,_)=>review.IsEnabled=find.Text!="";w.Loaded+=(_,_)=>find.Focus();
  if(verification){
   var live=engine.State;w.Opacity=0;w.ShowInTaskbar=false;w.Show();scope.SelectedIndex=2;find.Text="WELCOME";replacement.Text="Welcome friends";
   review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(plan==null||plan.Replaced<1||!apply.IsEnabled||engine.State!=live||!ReferenceEquals(doc,original))throw new InvalidOperationException("Text correction review does not isolate draft.");
   matchCase.IsChecked=true;if(plan!=null||apply.IsEnabled)throw new InvalidOperationException("Text correction review not invalidated.");
   review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();if(w.Content is FrameworkElement root)SaveVisual("find-replace.png",root);
   var expected=plan!.Revised;apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(w.Shown()||engine.State!=live||!doc.Library.SequenceEqual(expected.Library))throw new InvalidOperationException("Find/replace failed to commit draft safely.");
   UndoDraft();if(engine.State!=live||!doc.Library.SequenceEqual(original.Library))throw new InvalidOperationException("Find/replace failed one-step undo.");
  }else w.ShowDialog();
  before.StopRenderingTimers();after.StopRenderingTimers();
 }
 void VerifyTextCorrection(){
  var prior=doc;var old=playlist;try{var demo=Workspace.Demo();LoadWorkspace(demo,demo.Playlists[0].Id);engine.Take(0);TextCorrectionPanel(true);}finally{LoadWorkspace(prior,old);engine.Take(0);}
 }
}
