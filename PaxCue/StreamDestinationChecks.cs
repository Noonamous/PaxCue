using System.IO;
using Studio.Core;
namespace PresenterStudio;

/// <summary>
/// What may be entered as a destination and what is ever shown of it. No window, encoder, file or network, so the same file serves the Windows and the Mac desk.
/// </summary>
internal static class StreamDestinationChecks{
 internal static void Run(Action<bool,string> check){
  const string key="synthetic-key-0001";
  StreamService youtube=StreamService.All.Single(s=>s.Name=="YouTube"),facebook=StreamService.All.Single(s=>s.Name=="Facebook");
  void refuse(Action run,string? why,string what){
   try{run();}
   catch(InvalidDataException e){check((why==null||e.Message==why)&&!e.Message.Contains("synthetic"),what+" gives the wrong reason or shows the key");return;}
   check(false,what+" was accepted");
  }
  StreamDestination read(StreamService service,string typed,string name="",int number=1)=>StreamDestination.Read(service,name,typed,number);

  // Services: always encrypted, each known by its own hosts and by nothing that only looks like them.
  check(StreamService.All[0]==StreamService.Other&&StreamService.Other.Server.Length==0&&StreamService.All.Select(s=>s.Name).Distinct().Count()==StreamService.All.Length,"the first choice needs a full address");
  foreach(var service in StreamService.All.Skip(1)){
   var to=read(service,"  "+key+"\n");
   check(to.Uri.Scheme=="rtmps"&&to.Address==service.Server+key&&StreamService.Of(to.Uri)==service&&to.Name==service.Name,service.Name+" takes a key alone, over an encrypted connection");
   check(read(StreamService.Other,service.Server+key).Name==service.Name,service.Name+" is known by its address");
   check(read(service,"/"+key).Address==service.Server+key,"a slash before the key");
  }
  foreach(string host in new[]{"notyoutube.com","youtube.com.example.invalid","example.invalid","127.0.0.1"})
   check(StreamService.Of(new Uri("rtmps://"+host+"/live/"+key))==StreamService.Other,host+" is not a service");
  // Some keys carry a query. It has to arrive unchanged.
  const string long_="FB-"+key+"-0-Ab?s_bl=1&s_oil=2&a=Cd%2B_e";
  check(read(facebook,long_).Address==facebook.Server+long_,"a key with a query changed");
  check(read(youtube,"rtmps://b.example.invalid/live2?backup=1/"+key).Address=="rtmps://b.example.invalid/live2?backup=1/"+key,"a full address does not get the server of the chosen service");

  refuse(()=>read(youtube,"  "),StreamDestination.KeyNeeded,"an empty key");
  refuse(()=>read(youtube,"synthetic key"),StreamDestination.KeySpaces,"a key with a space");
  refuse(()=>read(StreamService.Other,key),StreamDestination.ServiceNeeded,"a key without a server");
  foreach(string address in new[]{"https://example.invalid/"+key,"file:///"+key,"rtmp://user:word@example.invalid/live/"+key,"rtmp://example.invalid","rtmps://example.invalid/live/"+key+"#x"})
   refuse(()=>read(StreamService.Other,address),null,"an address that is not RTMP or RTMPS");

  // Names: the operator's own, else the service, else a number. Never a part of the address.
  check(read(youtube,key,"  Main\tchannel\u0007 ").Name=="Mainchannel","control characters in a name");
  check(read(youtube,key,new string('n',90)).Name.Length==StreamDestination.NameLength,"a long name");
  check(read(StreamService.Other,"rtmp://127.0.0.1/live/"+key,number:2).Name=="Stream 2","a name for a server that is not known");
  var secret=read(facebook,key,"Sunday");
  check(secret.ToString()=="Sunday"&&!$"{secret}".Contains("synthetic"),"a destination as text shows its key");
  var route=new StreamRoute(secret);
  check(!$"{route}".Contains("synthetic")&&route is {Host:"rtmps://rtmp-api.facebook.com:443",Srt:false,State:StreamState.Waiting,Busy:false,Live:false,Failed:false},"a new destination has only its host");
  route.Forget();check(route.To==null&&route.SameAddress(new("Again",secret.Address))&&!route.SameAddress(read(youtube,key)),"a forgotten destination is known again, but not where it is");

  // Together: two at most, both valid, different in name and in address.
  StreamDestination one=read(youtube,key),two=read(facebook,key),srt=new("Venue","srt://127.0.0.1:9000?passphrase=synthetic-passphrase");
  check(StreamDestination.Check([one,two]) is [{Name:"YouTube"} a,{Name:"Facebook"} b]&&a.Address==one.Address&&b.Address==two.Address,"two services");
  check(StreamDestination.Check([srt]) is [{Name:"Venue"}],"one SRT destination goes on to its own consent");
  refuse(()=>StreamDestination.Check([]),StreamDestination.KeyNeeded,"no destination");
  refuse(()=>StreamDestination.Check([one,two,read(StreamService.Other,"rtmp://127.0.0.1/live/"+key)]),StreamDestination.TooMany,"a third destination");
  refuse(()=>StreamDestination.Check([one,new("Again",one.Address)]),StreamDestination.AddressTwice,"the same address twice");
  refuse(()=>StreamDestination.Check([one,new("youtube",two.Address)]),StreamDestination.NameTwice,"the same name twice");
  refuse(()=>StreamDestination.Check([one,srt]),StreamDestination.OnlyOne,"SRT beside another destination");
  refuse(()=>StreamDestination.Check([one,new("Broken","synthetic")]),null,"one invalid address");
  check(StreamDestination.Upload(new StreamSettings(),2)==6.256&&StreamDestination.Upload(new StreamSettings(),1)==3.128,"upload for picture and sound of each");
 }
}
