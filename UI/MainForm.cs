using System.Diagnostics;
using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// cua so chinh cua ung dung wplace painter
public sealed class MainForm : Form
{
    private const int HOTKEY_F2 = 1;
    private const int HOTKEY_F8 = 2;
    private const int HOTKEY_SHIFT_F2 = 3;
    private const int HOTKEY_ALT_F2 = 4;
    private const int HOTKEY_F6 = 5;
    private const int HOTKEY_F7 = 6;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_SHIFT = 0x0004;

    private GridRegion? _region;
    private readonly List<RgbColor> _targetColors = [];
    private readonly List<RgbColor> _excludeColors = [];
    private ScanResult? _scanResult;
    private readonly RhythmProfile _profile;
    private CancellationTokenSource? _clickCts;
    private bool _isScanning;
    private bool _isClicking;
    private bool _loadingSettings;

    // controls buoc 1
    private readonly Button _btnRegionRect;
    private readonly Button _btnRegionLasso;
    private readonly Button _btnRegionPoly;
    private readonly Label _lblRegion;
    private readonly Button _btnPick;
    private readonly Button _btnPalette;
    private readonly Button _btnAddSample;
    private readonly Button _btnClearSamples;
    private readonly Panel _colorBox1;
    private readonly Panel _colorBox2;
    private readonly Panel _colorBox3;
    private readonly Label _lblColor;
    private readonly Button _btnAddExclude;
    private readonly Button _btnClearExcludes;
    private readonly Panel _excludeBox1;
    private readonly Panel _excludeBox2;
    private readonly Panel _excludeBox3;
    private readonly Button _btnCalibratePalette;
    private readonly Label _lblExclude;
    private readonly Label _lblTol;
    private readonly TrackBar _sliderTol;

    // controls buoc 2
    private readonly CheckBox _chkDotMode;
    private readonly CheckBox _chkGridLock;
    private readonly CheckBox _chkShapeFilter;
    private readonly CheckBox _chkPaletteLock;
    private readonly NumericUpDown _numManualPitch;
    private readonly NumericUpDown _numMinArea;
    private readonly ComboBox _cboPathMode;
    private readonly Button _btnScan;
    private readonly Button _btnBreakdown;
    private readonly Button _btnPreview;
    private readonly Label _lblStats;
    private readonly Label _lblPitch;

    // controls buoc 3
    private readonly ComboBox _cboSpeedPreset;
    private readonly NumericUpDown _numMaxClicks;
    private readonly NumericUpDown _numDelayMs;
    private readonly NumericUpDown _numHoldMs;
    private readonly NumericUpDown _numPrepMs;
    private readonly NumericUpDown _numRescanPasses;
    private readonly CheckBox _chkAutoHide;
    private readonly CheckBox _chkAutoPickPalette;
    private readonly CheckBox _chkLiveVerify;
    private readonly CheckBox _chkRandomize;
    private readonly CheckBox _chkHumanMode;
    private readonly CheckBox _chkMouseFailsafe;
    private readonly CheckBox _chkMiniHud;
    private readonly Label _lblSpeedHint;
    private readonly Button _btnAutoMulti;
    private readonly Button _btnStart;
    private readonly Button _btnStop;
    private readonly ProgressBar _progressBar;
    private readonly Label _lblStatus;

    private PreviewForm? _previewForm;
    private MiniHudForm? _miniHud;

