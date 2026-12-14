using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;

namespace WplacePainter.Core;

// thong tin so luong o con thieu cua tung mau trong vung quet
public sealed record PaletteBreakdownItem(
    PaletteColor Palette,
    int NeedCount,
    int SkippedCount,
    int RawPixels);

// quet va phan loai tat ca mau wplace con sot o chua to trong 1 vung man hinh
public static class ColorScanner
{
    private static readonly Dictionary<int, int> ExactPaletteLut = BuildExactPaletteLut();
    private static readonly HashSet<int> MapBgRgbSet = BuildMapBgSet();
    private const int WhitePaletteIndex = 5;

    private static Dictionary<int, int> BuildExactPaletteLut()
    {
        var lut = new Dictionary<int, int>(WplacePalette.Colors.Length);
        for (int i = 0; i < WplacePalette.Colors.Length; i++)
        {
            RgbColor c = WplacePalette.Colors[i].Color;
            int key = (c.R << 16) | (c.G << 8) | c.B;
            lut[key] = i;
        }
        return lut;
    }

    private static HashSet<int> BuildMapBgSet()
    {
        var set = new HashSet<int>(WplacePalette.WhiteMapBackgrounds.Length);
        foreach (RgbColor c in WplacePalette.WhiteMapBackgrounds)
        {
            set.Add((c.R << 16) | (c.G << 8) | c.B);
        }
        return set;
    }

    public static List<PaletteBreakdownItem> ScanScreen(GridRegion region, ScanOptions baseOpts)
    {
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(region);
        using (bmp)
        {
            return ScanPaletteBreakdown(bgra, region.Width, region.Height, stride, region, baseOpts);
        }
    }

    public static List<PaletteBreakdownItem> ScanPaletteBreakdown(
        byte[] bgra,
        int width,
        int height,
        int stride,
        GridRegion region,
        ScanOptions baseOpts)
    {
        if (width <= 0 || height <= 0 || bgra.Length < height * stride)
        {
            return [];
        }

        int paletteLen = WplacePalette.Colors.Length;
        int[] counts = new int[paletteLen];
        int totalExactHits = 0;

        // buoc 1: dem nhanh pixel khop chinh xac 63 mau wplace trong 1 luot duyet duy nhat
        for (int y = 0; y < height; y++)
        {
            int rowBase = y * stride;
            for (int x = 0; x < width; x++)
            {
                int px = rowBase + x * 4;
                int key = (bgra[px + 2] << 16) | (bgra[px + 1] << 8) | bgra[px];
                if (ExactPaletteLut.TryGetValue(key, out int idx))
                {
                    counts[idx]++;
                    totalExactHits++;
                }
            }
        }

        // du phong cho man hinh bi lech mau nhe do scaling/gamma trinh duyet
        if (totalExactHits < 16)
        {
            float nearMax = Math.Clamp(baseOpts.Tolerance, 3f, 7f);
            for (int y = 0; y < height; y += 2)
            {
                int rowBase = y * stride;
                for (int x = 0; x < width; x += 2)
                {
                    int px = rowBase + x * 4;
                    byte r = bgra[px + 2];
                    byte g = bgra[px + 1];
                    byte b = bgra[px];
                    int key = (r << 16) | (g << 8) | b;
                    if (MapBgRgbSet.Contains(key)) continue;

                    var (nearest, dE) = WplacePalette.FindNearest(new RgbColor(r, g, b));
                    float limit = nearest.Index == WhitePaletteIndex ? 1.8f : nearMax;
                    if (dE <= limit)
                    {
                        counts[nearest.Index] += 4;
                    }
                }
            }
        }

        int minPixelThreshold = Math.Max(1, baseOpts.MinBlobArea);
        var candidates = new List<(PaletteColor Pal, int RawPixels)>(24);
        for (int i = 0; i < paletteLen; i++)
        {
            if (counts[i] >= minPixelThreshold)
            {
                candidates.Add((WplacePalette.Colors[i], counts[i]));
            }
        }

        if (candidates.Count == 0)
        {
            return [];
        }

        candidates.Sort((a, b) => b.RawPixels.CompareTo(a.RawPixels));
        if (candidates.Count > 24)
        {
            candidates.RemoveRange(24, candidates.Count - 24);
        }

        // buoc 2: chay analyzer song song gioi han luong de dem chuan xac so o chua to tung mau
        var opts = new ScanOptions
        {
            Tolerance = baseOpts.Tolerance,
            DotMode = baseOpts.DotMode,
            MinBlobArea = baseOpts.MinBlobArea,
            ManualPitch = baseOpts.ManualPitch,
            PathMode = baseOpts.PathMode,
            StrictGridLock = baseOpts.StrictGridLock,
            ShapeFilter = baseOpts.ShapeFilter,
            PaletteLock = true,
            ExcludeColors = []
        };

        var results = new ConcurrentBag<PaletteBreakdownItem>();
        using var dummyBmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        int dop = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

        Parallel.ForEach(
            candidates,
            new ParallelOptions { MaxDegreeOfParallelism = dop },
            cand =>
            {
                ScanResult res = GridAnalyzer.AnalyzeBuffer(
                    dummyBmp,
                    bgra,
                    width,
                    height,
                    stride,
                    region,
                    [cand.Pal.Color],
                    opts);
                if (res.NeedRel.Count > 0)
                {
                    results.Add(new PaletteBreakdownItem(
                        cand.Pal,
                        res.NeedRel.Count,
                        res.SkippedRel.Count,
                        cand.RawPixels));
                }
            });

        var sorted = results.ToList();
        sorted.Sort((a, b) =>
        {
            int cmp = b.NeedCount.CompareTo(a.NeedCount);
            return cmp != 0 ? cmp : b.RawPixels.CompareTo(a.RawPixels);
        });
        return sorted;
    }
}
