using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    sealed partial class ChartMode
    {
        internal Window? ReviewWindow {get;private set;}

        // Approval is scoped to one part, one edit and the number of occurrences
        // explicitly identified as lyrics. It is never an application preference.
        sealed class LyricDraft(string[] saved)
        {
            string[] reference=saved;
            internal Action? Reviewed { get; set; }
            internal void Accept(string[] checkedLines)=>reference=checkedLines;
            internal string[] Prepare(string text)
            {
                var rows=text.Replace("\r","").Split('\n').Select(line=>line.Trim()).ToArray();
                // First reserve the old lines, including exact repeats in a new order.
                // An inserted duplicate must not inherit the old line's permission.
                var remaining=new List<string>(reference);
                var exact=new bool[rows.Length];
                for(int i=0;i<rows.Length;i++)exact[i]=remaining.Remove(rows[i]);
                var permit=ChartAudience.ApprovedIn(remaining);
                for(int i=0;i<rows.Length;i++)
                    if(!exact[i])rows[i]=ChartAudience.Protect(rows[i],approved:permit);
                return rows;
            }
        }

        // The summary is beside the chart input, reachable before the preview. Nothing
        // in this sheet mutates a presentation, moves the playhead or takes a live cue.
        (LyricDraft Draft,Action<string[]> Refresh) ReviewControl(TextBox box,string[] before)
        {
            var draft=new LyricDraft(before);
            var area=new DockPanel{Margin=new Thickness(0,8,0,4),LastChildFill=true};
            var action=m.Mini("Review lyrics",()=>Do(()=>Review(box,draft)));
            AutomationProperties.SetName(action,T("Review lyrics"));
            action.Margin=new Thickness(10,0,0,0);
#if PAX_CLASSIC
            action.Foreground=System.Windows.Media.Brushes.White;
#else
            action.Foreground=Ui.Sky;
#endif
            action.Background=Ui.Blue;
            DockPanel.SetDock(action,Dock.Right);
            area.Children.Add(action);
            var summary=Note("");
            summary.VerticalAlignment=VerticalAlignment.Center;
            summary.Margin=new Thickness(0);
            summary.Foreground=Ui.Soft;
            area.Children.Add(summary);
            side.Children.Add(area);
            void refresh(string[] rows)
            {
                int n=rows.Sum(l=>ChartAudience.Reviewable(l).Count());
                area.Visibility=n>0?Visibility.Visible:Visibility.Collapsed;
                summary.Text=n==1?T("1 stage-only phrase"):string.Format(T("{0} stage-only phrases"),n);
                action.ToolTip=T(ChartAudience.Guidance);
                AutomationProperties.SetHelpText(action,summary.Text+". "+T(ChartAudience.Guidance));
            }
            refresh(before);
            return(draft,refresh);
        }

        void Review(TextBox box,LyricDraft draft)
        {
            if(ReviewWindow!=null||!ReferenceEquals(box,LineBox))return;
            string sourceText=box.Text;
            var rows=draft.Prepare(sourceText);
            var controls=new List<(int Line,Match Word,CheckBox Check)>();
            var pane=new DockPanel{Margin=new Thickness(24,18,24,22)};
            var head=new StackPanel();
            DockPanel.SetDock(head,Dock.Top);
            pane.Children.Add(head);
            head.Children.Add(Ui.Words("Which words should the audience see?",20,Ui.Text,true));
            var help=Note("Check only sung responses. Unchecked words stay on stage. Save the part to keep your changes.");
            help.FontSize=13;help.Margin=new Thickness(0,7,0,15);
            head.Children.Add(help);

            var window=m.Sheet("Review lyrics",pane,540,490);
            window.MinWidth=425;
            var bottom=new DockPanel{Margin=new Thickness(0,18,0,0)};
            DockPanel.SetDock(bottom,Dock.Bottom);
            pane.Children.Add(bottom);
            var apply=Primary(m.Mini("Use selected words",()=>{
                if(!ReferenceEquals(box,LineBox)||!open||box.Text!=sourceText){
                    window.Close();Say("The part changed. Review its words again.",true);return;
                }
                // Reverse offsets keep selections on the same line independent.
                foreach(var (i,word,_) in controls.Where(c=>c.Check.IsChecked==true).Reverse()){
                    var left=rows[i][..word.Index];
                    var right=rows[i][(word.Index+word.Length)..];
                    string gap=left!=""&&!char.IsWhiteSpace(left[^1])&&left[^1]!=']'?" ":"";
                    rows[i]=left+gap+word.Groups[1].Value+right;
                }
                draft.Accept(rows);
                box.Text=string.Join("\n",rows);
                // Approving a just-typed response can leave the text identical.
                // Do not depend on a TextChanged event to refresh that preview.
                draft.Reviewed?.Invoke();
                window.Close();
                box.Focus();
            }));
            AutomationProperties.SetName(apply,T("Use selected words"));
            apply.IsEnabled=false;apply.Height=34;apply.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(apply,Dock.Right);
            bottom.Children.Add(apply);
            var cancel=m.Mini("Cancel",window.Close);
            AutomationProperties.SetName(cancel,T("Cancel"));
            cancel.Margin=new Thickness(0);
            cancel.Height=34;
            DockPanel.SetDock(cancel,Dock.Right);bottom.Children.Add(cancel);
            var count=Ui.Words("",13,Ui.Soft);bottom.Children.Add(count);
            var choices=new StackPanel();
            var list=new ScrollViewer{Content=choices,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            pane.Children.Add(list);
            void update(){
                int n=controls.Count(x=>x.Check.IsChecked==true);
                count.Text=string.Format(T("{0} selected"),n);
                apply.IsEnabled=n>0;
            }
            for(int i=0;i<rows.Length;i++)
            {
                foreach(var word in ChartAudience.Reviewable(rows[i]))
                {
                    string phrase=word.Groups[1].Value;
                    var text=new StackPanel{Margin=new Thickness(6,0,8,0)};
                    text.Children.Add(new TextBlock{Text=phrase,Foreground=Ui.Text,FontSize=15,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
                    string context=string.Format(T("Line {0}"),i+1);
                    var lyric=ChartMusic.Parse(rows[i]).Text;
                    if(lyric.Length>0)context+="    "+lyric;
                    text.Children.Add(new TextBlock{Text=context,Foreground=Ui.Soft,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,0)});
                    var check=new CheckBox{Content=text,IsChecked=false,Margin=new Thickness(2,12,8,12),HorizontalContentAlignment=HorizontalAlignment.Stretch};
                    AutomationProperties.SetName(check,phrase);
                    AutomationProperties.SetHelpText(check,context);
                    controls.Add((i,word,check));
                    check.Checked+=(_,_)=>update();
                    check.Unchecked+=(_,_)=>update();
                    choices.Children.Add(new Border{Child=check,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,0,0,1)});
                }
            }
            if(controls.Count==0){Say("There are no responses to review in this part.");return;}
            update();ReviewWindow=window;
            window.Closed+=(_,_)=>ReviewWindow=null;
            window.Loaded+=(_,_)=>controls[0].Check.Focus();
            m.Present(window);
        }
    }
}
