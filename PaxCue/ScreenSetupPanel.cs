using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Studio.Core;
using Forms=System.Windows.Forms;
namespace PresenterStudio;
// Guided setup: which screen is which, does the whole picture fit, then save. Test pictures use their
// own windows, so the live program is never sent anywhere until the operator turns the screens on.
public partial class MainWindow{
 internal sealed record FoundScreen(string Device,int Width,int Height,bool Primary,Forms.Screen? Real=null);
 FoundScreen[] FindScreens()=>ConnectedScreens.Select(s=>new FoundScreen(s.DeviceName,s.Bounds.Width,s.Bounds.Height,s.Primary,s)).ToArray();
 internal ScreenGuide? screenGuide;
 void SetUpScreens()=>SetUpScreens(FindScreens);
 void SetUpScreens(Func<FoundScreen[]> find){RequireEditing();if(screenGuide!=null)return;screenGuide=new ScreenGuide(this,find);screenGuide.Begin();}
 internal sealed class ScreenGuide{
  readonly MainWindow m;readonly Func<FoundScreen[]> find;internal readonly Window Sheet;readonly StackPanel body=new();readonly WrapPanel steps=new();readonly TextBlock status=new(){Foreground=TextMuted,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)};
  readonly WrapPanel tools=new(){HorizontalAlignment=HorizontalAlignment.Right};FoundScreen[] screens=[];internal ScreenChoice[] Choices=[];internal readonly Dictionary<string,Window> Tests=new(StringComparer.OrdinalIgnoreCase);bool numbers,retire=true;internal int Step;
  internal ScreenGuide(MainWindow owner,Func<FoundScreen[]> finder){
   m=owner;find=finder;var dock=new DockPanel{Margin=new Thickness(20)};Sheet=m.Sheet("Set up your screens",dock,776,500);steps.Margin=new Thickness(0,2,0,18);DockPanel.SetDock(steps,Dock.Top);dock.Children.Add(steps);
   var foot=new StackPanel{Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(foot,Dock.Bottom);status.Margin=new Thickness(0,0,0,6);foot.Children.Add(status);foot.Children.Add(tools);LiveRegions.Region(status);dock.Children.Add(foot);dock.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false});
   EventHandler changed=(_,_)=>Sheet.Dispatcher.BeginInvoke(()=>{if(Sheet.Shown()&&Step<3)Look("The connected screens changed, so check them again.");});SystemEvents.DisplaySettingsChanged+=changed;Sheet.Closed+=(_,_)=>{SystemEvents.DisplaySettingsChanged-=changed;CloseTests();m.screenGuide=null;};
  }
  internal void Begin(){Look("");m.Present(Sheet);}
  Button Do(string text,Action run,string? tip=null){
   var button=m.Mini(text,()=>{status.Text="";status.Foreground=TextMuted;try{run();}catch(Exception e) when(e is InvalidOperationException or System.IO.InvalidDataException or System.ComponentModel.Win32Exception){Say(e.Message);}},tip==null?T(text):T(tip));
   button.MinHeight=34;button.Padding=new Thickness(14,4,14,4);button.BorderBrush=Ui.Edge;button.Background=Brushes.Transparent;
   return button;
  }
  void Say(string text){status.Text=T(text);status.Foreground=Warn;}
  internal void Look(string why){CloseTests();numbers=false;screens=find();var before=Choices.ToDictionary(c=>c.Device,StringComparer.OrdinalIgnoreCase);Choices=ScreenSetup.Suggest(screens.Where(s=>!s.Primary).Select(s=>s.Device),m.doc.Displays??[]).Select(c=>before.GetValueOrDefault(c.Device)??c).ToArray();Go(1);if(why!="")Say(why);}
  void Set(string device,Func<ScreenChoice,ScreenChoice> edit)=>Choices=Choices.Select(c=>c.Device==device?edit(c):c).ToArray();
  int Number(string device)=>Array.FindIndex(screens,s=>s.Device==device)+1;
  void CloseTests(){foreach(var w in Tests.Values.ToArray())w.Close();Tests.Clear();}
  static string Role(ScreenRole r)=>r==ScreenRole.Audience?"Audience":r==ScreenRole.Stage?"Stage":"Not used";
  string Title(ScreenChoice c)=>c.Name.Trim()!=""?c.Name.Trim():Role(c.Role);
  void ShowTest(FoundScreen s,Surface picture)=>ShowTest(m,Sheet,Tests,CloseTests,s,picture);
  internal static void ShowTest(MainWindow m,Window Sheet,Dictionary<string,Window> Tests,Action CloseTests,FoundScreen s,Surface picture){
   if(s.Primary)throw new InvalidOperationException("Keep the primary display for the operator.");
   if(m.destinations.Values.Contains(s.Device,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Close the open screens first.");if(Tests.Remove(s.Device,out var old))old.Close();
   var w=new Window{Title="Screen test",Width=640,Height=360,Content=picture,Background=Brushes.Black,Owner=Sheet,ShowActivated=false,ShowInTaskbar=false,Opacity=0};
   if(s.Real is Forms.Screen real){w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;w.WindowStartupLocation=WindowStartupLocation.Manual;SystemDesk.Cover(w,real);}
   w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){CloseTests();e.Handled=true;}};Tests[s.Device]=w;w.Show();
   if(s.Real is Forms.Screen at){if(!OutputTopology.IsCorrect(DescribeMonitor(at),CurrentMonitors(),ObservePlacement(w))){Tests.Remove(s.Device);w.Close();throw new InvalidOperationException("That screen could not be checked. Look for screens again.");}w.Opacity=1;}
  }
  static Surface NumberPicture(int n,string line){var s=new Surface();s.Preview(new("Number",[new(Guid.NewGuid(),ShapeType.Text,n.ToString(),260,90,1400,700,Size:620,Bold:true),new(Guid.NewGuid(),ShapeType.Text,line,160,810,1600,130,"#E8913A",70)],"#1F1F20"));return s;}
  void Numbers(){
   CloseTests();numbers=!numbers;
   if(numbers)foreach(var s in screens.Where(s=>!s.Primary))ShowTest(s,NumberPicture(Number(s.Device),$"{s.Width} × {s.Height}"));
  }
  void Pattern(ScreenChoice c){ShowTest(screens.Single(s=>s.Device==c.Device),new Surface(c.Role==ScreenRole.Stage){TestPattern=true,TestLabel=Title(c),SafeMargin=c.SafeMargin,Calibration=c.Calibration});}
  internal void Go(int step){
   Step=step;body.Children.Clear();tools.Children.Clear();steps.Children.Clear();
   foreach(var (n,text) in new[]{(1,"Find screens"),(2,"Check the picture"),(3,"Save")}){
    var item=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,20,0)};
    var active=n==step;
    var number=n<step?Ui.Glyph("\uE73E",12,Ui.Sky):Ui.Words(n.ToString(),13,active?Ui.Ink:TextMuted,true);
    number.HorizontalAlignment=HorizontalAlignment.Center;
    item.Children.Add(new Border{Width=25,Height=25,Child=number,Background=active?Ui.Text:Ui.Lift,CornerRadius=new CornerRadius(13)});
    var title=Ui.Words(text,14,active?TextMain:TextMuted,active);
    title.Margin=new Thickness(8,0,0,0);item.Children.Add(title);
    AutomationProperties.SetName(item,$"{n}  {T(text)}");steps.Children.Add(item);
   }
   if(step==1)Find();else if(step==2)Check();else Save();
  }
  DockPanel Line(int number){
   var line=new DockPanel{MinHeight=74};
   var rule=new Border{Height=1,Background=Ui.Line};DockPanel.SetDock(rule,Dock.Top);line.Children.Add(rule);
   var index=ScreenNumber(number,screens.ElementAtOrDefault(number-1)?.Primary??false);
   DockPanel.SetDock(index,Dock.Left);line.Children.Add(index);
   body.Children.Add(line);return line;
  }
  static void Describe(DockPanel line,string name,string description){
   var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,12,6)};
   var label=Ui.Words("",16,TextMain,true);label.Text=name;label.ToolTip=name;words.Children.Add(label);
   if(description!="")words.Children.Add(Small(description,12));
   line.Children.Add(words);
  }
  void Find(){
   var others=screens.Where(s=>!s.Primary).ToArray();tools.Children.Add(Do("Cancel",Sheet.Close));
   if(m.destinations.Count>0){
    var blocked=Note("Close the active outputs before testing. A test picture could cover the live program.");
    blocked.Foreground=Warn;body.Children.Add(blocked);
    var stop=Do("Close open screens",()=>{foreach(var w in m.destinations.Keys.ToArray())w.Close();Look("");});
    stop.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(stop);return;
   }
   if(others.Length==0){
    var only=screens.FirstOrDefault(s=>s.Primary);
    var summary=new DockPanel{Margin=new Thickness(16,18,18,18)};
    var monitor=ScreenNumber(1,true);DockPanel.SetDock(monitor,Dock.Left);summary.Children.Add(monitor);
    Describe(summary,T("Operator screen"),only==null?T("Local preview"):$"{only.Width} × {only.Height}");
    body.Children.Add(new Border{Child=summary,Background=Ui.Panel,CornerRadius=new CornerRadius(13),Margin=new Thickness(0,2,0,24)});
    var heading=Ui.Words("Only the operator screen is connected",21,TextMain,true);
    heading.TextWrapping=TextWrapping.Wrap;body.Children.Add(heading);
    var help=Note("Connect and power on the display. In display settings, extend the desktop to that screen.");
    help.Margin=new Thickness(0,8,0,16);help.FontSize=14;body.Children.Add(help);
    var settings=Do("Open Windows display settings",()=>{
     if(!m.verify)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(OperatingSystem.IsMacOS()?
      "x-apple.systempreferences:com.apple.Displays-Settings.extension":"ms-settings:display"){UseShellExecute=true});
    });
    body.Children.Add(ProductionActions(settings,Primary(Do("Look again",()=>Look(find().Length<2?"Still only one screen. Check the cable, power and input.":"")))));
    return;
   }
   var header=new DockPanel{Margin=new Thickness(0,2,0,14)};body.Children.Add(header);
   var show=Do(numbers?"Hide the numbers":"Show a number on each screen",Numbers);
   show.Click+=(_,_)=>{
    string label=T(numbers?"Hide the numbers":"Show a number on each screen");
    show.Content=label;show.ToolTip=label;AutomationProperties.SetName(show,label);
   };
   show.Margin=new Thickness(8,0,0,0);
   DockPanel.SetDock(show,Dock.Right);header.Children.Add(show);
   var instructions=Note("Assign each screen to the audience or stage.");
   instructions.Margin=new Thickness();instructions.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(instructions);
   foreach(var s in screens){
    int n=Number(s.Device);var size=$"{s.Width} × {s.Height}";var line=Line(n);
    if(s.Primary){Describe(line,T("Operator screen"),size);continue;}
    var c=Choices.Single(x=>x.Device==s.Device);
    var pick=ProductionField(new ComboBox{
     ItemsSource=new[]{T("Not used"),T("Audience"),T("Stage")},SelectedIndex=(int)c.Role,Width=180,VerticalAlignment=VerticalAlignment.Center
    },string.Format(T("What screen {0} is for"),n),"Stage shows the current and next words to the singers and speakers.");
    DockPanel.SetDock(pick,Dock.Right);line.Children.Add(pick);
    Describe(line,string.IsNullOrWhiteSpace(c.Name)||c.Name is "Audience" or "Stage"?string.Format(T("Screen {0}"),n):c.Name,size);
    pick.SelectionChanged+=(_,_)=>{
     var role=(ScreenRole)pick.SelectedIndex;
     Set(s.Device,x=>x with{Role=role,Name=x.Name is "Audience" or "Stage"?"":x.Name});
    };
   }
   tools.Children.Insert(0,Do("Look again",()=>Look("")));
   tools.Children.Add(Primary(Do("Show test pattern",()=>{if(Choices.All(c=>c.Role==ScreenRole.NotUsed))throw new InvalidOperationException("Choose at least one screen for the audience or the stage.");CloseTests();numbers=false;foreach(var c in Choices.Where(c=>c.Role!=ScreenRole.NotUsed))Pattern(c);Go(2);})));
  }
  void Check(){
   body.Children.Add(Note("Check all four orange edges and the circle. Shrink the picture if any edge is missing."));
   foreach(var c in Choices.Where(c=>c.Role!=ScreenRole.NotUsed)){
    int n=Number(c.Device);var line=Line(n);line.MinHeight=85;
    var fit=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
    DockPanel.SetDock(fit,Dock.Right);line.Children.Add(fit);
    ScreenChoice current()=>Choices.Single(x=>x.Device==c.Device);
    var percent=Ui.Words("",13,TextMain,true);percent.Width=50;percent.TextAlignment=TextAlignment.Center;
    var small=Do("Smaller",()=>size(.005),string.Format(T("Make the picture smaller on {0} {1}"),T(Role(c.Role)),n));
    var large=Do("Larger",()=>size(-.005),string.Format(T("Make the picture larger on {0} {1}"),T(Role(c.Role)),n));
    foreach(var button in new[]{small,large}){button.MinWidth=70;button.Margin=new Thickness();}
    fit.Children.Add(small);fit.Children.Add(percent);fit.Children.Add(large);
    var straighten=Do("Straighten…",()=>{
     if(m.EditOutputCalibration(current().Calibration??new()) is OutputCalibration k){
      Set(c.Device,x=>x with{Calibration=k});Pattern(current());
     }
    },"Move the corners when the projector is at an angle");
    straighten.Margin=new Thickness(12,0,0,0);fit.Children.Add(straighten);
    void refresh(){
     var margin=current().SafeMargin;small.IsEnabled=margin<.2;large.IsEnabled=margin>0;
     percent.Text=$"{100-margin*200:0}%";
     AutomationProperties.SetName(percent,T("Picture size")+" "+n+", "+percent.Text);
    }
    void size(double by){
     Set(c.Device,x=>x with{SafeMargin=Math.Round(Math.Clamp(x.SafeMargin+by,0,.2),3)});
     Pattern(current());
    }
    small.Click+=(_,_)=>refresh();large.Click+=(_,_)=>refresh();refresh();
    var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,5,16,7)};
    var label=Small(Role(c.Role),12);label.Margin=new Thickness(0,0,0,3);group.Children.Add(label);
    var name=ProductionField(new TextBox{Text=Title(c),MaxLength=60},string.Format(T("Name for screen {0}"),n));
    name.TextChanged+=(_,_)=>Set(c.Device,x=>x with{Name=name.Text});group.Children.Add(name);line.Children.Add(group);
   }
   tools.Children.Add(Do("Back",()=>{CloseTests();Go(1);}));tools.Children.Add(Primary(Do("The pictures look right",()=>{CloseTests();Go(3);})));
  }
  void Summary(bool saved){
   foreach(var c in Choices){
    bool used=c.Role!=ScreenRole.NotUsed;
    if(!used&&saved)continue;
    var line=Line(Number(c.Device));var screen=screens.Single(s=>s.Device==c.Device);
    var title=saved?(m.doc.Displays??[]).FirstOrDefault(p=>p.Enabled&&p.Device==c.Device)?.Name:null;
    title??=used?Title(c):T("Not used");
    if(used){
     var percent=Ui.Words($"{100-c.SafeMargin*200:0}%",13,TextMain,true);
     percent.ToolTip=T("Picture size");percent.Margin=new Thickness(16,0,0,0);
     DockPanel.SetDock(percent,Dock.Right);line.Children.Add(percent);
     if(title!=Role(c.Role)&&title!=T(Role(c.Role))){
      var role=Small(Role(c.Role),13,TextMain);DockPanel.SetDock(role,Dock.Right);line.Children.Add(role);
     }
    }
    Describe(line,title==Role(c.Role)?T(title):title,$"{screen.Width} × {screen.Height}");
   }
  }
  void Save(){
   Summary(false);
   var missing=ScreenSetup.Missing(m.doc.Displays??[],Choices.Select(c=>c.Device));if(missing.Length>0){var box=new CheckBox{Content=new TextBlock{Text=T("Disable disconnected screens")+" ("+string.Join(", ",missing.Select(p=>p.Name))+")",TextWrapping=TextWrapping.Wrap},IsChecked=retire,Foreground=TextMain,Margin=new Thickness(0,8,0,4)};box.Click+=(_,_)=>retire=box.IsChecked==true;body.Children.Add(box);}
   body.Children.Add(Note("Saving does not turn any screen on."));tools.Children.Add(Do("Back",()=>{foreach(var c in Choices.Where(c=>c.Role!=ScreenRole.NotUsed))Pattern(c);Go(2);}));
   tools.Children.Add(Primary(Do("Save layout",()=>{m.Rebase(ScreenSetup.Apply(m.doc,Choices,retire));Finished();})));
  }
  void Finished(){
   Step=4;body.Children.Clear();tools.Children.Clear();steps.Children.Clear();
   steps.Children.Add(Ui.Words("Your screens are set up",22,TextMain,true));
   Summary(true);var reminder=Note("Save the show to keep this layout.");
   reminder.Margin=new Thickness(0,16,0,4);body.Children.Add(reminder);
   var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};body.Children.Add(row);
   row.Children.Add(Primary(Do("Save the show",()=>{
    m.Save();status.Text=m.state.Text;
    if(!m.documentDirty)reminder.Visibility=Visibility.Hidden;
   })));row.Children.Add(Do("Turn on screens",()=>{m.TurnOnScreens();status.Text=m.state.Text;},"Show the live program on the saved screens"));row.Children.Add(Do("Switch to Sunday view",()=>{m.SetSundayView(true);Sheet.Close();}));tools.Children.Add(Do("Done",Sheet.Close));
  }
 }
}
