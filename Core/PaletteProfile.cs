using System.Globalization;
using System.Text.Json;

namespace WplacePainter.Core;

// ho so bang 63 mau da hieu chuan theo man hinh may hien tai (luu vao palette_data.json)
public sealed class PaletteProfile
{
    public string MachineName { get; set; } = Environment.MachineName;
    public DateTime CalibratedAt { get; set; } = DateTime.Now;
    public string LayoutLabel { get; set; } = "2x32";
    public int Rows { get; set; } = 2;
    public int Cols { get; set; } = 32;
    public double AvgDeltaEFromDefault { get; set; }
    public string[] HexColors { get; set; } = [];
    public string[] MapBackgroundHex { get; set; } = [];

    public static string GetDefaultPath() =>
        Path.Combine(AppSettings.GetAppDataDir(), "palette_data.json");

    public static PaletteProfile? Load(string? path = null)
    {
        string target = path ?? GetDefaultPath();
        if (path is null && !File.Exists(target))
        {
            string legacy = Path.Combine(AppContext.BaseDirectory, "palette_data.json");
            if (File.Exists(legacy)) target = legacy;
        }
        if (!File.Exists(target)) return null;

        try
        {
            string json = File.ReadAllText(target);
            PaletteProfile? profile = JsonSerializer.Deserialize<PaletteProfile>(json);
            if (profile is null || profile.HexColors.Length != WplacePalette.DefaultColors.Length)
            {
                return null;
            }

            foreach (string hex in profile.HexColors)
            {
                if (!TryParseHex(hex, out _)) return null;
            }
            return profile;
        }
        catch
        {
            return null;
        }
    }

    public void Save(string? path = null)
    {
        string target = path ?? GetDefaultPath();
        try
        {
            string? dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(target, json);
        }
        catch
        {
            // bo qua loi ghi file neu thu muc chi doc
        }
    }

    public static void Delete(string? path = null)
    {
        string target = path ?? GetDefaultPath();
        try
        {
            if (File.Exists(target)) File.Delete(target);
            if (path is null)
            {
                string legacy = Path.Combine(AppContext.BaseDirectory, "palette_data.json");
                if (File.Exists(legacy)) File.Delete(legacy);
            }
        }
        catch
        {
            // bo qua loi xoa file
        }
    }

    public static bool TryParseHex(string? hex, out RgbColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex)) return false;

        string s = hex.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length != 6) return false;

        if (byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            color = new RgbColor(r, g, b);
            return true;
        }
        return false;
    }

    public static PaletteProfile FromCalibratedColors(
        IReadOnlyList<RgbColor> colors,
        IReadOnlyList<RgbColor> mapBgs,
        int rows,
        int cols,
        string layoutLabel)
    {
        int n = WplacePalette.DefaultColors.Length;
        string[] hexes = new string[n];
        double deSum = 0.0;

        for (int i = 0; i < n; i++)
        {
            RgbColor c = i < colors.Count ? colors[i] : WplacePalette.DefaultColors[i].Color;
            hexes[i] = c.ToHex();
            deSum += ColorMath.DeltaE2000(c, WplacePalette.DefaultColors[i].Color);
        }

        string[] bgHexes = new string[mapBgs.Count];
        for (int i = 0; i < mapBgs.Count; i++)
        {
            bgHexes[i] = mapBgs[i].ToHex();
        }

        return new PaletteProfile
        {
            MachineName = Environment.MachineName,
            CalibratedAt = DateTime.Now,
            LayoutLabel = layoutLabel,
            Rows = rows,
            Cols = cols,
            AvgDeltaEFromDefault = Math.Round(deSum / n, 2),
            HexColors = hexes,
            MapBackgroundHex = bgHexes
        };
    }
}
