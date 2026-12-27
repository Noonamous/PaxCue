using System.Windows;
using System.Windows.Controls;
#if !MAC
using System.Windows.Automation.Peers;
using System.Windows.Input;
#endif
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Compare rendered public pixels, including the moment the operator interrupts a build.
 // The unstyled reference exposes only the lines meant to be visible at that click.
 static void VerifyOutputVisibility(){
  static void check(bool pass,string name){if(!pass)throw new InvalidOperationException("Audience protection failed: "+name);}
  static Element text(string value)=>new(Guid.NewGuid(),ShapeType.Text,value,50,50,1820,980);
  static bool ink(byte[] pixels){for(int i=2;i<pixels.Length;i+=3)if(pixels[i]>96)return true;return false;}
  static byte[] pixels(Snapshot state,string style){
   var face=new Surface(false,()=>0){OutputStyle=style};try{face.Draw(state);return CaptureFrame(face,320,180);}finally{face.StopRenderingTimers();}
  }
  var marker=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,40,40,Build:1,Opacity:0);
  var words=text("GO NOW\nNEXT WORDS") with{Build=2,BuildLines=true,Exit="Fade out",ExitSeconds=3};
  var conditional=text("CONDITION FALSE") with{Show="Timer running"};
  var privateBox=text("PRIVATE") with{Binding="Notes"};
  var slide=new Scene("Reveals",[marker,words,conditional,privateBox,text("INVISIBLE") with{Opacity=0}]);
  var a=new Cue(Guid.NewGuid(),"First",slide,[],"PRIVATE NOTE");
  var b=new Cue(Guid.NewGuid(),"Second",new Scene("Clear",[]),[new(ActionKind.StartTimer,Argument:"Start",Seconds:60)],Transition:TransitionKind.Dissolve,TransitionSeconds:1);
  var item=new Presentation(Guid.NewGuid(),"Synthetic",[a,b],[new(Guid.NewGuid(),"Entry","#AAAAAA",[a.Id,b.Id])],[]);
  var routed=new DisplayProfile(Guid.NewGuid(),"One slot",false);
  var theme=new Theme("One slot","#000000","Segoe UI","#FFFFFF",64,"Center",false,false,Slides:[new("One",new("One",[text("Slot")]))]);
  var clear=new ClearProfile(Guid.NewGuid(),"Pen and messages",Plane.Message);
  var curtain=new StageTemplate("Covered",new("Covered",[]));
  var show=new Workspace(1,"Outputs",[item],[new(Guid.NewGuid(),"Show",[new(Guid.NewGuid(),item.Id)])],
   [new("All",Plane.All,Routes:[new(routed.Id,Plane.All,theme)]),new("Hidden",Plane.Media,1)],[],Displays:[routed],Masks:[curtain],ClearProfiles:[clear]);
  var e=new Engine(show);check(e.Take(0),"first cue");
  Snapshot styled()=>OutputProjection.Apply(e.State,routed,null,null);
  static Snapshot replace(Snapshot s,Scene visible)=>s with{Layers=new Dictionary<Plane,Scene>{{Plane.Slide,visible}}};
  void lyrics(string? expected){
   var reference=replace(e.State,new("Reference",expected==null?[]:[text(expected)]));
   foreach(var style in new[]{"Lyric banner","Green-key lyrics"}){
    var plain=pixels(reference,style);check(ink(plain)==(expected!=null),style+" reference");
    check(pixels(e.State,style).SequenceEqual(plain)&&pixels(styled(),style).SequenceEqual(plain),style+" content at click "+e.State.BuildStep);
   }
  }
  lyrics(null);
  check(e.Next()&&e.State.BuildStep==1&&!ink(pixels(styled(),"Program")),"an earlier graphic consumes its click even when omitted by a theme");
  lyrics(null);
  check(e.Next()&&e.State.BuildStep==2&&ink(pixels(styled(),"Program")),"first line appears on the correct click");
  lyrics("GO NOW");
  foreach(var fill in new[]{"Cut out","Invert behind"}){
   byte[] painted(string later)=>pixels(replace(e.State,new("Fill",[marker,words with{Value="GO NOW\n"+later,TextFill=fill}])),"Program");
   var first=painted("HIDDEN");check(ink(first)&&first.SequenceEqual(painted("SECRET")),"unrevealed lines stay hidden under "+fill);
  }
  check(e.Next()&&e.State.BuildStep==3,"second line");lyrics(words.Value);
  check(e.Previous()&&e.State.BuildStep==2,"previous hides the second line again");lyrics("GO NOW");
  var before=e.State;double now=0;var face=new Surface(false,()=>now);
  try{
   face.Draw(before);var first=CaptureFrame(face,320,180);check(ink(first),"visible before exit");
   check(e.Take(1),"interrupt build");face.Draw(e.State);
   check(CaptureFrame(face,320,180).SequenceEqual(first),"exit preserves partial line count and old conditions");
   now=3.1;face.InvalidateVisual();check(!ink(CaptureFrame(face,320,180)),"departing text expires");
   face.Draw(before);e.Execute(new CueAction(ActionKind.SetPlane,Plane.Slide,new("New",[],"#FFFFFF")),new CueAction(ActionKind.SetLook,Argument:"Hidden"));
   face.Draw(e.State);now+=.2;face.InvalidateVisual();check(!ink(CaptureFrame(face,320,180)),"a masked replacement cannot flash during a look fade");
  }finally{face.StopRenderingTimers();}
  e.Execute(new CueAction(ActionKind.SetLook,Argument:"All"),new CueAction(ActionKind.StopTimer));e.Take(0);e.Build(3);
  e.Execute(new CueAction(ActionKind.SetMask,Argument:curtain.Name));
  foreach(var style in new[]{"Program","Lyric banner","Green-key lyrics",OutputStyles.AlphaKey})
   check(!ink(pixels(styled(),style)),style+" honors a closed mask");
  e.Execute(new CueAction(ActionKind.SetLook,Argument:"All"),new CueAction(ActionKind.SetStageMessage,Argument:"STAGE ONLY"),new CueAction(ActionKind.SetPlane,Plane.Message,new("Message",[text("NOTICE")])));
  e.Annotate(new("Pen",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,1920,1080,"#FF0000")]));
  var marked=e.State;check(pixels(marked,"Program")[2]>200,"pen is visible");
  e.Execute(new CueAction(ActionKind.ClearProfile,Argument:clear.Id.ToString()));
  check(e.State.Drawing==null&&!e.State.Layers.ContainsKey(Plane.Message)&&pixels(e.State,"Program")[2]==0&&
   ReferenceEquals(marked.Layers[Plane.Slide],e.State.Layers[Plane.Slide])&&e.State.StageMessage=="STAGE ONLY"&&
   marked.CueSerial==e.State.CueSerial&&marked.DeviceSerial==e.State.DeviceSerial&&marked.MediaSerial==e.State.MediaSerial,"message clear also clears live drawing without a replay");
 }

 // Windowed-only rehearsal. A saved profile can change in the draft, while the
 // existing window and every monitor continue to use its original settings.
 async Task VerifyNamedOutputMonitors(){
  static void check(bool pass,string step){if(!pass)throw new InvalidOperationException("Output monitoring failed: "+step);}
  async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);}
  var sample=SampleService();
  var layout=new StageTemplate("Private stand",new("Private confidence",[
   new(Guid.NewGuid(),ShapeType.Text,"",120,90,1680,560,"#FFFFFF",92,Binding:"Current text"),
   new(Guid.NewGuid(),ShapeType.Text,"",120,720,1680,200,"#FAC057",60,Binding:"Stage message")],"#151E32"));
  var hall=new DisplayProfile(Guid.NewGuid(),"Main hall",false,SafeMargin:.08,Rotate:180,Calibration:new(MaskLeft:.07,Brightness:.9));
  var lyrics=new DisplayProfile(Guid.NewGuid(),"Lower third",false,Look:"Lyrics only",OutputStyle:"Lyric banner");
  var stand=new DisplayProfile(Guid.NewGuid(),"Band monitor",true,StageLayout:layout.Name,SafeMargin:.04);
  var test=sample with{StageTemplates=[layout],Displays=[hall,lyrics,stand,new(Guid.NewGuid(),"Lobby TV",false,Look:"Full program")]};
  var before=outputs.Keys.ToHashSet();
  try{
   LoadWorkspace(test,test.Playlists[0].Id);
   engine.Execute(new CueAction(ActionKind.ClearPlanes,Plane.All),new CueAction(ActionKind.SetLook,Argument:"Full program"),new CueAction(ActionKind.SetStageMessage,Argument:"Stand by for welcome"));
   ManualTake(0);await settle();var live=engine.State;
   void select(DisplayProfile profile)=>previewSelect!.SelectedIndex=Array.FindIndex(previewScreens,p=>p.Id==profile.Id)+2;
   DashboardTile tile(DisplayProfile p)=>dashboardTiles.Single(t=>t.Profile?.Id==p.Id);
   Window open(DisplayProfile p){OpenSavedScreen(p);return profileWindows.Single(entry=>entry.Value.Id==p.Id).Key;}
   ShowOutputDashboard();ShowMultiview();await settle();
   check(tile(lyrics).Status.Text==T("Closed (preview)")&&outputs.Count==before.Count,"closed previews never open a route");
   var room=open(hall);var feed=open(lyrics);var confidence=open(stand);
   select(hall);audiencePicker!.Box.SelectedIndex=1;stagePicker!.Box.SelectedIndex=1;await settle();
   bool sameGeometry(Surface view,DisplayProfile p)=>view.SafeMargin==p.SafeMargin&&view.OutputRotation==p.Rotate&&view.Calibration==p.Calibration&&view.OutputStyle==p.OutputStyle;
   check(sameGeometry(audiencePreview,hall)&&sameGeometry(multiAudience!,hall)&&sameGeometry(tile(hall).Surface,hall)&&sameGeometry(outputs[room],hall),"all views match the hall geometry and correction");
   check(sameGeometry(multiStage!,stand)&&tile(stand).Status.Text==T("Window open")&&ForRoute(confidence,live).StageScene==layout.Layout,"stage preview follows the open confidence layout");
   select(lyrics);audiencePicker.Box.SelectedIndex=2;await settle();
   check(sameGeometry(audiencePreview,lyrics)&&sameGeometry(multiAudience!,lyrics)&&sameGeometry(tile(lyrics).Surface,lyrics),"all monitors use the lyric style");
   var measured=tile(lyrics).Surface;
   var priorSize=measured.RenderSize;
   var expected=CaptureFrame(outputs[feed],320,180);
   check(expected.Any(x=>x>160)&&expected.SequenceEqual(CaptureFrame(audiencePreview,320,180))&&expected.SequenceEqual(CaptureFrame(tile(lyrics).Surface,320,180))&&
    expected.SequenceEqual(CaptureFrame(multiAudience!,320,180)),"window, operator, dashboard and multiview lyric pixels match");
   ToggleScreen(feed);await settle();
   check(outputs[feed].Off&&audiencePreview.Off&&multiAudience!.Off&&tile(lyrics).Surface.Off&&tile(lyrics).Status.Text==T("Picture off")&&
    !outputs[room].Off&&!outputs[confidence].Off&&CaptureFrame(tile(lyrics).Surface,320,180).All(x=>x==0),"picture-off reaches only the selected route and all its monitors");
   check(measured.RenderSize==priorSize,"pixel inspection preserves the assembled dashboard layout");
#if !MAC
   static bool announced(UIElement element,string title,string status){
    var peer=UIElementAutomationPeer.CreatePeerForElement(element);
    return peer!=null&&peer.GetName().Contains(title)&&peer.GetItemStatus()==status;
   }
   check(announced(tile(lyrics).Status,lyrics.Name,T("Picture off"))&&announced(audiencePicker.Caption,lyrics.Name,T("Picture off")),"dashboard and multiview expose route and picture state to accessibility clients");
#endif
   SaveWindow("route-calibration.png",outputDashboard!);
   // The rotation above is intentional. Return to a normal rehearsal profile for the
   // public-facing overview and prove the corrected draft is used only after reopening.
   var upright=hall with{Rotate=0};
   Rebase(doc with{Displays=doc.Displays!.Select(p=>p.Id==hall.Id?upright:p).ToArray()});
   check(sameGeometry(outputs[room],hall),"draft rotation must not change an open display");
   room.Close();await settle();room=open(upright);await settle();
   check(sameGeometry(tile(upright).Surface,upright),"reopened hall uses upright profile");
   SaveWindow("route-dashboard.png",outputDashboard!);
   ToggleScreen(feed);await settle();
   check(!audiencePreview.Off&&expected.SequenceEqual(CaptureFrame(audiencePreview,320,180)),"picture resumes without another take");
   SaveWindow("route-multiview.png",multiview!);
   var edited=lyrics with{Rotate=90,SafeMargin=.12,OutputStyle="Green-key lyrics"};
   Rebase(doc with{Displays=doc.Displays!.Select(p=>p.Id==edited.Id?edited:p).ToArray()});await settle();
   check(sameGeometry(audiencePreview,lyrics)&&sameGeometry(outputs[feed],lyrics)&&sameGeometry(tile(lyrics).Surface,lyrics),"saved edits do not move the open output or its previews");
   feed.Close();await settle();
   check(tile(edited).Status.Text==T("Closed (preview)")&&sameGeometry(audiencePreview,edited)&&sameGeometry(multiAudience!,edited),"closed route shows the newly saved settings");
   feed=open(edited);await settle();
   check(sameGeometry(outputs[feed],edited)&&tile(edited).Status.Text==T("Window open"),"explicit reopen uses the new settings");
   var extras=new[]{new DisplayProfile(Guid.NewGuid(),T("Audience"),false),new DisplayProfile(Guid.NewGuid(),T("Audience"),false),new DisplayProfile(Guid.NewGuid(),T("Stage"),true)};
   Rebase(doc with{Displays=[..doc.Displays!,..extras]});await settle();
   check(dashboardTiles.Count==8&&dashboardForward!.IsEnabled,"six named tiles on the first page");
   static bool unique(Selector box)=>box.Items.Cast<string>().Distinct(StringComparer.OrdinalIgnoreCase).Count()==box.Items.Count;
   check(unique(previewSelect!)&&unique(audiencePicker.Box)&&unique(stagePicker.Box)&&
    previewSelect!.Items.Cast<string>().Contains(hall.Name)&&audiencePicker.Box.Items.Cast<string>().Contains(lyrics.Name),"duplicate and generic screen names disambiguated without relabeling a unique route");
   dashboardForward!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
   check(dashboardTiles.Count==3&&tile(extras[^1]).Status.Text==T("Closed (preview)")&&dashboardBack!.IsEnabled,"last saved output reachable without opening it");
   dashboardBack!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await settle();
   check(tile(lyrics).Status.Text==T("Window open")&&ReferenceEquals(engine.State,live)&&outputs.Count==before.Count+3,"monitor controls preserve the live snapshot and open windows");
#if !MAC
   // Tunnel the same event WPF delivers to a focused selector or paging button.
   // No desktop keys are injected and the test window stays hidden.
   static bool key(UIElement target,Key which){
    var source=PresentationSource.FromVisual(target)??throw new InvalidOperationException("Missing monitor window");
    var args=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,which){RoutedEvent=UIElement.PreviewKeyDownEvent};
    target.RaiseEvent(args);return args.Handled;
   }
   foreach(var control in new UIElement[]{dashboardForward!,audiencePicker.Box}){
    var unchanged=engine.State;key(control,Key.Right);
    check(ReferenceEquals(unchanged,engine.State),"route controls keep arrow keys without moving the show");
    check(key(control,Key.F8)&&engine.State.AudienceBlack&&key(control,Key.F8)&&!engine.State.AudienceBlack,"monitor window blackout and return");
    autoFollow.Arm(engine);
    try{check(key(control,Key.F10)&&!autoFollow.Armed,"monitor window stops auto-advance");}finally{autoFollow.Disarm();}
    select(edited);ToggleScreen(feed);
    check(key(control,Key.F9)&&!engine.State.Layers.ContainsKey(Plane.Slide)&&engine.State.CueSerial==unchanged.CueSerial,"monitor window clears only slides without retaking");
    check(audiencePreview.Off&&nothingOn.Visibility==Visibility.Collapsed,"empty-show hint cannot cover picture-off");
    ToggleScreen(feed);
    check(nothingOn.Visibility==Visibility.Collapsed,"named previews do not carry the default empty-show hint");
    previewSelect!.SelectedIndex=0;
    engine.Annotate(new Scene("Pen",[new(Guid.NewGuid(),ShapeType.Rectangle,"",70,70,140,140)]));
    check(engine.State.Layers.Count==0&&programStatus.Text==LiveLabel&&liveTag.Background==Accent&&nothingOn.Visibility==Visibility.Collapsed,"a drawing alone lights the program indicator");
    engine.Annotate(null);ManualTake(0);
   }
