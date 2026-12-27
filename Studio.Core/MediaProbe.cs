using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
namespace Studio.Core;
public enum ProbeStatus{Ready,Missing,Empty,Unreadable,TrimInvalid,TimedOut,Canceled,ToolUnavailable}
public sealed record MediaUse(string Path,string Where,Guid? Presentation=null,Guid? Cue=null);
public sealed record ProbeResult(string Path,ProbeStatus Status,string Detail,double Duration=0,string Format="",double Elapsed=0);
// Decodes the opening and closing seconds of a clip in a separate process that writes to a null
// sink. It opens no audio endpoint, camera, output or live layer. A pass means the file decodes;
// Windows' own playback codecs and the venue's hardware still need a rehearsal.
public static class MediaProbe{
 /// <summary>Every media file the service can reach, with each place that uses it.</summary>
 public static MediaUse[] Collect(Workspace d,Guid? playlist){
  var uses=new List<MediaUse>();var profiles=(d.MediaProfiles??[]).ToDictionary(p=>p.Path,StringComparer.OrdinalIgnoreCase);var decks=(d.MediaPlaylists??[]).ToDictionary(p=>p.Id);
  void walk(IEnumerable<Scene> scenes,IEnumerable<CueAction> actions,string where,Guid? p,Guid? c){
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var ranDecks=new HashSet<Guid>();var queue=new Queue<(CueAction A,string At)>();
   void path(string file,string at){if(!seen.Add(file))return;uses.Add(new(file,at,p,c));if(profiles.TryGetValue(file,out var profile))foreach(var m in profile.Markers??[])foreach(var a in m.Actions)queue.Enqueue((a,at+", marker "+m.Label+" at "+m.At.ToString("0.0",CultureInfo.InvariantCulture)+"s"));}
   void scene(Scene s,string at){foreach(var e in s.Elements)if(e.Type is ShapeType.Image or ShapeType.Video)path(e.Value,at);else if(e.FillPath!=null)path(e.FillPath,at);}
   foreach(var s in scenes)scene(s,where);foreach(var a in actions)queue.Enqueue((a,where));int steps=0;
   while(queue.TryDequeue(out var next)&&++steps<5000){if(next.A.Scene is Scene s)scene(s,next.At);if(next.A.Kind==ActionKind.StartMediaPlaylist&&Guid.TryParse(next.A.Argument,out var id)&&ranDecks.Add(id)&&decks.TryGetValue(id,out var deck))foreach(var item in deck.Items)path(item.Path,next.At+", playlist "+deck.Name);}
  }
  if(playlist is Guid pl){
   var order=Rundown.Expand(d,d.Playlists.Single(p=>p.Id==pl));
   foreach(var g in order.Select((o,i)=>(o,i)).GroupBy(x=>(x.o.Presentation,x.o.CueId))){var o=g.First().o;walk([o.Cue.Visual],o.Cue.Actions,o.Title+" / "+o.Cue.Name+"  #"+string.Join(", #",g.Take(6).Select(x=>x.i+1)),o.Presentation,o.CueId);}
  }else{
   foreach(var p in d.Library)foreach(var c in p.Cues)walk([c.Visual],c.Actions,p.Title+" / "+c.Name,p.Id,c.Id);
   foreach(var m in d.MediaPaths??[])if(uses.All(u=>!string.Equals(u.Path,m,StringComparison.OrdinalIgnoreCase)))uses.Add(new(m,"Media bin"));
  }
  foreach(var m in d.Macros)walk([],m.Actions,"Macro "+m.Name,null,null);foreach(var o in d.Overlays??[])walk([o.Visual],[],"Overlay "+o.Name,null,null);
  return uses.ToArray();
 }
 public static async Task<ProbeResult> CheckAsync(string path,MediaProfile? profile,string? ffmpeg,TimeSpan timeout,CancellationToken cancel=default){
  var clock=Stopwatch.StartNew();ProbeResult done(ProbeStatus s,string detail,double duration=0,string format="")=>new(path,s,detail,duration,format,clock.Elapsed.TotalSeconds);
  try{
   if(!Workspace.LocalMedia(path))return done(ProbeStatus.Unreadable,"Not a supported local media path.");
   var file=new FileInfo(path);if(!file.Exists)return done(ProbeStatus.Missing,"File not found.");if(file.Length==0)return done(ProbeStatus.Empty,"The file is empty (0 bytes).");
   var ffprobe=ffmpeg==null?null:ExternalTool.Beside(ffmpeg,"ffprobe");
   if(ffmpeg==null||!File.Exists(ffmpeg)||!File.Exists(ffprobe))return done(ProbeStatus.ToolUnavailable,"The optional FFmpeg decoder is not installed, so only the file's presence was checked.");
   using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);limit.CancelAfter(timeout);
   var info=await Run(ffprobe!,["-v","error","-protocol_whitelist","file","-show_entries","format=duration:stream=codec_type,codec_name,width,height,avg_frame_rate","-of","json",path],limit.Token);
   if(info.Exit!=0)return done(ProbeStatus.Unreadable,"Cannot be decoded: "+Reason(info.Error,path));
   double duration=0,fps=0;int w=0,h=0;string video="",audio="";
   using(var json=JsonDocument.Parse(info.Output)){
    if(json.RootElement.TryGetProperty("format",out var f)&&f.TryGetProperty("duration",out var t))double.TryParse(t.GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out duration);
    if(json.RootElement.TryGetProperty("streams",out var streams))foreach(var s in streams.EnumerateArray()){
     string text(string n)=>s.TryGetProperty(n,out var v)?v.ToString():"";
     if(text("codec_type")=="video"&&video==""){video=text("codec_name");int.TryParse(text("width"),out w);int.TryParse(text("height"),out h);var rate=text("avg_frame_rate").Split('/');if(rate.Length==2&&double.TryParse(rate[0],CultureInfo.InvariantCulture,out var a)&&double.TryParse(rate[1],CultureInfo.InvariantCulture,out var b)&&b>0)fps=a/b;}
     if(text("codec_type")=="audio"&&audio=="")audio=text("codec_name");
    }
   }
   bool image=MediaPlaylistRun.IsImage(path),sound=MediaPlaylistRun.IsAudio(path);
   if(sound&&audio==""||!sound&&video=="")return done(ProbeStatus.Unreadable,sound?"No audio stream was found.":"No picture was found.");
   var format=image?$"{video} {w}×{h}":string.Join("  ·  ",new[]{sound?"":$"{video} {w}×{h}"+(fps>0?$" {fps:0.##} fps":""),audio}.Where(x=>x!=""));
   if(!image){
    if(duration<=0)return done(ProbeStatus.Unreadable,"The length could not be read.",0,format);
    double begin=profile?.InSeconds??0,end=profile?.OutSeconds??duration;
    if(begin>=duration)return done(ProbeStatus.TrimInvalid,$"In point {begin:0.##}s is at or after the end of the clip ({duration:0.##}s).",duration,format);
    if(end>duration+.05)return done(ProbeStatus.TrimInvalid,$"Out point {end:0.##}s is after the end of the clip ({duration:0.##}s).",duration,format);
    if((profile?.Markers??[]).FirstOrDefault(m=>m.At>Math.Min(end,duration)) is MediaMarker late)return done(ProbeStatus.TrimInvalid,$"Marker {late.Label} at {late.At:0.##}s is never reached.",duration,format);
    foreach(var start in new[]{begin,Math.Max(begin,Math.Min(end,duration)-1.5)}.Distinct()){
     var pass=await Run(ffmpeg,["-v","error","-nostdin","-protocol_whitelist","file","-ss",start.ToString("0.###",CultureInfo.InvariantCulture),"-i",path,"-t","1.5","-sn","-dn","-f","null","-"],limit.Token);
     if(pass.Exit!=0||pass.Error.Trim().Length>0)return done(ProbeStatus.Unreadable,$"Decoding failed near {start:0.#}s: "+Reason(pass.Error,path),duration,format);
    }
   }else{var pass=await Run(ffmpeg,["-v","error","-nostdin","-protocol_whitelist","file","-i",path,"-frames:v","1","-f","null","-"],limit.Token);if(pass.Exit!=0||pass.Error.Trim().Length>0)return done(ProbeStatus.Unreadable,"Cannot be decoded: "+Reason(pass.Error,path),0,format);}
   return done(ProbeStatus.Ready,image?"Decoded.":"Opening and closing seconds decoded.",image?0:duration,format);
  }catch(OperationCanceledException){return cancel.IsCancellationRequested?done(ProbeStatus.Canceled,"Check canceled."):done(ProbeStatus.TimedOut,$"No result within {timeout.TotalSeconds:0.#} seconds.");}
  catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or System.ComponentModel.Win32Exception){return done(ProbeStatus.Unreadable,"Could not be checked: "+e.Message);}
 }
 static string Reason(string error,string path){var line=error.Replace(path,System.IO.Path.GetFileName(path),StringComparison.OrdinalIgnoreCase).Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).LastOrDefault()??"unknown decoder error";return line.Length>180?line[..180]+"…":line;}
 static async Task<(int Exit,string Output,string Error)> Run(string tool,string[] args,CancellationToken cancel){
  cancel.ThrowIfCancellationRequested();var info=new ProcessStartInfo(tool){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true};foreach(var a in args)info.ArgumentList.Add(a);
  using var p=Process.Start(info)??throw new IOException("The decoder did not start.");p.StandardInput.Close();try{p.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
  try{var output=Read(p.StandardOutput,cancel);var error=Read(p.StandardError,cancel);await p.WaitForExitAsync(cancel);return (p.ExitCode,await output,await error);}
  catch{try{if(!p.HasExited)p.Kill(true);}catch{}throw;}
 }
 // Drain fully so the decoder cannot stall on a full pipe, but keep only a bounded report.
 static async Task<string> Read(StreamReader r,CancellationToken cancel){var kept=new System.Text.StringBuilder();var buffer=new char[4096];int n;while((n=await r.ReadAsync(buffer.AsMemory(),cancel))>0)if(kept.Length<200_000)kept.Append(buffer,0,n);return kept.ToString();}
}
