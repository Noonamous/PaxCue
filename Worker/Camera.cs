using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Studio.Core;
internal static unsafe partial class Native
{
    [DllImport("mf")] static extern int MFEnumDeviceSources(nint attributes, out nint devices, out int count);
    [DllImport("mf")] static extern int MFCreateDeviceSource(nint attributes, out nint source);
    [DllImport("mfreadwrite")] static extern int MFCreateSourceReaderFromMediaSource(nint source, nint attributes, out nint reader);
    [DllImport("mfplat")] static extern int MFGetStrideForBitmapInfoHeader(int format, int width, out int stride);
    [DllImport("winmm")] static extern int timeBeginPeriod(int milliseconds);
    static int Pattern()
    {
        Listen();
        Header("STCAM01", 160, 90);
        byte[] pixels = new byte[160 * 90 * 4];
        for (int frame = 0; frame < 300 && !stopped; frame++)
        {
            for (int i = 0; i < pixels.Length; i += 4)
            {
                bool top = i < pixels.Length / 2;
                pixels[i] = (byte)(top ? 10 : 210);
                pixels[i + 1] = (byte)(frame % 2 == 0 ? 100 : 60);
                pixels[i + 2] = (byte)(top ? 220 : 20);
                pixels[i + 3] = 255;
            }
            Output.Write(pixels);
            Thread.Sleep(33);
        }
        return 0;
    }
    // The test pattern in the size that was asked for, 30 pictures a second. A white bar runs across it, so that a picture that is torn, late or missing can be seen and measured.
    static int Pattern(int width, int height)
    {
        Listen();
        timeBeginPeriod(1); // Otherwise a wait can last 15 ms longer, and the bar would stutter by itself. Windows forgets it with this process.
        Header("STCAM01", width, height);
        int step = PatternStep(width), wide = 5 * step, row = width * 4;
        byte[] pixels = new byte[row * height];
        var clock = Stopwatch.StartNew();
        for (long next = 0; !stopped; next++)
        {
            // Like a camera: what the desk did not fetch in time is gone.
            next = Math.Max(next, (long)(clock.Elapsed.TotalSeconds * CameraTypes.Fastest));
            double wait = next * 1000d / CameraTypes.Fastest - clock.Elapsed.TotalMilliseconds;
            if (wait >= 1) Thread.Sleep((int)wait);
            int bar = (int)(next * step % width);
            for (int half = 0; half < 2; half++)
            {
                int first = half * (height / 2), rows = half == 0 ? height / 2 : height - height / 2;
                var line = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan(first * row, row));
                line.Fill(half == 0 ? 0xFFDC500Au : 0xFF1450D2u);
                line.Slice(bar, Math.Min(wide, width - bar)).Fill(0xFFFFFFFFu);
                for (int y = 1; y < rows; y++) pixels.AsSpan(first * row, row).CopyTo(pixels.AsSpan((first + y) * row));
            }
            Output.Write(pixels);
        }
        return 0;
    }
    /// <summary>So far the bar moves from one picture to the next. One way across takes about eight seconds.</summary>
    static int PatternStep(int width) => Math.Max(1, width / 240);
    static string? DeviceString(Com item, Guid key)
    {
        nint text;
        int len;
        if (item.Try(13, (nint)(&key), (nint)(&text), (nint)(&len)) < 0) return null;
        try { return Field(Marshal.PtrToStringUni(text, len)); } finally { Marshal.FreeCoTaskMem(text); }
    }
    static int Camera(string[] args)
    {
        using var attr = Attributes();
        Set(attr, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID);
        if (args is ["--list"])
        {
            Check(MFEnumDeviceSources(attr.Ptr, out var devices, out int count));
            try
            {
                for (int i = 0; i < count; i++)
                {
                    using var item = new Com(((nint*)devices)[i]);
                    var name = DeviceString(item, MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME);
                    var id = DeviceString(item, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK);
                    if (name != null && id != null) Console.WriteLine($"{name}\t{id}");
                }
            }
            finally { Marshal.FreeCoTaskMem(devices); }
            return 0;
        }
        // A second and a third argument ask for a larger picture than the standard one.
        int wide = 0, high = 0;
        if (args.Length is not (2 or 4) || args[0] != "--camera" || string.IsNullOrEmpty(args[1]) || args.Length == 4 && !Wish(args[2..], out wide, out high)) return 2;
        string link = args[1];
        Listen();
        Guid key = MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK;
        fixed (char* text = link) attr.Call(25, (nint)(&key), (nint)text);
        Check(MFCreateDeviceSource(attr.Ptr, out var p));
        using var source = new Com(p);
        try
        {
            using var settings = Attributes();
            Set(settings, MF_SOURCE_READER_ENABLE_ADVANCED_VIDEO_PROCESSING, 1);
            Check(MFCreateSourceReaderFromMediaSource(source.Ptr, settings.Ptr, out var r));
            using var reader = new Com(r);
            return Pictures(reader, wide, high, false);
        }
        finally { source.Try(12); }
    }
    static bool Wish(string[] size, out int wide, out int high)
    {
        high = 0;
        return int.TryParse(size[0], out wide) && int.TryParse(size[1], out high) && wide is >= 16 and <= 1920 && high is >= 16 and <= 1080;
    }
    /// <summary>For checks only: a film goes the way of a camera, in its own time. So everything after opening the camera can be tried without one.</summary>
    static int Film(string path, int wide, int high)
    {
        Listen();
        timeBeginPeriod(1);
        using var settings = Attributes();
        Set(settings, MF_SOURCE_READER_ENABLE_ADVANCED_VIDEO_PROCESSING, 1);
        Check(MFCreateSourceReaderFromURL(path, settings.Ptr, out var r));
        using var reader = new Com(r);
        return Pictures(reader, wide, high, true);
    }
    static int Pictures(Com reader, int wide, int high, bool paced)
    {
        reader.Call(4, -2, 0);
        reader.Call(4, Video, 1);
        int every = wide > 0 ? Choose(reader, wide, high) : 0;
        if (every == 0)
        {
            using var request = TypeFor(false, 22);
            Pair(request, MF_MT_FRAME_SIZE, 640, 480);
            Pair(request, MF_MT_FRAME_RATE, 30, 1);
            reader.Call(7, Video, 0, request.Ptr);
            every = 1;
        }
        var type = reader.Object(6, Video);
        try
        {
            var (w, h) = Size(type);
            if (w is < 16 or > 1920 || h is < 16 or > 1080) return 4;
            Header("STCAM01", w, h);
            byte[] pixels = new byte[w * h * 4];
            var clock = Stopwatch.StartNew();
            int rows = h;
            for (long count = 0; !stopped;)
            {
                using var sample = Read(reader, Video, out var flags);
                if ((flags & 3) != 0) break; // An error, or the end
                if ((flags & 0x20) != 0)
                {
                    // A decoder states its exact format with its first picture. That is no end as long as the picture stays as large as it was said to be.
                    // H.264 counts in blocks of 16 rows, so up to 15 rows that belong to no picture can follow below it.
                    type.Dispose();
                    type = reader.Object(6, Video);
                    (int across, rows) = Size(type);
                    if (paced) Console.Error.WriteLine($"Type changed: {across} x {rows}");
                    if (across != w || rows < h || rows > h + 15) break;
                }
                if (sample == null || count++ % every != 0) continue;
                if (paced) Thread.Sleep((int)Math.Clamp(sample.Result(35) / 10_000 - clock.ElapsedMilliseconds, 0, 1000));
                using var buffer = sample.Object(41);
                CopyCamera(buffer, type, pixels, w, h, rows);
                Opaque(pixels);
                Output.Write(pixels);
            }
            return 0;
        }
        finally { type.Dispose(); }
    }
    static void Opaque(byte[] pixels)
    {
        var all = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        var solid = new Vector<uint>(0xFF000000);
        int i = 0;
        for (; i <= all.Length - Vector<uint>.Count; i += Vector<uint>.Count) (new Vector<uint>(all[i..]) | solid).CopyTo(all[i..]);
        for (; i < all.Length; i++) all[i] |= 0xFF000000;
    }
    /// <summary>
    /// Has the camera itself deliver what suits the wish best, and then the same picture as RGB, so that nothing is enlarged on the way. The order matters: the camera's own type first.
    /// Says which pictures to keep: every one, every second … Nothing if none of its types can be shown. Then the standard picture is asked for.
    /// </summary>
    static int Choose(Com reader, int wide, int high)
    {
        var offered = Offered(reader);
        while (CameraTypes.Best(offered, wide, high) is CameraType one)
        {
            if (Use(reader, one, wide, high)) return CameraTypes.Every(one.Rate);
            offered.Remove(one); // This computer cannot decode it.
        }
        return 0;
    }
    static List<CameraType> Offered(Com reader)
    {
        var all = new List<CameraType>();
        Guid kind = MF_MT_SUBTYPE, size = MF_MT_FRAME_SIZE, rate = MF_MT_FRAME_RATE;
        for (int i = 0; i < 2000; i++)
        {
            nint p = 0;
            if (reader.Try(5, Video, i, (nint)(&p)) < 0 || p == 0) break; // No more types
            using var type = new Com(p);
            Guid code;
            long pixels, beat = 0;
            if (type.Try(10, (nint)(&kind), (nint)(&code)) < 0 || type.Try(8, (nint)(&size), (nint)(&pixels)) < 0) continue;
            // A camera that does not name its rate is taken at its word later: the desk measures what arrives.
            double persecond = type.Try(8, (nint)(&rate), (nint)(&beat)) >= 0 && (int)beat > 0 ? (int)(beat >> 32) / (double)(int)beat : CameraTypes.Fastest;
            int packing = *(int*)&code switch { 0x47504A4D => 1, 0x34363248 or 0x43564548 or 0x35363248 or 0x53453348 => 2, _ => 0 }; // MJPG, then H264, HEVC, H265, H3ES
            all.Add(new(i, (int)(pixels >> 32), (int)pixels, persecond, packing));
        }
        return all;
    }
    static bool Use(Com reader, CameraType one, int wide, int high)
    {
        using var own = reader.Object(5, Video, one.Index);
        if (reader.Try(7, Video, 0, own.Ptr) < 0) return false;
        var (w, h) = CameraTypes.Arrives(one.Width, one.Height, wide, high);
        // Whole pictures if possible: a source with half pictures is put together. Not every converter takes that request.
        for (int whole = 1; whole >= 0; whole--)
        {
            using var request = TypeFor(false, 22);
            Pair(request, MF_MT_FRAME_SIZE, w, h);
            Guid rate = MF_MT_FRAME_RATE;
            long beat;
            if (own.Try(8, (nint)(&rate), (nint)(&beat)) >= 0) request.Call(22, (nint)(&rate), (nint)beat);
            if (whole == 1) Set(request, MF_MT_INTERLACE_MODE, 2);
            if (reader.Try(7, Video, 0, request.Ptr) >= 0) return true;
        }
        return false;
    }
    /// <param name="rows">The rows that the buffer holds. Its first h rows, from the top down, are the picture.</param>
    static void CopyCamera(Com buffer, Com type, byte[] pixels, int w, int h, int rows)
    {
        Guid id = new("7dc9d5f9-9ed9-44ec-9bbf-0600bb589fbb"); // IMF2DBuffer
        nint row;
        int pitch, length;
        if (Marshal.QueryInterface(buffer.Ptr, in id, out var p) >= 0)
        {
            using var plane = new Com(p);
            plane.Call(3, (nint)(&row), (nint)(&pitch));
            try
            {
                if (Math.Abs(pitch) < w * 4) throw new InvalidDataException();
                for (int y = 0; y < h; y++) Marshal.Copy(row + checked(y * pitch), pixels, y * w * 4, w * 4);
            }
            finally { plane.Call(4); }
            return;
        }
        buffer.Call(3, (nint)(&row), 0, (nint)(&length));
        try
        {
            pitch = Stride(type, 0);
            if (pitch == 0) Check(MFGetStrideForBitmapInfoHeader(22, w, out pitch));
            int step = Math.Abs(pitch);
            if (step < w * 4 || length < (long)step * rows) throw new InvalidDataException();
            for (int y = 0; y < h; y++) Marshal.Copy(row + (pitch < 0 ? rows - 1 - y : y) * step, pixels, y * w * 4, w * 4);
        }
        finally { buffer.Call(4); }
    }
}
