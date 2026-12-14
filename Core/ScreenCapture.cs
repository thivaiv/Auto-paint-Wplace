using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WplacePainter.Core;

// chup man hinh va lay mau pixel bang win32 bitblt toc do cao
public static class ScreenCapture
{
    public static (Bitmap Bitmap, byte[] Bgra, int Stride) CaptureRegion(GridRegion region)
    {
        int w = Math.Max(1, region.Width);
        int h = Math.Max(1, region.Height);

        Bitmap bmp = new(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            IntPtr hdcDest = g.GetHdc();
            IntPtr hdcSrc = Win32Native.GetDC(IntPtr.Zero);
            try
            {
                // dung srccopy de khong chup dinh cua so layered trong suot
                Win32Native.BitBlt(hdcDest, 0, 0, w, h, hdcSrc, region.X, region.Y, Win32Native.SRCCOPY);
            }
            finally
            {
                Win32Native.ReleaseDC(IntPtr.Zero, hdcSrc);
                g.ReleaseHdc(hdcDest);
            }
        }

        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = Math.Abs(data.Stride);
            byte[] buffer = new byte[stride * h];
            Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);
            return (bmp, buffer, stride);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    public static RgbColor GrabPixel(int x, int y)
    {
        using Bitmap bmp = new(1, 1, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            IntPtr hdcDest = g.GetHdc();
            IntPtr hdcSrc = Win32Native.GetDC(IntPtr.Zero);
            try
            {
                Win32Native.BitBlt(hdcDest, 0, 0, 1, 1, hdcSrc, x, y, Win32Native.SRCCOPY);
            }
            finally
            {
                Win32Native.ReleaseDC(IntPtr.Zero, hdcSrc);
                g.ReleaseHdc(hdcDest);
            }
        }

        Color c = bmp.GetPixel(0, 0);
        return new RgbColor(c.R, c.G, c.B);
    }

    // lay mau trung vi trong vung nho 3x3 hoac 1x1 de tranh dinh vien rang cua
    public static RgbColor GrabSampledPixel(int x, int y, int radius = 0)
    {
        if (radius <= 0)
        {
            return GrabPixel(x, y);
        }

        int size = radius * 2 + 1;
        var region = new GridRegion(x - radius, y - radius, size, size);
        using var cap = CaptureRegion(region).Bitmap;
        var rs = new List<byte>(size * size);
        var gs = new List<byte>(size * size);
        var bs = new List<byte>(size * size);

        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                Color c = cap.GetPixel(px, py);
                rs.Add(c.R);
                gs.Add(c.G);
                bs.Add(c.B);
            }
        }

        rs.Sort();
        gs.Sort();
        bs.Sort();
        int mid = rs.Count / 2;
        return new RgbColor(rs[mid], gs[mid], bs[mid]);
    }

    // do khoang cach mau nho nhat trong vung 3x3 quanh tam de chong lech nhe khi live verify
    public static float GrabMinDeltaE(int centerX, int centerY, int radius, RgbColor target) =>
        GrabMinDeltaE(centerX, centerY, radius, [target]);

    public static float GrabMinDeltaE(int centerX, int centerY, int radius, IReadOnlyList<RgbColor> targets)
    {
        if (targets.Count == 0) return float.MaxValue;
        int size = Math.Max(1, radius * 2 + 1);
        var region = new GridRegion(centerX - radius, centerY - radius, size, size);
        var (bmp, bgra, stride) = CaptureRegion(region);
        using (bmp)
        {
            float minDe = float.MaxValue;
            for (int y = 0; y < size; y++)
            {
                int rowBase = y * stride;
                for (int x = 0; x < size; x++)
                {
                    int px = rowBase + x * 4;
                    var c = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                    float dE = ColorMath.MinDeltaE(c, targets);
                    if (dE == 0f) return 0f;
                    if (dE < minDe) minDe = dE;
                }
            }
            return minDe;
        }
    }
}
