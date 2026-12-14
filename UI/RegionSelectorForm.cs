using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// cua so phu toan man hinh de keo chon vung ve theo toa do vat ly chuan
public sealed class RegionSelectorForm : Form
{
    private readonly Action<GridRegion> _onComplete;
    private readonly Action<string> _onCancel;

    private bool _dragging;
    private Point _startClient;
    private Point _curClient;
    private Point2i _startPhys;

    public RegionSelectorForm(Action<GridRegion> onComplete, Action<string> onCancel)
    {
        _onComplete = onComplete;
        _onCancel = onCancel;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        Opacity = 0.34;
        BackColor = Color.FromArgb(9, 18, 15);
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        KeyPreview = true;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Rectangle vs = Win32Native.GetVirtualScreenRect();
        Win32Native.SetWindowPos(Handle, Win32Native.HWND_TOPMOST, vs.X, vs.Y, vs.Width, vs.Height, Win32Native.SWP_SHOWWINDOW);
        Activate();
        Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            CancelSelection("Đã hủy chọn vùng.");
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            CancelSelection("Đã hủy chọn vùng.");
            return;
        }
        if (e.Button == MouseButtons.Left)
        {
            _dragging = true;
            _startClient = e.Location;
            _curClient = e.Location;
            _startPhys = Win32Native.GetCursorPosPoint();
            Invalidate();
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            _curClient = e.Location;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging && e.Button == MouseButtons.Left)
        {
            _dragging = false;
            Point2i endPhys = Win32Native.GetCursorPosPoint();

            int x1 = Math.Min(_startPhys.X, endPhys.X);
            int y1 = Math.Min(_startPhys.Y, endPhys.Y);
            int x2 = Math.Max(_startPhys.X, endPhys.X);
            int y2 = Math.Max(_startPhys.Y, endPhys.Y);
            int w = x2 - x1;
            int h = y2 - y1;

            Close();
            if (w < 12 || h < 12)
            {
                _onCancel("Vùng chọn quá nhỏ (< 12 px). Hãy kéo rộng hơn!");
            }
            else
            {
                _onComplete(new GridRegion(x1, y1, w, h));
            }
            return;
        }
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;

        // hien thi huong dan o man hinh chinh
        using (var font = new Font("Segoe UI", 13f, FontStyle.Bold))
        using (var brush = new SolidBrush(Theme.AccentAmber))
        {
            g.DrawString("Kéo chuột trái để khoanh vùng vẽ  |  ESC hoặc Chuột phải để hủy", font, brush, 40, 36);
        }

        if (_dragging)
        {
            int lx = Math.Min(_startClient.X, _curClient.X);
            int ly = Math.Min(_startClient.Y, _curClient.Y);
            int rw = Math.Abs(_curClient.X - _startClient.X);
            int rh = Math.Abs(_curClient.Y - _startClient.Y);

            if (rw > 1 && rh > 1)
            {
                using var fill = new SolidBrush(Color.FromArgb(60, 16, 157, 91));
                using var pen = new Pen(Theme.AccentGreen, 2f);
                g.FillRectangle(fill, lx, ly, rw, rh);
                g.DrawRectangle(pen, lx, ly, rw, rh);

                using var dimFont = new Font("Segoe UI", 11f, FontStyle.Bold);
                using var dimBrush = new SolidBrush(Color.White);
                string txt = $"{rw} × {rh} px";
                g.DrawString(txt, dimFont, dimBrush, lx, Math.Max(4, ly - 24));
            }
        }
    }

    private void CancelSelection(string msg)
    {
        _dragging = false;
        Close();
        _onCancel(msg);
    }
}
