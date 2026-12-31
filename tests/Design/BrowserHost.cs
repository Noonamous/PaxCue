// Compiled by Browser.ps1 against the candidate's Studio.Core.dll on a private desktop.
// Both listeners use the shipped HTML, JavaScript, HTTP handlers and role restrictions.
// The show is held in memory. There is no display, audio bus, hardware or team database.
#nullable enable
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Studio.Core;

public sealed class RehearsalBrowserHost : IDisposable
{
    readonly object gate=new();
    readonly Engine engine;
    readonly TeamServer team;
    readonly WebControl remote;
    readonly string volunteer=Guid.NewGuid().ToString("N");
    readonly VolunteerItem[] items;
    string role="Waiting";
    VolunteerAway[] away=Array.Empty<VolunteerAway>();
    public int AwayChanges { get; private set; }
    public int Commands { get; private set; }
    public int Replies { get; private set; }
    public int Slide { get { lock(gate)return engine.Cursor+1; } }

    public RehearsalBrowserHost(string path,byte[] audience,bool usePax)
    {
        Studio.Core.OperatorWeb.UsePax=usePax;
        var show=WorkspaceFiles.Open(path).Document;
        if(show.Name!="Sunday gathering"||show.Library.Length!=8||show.Playlists.Length!=1||
           show.Displays!=null||show.DeviceCommands!=null||(show.MediaPaths?.Length??0)!=0)
            throw new InvalidDataException("An isolated generated service is required.");
        engine=new Engine(show);
        if(!engine.Take(3)||engine.State.Current?.Title!="First light")throw new InvalidDataException("Unexpected opening song.");
        string[] times={"10:00","10:01","10:03","10:07","10:10","10:13","10:34","10:37"};
        string[] lengths={"1:30","2:00","4:00","3:00","2:30","21:00","3:30","1:00"};
        items=show.Library.Select((p,i)=>new VolunteerItem(
            p.Id.ToString("N"),i<4?"Gathering":i<6?"Word":"Response",p.Title,
            p.Chart?.Key??"",i==2?"Morgan":i==4?"Taylor":"",lengths[i],times[i],
            i==2?new[]{"Wait for the vocal before advancing."}:Array.Empty<string>(),
            i==2?string.Join("\n",p.Chart!.Parts!.SelectMany(part=>part.Lines)):"",
            i==2?84:0,p.Chart?.Meter??"","",Array.Empty<VolunteerFile>())).ToArray();
        remote=new WebControl(Command,IPAddress.Loopback,_=>Task.FromResult(audience));
        remote.Start();
        try {
            team=new TeamServer(IPAddress.Loopback,0,Volunteer,(_,_)=>Task.FromResult<string?>(null));
        } catch { remote.Dispose();throw; }
    }

    public string Configuration()=>JsonSerializer.Serialize(new{
        remote=remote.Url,control=remote.Token,monitor=remote.MonitorToken,picture=remote.ScreenToken,
        team=team.Url,volunteer,pax=OperatorWeb.UsePax,
        colors=engine.Sequence.Select(cue=>cue.Color).ToArray()
    });

    Task<ControlReply> Command(ControlCommand command,CancellationToken cancellation)
    {
        lock(gate)
        {
            cancellation.ThrowIfCancellationRequested();
            switch(command.Command){
                case "status":break;
                case "take":{
                    int index=command.Index.GetValueOrDefault();
                    var target=index>=1&&index<=engine.Sequence.Count?engine.Sequence[index-1]:null;
                    if(target==null||target.Cue.Disabled||(command.OccurrenceKey is string key&&key!=RemoteCue.KeyFor(target))||
                       !engine.Take(index-1))return Task.FromResult(new ControlReply(false,"Cue unavailable."));
                    Commands++;break;
                }
                case "next":engine.Next();Commands++;break;
                case "previous":engine.Previous();Commands++;break;
                case "blackout":engine.Blackout();Commands++;break;
                default:return Task.FromResult(new ControlReply(false,"Unavailable in rehearsal."));
            }
            var live=engine.State;
            static string Text(Occurrence? cue)=>cue==null?"":string.Join("\n",cue.Cue.Visual.Elements
                .Where(e=>e.Type==ShapeType.Text).Select(e=>e.Value));
            var cues=engine.Sequence.Select((o,i)=>new RemoteCue(i+1,o.Title,o.Section,o.Cue.Name,i==engine.Cursor,
                i==engine.Cursor&&!live.AudienceBlack,o.Cue.Disabled,RemoteCue.KeyFor(o),SectionColor:OperatorWeb.Marker(o))).ToArray();
            return Task.FromResult(new ControlReply(true,"OK",live.Revision,live.Current?.Cue.Name,live.Next?.Cue.Name,
                live.AudienceBlack,Text(live.Current),Text(live.Next),"Message  21:00",cues,
                StageMessage:"",Macros:Array.Empty<string>(),Looks:engine.Draft.Looks.Select(l=>l.Name).ToArray(),
                Props:Array.Empty<string>(),PropsUp:Array.Empty<string>(),Look:live.Look){
                CurrentSectionColor=OperatorWeb.Marker(live.Current),NextSectionColor=OperatorWeb.Marker(live.Next)
            });
        }
    }

    Task<(int Code,object Body)> Volunteer(string code,string action,JsonElement request)
    {
        lock(gate)
        {
            if(code!=volunteer)return Task.FromResult((403,(object)new{Message="Unavailable."}));
            if(action=="reply"&&request.TryGetProperty("yes",out var yes)&&yes.ValueKind==JsonValueKind.True){
                Replies++;role="Accepted";
            }else if(action=="away"&&request.TryGetProperty("from",out var from)&&request.TryGetProperty("to",out var to)&&
                    DateOnly.TryParseExact(from.GetString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var start)&&
                    DateOnly.TryParseExact(to.GetString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var end)&&start<=end){
                AwayChanges++;
                away=new[]{new VolunteerAway("trip",FormattableString.Invariant($"{start:MMM d} to {end:MMM d, yyyy}"))};
            }else if(action=="back"&&request.TryGetProperty("away",out var id)&&id.GetString()=="trip"&&away.Length==1){
                AwayChanges++;
                away=Array.Empty<VolunteerAway>();
            }else if(action!="me")return Task.FromResult((400,(object)new{Message="Unavailable in rehearsal."}));
            var service=new VolunteerService("northbank","Sunday gathering","Sunday, January 10",
                new[]{"Sunday, January 10, 9:15 AM  Rehearsal","Sunday, January 10, 10:00 AM  Service"},
                new[]{"Meet at the booth ten minutes before rehearsal."},
                new[]{new VolunteerRole("operator","Production","Presentation operator",role)},items,
                new[]{"Morgan  Vocals","Taylor  Reading","Casey  Sound"},Array.Empty<VolunteerOpen>());
            return Task.FromResult((200,(object)new VolunteerPage("Alex Rivera",new[]{service},
                away,new LiveNow("First light","Prayer",72,240,0))));
        }
    }
    public void Dispose(){remote.Dispose();team.Dispose();}
}
