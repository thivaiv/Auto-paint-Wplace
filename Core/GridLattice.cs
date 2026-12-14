namespace WplacePainter.Core;

// ket qua khop luoi subpixel cho toan vung
public readonly record struct LatticeFit(
    float Pitch,
    float OriginX,
    float OriginY,
    float Coherence,
    bool IsReliable);

// khop tan so va pha luoi wplace o muc subpixel de ho tro zoom le va loc nhieu ngoai luoi
public static class GridLattice
{
    public static LatticeFit FitLattice(
        IReadOnlyList<(int X, int Y)> points,
        float coarsePitch,
        float minAllowedPitch,
        float? manualPitch)
    {
        float minPitch = Math.Max(3f, minAllowedPitch);
        float basePitch = manualPitch is > 0
            ? Math.Clamp(manualPitch.Value, 3f, 120f)
            : Math.Clamp(coarsePitch, minPitch, 120f);

        if (points.Count == 0)
        {
            return new LatticeFit(basePitch, 0f, 0f, 0f, false);
        }

        // lay mau toi da 450 diem deu nhau de thoi gian tinh luon < 1ms
        var sample = Downsample(points, 450);

        if (manualPitch is > 0)
        {
            var (score, ox, oy) = ComputeCoherence(sample, basePitch);
            bool ok = points.Count >= 6 && score >= 0.65;
            return new LatticeFit(basePitch, (float)ox, (float)oy, (float)score, ok);
        }

        if (points.Count < 4)
        {
            var (score, ox, oy) = ComputeCoherence(sample, basePitch);
            return new LatticeFit(basePitch, (float)ox, (float)oy, (float)score, false);
        }

        var (coarseCoh, coarseOx, coarseOy) = ComputeCoherence(sample, basePitch);
        var (coarseScore2d, _) = ComputeScore2D(sample, basePitch, coarseOx, coarseOy);
        double candidatePitch = basePitch;

        // kiem tra cac sub-harmonic (pitch/2, pitch/3) tren tap diem goc tranh nhay boi so
        for (int div = 2; div <= 3; div++)
        {
            double subPitch = basePitch / div;
            if (subPitch < minPitch || !HasAxialPairsNear(points, subPitch))
            {
                continue;
            }

            var (_, subOx, subOy) = ComputeCoherence(sample, subPitch);
            var (subScore2d, _) = ComputeScore2D(sample, subPitch, subOx, subOy);
            if (subScore2d >= coarseScore2d - 0.03)
            {
                candidatePitch = subPitch;
            }
        }

        // giai doan 1: quet tho +/- 1.00 px voi buoc thich ung theo do rong vung va cham diem bang inlier 2d
        int minX = sample[0].X, maxX = sample[0].X, minY = sample[0].Y, maxY = sample[0].Y;
        for (int i = 1; i < sample.Count; i++)
        {
            if (sample[i].X < minX) minX = sample[i].X;
            if (sample[i].X > maxX) maxX = sample[i].X;
            if (sample[i].Y < minY) minY = sample[i].Y;
            if (sample[i].Y > maxY) maxY = sample[i].Y;
        }
        double span = Math.Max(100.0, Math.Max(maxX - minX, maxY - minY));
        double step1 = Math.Clamp(candidatePitch * candidatePitch / (5.0 * span), 0.004, 0.04);
        var stage1Sample = sample.Count > 140 ? Downsample(sample, 140) : sample;

        double bestP1 = candidatePitch;
        double bestScore1 = -1.0;
        double lo1 = Math.Max(minPitch, candidatePitch - 1.0);
        double hi1 = Math.Min(120.0, candidatePitch + 1.0);

        for (double p = lo1; p <= hi1 + 1e-6; p += step1)
        {
            var (_, ox, oy) = ComputeCoherence(stage1Sample, p);
            var (sc2d, _) = ComputeScore2D(stage1Sample, p, ox, oy);
            if (sc2d > bestScore1)
            {
                bestScore1 = sc2d;
                bestP1 = p;
            }
        }

        if (bestScore1 < 0.25)
        {
            return new LatticeFit((float)bestP1, (float)coarseOx, (float)coarseOy, (float)coarseCoh, false);
        }

        // loc tap diem inlier 2d quanh luoi giai doan 1 de nhieu ngoai luoi khong keo lech pha
        var (_, ox1, oy1) = ComputeCoherence(sample, bestP1);
        var inliers = new List<(int X, int Y)>(sample.Count);
        double inlierTol = Math.Max(1.6, bestP1 * 0.30);
        foreach (var pt in sample)
        {
            double gx = ox1 + Math.Round((pt.X - ox1) / bestP1) * bestP1;
            double gy = oy1 + Math.Round((pt.Y - oy1) / bestP1) * bestP1;
            if (Math.Abs(pt.X - gx) <= inlierTol && Math.Abs(pt.Y - gy) <= inlierTol)
            {
                inliers.Add(pt);
            }
        }

        var refineSet = inliers.Count >= 6 ? inliers : sample;

        // giai doan 2: quet tinh +/- 0.08 px (buoc <= 0.002 px) toi uu hoa diem inlier 2d
        double bestP2 = bestP1;
        double bestScore2d = -1.0;
        double bestCoh2 = 0.0;
        double bestOx2 = ox1;
        double bestOy2 = oy1;
        double lo2 = Math.Max(minPitch, bestP1 - Math.Max(0.08, step1 * 2.0));
        double hi2 = Math.Min(120.0, bestP1 + Math.Max(0.08, step1 * 2.0));
        double step2 = Math.Min(0.002, step1 * 0.25);

        for (double p = lo2; p <= hi2 + 1e-7; p += step2)
        {
            var (coh, ox, oy) = ComputeCoherence(refineSet, p);
            var (sc2d, _) = ComputeScore2D(refineSet, p, ox, oy);
            if (sc2d > bestScore2d)
            {
                bestScore2d = sc2d;
                bestCoh2 = coh;
                bestP2 = p;
                bestOx2 = ox;
                bestOy2 = oy;
            }
        }

        double inlierRatio = inliers.Count / (double)sample.Count;
        bool reliable = points.Count >= 6 && bestCoh2 >= 0.72 && inlierRatio >= 0.45;
        return new LatticeFit((float)bestP2, (float)bestOx2, (float)bestOy2, (float)bestCoh2, reliable);
    }

