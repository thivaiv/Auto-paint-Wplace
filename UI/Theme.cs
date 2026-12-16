using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;

namespace WplacePainter.UI;

// bang mau kanagawa wave va cac control bo goc dong bo theo thiet ke toi gian
public static class Theme
{
    public static readonly Color BgDeep = Color.FromArgb(22, 22, 29);         // sumiInk0
    public static readonly Color CardBg = Color.FromArgb(31, 31, 40);         // sumiInk1
    public static readonly Color CardBgSubtle = Color.FromArgb(26, 26, 34);   // sumiInk2
    public static readonly Color CardBorder = Color.FromArgb(54, 54, 70);     // sumiInk5
    public static readonly Color InputBg = Color.FromArgb(22, 22, 29);        // sumiInk0

    public static readonly Color AccentPrimary = Color.FromArgb(126, 156, 216);    // crystalBlue
    public static readonly Color AccentGreen = Color.FromArgb(152, 187, 108);      // springGreen
    public static readonly Color AccentGreenHover = Color.FromArgb(167, 200, 126);
    public static readonly Color AccentTeal = Color.FromArgb(127, 180, 202);       // springBlue
    public static readonly Color AccentAmber = Color.FromArgb(230, 195, 132);      // carpYellow
    public static readonly Color DangerRed = Color.FromArgb(228, 104, 118);        // waveRed
    public static readonly Color DangerRedHover = Color.FromArgb(237, 125, 138);

    public static readonly Color SecondaryBtn = Color.FromArgb(42, 42, 55);        // sumiInk4
    public static readonly Color SecondaryBtnHover = Color.FromArgb(54, 54, 70);   // sumiInk5
    public static readonly Color TextPrimary = Color.FromArgb(220, 215, 186);      // fujiWhite
    public static readonly Color TextMuted = Color.FromArgb(154, 152, 166);        // cool grey kanagawa
    public static readonly Color TextOnAccent = Color.FromArgb(22, 22, 29);        // sumiInk0 tren nen sang

    public static readonly Font FontTitle = new("Segoe UI", 12.5f, FontStyle.Bold);
    public static readonly Font FontSection = new("Segoe UI", 10f, FontStyle.Bold);
    public static readonly Font FontBody = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font FontBodyBold = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font FontSmall = new("Segoe UI", 8.5f, FontStyle.Regular);
    public static readonly Font FontSmallBold = new("Segoe UI", 8.5f, FontStyle.Bold);

    private static readonly object AvatarLock = new();
    private static Image? _pokobeAvatar;

