using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// bang xep hang cac mau wplace con o chua to trong vung quet
public sealed class ColorBreakdownForm : Form
{
    public ColorBreakdownForm(
        IReadOnlyList<PaletteBreakdownItem> items,
        long elapsedMs,
        Action<PaletteColor> onSelected)
    {
        Text = "Soi màu còn sót trong vùng";
        ClientSize = new Size(460, 448);
        BackColor = Theme.BgDeep;
        ForeColor = Theme.TextPrimary;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;

        int totalNeed = items.Sum(x => x.NeedCount);
        var lblHeader = Theme.CreateLabel(
            $"Tìm thấy {items.Count} màu còn chấm chưa tô ({totalNeed} ô) · {elapsedMs} ms",
            12, 10, 436, 22, Theme.AccentAmber, Theme.FontSection);
        Controls.Add(lblHeader);

        var lblSub = Theme.CreateLabel(
            "Click vào 1 màu để tự chọn và quét ngay  |  ESC để đóng",
            12, 33, 436, 18, Theme.TextMuted, Theme.FontSmall);
        Controls.Add(lblSub);

        if (items.Count == 0)
        {
            var lblEmpty = Theme.CreateLabel(
                "Không phát hiện chấm chưa tô nào trong vùng đã chọn.",
                20, 190, 420, 30, Theme.TextMuted, Theme.FontBodyBold);
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(lblEmpty);
        }
        else
        {
            var listPanel = new Panel
            {
                Location = new Point(12, 58),
                Size = new Size(436, 378),
                AutoScroll = true,
                BackColor = Theme.BgDeep
            };
            Controls.Add(listPanel);

            Color normalBg = Theme.CardBg;
            Color hoverBg = Color.FromArgb(32, 48, 43);

            int y = 0;
            foreach (PaletteBreakdownItem item in items)
            {
                PaletteColor pal = item.Palette;
                var row = new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(414, 38),
                    BackColor = normalBg,
                    Cursor = Cursors.Hand
                };
                row.Paint += (_, e) =>
                {
                    using var pen = new Pen(Theme.CardBorder, 1f);
                    e.Graphics.DrawRectangle(pen, 0, 0, row.Width - 1, row.Height - 1);
                };

                var swatch = new Panel
                {
                    Location = new Point(8, 6),
                    Size = new Size(26, 26),
                    BackColor = pal.Color.ToDrawingColor(),
                    BorderStyle = BorderStyle.FixedSingle,
                    Cursor = Cursors.Hand
                };

                var lblName = new Label
                {
                    Text = $"{pal.Name}  {pal.Color.ToHex()}",
                    Location = new Point(42, 9),
                    Size = new Size(212, 20),
                    ForeColor = Theme.TextPrimary,
                    Font = Theme.FontBodyBold,
                    BackColor = Color.Transparent,
                    Cursor = Cursors.Hand
                };

                var lblNeed = new Label
                {
                    Text = $"Cần tô: {item.NeedCount} ô",
                    Location = new Point(256, 4),
                    Size = new Size(148, 16),
                    ForeColor = Theme.AccentGreen,
                    Font = Theme.FontSmall,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleRight,
                    Cursor = Cursors.Hand
                };

                var lblSkip = new Label
                {
                    Text = $"Đã tô: {item.SkippedCount}",
                    Location = new Point(256, 20),
                    Size = new Size(148, 14),
                    ForeColor = Theme.TextMuted,
                    Font = Theme.FontSmall,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleRight,
                    Cursor = Cursors.Hand
                };

                void SetHover(bool over) => row.BackColor = over ? hoverBg : normalBg;
                void HandleClick(object? _, EventArgs __)
                {
                    onSelected(pal);
                    Close();
                }

                Control[] targets = [row, swatch, lblName, lblNeed, lblSkip];
                foreach (Control c in targets)
                {
                    c.MouseEnter += (_, _) => SetHover(true);
                    c.MouseLeave += (_, _) =>
                    {
                        Point pt = row.PointToClient(Cursor.Position);
                        if (!row.ClientRectangle.Contains(pt)) SetHover(false);
                    };
                    c.Click += HandleClick;
                }

                row.Controls.Add(swatch);
                row.Controls.Add(lblName);
                row.Controls.Add(lblNeed);
                row.Controls.Add(lblSkip);
                listPanel.Controls.Add(row);
                y += 42;
            }
        }

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };
    }
}
