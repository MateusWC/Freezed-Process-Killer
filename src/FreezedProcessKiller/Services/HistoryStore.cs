using System.Text.Json;
using System.Text.Json.Serialization;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

public sealed class HistoryStore
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly int _limit;

    public HistoryStore(int limit)
    {
        _limit = Math.Clamp(limit, 20, 500);
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FreezedProcessKiller");
        Directory.CreateDirectory(folder);
        FilePath = Path.Combine(folder, "history.json");
    }

    public string FilePath { get; }

    public IReadOnlyList<ActivityEntry> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return Array.Empty<ActivityEntry>();

            var entries = JsonSerializer.Deserialize<List<ActivityEntry>>(File.ReadAllText(FilePath), _jsonOptions);
            return entries?
                .OrderByDescending(entry => entry.Timestamp)
                .Take(_limit)
                .ToList() ?? (IReadOnlyList<ActivityEntry>)Array.Empty<ActivityEntry>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<ActivityEntry>();
        }
    }

    public void Save(IEnumerable<ActivityEntry> entries)
    {
        try
        {
            var temporaryPath = FilePath + ".tmp";
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(entries.Take(_limit).ToList(), _jsonOptions));
            File.Move(temporaryPath, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // History persistence is best-effort.
        }
    }
}
