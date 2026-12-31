#if !MAC
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace PresenterStudio;

public partial class MainWindow
{
    // Post to the verified rehearsal process only. Never synthesize desktop input.
    // The unattended path runs on a newly created, noninteractive test desktop.
    static class MenuRehearsal
    {
        [StructLayout(LayoutKind.Sequential)]
        struct InputStamp { public uint Size,Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputStamp info);
        [DllImport("user32.dll")] static extern IntPtr GetFocus();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code,uint map);
        [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool Post(IntPtr window,uint msg,IntPtr key,IntPtr data);

        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(
            IntPtr obj,int index,System.Text.StringBuilder result,int size,out int required);

        internal static bool PrivateDesktop()
        {
            var name=new System.Text.StringBuilder(128);
            const string prefix="PaxCueCheck";
            return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,2*name.Capacity,out _) &&
                name.ToString().StartsWith(prefix,StringComparison.Ordinal) &&
                Guid.TryParseExact(name.ToString()[prefix.Length..],"N",out _);
        }

        internal static uint IdleStamp()
        {
            var stamp=new InputStamp{Size=(uint)Marshal.SizeOf<InputStamp>()};
            if(!GetLastInputInfo(ref stamp)||unchecked((uint)Environment.TickCount-stamp.Tick)<45000)
                throw new InvalidOperationException("Left monitor check deferred while the workstation is in use.");
            return stamp.Tick;
        }
        internal static void Key(uint code)
        {
            var focus=GetFocus();
            if(code is not (0x5D or 0x28 or 0x27 or 0x25 or 0x1B or 0x26 or 0x23 or 0x0D or 0x21 or 0x22)||focus==IntPtr.Zero||
                GetWindowThreadProcessId(focus,out uint owner)==0||owner!=Environment.ProcessId)
                throw new InvalidOperationException("No keyboard focus in the rehearsal process.");
            int flags=1|((int)MapVirtualKey(code,0)<<16);
            if(code is not (0x1B or 0x0D))flags|=1<<24;
            if(!Post(focus,0x100,(IntPtr)code,(IntPtr)flags)||
               !Post(focus,0x101,(IntPtr)code,(IntPtr)(flags|unchecked((int)0xC0000000))))
                throw new InvalidOperationException("Could not dispatch a local menu key.");
        }
    }

    Task<string> VerifyLeftMenu()=>VerifyMenuNavigation(visible:true);
    Task<string> VerifySlideMenuKeys()=>VerifyMenuNavigation(visible:false);

    async Task<string> VerifyMenuNavigation(bool visible)
    {
        var folder=VerificationFiles.Folder;
        Must(verify&&folder!=AppContext.BaseDirectory&&ContentHome!=Studio.Core.AppPlaces.Home&&
            outputs.Count==0&&savedWorkspace==null,"requires a disposable rehearsal directory and no outputs");
        Must(visible?Environment.GetCommandLineArgs().Contains("--seen"):MenuRehearsal.PrivateDesktop(),
            "requires the isolated test desktop or an explicit left-monitor request");
        var handle=new WindowInteropHelper(this).Handle;
        var left=Forms.Screen.AllScreens.Where(s=>!s.Primary&&s.WorkingArea.Right<=0)
            .OrderBy(s=>s.WorkingArea.Left).FirstOrDefault();
        var screen=left??(visible?throw new InvalidOperationException("No secondary display to the left"):Forms.Screen.FromHandle(handle));
        var area=screen.WorkingArea;
        int width=Math.Min(area.Width-60,1440),height=Math.Min(area.Height-60,860);
        Must(width>=1060&&height>=640,"monitor has insufficient room");
        Must(SetWindowPos(handle,IntPtr.Zero,area.Left+(area.Width-width)/2,area.Top+(area.Height-height)/2,width,height,0x14),
            "could not position the hidden rehearsal on the test monitor");
        ShowPlaylistDetail();if(!visible)engine.Take(1);ShowSlide(0);UpdateLayout();
        await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        await Task.Delay(120);
        Must(WindowRect(handle,out var rect)&&area.Contains(System.Drawing.Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B)),
            "the entire window must be on the requested display");
        var card=(CueCard)cueCards[0];
        var menu=card.ContextMenu??throw new InvalidOperationException("no slide context menu");
        var before=engine.State;
        var draft=doc;
        var help=System.Windows.Automation.AutomationProperties.GetHelpText(card);
        var place=visible?"left display":"isolated desktop";
        using var log=new StreamWriter(Path.Combine(folder,visible?"left-menu.txt":"menu-keys.txt")){AutoFlush=true};
        log.WriteLine($"{place}, {screen.DeviceName}, {GetType().Assembly.GetName().Name}, window {rect.L},{rect.T} to {rect.R},{rect.B}. PID {Environment.ProcessId}.");
        var stamp=visible?MenuRehearsal.IdleStamp():0;
        var started=Stopwatch.StartNew();
        void guard()
        {
            Must((visible?MenuRehearsal.IdleStamp()==stamp&&started.ElapsedMilliseconds<6500:MenuRehearsal.PrivateDesktop())&&
                Forms.Screen.FromHandle(handle).DeviceName==screen.DeviceName,"menu check interrupted");
            Must(ReferenceEquals(draft,doc)&&outputs.Count==0&&engine.State.TakeSerial==before.TakeSerial&&engine.State.AudienceBlack==before.AudienceBlack&&
                ReferenceEquals(engine.State.Current,before.Current)&&engine.State.Layers.SequenceEqual(before.Layers),
                "menu navigation changed live state");
        }
        bool selected(MenuItem item)=>item.IsKeyboardFocused||
            (card.IsKeyboardFocused&&item.IsVisible&&MenuNavigation.GetOwnerSelected(item)&&
             System.Windows.Automation.AutomationProperties.GetHelpText(card).StartsWith(MenuTitle(item),StringComparison.Ordinal));
        async Task send(uint code,int delay=100)
        {
            guard();
            MenuRehearsal.Key(code);
            await Task.Delay(delay);
            guard();
            log.WriteLine($"VK {code:X2}  open {menu.IsOpen}  tracked {openSlideMenu==menu}  placement {menu.Placement}  focus "+
                (Keyboard.FocusedElement is MenuItem row?MenuTitle(row):Keyboard.FocusedElement?.GetType().Name??"none")+
                "  selection "+(ownerChoice!=null?MenuTitle(ownerChoice):"none")+
                "  visible "+(ownerChoice?.IsVisible??false)+"  flyout "+(ownerChoice?.Parent is MenuItem parent&&parent.IsSubmenuOpen));
        }
        try{
            guard();
            Opacity=1;
            // Request normal activation only while idle. Respect a refusal from Windows.
            if(visible)Must(Activate(),"Windows did not activate the left-monitor rehearsal");
            Must(card.Focus(),"Windows did not focus the slide");
            await Task.Delay(120);
            Must(card.IsKeyboardFocused,"keyboard focus on the slide");
            await send(0x5D,180);
            Must(menu.IsOpen&&openSlideMenu==menu&&(menu.IsKeyboardFocusWithin||card.IsKeyboardFocused),
                "the Menu key must open the slide menu and route input to it");
            CheckOperatorPopup(menu,menu,"Slide menu");
            if(!visible){
                await send(0x22);await send(0x21);
                Must(menu.IsOpen,"clicker navigation dismissed menu");
                await send(0x26);
                Must(selected(menu.Items.OfType<MenuItem>().Last(i=>i.IsEnabled)),"Up did not wrap to last command");
                await send(0x28);
                Must(selected(menu.Items.OfType<MenuItem>().First(i=>i.IsEnabled)),"Down did not wrap to first command");
                log.WriteLine("PASS Page Down and Page Up stayed out of live navigation. Up and Down wrapped within the menu.");
            }
            var look=menu.Items.OfType<MenuItem>().Single(m=>MenuTitle(m)=="Appearance");
            for(int i=0;i<7&&!selected(look);i++)await send(0x28);
            Must(selected(look)&&!look.IsSubmenuOpen,"Down Arrow must reach the closed Appearance menu");
            SaveVisual("keyboard-slide-menu.png",menu);
            await send(0x27,650);
            var first=look.Items.OfType<MenuItem>().First();
            Must(selected(first)&&look.IsSubmenuOpen&&menu.IsOpen,
                $"Right Arrow lost Appearance (open {look.IsSubmenuOpen}, first visible {first.IsVisible}, selected {selected(first)}, menu {menu.IsOpen})");
            var popup=(Popup)look.Template.FindName("PART_Popup",look);
            var surface=(FrameworkElement)popup.Child;
            CheckOperatorPopup(surface,look,"Appearance");
            SaveVisual("keyboard-appearance-menu.png",surface);
            await send(0x25,350);
            Must(selected(look)&&!look.IsSubmenuOpen&&menu.IsOpen,"Left Arrow must return to Appearance with its parent open");
            await send(0x1B,170);
            Must(!menu.IsOpen&&card.IsKeyboardFocused,"Escape must return to the slide");
            Must(System.Windows.Automation.AutomationProperties.GetHelpText(card)==help,"card help changed after menu closed");
            if(!visible){
                await send(0x5D,180);
                look=menu.Items.OfType<MenuItem>().Single(m=>MenuTitle(m)=="Appearance");
                for(int i=0;i<7&&!selected(look);i++)await send(0x28);
                Must(selected(look),"reopen Appearance");
                await send(0x27,250);
                var theme=look.Items.OfType<MenuItem>().First();
                Must(selected(theme),"Theme is first in Appearance");
                await send(0x27,320);
                Must(theme.IsSubmenuOpen&&selected(theme.Items.OfType<MenuItem>().First()),"nested submenu did not take selection");
                await send(0x1B,200);
                Must(!theme.IsSubmenuOpen&&look.IsSubmenuOpen&&selected(theme),"Escape must dismiss only the deepest level");
                await send(0x23,150);
                var copy=look.Items.OfType<MenuItem>().Single(m=>MenuTitle(m)=="Copy look");
                Must(selected(copy)&&copiedLook==null,"End skipped the last available item or activated it early");
                await send(0x0D,250);
                Must(copiedLook!=null&&!menu.IsOpen&&card.IsKeyboardFocused,"Enter did not copy the look and return to the slide");
                guard();
                await VerifyMenuRanges(card,()=>Task.Delay(120));
                log.WriteLine("PASS Both work-area corners, 460 DIP cap, 417 choices at 480 DIP, separators, long names, saved list final command.");
                guard();
                log.WriteLine("PASS Nested menu, single-level Escape, disabled Paste skipped, Enter invoked Copy look. Draft, live cue, take serial, audience blackout and layers intact.");
            }
            string result=$"PASS Menu, Down, Right, Left and Escape through the focused PaxCue window on the {place}. Appearance stayed open for 650 ms. Final keyboard focus on the same slide. No take or output.";
            log.WriteLine(result);
            return result;
        }finally{
            menu.IsOpen=false;
            Opacity=0;
        }
    }
}
#endif
