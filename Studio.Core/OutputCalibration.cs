namespace Studio.Core;
public sealed record OutputCalibration(double MaskLeft=0,double MaskTop=0,double MaskRight=0,double MaskBottom=0,double FeatherLeft=0,double FeatherTop=0,double FeatherRight=0,double FeatherBottom=0,double Brightness=1,bool FlipHorizontal=false,bool FlipVertical=false,double RedGain=1,double GreenGain=1,double BlueGain=1,double Gamma=1,double TopLeftX=0,double TopLeftY=0,double TopRightX=0,double TopRightY=0,double BottomLeftX=0,double BottomLeftY=0,double BottomRightX=0,double BottomRightY=0,double SpanX=0,double SpanY=0,double SpanSize=1){
 /// <summary>This output shows only part of the picture, so several projectors can share one wide image.</summary>
 public bool HasSpan=>SpanSize!=1;
 /// <summary>One screen of a row, overlapping its neighbours by a tenth of a screen, with matching soft edges. The row shows a wide band across the middle of the picture, never stretched.</summary>
 public OutputCalibration InRow(int index,int count){
  if(count is <1 or >4||index<0||index>=count)throw new ArgumentOutOfRangeException(nameof(index));if(count==1)return this with{SpanX=0,SpanY=0,SpanSize=1,FeatherLeft=0,FeatherRight=0};
  const double overlap=.1;double size=1/(count-(count-1)*overlap);return this with{SpanSize=size,SpanX=Math.Min(1-size,index*size*(1-overlap)),SpanY=(1-size)/2,FeatherLeft=index>0?overlap:0,FeatherRight=index<count-1?overlap:0,MaskLeft=0,MaskRight=0};
 }
 /// <summary>How much black covers a soft edge at a point from its dark side (0) to its clear side (1), so two overlapped projectors add up to even light.</summary>
 public static double BlendShade(double at)=>1-Math.Pow(Math.Clamp(at,0,1),1/2.2);

 public bool HasCorners=>new[]{TopLeftX,TopLeftY,TopRightX,TopRightY,BottomLeftX,BottomLeftY,BottomRightX,BottomRightY}.Any(v=>v!=0);
 /// <summary>Where each corner of the picture lands, as fractions of the screen: top left, top right, bottom right, bottom left.</summary>
 public (double X,double Y)[] Corners=>[(TopLeftX,TopLeftY),(1+TopRightX,TopRightY),(1+BottomRightX,1+BottomRightY),(BottomLeftX,1+BottomLeftY)];
 public bool HasColor=>RedGain!=1||GreenGain!=1||BlueGain!=1||Gamma!=1;public bool Valid=>new[]{RedGain,GreenGain,BlueGain}.All(v=>double.IsFinite(v)&&v>=0&&v<=1.5)&&double.IsFinite(Gamma)&&Gamma>=.5&&Gamma<=2.5&&new[]{MaskLeft,MaskTop,MaskRight,MaskBottom,FeatherLeft,FeatherTop,FeatherRight,FeatherBottom}.All(v=>double.IsFinite(v)&&v>=0&&v<=.35)&&MaskLeft+MaskRight+FeatherLeft+FeatherRight<.95&&MaskTop+MaskBottom+FeatherTop+FeatherBottom<.95&&double.IsFinite(Brightness)&&Brightness>=.1&&Brightness<=1&&new[]{TopLeftX,TopLeftY,TopRightX,TopRightY,BottomLeftX,BottomLeftY,BottomRightX,BottomRightY}.All(v=>double.IsFinite(v)&&Math.Abs(v)<=.4)&&double.IsFinite(SpanX)&&double.IsFinite(SpanY)&&double.IsFinite(SpanSize)&&SpanSize>=.2&&SpanSize<=1&&SpanX>=0&&SpanY>=0&&SpanX+SpanSize<=1+1e-9&&SpanY+SpanSize<=1+1e-9&&CornerPin.Convex(Corners);
}
