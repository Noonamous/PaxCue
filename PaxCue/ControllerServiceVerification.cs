#if !MAC
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Windows.Controls;
using System.Text;
using System.Text.Json;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    ShowApiServer VerifyControllerAccess()
    {
        RestoreLocalController();
        Must(showApi==null&&sessionPrefs.Network==null,"controller must default to off");
        using var held=new TcpListener(IPAddress.Loopback,0){ExclusiveAddressUse=true};
        held.Start();
        int number=((IPEndPoint)held.LocalEndpoint).Port;
        var local=new NetworkControl(Port:number);
        var legacy=new NetworkControl("192.168.80.10",number);
        Must(legacy.Valid&&LocalController(local)&&LocalController(local with{Address="127.0.0.1"}),"controller test settings");
        foreach(var blocked in new[]{legacy,legacy with{Only="192.168.80.12"},local with{Only="192.168.80.12"},
            local with{Address="0.0.0.0"},local with{Address="::"},local with{Port=80}})
        {
            sessionPrefs=sessionPrefs with{Network=blocked};
            RestoreLocalController();
            Must(showApi==null&&sessionPrefs.Network==blocked,"unsafe saved controller was started or rewritten");
            bool rejected=false;
            try{StartShowApi(blocked);}catch(ArgumentException){rejected=true;}
            Must(rejected&&showApi==null,"only loopback controllers can start");
        }
        sessionPrefs=sessionPrefs with{Network=legacy};
        NetworkControlPanel();
        var w=Opened("Companion and other controllers");
        SaveWindow("controller-inactive.png",w);
        Press(w,"Clear saved address");
        Must(showApi==null&&sessionPrefs.Network==null,"clear inactive network access");
        var input=Named<TextBox>(w,T("Port"));
        input.Text="0";
        Press(w,"Turn on");
        Must(showApi==null&&sessionPrefs.Network==null,"invalid port saved");
        input.Text=number.ToString();
        Press(w,"Turn on");
        Must(showApi==null&&sessionPrefs.Network==null,"busy port saved");
        w.UpdateLayout();
        SaveWindow("controller-busy.png",w);
        held.Stop();
        Press(w,"Turn on");
        Must(showApi?.Address=="127.0.0.1:"+number&&sessionPrefs.Network==local,"turn on a local controller");
        w.UpdateLayout();
        SaveWindow("controller-local.png",w);
        w.Close();
        StopShowApi();
        RestoreLocalController();
        Must(showApi?.Address=="127.0.0.1:"+number,"restore enabled local controller");
        return showApi!;
    }

    // Exercise the existing controller protocol on an ephemeral loopback port.
    // The fixture deliberately distinguishes a service item from a slide.
    async Task<string> VerifyControllerService()
    {
        var folder=VerificationFiles.Folder;
        Must(verify&&folder!=AppContext.BaseDirectory&&savedWorkspace==null&&showApi==null,
            "use a new verification folder with the saved controller disabled");
        using var report=new StreamWriter(Path.Combine(folder,"controller-service.tsv")){AutoFlush=true};
        report.WriteLine("Method\tPath\tExpected\tReceived");
        int requests=0;
        void isolated()=>Must(outputs.Count==0&&destinations.Count==0&&physicalRoutes.Count==0&&!deviceRouter.Armed&&
            !calendarArmed&&!autoFollow.Armed&&!mtcChase&&recorder==null&&liveStream==null&&ndi==null&&
            !audioInput.Running&&!media.AudioPlaying&&media.VideoCount==0,"controller rehearsal reached an output");
        isolated();
        const string note="check the amber folder";
        var chart=SongCharts.ReadChartText("At the bend\nVerse 1\n[G]At the bend ("+note+")\nThe road is clear","At the bend");
        var sample=SampleService();
        var song=sample.Library.Single(p=>p.Title=="Morning Over the Hills");
        var order=song.Arrangements.Single();
        var original=sample.Playlists[0];
        LoadWorkspace(sample with{Library=[..sample.Library,chart.Presentation]},original.Id);
        SetlistView();StopAutomation();engine.Take(0);
        var held=engine.State;
        void stillLive()=>Must(engine.State.TakeSerial==held.TakeSerial&&engine.State.Current?.CueId==held.Current?.CueId&&
            engine.State.Layers.SequenceEqual(held.Layers)&&engine.State.AudienceBlack==held.AudienceBlack,"service editing moved a live cue");
        using var server=VerifyControllerAccess();
        stillLive();
        using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){
            BaseAddress=new Uri("http://"+server.Address+"/"),Timeout=TimeSpan.FromSeconds(10)};
        async Task<JsonElement> call(HttpMethod method,string path,int expected,object? body=null)
        {
            using var request=new HttpRequestMessage(method,path);
            if(body!=null)request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
            using var reply=await http.SendAsync(request);
            requests++;
            int status=(int)reply.StatusCode;
            report.WriteLine($"{method}\t/{path}\t{expected}\t{status}");
            Must(status==expected,$"controller {method} {path} answered {status}, expected {expected}");
            isolated();
            if(status!=200)return default;
            using var json=JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
            return json.RootElement.Clone();
        }
        Task<JsonElement> read(string path)=>call(HttpMethod.Get,path,200);
        Task<JsonElement> act(string path)=>call(HttpMethod.Get,path,204);
        Task<JsonElement> put(string path,object value)=>call(HttpMethod.Put,path,204,value);
        var version=await read("version");
        Must(version.GetProperty("api_version").GetString()=="v1","controller version");
        var library=(await read("v1/libraries"))[0].GetProperty("uuid").GetGuid();
        var songs=(await read("v1/library/"+library)).GetProperty("items");
        Guid presentation(string title)=>songs.EnumerateArray().Single(s=>s.GetProperty("name").GetString()==title).GetProperty("uuid").GetGuid();
        var songId=presentation(song.Title);
        var chartId=presentation(chart.Presentation.Title);
        var detail=(await read("v1/presentation/"+songId)).GetProperty("presentation").GetProperty("groups");
        Must(detail.GetArrayLength()==order.GroupIds.Length&&detail.EnumerateArray().Count(g=>g.GetProperty("name").GetString()=="Chorus")>1,
            "presentation read lost repeated groups");
        stillLive();
        var created=await call(HttpMethod.Post,"v1/playlists",200,new{name="Evening rehearsal",type="playlist"});
        var id=created.GetProperty("id").GetProperty("uuid").GetGuid();
        var plan="v1/playlist/"+id;
        Must((await read(plan)).GetProperty("items").GetArrayLength()==0,"new service must start empty");
        object visit()=>new{type="presentation",presentation_info=new{presentation_uuid=songId,arrangement_name=order.Name}};
        await put(plan,new object[]{
            new{type="header",id=new{name="Opening"},header_color=new{red=.2,green=.4,blue=.6}},
            visit(),new{type="placeholder",id=new{name="Local notice"}},
            new{type="presentation",target_uuid=chartId},visit()
        });
        var rows=(await read(plan)).GetProperty("items").EnumerateArray().ToArray();
        Must(rows.Length==5&&rows[0].GetProperty("type").GetString()=="header"&&rows[2].GetProperty("type").GetString()=="placeholder",
            "header, visits and placeholder");
        Guid row(int i)=>rows[i].GetProperty("id").GetProperty("uuid").GetGuid();
        Must(row(1)!=row(4)&&rows[1].GetProperty("presentation_info").GetProperty("arrangement_name").GetString()==order.Name,
            "named arrangement and independent visits");
        var one=doc.Playlists.Single(p=>p.Id==id);
        Must(one.Sections!.Single().Color=="#336699"&&one.Entries[0].ArrangementId==order.Id,"functional header color and order");
        await put(plan,new[]{rows[0],rows[4],rows[2],rows[3],rows[1]});
        var reordered=doc.Playlists.Single(p=>p.Id==id);
        Must(reordered.Entries.Select(e=>e.Id).SequenceEqual([row(4),row(3),row(1)])&&
            reordered.Entries.Select(e=>e.PresentationId).SequenceEqual([songId,chartId,songId]),
            "editing with service item IDs preserves visits");
        var before=doc;
        await call(HttpMethod.Put,plan,400,new object[]{rows[0],new{type="presentation",target_uuid=Guid.Empty}});
        Must(ReferenceEquals(before,doc),"invalid replacement was partially applied");
        stillLive();
        var file=Path.Combine(folder,"Controller rehearsal.presenter.json");
        var saved=WorkspaceFiles.SaveAs(file,doc,null,true);
        var opened=WorkspaceFiles.Open(file);
        var persisted=opened.Document.Playlists.Single(p=>p.Id==id);
        Must(opened.Hash==saved.Hash&&ServicePlanner.Lines(persisted).Select(l=>l.Id).SequenceEqual([row(0),row(4),row(2),row(3),row(1)])&&
            persisted.Entries[0].ArrangementId==order.Id,"saved service lost order, IDs or chosen arrangement");
        stillLive();
        await act(plan+"/1/trigger");
        Must(engine.State.Current?.Entry==row(4),"service trigger did not choose the requested visit");
        var serial=engine.State.TakeSerial;
        var cue=engine.State.Current!.CueId;
        await act("v1/trigger/next");
        Must(engine.State.TakeSerial==serial+1&&engine.State.Current?.Entry==row(4)&&engine.State.Current.CueId!=cue,
            "slide Next must take exactly one slide within this item");
        serial=engine.State.TakeSerial;
        await act(plan+"/next/trigger");
        Must(engine.State.TakeSerial==serial+1&&engine.State.Current?.Entry==row(3),"item Next must skip the placeholder and take one item");
        const string privateMessage="Stand by for the stage change";
        await put("v1/stage/message",privateMessage);
        Must((await read("v1/stage/message")).GetString()==privateMessage,"stage message not returned to the controller");
        var spoken=(await read("v1/status/slide")).GetProperty("current").GetProperty("text").GetString()!;
        Must(spoken.Contains("At the bend")&&!spoken.Contains(note)&&!spoken.Contains(privateMessage)&&!spoken.Contains("[G]"),
            "audience words include a private chart instruction, stage message or chord");
        await call(HttpMethod.Delete,"v1/stage/message",204);
        Must(engine.State.StageMessage.Length==0&&engine.State.TakeSerial==serial+1,"stage operation took a slide");
        await act(plan+"/next/trigger");
        Must(engine.State.Current?.Entry==row(1)&&engine.State.TakeSerial==serial+2,"repeated visit was skipped or taken twice");
        await call(HttpMethod.Get,plan+"/2/trigger",404);
        Must(engine.State.Current?.Entry==row(1)&&engine.State.TakeSerial==serial+2,"a placeholder advanced the service");
        NetworkControlPanel();
        var settings=Opened("Companion and other controllers");
        Press(settings,"Turn off");
        settings.Close();
        RestoreLocalController();
        Must(showApi==null&&sessionPrefs.Network==null,"turned off controller restored");
        bool closed=false;
        try{using var reply=await http.GetAsync("v1/stage/message");}catch(HttpRequestException){closed=true;}
        Must(closed,"controller left an open connection after turning off");
        isolated();
        return $"PASS default off, saved LAN and peer settings inactive, invalid and busy ports refused, loopback-only enable and restore, turn off and connection closed. {requests} loopback HTTP requests. Read library and groups, created, filled, reordered and reopened a service with headers, color, named arrangement, repeated visits and placeholder. Rejected invalid replacement. Slide Next and item Next took one step each. Stage message and chart instructions stayed out of audience words. Physical outputs off.";
    }
}
#endif
