using Studio.Core;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PresenterStudio;
public static class ObjectGroupTests{
 public static void Run(Action<bool,string> need){
  var a=new Element(Guid.NewGuid(),ShapeType.Text,"Heading",100,100,400,100);
  var b=new Element(Guid.NewGuid(),ShapeType.Rectangle,"",210,230,500,90,Rotation:30);
  var c=new Element(Guid.NewGuid(),ShapeType.Text,"Other",900,600,240,80);
  var initial=new Scene("Groups",[a,b,c],"#223344");var group=ObjectGroups.Mark(initial,[a.Id,b.Id],"Group");
  var g=group.Elements[0].ObjectGroup;need(g.HasValue&&group.Elements[1].ObjectGroup==g&&group.Elements[2].ObjectGroup==null,"group saved scene membership");
  var moved=ObjectGroups.Move(group,b.Id,37,43,true);need(moved.Elements[0].X-a.X==moved.Elements[1].X-b.X&&moved.Elements[0].Y-a.Y==moved.Elements[1].Y-b.Y&&moved.Elements[1].X%16==0&&moved.Elements[2]==c,"group snapped common delta");
  var right=ObjectPlacement.Apply(group,[a.Id],ObjectPlacementMode.Right,true);need(Math.Abs(right.Elements.Take(2).Max(e=>ObjectPlacement.RenderBounds(e).Right)-1920)<.001&&Math.Abs(right.Elements[1].X-right.Elements[0].X-(b.X-a.X))<.001,"group alignment union rotated bounds");
  var duplicated=ObjectPlacement.Offset(group,[b.Id],20,10,true);need(duplicated.Elements.Length==5&&duplicated.Elements[3].ObjectGroup!=g&&duplicated.Elements[3].ObjectGroup==duplicated.Elements[4].ObjectGroup&&duplicated.Elements.Select(e=>e.Id).Distinct().Count()==5,"group duplicate independent IDs");
  var locked=ObjectGroups.Mark(group,[b.Id],"Lock");need(locked.Elements[0].Locked&&locked.Elements[1].Locked&&!locked.Elements[2].Locked,"lock group expands selection");
  bool rejects(Action f){try{f();return false;}catch(InvalidOperationException){return true;}}
  var author=new SceneAuthor(locked);need(rejects(()=>author.Change(locked.Elements[0] with{Value="Changed"}))&&rejects(()=>author.Delete(a.Id))&&rejects(()=>author.Duplicate(a.Id))&&rejects(()=>ObjectGroups.Move(locked,a.Id,20,0,false))&&rejects(()=>ObjectPlacement.Apply(locked,[b.Id],ObjectPlacementMode.Right,true))&&author.Current==locked,"lock rejects edits move delete duplicate alignment");
  var theme=new Theme("Different","#000000","Arial","#FF0000",30,"Left",true,false);var styled=SceneAuthor.ApplyTheme(locked,theme);need(styled.Elements.Take(2).SequenceEqual(locked.Elements.Take(2))&&styled.Elements[2].Color=="#FF0000","theme skips locked members");
  author.Commit(ObjectGroups.Mark(locked,[a.Id],"Unlock"));need(author.Current.Elements.Take(2).All(e=>!e.Locked)&&author.Undo()&&author.Current==locked&&author.Redo()&&!author.Current.Elements[0].Locked,"unlock atomic undo redo");
  need(rejects(()=>author.Change(author.Get(a.Id) with{X=50})),"individual group geometry protected");
  author.Delete(a.Id);need(author.Current.Elements.SequenceEqual(new[]{c}),"delete grouped object removes full group");
  var ungrouped=ObjectGroups.Mark(group,[a.Id],"Ungroup");need(ungrouped.Elements.All(e=>!e.ObjectGroup.HasValue)&&ungrouped.Elements[0]==a&&ungrouped.Elements[1]==b,"ungroup only metadata");
  var doc=Workspace.Demo();var p=doc.Library[0];var updated=p with{Cues=p.Cues.Select((cue,i)=>i==0?cue with{Visual=locked}:cue).ToArray()};var w=doc with{Library=doc.Library.Select(x=>x.Id==p.Id?updated:x).ToArray()};
  string path=Path.Combine(Path.GetTempPath(),"PresenterGroup-"+Guid.NewGuid()+".presenter.json");
  try{w.Write(path);var read=Workspace.Read(path).Library[0].Cues[0].Visual;need(read.Elements[0].ObjectGroup==g&&read.Elements[1].Locked,"group and lock workspace save/load");}finally{if(File.Exists(path))File.Delete(path);}
  var copied=DraftChange.Duplicate(updated,"Independent").Cues[0].Visual;need(copied.Elements[0].ObjectGroup!=g&&copied.Elements[0].ObjectGroup==copied.Elements[1].ObjectGroup&&copied.Elements[0].Locked,"presentation copy remaps group and preserves lock");
  var native=NativeExport.Write(updated);need(native.Warnings.Any(x=>x.Contains("locks are flattened")),"native export warns about flattened editor metadata");
  byte[] render(Scene s){var surface=new Surface();surface.Measure(new Size(320,180));surface.Arrange(new Rect(0,0,320,180));surface.Preview(s);surface.UpdateLayout();var bm=new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);bm.Render(surface);var pixels=new byte[320*180*4];bm.CopyPixels(pixels,320*4,0);return pixels;}
  need(render(initial).SequenceEqual(render(locked)),"group and lock metadata does not change output pixels");
  bool invalid=false;try{Workspace.ValidateScene(group with{Elements=[group.Elements[0],c]});}catch(InvalidDataException){invalid=true;}need(invalid,"orphan group validation");
 }
}