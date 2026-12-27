using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 // One long deck stresses a different path from a service of many short songs.
 // The engine here is private. The operator's live state must survive scrolling.
 string VerifyDeckNavigation(Workspace source,Presentation[] songs){
  static void require(bool ok,string reason){if(!ok)throw new InvalidOperationException("Large deck: "+reason);}
  var cues=songs.SelectMany(p=>p.Cues).Select((c,i)=>c with{Disabled=i>0&&i<399}).ToArray();
  var song=new Presentation(Guid.NewGuid(),"Long deck",cues,[new(Guid.NewGuid(),"Deck","#3972BD",cues.Select(c=>c.Id).ToArray())],[]);
  var service=new Playlist(Guid.NewGuid(),"Long deck rehearsal",[new(Guid.NewGuid(),song.Id)]);
  var deck=source with{Library=[..source.Library,song],Playlists=[..source.Playlists,service]};
  var test=new Engine(deck);test.LoadDraft(deck,service.Id);
  var old=test.Sequence;
  require(ReferenceEquals(old,test.Sequence)&&old.Count==400&&test.NextIndex==0,"unstable sequence or first cue");
  require(test.Take(0)&&test.NextIndex==399&&test.NextIndex==399,"disabled cue run");
  var edit=song with{Cues=cues.Select((c,i)=>i==17?c with{Disabled=false}:c).ToArray()};
  var newer=deck with{Library=[..source.Library,edit]};
  require(ReferenceEquals(DraftChange.RemapPointers(deck,newer),newer),"unchanged pointers copied a validated draft");
  test.LoadDraft(newer,service.Id);
  require(test.Cursor==0&&test.NextIndex==17&&!ReferenceEquals(old,test.Sequence)&&old[17].Cue.Disabled,"same-cursor reload left a stale next cue or changed the old view");
  require(test.Next()&&test.Cursor==17&&test.NextIndex==399&&test.Next()&&test.NextIndex==-1,"advance through enabled cues");
  test.Browse(song.Id);require(test.Cursor==-1&&test.NextIndex==0,"browse failed to reset next cue");
  bool rejected=false;
  try{DraftChange.RemapPointers(deck,deck with{Library=[..deck.Library,song]});}
  catch(System.IO.InvalidDataException){rejected=true;}
  require(rejected,"duplicate ids passed the validation fast path");
  var pointer=CuePointer.From(old[^1]);
  var wired=deck with{
   Timelines=[new(Guid.NewGuid(),"End",service.Id,5,false,[new(Guid.NewGuid(),1,pointer,[],"Last")])],
   Calendar=[new(Guid.NewGuid(),"End",DateTimeOffset.UnixEpoch,service.Id,pointer)],
   Shortcuts=[new("Ctrl+Shift+T","take",PlaylistId:service.Id,Target:pointer)]};
  var renamed=wired with{Name="Renamed service"};
  require(ReferenceEquals(renamed,DraftChange.RemapPointers(wired,renamed)),"no-op remap lost the validated snapshot");
  var moved=DraftChange.MoveCue(song,song.Groups[0].Id,399,0);
  var changed=DraftChange.RemapPointers(wired,wired with{Library=[..source.Library,moved]});
  var destination=pointer with{CueIndex=0};
  require(changed.Timelines![0].Events[0].Take==destination&&changed.Shortcuts![0].Target==destination&&
          changed.Calendar![0].Cue==destination&&wired.Calendar![0].Cue==pointer,"stored targets did not follow the moved cue");
  var live=engine.State;
  LoadWorkspace(deck,service.Id);UpdateLayout();
  var scroll=cueScroll??throw new InvalidOperationException("No cue scroller");
  void go(double y){scroll.ScrollToVerticalOffset(y);UpdateLayout();RealizeVisible();UpdateLayout();}
  go(0);var first=(CueCard)cueCards[0];var last=(CueCard)cueCards[^1];
  require(scroll.ViewportHeight>0&&first.Realized&&!last.Realized&&activePreviews.Count<200,"initial viewport built the entire presentation or omitted the first slide");
  int top=activePreviews.Count;
  go(scroll.ScrollableHeight);
  require(!first.Realized&&first.Face==null&&last.Realized&&activePreviews.Count<200,"far scroll retained distant surfaces or missed the destination");
  int bottom=activePreviews.Count;
  go(0);
  require(first.Realized&&!last.Realized&&first.Cue.CueId==cues[0].Id&&cueCards.Count==400&&ReferenceEquals(engine.State,live),"return scroll changed focus targets or the live snapshot");
  return $"400-slide single deck retained {top}/{bottom} previews at start/end, kept all focus targets and live state, skipped disabled cues, validated draft edits and remapped automation";
 }
}

