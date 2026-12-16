using System.Drawing;

namespace WplacePainter.Core;

// phan tich luoi o vuong, tach khoi mau lon va loc o da to
public static class GridAnalyzer
{
    private readonly record struct BlobInfo(
        int Id,
        int Area,
        int MinX,
        int MaxX,
        int MinY,
        int MaxY,
        int CentroidX,
        int CentroidY,
        int RepX,
        int RepY,
        float MinDist);

    private static readonly (int dx, int dy)[] Dirs8 =
    [
        (-1, 0), (1, 0), (0, -1), (0, 1),
        (-1, -1), (1, -1), (-1, 1), (1, 1)
    ];

    private static readonly (int dx, int dy)[] Dirs4 =
    [
        (-1, 0), (1, 0), (0, -1), (0, 1)
    ];

    public static ScanResult AnalyzeScreen(
        GridRegion region,
        RgbColor targetColor,
        float tolerance,
        bool dotMode,
        int minBlobArea = 1,
        float? manualPitch = null,
        PathMode pathMode = PathMode.Serpentine) =>
        AnalyzeScreen(region, [targetColor], new ScanOptions
        {
            Tolerance = tolerance,
            DotMode = dotMode,
            MinBlobArea = minBlobArea,
            ManualPitch = manualPitch,
            PathMode = pathMode
        });

