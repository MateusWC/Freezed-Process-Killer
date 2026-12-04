using System.Diagnostics;

namespace FreezedProcessKiller.Services;

/// <summary>
/// Safe wrappers around <see cref="Process"/> members that can throw when a process
/// exits mid-read or when it runs at a higher integrity level.
/// </summary>
internal static class ProcessAccess
{
    public static string DisplayName(string target)
    {
        var name = ProcessResolver.NormalizeName(target);
        if (string.IsNullOrWhiteSpace(name))
            name = target.Trim();

        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? name
            : $"{name}.exe";
    }

    public static string SafeProcessName(Process process)
    {
        try
        {
            return process.ProcessName;
        }
        catch
        {
            return "process";
        }
    }

    public static int SafeProcessId(Process process)
    {
        try
        {
            return process.Id;
        }
        catch
        {
            return 0;
        }
    }

    public static long SafeWorkingSet(Process process)
    {
        try
        {
            return process.WorkingSet64;
        }
        catch
        {
            return 0;
        }
    }

    public static int SafeThreadCount(Process process)
    {
        try
        {
            return process.Threads.Count;
        }
        catch
        {
            return 0;
        }
    }

    public static int SafeHandleCount(Process process)
    {
        try
        {
            return process.HandleCount;
        }
        catch
        {
            return 0;
        }
    }

    public static string? SafeMainWindowTitle(Process process)
    {
        try
        {
            return process.MainWindowTitle;
        }
        catch
        {
            return null;
        }
    }

    public static string? SafeExecutablePath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    public static TimeSpan TryGetCpuTime(Process process)
    {
        try
        {
            return process.TotalProcessorTime;
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    public static bool SafeHasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch
        {
            return true;
        }
    }
}
