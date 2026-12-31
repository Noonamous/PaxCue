using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow{
 internal sealed partial class TeamMode{
  // The list and detail pane keep their proportions on live resize. No form
  // rebuild is needed while someone is typing in a note or a phone number.
  static Grid DirectoryLayout(){
   var grid=new Grid{Margin=new Thickness(10,12,Gutter,12)};
   grid.ColumnDefinitions.Add(new(){Width=new GridLength(.3,GridUnitType.Star),MinWidth=215,MaxWidth=320});
   grid.ColumnDefinitions.Add(new());
   return grid;
  }
  static Grid Columns(StackPanel a,StackPanel b){
   var body=new Grid{Margin=new Thickness(24,0,12,16)};
   body.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star),MinWidth=278});
   body.ColumnDefinitions.Add(new(){Width=new GridLength(28)});
   body.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
   Put(body,a,0);Put(body,b,2);return body;
  }
  static TextBlock DirectoryHeading(string title){
   var heading=Section(title);
   heading.Margin=new Thickness(0,3,0,6);
   return heading;
  }
  FrameworkElement EmptyDirectory(string title,string hint){
   var empty=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,
    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24),MaxWidth=460};
   empty.Children.Add(StaffText(T(title),22,TextMain,true));
   var body=StaffHint(hint);body.FontSize=14;body.Margin=new Thickness(0,8,0,0);empty.Children.Add(body);
   if(tabCommands.Content is WrapPanel actions){
    tabCommands.Content=null;
    actions.Margin=new Thickness(0,14,0,0);
    var primary=actions.Children[actions.Children.Count-1];
    actions.Children.Remove(primary);actions.Children.Insert(0,primary);
    empty.Children.Add(actions);
   }
   return empty;
  }
  void DirectoryTools(Button add,params Button[] other){
   var actions=new WrapPanel{Margin=new Thickness(0,4,6,4)};
   foreach(var item in other){
    item.Margin=new Thickness(0,0,8,0);actions.Children.Add(Quiet(item));
   }
   actions.Children.Add(add);
   tabCommands.Content=actions;
  }
  void PeopleDirectory(Grid grid){
   var left=new DockPanel();
   var label=Caption("Find by name, tag or team");label.Margin=new Thickness(10,2,8,6);
   Above(left,label);
   var box=new TextBox{Text=find,FontSize=14,MinHeight=34,Margin=new Thickness(10,0,8,10)};
   AutomationProperties.SetName(box,T("Find a person"));Above(left,box);
   var host=new ContentControl{Focusable=false};left.Children.Add(host);
   DirectoryTools(ActionButton("Add person",()=>{
    var p=new TeamPerson(Guid.NewGuid(),"New person");person=p.Id;find="";
    Commit(TeamPlanner.With(F,p),"Added. Enter their name.");
   },true),ActionButton("Import…",ImportPeople,tip:"Bring in a spreadsheet"),
    ActionButton("Export…",ExportPeople,tip:"Save a spreadsheet"));
   if(F.People.Length==0)return;
   void rows(){
    bool hit(TeamPerson p)=>find.Trim()==""||p.Name.Contains(find,StringComparison.CurrentCultureIgnoreCase)||
     (p.Tags??[]).Any(t=>t.Contains(find,StringComparison.CurrentCultureIgnoreCase))||
     F.Teams.Any(t=>t.Name.Contains(find,StringComparison.CurrentCultureIgnoreCase)&&TeamPlanner.Belongs(F,t,p.Id));
    var results=F.People.Where(hit).OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase);
    host.Content=ListPane("People",results.Select(p=>(p.Id,p.Name,
     string.Join(", ",new[]{!p.Active?T("Inactive"):TeamPlanner.Away(F,p.Id,Today)!=null?T("Away today"):""}
      .Concat(F.Teams.Where(t=>TeamPlanner.Belongs(F,t,p.Id)).Select(t=>t.Name)).Where(x=>x!="")),
     (Brush?)null)).ToArray(),person,id=>{person=id;Show(2);});
   }
   box.TextChanged+=(_,_)=>{find=box.Text;rows();};
   box.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&box.Text!=""){box.Clear();e.Handled=true;}};
   rows();Put(grid,left,0);
  }
  void TeamDirectory(Grid grid){
   DirectoryTools(ActionButton("Add team",()=>{
    var t=new VolunteerTeam(Guid.NewGuid(),"New team",ServicePlanner.Palette[F.Teams.Length%ServicePlanner.Palette.Length],[],[]);
    group=t.Id;Commit(TeamPlanner.With(F,t),"Added. Name it and add positions.");
   },true),ActionButton("Add usual teams",UsualTeams));
   if(F.Teams.Length==0)return;
   Put(grid,ListPane("Teams",F.Teams.Select(t=>(t.Id,t.Name,
    Detail:$"{F.People.Count(p=>TeamPlanner.Belongs(F,t,p.Id))} people, {t.Positions.Length} positions",
    Mark:(Brush?)ToneOr(t.Color,"#5F7185"))).ToArray(),group,id=>{group=id;Show(3);}),0);
  }

  static FrameworkElement RoleTitle(VolunteerTeam team,TeamPerson person){
   var row=new DockPanel{Margin=new Thickness(0,6,0,0)};
   row.Children.Add(StaffMark(ToneOr(team.Color,"#5F7185")));
   row.Children.Add(StaffText(team.Name+(TeamPlanner.Tagged(team,person)?"  (by tag, any position)":""),14,TextMain,true));
   return row;
  }

  // Show the assignments first. Open just the member being edited. State
  // lives with the scheduling view, never in the team file.
  FrameworkElement Member(VolunteerTeam team,TeamMember member,TeamPerson who,Action<VolunteerTeam> save){
   void put(TeamMember change)=>save(team with{Members=team.Members.Select(y=>y.Person==member.Person?change:y).ToArray()});
   var key=(team.Id,who.Id);
   var outer=new StackPanel{Margin=new Thickness(0,2,0,2)};
   var top=new DockPanel();
   var roles=team.Positions.Where(o=>member.Positions.Contains(o.Id)).Select(o=>o.Name);
   var description=string.Join(", ",roles);
   var title=new StackPanel{Margin=new Thickness(10,3,6,3)};
   title.Children.Add(StaffText(who.Name,15,TextMain,true));
   var summary=StaffText(description,13,TextMuted);
   if(description!="")title.Children.Add(summary);
   var toggle=StaffRow(m.Mini(who.Name,()=>{}),top);
   var fields=new StackPanel{Margin=new Thickness(28,0,0,10)};
   void BuildFields(){
    var options=RoleGrid();
    fields.Children.Add(options);
    foreach(var role in team.Positions){
     var tick=Tick(options,role.Name,member.Positions.Contains(role.Id),on=>put(member with{
      Positions=on?[..member.Positions,role.Id]:member.Positions.Where(y=>y!=role.Id).ToArray()}));
     AutomationProperties.SetName(tick,who.Name+", "+role.Name);
    }
    if(team.Split)Field(fields,"Prefers these services",string.Join(", ",member.Times??[]),
     v=>put(member with{Times=v.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries) is{Length:>0} y?y:null}),
     "Use the names from the service's times, such as Early service");
    var controls=new DockPanel();
    var drop=Quiet(ActionButton("Remove",
     ()=>save(team with{Members=team.Members.Where(y=>y.Person!=member.Person).ToArray()}),tip:"Take "+who.Name+" off the team"));
    drop.Foreground=Bad;
    OnRight(controls,drop);
    var leader=Tick(controls,"Leader",member.Leader,on=>put(member with{Leader=on}));
    AutomationProperties.SetName(leader,who.Name+", "+T("Leader"));
    fields.Children.Add(controls);
   }
   var arrow=Icon("",12,TextMuted);
   top.Children.Add(arrow);
   TextBlock? caption=null;
   if(member.Leader){
    caption=StaffText(T("Leader"),13,Ui.Sky,true);
    caption.Margin=new Thickness(4,0,6,0);OnRight(top,caption);
   }
   top.Children.Add(title);
   void draw(){
    bool opened=openMembers.Contains(key);
    if(opened&&fields.Children.Count==0)BuildFields();
    arrow.Text=opened?"\uE70D":"\uE76C";
    fields.Visibility=opened?Visibility.Visible:Visibility.Collapsed;
    summary.Visibility=opened?Visibility.Collapsed:Visibility.Visible;
    if(caption!=null)caption.Visibility=summary.Visibility;
    AutomationProperties.SetItemStatus(toggle,opened?T("Expanded"):T("Collapsed"));
    AutomationProperties.SetHelpText(toggle,string.Join(", ",new[]{member.Leader?T("Leader"):"",description}.Where(v=>v!="")));
   }
   toggle.Click+=(_,_)=>{if(!openMembers.Remove(key))openMembers.Add(key);draw();};
   draw();
   outer.Children.Add(Ui.Round(toggle,7));
   outer.Children.Add(fields);
   return new Border{Child=outer,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0)};
  }

  void Members(StackPanel body,VolunteerTeam team,Action<VolunteerTeam> save){
   var header=new DockPanel{Margin=new Thickness(0,0,0,6)};
   var free=F.People.Where(p=>team.Members.All(x=>x.Person!=p.Id)).OrderBy(p=>p.Name).ToArray();
   if(free.Length>0){
    Button add=null!;
    add=ActionButton("Add member…",()=>{
     var menu=Anchored(add);
     foreach(var p in free)menu.Items.Add(Item(p.Name,()=>{
      openMembers.Add((team.Id,p.Id));
      save(team with{Members=[..team.Members,new(p.Id,team.Positions.Length==1?[team.Positions[0].Id]:[])]});
     }));
     menu.IsOpen=true;
    });
    OnRight(header,add);
   }
   header.Children.Add(DirectoryHeading("Members"));
   body.Children.Add(header);
   var people=F.People.ToDictionary(p=>p.Id);
   foreach(var member in team.Members.OrderBy(x=>people[x.Person].Name))
    body.Children.Add(Member(team,member,people[member.Person],save));
   if(team.Tags is{Length:>0}){
    var by=F.People.Where(p=>TeamPlanner.Tagged(team,p)).Select(p=>p.Name).ToArray();
    body.Children.Add(Note(by.Length==0?"Nobody has those tags yet.":"By tag: "+string.Join(", ",by)));
   }
   if(F.People.Length==0)body.Children.Add(Note("Add people first."));
  }
 }
}
