using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyDeviceOutput(){
  using var osc=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));using var art=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));var ross=new TcpListener(IPAddress.Loopback,0);ross.Start();
  var commands=new[]{
   new DeviceCommand(Guid.NewGuid(),"Synthetic OSC",DeviceProtocol.OscUdp,"127.0.0.1",((IPEndPoint)osc.Client.LocalEndPoint!).Port,"/presenter/test\ni:7\ns:ready"),
   new DeviceCommand(Guid.NewGuid(),"Synthetic RossTalk",DeviceProtocol.RossTalkTcp,"127.0.0.1",((IPEndPoint)ross.LocalEndpoint).Port,"TEST"),
   new DeviceCommand(Guid.NewGuid(),"Synthetic ArtDmx",DeviceProtocol.ArtDmxUdp,"127.0.0.1",((IPEndPoint)art.Client.LocalEndPoint!).Port,"0,20,128,255",4)
  };
  var previous=doc;var previousPlaylist=playlist;
  try{
   var fixture=Workspace.Demo();fixture=fixture with{DeviceCommands=commands,Library=fixture.Library.Select((p,i)=>i==0?p with{Cues=p.Cues.Select((c,j)=>j==0?c with{Actions=commands.Select(x=>new CueAction(ActionKind.SendDevice,Argument:x.Id.ToString())).ToArray()}:c).ToArray()}:p).ToArray()};
   LoadWorkspace(fixture,fixture.Playlists[0].Id);engine.Take(0);await Task.Delay(150);if(osc.Available!=0||art.Available!=0||ross.Pending())throw new InvalidOperationException("Disarmed device output sent packets");
   deviceRouter.Arm(commands);engine.Take(0);using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(5));
   var oscPacket=await osc.ReceiveAsync(deadline.Token);
   using(var client=await ross.AcceptTcpClientAsync(deadline.Token)){var buf=new byte[6];await client.GetStream().ReadExactlyAsync(buf,deadline.Token);if(!buf.SequenceEqual(DevicePacket.Encode(commands[1])))throw new InvalidDataException("Actual RossTalk packet differed");}
   var artPacket=await art.ReceiveAsync(deadline.Token);
   if(!oscPacket.Buffer.SequenceEqual(DevicePacket.Encode(commands[0]))||!artPacket.Buffer.SequenceEqual(DevicePacket.Encode(commands[2])))throw new InvalidDataException("Actual OSC/ArtDmx packet differed");
   deviceRouter.Disarm();engine.Take(0);await Task.Delay(100);if(osc.Available!=0||art.Available!=0||ross.Pending())throw new InvalidOperationException("Disarmed output replayed requests");
   return "actual cue-triggered OSC UDP, RossTalk TCP and one-shot ArtDmx loopback packets verified; disarmed no-send and no replay verified; no physical device contacted";
  }finally{deviceRouter.Disarm();ross.Stop();LoadWorkspace(previous,previousPlaylist);engine.Take(0);}
 }
}
