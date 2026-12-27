using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 MidiInput? midiInput;int midiGeneration;readonly MtcDecoder mtc=new();MtcTime? latestMtc;double lastMtcClock,mtcOrigin;bool mtcChase;
 readonly Stopwatch mtcClock=Stopwatch.StartNew();
 void HandleMidi(uint msg){
  if((msg&255)==0xF1){
   if(mtc.Push((byte)(msg&255),(byte)((msg>>8)&255)) is MtcTime time){
    timecodeSource="MIDI";ReceiveTimecode(time);
   }return;
  }
  if(MidiMap.Resolve(msg,doc.MidiBindings??[]) is not MidiBinding b)return;
  Attempt(()=>{switch(b.Command){case "next":ManualNext();break;case "previous":ManualPrevious();break;case "take":if(b.Index<=engine.Sequence.Count)ManualTake(b.Index-1);break;case "blackout":ManualBlack();break;case "clear-slide":ManualClear();break;case "macro":if(doc.Macros.FirstOrDefault(x=>x.Name==b.Macro) is Macro m){PauseForManual();engine.Execute(m.Actions);}break;}});
 }
 void ReceiveTimecode(MtcTime time){
    latestMtc=time;lastMtcClock=mtcClock.Elapsed.TotalSeconds;
    if(mtcChase){try{runner?.FollowExternal(time.TotalSeconds-mtcOrigin);if(runner?.Phase!=RunPhase.Running)mtcChase=false;}catch(Exception e){mtcChase=false;state.Text="Timecode paused: "+e.Message;}}
 }
 void ChaseTimecode(){if(!Fresh||runner==null||runner.Duration<=0)throw new InvalidOperationException("Start a timeline and supply running timecode first.");calendarArmed=false;runner.Pause();mtcOrigin=latestMtc!.TotalSeconds-runner.Position;runner.Resume();mtcChase=true;}
 void CheckMtc(){
  PollLtc();
  if(mtcChase&&mtcClock.Elapsed.TotalSeconds-lastMtcClock>1){runner?.Pause();mtcChase=false;state.Text="Timecode stopped; timeline paused.";}
 }
 void MidiPanel(){
  var panel=new StackPanel{Margin=new Thickness(20,12,20,15)};var w=Dialog("MIDI and timecode",panel,680,710);
  var devices=MidiInput.Devices();
  var choose=ProductionField(new ComboBox{ItemsSource=devices.Select(x=>x.Name).ToArray(),SelectedIndex=devices.Length>0?0:-1,IsEnabled=devices.Length>0},"Windows MIDI input");
  var status=ProductionStatus(devices.Length==0?"No MIDI input available":midiInput!=null?"MIDI input armed":"Off");
  var open=ProductionButton("Open MIDI input (session only)",status,()=>{
   if(choose.SelectedIndex<0)throw new InvalidOperationException("No MIDI input available");
   midiInput?.Dispose();midiInput=null;var generation=++midiGeneration;
   midiInput=new MidiInput(devices[choose.SelectedIndex].Id,msg=>Dispatcher.BeginInvoke(new Action(()=>{if(generation==midiGeneration)HandleMidi(msg);})));
   status.Text=state.Text=T("MIDI input armed. Only configured positive note-on mappings trigger.");
  });
  open.IsEnabled=devices.Length>0;
  var close=ProductionButton("Close MIDI input",status,()=>{midiGeneration++;midiInput?.Dispose();midiInput=null;mtcChase=false;runner?.Pause();status.Text=T("Off");});
  void updateInput()=>close.IsEnabled=midiInput!=null;
  open.Click+=(_,_)=>updateInput();close.Click+=(_,_)=>updateInput();updateInput();
  panel.Children.Add(Label("Windows MIDI input"));panel.Children.Add(choose);panel.Children.Add(ProductionActions(open,close));panel.Children.Add(status);
  var maps=(doc.MidiBindings??[]).ToList();var list=ProductionField(new ListBox{Height=110},"MIDI mappings");
  panel.Children.Add(Heading("MIDI mappings"));panel.Children.Add(list);
  string[] commands=["next","previous","take","blackout","clear-slide","macro"];
  string[] labels=[T("Next"),T("Previous"),T("Take slide"),T("Blackout"),T("Clear slide"),T("Macro")];
  var ch=new TextBox{Text="1"};var note=new TextBox{Text="60"};
  var command=new ComboBox{ItemsSource=labels,SelectedIndex=0};
  var index=new TextBox{Text="1"};var macro=new ComboBox{ItemsSource=doc.Macros.Select(x=>x.Name).ToArray(),SelectedIndex=doc.Macros.Length>0?0:-1};
  panel.Children.Add(ProductionPair("Channel (1–16)",ch,"Note (0–127)",note));
  var target=new Grid();target.Children.Add(index);target.Children.Add(macro);
  var targetLabel=Label("");panel.Children.Add(ProductionPair("Command",command,"",target,secondLabel:targetLabel));
  ProductionField(index,"Cue index (1-based)");ProductionField(macro,"Macro");
  void mode(){
   int i=command.SelectedIndex;
   targetLabel.Text=i==2?T("Cue index (1-based)"):i==5?T("Macro"):"";
   index.Visibility=i==2?Visibility.Visible:Visibility.Collapsed;macro.Visibility=i==5?Visibility.Visible:Visibility.Collapsed;
  }
  command.SelectionChanged+=(_,_)=>mode();mode();
  string describe(MidiBinding binding){
   int pos=Array.IndexOf(commands,binding.Command);
   var label=pos<0?binding.Command:labels[pos];
   string value=binding.Command=="take"?" "+binding.Index:binding.Command=="macro"?" "+binding.Macro:"";
   return $"{T("Channel")} {binding.Channel}    {T("Note")} {binding.Note}    {label}{value}";
  }
  void redraw(){list.ItemsSource=maps.Select(describe).ToArray();}
  var feedback=ProductionStatus();
  var add=ProductionButton("Add/replace mapping",feedback,()=>{
   if(command.SelectedIndex<0)return;
   string key=commands[command.SelectedIndex];
   if(key=="macro"&&macro.SelectedIndex<0)throw new InvalidOperationException("Choose a macro first.");
   var m=new MidiBinding(int.Parse(ch.Text),int.Parse(note.Text),key,key=="take"?int.Parse(index.Text):1,key=="macro"?(string?)macro.SelectedItem:null);
   MidiMap.Validate(m);maps.RemoveAll(x=>x.Channel==m.Channel&&x.Note==m.Note);maps.Add(m);redraw();list.SelectedIndex=maps.Count-1;
  });
  var remove=ProductionButton("Remove mapping",feedback,()=>{if(list.SelectedIndex>=0){maps.RemoveAt(list.SelectedIndex);redraw();}});
  remove.IsEnabled=false;
  list.SelectionChanged+=(_,_)=>{
   int selected=list.SelectedIndex;remove.IsEnabled=selected>=0;
   if(selected<0||selected>=maps.Count)return;
   var binding=maps[selected];ch.Text=binding.Channel.ToString();note.Text=binding.Note.ToString();command.SelectedIndex=Array.IndexOf(commands,binding.Command);
   index.Text=binding.Index.ToString();if(binding.Command=="macro")macro.SelectedItem=binding.Macro;
  };
  panel.Children.Add(ProductionActions(add,remove));
  panel.Children.Add(Heading("Timecode"));
  panel.Children.Add(Note("A missing or discontinuous timecode signal pauses the timeline."));
  var chase=ProductionButton("Chase active timeline from latest MTC time",feedback,()=>{ChaseTimecode();w.Close();});
  var save=Primary(ProductionButton("Save draft mappings",feedback,()=>{Rebase(doc with{MidiBindings=maps.ToArray()});w.Close();}));
  panel.Children.Add(ProductionActions(chase,save,Mini("Close",w.Close)));panel.Children.Add(feedback);
  redraw();w.ShowDialog();
 }
}
