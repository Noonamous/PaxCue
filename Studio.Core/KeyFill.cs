namespace Studio.Core;
public static class OutputStyles{
 public const string AlphaKey="Alpha key (grayscale)",PremultipliedFill="Fill (premultiplied)",StraightFill="Fill (straight)";
 public static string[] All=>["Program","Lyric banner","Green-key lyrics",AlphaKey,PremultipliedFill,StraightFill];
 public static bool SeparateKeyFill(string style)=>style is AlphaKey or PremultipliedFill or StraightFill;
 public static bool SupportsCalibration(string style)=>style!="Green-key lyrics"&&!SeparateKeyFill(style);
}
public static class KeyFill{
 // The framebuffer is already WPF premultiplied BGRA. A software grayscale
 // key and two opaque fill encodings are derived from exactly these samples.
 public static void Convert(Span<byte> bgra,string style){
  if(bgra.Length%4!=0||!OutputStyles.SeparateKeyFill(style))throw new ArgumentException("Invalid key/fill buffer");
  for(int i=0;i<bgra.Length;i+=4){
   int alpha=bgra[i+3];
   if(style==OutputStyles.AlphaKey){bgra[i]=(byte)alpha;bgra[i+1]=(byte)alpha;bgra[i+2]=(byte)alpha;}
   else if(style==OutputStyles.StraightFill){for(int c=0;c<3;c++)bgra[i+c]=alpha==0?(byte)0:(byte)Math.Min(255,(bgra[i+c]*255+alpha/2)/alpha);}
   bgra[i+3]=255;
  }
 }
}