    public static ScanResult AnalyzeScreen(
        GridRegion region,
        IReadOnlyList<RgbColor> targetColors,
        ScanOptions options)
    {
        var (bmp, bgra, stride) = ScreenCapture.CaptureRegion(region);
        try
        {
            return AnalyzeBuffer(
                bmp,
                bgra,
                region.Width,
                region.Height,
                stride,
                region,
                targetColors,
                options);
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }

    // ham phan tich thuan tuy tren buffer anh de ho tro ca chay that va unit test
    public static ScanResult AnalyzeBuffer(
        Bitmap snapshot,
        byte[] bgra,
        int width,
        int height,
        int stride,
        GridRegion region,
        RgbColor targetColor,
        float tolerance,
        bool dotMode,
        int minBlobArea = 1,
        float? manualPitch = null,
        PathMode pathMode = PathMode.Serpentine) =>
        AnalyzeBuffer(
            snapshot,
            bgra,
            width,
            height,
            stride,
            region,
            [targetColor],
            new ScanOptions
            {
                Tolerance = tolerance,
                DotMode = dotMode,
                MinBlobArea = minBlobArea,
                ManualPitch = manualPitch,
                PathMode = pathMode
            });

    public static ScanResult AnalyzeBuffer(
        Bitmap snapshot,
        byte[] bgra,
        int width,
        int height,
        int stride,
        GridRegion region,
        IReadOnlyList<RgbColor> targetColors,
        ScanOptions options)
    {
        IReadOnlyList<RgbColor> colors = targetColors.Count > 0 ? targetColors : [new RgbColor(0, 0, 0)];
        RgbColor primaryColor = colors[0];
        float tolerance = options.Tolerance;
        bool dotMode = options.DotMode;
        IReadOnlyList<RgbColor> excludes = options.PaletteLock
            ? WplacePalette.GetAutoExcludes(colors, tolerance, options.ExcludeColors)
            : (options.ExcludeColors ?? []);

        // voi mau trang tinh trong che do khoa bang mau, tu siet nguong de khong dinh nen kem/xam nhat
        if (dotMode && options.PaletteLock && tolerance > 1.8f && tolerance <= 14f)
        {
            RgbColor whiteRef = WplacePalette.Colors[5].Color;
            bool allWhite = true;
            for (int i = 0; i < colors.Count; i++)
            {
                if (ColorMath.DeltaE2000(colors[i], whiteRef) > 1.5f)
                {
                    allWhite = false;
                    break;
                }
            }
            if (allWhite)
            {
                int pureWhiteCount = 0;
                for (int y = 0; y < height && pureWhiteCount < 4; y++)
                {
                    int rowBase = y * stride;
                    for (int x = 0; x < width; x++)
                    {
                        int px = rowBase + x * 4;
                        if (Math.Abs(bgra[px + 2] - whiteRef.R) <= 2 &&
                            Math.Abs(bgra[px + 1] - whiteRef.G) <= 2 &&
                            Math.Abs(bgra[px] - whiteRef.B) <= 2)
                        {
                            pureWhiteCount++;
                            if (pureWhiteCount >= 4) break;
                        }
                    }
                }
                if (pureWhiteCount >= 4)
                {
                    tolerance = Math.Min(tolerance, 1.8f);
                }
            }
        }

        int minBlobArea = options.MinBlobArea;
        float? manualPitch = options.ManualPitch;
        PathMode pathMode = options.PathMode;

        float ringTol = tolerance <= 0f ? 0.5f : Math.Min(48f, Math.Max(tolerance, tolerance * 1.25f));
        float[] distMap = ColorMath.ComputeDistMap(bgra, width, height, stride, colors, excludes, ringTol);
        bool[] mask = new bool[width * height];
        for (int i = 0; i < mask.Length; i++)
        {
            mask[i] = distMap[i] <= tolerance;
        }

        // dung lien thong 4 huong de khong bi dinh cac o cham goc cheo
        int[] labels = new int[width * height];
        List<BlobInfo> blobs = ExtractBlobs4Conn(mask, distMap, labels, width, height, Math.Max(1, minBlobArea));

        // neu khoanh vung phi chu nhat o dot mode, loc khoi co tam nam trong da giac sau khi da tach khoi nguyen ven
        bool hasPoly = region.HasPolygonMask;
        Point2i[]? poly = region.PolygonRel;
        if (hasPoly && poly is not null && dotMode && blobs.Count > 0)
        {
            var filteredBlobs = new List<BlobInfo>(blobs.Count);
            foreach (var b in blobs)
            {
                int bpx = mask[b.CentroidY * width + b.CentroidX] ? b.CentroidX : b.RepX;
                int bpy = mask[b.CentroidY * width + b.CentroidX] ? b.CentroidY : b.RepY;
                if (RegionGeometry.PointInPolygon(bpx, bpy, poly))
                {
                    filteredBlobs.Add(b);
                }
            }
            blobs = filteredBlobs;
        }

        if (blobs.Count == 0)
        {
            return new ScanResult
            {
                Snapshot = snapshot,
                Region = region,
                TargetColor = primaryColor,
                TargetColors = colors.ToArray(),
                ExcludeColors = excludes.ToArray(),
                Tolerance = tolerance,
                DotMode = dotMode,
                NeedRel = [],
                NeedAbs = [],
                SkippedRel = [],
                Pitch = manualPitch is > 0 ? manualPitch.Value : 12f,
                DotSize = 1f,
                OriginX = 0f,
                OriginY = 0f,
                Cols = 0,
                Rows = 0,
                TotalEstimated = 0,
                NeedPercent = 0.0,
                FilteredNoiseCount = 0,
                LatticeCoherence = 0f,
                GridLocked = false
            };
        }

        float coarsePitch = manualPitch is > 0
            ? Math.Clamp(manualPitch.Value, 3f, 120f)
            : EstimateGridPitch(blobs, width, height);

        bool hasCleanBlobs = tolerance >= 4f && blobs.Count >= 4 &&
            blobs.Count(b => b.MinDist <= tolerance * 0.40f) >= 4;

        var (smallDotSize, smallDotArea, knownCellSize) = EstimateDotReference(blobs, coarsePitch, tolerance, hasCleanBlobs, width, height);
        if (options.ReferenceDotSize is float refDot && refDot > 0f && smallDotSize > refDot * 1.45f)
        {
            smallDotSize = refDot;
            smallDotArea = refDot * refDot;
        }

        var rawNeed = new List<Point2i>();
        var rawSkipped = new List<Point2i>();
        var dotCandidates = new List<(int X, int Y, int Area, int Bw, int Bh)>();
        var skippedSingleCells = new List<(int X, int Y, int Area)>();
        int filteredNoise = 0;

        foreach (var blob in blobs)
        {
            int bw = blob.MaxX - blob.MinX + 1;
            int bh = blob.MaxY - blob.MinY + 1;

            // dung diem dai dien ben trong mask neu trong tam roi ra ngoai (hinh chu l, u)
            int px = mask[blob.CentroidY * width + blob.CentroidX] ? blob.CentroidX : blob.RepX;
            int py = mask[blob.CentroidY * width + blob.CentroidX] ? blob.CentroidY : blob.RepY;

            if (dotMode)
            {
                // trong dot mode tuyet doi khong chia nho mang lon (mang lon la vung da to xong)
                bool isMultiCellBlock = bw > coarsePitch * 1.45f || bh > coarsePitch * 1.45f;
                int minDim = Math.Min(bw, bh);
                int maxDim = Math.Max(bw, bh);
                float fill = blob.Area / (float)(bw * bh);

                // loc hinh dang cham truoc (tru mang lon nhieu o gop lai) de bo net chu, duong vien ban do
                if (options.ShapeFilter && !isMultiCellBlock)
                {
                    float aspect = maxDim / (float)Math.Max(1, minDim);
                    if ((maxDim >= 3 && aspect > 2.2f) || (maxDim >= 4 && fill < 0.42f))
                    {
                        filteredNoise++;
                        continue;
                    }
                }

                // loc vien rang cua pha mau (blob rat nho ma lech mau sat nguong khi da co nhieu cham sach)
                if (hasCleanBlobs && !isMultiCellBlock && blob.Area <= 4 && blob.MinDist > tolerance * 0.78f)
                {
                    filteredNoise++;
                    continue;
                }

                bool isManualFilledCell = manualPitch is > 0 &&
                    ((bw >= manualPitch.Value * 0.78f && bh >= manualPitch.Value * 0.78f && fill >= 0.62f) ||
                     bw >= manualPitch.Value * 0.85f || bh >= manualPitch.Value * 0.85f);
                bool isLargerByArea = blob.Area >= Math.Max(smallDotArea * 2.0f, smallDotArea + 10f) &&
                    minDim >= Math.Max(3f, smallDotSize * 1.38f) && fill >= 0.60f;
                bool isLargerByDim = maxDim >= Math.Max(smallDotSize * 1.75f, smallDotSize + 3.5f) &&
                    minDim >= Math.Max(3f, smallDotSize * 1.38f) && fill >= 0.62f;
                bool isLargerThanDots = isLargerByArea || isLargerByDim;
                bool isAutoFilledCell = bw >= coarsePitch * 0.78f && bh >= coarsePitch * 0.78f &&
                    fill >= 0.65f && blob.Area >= coarsePitch * coarsePitch * 0.58f;
                bool isKnownCellSize = knownCellSize is > 0 &&
                    bw >= knownCellSize.Value * 0.80f && bh >= knownCellSize.Value * 0.80f && fill >= 0.65f;
                bool isLargerThanRefDot = options.ReferenceDotSize is float rDot && rDot > 0f &&
                    minDim >= Math.Max(4f, rDot * 1.45f) && blob.Area >= rDot * rDot * 2.0f && fill >= 0.62f;
                bool isAlreadyPainted = isMultiCellBlock || isManualFilledCell || isLargerThanDots ||
                    isAutoFilledCell || isKnownCellSize || isLargerThanRefDot ||
                    IsDotSurroundedBySameColor(px, py, bw, bh, distMap, width, height, ringTol);

                if (isAlreadyPainted)
                {
                    rawSkipped.Add(new Point2i(px, py));
                    if (!isMultiCellBlock)
                    {
                        skippedSingleCells.Add((px, py, blob.Area));
                    }
                    continue;
                }

                dotCandidates.Add((px, py, blob.Area, bw, bh));
            }
            else if (bw > coarsePitch * 1.45f || bh > coarsePitch * 1.45f)
            {
                // chi chia nho theo luoi khi tat dot mode (che do to mang dac)
                var (coarseOx, coarseOy) = EstimateGridOrigin(blobs, coarsePitch);
                SubdivideMergedBlob(
                    blob, coarsePitch, coarseOx, coarseOy,
                    labels, distMap, width, height,
                    false, ringTol, rawNeed, rawSkipped);
            }
            else
            {
                rawNeed.Add(new Point2i(px, py));
            }
        }

        float pitch = coarsePitch;
        float originX;
        float originY;
        float coherence = 0f;
        bool gridLocked = false;

        if (dotMode)
        {
            var latticePts = new List<(int X, int Y)>();
            if (dotCandidates.Count >= 6)
            {
                // uu tien cac cham co dien tich >= 2 khi co nhieu cham that de hat nhieu 1x1 khong keo lech luoi
                var nonSpeck = smallDotSize >= 2f
                    ? dotCandidates.Where(d => d.Area >= 2).Select(d => (d.X, d.Y)).ToList()
                    : [];
                if (nonSpeck.Count >= 6)
                {
                    latticePts.AddRange(nonSpeck);
                }
                else
                {
                    latticePts.AddRange(dotCandidates.Select(d => (d.X, d.Y)));
                }
            }
            else
            {
                latticePts.AddRange(dotCandidates.Select(d => (d.X, d.Y)));
                latticePts.AddRange(skippedSingleCells.Select(d => (d.X, d.Y)));
            }

            // voi tap diem it, neu hat nhieu 1x1 lan vao, van tinh pitch min hop ly
            float minPitchLimit = dotCandidates.Count == 0
                ? 3f
                : Math.Max(3f, Math.Min(smallDotSize * 1.25f, coarsePitch * 0.6f));
            LatticeFit fit = GridLattice.FitLattice(latticePts, coarsePitch, minPitchLimit, manualPitch);
            pitch = fit.Pitch;
            originX = fit.OriginX;
            originY = fit.OriginY;
            coherence = fit.Coherence;

            if (options.StrictGridLock && fit.IsReliable)
            {
                gridLocked = true;
                float maxOff = Math.Max(1.6f, fit.Pitch * 0.28f);
                foreach (var c in dotCandidates)
                {
                    float cFill = c.Area / (float)(c.Bw * c.Bh);
                    if (c.Bw >= fit.Pitch * 0.78f && c.Bh >= fit.Pitch * 0.78f &&
                        cFill >= 0.65f && c.Area >= fit.Pitch * fit.Pitch * 0.58f)
                    {
                        rawSkipped.Add(new Point2i(c.X, c.Y));
                        continue;
                    }

                    var (dx, dy) = GridLattice.DistanceToNearestCenter(c.X, c.Y, fit);
                    if (dx <= maxOff && dy <= maxOff)
                    {
                        rawNeed.Add(new Point2i(c.X, c.Y));
                    }
                    else
                    {
                        filteredNoise++;
                    }
                }
            }
            else
            {
                foreach (var c in dotCandidates)
                {
                    float cFill = c.Area / (float)(c.Bw * c.Bh);
                    if (c.Bw >= fit.Pitch * 0.78f && c.Bh >= fit.Pitch * 0.78f &&
                        cFill >= 0.65f && c.Area >= fit.Pitch * fit.Pitch * 0.58f)
                    {
                        rawSkipped.Add(new Point2i(c.X, c.Y));
                        continue;
                    }

                    rawNeed.Add(new Point2i(c.X, c.Y));
                }
            }
        }
        else
        {
            (originX, originY) = EstimateGridOrigin(blobs, pitch);
        }

        float dedupeRadius = dotMode
            ? Math.Max(2f, Math.Min(smallDotSize * 1.1f, pitch * 0.45f))
            : Math.Max(1.5f, pitch * 0.45f);
        if (hasPoly && poly is not null)
        {
            rawNeed.RemoveAll(p => !RegionGeometry.PointInPolygon(p.X, p.Y, poly));
            rawSkipped.RemoveAll(p => !RegionGeometry.PointInPolygon(p.X, p.Y, poly));
        }

        List<Point2i> needDeduped = DeduplicatePoints(rawNeed, dedupeRadius);
        List<Point2i> skippedDeduped = DeduplicatePoints(rawSkipped, dedupeRadius);

        List<Point2i> orderedNeed = PathOptimizer.Optimize(needDeduped, pathMode, pitch, originY);
        var needAbs = new List<Point2i>(orderedNeed.Count);
        foreach (var p in orderedNeed)
        {
            needAbs.Add(new Point2i(region.X + p.X, region.Y + p.Y));
        }

        int cols = Math.Max(1, (int)Math.Round(width / Math.Max(1f, pitch)));
        int rows = Math.Max(1, (int)Math.Round(height / Math.Max(1f, pitch)));
        int estAreaCells = hasPoly && poly is not null
            ? Math.Max(1, (int)Math.Round(RegionGeometry.ComputePolygonArea(poly) / Math.Max(1.0, pitch * pitch)))
            : cols * rows;
        int totalEst = Math.Max(orderedNeed.Count + skippedDeduped.Count, estAreaCells);
        double pct = totalEst > 0 ? Math.Min(100.0, orderedNeed.Count * 100.0 / totalEst) : 0.0;

        return new ScanResult
        {
            Snapshot = snapshot,
            Region = region,
            TargetColor = primaryColor,
            TargetColors = colors.ToArray(),
            ExcludeColors = excludes.ToArray(),
            Tolerance = tolerance,
            DotMode = dotMode,
            NeedRel = orderedNeed,
            NeedAbs = needAbs,
            SkippedRel = skippedDeduped,
            Pitch = pitch,
            DotSize = smallDotSize,
            OriginX = originX,
            OriginY = originY,
            Cols = cols,
            Rows = rows,
            TotalEstimated = totalEst,
            NeedPercent = pct,
            FilteredNoiseCount = filteredNoise,
            LatticeCoherence = coherence,
            GridLocked = gridLocked
        };
    }

    private static List<BlobInfo> ExtractBlobs4Conn(bool[] mask, float[] distMap, int[] labels, int width, int height, int minArea)
    {
        var blobs = new List<BlobInfo>();
        var queue = new Queue<int>(256);
        var coords = new List<(int x, int y)>(64);
        int nextId = 1;

        for (int y = 0; y < height; y++)
        {
            int rowBase = y * width;
            for (int x = 0; x < width; x++)
            {
                int start = rowBase + x;
                if (!mask[start] || labels[start] != 0) continue;

                int id = nextId++;
                labels[start] = id;
                queue.Enqueue(start);
                coords.Clear();

                long sumX = 0;
                long sumY = 0;
                int minX = x, maxX = x, minY = y, maxY = y;
                float minDist = float.MaxValue;

                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    int cx = cur % width;
                    int cy = cur / width;
                    coords.Add((cx, cy));
                    sumX += cx;
                    sumY += cy;
                    if (distMap[cur] < minDist) minDist = distMap[cur];
                    if (cx < minX) minX = cx;
                    if (cx > maxX) maxX = cx;
                    if (cy < minY) minY = cy;
                    if (cy > maxY) maxY = cy;

                    foreach (var (dx, dy) in Dirs4)
                    {
                        int nx = cx + dx;
                        int ny = cy + dy;
                        if ((uint)nx >= (uint)width || (uint)ny >= (uint)height) continue;
                        int nIdx = ny * width + nx;
                        if (mask[nIdx] && labels[nIdx] == 0)
                        {
                            labels[nIdx] = id;
                            queue.Enqueue(nIdx);
                        }
                    }
                }

                int area = coords.Count;
                if (area < minArea) continue;

                int centX = (int)Math.Clamp(Math.Round(sumX / (double)area), 0, width - 1);
                int centY = (int)Math.Clamp(Math.Round(sumY / (double)area), 0, height - 1);

                // tim pixel ben trong khoi gan trong tam nhat de dam bao khong bao gio click ra ngoai
                int repX = coords[0].x;
                int repY = coords[0].y;
                if (!mask[centY * width + centX])
                {
                    long bestD2 = long.MaxValue;
                    foreach (var (px, py) in coords)
                    {
                        long ddx = px - centX;
                        long ddy = py - centY;
                        long d2 = ddx * ddx + ddy * ddy;
                        if (d2 < bestD2)
                        {
                            bestD2 = d2;
                            repX = px;
                            repY = py;
                        }
                    }
                }
                else
                {
                    repX = centX;
                    repY = centY;
                }

                blobs.Add(new BlobInfo(id, area, minX, maxX, minY, maxY, centX, centY, repX, repY, minDist));
            }
        }

        return blobs;
    }

