using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenShortcut.Controls;

namespace OpenShortcut.IconGen;

internal static class Program
{
    private const double CanvasSize = 1024;
    private static readonly int[] IcoSizes = [256, 128, 64, 48, 32, 24, 16];

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string? sheetPath = null;
            string? outDir = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--sheet" && i + 1 < args.Length) sheetPath = args[++i];
                if (args[i] == "--out" && i + 1 < args.Length) outDir = args[++i];
            }

            outDir ??= Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Assets"));
            Directory.CreateDirectory(outDir);

            if (sheetPath != null)
            {
                RenderIconSheet(sheetPath);
                Console.WriteLine($"Sheet: {sheetPath}");
            }

            var sizes = new Dictionary<int, byte[]>();
            foreach (int size in IcoSizes)
            {
                sizes[size] = RenderPng(size);
            }

            File.WriteAllBytes(Path.Combine(outDir, "app-icon.png"), RenderPng(512));
            File.WriteAllBytes(Path.Combine(outDir, "app-icon-256.png"), sizes[256]);
            File.WriteAllBytes(Path.Combine(outDir, "app-icon-64.png"), sizes[64]);
            WriteIco(Path.Combine(outDir, "app.ico"), sizes);
            Console.WriteLine($"Icons written to {outDir}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static void WriteIconContent(DrawingContext dc)
    {
        var tile = RoundedRect(new Rect(54, 54, 916, 916), 228);
        var tileFill = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(150, 80),
            EndPoint = new Point(880, 960),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0x30, 0x36, 0x43), 0.0),
                new GradientStop(Color.FromRgb(0x1C, 0x20, 0x28), 0.48),
                new GradientStop(Color.FromRgb(0x0F, 0x11, 0x16), 1.0)
            }
        };
        dc.DrawGeometry(tileFill, null, tile);

        // Soft top-left sheen inside the tile.
        dc.PushClip(tile);
        var sheen = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(120, 60),
            EndPoint = new Point(620, 620),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.62)
            }
        };
        dc.DrawRectangle(sheen, null, new Rect(54, 54, 916, 916));

        // Warm ambient glow behind the wheel.
        var glow = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5,
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x36, 0xFF, 0x7A, 0x45), 0.0),
                new GradientStop(Color.FromArgb(0x12, 0xFF, 0x7A, 0x45), 0.55),
                new GradientStop(Color.FromArgb(0x00, 0xFF, 0x7A, 0x45), 1.0)
            }
        };
        dc.DrawEllipse(glow, null, new Point(512, 520), 440, 440);
        dc.Pop();

        // Subtle rim light around the tile.
        var rimBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0.1, 0.0),
            EndPoint = new Point(0.9, 1.0),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 0.45),
                new GradientStop(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 1.0)
            }
        };
        dc.DrawGeometry(null, new Pen(rimBrush, 5), RoundedRect(new Rect(57.5, 57.5, 909, 909), 225));

        // Disc shadow (drawn under wheel ring and disc).
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x4A, 0, 0, 0)), null, new Point(512, 535), 153, 153);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x26, 0, 0, 0)), null, new Point(512, 550), 158, 158);

        // Radial wheel: four rounded arcs with clean gaps.
        var wheelBrush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(250, 160),
            EndPoint = new Point(790, 870),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0xFF, 0xB3, 0x5E), 0.0),
                new GradientStop(Color.FromRgb(0xFF, 0x92, 0x4F), 0.34),
                new GradientStop(Color.FromRgb(0xFF, 0x70, 0x3F), 0.68),
                new GradientStop(Color.FromRgb(0xF1, 0x53, 0x30), 1.0)
            }
        };
        var wheelPen = new Pen(wheelBrush, 150)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            DashCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        wheelPen.Freeze();

        const double ringRadius = 238;
        const double sweep = 45;
        foreach (double centerAngle in new[] { -90.0, 0.0, 90.0, 180.0 })
        {
            double start = centerAngle - sweep / 2;
            double end = centerAngle + sweep / 2;
            dc.DrawGeometry(null, wheelPen, ArcGeometry(512, 512, ringRadius, start, end));
        }

        // Center disc.
        var discRect = new Rect(512 - 141, 512 - 141, 282, 282);
        var discBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0.15, 0.0),
            EndPoint = new Point(0.85, 1.0),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Color.FromRgb(0xF3, 0xF4, 0xF7), 0.55),
                new GradientStop(Color.FromRgb(0xE3, 0xE6, 0xEC), 1.0)
            }
        };
        dc.DrawEllipse(discBrush, new Pen(new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)), 4), new Point(512, 512), 141, 141);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x14, 0x10, 0x14, 0x1C)), 3), new Point(512, 512), 128, 128);

        // Cursor pointer.
        Geometry cursor = Geometry.Parse(IconData.Paths["Pointer"]);
        Rect b = cursor.Bounds;
        double targetHeight = 172;
        double scale = targetHeight / b.Height;
        double offsetX = 512 - (b.X + b.Width / 2) * scale + 8;
        double offsetY = 512 - (b.Y + b.Height / 2) * scale + 4;
        var cursorFill = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0x2B, 0x30, 0x3A), 0.0),
                new GradientStop(Color.FromRgb(0x13, 0x15, 0x1A), 1.0)
            }
        };
        dc.PushTransform(new TranslateTransform(offsetX, offsetY));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawGeometry(cursorFill, null, cursor);
        dc.Pop();
        dc.Pop();
    }

    private static byte[] RenderPng(int size)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            double scale = size / CanvasSize;
            dc.PushTransform(new ScaleTransform(scale, scale));
            WriteIconContent(dc);
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static void WriteIco(string path, IReadOnlyDictionary<int, byte[]> sizes)
    {
        var entries = sizes.OrderByDescending(kv => kv.Key).ToList();
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs, Encoding.ASCII, leaveOpen: true);

        bw.Write((ushort)0);
        bw.Write((ushort)1);
        bw.Write((ushort)entries.Count);

        int offset = 6 + 16 * entries.Count;
        foreach (var (size, bytes) in entries)
        {
            bw.Write((byte)(size >= 256 ? 0 : size));
            bw.Write((byte)(size >= 256 ? 0 : size));
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((ushort)1);
            bw.Write((ushort)32);
            bw.Write((uint)bytes.Length);
            bw.Write((uint)offset);
            offset += bytes.Length;
        }

        foreach (var (_, bytes) in entries)
        {
            bw.Write(bytes);
        }
    }

    private static StreamGeometry ArcGeometry(double cx, double cy, double radius, double startDeg, double endDeg)
    {
        Point start = Polar(cx, cy, radius, startDeg);
        Point end = Polar(cx, cy, radius, endDeg);
        var geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(start, isFilled: false, isClosed: false);
            ctx.ArcTo(end, new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        return geo;
    }

    private static Point Polar(double cx, double cy, double radius, double deg)
    {
        double rad = deg * Math.PI / 180.0;
        return new Point(cx + radius * Math.Cos(rad), cy + radius * Math.Sin(rad));
    }

    private static StreamGeometry RoundedRect(Rect rect, double radius)
    {
        double r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2);
        var geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(rect.Left + r, rect.Top), true, true);
            ctx.LineTo(new Point(rect.Right - r, rect.Top), true, false);
            ctx.ArcTo(new Point(rect.Right, rect.Top + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(rect.Right, rect.Bottom - r), true, false);
            ctx.ArcTo(new Point(rect.Right - r, rect.Bottom), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(rect.Left + r, rect.Bottom), true, false);
            ctx.ArcTo(new Point(rect.Left, rect.Bottom - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(rect.Left, rect.Top + r), true, false);
            ctx.ArcTo(new Point(rect.Left + r, rect.Top), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        return geo;
    }

    private static void RenderIconSheet(string path)
    {
        var names = IconData.Paths.Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        const int cols = 8;
        const int cellW = 168;
        const int cellH = 126;
        int rows = (int)Math.Ceiling(names.Count / (double)cols);
        int width = cols * cellW;
        int height = rows * cellH;

        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            var tf = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var borderPen = new Pen(new SolidColorBrush(Color.FromRgb(0xE2, 0xE5, 0xEA)), 1);
            var iconBrush = new SolidColorBrush(Color.FromRgb(0x17, 0x19, 0x1F));
            var labelBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4A, 0x55));

            for (int i = 0; i < names.Count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                double x = col * cellW;
                double y = row * cellH;
                dc.DrawRoundedRectangle(null, borderPen, new Rect(x + 5, y + 5, cellW - 10, cellH - 10), 8, 8);

                Geometry geo = Geometry.Parse(IconData.Paths[names[i]]);
                Rect b = geo.Bounds;
                double scale = Math.Min(58 / b.Width, 58 / b.Height);
                double tx = x + (cellW - b.Width * scale) / 2 - b.X * scale;
                double ty = y + 14 + (58 - b.Height * scale) / 2 - b.Y * scale;
                dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, tx, ty));
                dc.DrawGeometry(iconBrush, null, geo);
                dc.Pop();

                var label = new FormattedText(names[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 13, labelBrush, 1.0);
                dc.DrawText(label, new Point(x + (cellW - label.Width) / 2, y + 88));
            }
        }

        var bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
