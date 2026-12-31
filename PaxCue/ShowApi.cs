using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// Answers the published ProPresenter network commands from this app's own show. Reading never changes anything.
// Actions go through the same methods the buttons use, so black, manual takes and editing permission behave the same.
public partial class MainWindow{
 ShowApiServer? showApi;
 async Task<ApiResult> HandleShowApi(ApiRequest r,System.Threading.CancellationToken cancel)=>await Dispatcher.InvokeAsync(()=>{
  cancel.ThrowIfCancellationRequested();if(r.Path is ["version"])return ApiResult.Json(new{name=Environment.MachineName,platform="win",os_version=Environment.OSVersion.Version.ToString(),host_description="PaxCue",api_version="v1"});
  if(r.Path.Length<2||r.Path[0]!="v1")return ApiResult.Missing;var p=r.Path[1..];
  try{if(r.Method=="GET"&&ApiRead(p,r.Query) is ApiResult found)return found;if(r.ReadOnly)return ApiResult.Missing;return ApiAct(r.Method,p,r.Body)??ApiResult.Missing;}
  catch(Exception e) when(e is InvalidOperationException or InvalidDataException or IOException or ArgumentException or FormatException or KeyNotFoundException){state.Text="Network command refused: "+e.Message;return ApiResult.Bad;}
 },DispatcherPriority.Normal,cancel).Task;