#endif
   select(edited);
   var reassigned=new DisplayProfile(edited.Id,edited.Name,true,StageLayout:layout.Name);
   Rebase(doc with{Displays=doc.Displays!.Select(p=>p.Id==edited.Id?reassigned:p).ToArray()});await settle();
   var unchangedWindow=outputs[feed];var snapshot=engine.State;bool rejected=false;
   try{OpenOutput(true,null,null,reassigned);}catch(InvalidOperationException){rejected=true;}
   check(rejected&&outputs.Count==before.Count+3&&ReferenceEquals(outputs[feed],unchangedWindow)&&!outputs[feed].IsStage&&
    PreviewProfile is {Stage:false}&&profileWindows.Values.Count(p=>p.Id==edited.Id)==1&&ReferenceEquals(snapshot,engine.State),"a draft role change cannot open a second window with the same ID or redirect its live preview");
   feed.Close();await settle();
   check(previewSelect!.SelectedIndex==0&&audiencePreview.Visibility==Visibility.Visible&&stagePreview.Visibility==Visibility.Collapsed,"closing a reassigned route leaves the audience preview public");
  }finally{
   if(previewSelect!=null)previewSelect.SelectedIndex=0;
   outputDashboard?.Close();multiview?.Close();
   foreach(var w in outputs.Keys.Where(w=>!before.Contains(w)).ToArray())w.Close();
   engine.Execute(new CueAction(ActionKind.SetStageMessage,Argument:""));
  }
 }
}
