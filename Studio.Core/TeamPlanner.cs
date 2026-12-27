using System.Security.Cryptography;
using System.Text;
namespace Studio.Core;
public sealed record Candidate(TeamPerson Person,string[] Problems,DateOnly? LastServed,int Recent,bool Blocked);
public sealed record OpenSpot(VolunteerTeam Team,TeamPosition Position,int Missing,bool SignUp);
public sealed record SongUseRow(Guid Song,string Title,int Times,DateOnly? Last,DateOnly? Next,string LastKey);
public sealed record ServedRow(string Name,int Accepted,int Waiting,int Declined,DateOnly? Last);
/// <summary>Pure scheduling edits. Nothing here sends anything or touches the live program.</summary>
public static class TeamPlanner{
 public static TeamFile With(TeamFile f,DatedService s)=>f with{Services=f.Services.Any(x=>x.Id==s.Id)?f.Services.Select(x=>x.Id==s.Id?s:x).ToArray():[..f.Services,s]};
 public static TeamFile With(TeamFile f,TeamPerson p)=>f with{People=f.People.Any(x=>x.Id==p.Id)?f.People.Select(x=>x.Id==p.Id?p:x).ToArray():[..f.People,p]};
 public static TeamFile With(TeamFile f,VolunteerTeam t)=>f with{Teams=f.Teams.Any(x=>x.Id==t.Id)?f.Teams.Select(x=>x.Id==t.Id?t:x).ToArray():[..f.Teams,t]};
 public static TeamFile With(TeamFile f,SongInfo s)=>f with{Songs=f.Songs.Any(x=>x.Song==s.Song)?f.Songs.Select(x=>x.Song==s.Song?s:x).ToArray():[..f.Songs,s]};
 public static DatedService Service(TeamFile f,Guid id)=>f.Services.FirstOrDefault(s=>s.Id==id)??throw new InvalidOperationException("That service is no longer scheduled.");
 public static (VolunteerTeam Team,TeamPosition Position) Position(TeamFile f,Guid id){foreach(var t in f.Teams)foreach(var p in t.Positions)if(p.Id==id)return(t,p);throw new InvalidOperationException("That position no longer exists.");}
 public static bool Tagged(VolunteerTeam t,TeamPerson p)=>t.Tags is{Length:>0} need&&need.All(x=>(p.Tags??[]).Contains(x,StringComparer.OrdinalIgnoreCase));
 public static bool Belongs(TeamFile f,VolunteerTeam t,Guid person,Guid? position=null)=>t.Members.Any(m=>m.Person==person&&(position==null||m.Positions.Contains(position.Value)))||f.People.Any(p=>p.Id==person&&Tagged(t,p));
 /// <summary>Removes a person, and everything that points at them.</summary>
 public static TeamFile RemovePerson(TeamFile f,Guid id)=>f with{People=f.People.Where(p=>p.Id!=id).ToArray(),Away=f.Away.Where(a=>a.Person!=id).ToArray(),Teams=f.Teams.Select(t=>t with{Members=t.Members.Where(m=>m.Person!=id).ToArray()}).ToArray(),Services=f.Services.Select(s=>s with{People=s.People.Where(a=>a.Person!=id).ToArray(),Items=s.Items.Select(i=>i.Leader==id?i with{Leader=null}:i).ToArray()}).ToArray()};
 public static TeamFile RemovePosition(TeamFile f,Guid id)=>f with{Teams=f.Teams.Select(t=>t with{Positions=t.Positions.Where(p=>p.Id!=id).ToArray(),Members=t.Members.Select(m=>m with{Positions=m.Positions.Where(p=>p!=id).ToArray()}).ToArray()}).ToArray(),Kinds=f.Kinds.Select(k=>k with{Needs=k.Needs.Where(n=>n.Position!=id).ToArray()}).ToArray(),Services=f.Services.Select(s=>s with{Needs=s.Needs.Where(n=>n.Position!=id).ToArray(),People=s.People.Where(a=>a.Position!=id).ToArray()}).ToArray()};
 public static TeamFile RemoveTeam(TeamFile f,Guid id){foreach(var p in f.Teams.Single(t=>t.Id==id).Positions)f=RemovePosition(f,p.Id);TeamNote[]? keep(TeamNote[]? n)=>n?.Where(x=>x.Team!=id).ToArray();return f with{Teams=f.Teams.Where(t=>t.Id!=id).ToArray(),Services=f.Services.Select(s=>s with{Notes=keep(s.Notes),Items=s.Items.Select(i=>i with{Notes=keep(i.Notes)}).ToArray(),Times=s.Times.Select(t=>t.Teams==null?t:t with{Teams=t.Teams.Where(x=>x!=id).ToArray() is {Length:>0} left?left:null}).ToArray()}).ToArray()};}
 // ---- Availability ---------------------------------------------------------------------
 static IEnumerable<ServiceTime> TimesOf(TeamFile f,DatedService s,Assignment a){var team=Position(f,a.Position).Team.Id;return s.Times.Where(t=>(a.Times==null||a.Times.Contains(t.Id))&&(t.Teams==null||t.Teams.Contains(team)));}
 public static TimeOff? Away(TeamFile f,Guid person,DateOnly day)=>f.Away.FirstOrDefault(a=>a.Person==person&&a.Covers(day));
 /// <summary>Reasons not to schedule someone. Blocked reasons stop automatic filling; a person can still be chosen by hand.</summary>
 public static (string[] Problems,bool Blocked) Problems(TeamFile f,DatedService s,Guid person,Guid position,Guid[]? times=null){
  var who=f.People.Single(p=>p.Id==person);var list=new List<string>();bool blocked=false;void no(string t){list.Add(t);blocked=true;}
  if(!who.Active)no("not active");var probe=new Assignment(Guid.NewGuid(),person,position,Times:times);var mine=TimesOf(f,s,probe).ToArray();
  foreach(var day in mine.Select(t=>DateOnly.FromDateTime(t.Starts)).Append(s.Date).Distinct())if(Away(f,person,day) is TimeOff off){no("away "+day.ToString("MMM d")+(off.Reason!=""?" ("+off.Reason+")":""));break;}
  if(s.People.FirstOrDefault(a=>a.Person==person&&a.Position==position&&a.Status==ReplyStatus.Declined)!=null)no("already declined");
  var here=s.People.Where(a=>a.Person==person&&a.Position!=position&&a.Status!=ReplyStatus.Declined).ToArray();if(here.Length>0){list.Add("also "+string.Join(", ",here.Select(a=>Position(f,a.Position).Position.Name))+" in this service");blocked=true;}
  foreach(var other in f.Services.Where(o=>o.Id!=s.Id&&Math.Abs(o.Date.DayNumber-s.Date.DayNumber)<=60))foreach(var a in other.People.Where(a=>a.Person==person&&a.Status!=ReplyStatus.Declined))if(TimesOf(f,other,a).Any(t=>mine.Any(m=>m.Starts<t.Ends&&t.Starts<m.Ends)))no("already in "+other.Name+" at the same time");
  if(who.MostPerMonth>0){int n=f.Services.Count(o=>o.Id!=s.Id&&o.Date.Year==s.Date.Year&&o.Date.Month==s.Date.Month&&o.People.Any(a=>a.Person==person&&a.Status!=ReplyStatus.Declined));if(n>=who.MostPerMonth)no($"asked to serve at most {who.MostPerMonth} a month");}
  if(who.Household!=""){var family=f.People.Where(p=>p.Id!=person&&p.Household.Equals(who.Household,StringComparison.OrdinalIgnoreCase)).ToArray();var on=family.Where(p=>s.People.Any(a=>a.Person==p.Id&&a.Status!=ReplyStatus.Declined)).ToArray();var apart=on.FirstOrDefault(p=>who.Family==FamilyWish.Apart||p.Family==FamilyWish.Apart);if(apart!=null)no(apart.Name+" is serving and they serve apart");}
  return(list.Distinct().ToArray(),blocked);
 }
 public static Candidate[] Candidates(TeamFile f,DatedService s,Guid position){
  var (team,_)=Position(f,position);var taken=s.People.Where(a=>a.Position==position&&a.Status!=ReplyStatus.Declined).Select(a=>a.Person).ToHashSet();
  return f.People.Where(p=>p.Active&&!taken.Contains(p.Id)&&Belongs(f,team,p.Id,position)).Select(p=>{var (why,blocked)=Problems(f,s,p.Id,position,Preferred(team,s,p.Id));var served=f.Services.Where(o=>o.Id!=s.Id&&o.People.Any(a=>a.Person==p.Id&&a.Status!=ReplyStatus.Declined)).ToArray();var before=served.Where(o=>o.Date<=s.Date).Select(o=>(DateOnly?)o.Date).Max();return new Candidate(p,why,before,served.Count(o=>Math.Abs(o.Date.DayNumber-s.Date.DayNumber)<=56),blocked);})
   .OrderBy(c=>c.Blocked).ThenByDescending(c=>c.Person.Family==FamilyWish.Together&&c.Person.Household!=""&&f.People.Any(p=>p.Id!=c.Person.Id&&p.Household.Equals(c.Person.Household,StringComparison.OrdinalIgnoreCase)&&s.People.Any(a=>a.Person==p.Id&&a.Status!=ReplyStatus.Declined))).ThenBy(c=>c.Recent).ThenBy(c=>c.LastServed??DateOnly.MinValue).ThenBy(c=>c.Person.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 static Guid[]? Preferred(VolunteerTeam t,DatedService s,Guid person){
  if(!t.Split||t.Members.FirstOrDefault(m=>m.Person==person)?.Times is not{Length:>0} names)return null;var ids=s.Times.Where(x=>x.Kind!=ServiceTimeKind.Service||names.Contains(x.Name,StringComparer.OrdinalIgnoreCase)).Select(x=>x.Id).ToArray();return ids.Length==s.Times.Length||!s.Times.Any(x=>x.Kind==ServiceTimeKind.Service&&ids.Contains(x.Id))?null:ids;
 }
 // ---- Scheduling -----------------------------------------------------------------------
 public static OpenSpot[] Open(TeamFile f,DatedService s)=>f.Teams.SelectMany(t=>t.Positions.Select(p=>{var n=s.Needs.FirstOrDefault(x=>x.Position==p.Id);return new OpenSpot(t,p,(n?.Count??0)-s.People.Count(a=>a.Position==p.Id&&a.Status!=ReplyStatus.Declined),n?.SignUp==true);})).Where(o=>o.Missing>0).ToArray();
 public static TeamFile Assign(TeamFile f,Guid service,Guid position,Guid person,ReplyStatus status=ReplyStatus.Waiting){
  var s=Service(f,service);var (team,_)=Position(f,position);if(f.People.All(p=>p.Id!=person))throw new InvalidOperationException("That person is no longer listed.");var old=s.People.FirstOrDefault(a=>a.Person==person&&a.Position==position);if(old!=null&&old.Status!=ReplyStatus.Declined)return f;
  var a=new Assignment(old?.Id??Guid.NewGuid(),person,position,status,Replied:status==ReplyStatus.Waiting?null:DateTime.Now,Times:Preferred(team,s,person));return With(f,s with{People=[..s.People.Where(x=>x.Id!=a.Id),a]});
 }
 public static TeamFile Unassign(TeamFile f,Guid service,Guid assignment){var s=Service(f,service);return With(f,s with{People=s.People.Where(a=>a.Id!=assignment).ToArray()});}
 public static TeamFile Change(TeamFile f,Guid service,Guid assignment,Func<Assignment,Assignment> edit){var s=Service(f,service);if(s.People.All(a=>a.Id!=assignment))throw new InvalidOperationException("That person is no longer scheduled here.");return With(f,s with{People=s.People.Select(a=>a.Id==assignment?edit(a):a).ToArray()});}
 public static TeamFile Reply(TeamFile f,Guid service,Guid assignment,ReplyStatus status,string reason="")=>Change(f,service,assignment,a=>a with{Status=status,Reason=status==ReplyStatus.Declined?reason.Trim():"",Replied=status==ReplyStatus.Waiting?null:DateTime.Now});
 /// <summary>Fills open spots with people who are free, starting with whoever has served least lately. Nobody blocked is ever chosen, and no one is told.</summary>
 public static (TeamFile File,int Filled,OpenSpot[] Left) Fill(TeamFile f,Guid service,Guid? onlyTeam=null){
  int filled=0;var before=Service(f,service).People.Select(a=>a.Id).ToHashSet();var hardest=Open(f,Service(f,service)).Where(o=>onlyTeam==null||o.Team.Id==onlyTeam).OrderBy(o=>Candidates(f,Service(f,service),o.Position.Id).Count(c=>!c.Blocked)).ToArray();
  foreach(var o in hardest)for(int i=0;i<o.Missing;i++){var pick=Candidates(f,Service(f,service),o.Position.Id).FirstOrDefault(c=>!c.Blocked);if(pick==null)break;f=Assign(f,service,o.Position.Id,pick.Person.Id);filled++;}
  // Someone placed just now may be the only one who can take a spot that is still open. Move them if another person can take theirs.
  foreach(var o in Open(f,Service(f,service)).Where(o=>onlyTeam==null||o.Team.Id==onlyTeam))for(int i=0;i<o.Missing;i++){bool moved=false;foreach(var a in Service(f,service).People.Where(a=>!before.Contains(a.Id)&&a.Position!=o.Position.Id)){
   var trial=Unassign(f,service,a.Id);if(!Belongs(trial,o.Team,a.Person,o.Position.Id)||Problems(trial,Service(trial,service),a.Person,o.Position.Id).Blocked)continue;trial=Assign(trial,service,o.Position.Id,a.Person);var other=Candidates(trial,Service(trial,service),a.Position).FirstOrDefault(c=>!c.Blocked);if(other==null)continue;f=Assign(trial,service,a.Position,other.Person.Id);filled++;moved=true;break;}if(!moved)break;}
  return(f,filled,Open(f,Service(f,service)).Where(o=>onlyTeam==null||o.Team.Id==onlyTeam).ToArray());
 }
 public static (TeamFile File,string[] Skipped) CopyPeople(TeamFile f,Guid from,Guid to){
  var skipped=new List<string>();foreach(var a in Service(f,from).People.Where(a=>a.Status!=ReplyStatus.Declined)){var (why,blocked)=Problems(f,Service(f,to),a.Person,a.Position);if(blocked&&!why.All(w=>w.StartsWith("also ")))skipped.Add(f.People.Single(p=>p.Id==a.Person).Name+": "+why[0]);else f=Assign(f,to,a.Position,a.Person);}return(f,skipped.ToArray());
 }
 // ---- Services -------------------------------------------------------------------------
 public static TeamNeed[] StandardNeeds(TeamFile f)=>f.Teams.SelectMany(t=>t.Positions).Where(p=>p.Needed>0).Select(p=>new TeamNeed(p.Id,p.Needed)).ToArray();
 public static DatedService FromPlaylist(TeamFile f,Playlist p,DateOnly date){var at=TimeOnly.TryParseExact(p.StartsAt,"HH:mm",out var t)?t:new TimeOnly(10,0);int minutes=Math.Clamp((p.Entries.Sum(e=>e.PlannedSeconds)+59)/60,0,1440);return new(Guid.NewGuid(),p.Id,p.Name,date,[new(Guid.NewGuid(),ServiceTimeKind.Service,"Service",date.ToDateTime(at),minutes==0?75:minutes)],StandardNeeds(f),[],[]);}
 /// <summary>Makes the next few dated services of one kind, each with its own order of service from the template.</summary>
 public static (Workspace Work,TeamFile File,DatedService[] Made) Upcoming(Workspace w,TeamFile f,Guid kind,DateOnly after,int count){
  if(count is <1 or >52)throw new InvalidDataException("Choose 1 to 52 services.");var k=f.Kinds.Single(x=>x.Id==kind);var template=k.Template is Guid id?w.Playlists.FirstOrDefault(p=>p.Id==id)??throw new InvalidDataException("The template for "+k.Name+" is missing. Choose another one."):null;var made=new List<DatedService>();var day=after;
  while(made.Count<count){if(day.DayOfWeek==k.Day&&!f.Services.Any(s=>s.Kind==k.Name&&s.Date==day)){
   var name=ServicePlanner.UniqueName(w,k.Name+", "+day.ToString("MMMM d"));var p=template!=null?ServicePlanner.Instantiate(w,template,name):new Playlist(Guid.NewGuid(),name,[]);var first=k.Times.Where(t=>t.Kind==ServiceTimeKind.Service).Select(t=>t.Clock).FirstOrDefault();if(first!=null)p=p with{StartsAt=first};w=ServicePlanner.WithPlaylist(w,p);
   var s=new DatedService(Guid.NewGuid(),p.Id,name,day,k.Times.Select(t=>new ServiceTime(Guid.NewGuid(),t.Kind,t.Name,day.AddDays(-t.DaysBefore).ToDateTime(TimeOnly.ParseExact(t.Clock,"HH:mm")),t.Minutes)).ToArray(),k.Needs.Length>0?k.Needs:StandardNeeds(f),[],[],k.Name);f=With(f,s);made.Add(s);}day=day.AddDays(1);}
  w.Validate();return(w,f.Validate(),made.ToArray());
 }
 public static ServiceKind KindFrom(DatedService s,string name,Guid? template)=>new(Guid.NewGuid(),name.Trim(),s.Date.DayOfWeek,s.Times.Select(t=>new KindTime(t.Kind,t.Name,Math.Clamp(s.Date.DayNumber-DateOnly.FromDateTime(t.Starts).DayNumber,0,60),t.Starts.ToString("HH:mm"),t.Minutes)).ToArray(),s.Needs,template);
 /// <summary>Moves a service and every one of its times to another day. Replies start again, because people agreed to the old date.</summary>
 public static DatedService MoveTo(DatedService s,DateOnly day){int d=day.DayNumber-s.Date.DayNumber;return d==0?s:s with{Date=day,Times=s.Times.Select(t=>t with{Starts=t.Starts.AddDays(d)}).ToArray(),People=s.People.Select(a=>a with{Status=ReplyStatus.Waiting,Told=null,Replied=null,Reason=""}).ToArray()};}
 /// <summary>Keeps the songs of each service on record, so history survives after an old playlist is deleted.</summary>
 public static TeamFile Remember(TeamFile f,Workspace w){
  var lists=w.Playlists.ToDictionary(p=>p.Id);var library=w.Library.ToDictionary(p=>p.Id);bool changed=false;var next=f.Services.Select(s=>{if(!lists.TryGetValue(s.Playlist,out var p))return s;var songs=Rundown.ResolveEntries(w,p).Where(e=>library.ContainsKey(e.PresentationId)).Select(e=>{var x=library[e.PresentationId];return new PlayedSong(x.Id,x.Title,x.Metadata?.Ccli??"",s.Items.FirstOrDefault(i=>i.Entry==e.Id)?.Key is{Length:>0} k?k:x.Metadata?.Key??"");}).ToArray();if((s.Songs??[]).SequenceEqual(songs))return s;changed=true;return s with{Songs=songs};}).ToArray();return changed?f with{Services=next}:f;
 }
 public static DatedService WithItem(DatedService s,Guid entry,Func<ItemPlan,ItemPlan> edit){var i=edit(s.Items.FirstOrDefault(x=>x.Entry==entry)??new(entry));bool blank=i.Key==""&&i.Leader==null&&(i.Notes??[]).All(n=>n.Text.Trim()=="");var rest=s.Items.Where(x=>x.Entry!=entry);return s with{Items=blank?rest.ToArray():[..rest,i with{Notes=(i.Notes??[]).Where(n=>n.Text.Trim()!="").ToArray()}]};}
 // ---- Reports --------------------------------------------------------------------------
 public static SongUseRow[] SongHistory(TeamFile f,Workspace w,DateOnly today){
  var used=f.Services.SelectMany(s=>(s.Songs??[]).DistinctBy(x=>x.Song).Select(x=>(s.Date,Song:x))).GroupBy(x=>x.Song.Song).ToDictionary(g=>g.Key,g=>g.ToArray());
  return w.Library.Select(p=>{var u=used.GetValueOrDefault(p.Id)??[];var past=u.Where(x=>x.Date<=today).OrderBy(x=>x.Date).ToArray();return new SongUseRow(p.Id,p.Title,past.Length,past.Length>0?past[^1].Date:null,u.Where(x=>x.Date>today).Select(x=>(DateOnly?)x.Date).Min(),past.Length>0?past[^1].Song.Key:"");}).OrderBy(r=>r.Title,StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 public static ServedRow[] Served(TeamFile f,DateOnly from,DateOnly to)=>f.People.Select(p=>{var a=f.Services.Where(s=>s.Date>=from&&s.Date<=to).SelectMany(s=>s.People.Where(x=>x.Person==p.Id).Select(x=>(s.Date,x.Status))).ToArray();int n(ReplyStatus r)=>a.Count(x=>x.Status==r);return new ServedRow(p.Name,n(ReplyStatus.Accepted),n(ReplyStatus.Waiting),n(ReplyStatus.Declined),a.Where(x=>x.Status==ReplyStatus.Accepted).Select(x=>(DateOnly?)x.Date).Max());}).OrderByDescending(r=>r.Accepted).ThenBy(r=>r.Name).ToArray();
 /// <summary>Adds people, teams and positions from another planner. Matches by exact name and never removes anything.</summary>
 public static (TeamFile File,int People,int Positions) Bring(TeamFile f,IEnumerable<PcoHelper> from){
  int people=0,positions=0;static string cut(string s)=>new string(s.Where(c=>!char.IsControl(c)).Take(100).ToArray()).Trim();bool same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);
  foreach(var h in from){var name=cut(h.Name);if(name=="")continue;var who=f.People.FirstOrDefault(p=>same(p.Name,name));if(who==null){who=new(Guid.NewGuid(),name);f=With(f,who);people++;}var at=cut(h.Position);if(at=="")continue;var called=cut(h.Team)==""?"Team":cut(h.Team);
   var team=f.Teams.FirstOrDefault(t=>same(t.Name,called))??new VolunteerTeam(Guid.NewGuid(),called,ServicePlanner.Palette[f.Teams.Length%ServicePlanner.Palette.Length],[],[]);var spot=team.Positions.FirstOrDefault(p=>same(p.Name,at));if(spot==null){spot=new(Guid.NewGuid(),at);team=team with{Positions=[..team.Positions,spot]};positions++;}
   var m=team.Members.FirstOrDefault(x=>x.Person==who.Id)??new(who.Id,[]);if(!m.Positions.Contains(spot.Id))m=m with{Positions=[..m.Positions,spot.Id]};f=With(f,team with{Members=[..team.Members.Where(x=>x.Person!=who.Id),m]});}
  return(f.Validate(),people,positions);
 }
 static string Q(string s){if(s.Length>0&&s[0] is '=' or '+' or '-' or '@')s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 public static string Csv(IEnumerable<IEnumerable<string>> rows)=>string.Concat(rows.Select(r=>string.Join(",",r.Select(c=>Q(c??"")))+"\r\n"));
 public static string NewCode()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
/// <summary>Brings a list of people in from a spreadsheet, including Planning Center's own export.</summary>
public static class PeopleImport{
 public static List<string[]> Table(string text){
  text=text.TrimStart('\uFEFF');var first=text.Split('\n')[0];char sep=first.Count(c=>c=='\t')>first.Count(c=>c==',')?'\t':first.Count(c=>c==';')>first.Count(c=>c==',')?';':',';var rows=new List<string[]>();var row=new List<string>();var cell=new StringBuilder();bool quoted=false;
  for(int i=0;i<text.Length;i++){char c=text[i];if(quoted){if(c=='"'){if(i+1<text.Length&&text[i+1]=='"'){cell.Append('"');i++;}else quoted=false;}else cell.Append(c);}else if(c=='"'&&cell.Length==0)quoted=true;else if(c==sep){row.Add(cell.ToString().Trim());cell.Clear();}else if(c=='\n'){row.Add(cell.ToString().Trim());cell.Clear();if(row.Any(x=>x!=""))rows.Add(row.ToArray());row.Clear();if(rows.Count>5001)throw new InvalidDataException("That list has more than 5,000 people.");}else if(c!='\r')cell.Append(c);}
  if(quoted)throw new InvalidDataException("A quotation mark in that file is never closed.");row.Add(cell.ToString().Trim());if(row.Any(x=>x!=""))rows.Add(row.ToArray());return rows;
 }
 public static (TeamFile File,int Added,int Updated,string[] Skipped) Merge(TeamFile f,string text){
  var rows=Table(text);if(rows.Count<2)throw new InvalidDataException("That file has no people in it. The first row should name the columns.");var head=rows[0].Select(h=>h.ToLowerInvariant().Replace("_"," ").Trim()).ToArray();int col(params string[] names){foreach(var n in names){int i=Array.IndexOf(head,n);if(i>=0)return i;}return -1;}
  int name=col("name","full name"),first=col("given name","first name","nickname"),last=col("last name","surname"),email=col("home email","email","email address","primary email","work email","other email"),phone=col("mobile phone number","phone","mobile phone","phone number","home phone number"),house=col("household name","household"),tags=col("tags");if(name<0&&first<0&&last<0)throw new InvalidDataException("No name column was found. Use Name, or First Name and Last Name.");
  int added=0,updated=0;var skipped=new List<string>();var people=f.People.ToList();
  for(int r=1;r<rows.Count;r++){string at(int i)=>i>=0&&i<rows[r].Length?new string(rows[r][i].Where(c=>!char.IsControl(c)).ToArray()).Trim():"";string cut(string s,int n)=>s.Length>n?s[..n]:s;
   var full=cut(name>=0&&at(name)!=""?at(name):(at(first)+" "+at(last)).Trim(),100);if(full==""){skipped.Add($"Row {r+1}: no name");continue;}var mail=at(email);if(mail!=""&&!Emails.Valid(mail)){skipped.Add($"{full}: the email address was left out");mail="";}
   var same=people.Where(p=>mail!=""&&p.Email.Equals(mail,StringComparison.OrdinalIgnoreCase)&&p.Name.Equals(full,StringComparison.OrdinalIgnoreCase)||p.Name.Equals(full,StringComparison.OrdinalIgnoreCase)&&(p.Email==""||mail=="")).ToArray();if(same.Length>1){skipped.Add($"{full}: more than one person already has that name");continue;}
   var tag=at(tags).Split([',','|',';'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Take(40).Select(t=>cut(t,60)).ToArray();string keep(string fresh,string old)=>fresh!=""?fresh:old;
   if(same.Length==1){var p=same[0];var n=p with{Email=keep(mail,p.Email),Phone=keep(cut(at(phone),40),p.Phone),Household=keep(cut(at(house),100),p.Household),Tags=(p.Tags??[]).Concat(tag).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToArray()};if(n.Email!=p.Email||n.Phone!=p.Phone||n.Household!=p.Household||n.Tags!.Length!=(p.Tags??[]).Length){people[people.IndexOf(p)]=n;updated++;}}
   else{people.Add(new(Guid.NewGuid(),full,mail,cut(at(phone),40),Household:cut(at(house),100),Tags:tag));added++;}
  }return((f with{People=people.ToArray()}).Validate(),added,updated,skipped.ToArray());
 }
}
