using System.Globalization;using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 // Both galleries use the available width, without stretching the artwork out of 16:9.
 static UniformGrid PreviewShelf(double minimum,int columns){
  var shelf=new UniformGrid{Columns=columns,VerticalAlignment=VerticalAlignment.Top};
  System.Windows.Input.KeyboardNavigation.SetDirectionalNavigation(shelf,System.Windows.Input.KeyboardNavigationMode.Contained);
  shelf.SizeChanged+=(_,e)=>{
   if(!e.WidthChanged)return;
   int count=Math.Max(1,(int)(e.NewSize.Width/minimum));
   if(shelf.Columns!=count)shelf.Columns=count;
  };
  return shelf;
 }
 static Button PreviewChoice(Surface picture,string title,string name,string? credit=null){
  var body=new StackPanel();
  body.Children.Add(new DesignPreview(picture));
  var caption=Ui.Words("",14,Ui.Text,true);caption.Text=title;caption.Margin=new Thickness(5,7,5,credit==null?6:1);body.Children.Add(caption);
  if(credit!=null){var by=Ui.Words("",12,Ui.Soft);by.Text=credit;by.Margin=new Thickness(5,0,5,5);body.Children.Add(by);}
  var button=new Button{Content=body,Padding=new Thickness(2),Margin=new Thickness(0,0,10,10),Background=Ui.Clear,BorderThickness=new Thickness(2),BorderBrush=Ui.Clear,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Top,VerticalAlignment=VerticalAlignment.Top,ToolTip=title};
  AutomationProperties.SetName(button,name);return button;
 }
 static void MarkPreview(Button item,bool on){
  item.Background=on?Ui.Panel:Ui.Clear;item.BorderBrush=on?Ui.Sky:Ui.Clear;
  AutomationProperties.SetItemStatus(item,on?T("On"):T("Off"));
 }
 Window? themeWindow;
 void OpenThemeGallery(){
  if(activeEditorMode!=null)throw new InvalidOperationException("Save or cancel the current editor first.");
  if(themeWindow!=null){themeWindow.Activate();return;}
  Occurrence? current=engine.Cursor>=0&&engine.Cursor<engine.Sequence.Count?engine.Sequence[engine.Cursor]:null;var p0=Selected;if(p0!=null&&current?.Presentation!=p0.Id)current=engine.Sequence.FirstOrDefault(o=>o.Presentation==p0.Id);
  var asked=themeSlide;themeSlide=null;var slide=p0?.Cues.FirstOrDefault(c=>c.Id==asked)??p0?.Cues.FirstOrDefault(c=>c.Id==current?.CueId)??p0?.Cues.FirstOrDefault();
  var fallback=new Scene("Theme sample",[new(Guid.NewGuid(),ShapeType.Text,"Let the morning shine\nSing together",96,108,1728,864)],"#243346");
  bool usable=slide!=null&&slide.Visual.Elements.Any(e=>e.Type==ShapeType.Text&&!string.IsNullOrWhiteSpace(e.Value));var sample=usable?slide!.Visual:fallback;
  var root=new DockPanel{Margin=new Thickness(18,16,16,16)};
  var w=new Window{
   Title=T("Themes"),Owner=this,Width=Math.Min(1240,SystemParameters.WorkArea.Width),Height=Math.Min(800,SystemParameters.WorkArea.Height),
   MinWidth=820,MinHeight=520,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.Ground,Foreground=TextMain,
   FontFamily=FontFamily,FontSize=13,ShowInTaskbar=false,Resources=Resources,Content=root
  };
  WindowFrame.Dress(w);
  themeWindow=w;
  var side=new StackPanel();
  var use=new StackPanel();
  GalleryDetails(root,side,use);
  var top=new DockPanel{Margin=new Thickness(4,0,6,12)};
  DockPanel.SetDock(top,Dock.Top);
  root.Children.Add(top);
  var heading=Ui.Words("Themes",23,Ui.Text,true);
  heading.Margin=new Thickness(0,0,18,0);
  top.Children.Add(heading);
  var search=GallerySearch(w,top,"Find a theme");
  var filters=new WrapPanel{Margin=new Thickness(4,0,4,10)};
  DockPanel.SetDock(filters,Dock.Top);
  root.Children.Add(filters);
  var grid=PreviewShelf(180,4);
  var gallery=new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
  root.Children.Add(gallery);
  var preview=new Surface();
  AutomationProperties.SetName(preview,T("Theme preview"));
  side.Children.Add(new DesignPreview(preview));
  var chosen=new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,12,0,3)};side.Children.Add(chosen);
  var hint=Small("",12);hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,0,0,8);LiveRegions.Region(hint);side.Children.Add(hint);
  var where=new StackPanel();side.Children.Add(where);var adjust=new StackPanel();side.Children.Add(new Expander{Header=T("Adjust this theme"),Content=adjust,Margin=new Thickness(0,12,0,0)});
  TextBox field(string title,string v){var r=new DockPanel{Margin=new Thickness(0,4,0,0)};var l=new TextBlock{Text=T(title),TextWrapping=TextWrapping.Wrap,Width=130,VerticalAlignment=VerticalAlignment.Center,Foreground=TextMuted};DockPanel.SetDock(l,Dock.Left);r.Children.Add(l);var b=new TextBox{Text=v};System.Windows.Automation.AutomationProperties.SetName(b,title);
   if(title is "Background" or "Background blends to" or "Text color" or "Text blends to" or "Outline color" or "Shadow color")ThemeSwatch(r,b,title,Resources);
   r.Children.Add(b);adjust.Children.Add(r);return b;}
  var name=field("Theme name","");var bg=field("Background","#000000");var gradientBg=field("Background blends to","");var fg=field("Text color","#FFFFFF");var gradient=field("Text blends to","");var font=field("Font","Segoe UI");var size=field("Font size","104");
  var align=new ComboBox{ItemsSource=new[]{"Left","Center","Right"},SelectedIndex=1};AutomationProperties.SetName(align,"Alignment");
  var alignment=new DockPanel{Margin=new Thickness(0,4,0,0)};var alignmentLabel=Ui.Words("Align",12,TextMuted);alignmentLabel.Width=130;alignment.Children.Add(alignmentLabel);alignment.Children.Add(align);adjust.Children.Add(alignment);
  var flags=new WrapPanel();adjust.Children.Add(flags);CheckBox flag(string t){var c=new CheckBox{Content=T(t),Foreground=TextMain,Margin=new Thickness(0,8,12,4)};flags.Children.Add(c);return c;}var bold=flag("Bold");var italic=flag("Italic");var applyBg=flag("Change the background too");
  var stroke=field("Outline color","");var width=field("Outline width","0");var shadow=field("Shadow color","");var offset=field("Shadow X, Y","0, 0");var soft=field("Shadow softness","0");
  Decoration extra=new();ThemeSlide[] designs=[];var designList=new ListBox{MinHeight=54,MaxHeight=130,DisplayMemberPath="Name"};System.Windows.Automation.AutomationProperties.SetName(designList,"Slide layouts in this theme");BackgroundEffect? extraBackground=null;bool filling=false;string category="All";Theme? selection=null;var tiles=new List<(Button Tile,Theme Look)>();var surfaces=new List<Surface>();
  static string text(double n)=>n.ToString(CultureInfo.InvariantCulture);static string? optional(string t)=>string.IsNullOrWhiteSpace(t)?null:t.Trim();
  Theme read(){double num(string s)=>double.Parse(s,CultureInfo.InvariantCulture);var o=offset.Text.Split(',').Select(num).ToArray();if(o.Length!=2)throw new InvalidDataException("Enter the shadow as X, Y.");
   foreach(var v in new[]{bg.Text,fg.Text,gradient.Text,stroke.Text,shadow.Text}.Where(s=>!string.IsNullOrWhiteSpace(s)))if(new BrushConverter().ConvertFromString(v) is not Brush)throw new InvalidDataException("Enter a color name or #RRGGBB.");
   var d=extra with{OutlineColor=optional(stroke.Text),OutlineWidth=num(width.Text),ShadowColor=optional(shadow.Text),ShadowX=o[0],ShadowY=o[1],ShadowSoftness=num(soft.Text)};
   var end=optional(gradientBg.Text);BackgroundEffect? effect=end==null?extraBackground?.Living!=null?extraBackground with{EndColor=null,Motion=BackgroundMotion.Static}:extraBackground?.Vignette>0?new BackgroundEffect(Vignette:extraBackground.Vignette):null:(extraBackground??new BackgroundEffect(Angle:90)) with{EndColor=end};
   if(!d.Valid||effect is {Valid:false}||string.IsNullOrWhiteSpace(name.Text)||num(size.Text)<=0||num(size.Text)>500)throw new InvalidDataException("One of these theme values is out of range.");
   return new(name.Text.Trim(),bg.Text,font.Text,fg.Text,num(size.Text),(string?)align.SelectedItem??"Center",bold.IsChecked==true,italic.IsChecked==true,optional(gradient.Text),d,applyBg.IsChecked==true,effect,designs.Length==0?null:designs);
  }
  void render(){if(filling)return;try{var t=read();preview.Preview(ThemeLayouts.Apply(sample,t,(designList.SelectedItem as ThemeSlide)?.Name));hint.Text=usable?"":slide==null?"Select a presentation to apply a theme.":"Sample text";chosen.Text=t.Name;chosen.ToolTip=t.Name;}catch(Exception e){hint.Text=e.Message;}}
  void show(Theme t){
   filling=true;designs=t.Slides??[];designList.ItemsSource=designs;name.Text=t.Name;bg.Text=t.Background;fg.Text=t.Color;font.Text=t.Font;size.Text=text(t.Size);align.SelectedItem=t.Align;bold.IsChecked=t.Bold;italic.IsChecked=t.Italic;gradient.Text=t.GradientEnd??"";gradientBg.Text=t.BackgroundEffect?.EndColor??"";applyBg.IsChecked=t.ApplyBackground;extra=t.Decoration??new();extraBackground=t.BackgroundEffect;stroke.Text=extra.OutlineColor??"";width.Text=text(extra.OutlineWidth);shadow.Text=extra.ShadowColor??"";offset.Text=text(extra.ShadowX)+", "+text(extra.ShadowY);soft.Text=text(extra.ShadowSoftness);filling=false;render();
   selection=t;foreach(var (tile,look) in tiles)MarkPreview(tile,ReferenceEquals(look,t));
  }
  void fill(){
   foreach(var old in surfaces)old.StopRenderingTimers();grid.Children.Clear();tiles.Clear();surfaces.Clear();gallery.ScrollToTop();var saved=doc.Themes??[];
   var list=saved.Select(t=>("Saved",t)).Concat(ThemeCatalog.All.Where(x=>!saved.Any(t=>string.Equals(t.Name,x.Look.Name,StringComparison.OrdinalIgnoreCase))).Select(x=>(x.Category,x.Look))).Where(x=>(category=="All"||x.Item1==category)&&GalleryMatch(search,x.Item2.Name,T(x.Item1),x.Item2.Font)).ToArray();
   foreach(var (group,look) in list){
    var surface=new Surface();surface.Preview(ThemeLayouts.Apply(look.ApplyBackground?fallback:fallback with{Background="#5A6B70"},look));surfaces.Add(surface);
    var tile=PreviewChoice(surface,look.Name,"Theme "+look.Name);tile.ToolTip=look.Name+" ("+group+")";
    tile.Click+=(_,_)=>show(look);MarkPreview(tile,ReferenceEquals(look,selection));
    tiles.Add((tile,look));grid.Children.Add(tile);
   }
   if(list.Length==0)grid.Children.Add(search.Text.Trim().Length>0?NoGalleryResults(search):new TextBlock{Text=T("Adjust a theme and choose Save theme."),TextWrapping=TextWrapping.Wrap,Foreground=TextMuted,Margin=new Thickness(4,16,0,0)});
  }
  void filterButton(Button choice,bool on){
   choice.Background=on?Ui.Blue:Ui.Clear;choice.BorderBrush=Ui.Clear;choice.MinHeight=30;choice.Foreground=on?Ui.Text:Ui.Soft;
   AutomationProperties.SetItemStatus(choice,on?T("On"):T("Off"));
  }
  foreach(var c in new[]{"All","Saved"}.Concat(ThemeCatalog.All.Select(x=>x.Category).Distinct())){
   Button pick=null!;
   pick=Mini(c,()=>{category=c;foreach(var button in filters.Children.OfType<Button>())filterButton(button,button==pick);fill();});
   filterButton(pick,c==category);filters.Children.Add(pick);
  }
  Theme[] kept(Theme t)=>(doc.Themes??[]).Where(x=>!string.Equals(x.Name,t.Name,StringComparison.OrdinalIgnoreCase)).Append(t).ToArray();
  void apply(int scope){try{
   var t=read();var p=doc.Library.FirstOrDefault(x=>x.Id==p0?.Id)??throw new InvalidOperationException("That presentation is no longer in the library.");if(slide==null||p.Cues.All(c=>c.Id!=slide.Id))throw new InvalidOperationException("That slide was removed. Close this window and choose another.");
   var ids=scope==0?[slide.Id]:scope==1?p.Groups.First(g=>g.CueIds.Contains(slide.Id)).CueIds:p.Cues.Select(c=>c.Id).ToArray();bool builtIn=ThemeCatalog.All.Any(x=>x.Look.Name==t.Name);
   Rebase(doc with{Library=doc.Library.Select(x=>x.Id==p.Id?SlideEdits.Style(p,ids,t,(designList.SelectedItem as ThemeSlide)?.Name):x).ToArray(),Themes=builtIn?doc.Themes:kept(t),Looks=builtIn?doc.Looks:LooksWith(t)});state.Text=$"{t.Name} applied to {(ids.Length==1?"1 slide":ids.Length+" slides")} in {p.Title}. The live screen changes when you next take a slide.";w.Close();
  }catch(Exception e){hint.Text=e.Message;}}
  if(slide!=null){
   var presentation=Primary(Mini("Apply to presentation",()=>apply(2)));presentation.MinHeight=36;presentation.Margin=new Thickness(0,0,0,7);use.Children.Add(presentation);
   var narrower=new UniformGrid{Rows=1,Margin=new Thickness(-3,0,-3,6)};
   narrower.Children.Add(Mini("Apply to this slide",()=>apply(0)));
   if(p0!.Groups.Any(g=>g.CueIds.Contains(slide.Id)))narrower.Children.Add(Mini("Apply to this group",()=>apply(1)));
   foreach(Button action in narrower.Children){
    action.Margin=new Thickness(3,0,3,0);
    if(action.Content is string text_)action.Content=new TextBlock{Text=text_,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
   }
   use.Children.Add(narrower);
  }
  var row=new WrapPanel{Margin=new Thickness(0,6,0,0)};where.Children.Add(row);
  row.Children.Add(Mini("Save theme",()=>{try{var t=read();Rebase(doc with{Themes=kept(t),Looks=LooksWith(t)});selection=t;fill();hint.Text=t.Name+" saved in this workspace.";}catch(Exception e){hint.Text=e.Message;}}));
  if(slide!=null)row.Children.Add(Mini("Start from this slide's look",()=>{if(SlideEdits.LookOf(slide.Visual,slide.Name+" style") is Theme t)show(t);else hint.Text="This slide has no text to copy from.";}));
  var layoutPanel=new StackPanel{Margin=new Thickness(0,6,0,0)};designList.ToolTip="Layouts match slides by the number of text boxes. Text fills each box in order.";layoutPanel.Children.Add(designList);var layoutRow=new WrapPanel{Margin=new Thickness(0,6,0,0)};layoutPanel.Children.Add(layoutRow);side.Children.Add(new Expander{Header=T("Slide layouts"),Content=layoutPanel,Margin=new Thickness(0,10,0,0)});
  void keepDesigns(ThemeSlide[] next,string? pick){designs=next;designList.ItemsSource=next;designList.SelectedItem=next.FirstOrDefault(x=>x.Name==pick);render();hint.Text="Save the theme to keep its slide layouts.";}
  string unused(string start){for(int i=1;;i++){var n=i==1?start:start+" "+i;if(designs.All(x=>x.Name!=n))return n;}}
  layoutRow.Children.Add(Mini("Add this slide",()=>{var n=Prompt("Name this slide layout",unused(slide?.Name??"Words"));if(string.IsNullOrWhiteSpace(n))return;n=unused(n.Trim());keepDesigns([..designs,new(n,sample with{Elements=ObjectGroups.Copy(sample.Elements)})],n);},"Add the chosen slide as a layout"));
  layoutRow.Children.Add(Mini("Edit…",()=>{if(designList.SelectedItem is not ThemeSlide d)throw new InvalidOperationException("Choose a slide layout first.");var editor=new VisualEditor(this,d.Visual);editor.ShowDialog();if(editor.Result is Scene s)keepDesigns(designs.Select(x=>x.Name==d.Name?x with{Visual=s}:x).ToArray(),d.Name);},"Edit this slide layout"));
  layoutRow.Children.Add(Mini("Remove",()=>{if(designList.SelectedItem is ThemeSlide d)keepDesigns(designs.Where(x=>x.Name!=d.Name).ToArray(),null);},"Remove this slide layout"));designList.SelectionChanged+=(_,_)=>render();
  foreach(var box in new[]{name,bg,gradientBg,fg,font,size,gradient,stroke,width,shadow,offset,soft})box.TextChanged+=(_,_)=>render();align.SelectionChanged+=(_,_)=>render();foreach(var c in new[]{bold,italic,applyBg})c.Click+=(_,_)=>render();
  w.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&System.Windows.Input.Keyboard.FocusedElement is not ComboBox{IsDropDownOpen:true}){w.Close();e.Handled=true;}else if(e.Key is Key.F8 or Key.F9)e.Handled=DispatchOperatorKey(e.Key,System.Windows.Input.Keyboard.Modifiers,e.IsRepeat,OperatorInputFocus.Editing);};
  w.Closed+=(_,_)=>{themeWindow=null;preview.StopRenderingTimers();foreach(var x in surfaces)x.StopRenderingTimers();};
  search.TextChanged+=(_,_)=>fill();
  fill();show(tiles[0].Look);if(verify){w.Opacity=0;w.ShowActivated=false;}w.Show();if(verify){w.UpdateLayout();SaveVisual("themes.png",root);}
 }
}
