using System.Text.Json;
using ChipBottom.ChipCore.Screen;

namespace ChipBottom.App.Services;

public sealed class AppSettings
{
    public string DataDirectory { get; set; } = "";
    public int RequestIntervalMs { get; set; } = 400;
    public int BoardPages { get; set; } = 1;
    public int MaxKlineFetch { get; set; } = 15;
    public TightRuleOptions Rules { get; set; } = TightRuleOptions.CreateDefault();
}

public static class AppSettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChipBottom",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, Json));
    }
}
