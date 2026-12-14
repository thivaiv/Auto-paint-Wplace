using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// lop phu trong suot bat dung 1 cu click de hut mau ma khong can hook chuot toan cuc
public sealed class ColorPickerForm : Form
{
    private readonly Action<RgbColor, Point2i> _onPicked;
    private readonly Action _onCancel;

    public ColorPickerForm(Action<RgbColor, Point2i> onPicked, Action onCancel)
    {
        _onPicked = onPicked;
        _onCancel = onCancel;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        Opacity = 0.01;
        BackColor = Color.Black;
        Cursor = Cursors.Cross;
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
            Close();
            _onCancel();
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            Close();
            _onCancel();
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            Point2i pos = Win32Native.GetCursorPosPoint();
            Hide();
            Application.DoEvents();
            Thread.Sleep(25);
            RgbColor rgb = ScreenCapture.GrabPixel(pos.X, pos.Y);
            Close();
            _onPicked(rgb, pos);
            return;
        }

        base.OnMouseDown(e);
    }
}
