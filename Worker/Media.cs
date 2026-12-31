using System.Runtime.InteropServices;
internal static unsafe partial class Native
{
    [DllImport("mfplat")] static extern int MFStartup(int version, int flags);
    [DllImport("mfplat")] static extern int MFShutdown();
    [DllImport("mfplat")] static extern int MFCreateAttributes(out nint obj, int size);
    [DllImport("mfplat")] static extern int MFCreateSample(out nint obj);
    [DllImport("mfplat")] static extern int MFCreateMediaType(out nint obj);
    [DllImport("mfplat")] static extern int MFCreateMemoryBuffer(int size, out nint obj);
    [DllImport("mfreadwrite", ExactSpelling = true, CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string url, nint stream, nint attr, out nint obj);
    [DllImport("mfreadwrite", ExactSpelling = true, CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, nint attr, out nint obj);
    const int Video = -4, Audio = -3;
    static Guid Format(int code) => new(code, 0, 0x10, 0x80, 0, 0, 0xaa, 0, 0x38, 0x9b, 0x71);
    static Com Attributes() { Check(MFCreateAttributes(out var p, 2)); return new(p); }
    static void Set(Com t, Guid key, int value) => t.Call(21, (nint)(&key), value);
    static void Set(Com t, Guid key, Guid value) => t.Call(24, (nint)(&key), (nint)(&value));
    static void Pair(Com t, Guid key, int a, int b) => t.Call(22, (nint)(&key), (nint)(((long)a << 32) | (uint)b));
    static int Get(Com t, Guid key) => (int)t.Result(7, (nint)(&key));
    static int Stride(Com t, int fallback)
    {
        Guid key = MF_MT_DEFAULT_STRIDE;
        int value;
        return t.Try(7, (nint)(&key), (nint)(&value)) < 0 ? fallback : value;
    }
    static (int w, int h) Size(Com t)
    {
        Guid key = MF_MT_FRAME_SIZE;
        long v = t.Result(8, (nint)(&key));
        return ((int)(v >> 32), (int)v);
    }
    static Com TypeFor(bool audio, int sub)
    {
        Check(MFCreateMediaType(out var p));
        var type = new Com(p);
        Set(type, MF_MT_MAJOR_TYPE, Format(audio ? 0x73647561 : 0x73646976));
        Set(type, MF_MT_SUBTYPE, Format(sub));
        return type;
    }
    static int Media(string role, string[] args)
    {
        if (role == "LiveCamera" && args is ["--synthetic"]) return Pattern();
        if (role == "LiveCamera" && args is ["--synthetic", _, _]) return Wish(args[1..], out int wide, out int high) ? Pattern(wide, high) : 2;
        if (MFStartup(0x20070, 0) < 0) return 3;
        try
        {
            if (role == "LiveCamera" && args is ["--film", var film, _, _]) return Wish(args[2..], out int across, out int down) ? Film(film, across, down) : 2;
            if (role == "LiveCamera") return Camera(args);
            if (args is ["--probe" or "--probe-audio", var file]) return Probe(file, args[0] == "--probe-audio");
            string? token = null;
            if (args.Length > 4 && Studio.Core.EncoderReady.TryToken(args[^1], out token)) args = args[..^1];
            if (args.Length is not (4 or 5) || !int.TryParse(args[1], out int w) || !int.TryParse(args[2], out int h) || !int.TryParse(args[3], out int fps)
               || w is < 16 or > 1920 || h is < 16 or > 1080 || ((w | h) & 1) != 0 || fps is < 1 or > 60 ||
               args.Length == 5 && (args[4] != "--audio" || 48000 % fps != 0)) return 2;
            return Encode(args[0], w, h, fps, args.Length == 5, token);
        }
        finally { MFShutdown(); }
    }
    static int Track(Com writer, bool audio, int w, int h, int fps)
    {
        // IMFSinkWriter.AddStream(output), SetInputMediaType(input).
        using var output = TypeFor(audio, audio ? 0x1610 : 0x34363248); // AAC / H264
        using var input = TypeFor(audio, audio ? 1 : 0x3231564e); // PCM / NV12
        foreach (var t in new[] { output, input })
        {
            if (audio)
            {
                Set(t, MF_MT_AUDIO_SAMPLES_PER_SECOND, 48000);
                Set(t, MF_MT_AUDIO_NUM_CHANNELS, 2);
                Set(t, MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                Set(t, MF_MT_AUDIO_AVG_BYTES_PER_SECOND, t == output ? Studio.Core.EncoderReady.SoundBytes : 192000);
                if (t == output) Set(t, MF_MT_AAC_PAYLOAD_TYPE, 0);
                else Set(t, MF_MT_AUDIO_BLOCK_ALIGNMENT, 4);
            }
            else
            {
                Set(t, MF_MT_INTERLACE_MODE, 2);
                Pair(t, MF_MT_FRAME_SIZE, w, h);
                Pair(t, MF_MT_FRAME_RATE, fps, 1);
                Pair(t, MF_MT_PIXEL_ASPECT_RATIO, 1, 1);
                Set(t, MF_MT_YUV_MATRIX, 1);
                if (t == output) Set(t, MF_MT_AVG_BITRATE, Studio.Core.EncoderReady.VideoBits(w));
                else
                {
                    Set(t, MF_MT_DEFAULT_STRIDE, w);
                    Set(t, MF_MT_FIXED_SIZE_SAMPLES, 1);
                    Set(t, MF_MT_SAMPLE_SIZE, w * h * 3 / 2);
                }
            }
        }
        int stream = (int)writer.Result(3, output.Ptr);
        writer.Call(4, stream, input.Ptr, 0);
        return stream;
    }
    static void WriteSample(Com writer, int stream, byte[] bytes, long time, long duration)
    {
        Check(MFCreateMemoryBuffer(bytes.Length, out var ptr));
        using var buffer = new Com(ptr);
        nint dest;
        buffer.Call(3, (nint)(&dest), 0, 0);
        try { Marshal.Copy(bytes, 0, dest, bytes.Length); } finally { buffer.Call(4); }
        buffer.Call(6, bytes.Length);
        Check(MFCreateSample(out var samplePtr));
        using var sample = new Com(samplePtr);
        sample.Call(42, buffer.Ptr);
        sample.Call(36, (nint)time);
        sample.Call(38, (nint)duration);
        writer.Call(6, stream, sample.Ptr);
    }
    static int Encode(string path, int w, int h, int fps, bool sound, string? token)
    {
        using var attr = Attributes();
        Set(attr, MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, 0);
        Check(MFCreateSinkWriterFromURL(path, 0, attr.Ptr, out var p));
        using var writer = new Com(p);
        int video = Track(writer, false, w, h, fps), audio = sound ? Track(writer, true, w, h, fps) : -1;
        writer.Call(5);
        int stride = (w * 3 + 3) & ~3;
        byte[] bgr = new byte[stride * h], nv12 = new byte[w * h * 3 / 2], pcm = new byte[sound ? 48000 / fps * 4 : 0];
        long frame = 0;
        int n;
        // The file is open and the encoder has its formats. Only now may the desk's clock start.
        if (token != null)
        {
            if (!File.Exists(path)) throw new IOException("The recording file is not there");
            Studio.Core.EncoderReady.Say(Output, token, w, h, fps, sound);
        }
        while ((n = Input.ReadAtLeast(bgr, bgr.Length, false)) != 0)
        {
            if (n != bgr.Length || frame >= Studio.Core.EncoderReady.Pictures(fps)) throw new InvalidDataException("Incomplete frame or recording limit");
            Input.ReadExactly(pcm);
            ConvertFrame(bgr, nv12, stride, w, h);
            long time = frame * 10000000 / fps, duration = (frame + 1) * 10000000 / fps - time;
            WriteSample(writer, video, nv12, time, duration);
            if (sound) WriteSample(writer, audio, pcm, time, duration);
            frame++;
        }
        if (frame == 0) return 4;
        writer.Call(11);
        Console.Error.WriteLine($"Encoded {frame} frames");
        return 0;
    }
    // Bottom-up padded BGR24 to limited-range BT.709 with 2x2 chroma averaging.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    static void ConvertFrame(byte[] bgr, byte[] dst, int stride, int w, int h)
    {
        for (int y = 0; y < h; y += 2)
            for (int x = 0; x < w; x += 2)
            {
                int b = 0, g = 0, r = 0;
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                    {
                        int k = (h - 1 - y - j) * stride + (x + i) * 3;
                        int B = bgr[k], G = bgr[k + 1], R = bgr[k + 2];
                        dst[(y + j) * w + x + i] = (byte)(16 + ((47 * R + 157 * G + 16 * B + 128) >> 8));
                        b += B; g += G; r += R;
                    }
                b = (b + 2) / 4; g = (g + 2) / 4; r = (r + 2) / 4;
                int uv = w * h + y / 2 * w + x;
                dst[uv] = (byte)(128 + ((-26 * r - 87 * g + 112 * b + 128) >> 8));
                dst[uv + 1] = (byte)(128 + ((112 * r - 102 * g - 10 * b + 128) >> 8));
            }
    }
    static Com? Read(Com reader, int stream, out int flags)
    {
        int status;
        nint sample;
        reader.Call(9, stream, 0, 0, (nint)(&status), 0, (nint)(&sample));
        flags = status;
        return sample == 0 ? null : new Com(sample);
    }
    static int Probe(string path, bool audio)
    {
        Check(MFCreateSourceReaderFromURL(path, 0, out var p));
        using var reader = new Com(p);
        using var request = TypeFor(audio, audio ? 1 : 0x3231564e);
        if (audio) Set(request, MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
        int stream = audio ? Audio : Video;
        reader.Call(7, stream, 0, request.Ptr);
        using var type = reader.Object(6, stream);
        int peak = 0, ch = audio ? Get(type, MF_MT_AUDIO_NUM_CHANNELS) : 0;
        if (audio && (ch < 1 || Get(type, MF_MT_AUDIO_BITS_PER_SAMPLE) != 16)) return 4;
        long frames = 0;
        for (int i = 0; audio || i < 100; i++)
        {
            using var sample = Read(reader, stream, out int flags);
            if ((flags & 2) != 0) break;
            if (sample == null) continue;
            using var buffer = sample.Object(41);
            byte* data;
            int length;
            buffer.Call(3, (nint)(&data), 0, (nint)(&length));
            try
            {
                if (audio)
                {
                    peak = Peak(new ReadOnlySpan<byte>(data, length), peak);
                    frames += length / (ch * 2);
                }
                else
                {
                    var (w, h) = Size(type);
                    int stride = Stride(type, w);
                    if (w <= 0 || h <= 0 || stride < w || stride > 4L * w || length < (long)stride * h) return 4;
                    Console.WriteLine($"{w} {h} {data[h / 4 * stride + w / 2]} {data[(int)(h * 3L / 4) * stride + w / 2]}");
                    return 0;
                }
            }
            finally { buffer.Call(4); }
        }
        if (!audio) return 4;
        Console.WriteLine($"{Get(type, MF_MT_AUDIO_SAMPLES_PER_SECOND)} {ch} {frames} {peak}");
        return 0;
    }
}
