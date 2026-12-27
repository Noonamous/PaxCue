using System.IO;
using System.Text;
using System.Buffers.Binary;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Studio.Core;
namespace PresenterStudio;
// A bounded independent reader for the document wire format, not a vendor runtime dependency.
public static partial class NativeImport{
 internal sealed record Field(int Num,int Wire,ulong Scalar,byte[]? Data);
 internal sealed class Wire{
  readonly List<Field> fields=[];
  public Wire(byte[] bytes){
   if(bytes.Length>20_000_000)throw new InvalidDataException("Document too large");
   int pos=0;
   ulong varint(){ulong v=0;for(int i=0;i<10;i++){if(pos>=bytes.Length)throw new InvalidDataException("Truncated varint");byte b=bytes[pos++];if(i==9&&b>1)throw new InvalidDataException("Varint overflow");v|=(ulong)(b&127)<<(7*i);if((b&128)==0)return v;}throw new InvalidDataException("Varint overflow");}
   while(pos<bytes.Length){var key=varint();int n=(int)(key>>3),w=(int)(key&7);if((key>>3)>536870911||n<=0||fields.Count>=200000)throw new InvalidDataException("Invalid record field");ulong x=0;byte[]? data=null;
    switch(w){case 0:x=varint();break;case 1:if(bytes.Length-pos<8)throw new InvalidDataException("Truncated double");x=BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(pos,8));pos+=8;break;
     case 2:var len=varint();if(len>(ulong)(bytes.Length-pos))throw new InvalidDataException("Truncated message");data=bytes.AsSpan(pos,(int)len).ToArray();pos+=(int)len;break;
     case 5:if(bytes.Length-pos<4)throw new InvalidDataException("Truncated float");x=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(pos,4));pos+=4;break;
     default:throw new InvalidDataException("Unsupported wire type");
    }fields.Add(new(n,w,x,data));
   }
  }
  public bool Has(int n)=>fields.Any(f=>f.Num==n);
  public byte[]? Bytes(int n)=>fields.LastOrDefault(f=>f.Num==n&&f.Wire==2)?.Data;
  public Wire? Msg(int n)=>Bytes(n) is byte[] b?new Wire(b):null;
  public IEnumerable<Wire> Many(int n)=>fields.Where(f=>f.Num==n&&f.Wire==2).Select(f=>new Wire(f.Data!));
  public string Str(int n)=>Bytes(n) is byte[] b?Encoding.UTF8.GetString(b):"";
  public ulong Int(int n,ulong def=0)=>fields.LastOrDefault(f=>f.Num==n&&f.Wire==0)?.Scalar??def;
  public double D(int n,double def=0)=>fields.LastOrDefault(f=>f.Num==n&&f.Wire==1) is Field f?BitConverter.Int64BitsToDouble((long)f.Scalar):def;
  public float F(int n,float def=0)=>fields.LastOrDefault(f=>f.Num==n&&f.Wire==5) is Field f?BitConverter.Int32BitsToSingle((int)f.Scalar):def;
  public int[] Numbers=>fields.Select(f=>f.Num).Distinct().ToArray();
 }
 static string Id(Wire? w)=>w?.Str(1)??"";
 static double Clip(double v,double fallback,double low,double high)=>double.IsFinite(v)?Math.Clamp(v,low,high):fallback;
 static string Color(Wire? w,string fallback){
  if(w==null)return fallback;
  int channel(int n,int def=0)=>(int)Math.Round(Clip(w.F(n,def),def,0,1)*255);
  return $"#{channel(4,1):X2}{channel(1):X2}{channel(2):X2}{channel(3):X2}";
 }
 static string Plain(byte[]? rtf){
  if(rtf==null||rtf.Length==0)return "";
  if(rtf.Length>1_000_000)throw new InvalidDataException("RTF object exceeds size limit");
  return string.Join('\n',RtfText.Read(rtf).Select(p=>string.Concat(p.Runs.Select(r=>r.Text)))).TrimEnd('\n');
 }
 public static ImportResult Read(byte[] bytes,string fallback)=>ReadSong(bytes,fallback,new NativeMedia(null,null,null)).Result;
 sealed record Song(ImportResult Result,Dictionary<string,Guid> Orders);
 /// <summary>Everything that applies to the whole document while its slides are read.</summary>
 sealed class Context(NativeMedia media){
  public readonly HashSet<string> Notes=[];public readonly List<NativeLink> Links=[];public readonly NativeMedia Media=media;public readonly HashSet<string> Hotkeys=[];public Wire? Transition;public bool HonorDisabled;
 }
 static Song ReadSong(byte[] bytes,string fallback,NativeMedia media){
  var root=new Wire(bytes);if(!root.Has(13))throw new InvalidDataException("No native presentation cues");
  var context=new Context(media){Transition=root.Msg(18)};var warnings=context.Notes;var cueMap=new Dictionary<string,Guid>();var cues=new List<Cue>();
  var nativeCues=root.Many(13).Take(3001).ToArray();if(nativeCues.Length>3000)throw new InvalidDataException("Native cue count exceeds limit");
  context.HonorDisabled=nativeCues.Any(c=>c.Int(12)!=0);
  foreach(var c in nativeCues){
   var cid=Guid.NewGuid();var originalId=Id(c.Msg(1));if(originalId!=""&&!cueMap.TryAdd(originalId,cid))warnings.Add("Duplicate cue identifier regenerated");
   cues.Add(ReadCue(c,cid,"Slide "+(cues.Count+1),context));
  }
  var groupMap=new Dictionary<string,Guid>();var groups=new List<Group>();var assigned=new HashSet<Guid>();
  foreach(var cg in root.Many(12)){
   var g=cg.Msg(1);if(g==null)continue;var gid=Guid.NewGuid();var source=Id(g.Msg(1));if(source!="")groupMap.TryAdd(source,gid);
   var mapped=cg.Many(2).Select(Id).Where(cueMap.ContainsKey).Select(x=>cueMap[x]).ToArray();foreach(var id in mapped)assigned.Add(id);
   groups.Add(new(gid,string.IsNullOrEmpty(g.Str(2))?"Group":g.Str(2),Color(g.Msg(3),"#3972BD"),mapped));
  }
  var leftovers=cues.Where(c=>!assigned.Contains(c.Id)).Select(c=>c.Id).ToArray();if(leftovers.Length>0)groups.Add(new(Guid.NewGuid(),"Other slides","#3972BD",leftovers));
  var orders=new Dictionary<string,Guid>(StringComparer.OrdinalIgnoreCase);var arrangements=new List<Arrangement>();foreach(var a in root.Many(11)){
   var gids=a.Many(3).Select(Id).Where(groupMap.ContainsKey).Select(x=>groupMap[x]).ToArray();if(gids.Length==0)continue;
   var made=new Arrangement(Guid.NewGuid(),string.IsNullOrWhiteSpace(a.Str(2))?"Imported arrangement":a.Str(2),gids);if(Id(a.Msg(1)) is {Length:>0} source)orders.TryAdd(source,made.Id);
   // The one chosen in ProPresenter goes first, which is also where our own export looks for it.
   if(Id(a.Msg(1))==Id(root.Msg(10)))arrangements.Insert(0,made);else arrangements.Add(made);
  }
  var ccli=root.Msg(14);var key=root.Str(22);if(key=="")key=root.Msg(23)?.Str(1)??"";key=key.Trim();if(key.Length>12)key="";
  SongMetadata? meta=ccli==null?key==""?null:new(Key:key):new(ccli.Str(2),ccli.Str(1),ccli.Str(4),ccli.Int(5)==0?"":("Copyright "+ccli.Int(5)),ccli.Int(6)==0?"":ccli.Int(6).ToString(),ccli.Int(7)!=0?"First":"None",key);
  NativeTimeline? time=null;if(root.Msg(17) is Wire timeline){
   var raw=(timeline.Has(11)?timeline.Many(11):timeline.Many(1)).Take(3001).ToArray();if(raw.Length>3000)throw new InvalidDataException("This timeline has more than 3,000 steps.");var steps=new List<NativeTimeStep>();
   void step(double at,Guid? cue,Wire? action,string label){var id=Guid.NewGuid();var list=new List<CueAction>();if(action!=null)ReadAction(action,id,list,context);steps.Add(new(id,Math.Round(Clip(at,0,0,86400),3),cue,list.ToArray(),label.Length>80?label[..80]:label));}
   foreach(var c in raw){Guid? to=Id(c.Msg(2)) is {Length:>0} target&&cueMap.TryGetValue(target,out var known)?known:null;if(to==null&&c.Msg(4)==null){warnings.Add("A timeline step pointed at a slide that is not in the file.");continue;}step(c.D(1),to,c.Msg(4),c.Str(3));}
   if(timeline.Msg(8) is Wire track)step(0,null,track,"Audio track");if(timeline.Int(9)!=0)warnings.Add("The timeline followed timecode in ProPresenter. Turn on timecode here under Automation.");
   if(steps.Count>0)time=new(Math.Max(Clip(timeline.D(5),0,0,86400),steps.Max(s=>s.At)+.5),timeline.Int(6)!=0,steps.ToArray());
  }
  if(cues.Count==0)throw new InvalidDataException("Empty native file");
  media.Report(warnings);
  var destination=root.Int(19)==1?Plane.Announcement:Plane.Slide;
  return new(new(new(Guid.NewGuid(),string.IsNullOrWhiteSpace(root.Str(3))?fallback:root.Str(3),cues.ToArray(),groups.ToArray(),arrangements.ToArray(),meta,destination),warnings.ToArray(),context.Links.ToArray(),time),orders);
 }
 static Cue ReadCue(Wire c,Guid cid,string fallback,Context x){
  var warnings=x.Notes;var objects=new List<Element>();string bg="#00000000",notes="",label="";var steps=new List<CueAction>();bool slideSeen=false;Wire? transition=null;
  foreach(var a in c.Many(10)){
   var ps=a.Msg(23)?.Msg(2);var slide=ps?.Msg(1);
   if(slide==null){ReadAction(a,cid,steps,x);continue;}
   if(slideSeen){warnings.Add("More than one slide action in a cue; additional slide actions omitted.");continue;}
   slideSeen=true;label=a.Msg(3)?.Str(2)??"";transition=ps!.Msg(5);
   var dim=slide.Msg(6);double width=Clip(dim?.D(1,1920)??1920,1920,50,16000),height=Clip(dim?.D(2,1080)??1080,1080,50,16000);
   if(slide.Int(4)==1)bg=Color(slide.Msg(5),"#FF000000");
   var nativeObjects=slide.Many(1).Take(401).ToArray();if(nativeObjects.Length>400)throw new InvalidDataException("Native object count exceeds limit");
   foreach(var wrapped in nativeObjects)if(wrapped.Msg(1) is Wire e&&e.Int(16)==0)ReadObject(e,1920/width,1080/height,width,height,objects,x);
   notes=Plain(ps.Msg(2)?.Bytes(1));
  }
  if(objects.Count>400)throw new InvalidDataException("Native object count exceeds limit");
  // A clear on a slide with words of its own would take those words straight down again.
  if(objects.Count>0)for(int i=steps.Count-1;i>=0;i--)if(steps[i].Kind==ActionKind.ClearPlanes&&(steps[i].Target&Plane.Slide)!=0){var rest=steps[i].Target&~Plane.Slide;if(rest==Plane.None)steps.RemoveAt(i);else steps[i]=steps[i] with{Target=rest};warnings.Add("Some slides clear the slide layer and also show words. Their words are kept on screen.");}
  var name=c.Str(2);if(string.IsNullOrWhiteSpace(name))name=string.IsNullOrWhiteSpace(label)?fallback:label;
  string? hotkey=c.Msg(8)?.Int(1) switch{>=1 and <=26 and var k=>((char)('A'+(int)k-1)).ToString(),>=27 and <=36 and var k=>((char)('0'+(int)k-27)).ToString(),_=>null};
  if(hotkey!=null&&!x.Hotkeys.Add(hotkey)){warnings.Add($"Hot key {hotkey} was on more than one slide, so only the first keeps it.");hotkey=null;}
  AutoFollow? follow=null;if(c.Int(5)==3&&c.Int(3) is 1 or 4){follow=new(c.D(13),c.Int(3)==4?AutoFollowMode.LoopEntry:AutoFollowMode.NextCue);if(!follow.Valid)follow=null;}
  if(c.Int(5)==3&&c.Int(3)==4)warnings.Add("A slide that went back to the first slide now loops its item.");
  var (kind,seconds)=ReadTransition(transition??x.Transition,warnings);
  return new(cid,name,new(name,objects.ToArray(),bg),steps.ToArray(),notes,kind,seconds,hotkey,follow,x.HonorDisabled&&c.Int(12)==0);
 }
 static (TransitionKind,double) ReadTransition(Wire? t,HashSet<string> warnings){
  if(t==null)return(TransitionKind.Cut,.6);double seconds=Clip(t.D(1),0,0,10);var name=t.Msg(3)?.Str(3)??"";
  if(seconds==0||name.Equals("Cut",StringComparison.OrdinalIgnoreCase))return(TransitionKind.Cut,.6);
  var kind=name==""||name.Contains("dissolve",StringComparison.OrdinalIgnoreCase)?TransitionKind.Dissolve:name.Contains("push",StringComparison.OrdinalIgnoreCase)?TransitionKind.PushLeft:name.Contains("wipe",StringComparison.OrdinalIgnoreCase)?TransitionKind.WipeLeft:TransitionKind.Dissolve;
  if(name!=""&&!name.Equals("Dissolve",StringComparison.OrdinalIgnoreCase))warnings.Add($"The transition \"{name}\" became our closest one, {(kind==TransitionKind.Dissolve?"Dissolve":kind==TransitionKind.PushLeft?"Push":"Wipe")}, at the same speed.");
  return(kind,seconds);
 }
 static void ReadObject(Wire e,double sx,double sy,double width,double height,List<Element> objects,Context x){
  var r=e.Msg(3);var xy=r?.Msg(1);var wh=r?.Msg(2);double X=Clip((xy?.D(1)??0)*sx,0,-7680,7680),Y=Clip((xy?.D(2)??0)*sy,0,-4320,4320),W=Clip((wh?.D(1,width)??width)*sx,1920,1,7680),H=Clip((wh?.D(2,height)??height)*sy,1080,1,4320);
  double opacity=Clip(e.D(5,1),1,0,1),rotation=Clip(e.D(4),0,-360,360);var text=e.Msg(13);var fill=e.Msg(9);var filled=fill?.Int(4)==1;
  var line=e.Msg(10);var shade=e.Msg(11);var shape=e.Msg(8)?.Msg(3);var style=new Decoration();
  if(line?.Int(5)==1&&line.D(2)>0)style=style with{OutlineColor=Color(line.Msg(3),"#FF000000"),OutlineWidth=Clip(line.D(2)*sx,0,0,40)};
  if(shade?.Int(7)==1){double angle=Clip(shade.D(2),315,-3600,3600)*Math.PI/180,far=Clip(shade.D(3)*sx,0,0,100);style=style with{ShadowColor=Color(shade.Msg(5),"#FF000000"),ShadowX=Math.Round(Math.Cos(angle)*far,2),ShadowY=Math.Round(-Math.Sin(angle)*far,2),ShadowSoftness=Clip(shade.D(4)*sx,0,0,24)};}
  var type=(shape?.Int(1)??0) switch{2=>ShapeType.Ellipse,3 or 4=>ShapeType.Triangle,5=>ShapeType.Diamond,6=>ShapeType.Star,9 or 10=>ShapeType.Arrow,_=>ShapeType.Rectangle};
  bool plain=text==null||text.Bytes(5) is not {Length:>0};bool drawn=false;
  if(filled&&fill!.Msg(3) is Wire media){
   if(x.Media.Find(media.Msg(2)) is string path){
    var draw=(media.Msg(5)??media.Msg(6))?.Msg(1);bool image=NativeMedia.IsImage(path);var flip=image?e.Int(15):0;
    if(NativeMedia.IsAudio(path))x.Notes.Add("A sound placed on a slide as an object was left out.");
    else{objects.Add(new(Guid.NewGuid(),image?ShapeType.Image:ShapeType.Video,path,X,Y,W,H,Opacity:opacity,Rotation:rotation,ScaleMode:Scale(draw),FlipHorizontal:image&&(flip is 2 or 3||draw?.Int(3)==1),FlipVertical:image&&(flip is 1 or 3||draw?.Int(4)==1)));drawn=true;}
   }
  }else if(filled&&fill!.Msg(1)!=null||style.OutlineColor!=null&&plain){
   if(shape?.Int(1) is 4 or 7 or 8 or 10)x.Notes.Add("Custom shapes became the closest basic shape.");
   double round=shape?.Int(1)==11?Clip(shape.Msg(2)?.D(1)??0,0,0,1)*Math.Min(W,H)/2:0;
   objects.Add(new(Guid.NewGuid(),type,"",X,Y,W,H,filled&&fill!.Msg(1)!=null?Color(fill.Msg(1),"#00000000"):"#00000000",Opacity:opacity,Rotation:rotation,Decoration:style==new Decoration()&&round==0?null:style with{CornerRadius=Math.Min(round,500)}));drawn=true;
  }else if(filled)x.Notes.Add("Gradient and effect fills on shapes are not brought in.");
  if(text==null){if(!drawn&&!filled)x.Notes.Add("Some non-text graphics/media were not migrated.");return;}
  if(plain&&drawn&&(text.Msg(3)?.Many(13).All(m=>m.Str(7)=="")??true))return;
  var warnings=x.Notes;var attrib=text.Msg(3);var font=attrib?.Msg(1);var face=font?.Str(9);if(string.IsNullOrWhiteSpace(face))face=font?.Str(1);if(string.IsNullOrWhiteSpace(face))face="Segoe UI";
  var words=new Decoration(Vertical:text.Int(6) switch{0=>"Top",2=>"Bottom",_=>"Center"});if(attrib!=null&&attrib.D(11)!=0)words=words with{OutlineColor=Color(attrib.Msg(12),"#FF000000"),OutlineWidth=Clip(Math.Abs(attrib.D(11))*sx,0,0,40)};
  if(text.Msg(4) is Wire cast&&cast.Int(7)==1){double angle=Clip(cast.D(2),315,-3600,3600)*Math.PI/180,far=Clip(cast.D(3)*sx,0,0,100);words=words with{ShadowColor=Color(cast.Msg(5),"#FF000000"),ShadowX=Math.Round(Math.Cos(angle)*far,2),ShadowY=Math.Round(-Math.Sin(angle)*far,2),ShadowSoftness=Clip(cast.D(4)*sx,0,0,24)};}
  else if(style.ShadowColor!=null&&!drawn)words=words with{ShadowColor=style.ShadowColor,ShadowX=style.ShadowX,ShadowY=style.ShadowY,ShadowSoftness=style.ShadowSoftness};
  var sz=Clip((font?.D(2,64)??64)*sx,64,8,500);var element=new Element(Guid.NewGuid(),ShapeType.Text,"",X,Y,W,H,Color(attrib?.Msg(3),"#FFFFFFFF"),sz,"Center",opacity,face,font?.Int(8)==1,font?.Int(4)==1,rotation);
  // Font sizes count slide units, twice over in RTF. Files our own app wrote before this was corrected used one and a half.
  double written=font?.D(2)??0;string marks=System.Text.Encoding.ASCII.GetString(text.Bytes(5)??[]);bool early=written>0&&marks.Contains($"\\fs{(int)Math.Round(written*1.5)}")&&!marks.Contains($"\\fs{(int)Math.Round(written*2)}");
  var rich=RtfFormatting.Read(text.Bytes(5),element,early?sx:.75*sx,warnings);var raw=rich.Plain;
  if(raw.Length>20000)throw new InvalidDataException("Native slide text exceeds limit");
  var chordMarks=new List<ChordMark>();foreach(var attr in attrib?.Many(13)??[]){var chord=attr.Str(7);if(string.IsNullOrWhiteSpace(chord))continue;var range=attr.Msg(1);var start=(int)(range?.Int(1)??0);var end=(int)(range?.Int(2)??0);if(start>=0&&end>=start&&end<=raw.Length&&chord.Length<=64)chordMarks.Add(new(start,end,chord));else warnings.Add("A chord range could not be aligned to the extracted text.");}
  if(attrib?.Int(2)==1)raw=raw.ToUpperInvariant();else if(attrib?.Int(2) is 2 or 3 or 4)warnings.Add("Small caps and title case became plain text.");
  objects.Add(element with{Value=raw,Align=rich.Alignment??"Center",Chords=chordMarks.ToArray(),TextStyles=rich.Styles,Decoration=words==new Decoration()?null:words});
 }
 static string Scale(Wire? drawing)=>drawing?.Int(1) switch{1=>"Fill",2=>"Stretch",_=>"Fit"};
 // Actions other than the slide itself. Ones that name something in the church's own setup become links, matched when the import is added.
 static void ReadAction(Wire a,Guid cue,List<CueAction> steps,Context x,bool nested=false){
  if(a.Int(6)==0){x.Notes.Add("Slide actions that were turned off in ProPresenter were left out.");return;}
  void link(NativeLinkKind kind,Wire? who,ActionKind action=ActionKind.SetStage,int seconds=0,NamedTimer? timer=null,string[]? fields=null){var name=who?.Str(2).Trim()??"";if(name==""){x.Notes.Add("A slide action without a name was left out.");return;}x.Links.Add(new(cue,kind,name,action,seconds,timer,Fields:fields,At:steps.Count));}
  if(a.Msg(20) is Wire media){
   if(media.Has(9)||media.Msg(5)?.Has(7)==true){x.Notes.Add("Camera and video input actions were left out. Choose the input here and add it again.");return;}
   if(x.Media.Find(media.Msg(5)?.Msg(2)) is not string path)return;var title=a.Str(2).Trim();if(title=="")title=Path.GetFileNameWithoutExtension(path);if(title.Length>80)title=title[..80];
   var element=media.Msg(5)!;
   if(NativeMedia.IsAudio(path)){var (play,again)=Play(path,media,true,nested,x);x.Links.Add(new(cue,NativeLinkKind.Audio,title,Path:path,Repeat:again,Clip:play==new MediaProfile(path,Loop:false)?null:play,Effect:media.Msg(8)?.Int(4)==1,At:steps.Count));return;}
   bool image=NativeMedia.IsImage(path);var draw=(element.Msg(5)??element.Msg(6))?.Msg(1);
   steps.Add(new(ActionKind.SetPlane,Plane.Media,new Scene(title,[new(Guid.NewGuid(),image?ShapeType.Image:ShapeType.Video,path,0,0,1920,1080,ScaleMode:Scale(draw),FlipHorizontal:image&&draw?.Int(3)==1,FlipVertical:image&&draw?.Int(4)==1)])));if(draw?.Int(10)>0||draw?.Int(13)>0)x.Notes.Add("A turned or cropped background was brought in whole and upright.");
   if(!image){var (play,_)=Play(path,media,false,nested,x);play=play with{FlipHorizontal=draw?.Int(3)==1,FlipVertical=draw?.Int(4)==1};if(play!=new MediaProfile(path))x.Links.Add(new(cue,NativeLinkKind.PlayOnce,title,Path:path,Clip:play));}
   return;
  }
  if(a.Msg(27) is Wire stage){
   var set=stage.Many(4).Take(50).Select(m=>(Screen:m.Msg(1)?.Str(2).Trim()??"",Layout:m.Msg(2)?.Str(2).Trim()??"")).Where(m=>m.Layout!="").ToArray();
   if(set.Length>1&&set.Select(m=>m.Layout).Distinct().Count()==1)x.Links.Add(new(cue,NativeLinkKind.Stage,set[0].Layout,At:steps.Count));else foreach(var m in set)x.Links.Add(new(cue,NativeLinkKind.Stage,m.Layout,Screen:m.Screen,At:steps.Count));return;}
  if(a.Msg(25) is Wire timer){
   var who=timer.Msg(4);var setup=timer.Msg(10);var name=who?.Str(2).Trim()??"";NamedTimer? made=null;
   if(name is {Length:>0 and <=80}&&setup?.Msg(1) is Wire down&&down.D(1) is >=1 and <=86400)made=new(Guid.NewGuid(),name,NamedTimerMode.Countdown,(int)down.D(1));else if(name is {Length:>0 and <=80}&&setup?.Has(3)==true)made=new(Guid.NewGuid(),name,NamedTimerMode.CountUp);
   // Newer files can add time to a timer or take it off.
   if(timer.Int(2)==5){int by=(int)Math.Round(Math.Clamp(double.IsFinite(timer.D(11))?timer.D(11):0,-86400,86400));if(by==0)x.Notes.Add("A timer change without an amount was left out.");else link(NativeLinkKind.Timer,who,ActionKind.AdjustTimer,by,made);return;}
   link(NativeLinkKind.Timer,who,timer.Int(2) switch{1=>ActionKind.PauseNamedTimer,2 or 4=>ActionKind.ResetNamedTimer,_=>ActionKind.StartNamedTimer},timer:made);return;
  }
  // An empty message means "everything", because zero values are not written to the file.
  if(a.Has(26)){
   var clear=a.Msg(26)!;bool announce=clear.Int(4)==1;
   switch(clear.Int(2)){
    case 0:steps.Add(new(ActionKind.ClearPlanes,Plane.All));steps.Add(new(ActionKind.StopMediaPlaylist,Argument:"Audio"));break;case 1:steps.Add(new(ActionKind.StopMediaPlaylist,Argument:"Audio"));break;
    case 2:steps.Add(new(ActionKind.ClearPlanes,Plane.Media));break;case 3:steps.Add(new(ActionKind.ClearPlanes,Plane.Input));break;case 4:steps.Add(new(ActionKind.ClearPlanes,Plane.Prop));break;
    case 5:steps.Add(new(ActionKind.ClearPlanes,announce?Plane.Announcement:Plane.Slide));break;case 7:steps.Add(new(ActionKind.ClearPlanes,Plane.Message));break;case 8:steps.Add(new(ActionKind.StopMediaPlaylist,Argument:"Effects"));break;default:x.Notes.Add("A clear logo action was left out. Add a clear and your logo prop to that slide here.");break;
   }return;
  }
  if(a.Msg(28) is Wire prop){link(NativeLinkKind.Prop,prop.Msg(3),prop.Has(5)?ActionKind.HideOverlay:ActionKind.ShowOverlay,prop.Msg(4) is Wire t&&t.Int(1)==1?(int)Clip(t.D(3),0,0,86400):0);return;}
  if(a.Msg(30) is Wire message){
   var words=new List<string>();foreach(var v in message.Many(3).Take(40)){var name=v.Str(5).Trim();if(name.Length is 0 or >80||name.Contains('=')||v.Msg(2)==null){if(v.Has(3)||v.Has(4))x.Notes.Add("A timer or clock inside a message was left out. Put [[Clock]] or [[Timer:name]] in the message here instead.");else if(name!="")x.Notes.Add($"The words for \"{name}\" in a message were left out.");continue;}
    var text=v.Msg(2)!.Str(1);if(text!="")words.Add(name+"="+(text.Length>900?text[..900]:text));}
   link(NativeLinkKind.Message,message.Msg(1),ActionKind.ShowOverlay,fields:words.Count==0?null:words.ToArray());return;}
  if(a.Msg(37) is Wire look){link(NativeLinkKind.Look,look.Msg(1));return;}
  if(a.Msg(40) is Wire macro){link(NativeLinkKind.Macro,macro.Msg(1));return;}
  if(a.Msg(41) is Wire group){link(NativeLinkKind.ClearGroup,group.Msg(1));return;}
  if(a.Msg(32) is Wire device&&device.Msg(5) is Wire note){
   // MIDI channels are taken as numbered from 0 in the file, the way MIDI itself counts.
   var host=device.Msg(1)?.Str(2).Trim()??"";if(host is ""or{Length:>100}||note.Int(2)>15||note.Int(3)>127||note.Int(4)>127)x.Notes.Add("A MIDI step without a usable device or note was left out.");
   else x.Links.Add(new(cue,NativeLinkKind.Device,host,Payload:$"note {note.Int(2)+1} {note.Int(3)} {(note.Int(1)==1?0:note.Int(4))}",At:steps.Count));return;}
  x.Notes.Add(a.Has(32)?"Device messages other than MIDI notes were left out. Set them up under Automation.":a.Has(42)?"Play, pause and jump steps were left out, because the file does not say which clip they control. Add them here from the slide's Add action menu.":a.Has(29)?"Mask steps were left out, because the file does not say which screens they change. Add them here from the slide's Add action menu.":a.Has(38)?"Audio input steps were left out, because the file gives a number instead of a name. Add them here from the slide's Add action menu.":a.Has(43)?"Recording and streaming actions were left out.":"Some slide actions have no match here and were left out.");
 }
 /// <summary>How a clip plays: trim, speed, volume, fades, repeats, what happens at the end, and markers.</summary>
 static (MediaProfile Profile,bool Repeat) Play(string path,Wire media,bool sound,bool nested,Context x){
  var file=media.Msg(5)!.Msg(sound?4:6);var move=file?.Msg(sound?2:3);var own=media.Msg(sound?8:7);var level=file?.Msg(sound?1:2);var name=Path.GetFileName(path);
  double from=Math.Round(Clip(move?.D(2)??0,0,0,86399),3),to=Math.Round(Clip(move?.D(3)??0,0,0,86400),3);double? end=to>from+.05?to:null;
  // The slide's own setting comes first, then the file's.
  bool slide=own?.Int(1)>0;long mode=(long)(slide?own!.Int(1):move?.Int(12)??0);long times=(long)(slide?own!.Int(sound?3:4):move?.Int(14)??0);if(mode==3)x.Notes.Add($"{name} repeated for a set time in ProPresenter. Here it repeats until it is cleared.");
  double rate=move?.D(1)??0;rate=rate==0?1:Math.Round(Clip(rate,1,.1,4),3);
  // Zero is not written to these files, so sound settings without a volume mean silence.
  double volume=level==null?1:Clip(level.D(1),1,0,1);if(level!=null&&volume==0)x.Notes.Add($"{name} is silent in the ProPresenter file, so it is silent here too.");
  double fadeIn=move?.Int(9)==1?Clip(move.D(7),0,0,30):0,fadeOut=move?.Int(10)==1?Clip(move.D(8),0,0,30):0;bool clear=false;
  if(!sound&&mode is 0 or 2){var at=own?.Int(2)>0?own.Int(2):file?.Msg(4)?.Int(4)??0;clear=at>0;if(at is 3 or 4&&fadeOut==0)fadeOut=1;}
  var marks=nested?[]:media.Many(12).Take(200).Select(m=>{var id=Guid.NewGuid();var list=new List<CueAction>();foreach(var a in m.Many(5).Take(50))ReadAction(a,id,list,x,true);return new MediaMarker(id,Math.Round(Clip(m.D(2),0,0,86400),3),list.ToArray(),m.Str(4));}).Where(m=>m.At>=from&&(end==null||m.At<=end)&&(m.Actions.Length>0||x.Links.Any(l=>l.Cue==m.Id))).ToArray();
  bool repeat=mode is 1 or 3;return(new(path,from,end,sound?mode==2:mode>0,volume,Markers:marks.Length==0?null:marks,Speed:rate,FadeIn:fadeIn,FadeOut:fadeOut,Plays:mode==2?(int)Math.Clamp(times,1,999):0,ClearAtEnd:clear),repeat);
 }
 public static ImportResult[] FileRead(string path)=>FileRead(path,null).Songs;
 /// <summary>Reads a presentation, bundle or playlist. Pictures and videos inside an archive are copied to <paramref name="mediaFolder"/>; without one they are only reported.</summary>
 public static NativePackage FileRead(string path,string? mediaFolder,IReadOnlyDictionary<string,string>? links=null){
  var kind=Path.GetExtension(path).ToLowerInvariant();
  if(OldPresentation.Handles(kind))return OldPresentation.Read(path,mediaFolder);
  if(kind is not (".probundle" or ".proplaylist")){
   if(new FileInfo(path).Length>NativeBundle.MaxDocumentBytes)throw new IOException("Native document exceeds limit");
   return new([ReadSong(File.ReadAllBytes(path),Path.GetFileNameWithoutExtension(path),new NativeMedia(null,null,Path.GetDirectoryName(Path.GetFullPath(path)),links)).Result],[],[]);
  }
  using var archive=new NativeArchive(path);var media=new NativeMedia(archive,mediaFolder,null,links);
  if(kind==".probundle")return new(NativeBundle.Read(archive).Select(d=>ReadSong(d.Bytes,Path.GetFileNameWithoutExtension(d.Name),media).Result).ToArray(),[],[]);
  var data=archive.Items.Where(i=>i.Name.Equals("data",StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();if(data.Length!=1)throw new InvalidDataException("This playlist file has no playlist in it.");
  var songs=new Dictionary<string,Song>(StringComparer.OrdinalIgnoreCase);foreach(var d in NativeBundle.Read(archive,300,500_000_000,true))songs[d.Name]=ReadSong(d.Bytes,Path.GetFileNameWithoutExtension(d.Name),media);
  var extra=new List<ImportResult>();var notes=new HashSet<string>();var plans=new List<NativePlan>();
  NativePlanItem? item(Wire i,int depth){
   var title=i.Str(2).Trim();if(i.Int(9)!=0)return null;if(title=="")title="Untitled";
   if(i.Has(3))return new(title,Opaque(Color(i.Msg(3)?.Msg(1),"#FF5F7185")));
   if(i.Msg(4) is Wire p){
    var file=Path.GetFileName(NativeMedia.Name(p.Msg(1)).Replace('\\','/'));songs.TryGetValue(file,out var song);var order=Id(p.Msg(2));if(order.Trim('0','-')=="")order="";
    Guid? known=song!=null&&song.Orders.TryGetValue(order,out var g)?g:null;return new(song?.Result.Presentation.Title??(file==""?title:Path.GetFileNameWithoutExtension(file)),null,song?.Result.Presentation.Id,known??(order==""?null:Guid.Empty),p.Str(5));
   }
   if(i.Msg(5) is Wire c){var x=new Context(media);var id=Guid.NewGuid();var cue=ReadCue(c,id,title,x);media.Report(x.Notes);var made=new Presentation(Guid.NewGuid(),title,[cue],[new(Guid.NewGuid(),"Media","#3972BD",[id])],[]);extra.Add(new(made,x.Notes.ToArray(),x.Links.ToArray()));return new(title,null,made.Id);}
   var inner=i.Msg(6)?.Msg(2)??i.Msg(8)?.Msg(1);if(inner!=null&&depth<4&&item(inner,depth+1) is NativePlanItem linked)return linked;
   return new(title,Placeholder:true);
  }
  void walk(Wire p,int depth,string folder){
   if(depth>16||plans.Count>=200)throw new InvalidDataException("This playlist file is nested too deeply or has too many playlists.");
   if(p.Msg(13) is Wire list){var all=list.Many(1).Take(2001).ToArray();if(all.Length>2000)throw new InvalidDataException("This playlist has more than 2,000 items.");plans.Add(new(p.Str(2).Trim(),all.Select(i=>item(i,0)).OfType<NativePlanItem>().ToArray(),folder));}
   // The top of the tree is the playlist list itself, not a folder someone made.
   else if(depth>0&&p.Str(2).Trim() is {Length:>0} own)folder=folder==""?own:folder+"/"+own;
   foreach(var child in (p.Msg(12)?.Many(1)??[]).Concat(p.Many(9)))walk(child,depth+1,folder);
  }
  if(new Wire(archive.Read(data[0],NativeBundle.MaxDocumentBytes)).Msg(3) is not Wire top)throw new InvalidDataException("This playlist file has no playlist in it.");walk(top,0,"");
  return new([..songs.Values.Select(s=>s.Result),..extra],plans.ToArray(),notes.ToArray());
 }
 static string Opaque(string color)=>color.Length==9?"#"+color[3..]:color;
}
