using System.Text.Json;

namespace WplacePainter.Core;

// luu va khoi phuc cau hinh nguoi dung vao file settings.json
public sealed class AppSettings
{
    public const int CurrentVersion = 2;

    public int SettingsVersion { get; set; } = 0;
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
    public bool LowSpecSafeMode { get; set; } = false;

    public static string GetAppDataDir()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            return AppContext.BaseDirectory;
        }
        return Path.Combine(local, "WplacePainter");
    }

    public static string GetDefaultPath() =>
        Path.Combine(GetAppDataDir(), "settings.json");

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
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json);
            if (loaded is null)
            {
                return new AppSettings { SettingsVersion = CurrentVersion };
            }

            if (loaded.SettingsVersion < CurrentVersion)
            {
                // di tru settings cu truoc ban va ve trang thai an toan chong sang/keo lech
                if (loaded.SpeedPresetIndex >= 3)
                {
                    loaded.HoldMs = Math.Min(loaded.HoldMs, 14);
                }
                loaded.DotMode = true;
                loaded.PaletteLock = true;
                loaded.LiveVerify = true;
                loaded.ManualPitch = 0m;
                loaded.Tolerance = Math.Clamp(loaded.Tolerance, 4, 10);
                loaded.SettingsVersion = CurrentVersion;
                loaded.Save(target);
            }

            return loaded;
        }
        catch
        {
            return new AppSettings { SettingsVersion = CurrentVersion };
        }
    }

    public void Save(string? path = null)
    {
        string target = path ?? GetDefaultPath();
        SettingsVersion = CurrentVersion;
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
