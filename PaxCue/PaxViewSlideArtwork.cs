// Shared original illustration from Pax Suite / Suite / SlideArtwork.cs.
// Draw it at panel resolution in WPF so the ridges remain sharp at high DPI.
using System.Windows;
using System.Windows.Media;
namespace PresenterStudio;

/// <summary>Original line illustration. The three slide plates are a visual cue for the presentation app.</summary>
internal sealed class SlideArtwork : FrameworkElement
{
    private static readonly DrawingGroup Scene = Create();
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth < 1 || ActualHeight < 1) return;
        double scale = Math.Min(ActualWidth / 430, ActualHeight / 265);
        dc.PushTransform(new TranslateTransform((ActualWidth - 430 * scale) / 2, (ActualHeight - 265 * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawDrawing(Scene);
        dc.Pop(); dc.Pop();
    }

    private static Brush Gray(int v) => new SolidColorBrush(Color.FromRgb((byte)v, (byte)(v + 1), (byte)(v + 3)));
    private static Pen Stroke(int v, double width = 1) =>
        new(Gray(v), width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    private static DrawingGroup Create()
    {
        var group = new DrawingGroup();
        using (var c = group.Open())
        {
            // A faint registration grid, open at both ends.
            for (int x = 10; x < 429; x += 15)
                for (int y = 13; y < 258; y += 15)
                {
                    double edge = Math.Min(Math.Min(x, 429 - x), Math.Min(y, 258 - y));
                    c.DrawEllipse(Gray(30 + (int)Math.Min(24, edge * 0.6)), null, new(x, y), .76, .76);
                }
            Plate(c, 118, 31, 64);
            Plate(c, 91, 51, 104);
            const double left = 64, top = 71, w = 257, h = 152;
            c.PushTransform(new TranslateTransform(left, top));
            var silhouette = new RectangleGeometry(new Rect(0, 0, w, h), 10, 10);
            c.PushClip(silhouette);
            c.DrawRectangle(Gray(24), null, new(0, 0, w, h));
            // Moon and pinpoints are fully clipped by the ridge silhouettes below.
            c.DrawEllipse(new SolidColorBrush(Color.FromRgb(245, 244, 236)), null, new(171, 57), 24, 24);
            var rng = new Random(3883);
            for (int i = 0; i < 54; ++i)
            {
                double x = rng.NextDouble() * w, y = 6 + rng.NextDouble() * 81;
                double radius = .3 + rng.NextDouble() * .55;
                c.DrawEllipse(Gray(80 + rng.Next(118)), null, new(x, y), radius, radius);
            }
            Mountain(c, [new(0,87),new(36,67),new(52,73),new(83,47),new(108,64),
                new(119,60),new(146,77),new(159,72),new(194,89),new(229,57),new(257,66)], 58, 132, 135);
            Mountain(c, [new(0,61),new(25,56),new(46,69),new(76,76),new(102,92),new(128,94),
                new(163,109),new(197,93),new(230,83),new(257,70)], 40, 103, 141);
            Mountain(c, [new(0,106),new(27,95),new(50,104),new(72,102),new(107,114),new(141,110),
                new(191,86),new(204,89),new(244,74),new(257,77)], 27, 97, 160);
            Mountain(c, [new(0,91),new(23,106),new(42,109),new(76,123),new(105,125),new(144,131),
                new(179,126),new(222,104),new(257,100)], 16, 75, 162);
            c.Pop();
            c.DrawGeometry(null, Stroke(178, 1.1), silhouette);
            c.Pop();
            // An edit line with one selected range, with ticks beneath the foreground plate.
            c.DrawLine(Stroke(69, 1), new(64, 238), new(321, 238));
            c.DrawLine(Stroke(219, 1.5), new(64, 238), new(166, 238));
            c.DrawEllipse(Gray(246), null, new(166, 238), 3.6, 3.6);
            for (int i = 0; i < 26; i++)
                c.DrawLine(Stroke(i % 5 == 0 ? 93 : 60, .85), new(65 + i * 10.2, 245),
                    new(65 + i * 10.2, 245 + (i % 5 == 0 ? 4 : 2)));
        }
        group.Freeze();
        return group;
    }

    private static void Plate(DrawingContext c, double x, double y, int tone)
    {
        c.DrawRoundedRectangle(Gray(24), Stroke(tone, 1.1), new Rect(x, y, 257, 152), 10, 10);
        c.DrawLine(Stroke(tone, .85), new(x + 14, y + 10), new(x + 38, y + 10));
        for (int i = 0; i < 3; ++i)
            c.DrawEllipse(Gray(tone + 7), null, new(x + 230 + i * 7, y + 10), 1.35, 1.35);
    }

    private static void Mountain(DrawingContext c, Point[] range, int shade, int edge, int floor)
    {
        var points = new List<Point>();
        int cursor = 1;
        for (int i = 0; i < 259; i++)
        {
            while (range[cursor].X < i && cursor < range.Length - 1) cursor++;
            var a = range[cursor - 1];
            var b = range[cursor];
            double n = i + shade * .89;
            double relief = Math.Sin(n * .85) * .7 + Math.Sin(n * .31) * 1.25 + Math.Sin(n * 1.72) * .48;
            points.Add(new(i, a.Y + (b.Y - a.Y) * (i - a.X) / (b.X - a.X) + relief));
        }
        var solid = new StreamGeometry();
        using (var g = solid.Open())
        {
            g.BeginFigure(new Point(0, 155), true, true);
            g.PolyLineTo(points, true, false);
            g.LineTo(new(258, 155), true, false);
        }
        c.DrawGeometry(Gray(shade), null, solid);
        c.PushClip(solid);
        for (int band = 0; band < 17; band++)
        {
            var line = new StreamGeometry();
            using (var g = line.Open())
            {
                for (int x = 0; x < points.Count; x += 2)
                {
                    double v = band / 17.0;
                    double depth = points[x].Y * (1 - v) + floor * v +
                        Math.Sin(v * 8.2 + x * .032) * v * 6.5;
                    Point pt = new(x, depth);
                    if (x == 0) g.BeginFigure(pt, false, false); else g.LineTo(pt, true, false);
                }
            }
            c.DrawGeometry(null, Stroke(band == 0 ? edge + 36 : (int)(edge - (edge - shade) * band / 18.0),
                band == 0 ? 1.35 : .65), line);
        }
        c.Pop();
    }
}