using System.Diagnostics;
using System.Runtime.InteropServices;

[ComVisible(true), Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioCompletion
{
    [PreserveSig] int ActivateCompleted(nint operation);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class AudioCompletion : IAudioCompletion
{
    internal readonly TaskCompletionSource<Com> Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public unsafe int ActivateCompleted(nint operation)
    {
        try
        {
            Marshal.AddRef(operation);
            using var op = new Com(operation);
            int hr;
            nint obj;
            op.Call(3, (nint)(&hr), (nint)(&obj));
            Native.Check(hr);
            using var unknown = new Com(obj);
            Ready.SetResult(unknown.Query(new Guid("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2")));
        }
        catch (Exception e) { Ready.TrySetException(e); }
        return 0;
    }
}

internal static unsafe partial class Native
{
    [DllImport("ntdll")] static extern int NtQueryInformationProcess(nint process, int kind, nint buffer, int length, out int returned);
    [DllImport("shell32", CharSet = CharSet.Unicode, ExactSpelling = true)] static extern nint CommandLineToArgvW(string command, out int argc);
    [DllImport("kernel32")] static extern nint LocalFree(nint memory);
    [DllImport("mmdevapi", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int ActivateAudioInterfaceAsync(string path, in Guid iid, nint parameters, nint callback, out nint operation);

    // Only our immediate, still-running parent is eligible. No search for a
    // process by name, system mix fallback or user-selectable capture target.
    static Process VerifyParent(int pid, long stamp)
    {
        static Exception Refuse() => new UnauthorizedAccessException("PaxCue parent identity could not be confirmed.");
        nint* info = stackalloc nint[6];
        if (NtQueryInformationProcess(-1, 0, (nint)info, 48, out int n) != 0 || n != 48 || pid <= 0 || info[5] != pid) throw Refuse();
        var parent = Process.GetProcessById(pid);
        try
        {
            // Retain the handle until capture ends. A recycled PID is not an identity.
            nint handle = parent.Handle;
            if (parent.StartTime.ToFileTimeUtc() != stamp || !string.Equals(parent.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) throw Refuse();
            nint buffer = Marshal.AllocHGlobal(65568);
            try
            {
                // ProcessCommandLineInformation returns a UNICODE_STRING.
                if (NtQueryInformationProcess(handle, 60, buffer, 65568, out int used) != 0 || used < 16) throw Refuse();
                int length = *(ushort*)buffer;
                nint text = ((nint*)buffer)[1];
                if (text < buffer + 16 || text + length > buffer + used) throw Refuse();
                string command = Marshal.PtrToStringUni(text, length / 2);
                nint argv = CommandLineToArgvW(command, out int count);
                try
                {
                    if (argv == 0 || count < 2) throw Refuse();
                    string? assembly = Marshal.PtrToStringUni(((nint*)argv)[1]);
                    if (!string.Equals(assembly, Path.Combine(AppContext.BaseDirectory, "PaxCue.dll"), StringComparison.OrdinalIgnoreCase)) throw Refuse();
                }
                finally { if (argv != 0) LocalFree(argv); }
            }
            finally { Marshal.FreeHGlobal(buffer); }
            if (parent.HasExited) throw Refuse();
            return parent;
        }
        catch { parent.Dispose(); throw; }
    }
    static Com Activate(Process parent)
    {
        // VT_BLOB containing PROCESS_LOOPBACK, parent PID, INCLUDE_TARGET_PROCESS_TREE.
        int* parameters = stackalloc int[3] { 1, parent.Id, 0 };
        nint* variant = stackalloc nint[3] { 65, 12, (nint)parameters };
        var completion = new AudioCompletion();
        nint callback = Marshal.GetComInterfaceForObject<AudioCompletion, IAudioCompletion>(completion);
        try
        {
            if (parent.HasExited) throw new InvalidOperationException("PaxCue closed");
            Check(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback", ClientId, (nint)variant, callback, out var p));
            using var operation = new Com(p);
            return completion.Ready.Task.WaitAsync(TimeSpan.FromSeconds(6)).GetAwaiter().GetResult();
        }
        finally { Marshal.Release(callback); }
    }
}
