using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Studio.Core;

namespace PresenterStudio;
public partial class MainWindow
{
    // Only inspect exports or a library copy selected by the operator. Never
    // search a vendor profile, follow junctions or ingest account databases.
    sealed record ProSelection(string? Root, string[] Documents, string[] Media, string[] Skipped)
    {
        internal const int Maximum = 1000;
        internal const string Patterns = "*.pro;*.proBundle;*.proPlaylist;*.pro4;*.pro5;*.pro6;*.pro5x;*.pro6x;*.pro5pl;*.pro6pl;*.pro5plx;*.pro6plx";
        internal IReadOnlyDictionary<string,string>? Links { get; init; }
        public string Library(string file)
        {
            if (Root == null) return "ProPresenter imports";
            var folder = Path.GetDirectoryName(file)!;
            var group = Path.GetRelativePath(Root, folder);
            return group == "." ? new DirectoryInfo(Root).Name : group.Replace('\\','/');
        }
        static bool Safe(string path)
        {
            if (!LocalPath.Here(path) || !LocalPath.Fixed(path)) return false;
            for (string? current = path; current != null; current = Path.GetDirectoryName(current))
                if ((File.GetAttributes(current) & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) return false;
            return true;
        }
        internal void Validate(string path)
        {
            if (!Safe(path) || !File.Exists(path)) throw new IOException("File moved or is no longer local. Scan again.");
        }
        internal static ProSelection Scan(string? root, string[] files, CancellationToken token)
        {
            var docs = new List<string>();
            var media = new List<string>();
            var skipped = new List<string>();
            int seen = 0;
            long documentBytes = 0;
            void Inspect(string path, int depth)
            {
                token.ThrowIfCancellationRequested();
                if (++seen > 25000 || depth > 24) throw new InvalidDataException("Choose a smaller library folder.");
                if (!Safe(path)) { skipped.Add("Offline or linked item skipped"); return; }
                if (Directory.Exists(path))
                {
                    foreach (var child in Directory.EnumerateFileSystemEntries(path)) Inspect(child,depth+1);
                    return;
                }
                var ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext is ".pro" or ".probundle" or ".proplaylist" || OldPresentation.Handles(ext))
                {
                    if (ext is ".pro" or ".pro4" or ".pro5" or ".pro6")
                        documentBytes += new FileInfo(path).Length;
                    docs.Add(path);
                }
                else if (Workspace.LocalMedia(path)) media.Add(path);
                else skipped.Add(ext.Length is >0 and <32 ? ext : "Other files");
            }
            if (root != null)
            {
                root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
                if (Path.GetPathRoot(root)==root || !Directory.Exists(root))
                    throw new InvalidDataException("Choose a library or export folder, not an entire drive.");
                Inspect(root,0);
            }
            else foreach (string file in files.Distinct(StringComparer.OrdinalIgnoreCase)) Inspect(file,0);
            if (docs.Count > Maximum || media.Count > 5000 || documentBytes > 128_000_000)
                throw new InvalidDataException("Select smaller folders, up to 1,000 documents, 128 MB of unbundled documents and 5,000 media files per pass.");
            return new(root,docs.Order(StringComparer.OrdinalIgnoreCase).ToArray(),media.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
                skipped.GroupBy(e=>e).Select(g=>$"{g.Count()} × {g.Key}").Order().ToArray());
        }
        internal ProSelection SelectMedia(bool link)
        {
            if (!link) return this with { Media = [], Links = null };
            foreach (string file in Media) Validate(file);
            var map=Media.GroupBy(x=>Path.GetFileName(x),StringComparer.OrdinalIgnoreCase)
                .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
            return this with { Links=map };
        }
        internal Workspace Organize(Workspace next, Dictionary<Guid,string> sources, Dictionary<Guid,Guid> ids, ISet<string> notes)
        {
            var groups = (next.LibraryCollections??[]).ToList();
            foreach (var folder in sources.GroupBy(p=>p.Value,StringComparer.OrdinalIgnoreCase))
            {
                if (groups.Count>=500) { notes.Add("Collection limit reached. Remaining presentations are in the main library."); break; }
                string baseName=string.IsNullOrWhiteSpace(folder.Key)?"Imported":folder.Key.Trim(),name=baseName;
                for(int i=2;groups.Any(g=>g.Name.Equals(name,StringComparison.OrdinalIgnoreCase));i++)name=baseName+" ("+i+")";
                groups.Add(new LibraryCollection(Guid.NewGuid(),name,folder.Select(p=>ids[p.Key]).Distinct().ToArray()));
            }
            var paths=(next.MediaPaths??[]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int old=paths.Count;
            foreach (var file in Media) paths.Add(file);
            if (Media.Length>0) notes.Add($"Linked {paths.Count-old} additional media files in place. Keep their source folder available and check replacements before use.");
            return next with {LibraryCollections=groups.ToArray(), MediaPaths=paths.ToArray()};
        }
    }

