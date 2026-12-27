namespace Studio.Core;
public enum BackgroundMotion{Static,Drift,Pulse}
public sealed record BackgroundEffect(string? EndColor=null,double Angle=45,double Vignette=0,BackgroundMotion Motion=BackgroundMotion.Static,double Period=20,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]LivingUse? Living=null){
 public bool Valid=>(EndColor==null||EndColor.Length is 7 or 9&&EndColor[0]=='#'&&EndColor[1..].All(Uri.IsHexDigit))&&double.IsFinite(Angle)&&Angle is >=0 and <=360&&double.IsFinite(Vignette)&&Vignette is >=0 and <=1&&Enum.IsDefined(Motion)&&double.IsFinite(Period)&&Period is >=5 and <=120&&(Motion==BackgroundMotion.Static||EndColor!=null)&&(Living==null||Living.Valid);
 public bool Animated=>Living!=null?!Living.Design.Hold:Motion!=BackgroundMotion.Static&&EndColor!=null;
 public (double Angle,double Stop) At(double elapsed){
  double phase=Animated&&double.IsFinite(elapsed)?Math.Sin(elapsed*2*Math.PI/Period):0;
  return (Angle+(Motion==BackgroundMotion.Drift?phase*35:0),Motion==BackgroundMotion.Pulse?.82+phase*.16:1);
 }
}
