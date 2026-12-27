using System.Windows;
using System.Windows.Controls;using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
public sealed record TransportInfo(bool Ready,bool Playing,double Begin,double End,double Position,string Name);
public partial class MainWindow{
 sealed record ClipSource(Plane Plane,Guid Id,int Number=0){
  public bool Audio=>Plane==Plane.None;
  public Guid? Video=>Audio?null:Id;
  public override string ToString()=>T(Plane switch{Plane.Slide=>"Slide",Plane.Announcement=>"Notices",Plane.Prop=>"Props",Plane.Input=>"Input",Plane.Message=>"Message",Plane.None=>"Audio",_=>"Media"})+(Number>0?" "+Number:"");
 }
 readonly ComboBox transportTarget=new(){MinWidth=90};
 readonly Slider previewScrub=new(){Minimum=0,Maximum=1,IsEnabled=false,Margin=new Thickness(2,2,2,2)};
 readonly TextBlock positionText=new(){FontSize=11,Foreground=TextMuted};
 readonly List<ClipSource> availableClips=[];
 bool transportRefreshing,transportDragging;
 ClipSource? draggedClip;object? draggedInstance;
 FrameworkElement? clipPanel;Button? pauseClip;
 // A media change during a seek must never move the replacement clip.
 bool SameSource(ClipSource source)=>source.Audio?media.AudioReady&&media.AudioToken==source.Id:
  media.VideoReady(source.Id)&&engine.State.Layers.GetValueOrDefault(source.Plane)?.Elements.Any(e=>e.Type==ShapeType.Video&&e.Id==source.Id)==true;
 void WithTransport(Action<bool,Guid?> action){
  if(transportTarget.SelectedItem is ClipSource source&&SameSource(source))action(source.Audio,source.Video);
  RefreshPreviewTransport();
 }
 void BeginSeek(){
  transportDragging=true;draggedClip=transportTarget.SelectedItem as ClipSource;
  draggedInstance=draggedClip==null?null:media.PlaybackInstance(draggedClip.Audio,draggedClip.Video);
 }
 void FinishSeek(){
  if(!transportDragging)return;
  transportDragging=false;
  if(draggedClip!=null&&Equals(draggedClip,transportTarget.SelectedItem)&&ReferenceEquals(draggedInstance,media.PlaybackInstance(draggedClip.Audio,draggedClip.Video)))WithTransport((a,v)=>media.SeekSingle(a,v,previewScrub.Value));
  else RefreshPreviewTransport();
  draggedClip=null;draggedInstance=null;
 }
 FrameworkElement MakeTransport(){
  var panel=new StackPanel{Margin=new Thickness(8,6,8,6),Visibility=Visibility.Collapsed};clipPanel=panel;
  var top=new DockPanel();DockPanel.SetDock(transportTarget,Dock.Left);top.Children.Add(transportTarget);panel.Children.Add(top);
  var clipLine=new DockPanel{Margin=new Thickness(0,4,0,0)};positionText.Margin=new Thickness(8,0,0,0);positionText.VerticalAlignment=VerticalAlignment.Center;
  DockPanel.SetDock(positionText,Dock.Right);clipLine.Children.Add(positionText);clipLine.Children.Add(previewScrub);panel.Children.Add(clipLine);
  Ui.Named(transportTarget,"Playback source");Ui.Named(previewScrub,"Clip position");
  transportTarget.SelectionChanged+=(_,_)=>RefreshPreviewTransport();
  previewScrub.PreviewMouseLeftButtonDown+=(_,_)=>BeginSeek();
  previewScrub.PreviewMouseLeftButtonUp+=(_,_)=>FinishSeek();previewScrub.LostMouseCapture+=(_,_)=>FinishSeek();
  previewScrub.ValueChanged+=(_,_)=>{if(!transportRefreshing&&!transportDragging)WithTransport((a,v)=>media.SeekSingle(a,v,previewScrub.Value));};
  var row=new UniformGrid{Rows=1,Columns=5,Margin=new Thickness(4,0,0,0)};row.Children.Add(Glyph("\uE892",()=>WithTransport((a,v)=>media.RestartSingle(a,v)),"Restart clip"));row.Children.Add(Glyph("−15",()=>WithTransport((a,v)=>media.SeekRelativeSingle(a,v,-15)),"Back 15 seconds"));row.Children.Add(pauseClip=Glyph("\uE768",()=>WithTransport((a,v)=>media.ToggleSingle(a,v)),"Play or pause"));row.Children.Add(Glyph("+15",()=>WithTransport((a,v)=>media.SeekRelativeSingle(a,v,15)),"Forward 15 seconds"));row.Children.Add(Glyph("\uE893",()=>WithTransport((a,v)=>media.SeekEndSingle(a,v)),"Jump near clip end"));top.Children.Add(row);return panel;
 }
 Button Glyph(string glyph,Action run,string name){var b=IconButton(glyph,name,run,15);if(glyph.Length>1){var t=(TextBlock)b.Content;t.FontFamily=FontFamily;t.FontSize=12;}b.HorizontalAlignment=HorizontalAlignment.Stretch;b.Width=double.NaN;return b;}
 static string ClipClock(double seconds){
  var t=TimeSpan.FromSeconds(Math.Max(0,seconds));
  return t.TotalHours>=1?t.ToString(@"h\:mm\:ss"):t.ToString(@"m\:ss");
 }
 static readonly Plane[] ClipPlanes=[Plane.Media,Plane.Slide,Plane.Announcement,Plane.Prop,Plane.Message,Plane.Input];
 void RefreshPreviewTransport(){
  if(clipPanel==null||transportDragging||transportRefreshing)return;
  if(!media.AudioReady&&media.VideoCount==0&&availableClips.Count==0)return;
  transportRefreshing=true;
  try{
   // Only rebuild the selector when a playable layer enters or leaves the program.
   var previous=transportTarget.SelectedItem as ClipSource;
   int index=0;bool changed=false;
   void offer(Plane plane,Guid id,int number=0){
    if(index<availableClips.Count&&availableClips[index].Plane==plane&&availableClips[index].Id==id&&availableClips[index].Number==number){index++;return;}
    var item=new ClipSource(plane,id,number);if(index<availableClips.Count)availableClips[index]=item;else availableClips.Add(item);
    index++;changed=true;
   }
   if(media.VideoCount!=0)foreach(var plane in ClipPlanes){
    var scene=engine.State.Layers.GetValueOrDefault(plane);
    if(scene==null)continue;
    int count=0;foreach(var e in scene.Elements)if(e.Type==ShapeType.Video)count++;
    int ordinal=0;
    foreach(var e in scene.Elements)if(e.Type==ShapeType.Video){
     ordinal++;if(media.VideoReady(e.Id))offer(plane,e.Id,count>1?ordinal:0);
    }
   }
   if(media.AudioReady)offer(Plane.None,media.AudioToken);
   if(index<availableClips.Count){availableClips.RemoveRange(index,availableClips.Count-index);changed=true;}
   if(changed){
    transportTarget.ItemsSource=availableClips.ToArray();
    transportTarget.SelectedItem=availableClips.FirstOrDefault(c=>c.Plane==previous?.Plane&&c.Id==previous.Id)??availableClips.FirstOrDefault(c=>c.Plane==previous?.Plane)??availableClips.FirstOrDefault();
   }
   if(transportTarget.SelectedItem is not ClipSource source){clipPanel.Visibility=Visibility.Collapsed;return;}
   var info=media.InspectSingle(source.Audio,source.Video);
   clipPanel.Visibility=info.Ready?Visibility.Visible:Visibility.Collapsed;
   if(!info.Ready)return;
   previewScrub.IsEnabled=info.End>info.Begin;previewScrub.Minimum=info.Begin;previewScrub.Maximum=Math.Max(info.Begin,info.End);previewScrub.Value=Math.Clamp(info.Position,info.Begin,previewScrub.Maximum);
   positionText.Text=ClipClock(info.Position)+" "+T("of")+" "+ClipClock(info.End);
   if(pauseClip?.Content is TextBlock icon){
    icon.Text=info.Playing?"\uE769":"\uE768";pauseClip.ToolTip=T(info.Playing?"Pause clip":"Play clip");
    System.Windows.Automation.AutomationProperties.SetItemStatus(pauseClip,(string)pauseClip.ToolTip);
   }
   transportTarget.ToolTip=info.Name;
  }finally{transportRefreshing=false;}
 }
}
