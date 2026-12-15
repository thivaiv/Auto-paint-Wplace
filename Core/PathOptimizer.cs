namespace WplacePainter.Core;

// toi uu thu tu click de chuot di muot va it nhay coc
public static class PathOptimizer
{
    public static List<Point2i> Optimize(List<Point2i> points, PathMode mode, float pitch, float originY)
    {
        if (points.Count <= 2)
        {
            return new List<Point2i>(points);
        }

        return mode switch
        {
            PathMode.TileSerpentine => SortTileSerpentine(points, pitch, originY),
            PathMode.Serpentine => SortSerpentine(points, pitch, originY),
            PathMode.NearestNeighbor2Opt => SortNearestNeighbor2Opt(points),
            PathMode.OrganicBranching => SortOrganicBranching(points, pitch),
            _ => SortTileSerpentine(points, pitch, originY)
        };
    }

    // chia vung rong thanh cac cot cum (tile) va di zic-zac ben trong moi cum de giam nhay chuot xa
    private static List<Point2i> SortTileSerpentine(List<Point2i> points, float pitch, float originY)
    {
        int minX = points[0].X;
        for (int i = 1; i < points.Count; i++)
        {
            if (points[i].X < minX) minX = points[i].X;
        }

        float tileW = Math.Max(140f, pitch * 16f);
        float rowStep = Math.Max(2f, pitch);

        var tiles = new SortedDictionary<int, SortedDictionary<int, List<Point2i>>>();
        foreach (var p in points)
        {
            int tileCol = (int)Math.Floor((p.X - minX) / tileW);
            if (!tiles.TryGetValue(tileCol, out var rowMap))
            {
                rowMap = new SortedDictionary<int, List<Point2i>>();
                tiles[tileCol] = rowMap;
            }

            int rowIdx = (int)Math.Round((p.Y - originY) / rowStep);
            if (!rowMap.TryGetValue(rowIdx, out var rowList))
            {
                rowList = [];
                rowMap[rowIdx] = rowList;
            }
            rowList.Add(p);
        }

        var result = new List<Point2i>(points.Count);
        int tileOrder = 0;
        foreach (var tileKv in tiles)
        {
            bool reverseRowOrder = (tileOrder & 1) == 1;
            var rowEntries = reverseRowOrder ? tileKv.Value.Reverse() : tileKv.Value;

            int rowOrder = 0;
            foreach (var rowKv in rowEntries)
            {
                var rowList = rowKv.Value;
                if ((rowOrder & 1) == 0)
                {
                    rowList.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
                }
                else
                {
                    rowList.Sort((a, b) => a.X != b.X ? b.X.CompareTo(a.X) : a.Y.CompareTo(b.Y));
                }
                result.AddRange(rowList);
                rowOrder++;
            }
            tileOrder++;
        }

        return result;
    }

    // sap xep zic-zac theo tung hang luoi (trai->phai roi phai->trai)
    private static List<Point2i> SortSerpentine(List<Point2i> points, float pitch, float originY)
    {
        float step = Math.Max(2f, pitch);
        var rows = new SortedDictionary<int, List<Point2i>>();

        foreach (var p in points)
        {
            int rowIdx = (int)Math.Round((p.Y - originY) / step);
            if (!rows.TryGetValue(rowIdx, out var list))
            {
                list = [];
                rows[rowIdx] = list;
            }
            list.Add(p);
        }

        var result = new List<Point2i>(points.Count);
        int orderIdx = 0;
        foreach (var kv in rows)
        {
            var rowList = kv.Value;
            if ((orderIdx & 1) == 0)
            {
                rowList.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
            }
            else
            {
                rowList.Sort((a, b) => a.X != b.X ? b.X.CompareTo(a.X) : a.Y.CompareTo(b.Y));
            }
            result.AddRange(rowList);
            orderIdx++;
        }
        return result;
    }

