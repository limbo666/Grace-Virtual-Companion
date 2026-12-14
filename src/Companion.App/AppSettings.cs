using System.Text.Json;

namespace Companion.App;

public sealed class AppSettings
{
    public string Outfit { get; set; } = "black";
    public int HeightPreset { get; set; } = 280;
    public bool AutoRoamEnabled { get; set; } = true;
    public bool CrossMonitorRoamEnabled { get; set; } = true;
    public bool WindowLandingEnabled { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GraceVirtualCompanion",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded is not null)
                    return loaded;
            }
        }
        catch
        {
            // Ignore corrupt/unreadable settings and fall back to defaults
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath)!;
            Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Non-fatal if disk write fails
        }
    }
}
