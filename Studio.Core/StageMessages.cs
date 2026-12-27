namespace Studio.Core;
public sealed record StageMessagePreset(Guid Id,string Name,string Text,int Seconds=0){
 public bool Valid=>Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=100&&!string.IsNullOrWhiteSpace(Text)&&Text.Length<=500&&Seconds>=0&&Seconds<=3600;
 public CueAction Action()=>Valid?new(ActionKind.SetStageMessage,Argument:Text,Seconds:Seconds):throw new InvalidDataException("Invalid stage-message preset.");
}