    // uoc luong kich thuoc cham chuan va goi y kich thuoc o da to neu co dai o dac
    private static (float DotSize, float DotArea, float? KnownCellSize) EstimateDotReference(
        List<BlobInfo> blobs,
        float coarsePitch,
        float tolerance,
        bool hasCleanBlobs,
        int width,
        int height)
    {
        var singleBlobs = new List<BlobInfo>(blobs.Count);
        foreach (var b in blobs)
        {
            if (hasCleanBlobs && b.Area <= 4 && b.MinDist > tolerance * 0.78f)
            {
                continue;
            }
            int bw = b.MaxX - b.MinX + 1;
            int bh = b.MaxY - b.MinY + 1;
            int minDim = Math.Min(bw, bh);
            int maxDim = Math.Max(bw, bh);
            float fill = b.Area / (float)(bw * bh);
            float aspect = maxDim / (float)Math.Max(1, minDim);
            if (bw <= coarsePitch * 1.45f && bh <= coarsePitch * 1.45f && fill >= 0.45f && aspect <= 2.0f)
            {
                singleBlobs.Add(b);
            }
        }
        if (singleBlobs.Count == 0)
        {
            singleBlobs.AddRange(blobs);
        }

        // uu tien cham nam tron ben trong vung quet (khong bi cat boi 4 mep anh)
        var interiorSingle = new List<BlobInfo>(singleBlobs.Count);
        foreach (var b in singleBlobs)
        {
            if (b.MinX > 0 && b.MaxX < width - 1 && b.MinY > 0 && b.MaxY < height - 1)
            {
                interiorSingle.Add(b);
            }
        }
        if (interiorSingle.Count >= 3)
        {
            singleBlobs = interiorSingle;
        }

        // tim dai o da to ben trong (khong bi cat o mep anh) co >= 2 o don cung be day
        float? knownCellSize = null;
        foreach (var b in blobs)
        {
            if (b.MinX <= 0 || b.MaxX >= width - 1 || b.MinY <= 0 || b.MaxY >= height - 1)
            {
                continue;
            }
            int bw = b.MaxX - b.MinX + 1;
            int bh = b.MaxY - b.MinY + 1;
            int minDim = Math.Min(bw, bh);
            int maxDim = Math.Max(bw, bh);
            float fill = b.Area / (float)(bw * bh);
            if (minDim < 5 || maxDim < minDim * 1.75f || fill < 0.70f || minDim < coarsePitch * 0.75f)
            {
                continue;
            }

            int matchingSquares = 0;
            float lo = minDim * 0.78f;
            float hi = minDim * 1.22f;
            foreach (var sq in blobs)
            {
                int sbw = sq.MaxX - sq.MinX + 1;
                int sbh = sq.MaxY - sq.MinY + 1;
                int sMin = Math.Min(sbw, sbh);
                int sMax = Math.Max(sbw, sbh);
                float sAspect = sMax / (float)Math.Max(1, sMin);
                float sFill = sq.Area / (float)(sbw * sbh);
                if (sAspect <= 1.35f && sFill >= 0.65f && sMax >= lo && sMax <= hi)
                {
                    matchingSquares++;
                    if (matchingSquares >= 2) break;
                }
            }

            if (matchingSquares >= 2)
            {
                knownCellSize = knownCellSize is null ? minDim : Math.Min(knownCellSize.Value, minDim);
            }
        }

        int speckCount = 0;
        var dotSizedMulti = new List<BlobInfo>();
        foreach (var b in singleBlobs)
        {
            if (b.Area == 1)
            {
                speckCount++;
            }
            else
            {
                int maxDim = Math.Max(b.MaxX - b.MinX + 1, b.MaxY - b.MinY + 1);
                if (maxDim < coarsePitch * 0.75f)
                {
                    dotSizedMulti.Add(b);
                }
            }
        }

        bool manySpecksVsLargeCells = dotSizedMulti.Count > 0 &&
            speckCount >= singleBlobs.Count * 0.65f &&
            dotSizedMulti.Min(b => b.Area) >= 20;
        bool ignoreSpecks = dotSizedMulti.Count >= 3 && !manySpecksVsLargeCells;

        var pool = (ignoreSpecks
            ? singleBlobs.Where(b => b.Area >= 2)
            : singleBlobs)
            .OrderBy(b => b.Area)
            .ToList();
        if (pool.Count == 0)
        {
            pool = singleBlobs.OrderBy(b => b.Area).ToList();
        }

        // tim khe tach 2 nhom dien tich (cham chua to vs o da to kin)
        int bestK = -1;
        float bestRatio = 0f;
        for (int k = 1; k < pool.Count; k++)
        {
            int prevArea = pool[k - 1].Area;
            int curArea = pool[k].Area;
            if (curArea < Math.Max(prevArea * 1.85f, prevArea + 10f)) continue;

            var b0 = pool[0];
            int bw0 = b0.MaxX - b0.MinX + 1;
            int bh0 = b0.MaxY - b0.MinY + 1;
            int bwk = pool[k].MaxX - pool[k].MinX + 1;
            int bhk = pool[k].MaxY - pool[k].MinY + 1;
            bool lowerOk = k >= 2 ||
                (k == 1 && Math.Min(bw0, bh0) >= 2 && curArea >= b0.Area * 3.5f && Math.Min(bwk, bhk) >= 5);
            if (!lowerOk) continue;

            var upperMinDims = new List<int>(pool.Count - k);
            var upperMaxDims = new List<int>(pool.Count - k);
            var upperFills = new List<float>(pool.Count - k);
            for (int u = k; u < pool.Count; u++)
            {
                int ubw = pool[u].MaxX - pool[u].MinX + 1;
                int ubh = pool[u].MaxY - pool[u].MinY + 1;
                upperMinDims.Add(Math.Min(ubw, ubh));
                upperMaxDims.Add(Math.Max(ubw, ubh));
                upperFills.Add(pool[u].Area / (float)(ubw * ubh));
            }
            upperMinDims.Sort();
            upperMaxDims.Sort();
            upperFills.Sort();

            int upperMedMin = upperMinDims[upperMinDims.Count / 2];
            int upperMedMax = upperMaxDims[upperMaxDims.Count / 2];
            float upperMedFill = upperFills[upperFills.Count / 2];
            int upperMedArea = pool[k + (pool.Count - k) / 2].Area;
            int lowerMedArea = pool[k / 2].Area;

            if (upperMedMin < 4 || upperMedFill < 0.65f) continue;
            if (k < 3 && upperMedMax < coarsePitch * 0.48f && upperMedMax <= 5) continue;

            bool upperValid = k >= 3 ||
                upperMedMax >= coarsePitch * 0.48f ||
                (upperMedArea >= lowerMedArea * 2.1f && upperMedMin >= 6);
            if (!upperValid) continue;

            float ratio = curArea / Math.Max(1f, (float)prevArea);
            if (ratio > bestRatio)
            {
                bestRatio = ratio;
                bestK = k;
            }
        }

        if (bestK > 0)
        {
            var lowerSizes = new List<int>(bestK);
            for (int i = 0; i < bestK; i++)
            {
                lowerSizes.Add(Math.Max(pool[i].MaxX - pool[i].MinX + 1, pool[i].MaxY - pool[i].MinY + 1));
            }
            lowerSizes.Sort();
            float dotSize = lowerSizes[lowerSizes.Count / 2];
            float dotArea = pool[bestK / 2].Area;
            if (knownCellSize is > 0 && knownCellSize.Value < dotSize * 1.35f)
            {
                knownCellSize = null;
            }
            return (dotSize, dotArea, knownCellSize);
        }

        var refBlob = pool[pool.Count / 5];
        float fallbackSize = Math.Max(refBlob.MaxX - refBlob.MinX + 1, refBlob.MaxY - refBlob.MinY + 1);
        return (fallbackSize, refBlob.Area, knownCellSize);
    }

