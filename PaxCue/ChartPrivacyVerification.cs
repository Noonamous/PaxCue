using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow
{
    async Task<string> VerifyChartPrivacy()
    {
        var prior=doc;var priorId=playlist;
        int checks=0;
        void require(bool ok,string why){Must(ok,why);checks++;}
        async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();}
        static string Visible(Presentation p)=>string.Join("\n",p.Cues.SelectMany(c=>c.Visual.Elements).Select(e=>e.Value));
        static string Marks(Presentation p)=>string.Join(" ",p.Cues.SelectMany(c=>c.Visual.Elements).SelectMany(e=>e.Chords??[]).Select(m=>m.Label));
        try
        {
            const string note="turn the teal folder over", echo="carry us home", extra="wave the yellow sheet";
            var incoming=SongCharts.ReadChartText("The road home\nVerse 1\n[G]At the bend ("+note+")\nThe hills are still ("+echo+")\n[Dm]Over the water (Drums only)","The road home");
            require(incoming.Warnings.Contains(ChartAudience.Guidance),"New import needs actionable feedback");
            var p=incoming.Presentation;
            require(!Visible(p).Contains(note)&&!Visible(p).Contains(echo)&&Marks(p).Contains(note)&&Marks(p).Contains(echo),"Unapproved words only on stage");
            var show=SampleService();
            var plan=ServicePlanner.Insert(show.Playlists[0],[p],int.MaxValue);
            show=ServicePlanner.WithPlaylist(show with{Library=[..show.Library,p]},plan);
            LoadWorkspace(show,plan.Id);SetlistView();engine.Take(3);
            var start=engine.State;
            void held(string at)=>require(ReferenceEquals(start.Current,engine.State.Current)&&start.TakeSerial==engine.State.TakeSerial&&
                start.Layers.SequenceEqual(engine.State.Layers)&&start.AudienceBlack==engine.State.AudienceBlack,"Live picture moved after "+at);
            GoTo("Chart");var c=chartMode!;
            c.Open(p.Id);c.Select(0,true);await settle();
#if !MAC
            var reviewButton=Named<Button>(c.Side,T("Review lyrics"));
            require(Equals(reviewButton.Content,T("Review lyrics"))&&
                AutomationProperties.GetHelpText(reviewButton).Contains(T(ChartAudience.Guidance)),
                "Visible and spoken lyric review instructions agree");
            require(OperatorContrast(reviewButton.Foreground,reviewButton.Background)>=4.5,"Stage-only warning action has readable contrast");
#endif
            SaveWhole("chart-private.png",this);
            Press(c.Side,"Review lyrics");await settle();
            var review=c.ReviewWindow!;
            require(review!=null,"Show the part-level review action");
            foreach(string caption in new[]{"Use selected words","Cancel"})
                require(Within<Button>(review!).Any(button=>Equals(button.Content,T(caption))&&
                    AutomationProperties.GetName(button)==T(caption)),"Spoken and visible captions agree for "+caption);
            var checksShown=Within<CheckBox>(review!).ToArray();
            require(checksShown.Length==2&&checksShown.All(x=>x.IsChecked==false),"Only unclassified words, none selected by default");
            require(!Within<Button>(review!).Single(x=>AutomationProperties.GetName(x)==T("Use selected words")).IsEnabled,"Cannot approve an empty selection");
            Press(review!,"Cancel");await settle();
            require(!c.Dirty&&ReferenceEquals(c.Now,p),"Cancel preserves the imported chart");
            held("cancelling review");
            Press(c.Side,"Review lyrics");await settle();review=c.ReviewWindow!;
            Within<CheckBox>(review).Single(x=>AutomationProperties.GetName(x)=="("+echo+")").IsChecked=true;
            await settle();review.UpdateLayout();SaveWindow("review-lyrics.png",review);
            Press(review,"Use selected words");await settle();
            require(c.Dirty&&!Visible(c.Now!).Contains(echo),"Approval affects only the draft until Save");
            Press(c.Side,"Save part (Ctrl+Enter)");await settle();
            string after=Visible(c.Now!);
            require(after.Contains("("+echo+")")&&!after.Contains(note)&&!after.Contains("Drums")&&Marks(c.Now!).Contains(note),"Approval must promote exactly one phrase");
            held("saving lyric approval");
            c.LineBox!.Text+="\nAn answer (into the blue)";
            string typed=c.LineBox.Text.Replace("\r","");
            Press(c.Side,"Review lyrics");await settle();
            review=c.ReviewWindow!;
            Within<CheckBox>(review).Single(x=>AutomationProperties.GetName(x)=="(into the blue)").IsChecked=true;
            Press(review,"Use selected words");await settle();
            require(c.LineBox.Text.Replace("\r","")==typed&&c.Dirty&&Within<TextBlock>(c.Side).Any(t=>t.Text==T("1 stage-only phrase")),
                "Approving newly typed words updates the count even without a text change");
            Press(c.Side,"Cancel");await settle();
            require(!Visible(c.Now!).Contains("into the blue")&&!c.Dirty,"Cancelled approval stays discarded");
            held("cancelling an approved new phrase");
            c.LineBox!.Text+="\nNew line ("+extra+")";
            Press(c.Side,"Save part (Ctrl+Enter)");await settle();
            require(!Visible(c.Now!).Contains(extra)&&Marks(c.Now!).Contains(extra)&&Visible(c.Now!).Contains(echo),"Typing new words preserves prior approval and protects a new aside");
            held("saving an unapproved new note");
            SaveWhole("chart-reviewed.png",this);
            c.Take(0);await settle();
            var live=engine.State.Current!;
            var words=string.Join("\n",live.Cue.Visual.Elements.Select(e=>e.Value));
            require(live.Presentation==p.Id&&engine.State.TakeSerial==start.TakeSerial+1,"One deliberate take reaches the chart");
            require(words.Contains(echo)&&!words.Contains(note)&&!words.Contains(extra)&&!words.Contains("Drums"),"Live audience receives only the approved response");
            require(ChartStage.Lines(live,"Current section chart").SelectMany(l=>l.Tokens).Any(t=>t.Label.Contains(note)),"Stage receives its private note");
#if !MAC
            // Compare the actual public pixels with a control where only the
            // uncertain instruction is removed. Lyrics, approved response,
            // chords, layout and current/next identity stay fixed.
            static Scene Withheld(Scene scene)=>scene with{Elements=scene.Elements.Select(e=>
                e with{Chords=e.Chords?.Where(ch=>!ch.Label.Contains(note)).ToArray()}).ToArray()};
            static Occurrence Omit(Occurrence o)=>o with{Cue=o.Cue with{Visual=Withheld(o.Cue.Visual)}};
            var wordsOnly=engine.State;
            var originalRoom=RehearsalPixels(wordsOnly,false);
            // The default Current + next layout intentionally shows just words.
            // Exercise the built-in Show charts on the stage screen command.
            engine.Execute(new CueAction(ActionKind.SetStage,Argument:"Chart"));
            await settle();
            var sent=engine.State;
            require(sent.StageLayout=="Chart"&&sent.TakeSerial==wordsOnly.TakeSerial&&
                ReferenceEquals(sent.Current,wordsOnly.Current),"Stage selection leaves the live occurrence unchanged");
            var control=sent with{
                Current=Omit(live),Next=sent.Next==null?null:Omit(sent.Next),
                Chart=sent.Chart==null?null:sent.Chart with{Section=sent.Chart.Section.Select(Omit).ToArray()},
                Layers=sent.Layers.ToDictionary(pair=>pair.Key,pair=>Withheld(pair.Value))
            };
            require(!sent.AudienceBlack&&Words(sent.Layers[Plane.Slide]).Contains("("+echo+")")&&
                !Words(sent.Layers[Plane.Slide]).Contains(note),"Approved response is present on the active public layer");
            var publicFrame=RehearsalPixels(sent,false,"approved-audience");
            require(publicFrame.AsSpan().SequenceEqual(originalRoom),"Enabling the stage chart leaves the audience frame identical");
            var stageFrame=RehearsalPixels(sent,true,"private-stage");
            require(publicFrame.AsSpan().SequenceEqual(RehearsalPixels(control,false))&&
                publicFrame.Where((_,i)=>i%4!=3).Count(b=>b>205)>15000,
                "Removing the private phrase leaves all 1920 × 1080 active audience pixels identical");
            var stageControl=RehearsalPixels(control,true);
            int changed=0;
            for(int i=172*1920*4;i<712*1920*4;i+=4)
                if(stageFrame[i]!=stageControl[i]||stageFrame[i+1]!=stageControl[i+1]||stageFrame[i+2]!=stageControl[i+2])changed++;
            require(changed>800,"Removing the same private phrase changes the stage chart region ("+changed+" pixels)");
            System.IO.File.WriteAllText(System.IO.Path.Combine(VerificationFiles.Folder,"private-frame-check.txt"),
                $"Audience 1920 x 1080. Changed pixels after selecting Chart = 0. After removing one withheld phrase = 0. Stage chart region changed pixels = {changed}.");
#endif
            require(outputs.Count==0,"No hardware outputs opened");
            GoTo("Show");
            return $"{checks} privacy checks passed. Unknown notes stayed on stage. One approved response reached the audience on explicit take. No live changes during review or save.";
        }
        finally
        {
            chartMode?.ReviewWindow?.Close();
            if(chartMode!=null)GoTo("Show");
            LoadWorkspace(prior,priorId);
        }
    }
}
