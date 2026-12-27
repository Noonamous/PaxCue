using System.Runtime.InteropServices;
using System.Diagnostics;

internal static unsafe partial class Native
{
    [DllImport("ole32")] static extern int CoCreateInstance(in Guid cls, nint outer, int context, in Guid iid, out nint result);
    [DllImport("ole32")] static extern int PropVariantClear(nint variant);
    static readonly Guid ClientId = new("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2");
    static readonly Guid RenderId = new("f294acfc-3146-4483-a7bf-addca7c260e2");
    static readonly Guid CaptureId = new("c8adbd64-e71e-48a0-a4de-185c395cd317");
    static Com AudioService(Com client, Guid service, bool capture)
    {
        // WAVEFORMATEX: stereo PCM, 48 kHz, 16 bit, shared mode.
        ushort* format = stackalloc ushort[] { 1, 2, 48000, 0, unchecked((ushort)192000), 2, 4, 16, 0 };
        int flags = unchecked((int)0x88000000) | (capture ? 0x60000 : 0);
        client.Call(3, 0, flags, capture ? 2000000 : 1000000, 0, (nint)format, 0);
        return client.Object(14, (nint)(&service));
    }
    static int Render(string[] args)
    {
        if (args is ["--discard"]) return Pump(null, null);
        Check(CoCreateInstance(new Guid("bcde0395-e52f-467c-8e3d-c4579291692e"), 0, 1,
            new Guid("a95664d2-9614-4f35-a746-de8db63617e6"), out var p));
        using var devices = new Com(p);
        if (args is ["--list"])
        {
            using var list = devices.Object(3, 0, 1);
            int count = (int)list.Result(3);
            for (int i = 0; i < count; i++)
            {
                try { using var device = list.Object(4, i); ListEndpoint(device); }
                catch (COMException) { /* A device may disappear during enumeration. */ }
            }
            return 0;
        }
        if (args is not ["--render", var id] || string.IsNullOrWhiteSpace(id)) return 2;
        fixed (char* key = id)
        {
            using var device = devices.Object(5, (nint)key);
            using var endpoint = device.Query(new Guid("1be09788-6894-4089-8586-9a2a6c265ac5"));
            if ((device.Result(6) & 1) == 0 || endpoint.Result(3) != 0) return 4;
            Guid iid = ClientId;
            using var client = device.Object(3, (nint)(&iid), 1, 0);
            using var sink = AudioService(client, RenderId, false);
            return Pump(client, sink);
        }
    }
    static void ListEndpoint(Com device)
    {
        nint id = device.Result(5);
        try
        {
            using var store = device.Object(4, 0);
            // PKEY_Device_FriendlyName
            var key = new PropertyKey { fmt = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), index = 14 };
            nint* name = stackalloc nint[3] { 0, 0, 0 };
            store.Call(5, (nint)(&key), (nint)name);
            try
            {
                if ((ushort)name[0] == 31) Console.WriteLine($"{Field(Marshal.PtrToStringUni(name[1])!)}\t{Field(Marshal.PtrToStringUni(id)!)}");
            }
            finally { PropVariantClear((nint)name); }
        }
        finally { Marshal.FreeCoTaskMem(id); }
    }
    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid fmt; public int index; }
    static int Pump(Com? client, Com? sink)
    {
        int capacity = (int)(client?.Result(4) ?? 960);
        if (capacity <= 0) return 4;
        int peak = 0;
        long rendered = 0;
        byte[] pcm = new byte[3840];
        client?.Call(10);
        try
        {
            Console.WriteLine("READY");
            int size;
            while ((size = Input.ReadAtLeast(pcm, pcm.Length, false)) != 0)
            {
                if (size % 4 != 0) throw new InvalidDataException("Partial PCM frame");
                int frames = size / 4;
                peak = Peak(pcm.AsSpan(0, size), peak);
                if (client == null) Thread.Sleep(frames * 1000 / 48000);
                else for (int offset = 0; offset < frames;)
                {
                    int available = capacity - (int)client.Result(6);
                    if (available <= 0) { Thread.Sleep(3); continue; }
                    int n = Math.Min(available, frames - offset);
                    nint target = sink!.Result(3, n);
                    Marshal.Copy(pcm, offset * 4, target, n * 4);
                    sink.Call(4, n, 0);
                    offset += n;
                }
                rendered += frames;
            }
            if (client != null) for (int i = 0; i < 100 && client.Result(6) > 0; i++) Thread.Sleep(3);
        }
        finally { client?.Try(11); }
        Console.WriteLine($"DONE {rendered} {peak}");
        return 0;
    }
    static int Capture(string[] args)
    {
        if (args is ["--synthetic"])
        {
            Listen();
            Header("STAUD01", 48000, 2, 16);
            short[] block = new short[1920];
            for (int frame = 0; frame < 500 && !stopped; frame++)
            {
                for (int i = 0; i < 960; i++)
                    block[i * 2] = block[i * 2 + 1] = (short)(7000 * Math.Sin(2 * Math.PI * 440 * (frame * 960 + i) / 48000));
                Output.Write(MemoryMarshal.AsBytes(block.AsSpan()));
                Thread.Sleep(20);
            }
            return 0;
        }
        if (args is not ["--presenter", var target, var started] || !int.TryParse(target, out int pid) || !long.TryParse(started, out long stamp)) return 2;
        using var parent = VerifyParent(pid, stamp);
        Listen();
        using var client = Activate(parent);
        using var source = AudioService(client, CaptureId, true);
        using var signal = new AutoResetEvent(false);
        client.Call(13, signal.SafeWaitHandle.DangerousGetHandle());
        if (parent.HasExited) return 2;
        client.Call(10);
        try
        {
            Header("STAUD01", 48000, 2, 16);
            byte[] packet = new byte[3840];
            while (!stopped && !parent.HasExited)
            {
                signal.WaitOne(100);
                while (!stopped && source.Result(5) > 0)
                {
                    nint data;
                    int frames, flags;
                    source.Call(3, (nint)(&data), (nint)(&frames), (nint)(&flags), 0, 0);
                    int size = checked(frames * 4);
                    try
                    {
                        if (packet.Length < size) packet = new byte[size];
                        if ((flags & 2) != 0) Array.Clear(packet, 0, size);
                        else Marshal.Copy(data, packet, 0, size);
                    }
                    finally { source.Call(4, frames); }
                    Output.Write(packet, 0, size);
                }
            }
        }
        finally { client.Try(11); }
        return 0;
    }
}
