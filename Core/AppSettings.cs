using System.Text.Json;

namespace WplacePainter.Core;

// luu va khoi phuc cau hinh nguoi dung vao file settings.json
public sealed class AppSettings
{
    public int SpeedPresetIndex { get; set; } = 0;
    public int Tolerance { get; set; } = 7;
    public int MaxClicks { get; set; } = 0;
    public int DelayMs { get; set; } = 55;
    public int HoldMs { get; set; } = 24;
    public int PrepMs { get; set; } = 1200;
    public int RescanPasses { get; set; } = 2;
    public bool DotMode { get; set; } = true;
    public bool GridLock { get; set; } = true;
    public bool ShapeFilter { get; set; } = true;
    public bool PaletteLock { get; set; } = true;
    public decimal ManualPitch { get; set; } = 0m;
    public int MinArea { get; set; } = 1;
    public int PathModeIndex { get; set; } = 0;
    public bool AutoHide { get; set; } = true;
    public bool LiveVerify { get; set; } = true;
    public bool Randomize { get; set; } = true;
    public bool HumanMode { get; set; } = true;
    public bool MouseHijackStop { get; set; } = true;
    public bool ShowMiniHud { get; set; } = true;
    public bool AutoPickPaletteColor { get; set; } = true;

    public static string GetDefaultPath() =>
        Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static AppSettings Load(string? path = null)
    {
        string target = path ?? GetDefaultPath();
        if (!File.Exists(target))
        {
            return new AppSettings();
        }

        try
        {
            string json = File.ReadAllText(target);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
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
}
