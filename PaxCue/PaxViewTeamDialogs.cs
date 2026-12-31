using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PresenterStudio;

public partial class MainWindow{
 internal sealed partial class TeamMode{
  TextBlock? sheetNotice;

  Button FormButton(string label,Action run,string? tip=null){
   return m.Mini(label,()=>{
    if(sheetNotice is not {} notice){run();return;}
    notice.Visibility=Visibility.Collapsed;
    try{run();}
    catch(Exception e){
     if(Sheet?.IsVisible!=true)throw;
     notice.Text=T(e.Message);notice.Foreground=Warn;
     notice.Visibility=Visibility.Visible;
    }
   },tip);
  }
  static void PrepareFields(Panel body){
   TextBlock? last=null;
   foreach(UIElement child in body.Children){
    if(child is Panel nested)PrepareFields(nested);
    if(child is TextBox or DatePicker or ComboBox){
     var control=(Control)child;
     control.MinHeight=Math.Max(34,control.MinHeight);
     control.FontSize=14;
     if(last!=null&&string.IsNullOrEmpty(AutomationProperties.GetName(control)))
      AutomationProperties.SetName(control,last.Text);
    }
    last=child as TextBlock;
   }
  }
  static WrapPanel FormFooter(){
   return new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
  }
  static void FooterButton(WrapPanel footer,Button button,bool primary=false){
   ActionSize(button,primary);
   button.MinHeight=36;
   button.MinWidth=82;
   button.Margin=new Thickness(6,0,0,0);
   if(!primary)Quiet(button);
   footer.Children.Add(button);
  }

  // Keep validation and the primary action below the scroller. Long rosters
  // and incidentally long names cannot push Save or Cancel out of reach.
  Window Open(string title,double width,double height,Func<StackPanel,Window,bool> fill){
   var shell=new DockPanel{Margin=new Thickness(22,10,22,20)};
   var w=m.Dialog(title,shell,width,height);
   w.FontSize=14;
   if(w.Content is ScrollViewer outer)outer.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
   Sheet=w;
   w.Closed+=(_,_)=>{Sheet=null;sheetNotice=null;};
   var p=new StackPanel{Margin=new Thickness(0,0,4,0)};
   var notice=Note("");notice.Visibility=Visibility.Collapsed;
   notice.Margin=new Thickness(0,14,6,0);notice.VerticalAlignment=VerticalAlignment.Center;notice.Foreground=Warn;
   LiveRegions.Region(notice);sheetNotice=notice;
   fill(p,w);
   var bottom=new DockPanel();
   if(p.Children.Count>0&&p.Children[p.Children.Count-1] is Button action){
    p.Children.Remove(action);
    var footer=FormFooter();
    bool dismiss=Equals(action.Content,T("Close"));
    if(!dismiss)FooterButton(footer,m.Mini("Cancel",w.Close));
    FooterButton(footer,action,!dismiss);
    OnRight(bottom,footer);
   }else if(p.Children.Count>0&&p.Children[p.Children.Count-1] is WrapPanel commands){
    p.Children.Remove(commands);
    OnRight(bottom,commands);
   }
   bottom.Children.Add(notice);
   PrepareFields(p);
   DockPanel.SetDock(bottom,Dock.Bottom);
   // The first tab stop belongs to the form, even though the footer is docked first.
   KeyboardNavigation.SetTabIndex(bottom,1);
   var body=Scrolled(p);
   KeyboardNavigation.SetTabIndex(body,0);
   shell.Children.Add(bottom);
   shell.Children.Add(body);
   if(m.verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
   return w;
  }
 }
}
