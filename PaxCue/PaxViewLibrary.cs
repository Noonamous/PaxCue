using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 // Build these scenes only for visible results. The service may never have
 // taken the slide, so include the cue's own media layer without playing it.
 static Scene? LibraryCover(Presentation song){
  if(song.Cues.FirstOrDefault() is not Cue first)return null;
  var scene=first.Visual.Seen();
  if(scene.Background=="#00000000"&&scene.BackgroundEffect==null&&SlidePicture.Behind(first) is Scene media)
   return media with{Elements=[..media.Seen().Elements,..scene.Elements]};
  return scene;
 }
 sealed class SourcePicture:IValueConverter{
  public object? Convert(object value,Type target,object param,System.Globalization.CultureInfo culture)=>
   value is Presentation song?LibraryCover(song):null;
  public object ConvertBack(object value,Type target,object param,System.Globalization.CultureInfo culture)=>Binding.DoNothing;
 }
 static DataTemplate PlanLibraryRow(){
  var root=new FrameworkElementFactory(typeof(DockPanel));
  root.SetValue(FrameworkElement.MinHeightProperty,42d);
  var image=new FrameworkElementFactory(typeof(Thumb));
  image.SetBinding(Thumb.PictureProperty,new Binding("Song"){Converter=new SourcePicture()});
  image.SetValue(FrameworkElement.WidthProperty,64d);image.SetValue(FrameworkElement.HeightProperty,36d);
  image.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
  image.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,10,0));root.AppendChild(image);
  var text=new FrameworkElementFactory(typeof(StackPanel));
  text.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
  void line(string key,double size,Brush ink,bool bold=false){
   var block=new FrameworkElementFactory(typeof(TextBlock)){Name=key};
   block.SetBinding(TextBlock.TextProperty,new Binding(key));block.SetBinding(FrameworkElement.ToolTipProperty,new Binding(key));
   block.SetValue(TextBlock.ForegroundProperty,ink);block.SetValue(TextBlock.FontSizeProperty,size);
   if(bold)block.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
   block.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
   text.AppendChild(block);
  }
  line("Title",14,Ui.Text,true);line("Identity",12,Ui.Soft);line("Snippet",12,Ui.Sky);
  root.AppendChild(text);
  var result=new DataTemplate{VisualTree=root};
  var hide=new DataTrigger{Binding=new Binding("Snippet"),Value=""};
  hide.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed,"Snippet"));result.Triggers.Add(hide);
  return result;
 }
 FrameworkElement ShelfSearch(TextBox field,string hint){
  var row=new Grid();
  field.MinHeight=36;field.FontSize=14;field.Padding=new Thickness(32,0,32,1);
  field.Background=Ui.Control;field.BorderBrush=Ui.Edge;
  AutomationProperties.SetName(field,"Search library");
  AutomationProperties.SetAcceleratorKey(field,"Ctrl+F");
  row.Children.Add(field);
  var lens=Icon("\uE721",15,Ui.Soft);lens.Margin=new Thickness(10,0,0,0);lens.HorizontalAlignment=HorizontalAlignment.Left;
  lens.IsHitTestVisible=false;row.Children.Add(lens);
  var caption=Ui.Words(hint,13,Ui.Soft);caption.IsHitTestVisible=false;caption.Margin=new Thickness(33,0,8,0);
  row.Children.Add(caption);
  var clear=IconButton("\uE711","Clear search",()=>{field.Clear();field.Focus();},12);
  clear.HorizontalAlignment=HorizontalAlignment.Right;clear.Margin=new Thickness(0,0,4,0);row.Children.Add(clear);
  void changed(){
   bool blank=field.Text.Length==0;
   clear.Visibility=blank?Visibility.Collapsed:Visibility.Visible;
   caption.Visibility=blank?Visibility.Visible:Visibility.Collapsed;
  }
  field.TextChanged+=(_,_)=>changed();changed();
  return row;
 }
 static void StretchList(ListBox list){
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  VirtualizingPanel.SetIsVirtualizing(list,true);
  VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
 }
 static TextBlock FieldCaption(string text)=>new(){Text=T(text),Foreground=Ui.Soft,FontSize=13,
   Margin=new Thickness(0,8,0,4),TextTrimming=TextTrimming.CharacterEllipsis};
 static FrameworkElement SongNameplate(Presentation song){
  var row=new DockPanel{Margin=new Thickness(0,0,0,6)};
  if(song.Cues.Length>0)row.Children.Add(new Thumb{Picture=LibraryCover(song),Width=80,Height=45,
    Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Center});
  var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  var title=Ui.Words("",17,Ui.Text,true);title.Text=song.Title;title.ToolTip=song.Title;words.Children.Add(title);
  var identity=Ui.Words("",12,Ui.Soft);identity.Text=LibrarySearch.Identity(song);identity.ToolTip=identity.Text;words.Children.Add(identity);
  row.Children.Add(words);return row;
 }
 static Grid ColumnLine(params double[] widths){
  var line=new Grid{Height=30};
  foreach(double width in widths)line.ColumnDefinitions.Add(new(){Width=width>0?new GridLength(width):new GridLength(-width,GridUnitType.Star)});
  return line;
 }
 static void ColumnTitle(Grid line,int index,string text,HorizontalAlignment align=HorizontalAlignment.Left,int offset=0){
  var label=Ui.Words(text,12,Ui.Soft,true);
  label.Margin=new Thickness(offset,0,0,0);label.HorizontalAlignment=align;Grid.SetColumn(label,index);line.Children.Add(label);
 }
 static FrameworkElement GroupNameplate(Group group,int size=13){
  var fill=ToneOr(group.Color,"#4A4A50");var label=Ui.Words("",size,CueInk(fill),true);
  label.Text=group.Name;label.ToolTip=group.Name;
  return new Border{Background=fill,CornerRadius=new CornerRadius(5),Padding=new Thickness(8,2,8,3),
    Child=label,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
 }

 internal sealed partial class LibraryMode{
  readonly DockPanel detailsHost=new();
  readonly Grid captions=ColumnLine(108,-3,-1.2,100);
  readonly Dictionary<string,Button> ordering=[];
  string? sortedBy;bool reverse;
  void SetupColumns(DockPanel left){
   captions.Margin=new Thickness(10,4,10,4);DockPanel.SetDock(captions,Dock.Top);left.Children.Add(captions);
   void field(int column,string name,bool end=false){
    var b=m.Mini(name,()=>Sort(name));b.Background=b.BorderBrush=Brushes.Transparent;
    b.Padding=new Thickness(column==2?7:0,0,0,0);b.Margin=new Thickness(0);b.Foreground=Ui.Soft;
    b.HorizontalAlignment=end?HorizontalAlignment.Right:HorizontalAlignment.Left;b.FontWeight=FontWeights.SemiBold;
    AutomationProperties.SetName(b,T("Sort by")+" "+T(name));
    ordering[name]=b;Grid.SetColumn(b,column);captions.Children.Add(b);
   }
   field(1,"Presentation");field(2,"Tags");field(3,"Playlists",true);
   ColumnTitle(captions,0,"Preview");
  }
  void Sort(string key){
   if(key!=sortedBy){sortedBy=key;reverse=false;}
   else if(!reverse)reverse=true;
   else{sortedBy=null;reverse=false;}
   foreach(var (name,b) in ordering){
    bool chosen=name==sortedBy;
    b.Content=T(name)+(chosen?reverse?"  ↓":"  ↑":"");b.Foreground=chosen?Ui.Sky:Ui.Soft;
    AutomationProperties.SetItemStatus(b,chosen?T(reverse?"Descending":"Ascending"):"");
   }
   Refresh();
   if(list.SelectedItem is {} target)list.ScrollIntoView(target);
  }
  IEnumerable<Row> Sorted(IEnumerable<Row> source){
   if(sortedBy==null)return source;
   if(sortedBy=="Playlists")return reverse?source.OrderByDescending(r=>uses.GetValueOrDefault(r.Song.Id)):
    source.OrderBy(r=>uses.GetValueOrDefault(r.Song.Id));
   string name(Row row)=>sortedBy=="Tags"?row.Tags:row.Title;
   return reverse?source.OrderByDescending(name,StringComparer.CurrentCultureIgnoreCase):source.OrderBy(name,StringComparer.CurrentCultureIgnoreCase);
  }
  void ShowSong(Presentation song){
   if(song.Cues.Length==0){side.Children.Add(Note("No slides in this presentation."));return;}
   int position=0;
   var preview=new Surface{Checker=true};DesignPreview.Quality(preview);
   var box=PreviewBox();box.Children.Add(preview);
   side.Children.Add(new Rounded(box,Brushes.Black,8){BorderThickness=new Thickness(0),Margin=new Thickness(0,2,0,5)});
   var controls=new DockPanel{Margin=new Thickness(0,0,0,4)};
   var next=m.IconButton("\uE76C","Next library slide",()=>{},13);
   var prior=m.IconButton("\uE76B","Previous library slide",()=>{},13);
   var count=Ui.Words("",13,Ui.Soft);count.Margin=new Thickness(8,0,8,0);LiveRegions.Region(count);
   foreach(var item in new FrameworkElement[]{next,count,prior}){DockPanel.SetDock(item,Dock.Right);controls.Children.Add(item);}
   var name=Ui.Words("",13,Ui.Text,true);
   var tag=new Border{Child=name,Padding=new Thickness(8,2,8,3),CornerRadius=new CornerRadius(5),VerticalAlignment=VerticalAlignment.Center,
     HorizontalAlignment=HorizontalAlignment.Left};
   controls.Children.Add(tag);side.Children.Add(controls);
   void show(int i){
    if(i<0||i>=song.Cues.Length)return;
    position=i;var cue=song.Cues[i];
    var group=song.Groups.FirstOrDefault(g=>g.CueIds.Contains(cue.Id));
    var occurrence=group==null?null:new Occurrence(song.Id,song.Id,group.Id,Array.IndexOf(song.Groups,group),
     Array.IndexOf(group.CueIds,cue.Id),cue.Id,song.Title,group.Name,group.Color,cue,song.Metadata?.Key??"",song.Chart?.Capo??0,song.Chart?.Tempo??"");
    preview.Preview(cue,occurrence);
    var ink=ToneOr(group?.Color??cue.Color,"#4A4A50");
    name.Text=occurrence==null?cue.Name:CueName(occurrence);name.Foreground=CueInk(ink);tag.Background=ink;
    tag.ToolTip=name.Text;count.Text=$"{i+1} / {song.Cues.Length}";
    AutomationProperties.SetName(preview,$"{song.Title}, {name.Text}, {count.Text}");
    prior.IsEnabled=i>0;next.IsEnabled=i+1<song.Cues.Length;
   }
   next.Click+=(_,_)=>show(position+1);prior.Click+=(_,_)=>show(position-1);
   show(0);
  }
 }
}
