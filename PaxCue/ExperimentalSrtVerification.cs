using System.IO;
using Studio.Core;
using static PresenterStudio.ExperimentalSrt;
namespace PresenterStudio;

// Pure endpoint and consent checks. No file access, device, process or socket.
internal static class ExperimentalSrtChecks{
 internal static void Run(Action<bool,string> check){
  void reject(Action run,string name){
   try{run();}
   catch(InvalidDataException error){
    check(!error.Message.Contains("synthetic-")&&!error.Message.Contains("127.0.0.1"),name+" rejected privately");
    return;
   }
   check(false,name);
  }
  const string caller="SRT://127.0.0.1:9000?passphrase=synthetic-secret";
  var publish=StreamEndpoint.Parse(caller);
  var pull=NetworkVideoEndpoint.Parse(caller,false);
  var listen=NetworkVideoEndpoint.Parse("srt://127.0.0.1:9000",true);
  var normal=StreamEndpoint.Parse("rtmps://127.0.0.1/live/synthetic-key");
  var other=StreamEndpoint.Parse("srt://127.0.0.1:9001");
  var changed=StreamEndpoint.Parse("srt://127.0.0.1:9000?passphrase=synthetic-changed");

  foreach(string scheme in new[]{"rtmp","rtmps"}){
   var url=scheme+"://127.0.0.1/live/synthetic-key";
   var dest=StreamEndpoint.Parse(url);
   CheckSelection(dest,false,arm:true);
   check(CueAllowed(url)&&Confirmed(dest,Operation.Publish,false)==null,"ordinary manual and armed "+scheme);
   Require(dest,Operation.Publish,null,fromCue:true);
   Require(dest,Operation.Publish,null);
   reject(()=>CheckSelection(dest,true),"SRT selection cannot switch to "+scheme);
   reject(()=>Require(dest,Operation.Publish,Confirmed(publish,Operation.Publish,true)),"grant cannot fall back to "+scheme);
  }
  foreach(string? stale in new[]{caller,publish.AbsoluteUri,"  sRt://127.0.0.1:9000  ","rtsp://127.0.0.1/video","invalid","",null})
   check(!CueAllowed(stale),"missing, stale and unsupported cue destinations fail closed");
  reject(()=>CheckSelection(publish,true,arm:true),"no SRT arming");
  reject(()=>CheckSelection(publish,false,arm:true),"no legacy SRT arming");
  reject(()=>Confirmed(publish,Operation.Publish,false),"a stored SRT URL is not a grant");
  reject(()=>Confirmed(normal,Operation.Publish,true),"no protocol substitution");

  foreach(var (uri,op) in new[]{(publish,Operation.Publish),(pull,Operation.Pull),(listen,Operation.Listen)}){
   reject(()=>Require(uri,op,null),"explicit opt-in required for "+op);
   reject(()=>Require(uri,op,Confirmed(uri,op,true),fromCue:true),"even a manually approved SRT action cannot be queued");
   var approval=Confirmed(uri,op,true);
   var reparsed=op==Operation.Publish?StreamEndpoint.Parse(uri.AbsoluteUri):
    NetworkVideoEndpoint.Parse(uri.AbsoluteUri,op==Operation.Listen);
   Require(reparsed,op,approval);
   check(approval!=null,"confirmed "+op+" works for the reviewed destination");
   reject(()=>Require(uri,op,approval),"single-use "+op);
   var wrongAction=Confirmed(uri,op,true);
   reject(()=>Require(uri,op==Operation.Publish?Operation.Pull:Operation.Publish,wrongAction),"wrong action "+op);
   reject(()=>Require(uri,op,wrongAction),"failed action consumes approval");
   check(InputProtocols(uri)=="srt","SRT input has no fallback");
  }
  foreach(string url in new[]{caller+"&streamid=synthetic%2Bopaque%20value",caller+"&latency=400000"}){
   var clean=StreamEndpoint.Parse(url);
   var approval=Confirmed(clean,Operation.Publish,true);
   Require(StreamEndpoint.Parse(clean.AbsoluteUri),Operation.Publish,approval);
   check(!StreamEndpoint.HostLabel(clean).Contains("synthetic"),"normalized SRT options stay private after revalidation");
  }
  foreach(var different in new[]{other,changed}){
   var approval=Confirmed(publish,Operation.Publish,true);
   reject(()=>Require(different,Operation.Publish,approval),"permission bound to address and options");
   reject(()=>Require(publish,Operation.Publish,approval),"mismatch consumes approval");
  }
  foreach(string address in new[]{"rtmp://127.0.0.1/live/a","rtmps://127.0.0.1/live/a","rtsp://127.0.0.1/feed","https://127.0.0.1/live.m3u8","http://127.0.0.1/live.m3u8"}){
   var input=NetworkVideoEndpoint.Parse(address,false);
   Require(input,Operation.Pull,null);
   check(!InputProtocols(input).Split(',').Contains("srt"),"no nested SRT or redirect from "+input.Scheme);
  }
  Require(NetworkVideoEndpoint.Parse("rtmp://127.0.0.1:1935/live/a",true),Operation.Listen,null);
  check(SrtEndpoint.HasEncryption(publish)&&publish.Query.Contains("enforced_encryption=1")&&!StreamEndpoint.HostLabel(publish).Contains("synthetic"),"encryption and host-only confirmation");
  reject(()=>StreamEndpoint.Parse(caller+"&enforced_encryption=0"),"no encryption downgrade");
  reject(()=>NetworkVideoEndpoint.Parse("srt://0.0.0.0:9000",true),"no wildcard bind");
  reject(()=>NetworkVideoEndpoint.Parse("srt://203.0.113.4:9000",true),"no public bind");
  reject(()=>NetworkVideoEndpoint.Parse(caller+"&mode=listener",false),"no caller to listener change");
  check(Supported(["rtmp"],false)&&Supported(["rtmps"],false)&&!Supported(["srt"],false),"default requires ordinary output support");
  check(!Supported(["rtmp","rtmps"],true)&&Supported(["srt"],true),"experimental mode requires SRT support");
  check(!Supported([],false)&&!Supported([],true),"no available encoder protocols");
  check(Warning.Contains("last frame")&&Label.Contains("Experimental"),"explicit receiver risk and status");
 }
}
