using System.IO;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 internal Theme[] SavedThemes=>doc.Themes??[];
 public StickerTemplate[] SavedStickers=>doc.Stickers??[];
 public void SaveStickerDefinition(StickerTemplate sticker){
  if(!sticker.Valid)throw new InvalidDataException("Select a simple static graphic, text or image.");
  Rebase(doc with{Stickers=[..(doc.Stickers??[]),sticker]});
 }
 public void DeleteStickerDefinition(Guid id)=>Rebase(doc with{Stickers=(doc.Stickers??[]).Where(t=>t.Id!=id).ToArray()});
}
