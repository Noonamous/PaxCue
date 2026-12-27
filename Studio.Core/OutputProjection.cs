using System.Runtime.CompilerServices;
namespace Studio.Core;
public static class OutputProjection{
 // One styled copy per live slide and theme, so a screen that redraws keeps its animation clock.
 static readonly ConditionalWeakTable<Scene,Dictionary<Theme,Scene>> styled=new();
 static Scene Style(Scene s,Theme t){var made=styled.GetOrCreateValue(s);lock(made){if(made.TryGetValue(t,out var known))return known;if(made.Count>=8)made.Clear();return made[t]=Builds.Routed(s,ThemeLayouts.Apply(s,t));}}
 // Projection of a program snapshot to an individual logical output. Fixed
 // stage layout and fixed look are frozen when an output is opened.
 public static Snapshot Apply(Snapshot program,DisplayProfile? profile,Scene? fixedStage,Plane? fixedMask){
  if(profile==null)return program;
  if(profile.Stage){
   if((program.StageScreens??[]).FirstOrDefault(s=>s.Display==profile.Id) is StageScreen own)return program with{StageLayout=own.Layout,StageScene=own.Scene};
   return string.IsNullOrWhiteSpace(profile.StageLayout)?program:program with{StageLayout=profile.StageLayout,StageScene=fixedStage};
  }
  var route=fixedMask==null?(program.LookRoutes??[]).FirstOrDefault(r=>r.DisplayId==profile.Id):profile.Frozen;
  // A screen that keeps its own look ignores mask steps, as it ignores look changes.
  var step=fixedMask!=null?null:(program.ScreenMasks??[]).FirstOrDefault(m=>m.Display==profile.Id)??(program.ScreenMasks??[]).FirstOrDefault(m=>m.Display==Guid.Empty);
  var s=program with{LookMask=fixedMask??route?.Planes??program.LookMask,ScreenTheme=route?.Theme,ScreenMask=step!=null?step.Scene:route?.Mask?.Layout};
  if(route?.Theme is Theme theme&&program.Layers.TryGetValue(Plane.Slide,out var slide)){var layers=program.Layers.ToDictionary(p=>p.Key,p=>p.Value);layers[Plane.Slide]=Style(slide,theme);s=s with{Layers=layers};}
  return s;
 }
}
