namespace Studio.Core;

/// <summary>A service an operator can pick, so that only its stream key has to be pasted. Without a server the full address is needed.</summary>
internal sealed record StreamService(string Name,string Server,params string[] Hosts){
 internal static readonly StreamService Other=new("Other server","");
 /// <summary>Encrypted addresses that each service publishes for encoders. A service can show an account another one; that one is then pasted in full.</summary>
 internal static readonly StreamService[] All=[Other,
  new("YouTube","rtmps://a.rtmps.youtube.com/live2/","youtube.com"),
  new("Facebook","rtmps://rtmp-api.facebook.com:443/rtmp/","facebook.com")];
 internal static StreamService Of(Uri address)=>
  All.FirstOrDefault(s=>s.Hosts.Any(h=>address.IdnHost.Equals(h,StringComparison.OrdinalIgnoreCase)||address.IdnHost.EndsWith("."+h,StringComparison.OrdinalIgnoreCase)))??Other;
}

/// <summary>
/// One place a live stream goes to. The address holds the stream key. It stays in memory, for this session only, and no text made of a destination shows it.
/// </summary>
internal sealed class StreamDestination(string name,string address){
 /// <summary>Each destination has an encoder of its own and needs its own upload.</summary>
 internal const int Most=2;
 internal const int NameLength=40;
 internal const string KeyNeeded="Enter a stream key or a full RTMP or RTMPS address for each destination.";
 internal const string ServiceNeeded="Enter the full address, or choose the service that this key is for.";
 internal const string KeySpaces="A stream key has no spaces. Copy it again.";
 internal const string NameTwice="Give each destination its own name.";
 internal const string AddressTwice="Both destinations have the same address and key.";
 internal const string OnlyOne="SRT is experimental and sends to one destination only.";
 internal const string TooMany="PaxCue streams to two destinations at most.";
 internal string Name{get;}=name;
 internal string Address{get;}=address;
 internal Uri Uri=>StreamEndpoint.Parse(Address);
 public override string ToString()=>Name;

 /// <param name="typed">What the operator pasted: a stream key for the chosen service, or a full address.</param>
 internal static StreamDestination Read(StreamService service,string name,string typed,int number){
  typed=typed.Trim();
  if(typed.Length==0)throw new InvalidDataException(KeyNeeded);
  if(typed.Any(char.IsWhiteSpace))throw new InvalidDataException(KeySpaces);
  bool full=typed.Contains("://",StringComparison.Ordinal);
  if(!full&&service.Server.Length==0)throw new InvalidDataException(ServiceNeeded);
  var uri=StreamEndpoint.Parse(full?typed:service.Server+typed.TrimStart('/'));
  return new(Label(name,uri,number),uri.AbsoluteUri);
 }
 /// <summary>The operator's own name, else the service, else a number. Never the address, which could hold a key.</summary>
 internal static string Label(string name,Uri? address,int number){
  name=new string(name.Where(c=>!char.IsControl(c)).ToArray()).Trim();
  if(name.Length>NameLength)name=name[..NameLength].TrimEnd();
  if(name.Length>0)return name;
  var service=address==null?StreamService.Other:StreamService.Of(address);
  return service!=StreamService.Other?service.Name:"Stream "+number;
 }
 /// <summary>The destinations of one stream. Each needs a valid address, and none is sent the same stream twice.</summary>
 internal static StreamDestination[] Check(IReadOnlyList<StreamDestination> all){
  if(all.Count==0)throw new InvalidDataException(KeyNeeded);
  if(all.Count>Most)throw new InvalidDataException(TooMany);
  var addresses=all.Select(d=>d.Uri).ToArray();
  if(all.Count>1){
   if(addresses.Any(a=>a.Scheme=="srt"))throw new InvalidDataException(OnlyOne);
   if(addresses.Select(a=>a.AbsoluteUri).Distinct(StringComparer.Ordinal).Count()!=all.Count)throw new InvalidDataException(AddressTwice);
   if(all.Select(d=>d.Name).Distinct(StringComparer.CurrentCultureIgnoreCase).Count()!=all.Count)throw new InvalidDataException(NameTwice);
  }
  return [..all.Zip(addresses,(d,a)=>new StreamDestination(d.Name,a.AbsoluteUri))];
 }
 /// <summary>Upload that the destinations need together, in Mbps: picture and sound for each.</summary>
 internal static double Upload(StreamSettings settings,int destinations)=>(settings.VideoKbps+128)*destinations/1000d;
}

/// <summary>Where a destination stands as far as this computer knows. None of these says that viewers see a picture.</summary>
internal enum StreamState{Waiting,Connecting,Sending,Finishing,Ended,Stopped,Refused,Interrupted}
