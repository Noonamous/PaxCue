using System.Diagnostics;using System.IO;using System.Runtime.InteropServices;using System.Text;using System.Windows.Automation;using Studio.Core;
// Started by tests/Run-Drive.ps1 on an isolated desktop. Drives the real, no-argument launcher from outside.
RehearsalWindows.CheckedDesktop();
var app=args[0];var shots=args[1];Directory.CreateDirectory(shots);var log=new StreamWriter(Path.Combine(shots,"process.txt")){AutoFlush=true};int bad=0;
var theme=args.Length>2&&args[2] is "Pax" or "Classic"?args[2]:null;
var module=Path.GetFullPath(Path.Combine(app,"Release","PaxCue.dll"));
void say(string s){log.WriteLine(s);Console.WriteLine(s);}
void need(bool ok,string what){say((ok?"PASS  ":"FAIL  ")+what);if(!ok)bad++;}
bool until(Func<bool> f,int ms=20000){var t=Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){try{if(f())return true;}catch(ElementNotAvailableException){}catch(COMException){}Thread.Sleep(100);}return false;}
AutomationElement win(string start,int pid=0)=>AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>().SelectMany(w=>new[]{w}.Concat(w.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window)).Cast<AutomationElement>())).FirstOrDefault(w=>w.Current.Name.StartsWith(start)&&w.Current.ClassName=="Window"&&(pid==0||w.Current.ProcessId==pid));
AutomationElement find(AutomationElement w,string name)=>w.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name));
void press(AutomationElement e)=>((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
int[] running()=>Process.GetProcessesByName("dotnet").Where(p=>{try{return p.Id!=Environment.ProcessId&&p.Modules.Cast<ProcessModule>().Any(m=>m.FileName.Equals(module,StringComparison.OrdinalIgnoreCase));}catch{return false;}}).Select(p=>p.Id).ToArray();
void launch(){var i=new ProcessStartInfo("cmd.exe","/d /c \"\""+Path.Combine(app,"Launch PaxCue.cmd")+"\"\""){UseShellExecute=false,CreateNoWindow=true};Process.Start(i).WaitForExit();}
void close(AutomationElement w)=>N.PostMessage((IntPtr)w.Current.NativeWindowHandle,0x10,0,0);
var pref=Path.Combine(app,"Preferences");var mark=Path.Combine(pref,"open-service.json");ServiceMarker read()=>new ServiceMarkerStore(mark).Read();
try{
 // A new folder: setup is offered, and skipping it leaves a working desk.
 launch();AutomationElement setup=null;need(until(()=>(setup=win("PaxCue setup"))!=null),"a new folder opens setup");need(until(()=>find(setup,"Bring earlier settings…")!=null&&find(setup,"Import from ProPresenter…")!=null,5000),"with both ways to bring work over");
 press(find(setup,"Skip setup"));AutomationElement fresh=null;need(until(()=>win("PaxCue setup")==null&&(fresh=win("PaxCue  |  "))!=null),"skipping it opens the desk");close(fresh);need(until(()=>running().Length==0,15000),"and it closes normally");
 // A disposable show and a computer that already finished setup.
 var show=Workspace.Demo() with{Name="Fictional Sunday"};var file=Path.Combine(app,"Shows","Fictional Sunday.presenter.json");Directory.CreateDirectory(Path.GetDirectoryName(file));WorkspaceFiles.SaveAs(file,show,null,true);
 new SessionPreferenceStore(Path.Combine(pref,"session.json")).Write(new(RestoreLast:true,Recent:[new(file,show.Playlists[0].Id)],SetupComplete:true,Theme:theme));
 var t=Stopwatch.StartNew();launch();AutomationElement w=null;need(until(()=>(w=win("PaxCue  |  Fictional Sunday"))!=null),"the no-argument launcher opens the last show");say($"      window after {t.ElapsedMilliseconds} ms");
 need(running().Length==1,"one PaxCue process");int first=w.Current.ProcessId;Thread.Sleep(1500);
 if(!running().Contains(first))throw new InvalidOperationException("Window does not belong to this test copy.");
 say("PASS  testing only the disposable launcher process");
 var settings=find(w,"Settings");
 need((theme=="Pax")== (settings!=null&&settings.Current.AcceleratorKey=="Ctrl+,"),"the "+(theme??"earlier Classic")+" desk opened before recovery");need(!File.Exists(mark),"an untouched show leaves no marker");
 // Second launch.
 t.Restart();launch();need(until(()=>find(w,"PaxCue is already open.")!=null,8000),"a second launch is answered by the open window");need(until(()=>running().Length==1,6000)&&running()[0]==first,"and does not start another desk");
 // Take three slides, then stop the process the hard way.
 for(int i=0;i<3;i++){press(find(w,"Take the next slide"));Thread.Sleep(500);}
 if(!until(()=>read()?.Live!=null,4000)){say("      no marker yet");}
 need(until(()=>read() is{Live:not null} m&&m.Section!="",5000),"the place in the service is on disk within seconds");var before=read();say($"      marker {before?.Title}, {before?.Section}, unsaved {before?.Unsaved}, screens {before?.Screens}");
 Process.GetProcessById(first).Kill();until(()=>running().Length==0);need(File.Exists(mark),"a killed process leaves the marker");
 launch();AutomationElement sheet=null;need(until(()=>(sheet=win("Interrupted service"))!=null),"the next start offers to restore");Thread.Sleep(600);
 need(find(sheet,before.Title+"    "+before.Section)!=null,"it names the slide that was live");
 // Killed again before answering: the offer must still be there.
 foreach(var p in running())Process.GetProcessById(p).Kill();until(()=>running().Length==0);launch();sheet=null;need(until(()=>(sheet=win("Interrupted service"))!=null),"an unanswered offer survives another stop");
 press(find(sheet,"Restore service"));need(until(()=>find(sheet,"Service restored")!=null),"Restore service finishes");Thread.Sleep(300);
 w=win("PaxCue  |  Fictional Sunday");press(find(sheet,"Done"));until(()=>win("Interrupted service")==null);
 press(find(w,"Take the next slide"));need(until(()=>read() is{} m&&m.Live==before.Live&&m.Section==before.Section,8000),"Next shows exactly the slide that was live");
 // Unsaved work: add a slide through the menu, wait for the checkpoint, kill, restore, save path kept.
 press(find(w,"Append Chorus"));need(until(()=>w.Current.Name.EndsWith("*"),5000),"an unsaved change is marked");need(until(()=>read()?.Unsaved==true,8000),"the marker knows about it");
 var recovery=Path.Combine(app,"Recovery");need(until(()=>Directory.Exists(recovery)&&Directory.GetFiles(recovery,"*.recovery2.json").Length>0,40000),"a recovery copy is written");Thread.Sleep(1000);
 foreach(var p in running())Process.GetProcessById(p).Kill();until(()=>running().Length==0);launch();sheet=null;until(()=>(sheet=win("Interrupted service"))!=null);press(find(sheet,"Restore service"));need(until(()=>find(sheet,"Service restored")!=null),"the unsaved service is restored");Thread.Sleep(300);press(find(sheet,"Done"));until(()=>win("Interrupted service")==null);
 w=win("PaxCue  |  Fictional Sunday");need(w!=null&&w.Current.Name.EndsWith("*"),"it is still marked unsaved: "+w?.Current.Name);
 int groups(Workspace d)=>Rundown.Expand(d,d.Playlists[0]).Length;int slides=groups(show);need(groups(WorkspaceFiles.Open(file).Document)==slides,"the saved file was not touched by the restore");
 // File menu popups can be withheld on an inactive desktop. Drive the
 // same Save command from the visible Pax toolbar or the Classic shortcut.
 if(!running().Contains(w.Current.ProcessId))throw new InvalidOperationException("Unrecognized recovery window");
 var save=theme=="Pax"?find(w,"Save workspace (Ctrl+S)"):null;
 if(save!=null)press(save);
 else{
  var anchor=find(w,"Take the next slide");anchor.SetFocus();
  RehearsalWindows.Save((IntPtr)w.Current.NativeWindowHandle,w.Current.ProcessId);
 }
 need(until(()=>groups(WorkspaceFiles.Open(file).Document)==slides+1,11000),"Save writes the recovered work to the same file");
 // Windows signing out, with no screens open.
 int now=w.Current.ProcessId;press(find(w,"Take the next slide"));until(()=>read()?.Live!=null,5000);var tops=new List<IntPtr>();N.EnumWindows((h,l)=>{N.GetWindowThreadProcessId(h,out var pid);if(pid==now)tops.Add(h);return true;},0);
 bool allowed=true;var gone=new List<IntPtr>();foreach(var h in tops){if(N.SendMessageTimeout(h,0x11,0,0,2,10000,out var r)!=0&&r==0&&N.IsWindow(h)){var c=new StringBuilder(200);N.GetClassName(h,c,200);say("      refused by "+c+" after "+string.Join(",",gone));allowed=false;}else{gone.Add(h);}}
 need(allowed,"signing out is not held up when no screen is open");until(()=>running().Length==0,8000);say("      process ended: "+(running().Length==0));need(read()?.Live!=null,"signing out keeps the place for next time");
 foreach(var p in running())Process.GetProcessById(p).Kill();until(()=>running().Length==0);
 // Not now, then a normal close.
 launch();sheet=null;need(until(()=>(sheet=win("Interrupted service"))!=null),"after signing out the service can be resumed");press(find(sheet,"Not now"));until(()=>win("Interrupted service")==null);w=win("PaxCue  |  Fictional Sunday");
 press(find(w,"Take the next slide"));until(()=>read()?.Live!=null,5000);close(w);need(until(()=>running().Length==0,15000),"a normal close ends the process");need(!File.Exists(mark)&&!File.Exists(Path.Combine(pref,"in-use.lock")),"and leaves no marker or lock");
 launch();w=null;until(()=>(w=win("PaxCue  |  Fictional Sunday"))!=null);Thread.Sleep(1500);need(win("Interrupted service")==null,"the next start asks nothing");close(w);until(()=>running().Length==0,15000);
 need(new SessionPreferenceStore(Path.Combine(pref,"session.json")).Read().Theme==(theme??"Classic"),"appearance survives interruptions and sign-out");
 need(!File.Exists(Path.Combine(app,"Logs","unexpected-errors.txt")),"no unexpected errors were recorded");
}catch(Exception e){say("FAIL  "+e);bad++;}
foreach(var p in running())try{Process.GetProcessById(p).Kill();}catch{}
say(bad==0?"ALL PASS":bad+" failed");return bad;
static class N{public delegate bool E(IntPtr h,nint l);
[DllImport("user32.dll")]public static extern bool EnumWindows(E e,nint l);[DllImport("user32.dll")]public static extern int GetWindowThreadProcessId(IntPtr h,out int pid);[DllImport("user32.dll")]public static extern nint SendMessageTimeout(IntPtr h,int m,nint w,nint l,int f,int t,out nint r);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern int GetClassName(IntPtr h,StringBuilder s,int n);[DllImport("user32.dll")]public static extern bool IsWindow(IntPtr h);[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,int m,nint w,nint l);}
