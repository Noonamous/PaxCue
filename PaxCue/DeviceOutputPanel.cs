using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 readonly DeviceRouter deviceRouter=new();long lastDeviceSerial;
 readonly TextBlock deviceOutputStatus=new(){Foreground=TextMuted,FontSize=11,TextWrapping=TextWrapping.Wrap};
 void SyncDeviceRequests(Snapshot s){
  foreach(var request in (s.DeviceRequests??[]).Where(r=>r.Serial>lastDeviceSerial).OrderBy(r=>r.Serial)){
   lastDeviceSerial=request.Serial;deviceRouter.Enqueue(request.Command);
  }
  deviceOutputStatus.Text=deviceRouter.Status;
 }
 void ArmDevices(){
  if(deviceRouter.Armed){deviceRouter.Disarm();deviceOutputStatus.Text=deviceRouter.Status;return;}
  var profiles=doc.DeviceCommands??[];if(profiles.Length==0){state.Text="Configure a device command first.";return;}
  string destinations=string.Join("\n",profiles.Select(p=>$"{p.Name}: {DeviceGuide.For(p.Protocol).Name}, {p.Host}"+(DeviceGuide.Network(p.Protocol)?":"+p.Port:"")).Distinct().Take(20));
  if(MessageBox.Show(this,"Arm these explicit device commands for this session? Taking cues may operate connected devices. Disarm stops future sends; it does not reset existing equipment states.\n\n"+destinations+(profiles.Length>20?"\nAdditional configured commands also armed.":""),"Arm device outputs",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  deviceRouter.Arm(profiles);lastDeviceSerial=engine.State.DeviceSerial;deviceOutputStatus.Text=deviceRouter.Status;
 }
 void DeviceOutputPanel(){
  var panel=new StackPanel{Margin=new Thickness(20,14,20,16)};var w=Dialog("Network device command presets",panel,714,690);
  var list=ProductionField(new ComboBox{ItemsSource=doc.DeviceCommands??[],ItemTemplate=NamedTemplate("Name")},"Saved presets");
  var name=new TextBox{Text="New device command",MaxLength=100};
  var protocol=new ComboBox{ItemsSource=DeviceGuide.All,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};
  var host=ProductionField(new TextBox{Text="127.0.0.1"},"Address (or serial port settings)");
  var port=ProductionField(new TextBox{Text="9000"},"Port");var universe=ProductionField(new TextBox{Text="1"},"Lighting universe");
  var midi=ProductionField(new ComboBox{},"MIDI output");
  midi.SelectionChanged+=(_,_)=>{if(midi.SelectedItem is string m)host.Text=m;};
  var hint=ProductionStatus();var help=Note("");
  var commandState=ProductionStatus();
  var arm=ProductionButton("Arm / disarm outputs",hint,ArmDevices);
  void stateLabels(){
   bool active=deviceRouter.Armed;
   arm.Content=T(active?"Disarm outputs":"Arm outputs…");ProductionField(arm,(string)arm.Content);
   arm.IsEnabled=active||list.Items.Count>0;
   commandState.Text=T(active?"Device outputs armed":"Device outputs disarmed");commandState.Foreground=active?Warn:TextMain;
  }
  arm.Click+=(_,_)=>stateLabels();panel.Children.Add(ProductionLine(commandState,arm));
  panel.Children.Add(Note("Commands can control equipment on this computer or a private network, over serial or MIDI."));
  var saved=new StackPanel();saved.Children.Add(Label("Saved presets"));
  var create=Mini("New preset",()=>{list.SelectedItem=null;name.Text="New device command";name.Focus();name.SelectAll();});
  var remove=ProductionButton("Remove preset",hint,()=>{
   if(list.SelectedItem is not DeviceCommand command)return;
   Rebase(doc with{DeviceCommands=(doc.DeviceCommands??[]).Where(c=>c.Id!=command.Id).ToArray()});list.ItemsSource=doc.DeviceCommands;list.SelectedIndex=-1;
  });
  saved.Children.Add(ProductionLine(list,create,remove));panel.Children.Add(saved);
  void selection(){saved.Visibility=list.Items.Count>0?Visibility.Visible:Visibility.Collapsed;remove.IsEnabled=list.SelectedIndex>=0;stateLabels();}
  remove.Click+=(_,_)=>selection();selection();
  panel.Children.Add(ProductionPair("Preset name",name,"Protocol",protocol));
  var addressLine=new DockPanel();
  StackPanel item(string label,FrameworkElement field,double width=0){
   var block=new StackPanel();block.Children.Add(Label(label));block.Children.Add(field);
   if(width>0){block.Width=width;block.Margin=new Thickness(12,0,0,0);DockPanel.SetDock(block,Dock.Right);}
   addressLine.Children.Add(block);return block;
  }
  var lightBlock=item("Lighting universe",universe,140);var portBlock=item("Port",port,114);
  var midiBlock=item("MIDI output",midi,280);var addressBlock=item("Address (or serial port settings)",host);panel.Children.Add(addressLine);
  var payload=ProductionField(new TextBox{Text="/presenter/status\ns:ready",AcceptsReturn=true,MinHeight=90,MaxHeight=148,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"Command");
  panel.Children.Add(Heading("Command"));panel.Children.Add(help);panel.Children.Add(payload);panel.Children.Add(hint);
  DeviceCommand read(){var id=(list.SelectedItem as DeviceCommand)?.Id??Guid.NewGuid();var command=new DeviceCommand(id,name.Text.Trim(),((DeviceGuide.Entry)protocol.SelectedItem).Protocol,host.Text.Trim(),int.Parse(port.Text,CultureInfo.InvariantCulture),payload.Text,lightBlock.Visibility==Visibility.Visible?int.Parse(universe.Text,CultureInfo.InvariantCulture):int.TryParse(universe.Text,out var u)?u:1);DevicePacket.Encode(command);if(!command.Valid)throw new InvalidDataException("Invalid device command name or payload.");return command;}
  void show(DeviceCommand command){name.Text=command.Name;protocol.SelectedItem=DeviceGuide.For(command.Protocol);host.Text=command.Host;port.Text=command.Port.ToString();universe.Text=command.Universe.ToString();payload.Text=command.Payload;}
  list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is DeviceCommand command)show(command);selection();};
  void kind(bool fill){
   if(protocol.SelectedItem is not DeviceGuide.Entry e)return;
   help.Text=T(e.Help);bool isMidi=e.Protocol==DeviceProtocol.MidiOut;
   midiBlock.Visibility=isMidi?Visibility.Visible:Visibility.Collapsed;
   midi.ItemsSource=isMidi&&!verify?MidiOutput.Devices().Select(d=>d.Name).ToArray():null;
   if(isMidi&&midi.Items.Count==0)help.Text+=" "+T("No MIDI output is connected.");
   portBlock.Visibility=DeviceGuide.Network(e.Protocol)?Visibility.Visible:Visibility.Collapsed;
   lightBlock.Visibility=e.Protocol is DeviceProtocol.ArtDmxUdp or DeviceProtocol.SacnUdp?Visibility.Visible:Visibility.Collapsed;
   if(lightBlock.Visibility==Visibility.Visible)help.Text+=" "+T("Lighting levels are sent once each time the command runs.");
   var label=isMidi?"MIDI output name":DeviceGuide.Serial(e.Protocol)?"Serial port settings":"IP address";
   ((TextBlock)addressBlock.Children[0]).Text=T(label);ProductionField(host,label);
   if(fill){host.Text=isMidi?midi.Items.OfType<string>().FirstOrDefault()??"":e.Address;port.Text=e.Port.ToString();payload.Text=e.Example;}
  }
  // Closing the picker without changing the protocol must not overwrite a typed command.
  object? beforeProtocol=protocol.SelectedItem;
  protocol.DropDownOpened+=(_,_)=>beforeProtocol=protocol.SelectedItem;
  protocol.DropDownClosed+=(_,_)=>{if(!Equals(beforeProtocol,protocol.SelectedItem))kind(true);};
  protocol.SelectionChanged+=(_,_)=>kind(false);kind(false);
  var preview=ProductionButton("Preview packet (do not send)",hint,()=>{
   var bytes=DevicePacket.Encode(read());hint.Text=$"{bytes.Length} bytes    "+Convert.ToHexString(bytes.Take(40).ToArray())+(bytes.Length>40?" …":"");
  });
  var save=Primary(ProductionButton("Save preset",hint,()=>{
   var command=read();var commands=(doc.DeviceCommands??[]).Where(x=>x.Id!=command.Id).Append(command).ToArray();
   Rebase(doc with{DeviceCommands=commands});list.ItemsSource=commands;list.SelectedItem=command;selection();hint.Text=T("Saved");
  }));
  panel.Children.Add(ProductionActions(preview,save,Mini("Close",w.Close)));
  if(verify){foreach(var e in DeviceGuide.All){protocol.SelectedItem=e;kind(true);if(e.Protocol!=DeviceProtocol.MidiOut)DevicePacket.Encode(read());}protocol.SelectedItem=DeviceGuide.For(DeviceProtocol.PjLinkTcp);kind(true);w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("device-presets.png",w);w.Close();}else w.ShowDialog();
 }
}
