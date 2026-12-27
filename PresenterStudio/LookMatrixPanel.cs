using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 void OpenLookMatrix(){
  var displays=(doc.Displays??[]).Where(d=>!d.Stage).ToArray();bool routed=displays.Length>0;
  var panel=new StackPanel{Margin=new Thickness(20,12,20,18)};
  var w=Dialog("Audience looks / layer routing",panel,Math.Min(routed?1120:760,SystemParameters.WorkArea.Width),680);
  if(w.Content is ScrollViewer page)page.Background=Ui.Ground;
  var presets=ProductionField(new ComboBox{ItemsSource=doc.Looks,ItemTemplate=NamedTemplate("Name")},"Look preset");
  var name=new TextBox{Text="Custom look"};var fade=new TextBox{Text="0.6"};
  var create=ProductionField(new Button{Content=T("New look")},"New look");
  panel.Children.Add(Label("Look preset"));panel.Children.Add(ProductionLine(presets,create));
  panel.Children.Add(ProductionPair("Name",name,"Transition seconds",fade,140));
  var layers=new[]{Plane.Input,Plane.Media,Plane.Slide,Plane.Announcement,Plane.Prop,Plane.Message};
  var matrix=new Grid{Margin=new Thickness(0,16,0,6),MinWidth=routed?965:660};
  matrix.ColumnDefinitions.Add(new(){Width=new GridLength(145)});
  matrix.ColumnDefinitions.Add(new(){Width=new GridLength(routed?76:0)});
  foreach(var layer in layers)matrix.ColumnDefinitions.Add(new(){Width=new GridLength(layer==Plane.Announcement?1.6:1,GridUnitType.Star)});
  for(int i=0;i<2;i++)matrix.ColumnDefinitions.Add(new(){Width=new GridLength(routed?132:0)});
  panel.Children.Add(new ScrollViewer{Content=matrix,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false});
  void place(UIElement e,int row,int col){Grid.SetRow(e,row);Grid.SetColumn(e,col);matrix.Children.Add(e);}
  matrix.RowDefinitions.Add(new(){Height=GridLength.Auto});
  void heading(string title,int col,string? help=null){
   var label=Ui.Words(title,12,TextMuted,true);label.TextWrapping=TextWrapping.Wrap;label.ToolTip=T(help??title);
   label.Margin=new Thickness(0,0,6,5);if(col>0)label.TextAlignment=TextAlignment.Center;place(label,0,col);
  }
  heading("Audience",0);
  if(routed){
   heading("Own layers",1,"Choose separate layers for this screen.");
   heading("Theme",layers.Length+2,"Change the design of the same words on this screen.");
   heading("Mask",layers.Length+3,"Only the part inside the mask stays visible.");
  }
  for(int i=0;i<layers.Length;i++)heading(layers[i].ToString(),i+2);
  CheckBox make(string row,string layer)=>ProductionField(new CheckBox{
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
   Margin=new Thickness(0),MinHeight=30,Foreground=TextMain
  },row+", "+T(layer));
  matrix.RowDefinitions.Add(new(){MinHeight=40,Height=GridLength.Auto});
  var standard=Ui.Words("Default layers",13,TextMain,true);standard.TextWrapping=TextWrapping.Wrap;place(standard,1,0);
  var baseline=layers.Select(p=>make(T("Default layers"),p.ToString())).ToArray();for(int i=0;i<layers.Length;i++)place(baseline[i],1,i+2);
  var rows=new List<(DisplayProfile Display,CheckBox Override,CheckBox[] Layers,ComboBox Theme,ComboBox Mask)>();ComboBox choice(string name,object[] items){var c=new ComboBox{ItemsSource=items,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0,Margin=new Thickness(4,2,0,2)};System.Windows.Automation.AutomationProperties.SetName(c,name);return c;}
  // A look keeps its own copy of a theme or mask, so one that was since deleted still shows here.
  object[] themes(Look? l)=>[new NoChoice("As designed"),..(doc.Themes??[]).Concat((l?.Routes??[]).Select(r=>r.Theme).OfType<Theme>()).DistinctBy(t=>t.Name)];object[] masks(Look? l)=>[new NoChoice("None"),..(doc.Masks??[]).Concat((l?.Routes??[]).Select(r=>r.Mask).OfType<StageTemplate>()).DistinctBy(t=>t.Name)];
  foreach(var display in displays){
   int r=matrix.RowDefinitions.Count;matrix.RowDefinitions.Add(new(){Height=GridLength.Auto,MinHeight=42});
   var label=Small("",13,TextMain);label.Text=display.Name;label.ToolTip=display.Name;place(label,r,0);
   var mod=make(display.Name,"Own layers");place(mod,r,1);
   var boxes=layers.Select(p=>make(display.Name,p.ToString())).ToArray();
   for(int i=0;i<layers.Length;i++){
    int at=i;place(boxes[i],r,i+2);
    void sync(){if(mod.IsChecked!=true)boxes[at].IsChecked=baseline[at].IsChecked;}
    baseline[i].Checked+=(_,_)=>sync();baseline[i].Unchecked+=(_,_)=>sync();
   }
   var dress=choice("Theme on "+display.Name,themes(null));var cover=choice("Mask on "+display.Name,masks(null));
   place(dress,r,layers.Length+2);place(cover,r,layers.Length+3);rows.Add((display,mod,boxes,dress,cover));
   mod.Checked+=(_,_)=>{foreach(var box in boxes)box.IsEnabled=true;};
   mod.Unchecked+=(_,_)=>{check(boxes,mask(baseline));foreach(var box in boxes)box.IsEnabled=false;};
  }
  if(!routed)panel.Children.Add(Note("Set up an audience screen to customize its layers, theme or mask."));
  string? editing=null;var hint=ProductionStatus();panel.Children.Add(hint);
  Plane mask(CheckBox[] boxes){Plane m=Plane.None;for(int i=0;i<layers.Length;i++)if(boxes[i].IsChecked==true)m|=layers[i];return m;}
  void check(CheckBox[] boxes,Plane m){for(int i=0;i<layers.Length;i++)boxes[i].IsChecked=(m&layers[i])!=0;}
  Look read()=>new(name.Text.Trim(),mask(baseline),double.Parse(fade.Text,CultureInfo.InvariantCulture),rows.Where(r=>r.Override.IsChecked==true||r.Theme.SelectedIndex>0||r.Mask.SelectedIndex>0).Select(r=>new LookRoute(r.Display.Id,r.Override.IsChecked==true?mask(r.Layers):mask(baseline),r.Theme.SelectedItem as Theme,r.Mask.SelectedItem as StageTemplate)).ToArray());
  void show(Look p){editing=p.Name;name.Text=p.Name;fade.Text=p.TransitionSeconds.ToString(CultureInfo.InvariantCulture);check(baseline,p.Planes);foreach(var r in rows){var own=(p.Routes??[]).FirstOrDefault(q=>q.DisplayId==r.Display.Id);bool layered=own!=null&&(own.Planes!=p.Planes||own.Theme==null&&own.Mask==null);r.Override.IsChecked=layered;check(r.Layers,own?.Planes??p.Planes);foreach(var b in r.Layers)b.IsEnabled=layered;r.Theme.ItemsSource=themes(p);r.Theme.SelectedItem=r.Theme.Items.OfType<Theme>().FirstOrDefault(t=>t.Name==own?.Theme?.Name)??r.Theme.Items[0];r.Mask.ItemsSource=masks(p);r.Mask.SelectedItem=r.Mask.Items.OfType<StageTemplate>().FirstOrDefault(t=>t.Name==own?.Mask?.Name)??r.Mask.Items[0];}hint.Foreground=TextMuted;hint.Text=T("Save the draft, then take the look to update live outputs.");}
  presets.SelectionChanged+=(_,_)=>{if(presets.SelectedItem is Look p)show(p);};
  create.Click+=(_,_)=>{show(new Look("Custom look",Plane.All,.6));editing=null;presets.SelectedIndex=-1;name.Focus();name.SelectAll();};
  var save=Primary(Mini("Save look (draft)",()=>{
   try{
    var p=read();if(string.IsNullOrWhiteSpace(p.Name))throw new InvalidOperationException("Choose a name.");
    if(editing!=null&&editing!=p.Name)throw new InvalidOperationException("Choose New look before changing its name. Existing cues keep their look.");
    Rebase(doc with{Looks=doc.Looks.Where(x=>x.Name!=p.Name).Append(p).ToArray()});w.Close();
   }catch(Exception e){hint.Text=T(e.Message);hint.Foreground=Warn;}
  }));
  panel.Children.Add(ProductionActions(Mini("Screen masks…",()=>{w.Close();MaskPanel();}),Mini("Cancel",w.Close),save));
  var current=doc.Looks.FirstOrDefault(l=>l.Name==engine.State.Look)??doc.Looks[0];presets.SelectedItem=current;if(verify){w.Opacity=0;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();if(w.Content is FrameworkElement root)SaveVisual("look-matrix.png",root);w.Close();}else w.ShowDialog();
 }
}
