using System.Drawing;

namespace WplacePainter.Core;

// toa do bang 63 mau wplace (ho tro ca 2x32 mac dinh va bo cuc xuong dong 4x16, 3x22...)
public sealed class PaletteBarLayout
{
    public IReadOnlyDictionary<int, Point2i> TileCenters { get; }
    public double StepX { get; }
    public int MatchedTiles { get; }
    public string LayoutKind { get; }
    public Point2i? TransparentTileCenter { get; }

    public PaletteBarLayout(
        IReadOnlyDictionary<int, Point2i> tileCenters,
        double stepX,
        int matchedTiles,
        string layoutKind = "2x32",
        Point2i? transparentTileCenter = null)
    {
        TileCenters = tileCenters;
        StepX = stepX;
        MatchedTiles = matchedTiles;
        LayoutKind = layoutKind;
        TransparentTileCenter = transparentTileCenter;
    }

    public bool TryGetTileCenter(int paletteIndex, out Point2i center) =>
        TileCenters.TryGetValue(paletteIndex, out center);

    public Point2i GetTileCenter(int paletteIndex)
    {
        if (TileCenters.TryGetValue(paletteIndex, out Point2i pt))
        {
            return pt;
        }

        int clamped = Math.Clamp(paletteIndex, 0, WplacePalette.Colors.Length - 1);
        return TileCenters.TryGetValue(clamped, out pt) ? pt : new Point2i(0, 0);
    }
}

// tu dong nhan dien vi tri thanh 63 mau paint pixel tren man hinh wplace theo moi ti le giao dien
public static class PaletteBarDetector
{
    private readonly record struct CandTile(int PalIdx, int MinX, int MaxX, int MinY, int MaxY, int RunCount)
    {
        public double Cx => (MinX + MaxX) * 0.5;
        public double Cy => (MinY + MaxY) * 0.5;
        public int W => MaxX - MinX + 1;
        public int H => MaxY - MinY + 1;
    }

    private sealed class MutableTile
    {
        public int PalIdx;
        public int MinX;
        public int MaxX;
        public int MinY;
        public int MaxY;
        public int RunCount;

        public CandTile ToImmutable() => new(PalIdx, MinX, MaxX, MinY, MaxY, RunCount);
    }

    private static readonly int[] Row0RefineCols = [6, 8, 11, 13, 21, 31];
    private static readonly int[] Row1RefineCols = [32, 34, 39, 43, 48, 55];

    // bang tra 32768 mau luong tu hoa 5-bit/kenh cho buoc do tu do (cap nhat theo palette version)
    private static readonly object LutLock = new();
    private static int _lutVersion = -1;
    private static byte[]? _quantizedLut;

    private static (int ColA, RgbColor ColorA, int ColB, RgbColor ColorB)[] GetAnchorPairs(PaletteColor[] palette) =>
    [
        (8, palette[8].Color, 31, palette[31].Color),
        (8, palette[8].Color, 21, palette[21].Color),
        (11, palette[11].Color, 28, palette[28].Color),
        (13, palette[13].Color, 31, palette[31].Color)
    ];

    private static byte[] GetQuantizedLut()
    {
        int ver = WplacePalette.Version;
        byte[]? cached = _quantizedLut;
        if (cached is not null && _lutVersion == ver)
        {
            return cached;
        }

        lock (LutLock)
        {
            ver = WplacePalette.Version;
            if (_quantizedLut is not null && _lutVersion == ver)
            {
                return _quantizedLut;
            }
            _quantizedLut = BuildQuantizedLut(WplacePalette.Colors, WplacePalette.WhiteMapBackgrounds);
            _lutVersion = ver;
            return _quantizedLut;
        }
    }

    private static byte[] BuildQuantizedLut(PaletteColor[] palette, RgbColor[] whiteBgs)
    {
        var lut = new byte[32768];
        Array.Fill(lut, (byte)255);

        for (int r5 = 0; r5 < 32; r5++)
        {
            byte r = (byte)((r5 << 3) | 4);
            for (int g5 = 0; g5 < 32; g5++)
            {
                byte g = (byte)((g5 << 3) | 4);
                for (int b5 = 0; b5 < 32; b5++)
                {
                    byte b = (byte)((b5 << 3) | 4);
                    var probe = new RgbColor(r, g, b);

                    // bo qua nen gan trang/ban do va xam nhat de tranh bat nham nen trinh duyet
                    bool skipBg = false;
                    foreach (RgbColor bg in whiteBgs)
                    {
                        if (ManhattanDist(probe, bg) <= 24)
                        {
                            skipBg = true;
                            break;
                        }
                    }
                    if (skipBg) continue;

                    int bestIdx = -1;
                    int bestD = int.MaxValue;
                    for (int i = 0; i < palette.Length; i++)
                    {
                        if (i == 5) continue; // bo qua trang vi trung nen ui trang
                        int d = ManhattanDist(probe, palette[i].Color);
                        if (d < bestD)
                        {
                            bestD = d;
                            bestIdx = i;
                        }
                    }

                    if (bestIdx >= 0 && bestD <= 42)
                    {
                        lut[(r5 << 10) | (g5 << 5) | b5] = (byte)bestIdx;
                    }
                }
            }
        }

        return lut;
    }

