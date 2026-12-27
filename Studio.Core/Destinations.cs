namespace Studio.Core;
public static class Destinations{
 public static bool Same(Occurrence? a,Occurrence? b)=>a!=null&&b!=null&&a.Entry==b.Entry&&a.GroupIndex==b.GroupIndex&&a.CueIndex==b.CueIndex&&a.CueId==b.CueId;
 public static Plane For(Workspace doc,Occurrence occurrence)=>doc.Library.Single(p=>p.Id==occurrence.Presentation).Destination;
 public static Occurrence? NextMain(Workspace doc,IEnumerable<Occurrence> list,int index)=>list.Skip(index+1).FirstOrDefault(o=>!o.Cue.Disabled&&For(doc,o)==Plane.Slide);
}
