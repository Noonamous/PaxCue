using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Studio.Core;
namespace PresenterStudio;
public static partial class FeatureTests{
 static void SetUp(Action<bool,string> need){
  const string a=@"\\.\DISPLAY2",b=@"\\.\DISPLAY3",c=@"\\.\DISPLAY4";bool refused(Action run){try{run();return false;}catch(InvalidDataException){return true;}}
  var fresh=ScreenSetup.Suggest([a,b,c],[]);need(fresh.Select(x=>x.Role).SequenceEqual([ScreenRole.Audience,ScreenRole.Stage,ScreenRole.NotUsed]),"setup suggests audience, then stage, then leaves the rest alone");
  var w=Workspace.Demo() with{Displays=null};var one=ScreenSetup.Apply(w,fresh,false);need(one.Displays!.Length==2&&one.Displays[0] is{Stage:false,Name:"Audience",Enabled:true,Device:a}&&one.Displays[1] is{Stage:true,Name:"Stage",Device:b},"setup saves one screen for each choice");
  var kept=one with{Displays=[one.Displays[0] with{Look=one.Looks[0].Name,Rotate=90,Name="Projector"},one.Displays[1]]};var again=ScreenSetup.Suggest([a.ToLowerInvariant(),b],kept.Displays!);need(again[0].Name=="Projector"&&again[0].Role==ScreenRole.Audience,"setup starts from what was saved");
  var same=ScreenSetup.Apply(kept,[again[0] with{SafeMargin=.03},again[1]],false);need(same.Displays!.Length==2&&same.Displays[0].Id==kept.Displays![0].Id&&same.Displays[0] is{Rotate:90,SafeMargin:.03}&&same.Displays[0].Look==kept.Displays[0].Look,"running setup again keeps the look, rotation and identity");
  var swap=ScreenSetup.Apply(kept,[new(a,ScreenRole.Stage,""),new(b,ScreenRole.Audience,"")],false);need(swap.Displays!.Length==4&&swap.Displays.Count(p=>p.Enabled)==2&&swap.Displays.Where(p=>p.Enabled).All(p=>p.Stage==(p.Device==a)),"swapping two screens never leaves both saved on one monitor");
  var back=ScreenSetup.Apply(swap,[new(a,ScreenRole.Audience,"Projector"),new(b,ScreenRole.Stage,"")],false);need(back.Displays!.Length==4&&back.Displays.Single(p=>p.Enabled&&!p.Stage).Id==kept.Displays![0].Id,"swapping back finds the earlier settings");
  need(ScreenSetup.Missing(kept.Displays!,[b]).Single().Name=="Projector"&&!ScreenSetup.Apply(kept,[new(b,ScreenRole.Stage,"")],true).Displays![0].Enabled&&ScreenSetup.Apply(kept,[new(b,ScreenRole.Stage,"")],false).Displays![0].Enabled,"an unplugged screen is only turned off when asked");
  need(refused(()=>ScreenSetup.Apply(w,[new(a,ScreenRole.NotUsed,"")],false))&&refused(()=>ScreenSetup.Apply(w,[new(a,ScreenRole.Stage,""),new(a.ToLowerInvariant(),ScreenRole.Audience,"")],false)),"setup refuses no screens and a repeated screen");
  var color=ScreenSetup.Apply(w,[new(a,ScreenRole.Stage,"",0,new OutputCalibration(RedGain:1.2,TopLeftX:.02))],false).Displays!.Single().Calibration!;need(!color.HasColor&&color.TopLeftX==.02,"a stage screen keeps its corners and drops color correction");
  var twins=ScreenSetup.Apply(w,[new(a,ScreenRole.Audience,""),new(b,ScreenRole.Audience,"")],false);need(twins.Displays!.Select(p=>p.Name).SequenceEqual(["Audience","Audience 2"]),"two audience screens get different names");
  need(!new SessionPreferences().Normalize().SundayView&&(new SessionPreferences() with{SundayView=true}).Normalize().SundayView,"Sunday view is remembered and starts off");
 }
}
public partial class MainWindow{
 async Task<string> VerifySunday(Func<Task> settle,Func<string,Task> shots,Action<string> same){
  var began=doc;bool seen(DependencyObject root,string name)=>Within<Button>(root).Any(b=>b.Shown()&&(Equals(b.Content,name)||AutomationProperties.GetName(b)==name));
  try{
   var zoom=cardWidth;SetSundayView(true);await settle();same("entering Sunday view");await shots("sunday");
   Must(fullOnly.All(e=>!e.Shown())&&sundayBar!.Shown()&&setList.Shown()&&cueScroll!.Shown()&&transportBar!.Shown(),"only the service, slides and transport show");foreach(var n in new[]{"Previous","Next","Clear slide","Black","Full view"})Must(seen(Host,n),"Sunday view shows "+n);foreach(var n in new[]{"Clear all","Add slide","Plan service","Edit","Library","Themes"})Must(!seen(Host,n),"Sunday view hides "+n);
   // A clicker works after a button or the list was clicked, and nothing can be edited.
   int at=engine.Cursor;DispatchOperatorKey(Key.PageDown,ModifierKeys.None,false,OperatorInputFocus.Navigation);Must(engine.Cursor==at+1,"next from anywhere");DispatchOperatorKey(Key.Left,ModifierKeys.None,false,OperatorInputFocus.Navigation);Must(engine.Cursor==at,"previous from anywhere");
   foreach(var k in new[]{Key.P,Key.Z,Key.F,Key.O,Key.L})DispatchOperatorKey(k,ModifierKeys.Control,false,OperatorInputFocus.Show);Must(activeEditorMode==null&&ReferenceEquals(doc,began),"editing keys do nothing");
   var id=setList.SelectedItem;setList.SelectedItem=setList.Items.OfType<SetRow>().First();Attempt(RemoveSelectedEntry);Must(ReferenceEquals(doc,began)&&state.Text.Contains("Full view"),"nothing can be removed: "+state.Text);setList.SelectedItem=id;
   Press(transportBar!,"Black");Must(engine.State.AudienceBlack&&blackLabel!.Text=="End black","black");await shots("sunday-black");
   Must(nothingWords.Text==T("Audience preview is black")&&nowText.Text.StartsWith(T("Blackout")+"   ",StringComparison.Ordinal),"black preview and transport must not imply physical screen confirmation");
   Press(transportBar!,"Black");Must(!engine.State.AudienceBlack&&blackLabel!.Text=="Black"&&!nowText.Text.StartsWith(T("Blackout")+"   ",StringComparison.Ordinal),"end black");Press(transportBar!,"Clear slide");Must(!engine.State.Layers.ContainsKey(Plane.Slide),"clear");engine.Take(3);
   Press(sundayBar!,"Full view");await settle();Must(!sundayView&&fullOnly.All(e=>e.Visibility==Visibility.Visible)&&!sundayBar!.Shown()&&cardWidth==zoom,"full view comes back as it was");
   // A saved screen that is not connected is named, and nothing opens in its place.
   Rebase(doc with{Displays=[new(Guid.NewGuid(),"Projector",false,@"\\.\DISPLAY97")]});engine.Take(3);SetSundayView(true);await settle();Must(sundayScreens!.Shown()&&sundayScreenText!.Text=="0 of 1 screens on","screens still off: "+sundayScreenText?.Text);Press(sundayBar!,"Turn on screens");Must(outputs.Count==0&&state.Text.Contains("Projector is not connected"),"missing screen named: "+state.Text);SetSundayView(false);

   // Guided setup with pretend monitors; the test windows stay invisible here.
   LoadWorkspace(began,began.Playlists[0].Id);engine.Take(3);var live=engine.State;FoundScreen own=new(@"\\.\DISPLAY1",1920,1080,true),wall=new(@"\\.\DISPLAY97",1920,1080,false),band=new(@"\\.\DISPLAY98",1280,720,false);var found=new[]{own};
   SetUpScreens(()=>found);var g=screenGuide!;void draw()=>g.Sheet.UpdateLayout();draw();Must(seen(g.Sheet,"Open Windows display settings"),"one screen explains what to do");SaveWindow("setup-one-screen.png",g.Sheet);Press(g.Sheet,"Look again");draw();Must(g.Tests.Count==0&&g.Step==1,"still one screen");
   found=[own,wall,band];Press(g.Sheet,"Look again");draw();Must(g.Tests.Count==0&&g.Choices.Length==2,"nothing shows until asked");Press(g.Sheet,"Show a number on each screen");draw();Must(g.Tests.Keys.Order().SequenceEqual([wall.Device,band.Device])&&!g.Tests.ContainsKey(own.Device),"numbers on the other screens only");SaveWindow("setup-find.png",g.Sheet);SaveVisual("setup-number.png",(FrameworkElement)g.Tests[wall.Device].Content);
   var picks=Within<ComboBox>(g.Sheet).ToArray();picks[0].SelectedIndex=0;picks[1].SelectedIndex=0;Press(g.Sheet,"Show test pattern");Must(g.Step==1,"needs one screen");picks[0].SelectedIndex=1;picks[1].SelectedIndex=2;Press(g.Sheet,"Show test pattern");draw();Must(g.Step==2&&g.Tests.Count==2&&g.Tests.Values.All(x=>((Surface)x.Content).TestPattern),"patterns up");
   Press(g.Sheet,"Make the picture smaller on Audience 2");draw();Press(g.Sheet,"Make the picture smaller on Audience 2");draw();Within<TextBox>(g.Sheet).First(b=>AutomationProperties.GetName(b)=="Name for screen 2").Text="Main projector";Must(g.Choices[0] is{SafeMargin:.01,Name:"Main projector"},"size and name kept");SaveWindow("setup-check.png",g.Sheet);SaveVisual("setup-pattern.png",(FrameworkElement)g.Tests[wall.Device].Content);
   Press(g.Sheet,"The pictures look right");draw();Must(g.Tests.Count==0&&ReferenceEquals(doc,began),"patterns gone and nothing saved yet");SaveWindow("setup-save.png",g.Sheet);Press(g.Sheet,"Save layout");draw();Must(doc.Displays is{Length:2} d&&d[0] is{Name:"Main projector",Stage:false,SafeMargin:.01}&&d[1].Stage&&outputs.Count==0&&engine.State.Current==live.Current&&engine.State.Layers.Count==live.Layers.Count,"saved without opening or changing anything");SaveWindow("setup-done.png",g.Sheet);Press(g.Sheet,"Done");Must(screenGuide==null,"guide closed");UndoDraft();Must((doc.Displays??[]).Length==(began.Displays??[]).Length,"one undo step");
   // Closing part way takes every test picture with it.
   SetUpScreens(()=>found);g=screenGuide!;draw();Press(g.Sheet,"Show test pattern");var tests=g.Tests.Values.ToArray();g.Sheet.Close();Must(tests.Length==2&&tests.All(x=>!x.Shown())&&screenGuide==null,"closing clears the test pictures");
  }finally{screenGuide?.Sheet.Close();if(sundayView)SetSundayView(false);LoadWorkspace(began,began.Playlists[0].Id);}
  return "Sunday view and guided screen setup through the real screens";
 }
}
