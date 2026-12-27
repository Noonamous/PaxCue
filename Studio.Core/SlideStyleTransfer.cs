namespace Studio.Core;
public enum TextBoxMatch{Single,SameOrdinal}
public sealed record StyleTransferOptions(bool Typography=true,bool Geometry=false,bool Background=false,bool Animation=false,bool ClearMixedStyles=false,TextBoxMatch Match=TextBoxMatch.Single);
public sealed record StyleTransferSlide(Guid CueId,string Name,Scene Before,Scene After,string Status,bool Changed){public string ReviewLabel=>Name+" — "+Status;}
public sealed record StyleTransferPlan(Presentation Original,Presentation Revised,StyleTransferSlide[] Slides){
 public int Changed=>Slides.Count(s=>s.Changed);
}
public static class SlideStyleTransfer{
 public static Element[] TextBoxes(Scene scene)=>scene.Elements.Where(e=>e.Type==ShapeType.Text&&e.Binding=="None").ToArray();
 // Deliberately never transfers the source's lyrics, chord indices, binding, identity or rich text ranges.
 public static StyleTransferPlan Plan(Presentation p,Guid sourceCue,Guid sourceObject,IEnumerable<Guid> targetCues,StyleTransferOptions options){
  var source=p.Cues.SingleOrDefault(c=>c.Id==sourceCue)??throw new InvalidDataException("Source slide no longer exists.");
  var boxes=TextBoxes(source.Visual);int ordinal=Array.FindIndex(boxes,e=>e.Id==sourceObject);
  if(ordinal<0)throw new InvalidDataException("Select an ordinary source text box.");
  if(!Enum.IsDefined(options.Match)||!options.Typography&&!options.Geometry&&!options.Background&&!options.Animation)
   throw new InvalidDataException("Choose at least one transfer option.");
  if(options.ClearMixedStyles&&!options.Typography)throw new InvalidDataException("Clear mixed styles requires typography.");
  var set=targetCues.ToHashSet();set.Remove(sourceCue);
  if(set.Count==0||set.Count>500||set.Any(id=>!p.Cues.Any(c=>c.Id==id)))throw new InvalidDataException("Select 1-500 existing target slides.");
  var model=boxes[ordinal];var rows=new List<StyleTransferSlide>();
  foreach(var cue in p.Cues.Where(c=>set.Contains(c.Id))){
   var before=cue.Visual;var next=before;var reasons=new List<string>();
   if(options.Background&&(next.Background!=source.Visual.Background||next.BackgroundEffect!=source.Visual.BackgroundEffect)){
    next=next with{Background=source.Visual.Background,BackgroundEffect=source.Visual.BackgroundEffect};reasons.Add("Background copied");
   }
   if(options.Typography||options.Geometry||options.Animation){
    var target=TextBoxes(before);var match=options.Match==TextBoxMatch.Single?target.Length==1?target[0]:null:target.Length==boxes.Length?target[ordinal]:null;
    if(match==null)reasons.Add("Text skipped: box count does not match");
    else if(match.Locked)reasons.Add("Text skipped: locked");
    else{
     var edited=match;
     if(options.Typography)edited=edited with{Font=model.Font,Color=model.Color,Size=model.Size,Align=model.Align,Bold=model.Bold,Italic=model.Italic,GradientEnd=model.GradientEnd,Opacity=model.Opacity,Decoration=model.Decoration,TextStyles=options.ClearMixedStyles?null:edited.TextStyles};
     if(options.Geometry){
      if(match.ObjectGroup.HasValue)reasons.Add("Geometry skipped: grouped");
      else edited=edited with{X=model.X,Y=model.Y,W=model.W,H=model.H,Rotation=model.Rotation};
     }
     if(options.Animation)edited=edited with{Animation=model.Animation,AnimationSeconds=model.AnimationSeconds};
     if(edited!=match){next=next with{Elements=next.Elements.Select(e=>e.Id==match.Id?edited:e).ToArray()};reasons.Add("Text appearance copied");}
     else if(reasons.Count==0)reasons.Add("Already matches");
    }
   }
   Workspace.ValidateScene(next);rows.Add(new(cue.Id,cue.Name,before,next,reasons.Count==0?"Already matches":string.Join("; ",reasons),!ReferenceEquals(before,next)));
  }
  var changes=rows.Where(r=>r.Changed).ToDictionary(r=>r.CueId,r=>r.After);
  var revised=changes.Count==0?p:p with{Cues=p.Cues.Select(c=>changes.TryGetValue(c.Id,out var scene)?c with{Visual=scene}:c).ToArray()};
  return new(p,revised,rows.ToArray());
 }
}