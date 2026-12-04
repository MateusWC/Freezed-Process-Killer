using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FreezedProcessKiller.Services;

public sealed record ProcessEntry(
    int ProcessId,
    string Name,
    long WorkingSetBytes,
    bool HasWindow,
    ImageSource? Icon)
{
    public string WorkingSetText => Formatting.Bytes(WorkingSetBytes);
    public string DetailText => $"PID {ProcessId} · {WorkingSetText}";
}

public static class Formatting
{
    public static string Bytes(long value)
    {
        if (value <= 0)
            return "—";

        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double size = value;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        var number = size >= 100 || unit == 0
            ? size.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            : size.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        return $"{number} {units[unit]}";
    }

    public static string Count(long value)
        => value <= 0 ? "—" : value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    public static string Duration(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
            value = TimeSpan.Zero;

        return value.TotalHours >= 1
            ? $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}"
            : $"{value.Minutes:00}:{value.Seconds:00}";
    }
}

public static class ProcessCatalog
{
    private static readonly ProcessIconProvider Icons = new();

    public static Task<IReadOnlyList<ProcessEntry>> GetProcessesAsync(
        bool onlyWindowed,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<ProcessEntry>>(() =>
        {
            var entries = new List<ProcessEntry>();

            foreach (var process in System.Diagnostics.Process.GetProcesses())
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                try
                {
                    var processId = process.Id;
                    var name = process.ProcessName;
                    var hasWindow = process.MainWindowHandle != 0;
                    if (onlyWindowed && !hasWindow)
                        continue;

                    string? path = null;
                    try
                    {
                        path = process.MainModule?.FileName;
                    }
                    catch
                    {
                    }

                    long workingSet = 0;
                    try
                    {
                        workingSet = process.WorkingSet64;
                    }
                    catch
                    {
                    }

                    entries.Add(new ProcessEntry(
                        processId,
                        name,
                        workingSet,
                        hasWindow,
                        Icons.GetIcon(path)));
                }
                catch
                {
                    // Protected system processes can disappear or deny access mid-enumeration.
                }
                finally
                {
                    process.Dispose();
                }
            }

            return entries
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.ProcessId)
                .ToList();
        }, cancellationToken);
    }
}

internal sealed class ProcessIconProvider
{
    private readonly Dictionary<string, ImageSource?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();

    public ImageSource? GetIcon(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            return null;

        lock (_sync)
        {
            if (_cache.TryGetValue(executablePath, out var cached))
                return cached;

            var image = ExtractIcon(executablePath);
            _cache[executablePath] = image;
            return image;
        }
    }

    private static ImageSource? ExtractIcon(string executablePath)
    {
        try
        {
            if (!File.Exists(executablePath))
                return null;

            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(executablePath);
            if (icon is null)
                return null;

            var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
    }
}
