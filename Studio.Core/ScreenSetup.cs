namespace Studio.Core;
public enum ScreenRole{NotUsed,Audience,Stage}
/// <summary>What the operator chose for one connected screen.</summary>
public sealed record ScreenChoice(string Device,ScreenRole Role,string Name,double SafeMargin=0,OutputCalibration? Calibration=null);
/// <summary>Turns the answers from guided setup into saved screens. It never opens an output.</summary>
public static class ScreenSetup{
 static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 // Stage screens and special output styles do not take color correction; a style that cannot be reshaped keeps none at all.
 static OutputCalibration? Fit(OutputCalibration? c,bool stage,string style)=>c==null||!stage&&!OutputStyles.SupportsCalibration(style)?null:stage||style!="Program"?c with{RedGain=1,GreenGain=1,BlueGain=1,Gamma=1}:c;
 static bool Physical(DisplayProfile p)=>p.Enabled&&!string.IsNullOrWhiteSpace(p.Device);
 /// <summary>Starts from what is already saved for each screen. After that the first free screen is for the audience and the second for the stage.</summary>
 public static ScreenChoice[] Suggest(IEnumerable<string> connected,DisplayProfile[] saved){
  var list=connected.Select(d=>(Device:d,Known:saved.FirstOrDefault(p=>Physical(p)&&Same(p.Device,d)))).ToArray();bool audience=list.Any(x=>x.Known is {Stage:false}),stage=list.Any(x=>x.Known is {Stage:true});var result=new List<ScreenChoice>();
  foreach(var (device,known) in list){
   if(known!=null){result.Add(new(device,known.Stage?ScreenRole.Stage:ScreenRole.Audience,known.Name,known.SafeMargin,known.Calibration));continue;}
   var role=!audience?ScreenRole.Audience:!stage?ScreenRole.Stage:ScreenRole.NotUsed;audience|=role==ScreenRole.Audience;stage|=role==ScreenRole.Stage;result.Add(new(device,role,""));
  }return result.ToArray();
 }
 public static DisplayProfile[] Missing(DisplayProfile[] saved,IEnumerable<string> connected)=>saved.Where(p=>Physical(p)&&!connected.Any(d=>Same(d,p.Device))).ToArray();
 /// <summary>A saved screen keeps its look, stage layout and identity. One that no longer applies is turned off, never deleted.</summary>
 public static Workspace Apply(Workspace w,ScreenChoice[] choices,bool retireMissing){
  if(choices.All(c=>c.Role==ScreenRole.NotUsed))throw new InvalidDataException("Choose at least one screen for the audience or the stage.");if(choices.Select(c=>c.Device.ToUpperInvariant()).Distinct().Count()!=choices.Length)throw new InvalidDataException("A screen is listed twice.");
  var list=(w.Displays??[]).ToList();var gone=retireMissing?Missing(w.Displays??[],choices.Select(c=>c.Device)).Select(p=>p.Id).ToHashSet():[];
  foreach(var c in choices){
   bool stage=c.Role==ScreenRole.Stage;var keep=c.Role==ScreenRole.NotUsed?null:list.Where(p=>Same(p.Device,c.Device)&&p.Stage==stage).OrderByDescending(p=>p.Enabled).FirstOrDefault();
   for(int i=0;i<list.Count;i++)if(Same(list[i].Device,c.Device)&&list[i].Id!=keep?.Id)list[i]=list[i] with{Enabled=false};if(c.Role==ScreenRole.NotUsed)continue;
   string start=stage?"Stage":"Audience",name=c.Name.Trim();if(name==""){name=start;for(int n=2;list.Any(p=>p.Enabled&&p.Id!=keep?.Id&&Same(p.Name,name));n++)name=start+" "+n;}
   var shape=Fit(c.Calibration,stage,keep?.OutputStyle??"Program");
   if(keep!=null)list[list.FindIndex(p=>p.Id==keep.Id)]=keep with{Name=name,Enabled=true,SafeMargin=c.SafeMargin,Calibration=shape};else list.Add(new(Guid.NewGuid(),name,stage,c.Device,SafeMargin:c.SafeMargin,Calibration:shape));
  }
  var next=w with{Displays=list.Select(p=>gone.Contains(p.Id)?p with{Enabled=false}:p).ToArray()};next.Validate();return next;
 }
}
