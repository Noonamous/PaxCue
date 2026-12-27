using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
// Works the slide editor the way a hand would: pick, drag, stretch, turn, line up, type, restyle, reorder and save.
public partial class MainWindow{
 async Task<string> VerifySlideEditor(Func<Task> settle,Func<string,Task> shots){
  var sample=SampleService();LoadWorkspace(sample,sample.Playlists[0].Id);SetlistView();engine.Take(3);await settle();var live=engine.State;
  var art=new Scene("Design",[new(Guid.NewGuid(),ShapeType.Rectangle,"",120,140,520,300,"#2F6FEB"),new(Guid.NewGuid(),ShapeType.Ellipse,"",760,140,300,300,"#E8913A"),new(Guid.NewGuid(),ShapeType.Text,"Morning over the hills\nis waking",260,560,1400,320,"#FFFFFF",96,Font:"Georgia"),new(Guid.NewGuid(),ShapeType.Star,"",1400,160,260,260,"#4B9E6B")],"#16243A");
  var w=new VisualEditor(this,art){Opacity=0,ShowInTaskbar=false,ShowActivated=false};w.Show();w.UpdateLayout();await settle();w.CheckTools(Must);await settle();SaveWindow("editor-words.png",w);w.CheckMany(Must);await settle();SaveWindow("editor-many.png",w);w.Pick([]);await settle();SaveWindow("editor-none.png",w);w.CheckLooks(Must);w.Close();
  var picked="";var face=new ColorPickerProbe(Resources,c=>picked=c);SaveVisual("color-picker.png",face.View);face.Choose("#8067A8");Must(picked=="#8067A8","color picker gives back the chosen color");
  // Slides added, moved and removed inside the editor land as one undo step, and nothing on screen changes.
  var target=engine.Sequence[2];OpenEditMode(target);await settle();var song=doc.Library.Single(p=>p.Id==target.Presentation);var began=doc;int count()=>Within<ListBox>(activeEditorMode!).Single(l=>AutomationProperties.GetName(l)=="Slides").Items.Count;int n=count();Must(n==song.Cues.Length,"every slide is listed");
  Press(activeEditorMode!,"Duplicate this slide");await settle();Must(count()==n+1,"duplicate a slide");Press(activeEditorMode!,"Add a slide");await settle();Must(count()==n+2,"add a slide");await shots("edit-new-slide");Press(activeEditorMode!,"Remove this slide");await settle();Must(count()==n+1,"remove a slide");Press(activeEditorMode!,"Put the slides back as they were");await settle();Must(count()==n+2,"put a slide back");Press(activeEditorMode!,"Remove this slide");await settle();
  Must(ReferenceEquals(doc,began),"slides stay private until saved");Press(activeEditorMode!,"Save & return to Show");await settle();var after=doc.Library.Single(p=>p.Id==target.Presentation);Must(activeEditorMode==null&&after.Cues.Length==n+1&&after.Groups.Sum(g=>g.CueIds.Length)==song.Groups.Sum(g=>g.CueIds.Length)+1,"the new slide is saved in its group: "+state.Text);
  Must(ReferenceEquals(engine.State.Current,live.Current)&&engine.State.TakeSerial==live.TakeSerial,"editing never changes the live slide");UndoDraft();Must(doc.Library.Single(p=>p.Id==target.Presentation).Cues.Length==n,"slide changes are one undo step");
  // Every stage layout opens from its own window.
  StageDesigner();var stage=stageLayoutWindow!;await settle();stage.UpdateLayout();Must(Within<Surface>(stage).Count()>=StageLayouts.Builtins.Length,"every stage layout has a picture");SaveWindow("stage-layouts.png",stage);stage.Close();
  // What follows the pointer is a picture of the thing itself.
  var chip=Within<Surface>(this).First(s=>s.ActualWidth>60);var look=DragGhost.Picture(chip);Must(look is {PixelWidth:>40},"drag picture");using(var file=File.Create(Path.Combine(VerificationFiles.Folder,"drag-picture.png"))){var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(look!));png.Save(file);}
  var several=DragGhost.Make(chip,new Point(10,10),3);Must(several is {IsHitTestVisible:false,Opacity:<1},"the picture is see-through and never blocks the drop");several!.Show();await settle();Must(several.ActualWidth>chip.ActualWidth*.5&&several.ActualHeight>40&&several.Left<-10000,"the see-through copy opens at the size of what is dragged");SaveWindow("drag-several.png",several);several!.Close();
  return "slide editor handles, guides, typing on the slide, letter styles, several objects, order, look, slides";
 }
 sealed class ColorPickerProbe{readonly ColorPicker made;internal FrameworkElement View{get;}internal ColorPickerProbe(ResourceDictionary look,Action<string> change){made=ColorPicker.Bare("#2F6FEB",change);TestHand.Dress(made.View,look);View=new Border{Background=Ui.Lift,Padding=new Thickness(12),Child=made.View,Width=260};TestHand.Dress((FrameworkElement)View,look);View.Measure(new Size(260,600));View.Arrange(new Rect(View.DesiredSize));View.UpdateLayout();}internal void Choose(string c)=>made.Set(c);}
}
public sealed partial class VisualEditor{
 void Pull_(Point a,Point b,bool shift=false,bool alt=false,bool loose=true,bool add=false){PressAt(a,add);DragTo(new(a.X+(b.X-a.X)/2,a.Y+(b.Y-a.Y)/2),shift,alt,loose);DragTo(b,shift,alt,loose);CommitDrag();}
 Element At_(int i)=>author.Current.Elements[i];
 internal void CheckTools(Action<bool,string> must){
  var first=author.Current;Pull_(new(300,300),new(420,360));must(At_(0) is {X:240,Y:200,W:520}&&picks.Count==1,"drag moves one object");author.Undo();Refresh();must(author.Current==first,"a drag is one undo step");
  Pick([At_(0).Id]);Pull_(new(640,440),new(740,500));must(At_(0) is {X:120,Y:140,W:620,H:360},"bottom right corner");author.Undo();Refresh();Pull_(new(120,140),new(220,200));must(At_(0) is {X:220,Y:200,W:420,H:240},"top left corner keeps the opposite one");author.Undo();Refresh();Pull_(new(120,290),new(60,290));must(At_(0) is {X:60,W:580,H:300},"side handle");author.Undo();Refresh();
  Pull_(new(640,440),new(1160,440),shift:true);must(Math.Abs(At_(0).W/At_(0).H-520/300d)<.001&&At_(0).W>1000,"Shift keeps the proportions");author.Undo();Refresh();Pull_(new(640,440),new(700,440),alt:true);must(At_(0) is {X:60,W:640},"Alt stretches from the middle");author.Undo();Refresh();
  var knob=Handles(author.Current).Single(h=>h.X==9).At;Pull_(knob,new(900,290));must(Math.Abs(At_(0).Rotation-90)<.01,"turn handle");author.Undo();Refresh();
  PressAt(new(300,300));DragTo(new(560,560),false,false,false);DragTo(new(300+580+3,300+390),false,false,false);must(guides.Length>0&&Math.Abs(Chosen(ghost!)[0].X-700)<.01,"it lines up with the middle of the slide and shows a line");CancelDrag();must(author.Current==first,"a canceled drag changes nothing");
  PressAt(new(300,300));DragTo(new(300,420),false,true,true);CommitDrag();must(author.Current.Elements.Length==5&&At_(0)==first.Elements[0],"Alt+drag leaves the first one and moves a copy");author.Undo();Refresh();
  // Words on the slide.
  PressAt(new(900,700),false,true);must(words!=null,"double-click types on the slide");var text=words!.Document;TestHand.Highlight(words,7);Flip(bold,"Bold");LettersColor("#FFE08A");SetSize(140);CommitWords();var e=At_(2);must(words==null&&e.Value==first.Elements[2].Value&&!e.Bold&&e.TextStyles is [{Start:0,Length:7,Style:{Bold:true,Color:"#FFE08A",Size:140}}],"only the highlighted letters change: "+string.Join(";",(e.TextStyles??[]).Select(s=>s.ToString())));
  BeginWords(e.Id,false);CommitWords();must(At_(2)==e,"opening and closing the words changes nothing");BeginWords(e.Id,false);words!.Document.Blocks.Add(new Paragraph(new Run("with color")));SetFont("Constantia");must(words!=null,"changing the font keeps typing going");CommitWords();must(At_(2).Value==e.Value+"\nwith color"&&At_(2).Font=="Constantia"&&At_(2).TextStyles is {Length:1},"typed words, whole-box font and letter styles are all kept");
  BeginWords(e.Id,false);var box=words!;TestHand.Highlight(box,7);SyncBar();
 }
 internal void CheckMany(Action<bool,string> must){
  CommitWords();var start=author.Current;Pull_(new(60,60),new(1700,470));must(picks.Count==3,"a box around objects chooses them");int items=objects.SelectedItems.Count;must(items==3,"the object list follows");
  AlignPicks(ObjectPlacementMode.Top);must(new[]{0,1,3}.All(i=>At_(i).Y==140),"line up tops");AlignPicks(ObjectPlacementMode.HorizontalGap);must(Math.Abs((At_(1).X-At_(0).X-At_(0).W)-(At_(3).X-At_(1).X-At_(1).W))<.01,"even gaps");
  color.Text="#8067A8";CommitFields();must(new[]{0,1,3}.All(i=>At_(i).Color=="#8067A8")&&At_(2).Color==start.Elements[2].Color,"one color change reaches every chosen object");opacity.Text="0.8";CommitFields();must(new[]{0,1,3}.All(i=>At_(i).Opacity==.8)&&At_(0).W==520,"opacity too, and sizes stay their own");
  MarkPicks("Group");must(At_(0).ObjectGroup!=null&&At_(0).ObjectGroup==At_(3).ObjectGroup,"group");Pick([]);PressAt(new(300,300));CommitDrag();must(picks.Count==3,"a click takes the whole group");PressAt(new(300,300),false,true);must(picks.Count==1,"a double-click takes one member");Pick([At_(0).Id,At_(1).Id,At_(3).Id]);
  Stack(2);must(author.Current.Elements[^1].ObjectGroup!=null&&author.Current.Elements[0].Type==ShapeType.Text,"bring to front");Stack(-2);must(author.Current.Elements[^1].Type==ShapeType.Text,"send to back");MarkPicks("Ungroup");
  int n=author.Current.Elements.Length;CopyPicks();Paste();must(author.Current.Elements.Length==n+3&&picks.Count==3&&author.Current.Elements.Select(x=>x.Id).Distinct().Count()==n+3,"copy and paste");DeleteSelected();must(author.Current.Elements.Length==n,"delete several");Pick(author.Current.Elements.Where(x=>x.Type!=ShapeType.Text).Select(x=>x.Id));
 }
 internal void CheckLooks(Action<bool,string> must){
  var star=author.Current.Elements.Single(x=>x.Type==ShapeType.Star);Show_([star.Id],false);must(author.Get(star.Id).Hidden&&author.Current.Seen().Elements.All(x=>x.Id!=star.Id)&&Under(new(star.X+star.W/2,star.Y+star.H/2))?.Id!=star.Id,"a hidden object leaves the picture and cannot be clicked");Show_([star.Id],true);must(!author.Get(star.Id).Hidden,"shown again");
  var round=author.Current.Elements.Single(x=>x.Type==ShapeType.Ellipse);Pick([round.Id]);CopyLook();Pick([star.Id]);color.Text="#FF0000";CommitFields();PasteLook();must(author.Get(star.Id).Color==round.Color&&author.Get(star.Id).Type==ShapeType.Star,"copy and paste a look");
  MarkPicks("Lock");Pull_(new(star.X+star.W/2,star.Y+star.H/2),new(900,900));must(author.Get(star.Id).X==star.X,"a locked object stays put");
 }
}
