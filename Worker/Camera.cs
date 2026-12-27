using System.Runtime.InteropServices;
internal static unsafe partial class Native
{
    [DllImport("mf")] static extern int MFEnumDeviceSources(nint attributes, out nint devices, out int count);
    [DllImport("mf")] static extern int MFCreateDeviceSource(nint attributes, out nint source);
    [DllImport("mfreadwrite")] static extern int MFCreateSourceReaderFromMediaSource(nint source, nint attributes, out nint reader);
    [DllImport("mfplat")] static extern int MFGetStrideForBitmapInfoHeader(int format, int width, out int stride);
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
        if (args is not ["--camera", var link] || string.IsNullOrEmpty(link)) return 2;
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
            reader.Call(4, -2, 0);
            reader.Call(4, Video, 1);
            using var request = TypeFor(false, 22);
            Pair(request, MF_MT_FRAME_SIZE, 640, 480);
            Pair(request, MF_MT_FRAME_RATE, 30, 1);
            reader.Call(7, Video, 0, request.Ptr);
            using var type = reader.Object(6, Video);
            var (w, h) = Size(type);
            if (w is < 16 or > 1920 || h is < 16 or > 1080) return 4;
            Header("STCAM01", w, h);
            byte[] pixels = new byte[w * h * 4];
            while (!stopped)
            {
                using var sample = Read(reader, Video, out var flags);
                if ((flags & 0x22) != 0) break;
                if (sample == null) continue;
                using var buffer = sample.Object(41);
                CopyCamera(buffer, type, pixels, w, h);
                for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
                Output.Write(pixels);
            }
        }
        finally { source.Try(12); }
        return 0;
    }
    static void CopyCamera(Com buffer, Com type, byte[] pixels, int w, int h)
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
            if (step < w * 4 || length < (long)step * h) throw new InvalidDataException();
            for (int y = 0; y < h; y++) Marshal.Copy(row + (pitch < 0 ? h - 1 - y : y) * step, pixels, y * w * 4, w * 4);
        }
        finally { buffer.Call(4); }
    }
}
