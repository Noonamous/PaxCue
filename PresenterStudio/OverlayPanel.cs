using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 int announcementIndex=-1;Guid? announcementPresentation;
 void OverlayPanel(){
  var body=new StackPanel();var footer=new StackPanel();
  var w=StageSheet("Props, messages & logo",body,footer,862,490);
  var editable=MayEdit&&!sundayView;
  var list=ProductionField(new ComboBox{DisplayMemberPath="Name"},"Saved overlays");
  var layers=new[]{Plane.Prop,Plane.Message,Plane.Announcement};
  var type=ProductionField(new ComboBox{ItemsSource=new[]{T("Prop"),T("Message"),T("Announcement")},SelectedIndex=0},"Layer");
  var name=ProductionField(new TextBox(),"Name");
  var set=ProductionField(new TextBox{MaxLength=80},"Collection");
  var auto=ProductionField(new TextBox{Text="0"},"Auto-clear (seconds)");
  var logo=new CheckBox{Content=T("Clear to this logo"),Foreground=TextMain,Margin=new Thickness(0,10,0,5)};
  var single=new CheckBox{Content=T("Show only one prop at a time"),IsChecked=doc.SingleProp,Foreground=TextMain,Margin=new Thickness(0,4,0,8)};
  var hint=ProductionStatus();var status=ProductionStatus();
  var sample=ProductionField(new Surface{Height=185},"Overlay preview");
  var blanks=new StackPanel();
  var boxes=new List<(string Name,TextBox Box)>();
  var countdown=new StackPanel{Visibility=Visibility.Collapsed};
  var time=ProductionField(new TextBox{Text="300",MaxLength=5},"Countdown seconds");
  bool loading=false;
  OverlayTemplate? selected()=>list.SelectedItem as OverlayTemplate;
  ActiveOverlay? active(OverlayTemplate o)=>(engine.State.ActiveOverlays??[]).FirstOrDefault(x=>x.Id==o.Id);
  Plane target(OverlayTemplate o)=>o.ClearToLogo?Plane.Prop:o.Layer;
  bool seconds(out double amount)=>double.TryParse(auto.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out amount)&&amount is >=0 and <=86400;
  bool valid()=>!string.IsNullOrWhiteSpace(name.Text)&&type.SelectedIndex>=0&&seconds(out _);
  bool policyChanged()=>single.IsChecked!=doc.SingleProp;
  bool changed(OverlayTemplate o)=>!valid()||o.Name!=name.Text.Trim()||o.Layer!=layers[type.SelectedIndex]||
   o.ClearToLogo!=(logo.IsChecked==true)||o.Collection!=set.Text.Trim()||!seconds(out double amount)||o.AutoClearSeconds!=amount;
  OverlayTemplate read(Scene visual){
   if(!valid()||!seconds(out double amount))throw new InvalidDataException("Enter a name and 0 to 86400 seconds.");
   return new(selected()?.Id??Guid.NewGuid(),name.Text.Trim(),layers[type.SelectedIndex],visual,logo.IsChecked==true,amount,set.Text.Trim());
  }
  void saveOverlay(OverlayTemplate o){
   RequireEditing();
   if(active(o)!=null)throw new InvalidOperationException("Take down the overlay before editing it.");
   var rows=doc.Overlays??[];
   OverlayTemplate[] updated=rows.Any(x=>x.Id==o.Id)?rows.Select(x=>x.Id==o.Id?o:x).ToArray():[..rows,o];
   Rebase(doc with{Overlays=updated,SingleProp=single.IsChecked==true});
   reload(o.Id);hint.Text=T("Saved.");
  }
  bool ready(OverlayTemplate o)=>!changed(o)&&!policyChanged()&&active(o)==null&&boxes.All(x=>!string.IsNullOrWhiteSpace(x.Box.Text));
  void present(){
   if(countdown.Visibility==Visibility.Visible||selected() is not OverlayTemplate o||!ready(o))return;
   var values=Filled(boxes);
   if(o.ClearToLogo){
    if(!ConfirmClearToLogo(w,o))return;
    if(selected()!=o||!ready(o))return;
    TriggerOverlay(o with{Visual=MessageFields.Fill(o.Visual,values)});
   }else engine.Execute(new CueAction(ActionKind.ShowOverlay,Argument:o.Id.ToString(),Fields:values));
   update();
  }
  void clearLayer(){
   if(countdown.Visibility==Visibility.Visible||selected() is not OverlayTemplate o||changed(o))return;
   var layer=target(o);var before=engine.State.Layers.GetValueOrDefault(layer);
   if(before==null||!StageConfirm(w,"Clear layer",T(clearLabel(layer))+"\n"+T("This removes every item on this layer.")))return;
   if(!ReferenceEquals(engine.State.Layers.GetValueOrDefault(layer),before))throw new InvalidOperationException("The layer changed. Check it and try again.");
   engine.Execute(new CueAction(ActionKind.ClearPlanes,layer));update();
  }
  string clearLabel(Plane layer)=>layer switch{Plane.Prop=>"Clear all props…",Plane.Message=>"Clear all messages…",_=>"Clear all announcements…"};
  Button edit=null!,save=null!,remove=null!,show=null!,hide=null!,clear=null!,start=null!;
  WrapPanel actions=null!;TextBlock empty=null!;
  var fresh=ProductionButton("New overlay",hint,()=>{RequireEditing();reload(null);name.Focus();name.SelectAll();});
  fresh.IsEnabled=editable;
  remove=ProductionButton("Remove overlay from draft",hint,()=>{
   RequireEditing();
   if(selected() is not OverlayTemplate o||active(o)!=null||!StageConfirm(w,"Remove overlay from draft",T("Remove this saved overlay?")+"\n"+o.Name)||active(o)!=null)return;
   Rebase(doc with{Overlays=(doc.Overlays??[]).Where(x=>x.Id!=o.Id).ToArray()});reload(null);
  });
  edit=ProductionButton("Edit design…",hint,()=>{
   RequireEditing();
   if(!valid()||selected() is OverlayTemplate up&&active(up)!=null)return;
   var visual=selected()?.Visual??new Scene(name.Text.Trim(),[new(Guid.NewGuid(),ShapeType.Text,T("Overlay text"),100,820,1720,180,"#FFFFFF",50)]);
   var editor=new VisualEditor(this,visual){Owner=w};editor.ShowDialog();
   if(editor.Result is Scene scene)saveOverlay(read(scene));
  });
  save=ProductionButton("Save these settings",hint,()=>{
   RequireEditing();
   if(selected() is OverlayTemplate o){if((changed(o)||policyChanged())&&valid())saveOverlay(read(o.Visual));}
   else if(policyChanged()){Rebase(doc with{SingleProp=single.IsChecked==true});update();hint.Text=T("Saved.");}
  });
  show=Primary(ProductionButton("Show on audience",hint,present));
  hide=ProductionButton("Take down",hint,()=>{
   if(countdown.Visibility==Visibility.Visible||selected() is not OverlayTemplate o||active(o)==null)return;
   engine.Execute(new CueAction(ActionKind.HideOverlay,Argument:o.Id.ToString()));update();
  });
  clear=ProductionButton("Clear layer",hint,clearLayer);
  var begin=ProductionButton("Audience countdown…",hint,()=>{
   countdown.Visibility=Visibility.Visible;time.Focus();time.SelectAll();update();
  });
  bool validCountdown(out int value)=>int.TryParse(time.Text.Trim(),out value)&&value is >0 and <=86400;
  start=ProductionButton("Show countdown",hint,()=>{
   if(countdown.Visibility!=Visibility.Visible||!validCountdown(out int sec))return;
   var scene=new Scene("Countdown",[new(Guid.NewGuid(),ShapeType.Text,T("Service starts in"),100,180,1720,200,"#FFFFFF",64),
    new(Guid.NewGuid(),ShapeType.Text,"00:05:00",150,390,1620,400,"#F0D289",150,Binding:"Timer")],"#151F2E");
   engine.Execute(new CueAction(ActionKind.StartTimer,Argument:"Service starts",Seconds:sec),new CueAction(ActionKind.SetPlane,Plane.Message,scene));w.Close();
  });
  var cancel=Mini("Cancel",()=>{countdown.Visibility=Visibility.Collapsed;update();begin.Focus();});
  countdown.Children.Add(Label("Countdown seconds"));
  countdown.Children.Add(ProductionLine(time,start,cancel));
  var warning=Note("Replaces audience messages and the service countdown.");warning.Foreground=Warn;countdown.Children.Add(warning);
  body.Children.Add(Label("Saved overlays"));body.Children.Add(ProductionLine(list,fresh,remove));
  var fields=new StackPanel();var preview=new StackPanel();
  fields.Children.Add(ProductionPair("Name",name,"Layer",type));
  fields.Children.Add(ProductionPair("Collection",set,"Auto-clear (seconds)",auto));
  fields.Children.Add(Note("Use 0 to keep the overlay until cleared."));
  fields.Children.Add(logo);fields.Children.Add(single);
  fields.Children.Add(ProductionActions(edit,save));
  edit.ToolTip=T("Use [[Name]] for a fill-in field, [[Clock]] for the time or [[Timer: Sermon]] for a timer.");
  preview.Children.Add(Label("Overlay preview"));preview.Children.Add(sample);preview.Children.Add(blanks);
  empty=Note("Choose a design to create an overlay.");preview.Children.Add(empty);
  body.Children.Add(StageColumns(fields,preview));body.Children.Add(hint);
  actions=ProductionActions(show,hide,clear,begin,Mini("Close",w.Close));
  footer.Children.Add(status);footer.Children.Add(actions);footer.Children.Add(countdown);
  void update(){
   if(loading)return;
   var o=selected();bool up=o!=null&&active(o)!=null;
   bool dirty=o!=null&&changed(o)||policyChanged();
   bool configuring=countdown.Visibility==Visibility.Visible;
   actions.Visibility=configuring?Visibility.Collapsed:Visibility.Visible;
   start.IsEnabled=configuring&&validCountdown(out _);
   list.IsEnabled=list.Items.Count>0;remove.IsEnabled=editable&&o!=null&&!up;
   name.IsEnabled=set.IsEnabled=logo.IsEnabled=editable&&!up;
   type.IsEnabled=auto.IsEnabled=editable&&!up&&logo.IsChecked!=true;
   single.IsEnabled=editable&&!up;
   edit.IsEnabled=editable&&valid()&&!up;StageCaption(edit,o==null?"Create design…":"Edit design…");
   save.IsEnabled=editable&&!up&&dirty&&(o==null||valid());
   bool allowed=o!=null&&ready(o);
   show.IsEnabled=!configuring&&allowed;show.Visibility=up?Visibility.Collapsed:Visibility.Visible;
   hide.IsEnabled=!configuring&&up;hide.Visibility=up?Visibility.Visible:Visibility.Collapsed;
   StageCaption(show,o?.ClearToLogo==true?"Clear to logo…":"Show on audience");
   clear.IsEnabled=!configuring&&o!=null&&!changed(o)&&engine.State.Layers.ContainsKey(target(o));
   if(o!=null)StageCaption(clear,clearLabel(target(o)));
   clear.Visibility=o==null?Visibility.Collapsed:Visibility.Visible;
   string note=configuring?(validCountdown(out _)?"":"Enter 1 to 86400 seconds."):
    o is {ClearToLogo:false}&&engine.State.AudienceBlack&&(up||allowed)?"Blackout is on. This overlay may appear when it ends.":
    up?"Take down the overlay before editing it.":!valid()?"Enter a name and 0 to 86400 seconds.":
    dirty?"Save changes before showing this overlay.":o!=null&&!allowed?"Fill in every field before showing this overlay.":
    o?.ClearToLogo==true?"This clears all layers and stops timers, audio and automation.":"";
   var text=T(note);if(status.Text!=text)status.Text=text;
   status.Foreground=up&&!engine.State.AudienceBlack?Good:Warn;
  }
  void previewValues(){
   if(selected() is OverlayTemplate o)sample.Preview(MessageFields.Fill(o.Visual,Filled(boxes)));
   update();
  }
  void load(){
   if(loading)return;
   loading=true;var o=selected();
   type.SelectedIndex=o==null?0:Array.IndexOf(layers,o.Layer);
   name.Text=o?.Name??T("Overlay");logo.IsChecked=o?.ClearToLogo==true;set.Text=o?.Collection??"";
   auto.Text=(o?.AutoClearSeconds??0).ToString(System.Globalization.CultureInfo.InvariantCulture);
   sample.Visibility=o!=null?Visibility.Visible:Visibility.Collapsed;empty.Visibility=o==null?Visibility.Visible:Visibility.Collapsed;
   blanks.Children.Clear();boxes.Clear();
   if(o!=null){
    foreach(var label in MessageFields.Names(o.Visual)){
     var box=ProductionField(new TextBox{MaxLength=300},label);
     if(blankBoxes.TryGetValue(o.Id,out var existing))box.Text=existing.FirstOrDefault(x=>x.Name==label).Box?.Text??"";
     blanks.Children.Add(Label(label));blanks.Children.Add(box);boxes.Add((label,box));
     box.TextChanged+=(_,_)=>previewValues();
    }
   }else sample.StopRenderingTimers();
   loading=false;hint.Text="";previewValues();
  }
  void reload(Guid? id){
   loading=true;list.ItemsSource=doc.Overlays??[];
   list.SelectedItem=(doc.Overlays??[]).FirstOrDefault(x=>x.Id==id);loading=false;load();
  }
  list.SelectionChanged+=(_,_)=>load();
  type.SelectionChanged+=(_,_)=>update();name.TextChanged+=(_,_)=>update();set.TextChanged+=(_,_)=>update();
  auto.TextChanged+=(_,_)=>update();time.TextChanged+=(_,_)=>update();logo.Click+=(_,_)=>update();single.Click+=(_,_)=>update();
  void stateChanged(Snapshot snapshot)=>update();
  engine.Changed+=stateChanged;w.Closed+=(_,_)=>{engine.Changed-=stateChanged;sample.StopRenderingTimers();};
  reload((doc.Overlays??[]).FirstOrDefault()?.Id);
  if(verify){
   w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();
   try{
    var prior=engine.State;
    if(selected() is OverlayTemplate first){
     if(boxes.Count>0){
      boxes[0].Box.Clear();show.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if(show.IsEnabled||engine.State!=prior)throw new InvalidOperationException("Incomplete overlay escaped preview.");
      foreach(var field in boxes)field.Box.Text="East hall";
     }
     auto.Text="-1";show.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(show.IsEnabled||save.IsEnabled||edit.IsEnabled||engine.State!=prior)throw new InvalidOperationException("Invalid overlay went live.");
     load();foreach(var field in boxes)field.Box.Text="East hall";
     SaveWindow("props-panel.png",w);
     if(!first.ClearToLogo){
      show.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if(!hide.IsEnabled||active(first)==null||engine.State.Current!=prior.Current)throw new InvalidOperationException("Overlay take failed.");
      hide.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      hide.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if(active(first)!=null)throw new InvalidOperationException("Stale take-down brought back an overlay.");
     }
    }
    var stable=engine.State;
    if((doc.Overlays??[]).FirstOrDefault(x=>x.ClearToLogo) is OverlayTemplate logoFixture){
     list.SelectedItem=logoFixture;
     show.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(engine.State!=stable)throw new InvalidOperationException("Unconfirmed logo action changed live output.");
    }
    fresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    begin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));time.Text="0";start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(start.IsEnabled||clear.IsEnabled||show.IsEnabled||engine.State!=stable)throw new InvalidOperationException("Opening an overlay draft or invalid countdown touched output.");
    cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   }finally{w.Close();}
  }else w.ShowDialog();
 }
 void AnnouncementDeck(){
  var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Independent announcement deck",panel,660,500);
  var shows=new ComboBox{ItemsSource=doc.Library,DisplayMemberPath="Title",SelectedIndex=0};panel.Children.Add(Label("Choose announcement presentation"));panel.Children.Add(shows);
  var list=new ListBox{Height=190,DisplayMemberPath="Name"};panel.Children.Add(list);
  shows.SelectionChanged+=(_,_)=>{if(shows.SelectedItem is Presentation p){list.ItemsSource=p.Cues;list.SelectedIndex=0;}};
  if(shows.SelectedItem is Presentation initial){list.ItemsSource=initial.Cues;list.SelectedIndex=0;}
  void take(int i){if(shows.SelectedItem is Presentation p&&i>=0&&i<p.Cues.Length){announcementPresentation=p.Id;announcementIndex=i;list.SelectedIndex=i;engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Announcement,p.Cues[i].Visual));}}
  var row=new WrapPanel();panel.Children.Add(row);
  row.Children.Add(Btn("Take selected",()=>take(list.SelectedIndex)));row.Children.Add(Btn("Previous",()=>take(announcementPresentation==(shows.SelectedItem as Presentation)?.Id?announcementIndex-1:list.SelectedIndex)));row.Children.Add(Btn("Next",()=>take(announcementPresentation==(shows.SelectedItem as Presentation)?.Id?announcementIndex+1:list.SelectedIndex)));
  row.Children.Add(Btn("Clear announcement",()=>{engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.Announcement));announcementIndex=-1;announcementPresentation=null;}));
  panel.Children.Add(Label("This changes only the announcement layer, not the active main slide or next cue. Use an audience look to select announcement output."));w.ShowDialog();
 }
 void MediaPresets(){
  var panel=new StackPanel{Margin=new Thickness(16)};var w=Dialog("Media import presets",panel,510,470);var all=(doc.MediaPresets??[]).ToList();var list=new ComboBox{ItemsSource=all.ToArray(),DisplayMemberPath="Name",SelectedIndex=all.Count==0?-1:0};panel.Children.Add(list);
  var name=new TextBox{Text="Background loop"};var volume=new TextBox{Text="0.5"};var scale=new ComboBox{ItemsSource=new[]{"Fit","Fill","Stretch"},SelectedIndex=0};var loop=new CheckBox{Content="Loop",IsChecked=true,Foreground=System.Windows.Media.Brushes.White};var mute=new CheckBox{Content="Muted",Foreground=System.Windows.Media.Brushes.White};
  panel.Children.Add(Label("Preset name"));panel.Children.Add(name);panel.Children.Add(Label("Clip volume (0–1)"));panel.Children.Add(volume);panel.Children.Add(scale);panel.Children.Add(loop);panel.Children.Add(mute);
  list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is MediaPreset p){name.Text=p.Name;volume.Text=p.Volume.ToString(System.Globalization.CultureInfo.InvariantCulture);scale.SelectedItem=p.Scale;loop.IsChecked=p.Loop;mute.IsChecked=p.Muted;}};
  panel.Children.Add(Btn("Save preset",()=>{var p=new MediaPreset(name.Text,loop.IsChecked==true,double.Parse(volume.Text,System.Globalization.CultureInfo.InvariantCulture),mute.IsChecked==true,(string)scale.SelectedItem);Rebase(doc with{MediaPresets=all.Where(x=>x.Name!=p.Name).Append(p).ToArray()});w.Close();}));
  panel.Children.Add(Btn("Apply saved preset to selected media",()=>{if(list.SelectedItem is MediaPreset p&&mediaList.SelectedItem is MediaItem m){var old=(doc.MediaProfiles??[]).FirstOrDefault(x=>x.Path==m.Path)??new MediaProfile(m.Path);var profile=old with{Volume=p.Volume,Loop=p.Loop,Muted=p.Muted,Scale=p.Scale};Rebase(doc with{MediaProfiles=(doc.MediaProfiles??[]).Where(x=>x.Path!=m.Path).Append(profile).ToArray()});w.Close();}}));w.ShowDialog();
 }
}
