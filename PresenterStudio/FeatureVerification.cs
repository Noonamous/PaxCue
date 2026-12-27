using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
// Drives the newer features through their real windows with a slide live, and proves the live slide is not disturbed.
public partial class MainWindow{
 static async Task<bool> Until(Func<bool> done,int milliseconds=8000){for(int i=0;i<milliseconds/25;i++){if(done())return true;await Task.Delay(25);}return done();}
 async Task<string> VerifySlideFeatures(Func<Task> settle){
  var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);await settle();var start=doc;var live=engine.State;void same(string at)=>Must(ReferenceEquals(engine.State.Current,live.Current)&&engine.State.TakeSerial==live.TakeSerial,"live program changed after "+at);
  // Choose a run, change it in one step, turn it off, step over it, remove it, undo.
  ChooseSlide(5,false);ChooseSlide(7,true);Must(ChosenSlides().Length==3&&engine.Cursor==3,"Shift+click chooses a run without taking");await settle();var menu=new ContextMenu();FillManyMenu(menu,ChosenSlides());void pick(params string[] path){ItemsControl at=menu;foreach(var n in path)at=at.Items.OfType<MenuItem>().Single(i=>System.Windows.Automation.AutomationProperties.GetName(i)==n);((MenuItem)at).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));}
  pick("Transition","Soft wipe");Must(ChosenSlides().Length==3&&ChosenSlides().All(o=>CueOf(o).Transition==TransitionKind.SoftWipe),"bulk transition");FillManyMenu(menu,ChosenSlides());pick("Turn off");Must(ChosenSlides().All(o=>o.Cue.Disabled),"bulk turn off");same("bulk edit");await settle();SaveVisual("slides-chosen.png",Host);
  ChooseSlide(4,false);ChooseSlide(4,false);Must(DispatchOperatorKey(Key.Delete,ModifierKeys.None,false,OperatorInputFocus.Show)&&ChosenSlides().Length==0,"Delete removes chosen slides");same("removing slides");
  while(doc!=start)UndoDraft();await settle();ChooseSlide(4,false);var off=ChosenSlides();EditMany(off,(p,ids)=>SlideEdits.Enable(p,ids,false),"off");ClearChosen();int before=engine.Cursor;ManualNext();Must(engine.Cursor>4&&!engine.Sequence[engine.Cursor].Cue.Disabled,"Next steps over a turned-off slide");
  // A foot pedal key works on Show only.
  Rebase(doc with{Shortcuts=[new Shortcut("Space","next")]});int at=engine.Cursor;Must(!DispatchOperatorKey(Key.Space,ModifierKeys.None,false,OperatorInputFocus.Editing)&&engine.Cursor==at,"pedal key ignored while typing");Must(DispatchOperatorKey(Key.Space,ModifierKeys.None,false,OperatorInputFocus.Show)&&engine.Cursor==engine.PreviousIndex+1||engine.Cursor>at,"pedal key takes next");
  while(doc!=start)UndoDraft();engine.Take(3);live=engine.State;
  // Pen on the live picture.
  LiveDrawing();drawStroke!(Enumerable.Range(0,40).Select(i=>new Point(400+i*20,500+Math.Sin(i/4d)*80)));Must(engine.State.Drawing?.Elements.Length==1&&ReferenceEquals(engine.State.Current,live.Current),"pen mark is live");await settle();SaveWindow("live-drawing.png",drawingWindow!);Press(drawingWindow!,"Undo mark");Must(engine.State.Drawing==null,"undo mark");drawStroke!([new(1,1),new(300,300)]);drawingWindow!.Close();Must(engine.State.Drawing==null&&drawingWindow==null,"closing removes every mark");same("live drawing");
  // Drawing tools in the editor.
  var editor=new VisualEditor(this,Scene.Text("Draw")){Opacity=0,ShowInTaskbar=false,ShowActivated=false};editor.Show();editor.UpdateLayout();Must(editor.DrawCheck(),"pen and curve tools make editable drawings");SaveWindow("draw-tools.png",editor);editor.Close();
  // A real page from this computer, shown on the program and let go when the slide leaves.
  string web="web page viewer not installed";
  if(WebPages.Find()!=null){
   using var server=new TcpListener(IPAddress.Loopback,0);server.Start();int port=((IPEndPoint)server.LocalEndpoint).Port;using var stop=new CancellationTokenSource();_=Task.Run(async()=>{try{while(true){var c=await server.AcceptTcpClientAsync(stop.Token);_=Task.Run(async()=>{using(c)try{using var s=c.GetStream();var buffer=new byte[8192];int got=await s.ReadAsync(buffer,stop.Token);if(got==0)return;var body=Encoding.UTF8.GetBytes("<body style='margin:0;background:#00c800'><script>let n=0;setInterval(()=>document.body.style.background=(n++%2)?'#00c800':'#00d000',200)</script></body>");await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"),stop.Token);await s.WriteAsync(body,stop.Token);}catch(Exception e) when(e is IOException or OperationCanceledException or SocketException){}});}}catch{}});
   string url=$"http://127.0.0.1:{port}/";var page=new Cue(Guid.NewGuid(),"Page",new Scene("Page",[VisualEditor.WebElement(url)],"#000000"),[]);var plain=new Cue(Guid.NewGuid(),"Plain",Scene.Text("After"),[]);var p=new Presentation(Guid.NewGuid(),"Web",[page,plain],[new(Guid.NewGuid(),"G","#4B8C6B",[page.Id,plain.Id])],[]);LoadWorkspace(sample with{Library=[p],Playlists=[new(Guid.NewGuid(),"W",[new(Guid.NewGuid(),p.Id)])],LibraryCollections=null,Calendar=null,Timelines=null,Shortcuts=null},Guid.Empty);
   await settle();Must(WebPages.Shared.Count==0,"opening a workspace loads no page");engine.Take(0);Must(await Until(()=>WebPages.Shared.Frame(url)!=null,20000),"web page did not appear: "+WebPages.Shared.Report(url));var surface=new Surface();int i=((180-1-90)*((320*3+3)&~3))+160*3;string seenPx="";bool green(){surface.Draw(engine.State);surface.InvalidateVisual();var px=CaptureFrame(surface,320,180);seenPx=$"{px[i]},{px[i+1]},{px[i+2]}";return px[i+1]>170&&px[i]<60&&px[i+2]<60;}Must(green(),"the first picture is the page itself, never an empty one: "+seenPx);surface.StopRenderingTimers();engine.Take(1);Must(await Until(()=>WebPages.Shared.Count==0&&!WebPages.Shared.Running),"web page closes with its slide");stop.Cancel();web="live web page over loopback shown and closed";
  }
  return "several slides chosen, changed, turned off and removed; live drawing and drawing tools; "+web;
 }
}
public sealed partial class VisualEditor{
 internal bool DrawCheck(){
  int n=author.Current.Elements.Length;Draw("Pen");DrawDown(new(300,300));for(int i=1;i<30;i++)DrawMove(new(300+i*20,300+Math.Sin(i/3d)*90));DrawUp();if(author.Current.Elements.Length!=n+1)return false;CancelDrawing();
  Draw("Curve");foreach(var p in new Point[]{new(1200,500),new(1600,500),new(1400,850)}){DrawDown(p);DrawMove(new(p.X+90,p.Y+20));DrawUp();}DrawDown(new(1205,503));bool ok=author.Current.Elements.Length==n+2&&drawTool==null&&author.Current.Elements[^1] is {Type:ShapeType.Path} e&&e.Value.EndsWith("Z")&&e.Value.Contains('C');UpdateLayout();return ok;
 }
}
