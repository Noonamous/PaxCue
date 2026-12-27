using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 string VerifyKeyFillWindows(){
  var key=new DisplayProfile(Guid.NewGuid(),"Synthetic key",false,OutputStyle:OutputStyles.AlphaKey);
  var fill=new DisplayProfile(Guid.NewGuid(),"Synthetic fill",false,OutputStyle:OutputStyles.StraightFill);
  var live=engine.State;
  OpenOutput(false,null,null,key);OpenOutput(false,null,null,fill);
  try{
   if(outputs.Count!=2||!outputs.Values.Any(s=>s.OutputStyle==OutputStyles.AlphaKey)||!outputs.Values.Any(s=>s.OutputStyle==OutputStyles.StraightFill)||engine.State!=live)throw new InvalidOperationException("Software key/fill logical windows not opened or live changed");
   return "actual separate windowed alpha-key and straight-fill logical outputs opened without changing program; hardware synchronization untested";
  }finally{foreach(var w in outputs.Keys.ToArray())w.Close();}
 }
}
