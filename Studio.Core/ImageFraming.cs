namespace Studio.Core;
// Source-relative crop in 1/1000 of a percent (the DrawingML unit).
// Keep at least one percent of each axis to bound pathological scaling.
public sealed record ImageCrop(int Left=0,int Top=0,int Right=0,int Bottom=0){
 public bool Valid=>Left>=0&&Top>=0&&Right>=0&&Bottom>=0&&Left<=99000&&Top<=99000&&Right<=99000&&Bottom<=99000&&(long)Left+Right<=99000&&(long)Top+Bottom<=99000;
 public (double X,double Y,double W,double H) SourceFrame(double x,double y,double w,double h){
  if(!Valid||!double.IsFinite(x)||!double.IsFinite(y)||!double.IsFinite(w)||!double.IsFinite(h)||w<=0||h<=0)throw new InvalidDataException("Invalid image crop");
  var width=w/(1-(Left+Right)/100000d);var height=h/(1-(Top+Bottom)/100000d);
  return(x-width*Left/100000d,y-height*Top/100000d,width,height);
 }
}
