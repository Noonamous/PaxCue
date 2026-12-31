using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 sealed record StyleChoice(Guid Id,string Name);
 void SlideStylePanel(Occurrence occurrence,bool verification=false){
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");
  var p=doc.Library.Single(x=>x.Id==occurrence.Presentation);var source=p.Cues.Single(c=>c.Id==occurrence.CueId);
  var boxes=SlideStyleTransfer.TextBoxes(source.Visual);if(boxes.Length==0)throw new InvalidOperationException("This source slide has no ordinary text box.");
  string targetName(Cue cue){
   var groups=p.Groups.Where(g=>g.CueIds.Contains(cue.Id)&&!string.Equals(g.Name,cue.Name,StringComparison.CurrentCultureIgnoreCase)).Select(g=>g.Name);
   var names=string.Join(", ",groups);return names.Length==0?cue.Name:$"{cue.Name} ({names})";
  }
  var targets=p.Cues.Where(c=>c.Id!=source.Id).Select(c=>new StyleChoice(c.Id,targetName(c))).ToArray();
  if(targets.Length==0)throw new InvalidOperationException("This presentation has no other slides.");
  var sheet=new DockPanel{Margin=new Thickness(18),Background=Ui.House};
  var w=Dialog("Copy slide appearance",sheet,1050,790);
  var footer=new DockPanel{Margin=new Thickness(0,16,0,0)};
  DockPanel.SetDock(footer,Dock.Bottom);
  sheet.Children.Add(footer);
  var layout=new Grid();
  layout.ColumnDefinitions.Add(new(){Width=new GridLength(368)});
  layout.ColumnDefinitions.Add(new());
  sheet.Children.Add(layout);
  var panel=new StackPanel();
  layout.Children.Add(new Border{
   Child=panel,Padding=new Thickness(16),CornerRadius=new CornerRadius(14),
   Background=Ui.Panel,VerticalAlignment=VerticalAlignment.Top
  });
  var targetsPane=new StackPanel{Margin=new Thickness(22,0,0,0)};
  Grid.SetColumn(targetsPane,1);
  layout.Children.Add(targetsPane);
  var heading=new TextBlock{Text=source.Name,ToolTip=p.Title,FontSize=20,Foreground=TextMain,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
  panel.Children.Add(heading);
  var original=new Surface();
  original.Preview(source);
  AutomationProperties.SetName(original,T("Source text box")+", "+source.Name);
  panel.Children.Add(new DesignPreview(original){Margin=new Thickness(0,10,0,4)});
  AutomationProperties.SetHelpText(heading,"Only appearance changes. Repeated slides are edited once.");
  panel.Children.Add(Label("Source text box"));
  var sourceBox=new ComboBox{ItemsSource=boxes.Select((b,i)=>new StyleChoice(b.Id,(i+1)+". "+string.Join(" ",b.Value.Split('\n')).Trim().Take(65).Aggregate("",(s,c)=>s+c))).ToArray(),DisplayMemberPath="Name",SelectedIndex=0};AutomationProperties.SetName(sourceBox,"Source text box");panel.Children.Add(sourceBox);
  var options=new StackPanel{Margin=new Thickness(0,8,0,4)};panel.Children.Add(options);
  CheckBox flag(string title,bool enabled=false){var c=new CheckBox{Content=T(title),IsChecked=enabled,Foreground=TextMain,Margin=new Thickness(0,5,13,4)};options.Children.Add(c);return c;}
  var typography=flag("Typography & effects",true);var geometry=flag("Position and size");var background=flag("Slide background");var animation=flag("Animation");var clear=flag("Clear individual letter styles");
  var match=new ComboBox{ItemsSource=new[]{"Only slides with one ordinary text box","Match text box position (same box count)"},SelectedIndex=0};AutomationProperties.SetName(match,"Match text boxes");panel.Children.Add(Label("Match text boxes"));panel.Children.Add(match);
  targetsPane.Children.Add(Ui.Words("Target slides",19,Ui.Text,true));
  var selection=new ListBox{ItemsSource=targets,DisplayMemberPath="Name",SelectionMode=SelectionMode.Extended,Height=158,Margin=new Thickness(0,9,0,0)};Ui.Named(selection,"Target slides","Hold Ctrl or Shift to select several slides.");targetsPane.Children.Add(selection);
  var presets=new WrapPanel{Margin=new Thickness(0,6,0,0)};targetsPane.Children.Add(presets);
  void select(IEnumerable<Guid> ids){var set=ids.ToHashSet();selection.SelectedItems.Clear();foreach(var t in targets.Where(x=>set.Contains(x.Id)))selection.SelectedItems.Add(t);}
  presets.Children.Add(Mini("This section",()=>select(p.Groups.Single(g=>g.Id==occurrence.Group).CueIds)));
  presets.Children.Add(Mini("Entire presentation",()=>select(targets.Select(t=>t.Id))));
  presets.Children.Add(Mini("Clear selection",()=>selection.SelectedItems.Clear()));
  var side=new Grid{Margin=new Thickness(0,8,0,4)};side.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});side.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});targetsPane.Children.Add(side);
  var before=new Surface();var after=new Surface();
  void preview(int column,string label,Surface surface){var stack=new StackPanel{Margin=new Thickness(column==0?0:6,0,column==0?6:0,0)};
   stack.Children.Add(Label(label,14));
   stack.Children.Add(new DesignPreview(surface));
   AutomationProperties.SetName(surface,T(label));Grid.SetColumn(stack,column);side.Children.Add(stack);}
  preview(0,"Before",before);preview(1,"After",after);
  var reviewHead=Label("Review each target",14);targetsPane.Children.Add(reviewHead);var review=new ComboBox{DisplayMemberPath="ReviewLabel"};AutomationProperties.SetName(review,"Review each target");targetsPane.Children.Add(review);
  void showComparison(bool show){side.Visibility=reviewHead.Visibility=review.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
  showComparison(false);
  var actions=new WrapPanel();
  DockPanel.SetDock(actions,Dock.Right);
  footer.Children.Add(actions);
  var status=Small("",13);
  status.Margin=new Thickness(0,5,10,5);
  status.TextWrapping=TextWrapping.Wrap;
  LiveRegions.Region(status);
  footer.Children.Add(status);
  StyleTransferPlan? plan=null;Button? apply=null;
  void invalidate(){plan=null;review.ItemsSource=null;if(apply!=null)apply.IsEnabled=false;showComparison(false);status.Text="";}
  void inspect(){if(review.SelectedItem is StyleTransferSlide row){before.Preview(row.Before);after.Preview(row.After);status.Text=$"{plan?.Changed??0} of {plan?.Slides.Length??0} selected slides will change.";review.ToolTip=row.ReviewLabel;}}
  review.SelectionChanged+=(_,_)=>inspect();
  void build(){
   try{
    var opt=new StyleTransferOptions(typography.IsChecked==true,geometry.IsChecked==true,background.IsChecked==true,animation.IsChecked==true,clear.IsChecked==true,match.SelectedIndex==1?TextBoxMatch.SameOrdinal:TextBoxMatch.Single);
    plan=SlideStyleTransfer.Plan(p,source.Id,((StyleChoice)sourceBox.SelectedItem).Id,selection.SelectedItems.OfType<StyleChoice>().Select(t=>t.Id),opt);
    // Show every target, including skips, via the cue label and specific status.
    showComparison(true);review.ItemsSource=plan.Slides;review.SelectedIndex=0;apply!.IsEnabled=plan.Changed>0;inspect();apply.BringIntoView();
   }catch(Exception e){invalidate();status.Text=e.Message;}
  }
  var reviewButton=Mini("Review changes",build);reviewButton.IsEnabled=false;actions.Children.Add(reviewButton);
  apply=Mini("Apply reviewed changes",()=>{
   if(plan==null||plan.Changed==0)return;
   var latest=doc.Library.SingleOrDefault(x=>x.Id==p.Id);if(!ReferenceEquals(latest,p)){invalidate();status.Text="Reopen this dialog to review the updated presentation.";return;}
   Replace(plan.Revised);w.Close();
  });apply.IsEnabled=false;actions.Children.Add(Primary(apply));actions.Children.Add(Mini("Cancel",w.Close));
  foreach(var option in new[]{typography,geometry,background,animation,clear}){option.Checked+=(_,_)=>invalidate();option.Unchecked+=(_,_)=>invalidate();}
  selection.SelectionChanged+=(_,_)=>{reviewButton.IsEnabled=selection.SelectedItems.Count>0;invalidate();};sourceBox.SelectionChanged+=(_,_)=>invalidate();match.SelectionChanged+=(_,_)=>invalidate();
  w.Height=Math.Min(652,SystemParameters.WorkArea.Height);
  w.Width=Math.Min(1050,SystemParameters.WorkArea.Width);
  w.MinWidth=820;
  w.SizeToContent=SizeToContent.Manual;
  if(verification){
   var live=engine.State;w.Opacity=0;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();
   select(targets.Select(t=>t.Id));geometry.IsChecked=true;background.IsChecked=true;
   reviewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(plan==null||plan.Changed==0||!apply.IsEnabled||engine.State!=live||!ReferenceEquals(doc.Library.Single(x=>x.Id==p.Id),p))throw new InvalidOperationException("Style preview changed live or did not produce a reviewed plan.");
   clear.IsChecked=true;if(apply.IsEnabled||plan!=null)throw new InvalidOperationException("Changed settings did not invalidate style review.");clear.IsChecked=false;reviewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   w.UpdateLayout();if(w.Content is FrameworkElement root)SaveVisual("slide-style-transfer.png",root);
   var expected=plan!.Revised;apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(w.Shown()||engine.State!=live||doc.Library.Single(x=>x.Id==p.Id)!=expected)throw new InvalidOperationException("Style modal failed to commit isolated draft.");
   UndoDraft();if(engine.State!=live||doc.Library.Single(x=>x.Id==p.Id)!=p)throw new InvalidOperationException("Style transfer did not undo as one edit.");
  }else w.ShowDialog();
  original.StopRenderingTimers();before.StopRenderingTimers();after.StopRenderingTimers();
 }
 void VerifySlideStyleTransfer(){
  var original=doc;var originalPlaylist=playlist;var occurrence=engine.Sequence[0];var p=doc.Library.Single(x=>x.Id==occurrence.Presentation);
  var cue=p.Cues.Single(c=>c.Id==occurrence.CueId);var source=SlideStyleTransfer.TextBoxes(cue.Visual).First();var modified=cue with{Visual=cue.Visual with{Background="#253C54",Elements=cue.Visual.Elements.Select(e=>e.Id==source.Id?e with{Color="#FFC27E",Size=92,X=144,W=1400}:e).ToArray()}};
  try{Replace(p with{Cues=p.Cues.Select(c=>c.Id==cue.Id?modified:c).ToArray()});engine.Take(0);SlideStylePanel(engine.Sequence[0],true);}
  finally{LoadWorkspace(original,originalPlaylist);engine.Take(0);}
 }
}