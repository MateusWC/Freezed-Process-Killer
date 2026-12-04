using System.Text.Json;
using System.Text.Json.Serialization;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

public sealed class SettingsStore
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public SettingsStore()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FreezedProcessKiller");
        Directory.CreateDirectory(folder);
        FilePath = Path.Combine(folder, "settings.json");
    }

    public string FilePath { get; }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new AppSettings();

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), _jsonOptions)
                           ?? new AppSettings();
            return Normalize(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var normalized = Normalize(settings);
            var temporaryPath = FilePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(normalized, _jsonOptions));
            File.Move(temporaryPath, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience; a failure here must never take the app down.
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        settings.HangTimeoutSeconds = Math.Clamp(settings.HangTimeoutSeconds, 1, 300);
        settings.HistoryLimit = Math.Clamp(settings.HistoryLimit, 20, 500);
        settings.Target ??= string.Empty;
        return settings;
    }
}
