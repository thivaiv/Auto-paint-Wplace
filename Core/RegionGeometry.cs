using System.Drawing;

namespace WplacePainter.Core;

// cac ham hinh hoc xu ly vung khoanh tu do (lasso) va da giac (polygon)
public static class RegionGeometry
{
    // kiem tra diem co nam trong hoac sat bien da giac hay khong
    public static bool PointInPolygon(double px, double py, ReadOnlySpan<Point2i> poly)
    {
        int n = poly.Length;
        if (n < 3) return false;

        bool inside = false;
        const double eps = 1e-3;
        const double eps2 = eps * eps;

        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            double xi = poly[i].X;
            double yi = poly[i].Y;
            double xj = poly[j].X;
            double yj = poly[j].Y;

            // kiem tra diem nam sat tren canh noi (j -> i)
            double dx = xj - xi;
            double dy = yj - yi;
            double len2 = dx * dx + dy * dy;
            if (len2 > 1e-9)
            {
                double t = Math.Clamp(((px - xi) * dx + (py - yi) * dy) / len2, 0.0, 1.0);
                double projX = xi + t * dx;
                double projY = yi + t * dy;
                double ddx = px - projX;
                double ddy = py - projY;
                if (ddx * ddx + ddy * ddy <= eps2)
                {
                    return true;
                }
            }
            else
            {
                double ddx = px - xi;
                double ddy = py - yi;
                if (ddx * ddx + ddy * ddy <= eps2)
                {
                    return true;
                }
            }

            bool intersects = ((yi > py) != (yj > py)) &&
                              (px < (xj - xi) * (py - yi) / (yj - yi) + xi);
            if (intersects)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    // tinh dien tich da giac bang cong thuc shoelace
    public static double ComputePolygonArea(ReadOnlySpan<Point2i> poly)
    {
        int n = poly.Length;
        if (n < 3) return 0.0;

        double sum = 0.0;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            sum += (double)poly[j].X * poly[i].Y - (double)poly[i].X * poly[j].Y;
        }
        return Math.Abs(sum) * 0.5;
    }

    // ve nhanh mat na bool cho tung pixel theo scanline de loc o trong colorscanner
    public static bool[] RasterizePolygonMask(int width, int height, ReadOnlySpan<Point2i> poly)
    {
        bool[] mask = new bool[width * height];
        int n = poly.Length;
        if (width <= 0 || height <= 0 || n < 3) return mask;

        Span<double> nodes = n <= 512 ? stackalloc double[n] : new double[n];

        for (int y = 0; y < height; y++)
        {
            double sy = y + 0.5;
            int nodeCount = 0;

            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double yi = poly[i].Y;
                double yj = poly[j].Y;
                if ((yi <= sy && yj > sy) || (yj <= sy && yi > sy))
                {
                    double x = poly[i].X + (sy - yi) / (yj - yi) * (poly[j].X - poly[i].X);
                    nodes[nodeCount++] = x;
                }
            }

            if (nodeCount < 2) continue;

            // insertion sort vi so giao diem tren 1 dong thuong rat nho
            for (int a = 1; a < nodeCount; a++)
            {
                double key = nodes[a];
                int b = a - 1;
                while (b >= 0 && nodes[b] > key)
                {
                    nodes[b + 1] = nodes[b];
                    b--;
                }
                nodes[b + 1] = key;
            }

            int rowBase = y * width;
            for (int k = 0; k + 1 < nodeCount; k += 2)
            {
                int xStart = Math.Max(0, (int)Math.Ceiling(nodes[k] - 0.5));
                int xEnd = Math.Min(width - 1, (int)Math.Floor(nodes[k + 1] - 0.5));
                for (int x = xStart; x <= xEnd; x++)
                {
                    mask[rowBase + x] = true;
                }
            }
        }

        return mask;
    }

    // rut gon dinh duong net ve tay de duong khoanh muot va nhe
    public static List<Point2i> SimplifyPolyline(IReadOnlyList<Point2i> pts, double minStepPx = 6.0)
    {
        if (pts.Count <= 2)
        {
            return [.. pts];
        }

        double minD2 = minStepPx * minStepPx;
        var res = new List<Point2i>(pts.Count) { pts[0] };
        Point2i last = pts[0];

        for (int i = 1; i < pts.Count - 1; i++)
        {
            Point2i cur = pts[i];
            double dx = cur.X - last.X;
            double dy = cur.Y - last.Y;
            if (dx * dx + dy * dy >= minD2)
            {
                res.Add(cur);
                last = cur;
            }
        }

        Point2i tail = pts[pts.Count - 1];
        if (tail != res[0] && tail != res[res.Count - 1])
        {
            res.Add(tail);
        }
        return res;
    }

    // tao gridregion kem vien dem bounding box de khong cat doi o da to nam sat mep da giac
    public static GridRegion? BuildPolygonRegion(
        IReadOnlyList<Point2i> absPoints,
        RegionShapeMode shape,
        Rectangle screenBounds,
        int padPx = 16)
    {
        if (absPoints.Count < 3 || screenBounds.Width <= 0 || screenBounds.Height <= 0)
        {
            return null;
        }

        int minX = absPoints[0].X;
        int maxX = absPoints[0].X;
        int minY = absPoints[0].Y;
        int maxY = absPoints[0].Y;
        for (int i = 1; i < absPoints.Count; i++)
        {
            Point2i p = absPoints[i];
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
        }

        if ((maxX - minX) < 12 || (maxY - minY) < 12)
        {
            return null;
        }

        var rawSpan = new Point2i[absPoints.Count];
        for (int i = 0; i < absPoints.Count; i++)
        {
            rawSpan[i] = absPoints[i];
        }
        if (ComputePolygonArea(rawSpan) < 100.0)
        {
            return null;
        }

        int boxX1 = Math.Max(screenBounds.Left, minX - padPx);
        int boxY1 = Math.Max(screenBounds.Top, minY - padPx);
        int boxX2 = Math.Min(screenBounds.Right, maxX + padPx + 1);
        int boxY2 = Math.Min(screenBounds.Bottom, maxY + padPx + 1);
        int boxW = boxX2 - boxX1;
        int boxH = boxY2 - boxY1;
        if (boxW < 12 || boxH < 12)
        {
            return null;
        }

        var relPts = new Point2i[absPoints.Count];
        for (int i = 0; i < absPoints.Count; i++)
        {
            relPts[i] = new Point2i(absPoints[i].X - boxX1, absPoints[i].Y - boxY1);
        }

        return new GridRegion(boxX1, boxY1, boxW, boxH, relPts, shape);
    }
}