 // Looks, macros and layouts are known by name here. Their id is worked out from the name, so it stays the same between runs.
 static Guid NameId(string kind,string name)=>new(SHA256.HashData(Encoding.UTF8.GetBytes("presenter-studio/"+kind+"/"+name)).AsSpan(0,16));
 static object Ref(Guid id,string name,int index)=>new{uuid=id.ToString(),name,index};
 static object? Tint(string? hex){if(string.IsNullOrWhiteSpace(hex))return null;try{var c=(Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);double f(byte b)=>Math.Round(b/255.0,4);return new{red=f(c.R),green=f(c.G),blue=f(c.B),alpha=f(c.A)};}catch(FormatException){return null;}}
 static string? Hex(JsonElement? e){if(e is not {ValueKind:JsonValueKind.Object} o)return null;int f(string n)=>(int)Math.Round(255*Math.Clamp(o.GetProperty(n).GetDouble(),0,1));return $"#{f("red"):X2}{f("green"):X2}{f("blue"):X2}";}
 /// <summary>By id, then by name, then by position.</summary>
 static int Where<T>(IReadOnlyList<T> list,string key,Func<T,Guid> id,Func<T,string> name){int at=-1;if(Guid.TryParse(key,out var g))at=list.ToList().FindIndex(x=>id(x)==g);if(at<0)at=list.ToList().FindIndex(x=>string.Equals(name(x),key,StringComparison.OrdinalIgnoreCase));return at>=0?at:int.TryParse(key,out int i)&&i>=0&&i<list.Count?i:-1;}
 static string Words(Scene s)=>string.Join("\n",s.Elements.Where(PublicCueWords).Select(e=>e.Value));
 static string Clock(double seconds){bool minus=seconds<0;long s=(long)Math.Abs(seconds);return $"{(minus?"-":"")}{s/3600:00}:{s/60%60:00}:{s%60:00}";}
 string[] ApiLayouts=>StageLayouts.Names(doc);
 (Guid Id,string Name,string[] Paths,bool Audio)[] ApiMedia(bool audio)=>[(NameId("media","All "+audio),audio?"All audio":"All media",[..(doc.MediaPaths??[]).Where(x=>MediaPlaylistRun.IsAudio(x)==audio)],audio),..(doc.MediaPlaylists??[]).Where(m=>m.Audio==audio).Select(m=>(m.Id,m.Name,m.Items.Select(i=>i.Path).ToArray(),audio))];
 Occurrence[] SlidesOf(Presentation p,Occurrence? near=null){
  if(near!=null&&near.Presentation==p.Id){var same=engine.Sequence.Where(o=>o.Entry==near.Entry).ToArray();if(same.Length>0)return same;}
  int entry=engine.Sequence.ToList().FindIndex(o=>o.Presentation==p.Id);if(entry>=0){var id=engine.Sequence[entry].Entry;return engine.Sequence.Where(o=>o.Entry==id).ToArray();}
  return Rundown.Expand(doc,new Playlist(p.Id,p.Title,[new Entry(p.Id,p.Id,p.Arrangements.FirstOrDefault()?.Id)]));
 }
 Occurrence? Showing(bool announcement){var s=engine.State;return s.Layers.ContainsKey(announcement?Plane.Announcement:Plane.Slide)?announcement?s.AnnouncementCurrent:s.Current:null;}
 Entry? FocusedEntry=>(setList.SelectedItem as SetRow)?.Entry;
 Presentation? FocusedSong=>FocusedEntry is Entry e?doc.Library.FirstOrDefault(p=>p.Id==e.PresentationId):Selected;
 Occurrence[] FocusedSlides(){if(FocusedEntry is Entry e){var run=engine.Sequence.Where(o=>o.Entry==e.Id).ToArray();if(run.Length>0)return run;}return FocusedSong is Presentation p?SlidesOf(p):[];}
 object SongId(Presentation p)=>Ref(p.Id,p.Title,Array.FindIndex(doc.Library,x=>x.Id==p.Id));
 Presentation? SongAt(string key){int i=Where(doc.Library,key,x=>x.Id,x=>x.Title);return i<0?null:doc.Library[i];}
 object Describe(Presentation p,Occurrence[] slides){
  var groups=new List<object>();for(int i=0;i<slides.Length;){int start=i;while(i<slides.Length&&slides[i].GroupIndex==slides[start].GroupIndex)i++;groups.Add(new{name=slides[start].Section,color=Tint(slides[start].Color),slides=slides[start..i].Select(o=>new{enabled=!o.Cue.Disabled,notes=o.Cue.Notes,text=Words(o.Cue.Visual),label=o.Cue.Name,color=Tint(o.Cue.Color),size=new{width=1920,height=1080}}).ToArray()});}
  return new{id=SongId(p),groups,has_timeline=false,presentation_path="",destination=p.Destination==Plane.Announcement?"announcements":"presentation"};
 }
 object TimerConfig(NamedTimer t,int i)=>t.Mode switch{
  NamedTimerMode.CountUp=>new{id=Ref(t.Id,t.Name,i),allows_overrun=t.Overrun,elapsed=new{start_time=0,end_time=(int?)null}},
  NamedTimerMode.UntilLocalTime=>new{id=Ref(t.Id,t.Name,i),allows_overrun=t.Overrun,count_down_to_time=new{time_of_day=(int)TimeSpan.Parse(t.TargetTime,System.Globalization.CultureInfo.InvariantCulture).TotalSeconds,period="24_hour"}},
  _=>(object)new{id=Ref(t.Id,t.Name,i),allows_overrun=t.Overrun,countdown=new{duration=t.Seconds}}};
 object TimerNow(NamedTimer t,int i){
  var now=DateTimeOffset.UtcNow;var run=(engine.State.NamedTimerStates??[]).FirstOrDefault(x=>x.Id==t.Id);if(run==null)return new{id=Ref(t.Id,t.Name,i),time=Clock(t.Mode==NamedTimerMode.Countdown?t.Seconds:0),state="stopped"};
  double v=run.Value(now);bool past=run.Mode!=NamedTimerMode.CountUp&&v<0,end=run.Mode!=NamedTimerMode.CountUp&&v==0;return new{id=Ref(t.Id,t.Name,i),time=run.Format(now),state=past?run.Running?"overrunning":"overran":end?"complete":run.Running?"running":"stopped"};
 }
 static NamedTimer ReadTimer(JsonElement? body,Guid id,NamedTimer? was){
  if(body is not {ValueKind:JsonValueKind.Object} b)throw new InvalidDataException("A timer is needed");JsonElement? part(JsonElement e,string n)=>e.TryGetProperty(n,out var v)&&v.ValueKind!=JsonValueKind.Null?v:null;
  var name=part(b,"name")?.GetString()??(part(b,"id") is JsonElement i&&i.ValueKind==JsonValueKind.Object?part(i,"name")?.GetString():null)??was?.Name??"Timer";bool over=part(b,"allows_overrun")?.GetBoolean()??was?.Overrun??false;var t=(was??new NamedTimer(id,name,NamedTimerMode.Countdown)) with{Id=id,Name=name,Overrun=over};
  if(part(b,"countdown") is JsonElement c)t=t with{Mode=NamedTimerMode.Countdown,Seconds=c.GetProperty("duration").GetInt32()};
  else if(part(b,"count_down_to_time") is JsonElement d){int at=d.GetProperty("time_of_day").GetInt32();var period=part(d,"period")?.GetString()??"24_hour";if(period=="pm"&&at<43200)at+=43200;if(period=="am"&&at>=43200)at-=43200;t=t with{Mode=NamedTimerMode.UntilLocalTime,TargetTime=TimeSpan.FromSeconds(at).ToString(@"hh\:mm")};}
  else if(part(b,"elapsed") is not null)t=t with{Mode=NamedTimerMode.CountUp};else if(was==null)throw new InvalidDataException("Unknown timer type");
  if(!t.Valid)throw new InvalidDataException("Invalid timer");return t;
 }
 object MacroInfo(Macro m)=>new{id=Ref(NameId("macro",m.Name),m.Name,Array.IndexOf(doc.Macros,m)),color=Tint(m.Color??"#4F6FA8"),image_type="macro",actions=m.Actions.Select(a=>new{type=a.Kind switch{ActionKind.SetLook=>"audience_look",ActionKind.SetStage=>"stage_layout",ActionKind.ClearPlanes=>"clear",ActionKind.ClearProfile=>"clear_group",ActionKind.SetStageMessage=>"message",ActionKind.ShowOverlay or ActionKind.HideOverlay=>(doc.Overlays??[]).FirstOrDefault(o=>o.Id.ToString()==a.Argument)?.Layer==Plane.Message?"message":"prop",ActionKind.SendDevice=>"communication",ActionKind.SetMask=>"mask",ActionKind.MuteInput or ActionKind.UnmuteInput=>"audio_input",ActionKind.StartMediaPlaylist or ActionKind.StopMediaPlaylist=>"media_bin_playlist",ActionKind.StartRecording or ActionKind.StopRecording or ActionKind.StartStream or ActionKind.StopStream=>"capture",ActionKind.SetPlane=>"media",ActionKind.StartTimer or ActionKind.StopTimer or ActionKind.AdjustTimer or ActionKind.StartNamedTimer or ActionKind.PauseNamedTimer or ActionKind.ResumeNamedTimer or ActionKind.ResetNamedTimer or ActionKind.StopNamedTimer or ActionKind.StopAllTimers=>"timer",_=>"unknown"}}).ToArray()};
 OverlayTemplate[] Overlay(Plane layer)=>(doc.Overlays??[]).Where(o=>o.Layer==layer&&!o.ClearToLogo).ToArray();
 bool Up(Guid id)=>(engine.State.ActiveOverlays??[]).Any(o=>o.Id==id);
 object PropInfo(OverlayTemplate o,int i)=>new{id=Ref(o.Id,o.Name,i),is_active=Up(o.Id),auto_clear_enabled=o.AutoClearSeconds>0,auto_clear_duration=o.AutoClearSeconds};
 object MessageInfo(OverlayTemplate o,int i)=>new{id=Ref(o.Id,o.Name,i),message=Words(o.Visual).Replace("[[","{").Replace("]]","}"),tokens=MessageFields.Names(o.Visual).Select(n=>new{name=n,text=new{text=""}}).ToArray(),theme=(object?)null,visible_on_network=true,is_active=Up(o.Id)};
 object LookInfo(string name,Plane planes,LookRoute[]? routes,int index)=>new{id=Ref(NameId("look",name),name,index),screens=(doc.Displays??[]).Where(d=>!d.Stage).Select(d=>{var route=(routes??[]).FirstOrDefault(r=>r.DisplayId==d.Id);var on=route?.Planes??planes;return new{video_input=on.HasFlag(Plane.Input),media=on.HasFlag(Plane.Media),slide=on.HasFlag(Plane.Slide),props=on.HasFlag(Plane.Prop),messages=on.HasFlag(Plane.Message),announcements=on.HasFlag(Plane.Announcement),presentation=route?.Theme?.Name,mask=route?.Mask==null?null:NameId("mask",route.Mask.Name).ToString()};}).ToArray()};
 object ClearInfo(ClearProfile c,int i){var layers=new List<string>();if(c.StopAudio){layers.Add("music");layers.Add("audio_effects");}foreach(var (p,n) in new[]{(Plane.Prop,"props"),(Plane.Message,"messages"),(Plane.Announcement,"announcements"),(Plane.Slide,"presentation"),(Plane.Media,"presentation_media"),(Plane.Input,"video_input")})if(c.Layers.HasFlag(p))layers.Add(n);return new{id=Ref(c.Id,c.Name,i),layers,icon="All",tint=Tint("#FFFFFF"),stop_timeline_announcements=c.StopAutomation,stop_timeline_presentation=c.StopAutomation,clear_next_presentation=c.ClearStageNext};}
 object PlaylistInfo(Playlist p)=>new{id=Ref(p.Id,p.Name,Array.FindIndex(doc.Playlists,x=>x.Id==p.Id)),type="playlist"};
 object[] PlanItems(Playlist p)=>ServicePlanner.Lines(p).Select((l,i)=>{var song=l.Entry==null?null:doc.Library.FirstOrDefault(x=>x.Id==l.Entry.PresentationId);return (object)new{id=Ref(l.Id,l.Header?.Name??l.Slot?.Name??song?.Title??"",i),type=l.Header!=null?"header":l.Slot!=null?"placeholder":"presentation",is_hidden=false,is_pco=false,header_color=Tint(l.Header?.Color),duration=l.Entry?.PlannedSeconds,presentation_info=song==null?null:new{presentation_uuid=song.Id.ToString(),arrangement_name=song.Arrangements.FirstOrDefault(a=>a.Id==l.Entry!.ArrangementId)?.Name??""},target_uuid=song?.Id.ToString()};}).ToArray();
 int PlaylistAt(string key){int i=Where(doc.Playlists,key,p=>p.Id,p=>p.Name);if(i>=0)return i;var cut=key.LastIndexOf('/');return cut<0?-1:Array.FindIndex(doc.Playlists,p=>string.Equals(p.Folder+"/"+p.Name,key,StringComparison.OrdinalIgnoreCase));}
 void OpenForNetwork(Guid id){if(playlist==id&&!browsing)return;playlist=id;engine.LoadDraft(doc,id);browsing=false;Refresh();}
 (bool Audio,Guid? Clip)? Carrier(string layer){Guid? on(params Plane[] planes)=>planes.Select(p=>engine.State.Layers.GetValueOrDefault(p)?.Elements.FirstOrDefault(e=>e.Type==ShapeType.Video)?.Id).FirstOrDefault(x=>x!=null);return layer switch{"audio"=>(true,null),"presentation"=>(false,on(Plane.Media,Plane.Slide)),"announcement"=>(false,on(Plane.Announcement)),_=>null};}
 static ApiResult Shot(Scene scene,IReadOnlyDictionary<string,string> q){int w=q.TryGetValue("quality",out var v)&&int.TryParse(v,out int n)?Math.Clamp(n,32,1920):400;return new(200,Picture:ReviewPack.Encode(ReviewPack.Thumbnail(scene,w,Math.Max(18,w*9/16)),q.GetValueOrDefault("thumbnail_type")=="png"));}

