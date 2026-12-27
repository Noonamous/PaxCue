using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using Studio.Core;
namespace PresenterStudio;
/// <summary>
/// Reads ProPresenter 5 and 6 presentations and playlists, which are XML. The two versions name the same parts differently,
/// so everything is looked up by what it is and not by where it sits. Anything not understood is reported.
/// </summary>
internal static class OldPresentation{
 public static bool Handles(string ext)=>ext is ".pro5" or ".pro6" or ".pro4" or ".pro5x" or ".pro6x" or ".pro5plx" or ".pro6plx" or ".pro5pl" or ".pro6pl";
 static bool IsSong(string ext)=>ext is ".pro4" or ".pro5" or ".pro6";static bool IsList(string ext)=>ext is ".pro5pl" or ".pro6pl";
 static XElement Load(Stream s){using var r=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=60_000_000});try{return XDocument.Load(r).Root!;}catch(XmlException){throw new InvalidDataException("This is not a ProPresenter 5 or 6 file, or it is damaged.");}}
 static string A(XElement? e,string name)=>e?.Attributes().FirstOrDefault(a=>a.Name.LocalName.Equals(name,StringComparison.OrdinalIgnoreCase))?.Value.Trim()??"";
 static bool Yes(XElement e,string name)=>A(e,name).ToLowerInvariant() is "true" or "1" or "yes";
 static double N(string s,double fallback=0)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:fallback;
 /// <summary>A named child: version 5 names the element, version 6 names it in an attribute.</summary>
 static XElement? Part(XElement e,string name)=>e.Elements().FirstOrDefault(x=>x.Name.LocalName==name||A(x,"rvXMLIvarName")==name||x.Name.LocalName.EndsWith("-_"+name,StringComparison.Ordinal));
 static IEnumerable<XElement> List(XElement e,string name)=>Part(e,name)?.Elements()??[];
 static string Paint(string v,string fallback){var p=v.Split(' ',StringSplitOptions.RemoveEmptyEntries);if(p.Length is not(3 or 4))return fallback;byte b(int i)=>(byte)Math.Round(255*Math.Clamp(N(p[i],1),0,1));return $"#{(p.Length==4?b(3):(byte)255):X2}{b(0):X2}{b(1):X2}{b(2):X2}";}
 static byte[]? Base64(string s){s=s.Trim();if(s=="")return null;if(s.Length>4_000_000)throw new InvalidDataException("A text box in this file is too large.");try{return Convert.FromBase64String(s);}catch(FormatException){return null;}}
 static string Uid(string s)=>s.Trim('{','}').ToUpperInvariant();

 public static NativePackage Read(string path,string? mediaFolder){
  var ext=Path.GetExtension(path).ToLowerInvariant();const int most=60_000_000;
  if(IsSong(ext)||IsList(ext)){
   if(new FileInfo(path).Length is 0 or >most)throw new InvalidDataException("This file is empty or too large.");using var f=File.OpenRead(path);var root=Load(f);var media=new NativeMedia(null,null,Path.GetDirectoryName(Path.GetFullPath(path)));
   if(IsList(ext)){var notes=new HashSet<string>();return new([],Lists(root,new(StringComparer.OrdinalIgnoreCase),notes),notes.ToArray());}
   return new([Song(root,Path.GetFileNameWithoutExtension(path),media).Result],[],[]);
  }
  using var archive=new NativeArchive(path);var inside=new NativeMedia(archive,mediaFolder,null);var songs=new Dictionary<string,(ImportResult Result,Dictionary<string,Guid> Orders)>(StringComparer.OrdinalIgnoreCase);
  foreach(var item in archive.Items.Where(i=>IsSong(Path.GetExtension(i.Name).ToLowerInvariant())).Take(301)){if(songs.Count==300)throw new InvalidDataException("This file has more than 300 presentations.");using var m=new MemoryStream(archive.Read(item,most));songs[Path.GetFileName(item.Name.Replace('\\','/'))]=Song(Load(m),Path.GetFileNameWithoutExtension(item.Name),inside);}
  var said=new HashSet<string>();var plans=new List<NativePlan>();foreach(var item in archive.Items.Where(i=>IsList(Path.GetExtension(i.Name).ToLowerInvariant())).Take(5)){using var m=new MemoryStream(archive.Read(item,most));plans.AddRange(Lists(Load(m),songs,said));}
  if(songs.Count==0&&plans.Count==0)throw new InvalidDataException("There are no ProPresenter 5 or 6 presentations in this file.");return new(songs.Values.Select(s=>s.Result).ToArray(),plans.ToArray(),said.ToArray());
 }
 static NativePlan[] Lists(XElement root,Dictionary<string,(ImportResult Result,Dictionary<string,Guid> Orders)> songs,HashSet<string> notes){
  var plans=new List<NativePlan>();
  void walk(XElement node,string folder,int depth){
   if(depth>16||plans.Count>=200)throw new InvalidDataException("This playlist file is nested too deeply or has too many playlists.");var name=A(node,"displayName");var children=List(node,"children").ToArray();var inner=children.Where(c=>c.Name.LocalName=="RVPlaylistNode").ToArray();
   var items=new List<NativePlanItem>();foreach(var c in children.Where(c=>c.Name.LocalName!="RVPlaylistNode").Take(2000)){
    var title=A(c,"displayName");if(title=="")title="Untitled";
    if(c.Name.LocalName=="RVHeaderCue"){var tint=Paint(A(c,"color"),"#FF5F7185");items.Add(new(title,"#"+tint[3..]));continue;}
    if(c.Name.LocalName=="RVPlaceholderCue"){items.Add(new(title,Placeholder:true));continue;}
    if(c.Name.LocalName!="RVDocumentCue"){notes.Add($"\"{title}\" is not a presentation, so it was left out of {name}.");continue;}
    var file=Path.GetFileName(Decode(A(c,"filePath")).Replace('\\','/'));bool have=songs.TryGetValue(file,out var song);var order=Uid(A(c,"selectedArrangementID"));if(order.Trim('0','-')=="")order="";
    items.Add(new(have?song.Result.Presentation.Title:file==""?title:Path.GetFileNameWithoutExtension(file),null,have?song.Result.Presentation.Id:null,order==""?null:have&&song.Orders.TryGetValue(order,out var g)?g:Guid.Empty));}
   if(items.Count>0||inner.Length==0&&depth>0)plans.Add(new(name,items.ToArray(),folder));
   var next=depth==0||name==""?folder:folder==""?name:folder+"/"+name;foreach(var c in inner)walk(c,next,depth+1);
  }
  foreach(var top in root.Elements().Where(e=>e.Name.LocalName=="RVPlaylistNode"||e.Elements().Any(x=>x.Name.LocalName=="RVPlaylistNode")).SelectMany(e=>e.Name.LocalName=="RVPlaylistNode"?[e]:e.Elements()))walk(top,"",0);
  if(plans.Count==0)throw new InvalidDataException("This playlist file has no playlist in it.");return plans.ToArray();
 }
 static string Decode(string s){if(s.StartsWith("file:",StringComparison.OrdinalIgnoreCase)){s=s[5..];if(s.StartsWith("//localhost",StringComparison.OrdinalIgnoreCase))s=s[11..];s=s.TrimStart('/');}try{return Uri.UnescapeDataString(s);}catch(UriFormatException){return s;}}

 static (ImportResult Result,Dictionary<string,Guid> Orders) Song(XElement root,string fallback,NativeMedia media){
  if(root.Name.LocalName!="RVPresentationDocument")throw new InvalidDataException("This is not a ProPresenter 5 or 6 presentation.");
  var notes=new HashSet<string>();var links=new List<NativeLink>();double width=Math.Clamp(N(A(root,"width"),1920),50,16000),height=Math.Clamp(N(A(root,"height"),1080),50,16000);var cues=new List<Cue>();var groups=new List<Group>();var known=new Dictionary<string,Guid>();var keys=new HashSet<string>();
  var parts=List(root,"groups").ToArray();if(parts.Length==0&&Part(root,"slides")!=null)parts=[root];
  foreach(var g in parts){
   var ids=new List<Guid>();foreach(var s in List(g,"slides")){if(cues.Count>=3000)throw new InvalidDataException("This presentation has more than 3,000 slides.");var cue=Slide(s,cues.Count+1,1920/width,1080/height,media,notes,links,keys);cues.Add(cue);ids.Add(cue.Id);}
   var id=Guid.NewGuid();if(Uid(A(g,"uuid")) is {Length:>0} u)known.TryAdd(u,id);var name=g==root?"":A(g,"name");var tint=Paint(A(g,"color"),"#FF3972BD");groups.Add(new(id,name==""?"Slides":name.Length>100?name[..100]:name,tint is "#00000000" or "#FF000000"?"#3972BD":"#"+tint[3..],ids.ToArray()));
  }
  if(cues.Count==0)throw new InvalidDataException("This presentation has no slides.");
  var orders=new Dictionary<string,Guid>();var arrangements=new List<Arrangement>();var chosen=Uid(A(root,"selectedArrangementID"));
  foreach(var a in List(root,"arrangements")){
   var order=(Part(a,"groupIDs")??a.Elements().FirstOrDefault(x=>x.Name.LocalName=="array"))?.Elements().Select(x=>Uid(A(x,"serialization-native-value") is {Length:>0} v?v:x.Value)).Where(known.ContainsKey).Select(x=>known[x]).ToArray()??[];if(order.Length==0)continue;
   var made=new Arrangement(Guid.NewGuid(),A(a,"name") is {Length:>0} n?n:"Imported arrangement",order);var own=Uid(A(a,"uuid"));if(own!="")orders.TryAdd(own,made.Id);if(own!=""&&own==chosen)arrangements.Insert(0,made);else arrangements.Add(made);
  }
  string one(params string[] names)=>names.Select(n=>A(root,n)).FirstOrDefault(v=>v!="")??"";var year=one("CCLICopyrightYear","CCLICopyrightInfo");var number=one("CCLISongNumber","CCLILicenseNumber");if(number=="0")number="";
  var meta=new SongMetadata(one("CCLIArtistCredits","artist"),one("CCLIAuthor","author"),one("CCLIPublisher","CCLICopyrightInfo"),System.Text.RegularExpressions.Regex.IsMatch(year,@"^[1-9]\d{3}$")?"Copyright "+year:"",number,Yes(root,"CCLIDisplay")?"First":"None");
  if(root.Elements().FirstOrDefault(e=>e.Name.LocalName is "RVTimeline" or "timeline") is XElement time&&List(time,"timeCues").Concat(List(time,"mediaTracks")).Any())notes.Add("Timelines inside a presentation are not brought in.");
  media.Report(notes);var titled=one("CCLISongTitle");return(new(new(Guid.NewGuid(),fallback!=""?fallback:titled==""?"Imported presentation":titled,cues.ToArray(),groups.ToArray(),arrangements.ToArray(),meta==new SongMetadata()?null:meta),notes.ToArray(),links.ToArray()),orders);
 }
 static Cue Slide(XElement s,int number,double sx,double sy,NativeMedia media,HashSet<string> notes,List<NativeLink> links,HashSet<string> keys){
  var id=Guid.NewGuid();var objects=new List<Element>();var steps=new List<CueAction>();
  foreach(var e in List(s,"displayElements").Take(400))Object(e,sx,sy,media,notes,objects);
  void play(XElement cue){
   var e=Part(cue,"element")??cue.Elements().FirstOrDefault(x=>A(x,"source")!="");var source=A(e,"source");if(source=="")source=A(cue,"source");if(source==""||media.FindFile(Decode(source)) is not string path)return;var title=Path.GetFileNameWithoutExtension(path);if(title.Length>80)title=title[..80];
   if(NativeMedia.IsAudio(path)){links.Add(new(id,NativeLinkKind.Audio,title,Path:path,Repeat:A(e,"playbackBehavior")=="1"));return;}bool image=NativeMedia.IsImage(path);steps.Add(new(ActionKind.SetPlane,Plane.Media,new Scene(title,[new(Guid.NewGuid(),image?ShapeType.Image:ShapeType.Video,path,0,0,1920,1080,ScaleMode:"Fill")])));}
  if(Part(s,"backgroundMediaCue") is XElement back&&(back.HasElements||back.HasAttributes))play(back);
  foreach(var c in List(s,"cues"))switch(c.Name.LocalName){case "RVMediaCue" or "RVAudioCue":play(c);break;case "RVSlideTimerCue":case "RVTimerCue":case "RVCountdownCue":notes.Add("Timer steps on slides were left out. Add them again from the slide's right-click menu.");break;case "RVClearCue":notes.Add("Clear steps on slides were left out. Add them again from the slide's right-click menu.");break;default:notes.Add("Some slide steps have no match here and were left out.");break;}
  var name=A(s,"label");string? key=A(s,"hotKey").ToUpperInvariant();if(!CueHotkeys.Valid(key)||!keys.Add(key))key=null;var bg=Yes(s,"drawingBackgroundColor")?Paint(A(s,"backgroundColor"),"#FF000000"):"#00000000";
  return new(id,name==""?"Slide "+number:name,new Scene(name==""?"Slide "+number:name,objects.ToArray(),bg),steps.ToArray(),A(s,"notes"),Hotkey:key,Disabled:A(s,"enabled").ToLowerInvariant() is "false" or "0");
 }
 static (double X,double Y,double W,double H) Place(XElement e,double sx,double sy){
  var p=Part(e,"position");double[] n=p==null?[]:A(p,"width")!=""?[N(A(p,"x")),N(A(p,"y")),0,N(A(p,"width")),N(A(p,"height"))]:p.Value.Trim().Trim('{','}').Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(v=>N(v)).ToArray();
  if(n.Length!=5||n[3]<=0||n[4]<=0)return(0,0,1920,1080);return(Math.Clamp(n[0]*sx,-7680,7680),Math.Clamp(n[1]*sy,-4320,4320),Math.Clamp(n[3]*sx,1,7680),Math.Clamp(n[4]*sy,1,4320));
 }
 static void Object(XElement e,double sx,double sy,NativeMedia media,HashSet<string> notes,List<Element> objects){
  var (x,y,w,h)=Place(e,sx,sy);double opacity=Math.Clamp(N(A(e,"opacity"),1),0,1),turn=Math.Clamp(N(A(e,"rotation")),-360,360);var look=Style(e,sx);bool filled=Yes(e,"drawingFill");var fill=Paint(A(e,"fillColor"),"#00000000");double round=Math.Clamp(N(A(e,"bezelRadius"))*sx,0,500);
  switch(e.Name.LocalName){
   case "RVImageElement":case "RVVideoElement":{var source=Decode(A(e,"source"));if(source==""||media.FindFile(source) is not string path)return;if(NativeMedia.IsAudio(path)){notes.Add("A sound placed on a slide as an object was left out.");return;}bool image=NativeMedia.IsImage(path);objects.Add(new(Guid.NewGuid(),image?ShapeType.Image:ShapeType.Video,path,x,y,w,h,Opacity:opacity,Rotation:turn,ScaleMode:A(e,"scaleBehavior") switch{"1"=>"Fill","2" or "3"=>"Stretch",_=>"Fit"},FlipHorizontal:image&&Yes(e,"flippedHorizontally"),FlipVertical:image&&Yes(e,"flippedVertically")));return;}
   case "RVTextElement":break;
   case "RVShapeElement":case "RVBezierPathElement":if(e.Name.LocalName=="RVBezierPathElement")notes.Add("Custom shapes became the closest basic shape.");if(filled||look.OutlineColor!=null)objects.Add(new(Guid.NewGuid(),ShapeType.Rectangle,"",x,y,w,h,filled?fill:"#00000000",Opacity:opacity,Rotation:turn,Decoration:look with{CornerRadius=round}));return;
   default:notes.Add("Some objects (such as web pages or live video) have no match here and were left out.");return;
  }
  if(filled&&!fill.StartsWith("#00"))objects.Add(new(Guid.NewGuid(),ShapeType.Rectangle,"",x,y,w,h,fill,Opacity:opacity,Rotation:turn,Decoration:round>0?new Decoration(CornerRadius:round):null));
  var rtf=Base64(A(e,"RTFData") is {Length:>0} old?old:Part(e,"RTFData")?.Value??"");var element=new Element(Guid.NewGuid(),ShapeType.Text,"",x,y,w,h,"#FFFFFF",64*sx,"Center",opacity,Rotation:turn);string words;string align="Center";TextStyleSpan[]? styles=null;
  if(rtf!=null){
   try{
    if(RtfText.Read(rtf).SelectMany(p=>p.Runs).FirstOrDefault(r=>r.Text.Trim()!="") is {} run)element=element with{Font=run.Font,Size=Math.Clamp(Math.Round(run.Points*sx,2),8,500),Bold=run.Bold,Italic=run.Italic,Color=run.Color??"#FF000000"};
    // Sizes in these files count slide units, which Windows reads as points, so they are brought back here.
    var rich=RtfFormatting.Read(rtf,element,.75*sx,notes);words=rich.Plain;align=rich.Alignment??"Center";styles=rich.Styles.Length==0?null:rich.Styles;
   }catch(Exception x2) when(x2 is ArgumentException or XmlException){words=Flat(e);notes.Add("Some text formatting could not be read, so plain words were kept.");}
  }else words=Flat(e);
  if(words.Trim()=="")return;if(words.Length>20000)throw new InvalidDataException("Slide text exceeds the limit.");look=look with{Vertical=A(e,"verticalAlignment") switch{"1"=>"Top","2"=>"Bottom",_=>"Center"}};
  objects.Add(element with{Value=words,Align=align,TextStyles=styles,Decoration=look==new Decoration()?null:look});
 }
 static string Flat(XElement e)=>Base64(Part(e,"PlainText")?.Value??A(e,"PlainText")) is byte[] b?Encoding.UTF8.GetString(b).Replace("\r\n","\n").Trim('\n'):"";
 static string Key(XElement e)=>A(e,"rvXMLDictionaryKey") is {Length:>0} k?k:A(e,"serialization-dictionary-key");
 static Decoration Style(XElement e,double sx){
  var d=new Decoration();
  if(Yes(e,"drawingShadow")){var p=(Part(e,"shadow")?.Value??"").Split('|');if(p.Length==3){var by=p[2].Trim().Trim('{','}').Split(',');if(by.Length==2)d=d with{ShadowColor=Paint(p[1],"#FF000000"),ShadowSoftness=Math.Clamp(N(p[0])*sx,0,24),ShadowX=Math.Clamp(N(by[0])*sx,-100,100),ShadowY=Math.Clamp(-N(by[1])*sx,-100,100)};}}
  // Version 5 keeps the same three values in a small keyed list.
  if(Yes(e,"drawingShadow")&&Part(e,"serializedShadow") is XElement keyed){
   string? of(string kind,string key)=>keyed.Elements().Where(x=>x.Name.LocalName==kind&&(key==""||Key(x)==key)).Select(x=>A(x,"serialization-native-value") is {Length:>0} v?v:x.Value).FirstOrDefault();
   var by=(of("NSMutableString","")??"").Trim().Trim('{','}').Split(',');if(by.Length==2)d=d with{ShadowColor=Paint(of("NSColor","")??"","#FF000000"),ShadowSoftness=Math.Clamp(N(of("NSNumber","shadowBlurRadius")??"")*sx,0,24),ShadowX=Math.Clamp(N(by[0])*sx,-100,100),ShadowY=Math.Clamp(-N(by[1])*sx,-100,100)};
  }
  if(Yes(e,"drawingStroke")&&Part(e,"stroke") is XElement s){string of(string end)=>s.Elements().Where(x=>Key(x).EndsWith(end)).Select(x=>A(x,"serialization-native-value") is {Length:>0} v?v:x.Value).FirstOrDefault()??"";double wide=N(of("WidthKey"));var color=of("ColorKey");if(wide!=0)d=d with{OutlineWidth=Math.Clamp(Math.Abs(wide)*sx,0,40),OutlineColor=Paint(color,"#FF000000")};}
  return d;
 }
}
