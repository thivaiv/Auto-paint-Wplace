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

// tac vu quet san theo tung mau de tu dong pick va to lien tiep nhieu mau
public sealed record PaletteScanTask(
    PaletteColor Palette,
    List<Point2i> NeedAbs,
    int SkippedCount,
    float Pitch,
    float DotSize,
    float Tolerance,
    bool DotMode,
    RgbColor[] ExcludeColors,
    int RawPixels);

// quet va phan loai tat ca mau wplace con sot o chua to trong 1 vung man hinh
public static class ColorScanner
{
    private sealed record CacheSnapshot(
        int Version,
        PaletteColor[] Palette,
        Dictionary<int, int> ExactLut,
        HashSet<int> MapBgSet,
        (byte NearestIdx, byte MinDe10)[] DeLut);

    private static readonly object CacheLock = new();
    private static CacheSnapshot? _cache;
    private const int WhitePaletteIndex = 5;

    private static CacheSnapshot EnsureCache()
    {
        int ver = WplacePalette.Version;
        CacheSnapshot? snap = _cache;
        if (snap is not null && snap.Version == ver)
        {
            return snap;
        }

        lock (CacheLock)
        {
            ver = WplacePalette.Version;
            if (_cache is not null && _cache.Version == ver)
            {
                return _cache;
            }

            PaletteColor[] palette = WplacePalette.Colors;
            RgbColor[] bgs = WplacePalette.WhiteMapBackgrounds;
            _cache = new CacheSnapshot(
                ver,
                palette,
                BuildExactPaletteLut(palette),
                BuildMapBgSet(bgs),
                BuildQuantizedDeLut(palette));
            return _cache;
        }
    }

    private static Dictionary<int, int> BuildExactPaletteLut(PaletteColor[] palette)
    {
        var lut = new Dictionary<int, int>(palette.Length);
        for (int i = 0; i < palette.Length; i++)
        {
            RgbColor c = palette[i].Color;
            int key = (c.R << 16) | (c.G << 8) | c.B;
            lut[key] = i;
        }
        return lut;
    }

    private static HashSet<int> BuildMapBgSet(RgbColor[] bgs)
    {
        var set = new HashSet<int>(bgs.Length);
        foreach (RgbColor c in bgs)
        {
            set.Add((c.R << 16) | (c.G << 8) | c.B);
        }
        return set;
    }

    // bang tra 32768 khoi mau 5-bit anh xa ve mau gan nhat va sai lech ciede2000 (*10)
    private static (byte NearestIdx, byte MinDe10)[] BuildQuantizedDeLut(PaletteColor[] palette)
    {
        int n = palette.Length;
        var palLab = new (float L, float A, float B)[n];
        for (int i = 0; i < n; i++)
        {
            RgbColor c = palette[i].Color;
            palLab[i] = ColorMath.RgbToLab(c.R, c.G, c.B);
        }

        var lut = new (byte NearestIdx, byte MinDe10)[32768];
        Span<int> topIdx = stackalloc int[4];
        Span<float> topD76 = stackalloc float[4];

        for (int r5 = 0; r5 < 32; r5++)
        {
            byte r = (byte)((r5 << 3) | 4);
            for (int g5 = 0; g5 < 32; g5++)
            {
                byte g = (byte)((g5 << 3) | 4);
                for (int b5 = 0; b5 < 32; b5++)
                {
                    byte b = (byte)((b5 << 3) | 4);
                    var (l, a, bb) = ColorMath.RgbToLab(r, g, b);

                    int topCount = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float d76 = ColorMath.DeltaE(l, a, bb, palLab[i].L, palLab[i].A, palLab[i].B);
                        if (topCount < 4)
                        {
                            int pos = topCount;
                            while (pos > 0 && d76 < topD76[pos - 1])
                            {
                                topIdx[pos] = topIdx[pos - 1];
                                topD76[pos] = topD76[pos - 1];
                                pos--;
                            }
                            topIdx[pos] = i;
                            topD76[pos] = d76;
                            topCount++;
                        }
                        else if (d76 < topD76[3])
                        {
                            int pos = 3;
                            while (pos > 0 && d76 < topD76[pos - 1])
                            {
                                topIdx[pos] = topIdx[pos - 1];
                                topD76[pos] = topD76[pos - 1];
                                pos--;
                            }
                            topIdx[pos] = i;
                            topD76[pos] = d76;
                        }
                    }

                    int bestIdx = topIdx[0];
                    float bestDe2000 = float.MaxValue;
                    for (int k = 0; k < topCount; k++)
                    {
                        int idx = topIdx[k];
                        float d2000 = ColorMath.DeltaE2000(l, a, bb, palLab[idx].L, palLab[idx].A, palLab[idx].B);
                        if (d2000 < bestDe2000)
                        {
                            bestDe2000 = d2000;
                            bestIdx = idx;
                        }
                    }

                    byte de10 = (byte)Math.Clamp((int)Math.Round(bestDe2000 * 10f), 0, 255);
                    lut[(r5 << 10) | (g5 << 5) | b5] = ((byte)bestIdx, de10);
                }
            }
        }