    // tai anh linh vat pokobe tu tai nguyen nhung trong assembly
    public static Image? LoadPokobeAvatar()
    {
        if (_pokobeAvatar is not null) return _pokobeAvatar;
        lock (AvatarLock)
        {
            if (_pokobeAvatar is not null) return _pokobeAvatar;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using Stream? stream = asm.GetManifestResourceStream("WplacePainter.Assets.pokobe_avatar.png");
                if (stream is null) return null;
                using var loaded = Image.FromStream(stream);
                _pokobeAvatar = new Bitmap(loaded);
                return _pokobeAvatar;
            }
            catch
            {
                return null;
            }
        }
    }

    public static Panel CreateCard(int x, int y, int w, int h)
    {
        return CreateRoundedCard(x, y, w, h, radius: 12, bg: CardBg, border: CardBorder);
    }

    public static RoundedPanel CreateRoundedCard(
        int x, int y, int w, int h, int radius = 12, Color? bg = null, Color? border = null)
    {
        return new RoundedPanel(radius, bg ?? CardBg, border ?? CardBorder)
        {
            Location = new Point(x, y),
            Size = new Size(w, h)
        };
    }

    public static Button CreateButton(
        string text, int x, int y, int w, int h,
        Color bg, Color? fg = null, Font? font = null,
        Color? borderColor = null, int cornerRadius = 6)
    {
        var btn = new DarkButton
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = bg,
            ForeColor = fg ?? TextPrimary,
            Font = font ?? FontBodyBold,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            UseMnemonic = false,
            CornerRadius = cornerRadius,
            BorderColor = borderColor ?? Color.Transparent
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = ShiftBrightness(bg, 12);
        btn.FlatAppearance.MouseDownBackColor = ShiftBrightness(bg, -14);
        return btn;
    }

    public static Label CreateLabel(string text, int x, int y, int w, int h, Color? fg = null, Font? font = null)
    {
        return new Label
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            ForeColor = fg ?? TextPrimary,
            Font = font ?? FontBody,
            BackColor = Color.Transparent,
            UseMnemonic = false
        };
    }

    public static CheckBox CreateCheckBox(string text, int x, int y, int w, bool checkedState, Font? font = null)
    {
        return new CheckBox
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, 22),
            Checked = checkedState,
            ForeColor = TextPrimary,
            Font = font ?? FontBody,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
    }

    public static NumericUpDown CreateNumeric(int x, int y, int w, decimal min, decimal max, decimal val, int decimals = 0)
    {
        return new NumericUpDown
        {
            Location = new Point(x, y),
            Size = new Size(w, 24),
            Minimum = min,
            Maximum = max,
            Value = val,
            DecimalPlaces = decimals,
            BackColor = InputBg,
            ForeColor = TextPrimary,
            Font = FontBody,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Right
        };
    }

    public static ComboBox CreateComboBox(int x, int y, int w, string[] items, Font? font = null)
    {
        var cbo = new DarkComboBox
        {
            Location = new Point(x, y),
            Size = new Size(w, 25),
            DropDownStyle = ComboBoxStyle.DropDownList,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 19,
            BackColor = InputBg,
            ForeColor = TextPrimary,
            Font = font ?? FontBody,
            FlatStyle = FlatStyle.Flat
        };
        cbo.Items.AddRange(items);
        if (cbo.Items.Count > 0)
        {
            cbo.SelectedIndex = 0;
        }
        return cbo;
    }

    public static StepBadge CreateStepBadge(int x, int y, int size, string text, Color? bg = null, Color? fg = null)
    {
        return new StepBadge(text, bg ?? AccentAmber, fg ?? TextOnAccent)
        {
            Location = new Point(x, y),
            Size = new Size(size, size)
        };
    }

    internal static GraphicsPath CreateRoundedRectPath(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Clamp(radius, 0f, Math.Min(bounds.Width, bounds.Height) * 0.5f);
        if (r < 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        float d = r * 2f;
        path.AddArc(bounds.X, bounds.Y, d, d, 180f, 90f);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270f, 90f);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    internal static Color ShiftBrightness(Color c, int delta) =>
        Color.FromArgb(
            c.A,
            Math.Clamp(c.R + delta, 0, 255),
            Math.Clamp(c.G + delta, 0, 255),
            Math.Clamp(c.B + delta, 0, 255));
}

// panel bo goc chong nhap nhay cho cac the giao dien
public sealed class RoundedPanel : Panel
{
    private readonly int _radius;
    private readonly Color _fillColor;
    private readonly Color _borderColor;

    public RoundedPanel(int radius, Color fillColor, Color borderColor)
    {
        _radius = radius;
        _fillColor = fillColor;
        _borderColor = borderColor;
        BackColor = fillColor;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // xoa nen duoc xu ly truc tiep o dau OnPaint de tranh goc bo bi rac buffer khi bat OptimizedDoubleBuffer
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.BgDeep);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        using GraphicsPath path = Theme.CreateRoundedRectPath(rect, _radius);
        using var brush = new SolidBrush(_fillColor);
        using var pen = new Pen(_borderColor, 1f);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
    }
}

// hien thi linh vat pokobe khong vien nen theo quy tac artwork trong suot
public sealed class AvatarPeekBox : Control
{
    private readonly Image? _img;