    // thuat toan tham lam gan nhat ket hop 2-opt de go duong cheo
    private static List<Point2i> SortNearestNeighbor2Opt(List<Point2i> points)
    {
        int n = points.Count;
        bool[] visited = new bool[n];

        // chon diem bat dau o goc tren ben trai
        int startIdx = 0;
        double bestScore = double.MaxValue;
        for (int i = 0; i < n; i++)
        {
            double score = points[i].X + 1.5 * points[i].Y;
            if (score < bestScore)
            {
                bestScore = score;
                startIdx = i;
            }
        }

        var tour = new List<Point2i>(n);
        int cur = startIdx;
        visited[cur] = true;
        tour.Add(points[cur]);

        for (int step = 1; step < n; step++)
        {
            Point2i cp = points[cur];
            int bestNext = -1;
            long bestD2 = long.MaxValue;

            for (int j = 0; j < n; j++)
            {
                if (visited[j]) continue;
                long dx = points[j].X - cp.X;
                long dy = points[j].Y - cp.Y;
                long d2 = dx * dx + dy * dy;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    bestNext = j;
                }
            }

            if (bestNext < 0) break;
            visited[bestNext] = true;
            tour.Add(points[bestNext]);
            cur = bestNext;
        }

        // chay 2-opt cuc bo toi da 3 luot de cat bo cac doan giao nhau
        int window = n <= 600 ? n : 80;
        for (int pass = 0; pass < 3; pass++)
        {
            bool improved = false;
            for (int i = 0; i < n - 3; i++)
            {
                int jMax = Math.Min(n - 2, i + window);
                Point2i a = tour[i];
                Point2i b = tour[i + 1];
                double ab = Dist(a, b);

                for (int j = i + 2; j <= jMax; j++)
                {
                    Point2i c = tour[j];
                    Point2i d = tour[j + 1];
                    double before = ab + Dist(c, d);
                    double after = Dist(a, c) + Dist(b, d);
                    if (after + 1e-3 < before)
                    {
                        tour.Reverse(i + 1, j - i);
                        b = tour[i + 1];
                        ab = Dist(a, b);
                        improved = true;
                    }
                }
            }
            if (!improved) break;
        }

