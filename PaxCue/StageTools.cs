using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 static string[] BuiltinLayouts=>StageLayouts.Builtins;
 void RefreshLayouts(){
  var old=engine.State.StageLayout;refreshing=true;layouts.ItemsSource=StageLayouts.Names(doc);
  layouts.SelectedItem=layouts.Items.OfType<string>().FirstOrDefault(x=>x==old)??BuiltinLayouts[0];refreshing=false;
 }
 void EditVisualCue(Occurrence o){RequireEditing();if(verify?testWall:!sessionPrefs.ClassicEditor)OpenWall(o);else OpenEditMode(o);}
 /// <summary>Every stage layout as a picture. Any of them can be edited, the built-in ones included.</summary>
 internal Window? stageLayoutWindow;
 void StageDesigner()=>StageDesigner(null);
 void StageDesigner(string? open){
  RequireEditing();if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");
  var tiles=new WrapPanel();var footer=new StackPanel();var tools=new WrapPanel();
  var hint=ProductionStatus();footer.Children.Add(hint);footer.Children.Add(tools);
  var title=ProductionField(new TextBox(),"Stage layout name");
  var naming=new StackPanel{Visibility=Visibility.Collapsed};footer.Children.Add(naming);
  bool renameExisting=false;
  bool cancelName(){
   if(naming.Visibility!=Visibility.Visible)return false;
   naming.Visibility=Visibility.Collapsed;tools.Visibility=Visibility.Visible;tiles.IsEnabled=true;hint.Text="";return true;
  }
  var w=StageSheet("Stage layouts",tiles,footer,980,680,cancelName);stageLayoutWindow=w;
  var chosen=open??engine.State.StageLayout;
  if(!StageLayouts.Names(doc).Contains(chosen))chosen=BuiltinLayouts[0];
  var cards=new List<(Button Button,StackPanel Content,Surface Sample,TextBlock Marker,string Name)>();
  Button rename=null!,remove=null!,show=null!,accept=null!;
  void say(string text){hint.Text=T(text);hint.Foreground=TextMuted;}
  Button act(string text,Action run){var button=ProductionButton(text,hint,run);tools.Children.Add(button);return button;}
  string free(string name){
   var used=StageLayouts.Names(doc).ToHashSet(StringComparer.OrdinalIgnoreCase);
   for(int i=1;;i++){var candidate=i==1?name:name+" "+i;if(!used.Contains(candidate))return candidate;}
  }
  void save(string name,Scene layout){Rebase(StageLayouts.Save(doc,name,layout));chosen=name;draw();}
  void edit(string name){
   if(EditStageLayout(name,w) is not Scene made)return;
   save(name,made);say(StageLayoutUp(name)?"Saved. The stage is still showing the earlier version.":"Saved.");
  }
  void duplicate(string name){
   var copy=free(name+" "+T("copy"));
   save(copy,StageLayouts.Of(doc,name) with{Name=copy});say("Duplicated. Choose Edit to change it.");
  }
  void apply(string name){
   var before=engine.State;
   bool useDefault=before.StageLayout!=name&&!StageLayoutPending(name);
   if(!useDefault&&!StageLayoutPending(name))return;
   var prompt=T(useDefault?"Use this layout as the stage default?":"Update the stage screens using this layout?")+"\n"+name;
   if((before.StageScreens??[]).Length>0&&(useDefault||before.StageLayout==name))
    prompt+="\n"+T("Individual screen assignments keep their names and use the saved versions.");
   if(!StageConfirm(w,"Stage layouts",prompt))return;
   if(before.StageLayout!=engine.State.StageLayout||before.StageScreens!=engine.State.StageScreens)
    throw new InvalidOperationException("The stage selection changed. Check the screens and try again.");
   ShowStageLayoutAgain(name,useDefault);chosen=name;mark();say("Stage updated.");
  }
  void beginName(bool renameCurrent){
   if(renameCurrent&&(!rename.IsEnabled||StageLayoutUp(chosen)))return;
   renameExisting=renameCurrent;title.Text=renameCurrent?chosen:free(T("My stage layout"));
   StageCaption(accept,renameCurrent?"Rename":"Edit…");checkName();
   tools.Visibility=Visibility.Collapsed;naming.Visibility=Visibility.Visible;tiles.IsEnabled=false;title.Focus();title.SelectAll();
  }
  void checkName(){
   var value=title.Text.Trim();
   var duplicateName=StageLayouts.Names(doc).Any(n=>!(renameExisting&&n==chosen)&&n.Equals(value,StringComparison.OrdinalIgnoreCase));
   accept.IsEnabled=value.Length>0&&!duplicateName&&(!renameExisting||value!=chosen);
   hint.Text=duplicateName?T("Another stage layout already has that name."):"";hint.Foreground=Warn;
  }
  void commitName(){
   checkName();if(!accept.IsEnabled)return;
   var name=title.Text.Trim();
   if(renameExisting){
    if(StageLayoutUp(chosen))throw new InvalidOperationException("Switch to another stage layout before renaming or deleting this one.");
    Rebase(StageLayouts.Rename(doc,chosen,name));chosen=name;cancelName();draw();say("Renamed everywhere it is used.");
   }else{
    var editor=new VisualEditor(this,StageLayouts.Starting("Current + next") with{Name=name},true){Owner=w,Title=name};
    editor.ShowDialog();if(editor.Result is not Scene made)return;
    save(name,made);cancelName();say("Saved.");
   }
  }
  void erase(){
   bool own=!BuiltinLayouts.Contains(chosen);
   if(!remove.IsEnabled||own&&StageLayoutUp(chosen))return;
   if(!StageConfirm(w,"Stage layouts",T(own?"Delete this stage layout?":"Restore the original stage layout?")+"\n"+chosen))return;
   if(own&&StageLayoutUp(chosen))return;
   Rebase(StageLayouts.Remove(doc,chosen));if(own)chosen=BuiltinLayouts[0];
   draw();say(own?"Deleted. Undo brings it back.":"The original layout is back.");
  }
  void fit(){
   double available=tiles.ActualWidth;if(available<220)return;
   int columns=Math.Max(1,(int)(available/256));
   double width=Math.Floor(available/columns)-16;
   foreach(var card in cards){
    if(card.Content.Width==width)continue;
    card.Content.Width=card.Sample.Width=width;card.Sample.Height=Math.Round(width*9/16);
   }
  }
  void mark(){
   foreach(var card in cards){
    bool selected=card.Name==chosen,up=StageLayoutUp(card.Name);
    card.Button.Background=selected?Ui.Blue:Rail;card.Button.BorderBrush=selected?FocusBlue:Rail;
    var label=up?T(StageLayoutPending(card.Name)?"Update available":"In use"):StageLayouts.Edited(doc,card.Name)?T("Edited"):"";
    card.Marker.Text=label;card.Marker.Foreground=selected?TextMain:up?Good:TextMuted;
    AutomationProperties.SetItemStatus(card.Button,(selected?T("Selected")+" ":"")+label);
   }
   bool own=!BuiltinLayouts.Contains(chosen),active=StageLayoutUp(chosen);
   bool used=own&&StageLayouts.Uses(doc,chosen)>0;
   rename.IsEnabled=own&&!active;
   remove.IsEnabled=own?!active&&!used:StageLayouts.Edited(doc,chosen);
   StageCaption(remove,own?"Delete":"Restore original");
   show.IsEnabled=engine.State.StageLayout!=chosen||StageLayoutPending(chosen);
   StageCaption(show,StageLayoutPending(chosen)?"Update stage screens…":"Show on stage…");
   say(own&&active?"Switch to another stage layout before renaming or deleting this one.":used?"Choose another layout on linked slides and screens before deleting this one.":"");
  }
  void release(){foreach(var card in cards)card.Sample.StopRenderingTimers();cards.Clear();}
  void draw(){
   release();tiles.Children.Clear();
   foreach(var name in StageLayouts.Names(doc)){
    var sample=new Surface(true){Width=276,Height=155};sample.Preview(StageLayouts.Of(doc,name));
    var foot=new DockPanel{Margin=new Thickness(10,7,10,8)};
    var marker=Small("",11);DockPanel.SetDock(marker,Dock.Right);marker.Margin=new Thickness(6,0,0,0);foot.Children.Add(marker);
    var label=Small(name,13,TextMain);label.ToolTip=name;foot.Children.Add(label);
    var stack=new StackPanel{Width=276};stack.Children.Add(sample);stack.Children.Add(foot);
    var b=new Button{Content=stack,Padding=new Thickness(0),Margin=new Thickness(0,0,12,12),BorderThickness=new Thickness(2),Tag=name};
    AutomationProperties.SetName(b,T("Stage layout")+" "+name);
    b.Click+=(_,_)=>{chosen=name;mark();};
    b.MouseDoubleClick+=(_,e)=>{e.Handled=true;chosen=name;mark();Attempt(()=>edit(name));};
    var menu=new ContextMenu();menu.Items.Add(Item(T("Edit…"),()=>edit(name)));menu.Items.Add(Item(T("Duplicate"),()=>duplicate(name)));
    var applyLayout=Item(T(StageLayoutPending(name)?"Update stage screens…":"Show on stage…"),()=>apply(name));applyLayout.IsEnabled=engine.State.StageLayout!=name||StageLayoutPending(name);
    menu.Items.Add(applyLayout);b.ContextMenu=menu;tiles.Children.Add(b);cards.Add((b,stack,sample,marker,name));
   }
   fit();mark();
  }
  Primary(act("Edit…",()=>edit(chosen)));act("New…",()=>beginName(false));act("Duplicate",()=>duplicate(chosen));
  rename=act("Rename…",()=>beginName(true));remove=act("Delete",erase);
  show=act("Show on stage…",()=>apply(chosen));show.Margin=new Thickness(14,0,4,4);act("Close",w.Close);
  accept=Primary(ProductionButton("Edit…",hint,commitName));
  naming.Children.Add(Label("Stage layout name"));
  naming.Children.Add(ProductionLine(title,accept,Mini("Cancel",()=>cancelName())));
  title.TextChanged+=(_,_)=>checkName();
  title.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&!e.IsRepeat){e.Handled=true;if(accept.IsEnabled)accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  tiles.SizeChanged+=(_,_)=>fit();draw();
  w.Closed+=(_,_)=>{release();RefreshLayouts();stageLayoutWindow=null;};
  if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}
  else{if(open!=null)w.ContentRendered+=(_,_)=>Attempt(()=>edit(chosen));w.ShowDialog();}
 }
 Scene? EditStageLayout(string name,Window? over=null){var editor=new VisualEditor(this,StageLayouts.Of(doc,name),true){Title=name};if(over!=null)editor.Owner=over;editor.ShowDialog();return editor.Result;}
 bool StageLayoutUp(string name)=>engine.State.StageLayout==name||(engine.State.StageScreens??[]).Any(x=>x.Layout==name)||profileWindows.Any(x=>x.Value.StageLayout==name);
 Scene? SavedStageScene(string name)=>(doc.StageTemplates??[]).FirstOrDefault(t=>t.Name==name)?.Layout;
 bool StageLayoutPending(string name){
  var saved=SavedStageScene(name);var live=engine.State;
  return live.StageLayout==name&&live.StageScene!=saved||(live.StageScreens??[]).Any(x=>x.Layout==name&&x.Scene!=saved)||
   profileWindows.Any(x=>x.Value.StageLayout==name&&frozenStageScenes.GetValueOrDefault(x.Key)!=saved);
 }
 // A global SetStage resets per-screen choices. Restore them in the same engine update.
 void ShowStageLayoutAgain(string name,bool useDefault=false){
  var own=engine.State.StageScreens??[];
  var steps=new List<CueAction>();
  if(useDefault||engine.State.StageLayout==name){
   steps.Add(new(ActionKind.SetStage,Argument:name));
   steps.AddRange(own.Select(x=>new CueAction(ActionKind.SetStage,Argument:x.Layout,Screen:x.Display)));
  }else steps.AddRange(own.Where(x=>x.Layout==name).Select(x=>new CueAction(ActionKind.SetStage,Argument:name,Screen:x.Display)));
  if(steps.Count>0)engine.Execute(steps.ToArray());
  foreach(var x in profileWindows.Where(x=>x.Value.StageLayout==name).ToArray())frozenStageScenes[x.Key]=SavedStageScene(name);
  Draw();
 }
 void StageMessage()=>StageMessagePanel();
 void ThemesEditor()=>OpenThemeGallery();
}
