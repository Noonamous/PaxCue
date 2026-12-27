using System.Text.Json.Serialization;
namespace Studio.Core;

// Optional fields keep the JSON and content marks of older designs intact.
public sealed record LightPath(int Count=6,double Width=.5,double Glow=.28,double Bend=.5,
 double Ripple=.35,double Taper=.45,double X=.5,double Y=.5,double Zoom=.5,double Angle=.5){
 [JsonIgnore] public bool Valid=>Count is >=1 and <=24 &&
  new[]{Width,Glow,Bend,Ripple,Taper,X,Y,Zoom,Angle}.All(x=>x is >=0 and <=1);
}
public static class LightLooks{
 public static readonly string[] Paths=["Wave","Arc","Fan","Orbit","Cascade","Horizon"];
 public static readonly string[] Routes=[
  "-120,700 120,500 370,390 660,660 900,540 1120,280",
  "-120,960 170,530 500,290 830,530 1120,960",
  "-120,920 280,500 475,520 740,410 1120,80",
  "810,500 768,675 655,803 500,850 345,803 232,675 190,500 232,325 345,197 500,150 655,197 768,325 810,500",
  "300,-160 400,230 600,420 610,740 460,1150",
  "-120,780 270,730 620,745 870,680 1120,650"];
 public static readonly string[] Skies=["Vertical","Diagonal","Across","Sunrise","Halo"];
 public static readonly (string Name,string Top,string Bottom,string A,string B)[] Palettes=[
  ("Lagoon","#061225","#123F52","#34C9CA","#FFE6B0"),
  ("Vesper","#1C0F30","#452049","#FF9868","#B593FF"),
  ("Cobalt","#060D20","#192B5D","#547DFF","#78EEFF"),
  ("Dawn","#341738","#A94A38","#FFBE79","#FFECCC"),
  ("Grove","#071D21","#16584E","#5BDC99","#C7F6DF"),
  ("Pearl","#111422","#3D425B","#CECAFF","#FFF3DE")];
 public static LivingLayer Line(int path,int palette,LightPath settings,double spread=.54,double amount=.65)=>
  new(Guid.NewGuid(),"Strings",Palettes[palette].A,amount,spread,.28,"Still",Routes[path],Color2:Palettes[palette].B,Line:settings);
 public static LivingLayer Dust(string color,double density=.25)=>new(Guid.NewGuid(),"Stars",color,.45,.12,.32,Density:density);
 public static LivingDesign[] Collection(){
  LivingDesign design(string name,int p,int sky,params LivingLayer[] layers)=>
   new(Guid.NewGuid(),name,"",Palettes[p].Top,Palettes[p].Bottom,layers,Sky:sky);
  LivingLayer haze(string color,string at,double size=.9)=>new(Guid.NewGuid(),"Glow",color,.22,size,.16,"Breathe",at);
  return [
   design("First Light",0,3,haze("#40A6B0","860,700"),Dust("#FFF3D9"),Line(0,0,new(9,.32,.59,.41,.44,.62,Y:.64),.67)),
   design("Solar halo",3,4,haze("#FFAC65","500,500"),Line(3,3,new(4,.36,.65,.5,.16,0,Zoom:.56),.22,.75)),
   design("Indigo folds",2,1,Line(4,2,new(17,.21,.19,.54,.52,.1,X:.23,Angle:.45),.95,.5),
      Line(4,2,new(9,.31,.34,.58,.29,.24,X:.84,Angle:.59),.72,.38) with{Reverse=true}),
   design("Afterglow",1,3,haze("#E97966","250,860"),Dust("#FEDDBF",.36),
      Line(5,1,new(3,.69,.92,.47,.18,.7,Y:.54),.31,.82)),
   design("Sanctuary",4,4,Line(1,4,new(13,.24,.22,.35,.08,.16,Zoom:.44),.9,.48),
      Line(1,4,new(5,.33,.32,.48,.13,.42,Y:.64,Angle:1),.34,.52)),
   design("Silk fan",5,1,Dust("#FFFCEE",.18),Line(2,5,new(21,.14,.12,.68,.73,.22),.98,.46))
  ];
 }
}

