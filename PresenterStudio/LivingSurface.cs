using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;
namespace PresenterStudio;
// Moving backgrounds on slides. The picture is painted away from the drawing thread and shared by every screen,
// preview, recording and stream that needs it, so more outputs do not mean more work.
public sealed partial class Surface{
 /// <summary>The slide a preview belongs to, so its background knows the song's speed, key and section.</summary>
 public Occurrence? Song{get;set;}
 Scene? behind;bool alive,backing;readonly bool steady;Occurrence? outgoingSong;double glowFrom=-1,glowTo=-1,glowAt;
 /// <summary>What a slide brings up behind itself. Previews show it under the words, as the audience will see it.</summary>
 public Scene? Behind{get=>behind;set{if(ReferenceEquals(behind,value))return;behind=value;InvalidateVisual();}}
 /// <summary>Lets a preview move. Still previews cost nothing between changes.</summary>
 public bool Alive{get=>alive;set{if(alive==value)return;alive=value;Wake();InvalidateVisual();}}
 /// <summary>For a picture somebody is changing by hand: one moving frame is kept and repainted, instead of one for every small change.</summary>
 public bool Own{get;set;}
 readonly string ownKey=Guid.NewGuid().ToString();
 void Wake(){if(alive&&preview?.BackgroundEffect?.Living?.Design.Hold==false){sceneMotion.Interval=TimeSpan.FromMilliseconds(30);sceneMotion.Start();}else if(snapshot==null)sceneMotion.Stop();}
 public void Preview(Cue cue,Occurrence? song=null){Song=song;Behind=SlidePicture.Behind(cue);Preview(cue.Visual);}
 BitmapSource Living(Scene s,LivingUse use,Snapshot? bind){
  bool old=ReferenceEquals(s,outgoing),live=preview==null&&snapshot!=null&&!stage;var who=old?outgoingSong:bind==null?Song:drawing==Plane.Announcement&&live?bind.AnnouncementCurrent:bind.Current;
  var recipe=LivingRecipe.For(s,use,LivingMood.Tempo(who?.Pace),who?.Key);double target=LivingMood.Energy(who?.Section);
  var dpi=VisualTreeHelper.GetDpi(this);
  double x=ActualWidth*dpi.DpiScaleX,y=ActualHeight*dpi.DpiScaleY;
  int width=LivingFrames.WidthFor(OutputRotation is 90 or 270?Math.Min(y,x*16/9):Math.Min(x,y*16/9));
  if(use.Design.Hold||!live&&!(alive&&preview!=null))return LivingFrames.Still(recipe,target,width);
  // The glow glides from a verse into a chorus instead of jumping. The outgoing slide shares it.
  double now=clock();if(glowTo<0){glowFrom=glowTo=target;glowAt=now;}double glow=glowFrom+(glowTo-glowFrom)*Motions.Smooth(Math.Clamp((now-glowAt)/2.5,0,1));if(!old&&target!=glowTo){glowFrom=glow;glowTo=target;glowAt=now;}
  return LivingFrames.Moving(recipe,glow,now,width,steady,Own?ownKey:null);
 }
 void Backing(DrawingContext d){
  if(behind==null)return;backing=true;try{SceneDraw(d,behind);}finally{backing=false;}
 }
 static void VideoCard(DrawingContext d,Element e,Rect r){d.DrawRectangle(BrushOf("#FF222A35"),null,r);Text(d,"▶  "+System.IO.Path.GetFileNameWithoutExtension(e.Value),new Rect(r.X+60,r.Y+30,Math.Max(1,r.Width-120),90),52,BrushOf("#9FB0C8"),"Left");}
}
static class LivingFrames{
 sealed class Slot{public required WriteableBitmap Picture;public required LivingPainter Painter;public required byte[] Pixels;public double Time,Glow,Used;public bool Busy;public string Shown="";}
 // Bitmaps belong to the thread that made them, so each drawing thread keeps its own.
 [ThreadStatic] static Dictionary<string,Slot>? slots;[ThreadStatic] static Dictionary<(string,int,int),BitmapSource>? stills;
 [ThreadStatic] static LivingPainter? small;
 internal static int Painted;
 // Match the physical destination. Only thumbnails share a low resolution;
 // a slow paint drops a frame rather than reducing quality on every output.
 internal static int WidthFor(double pixels)=>pixels switch{
  <=320=>320,<=640=>640,<=960=>960,<=1280=>1280,<=1600=>1600,<=1920=>1920,<=2560=>2560, _=>3840};
 static LivingFrames()=>LivingPictures.Decode=Open;
 static (int,int,byte[])? Open(byte[] file){using var s=new System.IO.MemoryStream(file);var f=BitmapDecoder.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];if(f.PixelWidth is <2 or >4000||f.PixelHeight is <2 or >4000)return null;var plain=new FormatConvertedBitmap(f,PixelFormats.Bgra32,null,0);var px=new byte[plain.PixelWidth*plain.PixelHeight*4];plain.CopyPixels(px,plain.PixelWidth*4,0);return(plain.PixelWidth,plain.PixelHeight,px);}
 internal static void Ready(){}
 static double Beats(LivingRecipe r,double time)=>time*r.Bpm/60;
 internal static BitmapSource Still(LivingRecipe r,double glow,int width){
  stills??=new();var key=(r.Key,(int)Math.Round(glow*20),width);
  if(stills.TryGetValue(key,out var known))return known;
  var p=width==320?small??=new(320,180):new LivingPainter(width,width*9/16);
  var px=new byte[p.Width*p.Height*4];p.Paint(r,37,glow,px);
  var made=BitmapSource.Create(p.Width,p.Height,96,96,PixelFormats.Bgr32,null,px,p.Width*4);
  made.Freeze();
  while(stills.Count>0&&(stills.Count>=80||stills.Values.Sum(x=>x.PixelWidth*x.PixelHeight)+p.Width*p.Height>12_000_000))
   stills.Remove(stills.Keys.First());
  return stills[key]=made;
 }
 internal static BitmapSource Moving(LivingRecipe r,double glow,double now,int width,bool exact,string? own=null){
  slots??=new();var key=(exact?"exact ":"")+width+"|"+(own??r.Key);
  if(!slots.TryGetValue(key,out var s)){
   foreach(var old in slots.Where(x=>!x.Value.Busy&&Math.Abs(now-x.Value.Used)>4).Select(x=>x.Key).ToArray())slots.Remove(old);
   int height=width*9/16;
   // Evict idle buffers by area, not just entry count. A UHD slot costs
   // 36 times the storage of a 640-wide preview.
   foreach(var old in slots.Where(x=>!x.Value.Busy).OrderBy(x=>x.Value.Used).ToArray()){
    if(slots.Count<12&&slots.Values.Sum(v=>v.Pixels.Length/4)+width*height<=17_000_000)break;
    slots.Remove(old.Key);
   }
   s=slots[key]=new(){Picture=new(width,height,96,96,PixelFormats.Bgr32,null),Painter=new(width,height),Pixels=new byte[width*height*4],Time=double.NegativeInfinity};exact=true;
  }
  s.Used=now;if(s.Time==now&&s.Glow==glow&&s.Shown==r.Key||s.Busy)return s.Picture;
  if(exact){s.Painter.Paint(r,Beats(r,now),glow,s.Pixels);Show(s,r,now,glow);return s.Picture;}
  if(s.Shown==r.Key&&Math.Abs(now-s.Time)<.026)return s.Picture;
  s.Busy=true;var thread=Dispatcher.CurrentDispatcher;
  Task.Run(()=>{
   bool good=true;
   try{s.Painter.Paint(r,Beats(r,now),glow,s.Pixels);}catch{good=false;}
   thread.BeginInvoke(DispatcherPriority.Render,()=>{try{if(good)Show(s,r,now,glow);}finally{s.Busy=false;}});
  });
  return s.Picture;
 }
 static void Show(Slot s,LivingRecipe r,double now,double glow){s.Picture.WritePixels(new(0,0,s.Painter.Width,s.Painter.Height),s.Pixels,s.Painter.Width*4,0);s.Time=now;s.Glow=glow;s.Shown=r.Key;Painted++;}
}
