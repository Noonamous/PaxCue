using System.Collections.ObjectModel;
using System.Text.Json;
namespace Studio.Core;
// Correcting the slide that is already on screen. Taking it again would replay its
// transition, timers, media and other actions, and count the song twice. A revision
// replaces only the slide content of the same occurrence, and only when asked.
public sealed partial class Engine{
 // The exact scene a take put on its layer. Once that layer is cleared or used for
 // something else, there is no slide left to correct.
 readonly Dictionary<Plane,Scene> onAir=new();
 sealed record Revision(Plane Layer,Occurrence Live,Occurrence Edited,int Index);
 (Workspace Draft,Occurrence[] List,Occurrence? Main,Occurrence? Notice,Scene? A,Scene? B)? revisionFor;Revision[] revisions=[];
 static bool SameLook(Scene a,Scene b)=>ReferenceEquals(a,b)||JsonSerializer.SerializeToUtf8Bytes(a.Seen() with{Name=""}).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(b.Seen() with{Name=""}));
 Revision[] Revisions(){
  var key=(draft,list,State.Current,State.AnnouncementCurrent,State.Layers.GetValueOrDefault(Plane.Slide),State.Layers.GetValueOrDefault(Plane.Announcement));
  if(revisionFor is {} known&&ReferenceEquals(known.Draft,key.Item1)&&ReferenceEquals(known.List,key.Item2)&&ReferenceEquals(known.Main,key.Item3)&&ReferenceEquals(known.Notice,key.Item4)&&ReferenceEquals(known.A,key.Item5)&&ReferenceEquals(known.B,key.Item6))return revisions;
  revisionFor=key;var made=new List<Revision>();
  void look(Plane layer,Occurrence? live){
   if(live==null||layer==Plane.Slide&&LooseLive||!onAir.TryGetValue(layer,out var shown)||!ReferenceEquals(State.Layers.GetValueOrDefault(layer),shown)||Located(live) is not {} place)return;
   int at=Array.FindIndex(list,o=>Same(o,place)&&o.Presentation==live.Presentation);if(at<0||Destinations.For(draft,list[at])!=layer||SameLook(live.Cue.Visual,list[at].Cue.Visual))return;
   made.Add(new(layer,live,list[at],at));
  }
  look(Plane.Slide,State.Current);look(Plane.Announcement,State.AnnouncementCurrent);return revisions=made.ToArray();
 }
 /// <summary>The edited slide whose earlier version is still on screen, or null when the draft and the screen agree.</summary>
 public Occurrence? LiveEdit=>Revisions().FirstOrDefault()?.Edited;
 /// <summary>Puts the edited content of the live slide on screen in place. No cue action, timer, media or transition runs.</summary>
 public bool Revise(){
  var changes=Revisions();if(changes.Length==0)return false;var s=State;var layers=s.Layers.ToDictionary(p=>p.Key,p=>p.Value);
  foreach(var (layer,live,edited,i) in changes){
   var scene=WithCredit(edited,i);layers[layer]=onAir[layer]=scene;
   if(ReferenceEquals(cursorPin?.Taken,live)){cursorPin=new Pin(edited);if(layer==Plane.Announcement)noticePin=cursorPin;else mainPin=cursorPin;}else if(layer==Plane.Announcement)noticePin=new Pin(edited);else mainPin=new Pin(edited);
   if(lastTaken!=null&&Same(lastTaken,edited))lastTaken=edited;
   if(layer==Plane.Announcement){s=s with{AnnouncementCurrent=edited};continue;}
   int from=i,to=i;while(from>0&&list[from-1].Entry==edited.Entry)from--;while(to+1<list.Length&&list[to+1].Entry==edited.Entry)to++;
   int steps=Builds.Count(scene);
   s=s with{Current=edited,Next=s.Next==null?null:Destinations.NextMain(draft,list,i),SlideNumber=i-from+1,SlideCount=to-from+1,NextItem=to+1<list.Length?list[to+1].Title:"",
    Chart=s.Chart==null?null:LiveChart.Of(list,from,to,i),BuildStep=s.BuildStep>=Builds.Count(s.Layers.GetValueOrDefault(layer))?steps:Math.Min(s.BuildStep,steps)};
  }
  Publish(s with{Layers=new ReadOnlyDictionary<Plane,Scene>(layers),MediaRequests=[],DeviceRequests=[],CaptureRequests=[],ReviseSerial=s.ReviseSerial+1});return true;
 }
}
