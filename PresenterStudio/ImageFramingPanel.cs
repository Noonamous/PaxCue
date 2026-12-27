using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public sealed partial class VisualEditor{
 public void VerifyImageFraming()=>FrameImage(true);
 void FrameImage(bool verification=false){
  if(selected is not Guid id||author.Get(id) is not Element image||image.Type!=ShapeType.Image)throw new InvalidOperationException("Select an image object in the slide designer first.");
  if(image.Locked)throw new InvalidOperationException("Unlock the image before changing its framing.");
  var child=new Window{Owner=hostedOwner??this,Title="Image framing",Width=800,Height=540,MinWidth=520,MinHeight=440,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,Resources=Resources};WindowFrame.Dress(child);
  var panel=new StackPanel{Margin=new Thickness(18,8,18,14)};
  child.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Side};
  var previews=new UniformGrid{Columns=2,Margin=new Thickness(-6,0,-6,8)};panel.Children.Add(previews);
  Surface picture(string label){
   var holder=new StackPanel{Margin=new Thickness(6,0,6,0)};holder.Children.Add(Label(label));
   var imageView=new Surface{Width=368,Height=207};AutomationProperties.SetName(imageView,label);
   holder.Children.Add(new Viewbox{Child=imageView});previews.Children.Add(holder);return imageView;
  }
  var source=picture("Source image");var resultPreview=picture("Slide preview");
  source.Preview(new Scene("Source",[image with{X=0,Y=0,W=1920,H=1080,Rotation=0,Opacity=1,Crop=null,ScaleMode="Fit",FlipHorizontal=false,FlipVertical=false,ObjectGroup=null,Locked=false}],"#242426"));
  panel.Children.Add(Label("Framing"));
  var mode=new ComboBox{ItemsSource=new[]{"Fit","Fill","Stretch","Custom crop"},SelectedItem=image.Crop!=null?"Custom crop":image.ScaleMode};Ui.Named(mode,"Framing","Fit shows the whole image. Fill crops to the frame. Stretch changes the proportions. Custom crop trims each edge.");panel.Children.Add(mode);
  var initial=image.Crop??new ImageCrop();
  if(image.Crop==null&&image.ScaleMode=="Fill"&&RasterDimensions.Read(image.Value) is { } dimensions){var placement=RasterDimensions.Place(image,dimensions);initial=new(placement.CropX,placement.CropY,placement.CropX,placement.CropY);}
  var row=new UniformGrid{Columns=4,Margin=new Thickness(-4,0,-4,0)};panel.Children.Add(row);
  TextBox box(string name,int value){var column=new StackPanel{Margin=new Thickness(4)};column.Children.Add(Label(name));var b=new TextBox{Text=(value/1000d).ToString("0.###",CultureInfo.InvariantCulture)};AutomationProperties.SetName(b,name);column.Children.Add(b);row.Children.Add(column);return b;}
  var left=box("Left trim %",initial.Left);var top=box("Top trim %",initial.Top);var right=box("Right trim %",initial.Right);var bottom=box("Bottom trim %",initial.Bottom);
  var flags=new WrapPanel{Margin=new Thickness(-4,8,0,0)};panel.Children.Add(flags);var horizontal=new CheckBox{Content="Flip horizontally",IsChecked=image.FlipHorizontal,Foreground=Brushes.White,Margin=new Thickness(4)};var vertical=new CheckBox{Content="Flip vertically",IsChecked=image.FlipVertical,Foreground=Brushes.White,Margin=new Thickness(4)};flags.Children.Add(horizontal);flags.Children.Add(vertical);
  var message=Label("");message.TextWrapping=TextWrapping.Wrap;message.Foreground=Ui.Bad;AutomationProperties.SetLiveSetting(message,AutomationLiveSetting.Polite);panel.Children.Add(message);
  Element? candidate=null;Button? apply=null;
  int percent(TextBox field){if(!double.TryParse(field.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||!double.IsFinite(v)||v<0||v>99)throw new InvalidOperationException("Enter a trim from 0 to 99 percent.");return (int)Math.Round(v*1000);}
  void redraw(){
   try{
    bool custom=Equals(mode.SelectedItem,"Custom crop");row.Visibility=custom?Visibility.Visible:Visibility.Collapsed;
    ImageCrop? crop=custom?new(percent(left),percent(top),percent(right),percent(bottom)):null;
    if(crop!=null&&!crop.Valid)throw new InvalidOperationException("Leave at least 1% of the original width and height.");
    candidate=image with{Crop=crop,ScaleMode=custom?"Fill":(string?)mode.SelectedItem??"Fit",FlipHorizontal=horizontal.IsChecked==true,FlipVertical=vertical.IsChecked==true};
    var scene=author.Current with{Elements=author.Current.Elements.Select(e=>e.Id==image.Id?candidate!:e).ToArray()};Workspace.ValidateScene(scene);resultPreview.Preview(scene);
    if(apply!=null)apply.IsEnabled=true;message.Text="";
   }catch(Exception ex){candidate=null;if(apply!=null)apply.IsEnabled=false;message.Text=ex.Message;}
  }
  var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(tools);apply=B("Apply image framing",()=>{if(candidate==null)return;author.Change(candidate);Refresh();child.Close();});var cancel=B("Cancel",child.Close);cancel.IsCancel=true;tools.Children.Add(cancel);tools.Children.Add(Emphasize(apply));
  mode.SelectionChanged+=(_,_)=>redraw();foreach(var b in new[]{left,top,right,bottom})b.TextChanged+=(_,_)=>redraw();foreach(var flag in new[]{horizontal,vertical}){flag.Checked+=(_,_)=>redraw();flag.Unchecked+=(_,_)=>redraw();}redraw();
  if(verification){
   child.Opacity=0;child.ShowInTaskbar=false;child.Show();child.UpdateLayout();var before=author.Current;
   mode.SelectedItem="Custom crop";left.Text="98";right.Text="10";if(apply.IsEnabled)throw new InvalidOperationException("Invalid crop accepted.");
   left.Text="20";top.Text="10";right.Text="5";bottom.Text="0";horizontal.IsChecked=true;
   if(!apply.IsEnabled||candidate?.Crop!=new ImageCrop(20000,10000,5000,0)||author.Current!=before)throw new InvalidOperationException("Framing preview failed or altered draft early.");
   child.UpdateLayout();if(child.Content is FrameworkElement root){var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(root);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));using var file=System.IO.File.Create(System.IO.Path.Combine(VerificationFiles.Folder,"image-framing.png"));png.Save(file);}
   apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(child.Shown()||author.Get(id).Crop!=new ImageCrop(20000,10000,5000,0)||!author.Get(id).FlipHorizontal)throw new InvalidOperationException("Image framing did not commit.");
   if(!author.Undo()||author.Current!=before)throw new InvalidOperationException("Image framing did not undo atomically.");
  }else child.ShowDialog();
  source.StopRenderingTimers();resultPreview.StopRenderingTimers();
 }
}