#if !MAC
public sealed partial class Surface{
 internal static string VerifyStillInk(){
  static void require(bool ok,string reason){if(!ok)throw new InvalidOperationException("Still text capture: "+reason);}
  var prior=inkFrames;inkFrames=new TextFrames();
  var face=new Surface(false,()=>1);
  try{
   var title=new Element(Guid.NewGuid(),ShapeType.Text,"Local rehearsal 123: ready to go\nWide text and mixed widths for the operator",96,108,1728,864,Size:104,Decoration:new Decoration("#FF102030",4,"#A0000000",5,7,8));
   var scene=new Scene("Test",[title],"#101820");
   const int width=640,height=360;face.Measure(new Size(width,height));face.Arrange(new Rect(0,0,width,height));
   byte[] frame(Scene slide,bool direct=false,int step=0){
    if(direct)face.Preview(slide);
    else face.Draw(new Snapshot(1,new Dictionary<Plane,Scene>{{Plane.Slide,slide}},null,null,"Output",Plane.All,"",false,"",null,BuildStep:step));
    face.InvalidateVisual();face.UpdateLayout();
    var b=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);b.Render(face);
    var px=new byte[width*height*4];b.CopyPixels(px,width*4,0);return px;
   }
   var reference=frame(scene,true);require(inkFrames.Count==0,"preview used the capture cache");
   var cold=frame(scene);require(inkFrames.Count==1,"first capture did not populate the cache");
   var warm=frame(scene);require(cold.AsSpan().SequenceEqual(warm)&&inkFrames.Count==1,"cached frame changed or duplicated");
   long sum=0;int peak=0,lit=0;
   for(int i=0;i<warm.Length;i++){
    int diff=Math.Abs(warm[i]-reference[i]);sum+=diff;peak=Math.Max(peak,diff);
    if(i%4!=3&&warm[i]>150)lit++;
   }
   // Blending premultiplied shadow edges over the background can round a few channels.
   require(lit>1000&&peak<=16&&sum<=warm.Length/100,"unexpected pixel change or blank title: peak "+peak+", total "+sum);
   var edited=scene with{Elements=[title with{Value="Changed locally"}]};
   require(!warm.AsSpan().SequenceEqual(frame(edited))&&inkFrames.Count==2,"same-id words reused old pixels");
   var build=scene with{Elements=[title with{Build=1,BuildLines=true}]};
   var partial=frame(build,step:1);
   require(!partial.AsSpan().SequenceEqual(warm)&&inkFrames.Count==2,"partial line build reused complete text");
   require(warm.AsSpan().SequenceEqual(frame(build,step:2)),"final line build changed the title");
   var empty=frame(scene with{Elements=[]});int count=inkFrames.Count;
   var privateText=scene with{Elements=[title with{Binding="Notes"}]};
   require(empty.AsSpan().SequenceEqual(frame(privateText))&&inkFrames.Count==count,"private binding reached audience pixels");
   require(!CacheableInk(title,"substituted value",int.MaxValue)&&!CacheableInk(title with{Binding="Clock"},title.Value,int.MaxValue),"changing fields were eligible for caching");
   var raster=inkFrames.Get(title,1d/3);
   require(raster!=null&&ReferenceEquals(raster,inkFrames.Get(title,1d/3))&&!ReferenceEquals(raster,inkFrames.Get(title,2d/3)),"capture dimensions did not isolate cached text");
   for(int i=0;i<TextFrames.EntryLimit+1;i++)inkFrames.Get(title with{Value="Page "+i,Size=42},1d/3);
   require(inkFrames.Count==TextFrames.EntryLimit&&inkFrames.Pixels<=TextFrames.PixelLimit&&!ReferenceEquals(raster,inkFrames.Get(title,1d/3)),"cache did not evict old ink");
   return $"software title cache verified at 640x360, max channel difference {peak}, exact repeated frame, same-id edit, partial build, private binding and eviction checked; "+VerifyMotionInk(title);
  }finally{face.StopRenderingTimers();inkFrames=prior;}
 }

 static string VerifyMotionInk(Element title){
  static void require(bool ok,string reason){if(!ok)throw new InvalidOperationException("Animated capture: "+reason);}
  var prior=programMotion;programMotion=[];double now=0;
  var output=new Surface(false,()=>now);var other=new Surface(false,()=>now);
  // Identity calibration uses the ordinary unclipped vector-compositing path.
  var reference=new Surface(false,()=>now){Calibration=new OutputCalibration()};
  var preview=new Surface();
  try{
   var words=title with{Animation="Letters rise",AnimationSeconds=1,Exit="Words fade out",ExitSeconds=1};
   var scene=new Scene("Opening",[words],"#101820");
   var live=new Snapshot(1,new Dictionary<Plane,Scene>{{Plane.Slide,scene}},null,null,"Program",Plane.All,"",false,"",null);
   var screens=new[]{reference,output,other};
   foreach(var display in screens){display.Draw(live);display.Measure(new Size(640,360));display.Arrange(new Rect(0,0,640,360));}
   byte[] pixels(Surface display){
    display.InvalidateVisual();display.UpdateLayout();
    var b=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);b.Render(display);
    var result=new byte[640*360*4];b.CopyPixels(result,640*4,0);return result;
   }
   int peak=0;
   void compare(){
    var expected=pixels(reference);var actual=pixels(output);
    require(actual.AsSpan().SequenceEqual(pixels(other)),"simultaneous captures disagreed");
    long sum=0;
    for(int i=0;i<actual.Length;i++){int delta=Math.Abs(expected[i]-actual[i]);sum+=delta;peak=Math.Max(peak,delta);}
    require(peak<=2&&sum<actual.Length/100,"glyph crop changed visible pixels");
   }
   now=.05;compare();
   var prepared=output.pieces[words];var parts=prepared.Content!.Items;
   require(ReferenceEquals(prepared,other.pieces[words])&&parts.Any(p=>p.Pending)&&parts.Any(p=>!p.Pending),"lettering was duplicated or prepared eagerly");
   preview.Preview(scene);preview.PreparePieces(words,words.Value,new Rect(words.X,words.Y,words.W,words.H),MotionUnit.Letter);
   require(!ReferenceEquals(prepared,preview.pieces[words]),"preview reused a program cache entry");
   now=.45;compare();now=.96;compare();
   require(parts.All(p=>!p.Pending),"visible letters were not painted");
   var blank=live with{Revision=2,TakeSerial=1,Layers=new Dictionary<Plane,Scene>{{Plane.Slide,new("End",[],"#101820")}}};
   foreach(var display in screens)display.Draw(blank);
   now=1.3;compare();
   require(output.pieces[words].Unit==MotionUnit.Word&&output.pieces[words].Content?.Items.Length==Motions.Words(words.Value).Length,"word exit used the letter entrance");
   return $"animated title on two captures verified against unclipped output, max channel difference {peak}, with deferred letters, independent preview and word exit";
  }finally{
   reference.StopRenderingTimers();output.StopRenderingTimers();other.StopRenderingTimers();preview.StopRenderingTimers();programMotion=prior;
  }
 }
}
#endif
