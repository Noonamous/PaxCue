namespace Studio.Core;
public sealed record ClearProfile(Guid Id,string Name,Plane Layers,bool StopAudio=false,bool StopTimers=false,bool StopAutomation=false,bool ClearStageNext=false,bool ClearStageMessage=false){
 public bool Valid=>Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=80&&(Layers&~Plane.All)==0&&(Layers!=Plane.None||StopAudio||StopTimers||StopAutomation||ClearStageNext||ClearStageMessage);
}
