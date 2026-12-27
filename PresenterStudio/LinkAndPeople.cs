using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using Studio.Core;
namespace PresenterStudio;
// Linking computers, buttons on this computer, and who may change the service.
public partial class MainWindow{
 LinkFollower? follower;readonly List<LinkLeader> leaders=[];LinkCue? lastLink;long lastLinkTake;ButtonPipe? buttonPipe;
 void SyncLink(Snapshot s){
  if(leaders.Count==0)return;LinkCue? now=s.AudienceBlack?new("black"):!s.Layers.ContainsKey(Plane.Slide)?new("clear"):engine.Cursor>=0&&engine.Cursor<engine.Sequence.Count?LinkMatch.Describe(engine.Sequence,engine.Cursor):null;
  if(now==null||now==lastLink&&s.TakeSerial==lastLinkTake)return;lastLink=now;lastLinkTake=s.TakeSerial;foreach(var l in leaders)l.Send(now);
 }
 void FollowLink(LinkCue c)=>Dispatcher.BeginInvoke(()=>Attempt(()=>{
  switch(c.Kind){case "black":ManualBlack();break;case "clear":ManualClear();break;case "take":int i=LinkMatch.Find(engine.Sequence,c);if(i<0||engine.Sequence[i].Cue.Disabled)state.Text=$"The leading computer shows {c.Title}, slide {c.SlideInSong}. This service does not have that exact slide, so nothing changed here.";else ManualTake(i);break;}}));
 void StopLink(){follower?.Dispose();follower=null;foreach(var l in leaders)l.Dispose();leaders.Clear();lastLink=null;}
 void Lead(IPEndPoint[] to,string code){StopLink();foreach(var e in to)leaders.Add(new(e.Address,e.Port,code));SyncLink(engine.State);}
 static IPAddress[] PrivateAddresses()=>System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(x=>x.Address).Where(RemoteScope.PrivateV4).Distinct().ToArray();
 void LinkPanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("Link computers",panel,600,620);panel.Children.Add(Note("Open the same service on each computer. Only matching slides advance. Closing PaxCue ends the link."));
  var code=new TextBox{MaxLength=100};
  panel.Children.Add(StaffInput("Link code, the same on every computer",code));
  var status=Note("");status.Margin=new Thickness(0,12,0,10);
  System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
  var stop=Btn("Stop linking",StopLink);stop.Click+=(_,_)=>show();
  panel.Children.Add(StaffHeading("Follow another computer"));var mine=new ComboBox{ItemsSource=PrivateAddresses(),SelectedIndex=0};System.Windows.Automation.AutomationProperties.SetName(mine,T("This computer’s address"));var follow=Btn("Follow on this address",()=>{if(mine.SelectedItem is not IPAddress a)throw new InvalidOperationException("This computer is not on a private network.");StopLink();follower=new(a,49320,code.Text,FollowLink);show();});var followRow=new DockPanel{Margin=new Thickness(0,0,0,6)};follow.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(follow,Dock.Right);followRow.Children.Add(follow);followRow.Children.Add(mine);panel.Children.Add(followRow);if(mine.Items.Count==0){follow.IsEnabled=false;panel.Children.Add(Note("This computer is not on a private network."));}panel.Children.Add(Note("Windows may ask to allow PaxCue on your private network the first time."));
  panel.Children.Add(StaffHeading("Lead other computers"));var to=new TextBox{AcceptsReturn=true,MinHeight=60};System.Windows.Automation.AutomationProperties.SetName(to,"Addresses to lead");panel.Children.Add(Label("Their addresses, one per line"));panel.Children.Add(to);var lead=Btn("Lead these computers",()=>{var list=to.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(t=>IPAddress.TryParse(t,out var a)&&RemoteScope.AllowedBind(a)?new IPEndPoint(a,49320):throw new InvalidDataException(t+" is not a private network address.")).ToArray();if(list.Length is 0 or >10)throw new InvalidDataException("Enter one to ten addresses.");Lead(list,code.Text);show();});lead.HorizontalAlignment=HorizontalAlignment.Left;lead.Margin=new Thickness(0,8,0,0);panel.Children.Add(lead);
  void show(){
   bool active=follower!=null||leaders.Count>0;
   stop.Visibility=active?Visibility.Visible:Visibility.Collapsed;
   status.Text=follower!=null?follower.Status:leaders.Count>0?string.Join("\n",leaders.Select(l=>l.Status)):T("Not linked");
  }
  panel.Children.Add(status);
  var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(row);
  row.Children.Add(stop);row.Children.Add(Btn("Close",w.Close));var poll=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};poll.Tick+=(_,_)=>show();poll.Start();w.Closed+=(_,_)=>poll.Stop();show();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();w.UpdateLayout();SaveWindow("link-computers.png",w);w.Close();}else w.ShowDialog();
 }
 void SetButtons(bool on){buttonPipe?.Dispose();buttonPipe=on?new(HandleRemote):null;}
 // People. This prevents accidents during a service; it is not a lock against someone who can reach the files.
 OperatorAccount? currentOperator;
 OperatorAccount? person{
  get=>currentOperator;
  set{
   if(currentOperator!=value){
    CancelPendingWrites();
    ForgetCueCapture();
   }
   currentOperator=value;
  }
 }
 bool MayEdit=>(sessionPrefs.People??[]).Length==0||person?.Role==OperatorRole.Everything;
 void RequireEditing(){if(sundayView)throw new InvalidOperationException("Sunday view only runs the service. Choose Full view to make changes.");if(!MayEdit)throw new InvalidOperationException("This computer is set to run the service only. Sign in from File > People to make changes.");}
 Window? peopleWindow;
 void PeoplePanel(){
  var panel=new StackPanel{Margin=new Thickness(20)};var w=Dialog("People",panel,560,620);peopleWindow=w;w.Closed+=(_,_)=>peopleWindow=null;var body=new StackPanel();var status=Note("");
  status.Foreground=Bad;
  System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Assertive);
  void draw(){
   body.Children.Clear();var people=sessionPrefs.People??[];if(people.Length==0)body.Children.Add(Note("Everyone can edit until you add a person. The first person needs full access."));
   else{body.Children.Add(Note(person==null?"Nobody is signed in, so the service can be run but not changed.":$"{person.Name} is signed in and can "+(person.Role==OperatorRole.Everything?"change everything.":"run the service.")));var who=new ComboBox{ItemsSource=people,ItemTemplate=NamedTemplate("Name"),SelectedIndex=0};var pin=new PasswordBox{MinHeight=28,MaxLength=60};body.Children.Add(StaffPair(StaffInput("Sign in",who),StaffInput("PIN",pin)));var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};body.Children.Add(row);row.Children.Add(Primary(Btn("Sign in",()=>{var a=(OperatorAccount)who.SelectedItem;if(!a.Opens(pin.Password)){pin.Clear();pin.Focus();status.Text=T("That PIN is not right.");return;}person=a;status.Text="";draw();})));if(person!=null)row.Children.Add(Btn("Sign out",()=>{person=null;status.Text="";draw();}));}
   if(!MayEdit)return;body.Children.Add(StaffHeading("Add a person"));var name=new TextBox{MaxLength=60};System.Windows.Automation.AutomationProperties.SetName(name,"Name");var role=new ComboBox{ItemsSource=new[]{T("Can change everything"),T("Can only run the service")},SelectedIndex=people.Length==0?0:1};var code=new PasswordBox{MinHeight=28,MaxLength=60};body.Children.Add(StaffPair(StaffInput("Name",name),StaffInput("PIN, at least 4 characters",code)));body.Children.Add(StaffInput("Access",role));
   var add=Btn("Add",()=>{try{AddPerson(name.Text,role.SelectedIndex==0?OperatorRole.Everything:OperatorRole.RunService,code.Password);status.Text="";draw();}catch(InvalidDataException e){status.Text=e.Message;}});add.HorizontalAlignment=HorizontalAlignment.Left;add.Margin=new Thickness(0,8,0,0);body.Children.Add(people.Length==0?Primary(add):add);
   if(people.Length>0){
    body.Children.Add(StaffHeading("People"));
    foreach(var p in people){
     var line=new DockPanel{Margin=new Thickness(0,4,0,4)};
     var remove=Mini("Remove",()=>{
      try{var left=OperatorAccount.Check(people.Where(x=>x!=p).ToArray());sessionPrefs=sessionPrefs with{People=left};if(person==p)person=null;StorePreferences();status.Text="";draw();}
      catch(InvalidDataException e){status.Text=e.Message;}
     },"Remove "+p.Name);
     remove.Margin=new Thickness(10,0,0,0);DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);
     var access=StaffText(T(p.Role==OperatorRole.Everything?"Can change everything":"Can only run the service"),12,TextMuted);
     DockPanel.SetDock(access,Dock.Right);line.Children.Add(access);
     line.Children.Add(StaffText(p.Name,13,TextMain,p==person));
     body.Children.Add(new Border{Child=line,BorderBrush=Divider,BorderThickness=new Thickness(0,1,0,0)});
    }
   }
  }
  panel.Children.Add(status);panel.Children.Add(body);var recovery=Note("A forgotten PIN requires resetting local preferences. Close PaxCue and back up Preferences before removing session.json.");recovery.Margin=new Thickness(0,12,0,0);panel.Children.Add(recovery);draw();if(verify){w.Opacity=0;w.ShowActivated=false;w.Show();}else w.ShowDialog();
 }
 void AddPerson(string name,OperatorRole role,string pin){var a=OperatorAccount.Create(name,role,pin);bool first=(sessionPrefs.People??[]).Length==0;sessionPrefs=sessionPrefs with{People=OperatorAccount.Check([..(sessionPrefs.People??[]),a])};if(first)person=a;StorePreferences();}
}
