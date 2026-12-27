using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 static readonly Dictionary<string,(DateTime Modified,BitmapSource? Image)> thumbCache=new(StringComparer.OrdinalIgnoreCase);
 static BitmapSource? MediaThumb(string path){
  if(!MediaPlaylistRun.IsImage(path))return null;
  try{var f=new FileInfo(path);if(!f.Exists||f.Length>50_000_000)return null;if(thumbCache.TryGetValue(path,out var cache)&&cache.Modified==f.LastWriteTimeUtc)return cache.Image;
   var b=new BitmapImage();b.BeginInit();b.UriSource=new Uri(path);b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=200;b.EndInit();b.Freeze();if(thumbCache.Count>=200)thumbCache.Clear();thumbCache[path]=(f.LastWriteTimeUtc,b);return b;
  }catch{return null;}
 }
 Point mediaDragStart;MediaItem? mediaDragItem;
 const string MediaDragFormat="PresenterStudio/MediaPath";
 void SetupMediaDrag(Grid target){
  target.AllowDrop=true;target.PreviewDragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;if(e.Effects!=DragDropEffects.None)DropMark.Show(target,DropSide.Whole);e.Handled=true;};target.DragLeave+=(_,_)=>DropMark.Clear();
  target.PreviewDrop+=(_,e)=>{DropMark.Clear();if(e.Data.GetData(DataFormats.FileDrop) is string[] files){Attempt(()=>ImportMediaPaths(files));e.Handled=true;}};
  mediaList.PreviewMouseLeftButtonDown+=(_,e)=>{
   mediaDragStart=e.GetPosition(mediaList);var hit=ItemsControl.ContainerFromElement(mediaList,e.OriginalSource as DependencyObject) as ListBoxItem;mediaDragItem=hit?.DataContext as MediaItem;
  };
  mediaList.PreviewMouseMove+=(_,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed||mediaDragItem==null)return;var p=e.GetPosition(mediaList);if(Math.Abs(p.X-mediaDragStart.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-mediaDragStart.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   var item=mediaDragItem;mediaDragItem=null;DragGhost.Run(mediaList,mediaList.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement,new DataObject(MediaDragFormat,item.Path),DragDropEffects.Link);e.Handled=true;
  };
 }
 void ImportMediaPaths(IEnumerable<string> raw){
  var paths=raw.Where(Workspace.LocalMedia).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).Take(500).ToArray();if(paths.Length==0)throw new InvalidDataException("No supported local media files.");
  var next=doc with{MediaPaths=LibraryPaths().Concat(paths).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()};var id=currentMediaBin;
  var bin=id==null?null:(doc.MediaPlaylists??[]).FirstOrDefault(x=>x.Id==id);
  if(bin!=null&&bin.Folder==null){
   var add=paths.Where(x=>MediaPlaylistRun.IsAudio(x)==bin.Audio&&!bin.Items.Any(i=>string.Equals(i.Path,x,StringComparison.OrdinalIgnoreCase))).Select(x=>new MediaPlaylistItem(Guid.NewGuid(),x)).ToArray();
   if(add.Length>0)next=next with{MediaPlaylists=doc.MediaPlaylists!.Select(p=>p.Id==bin.Id?p with{Items=[..p.Items,..add]}:p).ToArray()};
  }
  Rebase(next);
  // Folder playlists mirror the folder. Imported files belong to the library;
  // never write to the folder or create a forbidden mix of folder and items.
  if(bin?.Folder!=null){FilterMedia("all");SyncMediaNav();state.Text=T("Imported into All media. The linked folder is unchanged.");}
  else state.Text=T("Media imported");
 }
 static Scene PictureScene(string path,string scale)=>new(Path.GetFileNameWithoutExtension(path),[new(Guid.NewGuid(),MediaPlaylistRun.IsImage(path)?ShapeType.Image:ShapeType.Video,path,0,0,1920,1080,ScaleMode:scale)]);
 /// <summary>A picture or video becomes the background of the slide. Sound plays when the slide is taken.</summary>
 void AttachMediaToCue(Occurrence occurrence,string path,bool import=false){
  bool known=LibraryPaths().Contains(path,StringComparer.OrdinalIgnoreCase);if(!known&&!import||!Workspace.LocalMedia(path)||!File.Exists(path))throw new InvalidDataException("Import media before attaching it to a slide.");
  var p=doc.Library.Single(x=>x.Id==occurrence.Presentation);var c=p.Cues.Single(x=>x.Id==occurrence.CueId);var next=known?doc:doc with{MediaPaths=[..LibraryPaths(),path]};Cue edited;string said;
  if(MediaPlaylistRun.IsAudio(path)){
   var deck=(doc.MediaPlaylists??[]).FirstOrDefault(x=>x.Audio&&x.Items.Length==1&&!x.Repeat&&string.Equals(x.Items[0].Path,path,StringComparison.OrdinalIgnoreCase));
   if(deck==null){deck=new MediaPlaylist(Guid.NewGuid(),Path.GetFileNameWithoutExtension(path),true,false,[new(Guid.NewGuid(),path)]);next=next with{MediaPlaylists=[..(doc.MediaPlaylists??[]),deck]};}
   edited=c with{Actions=[..c.Actions,new(ActionKind.StartMediaPlaylist,Argument:deck.Id.ToString())]};said=" plays when this slide is taken.";
  }else{
   var scale=(doc.MediaProfiles??[]).FirstOrDefault(x=>string.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase))?.Scale??"Fit";
   edited=SlidePicture.Put(c,PictureScene(path,scale));said=" is now behind this slide.";
  }
  next=next with{Library=next.Library.Select(x=>x.Id==p.Id?p with{Cues=p.Cues.Select(y=>y.Id==c.Id?edited:y).ToArray()}:x).ToArray()};
  Rebase(next);state.Text=Path.GetFileNameWithoutExtension(path)+said+" The live screen changes when you next take it.";
 }
}
