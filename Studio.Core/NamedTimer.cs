using System.Globalization;
namespace Studio.Core;
public enum NamedTimerMode{Countdown,CountUp,UntilLocalTime}
public sealed record NamedTimer(Guid Id,string Name,NamedTimerMode Mode,int Seconds=300,string TargetTime="12:00",bool Overrun=false,int WarnSeconds=0,string WarnColor="#F2C14E",string OverColor="#FF6257"){
 public bool Valid=>WarnSeconds is >=0 and <=86400&&System.Text.RegularExpressions.Regex.IsMatch(WarnColor??"","^#[0-9A-Fa-f]{6}$")&&System.Text.RegularExpressions.Regex.IsMatch(OverColor??"","^#[0-9A-Fa-f]{6}$")&&Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=80&&Enum.IsDefined(Mode)&&Seconds>=0&&Seconds<=86400&&(Mode!=NamedTimerMode.Countdown||Seconds>0)&&(Mode!=NamedTimerMode.UntilLocalTime||TimeSpan.TryParseExact(TargetTime,@"hh\:mm",CultureInfo.InvariantCulture,out var time)&&time>=TimeSpan.Zero&&time<TimeSpan.FromDays(1));
}
public sealed record TimerRuntime(Guid Id,string Name,NamedTimerMode Mode,double InitialSeconds,double StoredSeconds,DateTimeOffset Anchor,bool Running,bool Overrun=false,int WarnSeconds=0,string WarnColor="#F2C14E",string OverColor="#FF6257"){
 /// <summary>Null keeps the color of the design. Past zero the timer counts up with a minus sign when it was set to.</summary>
 public string? Alert(DateTimeOffset now){if(Mode==NamedTimerMode.CountUp)return WarnSeconds>0&&Value(now)>=WarnSeconds?WarnColor:null;double v=Value(now);return v<=0?OverColor:WarnSeconds>0&&v<=WarnSeconds?WarnColor:null;}
 public double Value(DateTimeOffset now){double elapsed=Running?Math.Max(0,(now-Anchor).TotalSeconds):0;return Mode==NamedTimerMode.CountUp?Math.Min(359999,StoredSeconds+elapsed):Math.Max(Overrun?-359999:0,StoredSeconds-elapsed);}
 public string Format(DateTimeOffset now){double v=Value(now);long sec=(long)(Mode==NamedTimerMode.CountUp?Math.Floor(v):Math.Ceiling(v));string sign=sec<0?"-":"";sec=Math.Abs(sec);return $"{sign}{sec/3600:00}:{sec/60%60:00}:{sec%60:00}";}
 public TimerRuntime Pause(DateTimeOffset now)=>this with{StoredSeconds=Value(now),Anchor=now,Running=false};
 public TimerRuntime Resume(DateTimeOffset now)=>!Running&&(Value(now)>0||Overrun)||!Running&&Mode==NamedTimerMode.CountUp?this with{Anchor=now,Running=true}:this;
 public TimerRuntime Add(double seconds,DateTimeOffset now)=>this with{StoredSeconds=Math.Clamp(Value(now)+seconds,Overrun?-359999:0,359999),Anchor=now};
 public TimerRuntime Reset(DateTimeOffset now)=>this with{StoredSeconds=Mode==NamedTimerMode.CountUp?0:InitialSeconds,Anchor=now,Running=false};
 public static TimerRuntime Start(NamedTimer definition,DateTimeOffset now){
  if(!definition.Valid)throw new InvalidDataException("Invalid named timer");
  double seconds=definition.Mode switch{NamedTimerMode.CountUp=>0,NamedTimerMode.UntilLocalTime=>Until(definition.TargetTime,now),_=>definition.Seconds};
  return new(definition.Id,definition.Name,definition.Mode,seconds,seconds,now,true,definition.Overrun,definition.WarnSeconds,definition.WarnColor,definition.OverColor);
 }
 static double Until(string target,DateTimeOffset now){
  var time=TimeSpan.ParseExact(target,@"hh\:mm",CultureInfo.InvariantCulture);var zone=TimeZoneInfo.Local;var local=TimeZoneInfo.ConvertTime(now,zone);
  var date=DateTime.SpecifyKind(local.Date.Add(time),DateTimeKind.Unspecified);if(date<=local.DateTime)date=date.AddDays(1);
  while(zone.IsInvalidTime(date))date=date.AddMinutes(1);
  var offset=zone.IsAmbiguousTime(date)?zone.GetAmbiguousTimeOffsets(date).Max():zone.GetUtcOffset(date);return Math.Max(0,(new DateTimeOffset(date,offset)-now).TotalSeconds);
 }
}
