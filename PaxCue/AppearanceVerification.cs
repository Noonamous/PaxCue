#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    static double OperatorContrast(Brush ink,Brush paper)
    {
        static double luminance(Color color){
            static double channel(double v)=>v<=0.04045?v/12.92:Math.Pow((v+0.055)/1.055,2.4);
            return .2126*channel(color.R/255d)+.7152*channel(color.G/255d)+.0722*channel(color.B/255d);
        }
        if(ink is not SolidColorBrush a||paper is not SolidColorBrush b||a.Color.A!=255||b.Color.A!=255)return 0;
        double x=luminance(a.Color)+.05,y=luminance(b.Color)+.05;
        return Math.Max(x,y)/Math.Min(x,y);
    }

    static void VerifyOperatorColors(Window window,ListBox list,Action<bool,string> check)
    {
        // Measure the active assembly's actual controls. This sample covers
        // operator text and status colors, never user-authored presentation art.
        using var report=new StreamWriter(Path.Combine(VerificationFiles.Folder,"operator-contrast.tsv"));
        report.WriteLine("Sample\tForeground\tBackground\tRatio\tMinimum");
        void sample(string name,Brush ink,Brush paper,double minimum=4.5){
            var a=((SolidColorBrush)ink).Color;var b=((SolidColorBrush)paper).Color;
            double value=OperatorContrast(ink,paper);
            report.WriteLine(FormattableString.Invariant($"{name}\t{a}\t{b}\t{value:0.00}\t{minimum:0.0}"));
            check(a.A==255&&b.A==255&&value>=minimum,"Contrast of "+name);
        }
        var apply=Named<Button>(window,T("Apply"));
        var selected=(ListBoxItem)list.SelectedItem;
        var outline=(Border)selected.Content;
        var focus=(ControlTemplate)selected.FocusVisualStyle.Setters.OfType<Setter>()
            .Single(setter=>setter.Property==Control.TemplateProperty).Value;
        var ring=(System.Windows.Shapes.Rectangle)focus.LoadContent();
        sample("Settings title",Ui.Text,window.Background);
        sample("Settings description",Ui.Soft,window.Background);
        sample("Settings error",Bad,window.Background);
        sample("Apply",apply.Foreground,apply.Background);
        sample("Selected theme",outline.BorderBrush,outline.Background,3);
        sample("Keyboard focus",ring.Stroke,window.Background,3);
        sample("Operator text",TextMain,Panel);
        sample("Secondary text",TextMuted,Panel);
        sample("Selected list row",Brushes.White,(Brush)window.FindResource("Chosen"));
        sample("Connected",Good,Ui.House);
        sample("Warning",Warn,Ui.House);
        sample("Live",Accent,Ui.House);
        sample("Failure",Bad,Ui.House);
    }

    async Task<string> VerifyAppearance()
    {
        if(!verify||activeEditorMode!=null||outputs.Count!=0)
            throw new InvalidOperationException("Appearance rehearsal requires an isolated operator.");
        var oldDoc=doc;var oldId=playlist;var oldStore=preferenceStore;var oldPrefs=sessionPrefs;
        var folder=Path.Combine(VerificationFiles.Folder,"Appearance");Directory.CreateDirectory(folder);
        var prefsPath=Path.Combine(folder,"Preferences","session.json");
        var checks=new List<string>();
        void check(bool ok,string name){
            Must(ok,name);checks.Add(name);
            File.AppendAllLines(Path.Combine(VerificationFiles.Folder,"appearance-checks.txt"),[name]);
        }
        async Task settle(){UpdateLayout();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();}
        async Task<(Window Window,ListBox List)> open(){
            bool hit=DispatchOperatorKey(Key.OemComma,ModifierKeys.Control,false,OperatorInputFocus.Navigation);
            await settle();var window=settingsView!;
            check(hit&&window!=null,"Ctrl+, opens preferences in the running desk");
            return(window!,Named<ListBox>(window!,T("Operator theme")));
        }
        string start()=>OperatorAppearance.Startup(folder,[]);
        string current=OperatorAppearance.Current;
        string other=current=="Pax"?"Classic":"Pax";
        int currentIndex=current=="Classic"?0:1;
        try{
            var store=new SessionPreferenceStore(prefsPath);
            check(start()=="Classic","Fresh profile gets Classic");
            store.Write(new SessionPreferences(RestoreLast:true,NextBar:true,HideMedia:true));
            check(start()=="Classic","A pre-theme profile keeps Classic");
            File.WriteAllText(prefsPath,"{\"Theme\":\"Unknown\"}");
            check(start()=="Classic","Unknown theme cannot load an unrecognized view");
            File.WriteAllText(prefsPath,"{broken");
            check(start()=="Classic","Unreadable appearance falls back to Classic");
            var song=SongCharts.FromText("{comment: Verse 1}\n[G]A quiet morning (turn the teal folder)\nLight through the open door","At the door");
            // Use the shipping chart layout with no wall-clock fields. This
            // lets us compare the whole live stage raster, including its footer.
            var layout=ChartStage.Starting("Chart");
            var fixedChart=new StageTemplate("Rehearsal chart",layout with{
                Elements=layout.Elements.Where(e=>e.Binding is not ("Clock" or "Timer")).ToArray()
            });
            var show=SampleService() with{StageTemplates=[fixedChart]};
            var order=ServicePlanner.Insert(show.Playlists[0],[song],int.MaxValue);
            show=ServicePlanner.WithPlaylist(show with{Library=[..show.Library,song]},order);
            LoadWorkspace(show,order.Id);SetlistView();
            int at=Array.FindIndex(engine.Sequence.ToArray(),o=>o.Presentation==song.Id);
            engine.Take(at);engine.Execute(new CueAction(ActionKind.SetStage,Argument:fixedChart.Name));
            check(ReferenceEquals(engine.State.StageScene,fixedChart.Layout),"Loaded a stage chart without a wall clock");
            OpenOutput(false,null);OpenOutput(true,null);await settle();
            var before=engine.State;var visible=outputs.Keys.ToArray();
            check(visible.Length==2&&physicalRoutes.Count==0,"Two local output windows, no hardware routes");
            check(before.Current?.Presentation==song.Id,"The test chart is live");
#if !PAX_CLASSIC
            check(DeskSignal().Label==T("Local preview")&&AutomationProperties.GetItemStatus(healthTool!)==T("Local preview"),
                "Local windows distinguished from physical or network destinations");
            foreach(var monitorWindow in visible)ToggleScreen(monitorWindow);
            check(DeskSignal().Label==T("Picture off")&&AutomationProperties.GetItemStatus(healthTool!)==T("Picture off"),
                "Switching off local pictures reports picture state immediately");
            foreach(var monitorWindow in visible)ToggleScreen(monitorWindow);
            check(engine.State.TakeSerial==before.TakeSerial&&DeskSignal().Label==T("Local preview"),"Restoring pictures did not take a cue");
            await settle();
#endif
            var cueOrder=engine.Sequence.Select(o=>o.CueId).ToArray();
            int render=0;
            byte[] snapshot(Snapshot state){
                // Re-render at identical cue age, avoiding any running transition.
                // Compare the native Pbgra32 pixels directly, before video encoding.
                var face=new Surface(false,()=>100);
                face.Draw(state);
                face.Measure(new Size(960,540));face.Arrange(new Rect(0,0,960,540));face.UpdateLayout();
                var bitmap=new RenderTargetBitmap(960,540,96,96,PixelFormats.Pbgra32);
                bitmap.Render(face);
                var bytes=new byte[960*540*4];bitmap.CopyPixels(bytes,960*4,0);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using(var output=File.Create(Path.Combine(VerificationFiles.Folder,$"appearance-audience-{render++}.png")))png.Save(output);
                face.StopRenderingTimers();return bytes;
            }
            var onScreen=outputs.Values.Single(o=>!o.IsStage);
            var stageScreen=outputs.Values.Single(o=>o.IsStage);
            int routedIndex=0;
            byte[] routedFrame(Surface target,string? fileName=null){
                target.UpdateLayout();int width=(int)target.ActualWidth,height=(int)target.ActualHeight;
                var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                image.Render(target);var data=new byte[width*height*4];image.CopyPixels(data,width*4,0);
                if(fileName==null)return data;
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
                using(var file=File.Create(Path.Combine(VerificationFiles.Folder,$"{fileName}-{routedIndex++}.png")))encoder.Save(file);
                return data;
            }
            var picture=snapshot(before);
            check(picture.Where((_,i)=>i%4!=3).Any(x=>x>200),"Visible audience words at test start");
            var silent=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","TestAssets","silent.wav"));
            media.SetVolume(0,true);var token=Guid.NewGuid();media.PlayAudio(silent,new(silent,Loop:true),token);
            check(await Until(()=>media.AudioReady&&media.AudioPlaying),"Silent local media is playing");
            await settle();
            // WPF may move a glyph from animated to static hinting after a
            // window opens. Let both real windows settle *before* taking the
            // reference. Never skip, mask or retry a comparison after opening
            // preferences. Count every pixel and keep all four captures.
            var earlyPublic=routedFrame(onScreen);
            var earlyStage=routedFrame(stageScreen);
            int stable=0;
            for(int sample=0;sample<12&&stable<3;sample++){
                await Task.Delay(110);await settle();
                var publicNow=routedFrame(onScreen);
                var stageNow=routedFrame(stageScreen);
                stable=publicNow.AsSpan().SequenceEqual(earlyPublic)&&stageNow.AsSpan().SequenceEqual(earlyStage)?stable+1:0;
                earlyPublic=publicNow;earlyStage=stageNow;
            }
            check(stable>=3,"Both live output windows settled before changing any preference");
            var routed=routedFrame(onScreen,"audience-window");
            var stagePicture=routedFrame(stageScreen,"stage-window");
            check(stagePicture.Where((_,i)=>i%4!=3).Any(x=>x>225)&&!stagePicture.AsSpan().SequenceEqual(routed),
                "Stage has a visible chart and differs from the audience");
            check(ChartStage.Lines(before.Current,"Current section chart").SelectMany(line=>line.Tokens).Any(t=>t.Label.Contains("teal folder")),
                "Private operator direction is bound on stage");
            check(!string.Join(" ",before.Layers[Plane.Slide].Elements.Select(e=>e.Value)).Contains("teal folder"),
                "Private operator direction is absent from public lyrics");
            check(routed.Where((_,i)=>i%4!=3).Any(x=>x>200),"Audience window contains visible public lyrics");
            void steady(){
                var live=engine.State;
                check(ReferenceEquals(before.Current,live.Current)&&live.TakeSerial==before.TakeSerial&&before.AudienceBlack==live.AudienceBlack&&
                    before.Layers.SequenceEqual(live.Layers)&&before.StageLayout==live.StageLayout&&ReferenceEquals(before.Chart,live.Chart),
                    "Current cue, live layers and private stage chart unchanged");
                check(cueOrder.SequenceEqual(engine.Sequence.Select(o=>o.CueId))&&ReferenceEquals(doc,show)&&playlist==order.Id,"Workspace and cue order unchanged");
                check(visible.Length==outputs.Count&&visible.All(o=>outputs.ContainsKey(o))&&physicalRoutes.Count==0,"Monitor windows retained");
                check(media.AudioToken==token&&media.AudioPlaying,"Playing media retained");
                check(snapshot(live).AsSpan().SequenceEqual(picture),"Audience pixels unchanged");
                check(routedFrame(onScreen,"audience-window").AsSpan().SequenceEqual(routed),"Running audience window is pixel-identical");
                check(routedFrame(stageScreen,"stage-window").AsSpan().SequenceEqual(stagePicture),"Running stage window is pixel-identical");
            }
            preferenceStore=store;
            sessionPrefs=new SessionPreferences(RestoreLast:true,NextBar:true,HideMedia:true,ClassicEditor:true,SetupComplete:true,Theme:current);
            store.Write(sessionPrefs);var original=File.ReadAllBytes(prefsPath);
            var (window,list)=await open();
            check(list.SelectedIndex==currentIndex&&list.Items.Count==2&&Within<Image>(list).Count(i=>i.Source!=null)==2,"Two real theme previews and the current selection");
            check(list.Items.OfType<ListBoxItem>().All(item=>
                !string.IsNullOrWhiteSpace(AutomationProperties.GetName(item))&&
                AutomationProperties.GetItemStatus(item)==(item.IsSelected?T("Selected"):"")&&
                item.Focusable&&item.FocusVisualStyle!=null),"Both choices have keyboard focus styles, names and selected status");
            foreach(string caption in new[]{"Reset theme","Cancel","Apply"})
                check(Equals(Named<Button>(window,T(caption)).Content,T(caption)),
                    "Spoken and visible captions agree for "+caption);
            var apply=Named<Button>(window,T("Apply"));
            check(apply.IsDefault&&AutomationProperties.GetHelpText(apply)==T("Apply preferences"),
                "Apply is the default action and identifies the preferences it saves");
            VerifyOperatorColors(window,list,check);
            list.SelectedIndex=-1;
            check(list.SelectedIndex==currentIndex&&list.SelectedItems.Count==1,"Deselecting a theme keeps the explicit choice");
            SaveWindow("appearance-"+current.ToLowerInvariant()+".png",window);
            list.SelectedIndex=1-currentIndex;
            Press(window,"Cancel");await settle();
            check(original.SequenceEqual(File.ReadAllBytes(prefsPath))&&settingsView==null,"Cancel leaves the preference file untouched");
            steady();

            GoTo("Chart");var chart=chartMode!;chart.Open(song.Id);chart.Select(0,true);await settle();
            var draft=chart.LineBox!;draft.Text+="\n[Dm]An unsaved line";
            check(chart.Dirty,"Editor contains a pending draft");
            var text=draft.Text;
            (window,list)=await open();
            list.SelectedIndex=1-currentIndex;window.Width=544;window.Height=448;await settle();
            SaveWindow("appearance-pending-compact.png",window);
            Press(window,"Apply");await settle();
            check(settingsView==null&&start()==other&&OperatorAppearance.Current==current,"Only the next launch changes theme");
            check(ReferenceEquals(chart,chartMode)&&chart.Dirty&&ReferenceEquals(chart.LineBox,draft)&&draft.Text==text,"Editor and typed text preserved");
            check(store.Read() is {RestoreLast:true,NextBar:true,HideMedia:true,ClassicEditor:true,SetupComplete:true},"Unrelated preferences preserved");
            steady();
            (window,list)=await open();
            check(list.SelectedIndex==1-currentIndex,"Pending preference reopens selected");
            Press(window,"Reset theme");await settle();check(list.SelectedIndex==0,"Reset selects Classic");
            Press(window,"Apply");await settle();
            check(start()=="Classic","Reset persists through the startup resolver");
            steady();

            // An unavailable preference destination must not close the form or claim success.
            preferenceStore=new SessionPreferenceStore(Path.Combine(prefsPath,"invalid.json"));
            (window,list)=await open();list.SelectedIndex=1;
            Press(window,"Apply");await settle();
            check(settingsView==window&&sessionPrefs.Theme=="Classic"&&start()=="Classic","Write failure leaves previous theme and visible dialog");
            SaveWindow("appearance-save-error.png",window);Press(window,"Cancel");
            preferenceStore=store;Press(chart.Side,"Cancel");GoTo("Show");await settle();
            var now=engine.State.TakeSerial;
            check(DispatchOperatorKey(Key.Left,ModifierKeys.None,false,OperatorInputFocus.Show)&&engine.State.TakeSerial==now+1,"Live keyboard navigation resumes");
            return $"{current}: {checks.Count} appearance checks, including two output windows, a dirty chart, silent playback, full audience and stage pixels, write failure, cancel and reset.";
        }finally{
            settingsView?.Close();
            if(chartMode!=null)GoTo("Show");
            foreach(var window in outputs.Keys.ToArray())window.Close();
            media.StopAudio();
            preferenceStore=oldStore;sessionPrefs=oldPrefs;
            LoadWorkspace(oldDoc,oldId);
        }
    }
}
#endif
