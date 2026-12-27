using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;

public partial class MainWindow{
 public NamedTimer[] TimerDefinitions=>doc.NamedTimers??[];
 void UpdateNamedTimers()=>UpdateLiveTimers();

 void NamedTimerPanel(){
  var window=TimerEditor();
  if(!verify){window.ShowDialog();return;}
#if !MAC
  window.Opacity=0;window.ShowInTaskbar=false;window.ShowActivated=false;window.Show();
  try{window.UpdateLayout();SaveWindow("named-timers.png",window);}finally{window.Close();}
#endif
 }

 // Editing changes the draft. Running clocks and their stop buttons always
 // refer to the selected saved preset, even while an invalid edit is in place.
 Window TimerEditor(){
  var root=new Grid{Margin=new Thickness(18,6,18,15)};
  root.ColumnDefinitions.Add(new(){Width=new GridLength(4,GridUnitType.Star)});
  root.ColumnDefinitions.Add(new(){Width=new GridLength(5,GridUnitType.Star)});
  var w=Dialog("Named timers",root,790,630);
  var overview=new StackPanel{Margin=new Thickness(0,0,22,0)};root.Children.Add(overview);
  var properties=new StackPanel();Grid.SetColumn(properties,1);root.Children.Add(properties);
  var list=Ui.Named(new ListBox{Height=202},"Named timers");overview.Children.Add(list);
  var empty=Label("No timers");overview.Children.Add(empty);
  var commands=new WrapPanel{Margin=new Thickness(0,10,0,4)};overview.Children.Add(commands);
  var bindings=new List<(Button Button,ActionKind Kind,int Delta)>();
  var adjust=new WrapPanel();overview.Children.Add(adjust);
  Button command(string label,ActionKind kind,int delta=0){
   var b=MiniFace(label);b.MinWidth=76;b.MinHeight=30;bindings.Add((b,kind,delta));(delta==0?commands:adjust).Children.Add(b);return b;
  }
  NamedTimer? selection=null;
  bool loading=false,dirty=false,canEdit=MayEdit&&!sundayView;
  var start=command("Start",ActionKind.StartNamedTimer);
  var pause=command("Pause",ActionKind.PauseNamedTimer);
  var resume=command("Resume",ActionKind.ResumeNamedTimer);
  var reset=command("Reset",ActionKind.ResetNamedTimer);
  var stop=command("Stop",ActionKind.StopNamedTimer);
  var less=command("−1 min",ActionKind.AdjustTimer,-60);var more=command("+1 min",ActionKind.AdjustTimer,60);
  var extend=command("+5 min",ActionKind.AdjustTimer,300);
  var all=MiniFace("Stop all timers");all.HorizontalAlignment=HorizontalAlignment.Left;overview.Children.Add(all);
  var listCells=new Dictionary<Guid,TextBlock>();

  StackPanel field(Panel parent,string label,FrameworkElement control){
   var p=new StackPanel();p.Children.Add(Label(label));p.Children.Add(Ui.Named(control,label));parent.Children.Add(p);return p;
  }
  var name=new TextBox();field(properties,"Timer name",name);
  var mode=new ComboBox{ItemsSource=new[]{T("Count down"),T("Count up"),T("Time of day")},SelectedIndex=0};
  field(properties,"Timer mode",mode);
  var seconds=new TextBox();var durationField=field(properties,"Length in seconds",seconds);
  var target=new TextBox();var targetField=field(properties,"Target time",target);
  target.ToolTip=T("Use local time from 00:00 to 23:59.");
  var over=new CheckBox{Content=T("Continue after zero"),Margin=new Thickness(0,10,0,0)};properties.Children.Add(over);
  var alerts=new Grid();properties.Children.Add(alerts);
  for(int i=0;i<2;i++)alerts.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
  var warn=new TextBox();var warnField=field(alerts,"Warn with seconds left",warn);warnField.Margin=new Thickness(0,0,10,0);
  var warnLabel=(TextBlock)warnField.Children[0];warn.ToolTip=T("Zero disables the warning.");
  static bool hex(string value)=>value.Length==7&&value[0]=='#'&&value.Skip(1).All(Uri.IsHexDigit);
  StackPanel color(Panel parent,string title,TextBox code){
   var field=new StackPanel();field.Children.Add(Label(title));parent.Children.Add(field);
   var row=new DockPanel();field.Children.Add(row);
   var tile=new Border{Width=18,Height=18,CornerRadius=new CornerRadius(2)};
   var swatch=Ui.Named(new Button{Content=tile,Width=34,Height=32,Padding=new Thickness(0),Margin=new Thickness(0,0,6,0)},T("Choose color")+"  "+T(title));
   DockPanel.SetDock(swatch,Dock.Left);row.Children.Add(swatch);row.Children.Add(Ui.Named(code,title));
   code.TextChanged+=(_,_)=>tile.Background=hex(code.Text.Trim())?Tone(code.Text.Trim()):Ui.Field;
   swatch.Click+=(_,_)=>ColorPicker.Open(swatch,hex(code.Text.Trim())?code.Text.Trim():"#FFFFFF",Resources,value=>code.Text=value,()=>{});
   return field;
  }
  var warnColor=new TextBox();var colorField=color(alerts,"Warning color",warnColor);Grid.SetColumn(colorField,1);
  var overColor=new TextBox();var overField=color(properties,"Overtime color",overColor);
  var hint=Note("");hint.Foreground=Warn;properties.Children.Add(hint);
  var actions=new WrapPanel();DraftFooter(w,properties,actions,()=>dirty);
  var save=Primary(MiniFace("Save timer"));actions.Children.Add(save);
  var discard=MiniFace("Discard");actions.Children.Add(discard);
  var add=MiniFace("New timer");actions.Children.Add(add);
  var remove=MiniFace("Remove");actions.Children.Add(remove);
  if(!canEdit){properties.IsEnabled=false;actions.Visibility=Visibility.Collapsed;}
  static Visibility visible(bool on)=>on?Visibility.Visible:Visibility.Collapsed;
  void notice(string s,bool error=true){
   hint.Text=T(s);hint.Visibility=visible(s!="");hint.Foreground=error?Warn:TextMuted;
  }
  void sync(){
   var now=DateTimeOffset.UtcNow;var clocks=engine.State.NamedTimerStates??[];
   TimerRuntime? active=null;
   foreach(var (id,value) in listCells){
    var running=clocks.FirstOrDefault(t=>t.Id==id);
    var display=running==null?T("Stopped"):running.Format(now)+(running.Running?"":"  "+T("Paused"));
    if(value.Text!=display)value.Text=display;
    value.Foreground=running?.Alert(now) is string c?ToneOr(c,"#FF6257"):running==null?TextMuted:TextMain;
    if(id==selection?.Id)active=running;
   }
   var selected=selection!=null;
   var done=active!=null&&active.Mode!=NamedTimerMode.CountUp&&!active.Overrun&&active.Value(now)<=0;
   start.Visibility=visible(selected&&(active==null||done));start.IsEnabled=!dirty;
   pause.Visibility=visible(active?.Running==true&&!done);
   resume.Visibility=visible(active?.Running==false&&!done);
   reset.Visibility=stop.Visibility=less.Visibility=more.Visibility=extend.Visibility=visible(active!=null);
   all.Visibility=visible(clocks.Length>1||engine.State.TimerDeadline!=null);
   save.IsEnabled=dirty||selection==null;discard.Visibility=visible(dirty);
   remove.Visibility=visible(selected&&active==null&&!dirty);
   add.Visibility=visible(selected&&!dirty);
  }
  void updateFields(){
   bool down=mode.SelectedIndex==0,up=mode.SelectedIndex==1;
   durationField.Visibility=visible(down);targetField.Visibility=visible(!up&&!down);
   over.Visibility=overField.Visibility=visible(!up);
   warnLabel.Text=T(up?"Warn after seconds":"Warn with seconds left");
   AutomationProperties.SetName(warn,warnLabel.Text);
   colorField.Visibility=visible(int.TryParse(warn.Text,out var limit)&&limit>0);
  }
  NamedTimer fallback=new(Guid.NewGuid(),T("Service countdown"),NamedTimerMode.Countdown);
  bool differs(NamedTimer p)=>name.Text!=p.Name||(int)p.Mode!=mode.SelectedIndex||
   (mode.SelectedIndex==0&&seconds.Text!=p.Seconds.ToString())||
   (mode.SelectedIndex==2&&target.Text!=p.TargetTime)||
   (mode.SelectedIndex!=1&&(over.IsChecked!=p.Overrun||overColor.Text!=p.OverColor))||
   warn.Text!=p.WarnSeconds.ToString()||(colorField.Visibility==Visibility.Visible&&warnColor.Text!=p.WarnColor);
  void changed(){
   if(loading)return;
   updateFields();dirty=differs(selection??fallback);notice("");sync();
  }
  bool navigate(){if(!dirty)return true;notice("Save or discard your timer changes first.");return false;}
  void select(){
   list.SelectedItem=list.Items.OfType<ListBoxItem>().FirstOrDefault(item=>item.Tag is Guid id&&id==selection?.Id);
   if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
  }
  void load(NamedTimer? p){
   loading=true;selection=p;
   fallback=new(Guid.NewGuid(),TimerDefinitions.Length==0?T("Service countdown"):T("New timer"),NamedTimerMode.Countdown);
   var source=p??fallback;
   name.Text=source.Name;mode.SelectedIndex=(int)source.Mode;seconds.Text=source.Seconds.ToString();
   target.Text=source.TargetTime;over.IsChecked=source.Overrun;warn.Text=source.WarnSeconds.ToString();
   warnColor.Text=source.WarnColor;overColor.Text=source.OverColor;select();loading=false;changed();
  }
  list.SelectionChanged+=(_,_)=>{
   if(loading||list.SelectedItem is not ListBoxItem{Tag:Guid id}||id==selection?.Id)return;
   if(navigate())load(TimerDefinitions.Single(p=>p.Id==id));
   else{loading=true;select();loading=false;}
  };
  void populate(Guid? preferred){
   loading=true;list.Items.Clear();listCells.Clear();
   foreach(var preset in TimerDefinitions){
    var row=new StackPanel{Margin=new Thickness(2,3,2,3)};
    var label=Small("",13,TextMain);label.Text=preset.Name;label.ToolTip=preset.Name;row.Children.Add(label);
    var time=Small("",12);row.Children.Add(time);listCells.Add(preset.Id,time);
    list.Items.Add(Ui.Named(new ListBoxItem{Content=row,Tag=preset.Id},preset.Name));
   }
   empty.Visibility=visible(list.Items.Count==0);list.Visibility=visible(list.Items.Count!=0);
   load(TimerDefinitions.FirstOrDefault(p=>p.Id==preferred)??TimerDefinitions.FirstOrDefault());
  }
  void run(ActionKind kind,int delta=0){
   if(kind!=ActionKind.StopAllTimers&&selection==null)return;
   if(kind==ActionKind.StartNamedTimer&&!navigate())return;
   try{engine.Execute(new CueAction(kind,Argument:selection?.Id.ToString(),Seconds:delta));sync();}
   catch(Exception ex){notice(ex.Message);}
  }
  void commit(){
   var p=selection??fallback;
   void invalid(TextBox field,string text){notice(text);field.Focus();field.SelectAll();}
   if(name.Text.Trim().Length is 0 or >80){invalid(name,"Enter a name of up to 80 characters.");return;}
   var type=(NamedTimerMode)mode.SelectedIndex;
   int length=p.Seconds;string time=p.TargetTime;
   if(type==NamedTimerMode.Countdown&&(!int.TryParse(seconds.Text,out length)||length is <1 or >86400)){invalid(seconds,"Enter 1 to 86400 seconds.");return;}
   if(type==NamedTimerMode.UntilLocalTime){
    if(!TimeSpan.TryParseExact(target.Text.Trim(),new[]{@"h\:mm",@"hh\:mm"},CultureInfo.InvariantCulture,out var value)||value>=TimeSpan.FromDays(1)){invalid(target,"Use local time from 00:00 to 23:59.");return;}
    time=value.ToString(@"hh\:mm");
   }
   if(!int.TryParse(warn.Text,out var limit)||limit is <0 or >86400){invalid(warn,"Enter 0 to 86400 seconds.");return;}
   if(limit>0&&!hex(warnColor.Text.Trim())){invalid(warnColor,"Enter a color in #RRGGBB format.");return;}
   if(type!=NamedTimerMode.CountUp&&!hex(overColor.Text.Trim())){invalid(overColor,"Enter a color in #RRGGBB format.");return;}
   var replacement=p with{Name=name.Text.Trim(),Mode=type,Seconds=length,TargetTime=time,Overrun=type!=NamedTimerMode.CountUp&&over.IsChecked==true,WarnSeconds=limit,
    WarnColor=limit>0?warnColor.Text.Trim():p.WarnColor,OverColor=type==NamedTimerMode.CountUp?p.OverColor:overColor.Text.Trim()};
   try{
    bool running=engine.State.NamedTimerStates?.Any(t=>t.Id==p.Id)==true;
    var timers=selection==null?TimerDefinitions.Append(replacement):TimerDefinitions.Select(t=>t.Id==p.Id?replacement:t);
    Rebase(doc with{NamedTimers=timers.ToArray()});populate(p.Id);
    if(running)notice("Timer edits apply on the next start.",false);
   }catch(Exception ex){notice(ex.Message);}
  }
  void removeSelection(){
   if(selection==null||dirty||engine.State.NamedTimerStates?.Any(t=>t.Id==selection.Id)==true)return;
   try{Rebase(doc with{NamedTimers=TimerDefinitions.Where(t=>t.Id!=selection.Id).ToArray()});populate(null);}
   catch(Exception ex){notice(ex.Message);}
  }
  foreach(var box in new[]{name,seconds,target,warn,warnColor,overColor})box.TextChanged+=(_,_)=>changed();
  over.Checked+=(_,_)=>changed();over.Unchecked+=(_,_)=>changed();mode.SelectionChanged+=(_,_)=>changed();
  foreach(var (button,kind,delta) in bindings)button.Click+=(_,_)=>run(kind,delta);
  all.Click+=(_,_)=>run(ActionKind.StopAllTimers);
  save.Click+=(_,_)=>commit();discard.Click+=(_,_)=>load(selection);
  add.Click+=(_,_)=>{if(navigate()){load(null);name.Focus();name.SelectAll();}};
  remove.Click+=(_,_)=>removeSelection();
  var clock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
  clock.Tick+=(_,_)=>sync();w.Loaded+=(_,_)=>clock.Start();w.Closed+=(_,_)=>clock.Stop();populate(null);return w;
 }
}
