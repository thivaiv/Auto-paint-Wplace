using System.Drawing;

namespace WplacePainter.Core;

// hoc lai dung 63 mau thuc te dang hien thi tren man hinh cua tung may tinh
public static class PaletteCalibrator
{
    public static PaletteProfile? DetectAndCalibrateOnScreen(GridRegion? hintRegion = null)
    {
        Rectangle bounds;
        try
        {
            if (hintRegion is GridRegion hr)
            {
                bounds = Screen.FromRectangle(new Rectangle(hr.X, hr.Y, Math.Max(1, hr.Width), Math.Max(1, hr.Height))).Bounds;
            }
            else
            {
                bounds = Screen.FromPoint(Cursor.Position).Bounds;
            }
        }
        catch
        {
            bounds = Win32Native.GetVirtualScreenRect();
        }

        if (bounds.Width < 120 || bounds.Height < 120)
        {
            bounds = Win32Native.GetVirtualScreenRect();
        }

        // uu tien quet 48% phia duoi man hinh truoc cho nhanh
        int stripH = Math.Max(180, (int)Math.Round(bounds.Height * 0.48));
        var bottomStrip = new GridRegion(bounds.X, bounds.Bottom - stripH, bounds.Width, stripH);
        PaletteProfile? p = TryCalibrateRegion(bottomStrip);
        if (p is not null) return p;

        var full = new GridRegion(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        return TryCalibrateRegion(full);
    }

    private static PaletteProfile? TryCalibrateRegion(GridRegion reg)
    {
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(reg);
        using (bmp)
        {
            return DetectAndCalibrateInBuffer(bgra, reg.Width, reg.Height, stride);
        }
    }

    public static PaletteProfile? DetectAndCalibrateInBuffer(byte[] bgra, int width, int height, int stride)
    {
        PaletteBarLayout? layout = PaletteBarDetector.DetectForCalibrationInBuffer(bgra, width, height, stride);
        if (layout is null || layout.MatchedTiles < 40)
        {
            return null;
        }

        return SampleFromLayout(bgra, width, height, stride, layout);
    }

    public static PaletteProfile? CalibrateFromDraggedBoxOnScreen(GridRegion box, int rows, int cols)
    {
        if (box.Width < 24 || box.Height < 16) return null;

        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(box);
        using (bmp)
        {
            return CalibrateFromDraggedBox(bgra, box.Width, box.Height, stride, rows, cols);
        }
    }

    public static PaletteProfile? CalibrateFromDraggedBox(
        byte[] bgra, int width, int height, int stride, int rows, int cols)
    {
        if (width < 24 || height < 16 || rows <= 0 || cols <= 0 || bgra.Length < height * stride)
        {
            return null;
        }

        // neu nguoi dung khoanh khung quanh menu 2x32, thu bat tam tu dong truoc de dat do chinh xac tuyet doi
        if (rows == 2 && cols == 32)
        {
            PaletteBarLayout? detected = PaletteBarDetector.DetectForCalibrationInBuffer(bgra, width, height, stride);
            if (detected is not null && detected.MatchedTiles >= 50)
            {
                return SampleFromLayout(bgra, width, height, stride, detected);
            }
        }

        var (left, top, right, bot) = TrimUniformMargin(bgra, width, height, stride, cols, rows);
        double stepX = (right - left + 1) / (double)cols;
        double stepY = (bot - top + 1) / (double)rows;
        if (stepX < 4.0 || stepY < 4.0) return null;

        int n = WplacePalette.DefaultColors.Length;
        var sampled = new RgbColor[n];
        for (int idx = 0; idx < n; idx++)
        {
            int r = idx / cols;
            int c = idx % cols;
            if (r >= rows)
            {
                sampled[idx] = WplacePalette.DefaultColors[idx].Color;
                continue;
            }
            double cx = left + (c + 0.5) * stepX;
            double cy = top + (r + 0.5) * stepY;
            sampled[idx] = SampleCleanTileColor(bgra, width, height, stride, cx, cy, stepX, stepY);
        }

        RgbColor[] mapBgs = WplacePalette.ComputeAdaptedMapBackgrounds(sampled);
        return PaletteProfile.FromCalibratedColors(sampled, mapBgs, rows, cols, $"{rows}x{cols}");
    }

    private static PaletteProfile SampleFromLayout(byte[] bgra, int width, int height, int stride, PaletteBarLayout layout)
    {
        int n = WplacePalette.DefaultColors.Length;
        var sampled = new RgbColor[n];
        double stepY = layout.StepX;
        if (layout.TryGetTileCenter(0, out Point2i p0) && layout.TryGetTileCenter(32, out Point2i p32))
        {
            int dy = Math.Abs(p32.Y - p0.Y);
            if (dy >= 8) stepY = dy;
        }

        for (int idx = 0; idx < n; idx++)
        {
            if (layout.TryGetTileCenter(idx, out Point2i center))
            {
                sampled[idx] = SampleCleanTileColor(bgra, width, height, stride, center.X, center.Y, layout.StepX, stepY);
            }
            else
            {
                sampled[idx] = WplacePalette.DefaultColors[idx].Color;
            }
        }

        int rows = layout.LayoutKind == "2x32" ? 2 : 0;
        int cols = layout.LayoutKind == "2x32" ? 32 : 0;
        RgbColor[] mapBgs = WplacePalette.ComputeAdaptedMapBackgrounds(sampled);
        return PaletteProfile.FromCalibratedColors(sampled, mapBgs, rows, cols, layout.LayoutKind);
    }

    // lay mau o phan duoi-trai trong o mau (tranh badge trang goc tren-phai va vien toi ngoai) bang median cum chiem uu the
    internal static RgbColor SampleCleanTileColor(
        byte[] bgra, int width, int height, int stride,
        double cx, double cy, double stepX, double stepY)
    {
        int xMinA = Math.Max(0, (int)Math.Ceiling(cx - stepX * 0.34));
        int xMaxA = Math.Min(width - 1, (int)Math.Floor(cx + stepX * 0.26));
        int yMinA = Math.Max(0, (int)Math.Ceiling(cy + stepY * 0.02));
        int yMaxA = Math.Min(height - 1, (int)Math.Floor(cy + stepY * 0.34));

        int xMinB = xMinA;
        int xMaxB = Math.Min(width - 1, (int)Math.Floor(cx - stepX * 0.10));
        int yMinB = Math.Max(0, (int)Math.Ceiling(cy - stepY * 0.24));
        int yMaxB = Math.Min(height - 1, yMinA - 1);

        var samples = new List<RgbColor>(128);

        void CollectBox(int x0, int x1, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                int rowBase = y * stride;
                for (int x = x0; x <= x1; x++)
                {
                    int px = rowBase + x * 4;
                    samples.Add(new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]));
                }
            }
        }

        CollectBox(xMinA, xMaxA, yMinA, yMaxA);
        CollectBox(xMinB, xMaxB, yMinB, yMaxB);

        if (samples.Count == 0)
        {
            int px = Math.Clamp((int)Math.Round(cy), 0, height - 1) * stride + Math.Clamp((int)Math.Round(cx), 0, width - 1) * 4;
            return new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
        }

        // tim cum mau chiem da so nhat de loai nhieu badge trang hoac vien o
        var bins = new Dictionary<int, List<RgbColor>>(16);
        foreach (RgbColor c in samples)
        {
            int key = ((c.R >> 3) << 10) | ((c.G >> 3) << 5) | (c.B >> 3);
            if (!bins.TryGetValue(key, out var list))
            {
                list = [];
                bins[key] = list;
            }
            list.Add(c);
        }

        List<RgbColor>? bestBin = null;
        foreach (var list in bins.Values)
        {
            if (bestBin is null || list.Count > bestBin.Count)
            {
                bestBin = list;
            }
        }

        RgbColor anchor = bestBin![bestBin.Count / 2];
        var cluster = new List<RgbColor>(samples.Count);
        foreach (RgbColor c in samples)
        {
            int md = Math.Abs(c.R - anchor.R) + Math.Abs(c.G - anchor.G) + Math.Abs(c.B - anchor.B);
            if (md <= 24)
            {
                cluster.Add(c);
            }
        }
        if (cluster.Count == 0) cluster = bestBin;

        var rs = new List<byte>(cluster.Count);
        var gs = new List<byte>(cluster.Count);
        var bs = new List<byte>(cluster.Count);
        foreach (RgbColor c in cluster)
        {
            rs.Add(c.R);
            gs.Add(c.G);
            bs.Add(c.B);
        }
        rs.Sort();
        gs.Sort();
        bs.Sort();
        int mid = cluster.Count / 2;
        return new RgbColor(rs[mid], gs[mid], bs[mid]);
    }

    // tu dong cat bo phan le trang/xam dong nhat xung quanh luoi o mau khi nguoi dung khoanh hoi rong
    private static (int Left, int Top, int Right, int Bot) TrimUniformMargin(
        byte[] bgra, int width, int height, int stride, int cols, int rows)
    {
        bool IsActiveRow(int y)
        {
            int rowBase = y * stride;
            byte minR = 255, maxR = 0, minG = 255, maxG = 0, minB = 255, maxB = 0;
            for (int x = 0; x < width; x += 2)
            {
                int px = rowBase + x * 4;
                byte b = bgra[px], g = bgra[px + 1], r = bgra[px + 2];
                if (r < minR) minR = r; if (r > maxR) maxR = r;
                if (g < minG) minG = g; if (g > maxG) maxG = g;
                if (b < minB) minB = b; if (b > maxB) maxB = b;
            }
            return (maxR - minR) + (maxG - minG) + (maxB - minB) > 95;
        }

        bool IsActiveCol(int x, int y0, int y1)
        {
            int off = x * 4;
            byte minR = 255, maxR = 0, minG = 255, maxG = 0, minB = 255, maxB = 0;
            for (int y = y0; y <= y1; y += 2)
            {
                int px = y * stride + off;
                byte b = bgra[px], g = bgra[px + 1], r = bgra[px + 2];
                if (r < minR) minR = r; if (r > maxR) maxR = r;
                if (g < minG) minG = g; if (g > maxG) maxG = g;
                if (b < minB) minB = b; if (b > maxB) maxB = b;
            }
            return (maxR - minR) + (maxG - minG) + (maxB - minB) > 95;
        }

        int top = 0;
        while (top < height - 1 && !IsActiveRow(top)) top++;
        int bot = height - 1;
        while (bot > top && !IsActiveRow(bot)) bot--;

        if (bot - top + 1 < rows * 6)
        {
            top = 0;
            bot = height - 1;
        }

        int left = 0;
        while (left < width - 1 && !IsActiveCol(left, top, bot)) left++;
        int right = width - 1;
        while (right > left && !IsActiveCol(right, top, bot)) right--;

        if (right - left + 1 < cols * 6)
        {
            left = 0;
            right = width - 1;
        }

        return (left, top, right, bot);
    }
}
