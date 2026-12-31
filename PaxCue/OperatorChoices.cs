using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow
{
    ListBox ThemeChoice(StackPanel body,string initial,bool setup=false,Func<string,string>? previewLanguage=null)
    {
        var local=previewLanguage??T;
        var heading=new DockPanel();
        body.Children.Add(heading);
        var list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),
            Margin=new Thickness(-4,8,-4,0),SelectionMode=SelectionMode.Single};
        AutomationProperties.SetName(list,local("Operator theme"));
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        var slots=new FrameworkElementFactory(typeof(UniformGrid));
        slots.SetValue(UniformGrid.RowsProperty,1);
        list.ItemsPanel=new ItemsPanelTemplate(slots);
        if(!setup){
        var reset=Mini("Reset theme",()=>{list.SelectedIndex=0;((ListBoxItem)list.Items[0]).Focus();});
        reset.Margin=new Thickness(0);reset.MinHeight=30;
        reset.ToolTip=T("Select Classic. Apply preferences to keep it.");
        AutomationProperties.SetName(reset,T("Reset theme"));
        AutomationProperties.SetHelpText(reset,(string)reset.ToolTip);
        reset.BorderBrush=Ui.Edge;reset.Background=Brushes.Transparent;
        DockPanel.SetDock(reset,Dock.Right);heading.Children.Add(reset);
        }
        var title=Ui.Words("",setup?23:21,Ui.Text,true);title.Text=local("Operator theme");
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level1);
        heading.Children.Add(title);
        body.Children.Add(list);
        var summary=Note("");
        summary.FontSize=13;summary.Margin=new Thickness(0,8,0,setup?4:10);
        LiveRegions.Region(summary);body.Children.Add(summary);
        var options=new List<(ListBoxItem Item,Border Frame,TextBlock Check)>();
        foreach(string name in new[]{"Classic","Pax"})
        {
            // Both pictures come from the same locally generated, fictional
            // service through the packaged launcher. No user slide is captured.
            var image=new BitmapImage(new Uri("pack://application:,,,/PaxCue;component/Brand/"+name+"-preview.png"));
            image.Freeze();
            var preview=new Image{MaxHeight=setup?166:181,Source=image,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.HighQuality);
            preview.SizeChanged+=(_,e)=>preview.Clip=new RectangleGeometry(new Rect(e.NewSize),6,6);
            var group=new DockPanel{LastChildFill=true};
            var caption=new DockPanel{Margin=new Thickness(6,8,6,4)};
            DockPanel.SetDock(caption,Dock.Bottom);group.Children.Add(caption);
            var selected=Ui.Glyph("\uE73E",15,Ui.Sky);
            DockPanel.SetDock(selected,Dock.Right);caption.Children.Add(selected);
            caption.Children.Add(Ui.Words(name,15,Ui.Text,true));
            if(!setup&&name==OperatorAppearance.Current){
                var current=Ui.Words("In use",12,Ui.Soft);current.Margin=new Thickness(9,1,0,0);
                caption.Children.Add(current);
            }
            group.Children.Add(preview);
            var frame=new Border{CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(2),Padding=new Thickness(5),
                Background=Ui.House,Child=group};
            var item=new ListBoxItem{Content=frame,Tag=name,Padding=new Thickness(0),Margin=new Thickness(4,0,4,0),
                HorizontalContentAlignment=HorizontalAlignment.Stretch};
            AutomationProperties.SetName(item,name);
            list.Items.Add(item);options.Add((item,frame,selected));
        }
        string selectedTheme()=>list.SelectedIndex==1?"Pax":"Classic";
        void describe()
        {
            foreach(var (item,frame,check) in options)
            {
                frame.BorderBrush=item.IsSelected?Ui.Sky:Ui.Line;
                check.Visibility=item.IsSelected?Visibility.Visible:Visibility.Hidden;
                AutomationProperties.SetItemStatus(item,item.IsSelected?local("Selected"):"");
            }
            string selected=selectedTheme();
            summary.Text=setup?local("This sets the controls you see. Audience and stage content stay the same."):selected==OperatorAppearance.Current?
                T("The theme changes the controls. Audience and stage pictures stay the same."):
                string.Format(T("{0} will open next time you start PaxCue. You can finish this service and save your edits first."),selected);
            AutomationProperties.SetHelpText(list,summary.Text);
        }
        // WPF allows Ctrl+click / Ctrl+Space to deselect a single item.
        // A preference always has one explicit value, including on reset.
        int previous=-1;
        list.SelectionChanged+=(_,_)=>{
            if(list.SelectedIndex<0&&previous>=0){list.SelectedIndex=previous;return;}
            previous=list.SelectedIndex;
            describe();
        };
        list.PreviewKeyDown+=(_,e)=>{
            if(e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))return;
            int target=e.Key is Key.Left or Key.Home?0:1;
            list.SelectedIndex=target;options[target].Item.Focus();e.Handled=true;
        };
        list.SelectedIndex=initial=="Pax"?1:0;
        return list;
    }

    static string SelectedTheme(ListBox list)=>list.SelectedIndex==1?"Pax":"Classic";

    static ComboBox LanguageChoiceBox(StackPanel body,string selected,Func<string,string>? previewLanguage=null)
    {
        var local=previewLanguage??T;
        var languages=Languages();
        var language=new ComboBox{ItemsSource=languages,ItemTemplate=NamedTemplate("Name"),Width=194,
            FontSize=14,Height=34,VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,
            SelectedItem=languages.FirstOrDefault(l=>l.Id==selected)??languages[0]};
        AutomationProperties.SetName(language,local("Language"));
        var line=new DockPanel{Margin=new Thickness(0,6,0,5)};
        DockPanel.SetDock(language,Dock.Right);line.Children.Add(language);
        var label=Ui.Words("",15,Ui.Text,true);label.Text=local("Language");
        line.Children.Add(label);body.Children.Add(line);
        return language;
    }

    // This is a default location for the file picker only. A saved show, even
    // after Save As, is never relocated by choosing or clearing a folder.
    string WorkspaceDirectory()=>SessionPreferences.LocalFolder(sessionPrefs.WorkspaceFolder)&&
        Directory.Exists(sessionPrefs.WorkspaceFolder)?sessionPrefs.WorkspaceFolder!:"";

    static string? ValidateShowFolder(string value,Func<string,string>? previewLanguage=null)
    {
        var local=previewLanguage??T;
        var path=value.Trim().Trim('"');
        if(path.Length==0)return null;
        if(!SessionPreferences.LocalFolder(path)||!Directory.Exists(path))
            throw new IOException(local("Choose an existing folder on a local drive, or clear the field to use the last folder."));
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    TextBox ShowFolderPicker(StackPanel body,Window owner,string? initial,Func<string,string>? previewLanguage=null)
    {
        var local=previewLanguage??T;
        var label=Ui.Words("",15,Ui.Text,true);label.Text=local("Default show folder");body.Children.Add(label);
        var row=new DockPanel{Margin=new Thickness(0,7,0,5)};
        var field=new TextBox{Text=initial??"",FontSize=14,Padding=new Thickness(9,0,9,0),Height=36,
            VerticalContentAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap,MaxLength=32767};
        AutomationProperties.SetName(field,local("Default show folder"));
        var browse=Mini("Browse…",()=>{
            var here=field.Text.Trim().Trim('"');
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=local("Choose a show folder"),
                InitialDirectory=SessionPreferences.LocalFolder(here)&&Directory.Exists(here)?here:WorkspaceDirectory(),
                Multiselect=false,AddToRecent=false};
            if(picker.ShowDialog(owner)!=true)return;
            field.Text=picker.FolderName;field.Focus();field.CaretIndex=field.Text.Length;
        });
        browse.Height=36;browse.Padding=new Thickness(16,0,16,0);browse.Margin=new Thickness(10,0,0,0);
        browse.Content=local("Browse…");AutomationProperties.SetName(browse,local("Browse…"));
        AutomationProperties.SetHelpText(browse,local("Choose a show folder"));
        DockPanel.SetDock(browse,Dock.Right);row.Children.Add(browse);row.Children.Add(field);body.Children.Add(row);
        var hint=Note("");hint.Text=local("Open and Save As start here. Leave blank to use the last folder.");
        hint.Margin=new Thickness(0,0,0,14);body.Children.Add(hint);
        AutomationProperties.SetHelpText(field,hint.Text);
        return field;
    }
}
