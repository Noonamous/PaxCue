using System.Text.Json;
namespace Studio.Core;
/// <summary>
/// Each portable PaxCue has its own folder, so a new version starts with nothing. This reads
/// what an earlier folder remembered. The earlier folder is never written to, and nothing that
/// opens a connection or admits a person comes along: network control, lighting input and
/// people have to be set up again on purpose.
/// </summary>
public sealed record PriorSettings(string Home,SessionPreferences Preferences,string[] Inside,string[] Missing,bool LeftBehind,SongUse[] Songs,int Drafts){
 public static PriorSettings Read(string chosen,string current){
  if(!LocalPath.Here(chosen)||!Directory.Exists(chosen))throw new InvalidDataException("Choose a PaxCue folder on this computer.");
  var home=Path.TrimEndingDirectorySeparator(Path.GetFullPath(chosen));
  // People reasonably pick the folder they see: the app, its Release folder or its Preferences folder.
  if(Path.GetFileName(home).ToUpperInvariant() is "RELEASE" or "PREFERENCES"&&Path.GetDirectoryName(home) is {} above)home=above;
  if(string.Equals(home,Path.TrimEndingDirectorySeparator(Path.GetFullPath(current)),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("That is this PaxCue folder. Choose the earlier one.");
  var file=new FileInfo(Path.Combine(home,"Preferences","session.json"));
  if(!file.Exists)throw new InvalidDataException("No PaxCue settings were found in that folder. Choose the folder that holds Launch PaxCue.cmd.");
  if(file.Length>256_000||(file.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("The settings in that folder could not be read.");
  SessionPreferences old;
  try{old=JsonSerializer.Deserialize<SessionPreferences>(File.ReadAllBytes(file.FullName)) is {Version:1} p?p.Normalize():throw new JsonException();}
  catch(JsonException){throw new InvalidDataException("The settings in that folder could not be read.");}
  var recent=old.Recent??[];var kept=recent.Where(r=>File.Exists(r.Path)).ToArray();
  var inside=kept.Where(r=>Path.GetFullPath(r.Path).StartsWith(home+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)).Select(r=>r.Path).ToArray();
  int drafts=0;var folder=Path.Combine(home,"Recovery");try{if(Directory.Exists(folder))drafts=Directory.EnumerateFiles(folder,"*.recovery*.json").Take(200).Count();}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
  return new(home,old with{Recent=kept,People=null,Network=null,Lighting=null,SetupComplete=null},inside,recent.Except(kept).Select(r=>r.Path).ToArray(),
   old.People is{Length:>0}||old.Network!=null||old.Lighting!=null,SongUsage.Read(Path.Combine(home,"Preferences","song-usage.json")),drafts);
 }
 /// <summary>What this folder should remember. Connections and people already set up here stay.</summary>
 public SessionPreferences Onto(SessionPreferences here)=>Preferences with{SetupComplete=true,Theme=Preferences.Theme??"Classic",SoundDelay=Preferences.SoundDelay??here.SoundDelay,People=here.People,Network=here.Network,Lighting=here.Lighting,
  Recent=[..(here.Recent??[]).Concat(Preferences.Recent??[]).DistinctBy(r=>r.Path,StringComparer.OrdinalIgnoreCase).Take(12)]};
 public SongUse[] SongsOnto(SongUse[] here)=>here.Concat(Songs).Where(s=>s?.Ccli is not null).DistinctBy(s=>(s.Day,s.Ccli)).OrderBy(s=>s.Day).TakeLast(20_000).ToArray();
}
