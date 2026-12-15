using System.Drawing;
using System.Drawing.Drawing2D;
using WplacePainter.Core;

namespace WplacePainter.UI;

// cua so phu toan man hinh ho tro khoanh chu nhat, khoanh tu do (lasso) va da giac (polygon)
public sealed class RegionSelectorForm : Form
{
    private readonly Action<GridRegion> _onComplete;
    private readonly Action<string> _onCancel;

    private RegionShapeMode _mode;
    private Rectangle _virtualScreen;

    // trang thai che do chu nhat
    private bool _draggingRect;
    private Point _rectStartClient;
    private Point _curClient;
    private Point2i _rectStartPhys;

    // trang thai che do lasso & da giac
    private bool _drawingLasso;
    private readonly List<Point> _clientPts = [];
    private readonly List<Point2i> _physPts = [];

    public RegionSelectorForm(Action<GridRegion> onComplete, Action<string> onCancel)
        : this(RegionShapeMode.Rectangle, onComplete, onCancel)
    {
    }

    public RegionSelectorForm(RegionShapeMode mode, Action<GridRegion> onComplete, Action<string> onCancel)
    {
        _mode = mode;
        _onComplete = onComplete;
        _onCancel = onCancel;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        Opacity = 0.36;
        BackColor = Color.FromArgb(9, 18, 15);
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        KeyPreview = true;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _virtualScreen = Win32Native.GetVirtualScreenRect();
        Win32Native.SetWindowPos(
            Handle,
            Win32Native.HWND_TOPMOST,
            _virtualScreen.X,
            _virtualScreen.Y,
            _virtualScreen.Width,
            _virtualScreen.Height,
            Win32Native.SWP_SHOWWINDOW);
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

        if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1)
        {
            SwitchMode(RegionShapeMode.Rectangle);
            return;
        }
        if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2)
        {
            SwitchMode(RegionShapeMode.Lasso);
            return;
        }
        if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3)
        {
            SwitchMode(RegionShapeMode.Polygon);
            return;
        }

        if (_mode == RegionShapeMode.Polygon)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                FinishPolygon();
                return;
            }
            if ((e.KeyCode == Keys.Back || e.KeyCode == Keys.Z) && _clientPts.Count > 0)
            {
                _clientPts.RemoveAt(_clientPts.Count - 1);
                _physPts.RemoveAt(_physPts.Count - 1);
                Invalidate();
                return;
            }
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _curClient = e.Location;

        if (e.Button == MouseButtons.Right)
        {
            if (_mode == RegionShapeMode.Polygon && _physPts.Count >= 3)
            {
                FinishPolygon();
            }
            else
            {
                CancelSelection("Đã hủy chọn vùng.");
            }
            return;
        }

        if (e.Button != MouseButtons.Left)
        {
            base.OnMouseDown(e);
            return;
        }

        Point2i phys = Win32Native.GetCursorPosPoint();

        if (_mode == RegionShapeMode.Rectangle)
        {
            _draggingRect = true;
            _rectStartClient = e.Location;
            _rectStartPhys = phys;
            Invalidate();
        }
        else if (_mode == RegionShapeMode.Lasso)
        {
            _drawingLasso = true;
            _clientPts.Clear();
            _physPts.Clear();
            _clientPts.Add(e.Location);
            _physPts.Add(phys);
            Invalidate();
        }
        else if (_mode == RegionShapeMode.Polygon)
        {
            // click gan dinh dau khi da co >= 3 dinh de khep kin da giac nhanh
            if (_clientPts.Count >= 3 && DistSq(_clientPts[0], e.Location) <= 14.0 * 14.0)
            {
                FinishPolygon();
                return;
            }

            if (_clientPts.Count == 0 || DistSq(_clientPts[_clientPts.Count - 1], e.Location) >= 3.0 * 3.0)
            {
                _clientPts.Add(e.Location);
                _physPts.Add(phys);
                Invalidate();
            }
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (_mode == RegionShapeMode.Polygon && e.Button == MouseButtons.Left && _physPts.Count >= 3)
        {
            FinishPolygon();
            return;
        }
        base.OnMouseDoubleClick(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _curClient = e.Location;

        if (_mode == RegionShapeMode.Rectangle && _draggingRect)
        {
            Invalidate();
        }
        else if (_mode == RegionShapeMode.Lasso && _drawingLasso)
        {
            if (_clientPts.Count == 0 || DistSq(_clientPts[_clientPts.Count - 1], e.Location) >= 6.0 * 6.0)
            {
                _clientPts.Add(e.Location);
                _physPts.Add(Win32Native.GetCursorPosPoint());
                Invalidate();
            }
        }
        else if (_mode == RegionShapeMode.Polygon && _clientPts.Count > 0)
        {
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            base.OnMouseUp(e);
            return;
        }

        if (_mode == RegionShapeMode.Rectangle && _draggingRect)
        {
            _draggingRect = false;
            Point2i endPhys = Win32Native.GetCursorPosPoint();

            int x1 = Math.Min(_rectStartPhys.X, endPhys.X);
            int y1 = Math.Min(_rectStartPhys.Y, endPhys.Y);
            int x2 = Math.Max(_rectStartPhys.X, endPhys.X);
            int y2 = Math.Max(_rectStartPhys.Y, endPhys.Y);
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

        if (_mode == RegionShapeMode.Lasso && _drawingLasso)
        {
            _drawingLasso = false;
            Point2i endPhys = Win32Native.GetCursorPosPoint();
            if (_physPts.Count == 0 || _physPts[_physPts.Count - 1] != endPhys)
            {
                _physPts.Add(endPhys);
            }
            FinishPolygonOrLasso(RegionShapeMode.Lasso);
            return;
        }

        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // hien thi huong dan tren man hinh chinh
        Rectangle primary = Screen.PrimaryScreen?.Bounds ?? _virtualScreen;
        int tipX = Math.Max(20, primary.X - _virtualScreen.X + 40);
        int tipY = Math.Max(16, primary.Y - _virtualScreen.Y + 32);

        string tip = _mode switch
        {
            RegionShapeMode.Lasso => "[2: Khoanh tự do] Giữ chuột trái vẽ quanh vùng cần tô rồi thả  |  Phím 1/2/3 đổi kiểu  |  ESC / Chuột phải: Hủy",
            RegionShapeMode.Polygon => "[3: Đa giác] Click đặt từng đỉnh  |  Click điểm đầu / Chuột phải / Enter / Double-Click: Chốt  |  Z: Lùi đỉnh  |  ESC: Hủy",
            _ => "[1: Chữ nhật] Kéo chuột trái khoanh vùng vẽ  |  Phím 1/2/3 đổi kiểu (Chữ nhật / Tự do / Đa giác)  |  ESC / Chuột phải: Hủy"
        };

        using (var font = new Font("Segoe UI", 12.5f, FontStyle.Bold))
        using (var shadow = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
        using (var brush = new SolidBrush(Theme.AccentAmber))
        {
            g.DrawString(tip, font, shadow, tipX + 1.5f, tipY + 1.5f);
            g.DrawString(tip, font, brush, tipX, tipY);
        }

        if (_mode == RegionShapeMode.Rectangle && _draggingRect)
        {
            int lx = Math.Min(_rectStartClient.X, _curClient.X);
            int ly = Math.Min(_rectStartClient.Y, _curClient.Y);
            int rw = Math.Abs(_curClient.X - _rectStartClient.X);
            int rh = Math.Abs(_curClient.Y - _rectStartClient.Y);

            if (rw > 1 && rh > 1)
            {
                using var fill = new SolidBrush(Color.FromArgb(65, 16, 157, 91));
                using var pen = new Pen(Theme.AccentGreen, 2.2f);
                g.FillRectangle(fill, lx, ly, rw, rh);
                g.DrawRectangle(pen, lx, ly, rw, rh);

                using var dimFont = new Font("Segoe UI", 11f, FontStyle.Bold);
                using var dimBrush = new SolidBrush(Color.White);
                g.DrawString($"{rw} × {rh} px", dimFont, dimBrush, lx, Math.Max(4, ly - 24));
            }
            return;
        }

        if (_mode == RegionShapeMode.Lasso && _clientPts.Count >= 2)
        {
            Point[] pts = _clientPts.ToArray();
            if (_clientPts.Count >= 3)
            {
                using var fill = new SolidBrush(Color.FromArgb(65, 16, 157, 91));
                g.FillPolygon(fill, pts);
            }
            using var pen = new Pen(Theme.AccentGreen, 2.4f);
            g.DrawLines(pen, pts);
            using var closePen = new Pen(Color.FromArgb(140, 245, 166, 35), 1.4f) { DashStyle = DashStyle.Dash };
            g.DrawLine(closePen, pts[^1], pts[0]);
            return;
        }

        if (_mode == RegionShapeMode.Polygon && _clientPts.Count >= 1)
        {
            if (_clientPts.Count >= 3)
            {
                var previewPoly = new Point[_clientPts.Count + 1];
                _clientPts.CopyTo(previewPoly, 0);
                previewPoly[_clientPts.Count] = _curClient;
                using var fill = new SolidBrush(Color.FromArgb(65, 16, 157, 91));
                g.FillPolygon(fill, previewPoly);
            }

            if (_clientPts.Count >= 2)
            {
                using var linePen = new Pen(Theme.AccentGreen, 2.2f);
                g.DrawLines(linePen, _clientPts.ToArray());
            }

            using (var rubberPen = new Pen(Theme.AccentAmber, 1.8f) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(rubberPen, _clientPts[^1], _curClient);
            }

            bool closeHot = _clientPts.Count >= 3 && DistSq(_clientPts[0], _curClient) <= 14.0 * 14.0;
            using var vertexBrush = new SolidBrush(Theme.AccentGreen);
            using var firstHotBrush = new SolidBrush(Theme.AccentAmber);

            for (int i = 0; i < _clientPts.Count; i++)
            {
                Point p = _clientPts[i];
                bool isHotFirst = i == 0 && closeHot;
                float r = isHotFirst ? 7f : (i == 0 ? 5.5f : 4f);
                g.FillEllipse(isHotFirst ? firstHotBrush : vertexBrush, p.X - r, p.Y - r, r * 2f, r * 2f);
            }
        }
    }

    private void SwitchMode(RegionShapeMode nextMode)
    {
        _mode = nextMode;
        _draggingRect = false;
        _drawingLasso = false;
        _clientPts.Clear();
        _physPts.Clear();
        Invalidate();
    }

    private void FinishPolygon()
    {
        if (_physPts.Count < 3)
        {
            CancelSelection("Đa giác cần ít nhất 3 đỉnh!");
            return;
        }
        FinishPolygonOrLasso(RegionShapeMode.Polygon);
    }

    private void FinishPolygonOrLasso(RegionShapeMode shape)
    {
        List<Point2i> clean = shape == RegionShapeMode.Lasso
            ? RegionGeometry.SimplifyPolyline(_physPts, 6.0)
            : [.. _physPts];

        Rectangle vs = _virtualScreen.Width > 0 ? _virtualScreen : Win32Native.GetVirtualScreenRect();
        GridRegion? built = RegionGeometry.BuildPolygonRegion(clean, shape, vs, padPx: 16);

        Close();
        if (built is null)
        {
            _onCancel("Vùng khoanh quá nhỏ hoặc hẹp (< 12 px). Hãy khoanh rộng hơn!");
        }
        else
        {
            _onComplete(built.Value);
        }
    }

    private void CancelSelection(string msg)
    {
        _draggingRect = false;
        _drawingLasso = false;
        _clientPts.Clear();
        _physPts.Clear();
        Close();
        _onCancel(msg);
    }

    private static double DistSq(Point a, Point b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }
}
