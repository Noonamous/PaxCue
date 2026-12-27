using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

// These are presentation assets only. Workspace paths, application data,
// transport identities and interchange formats keep their existing contracts.
static class PaxIdentity{
 internal const string Product="PaxCue";
 internal const string Preview="0.2.1  ·  Windows preview";
 static BitmapImage FromResource(string name){
  var image=new BitmapImage();
  image.BeginInit();
  image.UriSource=new Uri("pack://application:,,,/PresenterStudio;component/Brand/"+name,UriKind.Absolute);
  image.CacheOption=BitmapCacheOption.OnLoad;
  image.EndInit();image.Freeze();return image;
 }
 static readonly Lazy<BitmapImage> signature=new(()=>FromResource("PaxCue-white.png"));
 internal static Image Signature(double height){
  var mark=new Image{Source=signature.Value,Height=height,Width=height*4.41,Stretch=Stretch.Uniform,
   Margin=new Thickness(height/4),HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};
  RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
  AutomationProperties.SetName(mark,Product);return mark;
 }
 internal static Window StartupPanel(){
  var panel=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  panel.Children.Add(Signature(60));
  var label=Ui.Words(Preview,12,Ui.Soft);label.HorizontalAlignment=HorizontalAlignment.Center;
  label.Margin=new Thickness(0,7,0,0);panel.Children.Add(label);
  return new Window{Title="Starting PaxCue",Width=440,Height=224,WindowStyle=WindowStyle.None,
   ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,
   Background=Ui.Ground,FontFamily=Ui.Face,ShowActivated=false,ShowInTaskbar=false,
   Focusable=false,Content=panel,UseLayoutRounding=true};
 }
 internal static void Start(Window owner){
  Application.Current.MainWindow=owner;
  var splash=StartupPanel();
  // Never block input or hold startup for a branding timer.
  void Done(object? sender,EventArgs args){
   owner.ContentRendered-=Done;owner.Closed-=Done;
   if(splash.IsVisible)splash.Close();
  }
  owner.ContentRendered+=Done;owner.Closed+=Done;
  splash.Show();
 }
}

public partial class MainWindow{
 Window? aboutPax;
 void AboutPax(){
  if(aboutPax!=null){aboutPax.Activate();return;}
  var panel=new StackPanel{Margin=new Thickness(26,22,26,22)};
  var dialog=aboutPax=Dialog("About PaxCue",panel,466,460);
  dialog.Closed+=(_,_)=>aboutPax=null;
  panel.Children.Add(PaxIdentity.Signature(52));
  void center(string text,double size,Brush color,bool bold=false){
   var label=Ui.Words(text,size,color,bold);label.HorizontalAlignment=HorizontalAlignment.Center;
   label.Margin=new Thickness(0,6,0,0);label.TextAlignment=TextAlignment.Center;
   label.TextWrapping=TextWrapping.Wrap;panel.Children.Add(label);
  }
  center(PaxIdentity.Preview,14,Ui.Text,true);
  center("Windows x64   /   .NET "+Environment.Version,12,Ui.Soft);
  panel.Children.Add(new Border{Height=1,Background=Ui.Line,Margin=new Thickness(0,20,0,11)});
  center("PaxCue opens existing .presenter.json workspaces.",12,Ui.Text);
  center("Use a separate copy when testing a service.",12,Ui.Soft);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,20,0,0)};
  var help=Mini("Keys and quick start",()=>{dialog.Close();KeysHelp();});
  var close=Primary(Mini("Close",dialog.Close));close.Margin=new Thickness(8,0,0,0);
  actions.Children.Add(help);actions.Children.Add(close);panel.Children.Add(actions);
  if(verify){dialog.ShowActivated=false;dialog.Opacity=0;}
  dialog.Show();
 }
 async Task<string> VerifyPaxIdentity(){
  async Task settle(){await Task.Delay(160);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);}
  await settle();
  Must(Title.StartsWith("PaxCue",StringComparison.Ordinal)&&base.Icon!=null,"PaxCue title and window icon");
  Must(Within<FrameworkElement>(this).Any(el=>AutomationProperties.GetName(el)=="PaxCue"),"approved header dove");
  SaveWhole("PaxCue-operator.png",null,2);
  var stateBefore=engine.State;
  var menu=Within<System.Windows.Controls.Menu>(this).SelectMany(m=>m.Items.OfType<MenuItem>()).Single(i=>Equals(i.Header,T("Help")));
  var command=menu.Items.OfType<MenuItem>().Single(i=>Equals(i.Header,T("About PaxCue")));
  command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,command));await settle();
  var dialog=aboutPax??throw new InvalidOperationException("About command did not open.");
  SaveWhole("PaxCue-about.png",dialog,3);Press(dialog,"Close");await settle();
  Must(aboutPax==null&&engine.State.TakeSerial==stateBefore.TakeSerial,"About closes without a take");
  var startup=PaxIdentity.StartupPanel();startup.Opacity=0;startup.Show();await settle();
  SaveWhole("PaxCue-startup.png",startup,4);startup.Close();
  var old=Path.Combine(AppContext.BaseDirectory,"..","TestAssets","previous.presenter.json");
  var docBefore=Workspace.Read(old);
  var mark=docBefore.Backgrounds!.Single().Mark;
  var path=Path.Combine(VerificationFiles.Folder,"roundtrip.presenter.json");docBefore.Write(path);
  var after=Workspace.Read(path);
  Must(after.Backgrounds!.Single().Mark==mark&&after.Library.SelectMany(s=>s.Cues).Any(c=>c.Visual.BackgroundEffect?.Living?.Design.Mark==mark),
   "existing 0.2 show and applied living design");
  return $"PaxCue operator, icon, Help menu, About, startup and original 0.2 show reopened with applied design {mark}.";
 }
}
