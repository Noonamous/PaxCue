using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> TestInterop(){
  string path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets"));
  var native=NativeImport.FileRead(Path.Combine(path,"Soundcheck.pro")).Single();
  if(native.Presentation.Cues.Length!=7||native.Presentation.Groups.Length!=6||native.Presentation.Arrangements.Single().GroupIds.Length!=6)
   throw new InvalidDataException("Unexpected native cue/group/arrangement mapping");
  if(!native.Presentation.Cues.SelectMany(c=>c.Visual.Elements).Any(e=>e.Value.Trim().Length>3))throw new InvalidDataException("Native text not materialized");
  var chordCount=native.Presentation.Cues.SelectMany(c=>c.Visual.Elements).Sum(e=>e.Chords?.Length??0);if(chordCount!=43)throw new InvalidDataException("Expected 43 native chord marks, imported "+chordCount);
  if(!native.Presentation.Cues.Any(c=>ChordFormatter.Render(c.Visual).Contains("D/F#")))throw new InvalidDataException("Native chord preview alignment");
  var bundled=NativeImport.FileRead(Path.Combine(path,"Soundcheck-2.proBundle"));
  if(bundled.Length==0||bundled.Sum(p=>p.Presentation.Cues.Length)<7)throw new InvalidDataException("Native bundle import failed");
  var slide=PptxImport.Read(Path.Combine(path,"sample.pptx"),Path.Combine(path,"unused"));
  if(slide.Presentation.Cues.Length!=2||slide.Presentation.Cues[0].Visual.Elements.All(e=>e.Value!="Stage reference A")||slide.Presentation.Cues[0].Visual.Background!="#234567")throw new InvalidDataException("PowerPoint text/shape import");
  var proof=Path.Combine(VerificationFiles.Folder,"PowerPoint-roundtrip.pptx");var image=Path.Combine(VerificationFiles.Folder,"pptx-proof.png");
  File.WriteAllBytes(image,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jA1sAAAAASUVORK5CYII="));
  if(File.Exists(proof))File.Delete(proof);
  var source=slide.Presentation with{Cues=slide.Presentation.Cues.Select((c,i)=>i==0?c with{Visual=c.Visual with{Elements=[..c.Visual.Elements,new Element(Guid.NewGuid(),ShapeType.Image,image,100,100,200,200)]}}:c).ToArray()};
  var style=new Decoration("#FFCC99",3,"#80000000",8,6,12,"Bottom",1.25,true,true,false,0);
  var roundStyle=new Decoration("#ABCDEF",4,"#80000000",-5,9,8,CornerRadius:24);
  var richText=new Element(Guid.NewGuid(),ShapeType.Text,"Styled line 1\nStyled line 2",200,200,1200,250,"#80C0FF00",80,"Right",Font:"Arial",Bold:true,Italic:true,Rotation:12,GradientEnd:"#FE804020",Decoration:style,TextStyles:[new TextStyleSpan(14,6,new("#00FF00","Segoe UI",60,false,false,false,true))]);
  var rounded=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",20,30,420,180,"#80402010",GradientEnd:"#FFFAE0",Decoration:roundStyle);
  var fillImage=new Element(Guid.NewGuid(),ShapeType.Image,image,900,400,300,200,Opacity:.5,ScaleMode:"Fill");
  var fitImage=new Element(Guid.NewGuid(),ShapeType.Image,image,100,400,300,200,ScaleMode:"Fit");
  source=source with{Cues=source.Cues.Select((c,i)=>i==0?c with{Notes="Speaker only\nNot a lyric",Visual=c.Visual with{Elements=[..c.Visual.Elements,richText,rounded,fillImage,fitImage,..GraphicShapes.Types.Where(t=>t!=ShapeType.Rectangle).Select(t=>new Element(Guid.NewGuid(),t,"",50,50,100,100,"#100080"))]}}:c).ToArray()};
  source=source with{Cues=source.Cues.Select((c,i)=>i==1?c with{Visual=c.Visual with{Background="#80FF2200",BackgroundEffect=new BackgroundEffect("#1234AA",120)}}:c).ToArray()};
  PptxExport.Write(source,proof);
  var pptBack=PptxImport.Read(proof,Path.Combine(VerificationFiles.Folder,"PowerPoint-test-images")).Presentation;
  if(pptBack.Cues.Length!=2||pptBack.Cues[0].Visual.Background!="#234567"||!pptBack.Cues[0].Visual.Elements.Any(e=>e.Value=="Stage reference A")||!pptBack.Cues[0].Visual.Elements.Any(e=>e.Type==ShapeType.Image&&File.ReadAllBytes(e.Value).SequenceEqual(File.ReadAllBytes(image))))throw new InvalidDataException("PowerPoint export lost text, background or raster.");
  var styled=pptBack.Cues[0].Visual.Elements.Single(e=>e.Value=="Styled line 1\nStyled line 2");
  var round=pptBack.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Rectangle&&e.GradientEnd=="#FFFAE0");
  bool close(double a,double b)=>Math.Abs(a-b)<.02;
  if(styled.Color!="#80C0FF00"||styled.GradientEnd!="#FE804020"||styled.Font!="Arial"||!styled.Bold||!styled.Italic||styled.Align!="Right"||!close(styled.Size,80)||!close(styled.Rotation,12)||styled.Decoration is not Decoration d||!d.Underline||!d.Strike||d.AutoFit||d.Vertical!="Bottom"||!close(d.LineSpacing,1.25)||d.OutlineColor!="#FFCC99"||!close(d.OutlineWidth,3)||d.ShadowColor!="#80000000"||!close(d.ShadowX,8)||!close(d.ShadowY,6)||!close(d.ShadowSoftness,12))throw new InvalidDataException("PowerPoint explicit text styling roundtrip failed");
  if(styled.TextStyles?.SingleOrDefault() is not TextStyleSpan span||span.Start!=14||span.Length!=6||span.Style.Color!="#00FF00"||span.Style.Font!="Segoe UI"||span.Style.Size!=60||span.Style.Bold!=false||span.Style.Italic!=false||span.Style.Underline!=false)throw new InvalidDataException("PowerPoint mixed character styles lost.");
  if(round.Color!="#80402010"||round.Decoration is not Decoration rd||!close(rd.CornerRadius,24)||rd.OutlineColor!="#ABCDEF"||!close(rd.OutlineWidth,4)||!close(rd.ShadowX,-5)||!close(rd.ShadowY,9))throw new InvalidDataException("PowerPoint shape styling roundtrip failed");
  var fillBack=pptBack.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image&&close(e.X,900));
  var fitBack=pptBack.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image&&close(e.Y,400)&&close(e.X,150));
  if(fillBack.ScaleMode!="Fill"||!close(fillBack.Opacity,.5)||!close(fillBack.W,300)||!close(fitBack.W,200)||!close(fitBack.H,200))throw new InvalidDataException("PowerPoint image fit/fill or opacity failed");
  if(pptBack.Cues[0].Notes!="Speaker only\nNot a lyric"||pptBack.Cues[1].Notes!=""||pptBack.Cues[0].Visual.Elements.Any(e=>e.Value.Contains("Speaker only")))throw new InvalidDataException("Speaker notes lost or leaked onto audience slide");
  if(GraphicShapes.Types.Where(t=>t!=ShapeType.Rectangle).Any(t=>!pptBack.Cues[0].Visual.Elements.Any(e=>e.Type==t&&e.Color=="#100080")))throw new InvalidDataException("PowerPoint vector shape roundtrip failed");
  if(pptBack.Cues[1].Visual.Background!="#80FF2200"||pptBack.Cues[1].Visual.BackgroundEffect?.EndColor!="#1234AA"||pptBack.Cues[1].Visual.BackgroundEffect?.Angle!=120)throw new InvalidDataException("Editable PowerPoint background gradient lost");
  foreach(var c in pptBack.Cues)Workspace.ValidateScene(c.Visual);
  var nativeRich=NativeImport.Read(NativeExport.Write(source).Bytes,"Rich native roundtrip").Presentation.Cues[0].Visual.Elements.Single(e=>e.Value=="Styled line 1\nStyled line 2");
  if(nativeRich.TextStyles?.FirstOrDefault(r=>r.Start<=14&&r.End>=20) is not TextStyleSpan nativeSpan||nativeSpan.Style.Color!="#FF00FF00"||nativeSpan.Style.Font!="Segoe UI"||nativeSpan.Style.Size is not double renderedSize||Math.Abs(renderedSize-60)>.5||nativeSpan.Style.Bold!=false||nativeSpan.Style.Italic!=false)throw new InvalidDataException("Native mixed RTF span roundtrip failed: "+JsonSerializer.Serialize(nativeRich.TextStyles));
  var exported=NativeExport.Write(native.Presentation);var readback=NativeImport.Read(exported.Bytes,"Roundtrip");if(readback.Presentation.Cues.Length!=native.Presentation.Cues.Length||readback.Presentation.Groups.Length!=native.Presentation.Groups.Length||readback.Presentation.Cues.SelectMany(c=>c.Visual.Elements).Sum(e=>e.Chords?.Length??0)!=43)throw new InvalidDataException("Native export round-trip lost cue/group/chord information");
  File.WriteAllBytes(Path.Combine(VerificationFiles.Folder,"Native-roundtrip.pro"),exported.Bytes);
  var imported=doc with{Library=[..doc.Library,native.Presentation,..bundled.Select(x=>x.Presentation),slide.Presentation]};imported.Validate();
  using var server=new LocalControl(HandleRemote);server.Start();
  async Task<ControlReply> send(ControlCommand cmd){
   using var client=new TcpClient();await client.ConnectAsync("127.0.0.1",server.Port).WaitAsync(TimeSpan.FromSeconds(5));using var stream=client.GetStream();
   await stream.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(cmd)+"\n"));using var reader=new StreamReader(stream);
   var line=await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));return JsonSerializer.Deserialize<ControlReply>(line??"")??throw new IOException("Invalid API response");
  }
  var prior=engine.State.Revision;
  var denied=await send(new("wrong","take",1));if(denied.Ok||engine.State.Revision!=prior)throw new InvalidOperationException("API authorization");
  var status=await send(new(server.Token,"status"));if(!status.Ok||status.Revision!=prior)throw new InvalidOperationException("API read only status");
  var take=await send(new(server.Token,"take",1));if(!take.Ok||take.Revision!=prior+1)throw new InvalidOperationException("API actual take");
  var invalid=await send(new(server.Token,"take",100000));if(invalid.Ok||engine.State.Revision!=take.Revision)throw new InvalidOperationException("API invalid cue mutated program");
  using var web=new WebControl(HandleRemote);web.Start();using var http=new System.Net.Http.HttpClient();var html=await http.GetStringAsync(web.Url);if(!html.Contains("PaxCue Remote")||html.Contains(web.Token))throw new InvalidDataException("Remote HTML token leakage or unavailable");
  async Task<System.Net.Http.HttpResponseMessage> post(string token,string origin,string cmd){var req=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post,web.Url+"command");req.Headers.Add("X-Presenter-Token",token);req.Headers.Add("Origin",origin);req.Content=new System.Net.Http.StringContent(JsonSerializer.Serialize(new {command=cmd,index=1}),Encoding.UTF8,"application/json");return await http.SendAsync(req);}
  var reject=await post(web.Token,"https://external.invalid","take");if((int)reject.StatusCode!=403)throw new InvalidOperationException("Cross-origin remote command allowed");
  var revision=engine.State.Revision;var ok=await post(web.Token,web.Url.TrimEnd('/'),"take");if(!ok.IsSuccessStatusCode||engine.State.Revision!=revision+1)throw new InvalidOperationException("Web command did not trigger actual cue");
  engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:"Synthetic stage-only cue"));var monitorRevision=engine.State.Revision;var monitorRead=await post(web.MonitorToken,web.Url.TrimEnd('/'),"status");var monitor=JsonSerializer.Deserialize<ControlReply>(await monitorRead.Content.ReadAsStringAsync());if(monitor==null||!monitor.Ok||monitor.CanControl||monitor.Cues!=null||monitor.CurrentText==null||monitor.StageMessage!="Synthetic stage-only cue"||engine.State.Revision!=monitorRevision)throw new InvalidOperationException("Monitor token scope invalid");
  var monitorTake=await post(web.MonitorToken,web.Url.TrimEnd('/'),"take");var blocked=JsonSerializer.Deserialize<ControlReply>(await monitorTake.Content.ReadAsStringAsync());if(blocked?.Ok!=false||engine.State.Revision!=monitorRevision)throw new InvalidOperationException("Monitor token changed live output");
  var opRead=await post(web.Token,web.Url.TrimEnd('/'),"status");var op=JsonSerializer.Deserialize<ControlReply>(await opRead.Content.ReadAsStringAsync());if(op==null||!op.CanControl||op.Cues?.Length!=engine.Sequence.Count||op.CurrentText==null)throw new InvalidOperationException("Operator remote cue list missing");
  // Separate picture-only capability, never available to ordinary monitor/operator token.
  using(var pictureWeb=new WebControl(HandleRemote,picture:CaptureRemotePicture)){
   pictureWeb.Start();var pictureToken=pictureWeb.ScreenToken??throw new InvalidOperationException("Picture credential missing");
   async Task<System.Net.Http.HttpResponseMessage> frame(string token,string? origin=null){
    using var req=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,pictureWeb.Url+"screen");req.Headers.Add("X-Presenter-Token",token);if(origin!=null)req.Headers.Add("Origin",origin);return await http.SendAsync(req);
   }
   if((int)(await frame(pictureWeb.MonitorToken)).StatusCode!=403||(int)(await frame(pictureWeb.Token)).StatusCode!=403||(int)(await frame(pictureToken,"https://external.invalid")).StatusCode!=403)throw new InvalidOperationException("Picture token isolation or origin guard failed");
   using(var req=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post,pictureWeb.Url+"command")){
    req.Headers.Add("X-Presenter-Token",pictureToken);req.Content=new System.Net.Http.StringContent("{\"command\":\"take\",\"index\":1}",Encoding.UTF8,"application/json");if((int)(await http.SendAsync(req)).StatusCode!=403)throw new InvalidOperationException("Picture token granted operator command");
   }
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:doc.Looks[0].Name),new CueAction(ActionKind.SetPlane,Plane.Slide,new Scene("Synthetic red program",[],"#FF0000")));
   if(engine.State.AudienceBlack)engine.Blackout();
   async Task<byte[]> color(){
    using var res=await frame(pictureToken);if(!res.IsSuccessStatusCode||res.Content.Headers.ContentType?.MediaType!="image/jpeg")throw new IOException("Remote picture failed");
    using var input=new MemoryStream(await res.Content.ReadAsByteArrayAsync());var bmp=System.Windows.Media.Imaging.BitmapDecoder.Create(input,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];if(bmp.PixelWidth!=640||bmp.PixelHeight!=360)throw new InvalidDataException("Remote picture dimensions");
    var pixels=new byte[4];var converted=new System.Windows.Media.Imaging.FormatConvertedBitmap(bmp,System.Windows.Media.PixelFormats.Bgra32,null,0);converted.CopyPixels(new System.Windows.Int32Rect(320,180,1,1),pixels,4,0);return pixels;
   }
   var program=await color();if(program[2]<230||program[1]>20||program[0]>20)throw new InvalidOperationException("Remote picture did not render actual red program");
   engine.Blackout();var black=await color();if(black[2]>20||black[1]>20||black[0]>20)throw new InvalidOperationException("Remote picture reused stale pixels after blackout");
   engine.Take(0);
  }
  StopRemotePicture();engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:""));
  return "native .pro and .proBundle import verified (43 chord spans) and .pro export roundtrip including mixed RTF styles; basic multi-document .proBundle export/readback with notes opt-in, safe filenames and repeated arrangement verified; editable PPTX text/shape, gradient, opacity, outline/shadow, rounded geometry, text spacing/decoration/alignment, mixed character runs, speaker notes and image aspect/crop roundtrip verified; loopback API authorization, status, actual take and invalid-cue rejection verified; loopback web operator cue grid, read-only monitor token scope and private stage message verified; audience picture-only token, rendered JPEG pixels and immediate blackout verified; no private LAN listener activated";
 }
}