    public MainForm()
    {
        _profile = RhythmProfile.Load();
        WplacePalette.LoadCalibrationFromDisk();

        Text = "Wplace Painter — C# Precision Max";
        ClientSize = new Size(746, 686);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.BgDeep;
        ForeColor = Theme.TextPrimary;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        // header
        var header = Theme.CreateCard(14, 12, 718, 54);
        header.Controls.Add(Theme.CreateLabel("WPLACE PAINTER // C# PRECISION EDITION", 14, 7, 500, 22, Theme.TextPrimary, Theme.FontTitle));
        header.Controls.Add(Theme.CreateLabel("F2: Hút màu  |  Shift+F2: +Mẫu  |  Alt+F2: +Né  |  F6: Quét  |  F7: Chấm  |  F8 / ESC: Dừng", 14, 30, 690, 18, Theme.TextMuted, Theme.FontSmall));
        Controls.Add(header);

        // cot trai: buoc 1 (vung ve & mau)
        var card1 = Theme.CreateCard(14, 76, 352, 272);
        card1.Controls.Add(Theme.CreateLabel("1. Vùng vẽ & Phân biệt màu (CIEDE2000)", 12, 10, 326, 22, Theme.AccentAmber, Theme.FontSection));

        _btnRegionRect = Theme.CreateButton("Chữ nhật", 12, 38, 106, 30, Theme.AccentGreen);
        _btnRegionRect.Click += (_, _) => StartRegionSelect(RegionShapeMode.Rectangle);
        card1.Controls.Add(_btnRegionRect);

        _btnRegionLasso = Theme.CreateButton("Khoanh tự do", 123, 38, 110, 30, Theme.AccentGreen);
        _btnRegionLasso.Click += (_, _) => StartRegionSelect(RegionShapeMode.Lasso);
        card1.Controls.Add(_btnRegionLasso);

        _btnRegionPoly = Theme.CreateButton("Đa giác", 238, 38, 102, 30, Theme.AccentGreen);
        _btnRegionPoly.Click += (_, _) => StartRegionSelect(RegionShapeMode.Polygon);
        card1.Controls.Add(_btnRegionPoly);

        _lblRegion = Theme.CreateLabel("Chưa chọn vùng màn hình.", 12, 72, 328, 18, Theme.TextMuted, Theme.FontSmall);
        card1.Controls.Add(_lblRegion);

        _btnPick = Theme.CreateButton("Hút (F2)", 12, 96, 92, 28, Theme.AccentAmber, Color.FromArgb(20, 17, 11));
        _btnPick.Click += (_, _) => StartColorPickClick(appendSample: false);
        card1.Controls.Add(_btnPick);

        _btnPalette = Theme.CreateButton("63 màu", 108, 96, 68, 28, Theme.SecondaryBtn);
        _btnPalette.Click += (_, _) => OpenPalettePicker();
        card1.Controls.Add(_btnPalette);

        _btnAddSample = Theme.CreateButton("+Mẫu", 180, 96, 46, 28, Theme.SecondaryBtn);
        _btnAddSample.Enabled = false;
        _btnAddSample.Click += (_, _) => StartColorPickClick(appendSample: true);
        card1.Controls.Add(_btnAddSample);

        _btnClearSamples = Theme.CreateButton("X", 230, 96, 24, 28, Theme.SecondaryBtn);
        _btnClearSamples.Enabled = false;
        _btnClearSamples.Click += (_, _) => ClearExtraSamples();
        card1.Controls.Add(_btnClearSamples);

        _colorBox1 = CreateSwatch(260, 97, 26, 26);
        _colorBox2 = CreateSwatch(289, 97, 22, 26);
        _colorBox3 = CreateSwatch(314, 97, 22, 26);
        card1.Controls.Add(_colorBox1);
        card1.Controls.Add(_colorBox2);
        card1.Controls.Add(_colorBox3);

        _lblColor = Theme.CreateLabel("Chưa có màu (Bấm F2 để hút nhanh)", 12, 126, 328, 18, Theme.TextMuted, Theme.FontSmall);
        card1.Controls.Add(_lblColor);

        _btnAddExclude = Theme.CreateButton("Né (Alt+F2)", 12, 148, 106, 26, Theme.SecondaryBtn);
        _btnAddExclude.Click += (_, _) => StartExcludePickClick();
        card1.Controls.Add(_btnAddExclude);

        _btnClearExcludes = Theme.CreateButton("X", 122, 148, 24, 26, Theme.SecondaryBtn);
        _btnClearExcludes.Enabled = false;
        _btnClearExcludes.Click += (_, _) => ClearExcludes();
        card1.Controls.Add(_btnClearExcludes);

        _excludeBox1 = CreateSwatch(152, 149, 22, 24);
        _excludeBox2 = CreateSwatch(177, 149, 22, 24);
        _excludeBox3 = CreateSwatch(202, 149, 22, 24);
        card1.Controls.Add(_excludeBox1);
        card1.Controls.Add(_excludeBox2);
        card1.Controls.Add(_excludeBox3);

        _btnCalibratePalette = Theme.CreateButton("Học 63 màu", 232, 148, 108, 26, Color.FromArgb(24, 110, 128));
        _btnCalibratePalette.ForeColor = Color.White;
        _btnCalibratePalette.Click += (_, _) => OpenPaletteCalibration();
        card1.Controls.Add(_btnCalibratePalette);

        _lblExclude = Theme.CreateLabel("Chưa chọn màu né (dùng khi có màu gần giống)", 12, 177, 328, 18, Theme.TextMuted, Theme.FontSmall);
        card1.Controls.Add(_lblExclude);

        _lblTol = Theme.CreateLabel("Độ lệch màu (CIEDE2000): 7", 12, 199, 328, 20, Theme.TextPrimary, Theme.FontBody);
        card1.Controls.Add(_lblTol);

        _sliderTol = new TrackBar
        {
            Location = new Point(10, 221),
            Size = new Size(332, 42),
            Minimum = 0,
            Maximum = 40,
            Value = 7,
            TickFrequency = 5,
            BackColor = Theme.CardBg
        };
        _sliderTol.ValueChanged += (_, _) =>
        {
            int val = _sliderTol.Value;
            _lblTol.Text = val == 0
                ? "Độ lệch màu (CIEDE2000): 0 (Khớp RGB tuyệt đối)"
                : $"Độ lệch màu (CIEDE2000): {val}";
        };
        card1.Controls.Add(_sliderTol);
        Controls.Add(card1);

        // buoc 2: quet luoi & loc nhieu
        var card2 = Theme.CreateCard(14, 358, 352, 286);
        card2.Controls.Add(Theme.CreateLabel("2. Quét lưới & Lọc nhiễu vùng rộng", 12, 10, 328, 22, Theme.AccentAmber, Theme.FontSection));

        _chkDotMode = Theme.CreateCheckBox("Dot Mode (Bỏ qua ô đã tô xong)", 12, 36, 328, true);
        card2.Controls.Add(_chkDotMode);

        _chkGridLock = Theme.CreateCheckBox("Khóa lưới lọc nhiễu (Subpixel Grid Lock)", 12, 60, 328, true);
        card2.Controls.Add(_chkGridLock);

        _chkShapeFilter = Theme.CreateCheckBox("Lọc dáng chấm (bỏ chữ/viền bản đồ)", 12, 84, 328, true);
        card2.Controls.Add(_chkShapeFilter);

        _chkPaletteLock = Theme.CreateCheckBox("Khóa bảng 63 màu Wplace (tự né màu gần)", 12, 108, 328, true);
        card2.Controls.Add(_chkPaletteLock);

        card2.Controls.Add(Theme.CreateLabel("Cỡ ô thủ công (0 = Tự đo):", 12, 137, 178, 20, Theme.TextMuted, Theme.FontSmall));
        _numManualPitch = Theme.CreateNumeric(196, 134, 64, 0, 120, 0, 2);
        card2.Controls.Add(_numManualPitch);
        card2.Controls.Add(Theme.CreateLabel("px", 264, 137, 24, 20, Theme.TextMuted, Theme.FontSmall));

        card2.Controls.Add(Theme.CreateLabel("Diện tích tối thiểu:", 12, 164, 178, 20, Theme.TextMuted, Theme.FontSmall));
        _numMinArea = Theme.CreateNumeric(196, 161, 64, 1, 100, 1, 0);
        card2.Controls.Add(_numMinArea);
        card2.Controls.Add(Theme.CreateLabel("px²", 264, 164, 28, 20, Theme.TextMuted, Theme.FontSmall));

        card2.Controls.Add(Theme.CreateLabel("Lộ trình:", 12, 191, 66, 20, Theme.TextMuted, Theme.FontSmall));
        _cboPathMode = new ComboBox
        {
            Location = new Point(82, 188),
            Size = new Size(258, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.InputBg,
            ForeColor = Theme.TextPrimary,
            Font = Theme.FontSmall,
            FlatStyle = FlatStyle.Flat
        };
        _cboPathMode.Items.AddRange([
            "Zic-zac theo cụm (Vùng rộng - Khuyên dùng)",
            "Zic-zac toàn hàng (Serpentine)",
            "Gần nhất + 2-opt (Gỡ chéo)",
            "Nhánh liền kề tự nhiên (Branch + Tô bù)"
        ]);
        _cboPathMode.SelectedIndex = 0;
        card2.Controls.Add(_cboPathMode);

        _btnScan = Theme.CreateButton("Quét (F6)", 12, 218, 122, 30, Theme.AccentGreen);
        _btnScan.Click += async (_, _) => await StartScanAsync();
        card2.Controls.Add(_btnScan);

        _btnBreakdown = Theme.CreateButton("Soi màu", 140, 218, 94, 30, Theme.SecondaryBtn);
        _btnBreakdown.Click += async (_, _) => await StartColorBreakdownAsync();
        card2.Controls.Add(_btnBreakdown);

        _btnPreview = Theme.CreateButton("Xem trước", 240, 218, 100, 30, Theme.SecondaryBtn);
        _btnPreview.Enabled = false;
        _btnPreview.Click += (_, _) => OpenPreview();
        card2.Controls.Add(_btnPreview);

        _lblStats = Theme.CreateLabel("Chưa quét dữ liệu.", 12, 252, 328, 16, Theme.TextMuted, Theme.FontSmall);
        card2.Controls.Add(_lblStats);

        _lblPitch = Theme.CreateLabel("", 12, 267, 328, 15, Theme.AccentGreen, Theme.FontSmall);
        card2.Controls.Add(_lblPitch);
        Controls.Add(card2);

        // cot phai: buoc 3 dieu khien cham
        var card3 = Theme.CreateCard(376, 76, 356, 568);
        card3.Controls.Add(Theme.CreateLabel("3. Điều khiển chấm & Quét bù", 12, 10, 330, 22, Theme.AccentAmber, Theme.FontSection));

        int y = 40;
        card3.Controls.Add(Theme.CreateLabel("Chế độ tốc độ:", 12, y + 3, 108, 20, Theme.TextMuted, Theme.FontSmall));
        _cboSpeedPreset = new ComboBox
        {
            Location = new Point(124, y),
            Size = new Size(218, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.InputBg,
            ForeColor = Theme.TextPrimary,
            Font = Theme.FontSmall,
            FlatStyle = FlatStyle.Flat
        };
        _cboSpeedPreset.Items.AddRange([
            "Human — Cân bằng (~9–11 ô/s · Khuyên dùng)",
            "Human — Thong thả (~4–5 ô/s · Siêu an toàn)",
            "Human — Tự nhiên (~6–7 ô/s · An toàn)",
            "Human — Tay nhanh (~14–16 ô/s · Lướt mượt)",
            "Classic — Tốc độ cao (~25–28 ô/s · Turbo)"
        ]);
        _cboSpeedPreset.SelectedIndex = 0;
        _cboSpeedPreset.SelectedIndexChanged += (_, _) => ApplySpeedPreset(_cboSpeedPreset.SelectedIndex);
        card3.Controls.Add(_cboSpeedPreset);

        y += 30;
        card3.Controls.Add(Theme.CreateLabel("Giới hạn click (0 = hết):", 12, y + 3, 218, 20));
        _numMaxClicks = Theme.CreateNumeric(244, y, 98, 0, 100000, 0);
        card3.Controls.Add(_numMaxClicks);

        y += 27;
        card3.Controls.Add(Theme.CreateLabel("Độ trễ giữa 2 click (ms):", 12, y + 3, 218, 20));
        _numDelayMs = Theme.CreateNumeric(244, y, 98, 4, 5000, 55);
        _numDelayMs.ValueChanged += (_, _) => UpdateSpeedHint();
        card3.Controls.Add(_numDelayMs);

        y += 27;
        card3.Controls.Add(Theme.CreateLabel("Thời gian giữ chuột (ms):", 12, y + 3, 218, 20));
        _numHoldMs = Theme.CreateNumeric(244, y, 98, 6, 200, 24);
        _numHoldMs.ValueChanged += (_, _) => UpdateSpeedHint();
        card3.Controls.Add(_numHoldMs);

        y += 27;
        card3.Controls.Add(Theme.CreateLabel("Đếm ngược chuẩn bị (ms):", 12, y + 3, 218, 20));
        _numPrepMs = Theme.CreateNumeric(244, y, 98, 0, 10000, 1200);
        card3.Controls.Add(_numPrepMs);

        y += 27;
        card3.Controls.Add(Theme.CreateLabel("Tự quét bù ô sót (lượt):", 12, y + 3, 218, 20));
        _numRescanPasses = Theme.CreateNumeric(244, y, 98, 0, 3, 2);
        card3.Controls.Add(_numRescanPasses);

        y += 28;
        _chkAutoHide = Theme.CreateCheckBox("Tự ẩn hoàn toàn app khi quét & chấm", 12, y, 332, true);
        card3.Controls.Add(_chkAutoHide);

        y += 22;
        _chkAutoPickPalette = Theme.CreateCheckBox("Tự pick màu trong menu Paint trước khi chấm", 12, y, 332, true);
        card3.Controls.Add(_chkAutoPickPalette);

        y += 22;
        _chkLiveVerify = Theme.CreateCheckBox("Verify pixel 3×3 (né ô đã tô, dừng khi lệch map)", 12, y, 332, true);
        card3.Controls.Add(_chkLiveVerify);

        y += 22;
        _chkRandomize = Theme.CreateCheckBox("Ngẫu nhiên nhẹ (tự kẹp theo cỡ chấm)", 12, y, 332, true);
        card3.Controls.Add(_chkRandomize);

        y += 22;
        _chkHumanMode = Theme.CreateCheckBox("Lia chuột cong mượt (Bezier Ease-In-Out)", 12, y, 332, true);
        _chkHumanMode.CheckedChanged += (_, _) => UpdateSpeedHint();
        card3.Controls.Add(_chkHumanMode);

        y += 22;
        _chkMouseFailsafe = Theme.CreateCheckBox("Tự dừng khi bạn giật chuột ra ngoài (Failsafe)", 12, y, 332, true);
        card3.Controls.Add(_chkMouseFailsafe);

        y += 22;
        _chkMiniHud = Theme.CreateCheckBox("Hiện thanh trạng thái nổi khi ẩn app (Mini HUD)", 12, y, 332, true);
        card3.Controls.Add(_chkMiniHud);

        y += 24;
        _lblSpeedHint = Theme.CreateLabel("", 12, y, 332, 18, Theme.AccentGreen, Theme.FontSmall);
        card3.Controls.Add(_lblSpeedHint);

        y += 20;
        var tipBox = Theme.CreateLabel(
            "Mẹo màu: Alt+F2 né màu gần | Shift+F2 +mẫu | Quét 1 màu xong bấm BẮT ĐẦU, hoặc bấm TỰ TÔ ĐA MÀU cho ảnh nhiều chấm li ti.",
            12, y, 332, 44, Theme.TextMuted, Theme.FontSmall);
        card3.Controls.Add(tipBox);
        UpdateSpeedHint();

        _btnAutoMulti = Theme.CreateButton("TỰ TÔ ĐA MÀU (Quét & Pick hết màu trong vùng)", 12, 430, 330, 34, Theme.AccentAmber, Color.FromArgb(20, 17, 11), Theme.FontBodyBold);
        _btnAutoMulti.Click += (_, _) => StartAutoMultiClicking();
        card3.Controls.Add(_btnAutoMulti);

        _btnStart = Theme.CreateButton("BẮT ĐẦU CHẤM (F7)", 12, 470, 210, 42, Theme.AccentGreen, Color.White, Theme.FontSection);
        _btnStart.Click += (_, _) => StartClicking();
        card3.Controls.Add(_btnStart);

        _btnStop = Theme.CreateButton("DỪNG (F8)", 228, 470, 114, 42, Theme.DangerRed, Color.White, Theme.FontSection);
        _btnStop.Enabled = false;
        _btnStop.Click += (_, _) => EmergencyStop();
        card3.Controls.Add(_btnStop);

        _progressBar = new ProgressBar
        {
            Location = new Point(12, 522),
            Size = new Size(330, 18),
            Minimum = 0,
            Maximum = 1000,
            Value = 0,
            Style = ProgressBarStyle.Continuous
        };
        card3.Controls.Add(_progressBar);
        Controls.Add(card3);

        // footer status
        _lblStatus = Theme.CreateLabel("Sẵn sàng!", 16, 652, 716, 24, Theme.AccentGreen, Theme.FontBodyBold);
        Controls.Add(_lblStatus);

        LoadAndApplySettings();
        RefreshCalibrationButton();
    }

    private static Panel CreateSwatch(int x, int y, int w, int h) =>
        new()
        {
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = Color.FromArgb(42, 51, 48),
            BorderStyle = BorderStyle.FixedSingle
        };

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32Native.RegisterHotKey(Handle, HOTKEY_F2, 0, Win32Native.VK_F2);
        Win32Native.RegisterHotKey(Handle, HOTKEY_F8, 0, Win32Native.VK_F8);
        Win32Native.RegisterHotKey(Handle, HOTKEY_SHIFT_F2, MOD_SHIFT, Win32Native.VK_F2);
        Win32Native.RegisterHotKey(Handle, HOTKEY_ALT_F2, MOD_ALT, Win32Native.VK_F2);
        Win32Native.RegisterHotKey(Handle, HOTKEY_F6, 0, Win32Native.VK_F6);
        Win32Native.RegisterHotKey(Handle, HOTKEY_F7, 0, Win32Native.VK_F7);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Win32Native.UnregisterHotKey(Handle, HOTKEY_F2);
        Win32Native.UnregisterHotKey(Handle, HOTKEY_F8);
        Win32Native.UnregisterHotKey(Handle, HOTKEY_SHIFT_F2);
        Win32Native.UnregisterHotKey(Handle, HOTKEY_ALT_F2);
        Win32Native.UnregisterHotKey(Handle, HOTKEY_F6);
        Win32Native.UnregisterHotKey(Handle, HOTKEY_F7);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32Native.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if ((id == HOTKEY_F2 || id == HOTKEY_SHIFT_F2) && !_isClicking && !_isScanning)
            {
                Point2i pos = Win32Native.GetCursorPosPoint();
                RgbColor rgb = ScreenCapture.GrabPixel(pos.X, pos.Y);
                bool append = id == HOTKEY_SHIFT_F2 && _targetColors.Count > 0;
                ApplyPickedColor(rgb, append ? $"Shift+F2 ({pos.X}, {pos.Y})" : $"F2 ({pos.X}, {pos.Y})", append);
            }
            else if (id == HOTKEY_ALT_F2 && !_isClicking && !_isScanning)
            {
                Point2i pos = Win32Native.GetCursorPosPoint();
                RgbColor rgb = ScreenCapture.GrabPixel(pos.X, pos.Y);
                ApplyExcludeColor(rgb, $"Alt+F2 ({pos.X}, {pos.Y})");
            }
            else if (id == HOTKEY_F6 && !_isClicking && !_isScanning)
            {
                BeginInvoke(async () => await StartScanAsync());
            }
            else if (id == HOTKEY_F7 && !_isClicking && !_isScanning)
            {
                BeginInvoke(StartClicking);
            }
            else if (id == HOTKEY_F8 && _isClicking)
            {
                EmergencyStop();
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveCurrentSettings();
        _clickCts?.Cancel();
        CloseMiniHud();
        _previewForm?.Close();
        _scanResult?.Dispose();
        base.OnFormClosing(e);
    }

    private void SetStatus(string text, Color color)
    {
        _lblStatus.Text = text;
        _lblStatus.ForeColor = color;
    }

    private void RefreshCalibrationButton()
    {
        if (WplacePalette.IsCalibrated)
        {
            _btnCalibratePalette.Text = "Đã học màu ✓";
            _btnCalibratePalette.BackColor = Theme.AccentGreen;
            _btnCalibratePalette.ForeColor = Color.White;
        }
        else
        {
            _btnCalibratePalette.Text = "Học 63 màu";
            _btnCalibratePalette.BackColor = Color.FromArgb(24, 110, 128);
            _btnCalibratePalette.ForeColor = Color.White;
        }
    }

    private void OpenPaletteCalibration()
    {
        if (_isScanning || _isClicking) return;

        using var dlg = new PaletteCalibrateForm(
            onAutoCalibrate: async form =>
            {
                Point dlgLoc = form.Location;
                form.Opacity = 0.0;
                form.Location = new Point(-32000, -32000);
                Point savedLoc = HideCompletelyForCapture();
                await Task.Delay(180);
                Win32Native.FlushDwmFrames(2);

                GridRegion? hint = _region;
                PaletteProfile? prof = await Task.Run(() => PaletteCalibrator.DetectAndCalibrateOnScreen(hint));

                RestoreAfterCapture(savedLoc);
                form.Location = dlgLoc;
                form.Opacity = 1.0;
                form.Activate();

                if (prof is not null && WplacePalette.ApplyCalibration(prof))
                {
                    prof.Save();
                    form.RefreshSwatches();
                    RefreshCalibrationButton();
                    SetStatus($"Đã học xong 63 màu ({prof.LayoutLabel}, ΔE₀₀ ≈ {prof.AvgDeltaEFromDefault:0.0}) và lưu palette_data.json!", Theme.AccentGreen);
                }
                else
                {
                    SetStatus("Chưa thấy thanh Paint pixel trên màn hình — hãy mở bảng màu trên Wplace hoặc dùng nút 'Khoanh bảng màu'!", Theme.DangerRed);
                }
            },
            onBoxCalibrate: (form, rows, cols) =>
            {
                Point dlgLoc = form.Location;
                form.Opacity = 0.0;
                form.Location = new Point(-32000, -32000);
                Point savedLoc = HideCompletelyForCapture();
                Win32Native.FlushDwmFrames(2);

                var selector = new RegionSelectorForm(
                    RegionShapeMode.Rectangle,
                    onComplete: box =>
                    {
                        PaletteProfile? prof = PaletteCalibrator.CalibrateFromDraggedBoxOnScreen(box, rows, cols);
                        RestoreAfterCapture(savedLoc);
                        form.Location = dlgLoc;
                        form.Opacity = 1.0;
                        form.Activate();

                        if (prof is not null && WplacePalette.ApplyCalibration(prof))
                        {
                            prof.Save();
                            form.RefreshSwatches();
                            RefreshCalibrationButton();
                            SetStatus($"Đã học 63 màu từ khung {rows}×{cols} (ΔE₀₀ ≈ {prof.AvgDeltaEFromDefault:0.0}) -> palette_data.json!", Theme.AccentGreen);
                        }
                        else
                        {
                            SetStatus("Không đọc được đủ màu từ khung đã khoanh, hãy thử khoanh sát lưới ô màu hơn!", Theme.DangerRed);
                        }
                    },
                    onCancel: msg =>
                    {
                        RestoreAfterCapture(savedLoc);
                        form.Location = dlgLoc;
                        form.Opacity = 1.0;
                        form.Activate();
                        SetStatus(msg, Theme.TextMuted);
                    });
                selector.Show();
            },
            onReset: form =>
            {
                WplacePalette.ResetToDefault();
                PaletteProfile.Delete();
                form.RefreshSwatches();
                RefreshCalibrationButton();
                SetStatus("Đã xóa palette_data.json và khôi phục 63 màu chuẩn sRGB.", Theme.AccentAmber);
            });

        dlg.ShowDialog(this);
    }

    private void OpenPalettePicker()
    {
        if (_isScanning || _isClicking) return;

        RgbColor? cur = _targetColors.Count > 0 ? _targetColors[0] : null;
        using var dlg = new PalettePickerForm(cur, pal =>
        {
            if (_excludeColors.Count > 0 && _targetColors.Count > 0 && _targetColors[0] != pal.Color)
            {
                _excludeColors.Clear();
            }
            _targetColors.Clear();
            _targetColors.Add(pal.Color);
            RefreshColorSwatches();
            RefreshExcludeSwatches();
            SetStatus($"Đã chọn màu bảng Wplace: {pal.Name} ({pal.Color.ToHex()}).", Theme.AccentGreen);
        });
        dlg.ShowDialog(this);
    }

    private void ApplyPickedColor(RgbColor rgb, string source, bool appendSample)
    {
        string snappedInfo = "";
        if (_chkPaletteLock.Checked)
        {
            var (nearest, dE) = WplacePalette.FindNearest(rgb);
            if (dE <= 2.5f)
            {
                rgb = nearest.Color;
                snappedInfo = $" -> {nearest.Name}";
            }
        }

        if (!appendSample || _targetColors.Count == 0)
        {
            if (_excludeColors.Count > 0 && _targetColors.Count > 0 && _targetColors[0] != rgb)
            {
                _excludeColors.Clear();
            }
            _targetColors.Clear();
            _targetColors.Add(rgb);
        }
        else if (_targetColors.Count < 3)
        {
            if (!_targetColors.Contains(rgb))
            {
                _targetColors.Add(rgb);
            }
        }
        else
        {
            _targetColors[2] = rgb;
        }

        RefreshColorSwatches();
        RefreshExcludeSwatches();
        SetStatus($"Đã hút màu {rgb.ToHex()}{snappedInfo} từ {source} (Tổng {_targetColors.Count} mẫu).", Theme.AccentGreen);
    }

    private void ClearExtraSamples()
    {
        if (_targetColors.Count > 1)
        {
            _targetColors.RemoveRange(1, _targetColors.Count - 1);
            RefreshColorSwatches();
            RefreshExcludeSwatches();
            SetStatus("Đã xóa mẫu phụ, giữ lại 1 màu chính.", Theme.TextMuted);
        }
    }

    private void ApplyExcludeColor(RgbColor rgb, string source)
    {
        if (_excludeColors.Count < 3)
        {
            if (!_excludeColors.Contains(rgb))
            {
                _excludeColors.Add(rgb);
            }
        }
        else
        {
            _excludeColors[2] = rgb;
        }

        RefreshExcludeSwatches();
        SetStatus($"Đã thêm màu né {rgb.ToHex()} từ {source} (Tổng {_excludeColors.Count} màu né).", Theme.AccentAmber);
    }

    private void ClearExcludes()
    {
        if (_excludeColors.Count > 0)
        {
            _excludeColors.Clear();
            RefreshExcludeSwatches();
            SetStatus("Đã xóa danh sách màu né.", Theme.TextMuted);
        }
    }

    private void RefreshColorSwatches()
    {
        Color empty = Color.FromArgb(42, 51, 48);
        _colorBox1.BackColor = _targetColors.Count >= 1 ? _targetColors[0].ToDrawingColor() : empty;
        _colorBox2.BackColor = _targetColors.Count >= 2 ? _targetColors[1].ToDrawingColor() : empty;
        _colorBox3.BackColor = _targetColors.Count >= 3 ? _targetColors[2].ToDrawingColor() : empty;

        _btnAddSample.Enabled = _targetColors.Count >= 1 && _targetColors.Count < 3;
        _btnClearSamples.Enabled = _targetColors.Count > 1;

        if (_targetColors.Count == 0)
        {
            _lblColor.Text = "Chưa có màu (Bấm F2 để hút nhanh)";
            _lblColor.ForeColor = Theme.TextMuted;
        }
        else if (_targetColors.Count == 1)
        {
            var c = _targetColors[0];
            _lblColor.Text = WplacePalette.TryFindExact(c, out var pal)
                ? $"{pal.Name} {pal.Color.ToHex()} ({c.R},{c.G},{c.B})"
                : $"{c.ToHex()} ({c.R},{c.G},{c.B})";
            _lblColor.ForeColor = Theme.TextPrimary;
        }
        else
        {
            var c = _targetColors[0];
            _lblColor.Text = WplacePalette.TryFindExact(c, out var pal)
                ? $"{pal.Name} {pal.Color.ToHex()} (+{_targetColors.Count - 1} mẫu phụ)"
                : $"{c.ToHex()} (+{_targetColors.Count - 1} mẫu phụ)";
            _lblColor.ForeColor = Theme.AccentAmber;
        }
    }

    private void RefreshExcludeSwatches()
    {
        Color empty = Color.FromArgb(42, 51, 48);
        _excludeBox1.BackColor = _excludeColors.Count >= 1 ? _excludeColors[0].ToDrawingColor() : empty;
        _excludeBox2.BackColor = _excludeColors.Count >= 2 ? _excludeColors[1].ToDrawingColor() : empty;
        _excludeBox3.BackColor = _excludeColors.Count >= 3 ? _excludeColors[2].ToDrawingColor() : empty;

        _btnAddExclude.Enabled = _excludeColors.Count < 3;
        _btnClearExcludes.Enabled = _excludeColors.Count > 0;

        if (_excludeColors.Count == 0)
        {
            _lblExclude.Text = "Chưa chọn màu né (dùng khi có màu gần giống)";
            _lblExclude.ForeColor = Theme.TextMuted;
        }
        else if (_targetColors.Count > 0)
        {
            float minDe = float.MaxValue;
            foreach (var ex in _excludeColors)
            {
                float d = ColorMath.MinDeltaE(ex, _targetColors);
                if (d < minDe) minDe = d;
            }
            _lblExclude.Text = $"Đang né {_excludeColors.Count} màu (cách mẫu chính ΔE₀₀ ≈ {minDe:0.0})";
            _lblExclude.ForeColor = Theme.AccentAmber;
        }
        else
        {
            _lblExclude.Text = $"Đang né {_excludeColors.Count} màu";
            _lblExclude.ForeColor = Theme.AccentAmber;
        }
    }

    // an cua so hoan toan khoi desktop compositor truoc khi chup man hinh hoac click
    private Point HideCompletelyForCapture()
    {
        _previewForm?.Close();
        _previewForm = null;

        Point saved = Location;
        Opacity = 0.0;
        Location = new Point(-32000, -32000);
        Hide();
        Application.DoEvents();
        Win32Native.FlushDwmFrames(3);
        return saved;
    }

    // khoi phuc lai vi tri va do hien thi cua cua so app
    private void RestoreAfterCapture(Point saved)
    {
        Location = saved;
        Opacity = 1.0;
        if (!Visible)
        {
            Show();
        }
        Activate();
    }

    private void ApplySpeedPreset(int presetIndex)
    {
        if (_loadingSettings) return;

        switch (presetIndex)
        {
            case 0: // human can bang
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 55;
                _numHoldMs.Value = 24;
                break;
            case 1: // human thong tha sieu an toan
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 135;
                _numHoldMs.Value = 38;
                break;
            case 2: // human tu nhien an toan
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 90;
                _numHoldMs.Value = 30;
                break;
            case 3: // human tay nhanh
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 28;
                _numHoldMs.Value = 18;
                break;
            case 4: // classic toc do cao
                _chkHumanMode.Checked = false;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 18;
                _numHoldMs.Value = 12;
                break;
        }
        UpdateSpeedHint();
    }

    private HumanPresetTier GetSelectedHumanTier() => _cboSpeedPreset.SelectedIndex switch
    {
        1 => HumanPresetTier.Relaxed,
        2 => HumanPresetTier.Natural,
        3 => HumanPresetTier.FastHand,
        _ => HumanPresetTier.Balanced
    };

    private void UpdateSpeedHint()
    {
        if (_lblSpeedHint is null) return;
        double delay = (double)_numDelayMs.Value;
        double hold = (double)_numHoldMs.Value;
        if (_chkHumanMode.Checked)
        {
            double glide = GetSelectedHumanTier() switch
            {
                HumanPresetTier.Relaxed => 36.0,
                HumanPresetTier.Natural => 30.0,
                HumanPresetTier.FastHand => 20.0,
                _ => 25.0
            };
            double avgCycle = Math.Max(20.0, delay + hold + glide + 6.0);
            double rate = 1000.0 / avgCycle;
            _lblSpeedHint.Text = $"Ước lượng: ~{rate:0.0} ô/s · Warm-up + Nhịp cụm + Nghỉ chuyển dòng";
            _lblSpeedHint.ForeColor = Theme.AccentGreen;
        }
        else
        {
            double avgCycle = Math.Max(12.0, delay + hold + 7.0);
            double rate = 1000.0 / avgCycle;
            _lblSpeedHint.Text = $"Ước lượng: ~{rate:0.0} ô/s · Classic Turbo (Ít tự nhiên hơn Human)";
            _lblSpeedHint.ForeColor = Theme.AccentAmber;
        }
    }

    private PathMode GetSelectedPathMode() => _cboPathMode.SelectedIndex switch
    {
        0 => PathMode.TileSerpentine,
        1 => PathMode.Serpentine,
        2 => PathMode.NearestNeighbor2Opt,
        3 => PathMode.OrganicBranching,
        _ => PathMode.TileSerpentine
    };

    private ScanOptions BuildScanOptions() => new()
    {
        Tolerance = _sliderTol.Value,
        DotMode = _chkDotMode.Checked,
        MinBlobArea = (int)_numMinArea.Value,
        ManualPitch = _numManualPitch.Value > 0 ? (float)_numManualPitch.Value : null,
        PathMode = GetSelectedPathMode(),
        StrictGridLock = _chkGridLock.Checked,
        ShapeFilter = _chkShapeFilter.Checked,
        PaletteLock = _chkPaletteLock.Checked,
        ExcludeColors = [.. _excludeColors]
    };

    private void StartRegionSelect(RegionShapeMode mode)
    {
        if (_isScanning || _isClicking) return;

        Point savedLoc = HideCompletelyForCapture();
        var selector = new RegionSelectorForm(
            mode,
            onComplete: rect =>
            {
                _region = rect;
                _scanResult?.Dispose();
                _scanResult = null;
                _btnPreview.Enabled = false;
                _btnPreview.BackColor = Theme.SecondaryBtn;
                _btnPreview.ForeColor = Theme.TextPrimary;
                string shapeInfo = rect.HasPolygonMask
                    ? rect.Shape switch
                    {
                        RegionShapeMode.Lasso => $"Khoanh tự do ({rect.PolygonRel!.Length} đỉnh)",
                        RegionShapeMode.Polygon => $"Đa giác ({rect.PolygonRel!.Length} đỉnh)",
                        _ => "Chữ nhật"
                    }
                    : "Chữ nhật";
                _lblRegion.Text = $"{shapeInfo} ({rect.X}, {rect.Y})  •  {rect.Width} × {rect.Height} px";
                _lblRegion.ForeColor = Theme.TextPrimary;
                _lblStats.Text = "Đã đổi vùng. Bấm 'Quét (F6)' hoặc 'Soi màu'.";
                _lblPitch.Text = "";
                RestoreAfterCapture(savedLoc);
                SetStatus($"Đã chọn vùng ({shapeInfo}) thành công.", Theme.AccentGreen);
            },
            onCancel: msg =>
            {
                RestoreAfterCapture(savedLoc);
                SetStatus(msg, Theme.TextMuted);
            });
        selector.Show();
    }

    private void StartColorPickClick(bool appendSample)
    {
        if (_isScanning || _isClicking) return;

        SetStatus("Click chuột trái vào màu mẫu trên màn hình (Chuột phải / ESC để hủy)...", Theme.AccentAmber);
        var picker = new ColorPickerForm(
            onPicked: (rgb, pos) =>
            {
                ApplyPickedColor(rgb, $"Click ({pos.X}, {pos.Y})", appendSample);
                Activate();
            },
            onCancel: () =>
            {
                SetStatus("Đã hủy hút màu.", Theme.TextMuted);
                Activate();
            });
        picker.Show(this);
    }

    private void StartExcludePickClick()
    {
        if (_isScanning || _isClicking) return;

        SetStatus("Click chuột trái vào màu cần NÉ trên màn hình (Chuột phải / ESC để hủy)...", Theme.AccentAmber);
        var picker = new ColorPickerForm(
            onPicked: (rgb, pos) =>
            {
                ApplyExcludeColor(rgb, $"Click ({pos.X}, {pos.Y})");
                Activate();
            },
            onCancel: () =>
            {
                SetStatus("Đã hủy chọn màu né.", Theme.TextMuted);
                Activate();
            });
        picker.Show(this);
    }

    private void LoadAndApplySettings()
    {
        AppSettings s = AppSettings.Load();
        _loadingSettings = true;
        try
        {
            _cboSpeedPreset.SelectedIndex = Math.Clamp(s.SpeedPresetIndex, 0, _cboSpeedPreset.Items.Count - 1);
            _sliderTol.Value = Math.Clamp(s.Tolerance, _sliderTol.Minimum, _sliderTol.Maximum);
            _numMaxClicks.Value = Math.Clamp(s.MaxClicks, _numMaxClicks.Minimum, _numMaxClicks.Maximum);
            _numDelayMs.Value = Math.Clamp(s.DelayMs, _numDelayMs.Minimum, _numDelayMs.Maximum);
            _numHoldMs.Value = Math.Clamp(s.HoldMs, _numHoldMs.Minimum, _numHoldMs.Maximum);
            _numPrepMs.Value = Math.Clamp(s.PrepMs, _numPrepMs.Minimum, _numPrepMs.Maximum);
            _numRescanPasses.Value = Math.Clamp(s.RescanPasses, _numRescanPasses.Minimum, _numRescanPasses.Maximum);
            _chkDotMode.Checked = s.DotMode;
            _chkGridLock.Checked = s.GridLock;
            _chkShapeFilter.Checked = s.ShapeFilter;
            _chkPaletteLock.Checked = s.PaletteLock;
            _numManualPitch.Value = Math.Clamp(s.ManualPitch, _numManualPitch.Minimum, _numManualPitch.Maximum);
            _numMinArea.Value = Math.Clamp(s.MinArea, _numMinArea.Minimum, _numMinArea.Maximum);
            _cboPathMode.SelectedIndex = Math.Clamp(s.PathModeIndex, 0, _cboPathMode.Items.Count - 1);
            _chkAutoHide.Checked = s.AutoHide;
            _chkAutoPickPalette.Checked = s.AutoPickPaletteColor;
            _chkLiveVerify.Checked = s.LiveVerify;
            _chkRandomize.Checked = s.Randomize;
            _chkHumanMode.Checked = s.HumanMode;
            _chkMouseFailsafe.Checked = s.MouseHijackStop;
            _chkMiniHud.Checked = s.ShowMiniHud;
        }
        finally
        {
            _loadingSettings = false;
        }
        UpdateSpeedHint();
    }

    private void SaveCurrentSettings()
    {
        var s = new AppSettings
        {
            SpeedPresetIndex = _cboSpeedPreset.SelectedIndex,
            Tolerance = _sliderTol.Value,
            MaxClicks = (int)_numMaxClicks.Value,
            DelayMs = (int)_numDelayMs.Value,
            HoldMs = (int)_numHoldMs.Value,
            PrepMs = (int)_numPrepMs.Value,
            RescanPasses = (int)_numRescanPasses.Value,
            DotMode = _chkDotMode.Checked,
            GridLock = _chkGridLock.Checked,
            ShapeFilter = _chkShapeFilter.Checked,
            PaletteLock = _chkPaletteLock.Checked,
            ManualPitch = _numManualPitch.Value,
            MinArea = (int)_numMinArea.Value,
            PathModeIndex = _cboPathMode.SelectedIndex,
            AutoHide = _chkAutoHide.Checked,
            AutoPickPaletteColor = _chkAutoPickPalette.Checked,
            LiveVerify = _chkLiveVerify.Checked,
            Randomize = _chkRandomize.Checked,
            HumanMode = _chkHumanMode.Checked,
            MouseHijackStop = _chkMouseFailsafe.Checked,
            ShowMiniHud = _chkMiniHud.Checked
        };
        s.Save();
    }

    private void CloseMiniHud()
    {
        if (_miniHud is null) return;
        try
        {
            _miniHud.Close();
            _miniHud.Dispose();
        }
        catch
        {
            // bo qua loi khi form da bi huy
        }
        _miniHud = null;
    }

    private async Task StartColorBreakdownAsync()
    {
        if (_isScanning || _isClicking) return;
        if (_region is null)
        {
            SetStatus("Hãy khoanh vùng vẽ ở Bước 1 trước!", Theme.DangerRed);
            return;
        }

        _isScanning = true;
        SetControlsEnabled(false);
        SetStatus("Đang soi toàn bộ bảng 63 màu còn sót trong vùng...", Theme.AccentAmber);

        GridRegion reg = _region.Value;
        ScanOptions opts = BuildScanOptions();
        bool autoHide = _chkAutoHide.Checked;
        Point savedLoc = Location;

        List<PaletteBreakdownItem>? items = null;
        long elapsedMs = 0;

        try
        {
            if (autoHide)
            {
                savedLoc = HideCompletelyForCapture();
                await Task.Delay(180);
                Win32Native.FlushDwmFrames(2);
            }

            var sw = Stopwatch.StartNew();
            items = await Task.Run(() => ColorScanner.ScanScreen(reg, opts));
            sw.Stop();
            elapsedMs = sw.ElapsedMilliseconds;
        }
        catch (Exception ex)
        {
            SetStatus("Lỗi khi soi màu: " + ex.Message, Theme.DangerRed);
        }
        finally
        {
            if (autoHide)
            {
                RestoreAfterCapture(savedLoc);
            }
            _isScanning = false;
            SetControlsEnabled(true);
        }

        if (items is null) return;

        PaletteColor? picked = null;
        SetStatus($"Soi xong {items.Count} màu còn sót trong {elapsedMs} ms.", Theme.AccentGreen);

        using (var dlg = new ColorBreakdownForm(items, elapsedMs, pal => picked = pal))
        {
            dlg.ShowDialog(this);
        }

        if (picked is PaletteColor chosen)
        {
            _excludeColors.Clear();
            _targetColors.Clear();
            _targetColors.Add(chosen.Color);
            RefreshColorSwatches();
            RefreshExcludeSwatches();
            SetStatus($"Đã chọn {chosen.Name} ({chosen.Color.ToHex()}), đang quét lưới...", Theme.AccentGreen);
            await StartScanAsync();
        }
    }

    private async Task StartScanAsync()
    {
        if (_isScanning || _isClicking) return;
        if (_region is null)
        {
            SetStatus("Hãy khoanh vùng vẽ ở Bước 1 trước!", Theme.DangerRed);
            return;
        }
        if (_targetColors.Count == 0)
        {
            SetStatus("Hãy hút màu mẫu (Click hoặc F2) ở Bước 1 trước!", Theme.DangerRed);
            return;
        }

        SaveCurrentSettings();
        _isScanning = true;
        SetControlsEnabled(false);
        SetStatus("Đang chụp màn hình và phân tích lưới...", Theme.AccentAmber);

        GridRegion reg = _region.Value;
        RgbColor[] colors = [.. _targetColors];
        ScanOptions opts = BuildScanOptions();
        bool autoHide = _chkAutoHide.Checked;

        Point savedLoc = Location;
        try
        {
            if (autoHide)
            {
                savedLoc = HideCompletelyForCapture();
                await Task.Delay(180);
                Win32Native.FlushDwmFrames(2);
            }

            ScanResult res = await Task.Run(() =>
                GridAnalyzer.AnalyzeScreen(reg, colors, opts));

            _scanResult?.Dispose();
            _scanResult = res;
            _btnPreview.Enabled = true;
            _btnPreview.BackColor = Theme.AccentAmber;
            _btnPreview.ForeColor = Color.FromArgb(20, 17, 11);

            _lblStats.Text = $"Cần tô: {res.NeedRel.Count} / ~{res.TotalEstimated} ô ({res.NeedPercent:0.0}%) | Đã tô: {res.SkippedRel.Count}";
            _lblStats.ForeColor = res.NeedRel.Count > 0 ? Theme.TextPrimary : Theme.AccentAmber;
            string lockStr = res.GridLocked ? $"Khóa lưới {res.LatticeCoherence * 100:0}%" : "Chưa khóa lưới";
            _lblPitch.Text = $"Chấm: ~{res.DotSize:0.0}px | Ô: ~{res.Pitch:0.00}px | {lockStr} | Lọc nhiễu: {res.FilteredNoiseCount}";

            if (res.NeedRel.Count > 0)
            {
                SetStatus($"Quét xong! Sẵn sàng chấm {res.NeedRel.Count} ô (đã lọc {res.FilteredNoiseCount} nhiễu).", Theme.AccentGreen);
            }
            else
            {
                SetStatus("Không tìm thấy ô nào cần tô với độ lệch màu hiện tại.", Theme.AccentAmber);
            }
        }
        catch (Exception ex)
        {
            SetStatus("Lỗi khi quét: " + ex.Message, Theme.DangerRed);
        }
        finally
        {
            if (autoHide)
            {
                RestoreAfterCapture(savedLoc);
            }
            _isScanning = false;
            SetControlsEnabled(true);
        }
    }

    private void OpenPreview()
    {
        if (_scanResult is null) return;
        _previewForm?.Close();
        _previewForm = new PreviewForm(_scanResult);
        _previewForm.Show(this);
    }

    private ClickConfig BuildClickConfig() => new()
    {
        MaxClicks = (int)_numMaxClicks.Value,
        DelayMs = (int)_numDelayMs.Value,
        HoldMs = (int)_numHoldMs.Value,
        PreClickSettleMs = 6,
        PrepDelayMs = (int)_numPrepMs.Value,
        AutoHideWindow = _chkAutoHide.Checked,
        LiveVerify = _chkLiveVerify.Checked,
        RandomizeClassic = _chkRandomize.Checked,
        HumanMode = _chkHumanMode.Checked,
        HumanTier = GetSelectedHumanTier(),
        AutoRescanPasses = (int)_numRescanPasses.Value,
        PathMode = GetSelectedPathMode(),
        MouseHijackStop = _chkMouseFailsafe.Checked,
        AutoPickPaletteColor = _chkAutoPickPalette.Checked
    };

    private T WrapHudCapture<T>(Func<T> fn)
    {
        if (!IsDisposed && _miniHud is not null)
        {
            try
            {
                Invoke(() => _miniHud?.Hide());
            }
            catch
            {
                // bo qua neu cua so da dong
            }
        }
        Win32Native.FlushDwmFrames(2);
        try
        {
            return fn();
        }
        finally
        {
            if (!IsDisposed && _miniHud is not null)
            {
                BeginInvoke(() =>
                {
                    if (_isClicking && !IsDisposed)
                    {
                        _miniHud?.ShowNoActivate();
                    }
                });
            }
        }
    }

    private async void StartClicking()
    {
        if (_isClicking || _isScanning) return;
        if (_scanResult is null || _scanResult.NeedAbs.Count == 0)
        {
            SetStatus("Chưa có ô nào để chấm. Hãy bấm 'Quét (F6)' hoặc 'Tự tô đa màu'!", Theme.DangerRed);
            return;
        }

        SaveCurrentSettings();
        ClickConfig cfg = BuildClickConfig();
        GridRegion reg = _scanResult.Region;
        RgbColor[] colors = _scanResult.TargetColors.Count > 0
            ? [.. _scanResult.TargetColors]
            : [_scanResult.TargetColor];
        ScanOptions scanOpts = BuildScanOptions();
        ScanOptions rescanOpts = scanOpts.ManualPitch is null && _scanResult.GridLocked && _scanResult.Pitch >= 4f
            ? new ScanOptions
            {
                Tolerance = scanOpts.Tolerance,
                DotMode = scanOpts.DotMode,
                MinBlobArea = scanOpts.MinBlobArea,
                ManualPitch = _scanResult.Pitch,
                PathMode = scanOpts.PathMode,
                StrictGridLock = scanOpts.StrictGridLock,
                ShapeFilter = scanOpts.ShapeFilter,
                PaletteLock = scanOpts.PaletteLock,
                ExcludeColors = _scanResult.ExcludeColors
            }
            : scanOpts;

        int totalScanned = _scanResult.NeedAbs.Count;
        await RunManagedSessionAsync(
            reg,
            cfg,
            "Chuẩn bị chấm... (ESC / F8 dừng)",
            (onProgress, onFinished) => ClickEngine.RunAsync(
                _scanResult,
                cfg,
                _profile,
                _clickCts!.Token,
                onProgress,
                onFinished,
                rescanFn: () => WrapHudCapture(() => GridAnalyzer.AnalyzeScreen(reg, colors, rescanOpts))),
            fin =>
            {
                if (cfg.MaxClicks > 0 && fin.Total < totalScanned)
                {
                    _progressBar.Value = 1000;
                    SetStatus($"Đã dừng theo Giới hạn click ({fin.Done}/{totalScanned} ô) — đặt Giới hạn về 0 để tô hết!", Theme.AccentAmber);
                }
                else
                {
                    _progressBar.Value = 1000;
                    string tail = fin.Reason ?? $"Hoàn tất! Đã xử lý {fin.Done}/{fin.Total} ô (Bỏ qua live: {fin.SkippedLive}).";
                    SetStatus(tail, Theme.AccentGreen);
                }
            });
    }

    private async void StartAutoMultiClicking()
    {
        if (_isClicking || _isScanning) return;
        if (_region is null)
        {
            SetStatus("Hãy khoanh vùng vẽ ở Bước 1 trước!", Theme.DangerRed);
            return;
        }

        SaveCurrentSettings();
        ClickConfig cfg = BuildClickConfig();
        GridRegion reg = _region.Value;
        ScanOptions scanOpts = BuildScanOptions();

        await RunManagedSessionAsync(
            reg,
            cfg,
            "Chuẩn bị quét & tô đa màu... (F8 dừng)",
            (onProgress, onFinished) => ClickEngine.RunMultiColorAsync(
                reg,
                scanOpts,
                cfg,
                _profile,
                _clickCts!.Token,
                onProgress,
                onFinished,
                captureTasksFn: passOpts => WrapHudCapture(() => ColorScanner.ScanTasksOnScreen(reg, passOpts))),
            fin =>
            {
                _progressBar.Value = 1000;
                string tail = fin.Reason ?? $"Hoàn tất đa màu! Đã xử lý {fin.Done}/{fin.Total} ô.";
                SetStatus(tail, Theme.AccentGreen);
            });
    }

    private async Task RunManagedSessionAsync(
        GridRegion reg,
        ClickConfig cfg,
        string initialHudText,
        Func<Action<ClickProgressInfo>, Action<ClickFinishedInfo>, Task> startEngineFn,
        Action<ClickFinishedInfo> onSuccessFinish)
    {
        _isClicking = true;
        _clickCts = new CancellationTokenSource();
        _progressBar.Value = 0;
        SetControlsEnabled(false);
        _btnStop.Enabled = true;

        Point savedLoc = Location;
        CloseMiniHud();
        if (cfg.AutoHideWindow)
        {
            savedLoc = HideCompletelyForCapture();
            if (_chkMiniHud.Checked)
            {
                _miniHud = new MiniHudForm();
                _miniHud.PositionAvoidRegion(reg);
                _miniHud.UpdateText(initialHudText, Theme.AccentAmber);
                _miniHud.ShowNoActivate();
            }
        }

        Stopwatch? rateSw = null;

        await startEngineFn(
            info =>
            {
                if (IsDisposed) return;
                BeginInvoke(() =>
                {
                    if (info.Done > 0 && rateSw is null)
                    {
                        rateSw = Stopwatch.StartNew();
                    }

                    _progressBar.Value = Math.Clamp((int)Math.Round(info.Progress * 1000.0), 0, 1000);
                    string msg = info.StatusMessage
                        ?? $"Đang chấm: {info.Done}/{info.Total} (Bỏ qua live: {info.SkippedLive}) — ESC / F8 để dừng";
                    SetStatus(msg, Theme.AccentAmber);

                    if (_miniHud is not null && !_miniHud.IsDisposed)
                    {
                        string speedStr = rateSw is not null && rateSw.Elapsed.TotalSeconds >= 0.4
                            ? $" · ~{info.Done / rateSw.Elapsed.TotalSeconds:0.0} ô/s"
                            : "";
                        string hudText = info.StatusMessage is not null
                            ? info.StatusMessage
                            : $"● Đang chấm {info.Done}/{info.Total}{speedStr} · F8 dừng";
                        _miniHud.UpdateText(hudText, Theme.AccentAmber);
                    }
                });
            },
            fin =>
            {
                if (IsDisposed) return;
                BeginInvoke(() =>
                {
                    CloseMiniHud();
                    _isClicking = false;
                    _btnStop.Enabled = false;
                    SetControlsEnabled(true);

                    if (cfg.AutoHideWindow)
                    {
                        RestoreAfterCapture(savedLoc);
                    }

                    if (fin.Aborted)
                    {
                        SetStatus($"{fin.Reason ?? "Đã dừng"} ({fin.Done}/{fin.Total} ô)", Theme.DangerRed);
                    }
                    else
                    {
                        onSuccessFinish(fin);
                    }
                });
            });
    }

    private void EmergencyStop()
    {
        if (!_isClicking) return;
        _clickCts?.Cancel();
        SetStatus("Đang dừng khẩn cấp...", Theme.DangerRed);
    }

    private void SetControlsEnabled(bool enabled)
    {
        _btnRegionRect.Enabled = enabled;
        _btnRegionLasso.Enabled = enabled;
        _btnRegionPoly.Enabled = enabled;
        _btnPick.Enabled = enabled;
        _btnPalette.Enabled = enabled;
        _btnAddSample.Enabled = enabled && _targetColors.Count >= 1 && _targetColors.Count < 3;
        _btnClearSamples.Enabled = enabled && _targetColors.Count > 1;
        _btnAddExclude.Enabled = enabled && _excludeColors.Count < 3;
        _btnClearExcludes.Enabled = enabled && _excludeColors.Count > 0;
        _btnCalibratePalette.Enabled = enabled;
        _sliderTol.Enabled = enabled;
        _chkDotMode.Enabled = enabled;
        _chkGridLock.Enabled = enabled;
        _chkShapeFilter.Enabled = enabled;
        _chkPaletteLock.Enabled = enabled;
        _numManualPitch.Enabled = enabled;
        _numMinArea.Enabled = enabled;
        _cboPathMode.Enabled = enabled;
        _btnScan.Enabled = enabled;
        _btnBreakdown.Enabled = enabled;
        _btnPreview.Enabled = enabled && _scanResult is not null;
        _cboSpeedPreset.Enabled = enabled;
        _numMaxClicks.Enabled = enabled;
        _numDelayMs.Enabled = enabled;
        _numHoldMs.Enabled = enabled;
        _numPrepMs.Enabled = enabled;
        _numRescanPasses.Enabled = enabled;
        _chkAutoHide.Enabled = enabled;
        _chkAutoPickPalette.Enabled = enabled;
        _chkLiveVerify.Enabled = enabled;
        _chkRandomize.Enabled = enabled;
        _chkHumanMode.Enabled = enabled;
        _chkMouseFailsafe.Enabled = enabled;
        _chkMiniHud.Enabled = enabled;
        _btnAutoMulti.Enabled = enabled;
        _btnStart.Enabled = enabled;
    }
}