    public AvatarPeekBox(Image? img)
    {
        _img = img;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // xoa nen o dau OnPaint de khong bi rac pixel goc khi double-buffer
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.CardBg);
        if (_img is null || _img.Width <= 0 || _img.Height <= 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        float scale = Math.Min(Width / (float)_img.Width, Height / (float)_img.Height);
        float drawW = _img.Width * scale;
        float drawH = _img.Height * scale;
        float drawX = (Width - drawW) * 0.5f;
        float drawY = Height - drawH;
        e.Graphics.DrawImage(_img, drawX, drawY, drawW, drawH);
    }
}

// huy hieu hinh tron danh so buoc 1-2-3 va dau tich hoan thanh
public sealed class StepBadge : Control
{
    private string _text;
    private Color _bgColor;
    private Color _fgColor;

    public StepBadge(string text, Color bgColor, Color fgColor)
    {
        _text = text;
        _bgColor = bgColor;
        _fgColor = fgColor;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    public void SetState(string text, Color bgColor, Color fgColor)
    {
        if (_text == text && _bgColor == bgColor && _fgColor == fgColor) return;
        _text = text;
        _bgColor = bgColor;
        _fgColor = fgColor;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // xoa nen o dau OnPaint de tranh rac pixel quanh vien tron
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.CardBg);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var circle = new RectangleF(1f, 1f, Math.Max(2f, Width - 2f), Math.Max(2f, Height - 2f));
        using var bgBrush = new SolidBrush(_bgColor);
        e.Graphics.FillEllipse(bgBrush, circle);

        using var fgBrush = new SolidBrush(_fgColor);
        using var fmt = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        e.Graphics.DrawString(_text, Theme.FontSmallBold, fgBrush, new RectangleF(0f, 0.5f, Width, Height), fmt);
    }
}

// thanh tien trinh bo goc mong thay cho progressbar mac dinh cua win32
public sealed class SlimProgressBar : Control
{
    private int _value;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum { get; set; } = 0;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum { get; set; } = 1000;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TrackColor { get; set; } = Theme.InputBg;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BarColor { get; set; } = Theme.AccentPrimary;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            int clamped = Math.Clamp(value, Minimum, Maximum);
            if (_value == clamped) return;
            _value = clamped;
            Invalidate();
        }
    }

    public SlimProgressBar()
    {
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // xoa nen o dau OnPaint de tranh lem goc bo thanh tien trinh
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.CardBg);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var trackRect = new RectangleF(0.5f, 0.5f, Math.Max(2f, Width - 1.5f), Math.Max(2f, Height - 1.5f));
        float r = trackRect.Height * 0.5f;

        using GraphicsPath trackPath = Theme.CreateRoundedRectPath(trackRect, r);
        using var trackBrush = new SolidBrush(TrackColor);
        using var borderPen = new Pen(Theme.CardBorder, 1f);
        e.Graphics.FillPath(trackBrush, trackPath);

        int span = Math.Max(1, Maximum - Minimum);
        double ratio = (_value - Minimum) / (double)span;
        if (ratio > 0.002)
        {
            float fillW = (float)Math.Max(trackRect.Height, trackRect.Width * ratio);
            fillW = Math.Min(fillW, trackRect.Width);
            var fillRect = new RectangleF(trackRect.X, trackRect.Y, fillW, trackRect.Height);
            using GraphicsPath fillPath = Theme.CreateRoundedRectPath(fillRect, r);
            using var barBrush = new SolidBrush(BarColor);
            e.Graphics.FillPath(barBrush, fillPath);
        }

        e.Graphics.DrawPath(borderPen, trackPath);
    }
}

// nut bam kanagawa bo goc mem mai, tu dong giu chu de doc khi disabled va bo khung focus
public sealed class DarkButton : Button
{
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 6;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.Transparent;