public sealed partial class LivingPainter{
 void Sky(int mode,LivingColor a,LivingColor b){
  Parallel.For(0,h,many,y=>{
   float v=(y+.5f)/h;
   for(int x=0,i=y*w;x<w;x++,i++){
    float u=(x+.5f)/w,dx=(u-.5f)*1.45f,dy=v-(mode==3?1.1f:.5f);
    float t=mode switch{1=>(u+v)*.5f,2=>u,_=>Math.Max(0,1-MathF.Sqrt(dx*dx+dy*dy))};
    red[i]=(float)a.R+t*(float)(b.R-a.R);green[i]=(float)a.G+t*(float)(b.G-a.G);blue[i]=(float)a.B+t*(float)(b.B-a.B);
   }
  });
 }
 // Smooth the centreline first. Offset its unit normals continuously, never
 // assign a whole brush stamp's tangent or phase to a patch of screen pixels.
 delegate (double X,double Y,double Size,double Light) MotionAt(double s,double x,double y,double nx,double ny,double r);
 void Strings(LivingLayer l,double phase,double beat,double size,MotionAt move){
  var p=LivingPath.Fine(l.Path!);double length=Length(p);
  if(length<.0001){Dab(p[0].X*Aspect,p[0].Y,Math.Max(.002,size*.1),1,true);return;}
  var path=l.Line;int count=path?.Count??6;
  double around=phase*Full,zoom=Math.Pow(2,((path?.Zoom??.5)-.5)*2),
   turn=((path?.Angle??.5)-.5)*Full,c=Math.Cos(turn)*zoom,sn=Math.Sin(turn)*zoom;
  double width=path==null?.05*size:.00065+.015*path.Width*path.Width;
  bool loop=Closed(p);double strength=path==null?.035+.16*beat:.14*path.Ripple+.16*beat;
  // Bound the work even for a dense mirrored scribble. Smooth arc-length
  // samples also avoid variable speed at freehand control points.
  int n=(int)Math.Clamp(length*mh/8,72,Math.Max(132,18000/count/copies.Length));
  var points=new (double X,double Y,double R,double A,double Shade)[count];
  Trail(p,size,(u,x,y,nx,ny,r,index)=>{
   double edge=loop?1:Math.Sin(u*Math.PI);
   var q=move(u,x,y,nx,ny,r);
   double bend=((path?.Bend??.5)-.5)*.54*(loop?1:edge);
   double shade=.5-.5*Math.Cos((u-phase*.5)*Full);
   for(int k=0;k<count;k++){
    double strand=count==1?0:(2d*k/(count-1)-1)*.78;
    double frequency=path==null?9+k*3:6+15d*k/count;
    double cycle=loop?Math.Round(length*frequency/Full)*Full:length*frequency;
    double wave=edge*strength*Math.Sin(u*cycle+(phase*(path==null?14:4)+k*.17)*Math.PI)*(.6+.4*Math.Sin(around+k));
    double off=q.Size*(strand+wave)+bend;
    double px=q.X+nx*off-Aspect/2,py=q.Y+ny*off-.5;
    double xx=c*px-sn*py+Aspect*(path?.X??.5),yy=sn*px+c*py+(path?.Y??.5);
    double light=q.Light*(.6+.4*Math.Sin(around*1.5+k*1.9+u*(loop?Full:4*length)));
    double taper=1-(path?.Taper??0)*(1-edge);
    if(path!=null)light=.54*q.Light+.46*light;
    double radius=width*zoom*(q.Size/size)*taper;
    var prev=points[k];
    if(index!=0&&Math.Abs(prev.Y-yy)<.8*zoom)
     Segment(prev.X,prev.Y,xx,yy,(prev.R+radius)*.5,prev.A,light,prev.Shade,shade,path?.Glow??0);
    points[k]=(xx,yy,radius,light,shade);
   }
  },length/(size*n),n,true);
 }
 // Analytic distance to a finite segment at pixel centres. A normalized
 // footprint integrates thin filaments at thumbnail scale. The optional
 // broad light is additive and independent of the sharp centre.
 static readonly float[] falloff=Enumerable.Range(0,2305).Select(i=>MathF.Exp(-i/256f)).ToArray();
 void Segment(double x,double y,double x2,double y2,double width,double a,double b,double t0,double t1,double glow){
  float radius=(float)(width*mh),sq=radius*radius+.165f,inv=1/sq,energy=radius/MathF.Sqrt(sq);
  float halo=(float)glow,hinv=inv/(float)(4+glow*16),reach=3*MathF.Sqrt(halo>0?1/hinv:sq);
  if(energy<=.001f)return;
  foreach(var c in copies){
   float x0=(float)((c.A*(x-Aspect/2)+c.B*(y-.5)+Aspect/2)*mh-.5);
   float y0=(float)((c.C*(x-Aspect/2)+c.D*(y-.5)+.5)*mh-.5);
   float dx=(float)((c.A*(x2-x)+c.B*(y2-y))*mh),dy=(float)((c.C*(x2-x)+c.D*(y2-y))*mh);
   float d=1/Math.Max(.00001f,dx*dx+dy*dy);
   int left=Math.Max(0,(int)MathF.Ceiling(x0+Math.Min(dx,0)-reach)),right=Math.Min(mw-1,(int)(x0+Math.Max(dx,0)+reach));
   int bottom=Math.Min(mh-1,(int)(y0+Math.Max(dy,0)+reach));
   for(int row=Math.Max(0,(int)MathF.Ceiling(y0+Math.Min(dy,0)-reach));row<=bottom;row++){
    float py=row-y0;
    int start=left,end=right;
    // Intersect the scanline with the extended segment strip. Adjacent
    // strips overlap by a small round join, even through tight curves.
    float len=MathF.Sqrt(dx*dx+dy*dy);
    if(len>.01f && Math.Abs(dx)>.01f){
     float xmid=x0+(.5f*len*len-py*dy)/dx;
     float half=(.5f*len+Math.Min(reach,1.6f+reach*.14f))*len/Math.Abs(dx);
     start=Math.Max(left,(int)MathF.Ceiling(xmid-half));end=Math.Min(right,(int)(xmid+half));
    }
    for(int col=start,i=row*mw+start;col<=end;col++,i++){
     float px=col-x0,u=Math.Clamp((px*dx+py*dy)*d,0,1),ex=px-u*dx,ey=py-u*dy;
     float dist=(ex*ex+ey*ey)*256;
     int j=(int)(dist*inv);float alpha=j<2304?falloff[j]:0;
     if(halo>0){int g=(int)(dist*hinv);if(g<2304)alpha+=.18f*halo*falloff[g];}
     float value=alpha*energy*((float)a+u*(float)(b-a));
     if(value<=m[i])continue;
     m[i]=value;if(tone!=null)tone[i]=(float)t0+u*(float)(t1-t0);
    }
   }
  }
 }
}
