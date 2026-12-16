using System.IO;
using System.Text.Json;

namespace HwMonitor;

/// <summary>Small settings file in %LOCALAPPDATA%\HwMonitor\settings.json.</summary>
public sealed class AppSettings
{
    public bool TaskbarWidget { get; set; } = true;

    /// <summary>Horizontal nudge of the taskbar widget in DIPs (negative = further left).</summary>
    public int TaskbarOffset { get; set; }

    /// <summary>Dashboard "Liquid Glass" level: 0 = clear, 1 = fully tinted.</summary>
    public double GlassLevel { get; set; } = 0.45;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HwMonitor", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
