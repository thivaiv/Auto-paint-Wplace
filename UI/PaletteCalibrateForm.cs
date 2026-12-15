using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// cua so hieu chuan va luu bang 63 mau thuc te cho tung may tinh (palette_data.json)
public sealed class PaletteCalibrateForm : Form
{
    private readonly Label _lblMode;
    private readonly Label _lblHover;
    private readonly ComboBox _cboBoxLayout;
    private readonly Panel[] _swatches = new Panel[WplacePalette.DefaultColors.Length];
    private readonly Button _btnAuto;
    private readonly Button _btnBox;
    private readonly Button _btnReset;

    public PaletteCalibrateForm(
        Func<PaletteCalibrateForm, Task> onAutoCalibrate,
        Action<PaletteCalibrateForm, int, int> onBoxCalibrate,
        Action<PaletteCalibrateForm> onReset)
    {
        Text = "Học bảng 63 màu chuẩn theo màn hình máy này";
        ClientSize = new Size(592, 368);
        BackColor = Theme.BgDeep;
        ForeColor = Theme.TextPrimary;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;

        _lblMode = Theme.CreateLabel("", 14, 10, 564, 22, Theme.AccentAmber, Theme.FontBodyBold);
        Controls.Add(_lblMode);

        var lblDesc = Theme.CreateLabel(
            "Mở thanh Paint pixel trên Wplace rồi bấm 'Tự động học 63 màu'. Dữ liệu sẽ lưu vào palette_data.json.",
            14, 33, 564, 18, Theme.TextMuted, Theme.FontSmall);
        Controls.Add(lblDesc);

        _btnAuto = Theme.CreateButton("Tự động học 63 màu (1 click)", 14, 58, 198, 30, Theme.AccentGreen, Color.White);
        _btnAuto.Click += async (_, _) => await onAutoCalibrate(this);
        Controls.Add(_btnAuto);

        _cboBoxLayout = new ComboBox
        {
            Location = new Point(218, 61),
            Size = new Size(106, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.InputBg,
            ForeColor = Theme.TextPrimary,
            Font = Theme.FontSmall,
            FlatStyle = FlatStyle.Flat
        };
        _cboBoxLayout.Items.AddRange([
            "2 × 32 (Chuẩn)",
            "4 × 16",
            "3 × 22",
            "8 × 8"
        ]);
        _cboBoxLayout.SelectedIndex = 0;
        Controls.Add(_cboBoxLayout);

        _btnBox = Theme.CreateButton("Khoanh bảng màu", 328, 58, 134, 30, Theme.AccentAmber, Color.FromArgb(20, 17, 11));
        _btnBox.Click += (_, _) =>
        {
            var (rows, cols) = _cboBoxLayout.SelectedIndex switch
            {
                1 => (4, 16),
                2 => (3, 22),
                3 => (8, 8),
                _ => (2, 32)
            };
            onBoxCalibrate(this, rows, cols);
        };
        Controls.Add(_btnBox);

        _btnReset = Theme.CreateButton("Reset màu gốc", 468, 58, 110, 30, Theme.SecondaryBtn);
        _btnReset.Click += (_, _) => onReset(this);
        Controls.Add(_btnReset);

        _lblHover = Theme.CreateLabel(
            "Di chuột vào từng ô bên dưới để kiểm tra mã màu Gốc vs Máy này  |  ESC để đóng",
            14, 96, 564, 20, Theme.TextPrimary, Theme.FontSmall);
        Controls.Add(_lblHover);

        const int cols = 16;
        const int cell = 31;
        const int gap = 4;
        for (int i = 0; i < _swatches.Length; i++)
        {
            int idx = i;
            int r = i / cols;
            int c = i % cols;
            int x = 14 + c * (cell + gap);
            int y = 122 + r * (cell + gap);

            var p = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(cell, cell),
                BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand
            };
            p.MouseEnter += (_, _) => ShowSwatchDetails(idx);
            _swatches[i] = p;
            Controls.Add(p);
        }

        var lblTips = Theme.CreateLabel(
            "Mẹo: Nếu máy bật Night Light, HDR hoặc ICC màu khác sRGB làm tô sai màu, chỉ cần học 1 lần để app lưu bộ màu thật của màn hình.",
            14, 270, 564, 36, Theme.TextMuted, Theme.FontSmall);
        Controls.Add(lblTips);

        var btnClose = Theme.CreateButton("Đóng (ESC)", 468, 322, 110, 32, Theme.SecondaryBtn);
        btnClose.Click += (_, _) => Close();
        Controls.Add(btnClose);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };

        RefreshSwatches();
    }

    public void RefreshSwatches()
    {
        if (WplacePalette.IsCalibrated && WplacePalette.ActiveProfile is PaletteProfile prof)
        {
            _lblMode.Text = $"Trạng thái: Đã hiệu chỉnh ({prof.LayoutLabel}) · Lệch trung bình ΔE₀₀ = {prof.AvgDeltaEFromDefault:0.0} · palette_data.json";
            _lblMode.ForeColor = Theme.AccentGreen;
        }
        else
        {
            _lblMode.Text = "Trạng thái: Đang dùng bảng màu gốc sRGB (Chưa lưu calibration riêng cho máy này)";
            _lblMode.ForeColor = Theme.AccentAmber;
        }

        PaletteColor[] live = WplacePalette.Colors;
        for (int i = 0; i < _swatches.Length && i < live.Length; i++)
        {
            _swatches[i].BackColor = live[i].Color.ToDrawingColor();
        }
    }

    private void ShowSwatchDetails(int idx)
    {
        PaletteColor def = WplacePalette.DefaultColors[idx];
        PaletteColor cur = WplacePalette.Colors[idx];
        float de = ColorMath.DeltaE2000(def.Color, cur.Color);
        _lblHover.Text = $"#{idx + 1} {cur.Name}  ·  Gốc: {def.Color.ToHex()}  ->  Máy này: {cur.Color.ToHex()}  (ΔE₀₀ = {de:0.0})";
    }
}
