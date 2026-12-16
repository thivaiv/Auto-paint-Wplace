using System.Diagnostics;
using System.Drawing;
using WplacePainter.Core;

namespace WplacePainter.UI;

// cua so chinh cua ung dung wplace painter (giao dien kanagawa wave + linh vat pokobe)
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

    private const int FormClientWidth = 584;
    private const int CardWidth = 552;
    private const int CollapsedClientHeight = 652;
    private const int ExpandedClientHeight = 880;

    private GridRegion? _region;
    private RegionShapeMode? _selectedShapeMode;
    private readonly List<RgbColor> _targetColors = [];
    private readonly List<RgbColor> _excludeColors = [];
    private ScanResult? _scanResult;
    private readonly RhythmProfile _profile;
    private CancellationTokenSource? _clickCts;
    private bool _isScanning;
    private bool _isClicking;
    private bool _loadingSettings;
    private bool _advancedExpanded;
    private bool _isMultiColorMode;
    private bool _singleAutoPickSaved = true;
    private int _activeAdvTab;

    private readonly ToolTip _toolTip = new()
    {
        AutoPopDelay = 7000,
        InitialDelay = 350,
        ReshowDelay = 150
    };

    // header & hieu chuan bang mau
    private readonly Button _btnCalibratePalette;

    // switch menu chon che do to don / da mau
    private readonly Button _btnModeSingle;
    private readonly Button _btnModeMulti;

    // buoc 1: khoanh vung ve
    private readonly StepBadge _badgeStep1;
    private readonly DarkButton _btnRegionRect;
    private readonly DarkButton _btnRegionLasso;
    private readonly DarkButton _btnRegionPoly;
    private readonly Label _lblRegion;

    // buoc 2: container 1 mau vs huong dan da mau
    private readonly RoundedPanel _pnlStep2Single;
    private readonly RoundedPanel _pnlStep2Multi;
    private readonly StepBadge _badgeStep2;
    private readonly Panel _colorBox1;
    private readonly Label _lblColor;
    private readonly DarkButton _btnPick;
    private readonly DarkButton _btnPalette;
    private readonly DarkButton _btnBreakdown;
    private readonly DarkButton _btnBreakdownMulti;
    private readonly DarkButton _btnScan;
    private readonly DarkButton _btnPreview;
    private readonly Label _lblStats;

    // buoc 3 (hoac 2 o da mau): toc do, lo trinh & bat dau
    private readonly StepBadge _badgeStep3;
    private readonly Label _lblSpeedHint;
    private readonly ComboBox _cboSpeedPreset;
    private readonly ComboBox _cboPathMode;
    private readonly CheckBox _chkAutoPickPalette;
    private readonly CheckBox _chkLowSpecSafe;
    private readonly DarkButton _btnStart;
    private readonly DarkButton _btnStop;
    private readonly SlimProgressBar _progressBar;

    // muc advanced dong/mo gon gang
    private readonly RoundedPanel _advHeaderPanel;
    private readonly DarkButton _btnToggleAdvanced;
    private readonly Label _lblAdvSummary;
    private readonly RoundedPanel _pnlAdvanced;
    private readonly DarkButton _btnAdvTabColor;
    private readonly DarkButton _btnAdvTabGrid;
    private readonly DarkButton _btnAdvTabClick;
    private readonly DarkButton _btnResetDefaults;
    private readonly Panel _advTabColor;
    private readonly Panel _advTabGrid;
    private readonly Panel _advTabClick;

    // controls trong tab 1: mau & mau phu
    private readonly Label _lblTol;
    private readonly TrackBar _sliderTol;
    private readonly Button _btnAddSample;
    private readonly Button _btnClearSamples;
    private readonly Panel _colorBox2;
    private readonly Panel _colorBox3;
    private readonly Button _btnAddExclude;
    private readonly Button _btnClearExcludes;
    private readonly Panel _excludeBox1;
    private readonly Panel _excludeBox2;
    private readonly Panel _excludeBox3;
    private readonly Label _lblExclude;
    private readonly CheckBox _chkPaletteLock;

    // controls trong tab 2: luoi & loc nhieu
    private readonly CheckBox _chkDotMode;
    private readonly CheckBox _chkGridLock;
    private readonly CheckBox _chkShapeFilter;
    private readonly NumericUpDown _numManualPitch;
    private readonly NumericUpDown _numMinArea;

    // controls trong tab 3: cham & an toan
    private readonly NumericUpDown _numMaxClicks;
    private readonly NumericUpDown _numDelayMs;
    private readonly NumericUpDown _numHoldMs;
    private readonly NumericUpDown _numPrepMs;
    private readonly NumericUpDown _numRescanPasses;
    private readonly CheckBox _chkLiveVerify;
    private readonly CheckBox _chkAutoHide;
    private readonly CheckBox _chkMiniHud;
    private readonly CheckBox _chkHumanMode;
    private readonly CheckBox _chkRandomize;
    private readonly CheckBox _chkMouseFailsafe;

    // footer trang thai
    private readonly Label _lblStatus;

    private PreviewForm? _previewForm;
    private MiniHudForm? _miniHud;

    public MainForm()
    {
        _profile = RhythmProfile.Load();
        WplacePalette.LoadCalibrationFromDisk();

        Text = "Wplace Painter — Kanagawa Wave Edition";
        ClientSize = new Size(FormClientWidth, CollapsedClientHeight);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.BgDeep;
        ForeColor = Theme.TextPrimary;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        // 0. header voi linh vat pokobe ngoi mep duoi + badge kanagawa
        RoundedPanel header = Theme.CreateRoundedCard(16, 12, CardWidth, 64, radius: 12, bg: Theme.CardBg, border: Theme.CardBorder);

        var avatarBox = new AvatarPeekBox(Theme.LoadPokobeAvatar())
        {
            Location = new Point(12, 17),
            Size = new Size(80, 45)
        };
        header.Controls.Add(avatarBox);

        header.Controls.Add(Theme.CreateLabel("WPLACE PAINTER", 98, 11, 152, 22, Theme.TextPrimary, Theme.FontTitle));

        RoundedPanel verBadge = Theme.CreateRoundedCard(254, 12, 108, 20, radius: 6, bg: Theme.CardBgSubtle, border: Theme.CardBorder);
        Label verLbl = Theme.CreateLabel("Kanagawa · C#", 0, 0, 108, 20, Theme.AccentTeal, Theme.FontSmallBold);
        verLbl.TextAlign = ContentAlignment.MiddleCenter;
        verBadge.Controls.Add(verLbl);
        header.Controls.Add(verBadge);

        Label quickGuide = Theme.CreateLabel(
            "Mở Paint trên Wplace trước khi chạy · F8 / ESC dừng ngay",
            98, 36, 326, 18, Theme.TextMuted, Theme.FontSmall);
        quickGuide.AutoEllipsis = true;
        header.Controls.Add(quickGuide);

        _btnCalibratePalette = Theme.CreateButton(
            "Học 63 màu", 432, 16, 108, 32,
            Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontBodyBold, Theme.AccentTeal);
        _btnCalibratePalette.Click += (_, _) => OpenPaletteCalibration();
        _toolTip.SetToolTip(_btnCalibratePalette, "Học lại bảng 63 màu thực tế trên màn hình máy này (dùng khi máy khác bị lệch màu / Night Light).");
        header.Controls.Add(_btnCalibratePalette);
        Controls.Add(header);

        // 0.5 switch menu che do to (dong tam: outer r=10, padding=4, inner r=6)
        RoundedPanel modeBar = Theme.CreateRoundedCard(16, 86, CardWidth, 40, radius: 10, bg: Theme.CardBgSubtle, border: Theme.CardBorder);
        _btnModeSingle = Theme.CreateButton("Chế độ 1: Tô 1 màu (Chuẩn xác)", 4, 4, 270, 32, Theme.AccentPrimary, Theme.TextOnAccent, Theme.FontBodyBold);
        _btnModeSingle.Click += (_, _) => SetPaintMode(multiColor: false);
        _toolTip.SetToolTip(_btnModeSingle, "Phù hợp mảng vừa/lớn hoặc cần chọn kỹ 1 màu và xem trước lưới trước khi tô.");
        modeBar.Controls.Add(_btnModeSingle);

        _btnModeMulti = Theme.CreateButton("Chế độ 2: Tự tô đa màu (Tự động)", 278, 4, 270, 32, Theme.CardBgSubtle, Theme.TextMuted, Theme.FontBodyBold);
        _btnModeMulti.Click += (_, _) => SetPaintMode(multiColor: true);
        _toolTip.SetToolTip(_btnModeMulti, "Phù hợp nhiều chấm nhỏ khác màu: app tự soi hết màu trong vùng, tự pick trên bảng Paint và tô toàn bộ.");
        modeBar.Controls.Add(_btnModeMulti);
        Controls.Add(modeBar);

        // 1. buoc 1: khoanh vung can to (3 nut bang nhau, neutral bordered)
        RoundedPanel card1 = Theme.CreateRoundedCard(16, 136, CardWidth, 84, radius: 12);
        _badgeStep1 = Theme.CreateStepBadge(12, 10, 22, "1", Theme.AccentPrimary, Theme.TextOnAccent);
        card1.Controls.Add(_badgeStep1);
        card1.Controls.Add(Theme.CreateLabel("Khoanh vùng cần tô", 40, 10, 154, 22, Theme.TextPrimary, Theme.FontSection));

        _lblRegion = Theme.CreateLabel("Chưa chọn vùng màn hình", 196, 12, 344, 18, Theme.TextMuted, Theme.FontSmall);
        _lblRegion.TextAlign = ContentAlignment.MiddleRight;
        _lblRegion.AutoEllipsis = true;
        card1.Controls.Add(_lblRegion);

        _btnRegionRect = (DarkButton)Theme.CreateButton(
            "Chữ nhật (Chuẩn)", 12, 41, 171, 32,
            Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontBodyBold, Theme.AccentPrimary);
        _btnRegionRect.Click += (_, _) => StartRegionSelect(RegionShapeMode.Rectangle);
        _toolTip.SetToolTip(_btnRegionRect, "Kéo hình chữ nhật quanh vùng bản đồ cần tô (chuẩn và nhanh nhất).");
        card1.Controls.Add(_btnRegionRect);

        _btnRegionLasso = (DarkButton)Theme.CreateButton(
            "Khoanh tự do", 190, 41, 171, 32,
            Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontBodyBold, Theme.CardBorder);
        _btnRegionLasso.Click += (_, _) => StartRegionSelect(RegionShapeMode.Lasso);
        _toolTip.SetToolTip(_btnRegionLasso, "Vẽ đường khoanh tự do theo mép vùng cần tô.");
        card1.Controls.Add(_btnRegionLasso);

        _btnRegionPoly = (DarkButton)Theme.CreateButton(
            "Đa giác", 368, 41, 171, 32,
            Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontBodyBold, Theme.CardBorder);
        _btnRegionPoly.Click += (_, _) => StartRegionSelect(RegionShapeMode.Polygon);
        _toolTip.SetToolTip(_btnRegionPoly, "Click từng đỉnh để tạo vùng đa giác, double-click hoặc click về điểm đầu để chốt.");
        card1.Controls.Add(_btnRegionPoly);
        Controls.Add(card1);

        // 2a. buoc 2 (che do 1 mau)
        _pnlStep2Single = Theme.CreateRoundedCard(16, 230, CardWidth, 132, radius: 12);
        _badgeStep2 = Theme.CreateStepBadge(12, 10, 22, "2", Theme.AccentPrimary, Theme.TextOnAccent);
        _pnlStep2Single.Controls.Add(_badgeStep2);
        _pnlStep2Single.Controls.Add(Theme.CreateLabel("Chọn màu & Quét ô", 40, 10, 156, 22, Theme.TextPrimary, Theme.FontSection));

        Label singleHint = Theme.CreateLabel("Chọn màu xong bấm Quét (F6) trước khi tô", 200, 12, 340, 18, Theme.AccentTeal, Theme.FontSmall);
        singleHint.TextAlign = ContentAlignment.MiddleRight;
        singleHint.AutoEllipsis = true;
        _pnlStep2Single.Controls.Add(singleHint);

        _colorBox1 = CreateSwatch(12, 39, 32, 32);
        _pnlStep2Single.Controls.Add(_colorBox1);

        _lblColor = Theme.CreateLabel("Chưa chọn màu (Bấm F2)", 52, 41, 208, 28, Theme.TextMuted, Theme.FontBody);
        _lblColor.TextAlign = ContentAlignment.MiddleLeft;
        _lblColor.AutoEllipsis = true;
        _pnlStep2Single.Controls.Add(_lblColor);

        // 3 nut chon mau cung kich co 86x32, neutral bordered
        _btnPick = (DarkButton)Theme.CreateButton(
            "Hút (F2)", 266, 39, 86, 32,
            Theme.SecondaryBtn, Theme.AccentAmber, Theme.FontBodyBold, Theme.AccentAmber);
        _btnPick.Click += (_, _) => StartColorPickClick(appendSample: false);
        _toolTip.SetToolTip(_btnPick, "Click chọn màu mục tiêu trên màn hình (hoặc trỏ chuột vào màu rồi bấm phím F2).");
        _pnlStep2Single.Controls.Add(_btnPick);

        _btnPalette = (DarkButton)Theme.CreateButton(
            "63 màu", 360, 39, 86, 32,
            Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontBodyBold, Theme.CardBorder);
        _btnPalette.Click += (_, _) => OpenPalettePicker();
        _toolTip.SetToolTip(_btnPalette, "Mở bảng chọn nhanh trong 63 màu chuẩn của Wplace.");
        _pnlStep2Single.Controls.Add(_btnPalette);

        _btnBreakdown = (DarkButton)Theme.CreateButton(
            "Soi màu", 454, 39, 86, 32,
            Theme.SecondaryBtn, Theme.AccentTeal, Theme.FontBodyBold, Theme.AccentTeal);
        _btnBreakdown.Click += async (_, _) => await StartColorBreakdownAsync();
        _toolTip.SetToolTip(_btnBreakdown, "Liệt kê toàn bộ các màu còn ô chưa tô trong vùng để chọn nhanh.");
        _pnlStep2Single.Controls.Add(_btnBreakdown);

        // 2 nut quet & xem truoc cung kich co 260x32
        _btnScan = (DarkButton)Theme.CreateButton(
            "Quét ô cần tô (F6)", 12, 77, 260, 32,
            Theme.SecondaryBtn, Theme.AccentPrimary, Theme.FontBodyBold, Theme.AccentPrimary);
        _btnScan.Click += async (_, _) => await StartScanAsync();
        _toolTip.SetToolTip(_btnScan, "Quét và đếm số ô cần tô cho màu đang chọn trong vùng đã khoanh.");
        _pnlStep2Single.Controls.Add(_btnScan);

        _btnPreview = (DarkButton)Theme.CreateButton(
            "Xem trước", 280, 77, 260, 32,
            Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontBodyBold, Theme.CardBorder);
        _btnPreview.Enabled = false;
        _btnPreview.Click += (_, _) => OpenPreview();
        _toolTip.SetToolTip(_btnPreview, "Mở ảnh phóng to kiểm tra lại các ô được đánh dấu sẽ tô.");
        _pnlStep2Single.Controls.Add(_btnPreview);

        _lblStats = Theme.CreateLabel("Chưa quét dữ liệu.", 12, 112, 528, 16, Theme.TextMuted, Theme.FontSmall);
        _lblStats.AutoEllipsis = true;
        _pnlStep2Single.Controls.Add(_lblStats);
        Controls.Add(_pnlStep2Single);

        // 2b. buoc 2 (che do tu to da mau)
        _pnlStep2Multi = Theme.CreateRoundedCard(16, 230, CardWidth, 132, radius: 12);
        _pnlStep2Multi.Visible = false;
        StepBadge multiGuideBadge = Theme.CreateStepBadge(12, 10, 22, "i", Theme.AccentAmber, Theme.TextOnAccent);
        _pnlStep2Multi.Controls.Add(multiGuideBadge);
        _pnlStep2Multi.Controls.Add(Theme.CreateLabel("Tự tô đa màu chỉ cần 2 bước (Không cần hút/quét tay)", 40, 10, 500, 22, Theme.AccentAmber, Theme.FontSection));

        RoundedPanel multiGuideBox = Theme.CreateRoundedCard(12, 38, 528, 50, radius: 8, bg: Theme.CardBgSubtle, border: Theme.CardBorder);
        multiGuideBox.Controls.Add(Theme.CreateLabel("• Bước 1: Khoanh vùng vẽ ở khung trên & mở sẵn bảng màu Paint trên web Wplace.", 10, 6, 508, 18, Theme.TextPrimary, Theme.FontSmall));
        multiGuideBox.Controls.Add(Theme.CreateLabel("• Bước 2: Bấm BẮT ĐẦU bên dưới — app tự tắt dấu đã tô, quét & pick toàn bộ màu!", 10, 26, 508, 18, Theme.TextPrimary, Theme.FontSmall));
        _pnlStep2Multi.Controls.Add(multiGuideBox);

        _btnBreakdownMulti = (DarkButton)Theme.CreateButton(
            "Soi danh sách màu còn sót trong vùng", 12, 94, 260, 30,
            Theme.SecondaryBtn, Theme.AccentTeal, Theme.FontBodyBold, Theme.AccentTeal);
        _btnBreakdownMulti.Click += async (_, _) => await StartColorBreakdownAsync();
        _toolTip.SetToolTip(_btnBreakdownMulti, "Xem trước vùng đã khoanh còn những màu nào chưa tô.");
        _pnlStep2Multi.Controls.Add(_btnBreakdownMulti);

        Label multiTip = Theme.CreateLabel("Xem trước ds màu còn sót (ko bắt buộc)", 280, 99, 260, 20, Theme.TextMuted, Theme.FontSmall);
        multiTip.AutoEllipsis = true;
        _pnlStep2Multi.Controls.Add(multiTip);
        Controls.Add(_pnlStep2Multi);

        // 3. buoc 3 (hoac 2): toc do, lo trinh & 1 primary cta duy nhat
        RoundedPanel card3 = Theme.CreateRoundedCard(16, 372, CardWidth, 200, radius: 12);
        _badgeStep3 = Theme.CreateStepBadge(12, 10, 22, "3", Theme.SecondaryBtn, Theme.TextPrimary);
        card3.Controls.Add(_badgeStep3);
        card3.Controls.Add(Theme.CreateLabel("Tốc độ, Lộ trình & Bắt đầu", 40, 10, 204, 22, Theme.TextPrimary, Theme.FontSection));

        _lblSpeedHint = Theme.CreateLabel("", 248, 12, 292, 18, Theme.AccentGreen, Theme.FontSmall);
        _lblSpeedHint.TextAlign = ContentAlignment.MiddleRight;
        _lblSpeedHint.AutoEllipsis = true;
        card3.Controls.Add(_lblSpeedHint);

        card3.Controls.Add(Theme.CreateLabel("Tốc độ:", 12, 42, 62, 20, Theme.TextMuted, Theme.FontBody));
        _cboSpeedPreset = Theme.CreateComboBox(78, 39, 462, [
            "Human — Cân bằng (~9–11 ô/s · Khuyên dùng)",
            "Human — Thong thả (~4–5 ô/s · Siêu an toàn)",
            "Human — Tự nhiên (~6–7 ô/s · An toàn)",
            "Human — Tay nhanh (~14–16 ô/s · Lướt mượt)",
            "Classic — Tốc độ cao (~25–28 ô/s · Turbo)"
        ]);
        _cboSpeedPreset.SelectedIndexChanged += (_, _) =>
        {
            ApplySpeedPreset(_cboSpeedPreset.SelectedIndex);
            UpdateAdvancedSummary();
        };
        card3.Controls.Add(_cboSpeedPreset);

        card3.Controls.Add(Theme.CreateLabel("Lộ trình:", 12, 72, 62, 20, Theme.TextMuted, Theme.FontBody));
        _cboPathMode = Theme.CreateComboBox(78, 69, 462, [
            "Zic-zac theo cụm (Vùng rộng - Khuyên dùng)",
            "Zic-zac toàn hàng (Serpentine)",
            "Gần nhất + 2-opt (Gỡ chéo)",
            "Nhánh liền kề tự nhiên (Branch + Tô bù)"
        ], Theme.FontSmall);
        card3.Controls.Add(_cboPathMode);

        _chkAutoPickPalette = Theme.CreateCheckBox("Tự pick màu trong menu Paint", 12, 101, 244, true, Theme.FontSmall);
        _chkAutoPickPalette.CheckedChanged += (_, _) => UpdateAdvancedSummary();
        _toolTip.SetToolTip(_chkAutoPickPalette, "Tự nhấn ô trong suốt rồi chọn đúng màu trên bảng Paint trc khi tô.");
        card3.Controls.Add(_chkAutoPickPalette);

        _chkLowSpecSafe = Theme.CreateCheckBox("Chống kéo lệch map (Laptop yếu)", 264, 101, 276, false, Theme.FontSmall);
        _chkLowSpecSafe.CheckedChanged += (_, _) =>
        {
            UpdateSpeedHint();
            UpdateAdvancedSummary();
        };
        _toolTip.SetToolTip(_chkLowSpecSafe, "Bật nếu chạy tốc độ nhanh trên laptop cấu hình yếu mà trình duyệt hay bị hiểu nhầm là giữ kéo màn hình.");
        card3.Controls.Add(_chkLowSpecSafe);

        _btnStart = (DarkButton)Theme.CreateButton(
            "▶ BẮT ĐẦU TÔ 1 MÀU (F7)", 12, 132, 364, 40,
            Theme.AccentPrimary, Theme.TextOnAccent, Theme.FontSection, cornerRadius: 8);
        _btnStart.Click += (_, _) => StartActiveModeClicking();
        card3.Controls.Add(_btnStart);

        _btnStop = (DarkButton)Theme.CreateButton(
            "■ DỪNG (F8)", 384, 132, 156, 40,
            Theme.DangerRed, Theme.TextOnAccent, Theme.FontSection, cornerRadius: 8);
        _btnStop.Enabled = false;
        _btnStop.Click += (_, _) => EmergencyStop();
        card3.Controls.Add(_btnStop);

        _progressBar = new SlimProgressBar
        {
            Location = new Point(12, 182),
            Size = new Size(528, 10),
            Minimum = 0,
            Maximum = 1000,
            Value = 0,
            BarColor = Theme.AccentPrimary
        };
        card3.Controls.Add(_progressBar);
        Controls.Add(card3);

        // 4. muc advanced dong/mo gon gang
        _advHeaderPanel = Theme.CreateRoundedCard(16, 582, CardWidth, 34, radius: 8, bg: Theme.CardBgSubtle, border: Theme.CardBorder);
        _advHeaderPanel.Cursor = Cursors.Hand;

        _btnToggleAdvanced = new DarkButton
        {
            Text = "▸  Cài đặt nâng cao (Advanced)",
            Location = new Point(4, 2),
            Size = new Size(236, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.CardBgSubtle,
            ForeColor = Theme.TextPrimary,
            Font = Theme.FontBodyBold,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            UseMnemonic = false,
            CornerRadius = 6
        };
        _btnToggleAdvanced.FlatAppearance.BorderSize = 0;
        _btnToggleAdvanced.Click += (_, _) => SetAdvancedExpanded(!_advancedExpanded);
        _advHeaderPanel.Controls.Add(_btnToggleAdvanced);

        _lblAdvSummary = Theme.CreateLabel("", 242, 1, 298, 32, Theme.TextMuted, Theme.FontSmall);
        _lblAdvSummary.TextAlign = ContentAlignment.MiddleRight;
        _lblAdvSummary.AutoEllipsis = true;
        _lblAdvSummary.Cursor = Cursors.Hand;
        _lblAdvSummary.Click += (_, _) => SetAdvancedExpanded(!_advancedExpanded);
        _advHeaderPanel.Controls.Add(_lblAdvSummary);
        _advHeaderPanel.Click += (_, _) => SetAdvancedExpanded(!_advancedExpanded);
        Controls.Add(_advHeaderPanel);

        _pnlAdvanced = Theme.CreateRoundedCard(16, 620, CardWidth, 224, radius: 12, bg: Theme.CardBg, border: Theme.CardBorder);
        _pnlAdvanced.Visible = false;

        _btnAdvTabColor = (DarkButton)Theme.CreateButton("Màu & Mẫu", 12, 8, 128, 28, Theme.AccentPrimary, Theme.TextOnAccent, Theme.FontSmallBold);
        _btnAdvTabColor.Click += (_, _) => SelectAdvancedTab(0);
        _pnlAdvanced.Controls.Add(_btnAdvTabColor);

        _btnAdvTabGrid = (DarkButton)Theme.CreateButton("Lưới & Lọc", 146, 8, 134, 28, Theme.SecondaryBtn, Theme.TextMuted, Theme.FontSmallBold, Theme.CardBorder);
        _btnAdvTabGrid.Click += (_, _) => SelectAdvancedTab(1);
        _pnlAdvanced.Controls.Add(_btnAdvTabGrid);

        _btnAdvTabClick = (DarkButton)Theme.CreateButton("Chấm & An toàn", 286, 8, 134, 28, Theme.SecondaryBtn, Theme.TextMuted, Theme.FontSmallBold, Theme.CardBorder);
        _btnAdvTabClick.Click += (_, _) => SelectAdvancedTab(2);
        _pnlAdvanced.Controls.Add(_btnAdvTabClick);

        _btnResetDefaults = (DarkButton)Theme.CreateButton("Mặc định", 448, 8, 92, 28, Theme.SecondaryBtn, Theme.AccentAmber, Theme.FontSmallBold, Theme.CardBorder);
        _btnResetDefaults.Click += (_, _) => ResetAdvancedDefaults();
        _toolTip.SetToolTip(_btnResetDefaults, "Đưa toàn bộ thông số nâng cao về mức tối ưu khuyên dùng.");
        _pnlAdvanced.Controls.Add(_btnResetDefaults);

        RoundedPanel advBodyFrame = Theme.CreateRoundedCard(12, 42, 528, 172, radius: 8, bg: Theme.CardBgSubtle, border: Theme.CardBorder);
        _pnlAdvanced.Controls.Add(advBodyFrame);

        // tab 1: mau & mau phu
        _advTabColor = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBgSubtle };
        _lblTol = Theme.CreateLabel("Độ lệch màu (CIEDE2000): 7", 12, 8, 504, 18, Theme.TextPrimary, Theme.FontBody);
        _advTabColor.Controls.Add(_lblTol);

        _sliderTol = new TrackBar
        {
            Location = new Point(8, 27),
            Size = new Size(510, 36),
            Minimum = 0,
            Maximum = 40,
            Value = 7,
            TickFrequency = 5,
            BackColor = Theme.CardBgSubtle
        };
        _sliderTol.ValueChanged += (_, _) =>
        {
            int val = _sliderTol.Value;
            _lblTol.Text = val == 0
                ? "Độ lệch màu (CIEDE2000): 0 (Khớp RGB tuyệt đối)"
                : $"Độ lệch màu (CIEDE2000): {val}";
            if (!_loadingSettings) InvalidateScanResult("Độ lệch màu vừa đổi — bấm Quét (F6) lại để cập nhật.");
            UpdateAdvancedSummary();
        };
        _advTabColor.Controls.Add(_sliderTol);

        _advTabColor.Controls.Add(Theme.CreateLabel("Mẫu phụ (Shift+F2):", 12, 72, 132, 18, Theme.TextMuted, Theme.FontSmall));
        _btnAddSample = Theme.CreateButton("+Mẫu", 148, 68, 66, 26, Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontSmallBold, Theme.CardBorder);
        _btnAddSample.Enabled = false;
        _btnAddSample.Click += (_, _) => StartColorPickClick(appendSample: true);
        _advTabColor.Controls.Add(_btnAddSample);

        _btnClearSamples = Theme.CreateButton("X", 218, 68, 28, 26, Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontSmallBold, Theme.CardBorder);
        _btnClearSamples.Enabled = false;
        _btnClearSamples.Click += (_, _) => ClearExtraSamples();
        _advTabColor.Controls.Add(_btnClearSamples);

        _colorBox2 = CreateSwatch(252, 69, 24, 24);
        _colorBox3 = CreateSwatch(280, 69, 24, 24);
        _advTabColor.Controls.Add(_colorBox2);
        _advTabColor.Controls.Add(_colorBox3);
        _advTabColor.Controls.Add(Theme.CreateLabel("Thêm sắc độ (nền đất/biển)", 312, 72, 204, 18, Theme.TextMuted, Theme.FontSmall));

        _advTabColor.Controls.Add(Theme.CreateLabel("Màu né (Alt+F2):", 12, 106, 132, 18, Theme.TextMuted, Theme.FontSmall));
        _btnAddExclude = Theme.CreateButton("+Né màu", 148, 102, 74, 26, Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontSmallBold, Theme.CardBorder);
        _btnAddExclude.Click += (_, _) => StartExcludePickClick();
        _advTabColor.Controls.Add(_btnAddExclude);

        _btnClearExcludes = Theme.CreateButton("X", 226, 102, 28, 26, Theme.SecondaryBtn, Theme.TextPrimary, Theme.FontSmallBold, Theme.CardBorder);
        _btnClearExcludes.Enabled = false;
        _btnClearExcludes.Click += (_, _) => ClearExcludes();
        _advTabColor.Controls.Add(_btnClearExcludes);

        _excludeBox1 = CreateSwatch(260, 103, 22, 24);
        _excludeBox2 = CreateSwatch(286, 103, 22, 24);
        _excludeBox3 = CreateSwatch(312, 103, 22, 24);
        _advTabColor.Controls.Add(_excludeBox1);
        _advTabColor.Controls.Add(_excludeBox2);
        _advTabColor.Controls.Add(_excludeBox3);

        _lblExclude = Theme.CreateLabel("Chưa chọn màu né", 340, 106, 176, 18, Theme.TextMuted, Theme.FontSmall);
        _lblExclude.AutoEllipsis = true;
        _advTabColor.Controls.Add(_lblExclude);

        _chkPaletteLock = Theme.CreateCheckBox("Khóa bảng 63 màu Wplace (tự né màu hàng xóm gần giống)", 12, 139, 502, true);
        _chkPaletteLock.CheckedChanged += (_, _) =>
        {
            if (!_loadingSettings) InvalidateScanResult();
            UpdateAdvancedSummary();
        };
        _advTabColor.Controls.Add(_chkPaletteLock);
        advBodyFrame.Controls.Add(_advTabColor);

        // tab 2: luoi & loc nhieu
        _advTabGrid = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBgSubtle, Visible = false };
        _chkDotMode = Theme.CreateCheckBox("Dot Mode (Bỏ qua ô đã tô xong, chỉ nhắm dot chưa tô)", 12, 14, 502, true);
        _chkDotMode.CheckedChanged += (_, _) =>
        {
            if (!_loadingSettings) InvalidateScanResult();
            UpdateAdvancedSummary();
        };
        _advTabGrid.Controls.Add(_chkDotMode);

        _chkGridLock = Theme.CreateCheckBox("Khóa lưới lọc nhiễu (Subpixel Grid Lock vùng rộng)", 12, 44, 502, true);
        _chkGridLock.CheckedChanged += (_, _) => { if (!_loadingSettings) InvalidateScanResult(); };
        _advTabGrid.Controls.Add(_chkGridLock);

        _chkShapeFilter = Theme.CreateCheckBox("Lọc dáng chấm (bỏ qua chữ / viền bản đồ)", 12, 74, 502, true);
        _chkShapeFilter.CheckedChanged += (_, _) => { if (!_loadingSettings) InvalidateScanResult(); };
        _advTabGrid.Controls.Add(_chkShapeFilter);

        _advTabGrid.Controls.Add(Theme.CreateLabel("Cỡ ô thủ công (0 = Tự đo):", 12, 114, 174, 20, Theme.TextMuted, Theme.FontSmall));
        _numManualPitch = Theme.CreateNumeric(188, 111, 68, 0, 120, 0, 2);
        _numManualPitch.ValueChanged += (_, _) =>
        {
            if (!_loadingSettings) InvalidateScanResult();
            UpdateAdvancedSummary();
        };
        _advTabGrid.Controls.Add(_numManualPitch);
        _advTabGrid.Controls.Add(Theme.CreateLabel("px", 260, 114, 24, 20, Theme.TextMuted, Theme.FontSmall));

        _advTabGrid.Controls.Add(Theme.CreateLabel("Diện tích tối thiểu:", 300, 114, 118, 20, Theme.TextMuted, Theme.FontSmall));
        _numMinArea = Theme.CreateNumeric(420, 111, 62, 1, 100, 1, 0);
        _numMinArea.ValueChanged += (_, _) => { if (!_loadingSettings) InvalidateScanResult(); };
        _advTabGrid.Controls.Add(_numMinArea);
        _advTabGrid.Controls.Add(Theme.CreateLabel("px²", 486, 114, 28, 20, Theme.TextMuted, Theme.FontSmall));
        advBodyFrame.Controls.Add(_advTabGrid);

        // tab 3: cham & an toan
        _advTabClick = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBgSubtle, Visible = false };
        _advTabClick.Controls.Add(Theme.CreateLabel("Giới hạn click (0 = hết):", 12, 14, 152, 18, Theme.TextMuted, Theme.FontSmall));
        _numMaxClicks = Theme.CreateNumeric(168, 11, 76, 0, 100000, 0);
        _advTabClick.Controls.Add(_numMaxClicks);

        _advTabClick.Controls.Add(Theme.CreateLabel("Độ trễ giữa click (ms):", 12, 44, 152, 18, Theme.TextMuted, Theme.FontSmall));
        _numDelayMs = Theme.CreateNumeric(168, 41, 76, 4, 5000, 55);
        _numDelayMs.ValueChanged += (_, _) => UpdateSpeedHint();
        _advTabClick.Controls.Add(_numDelayMs);

        _advTabClick.Controls.Add(Theme.CreateLabel("Giữ chuột (ms):", 12, 74, 152, 18, Theme.TextMuted, Theme.FontSmall));
        _numHoldMs = Theme.CreateNumeric(168, 71, 76, 6, 200, 24);
        _numHoldMs.ValueChanged += (_, _) => UpdateSpeedHint();
        _advTabClick.Controls.Add(_numHoldMs);

        _advTabClick.Controls.Add(Theme.CreateLabel("Đếm ngược (ms):", 12, 104, 152, 18, Theme.TextMuted, Theme.FontSmall));
        _numPrepMs = Theme.CreateNumeric(168, 101, 76, 0, 10000, 1200);
        _advTabClick.Controls.Add(_numPrepMs);

        _advTabClick.Controls.Add(Theme.CreateLabel("Quét bù ô sót (lượt):", 12, 134, 152, 18, Theme.TextMuted, Theme.FontSmall));
        _numRescanPasses = Theme.CreateNumeric(168, 131, 76, 0, 3, 2);
        _numRescanPasses.ValueChanged += (_, _) => UpdateAdvancedSummary();
        _advTabClick.Controls.Add(_numRescanPasses);

        _chkLiveVerify = Theme.CreateCheckBox("Verify 3×3 (né ô đã tô, tránh lệch)", 262, 14, 256, true, Theme.FontSmall);
        _chkLiveVerify.CheckedChanged += (_, _) => UpdateAdvancedSummary();
        _advTabClick.Controls.Add(_chkLiveVerify);

        _chkAutoHide = Theme.CreateCheckBox("Tự ẩn app khi quét & chấm", 262, 40, 256, true, Theme.FontSmall);
        _advTabClick.Controls.Add(_chkAutoHide);

        _chkMiniHud = Theme.CreateCheckBox("Hiện Mini HUD xuyên chuột khi ẩn", 262, 66, 256, true, Theme.FontSmall);
        _advTabClick.Controls.Add(_chkMiniHud);

        _chkHumanMode = Theme.CreateCheckBox("Lia chuột cong Bezier (Human)", 262, 92, 256, true, Theme.FontSmall);
        _chkHumanMode.CheckedChanged += (_, _) =>
        {
            UpdateSpeedHint();
            UpdateAdvancedSummary();
        };
        _advTabClick.Controls.Add(_chkHumanMode);

        _chkRandomize = Theme.CreateCheckBox("Ngẫu nhiên nhẹ theo cỡ chấm", 262, 118, 256, true, Theme.FontSmall);
        _advTabClick.Controls.Add(_chkRandomize);

        _chkMouseFailsafe = Theme.CreateCheckBox("Dừng ngay khi giật chuột ra ngoài", 262, 144, 256, true, Theme.FontSmall);
        _advTabClick.Controls.Add(_chkMouseFailsafe);
        advBodyFrame.Controls.Add(_advTabClick);
        Controls.Add(_pnlAdvanced);

        // 5. footer trang thai
        _lblStatus = Theme.CreateLabel("Sẵn sàng! Khoanh vùng (B1) → Chọn màu & Quét (B2) → Bấm BẮT ĐẦU (B3).", 16, 622, CardWidth, 22, Theme.AccentGreen, Theme.FontBodyBold);
        _lblStatus.AutoEllipsis = true;
        Controls.Add(_lblStatus);

        LoadAndApplySettings();
        IgnoreUnfocusedWheel(_cboSpeedPreset);
        IgnoreUnfocusedWheel(_cboPathMode);
        IgnoreUnfocusedWheel(_sliderTol);
        IgnoreUnfocusedWheel(_numManualPitch);
        IgnoreUnfocusedWheel(_numMinArea);
        IgnoreUnfocusedWheel(_numMaxClicks);
        IgnoreUnfocusedWheel(_numDelayMs);
        IgnoreUnfocusedWheel(_numHoldMs);
        IgnoreUnfocusedWheel(_numPrepMs);
        IgnoreUnfocusedWheel(_numRescanPasses);
        RefreshCalibrationButton();
        SelectAdvancedTab(0);
        SetPaintMode(multiColor: false);
        UpdateAdvancedSummary();
    }

    private static Panel CreateSwatch(int x, int y, int w, int h) =>
        new()
        {
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = Color.FromArgb(42, 42, 55),
            BorderStyle = BorderStyle.FixedSingle
        };

    private static void IgnoreUnfocusedWheel(Control ctrl)
    {
        ctrl.MouseWheel += (_, e) =>
        {
            if (!ctrl.Focused && e is HandledMouseEventArgs h)
            {
                h.Handled = true;
            }
        };
    }

    private void InvalidateScanResult(string? statsHint = null)
    {
        if (_scanResult is null && string.IsNullOrEmpty(statsHint)) return;

        _scanResult?.Dispose();
        _scanResult = null;
        _previewForm?.Close();
        _previewForm = null;
        _btnPreview.Enabled = false;
        _btnPreview.Text = "Xem trước";
        _btnPreview.ForeColor = Theme.TextPrimary;
        _btnPreview.BorderColor = Theme.CardBorder;

        if (!string.IsNullOrEmpty(statsHint))
        {
            _lblStats.Text = statsHint;
            _lblStats.ForeColor = Theme.TextMuted;
        }
        else if (_region is not null)
        {
            _lblStats.Text = "Thông số vừa đổi — bấm 'Quét ô cần tô (F6)' lại trước khi chấm.";
            _lblStats.ForeColor = Theme.AccentAmber;
        }

        UpdateStepIndicators();
    }

    private void SetPaintMode(bool multiColor)
    {
        if (multiColor && !_isMultiColorMode)
        {
            _singleAutoPickSaved = _chkAutoPickPalette.Checked;
        }

        _isMultiColorMode = multiColor;
        _pnlStep2Single.Visible = !multiColor;
        _pnlStep2Multi.Visible = multiColor;

        if (multiColor)
        {
            _btnModeSingle.BackColor = Theme.CardBgSubtle;
            _btnModeSingle.ForeColor = Theme.TextMuted;
            _btnModeMulti.BackColor = Theme.AccentAmber;
            _btnModeMulti.ForeColor = Theme.TextOnAccent;

            _chkAutoPickPalette.Checked = true;
            _chkAutoPickPalette.Enabled = false;
            _chkAutoPickPalette.Text = "Tự pick màu (Bắt buộc ở Đa màu)";

            _btnStart.Text = "✦ BẮT ĐẦU TỰ TÔ ĐA MÀU (F7)";
            _btnStart.BackColor = Theme.AccentAmber;
            _btnStart.ForeColor = Theme.TextOnAccent;
            _progressBar.BarColor = Theme.AccentAmber;

            if (!_isClicking && !_isScanning)
            {
                SetStatus("Chế độ Đa màu: Khoanh vùng (B1), mở bảng Paint rồi bấm BẮT ĐẦU (B2).", Theme.AccentAmber);
            }
        }
        else
        {
            _btnModeSingle.BackColor = Theme.AccentPrimary;
            _btnModeSingle.ForeColor = Theme.TextOnAccent;
            _btnModeMulti.BackColor = Theme.CardBgSubtle;
            _btnModeMulti.ForeColor = Theme.TextMuted;

            _chkAutoPickPalette.Text = "Tự pick màu trong menu Paint";
            _chkAutoPickPalette.Checked = _singleAutoPickSaved;
            _chkAutoPickPalette.Enabled = !_isClicking && !_isScanning;

            _btnStart.Text = "▶ BẮT ĐẦU TÔ 1 MÀU (F7)";
            _btnStart.BackColor = Theme.AccentPrimary;
            _btnStart.ForeColor = Theme.TextOnAccent;
            _progressBar.BarColor = Theme.AccentPrimary;

            if (!_isClicking && !_isScanning)
            {
                SetStatus("Chế độ 1 màu: Khoanh vùng (B1) → Chọn màu & Quét (B2) → Bấm BẮT ĐẦU (B3).", Theme.AccentGreen);
            }
        }

        UpdateStepIndicators();
        UpdateAdvancedSummary();
    }

    private void SetAdvancedExpanded(bool expanded)
    {
        _advancedExpanded = expanded;
        _pnlAdvanced.Visible = expanded;
        _btnToggleAdvanced.Text = expanded
            ? "▾  Cài đặt nâng cao (Advanced)"
            : "▸  Cài đặt nâng cao (Advanced)";

        int desiredH = expanded ? ExpandedClientHeight : CollapsedClientHeight;
        _lblStatus.Location = new Point(16, expanded ? 850 : 622);

        Rectangle work = Screen.FromControl(this).WorkingArea;
        int chromeH = Height - ClientSize.Height;
        int maxClientH = Math.Max(480, work.Height - chromeH - 16);

        AutoScroll = desiredH > maxClientH;
        ClientSize = new Size(FormClientWidth, Math.Min(desiredH, maxClientH));

        if (Bottom > work.Bottom - 8)
        {
            Top = Math.Max(work.Top + 8, work.Bottom - 8 - Height);
        }
    }

    private void SelectAdvancedTab(int tabIdx)
    {
        _activeAdvTab = Math.Clamp(tabIdx, 0, 2);
        _advTabColor.Visible = _activeAdvTab == 0;
        _advTabGrid.Visible = _activeAdvTab == 1;
        _advTabClick.Visible = _activeAdvTab == 2;

        DarkButton[] tabs = [_btnAdvTabColor, _btnAdvTabGrid, _btnAdvTabClick];
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == _activeAdvTab;
            tabs[i].BackColor = active ? Theme.AccentPrimary : Theme.SecondaryBtn;
            tabs[i].ForeColor = active ? Theme.TextOnAccent : Theme.TextMuted;
            tabs[i].BorderColor = active ? Color.Transparent : Theme.CardBorder;
        }
    }

    private void ResetAdvancedDefaults()
    {
        if (_isScanning || _isClicking) return;

        _loadingSettings = true;
        try
        {
            _sliderTol.Value = 7;
            _chkPaletteLock.Checked = true;
            _cboPathMode.SelectedIndex = 0;
            _chkDotMode.Checked = true;
            _chkGridLock.Checked = true;
            _chkShapeFilter.Checked = true;
            _numManualPitch.Value = 0;
            _numMinArea.Value = 1;
            _numMaxClicks.Value = 0;
            _numPrepMs.Value = 1200;
            _numRescanPasses.Value = 2;
            _chkLowSpecSafe.Checked = false;
            _singleAutoPickSaved = true;
            _chkAutoPickPalette.Checked = true;
            _chkLiveVerify.Checked = true;
            _chkAutoHide.Checked = true;
            _chkMiniHud.Checked = true;
            _chkMouseFailsafe.Checked = true;
            _cboSpeedPreset.SelectedIndex = 0;
        }
        finally
        {
            _loadingSettings = false;
        }

        ApplySpeedPreset(0);
        SaveCurrentSettings();
        InvalidateScanResult();
        UpdateAdvancedSummary();
        SetStatus("Đã khôi phục thông số nâng cao về mặc định tối ưu và lưu settings.", Theme.AccentGreen);
    }

    private void UpdateStepIndicators()
    {
        if (_region is not null)
        {
            _badgeStep1.SetState("✓", Theme.AccentGreen, Theme.TextOnAccent);
        }
        else
        {
            _badgeStep1.SetState("1", Theme.AccentPrimary, Theme.TextOnAccent);
        }

        bool step2Done = _scanResult is not null && _scanResult.NeedAbs.Count > 0;
        if (step2Done)
        {
            _badgeStep2.SetState("✓", Theme.AccentGreen, Theme.TextOnAccent);
        }
        else
        {
            _badgeStep2.SetState("2", Theme.AccentPrimary, Theme.TextOnAccent);
        }

        string step3Num = _isMultiColorMode ? "2" : "3";
        bool readyToStart = _isMultiColorMode ? _region is not null : step2Done;
        if (readyToStart)
        {
            _badgeStep3.SetState(step3Num, Theme.AccentGreen, Theme.TextOnAccent);
        }
        else
        {
            _badgeStep3.SetState(step3Num, Theme.SecondaryBtn, Theme.TextPrimary);
        }

        RegionShapeMode activeShape = _selectedShapeMode ?? RegionShapeMode.Rectangle;
        _btnRegionRect.BorderColor = activeShape == RegionShapeMode.Rectangle ? Theme.AccentPrimary : Theme.CardBorder;
        _btnRegionLasso.BorderColor = activeShape == RegionShapeMode.Lasso ? Theme.AccentPrimary : Theme.CardBorder;
        _btnRegionPoly.BorderColor = activeShape == RegionShapeMode.Polygon ? Theme.AccentPrimary : Theme.CardBorder;
    }

    private void UpdateAdvancedSummary()
    {
        if (_lblAdvSummary is null) return;
        string pick = _chkAutoPickPalette.Checked ? "Tự pick" : "Thủ công";
        string verify = _chkLiveVerify.Checked ? "Verify" : "Ko verify";
        string extra = _chkLowSpecSafe.Checked ? "Chống kéo" : (_chkHumanMode.Checked ? "Human" : "Classic");
        string summary = $"ΔE₀₀: {_sliderTol.Value} · Bù: {_numRescanPasses.Value} · {pick} · {verify} · {extra}";

        bool hasRisky = !_chkDotMode.Checked || !_chkPaletteLock.Checked || !_chkLiveVerify.Checked ||
            _numManualPitch.Value > 0 || _sliderTol.Value > 14;
        _lblAdvSummary.Text = hasRisky ? "⚠ " + summary : summary;
        _lblAdvSummary.ForeColor = hasRisky ? Theme.AccentAmber : Theme.TextMuted;
    }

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
                BeginInvoke(StartActiveModeClicking);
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
        _toolTip.Dispose();
        base.OnFormClosing(e);
    }

    private void SetStatus(string text, Color color)
    {
        _lblStatus.Text = text;
        _lblStatus.ForeColor = color;
    }

    private void RefreshCalibrationButton()
    {
        if (_btnCalibratePalette is not DarkButton db) return;
        if (WplacePalette.IsCalibrated)
        {
            db.Text = "✓ Đã học màu";
            db.BackColor = Theme.CardBgSubtle;
            db.ForeColor = Theme.AccentGreen;
            db.BorderColor = Theme.AccentGreen;
        }
        else
        {
            db.Text = "Học 63 màu";
            db.BackColor = Theme.SecondaryBtn;
            db.ForeColor = Theme.TextPrimary;
            db.BorderColor = Theme.AccentTeal;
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
                    SetStatus($"Đã học xong 63 màu ({prof.LayoutLabel}, ΔE₀₀ ≈ {prof.AvgDeltaEFromDefault:0.0}) — đã lưu tự động trong app!", Theme.AccentGreen);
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
                            SetStatus($"Đã học 63 màu từ khung {rows}×{cols} (ΔE₀₀ ≈ {prof.AvgDeltaEFromDefault:0.0}) — đã lưu tự động trong app!", Theme.AccentGreen);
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
                SetStatus("Đã xóa bộ màu đã học và khôi phục 63 màu chuẩn sRGB.", Theme.AccentAmber);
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
            InvalidateScanResult("Đã đổi màu — bấm 'Quét ô cần tô (F6)' để quét lại.");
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

        InvalidateScanResult("Đã đổi màu mẫu — bấm 'Quét ô cần tô (F6)' để quét lại.");
        RefreshColorSwatches();
        RefreshExcludeSwatches();
        SetStatus($"Đã hút màu {rgb.ToHex()}{snappedInfo} từ {source} (Tổng {_targetColors.Count} mẫu).", Theme.AccentGreen);
    }

    private void ClearExtraSamples()
    {
        if (_targetColors.Count > 1)
        {
            _targetColors.RemoveRange(1, _targetColors.Count - 1);
            InvalidateScanResult();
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

        InvalidateScanResult();
        RefreshExcludeSwatches();
        SetStatus($"Đã thêm màu né {rgb.ToHex()} từ {source} (Tổng {_excludeColors.Count} màu né).", Theme.AccentAmber);
    }

    private void ClearExcludes()
    {
        if (_excludeColors.Count > 0)
        {
            _excludeColors.Clear();
            InvalidateScanResult();
            RefreshExcludeSwatches();
            SetStatus("Đã xóa danh sách màu né.", Theme.TextMuted);
        }
    }

    private void RefreshColorSwatches()
    {
        Color empty = Color.FromArgb(42, 42, 55);
        _colorBox1.BackColor = _targetColors.Count >= 1 ? _targetColors[0].ToDrawingColor() : empty;
        _colorBox2.BackColor = _targetColors.Count >= 2 ? _targetColors[1].ToDrawingColor() : empty;
        _colorBox3.BackColor = _targetColors.Count >= 3 ? _targetColors[2].ToDrawingColor() : empty;

        _btnAddSample.Enabled = _targetColors.Count >= 1 && _targetColors.Count < 3;
        _btnClearSamples.Enabled = _targetColors.Count > 1;

        if (_targetColors.Count == 0)
        {
            _lblColor.Text = "Chưa chọn màu (Bấm F2)";
            _lblColor.ForeColor = Theme.TextMuted;
        }
        else if (_targetColors.Count == 1)
        {
            var c = _targetColors[0];
            _lblColor.Text = WplacePalette.TryFindExact(c, out var pal)
                ? $"{pal.Name} ({pal.Color.ToHex()})"
                : $"{c.ToHex()} ({c.R},{c.G},{c.B})";
            _lblColor.ForeColor = Theme.TextPrimary;
        }
        else
        {
            var c = _targetColors[0];
            _lblColor.Text = WplacePalette.TryFindExact(c, out var pal)
                ? $"{pal.Name} (+{_targetColors.Count - 1} mẫu phụ)"
                : $"{c.ToHex()} (+{_targetColors.Count - 1} mẫu phụ)";
            _lblColor.ForeColor = Theme.AccentAmber;
        }
    }

    private void RefreshExcludeSwatches()
    {
        Color empty = Color.FromArgb(42, 42, 55);
        _excludeBox1.BackColor = _excludeColors.Count >= 1 ? _excludeColors[0].ToDrawingColor() : empty;
        _excludeBox2.BackColor = _excludeColors.Count >= 2 ? _excludeColors[1].ToDrawingColor() : empty;
        _excludeBox3.BackColor = _excludeColors.Count >= 3 ? _excludeColors[2].ToDrawingColor() : empty;

        _btnAddExclude.Enabled = _excludeColors.Count < 3;
        _btnClearExcludes.Enabled = _excludeColors.Count > 0;

        if (_excludeColors.Count == 0)
        {
            _lblExclude.Text = "Chưa chọn màu né";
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
            _lblExclude.Text = $"Né {_excludeColors.Count} màu (ΔE₀₀ ≈ {minDe:0.0})";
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
                _numHoldMs.Value = 22;
                break;
            case 1: // human thong tha sieu an toan
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 135;
                _numHoldMs.Value = 36;
                break;
            case 2: // human tu nhien an toan
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 90;
                _numHoldMs.Value = 28;
                break;
            case 3: // human tay nhanh
                _chkHumanMode.Checked = true;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 28;
                _numHoldMs.Value = 14;
                break;
            case 4: // classic toc do cao
                _chkHumanMode.Checked = false;
                _chkRandomize.Checked = true;
                _numDelayMs.Value = 20;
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
        if (_chkLowSpecSafe is not null && _chkLowSpecSafe.Checked)
        {
            hold = Math.Clamp(hold, 8, 16);
        }

        if (_chkHumanMode.Checked)
        {
            double glide = GetSelectedHumanTier() switch
            {
                HumanPresetTier.Relaxed => 36.0,
                HumanPresetTier.Natural => 30.0,
                HumanPresetTier.FastHand => 20.0,
                _ => 25.0
            };
            double extraSafe = (_chkLowSpecSafe is not null && _chkLowSpecSafe.Checked) ? 18.0 : 6.0;
            double avgCycle = Math.Max(24.0, delay + hold + glide + extraSafe);
            double rate = 1000.0 / avgCycle;
            _lblSpeedHint.Text = _chkLowSpecSafe is not null && _chkLowSpecSafe.Checked
                ? $"~{rate:0.0} ô/s · Human (Chống kéo laptop yếu)"
                : $"~{rate:0.0} ô/s · Nhịp tự nhiên (Human)";
            _lblSpeedHint.ForeColor = Theme.AccentGreen;
        }
        else
        {
            double extraSafe = (_chkLowSpecSafe is not null && _chkLowSpecSafe.Checked) ? 20.0 : 8.0;
            double avgCycle = Math.Max(16.0, delay + hold + extraSafe);
            double rate = 1000.0 / avgCycle;
            _lblSpeedHint.Text = _chkLowSpecSafe is not null && _chkLowSpecSafe.Checked
                ? $"~{rate:0.0} ô/s · Classic (Chống kéo laptop yếu)"
                : $"~{rate:0.0} ô/s · Classic Turbo";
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
                _selectedShapeMode = mode;
                _scanResult?.Dispose();
                _scanResult = null;
                _btnPreview.Enabled = false;
                _btnPreview.Text = "Xem trước";
                _btnPreview.ForeColor = Theme.TextPrimary;
                _btnPreview.BorderColor = Theme.CardBorder;
                string shapeInfo = rect.HasPolygonMask
                    ? rect.Shape switch
                    {
                        RegionShapeMode.Lasso => $"Tự do ({rect.PolygonRel!.Length}đ)",
                        RegionShapeMode.Polygon => $"Đa giác ({rect.PolygonRel!.Length}đ)",
                        _ => "Chữ nhật"
                    }
                    : "Chữ nhật";
                _lblRegion.Text = $"{shapeInfo} · {rect.Width}×{rect.Height} px ({rect.X},{rect.Y})";
                _lblRegion.ForeColor = Theme.AccentGreen;
                _lblStats.Text = "Đã chọn vùng. Bấm 'Quét ô cần tô (F6)' ở bước này.";
                _lblStats.ForeColor = Theme.TextMuted;
                UpdateStepIndicators();
                RestoreAfterCapture(savedLoc);
                SetStatus(
                    _isMultiColorMode
                        ? $"Đã chọn vùng ({shapeInfo}). Mở menu Paint trên web rồi bấm BẮT ĐẦU!"
                        : $"Đã chọn vùng ({shapeInfo}). Giờ chọn màu và bấm 'Quét ô cần tô (F6)'.",
                    Theme.AccentGreen);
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
            _singleAutoPickSaved = s.AutoPickPaletteColor;
            _chkAutoPickPalette.Checked = s.AutoPickPaletteColor;
            _chkLowSpecSafe.Checked = s.LowSpecSafeMode;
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
        UpdateAdvancedSummary();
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
            AutoPickPaletteColor = _isMultiColorMode ? _singleAutoPickSaved : _chkAutoPickPalette.Checked,
            LowSpecSafeMode = _chkLowSpecSafe.Checked,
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
            if (_isMultiColorMode)
            {
                SetPaintMode(multiColor: false);
            }
            _excludeColors.Clear();
            _targetColors.Clear();
            _targetColors.Add(chosen.Color);
            InvalidateScanResult();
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
            SetStatus("Hãy hút màu mẫu (Click hoặc F2) ở Bước 2 trước!", Theme.DangerRed);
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
            _btnPreview.Text = $"Xem trước ({res.NeedRel.Count} ô)";
            _btnPreview.ForeColor = Theme.AccentAmber;
            _btnPreview.BorderColor = Theme.AccentAmber;

            string lockStr = res.GridLocked ? $"Khóa {res.LatticeCoherence * 100:0}%" : "Chưa khóa";
            _lblStats.Text = $"Cần tô: {res.NeedRel.Count} / ~{res.TotalEstimated} ô ({res.NeedPercent:0.0}%) · Đã tô: {res.SkippedRel.Count} · Ô ~{res.Pitch:0.0}px · {lockStr}";
            _lblStats.ForeColor = res.NeedRel.Count > 0 ? Theme.TextPrimary : Theme.AccentAmber;
            UpdateStepIndicators();

            if (res.NeedRel.Count > 0)
            {
                SetStatus($"Quét xong! Sẵn sàng chấm {res.NeedRel.Count} ô (lọc {res.FilteredNoiseCount} nhiễu).", Theme.AccentGreen);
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
        PreClickSettleMs = 8,
        PrepDelayMs = (int)_numPrepMs.Value,
        AutoHideWindow = _chkAutoHide.Checked,
        LiveVerify = _chkLiveVerify.Checked,
        RandomizeClassic = _chkRandomize.Checked,
        HumanMode = _chkHumanMode.Checked,
        HumanTier = GetSelectedHumanTier(),
        AutoRescanPasses = (int)_numRescanPasses.Value,
        PathMode = GetSelectedPathMode(),
        MouseHijackStop = _chkMouseFailsafe.Checked,
        AutoPickPaletteColor = _isMultiColorMode || _chkAutoPickPalette.Checked,
        LowSpecSafeMode = _chkLowSpecSafe.Checked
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

    private void StartActiveModeClicking()
    {
        if (_isMultiColorMode)
        {
            StartAutoMultiClicking();
        }
        else
        {
            StartClicking();
        }
    }

    private async void StartClicking()
    {
        if (_isClicking || _isScanning) return;
        if (_scanResult is null || _scanResult.NeedAbs.Count == 0)
        {
            SetStatus("Chưa có ô nào để chấm. Hãy bấm 'Quét ô cần tô (F6)' ở Bước 2 hoặc chuyển sang Tự tô đa màu!", Theme.DangerRed);
            return;
        }

        SaveCurrentSettings();
        ClickConfig cfg = BuildClickConfig();
        GridRegion reg = _scanResult.Region;
        RgbColor[] colors = _scanResult.TargetColors.Count > 0
            ? [.. _scanResult.TargetColors]
            : [_scanResult.TargetColor];
        ScanOptions scanOpts = BuildScanOptions();
        float? refDotForRescan = _scanResult.DotMode && _scanResult.DotSize > 0f && _scanResult.DotSize < _scanResult.Pitch * 0.68f
            ? _scanResult.DotSize
            : null;
        ScanOptions rescanOpts = (scanOpts.ManualPitch is null && _scanResult.GridLocked && _scanResult.Pitch >= 4f) || refDotForRescan is not null
            ? new ScanOptions
            {
                Tolerance = scanOpts.Tolerance,
                DotMode = scanOpts.DotMode,
                MinBlobArea = scanOpts.MinBlobArea,
                ManualPitch = scanOpts.ManualPitch ?? (_scanResult.GridLocked && _scanResult.Pitch >= 4f ? _scanResult.Pitch : null),
                ReferenceDotSize = refDotForRescan,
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
                    SetStatus($"Đã dừng theo Giới hạn click ({fin.Done}/{totalScanned} ô) — đặt về 0 trong Nâng cao để tô hết!", Theme.AccentAmber);
                }
                else
                {
                    _progressBar.Value = 1000;
                    InvalidateScanResult("Đã tô xong đợt vừa quét — bấm 'Quét ô cần tô (F6)' lại nếu cần tô tiếp.");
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
        _btnCalibratePalette.Enabled = enabled;
        _btnModeSingle.Enabled = enabled;
        _btnModeMulti.Enabled = enabled;
        _btnRegionRect.Enabled = enabled;
        _btnRegionLasso.Enabled = enabled;
        _btnRegionPoly.Enabled = enabled;
        _btnPick.Enabled = enabled;
        _btnPalette.Enabled = enabled;
        _btnBreakdown.Enabled = enabled;
        _btnBreakdownMulti.Enabled = enabled;
        _btnScan.Enabled = enabled;
        _btnPreview.Enabled = enabled && _scanResult is not null;
        _cboSpeedPreset.Enabled = enabled;
        _cboPathMode.Enabled = enabled;
        _chkAutoPickPalette.Enabled = enabled && !_isMultiColorMode;
        _chkLowSpecSafe.Enabled = enabled;
        _btnStart.Enabled = enabled;

        _btnToggleAdvanced.Enabled = enabled;
        _btnResetDefaults.Enabled = enabled;
        _sliderTol.Enabled = enabled;
        _btnAddSample.Enabled = enabled && _targetColors.Count >= 1 && _targetColors.Count < 3;
        _btnClearSamples.Enabled = enabled && _targetColors.Count > 1;
        _btnAddExclude.Enabled = enabled && _excludeColors.Count < 3;
        _btnClearExcludes.Enabled = enabled && _excludeColors.Count > 0;
        _chkPaletteLock.Enabled = enabled;
        _chkDotMode.Enabled = enabled;
        _chkGridLock.Enabled = enabled;
        _chkShapeFilter.Enabled = enabled;
        _numManualPitch.Enabled = enabled;
        _numMinArea.Enabled = enabled;
        _numMaxClicks.Enabled = enabled;
        _numDelayMs.Enabled = enabled;
        _numHoldMs.Enabled = enabled;
        _numPrepMs.Enabled = enabled;
        _numRescanPasses.Enabled = enabled;
        _chkLiveVerify.Enabled = enabled;
        _chkAutoHide.Enabled = enabled;
        _chkMiniHud.Enabled = enabled;
        _chkHumanMode.Enabled = enabled;
        _chkRandomize.Enabled = enabled;
        _chkMouseFailsafe.Enabled = enabled;
    }
}
