using System.Runtime.InteropServices;

internal static partial class Native
{
    [DllImport("combase", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int WindowsCreateString(string value, int length, out nint handle);
    [DllImport("combase")] static extern int WindowsDeleteString(nint s);
    [DllImport("combase")] static extern int RoGetActivationFactory(nint name, in Guid iid, out nint p);
    [DllImport("combase")] static extern int RoActivateInstance(nint name, out nint p);
    sealed class HString : IDisposable
    {
        public readonly nint Handle;
        public HString(string text) => Check(WindowsCreateString(text, text.Length, out Handle));
        public void Dispose() => WindowsDeleteString(Handle);
    }
    static Com Factory(string name, string iid)
    {
        using var h = new HString("Windows." + name);
        Check(RoGetActivationFactory(h.Handle, new Guid(iid), out var p));
        return new(p);
    }
    static Com Instance(string name, string iid)
    {
        using var h = new HString("Windows." + name);
        Check(RoActivateInstance(h.Handle, out var p));
        using var instance = new Com(p);
        return instance.Query(new Guid(iid));
    }
    // IAsyncInfo.Status, then IAsyncOperation<T>.GetResults or IAsyncAction.GetResults.
    static nint Finish(Com operation, bool action = false)
    {
        using (operation)
        using (var info = operation.Query(new Guid("00000036-0000-0000-c000-000000000046")))
        {
            while (info.Result(7) == 0) Thread.Sleep(1);
            if (!action) return operation.Result(8);
            operation.Call(8);
            return 0;
        }
    }
    static unsafe int Pdf(string[] args)
    {
        if (args.Length != 2) return 1;
        using var storage = Factory("Storage.StorageFile", "5984C710-DAF2-43C8-8BB4-A4D3EACFD03F");
        using var path = new HString(Path.GetFullPath(args[0]));
        using var file = new Com(Finish(storage.Object(6, path.Handle)));
        using var pdf = Factory("Data.Pdf.PdfDocument", "433A0B5F-C007-4788-90F2-08143D922599");
        using var document = new Com(Finish(pdf.Object(6, file.Ptr)));
        if (document.Result(8) != 0) return 2;
        int count = (int)document.Result(7);
        if (count is < 1 or > 200) return 3;
        using var encoders = Factory("Graphics.Imaging.BitmapEncoder", "A74356A7-A4E4-4EB9-8E40-564DE7E1CCB2");
        Guid png;
        encoders.Call(8, (nint)(&png));
        using var readerFactory = Factory("Storage.Streams.DataReader", "D7527847-57DA-4E15-914C-06806699A098");
        long total = 0;
        for (int i = 0; i < count; i++)
        {
            using var page = document.Object(6, i);
            using var close = page.Query(new Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e"));
            long size = page.Result(10);
            float w = BitConverter.Int32BitsToSingle((int)size), h = BitConverter.Int32BitsToSingle((int)(size >> 32));
            if (!float.IsFinite(w) || !float.IsFinite(h) || w <= 0 || h <= 0) return 4;
            double scale = 1920d / Math.Max(w, h);
            int Pixels(float length) => Math.Max(1, (int)Math.Round(length * scale, MidpointRounding.AwayFromZero));
            using var options = Instance("Data.Pdf.PdfPageRenderOptions", "3C98056F-B7CF-4C29-9A04-52D90267F425");
            options.Call(9, Pixels(w));
            options.Call(11, Pixels(h));
            options.Call(17, (nint)(&png));
            using var stream = Instance("Storage.Streams.InMemoryRandomAccessStream", "905A0FE1-BC53-11DF-8C49-001E4FC686DA");
            Finish(page.Object(7, stream.Ptr, options.Ptr), true);
            close.Call(6);
            long length = stream.Result(6);
            if (length is < 32 or > 20_000_000 || (total += length) > 500_000_000) return 5;
            using var input = stream.Object(8, 0);
            using var reader = readerFactory.Object(6, input.Ptr);
            if (Finish(reader.Object(29, (int)length)) != length) return 6;
            byte[] data = new byte[length];
            fixed (byte* p = data) reader.Call(14, data.Length, (nint)p);
            using var output = new FileStream(Path.Combine(args[1], $"page-{i + 1}.png"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            output.Write(data);
        }
        Console.WriteLine($"Pages: {count}");
        return 0;
    }
}
