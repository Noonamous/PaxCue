using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
static class LivingTests{
 static byte[] Paint(LivingRecipe r,double beats,double energy){var b=new byte[320*180*4];new LivingPainter(320,180).Paint(r,beats,energy,b);return b;}
 static double Light(byte[] b,int i)=>.2126*LivingColor.Light(b[i+2]/255d)+.7152*LivingColor.Light(b[i+1]/255d)+.0722*LivingColor.Light(b[i]/255d);
 static double Mean(byte[] b){double n=0;for(int i=0;i<b.Length;i+=4)n+=Light(b,i);return n/(b.Length/4);}
 static double Contrast(double a,double b)=>(Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
 static double Apart(byte[] a,byte[] b){double n=0;for(int i=0;i<a.Length;i++)n+=Math.Abs(a[i]-b[i]);return n/a.Length;}
 public static void Run(Action<bool,string> need){
  Scene ink(string color)=>Scene.Text("Let the morning shine") is var s?s with{Elements=[s.Elements[0] with{Color=color}]}:null!;
  // Words stay readable on every beginning, in every mood, on the brightest moment, with light and dark words.
  var hard=new LivingDesign(Guid.NewGuid(),"All at once","","#FFFFFF","#000000",LivingLayer.Textures.Select(k=>new LivingLayer(Guid.NewGuid(),k,"#FFFFFF",1,1,1)).Concat(LivingLayer.Brushes.Select(k=>new LivingLayer(Guid.NewGuid(),k,"#FFFFFF",1,1,1,"Breathe","0,500 1000,400 600,900"))).ToArray());need(hard.Valid,"every kind of layer is valid");
  double worst=99;string where="";foreach(var d in LivingStarts.All().Append(hard))foreach(var color in new[]{"#FFFFFF","#FFF4D6","#101010","#1B2A4A"})foreach(var mood in new[]{"Calm","Powerful"}){var r=LivingRecipe.For(ink(color),new(d,mood),120,"D");double words=LivingColor.Read(color)!.Value.Luminance;foreach(var beat in new[]{.15,33.2}){var px=Paint(r,beat,1);for(int i=0;i<px.Length;i+=4){double c=Contrast(words,Light(px,i));if(c<worst){worst=c;where=d.Name+" with "+color;}}}}
  need(worst>=4.5,$"words keep a contrast of 4.5 on every background, lowest was {worst:0.00} on {where}");
  need(LivingStarts.All().All(d=>d.Valid)&&LivingStarts.Blank().Valid&&LivingStarts.All().Select(d=>d.Id).Distinct().Count()==LivingStarts.All().Length,"beginnings are valid");
  // The same moment is always the same picture, it moves, and it follows the song.
  var first=LivingStarts.All()[0];var made=LivingRecipe.For(ink("#FFFFFF"),new(first),96,"G");need(Paint(made,12.3,.5).SequenceEqual(Paint(made,12.3,.5)),"same moment, same picture");
  foreach(var d in LivingStarts.All())need(Apart(Paint(LivingRecipe.For(ink("#FFFFFF"),new(d)),4,.5),Paint(LivingRecipe.For(ink("#FFFFFF"),new(d)),12,.5))>.15,d.Name+" moves");
  need(Mean(Paint(made,12.5,.95))>Mean(Paint(made,12.5,.3))*1.1,"a chorus glows more than an intro");need(made.Bpm==96&&LivingRecipe.For(ink("#FFFFFF"),new(first,Bpm:130),96).Bpm==130&&LivingRecipe.For(ink("#FFFFFF"),new(first)).Bpm==72,"tempo from the song, or typed, or usual");
  need(LivingMood.Tempo("96 BPM  6/8")==96&&LivingMood.Tempo("")==0&&LivingMood.For(70,"G")=="Calm"&&LivingMood.For(130,"Em")=="Powerful"&&LivingMood.For(70,"Cmaj7")=="Calm"&&LivingMood.For(70,"F#m")=="Reflective"&&LivingMood.Energy("Pre-Chorus")<LivingMood.Energy("Chorus"),"mood from speed and key");
  // Nothing flickers: from one frame to the next the whole picture changes very little, even in fast songs.
  foreach(var bpm in new[]{72d,140,200}){var r=LivingRecipe.For(ink("#FFFFFF"),new(first,"Powerful",Bpm:bpm));double before=-1,jump=0;for(int f=0;f<30;f++){double light=LivingColor.Shown(Mean(Paint(r,f/30d*bpm/60,1)));if(before>=0)jump=Math.Max(jump,Math.Abs(light-before));before=light;}need(jump<.035,$"no flicker at {bpm} BPM, largest step {jump:0.000}");}
  var themed=Scene.Text("Words") with{Background="#0B3D2E"};need(LivingRecipe.For(themed,new(first,MatchTheme:true)).ThemeTop=="#0B3D2E"&&Apart(Paint(LivingRecipe.For(themed,new(first,MatchTheme:true)),4,.5),Paint(LivingRecipe.For(themed,new(first)),4,.5))>2,"the slide's colors are used when asked");
  // Strokes.
  var wobble=Enumerable.Range(0,900).Select(i=>(i/900d,.5+.3*Math.Sin(i/20d),1d)).ToArray();var path=LivingPath.From(wobble);need(LivingPath.Valid(path)&&LivingPath.Points(path).Length is >20 and <=60,"a long stroke keeps its shape in few points");need(LivingPath.Points(LivingPath.From([(.5,.25,1)])) is [(.5,.25,1)],"a single dab");
  foreach(var bad in new[]{"","1,2 x","5","1,99999","NaN,1",string.Join(' ',Enumerable.Repeat("1,1",61))})need(!LivingPath.Valid(bad),"damaged stroke refused");var dab=Paint(LivingRecipe.For(ink("#FFFFFF"),new(new(Guid.NewGuid(),"Dab","","#000000","#000000",[new(Guid.NewGuid(),"Glow","#FFFFFF",1,.2,.4,"Still","250,250")]))),1,.5);need(Light(dab,(45*320+80)*4)>.05&&Light(dab,(140*320+260)*4)<.01,"a glow lands where the hand put it");
  // Mirrors, beat, song parts, paths and the brushes that move what is under them.
  LivingRecipe on1(params LivingLayer[] l)=>LivingRecipe.For(ink("#FFFFFF"),new(new(Guid.NewGuid(),"One","","#203050","#0A1020",l),"Keep as made"),90);LivingLayer brush(string kind,string where="200,300 350,250")=>new(Guid.NewGuid(),kind,"#FFD080",.9,.4,.5,"Still",where);
  var mirrored=Paint(on1(brush("Ribbon")with{Mirror=1}),8,.5);double off=0;for(int y=0;y<180;y++)for(int x=0;x<160;x++)off=Math.Max(off,Math.Abs(mirrored[(y*320+x)*4+1]-mirrored[(y*320+319-x)*4+1]));need(off<=5,"left and right mirror each other, off by "+off);
  foreach(var k in LivingLayer.Brushes.Except(LivingLayer.Pushes))need(Apart(Paint(on1(brush(k,"200,300 350,250 420,420")),8,.5),Paint(on1(),8,.5))>.1,k+" paints");
  var lines=Enumerable.Range(0,9).Select(i=>brush("Ribbon",$"-50,{100+i*100} 1050,{100+i*100}")with{Size=.1}).ToArray();foreach(var k in LivingLayer.Pushes){var push=on1([..lines,brush(k,"400,300 600,700")]);need(Apart(Paint(push,8,.5),Paint(on1(lines),8,.5))>.1&&Apart(Paint(push,8,.5),Paint(push,11,.5))>.05,k+" moves what is under it");}
  var late=brush("Glow","500,500")with{When="Choruses"};need(Apart(Paint(on1(late),8,.45),Paint(on1(),8,.45))<.02&&Apart(Paint(on1(late),8,.95),Paint(on1(),8,.95))>.5,"a part waits for the chorus");need(LivingPainter.Present("Quiet parts",.3)==1&&LivingPainter.Present("Quiet parts",.95)==0,"quiet parts");
  var rubbed=brush("Glow","500,500")with{Size=.6};need(Apart(Paint(on1(rubbed with{Cuts=[new("300,500 700,500",1)]}),8,.5),Paint(on1(),8,.5))<Apart(Paint(on1(rubbed),8,.5),Paint(on1(),8,.5))*.7,"rubbing out takes away");
  need(Apart(Paint(on1(brush("Glow","200,500"),brush("Glow","800,500")with{Clip=true}),8,.5),Paint(on1(brush("Glow","200,500")),8,.5))<.02,"a part held inside another does not show outside it");
  foreach(var bpm in new[]{100d,140,240}){var r=on1(LivingLayer.Textures.Take(4).Select(k=>new LivingLayer(Guid.NewGuid(),k,"#FFFFFF",1,.6,.5,Beat:1)).ToArray())with{Bpm=bpm,Mood="Powerful"};int turns=0;double was=-1,dir=0,low=0;for(int f=0;f<60;f++){double v=LivingColor.Shown(Mean(Paint(r,f/30d*bpm/60,1)));if(was>=0){double step=Math.Sign(v-was);if(step!=0&&step!=dir){if(Math.Abs(v-low)>.1)turns++;dir=step;low=was;}}was=v;}need(turns<=6,$"never more than three flashes a second at {bpm} BPM, saw {turns} swings in two seconds");}
  var trip=LivingPath.Points(LivingPath.Travel([(.1,.5,0),(.2,.5,3),(.9,.5,4)]));need(trip.Length==48&&trip[30].X<.21&&trip[^1].X==.9,"a drawn path keeps the pace of the hand");refuse2(()=>LivingPath.Travel([(.1,.5,0)]),"a path needs a drag");void refuse2(Action a,string what){try{a();}catch(InvalidDataException){need(true,what);return;}need(false,what);}
  var pressed=LivingPath.From([(.1,.5,.2),(.5,.5,1),(.9,.5,.2)]);need(LivingPath.Points(pressed) is [{W:.2},{W:1},{W:.2}]&&LivingPath.Valid(LivingPath.Shift(pressed,.1,0,1.2,.4,true)),"pen pressure is kept");foreach(var n in LivingGuide.Names.Skip(1))need(LivingPath.Valid(LivingPath.From(LivingGuide.Draw(n,.3,.4,.6,.6))),n+" is drawn");foreach(var n in LivingHarmony.Names)foreach(var c in new[]{"#808080","#FF0000","#000000"})need(LivingHarmony.From(c,n).All(LivingColor.Valid),"colors that go together");
  refuse2(()=>LivingPictures.Add(new byte[500]),"a file that is not a picture is refused");need(!LivingPictures.Admit(new(new string('A',32),Convert.ToBase64String([0xFF,0xD8,..new byte[200]]))),"a photo that does not match its name is refused");
  // Slides, saving, and changing a background that is in use.
  var doc=Workspace.Demo();var p=doc.Library[0];var use=new LivingUse(first,"Calm",Strength:.8);need(!JsonSerializer.Serialize(doc).Contains("Living")&&!JsonSerializer.Serialize(doc).Contains("Backgrounds"),"files without one are unchanged");
  var on=SlideEdits.Living(p,[p.Cues[0].Id],use);var saved=SlideEdits.Renew(doc with{Library=doc.Library.Select(x=>x.Id==p.Id?on:x).ToArray()},first);saved.Validate();need(saved.Backgrounds!.Length==1&&ReferenceEquals(on.Cues[1],p.Cues[1]),"only the chosen slide changes");
  var temp=Path.Combine(Path.GetTempPath(),"Studio-"+Guid.NewGuid()+".presenter.json");try{saved.Write(temp);var read=Workspace.Read(temp);need(read.Library[0].Cues[0].Visual.BackgroundEffect!.Living is LivingUse u&&u.Design.Mark==first.Mark&&u.Mood=="Calm"&&u.Strength==.8&&read.Backgrounds![0].Name==first.Name,"saved with the show");}finally{File.Delete(temp);}
  var changed=first with{Name="Changed",MadeBy="Jeff",Layers=first.Layers[..1]};var renewed=SlideEdits.Renew(saved,changed);need(renewed.Backgrounds!.Single().MadeBy=="Jeff"&&renewed.Library[0].Cues[0].Visual.BackgroundEffect!.Living!.Design.Layers.Length==1&&renewed.Library[0].Cues[0].Visual.BackgroundEffect!.Living!.Strength==.8,"slides follow the changed background");
  need(SlideEdits.Living(on,[p.Cues[0].Id],null).Cues[0].Visual==p.Cues[0].Visual,"turning it off leaves the slide as it was");
  void refuse(Action a,string what){try{a();}catch(Exception e) when(e is InvalidDataException or JsonException){need(true,what);return;}need(false,what);}
  refuse(()=>(doc with{Backgrounds=[first,first]}).Validate(),"two backgrounds with one identity refused");refuse(()=>SlideEdits.Living(p,[p.Cues[0].Id],use with{Bpm=9000}),"impossible speed refused");refuse(()=>(doc with{Backgrounds=[first with{Top="red\""}]}).Validate(),"damaged color refused");
  var file=Path.Combine(Path.GetTempPath(),"Studio-"+Guid.NewGuid()+LivingFile.Extension);try{LivingFile.Write(file,changed);need(LivingFile.Read(file).Mark==changed.Mark,"background file read back");File.WriteAllText(file,"{\"Format\":\"other\"}");refuse(()=>LivingFile.Read(file),"other file refused");File.WriteAllBytes(file,new byte[8_100_000]);refuse(()=>LivingFile.Read(file),"oversized file refused");}finally{File.Delete(file);}
  // A picture as the background.
  var cue=p.Cues[0] with{Visual=p.Cues[0].Visual with{Background="#223344"},Actions=[new(ActionKind.SetLook,Argument:"Lyrics only")]};Scene a=new("a",[],"#AA0000"),b=new("b",[],"#00AA00");var put=SlidePicture.Put(SlidePicture.Put(cue,a),b);need(put.Actions.Length==2&&ReferenceEquals(SlidePicture.Behind(put),b)&&put.Visual.Background=="#00000000"&&put.Visual.Elements==cue.Visual.Elements,"a dropped picture replaces the last one and shows through");
  need(SlidePicture.Behind(put with{Actions=[..put.Actions,new(ActionKind.ClearPlanes,Plane.Media)]})==null,"a cleared picture is not shown");
  // Photo colors.
  var photo=new byte[4*3000];for(int i=0;i<3000;i++){var (r,g,bl)=i<2000?(20,60,140):i<2700?(240,150,40):(200,30,60);photo[i*4]=(byte)bl;photo[i*4+1]=(byte)g;photo[i*4+2]=(byte)r;photo[i*4+3]=255;}var found=PhotoColors.Pick(photo);need(found.Length==3&&found.Contains("#143C8C")&&found.Contains("#F09628")&&found.Contains("#C81E3C"),"colors of a photo: "+string.Join(",",found));
  // The audience picture really moves, and is the same each time at the same moment.
  double time=10;var show=saved;var engine=new Engine(show);engine.Take(0);var face=new Surface(false,()=>time);face.Measure(new Size(320,180));face.Arrange(new Rect(0,0,320,180));face.Draw(engine.State);
  byte[] shot(double at){time=at;face.InvalidateVisual();face.UpdateLayout();var bm=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);bm.Render(face);var px=new byte[320*180*4];bm.CopyPixels(px,320*4,0);return px;}
  shot(20);var one=shot(21);var two=shot(25);need(Apart(one,two)>.15,"the audience screen moves");need(Apart(one,shot(21))<.01,"the same moment draws the same");face.StopRenderingTimers();
 }
 /// <summary>How long one frame takes to paint, for the timing report.</summary>
 internal static IEnumerable<string> Times(){
  LivingDesign one(string name,params LivingLayer[] l)=>new(Guid.NewGuid(),name,"","#101A2E","#060A14",l);const string way="50,700 300,300 500,600 800,250 950,650";
  var all=LivingStarts.All().Concat(LivingLayer.Brushes.Select(k=>one(k,new LivingLayer(Guid.NewGuid(),k,"#FFCC88",1,.6,.5,"Sway",way)))).Append(one("Every brush at once",LivingLayer.Brushes.Select(k=>new LivingLayer(Guid.NewGuid(),k,"#FFCC88",.6,.6,.5,"Sway",way)).ToArray())).Append(one("Kaleidoscope of three",new LivingLayer(Guid.NewGuid(),"Ribbon","#FFCC88",1,.6,.5,"Sway",way,Mirror:12),new LivingLayer(Guid.NewGuid(),"Bristle","#88CCFF",1,.6,.5,"Sway",way,Mirror:12),new LivingLayer(Guid.NewGuid(),"Glow","#FF88CC",1,1,.5,"Sway",way,Mirror:12)));
  foreach(var d in all){var r=LivingRecipe.For(Scene.Text("Words"),new(d));var p=new LivingPainter();var px=new byte[LivingPainter.Wide*LivingPainter.Tall*4];p.Paint(r,0,1,px);var times=new List<double>();for(int i=1;i<=40;i++){var t=Stopwatch.StartNew();p.Paint(r,i*.05,1,px);times.Add(t.Elapsed.TotalMilliseconds);}times.Sort();yield return $"Paint background: {d.Name}\t{times[20]:0.0}\t{times[^1]:0.0}\t40";}
 }
}
