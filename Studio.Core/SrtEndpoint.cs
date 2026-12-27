using System.Net;
namespace Studio.Core;
public static class SrtEndpoint{
 // Only bounded live caller/listener options. User secrets remain in the
 // session URL, never stored in a workspace or displayed by HostLabel.
 public static Uri Normalize(Uri uri,bool listen){
  if(uri.Scheme!="srt"||uri.Port is <1024 or >65535||uri.UserInfo.Length>0||uri.Fragment.Length>0||uri.AbsolutePath is not ("" or "/")||string.IsNullOrWhiteSpace(uri.Host))throw new InvalidDataException("SRT requires host and explicit port (1024–65535), without a path.");
  if(listen&&(!IPAddress.TryParse(uri.Host,out var ip)||!RemoteScope.AllowedBind(ip)))throw new InvalidDataException("SRT receiver must bind an explicit loopback/private IPv4 address.");
  var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var part in uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)){
   var pair=part.Split('=',2);if(pair.Length!=2)throw new InvalidDataException("Invalid SRT option");var key=Uri.UnescapeDataString(pair[0]).ToLowerInvariant();var value=Uri.UnescapeDataString(pair[1].Replace('+',' '));
   if(value.Any(char.IsControl)||!values.TryAdd(key,value)||key is not ("mode" or "latency" or "peerlatency" or "rcvlatency" or "passphrase" or "pbkeylen" or "streamid" or "enforced_encryption" or "transtype" or "listen_timeout"))throw new InvalidDataException("Unsupported or duplicate SRT option.");
  }
  string mode=listen?"listener":"caller";
  if(values.TryGetValue("mode",out var supplied)&&supplied!=mode)throw new InvalidDataException("SRT mode must match the selected caller/receiver operation.");
  values["mode"]=mode;
  foreach(string key in new[]{"latency","peerlatency","rcvlatency"})if(values.TryGetValue(key,out var v)&&(!int.TryParse(v,out int n)||n is <20000 or >5000000))throw new InvalidDataException("SRT latency must be 20,000–5,000,000 microseconds.");
  if(!values.ContainsKey("latency"))values["latency"]="120000";
  if(values.TryGetValue("transtype",out var type)&&type!="live")throw new InvalidDataException("SRT mechanism is live only.");values["transtype"]="live";
  if(values.TryGetValue("streamid",out var id)&&id.Length>512)throw new InvalidDataException("SRT stream ID too long.");
  if(values.TryGetValue("enforced_encryption",out var encryption)&&encryption!="1")throw new InvalidDataException("SRT encryption policy may not be downgraded.");values["enforced_encryption"]="1";
  if(values.TryGetValue("passphrase",out var pass)){
   if(pass.Length is <10 or >79)throw new InvalidDataException("SRT passphrase length is 10–79 characters.");
   if(values.TryGetValue("pbkeylen",out var bits)&&bits is not ("16" or "24" or "32"))throw new InvalidDataException("SRT key size must be 16, 24 or 32 bytes.");
   if(!values.ContainsKey("pbkeylen"))values["pbkeylen"]="16";
  }else if(values.ContainsKey("pbkeylen"))throw new InvalidDataException("SRT key size requires a passphrase.");
  if(values.ContainsKey("listen_timeout")&&!listen)throw new InvalidDataException("Listener timeout is only available for receive mode.");
  if(listen){if(values.TryGetValue("listen_timeout",out var t)&&(!int.TryParse(t,out int n)||n is <1000000 or >60000000))throw new InvalidDataException("Listener timeout must be 1–60 seconds in microseconds.");if(!values.ContainsKey("listen_timeout"))values["listen_timeout"]="15000000";}
  var result=new UriBuilder(uri){Query=string.Join("&",values.Select(p=>Uri.EscapeDataString(p.Key)+"="+Uri.EscapeDataString(p.Value)))};return result.Uri;
 }
 public static bool HasEncryption(Uri uri)=>uri.Query.TrimStart('?').Split('&').Any(p=>p.StartsWith("passphrase=",StringComparison.OrdinalIgnoreCase));
}
