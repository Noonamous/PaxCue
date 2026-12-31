using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
// Fixing a typo that people are already reading. Editing alone never changes an output,
// so the desk says when the screen is behind the draft and offers one deliberate step.
public partial class MainWindow{
 readonly Border reviseBar=new(){Visibility=Visibility.Collapsed,Background=Tone("#23303F"),Padding=new Thickness(10,4,8,4)};
 readonly TextBlock reviseWords=Small("",12,TextMain);
 FrameworkElement LiveRevisionBar(){
  var row=new DockPanel();var update=Mini("Update live slide",UpdateLiveSlide,"Show the corrected words now. Cue actions, timers, media and the transition do not run again.");
  update.Margin=new Thickness(10,0,0,0);update.MinHeight=26;AutomationProperties.SetName(update,T("Update live slide"));
  DockPanel.SetDock(update,Dock.Right);row.Children.Add(update);reviseWords.VerticalAlignment=VerticalAlignment.Center;reviseWords.TextTrimming=TextTrimming.CharacterEllipsis;
  LiveRegions.Region(reviseWords);row.Children.Add(reviseWords);reviseBar.Child=row;return reviseBar;
 }
 void SyncLiveRevision(){
  var edited=engine.State.AudienceBlack&&engine.State.Layers.Count==0?null:engine.LiveEdit;
  reviseBar.Visibility=edited==null?Visibility.Collapsed:Visibility.Visible;
  reviseWords.Text=edited==null?"":T("The slide on screen still shows the earlier version.")+"    "+edited.Title+(edited.Title==edited.Section?"":"    "+edited.Section);
 }
 void UpdateLiveSlide(){
  state.Text=T(engine.Revise()?"Live slide updated. Its actions and timers did not run again.":"The live slide already matches your edits.");
  SyncOrderStrip();
 }
 /// <summary>The live slide as it is in the draft now, or null when nothing from this service is live.</summary>
 Occurrence? LiveOccurrence(){
  var place=engine.Located(engine.State.Current);
  return place==null||engine.State.AudienceBlack&&engine.State.Layers.Count==0?null:engine.Sequence.FirstOrDefault(o=>KeyOf(o)==KeyOf(place));
 }
 void QuickEditLive()=>QuickEdit(LiveOccurrence()??throw new InvalidOperationException(T("Take a slide from this service first.")));
}
