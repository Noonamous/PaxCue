namespace Studio.Core;
public enum OperatorInputFocus{Show,Navigation,Editing}
public static class ShortcutRules{
 static readonly HashSet<string> Reserved=new(StringComparer.OrdinalIgnoreCase){
  "F8","F9","F10","Ctrl+F","Ctrl+O","Ctrl+S","Ctrl+Z","Ctrl+Y","Ctrl+Shift+Z","Ctrl+A","Ctrl+C","Ctrl+V","Ctrl+X","Ctrl+Shift+S","Ctrl+P","Ctrl+W","Ctrl+N"
 };
 /// <summary>Single keys that work only while the Show screen has focus.</summary>
 public static readonly string[] PlainKeys=["SPACE","ENTER","UP","DOWN","HOME","END","BACKSPACE","PERIOD","COMMA"];
 // A deliberately small safe on-console key set, independent of localized WPF names.
 public static string? Canonical(string? text){
  if(string.IsNullOrWhiteSpace(text)||text.Length>80)return null;
  var parts=text.Split('+',StringSplitOptions.TrimEntries);if(parts.Length<1||parts.Any(string.IsNullOrWhiteSpace))return null;
  bool ctrl=false,shift=false;
  foreach(var part in parts[..^1])switch(part.ToUpperInvariant()){
   case "CTRL":case "CONTROL":if(ctrl)return null;ctrl=true;break;
   case "SHIFT":if(shift)return null;shift=true;break;
   default:return null;
  }
  var key=parts[^1].ToUpperInvariant();
  bool function=key.StartsWith('F')&&int.TryParse(key.AsSpan(1),out int n)&&n is >=1 and <=24&&key=="F"+n;
  bool character=key.Length==1&&char.IsAsciiLetterOrDigit(key[0]);
  if(PlainKeys.Contains(key))return ctrl||shift?null:char.ToUpperInvariant(key[0])+key[1..].ToLowerInvariant();
  if(!function&&(!character||!ctrl))return null;
  var canonical=(ctrl?"Ctrl+":"")+(shift?"Shift+":"")+key;
  return Reserved.Contains(canonical)?null:canonical;
 }
 public static string? Problem(Workspace workspace,Shortcut shortcut,IEnumerable<Shortcut>? map=null){
  var key=Canonical(shortcut.Gesture);if(key==null)return "Reserved or unsupported gesture";
  if((map??workspace.Shortcuts??[]).Count(s=>Canonical(s.Gesture)==key)>1)return "Conflicting gesture";
  if(shortcut.Command=="take"){
   if(shortcut.PlaylistId is not Guid pl||shortcut.Target is not CuePointer pointer||pointer.CueId==Guid.Empty)return "Choose a specific playlist occurrence (old index-only bindings are disabled)";
   var list=workspace.Playlists.FirstOrDefault(p=>p.Id==pl);if(list==null||Rundown.Expand(workspace,list).Count(pointer.Matches)!=1)return "Playlist occurrence no longer resolves";
  }else if(shortcut.Command=="macro"){
   if(string.IsNullOrWhiteSpace(shortcut.Macro)||workspace.Macros.Count(m=>m.Name==shortcut.Macro)!=1)return "Macro missing or ambiguous";
  }else if(shortcut.Command is not ("next" or "previous" or "blackout" or "clear-slide" or "stop"))return "Unsupported command";
  return null;
 }
 public static Shortcut? Find(Workspace workspace,string? key){
  var canonical=Canonical(key);if(canonical==null)return null;var matches=(workspace.Shortcuts??[]).Where(s=>Canonical(s.Gesture)==canonical).Take(2).ToArray();
  return matches.Length==1&&Problem(workspace,matches[0])==null?matches[0]:null;
 }
 public static int ResolveTake(Shortcut shortcut,Guid playlist,bool browsing,IReadOnlyList<Occurrence> sequence){
  if(browsing||shortcut.PlaylistId!=playlist||shortcut.Target is not CuePointer ptr||ptr.CueId==Guid.Empty)return -1;
  int[] indexes=Enumerable.Range(0,sequence.Count).Where(i=>ptr.Matches(sequence[i])).Take(2).ToArray();return indexes.Length==1?indexes[0]:-1;
 }
}