#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // Invoked in a fresh process with --verify --design-desk. No device, socket, public
    // output or private session is needed. All files live in the opaque rehearsal folder.
    async Task<string> RunDesignRehearsal()
    {
        var folder=VerificationFiles.Folder;
        var report=new List<string>();
        var checks=0;
        using var evidence=new StreamWriter(Path.Combine(folder,"service-checks.txt")){AutoFlush=true};
        void Check(bool condition,string what)
        {
            checks++;
            evidence.WriteLine((condition?"PASS  ":"FAIL  ")+what);
            if(!condition)throw new InvalidOperationException("Design rehearsal failed. "+what);
        }
        void Safe(string where)
        {
            Check(outputs.Count==0&&destinations.Count==0&&physicalRoutes.Count==0&&!deviceRouter.Armed&&
                !calendarArmed&&!autoFollow.Armed&&!mtcChase&&recorder==null&&liveStream==null&&ndi==null&&
                !audioInput.Running&&media.VideoCount==0&&!media.AudioPlaying,"External outputs, playback, capture and automation off during "+where);
        }
        async Task Settle(int pause=60)
        {
            UpdateLayout();
            await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            if(pause>0)await Task.Delay(pause);
            UpdateLayout();
        }
        async Task SizeDesk(int width,int height)
        {
            bool Ready()=>Math.Abs(ActualWidth-width)<2&&Math.Abs(ActualHeight-height)<2;
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            Width=width;Height=height;
            await Settle(120);
            while(!Ready()&&elapsed.ElapsedMilliseconds<4000)await Settle(55);
            Check(Ready(),$"Requested desktop {width} x {height}, observed {ActualWidth:0.#} x {ActualHeight:0.#}");
        }
        async Task Shot(string name,Window? window=null)
        {
            await Settle(135);
            SaveWhole(name+".png",window);
            var w=window??this;
            report.Add($"{name}\t{w.ActualWidth:0}\t{w.ActualHeight:0}\t{engine.State.TakeSerial}\t{engine.Cursor+1}\t{engine.State.AudienceBlack}\t{outputs.Count}");
            Safe(name);
        }
        bool Keypress(Key key,OperatorInputFocus focus=OperatorInputFocus.Show,bool repeat=false)=>
            DispatchOperatorKey(key,ModifierKeys.None,repeat,focus);
        void Click(Button button)
        {
            Check(button.Shown()&&button.IsEnabled,"Visible control "+AutomationProperties.GetName(button));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
        }
        async Task Arrange(bool open)
        {
            if(orderBar!.Shown()!=open)Click(arrangeButton!);
            await Settle();
            Check(orderBar!.Shown()==open,open?"Arrangement expanded":"Arrangement collapsed");
        }
        void SelectEntry(Guid entry)
        {
            setList.SelectedItem=setList.Items.OfType<SetRow>().Single(x=>x.Entry.Id==entry);
            setList.ScrollIntoView(setList.SelectedItem);
        }
        void Marked(int at)
        {
            Check(engine.Cursor==at&&litCard==cueCards[at]&&litCard!.Realized&&
                cueCards.Count(c=>c.BorderBrush==Accent)==1,"Exactly one live mark at slide "+(at+1));
            var card=(CueCard)cueCards[at];
            var next=(CueCard)cueCards[at+1];
            Check(card.Status?.Invoke()==T("Live")&&next.Status?.Invoke()==T("Next"),"Screen reader current and next states");
            var viewport=cueScroll!.TransformToAncestor(Host).TransformBounds(new Rect(cueScroll.RenderSize));
            var bounds=card.TransformToAncestor(Host).TransformBounds(new Rect(card.RenderSize));
            viewport.Inflate(2,2);
            Check(viewport.Contains(bounds)&&bounds.Width>=120&&bounds.Height>=70,$"Live slide visible {bounds} within {viewport}");
        }

        Check(verify&&folder!=AppContext.BaseDirectory&&savedWorkspace==null&&activeEditorMode==null,
            "Isolated fixture, fresh --evidence-id and no personal workspace");
        Safe("startup");
        var generated=DesignService(folder);
        var file=Path.Combine(folder,"Sunday gathering.presenter.json");
        var saved=WorkspaceFiles.SaveAs(file,generated,null,true);
        var opened=WorkspaceFiles.Open(file);
        Check(opened.Hash==saved.Hash&&opened.Document.Pictures?.Length==3,"Standalone fixture reopened with all three embedded backgrounds");
        evidence.WriteLine("SHOW  "+saved.Hash);
        var plan=opened.Document.Playlists[0];
        var entry=plan.Entries[2];
        LoadWorkspace(opened.Document,plan.Id);
        savedWorkspace=opened;cleanDocument=doc;RefreshDocumentTitle();
        ShowPlaylistDetail();
        PickView(0);
        await Settle(); // Let first-render preferences settle before choosing a transport layout.
        if(mediaVisible)ToggleMedia();
        SetNextBar(true);
        await SizeDesk(1520,900);
        Check(transportBar!.Shown()&&!mediaVisible,"Visible transport and a full-height slide desk");
        var service=engine.Sequence.ToArray();
        var start=Array.FindIndex(service,x=>x.Entry==entry.Id);
        Check(engine.State.AudienceBlack&&engine.State.Current==null&&engine.State.TakeSerial==0&&
            engine.State.Layers.Count==0&&start==3,"Opening the saved service leaves the room in standby");
        await Shot("standby");
        Check(Keypress(Key.PageDown)&&engine.Cursor==0,"First clicker press selects the opening slide");
        long serial=engine.State.TakeSerial;
        Check(Keypress(Key.PageDown,repeat:true)&&engine.State.TakeSerial==serial,"Held clicker does not repeat");
        Press(Host,"Take the next slide");
        Check(engine.Cursor==1&&engine.State.TakeSerial==serial+1,"The Next button advances exactly once");
        SelectEntry(entry.Id);
        Check(engine.Cursor==1,"Selecting another presentation only scrolls the service");
        await Settle();
        ((CueCard)cueCards[start]).ActivateFromKeyboard(ModifierKeys.None,false);
        await Settle();
        Check(engine.Cursor==start&&engine.State.StageLayout=="Chart"&&engine.State.Chart?.Section.Length==2,
            "Keyboard take of the imported song selects the stage chart");
        Check(Keypress(Key.Right)&&engine.Cursor==start+1,"Right advances inside the verse");
        await Arrange(true);ShowSlide(start+1);await Settle();Marked(start+1);
        Check(engine.State.Current?.Section=="Verse 1"&&engine.State.Next?.Section=="Chorus"&&
            engine.State.Current.Color==SongText.Color("Verse 1")&&engine.State.Next.Color==SongText.Color("Chorus"),
            "The live verse and next chorus retain their original, different group colors");
        await Shot("arrangement-transition");RecordArrangementColors("arrangement-transition",this);
        var transition=engine.State;
        SelectSong(entry.PresentationId);GroupEditor();await Settle();
        var parts=arrangementWindow??throw new InvalidOperationException("The arrangement editor did not open.");
        Press(parts,"2. Chorus");await Shot("arrangement-editor",parts);
        RecordArrangementColors("arrangement-editor",parts);
        Press(parts,"Cancel");await Settle();
        Check(arrangementWindow==null&&ReferenceEquals(doc,cleanDocument)&&ReferenceEquals(transition,engine.State),
            "Selecting a chorus in the arrangement editor and cancelling preserves the live verse");
        Check(Keypress(Key.Left)&&engine.Cursor==start,"Left returns to its first slide");
        var held=engine.State;
        void Held(string action)=>Check(ReferenceEquals(held.Current,engine.State.Current)&&
            held.TakeSerial==engine.State.TakeSerial&&held.Layers.SequenceEqual(engine.State.Layers)&&
            held.Chart==engine.State.Chart,"Live occurrence and layers held while "+action);
        Check(!Keypress(Key.Right,OperatorInputFocus.Editing)&&engine.Cursor==start,"Editing focus blocks cue navigation");
        await Arrange(true);
        foreach(var (width,height) in new[]{(1520,900),(1366,768),(1060,640),(1920,1080)})
        {
            await SizeDesk(width,height);
            ShowSlide(start);
            await Settle();
            Marked(start);Held("resizing");
            await Shot("desk-"+width);
        }
#if !PAX_CLASSIC
        // Effective work areas with Windows scaling, after reserving a taskbar.
        // Exercise real rendered controls, not just minimum-width arithmetic.
        foreach(var work in new[]{new Rect(0,0,1092,566),new Rect(0,26,960,500)})
        {
            var bounds=OperatorBounds(work,1440,860);
            Check(work.Contains(bounds),"Desk fits its operator work area");
            MinHeight=work.Height;MinWidth=Math.Min(1060,work.Width);
            await SizeDesk((int)work.Width,(int)work.Height);
            ShowSlide(start);await Settle();Marked(start);Held("fitting a short work area");
            foreach(var button in new[]{stepForward!,blackButton!,healthTool!,railCommands.Single(b=>AutomationProperties.GetAcceleratorKey(b)=="Ctrl+,")})
            {
                var box=button.TransformToAncestor(this).TransformBounds(new Rect(button.RenderSize));
                Check(box.X>=-1&&box.Y>=0&&box.Right<=ActualWidth+1&&box.Bottom<=ActualHeight+1&&box.Width>24&&box.Height>=24,
                    $"Visible {AutomationProperties.GetName(button)} at {work.Width} x {work.Height}");
            }
            await Shot("scaled-"+work.Width);
        }
        MinHeight=640;MinWidth=1060;
#endif
        await SizeDesk(1520,900);
#if !PAX_CLASSIC
        Check(Host.LayoutTransform.Value.IsIdentity,"Ordinary sizes return to native scale");
#endif
        await Arrange(false);ShowSlide(start);await Shot("desk");
        SetNextBar(false);await Shot("desk-without-transport");
        Check(!transportBar!.Shown(),"The transport can be hidden");
        SetNextBar(true);await Settle();ShowSlide(start);
        previewSelect!.SelectedIndex=1;await Shot("stage-preview");
        Check(stagePreview.Shown()&&engine.State.StageLayout=="Chart","Private stage preview selected");
        previewSelect.SelectedIndex=0;
        Held("switching monitor previews");
        RehearsalFrames(held,Check);
        await Arrange(true);

        SetSundayView(true);await Settle();ShowSlide(start);await Shot("sunday");
        await SizeDesk(1060,640);ShowSlide(start);await Shot("sunday-compact");
        Check(Keypress(Key.F8,OperatorInputFocus.Editing)&&engine.State.AudienceBlack&&litCard==null,
            "F8 blacks out and removes the live marker");
        Check(Keypress(Key.F8,OperatorInputFocus.Editing,true)&&engine.State.AudienceBlack,"Held F8 cannot bring the audience back");
        await Shot("blackout");
        Check(Keypress(Key.F8,OperatorInputFocus.Editing)&&!engine.State.AudienceBlack,"Second F8 press restores the rehearsal");
        Held("testing volunteer blackout");
        SetSundayView(false);
        await SizeDesk(1520,900);
        SelectEntry(entry.Id);
        await Settle();

        GoTo("Chart");
        chartMode!.Open(entry.PresentationId,entry.Id);
        await Shot("chart");
        Check(chartMode.Order(chartMode.Now!).Length==6,"StageChart retains all six visits");
        await SizeDesk(1060,640);await Shot("chart-compact");
#if !PAX_CLASSIC
        var chartSelector=Named<Button>(Host,T("Find a song (Ctrl+F)"));
        Check(chartSelector.Shown()&&Within<TextBlock>(chartSelector).Any(t=>t.Text==chartMode.Now!.Title&&t.ActualWidth>20)&&
            AutomationProperties.GetHelpText(chartSelector).Contains(chartMode.Now!.Title),"Compact chart names the song being edited beside its controls");
#endif
        GoTo("Show");
        await SizeDesk(1520,900);
        Held("opening the chart");
        OpenWall(engine.Sequence[start]);await Shot("edit");
        wall!.Open(engine.Sequence[start].CueId);await Shot("edit-slide");
#if !PAX_CLASSIC
        Check(advanceKey!.Visibility==Visibility.Collapsed&&stepForward!.IsEnabled&&
            AutomationProperties.GetHelpText(stepForward)==T("Advance the service and keep this draft open.")&&
            !Keypress(Key.Right)&&!Keypress(Key.PageDown),"Editor keeps its keys and shows a manual take without a shortcut hint");
#endif
        wall.Cancel();
#if !PAX_CLASSIC
        Check(advanceKey.Visibility==Visibility.Visible,"Returning to Show restores the Next shortcut hint");
#endif
        OpenEditMode(engine.Sequence[start]);await Shot("classic");CloseMode();
        OpenPlanner();planner!.Select(entry.Id);await Shot("plan");CloseMode();
        OpenLibraryManager();libraryManager!.Select(entry.PresentationId);await Shot("library");CloseMode();
        BiblePanel();await Shot("bible");CloseMode();
        Held("opening editors, planning, library and Bible");
        LivingPanel(engine.Sequence[start]);await Shot("living",livingWindow);livingWindow!.Close();
        Held("browsing living backgrounds");
        serviceFilter.Text="Saturday";await Shot("no-results");
        Press(emptyService!,"Clear filter");await Settle();
        Check(serviceFilter.Text.Length==0,"Empty service filter can be reset");
        Held("filtering the service");

        // Exercise the real import and thumbnail path inside an unsaved draft. The portable
        // review file and its revision continue to carry only embedded, path-free scenery.
        var mediaFolder=Directory.CreateDirectory(Path.Combine(folder,"Media")).FullName;
        var pictures=generated.Backgrounds!.Select(design=>{
            var picture=LivingPictures.For([design]).Single();
            var path=Path.Combine(mediaFolder,design.Name+".jpg");
            File.WriteAllBytes(path,Convert.FromBase64String(picture.Data));
            return path;
        }).ToArray();
        ImportMediaPaths(pictures);
        if(!mediaVisible)ToggleMedia();
        await Settle();ShowSlide(start);await Shot("media");
        Check(mediaList.Items.Count==3&&pictures.All(path=>MediaThumb(path)!=null),"All three media thumbnails loaded");
        Held("importing stills into the media bin");
        ToggleMedia();UndoDraft();await Settle();
        Check(!LibraryPaths().Any(),"Undo returned the draft to an embedded-only media library");
        Held("undoing the media import");

        SelectEntry(entry.Id);await Arrange(true);
        var sourceOrder=stripModel!.Order.ToArray();
        var retained=engine.State;
        Click(orderRemove[0]);await Settle();
        Check(engine.BetweenGroups&&engine.Cursor<0&&heldInfo.Shown()&&litCard==null,"Removing the current visit holds the output and shows a warning");
        Held("removing the current visit");
        await Shot("held");
        var revision=Path.Combine(folder,"Short service.presenter.json");
        WorkspaceFiles.SaveAs(revision,doc,saved,true);
        var shortened=WorkspaceFiles.Open(revision).Document;
        var sequence=Rundown.Expand(shortened,shortened.Playlists[0]);
        Check((shortened.MediaPaths?.Length??0)==0&&sequence.Length==service.Length-2&&sequence[start].Section=="Chorus"&&
            sequence[start].CueId==service[start+2].CueId&&WorkspaceFiles.Hash(file)==saved.Hash,
            "A separately saved order retained the exact surviving chorus and did not overwrite the original");
        Check(ReferenceEquals(engine.State,retained),"Saving an order never retransmits a cue");
        UndoDraft();await Settle();
        Check(engine.Cursor==start&&stripModel!.Order.SequenceEqual(sourceOrder),"Undo restored all six visits and the live marker");
        RedoDraft();await Settle();
        Check(engine.BetweenGroups&&Keypress(Key.PageDown)&&engine.State.Current?.CueId==sequence[start].CueId,
            "Advancing after the gap takes the exact surviving chorus");
        LoadWorkspace(opened.Document,plan.Id);SetlistView();
        ManualTake(0);
        for(int i=0;i<service.Length;i++)
        {
            if(i>0)Check(Keypress(Key.PageDown),"Clicker advance "+(i+1));
            var at=engine.State.Current!;
            Check(engine.Cursor==i&&CuePointer.From(at)==CuePointer.From(service[i]),
                $"Exact occurrence {i+1} of {service.Length}, {at.Title}, {at.Section}");
            if(at.Key!="")
                Check(!Words(at.Cue.Visual).Contains('[')&&ChartStage.Lines(at,"Current section chart").Any(l=>l.Tokens.Length>0),
                    "Only the stage gets chord markings on slide "+(i+1));
            if(i%4==0)await Settle(0);
        }
        Safe("the complete service");
#if !PAX_CLASSIC
        // End the run with a deliberate service change while editing. Keep the
        // captured service, comparison files and earlier held-take assertions intact.
        ManualTake(start);await Settle();
        OpenWall(engine.Sequence[start]);wall!.Open(engine.Sequence[start].CueId);await Settle();
        var originalPanel=activeEditorMode;
        var liveSerial=engine.State.TakeSerial;
        Click(stepForward!);await Settle();
        Check(originalPanel!=null&&ReferenceEquals(activeEditorMode,originalPanel)&&
            engine.Cursor==start+1&&engine.State.TakeSerial==liveSerial+1,"A manual Next advances once and leaves the current draft open");
        Click(stepBack!);await Settle();
        Check(ReferenceEquals(activeEditorMode,originalPanel)&&engine.Cursor==start&&
            engine.State.TakeSerial==liveSerial+2,"Previous returns to the exact cue without leaving the editor");
        wall.Cancel();
#endif
        Check(Keypress(Key.F9)&&!engine.State.Layers.ContainsKey(Plane.Slide),"Clear slide removes the public words");
        Check(Keypress(Key.F10)&&!calendarArmed&&!autoFollow.Armed,"Stop automation remains available");
        Check(WorkspaceFiles.Hash(file)==saved.Hash,"The original review file stayed byte-identical");
        File.WriteAllLines(Path.Combine(folder,"captures.tsv"),new[]{"View\tWidth\tHeight\tTake\tSlide\tBlackout\tOutputs"}.Concat(report));
        return $"{checks} checks passed. Walked {service.Length} exact cue occurrences, including repeated chart sections. "+
            $"{report.Count} native WPF captures plus separate audience and stage renders. External outputs remained off.";
    }

    static byte[] RehearsalPixels(Snapshot state,bool stage,string? name=null)
    {
        const int width=1920,height=1080;
        var panel=new Surface(stage,()=>12);
        try
        {
            panel.Draw(state);
            panel.Measure(new Size(width,height));
            panel.Arrange(new Rect(0,0,width,height));
            panel.UpdateLayout();
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(panel);
            if(name!=null)
            {
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using var file=File.Create(Path.Combine(VerificationFiles.Folder,name+".png"));
                png.Save(file);
            }
            var pixels=new byte[width*height*4];
            image.CopyPixels(pixels,width*4,0);
            return pixels;
        }
        finally{panel.StopRenderingTimers();}
    }

    static void RehearsalFrames(Snapshot snapshot,Action<bool,string> check)
    {
        // Use a fixed render time for a meaningful pixel equality check on moving imagery.
        // The control render has the same words but no chords, private notes or stage messages.
        static Scene Public(Scene scene)=>scene with{Elements=scene.Elements.Select(e=>e with{Chords=null}).ToArray()};
        static Occurrence Clear(Occurrence o)=>o with{Cue=o.Cue with{Visual=Public(o.Cue.Visual),Notes=""}};
        var without=snapshot with{
            Current=Clear(snapshot.Current!),Next=Clear(snapshot.Next!),
            Chart=snapshot.Chart! with{Section=snapshot.Chart.Section.Select(Clear).ToArray()},
            Layers=snapshot.Layers.ToDictionary(p=>p.Key,p=>Public(p.Value)),StageMessage=""
        };
        var room=RehearsalPixels(snapshot,false,"audience");
        var stand=RehearsalPixels(snapshot,true,"stage");
        check(room.AsSpan().SequenceEqual(RehearsalPixels(without,false)),"Removing private chord marks leaves the audience pixel-identical");
        check(room.Where((_,i)=>i%4==0).Count(b=>b>210)>20000,"Audience frame includes bright, readable content");
        var plain=RehearsalPixels(without,true);
        // Exclude the footer clock and the song order. Only the chart region can satisfy this test.
        int different=0;
        for(int i=172*1920*4;i<712*1920*4;i+=4)
            if(stand[i]!=plain[i]||stand[i+1]!=plain[i+1]||stand[i+2]!=plain[i+2])different++;
        check(different>3000,"Stage chart responds to the same marks in "+different+" pixels");
        check(Words(snapshot.Layers[Plane.Slide])=="Before the bells ring out\nBefore the morning rush"&&
            ChartStage.Plain(snapshot,"Current section chart").Contains("[D/F#]"),"Sung words and stage-only chord positions survived the import");
    }
}
#endif