    public DarkButton()
    {
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    protected override bool ShowFocusCues => false;

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // xoa nen ngay dau OnPaint vi WinForms bo qua OnPaintBackground khi bat AllPaintingInWmPaint
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.CardBg);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        Color fill;
        Color fg;
        if (!Enabled)
        {
            Color baseBg = Theme.CardBgSubtle;
            fill = Color.FromArgb(
                (BackColor.R + baseBg.R * 2) / 3,
                (BackColor.G + baseBg.G * 2) / 3,
                (BackColor.B + baseBg.B * 2) / 3);
            fg = Color.FromArgb(128, 127, 142);
        }
        else
        {
            fill = _pressed
                ? Theme.ShiftBrightness(BackColor, -14)
                : (_hovered ? Theme.ShiftBrightness(BackColor, 12) : BackColor);
            fg = ForeColor;
        }

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        using GraphicsPath path = Theme.CreateRoundedRectPath(rect, CornerRadius);
        using var bgBrush = new SolidBrush(fill);
        e.Graphics.FillPath(bgBrush, path);

        Color effBorder = BorderColor != Color.Transparent
            ? BorderColor
            : (FlatAppearance.BorderSize > 0 ? FlatAppearance.BorderColor : Color.Transparent);
        if (effBorder != Color.Transparent)
        {
            Color bCol = Enabled ? effBorder : Color.FromArgb(44, 44, 56);
            using var pen = new Pen(bCol, 1f);
            e.Graphics.DrawPath(pen, path);
        }

        using var textBrush = new SolidBrush(fg);
        using var fmt = new StringFormat
        {
            Alignment = TextAlign switch
            {
                ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft => StringAlignment.Near,
                ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => StringAlignment.Far,
                _ => StringAlignment.Center
            },
            LineAlignment = TextAlign switch
            {
                ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => StringAlignment.Near,
                ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => StringAlignment.Far,
                _ => StringAlignment.Center
            },
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        int pad = Padding.Left > 0 ? Padding.Left : (Width < 80 ? 4 : 8);
        RectangleF textRect = new(pad, 0.5f, Math.Max(1f, Width - pad * 2f), Height);
        e.Graphics.DrawString(Text, Font, textBrush, textRect, fmt);
    }
}

// combobox dark theme tu ve nen toi thay vi o trang mac dinh cua win32
internal sealed class DarkComboBox : ComboBox
{
    private const int WM_PAINT = 0x000F;

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count)
        {
            return;
        }

        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected &&
                          (e.State & DrawItemState.ComboBoxEdit) == 0;
        Color bg = isSelected ? Theme.SecondaryBtnHover : Theme.InputBg;
        Color fg = Enabled ? Theme.TextPrimary : Theme.TextMuted;

        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        string itemText = GetItemText(Items[e.Index]) ?? "";
        using var fgBrush = new SolidBrush(fg);
        using var fmt = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        var textBounds = new RectangleF(e.Bounds.X + 6f, e.Bounds.Y, Math.Max(1f, e.Bounds.Width - 10f), e.Bounds.Height);
        e.Graphics.DrawString(itemText, Font, fgBrush, textBounds, fmt);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WM_PAINT && DropDownStyle == ComboBoxStyle.DropDownList)
        {
            using Graphics g = Graphics.FromHwnd(Handle);
            using var borderPen = new Pen(Theme.CardBorder, 1f);
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);

            int btnW = Math.Min(20, Width - 2);
            var btnRect = new Rectangle(Width - btnW - 1, 1, btnW, Height - 2);
            using var btnBrush = new SolidBrush(Theme.SecondaryBtn);
            g.FillRectangle(btnBrush, btnRect);

            int cx = btnRect.X + btnRect.Width / 2;
            int cy = btnRect.Y + btnRect.Height / 2;
            Point[] arrow =
            [
                new(cx - 4, cy - 2),
                new(cx + 4, cy - 2),
                new(cx, cy + 3)
            ];
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var arrowBrush = new SolidBrush(Enabled ? Theme.TextPrimary : Theme.TextMuted);
            g.FillPolygon(arrowBrush, arrow);
        }
    }
}
