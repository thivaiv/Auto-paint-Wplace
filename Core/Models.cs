using System.Drawing;
using System.Text.Json;

namespace WplacePainter.Core;

// toa do 2d so nguyen
public readonly record struct Point2i(int X, int Y);

// mau rgb 24-bit
public readonly record struct RgbColor(byte R, byte G, byte B)
{
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
    public Color ToDrawingColor() => Color.FromArgb(255, R, G, B);
}

// kieu hinh dang vung chon man hinh
public enum RegionShapeMode
{
    Rectangle,
    Lasso,
    Polygon
}

// vung quet man hinh theo toa do vat ly (ho tro da giac/lasso qua PolygonRel)
public readonly record struct GridRegion(
    int X,
    int Y,
    int Width,
    int Height,
    Point2i[]? PolygonRel = null,
    RegionShapeMode Shape = RegionShapeMode.Rectangle)
{
    public bool HasPolygonMask => PolygonRel is { Length: >= 3 };
}

// che do sap xep duong di
public enum PathMode
{
    TileSerpentine,
    Serpentine,
    NearestNeighbor2Opt,
    OrganicBranching
}

// cau hinh quet luoi va loc nhieu
public sealed class ScanOptions
{
    public float Tolerance { get; set; } = 7f;
    public bool DotMode { get; set; } = true;
    public int MinBlobArea { get; set; } = 1;
    public float? ManualPitch { get; set; } = null;
    public float? ReferenceDotSize { get; set; } = null;
    public PathMode PathMode { get; set; } = PathMode.TileSerpentine;
    public bool StrictGridLock { get; set; } = true;
    public bool ShapeFilter { get; set; } = true;
    public bool PaletteLock { get; set; } = false;
    public IReadOnlyList<RgbColor> ExcludeColors { get; init; } = [];
}

// muc nhip do gia lap tay nguoi cho che do human
public enum HumanPresetTier
{
    Balanced,
    Relaxed,
    Natural,
    FastHand
}

// cau hinh cho qua trinh click
public sealed class ClickConfig
{
    public int MaxClicks { get; set; } = 0;
    public int DelayMs { get; set; } = 55;
    public int HoldMs { get; set; } = 24;
    public int PreClickSettleMs { get; set; } = 6;
    public int PrepDelayMs { get; set; } = 1200;
    public bool RandomizeClassic { get; set; } = true;
    public bool HumanMode { get; set; } = true;
    public HumanPresetTier HumanTier { get; set; } = HumanPresetTier.Balanced;
    public bool AutoHideWindow { get; set; } = true;
    public bool LiveVerify { get; set; } = true;
    public float LiveVerifyTolerance { get; set; } = 18f;
    public int AutoRescanPasses { get; set; } = 2;
    public PathMode PathMode { get; set; } = PathMode.TileSerpentine;
    public bool MouseHijackStop { get; set; } = true;
    public int MouseHijackThresholdPx { get; set; } = 65;
    public bool AutoPickPaletteColor { get; set; } = true;
    public bool LowSpecSafeMode { get; set; } = false;
}

// ho so nhip tay cho che do lia chuot muot
public sealed class RhythmProfile
{
    public double MeanIntervalMs { get; set; } = 55.0;
    public double StdIntervalMs { get; set; } = 16.0;
    public double MeanHoldMs { get; set; } = 24.0;
    public double StdHoldMs { get; set; } = 6.0;
    public double JitterPx { get; set; } = 1.6;
    public double GlideMs { get; set; } = 14.0;

    private static string GetProfilePath() =>
        Path.Combine(AppSettings.GetAppDataDir(), "rhythm_profile.json");

    public static RhythmProfile Load()
    {
        string path = GetProfilePath();
        if (!File.Exists(path))
        {
            return new RhythmProfile();
        }

        try
        {
            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<RhythmProfile>(json) ?? new RhythmProfile();
        }
        catch
        {
            return new RhythmProfile();
        }
    }

    public void Save()
    {
        string path = GetProfilePath();
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch
        {
            // bo qua loi ghi file neu thu muc chi doc
        }
    }
}

// ket qua phan tich luoi va danh sach diem can to
public sealed class ScanResult : IDisposable
{
    public required Bitmap Snapshot { get; init; }
    public required GridRegion Region { get; init; }
    public required RgbColor TargetColor { get; init; }
    public IReadOnlyList<RgbColor> TargetColors { get; init; } = [];
    public RgbColor[] ExcludeColors { get; init; } = [];
    public required float Tolerance { get; init; }
    public required bool DotMode { get; init; }
    public required List<Point2i> NeedRel { get; init; }
    public required List<Point2i> NeedAbs { get; init; }
    public required List<Point2i> SkippedRel { get; init; }
    public required float Pitch { get; init; }
    public required float DotSize { get; init; }
    public required float OriginX { get; init; }
    public required float OriginY { get; init; }
    public required int Cols { get; init; }
    public required int Rows { get; init; }
    public required int TotalEstimated { get; init; }
    public required double NeedPercent { get; init; }
    public int FilteredNoiseCount { get; init; }
    public float LatticeCoherence { get; init; }
    public bool GridLocked { get; init; }

    public void Dispose()
    {
        Snapshot.Dispose();
    }
}
