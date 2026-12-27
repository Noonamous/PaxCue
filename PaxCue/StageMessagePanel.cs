using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly TextBlock stageMessageStatus=new(){Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(3,5,3,4),FontSize=12};
 static string StageMessageSummary(Snapshot s)=>string.IsNullOrWhiteSpace(s.StageMessage)?T("No private stage message"):
  s.StageMessage+(s.StageMessageUntil is DateTimeOffset end?$"  ({Math.Max(0,(int)Math.Ceiling((end-DateTimeOffset.UtcNow).TotalSeconds))}s)":"  ("+T("Until cleared")+")");
 void UpdateStageMessageStatus(){
  string label=StageMessageSummary(engine.State);
  if(stageMessageStatus.Text!=label)stageMessageStatus.Text=label;
 }
 async Task<string> VerifyStageMessageExpiry(){
  var original=engine.State;engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:"Synthetic dispatcher expiry",Seconds:1));
  for(int i=0;i<20&&engine.State.StageMessage!="";i++)await Task.Delay(100);
  if(engine.State.StageMessage!=""||engine.State.StageMessageUntil!=null||engine.State.Current!=original.Current||!engine.State.Layers.SequenceEqual(original.Layers))throw new InvalidOperationException("WPF dispatcher did not expire stage message without disturbing program.");
  return "actual dispatcher expired private stage message and retained program";
 }
 void StageMessagePanel(){
  var body=new StackPanel();var footer=new StackPanel();
  var w=StageSheet("Private stage messages",body,footer,820,454);
  var hint=ProductionStatus();
  var presets=ProductionField(new ComboBox{DisplayMemberPath="Name"},"Saved presets");
  var name=ProductionField(new TextBox{MaxLength=100},"Preset name");
  var message=ProductionField(new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=82,MaxLength=500,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"Private message");
  var duration=ProductionField(new TextBox{Text="0",MaxLength=4},"Duration in seconds");
  var sample=ProductionField(new Surface(true){Height=185},"Stage preview");
  var liveText=ProductionStatus("",TextMain);
  var editable=MayEdit&&!sundayView;
  bool loading=false;
  StageMessagePreset? selected()=>presets.SelectedItem as StageMessagePreset;
  bool validTime(out int seconds)=>int.TryParse(duration.Text.Trim(),out seconds)&&seconds is >=0 and <=3600;
  bool canSend()=>validTime(out _)&&message.Text.Trim().Length is >0 and <=500;
  StageMessagePreset read(){
   if(!validTime(out int seconds))throw new InvalidDataException("Enter 0 to 3600 seconds.");
   return new(selected()?.Id??Guid.NewGuid(),name.Text.Trim(),message.Text.Trim(),seconds);
  }
  void reload(Guid? id){
   loading=true;presets.ItemsSource=doc.StageMessages??[];
   presets.SelectedItem=(doc.StageMessages??[]).FirstOrDefault(p=>p.Id==id);loading=false;
  }
  Button fresh=null!,save=null!,remove=null!,send=null!,clear=null!;
  fresh=ProductionButton("New",hint,()=>{reload(null);load();message.Focus();});
  save=ProductionButton("Save preset",hint,()=>{
   RequireEditing();var p=read();if(!p.Valid)throw new InvalidDataException("Enter a name and a message.");
   var rows=doc.StageMessages??[];
   if(rows.Length>=100&&selected()==null)throw new InvalidDataException("Remove a preset before saving another.");
   if(selected()==p)return;
   Rebase(doc with{StageMessages=selected()==null?[..rows,p]:rows.Select(x=>x.Id==p.Id?p:x).ToArray()});
   reload(p.Id);hint.Text=T("Preset saved.");update();
  });
  remove=ProductionButton("Remove preset",hint,()=>{
   RequireEditing();
   if(selected() is not StageMessagePreset p||!StageConfirm(w,"Remove preset",T("Remove this saved preset?")+"\n"+p.Name))return;
   Rebase(doc with{StageMessages=(doc.StageMessages??[]).Where(x=>x.Id!=p.Id).ToArray()});
   reload(null);load();
  });
  send=Primary(ProductionButton("Take message to stage",hint,()=>{
   if(!canSend())throw new InvalidDataException("Enter a message and a duration from 0 to 3600 seconds.");
   var draft=read();
   engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:draft.Text,Seconds:draft.Seconds));current();
  }));
  clear=ProductionButton("Clear live stage message",hint,()=>{
   if(!string.IsNullOrWhiteSpace(engine.State.StageMessage))engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:""));
   current();
  });
  body.Children.Add(Label("Saved presets"));body.Children.Add(ProductionLine(presets,fresh,remove));
  var fields=new StackPanel();var preview=new StackPanel();
  fields.Children.Add(Label("Private message"));fields.Children.Add(message);
  fields.Children.Add(ProductionPair("Preset name",name,"Duration in seconds",duration,132));
  fields.Children.Add(Note("Use 0 to keep the message until cleared."));
  fields.Children.Add(save);save.HorizontalAlignment=HorizontalAlignment.Left;
  preview.Children.Add(Label("Stage preview"));preview.Children.Add(sample);
  preview.Children.Add(Note("Stage displays and authorized text monitors can see this message."));
  body.Children.Add(StageColumns(fields,preview));
  body.Children.Add(hint);
  footer.Children.Add(new ScrollViewer{Content=liveText,MaxHeight=64,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  footer.Children.Add(ProductionActions(send,clear,Mini("Close",w.Close)));
  name.IsEnabled=editable;
  void current(){
   var live=engine.State;
   clear.IsEnabled=!string.IsNullOrWhiteSpace(live.StageMessage);
   string label=clear.IsEnabled?T("On stage")+"   "+StageMessageSummary(live):T("No private stage message");
   if(liveText.Text!=label)liveText.Text=label;
   liveText.Foreground=clear.IsEnabled?Good:TextMuted;
  }
  void update(){
   if(loading)return;
   bool room=selected()!=null||(doc.StageMessages??[]).Length<100;
   send.IsEnabled=canSend();
   presets.IsEnabled=presets.Items.Count>0;
   remove.IsEnabled=editable&&selected()!=null;
   save.IsEnabled=editable&&room&&send.IsEnabled&&!string.IsNullOrWhiteSpace(name.Text)&&read()!=selected();
   fresh.IsEnabled=selected()!=null||message.Text.Length>0||name.Text.Length>0||duration.Text!="0";
  }
  void changed(bool redraw=false){
   if(loading)return;
   if(redraw)sample.Draw(engine.State with{StageMessage=message.Text.Trim(),StageMessageUntil=null});
   update();
   hint.Foreground=Warn;
   hint.Text=!validTime(out _) ? T("Enter 0 to 3600 seconds.") :
    editable&&selected()==null&&(doc.StageMessages??[]).Length>=100?T("Remove a preset before saving another."):"";
  }
  void load(){
   if(loading)return;
   var p=selected();loading=true;
   name.Text=p?.Name??"";message.Text=p?.Text??"";duration.Text=(p?.Seconds??0).ToString();
   loading=false;changed(true);
  }
  presets.SelectionChanged+=(_,_)=>load();
  name.TextChanged+=(_,_)=>changed();message.TextChanged+=(_,_)=>changed(true);duration.TextChanged+=(_,_)=>changed();
  var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
  poll.Tick+=(_,_)=>current();
  w.Closed+=(_,_)=>{poll.Stop();sample.StopRenderingTimers();};
  reload(null);load();current();poll.Start();
  if(verify){
   w.Opacity=0;w.ShowInTaskbar=false;w.ShowActivated=false;w.Show();w.UpdateLayout();var before=engine.State;
   try{
    if(send.IsEnabled||save.IsEnabled||remove.IsEnabled)throw new InvalidOperationException("Blank stage draft enabled an action.");
    name.Text="Conductor cue";message.Text="Hold for conductor";duration.Text="3601";
    send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(send.IsEnabled||save.IsEnabled||engine.State!=before)throw new InvalidOperationException("Invalid stage draft went live.");
    duration.Text="3";save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(engine.State!=before||save.IsEnabled||selected()?.Text!=message.Text)throw new InvalidOperationException("Saving stage preset touched live or failed.");
    send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(!clear.IsEnabled||engine.State.StageMessage!=message.Text||engine.State.StageMessageUntil==null||!engine.State.Layers.SequenceEqual(before.Layers))throw new InvalidOperationException("Stage message take changed audience.");
    SaveWindow("stage-message-panel.png",w);
    fresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(engine.State.StageMessage!="Hold for conductor"||!clear.IsEnabled||send.IsEnabled)throw new InvalidOperationException("New draft disturbed stage output.");
    clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(clear.IsEnabled||engine.State.StageMessage!=""||engine.State.StageMessageUntil!=null)throw new InvalidOperationException("Stage message clear failed.");
   }finally{w.Close();}
  }else{w.Loaded+=(_,_)=>message.Focus();w.ShowDialog();}
 }
}
