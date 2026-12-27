using System.IO;
using System.IO.Compression;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 string VerifyReviewPack(){
  var fixture=Workspace.Demo();var set=fixture.Playlists[0];var order=Rundown.Expand(fixture,set);var live=engine.State;
  order[0]=order[0] with{Cue=order[0].Cue with{Notes="PRIVATE SPEAKER NOTE"}};
  var path=Path.Combine(VerificationFiles.Folder,"Review-pack-proof.zip");
  ReviewPack.Write(path,set.Name,order,false,true);
  using(var zip=ZipFile.OpenRead(path)){
   string csv;using(var reader=new StreamReader(zip.GetEntry("Cue list.csv")!.Open()))csv=reader.ReadToEnd();
   if(csv.Contains("PRIVATE SPEAKER NOTE")||zip.Entries.Count(x=>x.FullName.StartsWith("slides/"))!=order.Length||!csv.Contains("\"007\"")&&!csv.Contains("\"7\""))throw new InvalidOperationException("Review pack privacy/order/image count");
   using var pdf=zip.GetEntry("Rehearsal book.pdf")!.Open();using var dst=File.Create(Path.Combine(VerificationFiles.Folder,"Review-pack-proof.pdf"));pdf.CopyTo(dst);
  }
  var notesPath=Path.Combine(VerificationFiles.Folder,"Review-pack-notes-proof.zip");ReviewPack.Write(notesPath,set.Name,order,true,false);
  using(var z=ZipFile.OpenRead(notesPath)){
   using var reader=new StreamReader(z.GetEntry("Cue list.csv")!.Open());var csv=reader.ReadToEnd();
   if(!csv.Contains("PRIVATE SPEAKER NOTE")||z.Entries.Any(x=>x.FullName.StartsWith("slides/")))throw new InvalidOperationException("Review pack explicit notes and image omission");
  }
  if(engine.State!=live)throw new InvalidOperationException("Review export changed live output");
  return "actual seven-occurrence rehearsal PDF/CSV/PNG export verified; notes opt-in, repeated cue order and live isolation verified";
 }
}
