using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace PresenterStudio;
/// <summary>Questions and warnings in the app's own look. It has the name and the calls of the Windows one, so every screen uses it.</summary>
static class MessageBox{
 internal static MessageBoxResult Show(Window owner,string text,string caption,MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage image=MessageBoxImage.None,MessageBoxResult standard=MessageBoxResult.None,string? yes=null,string? no=null){
  var (w,answer)=Make(owner,text,caption,buttons,image,standard,yes,no);w.ShowDialog();return answer();
 }
 /// <summary>Closing the window, or Escape, is never a yes.</summary>
 internal static (Window Sheet,Func<MessageBoxResult> Answer) Make(Window owner,string text,string caption,MessageBoxButton buttons,MessageBoxImage image,MessageBoxResult standard,string? yes=null,string? no=null){
  MessageBoxResult[] all=buttons switch{MessageBoxButton.OK=>[MessageBoxResult.OK],MessageBoxButton.OKCancel=>[MessageBoxResult.OK,MessageBoxResult.Cancel],MessageBoxButton.YesNo=>[MessageBoxResult.Yes,MessageBoxResult.No],_=>[MessageBoxResult.Yes,MessageBoxResult.No,MessageBoxResult.Cancel]};
  var result=all[^1];if(!all.Contains(standard))standard=all[^1];
  var root=new DockPanel{Margin=new Thickness(20,8,20,18)};
  var w=new Window{Title=Ui.T(caption),Width=460,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Background=Ui.Panel,Foreground=Ui.Text,FontFamily=Ui.Face,FontSize=13,Content=root,WindowStartupLocation=WindowStartupLocation.CenterScreen};
  if(Application.Current.MainWindow is Window main)w.Resources=main.Resources;if(owner.Shown()){w.Owner=owner;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;}WindowFrame.Dress(w,sheet:true);
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};DockPanel.SetDock(row,Dock.Bottom);root.Children.Add(row);
  void pick(MessageBoxResult r){result=r;w.Close();}
  foreach(var r in all){
   var b=new Button{Content=Ui.T(r switch{MessageBoxResult.Yes or MessageBoxResult.OK=>yes??r.ToString(),MessageBoxResult.No=>no??r.ToString(),_=>r.ToString()}),MinWidth=92,MinHeight=32,Margin=new Thickness(8,0,0,0),IsDefault=r==standard,IsCancel=r==all[^1]};if(r==standard){b.Background=b.BorderBrush=Ui.Blue;b.Foreground=Brushes.White;b.FontWeight=FontWeights.SemiBold;w.Loaded+=(_,_)=>b.Focus();}
   b.Click+=(_,_)=>pick(r);row.Children.Add(b);
  }
  var (glyph,ink)=image switch{MessageBoxImage.Warning=>("\uE7BA",Ui.Live),MessageBoxImage.Error=>("\uEA39",Ui.Bad),MessageBoxImage.Question=>("\uE9CE",Ui.Sky),MessageBoxImage.Information=>("\uE946",Ui.Sky),_=>("",Ui.Text)};
  if(glyph!=""){var mark=Ui.Glyph(glyph,24,ink);mark.VerticalAlignment=VerticalAlignment.Top;mark.Margin=new Thickness(0,1,16,0);DockPanel.SetDock(mark,Dock.Left);root.Children.Add(mark);}
  var words=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,LineHeight=20,Foreground=Ui.Text};AutomationProperties.SetHelpText(w,text);
  root.Children.Add(new ScrollViewer{Content=words,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(160,SystemParameters.WorkArea.Height-240),Focusable=false});
  w.PreviewKeyDown+=(_,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.C){try{Clipboard.SetText(text);}catch(System.Runtime.InteropServices.ExternalException){}e.Handled=true;}else if(!e.IsRepeat&&Keyboard.Modifiers==ModifierKeys.None&&buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel&&e.Key is Key.Y or Key.N){pick(e.Key==Key.Y?MessageBoxResult.Yes:MessageBoxResult.No);e.Handled=true;}};
  return (w,()=>result);
 }
}