    private static float EstimateGridPitch(List<BlobInfo> blobs, int width, int height)
    {
        // uu tien dung cac blob khong bi cat boi 4 mep anh de tranh tinh sai khoang cach luoi
        var sourceBlobs = blobs;
        var interior = new List<BlobInfo>(blobs.Count);
        foreach (var b in blobs)
        {
            if (b.MinX > 0 && b.MaxX < width - 1 && b.MinY > 0 && b.MaxY < height - 1)
            {
                interior.Add(b);
            }
        }
        if (interior.Count >= 3)
        {
            sourceBlobs = interior;
        }

        // lay kich thuoc blob nho/trung vi lam moc tham chieu (tranh bi keo lech boi mang lon)
        var sizes = sourceBlobs.Select(b => (float)Math.Max(b.MaxX - b.MinX + 1, b.MaxY - b.MinY + 1)).OrderBy(v => v).ToList();
        float smallBlobRef = sizes[sizes.Count / 4];

        // chi giu cac blob gon (loai khoi dai 2x1/3x2 co trong tam lech nua o o cac lan quet sau)
        var compact = new List<BlobInfo>(sourceBlobs.Count);
        float maxCompactDim = Math.Max(smallBlobRef * 2.8f, smallBlobRef + 6f);
        foreach (var b in sourceBlobs)
        {
            int bw = b.MaxX - b.MinX + 1;
            int bh = b.MaxY - b.MinY + 1;
            int minDim = Math.Min(bw, bh);
            int maxDim = Math.Max(bw, bh);
            if (maxDim <= maxCompactDim && maxDim / (float)Math.Max(1, minDim) <= 1.6f)
            {
                compact.Add(b);
            }
        }
        if (compact.Count >= 4)
        {
            sourceBlobs = compact;
        }

        if (sourceBlobs.Count < 2)
        {
            return Math.Clamp(Math.Max(6f, smallBlobRef), 3f, 120f);
        }

        // lay toi da 360 blob theo cac cua so lien tuc de khong bo sot lang gieng sat canh
        var pts = new List<(float x, float y, int bw, int bh, int area)>(360);
        if (sourceBlobs.Count <= 360)
        {
            foreach (var b in sourceBlobs)
            {
                pts.Add((b.CentroidX, b.CentroidY, b.MaxX - b.MinX + 1, b.MaxY - b.MinY + 1, b.Area));
            }
        }
        else
        {
            const int windows = 5;
            const int winSize = 72;
            int prevEnd = 0;
            for (int w = 0; w < windows; w++)
            {
                int start = (int)Math.Round(w * (sourceBlobs.Count - winSize) / (double)(windows - 1));
                if (start < prevEnd) start = prevEnd;
                int end = Math.Min(sourceBlobs.Count, start + winSize);
                for (int i = start; i < end; i++)
                {
                    var b = sourceBlobs[i];
                    pts.Add((b.CentroidX, b.CentroidY, b.MaxX - b.MinX + 1, b.MaxY - b.MinY + 1, b.Area));
                }
                prevEnd = end;
                if (prevEnd >= sourceBlobs.Count) break;
            }
        }

        float alignTol = Math.Max(2.5f, smallBlobRef * 0.65f);
        var axial = new List<float>(pts.Count * 2);
        var diagTouch = new List<float>();

        for (int i = 0; i < pts.Count; i++)
        {
            float minDx = float.MaxValue;
            float minDy = float.MaxValue;
            bool sqI = pts[i].bw >= 4 && pts[i].bh >= 4 &&
                Math.Max(pts[i].bw, pts[i].bh) / (float)Math.Min(pts[i].bw, pts[i].bh) <= 1.35f &&
                pts[i].area >= pts[i].bw * pts[i].bh * 0.65f;

            for (int j = 0; j < pts.Count; j++)
            {
                if (i == j) continue;
                float dx = Math.Abs(pts[i].x - pts[j].x);
                float dy = Math.Abs(pts[i].y - pts[j].y);

                if (dy <= alignTol && dx >= 3f && dx <= 120f && dx < minDx)
                {
                    minDx = dx;
                }
                if (dx <= alignTol && dy >= 3f && dy <= 120f && dy < minDy)
                {
                    minDy = dy;
                }

                if (j > i && sqI)
                {
                    bool sqJ = pts[j].bw >= 4 && pts[j].bh >= 4 &&
                        Math.Max(pts[j].bw, pts[j].bh) / (float)Math.Min(pts[j].bw, pts[j].bh) <= 1.35f &&
                        pts[j].area >= pts[j].bw * pts[j].bh * 0.65f;
                    if (sqJ)
                    {
                        float avgDim = 0.25f * (pts[i].bw + pts[i].bh + pts[j].bw + pts[j].bh);
                        float tol = Math.Max(2f, avgDim * 0.25f);
                        if (Math.Abs(dx - avgDim) <= tol && Math.Abs(dy - avgDim) <= tol)
                        {
                            diagTouch.Add(0.5f * (dx + dy));
                        }
                    }
                }
            }

            if (minDx < float.MaxValue) axial.Add(minDx);
            if (minDy < float.MaxValue) axial.Add(minDy);
        }

        float axialPitch;
        if (axial.Count >= 4)
        {
            axial.Sort();
            float p20 = axial[(int)(axial.Count * 0.20)];
            float lo = p20 * 0.85f;
            float hi = p20 * 1.25f;
            var cluster = axial.Where(v => v >= lo && v <= hi).ToList();
            axialPitch = cluster.Count >= 2 ? cluster[cluster.Count / 2] : p20;
        }
        else
        {
            // du phong bang khoang cach lang gieng gan nhat
            var nn = new List<float>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                float best = float.MaxValue;
                for (int j = 0; j < pts.Count; j++)
                {
                    if (i == j) continue;
                    float dx = pts[i].x - pts[j].x;
                    float dy = pts[i].y - pts[j].y;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d >= 3f && d <= 120f && d < best)
                    {
                        best = d;
                    }
                }
                if (best < float.MaxValue) nn.Add(best);
            }

