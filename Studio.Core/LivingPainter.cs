namespace Studio.Core;
/// <summary>Draws one moment of a moving background into plain pixels. The same design, beat and energy always give the same picture.</summary>
public sealed partial class LivingPainter{
 public const int Wide=640,Tall=360;const double Aspect=16d/9,Full=Math.PI*2;
 readonly int w,h;readonly float[] red,green,blue,mark;float[]? red2,green2,blue2,toneAll,prior,plate;readonly ParallelOptions many=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount/2,1,6)};
 // Soft things are drawn at half size and enlarged, which looks the same and costs a quarter.
 readonly float[] half;float[]? rubbed,halfTone,along,across,halfAlong,halfAcross,pushX,pushY;float[] m;float[]? tone,sAlong,sAcross;int mw,mh;(double A,double B,double C,double D)[] copies=One;int mirror;
 static readonly (double,double,double,double)[] One=[(1,0,0,1)];
 static readonly byte[] shuffle=Shuffle();static readonly float[] shown=Enumerable.Range(0,4097).Select(i=>(float)(LivingColor.Shown(i/4096d*(i/4096d))*255)).ToArray(),light=Enumerable.Range(0,256).Select(i=>(float)LivingColor.Light(i/255d)).ToArray();
 public int Width=>w;public int Height=>h;
 public LivingPainter(int width=Wide,int height=Tall){w=width;h=height;red=new float[w*h];green=new float[w*h];blue=new float[w*h];mark=new float[w*h];half=new float[(w/2)*(h/2)];m=mark;mw=w;mh=h;}
 static byte[] Shuffle(){var a=Enumerable.Range(0,256).Select(i=>(byte)i).ToArray();uint s=2463534242;for(int i=255;i>0;i--){s^=s<<13;s^=s>>17;s^=s<<5;int j=(int)(s%(uint)(i+1));(a[i],a[j])=(a[j],a[i]);}return[..a,..a];}
 static double Dice(int i,int salt)=>(shuffle[(shuffle[(i+salt*37)&255]+(i>>8)+salt)&255]+shuffle[(i*7+salt*91)&255]/256d)/256d;
 static double Noise(double x,double y){
  double fx=Math.Floor(x),fy=Math.Floor(y);int ix=(int)((long)fx&255),iy=(int)((long)fy&255);double u=x-fx,v=y-fy;u=u*u*(3-2*u);v=v*v*(3-2*v);
  int a=shuffle[ix]+iy,b=shuffle[ix+1]+iy;double p=shuffle[a],q=shuffle[b],r=shuffle[a+1],s=shuffle[b+1];p+=(q-p)*u;r+=(s-r)*u;return(p+(r-p)*v)/255;
 }
 static double Clouds(double x,double y)=>Noise(x,y)*.55+Noise(x*2.03+17,y*2.03+5)*.3+Noise(x*4.1+3,y*4.1+29)*.15;
 static double Ease(double low,double high,double v){v=Math.Clamp((v-low)/(high-low),0,1);return v*v*(3-2*v);}
 static double Part(double v)=>v-Math.Floor(v);
 /// <summary>A gentle swell on each beat. Above 140 beats a minute it takes every second beat, so nothing ever flickers.</summary>
 public static double Pulse(double beats,double bpm){double at=Part(bpm>140?beats/2:beats);return Math.Exp(-3.2*at)*(1-Math.Exp(-14*at))*1.6;}
 static double Beats(double speed)=>64*Math.Pow(2,-4.6*speed);
 /// <summary>How present a layer is in this part of the song.</summary>
 public static double Present(string when,double energy)=>when switch{"Choruses"=>Ease(.62,.88,energy),"Quiet parts"=>1-Ease(.5,.75,energy),"Grows"=>.12+.88*Ease(.25,.95,energy),_=>1};
 static bool Soft(string kind)=>kind is "Glow" or "Smoke" or "Fire" or "Veil" or "Mist" or "Silk" or "Aurora" or "Rays" or "Soft lights" or "Wind" or "Ripple" or "Swirl" or "Shimmer";
 static (double,double,double,double)[] Copies(int n){
  if(n==0)return One;if(n==1)return[(1,0,0,1),(-1,0,0,1)];if(n==2)return[(1,0,0,1),(1,0,0,-1)];
  var made=new List<(double,double,double,double)>();for(int k=0;k<n/2;k++){double a=Full*k/(n/2),c=Math.Cos(a),s=Math.Sin(a);made.Add((c,-s,s,c));made.Add((-c,-s,-s,c));}return made.ToArray();
 }
 void Fold(ref double x,ref double y){
  if(mirror==0)return;double u=x-Aspect/2,v=y-.5;if(mirror==1)u=Math.Abs(u);else if(mirror==2)v=Math.Abs(v);else{double part=Full/(mirror/2),r=Math.Sqrt(u*u+v*v),a=Math.Atan2(v,u)-Math.PI/2;a-=Math.Floor(a/part)*part;if(a>part/2)a=part-a;a+=Math.PI/2;u=r*Math.Cos(a);v=r*Math.Sin(a);}x=u+Aspect/2;y=v+.5;
 }
 public void Paint(LivingRecipe r,double beats,double energy,byte[] bgra){
  if(bgra.Length<w*h*4)throw new ArgumentException("The picture needs more room.",nameof(bgra));var design=r.Design;if(design.Hold)beats=design.Moment??37;bool made=r.Mood==LivingMood.AsMade;var (lift,tint,cast)=LivingMood.Of(r.Mood);energy=Math.Clamp(energy,0,1);double pulse=Pulse(beats,r.Bpm);
  double gain=r.Strength*lift*(made?1:.55+.65*energy)*(1+(made?.08:.16*energy)*pulse);
  LivingColor tinted(LivingColor c){if(tint==0)return c;double k=c.Luminance/Math.Max(.05,cast.Luminance);return c.Mix(new(cast.R*k,cast.G*k,cast.B*k),tint);}
  LivingColor top=LivingColor.Read(design.Top)!.Value,bottom=LivingColor.Read(design.Bottom)!.Value;double turn=0;
  if(LivingColor.Read(r.ThemeTop) is LivingColor theme){
   var end=LivingColor.Read(r.ThemeBottom);top=theme;bottom=end??new(theme.R*.55,theme.G*.55,theme.B*.55);
   var lead=(end is LivingColor e&&e.Hsl().S>theme.Hsl().S?e:theme).Hsl();var first=design.Layers.Where(l=>!l.Hidden&&!l.Pushing&&l.Picture==null).Select(l=>LivingColor.Read(l.Color)!.Value.Hsl()).FirstOrDefault(c=>c.S>.12);if(lead.S>.08&&first.S>.12)turn=lead.H-first.H;
  }
  LivingColor dyed(string hex){var c=LivingColor.Read(hex)!.Value;if(turn!=0){var (hue,sat,l)=c.Hsl();c=LivingColor.FromHsl(hue+turn,sat,l);}return tinted(c);}
  top=tinted(top);bottom=tinted(bottom);bool paper=top.Mix(bottom,.5).Luminance>.35;
  if(design.Sky!=0)Sky(design.Sky,top,bottom);else for(int y=0;y<h;y++){var c=top.Mix(bottom,h>1?y/(h-1d):0);int row=y*w;red.AsSpan(row,w).Fill((float)c.R);green.AsSpan(row,w).Fill((float)c.G);blue.AsSpan(row,w).Fill((float)c.B);}
  int seed=0;bool clips=design.Layers.Any(l=>l.Clip&&!l.Hidden),under=false;
  foreach(var layer in design.Layers){
   seed+=53;double here=Present(layer.When,energy),swell=1+layer.Beat*1.3*pulse;if(layer.Hidden||layer.Amount<=0||here<=.004)continue;
   double phase=(layer.Reverse?-beats:beats)/Beats(layer.Speed);mirror=layer.Mirror;copies=Copies(mirror);bool two=layer.Color2!=null&&layer.Picture==null&&!layer.Pushing;Aim(Soft(layer.Kind),two||layer.Kind=="Fire",layer.Kind is "Bristle" or "Stream");
   if(layer.Pushing){Push(layer,phase,(float)(layer.Amount*here*Math.Min(1.6,swell)));continue;}
   bool photo=layer.Picture!=null;if(photo){if(!Photo(layer,phase))continue;}
   else if(layer.Painted)Stroke(layer,phase,seed,layer.Beat*pulse);else Texture(layer,phase,seed);
   if(two&&(!layer.Painted||layer.Kind is "Stamp" or "Cutout")){double t=phase*1.5;if(layer.Kind=="Cutout")Each(tone!,(x,y)=>Math.Clamp(y+.25*(Noise(x*1.6+t+seed,y*1.6)-.5),0,1));else Each(tone!,(x,y)=>Ease(.25,.75,Noise(x*1.6+t+seed,y*1.6-t*.4)));}
   Rejoin(two);
   if(layer.Cuts is{Length:>0} cuts)Rub(cuts);
   if(layer.Clip){if(under)Mask();}else if(clips){prior??=new float[w*h];mark.CopyTo(prior,0);under=true;}
   var a=dyed(layer.Color);var b=two?dyed(layer.Color2!):a;Lay(layer.Blend,photo,two,a,b,(float)(layer.Amount*here*swell*(layer.Blend=="Light"&&!photo?gain:r.Strength)),paper);
  }
  if(design.Touch is LivingTouch touch)Finishing(touch,beats);
  Finish(r,bgra);
 }
 // ---- Where a layer is drawn --------------------------------------------------------------------
 void Aim(bool soft,bool shades,bool lines){
  mw=soft?w/2:w;mh=soft?h/2:h;m=soft?half:mark;Array.Clear(m);tone=null;sAlong=sAcross=null;
  if(shades){tone=soft?halfTone??=new float[half.Length]:toneAll??=new float[mark.Length];Array.Clear(tone);}
  if(lines){sAlong=soft?halfAlong??=new float[half.Length]:along??=new float[mark.Length];sAcross=soft?halfAcross??=new float[half.Length]:across??=new float[mark.Length];}
 }
 void Rejoin(bool two){if(m==mark)return;Enlarge(half,mark);if(two&&tone!=null)Enlarge(tone,toneAll??=new float[mark.Length]);if(two)tone=toneAll;}
 void Enlarge(float[] from,float[] to){
  int fw=w/2,fh=h/2;Parallel.For(0,h,many,y=>{float v=(y+.5f)*fh/h-.5f;int y0=Math.Clamp((int)MathF.Floor(v),0,fh-1),y1=Math.Min(fh-1,y0+1);float q=Math.Clamp(v-y0,0,1);int a=y0*fw,b=y1*fw,row=y*w;for(int x=0;x<w;x++){float u=(x+.5f)*fw/w-.5f;int x0=Math.Max(0,(int)u),x1=Math.Min(fw-1,x0+1);float p=Math.Clamp(u-x0,0,1);float s=from[a+x0]+(from[a+x1]-from[a+x0])*p,t=from[b+x0]+(from[b+x1]-from[b+x0])*p;to[row+x]=s+(t-s)*q;}});
 }
 void Mask(){Parallel.For(0,h,many,y=>{for(int i=y*w,e=i+w;i<e;i++)mark[i]*=Math.Min(1,prior![i]*1.8f);});}
 void Rub(LivingCut[] cuts){
  // The rubbed-out shape is drawn like any soft stroke and taken away.
  var keep=mark;var t=tone;var one=rubbed??=new float[half.Length];Array.Clear(one);(mw,mh)=(w/2,h/2);m=one;tone=null;sAlong=sAcross=null;foreach(var c in cuts)Trail(LivingPath.Curve(c.Path),.012+.14*c.Size,(_,x,y,_,_,size,_)=>Dab(x,y,size,1.4,true));
  var full=plate??=new float[w*h];Enlarge(one,full);Parallel.For(0,h,many,y=>{for(int i=y*w,e=i+w;i<e;i++)keep[i]*=1-Math.Min(1,full[i]);});m=mark;(mw,mh)=(w,h);tone=t;
 }
 void Lay(string blend,bool photo,bool two,LivingColor a,LivingColor b,float amount,bool paper){
  float ar=(float)a.R,ag=(float)a.G,ab=(float)a.B,br=(float)b.R-ar,bg=(float)b.G-ag,bb=(float)b.B-ab;var t=two?toneAll:null;int way=blend switch{"Cover"=>1,"Shade"=>2,"Tint"=>3,_=>paper?1:0};float most=blend=="Light"?.92f:1;
  Parallel.For(0,h,many,y=>{
   for(int i=y*w,e=i+w;i<e;i++){
    float f=mark[i]*amount;if(f<=.0004f)continue;float cr=ar,cg=ag,cb=ab;if(photo){cr=red2![i];cg=green2![i];cb=blue2![i];}else if(t!=null){float k=t[i];cr+=br*k;cg+=bg*k;cb+=bb*k;}
    if(way==0){red[i]+=cr*f;green[i]+=cg*f;blue[i]+=cb*f;continue;}f=Math.Min(most,f);
    if(way==1){red[i]+=(cr-red[i])*f;green[i]+=(cg-green[i])*f;blue[i]+=(cb-blue[i])*f;}
    else if(way==2){red[i]*=1-f+cr*f;green[i]*=1-f+cg*f;blue[i]*=1-f+cb*f;}
    else{float has=.2126f*red[i]+.7152f*green[i]+.0722f*blue[i],k=has/Math.Max(.03f,.2126f*cr+.7152f*cg+.0722f*cb);red[i]+=(cr*k-red[i])*f;green[i]+=(cg*k-green[i])*f;blue[i]+=(cb*k-blue[i])*f;}
   }
  });
 }
 /// <summary>Keeps every point inside the brightness that leaves the words readable, bending instead of cutting so shapes stay visible.</summary>
 void Finish(LivingRecipe r,byte[] bgra){
  float low=(float)r.Darkest,high=(float)r.Brightest,knee=high*.6f,room=high-knee;bool capped=high<1,raised=low>0;
  Parallel.For(0,h,many,y=>{
   for(int x=0,i=y*w;x<w;x++,i++){
    float a=red[i],b=green[i],c=blue[i];float light=.2126f*a+.7152f*b+.0722f*c;
    if(capped&&light>knee){float to=knee+room*(1-MathF.Exp(-(light-knee)/room)),k=to/light;a*=k;b*=k;c*=k;}
    a=Math.Clamp(a,0,1);b=Math.Clamp(b,0,1);c=Math.Clamp(c,0,1);
    if(raised){light=.2126f*a+.7152f*b+.0722f*c;if(light<low){float k=(low-light)/(1-light);a+=(1-a)*k;b+=(1-b)*k;c+=(1-c)*k;}}
    // A trace of grain hides the steps a slow, dark blend would otherwise show.
    float grain=shuffle[(shuffle[x&255]+y*29)&255]/255f;int at=i*4;bgra[at]=(byte)(shown[(int)(MathF.Sqrt(c)*4096)]+grain*.99f);bgra[at+1]=(byte)(shown[(int)(MathF.Sqrt(b)*4096)]+grain*.99f);bgra[at+2]=(byte)(shown[(int)(MathF.Sqrt(a)*4096)]+grain*.99f);bgra[at+3]=255;
   }
  });
 }
 // ---- Textures and photos -----------------------------------------------------------------------
 void Each(float[] to,Func<double,double,double> value){int cw=mw,ch=mh;Parallel.For(0,ch,many,y=>{for(int x=0,i=y*cw;x<cw;x++,i++){double u=(x+.5)/ch,v=(y+.5)/ch;Fold(ref u,ref v);to[i]=(float)value(u,v);}});}
 void Texture(LivingLayer l,double phase,int seed){
  double k=3.4-2.6*l.Size,around=phase*Full,off=seed*3.7;
  switch(l.Kind){
   case "Mist":Each(m,(x,y)=>{double bend=Noise(x*k*.7+off,y*k*.7-phase*.5);return Ease(.36,.82,Clouds(x*k+phase*.8+off,y*k*1.25+bend*1.3));});break;
   case "Silk":Each(m,(x,y)=>{double fold=y*k*.8+.28*Math.Sin(x*1.9+around*.5+off)+.75*Noise(x*k*.45+phase*.6+off,y*.9);double s=.5+.5*Math.Sin(fold*Full);return s*s*s;});break;
   case "Water":Each(m,(x,y)=>{double a=x*k*1.8+off,b=y*k*1.8;for(int n=1;n<4;n++){a+=.7/n*Math.Cos(n*1.7*b+around*.31+n);b+=.7/n*Math.Cos(n*1.5*a+around*.23);}double line=.13/(.09+Math.Abs(Math.Sin(a+b)));return Math.Min(1,line*line*.6);});break;
   case "Aurora":{
    double[] place(double x){var p=new double[6];for(int c=0;c<3;c++){p[c]=.4+c*.13+.13*Math.Sin(x*k*.8+around*.4+c*2.1+off)+.22*(Noise(x*k*.6+c*9+off,phase*.8)-.5);p[c+3]=(.35+.65*Noise(x*k*5+c*31+off,phase*1.6))*(.3+.7*Noise(x*k*.7+c*5,phase*.9+off));}return p;}
    double height((double,double) o,double[] p,double y){double sum=0;for(int c=0;c<3;c++){double d=y-p[c];sum+=p[c+3]*(d<0?Math.Exp(d*3.4):Math.Exp(-d*15));}return Math.Min(1.2,sum);}
    if(mirror is 0 or 1 or 2){var all=Enumerable.Range(0,mw).Select(x=>{double u=(x+.5)/mh,v=0;Fold(ref u,ref v);return place(u);}).ToArray();int cw=mw,ch=mh;Parallel.For(0,ch,many,y=>{double u=0,v=(y+.5)/ch;Fold(ref u,ref v);for(int x=0,i=y*cw;x<cw;x++,i++)m[i]=(float)height(default,all[x],v);});}
    else Each(m,(x,y)=>height(default,place(x),y));break;}
   case "Rays":{double from=Aspect/2+.35*Math.Sin(around*.25+off);Each(m,(x,y)=>{double dx=x-from,dy=y+.28,angle=Math.Atan2(dx,dy),far=Math.Sqrt(dx*dx+dy*dy),beam=Noise(angle*k*3.2+phase*.7+off,3.3)*Noise(angle*k*6.5-phase*.5,11.7+off);return(.08+Ease(.12,.62,beam))*Math.Exp(-far*.95)*1.5;});break;}
   case "Stars":{int count=l.Density is double dots?(int)Math.Round(420*dots):(int)(190-120*l.Size);for(int i=0;i<count;i++){double size=Math.Max(1.15/mh,(.004+.011*l.Size)*(.5+Dice(i,seed+4)));Dab(Part(Dice(i,seed)+phase*.012)*(Aspect+.1)-.05,Dice(i,seed+1),size,(.3+.7*(.5+.5*Math.Sin((phase*(.6+Dice(i,seed+2))+Dice(i,seed+3))*Full)))*(.35+.65*Dice(i,seed+5)),false);}break;}
   case "Embers":for(int i=0;i<(l.Density is double fire?(int)Math.Round(180*fire):76);i++){double life=Part(Dice(i,seed+1)+phase*(.2+.35*Dice(i,seed+2)));Dab(Dice(i,seed)*Aspect+.05*Math.Sin((Dice(i,seed+3)+life*1.4)*Full),1.08-1.2*life,Math.Max(1.2/mh,(.006+.024*l.Size)*(.4+Dice(i,seed+4))),Math.Sin(life*Math.PI)*(.35+.65*Dice(i,seed+5)),false);}break;
   default:for(int i=0;i<24;i++){double turn=(phase*(.3+.4*Dice(i,seed+2))+Dice(i,seed+3))*Full;Disc(Dice(i,seed)*Aspect+.07*Math.Cos(turn),Dice(i,seed+1)+.05*Math.Sin(turn),(.035+.13*l.Size)*(.5+Dice(i,seed+4)),(.25+.55*(.5+.5*Math.Sin(turn*1.3)))*(.3+.5*Dice(i,seed+5)));}break;
  }
 }
 bool Photo(LivingLayer l,double phase){
  if(LivingPictures.Pixels(l.Picture!) is not (int pw,int ph,byte[] px))return false;red2??=new float[w*h];green2??=new float[w*h];blue2??=new float[w*h];Array.Fill(mark,1f);
  double around=phase*Full,zoom=1+1.3*l.Size,dx=0,dy=0;switch(l.Move){case "Still":break;case "Breathe":zoom*=1.05+.05*Math.Sin(around);break;case "Circle":zoom*=1.06;dx=.024*Math.Cos(around);dy=.024*Math.Sin(around);break;case "Rise":zoom*=1.1;dy=.04*Math.Sin(around*.5);break;default:zoom*=1.08;dx=.034*Math.Sin(around*.5);dy=.012*Math.Sin(around*.31+1);break;}
  if(l.Guide!=null){var g=Guided(l.Guide,phase);zoom*=1.12;dx=Math.Clamp(g.X,-.06,.06);dy=Math.Clamp(g.Y,-.06,.06);}
  double scale=Math.Min(pw/Aspect,ph)/zoom;
  Parallel.For(0,h,many,y=>{for(int x=0,i=y*w;x<w;x++,i++){
   double u=(x+.5)/h,v=(y+.5)/h;Fold(ref u,ref v);float sx=(float)Math.Clamp((u-Aspect/2+dx)*scale+pw/2d-.5,0,pw-1.001),sy=(float)Math.Clamp((v-.5+dy)*scale+ph/2d-.5,0,ph-1.001);int x0=(int)sx,y0=(int)sy;float p=sx-x0,q=sy-y0,a=(1-p)*(1-q),b=p*(1-q),c=(1-p)*q,e=p*q;int i0=(y0*pw+x0)*4,i1=i0+(x0+1<pw?4:0),i2=i0+(y0+1<ph?pw*4:0),i3=i2+(i1-i0);
   blue2[i]=light[px[i0]]*a+light[px[i1]]*b+light[px[i2]]*c+light[px[i3]]*e;green2[i]=light[px[i0+1]]*a+light[px[i1+1]]*b+light[px[i2+1]]*c+light[px[i3+1]]*e;red2[i]=light[px[i0+2]]*a+light[px[i1+2]]*b+light[px[i2+2]]*c+light[px[i3+2]]*e;}});
  return true;
 }
 // ---- Strokes -----------------------------------------------------------------------------------
 /// <summary>Walks a stroke in even steps, giving its place, the direction across it and how wide the pen made it.</summary>
 static void Trail((double X,double Y,double W)[] p,double size,Action<double,double,double,double,double,double,int> at,double step=.28,int most=500,bool smoothNormal=false){
  var length=new double[p.Length];for(int i=1;i<p.Length;i++)length[i]=length[i-1]+Math.Sqrt(Math.Pow((p[i].X-p[i-1].X)*Aspect,2)+Math.Pow(p[i].Y-p[i-1].Y,2));double whole=length[^1];int steps=whole==0?1:(int)Math.Clamp(Math.Ceiling(whole/(size*step)),2,most),k=1;
  for(int n=0;n<steps;n++){double s=steps==1?0:n/(steps-1d),d=s*whole;if(p.Length==1||whole==0){at(s,p[0].X*Aspect,p[0].Y,0,1,size*(.18+.82*p[0].W),n);continue;}while(k<p.Length-1&&length[k]<d)k++;var (a,b)=(p[k-1],p[k]);double gap=length[k]-length[k-1],t=gap<=0?0:Math.Clamp((d-length[k-1])/gap,0,1),dx=(b.X-a.X)*Aspect,dy=b.Y-a.Y,far=Math.Max(1e-9,Math.Sqrt(dx*dx+dy*dy));if(smoothNormal){
    var prev=p[k>1?k-2:Closed(p)?p.Length-2:0];
    var next=p[k+1<p.Length?k+1:Closed(p)?1:p.Length-1];
    // Interpolate *unit* tangents, keeping join directions continuous.
    double x1=(b.X-prev.X)*Aspect,y1=b.Y-prev.Y,x2=(next.X-a.X)*Aspect,y2=next.Y-a.Y;
    double f=(1-t)/Math.Max(1e-9,Math.Sqrt(x1*x1+y1*y1)),g=t/Math.Max(1e-9,Math.Sqrt(x2*x2+y2*y2));
    dx=x1*f+x2*g;dy=y1*f+y2*g;far=Math.Max(1e-9,Math.Sqrt(dx*dx+dy*dy));
   }
   at(s,(a.X+(b.X-a.X)*t)*Aspect,a.Y+(b.Y-a.Y)*t,-dy/far,dx/far,size*(.18+.82*(a.W+(b.W-a.W)*t)),n);}
 }
 static double Length((double X,double Y,double W)[] p){double n=0;for(int i=1;i<p.Length;i++)n+=Math.Sqrt(Math.Pow((p[i].X-p[i-1].X)*Aspect,2)+Math.Pow(p[i].Y-p[i-1].Y,2));return n;}
 static (double X,double Y,double Light) Guided(string guide,double phase){
  var g=LivingPath.Points(guide);if(g.Length<2)return(0,0,1);double t=Part(phase*.6),at=t*(g.Length-1);int i=Math.Min(g.Length-2,(int)at);double f=at-i;double x=g[i].X+(g[i+1].X-g[i].X)*f-g[0].X,y=g[i].Y+(g[i+1].Y-g[i].Y)*f-g[0].Y;
  // A closed path goes round for ever. An open one fades at its ends.
  bool closed=Math.Abs(g[0].X-g[^1].X)+Math.Abs(g[0].Y-g[^1].Y)<.09;return(x*Aspect,y,closed?1:Ease(0,.08,Math.Min(t,1-t)));
 }
 public static int SparkCount(LivingLayer layer)=>(int)Math.Clamp(16+Length(LivingPath.Curve(layer.Path!))*48,16,130);
 void Stroke(LivingLayer l,double phase,int seed,double beat){
  var p=LivingPath.Curve(l.Path!,l.Kind=="Cutout");if(p.Length==0)return;double whole=Length(p),around=phase*Full,size=(l.Kind switch{"Ribbon"=>.012+.075*l.Size,"Glow"=>.05+.24*l.Size,"Smoke"=>.05+.2*l.Size,"Ink"=>.008+.075*l.Size,"Bristle"=>.02+.13*l.Size,"Stream"=>.02+.12*l.Size,"Strings"=>.03+.13*l.Size,"Chalk"=>.01+.07*l.Size,"Stamp"=>.02+.2*l.Size,"Veil"=>.02,"Fire"=>.02+.08*l.Size,_=>.02+.16*l.Size})*(1+.22*beat);
  var guided=l.Guide==null?(X:0d,Y:0d,Light:1d):Guided(l.Guide,phase);
  (double X,double Y,double Size,double Light) move(double s,double x,double y,double nx,double ny,double r){
   double light=guided.Light;x+=guided.X;y+=guided.Y;switch(l.Move){
    case "Sway":{double by=Math.Sin(around-s*7)*(.012+Math.Min(size,.12)*.3);x+=nx*by;y+=ny*by;break;}
    case "Flow":light*=.22+.78*Math.Pow(.5+.5*Math.Cos((s*1.5-phase*2)*Full),1.5);break;
    case "Rise":y=Part((y+.3-1.6*Part(phase*.5))/1.6)*1.6-.3;break;
    case "Fall":y=Part((y+.3+1.6*Part(phase*.5))/1.6)*1.6-.3;break;
    case "Breathe":r*=1+.2*Math.Sin(around);light*=.72+.28*Math.Sin(around);break;
    case "Circle":x+=.035*Math.Cos(around);y+=.035*Math.Sin(around);break;
    case "Draw":{double t=Part(phase*.6);light*=Ease(0,.05,t/.62*1.05-s)*(1-Ease(.84,1,t));break;}
   }return(x,y,r,light);
  }
  int cw=mw,ch=mh;double shade(double s)=>.5-.5*Math.Cos((s-phase*.5)*Full);
  switch(l.Kind){
   case "Strings":Strings(l,phase,beat,size,move);return;
   case "Sparks":{int count=l.Density is double dots?(int)Math.Round(220*dots):SparkCount(l);if(count==0)return;var spots=Spots(p,count,i=>{double life=Part(Dice(i,seed)+phase*(.5+Dice(i,seed+1))),s=Dice(i,seed+2);return l.Move=="Flow"?Part(s+life*.25):s;});for(int i=0;i<count;i++){double life=Part(Dice(i,seed)+phase*(.5+Dice(i,seed+1)));var o=spots[i];double away=(Dice(i,seed+3)-.5)*2*size;var q=move(o.S,o.X+o.Nx*away,o.Y+o.Ny*away,o.Nx,o.Ny,size);double glow=q.Light*Math.Sin(life*Math.PI),x=q.X+(Dice(i,seed+4)-.5)*life*.05,y=q.Y-life*(l.Move=="Fall"?-.06:.06);
     if(l.Shape is null or "Dot")Dab(x,y,Math.Max(1.2/mh,.005+.012*Dice(i,seed+5)),glow,false,Dice(i,seed+7));else Figure(l.Shape,x,y,(.012+.02*Dice(i,seed+5))*(1+l.Size),glow,l.Shape is "Cross" or "Drop"?0:(Dice(i,seed+6)+phase*(Dice(i,seed+8)-.5))*Full);}return;}
   case "Fire":{double tall=.07+.5*l.Size;int steps=(int)Math.Clamp(whole*mh*1.6,14,900);double wide=whole<=0?.03+.08*l.Size:0;Trail(whole<=0?[(p[0].X-wide/Aspect,p[0].Y,p[0].W),(p[0].X+wide/Aspect,p[0].Y,p[0].W)]:p,Math.Max(.002,(whole+wide*2)/steps),(s,x,y,nx,ny,r,n)=>{
     double press=.18+.82*p[Math.Min(p.Length-1,(int)(s*p.Length))].W,edge=wide>0?Math.Sin(s*Math.PI):1,lick=Noise(x*13+seed,phase*9)*.6+Noise(x*31+seed,phase*15)*.4,up=tall*press*edge*(.25+1.05*lick*lick*1.6)*(1+.25*beat);var q=move(s,x,y,nx,ny,1);Hang(q.X,q.Y,up,q.Light*1.1,0,v=>.035*l.Size*Math.Sin(v*5+x*21+phase*40)*v+.05*(Noise(x*5+seed,phase*7+v)-.5)*v);},1,900);
    Blur(m,mw,mh,Math.Max(1,mh/160));After((i,x,y)=>m[i]*(.35+.95*Ease(.2,.7,Noise(x*17+seed,y*9+phase*26))));
    for(int i=0;i<18;i++){double life=Part(Dice(i,seed)+phase*(1.6+Dice(i,seed+1)));var at=p[(int)(Dice(i,seed+2)*(p.Length-1))];Dab(at.X*Aspect+.05*Math.Sin((life+Dice(i,seed+3))*Full),at.Y-tall*(.4+life*1.1),Math.Max(1.2/mh,.007*(1-life)),Math.Sin(life*Math.PI)*.8,false,.6);}return;}
   case "Stamp":Trail(p,size,(s,x,y,nx,ny,r,n)=>{var q=move(s,x,y,nx,ny,r);Figure(l.Shape??"Star",q.X,q.Y,q.Size,q.Light,l.Shape is "Cross" or "Drop"or null?.06*Math.Sin(around+n)*(l.Move=="Sway"?1:0):around*(l.Move=="Circle"?1:0)+n*.7);},2.3,60);return;
   case "Cutout":{if(p.Length<3)return;var edge=new List<(double X,double Y)>();double lit=1;for(int i=0;i<p.Length;i++){var a=p[i];var b=p[(i+1)%p.Length];{const double t=0;double x=(a.X+(b.X-a.X)*t)*Aspect,y=a.Y+(b.Y-a.Y)*t,s=(i+t)/p.Length;double wave=l.Move=="Sway"?.008*Math.Sin(around*2+x*9+y*7):0;var q=move(s,x,y+wave,0,0,size);if(l.Move is "Flow" or "Draw")q.Light=1;lit=q.Light;edge.Add((q.X,l.Move is "Rise" or "Fall"?y+(l.Move=="Rise"?-.05:.05)*Math.Sin(around*.5):q.Y));}}Fill(edge,(float)lit);Blur(m,mw,mh,(int)(l.Size*l.Size*.07*mh));return;}
   case "Veil":{double tall=.1+.55*l.Size;{int steps=(int)Math.Clamp(whole*mh*1.3,2,Math.Max(900,mw*2));Trail(p,Math.Max(.002,whole/steps),(s,x,y,nx,ny,r,n)=>{var q=move(s,x,y,nx,ny,1);double f=q.Light*(.2+.8*Noise(s*whole*16+seed,phase*2.2))*(.35+.65*Noise(s*whole*3+seed+9,phase*1.1))*Math.Clamp(r/Math.Max(.002,whole/steps),.2,1);Hang(q.X,q.Y,tall,f,shade(s));},1,Math.Max(900,mw*2));}Blur(m,mw,mh,1);return;}
  }
  Trail(p,size,(s,x,y,nx,ny,r,n)=>{var q=move(s,x,y,nx,ny,r);double glow=q.Light;if(l.Kind is "Ribbon" or "Stream"&&whole>size*1.7&&!Closed(p))glow*=.15+.85*Ease(0,.14,Math.Min(s,1-s));Dab(q.X,q.Y,q.Size,glow,true,shade(s),s*whole,nx,ny);},l.Kind=="Ribbon"?.09:.2);
  switch(l.Kind){
   case "Glow":After((i,x,y)=>Math.Pow(m[i],1.7));break;
   // A bright core inside a wide, faint halo.
   case "Ribbon":After((i,x,y)=>{double v=m[i];return .3*v+.12*v*v+.75*Math.Pow(v,5);});break;
   case "Smoke":After((i,x,y)=>m[i]*(.15+1.1*Ease(.25,.8,Clouds(x*4+phase*.7+seed,y*4+phase*1.1))));break;
   case "Ink":After((i,x,y)=>{double n=Noise(x*26+seed,y*26)*.3+Noise(x*7+phase*.5,y*7+seed)*.35,v=m[i]*1.15-n*.5,body=Ease(.02,.16,v),rim=body*(1-Ease(.12,.5,v));return body*(.52+.2*Noise(x*3+seed,y*3+phase))+rim*.4;});break;
   case "Chalk":After((i,x,y)=>Ease(.1,.5,m[i]*(.25+1.35*Noise(x*170+seed,y*170))-.34*Noise(x*75,y*75+seed)-.12*Noise(x*30,y*30))*Math.Min(1,m[i]*3));break;
   case "Bristle":{var u=sAlong!;var v=sAcross!;After((i,x,y)=>Ease(0,.2,m[i])*(.18+.95*Ease(.2,.8,Noise(v[i]*11+seed,u[i]*2.2-phase*1.5)*.65+Noise(v[i]*27+seed+40,u[i]*4-phase*1.5)*.35)));break;}
   case "Stream":{var u=sAlong!;var v=sAcross!;After((i,x,y)=>{double bend=v[i]+.25*Math.Sin(u[i]*9-around*1.4);double a=Noise(bend*5+seed,u[i]*5-phase*9),b=Noise(bend*9+seed+60,u[i]*8-phase*13);return Ease(0,.35,m[i])*(.16+1.25*Math.Pow(Ease(.35,.95,a*.6+b*.4),1.6)+.25*a);});break;}

  }
  void After(Func<int,double,double,double> f)=>Parallel.For(0,ch,many,y=>{for(int x=0,i=y*cw;x<cw;x++,i++)if(m[i]>.001f)m[i]=(float)Math.Clamp(f(i,(x+.5)/ch,(y+.5)/ch),0,1.4);});
 }
 static bool Closed((double X,double Y,double W)[] p)=>p.Length>3&&Math.Abs(p[0].X-p[^1].X)+Math.Abs(p[0].Y-p[^1].Y)<.03;
 static (double S,double X,double Y,double Nx,double Ny,double W)[] Spots((double X,double Y,double W)[] p,int count,Func<int,double> where){
  var walk=new List<(double S,double X,double Y,double Nx,double Ny,double W)>();Trail(p,1,(s,x,y,nx,ny,r,_)=>walk.Add((s,x,y,nx,ny,(r-.18)/.82)),.004,300);return Enumerable.Range(0,count).Select(i=>walk[(int)Math.Round(Math.Clamp(where(i),0,1)*(walk.Count-1))]).ToArray();
 }
 // ---- Moving what is underneath -------------------------------------------------------------------
 void Push(LivingLayer l,double phase,float amount){
  var p=LivingPath.Curve(l.Path!);if(p.Length==0)return;int n=half.Length;pushX??=new float[n];pushY??=new float[n];Array.Clear(pushX);Array.Clear(pushY);double size=.06+.36*l.Size;bool round=l.Kind is "Swirl" or "Ripple";
  Trail(p,size,(s,x,y,nx,ny,r,_)=>{
   foreach(var c in copies){double u=x-Aspect/2,v=y-.5,cx=(c.A*u+c.B*v+Aspect/2)*mh-.5,cy=(c.C*u+c.D*v+.5)*mh-.5,q=r*mh,tx=c.A*ny-c.B*nx,ty=c.C*ny-c.D*nx;
    for(int j=Math.Max(0,(int)(cy-q));j<=Math.Min(mh-1,(int)(cy+q));j++)for(int i=Math.Max(0,(int)(cx-q));i<=Math.Min(mw-1,(int)(cx+q));i++){double dx=(i-cx)/q,dy=(j-cy)/q,d=1-dx*dx-dy*dy;if(d<=0)continue;if(!round)d*=d;int k=j*mw+i;if(d<=half[k])continue;half[k]=(float)d;if(round){pushX![k]=(float)(dx*r);pushY![k]=(float)(dy*r);}else{pushX![k]=(float)tx;pushY![k]=(float)ty;}}}
  },round?1.5:.3,round?14:300);
  if(!round){int soft=Math.Max(1,mh/60);Blur(pushX,mw,mh,soft);Blur(pushY,mw,mh,soft);Blur(half,mw,mh,soft);}
  red2??=new float[w*h];green2??=new float[w*h];blue2??=new float[w*h];red.CopyTo(red2,0);green.CopyTo(green2,0);blue.CopyTo(blue2,0);double around=phase*Full,f1=Part(phase*3),f2=Part(phase*3+.5),mix=1-Math.Abs(2*f1-1);int fw=w/2,fh=h/2;
  Parallel.For(0,h,many,y=>{
   for(int x=0,i=y*w;x<w;x++,i++){
    float u=Math.Clamp((x+.5f)*fw/w-.5f,0,fw-1.001f),v=Math.Clamp((y+.5f)*fh/h-.5f,0,fh-1.001f);int a=(int)v*fw+(int)u;float pu=u-(int)u,pv=v-(int)v;float read(float[] t)=>(t[a]*(1-pu)+t[a+1]*pu)*(1-pv)+(t[a+fw]*(1-pu)+t[a+fw+1]*pu)*pv;
    float hold=read(half);if(hold<.003f)continue;double px=read(pushX!),py=read(pushY!),sx=(x+.5)/h,sy=(y+.5)/h;float r1,g1,b1;
    if(l.Kind is "Wind" or "Swirl"){
     (double,double) from(double f){if(l.Kind=="Wind"){double k=(f-.5)*hold*amount*(.05+.16*l.Size);return(sx-px*k,sy-py*k);}double t=(f-.5)*hold*amount*3.2,c=Math.Cos(t),s=Math.Sin(t),cx=sx-px,cy=sy-py;return(cx+px*c+py*s,cy-px*s+py*c);}
     var (ax,ay)=from(f1);var (bx,by)=from(f2);Look(ax,ay,out r1,out g1,out b1);Look(bx,by,out var r3,out var g3,out var b3);float k=(float)mix;r1=r3+(r1-r3)*k;g1=g3+(g1-g3)*k;b1=b3+(b1-b3)*k;
    }else if(l.Kind=="Ripple"){double far=Math.Sqrt(px*px+py*py)+1e-6,wave=Math.Sin(far*(150-90*l.Size)-around*7)*hold*amount*.026;Look(sx+px/far*wave,sy+py/far*wave,out r1,out g1,out b1);float glint=1+(float)(wave*12);r1*=glint;g1*=glint;b1*=glint;}
    else{double k=hold*amount*.09;Look(sx+(Noise(sx*13,sy*13+phase*13)-.5)*k,sy+(Noise(sx*13+50,sy*13+phase*16)-.5)*k,out r1,out g1,out b1);}
    red[i]=r1;green[i]=g1;blue[i]=b1;
   }
  });
 }
 void Look(double x,double y,out float r,out float g,out float b){float u=(float)Math.Clamp(x*h-.5,0,w-1.001),v=(float)Math.Clamp(y*h-.5,0,h-1.001);int i=(int)v*w+(int)u;float p=u-(int)u,q=v-(int)v,a=(1-p)*(1-q),c=p*(1-q),d=(1-p)*q,e=p*q;r=red2![i]*a+red2[i+1]*c+red2[i+w]*d+red2[i+w+1]*e;g=green2![i]*a+green2[i+1]*c+green2[i+w]*d+green2[i+w+1]*e;b=blue2![i]*a+blue2[i+1]*c+blue2[i+w]*d+blue2[i+w+1]*e;}
 // ---- The whole picture ---------------------------------------------------------------------------
 void Finishing(LivingTouch t,double beats){
  if(t.Camera>0){red2??=new float[w*h];green2??=new float[w*h];blue2??=new float[w*h];red.CopyTo(red2,0);green.CopyTo(green2,0);blue.CopyTo(blue2,0);double a=beats/64*Full,zoom=1/(1+t.Camera*(.09+.05*Math.Sin(a))),dx=.03*t.Camera*Math.Sin(a*.7),dy=.016*t.Camera*Math.Cos(a*.9),turn=.012*t.Camera*Math.Sin(a*.5),c=Math.Cos(turn)*zoom,s=Math.Sin(turn)*zoom;Parallel.For(0,h,many,y=>{for(int x=0,i=y*w;x<w;x++,i++){double u=(x+.5)/h-Aspect/2,v=(y+.5)/h-.5;Look(u*c-v*s+Aspect/2+dx,u*s+v*c+.5+dy,out red[i],out green[i],out blue[i]);}});}
  if(t.Bloom>0){int fw=w/2,fh=h/2;red2??=new float[w*h];foreach(var one in new[]{red,green,blue}){var small=half;Parallel.For(0,fh,many,y=>{for(int x=0;x<fw;x++){int i=y*2*w+x*2;small[y*fw+x]=(one[i]+one[i+1]+one[i+w]+one[i+w+1])*.25f;}});Blur(small,fw,fh,fh/22);Enlarge(small,red2);float k=(float)t.Bloom;Parallel.For(0,h,many,y=>{for(int i=y*w,e=i+w;i<e;i++)one[i]=one[i]*(1-k*.45f)+red2[i]*k*1.05f;});}}
  if(t.Edges>0||t.Canvas>0)Parallel.For(0,h,many,y=>{for(int x=0,i=y*w;x<w;x++,i++){double u=(x+.5)/h,v=(y+.5)/h,k=1;if(t.Edges>0){double a=(u-Aspect/2)/1.02,b=(v-.5)/.62;k-=t.Edges*.85*Ease(.3,1.25,Math.Sqrt(a*a+b*b));}if(t.Canvas>0)k*=1+t.Canvas*.75*(.45*Math.Sin(u*620)*Math.Sin(v*620)+.9*(Noise(u*120,v*22)*.5+Noise(u*22,v*120)*.5-.5));red[i]*=(float)k;green[i]*=(float)k;blue[i]*=(float)k;}});
 }
 void Blur(float[] a,int bw,int bh,int r){
  if(r<1)return;plate??=new float[w*h];var t=plate;for(int pass=0;pass<2;pass++){
   Parallel.For(0,bh,many,y=>{int row=y*bw;float sum=0;for(int x=-r;x<=r;x++)sum+=a[row+Math.Clamp(x,0,bw-1)];for(int x=0;x<bw;x++){t[row+x]=sum/(2*r+1);sum+=a[row+Math.Min(bw-1,x+r+1)]-a[row+Math.Max(0,x-r)];}});
   Parallel.For(0,bw,many,x=>{float sum=0;for(int y=-r;y<=r;y++)sum+=t[Math.Clamp(y,0,bh-1)*bw+x];for(int y=0;y<bh;y++){a[y*bw+x]=sum/(2*r+1);sum+=t[Math.Min(bh-1,y+r+1)*bw+x]-t[Math.Max(0,y-r)*bw+x];}});
  }
 }
 // ---- Marks ---------------------------------------------------------------------------------------
 void Dab(double x,double y,double size,double light,bool join,double shade=0,double s=0,double nx=0,double ny=1){
  foreach(var c in copies){
   double px=x-Aspect/2,py=y-.5,cx=(c.A*px+c.B*py+Aspect/2)*mh-.5,cy=(c.C*px+c.D*py+.5)*mh-.5,r=size*mh;if(cx+r<0||cy+r<0||r<=0)continue;int x0=Math.Max(0,(int)Math.Ceiling(cx-r)),x1=Math.Min(mw-1,(int)(cx+r)),y0=Math.Max(0,(int)Math.Ceiling(cy-r)),y1=Math.Min(mh-1,(int)(cy+r));float k=(float)(1/(r*r)),f=(float)light,d=(float)shade,near=(float)s,ax=(float)((c.A*nx+c.B*ny)/r),ay=(float)((c.C*nx+c.D*ny)/r);
   for(int j=y0;j<=y1;j++){float dy=(float)(j-cy),dd=dy*dy;int row=j*mw;for(int i=x0;i<=x1;i++){float dx=(float)(i-cx),v=1-(dx*dx+dd)*k;if(v<=0)continue;v=v*v*f;int at=row+i;ref float o=ref m[at];
    if(join){if(v<=o)continue;o=v;if(tone!=null)tone[at]=d;if(sAlong!=null){sAlong[at]=near;sAcross![at]=dx*ax+dy*ay;}}
    else{if(tone!=null)tone[at]+=(d-tone[at])*(v/(o+v+1e-6f));o+=v*(1-Math.Min(1,o));}}}
  }
 }
 void Disc(double x,double y,double size,double light){
  foreach(var c in copies){double px=x-Aspect/2,py=y-.5,cx=(c.A*px+c.B*py+Aspect/2)*mh-.5,cy=(c.C*px+c.D*py+.5)*mh-.5,r=size*mh;for(int j=Math.Max(0,(int)(cy-r));j<=Math.Min(mh-1,(int)(cy+r));j++)for(int i=Math.Max(0,(int)(cx-r));i<=Math.Min(mw-1,(int)(cx+r));i++){double d=Math.Sqrt((i-cx)*(i-cx)+(j-cy)*(j-cy))/r;if(d<1)m[j*mw+i]+=(float)(light*(1-Ease(.72,1,d))*(.75+.25*d));}}
 }
 /// <summary>Light hanging up from a point, brightest at the foot.</summary>
 void Hang(double x,double y,double tall,double light,double shade,Func<double,double>? sway=null){
  foreach(var c in copies){double px=x-Aspect/2,py=y-.5,cx=(c.A*px+c.B*py+Aspect/2)*mh,cy=(c.C*px+c.D*py+.5)*mh;int far=(int)(tall*mh);for(int n=-4;n<far;n++){double t=n/(double)far,v=n<0?light*(1+n/5d):light*Math.Pow(1-t,1.6);double lean=sway==null||n<0?0:sway(t)*mh;int i=(int)(cx-c.B*n+c.A*lean),j=(int)(cy-c.D*n+c.C*lean);if(i<0||j<0||i>=mw||j>=mh)continue;int at=j*mw+i;if(v>m[at]){m[at]=(float)v;if(tone!=null)tone[at]=(float)Math.Clamp(t*1.2,0,1);}}}
 }
 void Figure(string shape,double x,double y,double size,double light,double turn){
  double cos=Math.Cos(turn),sin=Math.Sin(turn);foreach(var c in copies){
   double px=x-Aspect/2,py=y-.5,cx=(c.A*px+c.B*py+Aspect/2)*mh-.5,cy=(c.C*px+c.D*py+.5)*mh-.5,r=Math.Max(1.5,size*mh);for(int j=Math.Max(0,(int)(cy-r));j<=Math.Min(mh-1,(int)(cy+r)+1);j++)for(int i=Math.Max(0,(int)(cx-r));i<=Math.Min(mw-1,(int)(cx+r)+1);i++){
    double a=(i-cx)/r,b=(j-cy)/r,u=c.A*a+c.C*b,v=c.B*a+c.D*b;(u,v)=(u*cos+v*sin,v*cos-u*sin);double q=shape=="Dot"?Math.Max(0,1-u*u-v*v)*Math.Max(0,1-u*u-v*v):Math.Clamp(Inside(shape,u,v)*r+.5,0,1);if(q<=0)continue;ref float o=ref m[j*mw+i];o=Math.Max(o,(float)(q*light));}
  }
 }
 /// <summary>How far inside a shape a point is, in a square from -1 to 1. Below zero is outside.</summary>
 static double Inside(string shape,double u,double v){
  double far=Math.Sqrt(u*u+v*v);switch(shape){
   case "Ring":return .09-Math.Abs(far-.85);
   case "Cross":return Math.Max(Math.Min(.1-Math.Abs(u),.97-Math.Abs(v)),Math.Min(.1-Math.Abs(v+.32),.6-Math.Abs(u)));
   case "Petal":return 1.1-Math.Sqrt(Math.Pow(Math.Abs(u)+.72,2)+v*v);
   case "Drop":return v>.35?.55-Math.Sqrt(u*u+(v-.35)*(v-.35)):(v<-.95?-1:.55*Math.Pow((v+.95)/1.3,1.25)-Math.Abs(u));
   case "Moon":return Math.Min(.9-far,Math.Sqrt((u-.42)*(u-.42)+(v+.12)*(v+.12))-.74);
   case "Snowflake":{double a=Math.Atan2(v,u),part=Math.PI/3;a-=Math.Round(a/part)*part;double x=far*Math.Cos(a),y=Math.Abs(far*Math.Sin(a)),best=Math.Min(.045-y,.96-x);foreach(var at in new[]{.42,.68}){double bx=x-at,k=Math.Clamp(bx*.5+y*.866,0,.26),dx=bx-k*.5,dy=y-k*.866;best=Math.Max(best,.045-Math.Sqrt(dx*dx+dy*dy));}return best;}
   default:{double part=Full/5,a=Math.Atan2(u,-v);a=Math.Abs(a-Math.Round(a/part)*part);double x=far*Math.Cos(a),y=far*Math.Sin(a);const double ix=.40*.80902,iy=.40*.58779,ox=.97;double ex=ix-ox,ey=iy,len=Math.Sqrt(ex*ex+ey*ey);return(ex*y-ey*(x-ox))/len;}
  }
 }
 void Fill(List<(double X,double Y)> edge,float light){
  const int fine=3;foreach(var c in copies){
   var q=edge.Select(e=>{double u=e.X-Aspect/2,v=e.Y-.5;return(X:(c.A*u+c.B*v+Aspect/2)*mh,Y:(c.C*u+c.D*v+.5)*mh);}).ToArray();int top=Math.Max(0,(int)q.Min(e=>e.Y)),low=Math.Min(mh-1,(int)q.Max(e=>e.Y));
   Parallel.For(top,low+1,many,()=>(new List<double>(),new float[mw]),(y,_,own)=>{var (cross,row)=own;Array.Clear(row);for(int k=0;k<fine;k++){double at=y+(k+.5)/fine;cross.Clear();for(int i=0;i<q.Length;i++){var a=q[i];var b=q[(i+1)%q.Length];if(a.Y<=at!=b.Y<=at)cross.Add(a.X+(at-a.Y)/(b.Y-a.Y)*(b.X-a.X));}cross.Sort();for(int i=0;i+1<cross.Count;i+=2){double l=Math.Clamp(cross[i],0,mw),r=Math.Clamp(cross[i+1],0,mw);for(int x=(int)l;x<mw&&x<r;x++)row[x]+=(float)((Math.Min(r,x+1)-Math.Max(l,x))/fine);}}for(int x=0,i=y*mw;x<mw;x++,i++)if(row[x]>0)m[i]=Math.Max(m[i],row[x]*light);return own;},_=>{});
  }
 }
}
/// <summary>Beginnings to change and make your own. Each opens in the maker as a fresh copy.</summary>
public static class LivingStarts{
 static LivingLayer T(string kind,string color,double amount,double size,double speed)=>new(Guid.NewGuid(),kind,color,amount,size,speed);
 static LivingLayer P(string kind,string color,double amount,double size,double speed,string move,string path)=>new(Guid.NewGuid(),kind,color,amount,size,speed,move,path);
 static LivingDesign D(string name,string top,string bottom,params LivingLayer[] layers)=>new(Guid.NewGuid(),name,"",top,bottom,layers);
 public static LivingDesign Blank()=>D("My background","#101A2E","#060A14");
 public static LivingDesign[] All()=>[
  D("Morning light","#3A2230","#140C1A",T("Rays","#FFC27A",.75,.55,.35),T("Mist","#B4586A",.3,.7,.3),T("Embers","#FFDCA0",.45,.3,.3)),
  D("Still water","#062430","#03101A",T("Water","#3FB6C9",.45,.6,.3),T("Mist","#1E6E8C",.5,.8,.25)),
  D("Northern night","#07122B","#04070F",T("Aurora","#3FD6A0",.7,.6,.35),T("Stars","#DCE8FF",.6,.25,.4)),
  D("Folded cloth","#26103A","#0E0618",T("Silk","#8A4FC9",.5,.65,.3),T("Soft lights","#E9A6D8",.25,.6,.3)),
  D("Evening embers","#24100A","#0B0504",T("Embers","#FF9A4A",.95,.5,.45),T("Mist","#A03A1C",.45,.6,.3)),
  D("Candlelight","#1D120C","#0A0604",T("Soft lights","#FFB765",.6,.55,.35),P("Glow","#FF9C45",.55,.75,.45,"Breathe","500,820")),
  D("Painted hills","#33406E","#C9785A",P("Glow","#FFE2A8",.75,.6,.35,"Breathe","730,430"),
   P("Cutout","#6A5A8C",.95,.12,.2,"Sway","-60,1060 -60,600 120,520 300,570 470,470 640,560 820,480 1060,590 1060,1060")with{Blend="Cover",Color2="#8C5A78"},P("Cutout","#3E3F70",1,.08,.25,"Sway","-60,1060 -60,720 160,640 360,720 560,640 760,730 940,660 1060,710 1060,1060")with{Blend="Cover",Color2="#2A2C55"},
   P("Cutout","#1C2145",1,.05,.3,"Sway","-60,1060 -60,860 200,790 430,860 660,800 880,870 1060,820 1060,1060")with{Blend="Cover",Color2="#0D1026"}),
  D("Rose window","#140F2A","#070512",P("Bristle","#C2466B",.9,.7,.25,"Sway","520,200 580,120 640,60")with{Mirror=12,Blend="Cover",Color2="#E9A04A"},P("Glow","#4A7BE0",.8,.35,.35,"Breathe","600,300")with{Mirror=12},P("Ribbon","#F3D48A",.85,.12,.3,"Still","500,330 545,240 560,130")with{Mirror=12,Beat=.4},P("Stamp","#FFE9B8",.7,.18,.3,"Breathe","555,390")with{Mirror=12,Shape="Petal"},P("Glow","#FFE6B0",.8,.25,.4,"Breathe","500,500")with{Beat=.4}),
  D("Harp strings","#10242B","#060D12",P("Veil","#2F7F86",.55,.7,.3,"Sway","-20,980 300,900 650,960 1020,890")with{Color2="#294A8C"},P("Strings","#F0D8A0",.85,.75,.45,"Still","-30,720 250,560 560,480 1030,250")with{Beat=.8,Color2="#7FD1C4"},P("Sparks","#FFF2CF",.7,.6,.4,"Still","100,620 500,470 900,300")with{When="Choruses"}),
  .. LightLooks.Collection()
 ];
}
