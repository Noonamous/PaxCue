namespace Studio.Core;
public static class OutputColor{
 // Opaque SDR BGR(A) software correction. A LUT avoids per-pixel exponentiation.
 public static void Convert(Span<byte> pixels,OutputCalibration c){
  if(!c.Valid||pixels.Length%4!=0)throw new ArgumentException("Invalid output color calibration");
  byte[] Table(double gain)=>Enumerable.Range(0,256).Select(x=>(byte)Math.Clamp(Math.Round(Math.Pow(x/255.0,1/c.Gamma)*gain*255),0,255)).ToArray();
  var b=Table(c.BlueGain);var g=Table(c.GreenGain);var r=Table(c.RedGain);
  for(int i=0;i<pixels.Length;i+=4){pixels[i]=b[pixels[i]];pixels[i+1]=g[pixels[i+1]];pixels[i+2]=r[pixels[i+2]];}
 }
}
