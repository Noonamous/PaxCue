using System.Buffers.Binary;
using System.Text;
namespace Studio.Core;
public static partial class NativeExport{
 sealed class Writer{
  readonly MemoryStream stream=new();
  void Var(ulong x){while(x>=128){stream.WriteByte((byte)((x&127)|128));x>>=7;}stream.WriteByte((byte)x);}
  void Key(int f,int w)=>Var((uint)(f*8+w));
  public Writer I(int f,ulong v){Key(f,0);Var(v);return this;}
  public Writer D(int f,double v){Key(f,1);Span<byte> b=stackalloc byte[8];BinaryPrimitives.WriteInt64LittleEndian(b,BitConverter.DoubleToInt64Bits(v));stream.Write(b);return this;}
  public Writer F(int f,float v){Key(f,5);Span<byte> b=stackalloc byte[4];BinaryPrimitives.WriteInt32LittleEndian(b,BitConverter.SingleToInt32Bits(v));stream.Write(b);return this;}
  public Writer Bytes(int f,byte[] value){Key(f,2);Var((ulong)value.Length);stream.Write(value);return this;}
  public Writer S(int f,string text)=>Bytes(f,Encoding.UTF8.GetBytes(text??""));
  public Writer M(int f,Writer value)=>Bytes(f,value.Get());
  public byte[] Get()=>stream.ToArray();
 }
 static Writer U(Guid id)=>new Writer().S(1,id.ToString());
 static Writer Color(string s){
  if(s.StartsWith("#"))s=s[1..];if(s.Length==6)s="FF"+s;
  if(s.Length!=8||!uint.TryParse(s,System.Globalization.NumberStyles.HexNumber,null,out var v))v=0xffffffff;
  return new Writer().F(1,((v>>16)&255)/255f).F(2,((v>>8)&255)/255f).F(3,(v&255)/255f).F(4,((v>>24)&255)/255f);
 }
 static string Escape(string s){var b=new StringBuilder();foreach(char c in s){if(c is '\\' or '{' or '}'){b.Append('\\').Append(c);}else if(c=='\n')b.Append(@"\par ");else if(c=='\r'){}else if(c=='\t')b.Append(@"\tab ");else if(c>=32&&c<=126)b.Append(c);else b.Append(@"\u").Append((short)c).Append('?');}return b.ToString();}
 static string RtfFont(string font)=>string.IsNullOrWhiteSpace(font)?"Segoe UI":font.Replace(";","");
 static uint RtfColor(string s){var hex=s.TrimStart('#');if(hex.Length==8)hex=hex[2..];return hex.Length==6&&uint.TryParse(hex,System.Globalization.NumberStyles.HexNumber,null,out var color)?color:0xffffff;}
 static byte[] Rtf(Element e){
  var d=e.Decoration??new Decoration();
  var segments=RichText.Segments(e.Value,e.TextStyles,0,e.Value.Length).ToArray();
  var fonts=new[]{RtfFont(e.Font)}.Concat(segments.Select(s=>RtfFont(s.Style?.Font??e.Font))).Distinct().ToArray();
  var colors=new[]{RtfColor(e.Color)}.Concat(segments.Select(s=>RtfColor(s.Style?.Color??e.Color))).Distinct().ToArray();
  var align=e.Align=="Left"?@"\ql":e.Align=="Right"?@"\qr":@"\qc";
  var output=new StringBuilder(@"{\rtf1\ansi\uc1{\fonttbl");
  for(int i=0;i<fonts.Length;i++)output.Append(@"{\f").Append(i).Append(' ').Append(Escape(fonts[i])).Append(";}");
  output.Append(@"}{\colortbl;");
  foreach(uint color in colors)output.Append(@"\red").Append((color>>16)&255).Append(@"\green").Append((color>>8)&255).Append(@"\blue").Append(color&255).Append(';');
  output.Append('}').Append(align);
  foreach(var (words,style) in segments){
   int f=Array.IndexOf(fonts,RtfFont(style?.Font??e.Font)),c=Array.IndexOf(colors,RtfColor(style?.Color??e.Color))+1;
   output.Append(@"\f").Append(f).Append(@"\cf").Append(c).Append(@"\fs").Append(Math.Clamp((int)Math.Round((style?.Size??e.Size)*2),2,2000)).Append(style?.Bold??e.Bold?@"\b":@"\b0").Append(style?.Italic??e.Italic?@"\i":@"\i0").Append(style?.Underline??d.Underline?@"\ul":@"\ul0").Append(style?.Strike??d.Strike?@"\strike":@"\strike0").Append(' ').Append(Escape(words));
  }
  return Encoding.ASCII.GetBytes(output.Append('}').ToString());
 }
 // Protobuf stores a base character style. For a single style covering all
 // text, promote that style to the base so even basic readers retain it.
 static Element EffectiveBase(Element e){
  if(e.TextStyles?.Length==1&&e.TextStyles[0].Start==0&&e.TextStyles[0].Length==e.Value.Length){
   var s=e.TextStyles[0].Style;return e with{Font=s.Font??e.Font,Size=s.Size??e.Size,Color=s.Color??e.Color,Bold=s.Bold??e.Bold,Italic=s.Italic??e.Italic,Decoration=(e.Decoration??new Decoration()) with{Underline=s.Underline??e.Decoration?.Underline??false,Strike=s.Strike??e.Decoration?.Strike??false},TextStyles=null};
  }
  return e;
 }
 static Writer Geometry(Element e)=>new Writer().M(1,new Writer().D(1,e.X).D(2,e.Y)).M(2,new Writer().D(1,e.W).D(2,e.H));
 static bool Shaped(ShapeType t)=>t is ShapeType.Rectangle or ShapeType.Ellipse or ShapeType.Triangle or ShapeType.Diamond or ShapeType.Star or ShapeType.Arrow;
 static Writer? Object(Element e,NativeExportKit? kit,ISet<string> notes){e=ChartAnchors.Hold(EffectiveBase(e));var d=e.Decoration??new Decoration();
  Writer? picture=null;if(e.Type is ShapeType.Image or ShapeType.Video){if(kit==null||(picture=MediaFile(e.Value,e.ScaleMode,e.FlipHorizontal,e.FlipVertical,kit,notes,Plays(kit.Doc,e.Value,true)))==null)return null;if(e.Crop!=null)notes.Add("Cropped pictures are exported whole.");}
  double round=e.Type==ShapeType.Rectangle&&d.CornerRadius>0?Math.Min(1,d.CornerRadius*2/Math.Max(1,Math.Min(e.W,e.H))):0;
  var g=new Writer().M(1,U(e.Id)).S(2,e.Type.ToString()).M(3,Geometry(e)).D(4,e.Rotation).D(5,e.Opacity).M(8,Outline(Shaped(e.Type)?e.Type:ShapeType.Rectangle,round));
  if(picture!=null)g.M(9,new Writer().M(3,picture).I(4,1));
  if(Shaped(e.Type)){
   if(e.GradientEnd!=null||e.TextFill!="Color")notes.Add("Gradient and picture fills on shapes are exported as their first color.");
   g.M(9,new Writer().M(1,Color(e.Color)).I(4,1));if(d.OutlineColor!=null&&d.OutlineWidth>0)g.M(10,new Writer().D(2,d.OutlineWidth).M(3,Color(d.OutlineColor)).I(5,1));if(Shade(d) is Writer cast)g.M(11,cast);
  }
  if(e.Type==ShapeType.Text){
   var attr=new Writer().M(1,new Writer().S(1,e.Font).D(2,e.Size).I(4,e.Italic?1UL:0).I(8,e.Bold?1UL:0).S(9,e.Font)).M(3,Color(e.Color));if(d.Case=="CAPITALS")attr.I(2,1);if(d.OutlineColor!=null&&d.OutlineWidth>0)attr.D(11,-d.OutlineWidth).M(12,Color(d.OutlineColor));
   foreach(var m in e.Chords??[])attr.M(13,new Writer().M(1,new Writer().I(1,(ulong)m.Start).I(2,(ulong)m.End)).S(7,m.Label));
   var body=new Writer().M(3,attr);if(Shade(d) is Writer glow)body.M(4,glow);g.M(13,body.Bytes(5,Rtf(e)).I(6,(e.Decoration?.Vertical??"Center") switch{"Top"=>0UL,"Bottom"=>2UL,_=>1UL}));
  }
  return new Writer().M(1,g);
 }
 public static (byte[] Bytes,string[] Warnings) Write(Presentation p,NativeExportKit? kit=null){
  var warning=new HashSet<string>();var doc=new Writer().M(2,U(p.Id)).S(3,p.Title);
  if(p.Arrangements.Length>0)doc.M(10,U(p.Arrangements[0].Id));
  foreach(var a in p.Arrangements){var arr=new Writer().M(1,U(a.Id)).S(2,a.Name);foreach(var id in a.GroupIds)arr.M(3,U(id));doc.M(11,arr);}
  foreach(var g in p.Groups){var group=new Writer().M(1,new Writer().M(1,U(g.Id)).S(2,g.Name).M(3,Color(g.Color)));foreach(var id in g.CueIds)group.M(2,U(id));doc.M(12,group);}
  foreach(var c in p.Cues){
   var slide=new Writer().M(6,new Writer().D(1,1920).D(2,1080)).M(7,U(Guid.NewGuid()));
   if(c.Visual.BackgroundEffect!=null)warning.Add("Native export preserves base background color only; gradient/motion/vignette not included.");if(c.Visual.Background!="#00000000")slide.I(4,1).M(5,Color(c.Visual.Background));
   foreach(var e in c.Visual.Elements){
    if(e.Hidden||e.Opacity<=0||e.Binding!="None"){warning.Add("Hidden objects and live text fields are omitted.");continue;}
    if(e.Locked||e.ObjectGroup.HasValue)warning.Add("Object groups and editor locks are flattened on native export.");if(e.Type is ShapeType.Text or ShapeType.Image or ShapeType.Video||Shaped(e.Type)){if(Object(e,kit,warning) is Writer made)slide.M(1,made);else if(kit==null)warning.Add("Pictures and videos are left out of a single .pro file. Export a bundle or playlist to include them.");}else warning.Add("Native export omits drawings, web pages, slide pictures and live video; retain the editable original workspace.");if(e.TextStyles is {Length:>0})warning.Add("Mixed character styles are written to the standard RTF stream; native vendor render fidelity remains unverified.");}
   var ps=new Writer().M(1,slide);
   if(c.Notes.Length>0)ps.M(2,new Writer().Bytes(1,Rtf(new(Guid.NewGuid(),ShapeType.Text,c.Notes,0,0,100,100))));
   if(c.Transition!=TransitionKind.Cut){
    var name=c.Transition.ToString() is var t&&t.StartsWith("Push")?"Push":t.Contains("Wipe")?"Wipe":"Dissolve";if(c.Transition is not(TransitionKind.Dissolve or TransitionKind.PushLeft or TransitionKind.WipeLeft))warning.Add($"The transition {c.Transition} is exported as {name}.");
    ps.M(5,new Writer().D(1,c.TransitionSeconds).M(3,new Writer().M(1,U(Guid.NewGuid())).I(2,1).S(3,name)));
   }
   var action=new Writer().M(1,U(Guid.NewGuid())).I(6,1).I(9,11).M(23,new Writer().M(2,ps));
   var cue=new Writer().M(1,U(c.Id)).S(2,c.Name).M(10,action);if(kit!=null)foreach(var step in Actions(c.Actions,kit,warning))cue.M(10,step);cue.I(12,c.Disabled?0UL:1UL);if(c.Hotkey is {Length:1} key&&char.IsAsciiLetterOrDigit(key[0])){var k=char.ToUpperInvariant(key[0]);cue.M(8,new Writer().I(1,(ulong)(char.IsDigit(k)?27+k-48:1+k-65)));}if(c.Follow is AutoFollow f)cue.I(3,f.Mode==AutoFollowMode.LoopEntry?4UL:1UL).I(5,3).D(13,f.Seconds);doc.M(13,cue);
   if(kit==null&&c.Actions.Length>0)warning.Add("Slide actions are left out of a single .pro file. Export a bundle or playlist to include them.");
  }
  if(kit?.Doc is Workspace w&&(w.Timelines??[]).FirstOrDefault(t=>w.Playlists.FirstOrDefault(l=>l.Id==t.Playlist)?.Entries is [var only]&&only.PresentationId==p.Id) is ShowTimeline time){
   var line=new Writer().D(5,time.Duration);if(time.Loop)line.I(6,1);
   foreach(var e in time.Events.OrderBy(e=>e.At)){Writer at()=>new Writer().D(1,e.At).S(3,e.Label);if(e.Take!=null)line.M(11,at().M(2,U(e.Take.CueId)));foreach(var step in Actions(e.Actions,kit,warning))line.M(11,at().M(4,step));}
   doc.M(17,line);
  }
  if(p.Destination==Plane.Announcement)doc.I(19,1);if(!string.IsNullOrWhiteSpace(p.Metadata?.Key))doc.S(22,p.Metadata.Key);
  if(p.Metadata is SongMetadata m){
   var ccli=new Writer().S(1,m.Author).S(2,m.Artist).S(3,p.Title).S(4,m.Publisher);if(uint.TryParse(m.Ccli,out var id))ccli.I(6,id);
   if(m.CreditPolicy!="None")ccli.I(7,1);doc.M(14,ccli);
   if(!string.IsNullOrWhiteSpace(m.Copyright))warning.Add("Free-form copyright notice not mapped to native copyright year.");
  }
  return(doc.Get(),warning.ToArray());
 }
}
