// The native pass must run under tests/Isolated.cs. Inspect only windows created by this
// particular copy of PaxCue on its private desktop. Never capture a desktop or send global input.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class RehearsalWindows
{
    delegate bool Visitor(IntPtr window, IntPtr state);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr desktop, int what, StringBuilder name, int max, out int used);
    [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr desktop, Visitor visit, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint options);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint conversion);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder buffer, int max);

    public static IntPtr CheckedDesktop() {
        var desktop=GetThreadDesktop(GetCurrentThreadId());
        var name=new StringBuilder(256);
        if(desktop==IntPtr.Zero||!GetUserObjectInformation(desktop,2,name,name.Capacity*2,out _)||
           !name.ToString().StartsWith("PaxCueCheck",StringComparison.Ordinal)||
           !Guid.TryParseExact(name.ToString().Substring("PaxCueCheck".Length),"N",out _))
            throw new InvalidOperationException("Run only inside a private rehearsal desktop.");
        return desktop;
    }

    public static IntPtr[] Windows() => Windows(0);
    public static IntPtr[] Windows(int process) {
        var list=new List<IntPtr>();
        EnumDesktopWindows(CheckedDesktop(),(window,_)=>{
            if(!IsWindowVisible(window))return true;
            if(process>0) {
                if(GetWindowThreadProcessId(window,out var owner)!=0&&owner==process)list.Add(window);
            } else {
                var title=new StringBuilder(256);
                if(GetWindowText(window,title,title.Capacity)>0&&title.ToString().StartsWith("PaxCue",StringComparison.Ordinal))
                    list.Add(window);
            }
            return true;
        },IntPtr.Zero);
        return list.ToArray();
    }

    static void Check(IntPtr window, int process) {
        if(process<=0||Array.IndexOf(Windows(process),window)<0||GetWindowThreadProcessId(window,out var owner)==0||owner!=process)
            throw new InvalidOperationException("This window does not belong to the rehearsal.");
    }

    public static bool Capture(IntPtr window, int process, IntPtr dc) {
        Check(window,process);
        return PrintWindow(window,dc,2);
    }
    public static void Key(IntPtr window, int process, int key) {
        // Send a navigation key only to the verified application on this test desktop.
        // No global keyboard state, desktop switching, pointer movement or SendInput.
        Check(window,process);
        if(key is not (9 or 13 or 27 or 32 or 34 or 35 or 36 or 37 or 38 or 39 or 40 or 93))
            throw new ArgumentOutOfRangeException(nameof(key));
        int state=1|((int)MapVirtualKey((uint)key,0)<<16);
        if(key>=34)state|=1<<24;
        if(!PostMessage(window,0x0100,(IntPtr)key,(IntPtr)state)||
           !PostMessage(window,0x0101,(IntPtr)key,(IntPtr)(state|unchecked((int)0xC0000000))))
            throw new InvalidOperationException("Could not post a local navigation key.");
    }
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from,uint to,bool attach);
    [DllImport("user32.dll")] static extern bool GetKeyboardState([Out] byte[] state);
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] state);

    // Shortcuts need their modifier in the destination keyboard queue. The two threads
    // share this state only while both belong to the same disposable test desktop.
    // SetKeyboardState is local to the queue and never posts system-wide input.
    public static void Preferences(IntPtr window,int process) => ModifiedKey(window,process,0xBC);
    public static void MoveEarlier(IntPtr window,int process) => ModifiedKey(window,process,0x25);
    public static void Save(IntPtr window,int process) => ModifiedKey(window,process,0x53);
    public static void SlideMenu(IntPtr window,int process) => ModifiedKey(window,process,0x79);
    static void ModifiedKey(IntPtr window,int process,int key) {
        Check(window,process);
        uint owner=GetWindowThreadProcessId(window,out int pid), self=GetCurrentThreadId();
        if(pid!=process||owner==0||!AttachThreadInput(self,owner,true))
            throw new InvalidOperationException("Cannot join the private app keyboard queue.");
        try {
            var old=new byte[256];
            if(!GetKeyboardState(old))throw new InvalidOperationException("Cannot read the private keyboard queue.");
            var modifier=(byte[])old.Clone();
            if(key==0x79)modifier[0x10]=modifier[0xA0]=0x80; // Shift+F10
            else modifier[0x11]=modifier[0xA2]=0x80;
            if(!SetKeyboardState(modifier))throw new InvalidOperationException("Cannot set the test shortcut modifier.");
            try {
                int bits=1|((int)MapVirtualKey((uint)key,0)<<16);
                if(!PostMessage(window,0x0100,(IntPtr)key,(IntPtr)bits)||
                   !PostMessage(window,0x0101,(IntPtr)key,(IntPtr)(bits|unchecked((int)0xC0000000))))
                    throw new InvalidOperationException("Cannot post the local shortcut.");
                for(int i=0;i<25;i++) {
                    System.Threading.Thread.Sleep(40);
                    if(!IsWindowEnabled(window))break;  // The modal preferences sheet owns input now.
                }
            } finally {
                if(!SetKeyboardState(old))throw new InvalidOperationException("Cannot restore the private keyboard queue.");
            }
        } finally {
            if(!AttachThreadInput(self,owner,false))throw new InvalidOperationException("Cannot release the private keyboard queue.");
        }
    }

    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr control);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr dialog,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder text,int count);

    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Visitor visit, IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr ReadText(IntPtr handle,int msg,IntPtr wParam,StringBuilder text,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr WriteText(IntPtr handle,int msg,IntPtr wParam,string text,uint flags,uint timeout,out IntPtr result);
    // The shell's filename edit may not have a UIA provider on a private desktop.
    // Match the dialog, process and prefilled value before entering the fixture.
    public static bool SelectEncoderFile(IntPtr dialog,int process,string path) {
        Check(dialog,process);
        var title=new StringBuilder(128);
        var kind=new StringBuilder(64);
        if(!System.IO.Path.IsPathFullyQualified(path)||System.IO.Path.GetFileName(path)!="ffmpeg.exe"||
           !System.IO.File.Exists(path)||GetWindowText(dialog,title,title.Capacity)==0||title.ToString()!="Select ffmpeg.exe"||
           GetClassName(dialog,kind,kind.Capacity)==0||kind.ToString()!="#32770"||!IsWindowEnabled(dialog))
            throw new InvalidOperationException("Expected the private encoder picker and a local fixture.");
        var fields=new List<IntPtr>();
        var buffer=new StringBuilder(1024);
        EnumChildWindows(dialog,(child,_)=>{
            if(IsWindowVisible(child)&&IsWindowEnabled(child)&&GetWindowThreadProcessId(child,out var owner)!=0&&owner==process&&
                GetClassName(child,kind,kind.Capacity)>0&&kind.ToString()=="Edit"&&
                ReadText(child,0x000D,(IntPtr)buffer.Capacity,buffer,2,500,out var size)!=IntPtr.Zero&&
                buffer.ToString() is "ffmpeg.exe" or "ffmpeg")fields.Add(child);
            return true;
        },IntPtr.Zero);
        if(fields.Count!=1)return false;
        var field=fields[0];
        if(!IsChild(dialog,field)||GetWindowThreadProcessId(field,out var pid)==0||pid!=process||
           WriteText(field,0x000C,IntPtr.Zero,path,2,1500,out var applied)==IntPtr.Zero||applied==IntPtr.Zero||
           ReadText(field,0x000D,(IntPtr)buffer.Capacity,buffer,2,1500,out var length)==IntPtr.Zero||buffer.ToString()!=path)
            throw new InvalidOperationException("Could not enter the reviewed fixture path in the encoder picker.");
        return true;
    }

    // The common picker can expose a native OK button with no UIA Invoke
    // provider. Only confirm the exact private test dialog and its own IDOK.
    public static void ConfirmPicker(IntPtr dialog,IntPtr button,int process) {
        Check(dialog,process);
        var title=new StringBuilder(128);
        var kind=new StringBuilder(32);
        if(button==IntPtr.Zero)button=GetDlgItem(dialog,1);
        if(GetClassName(dialog,kind,kind.Capacity)==0||kind.ToString()!="#32770"||
           GetWindowText(dialog,title,title.Capacity)==0||title.ToString() is not ("Choose a show folder" or "Elige una carpeta de presentaciones" or "Select ffmpeg.exe")||
           !IsChild(dialog,button)||GetWindowThreadProcessId(button,out var pid)==0||pid!=process||
           GetClassName(button,kind,kind.Capacity)==0||kind.ToString()!="Button"||
           !IsWindowEnabled(button)||!IsWindowVisible(button)||GetDlgCtrlID(button)!=1)
            throw new InvalidOperationException("Cannot verify the private picker confirmation button.");
        if(!PostMessage(dialog,0x0111,(IntPtr)1,button)) // WM_COMMAND / IDOK, BN_CLICKED
            throw new InvalidOperationException("Cannot confirm the test selection.");
    }

    public static bool Close(IntPtr window, int process) {
        Check(window,process);
        return PostMessage(window,0x10,IntPtr.Zero,IntPtr.Zero);
    }
}
