using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// thanh trang thai noi xuyen chuot (click-through) hien tien do khi an cua so chinh
public sealed class MiniHudForm : Form
{
    private readonly Label _lblText;

    public MiniHudForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(400, 32);
        BackColor = Color.FromArgb(18, 24, 22);
        Opacity = 0.90;
        DoubleBuffered = true;

        _lblText = new Label
        {
            Location = new Point(10, 6),
            Size = new Size(380, 20),
            ForeColor = Theme.AccentAmber,
            Font = Theme.FontBodyBold,
            BackColor = Color.Transparent,
            Text = "Đang chuẩn bị...",
            AutoEllipsis = true
        };
        Controls.Add(_lblText);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= Win32Native.WS_EX_TOOLWINDOW
                | Win32Native.WS_EX_TOPMOST
                | Win32Native.WS_EX_NOACTIVATE
                | Win32Native.WS_EX_TRANSPARENT
                | Win32Native.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.AccentGreen, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    // chon goc man hinh khong de len vung quet (uu tien tren-trai, tren-phai, duoi-phai, duoi-trai)
    internal static Point ChooseCorner(Rectangle screenBounds, GridRegion scanRegion, Size hudSize, int margin = 14)
    {
        var regionRect = new Rectangle(scanRegion.X, scanRegion.Y, scanRegion.Width, scanRegion.Height);
        int left = screenBounds.Left + margin;
        int top = screenBounds.Top + margin;
        int right = Math.Max(left, screenBounds.Right - hudSize.Width - margin);
        int bottom = Math.Max(top, screenBounds.Bottom - hudSize.Height - margin);

        Point[] candidates =
        [
            new(left, top),
            new(right, top),
            new(right, bottom),
            new(left, bottom)
        ];

        Point bestCorner = candidates[0];
        long bestOverlapArea = long.MaxValue;

        foreach (Point pt in candidates)
        {
            var padded = new Rectangle(pt.X - 8, pt.Y - 8, hudSize.Width + 16, hudSize.Height + 16);
            Rectangle inter = Rectangle.Intersect(padded, regionRect);
            if (inter.IsEmpty)
            {
                return pt;
            }

            long area = (long)inter.Width * inter.Height;
            if (area < bestOverlapArea)
            {
                bestOverlapArea = area;
                bestCorner = pt;
            }
        }

        return bestCorner;
    }

    public void PositionAvoidRegion(GridRegion scanRegion)
    {
        var regRect = new Rectangle(scanRegion.X, scanRegion.Y, scanRegion.Width, scanRegion.Height);
        Rectangle workArea = Screen.FromRectangle(regRect).WorkingArea;
        Location = ChooseCorner(workArea, scanRegion, Size);
    }

    public void UpdateText(string text, Color? accent = null)
    {
        if (IsDisposed) return;
        _lblText.Text = text;
        if (accent is Color c)
        {
            _lblText.ForeColor = c;
        }
    }

    public void ShowNoActivate()
    {
        if (IsDisposed) return;
        if (!Visible)
        {
            Show();
        }
        Win32Native.SetWindowPos(
            Handle,
            Win32Native.HWND_TOPMOST,
            Left,
            Top,
            Width,
            Height,
            Win32Native.SWP_NOACTIVATE | Win32Native.SWP_SHOWWINDOW);
    }
}