        return tour;
    }

    // di chuyen lien ke re nhanh ngau nhien kieu tay nguoi roi quay lai to bu o con thieu
    internal static List<Point2i> SortOrganicBranching(List<Point2i> points, float pitch, Random? rng = null)
    {
        int n = points.Count;
        if (n <= 2)
        {
            return new List<Point2i>(points);
        }

        rng ??= Random.Shared;
        float effPitch = pitch >= 3f ? pitch : EstimateLocalPitch(points);
        double cardinalR = effPitch * 1.24;
        double cardinalR2 = cardinalR * cardinalR;
        double adjR = Math.Max(effPitch * 1.56, effPitch + 3.0);
        double adjR2 = adjR * adjR;
        double branchSwitchR2 = Math.Pow(effPitch * 6.5, 2.0);

        int cellSz = Math.Max(4, (int)Math.Ceiling(adjR));
        var grid = new Dictionary<long, List<int>>(n);
        for (int i = 0; i < n; i++)
        {
            long key = BucketKey(FloorDiv(points[i].X, cellSz), FloorDiv(points[i].Y, cellSz));
            if (!grid.TryGetValue(key, out var list))
            {
                list = new List<int>(4);
                grid[key] = list;
            }
            list.Add(i);
        }

        // chon diem bat dau o mep/goc cum de re nhanh tu nhien
        int cur = PickOrganicSeed(points, grid, cellSz, adjR2, rng);

        bool[] visited = new bool[n];
        bool[] deferred = new bool[n];
        int maxDeferred = Math.Max(1, (int)(n * 0.22));
        int deferredCount = 0;

        var activeBranches = new List<int>(Math.Min(n, 256));
        var backfillPool = new List<int>(maxDeferred + 16);
        var remaining = new List<int>(n);
        for (int i = 0; i < n; i++)
        {
            remaining.Add(i);
        }

        var result = new List<Point2i>(n);
        visited[cur] = true;
        result.Add(points[cur]);

        bool inBackfillPhase = false;
        double dirX = 0.0;
        double dirY = 0.0;
        bool hasDir = false;
        int strokeLen = 0;
        int targetStrokeLen = rng.Next(2, 7);
        int branchSteps = 0;
        int maxBranchRun = rng.Next(8, 19);

        var neighbors = new List<(int Idx, double D2, double Dx, double Dy)>(12);

        void CollectNeighbors(int centerIdx, bool allowDeferred)
        {
            neighbors.Clear();
            Point2i cp = points[centerIdx];
            int gx = FloorDiv(cp.X, cellSz);
            int gy = FloorDiv(cp.Y, cellSz);

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (!grid.TryGetValue(BucketKey(gx + ox, gy + oy), out var bucket)) continue;
                    for (int k = 0; k < bucket.Count; k++)
                    {
                        int j = bucket[k];
                        if (visited[j] || (!allowDeferred && deferred[j])) continue;
                        double dx = points[j].X - cp.X;
                        double dy = points[j].Y - cp.Y;
                        double d2 = dx * dx + dy * dy;
                        if (d2 <= adjR2)
                        {
                            neighbors.Add((j, d2, dx, dy));
                        }
                    }
                }
            }
        }

        int TryPopBranchAnchor(Point2i from, double maxD2, bool allowDeferred)
        {
            int bestSlot = -1;
            double totalWeight = 0.0;
            int inspected = 0;

            for (int s = activeBranches.Count - 1; s >= 0 && inspected < 24; s--)
            {
                int idx = activeBranches[s];
                if (visited[idx] || (!allowDeferred && deferred[idx]))
                {
                    int last = activeBranches.Count - 1;
                    activeBranches[s] = activeBranches[last];
                    activeBranches.RemoveAt(last);
                    if (bestSlot == last)
                    {
                        bestSlot = s;
                    }
                    continue;
                }

                double dx = points[idx].X - from.X;
                double dy = points[idx].Y - from.Y;
                double d2 = dx * dx + dy * dy;
                if (maxD2 > 0.0 && d2 > maxD2)
                {
                    inspected++;
                    continue;
                }

                double w = 1.0 / (Math.Sqrt(d2) + effPitch);
                totalWeight += w;
                if (rng.NextDouble() * totalWeight <= w)
                {
                    bestSlot = s;
                }
                inspected++;
            }

            if (bestSlot < 0) return -1;
            int chosenIdx = activeBranches[bestSlot];
            int tail = activeBranches.Count - 1;
            activeBranches[bestSlot] = activeBranches[tail];
            activeBranches.RemoveAt(tail);
            return chosenIdx;
        }

        int FindNearestRemaining(Point2i from, bool allowDeferred, bool allowRandomizedTieBreak)
        {
            int gx = FloorDiv(from.X, cellSz);
            int gy = FloorDiv(from.Y, cellSz);

            int bestIdx = -1;
            double bestD2 = double.MaxValue;
            int candCount = 0;
            Span<int> topIdx = stackalloc int[3];
            Span<double> topD2 = stackalloc double[3];

            // mo rong vong o khong gian truoc khi quet danh sach con lai
            for (int ring = 0; ring <= 10; ring++)
            {
                for (int oy = -ring; oy <= ring; oy++)
                {
                    for (int ox = -ring; ox <= ring; ox++)
                    {
                        if (ring > 0 && Math.Abs(ox) != ring && Math.Abs(oy) != ring) continue;
                        if (!grid.TryGetValue(BucketKey(gx + ox, gy + oy), out var bucket)) continue;

                        for (int k = 0; k < bucket.Count; k++)
                        {
                            int j = bucket[k];
                            if (visited[j] || (!allowDeferred && deferred[j])) continue;
                            double dx = points[j].X - from.X;
                            double dy = points[j].Y - from.Y;
                            double d2 = dx * dx + dy * dy;
                            if (d2 < bestD2)
                            {
                                bestD2 = d2;
                                bestIdx = j;
                            }
                            if (allowRandomizedTieBreak)
                            {
                                InsertTop3(topIdx, topD2, ref candCount, j, d2);
                            }
                        }
                    }
                }
                if (bestIdx >= 0 && ring >= 2) break;
            }

            if (bestIdx < 0)
            {
                // don bot cac phan tu da tham de cac lan nhay cum sau giu toc do nhanh
                int write = 0;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int j = remaining[i];
                    if (visited[j]) continue;
                    remaining[write++] = j;
                    if (!allowDeferred && deferred[j]) continue;

                    double dx = points[j].X - from.X;
                    double dy = points[j].Y - from.Y;
                    double d2 = dx * dx + dy * dy;
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        bestIdx = j;
                    }
                    if (allowRandomizedTieBreak)
                    {
                        InsertTop3(topIdx, topD2, ref candCount, j, d2);
                    }
                }
                if (write < remaining.Count)
                {
                    remaining.RemoveRange(write, remaining.Count - write);
                }
            }

            if (bestIdx >= 0 && allowRandomizedTieBreak && candCount > 1)
            {
                double maxAllowedD2 = bestD2 * 1.8225; // (1.35x)^2
                int validTop = 0;
                for (int c = 0; c < candCount; c++)
                {
                    if (topD2[c] <= maxAllowedD2) validTop++;
                }
                if (validTop > 1)
                {
                    return topIdx[rng.Next(validTop)];
                }
            }

            return bestIdx;
        }

        while (result.Count < n)
        {
            CollectNeighbors(cur, allowDeferred: inBackfillPhase);

            if (neighbors.Count > 0)
            {
                // thỉnh thoang chu dong re sang nhanh khac va de danh vung hien tai cho pha to bu
                if (!inBackfillPhase && branchSteps >= maxBranchRun && activeBranches.Count > 0 && rng.NextDouble() < 0.42)
                {
                    int switchTarget = TryPopBranchAnchor(points[cur], branchSwitchR2, allowDeferred: false);
                    if (switchTarget >= 0)
                    {
                        for (int k = 0; k < neighbors.Count; k++)
                        {
                            int u = neighbors[k].Idx;
                            if (deferredCount < maxDeferred)
                            {
                                deferred[u] = true;
                                deferredCount++;
                                backfillPool.Add(u);
                            }
                            else
                            {
                                activeBranches.Add(u);
                            }
                        }

                        cur = switchTarget;
                        visited[cur] = true;
                        result.Add(points[cur]);
                        hasDir = false;
                        strokeLen = 0;
                        targetStrokeLen = rng.Next(2, 7);
                        branchSteps = 0;
                        maxBranchRun = rng.Next(8, 19);
                        continue;
                    }
                }

                // chon o ke tiep bang trong so ngau nhien uu tien re nhanh huu co
                double sumW = 0.0;
                int pickedPos = 0;
                for (int k = 0; k < neighbors.Count; k++)
                {
                    var nb = neighbors[k];
                    double w = nb.D2 <= cardinalR2 ? 1.45 : 0.80;
                    double len = Math.Sqrt(nb.D2);

                    if (hasDir && len > 1e-6)
                    {
                        double dot = (nb.Dx / len) * dirX + (nb.Dy / len) * dirY;
                        if (strokeLen < targetStrokeLen)
                        {
                            w *= dot > 0.7 ? 1.50 : (dot > -0.1 ? 1.25 : 0.65);
                        }
                        else
                        {
                            w *= Math.Abs(dot) < 0.75 ? 2.40 : 0.45;
                        }
                    }

                    w *= 0.55 + rng.NextDouble() * 0.90;
                    sumW += w;
                    if (rng.NextDouble() * sumW <= w)
                    {
                        pickedPos = k;
                    }
                }

                var chosen = neighbors[pickedPos];

                // cat lai cac nhanh khong chon vao ds re nhanh hoac tui to bu
                for (int k = 0; k < neighbors.Count; k++)
                {
                    if (k == pickedPos) continue;
                    int u = neighbors[k].Idx;
                    if (!inBackfillPhase && deferredCount < maxDeferred && rng.NextDouble() < 0.30)
                    {
                        deferred[u] = true;
                        deferredCount++;
                        backfillPool.Add(u);
                    }
                    else if (!inBackfillPhase)
                    {
                        activeBranches.Add(u);
                    }
                    else
                    {
                        backfillPool.Add(u);
                    }
                }

                double stepLen = Math.Sqrt(chosen.D2);
                if (stepLen > 1e-6)
                {
                    double ndx = chosen.Dx / stepLen;
                    double ndy = chosen.Dy / stepLen;
                    bool turned = !hasDir || (ndx * dirX + ndy * dirY) < 0.7;
                    dirX = ndx;
                    dirY = ndy;
                    hasDir = true;
                    if (turned)
                    {
                        strokeLen = 1;
                        targetStrokeLen = rng.Next(2, 7);
                    }
                    else
                    {
                        strokeLen++;
                    }
                }

                branchSteps++;
                cur = chosen.Idx;
                visited[cur] = true;
                result.Add(points[cur]);
                continue;
            }

            // ngo cut: reset huong va tim nhanh tiep theo hoac chuyen sang pha to bu
            hasDir = false;
            strokeLen = 0;
            targetStrokeLen = rng.Next(2, 7);
            branchSteps = 0;
            maxBranchRun = rng.Next(8, 19);

            int nextIdx = -1;
            if (!inBackfillPhase)
            {
                nextIdx = TryPopBranchAnchor(points[cur], -1.0, allowDeferred: false);
                if (nextIdx < 0)
                {
                    nextIdx = FindNearestRemaining(points[cur], allowDeferred: false, allowRandomizedTieBreak: true);
                }
                if (nextIdx < 0)
                {
                    inBackfillPhase = true;
                }
            }

            if (inBackfillPhase)
            {
                // pha 2: quay lai to bu cac o da bo sot uu tien gan vi tri hien tai nhat
                nextIdx = FindNearestRemaining(points[cur], allowDeferred: true, allowRandomizedTieBreak: false);
                if (nextIdx < 0)
                {
                    // fallback cuoi cung dam bao 100% khong sot diem nao
                    for (int k = 0; k < backfillPool.Count; k++)
                    {
                        if (!visited[backfillPool[k]])
                        {
                            nextIdx = backfillPool[k];
                            break;
                        }
                    }
                }
            }

            if (nextIdx < 0) break;
            cur = nextIdx;
            visited[cur] = true;
            result.Add(points[cur]);
        }

        return result;
    }

    private static int PickOrganicSeed(
        List<Point2i> points,
        Dictionary<long, List<int>> grid,
        int cellSz,
        double adjR2,
        Random rng)
    {
        int n = points.Count;
        int samples = Math.Min(32, n);
        int bestEdge = -1;
        int bestDegree = int.MaxValue;
        int fallback = rng.Next(n);

        for (int s = 0; s < samples; s++)
        {
            int idx = samples == n ? s : rng.Next(n);
            Point2i p = points[idx];
            int gx = FloorDiv(p.X, cellSz);
            int gy = FloorDiv(p.Y, cellSz);
            int deg = 0;

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (!grid.TryGetValue(BucketKey(gx + ox, gy + oy), out var bucket)) continue;
                    for (int k = 0; k < bucket.Count; k++)
                    {
                        int j = bucket[k];
                        if (j == idx) continue;
                        double dx = points[j].X - p.X;
                        double dy = points[j].Y - p.Y;
                        if (dx * dx + dy * dy <= adjR2) deg++;
                    }
                }
            }

            if (deg >= 1 && deg <= 4 && deg < bestDegree)
            {
                bestDegree = deg;
                bestEdge = idx;
            }
        }

        return bestEdge >= 0 ? bestEdge : fallback;
    }

    private static void InsertTop3(Span<int> topIdx, Span<double> topD2, ref int count, int idx, double d2)
    {
        if (count < 3)
        {
            int pos = count;
            while (pos > 0 && d2 < topD2[pos - 1])
            {
                topIdx[pos] = topIdx[pos - 1];
                topD2[pos] = topD2[pos - 1];
                pos--;
            }
            topIdx[pos] = idx;
            topD2[pos] = d2;
            count++;
        }
        else if (d2 < topD2[2])
        {
            int pos = 2;
            while (pos > 0 && d2 < topD2[pos - 1])
            {
                topIdx[pos] = topIdx[pos - 1];
                topD2[pos] = topD2[pos - 1];
                pos--;
            }
            topIdx[pos] = idx;
            topD2[pos] = d2;
        }
    }

    private static float EstimateLocalPitch(List<Point2i> points)
    {
        int n = points.Count;
        int sampleCount = Math.Min(48, n);
        int step = Math.Max(1, n / sampleCount);
        var minDists = new List<float>(sampleCount);

        for (int i = 0; i < n; i += step)
        {
            Point2i p = points[i];
            double bestD2 = double.MaxValue;
            for (int j = 0; j < n; j++)
            {
                if (i == j) continue;
                double dx = points[j].X - p.X;
                double dy = points[j].Y - p.Y;
                double d2 = dx * dx + dy * dy;
                if (d2 > 1.0 && d2 < bestD2)
                {
                    bestD2 = d2;
                }
            }
            if (bestD2 < double.MaxValue)
            {
                minDists.Add((float)Math.Sqrt(bestD2));
            }
        }

        if (minDists.Count == 0) return 12f;
        minDists.Sort();
        return Math.Clamp(minDists[minDists.Count / 2], 4f, 120f);
    }

    private static int FloorDiv(int value, int divisor)
    {
        int q = value / divisor;
        int r = value % divisor;
        return r < 0 ? q - 1 : q;
    }

    private static long BucketKey(int gx, int gy) =>
        ((long)gx << 32) | (uint)gy;

    private static double Dist(Point2i a, Point2i b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
