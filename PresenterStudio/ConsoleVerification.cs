using System.Windows;
using System.Windows.Media;using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.IO;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void VerifyConsole(){
  if(cueCards.Count!=engine.Sequence.Count||cueCards.Count<3)throw new InvalidOperationException("Cue grid missing cue cards");
  engine.Take(0);if(cueCards[0].BorderBrush!=Accent)throw new InvalidOperationException("Live cue border not active");
  ManualClear();if(cueCards[0].BorderBrush!=FocusBlue)throw new InvalidOperationException("Clear must retain selection without live border");
  engine.Take(0);var known=engine.State.Current;var revision=engine.State.Revision;
  library.Visibility=Visibility.Visible;setList.Visibility=Visibility.Collapsed;library.SelectedIndex=1;UpdateLayout();
  if(!browsing||engine.State.Revision!=revision||engine.State.Current!=known)throw new InvalidOperationException("Library browse changed live output");
  ShowPlaylistDetail();if(cueCards.Count!=engine.Sequence.Count)throw new InvalidOperationException("Playlist cue count");
  if(!mediaVisible)ToggleMedia();if(mediaRow!.Height.Value<100)throw new InvalidOperationException("Media drawer did not open");var was=mediaVisible;ToggleMedia();if(mediaVisible==was||mediaRow!.Height.Value!=0)throw new InvalidOperationException("Media drawer did not collapse");ToggleMedia();
  previewSelect!.SelectedIndex=1;if(audiencePreview.Visibility!=Visibility.Collapsed||stagePreview.Visibility!=Visibility.Visible)throw new InvalidOperationException("Stage preview toggle");
  previewSelect.SelectedIndex=0;ChangeCueView(true,true);if(cueCards.Any(c=>c.Height<50))throw new InvalidOperationException("Outline mode invalid");ChangeCueView(false,false);
  engine.Take(0);
  var oldWidth=Width;var oldHeight=Height;Width=1060;Height=640;UpdateLayout();
  if(Host.ActualWidth<1000||cueScroll!.ActualWidth<200||audiencePreview.ActualWidth<200)throw new InvalidOperationException("Compact console layout unusable");
  SaveVisual("operator-compact.png",Host);
  Width=oldWidth;Height=oldHeight;UpdateLayout();
  static IEnumerable<T> Nodes<T>(DependencyObject root) where T:DependencyObject {if(root is T t)yield return t;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var c in Nodes<T>(VisualTreeHelper.GetChild(root,i)))yield return c;}
  void click(DependencyObject root,string label){var b=Nodes<Button>(root).FirstOrDefault(b=>b.Content is string v&&v==label)??throw new InvalidOperationException("Missing UI action "+label);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();}
  var live=engine.State.Current;var liveRevision=engine.State.Revision;OpenEditMode(engine.Sequence[0]);UpdateLayout();if(activeEditorMode==null||engine.State.Revision!=liveRevision)throw new InvalidOperationException("Edit mode changed live output");
  SaveVisual("edit-mode.png",Host);click(activeEditorMode,"Cancel");if(activeEditorMode!=null)throw new InvalidOperationException("Edit cancel left a mode overlay");
  var original=doc;setList.SelectedIndex=0;OpenReflowMode();UpdateLayout();if(activeEditorMode==null)throw new InvalidOperationException("Reflow mode not mounted");
  SaveVisual("reflow-mode.png",Host);var field=Nodes<TextBox>(activeEditorMode).First();field.Text="Rehearsal draft revision";click(activeEditorMode,"Save & return to Show");
  if(activeEditorMode!=null||engine.State.Revision!=liveRevision||engine.State.Current!=live||!doc.Library[0].Cues[0].Visual.Elements.Any(e=>e.Value=="Rehearsal draft revision"))throw new InvalidOperationException("Reflow did not preserve live and save draft");
  Rebase(original);engine.Take(0);UpdateLayout();
 }
#if !MAC
 void SaveWindow(string name,Window w){
  w.UpdateLayout();if(w.Shown()&&WindowFrame.Dressed(w)){SaveWhole(name,w);return;}if(w.Content is not FrameworkElement c)return;AuditControlLayout(name,c);if(c.ActualWidth==0&&w.Width>0){c.Measure(new Size(w.Width,w.Height>0?w.Height:double.PositiveInfinity));c.Arrange(new Rect(0,0,w.Width,w.Height>0?w.Height:c.DesiredSize.Height));}double width=c.ActualWidth+c.Margin.Left+c.Margin.Right,height=c.ActualHeight+c.Margin.Top+c.Margin.Bottom;var v=new DrawingVisual();using(var d=v.RenderOpen()){d.DrawRectangle(w.Background,null,new Rect(0,0,width,height));d.DrawRectangle(new VisualBrush(c){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,height)},null,new Rect(0,0,width,height));}
  var bm=new RenderTargetBitmap((int)Math.Max(1,width),(int)Math.Max(1,height),96,96,PixelFormats.Pbgra32);bm.Render(v);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bm));using var file=File.Create(Path.Combine(VerificationFiles.Folder,name));png.Save(file);
 }
 void SaveVisual(string name,FrameworkElement root){
  if(root==Host){SaveWhole(name);return;}root.UpdateLayout();AuditControlLayout(name,root);var bm=new RenderTargetBitmap(Math.Max(1,(int)root.ActualWidth),Math.Max(1,(int)root.ActualHeight),96,96,PixelFormats.Pbgra32);bm.Render(root);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bm));using var file=File.Create(Path.Combine(VerificationFiles.Folder,name));png.Save(file);
 }
#endif
}
