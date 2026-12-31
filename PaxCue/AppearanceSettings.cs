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
    Window? settingsView;
    void SessionSettings()=>PreferencesAt("Appearance");
    void PreferencesAt(string section)
    {
        if(settingsView!=null){settingsView.Activate();return;}
        var page=new DockPanel{Margin=new Thickness(22,14,22,18)};
        var window=Sheet("Workspace preferences",page,732,616);
        window.MinWidth=536;window.MinHeight=420;
        window.Height=Math.Min(616,Math.Max(420,ActualHeight-24));
        settingsView=window;
        window.Closed+=(_,_)=>settingsView=null;
        var actions=new DockPanel{Margin=new Thickness(0,16,0,0)};
        DockPanel.SetDock(actions,Dock.Bottom);page.Children.Add(actions);
        var tabs=new TabControl();
        AutomationProperties.SetName(tabs,T("Workspace preferences"));
        page.Children.Add(tabs);
        StackPanel tab(string name)
        {
            var panel=new StackPanel{Margin=new Thickness(12,15,12,12)};
            var view=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
            var label=new TextBlock{Text=T(name=="Streaming"?"Capture settings":name),TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            var item=new TabItem{Header=label,Tag=name,FontSize=14,MinHeight=38,Content=view};
            AutomationProperties.SetName(item,label.Text);
            tabs.Items.Add(item);if(name==section)tabs.SelectedItem=item;
            return panel;
        }
        var body=tab("Appearance");
        var list=ThemeChoice(body,sessionPrefs.Theme??OperatorAppearance.Current);
        body.Children.Add(new Border{Height=1,Background=Ui.Line,Margin=new Thickness(0,0,0,8)});
        var language=LanguageChoiceBox(body,sessionPrefs.Language);
        body.Children.Add(Note("Restart PaxCue to change the language. Untranslated controls stay in English."));
        var toolbar=ToolbarChoices(tab("Toolbar"));

        var files=tab("Workspace");
        var folder=ShowFolderPicker(files,window,sessionPrefs.WorkspaceFolder);
        CheckBox option(string label,bool selected)
        {
            var box=new CheckBox{Content=T(label),IsChecked=selected,Foreground=TextMain,FontSize=14,
                Margin=new Thickness(0,7,0,6)};
            AutomationProperties.SetName(box,T(label));files.Children.Add(box);return box;
        }
        var restore=option("Reopen the last workspace at startup",sessionPrefs.RestoreLast);
        var startup=Note("Outputs, input devices, playback and automation always start off.");
        startup.Margin=new Thickness(23,0,0,4);files.Children.Add(startup);
        var showMedia=option("Show the media bin on startup",!sessionPrefs.HideMedia);
        files.Children.Add(new Border{Height=1,Background=Ui.Line,Margin=new Thickness(0,13,0,12)});
        var transport=option("Previous and Next bar",sessionPrefs.NextBar);
        var editor=option("Use the classic slide editor",sessionPrefs.ClassicEditor);
        var church=option("Hide Bible, CCLI and chord tools",sessionPrefs.HideChurchTools);
        files.Children.Add(Note("Changes to startup and Bible tools apply next time you open PaxCue."));

        var streaming=tab("Streaming");
        streaming.Children.Add(Ui.Words("Streaming encoder",21,Ui.Text,true));
        var encoder=Note(StreamingEncoderStatus());encoder.FontSize=14;
        encoder.Margin=new Thickness(0,9,0,15);LiveRegions.Region(encoder);streaming.Children.Add(encoder);
        var setup=Btn("Set up streaming",()=>{
            StreamingEncoderSettings();encoder.Text=StreamingEncoderStatus();
        });
        setup.HorizontalAlignment=HorizontalAlignment.Left;setup.MinHeight=36;
        setup.Margin=new Thickness(0);setup.Padding=new Thickness(16,0,16,0);
        AutomationProperties.SetName(setup,T("Set up streaming"));streaming.Children.Add(setup);
        var privacy=Note("Streaming uses your own copy of FFmpeg. Choose it here, then use Capture > Start streaming.");
        privacy.Margin=new Thickness(0,12,0,0);streaming.Children.Add(privacy);
        streaming.Children.Add(new Border{Height=1,Background=Ui.Line,Margin=new Thickness(0,23,0,18)});
        streaming.Children.Add(Ui.Words("Recording quality and output",18,Ui.Text,true));
        string captureSummary()=>$"{recordingTarget.Name}    ·    {captureWidth} × {captureHeight}    {captureFps} fps";
        var recording=Note(captureSummary());recording.FontSize=14;
        recording.Margin=new Thickness(0,9,0,12);streaming.Children.Add(recording);
        var quality=Btn("Recording quality…",()=>{RecordingSettings();recording.Text=captureSummary();});
        quality.HorizontalAlignment=HorizontalAlignment.Left;quality.MinHeight=36;quality.Padding=new Thickness(16,0,16,0);
        quality.Margin=new Thickness(0);quality.Background=Brushes.Transparent;quality.BorderBrush=Ui.Edge;
        quality.IsEnabled=recorder==null&&!recordingOpening&&!recordingEnding;
        if(!quality.IsEnabled)quality.ToolTip=T("Stop recording before changing settings.");
        AutomationProperties.SetName(quality,T("Recording quality…"));streaming.Children.Add(quality);
        var privateOutput=Note("Stage output may include private notes and upcoming slides.");
        privateOutput.Margin=new Thickness(0,12,0,0);streaming.Children.Add(privateOutput);
        var failure=Note("");failure.Foreground=Bad;failure.Visibility=Visibility.Collapsed;
        failure.Margin=new Thickness(0,0,12,0);failure.VerticalAlignment=VerticalAlignment.Center;
        folder.TextChanged+=(_,_)=>{failure.Visibility=Visibility.Collapsed;};
        LiveRegions.Region(failure);
        var apply=Primary(Btn("Apply",()=>{
            string? destination=sessionPrefs.WorkspaceFolder;
            // A temporarily missing disk must not block an unrelated preference change.
            if(folder.Text!=(destination??""))
            {
                try{destination=ValidateShowFolder(folder.Text);}
                catch(IOException ex){
                    tabs.SelectedIndex=2;failure.Text=ex.Message;failure.ToolTip=ex.Message;
                    failure.Visibility=Visibility.Visible;folder.Focus();return;
                }
            }
            var changed=sessionPrefs with{RestoreLast=restore.IsChecked==true,Language=((LanguageChoice)language.SelectedItem).Id,
                HideChurchTools=church.IsChecked==true,Theme=SelectedTheme(list),WorkspaceFolder=destination,
                NextBar=transport.IsChecked==true,HideMedia=showMedia.IsChecked!=true,ClassicEditor=editor.IsChecked==true};
            var custom=toolbar();
            bool move=!ToolbarProfile.SameAs(custom);
            if(move)changed=WithToolbar(changed,custom);
            // Save the choice atomically. Never apply a theme in the middle of a
            // draft, transfer, running timer or output, and never relaunch silently.
            try
            {
                if(preferenceStore==null)throw new IOException(T("The preferences folder is not available."));
                preferenceStore.Write(changed);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {
                failure.Text=T("Could not save settings. Check write access to the Preferences folder and try again.");
                failure.ToolTip=ex.Message;
                failure.Visibility=Visibility.Visible;return;
            }
            bool updateTransport=sessionPrefs.NextBar!=changed.NextBar;
            sessionPrefs=changed;
            if(updateTransport){nextBar=changed.NextBar;ShowTransport();}
            if(move)ArrangeToolbar();
            state.Text=changed.Theme==OperatorAppearance.Current?T("Preferences saved."):
                string.Format(T("{0} will open the next time you start PaxCue."),changed.Theme);
            window.Close();
        }));
        apply.Height=36;apply.Padding=new Thickness(17,0,17,0);apply.Margin=new Thickness(10,0,0,0);
        apply.IsDefault=true;AutomationProperties.SetName(apply,T("Apply"));
        AutomationProperties.SetHelpText(apply,T("Apply preferences"));
        var cancel=Btn("Cancel",window.Close);cancel.IsCancel=true;
        cancel.BorderBrush=Ui.Edge;cancel.Background=Brushes.Transparent;cancel.Height=36;cancel.Margin=new Thickness(0);
        AutomationProperties.SetName(cancel,T("Cancel"));
#if !PAX_CLASSIC
        Ui.Round(cancel);
#endif
        DockPanel.SetDock(apply,Dock.Right);actions.Children.Add(apply);
        DockPanel.SetDock(cancel,Dock.Right);actions.Children.Add(cancel);
        actions.Children.Add(failure);
        window.Loaded+=(_,_)=>{
            if(tabs.SelectedIndex==0)((ListBoxItem)list.Items[list.SelectedIndex]).Focus();
            else ((TabItem)tabs.SelectedItem).Focus();
        };
        Present(window);
    }
}
