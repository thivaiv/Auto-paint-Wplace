namespace WplacePainter.Core;

// tinh toan khoang cach mau trong khong gian cielab voi bang tra lut srgb va labf toc do cao
public static class ColorMath
{
    private const int LabLutSize = 4096;
    private const double LabLutMax = 1.05;
    private const double LabLutScale = (LabLutSize - 1) / LabLutMax;

    private static readonly float[] SrgbToLinearLut = BuildSrgbLut();
    private static readonly float[] LabFLut = BuildLabFLut();

    private static float[] BuildSrgbLut()
    {
        float[] lut = new float[256];
        for (int i = 0; i < 256; i++)
        {
            double c = i / 255.0;
            lut[i] = (float)(c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4));
        }
        return lut;
    }

    private static float[] BuildLabFLut()
    {
        const double delta = 6.0 / 29.0;
        const double delta3 = delta * delta * delta;
        float[] lut = new float[LabLutSize];
        for (int i = 0; i < LabLutSize; i++)
        {
            double t = i / LabLutScale;
            lut[i] = (float)(t > delta3 ? Math.Cbrt(t) : t / (3.0 * delta * delta) + 4.0 / 29.0);
        }
        return lut;
    }

    private static float LabFFast(double t)
    {
        if (t <= 0.0) return 4.0f / 29.0f;
        int idx = (int)(t * LabLutScale + 0.5);
        if ((uint)idx < LabLutSize) return LabFLut[idx];
        return (float)Math.Cbrt(t);
    }

    // chuyen rgb sang cielab chuan d65
    public static (float L, float A, float B) RgbToLab(byte r, byte g, byte b)
    {
        double lr = SrgbToLinearLut[r];
        double lg = SrgbToLinearLut[g];
        double lb = SrgbToLinearLut[b];

        // ma tran chuyen doi srgb -> xyz d65 (chuan hoa theo diem trang d65)
        double x = (0.4124564 * lr + 0.3575761 * lg + 0.1804375 * lb) / 0.95047;
        double y = (0.2126729 * lr + 0.7151522 * lg + 0.0721750 * lb) / 1.00000;
        double z = (0.0193339 * lr + 0.1191920 * lg + 0.9503041 * lb) / 1.08883;

        float fx = LabFFast(x);
        float fy = LabFFast(y);
        float fz = LabFFast(z);

        float l = 116f * fy - 16f;
        float a = 500f * (fx - fy);
        float bb = 200f * (fy - fz);
        return (l, a, bb);
    }

    public static float DeltaE(float l1, float a1, float b1, float l2, float a2, float b2)
    {
        float dl = l1 - l2;
        float da = a1 - a2;
        float db = b1 - b2;
        return MathF.Sqrt(dl * dl + da * da + db * db);
    }

    public static float DeltaE(RgbColor c1, RgbColor c2)
    {
        var (l1, a1, b1) = RgbToLab(c1.R, c1.G, c1.B);
        var (l2, a2, b2) = RgbToLab(c2.R, c2.G, c2.B);
        return DeltaE(l1, a1, b1, l2, a2, b2);
    }

    // tinh khoang cach mau cam nhan chuan ciede2000 (sharma et al. 2005 / iso 11664-6)
    public static float DeltaE2000(float l1, float a1, float b1, float l2, float a2, float b2)
    {
        const double pow25To7 = 6103515625.0;
        const double radToDeg = 180.0 / Math.PI;
        const double degToRad = Math.PI / 180.0;

        double c1 = Math.Sqrt((double)a1 * a1 + (double)b1 * b1);
        double c2 = Math.Sqrt((double)a2 * a2 + (double)b2 * b2);
        double cBar = 0.5 * (c1 + c2);
        double cBar2 = cBar * cBar;
        double cBar7 = cBar2 * cBar2 * cBar2 * cBar;
        double g = 0.5 * (1.0 - Math.Sqrt(cBar7 / (cBar7 + pow25To7)));

        double a1Prime = (1.0 + g) * a1;
        double a2Prime = (1.0 + g) * a2;
        double c1Prime = Math.Sqrt(a1Prime * a1Prime + (double)b1 * b1);
        double c2Prime = Math.Sqrt(a2Prime * a2Prime + (double)b2 * b2);

        double h1Prime = (Math.Abs(b1) < 1e-12 && Math.Abs(a1Prime) < 1e-12)
            ? 0.0
            : Math.Atan2(b1, a1Prime) * radToDeg;
        if (h1Prime < 0.0) h1Prime += 360.0;

        double h2Prime = (Math.Abs(b2) < 1e-12 && Math.Abs(a2Prime) < 1e-12)
            ? 0.0
            : Math.Atan2(b2, a2Prime) * radToDeg;
        if (h2Prime < 0.0) h2Prime += 360.0;

        double deltaLPrime = (double)l2 - l1;
        double deltaCPrime = c2Prime - c1Prime;

        double deltahPrime;
        double cProd = c1Prime * c2Prime;
        if (cProd < 1e-12)
        {
            deltahPrime = 0.0;
        }
        else
        {
            double dh = h2Prime - h1Prime;
            if (Math.Abs(dh) <= 180.0) deltahPrime = dh;
            else if (dh > 180.0) deltahPrime = dh - 360.0;
            else deltahPrime = dh + 360.0;
        }

        double deltaHPrime = 2.0 * Math.Sqrt(cProd) * Math.Sin(deltahPrime * 0.5 * degToRad);

        double lBarPrime = 0.5 * ((double)l1 + l2);
        double cBarPrime = 0.5 * (c1Prime + c2Prime);

        double hBarPrime;
        if (cProd < 1e-12)
        {
            hBarPrime = h1Prime + h2Prime;
        }
        else
        {
            double hSum = h1Prime + h2Prime;
            if (Math.Abs(h1Prime - h2Prime) <= 180.0) hBarPrime = 0.5 * hSum;
            else if (hSum < 360.0) hBarPrime = 0.5 * (hSum + 360.0);
            else hBarPrime = 0.5 * (hSum - 360.0);
        }

        double t = 1.0
            - 0.17 * Math.Cos((hBarPrime - 30.0) * degToRad)
            + 0.24 * Math.Cos((2.0 * hBarPrime) * degToRad)
            + 0.32 * Math.Cos((3.0 * hBarPrime + 6.0) * degToRad)
            - 0.20 * Math.Cos((4.0 * hBarPrime - 63.0) * degToRad);

        double thetaArg = (hBarPrime - 275.0) / 25.0;
        double dTheta = 30.0 * Math.Exp(-(thetaArg * thetaArg));
        double cBarPrime2 = cBarPrime * cBarPrime;
        double cBarPrime7 = cBarPrime2 * cBarPrime2 * cBarPrime2 * cBarPrime;
        double rc = 2.0 * Math.Sqrt(cBarPrime7 / (cBarPrime7 + pow25To7));

        double lBarMinus50Sq = (lBarPrime - 50.0) * (lBarPrime - 50.0);
        double sl = 1.0 + (0.015 * lBarMinus50Sq) / Math.Sqrt(20.0 + lBarMinus50Sq);
        double sc = 1.0 + 0.045 * cBarPrime;
        double sh = 1.0 + 0.015 * cBarPrime * t;
        double rt = -Math.Sin(2.0 * dTheta * degToRad) * rc;

        double termL = deltaLPrime / sl;
        double termC = deltaCPrime / sc;
        double termH = deltaHPrime / sh;
        return (float)Math.Sqrt(termL * termL + termC * termC + termH * termH + rt * termC * termH);
    }

    public static float DeltaE2000(RgbColor c1, RgbColor c2)
    {
        if (c1.R == c2.R && c1.G == c2.G && c1.B == c2.B) return 0f;
        var (l1, a1, b1) = RgbToLab(c1.R, c1.G, c1.B);
        var (l2, a2, b2) = RgbToLab(c2.R, c2.G, c2.B);
        return DeltaE2000(l1, a1, b1, l2, a2, b2);
    }

    public static float MinDeltaE(RgbColor c, IReadOnlyList<RgbColor> targets)
    {
        if (targets.Count == 0) return float.MaxValue;
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (c.R == t.R && c.G == t.G && c.B == t.B) return 0f;
        }
        var (l, a, b) = RgbToLab(c.R, c.G, c.B);
        float best = float.MaxValue;
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            var (tl, ta, tb) = RgbToLab(t.R, t.G, t.B);
            float de = DeltaE2000(l, a, b, tl, ta, tb);
            if (de < best) best = de;
        }
        return best;
    }

    // so sanh voi mau dich dong thoi loai tru neu gan mau ne hon (voronoi margin)
    public static float MinDeltaEWithExclude(
        RgbColor c,
        IReadOnlyList<RgbColor> targets,
        IReadOnlyList<RgbColor>? excludes,
        float tolerance)
    {
        float dTarget = MinDeltaE(c, targets);
        if (dTarget > tolerance) return dTarget;
        if (excludes is { Count: > 0 })
        {
            float dExclude = MinDeltaE(c, excludes);
            if (dExclude == 0f || dExclude <= dTarget * 1.08f)
            {
                return tolerance + 100f;
            }
        }
        return dTarget;
    }

    public static float[] ComputeDistMap(byte[] bgra, int width, int height, int stride, RgbColor target) =>
        ComputeDistMap(bgra, width, height, stride, [target], null, null);

    public static float[] ComputeDistMap(
        byte[] bgra,
        int width,
        int height,
        int stride,
        IReadOnlyList<RgbColor> targets) =>
        ComputeDistMap(bgra, width, height, stride, targets, null, null);

    // tinh ban do khoang cach mau ciede2000 ket hop loc tho cie76 va mau ne
    public static float[] ComputeDistMap(
        byte[] bgra,
        int width,
        int height,
        int stride,
        IReadOnlyList<RgbColor> targets,
        IReadOnlyList<RgbColor>? excludes = null,
        float? maxRelevantTolerance = null)
    {
        float[] distMap = new float[width * height];
        if (targets.Count == 0) return distMap;

        int tCount = targets.Count;
        var tLabs = new (byte r, byte g, byte b, float l, float a, float bb)[tCount];
        for (int i = 0; i < tCount; i++)
        {
            var t = targets[i];
            var (tl, ta, tb) = RgbToLab(t.R, t.G, t.B);
            tLabs[i] = (t.R, t.G, t.B, tl, ta, tb);
        }

        int eCount = excludes?.Count ?? 0;
        var eLabs = new (byte r, byte g, byte b, float l, float a, float bb)[eCount];
        for (int i = 0; i < eCount; i++)
        {
            var e = excludes![i];
            var (el, ea, eb) = RgbToLab(e.R, e.G, e.B);
            eLabs[i] = (e.R, e.G, e.B, el, ea, eb);
        }

        float fastReject76 = maxRelevantTolerance is > 0
            ? Math.Max(45f, maxRelevantTolerance.Value * 3.0f + 12f)
            : float.MaxValue;
        float rejectVal = (maxRelevantTolerance ?? 40f) + 100f;

        void ProcessRow(int y)
        {
            int rowBase = y * stride;
            int outBase = y * width;
            for (int x = 0; x < width; x++)
            {
                int px = rowBase + x * 4;
                byte b = bgra[px];
                byte g = bgra[px + 1];
                byte r = bgra[px + 2];

                bool exactTarget = false;
                for (int k = 0; k < tCount; k++)
                {
                    if (r == tLabs[k].r && g == tLabs[k].g && b == tLabs[k].b)
                    {
                        exactTarget = true;
                        break;
                    }
                }

                if (!exactTarget && eCount > 0)
                {
                    bool exactExclude = false;
                    for (int k = 0; k < eCount; k++)
                    {
                        if (r == eLabs[k].r && g == eLabs[k].g && b == eLabs[k].b)
                        {
                            exactExclude = true;
                            break;
                        }
                    }
                    if (exactExclude)
                    {
                        distMap[outBase + x] = 999f;
                        continue;
                    }
                }

                if (exactTarget)
                {
                    distMap[outBase + x] = 0f;
                    continue;
                }

                if (maxRelevantTolerance == 0f)
                {
                    distMap[outBase + x] = 999f;
                    continue;
                }

                var (l, a, bb) = RgbToLab(r, g, b);

                if (maxRelevantTolerance is > 0)
                {
                    float minCie76 = float.MaxValue;
                    for (int k = 0; k < tCount; k++)
                    {
                        float d76 = DeltaE(l, a, bb, tLabs[k].l, tLabs[k].a, tLabs[k].bb);
                        if (d76 < minCie76) minCie76 = d76;
                    }
                    if (minCie76 > fastReject76)
                    {
                        distMap[outBase + x] = minCie76;
                        continue;
                    }
                }

                float minDe = float.MaxValue;
                for (int k = 0; k < tCount; k++)
                {
                    float de = DeltaE2000(l, a, bb, tLabs[k].l, tLabs[k].a, tLabs[k].bb);
                    if (de < minDe) minDe = de;
                }

                if (eCount > 0 && (maxRelevantTolerance is null || minDe <= maxRelevantTolerance.Value + 8f))
                {
                    float minEx = float.MaxValue;
                    for (int k = 0; k < eCount; k++)
                    {
                        float deEx = DeltaE2000(l, a, bb, eLabs[k].l, eLabs[k].a, eLabs[k].bb);
                        if (deEx < minEx) minEx = deEx;
                    }
                    if (minEx <= minDe * 1.08f)
                    {
                        minDe = rejectVal;
                    }
                }

                distMap[outBase + x] = minDe;
            }
        }

        if (height >= 128 && width * height >= 40000)
        {
            int workers = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2));
            Parallel.For(0, height, new ParallelOptions { MaxDegreeOfParallelism = workers }, ProcessRow);
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                ProcessRow(y);
            }
        }

        return distMap;
    }
}