    void ImportProPresenter()
    {
        if (!CanImport()) return;
        if (activeEditorMode!=null || importOperation!=null) throw new InvalidOperationException("Finish the open editor or import first.");
        var panel = new DockPanel { Margin = new Thickness(24) };
        var frame = new Border { Background = Ui.Ground, Child = panel };
        var dialog=Sheet("Import from ProPresenter",frame,740,566);
        var cancel=new CancellationTokenSource();
        bool busy=false;
        var header=new StackPanel();
        DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        header.Children.Add(Ui.Words("Bring your library into PaxCue",24,Ui.Text,true));
        header.Children.Add(Note("Choose local exports or a library copy. Include media when exporting playlists and bundles. Original files stay untouched."));
        var actions=new WrapPanel {Margin=new Thickness(0,12,0,12)};
        header.Children.Add(actions);
        var foot=new StackPanel();
        DockPanel.SetDock(foot,Dock.Bottom);panel.Children.Add(foot);
        var status=Note("Choose files or scan one folder including subfolders.");
        foot.Children.Add(status);
        var bottom=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};
        foot.Children.Add(bottom);
        var content=new StackPanel();
        var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(scroll);
        var link=new CheckBox{Content="Link loose media and match missing files by unique filename",Foreground=TextMain,Margin=new Thickness(0,10,0,8)};
        var back=Mini("Cancel",dialog.Close);
        bottom.Children.Add(back);
        ProSelection? scan=null;
        var read=Primary(MiniFace("Review import"));
        read.Click+=(_,_)=>_=Review();
        bottom.Children.Add(read);read.IsEnabled=false;
        void Intro()
        {
            content.Children.Clear();
            content.Children.Add(Heading("Presentations, playlists and bundles"));
            content.Children.Add(Note("PaxCue reads .pro, .proPlaylist and .proBundle exports, plus supported ProPresenter 4–6 files. Each source folder becomes a library collection. Matching titles stay separate."));
            content.Children.Add(Heading("Media and arrangements"));
            content.Children.Add(Note("Review slide groups, order, notes, timing and media links before use. Embedded media is extracted locally. Loose files can stay linked to your folder."));
            content.Children.Add(Heading("What stays behind"));
            content.Children.Add(Note("Accounts, licenses, purchased content entitlements, device settings, standalone themes and stage layouts do not transfer. Some effects and actions may look or work differently."));
        }
        void RefreshChoice() => read.IsEnabled=!busy&&scan!=null&&(scan.Documents.Length>0||link.IsChecked==true&&scan.Media.Length>0);
        link.Checked+=(_,_)=>RefreshChoice();link.Unchecked+=(_,_)=>RefreshChoice();
        void Working(bool value){busy=value;actions.IsEnabled=!value;link.IsEnabled=!value;RefreshChoice();}
        async Task Scan(string? folder,string[] files)
        {
            scan=null;link.IsChecked=false;Working(true);Intro();status.Text="Scanning local files…";
            try
            {
                var result=await Task.Run(()=>ProSelection.Scan(folder,files,cancel.Token));
                if (!dialog.IsVisible)return;
                scan=result;content.Children.Clear();
                content.Children.Add(Heading($"{result.Documents.Length} documents     ·     {result.Media.Length} loose media files"));
                if(result.Media.Length>0)
                {
                    content.Children.Add(link);
                    content.Children.Add(Note("Only enable this for a trusted media folder. Files with duplicate names won’t be matched automatically."));
                }
                if(result.Skipped.Length>0)content.Children.Add(Note("Not imported  ·  "+string.Join(", ",result.Skipped)));
                var list=new ListBox{Height=158,ItemsSource=result.Documents.Concat(result.Media).Select(x=>folder==null?Path.GetFileName(x):Path.GetRelativePath(folder,x)).ToArray()};
                Ui.Named(list,"Source files");content.Children.Add(list);
                scroll.ScrollToTop();
                status.Text="Review the conversion before adding anything. Screen routes and system settings stay unchanged.";
            }
            catch(Exception e){status.Text=e.Message;}
            finally{Working(false);}
        }
        async Task Review()
        {
            if (scan==null||busy)return;
            Working(true);
            try
            {
                bool include=link.IsChecked==true;
                var selection=await Task.Run(()=>scan.SelectMedia(include));
                if(!dialog.IsVisible)return;
                var before=doc;
                await ReadDocuments(selection.Documents,false,result=>{
                    if(!ReferenceEquals(doc,before)){status.Text="Your workspace changed. Review again.";return;}
                    var issues=result.Failures.Concat(result.Notes).Concat(result.Songs.SelectMany(s=>s.Warnings)).Distinct().ToArray();
                    int matches=result.ReviewTitles(before).Length;
                    int media=result.Migration?.Media.Length??0;
                    var review=new StackPanel{Margin=new Thickness(22)};
                    var window=Sheet("Review ProPresenter import",new ScrollViewer{Content=review,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},690,505);window.Owner=dialog;
                    review.Children.Add(Heading($"{result.Songs.Count} presentations    ·    {result.Songs.Sum(i=>i.Presentation.Cues.Length)} slides    ·    {result.Plans.Count} playlists"));
                    review.Children.Add(Note($"{media} loose media links. {matches} existing title matches. Imports are added as separate copies. Use Undo to revert the batch."));
                    review.Children.Add(Heading(issues.Length==0?"Check the slides after importing":$"Check before importing    ·    {result.Failures.Count} file errors"));
                    var details=new TextBox{Text=issues.Length==0?"No reader warnings. Test transitions, media and actions before going live.":string.Join(Environment.NewLine,issues),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Height=200,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                    Ui.Named(details,"Import details");review.Children.Add(details);
                    bool accept=false;
                    var add=Primary(Mini("Add to workspace",()=>{accept=true;window.Close();}));
                    add.IsEnabled=result.Songs.Count+result.Plans.Count+media>0;
                    review.Children.Add(TransferActions(Mini("Back",window.Close),add));
                    window.ShowDialog();
                    if(!accept||!dialog.IsVisible||!ReferenceEquals(doc,before)||!CanImport()){status.Text="Nothing was added.";return;}
                    busy=false;dialog.Close();
                    FinishImport(selection.Documents,result,true,false);
                },(s,_)=>status.Text=s,()=>dialog.IsVisible,selection);
            }
            catch(Exception e){status.Text=e.Message;}
            finally{Working(false);}
        }
        actions.Children.Add(Primary(Mini("Choose files…",()=>{
            var pick=new OpenFileDialog{Multiselect=true,Filter="ProPresenter exports|"+ProSelection.Patterns};
            if(pick.ShowDialog(dialog)==true)_=Scan(null,pick.FileNames);
        })));
        actions.Children.Add(Mini("Scan folder…",()=>{
            var pick=new OpenFolderDialog{Title="Select a ProPresenter library or export folder"};
            if(pick.ShowDialog(dialog)==true)_=Scan(pick.FolderName,[]);
        }));
        dialog.Closed+=(_,_)=>{cancel.Cancel();if(busy)importOperation?.Cancel();};
        Intro();
        Present(dialog);
    }
}
