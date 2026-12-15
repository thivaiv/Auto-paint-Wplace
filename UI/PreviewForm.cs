using System.Drawing;
using System.Drawing.Drawing2D;
using WplacePainter.Core;

namespace WplacePainter.UI;

// cua so xem truoc vung quet, o da to, o can cham va lo trinh di chuot
public sealed class PreviewForm : Form
{
    private Bitmap? _rendered;

    public PreviewForm(ScanResult scan)
    {
        Text = "Xem trước vùng quét & Lộ trình";
        BackColor = Theme.BgDeep;
        ForeColor = Theme.TextPrimary;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        int srcW = scan.Snapshot.Width;
        int srcH = scan.Snapshot.Height;
        var (dispW, dispH, formW, formH, scaleX, scaleY) = ComputeLayout(srcW, srcH);

        _rendered = new Bitmap(dispW, dispH);
        using (Graphics g = Graphics.FromImage(_rendered))
        {
            double scale = Math.Min(scaleX, scaleY);
            g.InterpolationMode = scale >= 1.0 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(scan.Snapshot, new Rectangle(0, 0, dispW, dispH));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // lam mo vung ngoai da giac va ke vien khu vuc da khoanh
            if (scan.Region.HasPolygonMask && scan.Region.PolygonRel is Point2i[] poly && poly.Length >= 3)
            {
                var polyPts = new PointF[poly.Length];
                for (int i = 0; i < poly.Length; i++)
                {
                    polyPts[i] = new PointF((float)(poly[i].X * scaleX), (float)(poly[i].Y * scaleY));
                }

                using var polyPath = new GraphicsPath();
                polyPath.AddPolygon(polyPts);
                using var outsideReg = new Region(new Rectangle(0, 0, dispW, dispH));
                outsideReg.Exclude(polyPath);
                using var dimBrush = new SolidBrush(Color.FromArgb(140, 10, 14, 13));
                g.FillRegion(dimBrush, outsideReg);

                using var polyPen = new Pen(Color.FromArgb(225, 56, 224, 150), 1.8f);
                g.DrawPath(polyPen, polyPath);
            }

            // ve lo trinh di chuot
            if (scan.NeedRel.Count > 1)
            {
                var pts = new PointF[scan.NeedRel.Count];
                for (int i = 0; i < scan.NeedRel.Count; i++)
                {
                    pts[i] = new PointF((float)(scan.NeedRel[i].X * scaleX), (float)(scan.NeedRel[i].Y * scaleY));
                }
                using var pathPen = new Pen(Color.FromArgb(115, 245, 166, 35), 1.4f);
                g.DrawLines(pathPen, pts);
            }

            // ve o da to (bo qua) bang dau x xam de khac biet ro voi o can to
            using (var skipPen = new Pen(Color.FromArgb(215, 148, 163, 184), 1.6f))
            {
                foreach (var p in scan.SkippedRel)
                {
                    float sx = (float)(p.X * scaleX);
                    float sy = (float)(p.Y * scaleY);
                    g.DrawLine(skipPen, sx - 3.2f, sy - 3.2f, sx + 3.2f, sy + 3.2f);
                    g.DrawLine(skipPen, sx - 3.2f, sy + 3.2f, sx + 3.2f, sy - 3.2f);
                }
            }

            // ve o can cham
            using (var needPen = new Pen(Color.FromArgb(245, 16, 235, 130), 1.6f))
            using (var firstPen = new Pen(Theme.AccentAmber, 2.2f))
            using (var firstBrush = new SolidBrush(Color.FromArgb(255, 70, 70)))
            {
                for (int i = 0; i < scan.NeedRel.Count; i++)
                {
                    float sx = (float)(scan.NeedRel[i].X * scaleX);
                    float sy = (float)(scan.NeedRel[i].Y * scaleY);
                    if (i == 0)
                    {
                        g.DrawEllipse(firstPen, sx - 6f, sy - 6f, 12f, 12f);
                        g.FillEllipse(firstBrush, sx - 2.5f, sy - 2.5f, 5f, 5f);
                    }
                    else
                    {
                        g.DrawEllipse(needPen, sx - 3f, sy - 3f, 6f, 6f);
                    }
                }
            }
        }

        string gridTxt = scan.GridLocked ? $"Grid Lock {scan.LatticeCoherence * 100:0}%" : "Grid Lock OFF";
        var lblLegend = Theme.CreateLabel(
            $"Đầu: Đỏ/Cam | Cần tô (tròn xanh): {scan.NeedRel.Count} | Đã tô (X xám): {scan.SkippedRel.Count} | Lọc nhiễu: {scan.FilteredNoiseCount} | Ô: ~{scan.Pitch:0.00}px ({gridTxt})",
            12, 10, formW - 24, 24, Theme.AccentAmber, Theme.FontBodyBold);
        lblLegend.TextAlign = ContentAlignment.MiddleCenter;

        int picX = 12 + Math.Max(0, (formW - 24 - dispW) / 2);
        int picY = 40 + Math.Max(0, (formH - 52 - dispH) / 2);
        var pic = new PictureBox
        {
            Location = new Point(picX, picY),
            Size = new Size(dispW, dispH),
            Image = _rendered,
            SizeMode = PictureBoxSizeMode.Normal,
            BorderStyle = BorderStyle.FixedSingle
        };

        Controls.Add(lblLegend);
        Controls.Add(pic);
        ClientSize = new Size(formW, formH);
    }

    // tinh kich thuoc cua so va anh giu nguyen ty le 1:1 (khong keo gian doc khi vung dai)
    internal static (int ImgW, int ImgH, int FormW, int FormH, double ScaleX, double ScaleY) ComputeLayout(int srcW, int srcH)
    {
        double scale = Math.Clamp(Math.Min(820.0 / Math.Max(1, srcW), 540.0 / Math.Max(1, srcH)), 0.2, 6.0);
        int imgW = Math.Max(1, (int)Math.Round(srcW * scale));
        int imgH = Math.Max(1, (int)Math.Round(srcH * scale));
        double scaleX = imgW / (double)Math.Max(1, srcW);
        double scaleY = imgH / (double)Math.Max(1, srcH);
        int formW = Math.Max(520, imgW + 24);
        int formH = Math.Max(220, imgH + 54);
        return (imgW, imgH, formW, formH, scaleX, scaleY);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _rendered?.Dispose();
            _rendered = null;
        }
        base.Dispose(disposing);
    }
}
