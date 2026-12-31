using System.IO;
using System.Windows.Media;
using Studio.Core;using PresenterStudio;
public sealed record MixLevel(double Gain,bool Muted);public sealed class MediaBus:IDisposable{
 sealed class Track {
  public MediaPlayer Player=new();public bool Ready,Playing,Active=true,Video,Finished; public Guid Token;public Plane Bus;
  public string Path="",Error="";public MediaProfile Profile=null!;
  public int Played;public double Crossfade;public bool Handed,Effect;public double Fade0=1,FadeStart=-1,FadeSpan;public DirectAudioRoute? Own;public MediaMarker[] Markers=[];public HashSet<Guid> Fired=[];public double Last=-1;
 }
 readonly Dictionary<Guid,Track> video=new();readonly Dictionary<Plane,MixLevel> levels=new();Track? audio;DirectAudioRoute directRoute=new();readonly List<Track> tails=[],effects=[];static readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();DirectRouteSettings? routeSettings;
 public bool LoopVideo{get;set;}=true;
 public double Volume{get;private set;}=.75;public bool Muted{get;private set;}
 public event Action<string>? PlaybackFailure;
 void ReportFailure(Track t){
  // An effect never has transport controls for a manual retry. Release its
  // decoder now, even if Open failed before PlayEffect returned.
  if(t.Effect){effects.Remove(t);Close(t);}
  // AudioStatus may refer to a different, healthy track when a video or an effect has failed.
  PlaybackFailure?.Invoke(Path.GetFileName(t.Path)+"    "+t.Error);
  Failed?.Invoke(t.Token);
 }
 public event Action<string>? Status;public event Action<MediaMarker>? MarkerReached;public event Action<Guid>? Ended;public event Action<Guid>? Failed;public Guid OneShotVideo{get;set;}
 public static double EffectiveOut(MediaProfile profile,double length)=>Math.Min(profile.OutSeconds??length,length);
 static MediaProfile Defaults(string path,bool video)=>new(path,Loop:video);
 public MixLevel BusLevel(Plane bus)=>levels.GetValueOrDefault(bus,new MixLevel(1,false));public void SetBusLevel(Plane bus,double gain,bool mute){if(bus!=Plane.None&&!Workspace.Single(bus)||!double.IsFinite(gain))throw new InvalidDataException("Invalid audio mix level");levels[bus]=new(Math.Clamp(gain,0,1),mute);foreach(var t in Tracks().Where(t=>t.Bus==bus))SetGain(t);}void SetGain(Track t){var bus=BusLevel(t.Bus);double gain=Volume*t.Profile.Volume*bus.Gain*Envelope(t);bool mute=Muted||t.Profile.Muted||bus.Muted;t.Player.Volume=gain;t.Player.IsMuted=mute||(!t.Video&&routeSettings!=null);
#if MAC
  t.Player.Recorded=mute?0:gain;
#endif
 if(!t.Video)RouteOf(t).SetGain(gain,mute);}DirectAudioRoute RouteOf(Track t)=>t.Own??directRoute;public MixLevel? ActualGain(bool audioOnly,Guid? id){var t=SingleTrack(audioOnly,id);return t==null?null:new MixLevel(t.Player.Volume,t.Player.IsMuted);}
 public string DirectRouteStatus=>routeSettings==null?"Windows default output":routeSettings.Endpoint.Name+"    "+directRoute.Status;
 public DirectRouteSettings? DirectRoute=>routeSettings;
 public (long Packets,long Frames,long Peak) RouteStats=>(directRoute.Packets,directRoute.Frames,directRoute.Peak);
 public void ConfigureDirectOutput(DirectRouteSettings? settings){
  directRoute.Stop();foreach(var t in tails.Concat(effects).ToArray())Close(t);tails.Clear();effects.Clear();routeSettings=settings;if(audio!=null){SetGain(audio);RestartRoute(audio);}
 }
 void RestartRoute(Track t,double? at=null){
  if(t.Video||routeSettings==null)return;
  var directRoute=RouteOf(t);if(!t.Active||!t.Ready||!t.Playing){directRoute.Stop();return;}
  var span=t.Player.NaturalDuration;if(!span.HasTimeSpan){directRoute.Stop();Status?.Invoke("Dedicated route requires known clip duration; default output muted.");return;}
  double start=at??t.Player.Position.TotalSeconds,end=EffectiveOut(t.Profile,span.TimeSpan.TotalSeconds);
  if(start>=end-.005){directRoute.Stop();return;}
  try{var level=BusLevel(t.Bus);directRoute.Start(routeSettings,t.Path,Math.Max(t.Profile.InSeconds,start),end,Volume*t.Profile.Volume*level.Gain*Envelope(t),Muted||t.Profile.Muted||level.Muted,t.Profile.Speed);}
  catch{directRoute.Stop();Status?.Invoke("Dedicated audio route failed; default output muted.");}
 }
 Track Create(string path,bool isVideo,MediaProfile? profile,Guid token,Plane bus,bool effect=false){
  var t=new Track{Path=path,Video=isVideo,Token=token,Bus=bus,Effect=effect,Own=effect?new DirectAudioRoute():null,Profile=profile??Defaults(path,isVideo)};t.Markers=(t.Profile.Markers??[]).OrderBy(m=>m.At).ToArray();
  var p=t.Player;SetGain(t);
  p.MediaOpened+=(_,_)=>{
   if(!t.Active)return;
   double length=p.NaturalDuration.HasTimeSpan?p.NaturalDuration.TimeSpan.TotalSeconds:double.MaxValue;
   if(t.Profile.InSeconds>=EffectiveOut(t.Profile,length)){t.Error="Media trim is outside decoded duration";p.Stop();Status?.Invoke(t.Error);ReportFailure(t);return;}
   t.Ready=true;t.Playing=true;p.Position=TimeSpan.FromSeconds(t.Profile.InSeconds);if(t.Profile.Speed!=1)p.SpeedRatio=t.Profile.Speed;t.Last=t.Profile.InSeconds-.001;RestartRoute(t,t.Profile.InSeconds);Status?.Invoke("Playing "+System.IO.Path.GetFileName(path));
  };
  p.MediaFailed+=(_,e)=>{if(!t.Active)return;t.Error=e.ErrorException?.Message??"Media failed";t.Ready=false;t.Playing=false;if(!t.Video)RouteOf(t).Stop();Status?.Invoke("Media error: "+t.Error);ReportFailure(t);};
  p.MediaEnded+=(_,_)=>{if(t.Active&&t.Ready)End(t);};
  try{p.Open(new Uri(path));p.Play();}catch(Exception e){t.Error=e.Message;Status?.Invoke(t.Error);ReportFailure(t);}return t;
 }
 void End(Track t){if(t.Finished)return;
  t.Played++;if(t.Profile.Loop&&(!t.Video||LoopVideo)&&(t.Profile.Plays==0||t.Played<t.Profile.Plays)){
   t.Fired.Clear();t.Last=t.Profile.InSeconds-.001;t.Player.Position=TimeSpan.FromSeconds(t.Profile.InSeconds);t.Player.Play();t.Playing=true;RestartRoute(t,t.Profile.InSeconds);
  }else{t.Player.Pause();t.Playing=false;t.Finished=true;if(!t.Video)RouteOf(t).Stop();if(t.Effect){Close(t);effects.Remove(t);return;}Status?.Invoke("Media ended");if(!t.Handed)Ended?.Invoke(t.Token);if(t.Video&&t.Profile.ClearAtEnd)Cleared?.Invoke(t.Token);}
 }
 /// <summary>A clip set to clear itself has played to its end.</summary>
 public event Action<Guid>? Cleared;public MediaProfile? Profile(Guid id)=>video.TryGetValue(id,out var t)?t.Profile:null;public double Fade(Guid id)=>video.TryGetValue(id,out var t)?Envelope(t):1;
 // Fades follow the clip's own position, so pausing or seeking never leaves it stuck half way.
 double Envelope(Track t){
  double k=t.FadeStart>=0?Math.Clamp(t.Fade0*(1-(time.Elapsed.TotalSeconds-t.FadeStart)/Math.Max(.01,t.FadeSpan)),0,1):1;if(!t.Ready)return t.Profile.FadeIn>0?0:k;var p=t.Profile;if(p.FadeIn<=0&&p.FadeOut<=0)return k;double at=t.Player.Position.TotalSeconds;
  if(p.FadeIn>0&&t.Played==0)k*=Math.Clamp((at-p.InSeconds)/p.FadeIn,0,1);if(p.FadeOut>0&&(!p.Loop||p.Plays>0&&t.Played>=p.Plays-1)&&t.Player.NaturalDuration.HasTimeSpan)k*=Math.Clamp((EffectiveOut(p,t.Player.NaturalDuration.TimeSpan.TotalSeconds)-at)/p.FadeOut,0,1);return k;
 }
 bool Fades(Track t)=>t.FadeStart>=0||t.Profile.FadeIn>0||t.Profile.FadeOut>0;
 /// <summary>Plays a short sound over whatever is already playing. Up to eight at once.</summary>
 public void PlayEffect(string file,MediaProfile? profile=null){if(effects.Count>=8){Close(effects[0]);effects.RemoveAt(0);}var t=Create(file,false,(profile??Defaults(file,false)) with{Loop=false},Guid.NewGuid(),Plane.None,true);if(t.Active)effects.Add(t);}
 public void StopEffects(){foreach(var t in effects)Close(t);effects.Clear();}public int EffectCount=>effects.Count;public int TailCount=>tails.Count;
 double? Remaining(Track? t)=>t is {Ready:true,Playing:true}&&t.Player.NaturalDuration.HasTimeSpan?Math.Max(0,(EffectiveOut(t.Profile,t.Player.NaturalDuration.TimeSpan.TotalSeconds)-t.Player.Position.TotalSeconds)/t.Profile.Speed):null;
 public (double? Video,double? Audio) TimeLeft()=>(video.Values.Where(t=>!t.Finished).Select(Remaining).Where(x=>x!=null).Max(),Remaining(audio));
 void Close(Track t){if(!t.Video)RouteOf(t).Stop();t.Own?.Dispose();t.Active=false;t.Playing=false;t.Ready=false;t.Player.Close();}
 public void Sync(Snapshot s,MediaProfile[]? profiles=null){
  var selected=s.Layers.SelectMany(x=>x.Value.Elements.Where(e=>e.Type==ShapeType.Video).Select(e=>(Element:e,Bus:x.Key))).GroupBy(x=>x.Element.Id).Select(g=>g.First()).ToDictionary(x=>x.Element.Id);
  foreach(var key in video.Keys.Where(id=>!selected.ContainsKey(id)||video[id].Path!=selected[id].Element.Value).ToArray()){Close(video[key]);video.Remove(key);}
  foreach(var (id,item) in selected){var e=item.Element;if(!video.ContainsKey(id)){var profile=profiles?.FirstOrDefault(p=>string.Equals(p.Path,e.Value,StringComparison.OrdinalIgnoreCase));if(id==OneShotVideo)profile=(profile??Defaults(e.Value,true)) with{Loop=false};video[id]=Create(e.Value,true,profile,id,item.Bus);}else if(video[id].Bus!=item.Bus){video[id].Bus=item.Bus;SetGain(video[id]);}}
 }
 public MediaPlayer? Frame(Guid id)=>video.TryGetValue(id,out var v)&&v.Ready?v.Player:null;
 /// <summary>With a crossfade the song that is playing fades away under the new one.</summary>
 public void PlayAudio(string file,MediaProfile? profile=null,Guid token=default,double crossfade=0){
  if(crossfade>0&&audio is {Ready:true,Playing:true} old){if(old.Own==null&&routeSettings!=null){old.Own=directRoute;directRoute=new();}old.Handed=true;old.Fade0=1;old.FadeStart=time.Elapsed.TotalSeconds;old.FadeSpan=crossfade;tails.Add(old);audio=null;}else StopAudio();
  audio=Create(file,false,crossfade>0?(profile??Defaults(file,false)) with{FadeIn=Math.Max(crossfade,profile?.FadeIn??0)}:profile,token,Plane.None);audio.Crossfade=crossfade;} public Guid AudioToken=>audio?.Token??Guid.Empty;
 public void StopAudio(){if(audio!=null)Close(audio);audio=null;foreach(var t in tails)Close(t);tails.Clear();}
 public bool AudioReady=>audio?.Ready==true;
 public TimeSpan AudioPosition=>audio?.Player.Position??TimeSpan.Zero;
 public TimeSpan AudioDuration=>audio?.Player.NaturalDuration is {HasTimeSpan:true} d?d.TimeSpan:TimeSpan.Zero;
 public bool AudioPlaying=>audio?.Playing==true;
 /// <summary>A song is playing and can be heard. A video does not count: many backgrounds have a sound track with nothing in it.</summary>
 internal bool SongHeard{get{
  if(audio is not {Ready:true,Playing:true} song||Muted||song.Profile.Muted)return false;
  bool set=levels.TryGetValue(song.Bus,out var bus); // Not BusLevel, which makes an object at every call: this is asked with every picture.
  return !(set&&bus!.Muted)&&Volume*song.Profile.Volume*(set?bus!.Gain:1)>=.01;
 }}
 public string AudioStatus=>audio==null?"No audio":audio.Error.Length>0?audio.Error:System.IO.Path.GetFileName(audio.Path)+(routeSettings!=null?"    "+DirectRouteStatus:"");
 public bool VideoReady(Guid id)=>video.TryGetValue(id,out var t)&&t.Ready;
 public int VideoCount=>video.Count;
 IEnumerable<Track> Tracks()=>video.Values.Concat(audio==null?Array.Empty<Track>():new[]{audio}).Concat(tails).Concat(effects);
 Track[] ForTransport(bool audioOnly)=>audioOnly?(audio==null?[]:[audio]):video.Values.ToArray();
 public void TogglePause(bool audioOnly){foreach(var t in ForTransport(audioOnly)){if(!t.Ready)continue;if(t.Playing)t.Player.Pause();else t.Player.Play();t.Playing=!t.Playing;RestartRoute(t);}}
 public void Seek(bool audioOnly,int seconds){foreach(var t in ForTransport(audioOnly)){
  if(!t.Ready)continue;var p=t.Player;double length=p.NaturalDuration.HasTimeSpan?p.NaturalDuration.TimeSpan.TotalSeconds:double.MaxValue;
  double next=Math.Clamp(p.Position.TotalSeconds+seconds,t.Profile.InSeconds,EffectiveOut(t.Profile,length));
  p.Position=TimeSpan.FromSeconds(next);t.Last=next;t.Finished=false;t.Handed=false;RestartRoute(t,next);foreach(var m in t.Markers.Where(m=>m.At<=next))t.Fired.Add(m.Id);
 }}
 /// <summary>A slide's play, pause or jump step. It waits a moment for a clip that the same slide has just started, and then acts only on that clip.</summary>
 public async Task Control(string step,int seconds){
  bool sound=step.EndsWith("audio",StringComparison.Ordinal);var chosen=sound?(audio==null?[]:new[]{audio}):video.Values.Where(t=>t.Bus==Plane.Media).ToArray();
  for(int i=0;i<150&&chosen.Any(t=>t.Active&&!t.Ready);i++)await Task.Delay(20);
  foreach(var t in chosen.Where(t=>t.Active&&t.Ready)){
   if(!ReferenceEquals(t,audio)&&!video.ContainsValue(t))continue;Guid? id=sound?null:video.First(x=>ReferenceEquals(x.Value,t)).Key;
   if(step.StartsWith("Jump",StringComparison.Ordinal))SeekSingle(sound,id,seconds);else if(t.Playing!=step.StartsWith("Play",StringComparison.Ordinal))ToggleSingle(sound,id);
  }
 }
 public void Tick(){
  if(audio==null&&video.Count==0&&tails.Count==0&&effects.Count==0)return;
  for(int i=tails.Count-1;i>=0;i--){
   var tail=tails[i];
   if(tail.Finished||Envelope(tail)<=0){Close(tail);tails.RemoveAt(i);}
  }
  foreach(var t in Tracks().ToArray()){
   if(t.Active&&Fades(t))SetGain(t);if(!t.Ready||!t.Playing||!t.Active)continue;
   double p=t.Player.Position.TotalSeconds;double length=t.Player.NaturalDuration.HasTimeSpan?t.Player.NaturalDuration.TimeSpan.TotalSeconds:double.MaxValue;double end=EffectiveOut(t.Profile,length);
   // Markers are sorted once at open. A callback may replace or close this track,
   // so stop immediately if it does. No LINQ iterator or array on each 50 ms tick.
   if(t.Markers.Length>0){
    double from=t.Last,to=Math.Min(p,end);
    foreach(var marker in t.Markers){
     if(!t.Active||marker.At>to)break;
     if(marker.At>from&&t.Fired.Add(marker.Id))MarkerReached?.Invoke(marker);
    }
   }
   if(t==audio&&t.Crossfade>0&&!t.Handed&&end-p<=t.Crossfade&&end-t.Profile.InSeconds>t.Crossfade*2){t.Handed=true;Ended?.Invoke(t.Token);}
   t.Last=p;if(t.Active&&p>=end-.015&&t.Profile.OutSeconds.HasValue)End(t);
  }
 }
 Track? SingleTrack(bool audioOnly,Guid? id)=>audioOnly?audio:id.HasValue&&video.TryGetValue(id.Value,out var t)?t:null;
 internal object? PlaybackInstance(bool audioOnly,Guid? id)=>SingleTrack(audioOnly,id);
 public PresenterStudio.TransportInfo InspectSingle(bool audioOnly,Guid? id){
  var t=SingleTrack(audioOnly,id);if(t==null||!t.Ready||!t.Player.NaturalDuration.HasTimeSpan)return new(false,false,0,0,0,t?.Path??"");
  var end=EffectiveOut(t.Profile,t.Player.NaturalDuration.TimeSpan.TotalSeconds);return new(true,t.Playing,t.Profile.InSeconds,end,Math.Clamp(t.Player.Position.TotalSeconds,t.Profile.InSeconds,end),Path.GetFileName(t.Path));
 }
 public void SeekSingle(bool audioOnly,Guid? id,double seconds){var t=SingleTrack(audioOnly,id);var info=InspectSingle(audioOnly,id);if(t==null||!info.Ready||!double.IsFinite(seconds))return;var next=Math.Clamp(seconds,info.Begin,info.End);t.Player.Position=TimeSpan.FromSeconds(next);t.Last=next;t.Finished=false;t.Handed=false;RestartRoute(t,next);foreach(var m in t.Markers.Where(m=>m.At<=next))t.Fired.Add(m.Id);}
 public void SeekRelativeSingle(bool audioOnly,Guid? id,double delta){var info=InspectSingle(audioOnly,id);if(info.Ready)SeekSingle(audioOnly,id,info.Position+delta);}
 public void SeekEndSingle(bool audioOnly,Guid? id){var info=InspectSingle(audioOnly,id);if(info.Ready)SeekSingle(audioOnly,id,Math.Max(info.Begin,info.End-.15));}
 public void RestartSingle(bool audioOnly,Guid? id){var t=SingleTrack(audioOnly,id);if(t==null||!t.Ready)return;t.Player.Position=TimeSpan.FromSeconds(t.Profile.InSeconds);t.Last=t.Profile.InSeconds-.001;t.Fired.Clear();t.Finished=false;t.Handed=false;t.Played=0;t.Player.Play();t.Playing=true;RestartRoute(t,t.Profile.InSeconds);}
 public void ToggleSingle(bool audioOnly,Guid? id){var t=SingleTrack(audioOnly,id);if(t==null||!t.Ready)return;if(t.Playing){t.Player.Pause();t.Playing=false;RestartRoute(t);}else if(t.Finished)RestartSingle(audioOnly,id);else{t.Player.Play();t.Playing=true;RestartRoute(t);}}
 public void SetVolume(double value,bool mute){Volume=Math.Clamp(value,0,1);Muted=mute;foreach(var t in Tracks())SetGain(t);}
 public void Dispose(){foreach(var t in Tracks().ToArray())Close(t);video.Clear();audio=null;directRoute.Dispose();}
}
