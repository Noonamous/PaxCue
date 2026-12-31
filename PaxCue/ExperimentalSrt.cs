using System.IO;
using System.Threading;
using Studio.Core;
namespace PresenterStudio;

// SRT is an explicit manual action, never a preference or a cue permission.
// The normal endpoint parsers still enforce scheme, private binds and encryption.
internal sealed class ExperimentalSrt {
 internal const string Label="SRT (Experimental)";
 internal const string Option="Use SRT (Experimental)";
 internal const string Warning="If SRT is interrupted, the receiver may freeze on the last frame. Check picture and sound at the receiver.";
 internal const string ManualOnly="SRT is manual only. Slides and macros can start RTMP or RTMPS.";
 internal const string Disabled="SRT is off. Select Use SRT (Experimental) to review the risk.";
 internal const string Mismatch="Use an SRT address or turn off SRT.";
 internal enum Operation { Publish, Pull, Listen }

 string? address;
 readonly Operation operation;
 ExperimentalSrt(Uri endpoint,Operation action){address=endpoint.AbsoluteUri;operation=action;}

 internal static bool Supported(string[] outputs,bool selected)=>
  selected?outputs.Contains("srt"):outputs.Any(s=>s is "rtmp" or "rtmps");

 // Do not let a playlist, redirect or nested protocol opt into SRT.
 internal static string InputProtocols(Uri endpoint)=>endpoint.Scheme switch{
  "srt"=>"srt",
  "http" or "https"=>"http,https,tcp,tls,crypto",
  "rtmp" or "rtmps" or "rtsp"=>"rtmp,rtmps,rtsp,tcp,tls,rtp,udp,crypto",
  _=>throw new InvalidDataException(Mismatch)
 };

 internal static bool CueAllowed(string? url){
  // A stale grant must not be dispatched, even if its text changes case or
  // includes whitespace. Only a parsed RTMP/RTMPS endpoint can be armed.
  if(string.IsNullOrWhiteSpace(url))return false;
  try{return StreamEndpoint.Parse(url).Scheme is "rtmp" or "rtmps";}
  catch(Exception ex) when(ex is InvalidDataException or ArgumentException or FormatException){return false;}
 }

 internal static void CheckSelection(Uri endpoint,bool selected,bool arm=false){
  bool srt=endpoint.Scheme=="srt";
  if(arm&&(srt||selected))throw new InvalidDataException(ManualOnly);
  if(srt!=selected)throw new InvalidDataException(srt?Disabled:Mismatch);
 }

 // Called only after the operator accepts the warning for this exact action.
 internal static ExperimentalSrt? Confirmed(Uri endpoint,Operation action,bool selected){
  CheckSelection(endpoint,selected);
  return selected?new(endpoint,action):null;
 }

 internal static void Require(Uri endpoint,Operation action,ExperimentalSrt? approval,bool fromCue=false){
  string? reviewed=approval==null?null:Interlocked.Exchange(ref approval.address,null);
  CheckSelection(endpoint,approval!=null,fromCue);
  if(approval!=null&&(approval.operation!=action||reviewed!=endpoint.AbsoluteUri))
   throw new InvalidDataException(Disabled);
 }
}
