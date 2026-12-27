using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Studio.Core;
namespace PresenterStudio;
public static class PptxSafetyTests{
 public static void Run(Action<bool,string> need){
  string root=Path.Combine(VerificationFiles.Folder,"Pptx-safety-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  var png=Path.Combine(root,"pixel.png");var pngBytes=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jA1sAAAAASUVORK5CYII=");File.WriteAllBytes(png,pngBytes);
  var p=Workspace.Demo().Library[0];p=p with{Cues=p.Cues.Select((c,i)=>i==0?c with{Visual=c.Visual with{Elements=[..c.Visual.Elements,new Element(Guid.NewGuid(),ShapeType.Image,png,80,90,240,240)]}}:c).ToArray()};
  string good=Path.Combine(root,"good.pptx");PptxExport.Write(p,good);
  List<(string Name,byte[] Data)> entries=[];using(var z=ZipFile.OpenRead(good))foreach(var e in z.Entries){using var stream=e.Open();using var m=new MemoryStream();stream.CopyTo(m);entries.Add((e.FullName,m.ToArray()));}
  string mutate(string name,IEnumerable<(string Name,byte[] Data)> items){var file=Path.Combine(root,name+".pptx");using(var z=ZipFile.Open(file,ZipArchiveMode.Create))foreach(var e in items){using var stream=z.CreateEntry(e.Name).Open();stream.Write(e.Data);}return file;}
  string assets=Path.Combine(root,"assets");
  bool reject(string f){try{PptxImport.Read(f,assets);return false;}catch(InvalidDataException){return true;}catch(System.Xml.XmlException){return true;}catch(IOException){return true;}catch(ArgumentException){return true;}}
  bool noWrites()=>!Directory.Exists(assets)||Directory.GetFileSystemEntries(assets).Length==0;
  string collision=mutate("collision",entries.Append(("PPT/PRESENTATION.XML",new byte[]{42})));
  need(reject(collision)&&noWrites(),"PowerPoint rejects case-colliding duplicate package parts");
  string traversal=mutate("traversal",entries.Append(("../outside.png",pngBytes)));
  need(reject(traversal)&&noWrites()&&!File.Exists(Path.Combine(root,"outside.png")),"PowerPoint rejects traversal part");
  string dtd=mutate("DTD",entries.Select(e=>e.Name=="ppt/slides/slide2.xml"?(e.Name,Encoding.UTF8.GetBytes("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///C:/fake.txt'>]><a>&x;</a>")):e));
  need(reject(dtd)&&noWrites(),"PowerPoint late malformed DTD part never commits earlier image");
  var relName="ppt/_rels/presentation.xml.rels";
  string escaped=mutate("escaped-relation",entries.Select(e=>{
   if(e.Name!=relName)return e;var xml=XDocument.Parse(Encoding.UTF8.GetString(e.Data).TrimStart('\uFEFF'));var rel=xml.Root!.Elements().First(x=>((string?)x.Attribute("Target")??"").Contains("slides/"));rel.SetAttributeValue("Target","../../../../outside.xml");return(e.Name,Encoding.UTF8.GetBytes(xml.ToString()));}));
  need(reject(escaped)&&noWrites(),"PowerPoint rejects escaping internal relationship");
  string giant=mutate("giant-image",entries.Select(e=>{
   if(!e.Name.EndsWith(".png"))return e;var bytes=(byte[])e.Data.Clone();System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16,4),100000);return(e.Name,bytes);}));
  var giantBack=PptxImport.Read(giant,assets);need(giantBack.Warnings.Any(w=>w.Contains("oversized image dimensions"))&&giantBack.Presentation.Cues.All(c=>c.Visual.Elements.All(e=>e.Type!=ShapeType.Image))&&noWrites(),"PowerPoint oversized decoded-image dimensions omitted without materialization");
  var tooMany=mutate("too-many",entries.Select(e=>{
   if(e.Name!="ppt/presentation.xml")return e;var xml=XDocument.Parse(Encoding.UTF8.GetString(e.Data).TrimStart('\uFEFF'));XNamespace ns="http://schemas.openxmlformats.org/presentationml/2006/main";var list=xml.Descendants(ns+"sldIdLst").First();var first=list.Elements().First();for(int i=0;i<501;i++)list.Add(new XElement(first));return(e.Name,Encoding.UTF8.GetBytes(xml.ToString()));}));
  need(reject(tooMany)&&noWrites(),"PowerPoint excessive slide count rejected instead of silently truncating");
  var imported=PptxImport.Read(good,assets);var path=imported.Presentation.Cues[0].Visual.Elements.Single(e=>e.Type==ShapeType.Image).Value;
  need(File.Exists(path)&&File.ReadAllBytes(path).SequenceEqual(pngBytes)&&imported.Presentation.Cues.Length==p.Cues.Length,"PowerPoint verified asset materialized only after successful parse");
  File.WriteAllText(path,"Existing conflicting contents");
  need(reject(good)&&File.ReadAllText(path)=="Existing conflicting contents"&&!Directory.EnumerateFiles(assets,"*.writing").Any(),"PowerPoint conflict never overwrites previous asset");
 }
}