 ApiResult? ApiRead(string[] p,IReadOnlyDictionary<string,string> q){
  ApiResult J(object? x)=>ApiResult.Json(x);var s=engine.State;
  object? where(Occurrence? o){if(o==null||doc.Library.FirstOrDefault(x=>x.Id==o.Presentation) is not Presentation song)return null;int at=Array.FindIndex(SlidesOf(song,o),x=>Destinations.Same(x,o));return at<0?null:new{index=at,presentation_id=SongId(song)};}
  object? active(Occurrence? o)=>o!=null&&doc.Library.FirstOrDefault(x=>x.Id==o.Presentation) is Presentation song?Describe(song,SlidesOf(song,o)):null;
  object spoken(Occurrence? o)=>new{text=o==null?"":Words(o.Cue.Visual),notes=o?.Cue.Notes??"",uuid=o?.CueId.ToString()??""};
  object? place(Occurrence? o){var list=o==null?null:doc.Playlists.FirstOrDefault(x=>x.Entries.Any(e=>e.Id==o.Entry));return list==null?null:new{playlist=Ref(list.Id,list.Name,Array.IndexOf(doc.Playlists,list)),item=Ref(o!.Entry,o.Title,Array.FindIndex(ServicePlanner.Lines(list),l=>l.Id==o.Entry))};}
  var none=new{playlist=(object?)null,item=(object?)null};
  switch(p){
   case ["status","layers"]:return J(new{video_input=s.Layers.ContainsKey(Plane.Input),media=s.Layers.ContainsKey(Plane.Media),slide=s.Layers.ContainsKey(Plane.Slide),announcements=s.Layers.ContainsKey(Plane.Announcement),props=s.Layers.ContainsKey(Plane.Prop),messages=s.Layers.ContainsKey(Plane.Message),audio=media.AudioPlaying});
   case ["status","slide"]:return J(new{current=spoken(Showing(false)),next=spoken(s.Next)});
   case ["status","screens"]:return J((doc.Displays??[]).Select((d,i)=>new{id=Ref(d.Id,d.Name,i),size=new{width=1920,height=1080},screen_type=d.Stage?"stage":"audience"}).ToArray());
   case ["status","stage_screens"]:return J(outputs.Values.Any(o=>o.IsStage&&!o.Off));
   case ["status","audience_screens"]:return J(outputs.Values.Any(o=>!o.IsStage&&!o.Off));
   case ["presentation","active"]or["presentation","current"]:return J(new{presentation=active(Showing(false))});
   case ["announcement","active"]:return J(new{announcement=active(Showing(true))});
   case ["presentation","slide_index"]:return J(new{presentation_index=where(Showing(false))});
   case ["announcement","slide_index"]:return J(new{announcement_index=where(Showing(true))});
   case ["presentation","focused"]:return J(FocusedSong is Presentation f?SongId(f):null);
   case ["presentation" or "announcement","active" or "focused","timeline"]:return J(new{is_running=runner?.Phase==RunPhase.Running,current_time=Math.Round(runner?.Position??0,2)});
   case ["presentation","chord_chart","updates"]:return J("change "+(s.TakeSerial+s.ReviseSerial));
   case ["presentation",var id,"thumbnail",var at]:{if(SongAt(id) is not Presentation song||!int.TryParse(at,out int i))return ApiResult.Missing;var run=SlidesOf(song,Showing(false));return i>=0&&i<run.Length?Shot(run[i].Cue.Visual,q):ApiResult.Missing;}
   case ["presentation",var id]:return SongAt(id) is Presentation one?J(new{presentation=Describe(one,SlidesOf(one,Showing(false)))}):null;
   case ["groups"]or["global_groups"]:return J((doc.GroupPresets??GroupPreset.Defaults).Select((g,i)=>new{id=Ref(NameId("group",g.Name),g.Name,i),color=Tint(g.Color)}).ToArray());
   case ["libraries"]:return J(ApiLibraries().Select((l,i)=>Ref(l.Id,l.Name,i)).ToArray());
   case ["library",var id]:{var all=ApiLibraries();int i=Where(all,id,x=>x.Id,x=>x.Name);return i<0?null:J(new{updateType="all",items=all[i].Presentations.Select(x=>doc.Library.FirstOrDefault(d=>d.Id==x)).Where(x=>x!=null).Select((x,n)=>Ref(x!.Id,x.Title,n)).ToArray()});}
   case ["looks"]:return J(doc.Looks.Select((l,i)=>LookInfo(l.Name,l.Planes,l.Routes,i)).ToArray());
   case ["look","current"]:return J(LookInfo(s.Look,s.LookMask,s.LookRoutes,Math.Max(0,Array.FindIndex(doc.Looks,l=>l.Name==s.Look))));
   case ["look",var id]:{int i=Where(doc.Looks,id,x=>NameId("look",x.Name),x=>x.Name);return i<0?null:J(LookInfo(doc.Looks[i].Name,doc.Looks[i].Planes,doc.Looks[i].Routes,i));}
   case ["macros"]:return J(doc.Macros.Select(MacroInfo).ToArray());
   case ["macro",var id]:{int i=Where(doc.Macros,id,x=>NameId("macro",x.Name),x=>x.Name);return i<0?null:J(MacroInfo(doc.Macros[i]));}
   case ["macro_collections"]:return J(new{collections=MacroSets().Select((c,i)=>new{id=Ref(NameId("macros",c.Key),c.Key,i),macros=c.Select(MacroInfo).ToArray()}).ToArray()});
   case ["macro_collection",var id]:{var all=MacroSets();int i=Where(all,id,x=>NameId("macros",x.Key),x=>x.Key);return i<0?null:J(new{id=Ref(NameId("macros",all[i].Key),all[i].Key,i),macros=all[i].Select(MacroInfo).ToArray()});}
   case ["masks"]:return J((doc.Masks??[]).Select((m,i)=>new{id=Ref(NameId("mask",m.Name),m.Name,i)}).ToArray());
   case ["mask",var id,..]:{var all=doc.Masks??[];int i=Where(all,id,x=>NameId("mask",x.Name),x=>x.Name);return i<0?null:p.Length==2?J(new{id=Ref(NameId("mask",all[i].Name),all[i].Name,i)}):p is [_,_,"thumbnail"]?Shot(all[i].Layout,q):null;}
   case ["themes"]:return J((doc.Themes??[]).Select((t,i)=>new{id=Ref(NameId("theme",t.Name),t.Name,i),slides=(t.Slides??[]).Select((x,n)=>new{id=Ref(NameId("theme",t.Name+"/"+x.Name),x.Name,n),size=new{width=1920,height=1080}}).ToArray()}).ToArray());
   case ["props"]:return J(Overlay(Plane.Prop).Select(PropInfo).ToArray());
   case ["prop",var id,..] when p.Length==2||p is [_,_,"thumbnail"]:{var all=Overlay(Plane.Prop);int i=Where(all,id,x=>x.Id,x=>x.Name);return i<0?null:p.Length==2?J(PropInfo(all[i],i)):Shot(all[i].Visual,q);}
   case ["prop_collections"]:{var all=Overlay(Plane.Prop);return J(new{collections=all.GroupBy(o=>o.Collection??"").Select((c,i)=>new{id=Ref(NameId("props",c.Key),c.Key==""?"Props":c.Key,i),props=c.Select(o=>PropInfo(o,Array.IndexOf(all,o))).ToArray(),single_prop_enabled=doc.SingleProp}).ToArray()});}
   case ["messages"]:return J(Overlay(Plane.Message).Select(MessageInfo).ToArray());
   case ["message",var id]:{var all=Overlay(Plane.Message);int i=Where(all,id,x=>x.Id,x=>x.Name);return i<0?null:J(MessageInfo(all[i],i));}
   case ["timers"]:return J((doc.NamedTimers??[]).Select(TimerConfig).ToArray());
   case ["timers","current"]:return J((doc.NamedTimers??[]).Select(TimerNow).ToArray());
   case ["timer","system_time"]:return J(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
   case ["timer","video_countdown"]:return J(Clock(Math.Ceiling(media.TimeLeft().Video??0)));
   case ["timer",var id]:{var all=doc.NamedTimers??[];int i=Where(all,id,x=>x.Id,x=>x.Name);return i<0?null:J(TimerConfig(all[i],i));}
   case ["clear","groups"]:return J((doc.ClearProfiles??[]).Select(ClearInfo).ToArray());
   case ["clear","group",var id]:{var all=doc.ClearProfiles??[];int i=Where(all,id,x=>x.Id,x=>x.Name);return i<0?null:J(ClearInfo(all[i],i));}
   case ["stage","message"]:return J(s.StageMessage);
   case ["stage","screens"]:return J(Stages().Select((d,i)=>Ref(d.Id,d.Name,i)).ToArray());
   case ["stage","layouts"]:return J(ApiLayouts.Select((l,i)=>new{id=Ref(NameId("layout",l),l,i)}).ToArray());
   case ["stage","layout_map"]:return J(Stages().Select((d,i)=>new{screen=Ref(d.Id,d.Name,i),layout=LayoutOf(d)}).ToArray());
   case ["stage","screen",var id,"layout"]:{var all=Stages();int i=Where(all,id,x=>x.Id,x=>x.Name);return i<0?null:J(LayoutOf(all[i]));}
   case ["stage","layout",var id,"thumbnail"]:{var t=(doc.StageTemplates??[]).FirstOrDefault(x=>NameId("layout",x.Name).ToString()==id||string.Equals(x.Name,id,StringComparison.OrdinalIgnoreCase));return t==null?null:Shot(t.Layout,q);}
   case ["capture","status"]:{
    bool recording=recorder!=null&&!RecordingInterrupted,streaming=StreamSending;
    bool busy=recording||streaming;
    return J(new{status=busy?"active":"inactive",capture_time=busy?Clock((recording?RecordingTime:streamClock.Elapsed).TotalSeconds):"00:00:00",status_description=recording?"Recording":streaming?"Streaming":""});
   }
   case ["video_inputs"]:return J(Array.Empty<object>());
   case ["playlists"]:return J(doc.Playlists.Where(x=>x.Folder is null or "").Select(PlaylistInfo).Concat(doc.Playlists.Where(x=>x.Folder is {Length:>0}).GroupBy(x=>x.Folder).Select((g,i)=>(object)new{id=Ref(NameId("folder",g.Key),g.Key,i),type="group",playlists=g.Select(PlaylistInfo).ToArray()})).ToArray());
   case ["playlist","focused"]:{var list=doc.Playlists.First(x=>x.Id==playlist);var e=FocusedEntry;return J(new{playlist=Ref(list.Id,list.Name,Array.IndexOf(doc.Playlists,list)),item=e==null?null:Ref(e.Id,doc.Library.FirstOrDefault(x=>x.Id==e.PresentationId)?.Title??"",Array.FindIndex(ServicePlanner.Lines(list),l=>l.Id==e.Id))});}
   case ["playlist","active"]:return J(new{presentation=place(Showing(false))??none,announcements=place(Showing(true))??none});
   case ["playlist",var id,"updates"]:{int i=PlaylistAt(id);return i<0?null:J("change "+Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc.Playlists[i])))[..12]);}
   case ["playlist",var id,var item,"thumbnail",var cue]:{int i=PlaylistAt(id);if(i<0||!int.TryParse(item,out int n)||!int.TryParse(cue,out int cueAt))return ApiResult.Missing;var lines=ServicePlanner.Lines(doc.Playlists[i]);if(n<0||n>=lines.Length||lines[n].Entry is not Entry e)return ApiResult.Missing;var run=Rundown.Expand(doc,doc.Playlists[i]).Where(o=>o.Entry==e.Id).ToArray();return cueAt>=0&&cueAt<run.Length?Shot(run[cueAt].Cue.Visual,q):ApiResult.Missing;}
   case ["playlist",var id]:{int i=PlaylistAt(id);return i<0?null:J(new{id=Ref(doc.Playlists[i].Id,doc.Playlists[i].Name,i),items=PlanItems(doc.Playlists[i])});}
   case ["media" or "audio","playlists"]:return J(ApiMedia(p[0]=="audio").Select((m,i)=>new{id=Ref(m.Id,m.Name,i),type="playlist",children=Array.Empty<object>()}).ToArray());
   case ["media" or "audio","playlist","active"]:{var run=p[0]=="audio"?audioDeck:visualDeck;var all=ApiMedia(p[0]=="audio");return J(!run.Running?none:new{playlist=(object?)Ref(run.Playlist!.Id,run.Playlist.Name,Array.FindIndex(all,x=>x.Id==run.Playlist.Id)),item=(object?)Ref(NameId("file",run.Item!.Path),Path.GetFileNameWithoutExtension(run.Item.Path),run.Index)});}
   case ["media" or "audio","playlist",var id]:{var all=ApiMedia(p[0]=="audio");int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return null;int from=q.TryGetValue("start",out var v)&&int.TryParse(v,out int n)?Math.Max(0,n):0;return J(new{id=Ref(all[i].Id,all[i].Name,i),items=all[i].Paths.Select((f,x)=>new{id=Ref(NameId("file",f),Path.GetFileNameWithoutExtension(f),x),type=MediaPlaylistRun.IsAudio(f)?"audio":MediaPlaylistRun.IsImage(f)?"image":"video",artist="",duration=0}).Skip(from).Take(100).ToArray()});}
   case ["media",var id,"thumbnail"]:{var file=(doc.MediaPaths??[]).Concat((doc.MediaPlaylists??[]).SelectMany(m=>m.Items.Select(i=>i.Path))).FirstOrDefault(f=>NameId("file",f).ToString()==id);if(file==null||MediaThumb(file) is not BitmapSource bmp)return ApiResult.Missing;return new(200,Picture:ReviewPack.Encode(bmp,true));}
   case ["transport",var layer,"time"]:return Carrier(layer) is {} on?J(Math.Round(media.InspectSingle(on.Audio,on.Clip).Position,2)):null;
   case ["transport",var layer,"current"]:{if(Carrier(layer) is not var (a,c))return null;var i=a||c!=null?media.InspectSingle(a,c):new(false,false,0,0,0,"");return J(new{is_playing=i.Playing,uuid=i.Name==""?"":NameId("clip",i.Name).ToString(),name=Path.GetFileNameWithoutExtension(i.Name),artist="",audio_only=a,duration=Math.Round(i.End-i.Begin,2)});}
   case ["transport","presentation" or "announcement","auto_advance"]:return J(autoFollow.Armed);
  }
  return null;
 }
 DisplayProfile[] Stages()=>(doc.Displays??[]).Where(d=>d.Stage).ToArray();
 object LayoutOf(DisplayProfile d){var name=(engine.State.StageScreens??[]).FirstOrDefault(x=>x.Display==d.Id)?.Layout??d.StageLayout;if(string.IsNullOrWhiteSpace(name))name=engine.State.StageLayout;return Ref(NameId("layout",name),name,Array.IndexOf(ApiLayouts,name));}
 LibraryCollection[] ApiLibraries()=>[new(NameId("library","All presentations"),"All presentations",doc.Library.Select(p=>p.Id).ToArray()),..(doc.LibraryCollections??[])];
 IGrouping<string,Macro>[] MacroSets()=>doc.Macros.GroupBy(m=>string.IsNullOrWhiteSpace(m.Collection)?"Macros":m.Collection).ToArray();

 ApiResult? ApiAct(string method,string[] p,JsonElement? body){
  var ok=ApiResult.Done;ApiResult If(bool did)=>did?ok:ApiResult.Missing;bool get=method=="GET",put=method=="PUT",post=method=="POST",del=method=="DELETE";
  bool take(Occurrence[] run,int i){
   if(i<0||i>=run.Length)return false;PauseForManual();int at=engine.Sequence.ToList().FindIndex(o=>ReferenceEquals(o,run[i]));return at>=0?engine.Take(at):engine.TakeLoose(run,i);}
  bool group(Occurrence[] run,string key,Occurrence? from){var presets=doc.GroupPresets??GroupPreset.Defaults;var wanted=presets.FirstOrDefault(g=>NameId("group",g.Name).ToString()==key)??presets.FirstOrDefault(g=>string.Equals(g.Name,key,StringComparison.OrdinalIgnoreCase))??(int.TryParse(key,out int n)&&n>=0&&n<presets.Length?presets[n]:new GroupPreset(key,"#808080"));
   var starts=Enumerable.Range(0,run.Length).Where(i=>(i==0||run[i-1].GroupIndex!=run[i].GroupIndex)&&!run[i].Cue.Disabled&&wanted.Matches(run[i].Section)).ToArray();if(starts.Length==0)return false;int at=from==null?-1:Array.FindIndex(run,o=>Destinations.Same(o,from));return take(run,starts.FirstOrDefault(i=>i>at,starts[0]));}
  bool step(Occurrence[] run,Occurrence? from,int by){int at=from==null?-1:Array.FindIndex(run,o=>Destinations.Same(o,from));at=at<0?by>0?0:-1:at+by;while(at>=0&&at<run.Length&&run[at].Cue.Disabled)at+=by;return take(run,at);}
  void focus(int by){var rows=setList.Items.OfType<SetRow>().ToArray();int at=Array.IndexOf(rows,setList.SelectedItem as SetRow);if(rows.Length>0)setList.SelectedItem=rows[Math.Clamp(at+by,0,rows.Length-1)];}
  bool focusEntry(Guid entry){var row=setList.Items.OfType<SetRow>().FirstOrDefault(r=>r.Entry.Id==entry);if(row==null)return false;setList.SelectedItem=row;return true;}
  void runTimers(NamedTimer t,string op){var run=(engine.State.NamedTimerStates??[]).FirstOrDefault(x=>x.Id==t.Id);engine.Execute(new CueAction(op switch{"start"=>run==null||run.Mode==NamedTimerMode.UntilLocalTime?ActionKind.StartNamedTimer:ActionKind.ResumeNamedTimer,"stop"=>ActionKind.PauseNamedTimer,_=>ActionKind.ResetNamedTimer},Argument:t.Id.ToString()));}
  bool playlistItem(int list,int index){var lines=ServicePlanner.Lines(doc.Playlists[list]);if(index<0||index>=lines.Length||lines[index].Entry is not Entry e)return false;OpenForNetwork(doc.Playlists[list].Id);focusEntry(e.Id);int at=engine.Sequence.ToList().FindIndex(o=>o.Entry==e.Id&&!o.Cue.Disabled);if(at<0)return false;ManualTake(at);return true;}
  bool nearby(int list,int by){var o=Showing(false);var lines=ServicePlanner.Lines(doc.Playlists[list]);int at=o==null?-1:Array.FindIndex(lines,l=>l.Id==o.Entry);if(at<0)at=by>0?-1:lines.Length;for(at+=by;at>=0&&at<lines.Length;at+=by)if(lines[at].Entry!=null)return playlistItem(list,at);return false;}
  bool file(string path,bool audio){if(!File.Exists(path))throw new IOException("Media file is missing: "+Path.GetFileName(path));var profile=(doc.MediaProfiles??[]).FirstOrDefault(x=>string.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase));if(audio){StopDeck(audioDeck,false);media.PlayAudio(path,profile);return true;}StopDeck(visualDeck,false);engine.Execute(new CueAction(ActionKind.SetPlane,Plane.Media,new Scene(Path.GetFileName(path),[new(Guid.NewGuid(),MediaPlaylistRun.IsImage(path)?ShapeType.Image:ShapeType.Video,path,0,0,1920,1080,ScaleMode:profile?.Scale??"Fit")])));return true;}
  bool skip(MediaPlaylistRun run,int by){if(!run.Running)return false;if(by>0){AdvanceDeck(run.Token);return true;}var list=run.Playlist!;int at=Math.Max(0,run.Index-1);run.Start(list);for(int i=0;i<at;i++)run.Advance(run.Token);PlayDeckItem(run);return true;}
  string text(string name)=>body is {ValueKind:JsonValueKind.Object} b&&b.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()!:"";
  string named(){var n=text("name");if(n==""&&body is {ValueKind:JsonValueKind.Object} b&&b.TryGetProperty("id",out var v)&&v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("name",out var x))n=x.GetString()??"";return n.Trim();}
  if(get)switch(p){
   case ["trigger","next"]:PauseForManual();return If(engine.Next());
   case ["trigger","previous"]:PauseForManual();return If(engine.Previous());
   case ["trigger","media" or "audio","next" or "previous"]:return If(skip(p[1]=="audio"?audioDeck:visualDeck,p[2]=="next"?1:-1));
   case ["presentation","active","next","trigger"]:PauseForManual();return If(engine.Next());
   case ["presentation","active","previous","trigger"]:PauseForManual();return If(engine.Previous());
   case ["presentation" or "announcement","active",..] when p.Length>2:{
    var o=Showing(p[0]=="announcement");if(p is [_,_,"timeline",var op])return Timeline(op);if(o==null||doc.Library.FirstOrDefault(x=>x.Id==o.Presentation) is not Presentation song)return ApiResult.Missing;var run=SlidesOf(song,o);
    return p switch{[_,_,"trigger"]=>If(take(run,Math.Max(0,Array.FindIndex(run,x=>!x.Cue.Disabled)))),[_,_,"next","trigger"]=>If(step(run,o,1)),[_,_,"previous","trigger"]=>If(step(run,o,-1)),[_,_,"focus"]=>If(focusEntry(o.Entry)),[_,_,"group",var g,"trigger"]=>If(group(run,g,o)),[_,_,var n,"trigger"] when int.TryParse(n,out int i)=>If(take(run,i)),_=>null};}
   case ["presentation","next","focus"]:focus(1);return ok;
   case ["presentation","previous","focus"]:focus(-1);return ok;
   case ["presentation","focused",..] when p.Length>2:{
    if(p is [_,_,"timeline",var op])return Timeline(op);var run=FocusedSlides();if(run.Length==0)return ApiResult.Missing;var o=Showing(false);
    return p switch{[_,_,"trigger"]=>If(take(run,Math.Max(0,Array.FindIndex(run,x=>!x.Cue.Disabled)))),[_,_,"next","trigger"]=>If(step(run,o,1)),[_,_,"previous","trigger"]=>If(step(run,o,-1)),[_,_,"group",var g,"trigger"]=>If(group(run,g,o)),[_,_,var n,"trigger"] when int.TryParse(n,out int i)=>If(take(run,i)),_=>null};}
   case ["presentation",var id,..] when p.Length>2:{
    if(SongAt(id) is not Presentation song)return ApiResult.Missing;var o=Showing(false);var run=SlidesOf(song,o);if(p is [_,_,"timeline",var op])return Timeline(op);
    return p switch{[_,_,"trigger"]=>If(take(run,Math.Max(0,Array.FindIndex(run,x=>!x.Cue.Disabled)))),[_,_,"focus"]=>If(run.Length>0&&focusEntry(run[0].Entry)),[_,_,"next","trigger"]=>If(step(run,o,1)),[_,_,"previous","trigger"]=>If(step(run,o,-1)),[_,_,"group",var g,"trigger"]=>If(group(run,g,o)),[_,_,var n,"trigger"] when int.TryParse(n,out int i)=>If(take(run,i)),_=>null};}
   case ["library",_,var id,"trigger"]:return SongAt(id) is Presentation first?If(take(SlidesOf(first),0)):ApiResult.Missing;
   case ["library",_,var id,var n,"trigger"]:return SongAt(id) is Presentation chosen&&int.TryParse(n,out int slideAt)?If(take(SlidesOf(chosen),slideAt)):ApiResult.Missing;
   case ["look",var id,"trigger"]:{int i=Where(doc.Looks,id,x=>NameId("look",x.Name),x=>x.Name);if(i<0)return ApiResult.Missing;engine.Execute(new CueAction(ActionKind.SetLook,Argument:doc.Looks[i].Name));return ok;}
   case ["macro",var id,"trigger"]:{int i=Where(doc.Macros,id,x=>NameId("macro",x.Name),x=>x.Name);if(i<0)return ApiResult.Missing;PauseForManual();engine.Execute(doc.Macros[i].Actions);return ok;}
   case ["prop",var id,"trigger" or "clear"]:{var all=Overlay(Plane.Prop);int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;engine.Execute(new CueAction(p[2]=="clear"?ActionKind.HideOverlay:ActionKind.ShowOverlay,Argument:all[i].Id.ToString()));return ok;}
   case ["message",var id,"clear"]:{var all=Overlay(Plane.Message);int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;engine.Execute(new CueAction(ActionKind.HideOverlay,Argument:all[i].Id.ToString()));return ok;}
   case ["timers",var op] when op is "start" or "stop" or "reset":foreach(var t in doc.NamedTimers??[])if(op=="start"||(engine.State.NamedTimerStates??[]).Any(x=>x.Id==t.Id))runTimers(t,op);return ok;
   case ["timer",var id,"increment",var by]:{var all=doc.NamedTimers??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;if(!int.TryParse(by,out int n))return ApiResult.Bad;engine.Execute(new CueAction(ActionKind.AdjustTimer,Argument:all[i].Id.ToString(),Seconds:n));return ok;}
   case ["timer",var id,var op] when op is "start" or "stop" or "reset":{var all=doc.NamedTimers??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;runTimers(all[i],op);return ok;}
   case ["clear","layer",var layer]:
    if(layer=="audio"){StopProgramAudio();return ok;}if(layer=="slide"){ManualClear();return ok;}
    {var plane=layer switch{"props"=>Plane.Prop,"messages"=>Plane.Message,"announcements"=>Plane.Announcement,"media"=>Plane.Media,"video_input"=>Plane.Input,_=>Plane.None};if(plane==Plane.None)return ApiResult.Missing;engine.Execute(new CueAction(ActionKind.ClearPlanes,plane));return ok;}
   case ["clear","group",var id,"trigger"]:{var all=doc.ClearProfiles??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;PauseForManual();engine.Execute(new CueAction(ActionKind.ClearProfile,Argument:all[i].Id.ToString()));return ok;}
   case ["stage","screen",var id,"layout",var layout]:return If(SetLayout(id,layout));
   case ["capture","start" or "stop"]:engine.Execute(new CueAction(p[1]=="start"?ActionKind.StartRecording:ActionKind.StopRecording));return ok;
   case ["playlist","next" or "previous","focus"]:{int at=Math.Clamp(Array.FindIndex(doc.Playlists,x=>x.Id==playlist)+(p[1]=="next"?1:-1),0,doc.Playlists.Length-1);OpenForNetwork(doc.Playlists[at].Id);return ok;}
   case ["playlist","active","presentation" or "announcement",..] when p.Length>3:{var o=Showing(p[2]=="announcement");int list=o==null?-1:Array.FindIndex(doc.Playlists,x=>x.Entries.Any(e=>e.Id==o.Entry));if(list<0)return ApiResult.Missing;return p switch{[_,_,_,"focus"]=>Then(()=>{OpenForNetwork(doc.Playlists[list].Id);focusEntry(o!.Entry);}),[_,_,_,"trigger"]=>If(playlistItem(list,Array.FindIndex(ServicePlanner.Lines(doc.Playlists[list]),l=>l.Entry!=null))),[_,_,_,var n,"trigger"] when int.TryParse(n,out int i)=>If(playlistItem(list,i)),_=>null};}
   case ["playlist",var id,..] when p.Length>2:{int list=id=="focused"?Array.FindIndex(doc.Playlists,x=>x.Id==playlist):PlaylistAt(id);if(list<0)return ApiResult.Missing;return p switch{[_,_,"focus"]=>Then(()=>OpenForNetwork(doc.Playlists[list].Id)),[_,_,"trigger"]=>If(playlistItem(list,Array.FindIndex(ServicePlanner.Lines(doc.Playlists[list]),l=>l.Entry!=null))),[_,_,"next","trigger"]=>If(nearby(list,1)),[_,_,"previous","trigger"]=>If(nearby(list,-1)),[_,_,var n,"trigger"] when int.TryParse(n,out int i)=>If(playlistItem(list,i)),_=>null};}
   case ["media" or "audio","playlist","active","next" or "previous","trigger"]:return If(skip(p[0]=="audio"?audioDeck:visualDeck,p[3]=="next"?1:-1));
   case ["media" or "audio","playlist",var id,..,"trigger"] when p.Length is 4 or 5:{
    bool audio=p[0]=="audio";var all=ApiMedia(audio);int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0||all[i].Paths.Length==0)return ApiResult.Missing;if(p.Length==4){if((doc.MediaPlaylists??[]).FirstOrDefault(x=>x.Id==all[i].Id) is MediaPlaylist m){StartDeck(m);return ok;}return If(file(all[i].Paths[0],audio));}
    int n=Where(all[i].Paths,p[3],x=>NameId("file",x),x=>Path.GetFileNameWithoutExtension(x));return n<0?ApiResult.Missing:If(file(all[i].Paths[n],audio));}
   case ["transport",var layer,var op,..]:{
    if(Carrier(layer) is not var (a,c)||!a&&c==null||!media.InspectSingle(a,c).Ready)return ApiResult.Missing;var i=media.InspectSingle(a,c);double by=p.Length==4&&double.TryParse(p[3],System.Globalization.CultureInfo.InvariantCulture,out var x)?x:0;
    switch(op){case "play":if(!i.Playing)media.ToggleSingle(a,c);return ok;case "pause":if(i.Playing)media.ToggleSingle(a,c);return ok;case "skip_forward" when p.Length==4:media.SeekRelativeSingle(a,c,by);return ok;case "skip_backward" when p.Length==4:media.SeekRelativeSingle(a,c,-by);return ok;case "go_to_end":media.SeekEndSingle(a,c);return ok;default:return null;}}
  }
  if(put)switch(p){
   case ["stage","message"]:{if(body is not {ValueKind:JsonValueKind.String} words||words.GetString()!.Length>500)return ApiResult.Bad;engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:words.GetString()!.Trim()));return ok;}
   case ["stage","layout_map"]:{if(body is not {ValueKind:JsonValueKind.Array} list)return ApiResult.Bad;string key(JsonElement e,string n){var v=e.GetProperty(n);if(v.ValueKind!=JsonValueKind.Object)return v.ToString();return v.TryGetProperty("uuid",out var u)&&!string.IsNullOrEmpty(u.GetString())?u.GetString()!:v.TryGetProperty("name",out var x)&&!string.IsNullOrEmpty(x.GetString())?x.GetString()!:v.GetProperty("index").ToString();}foreach(var e in list.EnumerateArray())if(!SetLayout(key(e,"screen"),key(e,"layout")))return ApiResult.Bad;return ok;}
   case ["status","stage_screens" or "audience_screens"]:{if(body is not {ValueKind:JsonValueKind.True or JsonValueKind.False} on)return ApiResult.Bad;bool stage=p[1]=="stage_screens",want=on.GetBoolean(),have=outputs.Values.Any(o=>o.IsStage==stage);if(want==have)return ok;if(want&&!(doc.Displays??[]).Any(d=>d.Stage==stage&&d.Enabled))throw new InvalidOperationException("No screen of that kind has been set up.");SwitchOutputs(stage);return ok;}
   case ["transport",var layer,"time"]:{if(Carrier(layer) is not var (a,c)||body is not {ValueKind:JsonValueKind.Number} to)return ApiResult.Bad;if(!media.InspectSingle(a,c).Ready)return ApiResult.Missing;media.SeekSingle(a,c,to.GetDouble());return ok;}
   case ["timer",var id,..] when p.Length==2||p is [_,_,"start" or "stop" or "reset"]:{var all=doc.NamedTimers??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;var t=ReadTimer(body,all[i].Id,all[i]);Rebase(doc with{NamedTimers=all.Select((x,n)=>n==i?t:x).ToArray()});if(p.Length==3){if(p[2]=="start")engine.Execute(new CueAction(ActionKind.StartNamedTimer,Argument:t.Id.ToString()));else if((engine.State.NamedTimerStates??[]).Any(x=>x.Id==t.Id))runTimers(t,p[2]);}return ApiResult.Json(TimerConfig(t,i));}
   case ["macro",var id]:{int i=Where(doc.Macros,id,x=>NameId("macro",x.Name),x=>x.Name);if(i<0)return ApiResult.Missing;var was=doc.Macros[i];var name=named();var now=was with{Name=name==""?was.Name:name,Color=body is {ValueKind:JsonValueKind.Object} b&&b.TryGetProperty("color",out var c)?Hex(c)??was.Color:was.Color};Rebase(MacroEdits.Save(doc,was.Name,now));return ApiResult.Json(MacroInfo(doc.Macros.First(m=>m.Name==now.Name)));}
   case ["prop" or "message",var id]:{var layer=p[0]=="prop"?Plane.Prop:Plane.Message;var all=Overlay(layer);int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0||body is not {ValueKind:JsonValueKind.Object} b)return ApiResult.Missing;var now=all[i];if(named() is {Length:>0} name)now=now with{Name=name};if(layer==Plane.Prop){if(b.TryGetProperty("auto_clear_duration",out var d))now=now with{AutoClearSeconds=d.GetDouble()};if(b.TryGetProperty("auto_clear_enabled",out var e)&&e.ValueKind==JsonValueKind.False)now=now with{AutoClearSeconds=0};}else if(text("message") is {Length:>0} words)now=now with{Visual=MessageWords(now.Visual,words)};Rebase(doc with{Overlays=doc.Overlays!.Select(o=>o.Id==now.Id?now:o).ToArray()});return ApiResult.Json(layer==Plane.Prop?PropInfo(now,i):MessageInfo(now,i));}
   case ["clear","group",var id]:{var all=doc.ClearProfiles??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;var now=ReadClear(all[i].Id,named(),body);Rebase(doc with{ClearProfiles=all.Select((x,n)=>n==i?now:x).ToArray()});return ApiResult.Json(ClearInfo(now,i));}
   case ["look",var id]:{int i=Where(doc.Looks,id,x=>NameId("look",x.Name),x=>x.Name);if(i<0)return ApiResult.Missing;var now=ReadLook(doc.Looks[i],body);Rebase(doc with{Looks=doc.Looks.Select((x,n)=>n==i?now:x).ToArray()});return ApiResult.Json(LookInfo(now.Name,now.Planes,now.Routes,i));}
   case ["playlist",var id]:{int i=PlaylistAt(id);if(i<0)return ApiResult.Missing;if(body is not {ValueKind:JsonValueKind.Array} list)return ApiResult.Bad;var now=ReadPlan(doc.Playlists[i],list);Rebase(doc with{Playlists=doc.Playlists.Select((x,n)=>n==i?now:x).ToArray()});return ok;}
  }
  if(post)switch(p){
   case ["message",var id,"trigger"]:{
    var all=Overlay(Plane.Message);int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;var fields=new List<string>();
    if(body is {ValueKind:JsonValueKind.Array} tokens)foreach(var t in tokens.EnumerateArray())if(t.TryGetProperty("name",out var n)&&t.TryGetProperty("text",out var v)&&v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("text",out var words)&&words.ValueKind==JsonValueKind.String)fields.Add(n.GetString()!.Replace("=","")+"="+words.GetString());
    engine.Execute(new CueAction(ActionKind.ShowOverlay,Argument:all[i].Id.ToString(),Fields:fields.Count==0?null:fields.ToArray()));return ok;}
   case ["timers"]:{var t=ReadTimer(body,Guid.NewGuid(),null);Rebase(doc with{NamedTimers=[..(doc.NamedTimers??[]),t]});return ApiResult.Json(TimerConfig(t,doc.NamedTimers!.Length-1));}
   case ["clear","groups"]:{var c=ReadClear(Guid.NewGuid(),named(),body);Rebase(doc with{ClearProfiles=[..(doc.ClearProfiles??[]),c]});return ApiResult.Json(ClearInfo(c,doc.ClearProfiles!.Length-1));}
   case ["looks"]:{var name=named();if(name==""||doc.Looks.Any(l=>l.Name==name))return ApiResult.Bad;var l=ReadLook(new Look(name,Plane.All),body);Rebase(doc with{Looks=[..doc.Looks,l]});return ApiResult.Json(LookInfo(l.Name,l.Planes,l.Routes,doc.Looks.Length-1));}
   case ["messages"]:{var name=named();var words=text("message");if(name==""||words=="")return ApiResult.Bad;var o=new OverlayTemplate(Guid.NewGuid(),name,Plane.Message,MessageWords(new Scene(name,[new(Guid.NewGuid(),ShapeType.Text,"",100,900,1720,120,Size:54)]),words));Rebase(doc with{Overlays=[..(doc.Overlays??[]),o]});return ApiResult.Json(MessageInfo(o,Overlay(Plane.Message).Length-1));}
   case ["playlists"]or["playlist",_]:{var name=text("name").Trim();if(name==""||text("type")!="playlist")return ApiResult.Bad;var folder=p.Length==2?doc.Playlists.Select(x=>x.Folder).FirstOrDefault(f=>f is {Length:>0}&&(string.Equals(f,p[1],StringComparison.OrdinalIgnoreCase)||NameId("folder",f).ToString()==p[1])):"";if(folder==null)return ApiResult.Bad;var made=new Playlist(Guid.NewGuid(),name,[],Folder:folder);Rebase(doc with{Playlists=[..doc.Playlists,made]});return ApiResult.Json(PlaylistInfo(made));}
  }
  if(del)switch(p){
   case ["stage","message"]:engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:""));return ok;
   case ["transport","presentation" or "announcement","auto_advance"]:autoFollow.Disarm("Auto-advance stopped");return ok;
   case ["timer",var id]:{var all=doc.NamedTimers??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;Rebase(doc with{NamedTimers=all.Where((_,n)=>n!=i).ToArray()});return ok;}
   case ["prop" or "message",var id]:{var all=Overlay(p[0]=="prop"?Plane.Prop:Plane.Message);int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;Rebase(doc with{Overlays=doc.Overlays!.Where(o=>o.Id!=all[i].Id).ToArray()});return ok;}
   case ["macro",var id]:{int i=Where(doc.Macros,id,x=>NameId("macro",x.Name),x=>x.Name);if(i<0)return ApiResult.Missing;Rebase(MacroEdits.Remove(doc,doc.Macros[i].Name));return ok;}
   case ["clear","group",var id]:{var all=doc.ClearProfiles??[];int i=Where(all,id,x=>x.Id,x=>x.Name);if(i<0)return ApiResult.Missing;Rebase(doc with{ClearProfiles=all.Where((_,n)=>n!=i).ToArray()});return ok;}
   case ["look",var id]:{int i=Where(doc.Looks,id,x=>NameId("look",x.Name),x=>x.Name);if(i<0)return ApiResult.Missing;if(doc.Looks.Length==1||doc.Looks[i].Name==engine.State.Look)return ApiResult.Bad;Rebase(doc with{Looks=doc.Looks.Where((_,n)=>n!=i).ToArray()});return ok;}
  }
  return null;
  ApiResult Then(Action a){a();return ok;}
  ApiResult? Timeline(string op){if(runner==null)return ApiResult.Missing;switch(op){case "play":if(runner.Phase is RunPhase.Paused or RunPhase.Interrupted)runner.Resume();else if(runner.Phase is RunPhase.Stopped or RunPhase.Completed){var t=(doc.Timelines??[]).FirstOrDefault(x=>x.Playlist==playlist);if(t==null)return ApiResult.Missing;runner.Start(TimelineCompiler.Compile(doc,t));}return ok;case "pause":runner.Pause();return ok;case "rewind":if(runner.Duration<=0)return ApiResult.Missing;runner.Seek(0);return ok;default:return null;}}
 }
 bool SetLayout(string screen,string layout){var stages=Stages();int d=Where(stages,screen,x=>x.Id,x=>x.Name),l=Where(ApiLayouts,layout,x=>NameId("layout",x),x=>x);if(d<0||l<0)return false;engine.Execute(new CueAction(ActionKind.SetStage,Argument:ApiLayouts[l],Screen:stages[d].Id));return true;}
 static Scene MessageWords(Scene s,string words){int at=Array.FindIndex(s.Elements,e=>e.Type==ShapeType.Text);if(at<0)throw new InvalidDataException("This message has no text box.");var filled=System.Text.RegularExpressions.Regex.Replace(words,@"\{([^{}\r\n]{1,80})\}","[[$1]]");return s with{Elements=s.Elements.Select((e,i)=>i==at?e with{Value=filled,TextStyles=null}:e).ToArray()};}
 static ClearProfile ReadClear(Guid id,string name,JsonElement? body){
  if(body is not {ValueKind:JsonValueKind.Object} b)throw new InvalidDataException("A clear group is needed");var on=b.TryGetProperty("layers",out var l)&&l.ValueKind==JsonValueKind.Array?l.EnumerateArray().Select(x=>x.GetString()).ToHashSet():[];Plane planes=Plane.None;foreach(var (n,p) in new[]{("props",Plane.Prop),("messages",Plane.Message),("announcements",Plane.Announcement),("presentation",Plane.Slide),("presentation_media",Plane.Media),("video_input",Plane.Input)})if(on.Contains(n))planes|=p;
  bool flag(string n)=>b.TryGetProperty(n,out var v)&&v.ValueKind==JsonValueKind.True;var c=new ClearProfile(id,name,planes,on.Contains("music")||on.Contains("audio_effects"),false,flag("stop_timeline_presentation")||flag("stop_timeline_announcements"),flag("clear_next_presentation"));if(!c.Valid)throw new InvalidDataException("Invalid clear group");return c;
 }
 Look ReadLook(Look was,JsonElement? body){
  if(body is not {ValueKind:JsonValueKind.Object} b||!b.TryGetProperty("screens",out var list)||list.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("A look needs its screens");var screens=(doc.Displays??[]).Where(d=>!d.Stage).ToArray();var routes=new List<LookRoute>();int i=0;
  foreach(var e in list.EnumerateArray()){if(i>=screens.Length)break;var old=(was.Routes??[]).FirstOrDefault(r=>r.DisplayId==screens[i].Id);Plane on=Plane.None;foreach(var (n,p) in new[]{("video_input",Plane.Input),("media",Plane.Media),("slide",Plane.Slide),("props",Plane.Prop),("messages",Plane.Message),("announcements",Plane.Announcement)})if(e.TryGetProperty(n,out var v)&&v.ValueKind==JsonValueKind.True)on|=p;
   var mask=old?.Mask;if(e.TryGetProperty("mask",out var m))mask=m.ValueKind==JsonValueKind.String?(doc.Masks??[]).FirstOrDefault(x=>NameId("mask",x.Name).ToString()==m.GetString()||x.Name==m.GetString()):null;routes.Add(new(screens[i++].Id,on,old?.Theme,mask));}
  return was with{Routes=[..(was.Routes??[]).Where(r=>routes.All(x=>x.DisplayId!=r.DisplayId)),..routes]};
 }
 Playlist ReadPlan(Playlist was,JsonElement list){
  var old=ServicePlanner.Lines(was).ToDictionary(l=>l.Id);var used=new HashSet<Guid>();var lines=new List<PlanLine>();
  foreach(var e in list.EnumerateArray()){
   Guid id=Guid.Empty;string name="";if(e.TryGetProperty("id",out var r)&&r.ValueKind==JsonValueKind.Object){if(r.TryGetProperty("uuid",out var u))Guid.TryParse(u.GetString(),out id);if(r.TryGetProperty("name",out var n))name=n.GetString()??"";}
   if(old.TryGetValue(id,out var same)&&used.Add(id)){lines.Add(same.Header!=null&&name!=""?same with{Header=same.Header with{Name=name}}:same.Slot!=null&&name!=""?same with{Slot=same.Slot with{Name=name}}:same);continue;}
   var type=e.TryGetProperty("type",out var t)?t.GetString():"";if(type=="header")lines.Add(new(new(Guid.NewGuid(),name,e.TryGetProperty("header_color",out var c)?Hex(c)??"#5F7185":"#5F7185"),null));else if(type=="placeholder")lines.Add(new(null,null,new(Guid.NewGuid(),name)));
   else if(type=="presentation"){var info=e.TryGetProperty("presentation_info",out var x)&&x.ValueKind==JsonValueKind.Object?x:default;var key=info.ValueKind==JsonValueKind.Object&&info.TryGetProperty("presentation_uuid",out var y)?y.GetString():e.TryGetProperty("target_uuid",out var z)?z.GetString():null;var song=Guid.TryParse(key??id.ToString(),out var g)?doc.Library.FirstOrDefault(p=>p.Id==g):null;if(song==null)throw new InvalidDataException("That presentation is not in the library.");var order=info.ValueKind==JsonValueKind.Object&&info.TryGetProperty("arrangement_name",out var a)?a.GetString():null;lines.Add(new(null,new Entry(Guid.NewGuid(),song.Id,(song.Arrangements.FirstOrDefault(o=>o.Name==order)??song.Arrangements.FirstOrDefault())?.Id)));}
   else throw new InvalidDataException("Playlist items can be presentations, headers and placeholders.");
  }
  return ServicePlanner.FromLines(was,lines);
 }

 void StopShowApi(){showApi?.Dispose();showApi=null;}
#if MAC
 void StartShowApi(NetworkControl n){StopShowApi();var server=new ShowApiServer(HandleShowApi,n.Address==""?null:System.Net.IPAddress.Parse(n.Address),n.Port,n.Only==""?null:System.Net.IPAddress.Parse(n.Only));try{server.Start();}catch{server.Dispose();throw;}showApi=server;}
 void ResumeShowApi(){if(verify||sessionPrefs.Network is not NetworkControl n)return;try{StartShowApi(n);}catch(Exception e) when(e is System.Net.Sockets.SocketException or ArgumentException){state.Text="Controller connection did not start: "+e.Message;}}
 /// <summary>Settings for Bitfocus Companion and other controllers made for ProPresenter.</summary>
 void NetworkControlPanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Companion and other controllers",panel,560,520);var saved=sessionPrefs.Network??new NetworkControl();
  panel.Children.Add(Note("In Companion, choose ProPresenter and enter this address and port."));
  var status=new TextBlock{FontSize=15,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};System.Windows.Automation.AutomationProperties.SetName(status,"Controller status");panel.Children.Add(status);
  var addresses=new List<string>{"This computer only"};addresses.AddRange(System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(x=>x.Address).Where(RemoteScope.PrivateV4).Select(a=>a.ToString()).Distinct());
  T named<T>(T c,string name) where T:Control{panel.Children.Add(Label(name));System.Windows.Automation.AutomationProperties.SetName(c,name);panel.Children.Add(c);return c;}
  var where=named(new ComboBox{ItemsSource=addresses,SelectedItem=addresses.Contains(saved.Address)?saved.Address:addresses[0]},"Who can connect");var port=named(new TextBox{Text=saved.Port.ToString()},"Port");var only=named(new TextBox{Text=saved.Only},"Allow only this device address (optional)");
  var feedback=Note("");feedback.Foreground=Warn;feedback.Visibility=Visibility.Collapsed;
  LiveRegions.Region(feedback,System.Windows.Automation.AutomationLiveSetting.Assertive);
  void error(string message){feedback.Text=T(message);feedback.Visibility=message==""?Visibility.Collapsed:Visibility.Visible;}
  Button on=null!,off=null!,copy=null!;
  void show(){
   bool open=showApi!=null,retry=!open&&sessionPrefs.Network!=null;
   status.Text=open?T("On")+"    "+showApi!.Address:T(retry?"Controller unavailable. It will retry at startup.":"Off");status.Foreground=open?Good:retry?Warn:TextMuted;
   off.Visibility=open||retry?Visibility.Visible:Visibility.Collapsed;
   copy.Visibility=open?Visibility.Visible:Visibility.Collapsed;
   on.Visibility=!open||sessionPrefs.Network is not { } settings||port.Text.Trim()!=settings.Port.ToString()||only.Text.Trim()!=settings.Only||
    (where.SelectedIndex<=0?"":(string)where.SelectedItem)!=settings.Address?Visibility.Visible:Visibility.Collapsed;
   on.Content=T(open?"Apply changes":retry?"Retry":"Turn on");
  }
  var row=new WrapPanel{Margin=new Thickness(0,14,0,0)};panel.Children.Add(row);
  on=Btn("Turn on",()=>{
   error("");
   if(!int.TryParse(port.Text.Trim(),out int number)){error("Enter a port number.");port.Focus();return;}var pick=new NetworkControl(where.SelectedIndex<=0?"":(string)where.SelectedItem,number,only.Text.Trim());if(!pick.Valid){error("Check the port (1024 to 65535) and the device address.");return;}
   if(pick.Address!=""&&!verify&&MessageBox.Show(w,"Any device on this network"+(pick.Only==""?"":" with the address "+pick.Only)+" will be able to run the show. These commands have no password. Only do this on a network you trust.","Let the network control the show",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   try{StartShowApi(pick);}catch(System.Net.Sockets.SocketException){show();error(T("Cannot open the controller address. Check the network and port."));return;}
   sessionPrefs=sessionPrefs with{Network=pick};StorePreferences();show();});Primary(on);row.Children.Add(on);
  row.Children.Add(off=Btn("Turn off",()=>{StopShowApi();sessionPrefs=sessionPrefs with{Network=null};StorePreferences();error("");show();}));
  row.Children.Add(copy=Btn("Copy address",()=>{if(showApi!=null){Clipboard.SetText(showApi.Address);copy.Content=T("Copied");}}));
  row.Children.Add(Btn("Close",w.Close));panel.Children.Add(feedback);
  void changed(){error("");copy.Content=T("Copy address");show();}
  where.SelectionChanged+=(_,_)=>changed();port.TextChanged+=(_,_)=>changed();only.TextChanged+=(_,_)=>changed();
  var warning=Note("Network controllers can run the show without a password. Use a trusted network.");
  warning.Foreground=Warn;panel.Children.Insert(panel.Children.IndexOf(row),warning);
  void scope()=>warning.Visibility=where.SelectedIndex>0?Visibility.Visible:Visibility.Collapsed;
  where.SelectionChanged+=(_,_)=>scope();scope();
  panel.Children.Add(Note("Settings are saved on this computer."));show();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
#endif
}