    public static PaletteBarLayout? DetectOnScreen(GridRegion scanRegion)
    {
        Rectangle bounds;
        try
        {
            var regRect = new Rectangle(scanRegion.X, scanRegion.Y, Math.Max(1, scanRegion.Width), Math.Max(1, scanRegion.Height));
            bounds = Screen.FromRectangle(regRect).Bounds;
        }
        catch
        {
            bounds = Win32Native.GetVirtualScreenRect();
        }

        if (bounds.Width < 120 || bounds.Height < 120)
        {
            bounds = Win32Native.GetVirtualScreenRect();
        }

        // uu tien quet 48% nua duoi man hinh vi menu paint mac dinh nam o day
        int stripH = Math.Max(160, (int)Math.Round(bounds.Height * 0.48));
        int stripY = bounds.Bottom - stripH;
        var bottomStrip = new GridRegion(bounds.X, stripY, bounds.Width, stripH);

        PaletteBarLayout? layout = DetectInRegion(bottomStrip);
        if (layout is not null)
        {
            return layout;
        }

        // du phong quet toan man hinh neu nguoi dung doi bo cuc hoac chia doi cua so
        var fullScreen = new GridRegion(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        return DetectInRegion(fullScreen);
    }

    private static PaletteBarLayout? DetectInRegion(GridRegion captureRegion)
    {
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(captureRegion);
        PaletteBarLayout? local;
        using (bmp)
        {
            local = DetectInBuffer(bgra, captureRegion.Width, captureRegion.Height, stride);
        }

        if (local is null) return null;

        var translated = new Dictionary<int, Point2i>(local.TileCenters.Count);
        foreach (var kv in local.TileCenters)
        {
            translated[kv.Key] = new Point2i(kv.Value.X + captureRegion.X, kv.Value.Y + captureRegion.Y);
        }

        Point2i? transAbs = local.TransparentTileCenter is Point2i tLoc
            ? new Point2i(tLoc.X + captureRegion.X, tLoc.Y + captureRegion.Y)
            : null;

        return new PaletteBarLayout(translated, local.StepX, local.MatchedTiles, local.LayoutKind, transAbs);
    }

    public static PaletteBarLayout? DetectInBuffer(byte[] bgra, int width, int height, int stride)
    {
        if (width < 200 || height < 80 || bgra.Length < height * stride)
        {
            return null;
        }

        // buoc 1: do nhanh bo cuc chuan 2x32
        PaletteBarLayout? exact2x32 = DetectStandard2x32(bgra, width, height, stride, WplacePalette.Colors, 55, 65, 12f);
        if (exact2x32 is not null)
        {
            return exact2x32;
        }

        // buoc 2: du phong do tu do khi menu bi gap thanh 4x16, 3x22, 8x8 hoac an bot mau
        return DetectWrappedGridInBuffer(bgra, width, height, stride);
    }

    // che do do noi nguong danh rieng cho buoc hieu chuan lan dau tren may lech ICC / Night Light manh
    public static PaletteBarLayout? DetectForCalibrationInBuffer(byte[] bgra, int width, int height, int stride)
    {
        if (width < 200 || height < 80 || bgra.Length < height * stride)
        {
            return null;
        }

        PaletteBarLayout? tight = DetectInBuffer(bgra, width, height, stride);
        if (tight is not null)
        {
            return tight;
        }

        PaletteBarLayout? wide = DetectStandard2x32(bgra, width, height, stride, WplacePalette.DefaultColors, 115, 130, 24f);
        if (wide is not null)
        {
            return wide;
        }

        return DetectStandard2x32(bgra, width, height, stride, WplacePalette.Colors, 115, 130, 24f);
    }

    private static PaletteBarLayout? DetectStandard2x32(
        byte[] bgra, int width, int height, int stride,
        PaletteColor[] palette, int anchorMaxManh, int rowMaxManh, float rowMaxDe)
    {
        if (width < 320) return null;

        var anchorPairs = GetAnchorPairs(palette);
        var runsA = new List<double>(8);
        var runsB = new List<double>(8);

        for (int y = height - 16; y >= 8; y -= 2)
        {
            for (int pIdx = 0; pIdx < anchorPairs.Length; pIdx++)
            {
                var anchor = anchorPairs[pIdx];
                FindAnchorRunsOnRow(bgra, width, stride, y, anchor.ColorA, anchorMaxManh, runsA);
                if (runsA.Count == 0) continue;

                FindAnchorRunsOnRow(bgra, width, stride, y, anchor.ColorB, anchorMaxManh, runsB);
                if (runsB.Count == 0) continue;

                int colSpan = anchor.ColB - anchor.ColA;
                for (int ia = 0; ia < runsA.Count; ia++)
                {
                    double xA = runsA[ia];
                    for (int ib = 0; ib < runsB.Count; ib++)
                    {
                        double xB = runsB[ib];
                        if (xB <= xA) continue;

                        double stepX = (xB - xA) / colSpan;
                        if (stepX < 10.0 || stepX > 75.0) continue;

                        double x0 = xA - anchor.ColA * stepX;
                        if (x0 < 2.0 || x0 + 31.0 * stepX >= width - 2.0) continue;

                        int r0Matches = CountRowMatches(bgra, width, height, stride, x0, stepX, y, 0, palette, rowMaxManh, rowMaxDe);
                        if (r0Matches < 24) continue;

                        int y1Min = (int)Math.Floor(y + stepX * 0.65);
                        int y1Max = Math.Min(height - 3, (int)Math.Ceiling(y + stepX * 1.45));
                        int bestY1 = -1;
                        int bestR1Matches = 0;

                        for (int y1 = y1Min; y1 <= y1Max; y1 += 2)
                        {
                            int r1 = CountRowMatches(bgra, width, height, stride, x0, stepX, y1, 1, palette, rowMaxManh, rowMaxDe);
                            if (r1 > bestR1Matches)
                            {
                                bestR1Matches = r1;
                                bestY1 = y1;
                            }
                        }

                        if (bestR1Matches >= 23 && (r0Matches + bestR1Matches) >= 50 && bestY1 > y)
                        {
                            double refinedRow0Y = RefineRowCenterY(bgra, width, height, stride, x0, stepX, y, Row0RefineCols, stepX, palette, rowMaxManh);
                            double refinedRow1Y = RefineRowCenterY(bgra, width, height, stride, x0, stepX, bestY1, Row1RefineCols, stepX, palette, rowMaxManh);
                            var (refX0, refStepX) = RefineHorizontalGrid(bgra, width, height, stride, x0, stepX, refinedRow0Y, refinedRow1Y, palette, rowMaxManh);

                            int totalMatched = CountRowMatches(bgra, width, height, stride, refX0, refStepX, (int)Math.Round(refinedRow0Y), 0, palette, rowMaxManh, rowMaxDe)
                                + CountRowMatches(bgra, width, height, stride, refX0, refStepX, (int)Math.Round(refinedRow1Y), 1, palette, rowMaxManh, rowMaxDe);

                            var centers = new Dictionary<int, Point2i>(palette.Length);
                            for (int idx = 0; idx < palette.Length; idx++)
                            {
                                int col = idx % 32;
                                int row = idx / 32;
                                int cx = (int)Math.Round(refX0 + col * refStepX);
                                int cy = (int)Math.Round(row == 0 ? refinedRow0Y : refinedRow1Y);
                                centers[idx] = new Point2i(cx, cy);
                            }

                            var transCand = new Point2i((int)Math.Round(refX0 + 31 * refStepX), (int)Math.Round(refinedRow1Y));
                            Point2i? transCenter = VerifyTransparentTileInBox(bgra, width, height, stride, transCand, refStepX)
                                ? transCand
                                : null;

                            return new PaletteBarLayout(centers, refStepX, totalMatched, "2x32", transCenter);
                        }
                    }
                }
            }
        }

        return null;
    }

    // do tu do cho cac bo cuc menu bi xuong dong (4x16, 3x22, 8x8) hoac dang bat loc mau
    private static PaletteBarLayout? DetectWrappedGridInBuffer(byte[] bgra, int width, int height, int stride)
    {
        byte[] qLut = GetQuantizedLut();
        var active = new List<MutableTile>(64);
        var finished = new List<CandTile>(256);

        for (int y = 0; y < height; y += 2)
        {
            int rowBase = y * stride;
            int runPal = -1;
            int runStart = 0;

            void FlushRun(int runEnd)
            {
                int len = runEnd - runStart + 1;
                if (runPal < 0 || len < 10 || len > 68) return;

                bool merged = false;
                for (int k = active.Count - 1; k >= 0; k--)
                {
                    MutableTile t = active[k];
                    if (y - t.MaxY > 4)
                    {
                        finished.Add(t.ToImmutable());
                        active.RemoveAt(k);
                        continue;
                    }
                    if (t.PalIdx != runPal) continue;

                    int overlap = Math.Min(t.MaxX, runEnd) - Math.Max(t.MinX, runStart) + 1;
                    int minW = Math.Min(t.MaxX - t.MinX + 1, len);
                    if (overlap >= minW * 0.5)
                    {
                        t.MinX = Math.Min(t.MinX, runStart);
                        t.MaxX = Math.Max(t.MaxX, runEnd);
                        t.MaxY = y;
                        t.RunCount++;
                        merged = true;
                        break;
                    }
                }

                if (!merged)
                {
                    active.Add(new MutableTile
                    {
                        PalIdx = runPal,
                        MinX = runStart,
                        MaxX = runEnd,
                        MinY = y,
                        MaxY = y,
                        RunCount = 1
                    });
                }
            }

            for (int x = 0; x < width; x++)
            {
                int px = rowBase + x * 4;
                int lutKey = ((bgra[px + 2] >> 3) << 10) | ((bgra[px + 1] >> 3) << 5) | (bgra[px] >> 3);
                byte hit = qLut[lutKey];
                int palIdx = hit == 255 ? -1 : hit;

                if (palIdx == runPal) continue;
                if (runPal >= 0) FlushRun(x - 1);
                runPal = palIdx;
                runStart = x;
            }
            if (runPal >= 0) FlushRun(width - 1);
        }

        foreach (MutableTile t in active)
        {
            finished.Add(t.ToImmutable());
        }

        // loc theo kich thuoc hop ly cua 1 o mau
        var validTiles = new List<CandTile>(finished.Count);
        foreach (CandTile t in finished)
        {
            if (t.RunCount >= 3 && t.W is >= 10 and <= 68 && t.H is >= 6 and <= 68 &&
                t.W >= t.H * 0.55 && t.H >= t.W * 0.30)
            {
                validTiles.Add(t);
            }
        }

        if (validTiles.Count < 12) return null;

        validTiles.Sort((a, b) => a.Cy.CompareTo(b.Cy));
        var heights = validTiles.Select(t => t.H).OrderBy(h => h).ToList();
        double medianH = heights[heights.Count / 2];
        double rowTolY = Math.Max(10.0, medianH * 0.70);

        // gom cac o thanh tung hang ngang
        var rows = new List<List<CandTile>>();
        foreach (CandTile t in validTiles)
        {
            if (rows.Count == 0 || Math.Abs(t.Cy - rows[^1][0].Cy) > rowTolY)
            {
                rows.Add([t]);
            }
            else
            {
                rows[^1].Add(t);
            }
        }

        for (int r = 0; r < rows.Count; r++)
        {
            rows[r].Sort((a, b) => a.Cx.CompareTo(b.Cx));
            // loai trung lap tai cung 1 cot neu bi tach doi doc do badge
            var dedup = new List<CandTile>(rows[r].Count);
            foreach (CandTile t in rows[r])
            {
                if (dedup.Count > 0 && Math.Abs(t.Cx - dedup[^1].Cx) < Math.Max(8.0, t.W * 0.5))
                {
                    if (t.H * t.W > dedup[^1].H * dedup[^1].W)
                    {
                        dedup[^1] = t;
                    }
                }
                else
                {
                    dedup.Add(t);
                }
            }
            rows[r] = dedup;
        }

        // chi giu cac hang co >= 3 o mau
        rows = rows.Where(r => r.Count >= 3).ToList();
        if (rows.Count == 0) return null;

        // chon cum cac hang lien tiep (chieu cao <= 380px) khop thu tu tang dan cua bang 63 mau
        int bestR0 = -1, bestR1 = -1;
        int bestUnique = 0;
        double bestMonoRatio = 0.0;

        for (int r0 = 0; r0 < rows.Count; r0++)
        {
            double topY = rows[r0][0].Cy;
            for (int r1 = r0; r1 < rows.Count; r1++)
            {
                double botY = rows[r1][0].Cy;
                if (botY - topY > 380.0) break;

                var seq = new List<CandTile>();
                for (int r = r0; r <= r1; r++)
                {
                    seq.AddRange(rows[r]);
                }
                if (seq.Count < 12) continue;

                int monoPairs = 0;
                int totalPairs = seq.Count - 1;
                for (int i = 0; i < totalPairs; i++)
                {
                    if (seq[i + 1].PalIdx > seq[i].PalIdx) monoPairs++;
                }

                double ratio = totalPairs > 0 ? monoPairs / (double)totalPairs : 0.0;
                int uniqueCount = seq.Select(s => s.PalIdx).Distinct().Count();
                if (uniqueCount >= 12 && ratio >= 0.72 &&
                    (uniqueCount > bestUnique || (uniqueCount == bestUnique && ratio > bestMonoRatio)))
                {
                    bestUnique = uniqueCount;
                    bestMonoRatio = ratio;
                    bestR0 = r0;
                    bestR1 = r1;
                }
            }
        }

        if (bestR0 < 0) return null;

        var selectedRows = rows.GetRange(bestR0, bestR1 - bestR0 + 1);

        // uoc luong khoang cach stepX tu cac cap o ke nhau trong cung hang
        var stepSamples = new List<double>(32);
        var widthSamples = new List<double>(32);
        foreach (var rList in selectedRows)
        {
            for (int i = 0; i < rList.Count; i++)
            {
                widthSamples.Add(rList[i].W);
                if (i + 1 < rList.Count)
                {
                    int dIdx = rList[i + 1].PalIdx - rList[i].PalIdx;
                    if (dIdx is >= 1 and <= 4)
                    {
                        double dx = rList[i + 1].Cx - rList[i].Cx;
                        double s = dx / dIdx;
                        if (s is >= 10.0 and <= 75.0)
                        {
                            stepSamples.Add(s);
                        }
                    }
                }
            }
        }

        widthSamples.Sort();
        double estW = widthSamples[widthSamples.Count / 2];
        double estStepX = estW + 3.0;
        if (stepSamples.Count >= 4)
        {
            stepSamples.Sort();
            estStepX = stepSamples[stepSamples.Count / 2];
        }

        // giu cac o dung thu tu trong cum va loai nhieu ngoai le
        var tileCenters = new Dictionary<int, Point2i>(63);
        var rowEntries = new List<List<(int PalIdx, Point2i Center)>>(selectedRows.Count);

        foreach (var rList in selectedRows)
        {
            double rowCy = rList.Select(t => t.Cy).OrderBy(v => v).ElementAt(rList.Count / 2);
            int cyInt = (int)Math.Round(rowCy);
            var cleanRow = new List<(int PalIdx, Point2i Center)>(rList.Count);
            foreach (CandTile t in rList)
            {
                var pt = new Point2i((int)Math.Round(t.Cx), cyInt);
                if (VerifyTileColorRgbBox(bgra, width, height, stride, pt, estStepX, WplacePalette.Colors[t.PalIdx].Color))
                {
                    tileCenters[t.PalIdx] = pt;
                    cleanRow.Add((t.PalIdx, pt));
                }
            }
            if (cleanRow.Count > 0)
            {
                rowEntries.Add(cleanRow);
            }
        }

        // noi suy cac o thieu (dac biet la White idx=5 nam giua 3..6) tren cung hang va verify lai mau
        foreach (var cleanRow in rowEntries)
        {
            for (int i = 0; i + 1 < cleanRow.Count; i++)
            {
                int idxA = cleanRow[i].PalIdx;
                int idxB = cleanRow[i + 1].PalIdx;
                int gap = idxB - idxA;
                if (gap >= 2 && gap <= 6)
                {
                    Point2i pA = cleanRow[i].Center;
                    Point2i pB = cleanRow[i + 1].Center;
                    double actualStep = (pB.X - pA.X) / (double)gap;
                    if (Math.Abs(actualStep - estStepX) <= Math.Max(4.0, estStepX * 0.25))
                    {
                        for (int k = 1; k < gap; k++)
                        {
                            int missIdx = idxA + k;
                            if (tileCenters.ContainsKey(missIdx)) continue;
                            int mx = (int)Math.Round(pA.X + k * actualStep);
                            var candPt = new Point2i(mx, pA.Y);
                            if (VerifyTileColorRgbBox(bgra, width, height, stride, candPt, estStepX, WplacePalette.Colors[missIdx].Color))
                            {
                                tileCenters[missIdx] = candPt;
                            }
                        }
                    }
                }
            }
        }

        if (tileCenters.Count < 12) return null;

        Point2i? transCenter = null;
        if (tileCenters.TryGetValue(62, out Point2i lastSolid))
        {
            var candRight = new Point2i((int)Math.Round(lastSolid.X + estStepX), lastSolid.Y);
            if (VerifyTransparentTileInBox(bgra, width, height, stride, candRight, estStepX))
            {
                transCenter = candRight;
            }
        }

        return new PaletteBarLayout(tileCenters, estStepX, tileCenters.Count, "Wrapped", transCenter);
    }

    // xac minh o trong suot (hoa tiet caro trang-xam o cuoi bang mau) de click reset mau trc khi chon mau moi
    public static bool VerifyTransparentTileOnScreen(Point2i tileAbs, double stepX)
    {
        int half = Math.Max(4, (int)Math.Ceiling(stepX * 0.42));
        var patchRegion = new GridRegion(tileAbs.X - half, tileAbs.Y - half, half * 2 + 1, half * 2 + 1);
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(patchRegion);
        using (bmp)
        {
            var localCenter = new Point2i(patchRegion.Width / 2, patchRegion.Height / 2);
            return VerifyTransparentTileInBox(bgra, patchRegion.Width, patchRegion.Height, stride, localCenter, stepX);
        }
    }

    internal static bool VerifyTransparentTileInBox(
        byte[] bgra, int width, int height, int stride, Point2i center, double stepX)
    {
        int r = Math.Max(3, (int)Math.Round(stepX * 0.32));
        int x0 = Math.Max(0, center.X - r);
        int x1 = Math.Min(width - 1, center.X + r);
        int y0 = Math.Max(0, center.Y - r);
        int y1 = Math.Min(height - 1, center.Y + r);
        if (x1 < x0 || y1 < y0) return false;

        int total = 0;
        int whitePx = 0;
        int greyPx = 0;
        int vividPx = 0;

        for (int y = y0; y <= y1; y++)
        {
            int rowBase = y * stride;
            for (int x = x0; x <= x1; x++)
            {
                int px = rowBase + x * 4;
                byte b = bgra[px];
                byte g = bgra[px + 1];
                byte rr = bgra[px + 2];
                int maxC = Math.Max(rr, Math.Max(g, b));
                int minC = Math.Min(rr, Math.Min(g, b));
                int chroma = maxC - minC;
                total++;

                if (chroma > 35)
                {
                    vividPx++;
                }
                else if (chroma <= 22 && minC >= 228)
                {
                    whitePx++;
                }
                else if (chroma <= 24 && maxC <= 224 && minC >= 145)
                {
                    greyPx++;
                }
            }
        }

        if (total <= 0) return false;
        return whitePx >= total * 0.18 && greyPx >= total * 0.15 && vividPx <= total * 0.10;
    }

    public static bool VerifyTileColorOnScreen(Point2i tileAbs, double stepX, RgbColor expected)
    {
        int half = Math.Max(4, (int)Math.Ceiling(stepX * 0.42));
        var patchRegion = new GridRegion(tileAbs.X - half, tileAbs.Y - half, half * 2 + 1, half * 2 + 1);
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(patchRegion);
        using (bmp)
        {
            return ContainsMatchingColorInBox(bgra, patchRegion.Width, patchRegion.Height, stride,
                0, patchRegion.Width - 1, 0, patchRegion.Height - 1, expected);
        }
    }

    public static bool VerifyTileColor(byte[] bgra, int width, int height, int stride, PaletteBarLayout layout, int paletteIndex)
    {
        if (paletteIndex < 0 || paletteIndex >= WplacePalette.Colors.Length)
        {
            return false;
        }
        if (!layout.TryGetTileCenter(paletteIndex, out Point2i center))
        {
            return false;
        }

        return VerifyTileColorRgbBox(bgra, width, height, stride, center, layout.StepX, WplacePalette.Colors[paletteIndex].Color);
    }

    private static bool VerifyTileColorRgbBox(
        byte[] bgra, int width, int height, int stride,
        Point2i center, double stepX, RgbColor expected)
    {
        int rx = Math.Max(2, (int)Math.Round(stepX * 0.34));
        int ry = Math.Max(2, (int)Math.Round(stepX * 0.34));
        return ContainsMatchingColorInBox(
            bgra, width, height, stride,
            center.X - rx, center.X + rx,
            center.Y - ry, center.Y + ry,
            expected);
    }

    private static bool ContainsMatchingColorInBox(
        byte[] bgra, int width, int height, int stride,
        int minX, int maxX, int minY, int maxY, RgbColor expected)
    {
        int x0 = Math.Max(0, minX);
        int x1 = Math.Min(width - 1, maxX);
        int y0 = Math.Max(0, minY);
        int y1 = Math.Min(height - 1, maxY);

        for (int y = y0; y <= y1; y++)
        {
            int rowBase = y * stride;
            for (int x = x0; x <= x1; x++)
            {
                int px = rowBase + x * 4;
                var c = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                if (ManhattanDist(c, expected) <= 55 || ColorMath.DeltaE2000(c, expected) <= 12f)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static void FindAnchorRunsOnRow(byte[] bgra, int width, int stride, int y, RgbColor target, int maxManhattan, List<double> centersOut)
    {
        centersOut.Clear();
        int rowBase = y * stride;
        int runStart = -1;

        for (int x = 0; x < width; x++)
        {
            int px = rowBase + x * 4;
            int dist = Math.Abs(bgra[px + 2] - target.R) + Math.Abs(bgra[px + 1] - target.G) + Math.Abs(bgra[px] - target.B);
            if (dist <= maxManhattan)
            {
                if (runStart < 0) runStart = x;
            }
            else if (runStart >= 0)
            {
                int len = x - runStart;
                if (len is >= 4 and <= 70)
                {
                    centersOut.Add((runStart + x - 1) * 0.5);
                }
                runStart = -1;
            }
        }

        if (runStart >= 0)
        {
            int len = width - runStart;
            if (len is >= 4 and <= 70)
            {
                centersOut.Add((runStart + width - 1) * 0.5);
            }
        }
    }

    private static int CountRowMatches(
        byte[] bgra, int width, int height, int stride, double x0, double stepX, int yCenter, int rowIdx,
        PaletteColor[] palette, int rowMaxManh, float rowMaxDe)
    {
        int startIdx = rowIdx * 32;
        int endIdx = rowIdx == 0 ? 32 : 63; // bo o cuoi hang 1 (trong suot)
        int matches = 0;

        for (int idx = startIdx; idx < endIdx; idx++)
        {
            int col = idx % 32;
            int cx = (int)Math.Round(x0 + col * stepX);
            RgbColor expected = palette[idx].Color;

            bool hit = false;
            for (int dy = -1; dy <= 1 && !hit; dy++)
            {
                int py = yCenter + dy;
                if ((uint)py >= (uint)height) continue;
                int rowBase = py * stride;
                for (int dx = -2; dx <= 2; dx += 2)
                {
                    int pxX = cx + dx;
                    if ((uint)pxX >= (uint)width) continue;
                    int px = rowBase + pxX * 4;
                    var c = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                    if (ManhattanDist(c, expected) <= rowMaxManh || ColorMath.DeltaE2000(c, expected) <= rowMaxDe)
                    {
                        hit = true;
                        break;
                    }
                }
            }

            if (hit) matches++;
        }

        return matches;
    }

    private static double RefineRowCenterY(
        byte[] bgra, int width, int height, int stride,
        double x0, double stepX, int seedY, int[] palIndices, double estSize,
        PaletteColor[] palette, int rowMaxManh)
    {
        var centers = new List<double>(palIndices.Length);
        int maxHalf = Math.Max(12, (int)Math.Ceiling(estSize * 0.75));
        int leftBias = -Math.Max(2, (int)Math.Round(estSize * 0.18));

        foreach (int idx in palIndices)
        {
            int col = idx % 32;
            int sx = Math.Clamp((int)Math.Round(x0 + col * stepX) + leftBias, 0, width - 1);
            RgbColor target = palette[idx].Color;

            // tim diem y ben trong o (tranh badge trang goc tren)
            int hitY = -1;
            for (int d = -3; d <= 5; d++)
            {
                int cy = seedY + d;
                if ((uint)cy >= (uint)height) continue;
                int px = cy * stride + sx * 4;
                var c = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                if (ManhattanDist(c, target) <= rowMaxManh)
                {
                    hitY = cy;
                    break;
                }
            }
            if (hitY < 0) continue;

            int top = hitY;
            while (top > Math.Max(0, hitY - maxHalf))
            {
                int px = (top - 1) * stride + sx * 4;
                var c = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                if (ManhattanDist(c, target) <= rowMaxManh + 15) top--;
                else break;
            }

            int bot = hitY;
            while (bot < Math.Min(height - 1, hitY + maxHalf))
            {
                int px = (bot + 1) * stride + sx * 4;
                var c = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                if (ManhattanDist(c, target) <= rowMaxManh + 15) bot++;
                else break;
            }

            if (bot - top + 1 >= 6)
            {
                centers.Add((top + bot) * 0.5);
            }
        }

        if (centers.Count == 0) return seedY;
        centers.Sort();
        return centers[centers.Count / 2];
    }

    private static (double X0, double StepX) RefineHorizontalGrid(
        byte[] bgra, int width, int height, int stride,
        double estX0, double estStepX, double row0Y, double row1Y,
        PaletteColor[] palette, int rowMaxManh)
    {
        var samples = new List<(int Col, double CenterX)>(32);
        int y0 = Math.Clamp((int)Math.Round(row0Y) + Math.Max(1, (int)Math.Round(estStepX * 0.12)), 0, height - 1);
        int y1 = Math.Clamp((int)Math.Round(row1Y) + Math.Max(1, (int)Math.Round(estStepX * 0.12)), 0, height - 1);
        int maxHalf = Math.Max(10, (int)Math.Ceiling(estStepX * 0.65));

        void SampleRow(int startIdx, int endIdx, int sy)
        {
            int rowBase = sy * stride;
            for (int idx = startIdx; idx < endIdx; idx++)
            {
                int col = idx % 32;
                int sx = Math.Clamp((int)Math.Round(estX0 + col * estStepX), 0, width - 1);
                RgbColor target = palette[idx].Color;
                int px = rowBase + sx * 4;
                if (ManhattanDist(new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]), target) > rowMaxManh)
                {
                    continue;
                }

                int left = sx;
                while (left > Math.Max(0, sx - maxHalf))
                {
                    int lp = rowBase + (left - 1) * 4;
                    if (ManhattanDist(new RgbColor(bgra[lp + 2], bgra[lp + 1], bgra[lp]), target) <= rowMaxManh + 15) left--;
                    else break;
                }

                int right = sx;
                while (right < Math.Min(width - 1, sx + maxHalf))
                {
                    int rp = rowBase + (right + 1) * 4;
                    if (ManhattanDist(new RgbColor(bgra[rp + 2], bgra[rp + 1], bgra[rp]), target) <= rowMaxManh + 15) right++;
                    else break;
                }

                int spanW = right - left + 1;
                if (spanW >= 5 && spanW <= estStepX * 1.15)
                {
                    samples.Add((col, (left + right) * 0.5));
                }
            }
        }

        SampleRow(0, 32, y0);
        SampleRow(32, 63, y1);

        if (samples.Count < 8)
        {
            return (estX0, estStepX);
        }

        // hoi quy tuyen tinh don gian x = X0 + col * StepX
        double meanC = 0.0, meanX = 0.0;
        foreach (var s in samples)
        {
            meanC += s.Col;
            meanX += s.CenterX;
        }
        meanC /= samples.Count;
        meanX /= samples.Count;

        double num = 0.0, den = 0.0;
        foreach (var s in samples)
        {
            double dc = s.Col - meanC;
            num += dc * (s.CenterX - meanX);
            den += dc * dc;
        }

        if (den < 10.0) return (estX0, estStepX);
        double refStep = num / den;
        if (Math.Abs(refStep - estStepX) > 2.5) return (estX0, estStepX);
        double refX0 = meanX - refStep * meanC;
        return (refX0, refStep);
    }

    // tim nut bat "hien thi dau danh dau pixel da to" (icon con mat to nen xanh #0069ff) tren thanh cong cu phia tren bang mau
    public static Point2i? FindActivePaintedMarkerToggleOnScreen(PaletteBarLayout layout)
    {
        if (layout.TileCenters.Count == 0 || layout.StepX < 6.0)
        {
            return null;
        }

        int palMinX = int.MaxValue;
        int palMaxX = int.MinValue;
        int minTileY = int.MaxValue;
        foreach (Point2i pt in layout.TileCenters.Values)
        {
            if (pt.X < palMinX) palMinX = pt.X;
            if (pt.X > palMaxX) palMaxX = pt.X;
            if (pt.Y < minTileY) minTileY = pt.Y;
        }

        double spanW = Math.Max(layout.StepX * 8.0, palMaxX - palMinX);
        int stripX = (int)Math.Floor(palMinX + spanW * 0.10);
        int stripRight = (int)Math.Ceiling(palMinX + spanW * 0.74);
        int stripTop = (int)Math.Floor(minTileY - layout.StepX * 3.8);
        int stripBottom = (int)Math.Ceiling(minTileY - layout.StepX * 0.70);

        Rectangle vScreen = Win32Native.GetVirtualScreenRect();
        int capX = Math.Clamp(stripX, vScreen.Left, vScreen.Right - 1);
        int capY = Math.Clamp(stripTop, vScreen.Top, vScreen.Bottom - 1);
        int capR = Math.Clamp(stripRight, capX + 1, vScreen.Right);
        int capB = Math.Clamp(stripBottom, capY + 1, vScreen.Bottom);
        int capW = capR - capX;
        int capH = capB - capY;
        if (capW < 24 || capH < 12)
        {
            return null;
        }

        var stripRegion = new GridRegion(capX, capY, capW, capH);
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(stripRegion);
        try
        {
            Point2i? local = FindActivePaintedMarkerToggleInBuffer(bgra, bmp.Width, bmp.Height, stride, layout.StepX);
            return local is Point2i p ? new Point2i(capX + p.X, capY + p.Y) : null;
        }
        finally
        {
            bmp.Dispose();
        }
    }

    internal static Point2i? FindActivePaintedMarkerToggleInBuffer(
        byte[] bgra,
        int width,
        int height,
        int stride,
        double stepX)
    {
        if (width < 12 || height < 12)
        {
            return null;
        }

        static bool IsVividBlue(byte b, byte g, byte r) =>
            b >= 170 && r <= 90 && g >= 45 && g <= 175 && (b - r) >= 110 && (b - g) >= 40;

        static bool IsLightEyePixel(byte b, byte g, byte r) =>
            r >= 175 && g >= 195 && b >= 220;

        var visited = new bool[width * height];
        var queue = new Queue<int>(256);
        int minBtnPx = Math.Max(8, (int)Math.Floor(stepX * 0.55));
        int maxBtnPx = Math.Max(32, (int)Math.Ceiling(stepX * 2.4));

        Point2i? bestCenter = null;
        int bestMinX = int.MaxValue;

        for (int y = 0; y < height; y++)
        {
            int rowOff = y * stride;
            for (int x = 0; x < width; x++)
            {
                int vIdx = y * width + x;
                if (visited[vIdx]) continue;

                int off = rowOff + x * 4;
                if (!IsVividBlue(bgra[off], bgra[off + 1], bgra[off + 2]))
                {
                    continue;
                }

                visited[vIdx] = true;
                queue.Enqueue(vIdx);

                int minX = x, maxX = x, minY = y, maxY = y;
                int count = 0;

                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    int cx = cur % width;
                    int cy = cur / width;
                    count++;

                    if (cx < minX) minX = cx;
                    if (cx > maxX) maxX = cx;
                    if (cy < minY) minY = cy;
                    if (cy > maxY) maxY = cy;

                    if (cx + 1 < width)
                    {
                        int ni = cur + 1;
                        if (!visited[ni])
                        {
                            int no = cy * stride + (cx + 1) * 4;
                            if (IsVividBlue(bgra[no], bgra[no + 1], bgra[no + 2]))
                            {
                                visited[ni] = true;
                                queue.Enqueue(ni);
                            }
                        }
                    }
                    if (cx - 1 >= 0)
                    {
                        int ni = cur - 1;
                        if (!visited[ni])
                        {
                            int no = cy * stride + (cx - 1) * 4;
                            if (IsVividBlue(bgra[no], bgra[no + 1], bgra[no + 2]))
                            {
                                visited[ni] = true;
                                queue.Enqueue(ni);
                            }
                        }
                    }
                    if (cy + 1 < height)
                    {
                        int ni = cur + width;
                        if (!visited[ni])
                        {
                            int no = (cy + 1) * stride + cx * 4;
                            if (IsVividBlue(bgra[no], bgra[no + 1], bgra[no + 2]))
                            {
                                visited[ni] = true;
                                queue.Enqueue(ni);
                            }
                        }
                    }
                    if (cy - 1 >= 0)
                    {
                        int ni = cur - width;
                        if (!visited[ni])
                        {
                            int no = (cy - 1) * stride + cx * 4;
                            if (IsVividBlue(bgra[no], bgra[no + 1], bgra[no + 2]))
                            {
                                visited[ni] = true;
                                queue.Enqueue(ni);
                            }
                        }
                    }
                }

                int bw = maxX - minX + 1;
                int bh = maxY - minY + 1;
                if (bw < minBtnPx || bw > maxBtnPx || bh < minBtnPx || bh > maxBtnPx)
                {
                    continue;
                }

                if (Math.Abs(bw - bh) > Math.Max(4, (int)Math.Round(Math.Max(bw, bh) * 0.35)))
                {
                    continue;
                }

                if (count < (bw * bh) * 0.30)
                {
                    continue;
                }

                // thu hep khung vao trong ~15% (>=2px) de phan biet nut bat nen xanh voi nut tat chi co vien focus xanh ben ngoai
                int inset = Math.Max(2, (int)Math.Round(Math.Min(bw, bh) * 0.15));
                int inMinX = minX + inset;
                int inMaxX = maxX - inset;
                int inMinY = minY + inset;
                int inMaxY = maxY - inset;
                if (inMaxX <= inMinX || inMaxY <= inMinY)
                {
                    continue;
                }

                int inTotal = (inMaxX - inMinX + 1) * (inMaxY - inMinY + 1);
                int inBlue = 0;
                int inLight = 0;
                for (int iy = inMinY; iy <= inMaxY; iy++)
                {
                    int iRow = iy * stride;
                    for (int ix = inMinX; ix <= inMaxX; ix++)
                    {
                        int io = iRow + ix * 4;
                        byte b = bgra[io];
                        byte g = bgra[io + 1];
                        byte r = bgra[io + 2];
                        if (IsVividBlue(b, g, r))
                        {
                            inBlue++;
                        }
                        else if (IsLightEyePixel(b, g, r))
                        {
                            inLight++;
                        }
                    }
                }

                double innerBlueRatio = inBlue / (double)inTotal;
                double innerLightRatio = inLight / (double)inTotal;
                if (innerBlueRatio < 0.38 || innerLightRatio < 0.04)
                {
                    continue;
                }

                if (minX < bestMinX)
                {
                    bestMinX = minX;
                    bestCenter = new Point2i((minX + maxX) / 2, (minY + maxY) / 2);
                }
            }
        }

        return bestCenter;
    }

    private static int ManhattanDist(RgbColor a, RgbColor b) =>
        Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
}
