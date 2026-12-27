using System.Security.Cryptography;
using System.Text.Json;
namespace Studio.Core;
// People, teams and service scheduling. This is kept in its own file, never inside a workspace, so
// names and phone numbers cannot travel with a show, a shared library or a portable package.
public enum ReplyStatus{Waiting,Accepted,Declined}
public enum ServiceTimeKind{Service,Rehearsal,Other}
public enum FamilyWish{NoPreference,Together,Apart}
public sealed record TeamPerson(Guid Id,string Name,string Email="",string Phone="",string Notes="",bool Active=true,string Household="",FamilyWish Family=FamilyWish.NoPreference,int MostPerMonth=0,string[]? Tags=null,string Code="");
public sealed record TeamPosition(Guid Id,string Name,int Needed=1);
/// <summary>Times holds the service names this person prefers, for teams that split a day's services between people.</summary>
public sealed record TeamMember(Guid Person,Guid[] Positions,bool Leader=false,string[]? Times=null);
/// <summary>With tags set, everyone who has all of them belongs, in any position, without being listed.</summary>
public sealed record VolunteerTeam(Guid Id,string Name,string Color,TeamPosition[] Positions,TeamMember[] Members,bool Split=false,string[]? Tags=null);
public sealed record TimeOff(Guid Id,Guid Person,DateOnly From,DateOnly To,string Reason="",int EveryWeeks=0,DateOnly? Until=null){
 public bool Covers(DateOnly d){
  if(EveryWeeks==0)return d>=From&&d<=To;if(d<From||Until is DateOnly u&&d>u)return false;int cycle=EveryWeeks*7,length=To.DayNumber-From.DayNumber;return (d.DayNumber-From.DayNumber)%cycle<=length;
 }
}
public sealed record ServiceTime(Guid Id,ServiceTimeKind Kind,string Name,DateTime Starts,int Minutes=60,Guid[]? Teams=null){public DateTime Ends=>Starts.AddMinutes(Minutes);}
public sealed record TeamNeed(Guid Position,int Count,bool SignUp=false);
public sealed record Assignment(Guid Id,Guid Person,Guid Position,ReplyStatus Status=ReplyStatus.Waiting,string Reason="",DateTime? Told=null,DateTime? Replied=null,Guid[]? Times=null);
public sealed record TeamNote(Guid Team,string Text);
public sealed record ItemPlan(Guid Entry,string Key="",Guid? Leader=null,TeamNote[]? Notes=null);
public sealed record PlayedSong(Guid Song,string Title,string Ccli,string Key);
public sealed record DatedService(Guid Id,Guid Playlist,string Name,DateOnly Date,ServiceTime[] Times,TeamNeed[] Needs,Assignment[] People,ItemPlan[] Items,string Kind="",string Series="",TeamNote[]? Notes=null,PlayedSong[]? Songs=null){
 public DateTime Starts=>Times.Where(t=>t.Kind==ServiceTimeKind.Service).Select(t=>(DateTime?)t.Starts).Min()??Date.ToDateTime(TimeOnly.MinValue);
}
public sealed record SongFile(Guid Id,string Name,string Place){public bool Web=>Place.StartsWith("https://",StringComparison.OrdinalIgnoreCase);}
public sealed record SongInfo(Guid Song,int Bpm=0,string Meter="",string Notes="",SongFile[]? Files=null);
public sealed record KindTime(ServiceTimeKind Kind,string Name,int DaysBefore,string Clock,int Minutes);
/// <summary>A repeating kind of service: when it happens, who it needs, and the service template its order comes from.</summary>
public sealed record ServiceKind(Guid Id,string Name,DayOfWeek Day,KindTime[] Times,TeamNeed[] Needs,Guid? Template=null);
public sealed record TeamFile(int Version,TeamPerson[] People,VolunteerTeam[] Teams,TimeOff[] Away,DatedService[] Services,SongInfo[] Songs,ServiceKind[] Kinds){
 public static TeamFile Empty=>new(1,[],[],[],[],[],[]);
 static void Check([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)]bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static bool Text(string? s,int max,bool lines=false)=>s!=null&&s.Length<=max&&!s.Any(c=>char.IsControl(c)&&!(lines&&c is '\n' or '\r' or '\t'));
 static bool Unique(IEnumerable<Guid> ids){var a=ids.ToArray();return a.All(x=>x!=Guid.Empty)&&a.Distinct().Count()==a.Length;}
 public TeamFile Validate(){
  Check(Version==1,"This team file was made by a newer PaxCue.");Check(People!=null&&Teams!=null&&Away!=null&&Services!=null&&Songs!=null&&Kinds!=null,"The team file is incomplete.");Check(People!.Length<=5000&&Teams!.Length<=200&&Away!.Length<=20000&&Services!.Length<=5000&&Songs!.Length<=20000&&Kinds!.Length<=100,"The team file is too large.");
  Check(People.All(p=>p!=null&&p.Code!=null)&&Teams.All(t=>t!=null&&t.Positions!=null&&t.Members!=null)
   &&Away.All(x=>x!=null)&&Services.All(s=>s!=null&&s.People!=null&&s.Items!=null)
   &&Songs.All(s=>s!=null)&&Kinds.All(k=>k!=null&&k.Times!=null),"The team file is missing required details.");
  Check(Unique(People.Select(p=>p.Id))&&Unique(Teams.Select(t=>t.Id))&&Unique(Teams.SelectMany(t=>t.Positions).Select(p=>p.Id))&&Unique(Away.Select(a=>a.Id))&&Unique(Services.Select(s=>s.Id))&&Unique(Songs.Select(s=>s.Song))&&Unique(Kinds.Select(k=>k.Id)),"The team file repeats an item.");
  foreach(var p in People)Check(Text(p.Name,100)&&p.Name.Trim()!=""&&Text(p.Email,200)&&(p.Email==""||Emails.Valid(p.Email))&&Text(p.Phone,40)&&Text(p.Notes,2000,true)&&Text(p.Household,100)&&p.MostPerMonth is >=0 and <=31&&Enum.IsDefined(p.Family)&&(p.Tags??[]).Length<=40&&(p.Tags??[]).All(t=>Text(t,60)&&t.Trim()!="")&&(p.Code==""||p.Code.Length==32&&p.Code.All(char.IsAsciiHexDigit)),"Check the details for "+(string.IsNullOrWhiteSpace(p.Name)?"the person without a name":p.Name)+".");
  Check(People.Where(p=>p.Code!="").Select(p=>p.Code).Distinct().Count()==People.Count(p=>p.Code!=""),"Two people share a private link.");
  var people=People.Select(p=>p.Id).ToHashSet();var positions=Teams.SelectMany(t=>t.Positions).Select(p=>p.Id).ToHashSet();var teams=Teams.Select(t=>t.Id).ToHashSet();bool needs(TeamNeed[] n)=>n!=null&&n.Length<=500&&n.All(x=>positions.Contains(x.Position)&&x.Count is >=0 and <=200)&&n.Select(x=>x.Position).Distinct().Count()==n.Length;bool notes(TeamNote[]? n)=>(n??[]).All(x=>(x.Team==Guid.Empty||teams.Contains(x.Team))&&Text(x.Text,4000,true));
  foreach(var t in Teams){var own=t.Positions.Select(p=>p.Id).ToHashSet();Check(Text(t.Name,100)&&t.Name.Trim()!=""&&System.Text.RegularExpressions.Regex.IsMatch(t.Color??"","^#[0-9A-Fa-f]{6}$")&&t.Positions.Length<=100&&t.Positions.All(p=>Text(p.Name,100)&&p.Name.Trim()!=""&&p.Needed is >=0 and <=200)&&t.Members.Select(m=>m.Person).Distinct().Count()==t.Members.Length&&t.Members.All(m=>people.Contains(m.Person)&&m.Positions.All(own.Contains)),"Check the team "+t.Name+".");}
  foreach(var a in Away)Check(people.Contains(a.Person)&&a.To>=a.From&&Text(a.Reason,300)&&a.EveryWeeks is >=0 and <=52&&(a.EveryWeeks==0||a.To.DayNumber-a.From.DayNumber<a.EveryWeeks*7),"Check the time away dates.");
  foreach(var s in Services){
   Check(Text(s.Name,200)&&s.Name.Trim()!=""&&Text(s.Kind,100)&&Text(s.Series,200)&&s.Times!=null&&s.Times.Length<=40&&Unique(s.Times.Select(t=>t.Id))&&s.Times.All(t=>Text(t.Name,100)&&t.Minutes is >=1 and <=1440&&Enum.IsDefined(t.Kind))&&needs(s.Needs)&&notes(s.Notes),"Check the service "+s.Name+".");var times=s.Times!.Select(t=>t.Id).ToHashSet();
   Check(Unique(s.People.Select(a=>a.Id))&&s.People.All(a=>people.Contains(a.Person)&&positions.Contains(a.Position)&&Enum.IsDefined(a.Status)&&Text(a.Reason,300)&&(a.Times??[]).All(times.Contains))&&s.People.Select(a=>(a.Person,a.Position)).Distinct().Count()==s.People.Length,"Check who is scheduled for "+s.Name+".");
   Check(s.Items.Select(i=>i.Entry).Distinct().Count()==s.Items.Length&&s.Items.All(i=>Text(i.Key,12)&&(i.Leader==null||people.Contains(i.Leader.Value))&&notes(i.Notes)),"Check the item details for "+s.Name+".");
  }
  foreach(var i in Songs)Check(i.Bpm is >=0 and <=400&&Text(i.Meter,10)&&Text(i.Notes,4000,true)&&(i.Files??[]).Length<=100&&(i.Files??[]).All(f=>Text(f.Name,200)&&f.Name.Trim()!=""&&(f.Web?Uri.TryCreate(f.Place,UriKind.Absolute,out _):SongFiles.Local(f.Place))),"Check a song's rehearsal files.");
  foreach(var k in Kinds)Check(Text(k.Name,100)&&k.Name.Trim()!=""&&Enum.IsDefined(k.Day)&&needs(k.Needs)&&k.Times.Length is >=1 and <=40&&k.Times.All(t=>Text(t.Name,100)&&t.DaysBefore is >=0 and <=60&&t.Minutes is >=1 and <=1440&&TimeOnly.TryParseExact(t.Clock,"HH:mm",out _)),"Check the service type "+k.Name+".");return this;
 }
}
public static class Emails{public static bool Valid(string s)=>s.Length<=200&&System.Text.RegularExpressions.Regex.IsMatch(s,@"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$");}
public static class SongFiles{
 public static readonly string[] Sound=[".mp3",".m4a",".wav",".aac",".wma"],Paper=[".pdf",".png",".jpg",".jpeg",".txt"];
 public static bool Local(string p){try{return LocalPath.Is(p)&&p.Length<=400&&(Sound.Contains(Path.GetExtension(p).ToLowerInvariant())||Paper.Contains(Path.GetExtension(p).ToLowerInvariant()));}catch(ArgumentException){return false;}}
 public static string Type(string p)=>Path.GetExtension(p).ToLowerInvariant() switch{".mp3"=>"audio/mpeg",".m4a"=>"audio/mp4",".aac"=>"audio/aac",".wav"=>"audio/wav",".wma"=>"audio/x-ms-wma",".pdf"=>"application/pdf",".png"=>"image/png",".jpg" or ".jpeg"=>"image/jpeg",_=>"text/plain; charset=utf-8"};
}
/// <summary>Reads and writes the team file. A change made by another copy of the program is never overwritten.</summary>
public sealed class TeamStore(string path){
 const int Limit=30_000_000;string? hash;public string Path=>path;
 public TeamFile Read(){
  if(!File.Exists(path)){hash=null;return TeamFile.Empty;}if(new FileInfo(path).Length>Limit)throw new InvalidDataException("The team file is too large.");var data=File.ReadAllBytes(path);TeamFile f;
  try{f=(JsonSerializer.Deserialize<TeamFile>(data)??throw new JsonException()).Validate();}catch(JsonException){throw new InvalidDataException("The team file is damaged. A copy of the version before it is in the same folder, named team.previous.json.");}hash=Convert.ToHexString(SHA256.HashData(data));return f;
 }
 public void Write(TeamFile f){
  f.Validate();var data=JsonSerializer.SerializeToUtf8Bytes(f);if(data.Length>Limit)throw new InvalidDataException("The team file is too large.");Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
  string? now=File.Exists(path)?Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))):null;if(now!=hash)throw new IOException("The team file was changed by another copy of PaxCue. Close and reopen Team to see those changes.");
  var temp=path+"."+Guid.NewGuid().ToString("N")+".writing";try{using(var o=new FileStream(temp,FileMode.CreateNew)){o.Write(data);o.Flush(true);}if(now!=null)File.Copy(path,System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,"team.previous.json"),true);File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}hash=Convert.ToHexString(SHA256.HashData(data));
 }
}
