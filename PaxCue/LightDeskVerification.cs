using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 async Task<string> VerifyLightDesk(){
  var sample=SampleService();
  sample=sample with{Library=sample.Library.Select(song=>song with{Cues=song.Cues.Select(cue=>cue with{
   Visual=Scene.Text("Evening Gathering")}).ToArray()}).ToArray()};
  LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);
  var live=engine.State;
  async Task settle(){await Task.Delay(230);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);}
  void same()=>Must(engine.State.TakeSerial==live.TakeSerial&&engine.State.Layers.SequenceEqual(live.Layers),"design preview leaked to program");
  string file(string name)=>Path.Combine(VerificationFiles.Folder,name);
  LivingPanel(engine.Sequence[3]);var g=livingWindow!;
  g.UpdateLayout();Press(g,"Begin with First Light");await settle();
  SaveWhole("Design-gallery.png",g,2);Press(g,"Make it yours");
  var m=livingMaker!;m.UpdateLayout();
  var words=Within<CheckBox>(m).Single(c=>Equals(c.Content,Ui.T("Show words")));
  words.IsChecked=false;words.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
  await settle();SaveWhole("Design-studio.png",m,2);
  string label(DependencyObject e)=>AutomationProperties.GetName(e);
  Slider slider(string n)=>Within<Slider>(m).Single(s=>label(s)==n);
  ComboBox choice(string n)=>Within<ComboBox>(m).Single(b=>label(b)==n);
  Press(m,"Apply Cobalt palette");Press(m,"Path Arc");
  choice("Gradient").SelectedIndex=1;
  slider("Lines").Value=12;slider("Line width").Value=.28;slider("Glow").Value=.48;slider("Curvature").Value=.44;
  choice("Time direction").SelectedIndex=1;
  Must(m.Chosen is {Line:{Count:12,Glow:.48},Reverse:true}&&m.Design.Sky==1,"native inspector changes");
  Press(m,"Edit points");var path=m.Chosen!.Path;
  m.Press(new(.5,.43));m.Drag(new(.55,.58));m.Release();
  Must(path!=m.Chosen.Path,"drag a control point");
  m.Undo();Must(path==m.Chosen.Path,"undo the whole point drag");Press(m,"Redo (Ctrl+Y)");
  await settle();SaveWhole("Design-points.png",m,2);Press(m,"Done editing");
  Press(m,"+ Particles");slider("Particle density").Value=.69;Must(m.Chosen!.Density==.69,"adjust particle field");
  var hold=Within<CheckBox>(m).Single(c=>Equals(c.Content,Ui.T("Save as still")));
  void toggle(){hold.IsChecked=hold.IsChecked!=true;hold.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));}
  toggle();slider("Still frame").Value=21.25;Must(m.Design.Hold&&m.Design.Moment==21.25,"hold mode");
  Must(!new BackgroundEffect(Living:new(m.Design)).Animated,"held scene keeps ticking");var still=m.Design;
  var r=LivingRecipe.For(Scene.Text("Quiet"),new(still));
  var p=new LivingPainter(320,180);var a=new byte[320*180*4];var b=new byte[a.Length];
  p.Paint(r,1,.5,a);p.Paint(r,99,.5,b);Must(a.SequenceEqual(b),"held frame drifted");
  toggle();Must(!m.Design.Hold,"return to motion");same();
  m.Called("Evening sky","Studio");var mark=m.Design.Mark;Press(m,"Save background");
  await settle();Press(g,"Use on the whole song");same();
  var workspace=file("sample.presenter.json");doc.Write(workspace);
  var restored=Workspace.Read(workspace);
  Must(restored.Backgrounds!.Single().Mark==mark&&restored.Library.SelectMany(x=>x.Cues).Any(c=>c.Visual.BackgroundEffect?.Living?.Design.Mark==mark),"design and applied cue reopened");
  var rec=new RecoveryStore(file("design-recovery"));rec.Checkpoint(restored);
  Must(rec.Latest()!.Value.Workspace.Backgrounds!.Single().Mark==mark,"draft recovery");
  LivingFile.Write(file("still.livingbackground"),still);
  Must(LivingFile.Read(file("still.livingbackground")).Mark==still.Mark,"standalone preset");
  engine.Take(3);await settle();
  Must(engine.State.Layers[Plane.Slide].BackgroundEffect?.Living?.Design.Mark==mark,"explicit take updates program");
  foreach(bool stage in new[]{false,true}){
   var surface=new Surface(stage,()=>18){Width=1920,Height=1080};
   surface.Measure(new Size(1920,1080));surface.Arrange(new Rect(0,0,1920,1080));surface.Draw(engine.State);
   surface.UpdateLayout();SaveVisual(stage?"Stage.png":"Audience.png",surface);surface.StopRenderingTimers();
  }
  Must(!new LightPath(25).Valid&&!new LightPath(Glow:double.NaN).Valid&&!(still with{Moment=90}).Valid,"reject corrupt controls");
  Must(LivingFrames.WidthFor(1920)==1920&&LivingFrames.WidthFor(3840)==3840,"output sizing");
  int checks=0;LivingTests.Run((ok,detail)=>{Must(ok,detail);checks++;});
  return $"PASS. Native gallery, palette, gradient, line count, glow, reverse, change and undo point, particle density, still/animated, save, apply, workspace reopen, recovery and portable preset. Isolated preview until take. Stage and audience captures. {checks} background checks.";
 }
 // Offline frame sequence for visual QA. Render with the same exact-time
 // frame path as deterministic output, never attach to physical screens.
 async Task<string> LightMotion(){
  var looks=LivingStarts.All();
  foreach(int index in new[]{8,9}){
   var recipe=new LivingRecipe(looks[index],LivingMood.AsMade,120,1,0,1,null,null);
   foreach(int w in new[]{1920,3840}){
    int h=w*9/16;
    var bytes=new byte[w*h*4];int frames=w==1920?90:1;
    string name=(index==8?"Harp":"Dawn")+"-"+w;
    using var file=File.Create(Path.Combine(VerificationFiles.Folder,name+".bgra"));
    for(int i=0;i<frames;i++){
     var source=LivingFrames.Moving(recipe,.85,18+i/30d,w,true);
     Must(source.PixelWidth==w&&source.PixelHeight==h,"native frame extent");
     source.CopyPixels(bytes,w*4,0);file.Write(bytes);
     if(i==0){
      var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(source));
      using var output=File.Create(Path.Combine(VerificationFiles.Folder,name+".png"));png.Save(output);
     }
     if(i%8==0)await Dispatcher.Yield(DispatcherPriority.Background);
    }
   }
  }
  return "Two 90-frame 1920 x 1080 sequences at 30 fps with matching native UHD stills";
 }
}
