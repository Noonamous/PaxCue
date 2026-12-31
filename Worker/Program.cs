using System.Runtime.InteropServices;
using System.Text;
using static Native;

// Windows x64 only. These calls use pointer/integer arguments in the Windows x64 ABI.
// The slot includes IUnknown. Structures passed by value use their own signature.
internal sealed unsafe class Com(nint pointer) : IDisposable
{
    public nint Ptr { get; private set; } = pointer != 0 ? pointer : throw new InvalidDataException("Missing COM object");
    public nint Method(int slot) => (*(nint**)Ptr)[slot];
    public int Try(int slot, nint a = 0, nint b = 0, nint c = 0, nint d = 0, nint e = 0, nint f = 0) =>
        ((delegate* unmanaged<nint, nint, nint, nint, nint, nint, nint, int>)Method(slot))(Ptr, a, b, c, d, e, f);
    public void Call(int slot, nint a = 0, nint b = 0, nint c = 0, nint d = 0, nint e = 0, nint f = 0) =>
        Check(Try(slot, a, b, c, d, e, f));
    public Com Query(Guid id) { Check(Marshal.QueryInterface(Ptr, in id, out var p)); return new(p); }
    public nint Result(int slot, params ReadOnlySpan<nint> args)
    {
        nint value = 0;
        Span<nint> v = stackalloc nint[6];
        v.Clear();
        args.CopyTo(v);
        v[args.Length] = (nint)(&value);
        Call(slot, v[0], v[1], v[2], v[3], v[4], v[5]);
        return value;
    }
    public Com Object(int slot, params ReadOnlySpan<nint> args) => new(Result(slot, args));
    public void Dispose() { if (Ptr != 0) { Marshal.Release(Ptr); Ptr = 0; } }
}

internal static partial class Native
{
    [DllImport("combase")] static extern int RoInitialize(int type);
    [DllImport("combase")] static extern void RoUninitialize();
    public static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    static readonly Stream Input = Console.OpenStandardInput(), Output = Console.OpenStandardOutput();
    static volatile bool stopped;
    static void Listen() => new Thread(() => { try { Input.ReadByte(); } catch (IOException) { } finally { stopped = true; } }) { IsBackground = true }.Start();
    static void Header(string magic, params int[] values)
    {
        Output.Write(Encoding.ASCII.GetBytes(magic + "\0"));
        Output.Write(MemoryMarshal.AsBytes(values.AsSpan()));
        Output.Flush();
    }
    static string Field(string s) => s.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
    static int Peak(ReadOnlySpan<byte> data, int peak)
    {
        foreach (short sample in MemoryMarshal.Cast<byte, short>(data)) peak = Math.Max(peak, Math.Abs((int)sample));
        return peak;
    }
    static int Main(string[] args)
    {
        if (!WindowsRuntime.IsSupported()) return WindowsRuntime.Refuse();
        if (args.Length < 2) return 2;
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args[0] is "RenderAudio" or "LiveCamera") Console.Out.NewLine = "\n";
        if (RoInitialize(1) < 0) return 3;
        try
        {
            var a = args[1..];
            return args[0] switch
            {
                "PdfPages" => Pdf(a),
                "LiveCamera" or "MediaEncoder" => Media(args[0], a),
                "ProcessAudio" => Capture(a),
                "RenderAudio" => Render(a),
                _ => 2
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"{args[0]} failed (0x{ex.HResult:X8}): {ex.Message}");
            return args[0] == "PdfPages" ? 7 : 4;
        }
        finally { RoUninitialize(); }
    }
}
