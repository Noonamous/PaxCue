namespace Studio.Core;
/// <summary>The arithmetic behind the slide canvas: pulling handles, turning, lining up, and changing several objects at once.</summary>
public static class CanvasEdits{
 public const double Smallest=8;
 /// <summary>Pulls one of the eight handles. The opposite side stays exactly where it is, also on a turned object.</summary>
 public static Element Pull(Element e,int hx,int hy,double dx,double dy,bool keep=false,bool centre=false){
  double a=e.Rotation*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a),lx=dx*c+dy*s,ly=-dx*s+dy*c,grow=centre?2:1;
  double w=Math.Clamp(e.W+lx*hx*grow,Smallest,7680),h=Math.Clamp(e.H+ly*hy*grow,Smallest,4320);
  if(keep){
   double by=hx!=0&&hy!=0?(Math.Abs(w/e.W-1)>Math.Abs(h/e.H-1)?w/e.W:h/e.H):hx!=0?w/e.W:h/e.H;by=Math.Clamp(by,Math.Max(Smallest/e.W,Smallest/e.H),Math.Min(7680/e.W,4320/e.H));w=e.W*by;h=e.H*by;
  }
  double ox=centre?0:(w-e.W)*hx/2,oy=centre?0:(h-e.H)*hy/2,cx=e.X+e.W/2+ox*c-oy*s,cy=e.Y+e.H/2+ox*s+oy*c;return e with{X=cx-w/2,Y=cy-h/2,W=w,H=h};
 }
 /// <summary>The angle for a turn handle above the object, kept within -180 to 180. Whole steps of 15 when asked, and always a gentle pull to straight.</summary>
 public static double Turn(Element e,double x,double y,bool steps){
  double angle=Math.Atan2(y-(e.Y+e.H/2),x-(e.X+e.W/2))*180/Math.PI+90;if(angle>180)angle-=360;if(steps)return Math.Round(angle/15)*15;double straight=Math.Round(angle/90)*90;return Math.Abs(angle-straight)<2.5?straight:Math.Round(angle,1);
 }
 public static ObjectPlacement.Bounds Around(IEnumerable<Element> items){var b=items.Select(ObjectPlacement.RenderBounds).ToArray();double l=b.Min(x=>x.Left),t=b.Min(x=>x.Top);return new(l,t,b.Max(x=>x.Right)-l,b.Max(x=>x.Bottom)-t);}
 /// <summary>Stretches several objects together, so their places relative to each other are kept.</summary>
 public static Scene Stretch(Scene scene,ISet<Guid> ids,int hx,int hy,double dx,double dy,bool keep=false){
  var items=scene.Elements.Where(e=>ids.Contains(e.Id)).ToArray();ObjectGroups.Editable(items);var b=Around(items);double w=Math.Max(1,b.Width),h=Math.Max(1,b.Height),sx=Math.Max(.02,(w+dx*hx)/w),sy=Math.Max(.02,(h+dy*hy)/h);if(hx==0)sx=1;if(hy==0)sy=1;
  if(keep)sx=sy=hx!=0&&hy!=0?(Math.Abs(sx-1)>Math.Abs(sy-1)?sx:sy):hx!=0?sx:sy;foreach(var e in items){sx=Math.Max(sx,Smallest/e.W);sy=Math.Max(sy,Smallest/e.H);}
  double ax=hx<0?b.Right:hx==0&&keep?b.Left+w/2:b.Left,ay=hy<0?b.Bottom:hy==0&&keep?b.Top+h/2:b.Top;
  Element at(Element e){double cx=ax+(e.X+e.W/2-ax)*sx,cy=ay+(e.Y+e.H/2-ay)*sy,nw=Math.Min(7680,e.W*sx),nh=Math.Min(4320,e.H*sy);return e with{X=cx-nw/2,Y=cy-nh/2,W=nw,H=nh};}
  return scene with{Elements=scene.Elements.Select(e=>ids.Contains(e.Id)?at(e):e).ToArray()};
 }
 public static Scene Shift(Scene scene,ISet<Guid> ids,double dx,double dy){
  var items=scene.Elements.Where(e=>ids.Contains(e.Id)).ToArray();ObjectGroups.Editable(items);if(items.Length==0||!double.IsFinite(dx)||!double.IsFinite(dy))return scene;var b=Around(items);
  // Something always stays on the slide to take hold of again.
  dx=Math.Clamp(dx,Math.Min(0,32-b.Right),Math.Max(0,1888-b.Left));dy=Math.Clamp(dy,Math.Min(0,32-b.Bottom),Math.Max(0,1048-b.Top));return scene with{Elements=scene.Elements.Select(e=>ids.Contains(e.Id)?e with{X=e.X+dx,Y=e.Y+dy}:e).ToArray()};
 }
 public static bool Hit(Element e,double x,double y,double slack=0){
  double a=-e.Rotation*Math.PI/180,px=x-(e.X+e.W/2),py=y-(e.Y+e.H/2),lx=px*Math.Cos(a)-py*Math.Sin(a),ly=px*Math.Sin(a)+py*Math.Cos(a);return Math.Abs(lx)<=e.W/2+slack&&Math.Abs(ly)<=e.H/2+slack;
 }
 /// <summary>A line to draw while something is being lined up. Gap lines carry their length.</summary>
 public sealed record Guide(double X1,double Y1,double X2,double Y2,double Gap=0);
 /// <summary>Finds the small nudge that lines a moving box up with the slide, the other objects, or an even gap between them.</summary>
 public static (double Dx,double Dy,Guide[] Guides) Snap(ObjectPlacement.Bounds m,IEnumerable<ObjectPlacement.Bounds> others,double reach,int hx=0,int hy=0){
  var rest=others.ToArray();var slide=new ObjectPlacement.Bounds(0,0,1920,1080);
  // hx and hy name the edge being pulled. With both zero the whole box moves.
  bool whole=hx==0&&hy==0;double[] mine(double low,double size,int h)=>whole?[low,low+size/2,low+size]:h<0?[low]:h>0?[low+size]:[];
  (double By,double At,ObjectPlacement.Bounds? With)? best(double[] own,Func<ObjectPlacement.Bounds,double[]> lines){
   (double By,double At,ObjectPlacement.Bounds? With)? found=null;foreach(var b in rest.Prepend(slide))foreach(var line in lines(b))foreach(var v in own){double by=line-v;if(Math.Abs(by)<=reach&&(found==null||Math.Abs(by)<Math.Abs(found.Value.By)-.01))found=(by,line,b);}return found;
  }
  var x=best(mine(m.Left,m.Width,hx),b=>[b.Left,b.Left+b.Width/2,b.Right]);var y=best(mine(m.Top,m.Height,hy),b=>[b.Top,b.Top+b.Height/2,b.Bottom]);var guides=new List<Guide>();double dx=x?.By??0,dy=y?.By??0;
  if(whole&&x==null){
   var row=rest.Where(b=>b.Top<m.Bottom&&b.Bottom>m.Top).ToArray();var left=row.Where(b=>b.Right<=m.Left+reach).MaxBy(b=>b.Right);var right=row.Where(b=>b.Left>=m.Right-reach).MinBy(b=>b.Left);
   if(left!=null&&right!=null&&right.Left-left.Right>m.Width&&Math.Abs((left.Right+right.Left-m.Width)/2-m.Left) is double off&&off<=reach){dx=(left.Right+right.Left-m.Width)/2-m.Left;double gap=m.Left+dx-left.Right,mid=m.Top+m.Height/2;guides.Add(new(left.Right,mid,left.Right+gap,mid,gap));guides.Add(new(right.Left-gap,mid,right.Left,mid,gap));}
  }
  if(whole&&y==null){
   var column=rest.Where(b=>b.Left<m.Right&&b.Right>m.Left).ToArray();var above=column.Where(b=>b.Bottom<=m.Top+reach).MaxBy(b=>b.Bottom);var below=column.Where(b=>b.Top>=m.Bottom-reach).MinBy(b=>b.Top);
   if(above!=null&&below!=null&&below.Top-above.Bottom>m.Height&&Math.Abs((above.Bottom+below.Top-m.Height)/2-m.Top)<=reach){dy=(above.Bottom+below.Top-m.Height)/2-m.Top;double gap=m.Top+dy-above.Bottom,mid=m.Left+dx+m.Width/2;guides.Add(new(mid,above.Bottom,mid,above.Bottom+gap,gap));guides.Add(new(mid,below.Top-gap,mid,below.Top,gap));}
  }
  if(x is {} fx){var b=fx.With!;bool page=ReferenceEquals(b,slide);guides.Add(new(fx.At,page?0:Math.Min(b.Top,m.Top+dy),fx.At,page?1080:Math.Max(b.Bottom,m.Bottom+dy)));}
  if(y is {} fy){var b=fy.With!;bool page=ReferenceEquals(b,slide);guides.Add(new(page?0:Math.Min(b.Left,m.Left+dx),fy.At,page?1920:Math.Max(b.Right,m.Right+dx),fy.At));}
  return(dx,dy,guides.ToArray());
 }
 /// <summary>Gives another object only the settings that were just changed on the first one. Words, place and size stay its own.</summary>
 public static Element Follow(Element before,Element after,Element other){
  T same<T>(T b,T a,T o)=>EqualityComparer<T>.Default.Equals(b,a)?o:a;bool words=before.Type==ShapeType.Text&&other.Type==ShapeType.Text;var b=before.Decoration??new();var a=after.Decoration??new();var d=other.Decoration??new();
  var style=d with{OutlineColor=same(b.OutlineColor,a.OutlineColor,d.OutlineColor),OutlineWidth=same(b.OutlineWidth,a.OutlineWidth,d.OutlineWidth),ShadowColor=same(b.ShadowColor,a.ShadowColor,d.ShadowColor),ShadowX=same(b.ShadowX,a.ShadowX,d.ShadowX),ShadowY=same(b.ShadowY,a.ShadowY,d.ShadowY),ShadowSoftness=same(b.ShadowSoftness,a.ShadowSoftness,d.ShadowSoftness),CornerRadius=same(b.CornerRadius,a.CornerRadius,d.CornerRadius),SoftEdge=same(b.SoftEdge,a.SoftEdge,d.SoftEdge)};
  if(words)style=style with{Vertical=same(b.Vertical,a.Vertical,style.Vertical),LineSpacing=same(b.LineSpacing,a.LineSpacing,style.LineSpacing),Underline=same(b.Underline,a.Underline,style.Underline),Strike=same(b.Strike,a.Strike,style.Strike),AutoFit=same(b.AutoFit,a.AutoFit,style.AutoFit),Case=same(b.Case,a.Case,style.Case),List=same(b.List,a.List,style.List),Tracking=same(b.Tracking,a.Tracking,style.Tracking)};
  var next=other with{Color=same(before.Color,after.Color,other.Color),GradientEnd=same(before.GradientEnd,after.GradientEnd,other.GradientEnd),Opacity=same(before.Opacity,after.Opacity,other.Opacity),Animation=same(before.Animation,after.Animation,other.Animation),AnimationSeconds=same(before.AnimationSeconds,after.AnimationSeconds,other.AnimationSeconds),Exit=same(before.Exit,after.Exit,other.Exit),ExitSeconds=same(before.ExitSeconds,after.ExitSeconds,other.ExitSeconds),Loop=same(before.Loop,after.Loop,other.Loop),LoopSeconds=same(before.LoopSeconds,after.LoopSeconds,other.LoopSeconds),Build=same(before.Build,after.Build,other.Build),Show=same(before.Show,after.Show,other.Show),Decoration=style==d?other.Decoration:style};
  if(words)next=next with{Font=same(before.Font,after.Font,other.Font),Size=same(before.Size,after.Size,other.Size),Align=same(before.Align,after.Align,other.Align),Bold=same(before.Bold,after.Bold,other.Bold),Italic=same(before.Italic,after.Italic,other.Italic),Reading=same(before.Reading,after.Reading,other.Reading)};
  return next;
 }
 /// <summary>Copies how one object looks onto another without touching its words, place or timing.</summary>
 public static Element Paint(Element from,Element to){
  var style=from.Decoration;if(style!=null&&to.Type!=ShapeType.Text)style=style with{Case=null,List=null,Tracking=0};var next=to with{Color=from.Color,GradientEnd=from.GradientEnd,Opacity=from.Opacity,Decoration=style};
  return from.Type==ShapeType.Text&&to.Type==ShapeType.Text?next with{Font=from.Font,Size=from.Size,Align=from.Align,Bold=from.Bold,Italic=from.Italic,Reading=from.Reading,TextFill=from.TextFill,FillPath=from.FillPath,TextStyles=null}:next;
 }
 /// <summary>Moves the chosen objects to a place in the stack, counted before they are taken out. Grouped objects travel together.</summary>
 public static Scene Restack(Scene scene,ISet<Guid> ids,int before){
  var moving=scene.Elements.Where(e=>ids.Contains(e.Id)).ToArray();ObjectGroups.Editable(moving);if(moving.Length==0)return scene;before=Math.Clamp(before,0,scene.Elements.Length);var under=scene.Elements.Take(before).Where(e=>!ids.Contains(e.Id));var over=scene.Elements.Skip(before).Where(e=>!ids.Contains(e.Id));Element[] next=[..under,..moving,..over];
  return next.Select(e=>e.Id).SequenceEqual(scene.Elements.Select(e=>e.Id))?scene:scene with{Elements=next};
 }
}