    // cham diem theo gaussian 2d sac net de uu tien khop subpixel that thay vi alias
    private static (double Score2d, int InlierCount) ComputeScore2D(
        IReadOnlyList<(int X, int Y)> pts,
        double pitch,
        double ox,
        double oy)
    {
        double sigma = Math.Max(0.55, pitch * 0.085);
        double invTwoSigma2 = 1.0 / (2.0 * sigma * sigma);
        double cutoff2 = (sigma * 2.8) * (sigma * 2.8);
        double sum = 0.0;
        int inliers = 0;

        for (int i = 0; i < pts.Count; i++)
        {
            double x = pts[i].X;
            double y = pts[i].Y;
            double dx = x - (ox + Math.Round((x - ox) / pitch) * pitch);
            double dy = y - (oy + Math.Round((y - oy) / pitch) * pitch);
            double err2 = dx * dx + dy * dy;
            if (err2 < cutoff2)
            {
                sum += Math.Exp(-err2 * invTwoSigma2);
                inliers++;
            }
        }

        return (sum / Math.Max(1, pts.Count), inliers);
    }

    public static (float Dx, float Dy) DistanceToNearestCenter(int x, int y, LatticeFit fit)
    {
        float gx = fit.OriginX + MathF.Round((x - fit.OriginX) / fit.Pitch) * fit.Pitch;
        float gy = fit.OriginY + MathF.Round((y - fit.OriginY) / fit.Pitch) * fit.Pitch;
        return (MathF.Abs(x - gx), MathF.Abs(y - gy));
    }

    private static (double Score, double OriginX, double OriginY) ComputeCoherence(
        IReadOnlyList<(int X, int Y)> pts,
        double pitch)
    {
        double w = 2.0 * Math.PI / Math.Max(2.0, pitch);
        double sumCosX = 0, sumSinX = 0;
        double sumCosY = 0, sumSinY = 0;

        for (int i = 0; i < pts.Count; i++)
        {
            double ax = pts[i].X * w;
            double ay = pts[i].Y * w;
            sumCosX += Math.Cos(ax);
            sumSinX += Math.Sin(ax);
            sumCosY += Math.Cos(ay);
            sumSinY += Math.Sin(ay);
        }

        int n = Math.Max(1, pts.Count);
        double cx = sumCosX / n;
        double sx = sumSinX / n;
        double cy = sumCosY / n;
        double sy = sumSinY / n;

        double score = 0.5 * (Math.Sqrt(cx * cx + sx * sx) + Math.Sqrt(cy * cy + sy * sy));
        double ox = Math.Atan2(sx, cx) / w;
        double oy = Math.Atan2(sy, cy) / w;
        if (ox < 0) ox += pitch;
        if (oy < 0) oy += pitch;
        return (score, ox, oy);
    }

    private static bool HasAxialPairsNear(IReadOnlyList<(int X, int Y)> pts, double targetPitch)
    {
        double lo = targetPitch * 0.85;
        double hi = targetPitch * 1.15;
        double alignTol = Math.Max(2.0, targetPitch * 0.35);
        int hits = 0;

        // lay toi da 2 lat lien tuc (dau va giua) de giu nguyen cac cap diem ke nhau
        var slice = new List<(int X, int Y)>(160);
        if (pts.Count <= 160)
        {
            for (int i = 0; i < pts.Count; i++) slice.Add(pts[i]);
        }
        else
        {
            for (int i = 0; i < 80; i++) slice.Add(pts[i]);
            int midStart = Math.Max(80, pts.Count / 2 - 40);
            int midEnd = Math.Min(pts.Count, midStart + 80);
            for (int i = midStart; i < midEnd; i++) slice.Add(pts[i]);
        }

        for (int i = 0; i < slice.Count; i++)
        {
            for (int j = i + 1; j < slice.Count; j++)
            {
                double dx = Math.Abs(slice[i].X - slice[j].X);
                double dy = Math.Abs(slice[i].Y - slice[j].Y);
                if ((dy <= alignTol && dx >= lo && dx <= hi) ||
                    (dx <= alignTol && dy >= lo && dy <= hi))
                {
                    hits++;
                    if (hits >= 2) return true;
                }
            }
        }
        return false;
    }

    private static List<(int X, int Y)> Downsample(IReadOnlyList<(int X, int Y)> pts, int maxCount)
    {
        if (pts.Count <= maxCount)
        {
            var copy = new List<(int X, int Y)>(pts.Count);
            for (int i = 0; i < pts.Count; i++) copy.Add(pts[i]);
            return copy;
        }

        var result = new List<(int X, int Y)>(maxCount);
        double step = pts.Count / (double)maxCount;
        for (int i = 0; i < maxCount; i++)
        {
            result.Add(pts[(int)(i * step)]);
        }
        return result;
    }
}
