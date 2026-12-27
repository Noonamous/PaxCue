using System.IO;
using System.Threading;
using System.Windows;
using Studio.Core;

namespace PresenterStudio;
public static partial class FeatureTests
{
    internal static void VerifyReaders(Action<bool,string> need)
    {
        Native(need);
        OldNative(need);
    }
}

public partial class MainWindow
{
    async Task<string> VerifyMigration()
    {
        int checks=0;
        void Need(bool ok,string what)
        {
            if(!ok)throw new InvalidDataException("Migration check failed. "+what);
            checks++;
        }
        var original=doc;
        var live=engine.State;
        var demo=Workspace.Demo();
        var dir=Path.Combine(VerificationFiles.Folder,"Exports");
        var songs=Directory.CreateDirectory(Path.Combine(dir,"Library","Weekend")).FullName;
        var bytes=NativeExport.Write(demo.Library[0]).Bytes;
        for(int i=0;i<52;i++)File.WriteAllBytes(Path.Combine(songs,$"Demo-{i}.pro"),bytes);
        NativePlaylist.Write(NativePlaylist.Prepare(demo,[demo.Playlists[0].Id]),Path.Combine(dir,"Service.proPlaylist"));
        NativeBundle.Write(NativeBundle.Prepare([demo.Library[1]]),Path.Combine(dir,"Extra.proBundle"));
        File.WriteAllText(Path.Combine(dir,"Broken.pro"),"bad");
        File.WriteAllText(Path.Combine(dir,"Ignored.proTheme"),"test");
        File.WriteAllBytes(Path.Combine(dir,"Still.png"),Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIW2NgYGD4DwABBAEAHnOcQAAAAABJRU5ErkJggg=="));
        var plan=ProSelection.Scan(dir,[],default);
        Need(plan.Documents.Length==55&&plan.Media.Length==1&&plan.Skipped.Length==1,"inventory");
        Need(plan.SelectMedia(false).Media.Length==0,"loose files require opt in");
        plan=plan.SelectMedia(true);
        bool stopped=false;
        try{ProSelection.Scan(dir,[],new CancellationToken(true));}catch(OperationCanceledException){stopped=true;}
        Need(stopped,"cancel");
        bool verified=false;
        string issue="";
        await ReadDocuments(plan.Documents,false,read=>{
            Need(read.Failures.Count==1&&read.Songs.Count==55&&read.Plans.Count==1,
                $"counts {read.Failures.Count} errors {read.Songs.Count} songs {read.Plans.Count} plans");
            Need(read.Songs[0].Presentation.Cues.Length>0,"editable cues");
            FinishImport(plan.Documents,read,true,false);
            verified=true;
        },(s,_)=>issue=s,null,plan);
        Need(verified,issue);
        Need(doc.Library.Length==original.Library.Length+55&&doc.Playlists.Length==original.Playlists.Length+1,"additive import");
        Need(doc.LibraryCollections!.Any(g=>g.Name=="Library/Weekend"&&g.Presentations.Length==52),"folder collection");
        Need(doc.MediaPaths!.Contains(plan.Media.Single()),"linked media");
        Need(engine.State.Current==live.Current&&engine.State.TakeSerial==live.TakeSerial&&outputs.Count==0,"held output");
        Need(File.ReadAllBytes(Path.Combine(songs,"Demo-0.pro")).SequenceEqual(bytes),"source preserved");
        UndoDraft();
        Need(doc.Library.Length==original.Library.Length&&doc.Playlists.Length==original.Playlists.Length,"undo");
        FeatureTests.VerifyReaders(Need);
        ImportProPresenter();
        var window=OwnedWindows.OfType<Window>().Single(w=>w.Title=="Import from ProPresenter");
        SaveVisual("setup-import.png",(FrameworkElement)window.Content);
        window.Close();
        return $"Migration passed {checks} assertions. 52 loose presentations, bundle, playlist, loose media, bad file, folder preservation, undo and reader regressions.";
    }
}
