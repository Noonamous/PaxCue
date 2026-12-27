namespace Studio.Core;
/// <summary>Bends a picture so its four corners land where they are put, with straight lines staying straight.</summary>
public static class CornerPin{
 public static bool Convex((double X,double Y)[] p){for(int i=0;i<4;i++){var a=p[i];var b=p[(i+1)%4];var c=p[(i+2)%4];if((b.X-a.X)*(c.Y-b.Y)-(b.Y-a.Y)*(c.X-b.X)<=.01)return false;}return true;}
 /// <summary>The nine numbers that carry a screen point back to the picture point shown there, both as fractions.</summary>
 public static double[] Inverse((double X,double Y)[] q){
  double dx1=q[1].X-q[2].X,dx2=q[3].X-q[2].X,dx3=q[0].X-q[1].X+q[2].X-q[3].X,dy1=q[1].Y-q[2].Y,dy2=q[3].Y-q[2].Y,dy3=q[0].Y-q[1].Y+q[2].Y-q[3].Y,d=dx1*dy2-dx2*dy1;
  double g=(dx3*dy2-dx2*dy3)/d,h=(dx1*dy3-dx3*dy1)/d,a=q[1].X-q[0].X+g*q[1].X,b=q[3].X-q[0].X+h*q[3].X,c=q[0].X,dd=q[1].Y-q[0].Y+g*q[1].Y,e=q[3].Y-q[0].Y+h*q[3].Y,f=q[0].Y;
  return [e-f*h,c*h-b,b*f-c*e,f*g-dd,a-c*g,c*dd-a*f,dd*h-e*g,b*g-a*h,a*e-b*dd];
 }
 public static byte[] Warp(byte[] source,int w,int h,OutputCalibration c){
  var m=Inverse(c.Corners);var result=new byte[source.Length];
  Parallel.For(0,h,y=>{
   double v=(y+.5)/h;int o=y*w*4;
   for(int x=0;x<w;x++,o+=4){
    double u=(x+.5)/w,z=m[6]*u+m[7]*v+m[8];result[o+3]=255;if(Math.Abs(z)<1e-12)continue;double sx=(m[0]*u+m[1]*v+m[2])/z*w-.5,sy=(m[3]*u+m[4]*v+m[5])/z*h-.5;
    if(sx<-.5||sy<-.5||sx>w-.5||sy>h-.5)continue;int x0=(int)Math.Floor(sx),y0=(int)Math.Floor(sy);int fx=(int)((sx-x0)*256),fy=(int)((sy-y0)*256);int xa=Math.Max(0,x0),xb=Math.Min(w-1,x0+1),ya=Math.Max(0,y0),yb=Math.Min(h-1,y0+1);
    int p00=(ya*w+xa)*4,p10=(ya*w+xb)*4,p01=(yb*w+xa)*4,p11=(yb*w+xb)*4;
    for(int k=0;k<3;k++)result[o+k]=(byte)(((source[p00+k]*(256-fx)+source[p10+k]*fx)*(256-fy)+(source[p01+k]*(256-fx)+source[p11+k]*fx)*fy)>>16);
   }
  });return result;
 }
}
