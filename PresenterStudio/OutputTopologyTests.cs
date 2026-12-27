using Studio.Core;
namespace PresenterStudio;
public static class OutputTopologyTests{
 public static void Run(Action<bool,string> need){
  var bounds=new MonitorBounds(1920,0,1920,1080);
  var audience=new MonitorIdentity("AUD",false,bounds);var stage=new MonitorIdentity("STG",false,new(3840,0,1920,1080));var primary=new MonitorIdentity("PC",true,new(0,0,1920,1080));var observed=new RoutePlacement("AUD",bounds);
  need(OutputTopology.CanRetain(audience,false,[primary,audience],observed,1),"unchanged audience maintained after unrelated loss");
  need(!OutputTopology.CanRetain(stage,true,[primary,audience,stage],new("STG",stage.Bounds),1),"physical stage always requires explicit reopen after topology event");
  need(!OutputTopology.IsCorrect(audience,[primary,stage],observed)&&!OutputTopology.IsCorrect(audience,[primary,audience with{Primary=true}],observed),"missing or primary display refused");
  need(!OutputTopology.IsCorrect(audience,[primary,audience with{Bounds=new(0,0,1920,1080)}],observed)&&!OutputTopology.IsCorrect(audience,[primary,audience],new("PC",primary.Bounds))&&!OutputTopology.IsCorrect(audience,[primary,audience],new("AUD",new(1921,0,1920,1080))),"moved display or relocated physical window refused");
  need(!OutputTopology.IsCorrect(audience,[primary,audience,audience],observed)&&!OutputTopology.CanRetain(audience,false,[primary,audience],observed,2)&&!OutputTopology.IsCorrect(audience,[primary,audience],null),"ambiguous assignment or unverifiable placement refused");
  need(OutputTopology.IsCorrect(stage,[primary,audience,stage],new("STG",stage.Bounds)),"explicit stage placement verified only on exact non-primary route");
 }
}