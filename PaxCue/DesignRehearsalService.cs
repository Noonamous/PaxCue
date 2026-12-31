#if !MAC
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // All words and artwork in this fictional show were made for this check. There is no
    // reference to media on the developer's computer, no network and no scheduled playback.
    const string RidgeSource="""
        {title: First light}
        {writer: Northbank}
        {key: G}
        {tempo: 84}
        {time: 4/4}
        {comment: Verse 1}
        [G]Before the [Cadd9]bells ring out
        [Em7]Before the [D/F#]morning rush
        [G]The hill is [Cadd9]still blue
        [Em7]The house is [D]hushed
        {comment: Chorus}
        [Cadd9]Here in the [G]quiet
        [D]Open our [Em7]hearts
        [Cadd9]Stay beside [G]us
        [D]Where morning [G]starts
        {comment: Verse 2}
        [G]Across the [Cadd9]water
        [Em7]One window [D/F#]shines
        [G]A neighbor [Cadd9]waves
        [Em7]We raise the [D]blinds
        {comment: Chorus}
        {comment: Bridge}
        [Em7]A wider [Cadd9]table
        [G]A place to [D]rest
        [Em7]A second [Cadd9]cup
        [G]For one more [D]guest
        {comment: Chorus}
        """;

    static BackgroundEffect RehearsalBackground(LivingDesign scene)=>new(Living:new(scene,LivingMood.AsMade));

    static Presentation RehearsalTitle(string title,string group,LivingDesign scene,params (string Heading,string? Detail)[] pages)
    {
        Cue Page((string Heading,string? Detail) item)
        {
            var text=new List<Element>
            {
                new(Guid.NewGuid(),ShapeType.Text,item.Heading,118,item.Detail==null?283:234,1684,310,
                    Size:151,Font:"Georgia",Decoration:new(Tracking:-2))
            };
            if(item.Detail!=null)
                text.Add(new(Guid.NewGuid(),ShapeType.Text,item.Detail,118,524,1684,104,"#F0F2F5",68,
                    Font:"Segoe UI Semibold"));
            return new(Guid.NewGuid(),item.Heading,new Scene(item.Heading,text.ToArray(),scene.Top,
                RehearsalBackground(scene)),[new(ActionKind.SetStage,Argument:"Current + next")]);
        }
        var slides=pages.Select(Page).ToArray();
        return new(Guid.NewGuid(),title,slides,[new(Guid.NewGuid(),group,"#7791AA",slides.Select(c=>c.Id).ToArray())],
            [],Tags:[group]);
    }

    static Presentation RehearsalSong(Presentation song,LivingDesign verse,LivingDesign chorus,LivingDesign bridge)
    {
        // Preserve the importer’s original palette. Verse, chorus and bridge must remain
        // identifiable while the independent Live and Next indicators move through them.
        var groups=song.Groups;
        Cue Style(Cue c)
        {
            var group=groups.Single(g=>g.CueIds.Contains(c.Id));
            var background=group.Name switch{"Chorus"=>chorus,"Bridge"=>bridge,_=>verse};
            return c with{
                Visual=c.Visual with{
                    Elements=c.Visual.Elements.Select(t=>t with{
                        X=95,Y=203,W=1730,H=535,Size=133,Font="Segoe UI Semibold",
                        Decoration=new(ShadowColor:"#85060D1A",ShadowX:0,ShadowY:4,ShadowSoftness:8,Tracking:-1)
                    }).ToArray(),
                    Background=background.Top,BackgroundEffect=RehearsalBackground(background)
                },
                Actions=[new(ActionKind.SetStage,Argument:"Chart")],
                Notes=group.CueIds[0]!=c.Id?"":group.Name switch{
                    "Verse 1"=>"Wait for the vocal before advancing.",
                    "Bridge"=>"Watch for a longer pause here.",
                    _=>""
                }
            };
        }
        return song with{
            Groups=groups,Cues=song.Cues.Select(Style).ToArray(),Tags=["Worship"],
            Arrangements=song.Arrangements.Select(a=>a with{Name="Sunday"}).ToArray()
        };
    }

    // The importer assigns fresh identifiers at each open. Renumber only this generated
    // workspace in traversal order so different builds can rehearse a byte-identical show.
    sealed class RehearsalIds : JsonConverter<Guid>
    {
        readonly Dictionary<Guid,Guid> assigned=new(){{Guid.Empty,Guid.Empty}};
        public override Guid Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)=>reader.GetGuid();
        public override void Write(Utf8JsonWriter writer,Guid value,JsonSerializerOptions options)
        {
            if(!assigned.TryGetValue(value,out var id))
                assigned[value]=id=new Guid(assigned.Count,0x4E42,0x47CA,0x84,0x6C,0x69,0x67,0x68,0x74,0x30,0x31);
            writer.WriteStringValue(id);
        }
    }

    static Workspace DesignService(string directory)
    {
        // Round-trip the real Stage Chart format through the same import dispatcher as the file picker.
        var source=SongCharts.FromText(RidgeSource,"First light",2);
        var order=source.Arrangements.Single().GroupIds;
        var chartFile=Path.Combine(directory,"First light.stagechart");
        File.WriteAllBytes(chartFile,StageChartStudio.Write("Sunday gathering",[(source,order,"")]));
        var imported=ReadImports([chartFile],chartMode:true);
        Must(imported.Songs.Count==1&&imported.Failures.Count==0,"Stage Chart import "+string.Join(", ",imported.Failures));
        var song=imported.Songs.Single().Presentation;
        Must(song.Groups.Length==4&&song.Cues.Length==8&&song.Arrangements.Single().GroupIds.Length==6,
            "four sections became eight lyric slides with three uses of the chorus");
        var blue=RehearsalScenery.Make("Blue hour",0);
        var dawn=RehearsalScenery.Make("Daybreak",1);
        var pine=RehearsalScenery.Make("Pine shore",2);
        var overhead=RehearsalSong(song,blue,dawn,pine);
        var response=SongCharts.FromText("""
            {title: The long table}
            {writer: Northbank}
            {key: D}
            {tempo: 68}
            {time: 6/8}
            {comment: Verse}
            [D]We borrowed the [G]chairs
            [Bm]We set out the [A]bread
            [D]A coat on the [G]rail
            [Bm]A blessing [A]said
            {comment: Chorus}
            [G]Long is the [D]table
            [A]Wide is the [Bm]door
            [G]Draw up a [D]chair
            [A]There is room for [D]more
            {comment: Chorus}
            ""","The long table",2);
        Presentation[] library=[
            RehearsalTitle("Welcome","Arrival",blue,("Good morning","Sunday at Northbank")),
            RehearsalTitle("Community news","Notices",pine,("Community supper","Wednesday at 6 in the hall"),("The garden team","Meet by the gate after the service")),
            overhead,
            RehearsalTitle("Prayer","Prayer",pine,("A moment of quiet",null)),
            RehearsalTitle("Reading","Reading",blue,("Matthew 25","Verses 35-40")),
            RehearsalTitle("A place at the table","Message",dawn,("A place at the table",null),("Who is missing?",null),("One more chair",null)),
            RehearsalSong(response,pine,blue,dawn),
            RehearsalTitle("Sending","Closing",dawn,("Go in peace","Coffee is ready in the hall"))
        ];
        int[] lengths=[90,120,240,180,150,1260,210,60];
        PlaylistSection[] sections=[
            new(Guid.NewGuid(),"Gathering","#7791AA"),new(Guid.NewGuid(),"Word","#7791AA"),
            new(Guid.NewGuid(),"Response","#7791AA")
        ];
        var service=new Playlist(Guid.NewGuid(),"Sunday service",library.Select((p,i)=>
            new Entry(Guid.NewGuid(),p.Id,p.Arrangements.FirstOrDefault()?.Id,
                sections[i<4?0:i<6?1:2].Id,lengths[i])).ToArray(),Sections:sections,StartsAt:"10:00");
        var workspace=Workspace.Demo() with{
            Name="Sunday gathering",Playlists=[service],Library=library,Macros=[],Backgrounds=[blue,dawn,pine],
            NamedTimers=[new(Guid.NewGuid(),"Message",NamedTimerMode.Countdown,1260)],
            StageMessages=[new(Guid.NewGuid(),"Closing","One minute remaining",15)],
            LibraryCollections=[
                new(Guid.NewGuid(),"Songs",[overhead.Id,library[6].Id]),
                new(Guid.NewGuid(),"Notices",[library[0].Id,library[1].Id,library[7].Id])
            ]
        };
        workspace=LivingPictures.Keep(workspace);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(workspace,new JsonSerializerOptions{Converters={new RehearsalIds()}});
        workspace=JsonSerializer.Deserialize<Workspace>(bytes)!;
        workspace.Validate();
        Must(workspace.Pictures?.Length==3&&workspace.Displays==null&&workspace.DeviceCommands==null&&
            workspace.Library.All(p=>p.Cues.All(c=>c.Actions.All(a=>a.Kind==ActionKind.SetStage))),
            "the saved show only changes local stage layouts");
        return workspace;
    }
}
#endif
