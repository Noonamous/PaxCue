namespace Studio.Core;
public static class CueHotkeys{
 public static bool Valid(string s)=>s.Length==1&&char.IsAsciiLetterOrDigit(s[0]);
 /// <summary>The first slide of the next group with this preset's name. "Verse" also finds "Verse 2"; pressing again goes on to the next one.</summary>
 public static int FindGroup(IReadOnlyList<Occurrence> sequence,int cursor,string key,IEnumerable<GroupPreset>? presets,Guid? scopeEntry=null){
  if(!Valid(key)||sequence.Count==0||presets?.FirstOrDefault(g=>string.Equals(g.Hotkey,key,StringComparison.OrdinalIgnoreCase)) is not GroupPreset preset)return -1;
  var entry=scopeEntry??(cursor>=0&&cursor<sequence.Count?sequence[cursor].Entry:sequence[0].Entry);var starts=new List<int>();int last=-1;
  for(int i=0;i<sequence.Count;i++){var o=sequence[i];if(o.Entry!=entry){last=-1;continue;}if(o.GroupIndex==last||o.Cue.Disabled)continue;last=o.GroupIndex;if(preset.Matches(o.Section))starts.Add(i);}
  if(starts.Count==0)return -1;int next=starts.FindIndex(i=>i>cursor);return next>=0?starts[next]:starts[0];
 }
 public static int Find(IReadOnlyList<Occurrence> sequence,int cursor,string key,Guid? scopeEntry=null){
  if(!Valid(key)||sequence.Count==0)return -1;var entry=scopeEntry??(cursor>=0&&cursor<sequence.Count?sequence[cursor].Entry:sequence[0].Entry);
  var indexes=Enumerable.Range(0,sequence.Count).Where(i=>!sequence[i].Cue.Disabled&&sequence[i].Entry==entry&&string.Equals(sequence[i].Cue.Hotkey,key,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(indexes.Length==0)return -1;var next=indexes.FirstOrDefault(i=>i>cursor,-1);return next>=0?next:indexes[0];
 }
}
