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

    private static double Dist(Point2i a, Point2i b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
