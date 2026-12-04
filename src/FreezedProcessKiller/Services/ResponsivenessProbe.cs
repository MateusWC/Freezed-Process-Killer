using System.Text;
using FreezedProcessKiller.Infrastructure;

namespace FreezedProcessKiller.Services;

public readonly record struct ResponsivenessResult(
    bool HasVisibleWindows,
    bool IsHung,
    string? WindowTitle)
{
    public static ResponsivenessResult NoWindows { get; } = new(false, false, null);
}

/// <summary>
/// Evaluates whether a process owns a window that has stopped pumping messages.
/// It combines the shell's hung-window flag with an active no-op message probe,
/// which catches windows that froze while idle.
/// </summary>
public static class ResponsivenessProbe
{
    private const int ProbeTimeoutMilliseconds = 2000;
    private const int ErrorTimeout = 1460;

    public static ResponsivenessResult Evaluate(int processId)
    {
        var windows = new List<IntPtr>(8);

        NativeMethods.EnumWindows((handle, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(handle, out var owner);
            if (owner == processId && NativeMethods.IsWindowVisible(handle))
                windows.Add(handle);
            return true;
        }, IntPtr.Zero);

        if (windows.Count == 0)
            return ResponsivenessResult.NoWindows;

        // Prefer real application windows over invisible helper/tool windows.
        var meaningful = windows.Where(IsMeaningfulWindow).ToList();
        var candidates = meaningful.Count > 0 ? meaningful : windows;

        var isHung = false;
        var title = string.Empty;

        foreach (var window in candidates.Take(4))
        {
            if (string.IsNullOrWhiteSpace(title))
                title = GetWindowTitle(window) ?? string.Empty;

            if (NativeMethods.IsHungAppWindow(window) || !IsResponding(window))
            {
                isHung = true;
                break;
            }
        }

        return new ResponsivenessResult(
            true,
            isHung,
            string.IsNullOrWhiteSpace(title) ? null : title);
    }

    /// <summary>
    /// Actively sends a no-op message to the window. A live message pump answers in
    /// microseconds; a frozen one hits the timeout. This catches windows that the
    /// shell has not marked as hung yet (for example, a window frozen while idle).
    /// </summary>
    private static bool IsResponding(IntPtr window)
    {
        var result = NativeMethods.SendMessageTimeout(
            window,
            NativeMethods.WM_NULL,
            IntPtr.Zero,
            IntPtr.Zero,
            NativeMethods.SMTO_ABORTIFHUNG | NativeMethods.SMTO_BLOCK,
            ProbeTimeoutMilliseconds,
            out _);

        if (result != IntPtr.Zero)
            return true;

        // Only an actual timeout means the message pump is stuck. Access denied
        // (elevated processes) or a destroyed window must not trigger a kill.
        return System.Runtime.InteropServices.Marshal.GetLastWin32Error() != ErrorTimeout;
    }

    private static bool IsMeaningfulWindow(IntPtr handle)
    {
        var titleLength = NativeMethods.GetWindowTextLength(handle);
        if (titleLength == 0)
            return false;

        var extendedStyle = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        return (extendedStyle & NativeMethods.WS_EX_TOOLWINDOW) == 0;
    }

    private static string? GetWindowTitle(IntPtr handle)
    {
        var length = NativeMethods.GetWindowTextLength(handle);
        if (length <= 0)
            return null;

        var buffer = new StringBuilder(length + 1);
        return NativeMethods.GetWindowText(handle, buffer, buffer.Capacity) > 0
            ? buffer.ToString()
            : null;
    }
}