        return lut;
    }

    public static List<PaletteBreakdownItem> ScanScreen(GridRegion region, ScanOptions baseOpts)
    {
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(region);
        using (bmp)
        {
            return ScanPaletteBreakdown(bgra, region.Width, region.Height, stride, region, baseOpts);
        }
    }

    public static List<PaletteScanTask> ScanTasksOnScreen(GridRegion region, ScanOptions baseOpts)
    {
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(region);
        using (bmp)
        {
            return ScanPaletteTasks(bgra, region.Width, region.Height, stride, region, baseOpts);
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
        List<PaletteScanTask> tasks = ScanPaletteTasks(bgra, width, height, stride, region, baseOpts);
        var items = new List<PaletteBreakdownItem>(tasks.Count);
        foreach (PaletteScanTask t in tasks)
        {
            items.Add(new PaletteBreakdownItem(t.Palette, t.NeedAbs.Count, t.SkippedCount, t.RawPixels));
        }
        return items;
    }

    public static List<PaletteScanTask> ScanPaletteTasks(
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

        CacheSnapshot cache = EnsureCache();
        PaletteColor[] palette = cache.Palette;
        int paletteLen = palette.Length;
        int[] counts = new int[paletteLen];
        bool[]? polyMask = region.HasPolygonMask
            ? RegionGeometry.RasterizePolygonMask(width, height, region.PolygonRel)
            : null;
        var deLut = cache.DeLut;
        RgbColor whiteRgb = palette[WhitePaletteIndex].Color;
        int maxDe10 = Math.Max((int)Math.Round((baseOpts.Tolerance + 3.5f) * 10f), 95);

        // buoc 1: dem pixel ca khop chinh xac lan gan dung ciede2000 cho tat ca 63 mau trong 1 luot
        for (int y = 0; y < height; y++)
        {
            int rowBase = y * stride;
            int maskBase = y * width;
            for (int x = 0; x < width; x++)
            {
                if (polyMask is not null && !polyMask[maskBase + x]) continue;
                int px = rowBase + x * 4;
                byte b = bgra[px];
                byte g = bgra[px + 1];
                byte r = bgra[px + 2];
                int key = (r << 16) | (g << 8) | b;

                if (cache.ExactLut.TryGetValue(key, out int exactIdx))
                {
                    counts[exactIdx]++;
                    continue;
                }

                if (cache.MapBgSet.Contains(key)) continue;

                var (nearIdx, de10) = deLut[((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3)];
                if (nearIdx == WhitePaletteIndex)
                {
                    // chi dem mau trang khi sat mau trang da hieu chuan de tranh dinh nen ban do gan trang
                    if (Math.Abs(r - whiteRgb.R) <= 12 &&
                        Math.Abs(g - whiteRgb.G) <= 12 &&
                        Math.Abs(b - whiteRgb.B) <= 12 &&
                        ColorMath.DeltaE2000(new RgbColor(r, g, b), whiteRgb) <= 2.2f)
                    {
                        counts[WhitePaletteIndex]++;
                    }
                }
                else if (de10 <= maxDe10)
                {
                    counts[nearIdx]++;
                }
            }
        }

        int minPixelThreshold = Math.Max(1, baseOpts.MinBlobArea);
        var candidates = new List<(PaletteColor Pal, int RawPixels)>(paletteLen);
        for (int i = 0; i < paletteLen; i++)
        {
            if (counts[i] >= minPixelThreshold)
            {
                candidates.Add((palette[i], counts[i]));
            }
        }

        if (candidates.Count == 0)
        {
            return [];
        }

        candidates.Sort((a, b) => b.RawPixels.CompareTo(a.RawPixels));

        // buoc 2: chay analyzer song song gioi han luong cho tung mau ung vien
        var opts = new ScanOptions
        {
            Tolerance = baseOpts.Tolerance,
            DotMode = baseOpts.DotMode,
            MinBlobArea = baseOpts.MinBlobArea,
            ManualPitch = baseOpts.ManualPitch,
            ReferenceDotSize = baseOpts.ReferenceDotSize,
            PathMode = baseOpts.PathMode,
            StrictGridLock = baseOpts.StrictGridLock,
            ShapeFilter = baseOpts.ShapeFilter,
            PaletteLock = true,
            ExcludeColors = []
        };

        var rawScans = new ConcurrentBag<(PaletteColor Pal, int RawPixels, ScanResult Res)>();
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
                rawScans.Add((cand.Pal, cand.RawPixels, res));
            });

        // tim co o va co cham nho tham chieu chung de cac mau da to kin khong bi nham o don da to thanh cham chua to
        float? consensusPitch = baseOpts.ManualPitch ?? SelectFundamentalConsensusPitch(rawScans);
        float? consensusDotSize = baseOpts.ReferenceDotSize ?? SelectConsensusDotSize(rawScans, consensusPitch);

        LatticeFit jointFit = default;
        if (baseOpts.StrictGridLock && consensusPitch is float cpJoint)
        {
            var jointPts = new List<(int X, int Y)>(256);
            foreach (var entry in rawScans)
            {
                foreach (Point2i pt in entry.Res.NeedRel)
                {
                    jointPts.Add((pt.X, pt.Y));
                }
            }
            if (jointPts.Count < 16)
            {
                foreach (var entry in rawScans)
                {
                    foreach (Point2i pt in entry.Res.SkippedRel)
                    {
                        jointPts.Add((pt.X, pt.Y));
                    }
                }
            }
            if (jointPts.Count >= 6)
            {
                jointFit = GridLattice.FitLattice(jointPts, cpJoint, Math.Max(3f, cpJoint * 0.6f), cpJoint);
            }
        }

        var lockedOpts = consensusPitch is float cp
            ? new ScanOptions
            {
                Tolerance = opts.Tolerance,
                DotMode = opts.DotMode,
                MinBlobArea = opts.MinBlobArea,
                ManualPitch = cp,
                ReferenceDotSize = consensusDotSize,
                PathMode = opts.PathMode,
                StrictGridLock = opts.StrictGridLock,
                ShapeFilter = opts.ShapeFilter,
                PaletteLock = true,
                ExcludeColors = []
            }
            : null;

        var unlockedJointOpts = jointFit.IsReliable
            ? new ScanOptions
            {
                Tolerance = opts.Tolerance,
                DotMode = opts.DotMode,
                MinBlobArea = opts.MinBlobArea,
                ManualPitch = jointFit.Pitch,
                ReferenceDotSize = consensusDotSize,
                PathMode = opts.PathMode,
                StrictGridLock = false,
                ShapeFilter = opts.ShapeFilter,
                PaletteLock = true,
                ExcludeColors = []
            }
            : null;

        var tasks = new List<PaletteScanTask>(candidates.Count);
        foreach (var entry in rawScans)
        {
            ScanResult finalRes = entry.Res;
            List<Point2i> needAbs = finalRes.NeedAbs;
            float usedPitch = finalRes.Pitch;

            bool needsJointRecover = baseOpts.StrictGridLock &&
                unlockedJointOpts is not null &&
                entry.Res.NeedRel.Count < 16 &&
                entry.Res.FilteredNoiseCount > 0;

            if (needsJointRecover)
            {
                ScanResult rec = GridAnalyzer.AnalyzeBuffer(
                    dummyBmp, bgra, width, height, stride, region, [entry.Pal.Color], unlockedJointOpts!);

                float maxOff = Math.Max(2.0f, jointFit.Pitch * 0.32f);
                var recoveredAbs = new List<Point2i>(rec.NeedAbs.Count);
                for (int i = 0; i < rec.NeedRel.Count; i++)
                {
                    Point2i rp = rec.NeedRel[i];
                    var (dx, dy) = GridLattice.DistanceToNearestCenter(rp.X, rp.Y, jointFit);
                    if (dx <= maxOff && dy <= maxOff)
                    {
                        recoveredAbs.Add(rec.NeedAbs[i]);
                    }
                }
                if (recoveredAbs.Count >= entry.Res.NeedAbs.Count)
                {
                    finalRes = rec;
                    needAbs = recoveredAbs;
                    usedPitch = jointFit.Pitch;
                }
            }
            else if (lockedOpts is not null &&
                     ((!entry.Res.GridLocked && entry.Res.NeedRel.Count < 4) ||
                      (consensusDotSize is float cDot && entry.Res.DotSize > cDot * 1.45f) ||
                      Math.Abs(entry.Res.Pitch - lockedOpts.ManualPitch!.Value) > lockedOpts.ManualPitch.Value * 0.06f))
            {
                finalRes = GridAnalyzer.AnalyzeBuffer(
                    dummyBmp, bgra, width, height, stride, region, [entry.Pal.Color], lockedOpts);
                needAbs = finalRes.NeedAbs;
                usedPitch = finalRes.Pitch;
            }

            if (needAbs.Count > 0)
            {
                tasks.Add(new PaletteScanTask(
                    entry.Pal,
                    needAbs,
                    finalRes.SkippedRel.Count,
                    usedPitch,
                    finalRes.DotSize,
                    finalRes.Tolerance,
                    finalRes.DotMode,
                    finalRes.ExcludeColors,
                    entry.RawPixels));
            }
        }

        // buoc 3: khu trung lap neu cung 1 o bi 2 mau gan nhau cung nhan -> giu mau co ciede2000 thap nhat
        ResolveCrossColorConflicts(tasks, bgra, width, height, stride, region);

        tasks.Sort((a, b) =>
        {
            int cmp = b.NeedAbs.Count.CompareTo(a.NeedAbs.Count);
            return cmp != 0 ? cmp : b.RawPixels.CompareTo(a.RawPixels);
        });
        return tasks;
    }

    private static float? SelectFundamentalConsensusPitch(
        ConcurrentBag<(PaletteColor Pal, int RawPixels, ScanResult Res)> rawScans)
    {
        var smallDotPitches = new List<float>();
        var allPitches = new List<float>();
        foreach (var entry in rawScans)
        {
            if ((entry.Res.GridLocked || entry.Res.NeedRel.Count >= 4) && entry.Res.Pitch >= 4f)
            {
                allPitches.Add(entry.Res.Pitch);
                if (entry.Res.DotSize > 0f && entry.Res.DotSize < entry.Res.Pitch * 0.68f)
                {
                    smallDotPitches.Add(entry.Res.Pitch);
                }
            }
        }

        List<float> pitches = smallDotPitches.Count > 0 ? smallDotPitches : allPitches;
        if (pitches.Count == 0) return null;
        pitches.Sort();

        float bestP = pitches[pitches.Count / 4];
        double bestScore = -1.0;

        foreach (float cand in pitches)
        {
            double score = 0.0;
            foreach (float p in pitches)
            {
                double ratio = p / cand;
                if (Math.Abs(ratio - 1.0) <= 0.08)
                {
                    score += 2.0;
                }
                else
                {
                    double mult = Math.Round(ratio);
                    if (mult is >= 2.0 and <= 3.0 && Math.Abs(ratio - mult) <= 0.08 * mult)
                    {
                        score += 1.2;
                    }
                }
            }

            if (score > bestScore + 1e-6)
            {
                bestScore = score;
                bestP = cand;
            }
        }

        return bestP;
    }

    private static float? SelectConsensusDotSize(
        ConcurrentBag<(PaletteColor Pal, int RawPixels, ScanResult Res)> rawScans,
        float? consensusPitch)
    {
        var sizes = new List<float>();
        foreach (var entry in rawScans)
        {
            float p = consensusPitch ?? entry.Res.Pitch;
            if (entry.Res.NeedRel.Count >= 2 && entry.Res.DotSize > 0f && entry.Res.DotSize < p * 0.68f)
            {
                sizes.Add(entry.Res.DotSize);
            }
        }

        if (sizes.Count == 0) return null;
        sizes.Sort();
        return sizes[sizes.Count / 2];
    }

    private static void ResolveCrossColorConflicts(
        List<PaletteScanTask> tasks,
        byte[] bgra,
        int width,
        int height,
        int stride,
        GridRegion region)
    {
        if (tasks.Count <= 1) return;

        var claims = new List<(int TaskIdx, int PtIdx, Point2i RelPt)>(256);
        for (int t = 0; t < tasks.Count; t++)
        {
            List<Point2i> pts = tasks[t].NeedAbs;
            for (int p = 0; p < pts.Count; p++)
            {
                claims.Add((t, p, new Point2i(pts[p].X - region.X, pts[p].Y - region.Y)));
            }
        }

        var bucket = new Dictionary<long, List<int>>(claims.Count);
        for (int c = 0; c < claims.Count; c++)
        {
            int gx = claims[c].RelPt.X >> 2;
            int gy = claims[c].RelPt.Y >> 2;
            long key = ((long)gx << 32) | (uint)gy;
            if (!bucket.TryGetValue(key, out var list))
            {
                list = [];
                bucket[key] = list;
            }
            list.Add(c);
        }

        var dropPerTask = new HashSet<int>[tasks.Count];
        for (int i = 0; i < claims.Count; i++)
        {
            var cur = claims[i];
            int gx = cur.RelPt.X >> 2;
            int gy = cur.RelPt.Y >> 2;

            bool hasConflict = false;
            int bestClaim = i;
            float bestDe = float.MaxValue;

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    long key = ((long)(gx + ox) << 32) | (uint)(gy + oy);
                    if (!bucket.TryGetValue(key, out var list)) continue;

                    for (int k = 0; k < list.Count; k++)
                    {
                        int j = list[k];
                        if (j == i || claims[j].TaskIdx == cur.TaskIdx) continue;
                        int dx = claims[j].RelPt.X - cur.RelPt.X;
                        int dy = claims[j].RelPt.Y - cur.RelPt.Y;
                        if (dx * dx + dy * dy <= 4)
                        {
                            if (!hasConflict)
                            {
                                hasConflict = true;
                                bestDe = MinPatchDe2000(bgra, width, height, stride, cur.RelPt.X, cur.RelPt.Y, tasks[cur.TaskIdx].Palette.Color);
                            }

                            float otherDe = MinPatchDe2000(bgra, width, height, stride, claims[j].RelPt.X, claims[j].RelPt.Y, tasks[claims[j].TaskIdx].Palette.Color);
                            if (otherDe < bestDe)
                            {
                                bestDe = otherDe;
                                bestClaim = j;
                            }
                        }
                    }
                }
            }

            if (hasConflict && bestClaim != i)
            {
                dropPerTask[cur.TaskIdx] ??= [];
                dropPerTask[cur.TaskIdx].Add(cur.PtIdx);
            }
        }

        for (int t = tasks.Count - 1; t >= 0; t--)
        {
            var drops = dropPerTask[t];
            if (drops is null || drops.Count == 0) continue;

            List<Point2i> pts = tasks[t].NeedAbs;
            var filtered = new List<Point2i>(pts.Count);
            for (int p = 0; p < pts.Count; p++)
            {
                if (!drops.Contains(p))
                {
                    filtered.Add(pts[p]);
                }
            }

            if (filtered.Count == 0)
            {
                tasks.RemoveAt(t);
            }
            else
            {
                tasks[t] = tasks[t] with { NeedAbs = filtered };
            }
        }
    }

    private static float MinPatchDe2000(byte[] bgra, int width, int height, int stride, int cx, int cy, RgbColor target)
    {
        float best = float.MaxValue;
        for (int y = Math.Max(0, cy - 1); y <= Math.Min(height - 1, cy + 1); y++)
        {
            int rowBase = y * stride;
            for (int x = Math.Max(0, cx - 1); x <= Math.Min(width - 1, cx + 1); x++)
            {
                int px = rowBase + x * 4;
                float d = ColorMath.DeltaE2000(new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]), target);
                if (d < best) best = d;
            }
        }
        return best;
    }
}
