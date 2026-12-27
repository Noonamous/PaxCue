namespace Studio.Core;
public static class ChordFormatter{
 public static string Render(Scene? scene,string? key=null,ChordDisplay format=ChordDisplay.Letters,bool lyrics=true){
  if(scene==null)return "";
  return string.Join("\n",scene.Elements.Where(e=>e.Type==ShapeType.Text&&!e.Hidden).Select(e=>RenderElement(e,key,format,lyrics)));
 }
 public static string RenderElement(Element e,string? key=null,ChordDisplay format=ChordDisplay.Letters,bool lyrics=true){
  var lines=e.Value.Split('\n');var result=new List<string>();int at=0;
  foreach(var line in lines){
   var words=line.Replace('\u200b',' ').Replace('\u2001',' ').Replace('\r',' ');
   var marks=(e.Chords??[]).Where(m=>m.Start>=at&&m.Start<=at+line.Length).OrderBy(m=>m.Start).ToArray();
   var row="";
   // A chord that leads in before a word gets room of its own, so the next one still sits on its syllable.
   int moved=0;foreach(var m in marks){if(m.End==m.Start&&m.Start-at<line.Length&&!char.IsWhiteSpace(line[m.Start-at])&&line[m.Start-at] is not('\u200b' or '\u2001')){int put=Math.Max(m.Start-at+moved,row.Length==0?0:row.Length+1);var lead=ChordNotation.Format(m.Label,key,format);row=row.PadRight(Math.Min(put,20000))+lead;int room=put+lead.Length+1-(m.Start-at+moved);words=words.Insert(m.Start-at+moved,new string(' ',room));moved+=room;continue;}
    int column=Math.Max(m.Start-at+moved,row.Length==0?0:row.Length+1);row=row.PadRight(Math.Min(column,20000))+ChordNotation.Format(m.Label,key,format);}
   if(row.Length>0)result.Add(row);
   if(lyrics&&(!string.IsNullOrWhiteSpace(words)||row.Length==0))result.Add(words.TrimEnd());
   at+=line.Length+1;
  }
  return string.Join("\n",result);
 }
}
