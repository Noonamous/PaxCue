using System.Net;
using System.Text;
using System.Text.Json;
namespace Studio.Core;
/// <summary>Invitations, calendar files and printed plans. These only prepare text and files; the person sends them.</summary>
public static class TeamShare{
 public static string When(ServiceTime t)=>$"{t.Starts:dddd, MMMM d, h:mm tt}  {t.Name}";
 static IEnumerable<ServiceTime> Mine(TeamFile f,DatedService s,Guid person)=>s.Times.Where(t=>s.People.Any(a=>a.Person==person&&a.Status!=ReplyStatus.Declined&&(a.Times==null||a.Times.Contains(t.Id))&&(t.Teams==null||t.Teams.Contains(TeamPlanner.Position(f,a.Position).Team.Id)))).OrderBy(t=>t.Starts);
 public static (string Subject,string Body) Invite(TeamFile f,DatedService s,Guid person,string? link=null){
  var p=f.People.Single(x=>x.Id==person);var mine=s.People.Where(a=>a.Person==person&&a.Status!=ReplyStatus.Declined).ToArray();if(mine.Length==0)throw new InvalidOperationException(p.Name+" is not scheduled for that service.");var b=new StringBuilder();
  b.Append($"Hi {p.Name.Split(' ')[0]},\n\n").Append(mine.All(a=>a.Status==ReplyStatus.Accepted)?"A reminder that you are serving at ":"Can you serve at ").Append(s.Name).Append(mine.All(a=>a.Status==ReplyStatus.Accepted)?".\n\n":"?\n\n").Append(string.Join("\n",mine.Select(a=>{var (t,o)=TeamPlanner.Position(f,a.Position);return t.Name+": "+o.Name;}))).Append("\n\n").Append(string.Join("\n",Mine(f,s,person).Select(When)));
  foreach(var n in (s.Notes??[]).Where(n=>n.Team==Guid.Empty||mine.Any(a=>TeamPlanner.Position(f,a.Position).Team.Id==n.Team)))b.Append("\n\n").Append(n.Text.Trim());
  b.Append(link==null?"\n\nPlease reply to say yes or no.\n":"\n\nAt church, on the church Wi-Fi, you can answer and practice here:\n"+link+"\nAnywhere else, please just reply.\n");return((mine.All(a=>a.Status==ReplyStatus.Accepted)?"Reminder: ":"Serving: ")+s.Name,b.ToString());
 }
 /// <summary>A draft in the person's own mail program. Several addresses go in the hidden copy line.</summary>
 public static string Mail(IEnumerable<string> to,string subject,string body){
  var all=to.Where(Emails.Valid).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();if(all.Length==0)throw new InvalidOperationException("Nobody here has an email address yet.");var tail="subject="+Uri.EscapeDataString(subject)+"&body="+Uri.EscapeDataString(body.Replace("\r","").Replace("\n","\r\n"));var line=all.Length==1?"mailto:"+Uri.EscapeDataString(all[0]).Replace("%40","@")+"?"+tail:"mailto:?bcc="+string.Join(",",all.Select(a=>Uri.EscapeDataString(a).Replace("%40","@")))+"&"+tail;
  if(line.Length>8000)throw new InvalidOperationException("That is too long for one draft. Choose fewer people, or copy the message instead.");return line;
 }
 static string Ics(string s)=>s.Replace("\\","\\\\").Replace(";","\\;").Replace(",","\\,").Replace("\r","").Replace("\n","\\n");
 static void Fold(StringBuilder b,string line){int used=0;foreach(var r in line.EnumerateRunes()){int n=r.Utf8SequenceLength;if(used+n>73){b.Append("\r\n ");used=1;}b.Append(r.ToString());used+=n;}b.Append("\r\n");}
 public static string Calendar(TeamFile f,IEnumerable<DatedService> services,Guid person,DateTime stampUtc){
  var b=new StringBuilder();void w(string s)=>Fold(b,s);w("BEGIN:VCALENDAR");w("VERSION:2.0");w("PRODID:-//Presenter Studio//Team//EN");w("METHOD:PUBLISH");
  foreach(var s in services)foreach(var t in Mine(f,s,person)){var roles=string.Join(", ",s.People.Where(a=>a.Person==person&&a.Status!=ReplyStatus.Declined).Select(a=>TeamPlanner.Position(f,a.Position).Position.Name));w("BEGIN:VEVENT");w($"UID:{t.Id:N}-{person:N}@presenter-studio");w($"DTSTAMP:{stampUtc:yyyyMMdd'T'HHmmss'Z'}");w($"DTSTART:{t.Starts:yyyyMMdd'T'HHmmss}");w($"DTEND:{t.Ends:yyyyMMdd'T'HHmmss}");w("SUMMARY:"+Ics($"{t.Name}: {s.Name}"));w("DESCRIPTION:"+Ics("Serving: "+roles));w("END:VEVENT");}
  w("END:VCALENDAR");return b.ToString();
 }
 static string H(string s)=>WebUtility.HtmlEncode(s);
 /// <summary>One page to print or save as PDF from a browser: order, times, keys, notes and who is serving. Contact details are never included.</summary>
 public static string Print(Workspace w,TeamFile f,DatedService s,Guid? team=null){
  var pl=w.Playlists.FirstOrDefault(p=>p.Id==s.Playlist);
  var b=new StringBuilder("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>")
   .Append(H(s.Name)).Append("""
</title>
<style>
*{box-sizing:border-box}
body{margin:0 auto;max-width:1080px;padding:clamp(14px,4vw,44px);font:15px/1.45 "Segoe UI Variable Text","Segoe UI",system-ui,sans-serif;color:#14181e;background:white;overflow-wrap:anywhere}
h1,h2,p{margin:0}
h1{font-size:clamp(24px,4vw,32px);line-height:1.2}
h2{font-size:19px;margin:22px 0 8px}
.head{display:flex;flex-wrap:wrap;column-gap:20px;row-gap:2px}
.head{margin:6px 0 14px;color:#384350}
.times{display:grid;grid-template-columns:max-content 1fr;gap:3px 18px}
.times:empty{display:none}
.time{display:contents}
.time time{font-weight:600;font-variant-numeric:tabular-nums}
.note{margin-top:8px}.note strong{margin-right:6px}
table{border-collapse:collapse;width:100%;font-variant-numeric:tabular-nums}
td,th{text-align:left;vertical-align:top;border-bottom:1px solid #cbd1db;padding:7px 12px 7px 0}
td:last-child,th:last-child{padding-right:0}
thead th{font-size:13px;color:#434955;border-bottom:1px solid #838c98}
.group th{font-weight:600;padding-top:14px}
.t,.order td:nth-child(5){white-space:nowrap}
.order td:nth-child(2){font-weight:600;min-width:18%}
.order td:nth-child(6){max-width:34vw}
.n{color:#465061}
.serving td{width:26%}
.serving td:last-child{width:auto}
@media screen and (max-width:680px){
 .times{display:block}
 .time{display:flex;flex-wrap:wrap;gap:2px 12px;margin:8px 0}
 table,tbody{display:block}
 thead{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
 tr{display:flex;gap:3px 14px;flex-wrap:wrap;padding:10px 0;border-bottom:1px solid #cbd1db}
 td,th{border:0;padding:0}
 td:empty{display:none}
 .group{border:0;padding:0}
 .group th{font-size:14px;color:#465061;padding:6px 0}
 .order td:nth-child(2){flex:1 1 65%}
 .order td:nth-child(n+3){font-size:14px}
 .order td:nth-child(3)::before{content:"Key "}
 .order td:nth-child(4)::before{content:"Led by "}
 .order td:nth-child(5)::before{content:"Length "}
 .order td:nth-child(6){max-width:100%;flex-basis:100%}
 .serving td{width:auto}
 .serving td:first-child{font-weight:600}
 .serving td:last-child{flex-basis:100%}
}
@page{margin:14mm}
@media print{
 body{margin:0;padding:0;max-width:none;font-size:10pt}
 h1{font-size:18pt}
 h2{font-size:13pt;margin:14px 0 4px}
 h1,h2,.group,thead{break-after:avoid}
 thead{display:table-header-group}
 tr,.time{break-inside:avoid}
 td,th{padding:4px 8px 4px 0}
 thead th{font-size:9pt}
}
</style></head><body><main>
""");
  b.Append($"<h1>{H(s.Name)}</h1><div class=\"head\"><span>{H(s.Date.ToString("dddd, MMMM d, yyyy"))}</span>");
  if(s.Series!="")b.Append($"<span>{H(s.Series)}</span>");
  if(team is Guid only)b.Append($"<span>{H(f.Teams.Single(t=>t.Id==only).Name)}</span>");
  b.Append("</div><div class=\"times\">");
  foreach(var t in s.Times.OrderBy(t=>t.Starts).Where(t=>team==null||t.Teams==null||t.Teams.Contains(team.Value))){
   var format=DateOnly.FromDateTime(t.Starts)==s.Date?"h:mm tt":"dddd, MMMM d, h:mm tt";
   b.Append($"<p class=\"time\"><time>{H(t.Starts.ToString(format))}</time><span>{H(t.Name)}</span></p>");
  }
  b.Append("</div>");
  foreach(var n in (s.Notes??[]).Where(n=>n.Team==Guid.Empty||team==null||n.Team==team)){
   b.Append("<p class=\"n note\">");
   if(n.Team!=Guid.Empty)b.Append("<strong>"+H(f.Teams.Single(t=>t.Id==n.Team).Name)+"</strong> ");
   b.Append(H(n.Text).Replace("\n","<br>")).Append("</p>");
  }
  if(pl!=null){
   pl=pl with{Entries=Rundown.ResolveEntries(w,pl)};
   var lib=w.Library.ToDictionary(p=>p.Id);var at=ServicePlanner.Schedule(pl).ToDictionary(x=>x.Entry);
   bool started=false;
   foreach(var l in ServicePlanner.Lines(pl)){
    if(!started){
     b.Append("<h2 id=\"order\">Order of service</h2><table class=\"order\" aria-labelledby=\"order\"><thead><tr><th>Time</th><th>Item</th><th>Key</th><th>Led by</th><th>Length</th><th>Notes</th></tr></thead><tbody>");
     started=true;
    }
    if(l.Header is PlaylistSection h){b.Append($"<tr class=\"group\"><th colspan=\"6\">{H(h.Name)}</th></tr>");continue;}
    if(l.Slot is PlaylistPlaceholder slot){b.Append($"<tr><td></td><td class=\"n\">{H(slot.Name)} (to be chosen)</td><td></td><td></td><td></td><td></td></tr>");continue;}
    var e=l.Entry!;var p=lib[e.PresentationId];var i=s.Items.FirstOrDefault(x=>x.Entry==e.Id);
    var notes=new[]{e.Note}.Concat((i?.Notes??[]).Where(n=>team==null||n.Team==Guid.Empty||n.Team==team).Select(n=>n.Team==Guid.Empty?n.Text:f.Teams.Single(t=>t.Id==n.Team).Name+": "+n.Text)).Where(x=>x.Trim()!="");
    b.Append($"<tr><td class=\"t\">{(at[e.Id].At is TimeOnly z?H(z.ToString("h:mm tt")):"")}</td><td>{H(p.Title)}</td><td>{H(Key(p,i))}</td><td>{H(i?.Leader is Guid g?f.People.Single(x=>x.Id==g).Name:"")}</td><td>{H(ServicePlanner.Length(e.PlannedSeconds))}</td><td class=\"n\">{string.Join("<br>",notes.Select(n=>H(n).Replace("\n","<br>")))}</td></tr>");
   }
   if(started)b.Append("</tbody></table>");
  }
  var on=s.People.Where(a=>a.Status!=ReplyStatus.Declined).ToArray();
  var openings=TeamPlanner.Open(f,s).ToArray();bool serving=false;
  foreach(var t in f.Teams.Where(t=>team==null||t.Id==team))foreach(var p in t.Positions){
   var names=on.Where(a=>a.Position==p.Id).Select(a=>H(f.People.Single(x=>x.Id==a.Person).Name)+(a.Status==ReplyStatus.Waiting?" <span class=\"n\">(awaiting reply)</span>":"")).ToList();
   int open=openings.FirstOrDefault(o=>o.Position.Id==p.Id)?.Missing??0;
   if(open>0)names.Add($"<strong>{open} open</strong>");
   if(names.Count==0)continue;
   if(!serving){
    b.Append("<h2 id=\"serving\">Serving</h2><table class=\"serving\" aria-labelledby=\"serving\"><thead><tr><th>Team</th><th>Role</th><th>Assigned</th></tr></thead><tbody>");
    serving=true;
   }
   b.Append($"<tr><td>{H(t.Name)}</td><td>{H(p.Name)}</td><td>{string.Join(", ",names)}</td></tr>");
  }
  if(serving)b.Append("</tbody></table>");
  return b.Append("</main></body></html>").ToString();
 }
 public static string Key(Presentation p,ItemPlan? i)=>i?.Key is{Length:>0} k?k:p.Metadata?.Key??"";
 static readonly string[] Notes=["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];
 static (int At,bool Flat)? Tone(string key){key=key.Trim();if(key==""||!ChordNotation.IsChord(key.Split(' ')[0]))return null;var root=ChordNotation.Transpose(System.Text.RegularExpressions.Regex.Match(key,"^[A-G][#b♯♭]?").Value,12,false);int at=Array.IndexOf(Notes,root);return at<0?null:(at,key.Contains('b')||key.Contains('♭')||key[0]=='F'&&!key.StartsWith("F#"));}
 /// <summary>Words and chords in the order this service uses, moved to the key planned for it.</summary>
 public static string Chart(Presentation p,Entry e,string key){
  if(key!=""&&Tone(key) is {} to&&Tone(p.Metadata?.Key??"") is {} from&&to.At!=from.At){int up=(to.At-from.At+12)%12;p=ChordSong.Transpose(p,up>6?up-12:up,to.Flat);}
  var cues=p.Cues.ToDictionary(c=>c.Id);var groups=p.Groups.ToDictionary(g=>g.Id);var order=ServicePlanner.Sequence(p,e);if(p.Groups.Length==0)return string.Join("\n\n",p.Cues.Select(c=>ChordFormatter.Render(c.Visual)));return string.Join("\n\n",order.Select(g=>"["+groups[g].Name+"]\n"+string.Join("\n",groups[g].CueIds.Select(c=>ChordFormatter.Render(cues[c].Visual)))));
 }
}
public sealed record LiveNow(string Title,string Next,int Seconds,int Planned,int BehindSeconds);
public sealed record VolunteerItem(string Id,string Section,string Title,string Key,string Leader,string Length,string Time,string[] Notes,string Chart,int Bpm,string Meter,string SongNotes,VolunteerFile[] Files);
public sealed record VolunteerFile(string Id,string Name,string Kind,string Link);
public sealed record VolunteerRole(string Id,string Team,string Position,string Status);
public sealed record VolunteerOpen(string Position,string Team,string Name,string? Problem);
public sealed record VolunteerService(string Id,string Name,string Date,string[] Times,string[] Notes,VolunteerRole[] Roles,VolunteerItem[] Items,string[] Serving,VolunteerOpen[] Open);
public sealed record VolunteerAway(string Id,string Text);
public sealed record VolunteerPage(string Name,VolunteerService[] Services,VolunteerAway[] Away,LiveNow? Live);
/// <summary>What one volunteer may see and change: their own schedule, days away and open spots on their own teams. Never anyone's contact details.</summary>
public static class VolunteerDesk{
 public static TeamPerson? Who(TeamFile f,string code){TeamPerson? found=null;var given=Encoding.UTF8.GetBytes(code??"");foreach(var p in f.People)if(p.Code.Length==32&&System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(given,Encoding.UTF8.GetBytes(p.Code))&&p.Active)found=p;return found;}
 public static VolunteerPage Page(Workspace w,TeamFile f,Guid person,DateOnly today,(Guid Playlist,LiveNow Now)? live=null){
  var me=f.People.Single(p=>p.Id==person);var lists=w.Playlists.ToDictionary(p=>p.Id);var lib=w.Library.ToDictionary(p=>p.Id);var services=new List<VolunteerService>();LiveNow? now=null;
  foreach(var s in f.Services.Where(s=>s.Date>=today).OrderBy(s=>s.Starts).Take(60)){
   var mine=s.People.Where(a=>a.Person==person).ToArray();var on=mine.Where(a=>a.Status!=ReplyStatus.Declined).ToArray();var open=on.Length>0?[]:TeamPlanner.Open(f,s).Where(o=>o.SignUp&&mine.All(a=>a.Position!=o.Position.Id)&&TeamPlanner.Belongs(f,o.Team,person,o.Position.Id)).Select(o=>{var (why,blocked)=TeamPlanner.Problems(f,s,person,o.Position.Id);return new VolunteerOpen(o.Position.Id.ToString("N"),o.Team.Name,o.Position.Name,blocked?why[0]:null);}).ToArray();if(mine.Length==0&&open.Length==0)continue;
   var teams=on.Select(a=>TeamPlanner.Position(f,a.Position).Team.Id).ToHashSet();var items=new List<VolunteerItem>();
   if(on.Length>0&&lists.TryGetValue(s.Playlist,out var pl)){if(live is {} x&&x.Playlist==pl.Id)now=x.Now;pl=pl with{Entries=Rundown.ResolveEntries(w,pl)};var at=ServicePlanner.Schedule(pl).ToDictionary(t=>t.Entry);string section="";
    foreach(var l in ServicePlanner.Lines(pl)){if(l.Header is PlaylistSection h){section=h.Name;continue;}if(l.Entry is not Entry e)continue;if(!lib.TryGetValue(e.PresentationId,out var p))continue;var i=s.Items.FirstOrDefault(y=>y.Entry==e.Id);var info=f.Songs.FirstOrDefault(y=>y.Song==p.Id);var key=TeamShare.Key(p,i);
     items.Add(new(e.Id.ToString("N"),section,p.Title,key,i?.Leader is Guid g?f.People.Single(y=>y.Id==g).Name:"",ServicePlanner.Length(e.PlannedSeconds),at[e.Id].At?.ToString("h:mm")??"",(i?.Notes??[]).Where(n=>n.Team==Guid.Empty||teams.Contains(n.Team)).Select(n=>n.Text).ToArray(),TeamShare.Chart(p,e,key),info?.Bpm is int beats and >0?beats:double.TryParse(p.Chart?.Tempo,System.Globalization.CultureInfo.InvariantCulture,out var speed)?(int)Math.Clamp(Math.Round(speed),0,400):0,info?.Meter is{Length:>0} meter?meter:p.Chart?.Meter??"",info?.Notes??"",(info?.Files??[]).Select(q=>new VolunteerFile(q.Id.ToString("N"),q.Name,q.Web?"link":SongFiles.Sound.Contains(Path.GetExtension(q.Place).ToLowerInvariant())?"sound":"paper",q.Web?q.Place:"")).ToArray()));}}
   services.Add(new(s.Id.ToString("N"),s.Name,s.Date.ToString("dddd, MMMM d"),s.Times.Where(t=>on.Length==0||on.Any(a=>(a.Times==null||a.Times.Contains(t.Id))&&(t.Teams==null||t.Teams.Contains(TeamPlanner.Position(f,a.Position).Team.Id)))).OrderBy(t=>t.Starts).Select(TeamShare.When).ToArray(),on.Length==0?[]:(s.Notes??[]).Where(n=>n.Team==Guid.Empty||teams.Contains(n.Team)).Select(n=>n.Text).ToArray(),mine.Select(a=>{var (t,p)=TeamPlanner.Position(f,a.Position);return new VolunteerRole(a.Id.ToString("N"),t.Name,p.Name,a.Status.ToString());}).ToArray(),items.ToArray(),on.Length==0?[]:s.People.Where(a=>a.Status!=ReplyStatus.Declined).Select(a=>f.People.Single(p=>p.Id==a.Person).Name+", "+TeamPlanner.Position(f,a.Position).Position.Name).ToArray(),open));
  }
  return new(me.Name,services.ToArray(),f.Away.Where(a=>a.Person==person&&(a.To>=today||a.EveryWeeks>0&&(a.Until==null||a.Until>=today))).OrderBy(a=>a.From).Select(a=>new VolunteerAway(a.Id.ToString("N"),(a.From==a.To?a.From.ToString("MMM d"):a.From.ToString("MMM d")+" to "+a.To.ToString("MMM d"))+(a.EveryWeeks>0?$", every {(a.EveryWeeks==1?"week":a.EveryWeeks+" weeks")}":"")+(a.Reason!=""?"  "+a.Reason:""))).ToArray(),now);
 }
 static Guid Id(JsonElement b,string n)=>b.TryGetProperty(n,out var v)&&Guid.TryParseExact(v.GetString(),"N",out var g)?g:throw new InvalidDataException("That request was incomplete.");
 static string Str(JsonElement b,string n,int max){var s=b.TryGetProperty(n,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()!:"";s=new string(s.Where(c=>!char.IsControl(c)).ToArray()).Trim();return s.Length>max?s[..max]:s;}
 public static (TeamFile File,string Done) Act(TeamFile f,Guid person,string action,JsonElement b,DateOnly today){
  var name=f.People.Single(p=>p.Id==person).Name;DatedService service(){var s=TeamPlanner.Service(f,Id(b,"service"));return s.Date>=today?s:throw new InvalidOperationException("That service has already happened.");}
  switch(action){
   case "reply":{var s=service();var a=s.People.FirstOrDefault(x=>x.Id==Id(b,"role")&&x.Person==person)??throw new InvalidOperationException("You are no longer scheduled there.");bool yes=b.TryGetProperty("yes",out var v)&&v.ValueKind==JsonValueKind.True;return(TeamPlanner.Reply(f,s.Id,a.Id,yes?ReplyStatus.Accepted:ReplyStatus.Declined,Str(b,"reason",300)).Validate(),name+(yes?" accepted ":" declined ")+s.Name);}
   case "signup":{var s=service();var at=Id(b,"position");if(!TeamPlanner.Open(f,s).Any(o=>o.SignUp&&o.Position.Id==at&&TeamPlanner.Belongs(f,o.Team,person,at)))throw new InvalidOperationException("That spot has been taken.");var (why,blocked)=TeamPlanner.Problems(f,s,person,at);if(blocked)throw new InvalidOperationException("You cannot take that spot: "+why[0]+".");return(TeamPlanner.Assign(f,s.Id,at,person,ReplyStatus.Accepted).Validate(),name+" signed up for "+s.Name);}
   case "away":{if(!DateOnly.TryParseExact(Str(b,"from",10),"yyyy-MM-dd",out var from))throw new InvalidDataException("Choose the first day.");if(!DateOnly.TryParseExact(Str(b,"to",10),"yyyy-MM-dd",out var to))to=from;if(to<from||to<today||from.DayNumber-today.DayNumber>1100||to.DayNumber-from.DayNumber>400)throw new InvalidDataException("Check those dates.");if(f.Away.Count(a=>a.Person==person)>=200)throw new InvalidOperationException("Remove some old dates first.");return((f with{Away=[..f.Away,new(Guid.NewGuid(),person,from,to,Str(b,"reason",300))]}).Validate(),name+" added days away");}
   case "back":{var id=Id(b,"away");return(f with{Away=f.Away.Where(a=>!(a.Id==id&&a.Person==person)).ToArray()},name+" removed days away");}
   default:throw new InvalidDataException("Unknown request.");
  }
 }
 /// <summary>A rehearsal file, only if it belongs to a song in a coming service this person is serving in.</summary>
 public static string? File(Workspace w,TeamFile f,Guid person,string id,DateOnly today){
  if(!Guid.TryParseExact(id,"N",out var file))return null;var lists=f.Services.Where(s=>s.Date>=today&&s.People.Any(a=>a.Person==person&&a.Status!=ReplyStatus.Declined)).Select(s=>s.Playlist).ToHashSet();var songs=w.Playlists.Where(p=>lists.Contains(p.Id)).SelectMany(p=>Rundown.ResolveEntries(w,p)).Select(e=>e.PresentationId).ToHashSet();
  var hit=f.Songs.Where(s=>songs.Contains(s.Song)).SelectMany(s=>s.Files??[]).FirstOrDefault(x=>x.Id==file);return hit!=null&&!hit.Web&&SongFiles.Local(hit.Place)?hit.Place:null;
 }
}
