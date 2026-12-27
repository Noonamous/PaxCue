using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;

// Both editors use the slide menu's action catalog. The draft never runs a step.
public partial class MainWindow{
 void ActionEditor(Occurrence? target,Macro? macro=null){
  RequireEditing();
  var cue=target==null?null:doc.Library.Single(p=>p.Id==target.Presentation).Cues.Single(c=>c.Id==target.CueId);
  var initial=cue?.Actions??macro?.Actions??Array.Empty<CueAction>();var steps=initial.ToList();
  var panel=new StackPanel{Margin=new Thickness(20,8,20,12)};
  var w=Dialog(cue==null?macro==null?"New macro":"Edit macro":"Slide actions and notes",panel,Math.Min(540,SystemParameters.WorkArea.Width),665);
  var hint=Small("",13,Warn);hint.MinHeight=22;hint.Margin=new Thickness(0,4,0,0);hint.TextWrapping=TextWrapping.Wrap;
  AutomationProperties.SetLiveSetting(hint,AutomationLiveSetting.Polite);
  void pair(string first,FrameworkElement left,string second,FrameworkElement right){
   var line=new Grid();line.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
   line.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
   void field(int at,string title,FrameworkElement control){
    var col=new StackPanel{Margin=new Thickness(at==1?12:0,0,0,0)};Grid.SetColumn(col,at);
    col.Children.Add(Label(title));AutomationProperties.SetName(control,T(title));col.Children.Add(control);line.Children.Add(col);
   }
   field(0,first,left);field(1,second,right);panel.Children.Add(line);
  }
  var name=new TextBox{Text=cue?.Name??macro?.Name??T("New macro"),MaxLength=cue==null?100:200};
  TextBox? set=null,notes=null,hotkey=null,seconds=null;ComboBox? transition=null;var tint=macro?.Color;
  if(cue==null){
   set=new TextBox{Text=macro?.Collection??"",MaxLength=80};
   pair("Macro name",name,"Collection (optional)",set);
   panel.Children.Add(Label("Color"));panel.Children.Add(Swatches(tint,c=>tint=c,true));
  }else{
   hotkey=new TextBox{Text=cue.Hotkey??"",MaxLength=1,ToolTip=T("Use one letter or number as the hot key.")};
   pair("Slide name",name,"Hot key",hotkey);
   notes=new TextBox{Text=cue.Notes,AcceptsReturn=true,Height=72,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   panel.Children.Add(Label("Notes for the stage"));AutomationProperties.SetName(notes,T("Notes for the stage"));panel.Children.Add(notes);
   transition=new ComboBox{ItemsSource=TransitionNames.Select(T).ToArray(),SelectedIndex=Array.IndexOf(TransitionNames,TransitionName(cue))};
   seconds=new TextBox{Text=cue.TransitionSeconds.ToString("G",CultureInfo.CurrentCulture),ToolTip=T("Enter 0 to 10 seconds for the transition.")};
   pair("Transition",transition,"Transition seconds",seconds);
  }
  // Compare the controls' initial values so line ending and locale normalization do not create a false edit.
  var before=(name.Text,set?.Text,notes?.Text,hotkey?.Text,transition?.SelectedIndex,seconds?.Text,tint);
  bool dirty()=>before!=(name.Text,set?.Text,notes?.Text,hotkey?.Text,transition?.SelectedIndex,seconds?.Text,tint)||!steps.SequenceEqual(initial);
  var header=new DockPanel{Margin=new Thickness(0,12,0,2)};panel.Children.Add(header);
  var host=new Grid();panel.Children.Add(host);
  var list=new ListBox{Height=122};AutomationProperties.SetName(list,T("Actions"));
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);host.Children.Add(list);
  var empty=Small("No actions",13);empty.HorizontalAlignment=HorizontalAlignment.Center;empty.IsHitTestVisible=false;host.Children.Add(empty);
  var tools=new WrapPanel{Margin=new Thickness(0,8,0,0)};panel.Children.Add(tools);panel.Children.Add(hint);
  var menu=new ContextMenu();Workspace? builtFor=null;
  Button plus=null!,up=null!,down=null!,remove=null!;
  void update(){
   int i=list.SelectedIndex;
   up.IsEnabled=i>0;down.IsEnabled=i>=0&&i+1<steps.Count;remove.IsEnabled=i>=0;plus.IsEnabled=steps.Count<100;
   empty.Visibility=steps.Count==0?Visibility.Visible:Visibility.Collapsed;
  }
  void select(int at,bool keyboard=false){
   list.SelectedIndex=at;update();hint.Text="";
   if(list.SelectedItem is ListBoxItem selected){
    list.ScrollIntoView(selected);
    if(keyboard){list.UpdateLayout();selected.Focus();}
   }else if(keyboard)plus.Focus();
  }
  void insert(int at,CueAction action){
   var description=T(Describe(action));
   var text=Small("",13,TextMain);text.Text=description;
   var item=new ListBoxItem{Content=text,ToolTip=description};AutomationProperties.SetName(item,description);
   list.Items.Insert(at,item);
  }
  void add(string label,CueAction[] actions){
   if(steps.Count+actions.Length>100){hint.Text=T("Use 100 actions or fewer.");return;}
   try{foreach(var action in actions)doc.ValidateAction(action);}
   catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException){hint.Text=T(ex.Message);return;}
   int at=list.SelectedIndex<0?steps.Count:list.SelectedIndex+1;
   steps.InsertRange(at,actions);foreach(var action in actions)insert(at++,action);
   select(at-1);
  }
  void move(int by,bool keyboard=false){
   int i=list.SelectedIndex,to=i+by;if(i<0||to<0||to>=steps.Count)return;
   (steps[i],steps[to])=(steps[to],steps[i]);
   var row=list.Items[i];list.Items.RemoveAt(i);list.Items.Insert(to,row);select(to,keyboard);
  }
  void drop(bool keyboard=false){
   int i=list.SelectedIndex;if(i<0)return;
   steps.RemoveAt(i);list.Items.RemoveAt(i);select(Math.Min(i,steps.Count-1),keyboard);
  }
  // Building the full menu can involve hundreds of targets. Reuse it until the workspace changes.
  void populate(){
   if(ReferenceEquals(doc,builtFor))return;
   menu.Items.Clear();foreach(var item in ActionItems(add))menu.Items.Add(item);builtFor=doc;
  }
  plus=Mini("Add action",()=>{populate();menu.PlacementTarget=plus;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;},"Add an action");
  plus.ContextMenu=menu;populate();DockPanel.SetDock(plus,Dock.Right);header.Children.Add(plus);
  var heading=Small("Actions",13,TextMain);heading.FontWeight=FontWeights.SemiBold;header.Children.Add(heading);
  up=Mini("Move up",()=>move(-1));down=Mini("Move down",()=>move(1));remove=Mini("Remove",()=>drop(),"Remove this action");
  up.ToolTip=T("Move up")+" (Alt+↑)";down.ToolTip=T("Move down")+" (Alt+↓)";remove.ToolTip=T("Remove (Delete)");
  tools.Children.Add(up);tools.Children.Add(down);tools.Children.Add(remove);
  list.SelectionChanged+=(_,_)=>update();
  list.PreviewKeyDown+=(_,e)=>{
   var key=e.Key==Key.System?e.SystemKey:e.Key;
   if(Keyboard.Modifiers==ModifierKeys.Alt&&key is Key.Up or Key.Down){e.Handled=true;if(!e.IsRepeat)move(key==Key.Up?-1:1,true);}
   else if(Keyboard.Modifiers==ModifierKeys.None&&key==Key.Delete){e.Handled=true;if(!e.IsRepeat)drop(true);}
  };
  var footer=new WrapPanel();var finish=DraftFooter(w,panel,footer,dirty);
  void save(){
   try{
    if((cue!=null||macro!=null)&&!dirty()){finish();return;}
    foreach(var action in steps)doc.ValidateAction(action);
    const string stale="This item changed elsewhere. Reopen it before saving.";
    if(cue==null){
     if(macro!=null&&!doc.Macros.Any(m=>ReferenceEquals(m,macro)))throw new InvalidDataException(stale);
     Rebase(MacroEdits.Save(doc,macro?.Name,new Macro(name.Text,steps.ToArray(),tint,set!.Text)));
    }else{
     var song=doc.Library.FirstOrDefault(p=>p.Id==target!.Presentation);
     if(song==null||!song.Cues.Any(c=>ReferenceEquals(c,cue)))throw new InvalidDataException(stale);
     if(string.IsNullOrWhiteSpace(name.Text))throw new InvalidDataException("Give the slide a name.");
     if((!double.TryParse(seconds!.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out var length)
       &&!double.TryParse(seconds.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out length))
       ||!double.IsFinite(length)||length is <0 or >10)throw new InvalidDataException("Enter 0 to 10 seconds for the transition.");
     var keyed=SlideEdits.Hotkey(song,cue.Id,hotkey!.Text);
     var pick=transition!.SelectedIndex;
     var updated=WithTransition(cue,TransitionNames[Math.Max(0,pick)]) with{Name=name.Text.Trim(),Notes=notes!.Text,Actions=steps.ToArray(),TransitionSeconds=length};
     Replace(keyed with{Cues=keyed.Cues.Select(c=>c.Id==cue.Id?updated with{Hotkey=c.Hotkey}:c).ToArray()});
    }
    finish();
   }catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException){hint.Text=T(ex.Message);}
  }
  var ok=Primary(Mini(cue==null?"Save macro":"Save slide actions",save));
  footer.Children.Add(ok);footer.Children.Add(Mini("Cancel",w.Close));
  w.KeyDown+=(_,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!e.IsRepeat)save();}};
  for(int i=0;i<steps.Count;i++)insert(i,steps[i]);
  select(steps.Count-1);
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 void PickLayers(Action<Plane> use){
  var panel=new StackPanel{Margin=new Thickness(20,12,20,12)};var w=Dialog("Clear these layers",panel,360,420);
  var boxes=new[]{(Plane.Input,"Live video"),(Plane.Media,"Media"),(Plane.Slide,"Slide"),(Plane.Announcement,"Announcements"),(Plane.Prop,"Props"),(Plane.Message,"Messages")}
   .Select(x=>{var box=new CheckBox{Content=T(x.Item2),Margin=new Thickness(0,4,0,4)};panel.Children.Add(box);return(x.Item1,box);}).ToArray();
  Plane mask()=>boxes.Where(b=>b.box.IsChecked==true).Aggregate(Plane.None,(m,b)=>m|b.Item1);
  var ok=Primary(Mini("Add action",()=>{var selected=mask();if(selected==Plane.None)return;w.Close();use(selected);}));
  ok.IsDefault=true;ok.IsEnabled=false;
  foreach(var entry in boxes){entry.box.Checked+=(_,_)=>ok.IsEnabled=true;entry.box.Unchecked+=(_,_)=>ok.IsEnabled=mask()!=Plane.None;}
  var footer=new WrapPanel{Margin=new Thickness(0,12,0,0)};footer.Children.Add(ok);footer.Children.Add(Mini("Cancel",w.Close));panel.Children.Add(footer);
  w.ShowDialog();
 }
 void LookEditor()=>OpenLookMatrix();
}
