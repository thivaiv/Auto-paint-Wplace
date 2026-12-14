using System.Drawing;

namespace WplacePainter.UI;

// bang mau va ham tao control dark theme thong nhat
public static class Theme
{
    public static readonly Color BgDeep = Color.FromArgb(15, 22, 20);
    public static readonly Color CardBg = Color.FromArgb(22, 34, 30);
    public static readonly Color CardBorder = Color.FromArgb(42, 69, 58);
    public static readonly Color InputBg = Color.FromArgb(16, 25, 22);
    public static readonly Color AccentGreen = Color.FromArgb(16, 157, 91);
    public static readonly Color AccentGreenHover = Color.FromArgb(13, 130, 75);
    public static readonly Color AccentAmber = Color.FromArgb(245, 166, 35);
    public static readonly Color DangerRed = Color.FromArgb(217, 67, 67);
    public static readonly Color DangerRedHover = Color.FromArgb(180, 46, 46);
    public static readonly Color SecondaryBtn = Color.FromArgb(38, 56, 49);
    public static readonly Color TextPrimary = Color.FromArgb(241, 245, 243);
    public static readonly Color TextMuted = Color.FromArgb(154, 176, 166);

    public static readonly Font FontTitle = new("Segoe UI", 13f, FontStyle.Bold);
    public static readonly Font FontSection = new("Segoe UI", 10.5f, FontStyle.Bold);
    public static readonly Font FontBody = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font FontBodyBold = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font FontSmall = new("Segoe UI", 8.5f, FontStyle.Regular);

    public static Panel CreateCard(int x, int y, int w, int h)
    {
        var panel = new Panel
        {
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = CardBg
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        return panel;
    }

    public static Button CreateButton(string text, int x, int y, int w, int h, Color bg, Color? fg = null, Font? font = null)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = bg,
            ForeColor = fg ?? TextPrimary,
            Font = font ?? FontBodyBold,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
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
            BackColor = Color.Transparent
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
            Cursor = Cursors.Hand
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
}
