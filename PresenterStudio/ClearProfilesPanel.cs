using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 Guid? activeClearProfile;Button? clearGroupButton;long lastAutomationStop;
 void SyncAutomationStop(Snapshot s){
  if(s.AutomationStopSerial<=lastAutomationStop)return;lastAutomationStop=s.AutomationStopSerial;var serial=lastAutomationStop;Dispatcher.BeginInvoke(new Action(()=>{if(lastAutomationStop==serial)StopAutomation();}));
 }
 void PerformClearGroup(){
  if(activeClearProfile is Guid id&&(doc.ClearProfiles??[]).Any(p=>p.Id==id)){engine.Execute(new CueAction(ActionKind.ClearProfile,Argument:id.ToString()));return;}
  StopAutomation();engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.StopAllTimers),new CueAction(ActionKind.StopMediaPlaylist));StopProgramAudio();StopLiveInput();
 }
 void UpdateClearGroupButton(){
  if(clearGroupButton==null)return;var p=(doc.ClearProfiles??[]).FirstOrDefault(x=>x.Id==activeClearProfile);if(p==null)activeClearProfile=null;clearGroupButton.ToolTip=p?.Name??"Clear all layers, audio and timers";
  var menu=new ContextMenu();void add(string label,Action a){var m=new MenuItem{Header=label};m.Click+=(_,_)=>Attempt(a);menu.Items.Add(m);}
  add("Use default Clear All",()=>{activeClearProfile=null;UpdateClearGroupButton();});
  foreach(var profile in doc.ClearProfiles??[])add("Use "+profile.Name,()=>{activeClearProfile=profile.Id;UpdateClearGroupButton();});
  menu.Items.Add(new Separator());add("Configure clear groups",ClearProfilePanel);clearGroupButton.ContextMenu=menu;
 }
 void ClearProfilePanel(){
  var panel=new StackPanel{Margin=new Thickness(12)};var w=Dialog("Clear groups",panel,540,600);var rows=(doc.ClearProfiles??[]).ToList();
  var list=new ListBox{Height=120,DisplayMemberPath="Name"};panel.Children.Add(Label("Saved clear groups"));panel.Children.Add(list);
  var name=new TextBox{Text="Clear lyrics"};panel.Children.Add(Label("Name"));panel.Children.Add(name);
  var planes=new[]{Plane.Input,Plane.Media,Plane.Slide,Plane.Announcement,Plane.Prop,Plane.Message};var boxes=planes.Select(p=>new CheckBox{Content=p.ToString(),Foreground=TextMain,Margin=new Thickness(5),IsChecked=p==Plane.Slide}).ToArray();var b=new WrapPanel();foreach(var box in boxes)b.Children.Add(box);panel.Children.Add(Label("Layers to clear"));panel.Children.Add(b);
  CheckBox option(string title){var c=new CheckBox{Content=title,Foreground=TextMain,Margin=new Thickness(0,4,0,4)};panel.Children.Add(c);return c;}
  var audio=option("Stop all audio (including direct audio playback)");var timers=option("Stop all timers");var auto=option("Stop timeline / automation");var next=option("Clear stage next text, retain playback cursor");var message=option("Clear private stage message");
  var hint=Small("",11);hint.TextWrapping=TextWrapping.Wrap;panel.Children.Add(hint);Guid? id=null;
  void refresh(Guid? select=null){list.ItemsSource=null;list.ItemsSource=rows.ToArray();list.SelectedItem=rows.FirstOrDefault(p=>p.Id==select);}
  list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is ClearProfile p){id=p.Id;name.Text=p.Name;for(int i=0;i<planes.Length;i++)boxes[i].IsChecked=(p.Layers&planes[i])!=0;audio.IsChecked=p.StopAudio;timers.IsChecked=p.StopTimers;auto.IsChecked=p.StopAutomation;next.IsChecked=p.ClearStageNext;message.IsChecked=p.ClearStageMessage;}};
  ClearProfile read(){Plane mask=Plane.None;for(int i=0;i<planes.Length;i++)if(boxes[i].IsChecked==true)mask|=planes[i];return new(id??Guid.NewGuid(),name.Text.Trim(),mask,audio.IsChecked==true,timers.IsChecked==true,auto.IsChecked==true,next.IsChecked==true,message.IsChecked==true);}
  var tools=new WrapPanel();panel.Children.Add(tools);
  tools.Children.Add(Mini("New",()=>{id=null;name.Text="New clear group";list.SelectedIndex=-1;}));
  tools.Children.Add(Mini("Save preset",()=>{try{var p=read();if(!p.Valid)throw new InvalidOperationException("Choose at least one clear action and a name.");var updated=rows.Where(x=>x.Id!=p.Id).Append(p).ToArray();Rebase(doc with{ClearProfiles=updated});rows=updated.ToList();id=p.Id;refresh(id);UpdateClearGroupButton();}catch(Exception e){hint.Text=e.Message;}}));
  tools.Children.Add(Mini("Use on clear button",()=>{if(id!=null&&rows.Any(x=>x.Id==id)){activeClearProfile=id;UpdateClearGroupButton();hint.Text="Clear button now uses selected saved profile.";}}));
  tools.Children.Add(Mini("Remove unused",()=>{try{if(id==null)return;var updated=rows.Where(x=>x.Id!=id).ToArray();Rebase(doc with{ClearProfiles=updated});rows=updated.ToList();id=null;refresh();UpdateClearGroupButton();}catch(Exception e){hint.Text=e.Message;}}));
  panel.Children.Add(Mini("Trigger saved clear group now",()=>{if(id!=null&&rows.Any(x=>x.Id==id))engine.Execute(new CueAction(ActionKind.ClearProfile,Argument:id.ToString()));}));
  panel.Children.Add(Label("Clear groups do not take a slide or move its cursor. Right-click the Clear all button to choose a saved profile."));refresh();w.ShowDialog();
 }
}
