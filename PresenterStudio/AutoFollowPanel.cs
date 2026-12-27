using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 readonly AutoFollowRunner autoFollow=new(()=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency);
 readonly TextBlock autoFollowStatus=new(){Foreground=TextMuted,FontSize=11,TextWrapping=TextWrapping.Wrap};
 void EditCueTiming(Occurrence occurrence){
  var opened=doc;var p=opened.Library.Single(x=>x.Id==occurrence.Presentation);var cue=p.Cues.Single(x=>x.Id==occurrence.CueId);
  var panel=new StackPanel{Margin=new Thickness(18,10,18,15)};var w=Dialog("Cue timing",panel,548,452);
  var title=Heading("");title.Text=p.Title+", "+cue.Name;title.ToolTip=title.Text;title.FontSize=16;title.Margin=new Thickness(0,2,0,14);panel.Children.Add(title);
  var on=new CheckBox{Content=T("Advance automatically"),IsChecked=cue.Follow!=null,Foreground=TextMain};
  var seconds=new TextBox{Text=AutomationSeconds(cue.Follow?.Seconds??5)};
  var mode=new ComboBox{ItemsSource=new[]{T("Next slide"),T("Repeat this item")},SelectedIndex=cue.Follow?.Mode==AutoFollowMode.LoopEntry?1:0};
  panel.Children.Add(on);var pair=ProductionPair("Then",mode,"Seconds on screen",seconds,156);panel.Children.Add(pair);
  var rule=Note("");rule.Margin=new Thickness(0,8,0,6);panel.Children.Add(rule);
  var status=ProductionStatus();var notice=AutomationNotice();panel.Children.Add(notice);
  var advice=Note("Arm auto-advance in Timers. Each slide needs its own timing.");panel.Children.Add(advice);panel.Children.Add(status);
  void explain(){
   bool active=on.IsChecked==true;
   pair.IsEnabled=active;rule.Foreground=active?TextMain:TextMuted;
   rule.Text=T(mode.SelectedIndex==1?"After the last slide, return to the first slide of this item.":"Skip disabled slides and continue into the next item.");
   status.Text="";
  }
  on.Click+=(_,_)=>explain();mode.SelectionChanged+=(_,_)=>explain();explain();
  var save=Primary(ProductionButton("Save timing",status,()=>{
   RequireSameAutomationDraft(opened);
   AutoFollow? follow=on.IsChecked==true?new(ReadAutomationSeconds(seconds,.5,3600,"Enter 0.5 to 3600 seconds."),mode.SelectedIndex==1?AutoFollowMode.LoopEntry:AutoFollowMode.NextCue):null;
   if(cue.Follow!=follow)Replace(p with{Cues=p.Cues.Select(c=>c.Id==cue.Id?c with{Follow=follow}:c).ToArray()});
   w.Close();
  }));
  panel.Children.Add(ProductionActions(save,Mini("Cancel",w.Close)));
  ShowAutomationDialog(w,"automation-advance",()=>{
   on.IsChecked=true;mode.SelectedIndex=1;explain();seconds.Text="0.2";save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(pair.IsEnabled&&status.Text.Length>0&&ReferenceEquals(opened,doc),"invalid timing stays in the editor");
   SaveWindow("automation-advance-error.png",w);
   seconds.Text="5";explain();SaveWindow("automation-advance-repeat.png",w);
  });
 }
 void ToggleAutoFollow(){
  if(autoFollow.Armed){autoFollow.Disarm();UpdateAutoFollowLabel();return;}
  if(!engine.Sequence.Any(o=>!o.Cue.Disabled&&o.Cue.Follow!=null)){
   state.Text=T("Set timing on a slide before arming auto-advance.");state.Foreground=Warn;return;
  }
  if(MessageBox.Show(this,T("Arm auto-advance for this session? Taking a timed slide can repeat its actions. The timeline, calendar and timecode chase will stop."),T("Arm auto-advance"),MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  StopAutomation();autoFollow.Arm(engine);UpdateAutoFollowLabel();
 }
 (string Status,int Tenths,bool Armed)? shownFollow;
 void UpdateAutoFollowLabel(){
  var value=(autoFollow.Status,(int)Math.Ceiling(autoFollow.Remaining*10),autoFollow.Armed);
  if(shownFollow==value)return;shownFollow=value;
  string text=autoFollow.Status switch{
   "Armed; take a timed cue"=>T("Armed. Take a timed slide."),
   "Armed; untimed cue"=>T("Armed. This slide has no timing."),
   var s when s.StartsWith("Next: ",StringComparison.Ordinal)=>T("Next slide")+": "+s[6..],
   _=>T(autoFollow.Status)
  };
  autoFollowStatus.Foreground=autoFollow.Armed?Warn:TextMuted;
  autoFollowStatus.Text=value.Item2>0?$"{(value.Item2/10d).ToString("0.0",CultureInfo.CurrentCulture)} s   {text}":text;
 }
 void ObserveAutoFollow(){
  if(autoFollow.Armed){if(calendarArmed||mtcChase||runner?.Phase==RunPhase.Running)autoFollow.Disarm("Auto-advance stopped (other automation active)");else autoFollow.Observe(engine);}
 }
 void TickAutoFollow(){ObserveAutoFollow();autoFollow.Tick(engine);UpdateAutoFollowLabel();}
}
