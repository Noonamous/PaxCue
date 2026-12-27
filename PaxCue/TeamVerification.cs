using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
public partial class MainWindow{
 async Task<string> VerifyTeam(Func<Task> settle,Func<string,Task> shots,Action<string> same){
  var folder=Path.GetDirectoryName(TeamPath)!;var workBefore=doc;Must(verify&&folder==Path.Combine(ContentHome,"Team")&&ContentHome!=AppPlaces.Home&&!File.Exists(TeamPath),"team checks use their own temporary file");team=null;teamUndo.Clear();teamRedo.Clear();
  try{
   OpenTeam();var t=teamMode!;await settle();Must(TeamData.People.Length==0,"starts empty");await shots("team-empty");Press(activeEditorMode!,"Add usual teams");await settle();Must(TeamData.Teams.Length==3&&File.Exists(TeamPath),"usual teams saved");Press(activeEditorMode!,"Undo (Ctrl+Z)");Must(TeamData.Teams.Length==0,"undo teams");Press(activeEditorMode!,"Redo (Ctrl+Y)");Must(TeamData.Teams.Length==3,"redo teams");
   var csv=Path.Combine(folder,"people.csv");File.WriteAllText(csv,"First Name,Last Name,Home Email,Household Name\n"+string.Join("\n",new[]{"Ana,Reyes,ana@example.org,Reyes","Ben,Cole,ben@example.org,","Cy,Reyes,cy@example.org,Reyes","Dee,Okafor,dee@example.org,","Eli,Park,eli@example.org,","Fay,Moss,fay@example.org,","Gil,Stone,gil@example.org,","Hana,Ito,hana@example.org,","Ivo,Lund,,","Joy,Adeyemi,joy@example.org,","Kai,Brandt,kai@example.org,","Lea,Fontaine,lea@example.org,"}));t.ImportPeople(csv);await settle();Must(TeamData.People.Length==12,"people import: "+t.Status);
   Guid who(string n)=>TeamData.People.Single(p=>p.Name.StartsWith(n)).Id;var band=TeamData.Teams[0];var tech=TeamData.Teams[1];var door=TeamData.Teams[2];Guid pos(VolunteerTeam x,string n)=>x.Positions.Single(p=>p.Name==n).Id;TeamMember m(string n,VolunteerTeam x,params string[] at)=>new(who(n),at.Select(a=>pos(x,a)).ToArray());
   SaveTeam(TeamPlanner.With(TeamPlanner.With(TeamPlanner.With(TeamData,band with{Members=[m("Ana",band,"Worship leader","Vocals") with{Leader=true},m("Ben",band,"Drums"),m("Cy",band,"Bass"),m("Dee",band,"Keys"),m("Eli",band,"Vocals","Acoustic guitar"),m("Fay",band,"Vocals"),m("Lea",band,"Worship leader")]}),tech with{Members=[m("Gil",tech,"Sound"),m("Hana",tech,"Presentation","Sound")]}),door with{Members=[m("Ivo",door,"Greeter","Usher"),m("Joy",door,"Greeter","Prayer"),m("Kai",door,"Usher")]}));t.Reload();
   // A date, through the window, then fill, answer and practice details.
   t.AddDate();var sheet=t.Sheet!;sheet.UpdateLayout();Press(sheet,"Add");await settle();Must(TeamData.Services.Single() is var s&&s.Playlist==playlist&&s.Date.DayOfWeek==DayOfWeek.Sunday&&s.Times[0].Starts.Hour==10,"service has a date");
   SaveTeam(TeamData with{Away=[new(Guid.NewGuid(),who("Ben"),s.Date.AddDays(-2),s.Date,"Family trip")]});t.Reload();await settle();Press(activeEditorMode!,"Fill all open spots");await settle();DatedService now()=>TeamPlanner.Service(TeamData,s.Id);Must(now().People.Length>=8&&now().People.All(a=>a.Person!=who("Ben"))&&t.Status.Contains("Still open"),"fill from the screen: "+t.Status);
   var one=now().People[0];var two=now().People[1];SaveTeam(TeamPlanner.Reply(TeamPlanner.Reply(TeamData,s.Id,one.Id,ReplyStatus.Accepted),s.Id,two.Id,ReplyStatus.Declined,"Working that day"));t.Reload();var menu=t.ChooseMenu(now(),pos(band,"Drums"));Must(menu.Items.OfType<MenuItem>().First().Header is string h&&h.Contains("Ben Cole")&&h.Contains("Family trip"),"the chooser says why");await shots("team-services");
   var song=doc.Library.First(p=>p.Title=="Steady Light");var entry=doc.Playlists.Single(p=>p.Id==playlist).Entries.First(e=>e.PresentationId==song.Id);var tune=Path.Combine(folder,"demo.mp3");File.WriteAllBytes(tune,[1,2,3]);SaveTeam(TeamPlanner.With(TeamData,new SongInfo(song.Id,72,"4/4","Start with piano only",[new(Guid.NewGuid(),"Demo recording",tune)])));t.Files(song);sheet=t.Sheet!;sheet.UpdateLayout();SaveWindow("team-practice.png",sheet);sheet.Close();
   t.Select(list:true);await settle();var key=Within<TextBox>(activeEditorMode!).Single(b=>AutomationProperties.GetName(b)=="Key for Steady Light");key.Text="E";TestHand.Press(key,Key.Enter);await settle();Must(now().Items.Single().Key=="E"&&doc.Library.Single(p=>p.Id==song.Id).Metadata!.Key==song.Metadata!.Key,"a key for this service only: "+t.Status);SaveTeam(TeamPlanner.With(TeamData,TeamPlanner.WithItem(now(),entry.Id,i=>i with{Leader=who("Ana"),Notes=[new(band.Id,"Build into the second chorus")]})));t.Reload();await shots("team-items");t.Select(list:false);
   // Invitations open a draft and are remembered; nothing is sent.
   string? opened=null;t.Launch=x=>opened=x;t.Invite(now());sheet=t.Sheet!;sheet.UpdateLayout();SaveWindow("team-invite.png",sheet);var asked=now().People.First(a=>a.Status==ReplyStatus.Waiting&&TeamData.People.Single(p=>p.Id==a.Person).Email!="");var name=TeamData.People.Single(p=>p.Id==asked.Person);Press(sheet,"Email "+name.Name);Must(opened!.StartsWith("mailto:"+name.Email)&&now().People.Single(a=>a.Id==asked.Id).Told!=null,"draft opened and noted");sheet.Close();
   // Several weeks.
   SaveTeam(TeamPlanner.With(TeamData,now() with{Kind="Sunday"}) with{Kinds=[TeamPlanner.KindFrom(now(),"Sunday",doc.Playlists.First(p=>p.Template).Id)]});t.CreateSeveral();sheet=t.Sheet!;sheet.UpdateLayout();Within<TextBox>(sheet).First(b=>AutomationProperties.GetName(b)=="How many").Text="3";Press(sheet,"Create");await settle();Must(TeamData.Services.Length==4&&doc.Playlists.Length==workBefore.Playlists.Length+3&&TeamData.Services.Select(x=>x.Date).Distinct().Count()==4,"three more Sundays: "+t.Status);same("creating services");t.Pick(1);await shots("team-weeks");
   t.Pick(2);t.Select(p:who("Ben"));await shots("team-people");t.Pick(3);t.Select(t:band.Id);await shots("team-teams");t.Pick(4);await shots("team-songs");t.Pick(5);await shots("team-reports");t.Pick(0);t.Select(s:s.Id);
   // The volunteer page, driven through this window.
   StartVolunteerPage(IPAddress.Loopback,0);SaveTeam(TeamPlanner.With(TeamData,name with{Code=TeamPlanner.NewCode()}));using(var http=new HttpClient()){var ask=new HttpRequestMessage(HttpMethod.Post,teamServer!.Url+"do/reply"){Content=new StringContent(JsonSerializer.Serialize(new{service=s.Id.ToString("N"),role=asked.Id.ToString("N"),yes=true}))};ask.Headers.Add("X-Volunteer",TeamData.People.Single(p=>p.Id==name.Id).Code);var answer=await http.SendAsync(ask);var text=await answer.Content.ReadAsStringAsync();Must((int)answer.StatusCode==200&&now().People.Single(a=>a.Id==asked.Id).Status==ReplyStatus.Accepted&&text.Contains("\"Live\":{"),"an answer from a phone arrives, with the live item: "+text[..Math.Min(200,text.Length)]);}
   StopVolunteerPage();VolunteerPagePanel();same("the volunteer page");CloseMode();Must(teamMode==null&&activeEditorMode==null,"team closes");
   OpenPlanner();await settle();planner!.PlanList.UnselectAll();await settle();Must(Within<TextBlock>(activeEditorMode!).Any(x=>x.Text=="Who is serving"),"plan shows who is serving");SaveVisual("plan-serving.png",Host);CloseMode();
   // Deleting an order of service keeps its songs on record, and the workspace never holds a contact detail.
   var list=doc.Playlists.Single(p=>p.Id==playlist);Rebase(doc with{Playlists=doc.Playlists.Where(p=>p.Id!=list.Id).ToArray()});Must(now().Songs!.Length==7,"song history kept");Must(!JsonSerializer.Serialize(doc).Contains("example.org"),"no contact details in the workspace");
  }finally{StopVolunteerPage();teamMode?.Sheet?.Close();if(activeEditorMode!=null)CloseMode();team=null;teamUndo.Clear();teamRedo.Clear();}
  return "team, scheduling, invitations, several weeks, practice details and the volunteer page through the real screens";
 }
}