            if (nn.Count > 0)
            {
                nn.Sort();
                axialPitch = nn[nn.Count / 2];
            }
            else
            {
                axialPitch = Math.Max(6f, smallBlobRef);
            }
        }

        if (diagTouch.Count >= 2)
        {
            diagTouch.Sort();
            float diagPitch = diagTouch[diagTouch.Count / 2];
            if (diagPitch < axialPitch * 0.72f)
            {
                return Math.Clamp(diagPitch, 3f, 120f);
            }
        }

        return Math.Clamp(axialPitch, 3f, 120f);
    }

    // uoc luong pha luoi (originX, originY) theo modulo pitch bang trung binh vong tron
    private static (float OriginX, float OriginY) EstimateGridOrigin(List<BlobInfo> blobs, float pitch)
    {
        double sumCosX = 0, sumSinX = 0;
        double sumCosY = 0, sumSinY = 0;
        int count = 0;
        double twoPiOverPitch = 2.0 * Math.PI / Math.Max(2f, pitch);

        foreach (var b in blobs)
        {
            int bw = b.MaxX - b.MinX + 1;
            int bh = b.MaxY - b.MinY + 1;
            if (bw > pitch * 1.45f || bh > pitch * 1.45f) continue;

            double ax = b.CentroidX * twoPiOverPitch;
            double ay = b.CentroidY * twoPiOverPitch;
            sumCosX += Math.Cos(ax);
            sumSinX += Math.Sin(ax);
            sumCosY += Math.Cos(ay);
            sumSinY += Math.Sin(ay);
            count++;
        }

        if (count == 0)
        {
            var first = blobs[0];
            return (first.MinX + pitch * 0.5f, first.MinY + pitch * 0.5f);
        }

        double ox = Math.Atan2(sumSinX, sumCosX) / twoPiOverPitch;
        double oy = Math.Atan2(sumSinY, sumCosY) / twoPiOverPitch;
        if (ox < 0) ox += pitch;
        if (oy < 0) oy += pitch;
        return ((float)ox, (float)oy);
    }

    // kiem tra vong 8 huong quanh tam cham (doc lap voi pitch de khong bi hong khi cham thua)
    private static bool IsDotSurroundedBySameColor(
        int cx, int cy, int bw, int bh,
        float[] distMap, int width, int height, float ringTol)
    {
        int offset = Math.Max(2, Math.Max(bw, bh) / 2 + 1);

        int matched = 0;
        int valid = 0;

        foreach (var (dx, dy) in Dirs8)
        {
            int px = cx + dx * offset;
            int py = cy + dy * offset;
            if ((uint)px < (uint)width && (uint)py < (uint)height)
            {
                valid++;
                if (distMap[py * width + px] <= ringTol)
                {
                    matched++;
                }
            }
        }

        return valid > 0 && (matched / (float)valid) >= 0.85f;
    }

    // kiem tra vong pixel xung quanh tam o voi ban kinh ty le theo pitch (dung khi chia luoi)
    private static bool IsCellAlreadyPainted(
        int cx, int cy, int bw, int bh, float pitch,
        float[] distMap, int width, int height, float ringTol)
    {
        int minOff = Math.Max(2, (int)Math.Round(pitch * 0.34));
        int maxOff = Math.Max(2, (int)Math.Round(pitch * 0.44));
        int fromBlob = (int)Math.Round(Math.Max(bw, bh) * 0.5 + 1.5);
        int offset = Math.Clamp(Math.Max(fromBlob, minOff), 2, maxOff);

        int matched = 0;
        int valid = 0;

        foreach (var (dx, dy) in Dirs8)
        {
            int px = cx + dx * offset;
            int py = cy + dy * offset;
            if ((uint)px < (uint)width && (uint)py < (uint)height)
            {
                valid++;
                if (distMap[py * width + px] <= ringTol)
                {
                    matched++;
                }
            }
        }

        return valid > 0 && (matched / (float)valid) >= 0.70f;
    }

    // chia khoi dinh lien nhau thanh tung o luoi rieng biet
    private static void SubdivideMergedBlob(
        BlobInfo blob,
        float pitch,
        float originX,
        float originY,
        int[] labels,
        float[] distMap,
        int width,
        int height,
        bool dotMode,
        float ringTol,
        List<Point2i> rawNeed,
        List<Point2i> rawSkipped)
    {
        int kStart = (int)Math.Floor((blob.MinX - originX) / pitch) - 1;
        int kEnd = (int)Math.Ceiling((blob.MaxX - originX) / pitch) + 1;
        int mStart = (int)Math.Floor((blob.MinY - originY) / pitch) - 1;
        int mEnd = (int)Math.Ceiling((blob.MaxY - originY) / pitch) + 1;

        int probeRadius = Math.Clamp((int)Math.Round(pitch * 0.28), 1, 4);
        int dotEstSize = Math.Max(1, (int)Math.Round(pitch * 0.25));

        for (int m = mStart; m <= mEnd; m++)
        {
            int gy = (int)Math.Round(originY + m * pitch);
            if (gy < blob.MinY - probeRadius || gy > blob.MaxY + probeRadius) continue;

            for (int k = kStart; k <= kEnd; k++)
            {
                int gx = (int)Math.Round(originX + k * pitch);
                if (gx < blob.MinX - probeRadius || gx > blob.MaxX + probeRadius) continue;

                if (TryFindPointInBlobCell(gx, gy, probeRadius, blob.Id, labels, width, height, out int hitX, out int hitY))
                {
                    if (dotMode && IsCellAlreadyPainted(hitX, hitY, dotEstSize, dotEstSize, pitch, distMap, width, height, ringTol))
                    {
                        rawSkipped.Add(new Point2i(hitX, hitY));
                    }
                    else
                    {
                        rawNeed.Add(new Point2i(hitX, hitY));
                    }
                }
            }
        }
    }

    private static bool TryFindPointInBlobCell(
        int gx, int gy, int radius, int blobId, int[] labels, int width, int height,
        out int hitX, out int hitY)
    {
        if ((uint)gx < (uint)width && (uint)gy < (uint)height && labels[gy * width + gx] == blobId)
        {
            hitX = gx;
            hitY = gy;
            return true;
        }

        // neu tam luoi lech 1-2px so voi vet mau, quet quanh trong ban kinh nho
        int bestD2 = int.MaxValue;
        hitX = gx;
        hitY = gy;
        bool found = false;

        for (int dy = -radius; dy <= radius; dy++)
        {
            int ny = gy + dy;
            if ((uint)ny >= (uint)height) continue;
            int rowBase = ny * width;
            for (int dx = -radius; dx <= radius; dx++)
            {
                int nx = gx + dx;
                if ((uint)nx >= (uint)width) continue;
                if (labels[rowBase + nx] == blobId)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        hitX = nx;
                        hitY = ny;
                        found = true;
                    }
                }
            }
        }

        return found;
    }

    private static List<Point2i> DeduplicatePoints(List<Point2i> points, float minDist)
    {
        if (points.Count <= 1) return new List<Point2i>(points);

        float minD2 = minDist * minDist;
        var result = new List<Point2i>(points.Count);
        foreach (var p in points)
        {
            bool dup = false;
            // kiem tra nhanh trong cua so cuoi va toan bo danh sach
            for (int i = result.Count - 1; i >= 0; i--)
            {
                float dx = p.X - result[i].X;
                float dy = p.Y - result[i].Y;
                if (dx * dx + dy * dy < minD2)
                {
                    dup = true;
                    break;
                }
            }
            if (!dup) result.Add(p);
        }
        return result;
    }
}
