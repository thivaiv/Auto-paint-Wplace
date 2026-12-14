using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// bang chon nhanh 63 mau chuan wplace
public sealed class PalettePickerForm : Form
{
    public PalettePickerForm(RgbColor? currentColor, Action<PaletteColor> onSelected)
    {
        Text = "Bảng 63 màu chuẩn Wplace — Click chọn màu";
        BackColor = Theme.BgDeep;
        ForeColor = Theme.TextPrimary;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;

        const int cols = 16;
        const int cell = 34;
        const int gap = 4;
        int rows = (int)Math.Ceiling(WplacePalette.Colors.Length / (double)cols);

        var lblHover = Theme.CreateLabel(
            "Di chuột để xem tên & mã màu  |  Click để chọn  |  ESC để đóng",
            12, 10, cols * (cell + gap), 24, Theme.AccentAmber, Theme.FontBodyBold);
        Controls.Add(lblHover);

        for (int i = 0; i < WplacePalette.Colors.Length; i++)
        {
            PaletteColor item = WplacePalette.Colors[i];
            int r = i / cols;
            int c = i % cols;
            int x = 12 + c * (cell + gap);
            int y = 40 + r * (cell + gap);

            bool isSelected = currentColor is not null && currentColor.Value == item.Color;
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(cell, cell),
                BackColor = item.Color.ToDrawingColor(),
                FlatStyle = FlatStyle.Flat,
                Text = isSelected ? "✓" : "",
                ForeColor = (item.Color.R * 0.299 + item.Color.G * 0.587 + item.Color.B * 0.114) > 150
                    ? Color.Black
                    : Color.White,
                Font = Theme.FontBodyBold,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = isSelected ? 2 : 1;
            btn.FlatAppearance.BorderColor = isSelected ? Theme.AccentAmber : Color.FromArgb(80, 90, 88);

            btn.MouseEnter += (_, _) =>
            {
                lblHover.Text = $"#{item.Index + 1}  {item.Name}  —  {item.Color.ToHex()}  ({item.Color.R}, {item.Color.G}, {item.Color.B})";
            };
            btn.Click += (_, _) =>
            {
                onSelected(item);
                Close();
            };
            Controls.Add(btn);
        }

        int totalW = 24 + cols * (cell + gap) - gap;
        int totalH = 48 + rows * (cell + gap) - gap;
        ClientSize = new Size(totalW, totalH);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };
    }
}
