// Test helper. Starts one command on a new noninteractive Windows desktop so that a
// rehearsal never appears on, takes focus from or reads the operator's own desktop.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class Isolated {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Startup {
        public int cb;
        public string reserved,desktop,title;
        public int x,y,w,h,columns,rows,fill,flags;
        public short show,bytes;
        public IntPtr buffer,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Launch { public IntPtr process,thread; public int pid,tid; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcess(string exe,StringBuilder args,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr environment,string cwd,ref Startup info,out Launch result);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr security,string name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job,uint code);
    [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr thread);

    // Returns the exit code, or -1 after a timeout. A timeout ends only the processes
    // this call created, through their own job object.
    public static int Run(string launcher,string arguments,int timeout) {
        string name="PaxCueCheck"+Guid.NewGuid().ToString("N");
        IntPtr desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0xC7,IntPtr.Zero);
        if(desktop==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"Cannot create an isolated test desktop");
        var created=new Launch();
        IntPtr job=CreateJobObject(IntPtr.Zero,null);
        try {
            var start=new Startup{cb=Marshal.SizeOf(typeof(Startup)),desktop=name};
            string cmd=Path.Combine(Environment.SystemDirectory,"cmd.exe");
            var line=new StringBuilder("\""+cmd+"\" /d /s /c \"\""+launcher+"\" "+arguments+"\"");
            // Suspended until it is inside the job, with no console window and below normal priority.
            if(!CreateProcess(cmd,line,IntPtr.Zero,IntPtr.Zero,false,0x08004004,IntPtr.Zero,Path.GetDirectoryName(launcher),ref start,out created))
                throw new Win32Exception(Marshal.GetLastWin32Error(),"Cannot start the launcher");
            if(!AssignProcessToJobObject(job,created.process)){TerminateProcess(created.process,1);throw new Win32Exception(Marshal.GetLastWin32Error(),"Cannot contain the launcher");}
            ResumeThread(created.thread);
            uint exit;
            if(WaitForSingleObject(created.process,(uint)timeout)!=0){TerminateJobObject(job,99);return -1;}
            return GetExitCodeProcess(created.process,out exit)?(int)exit:-2;
        } finally {
            if(created.thread!=IntPtr.Zero)CloseHandle(created.thread);
            if(created.process!=IntPtr.Zero)CloseHandle(created.process);
            CloseHandle(job);CloseDesktop(desktop);
        }
    }
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
}
