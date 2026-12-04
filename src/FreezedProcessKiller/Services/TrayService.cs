using System.Windows;
using System.Windows.Forms;

namespace FreezedProcessKiller.Services;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private bool _disposed;

    public TrayService(Action openRequested, Action exitRequested)
    {
        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Open Freezed Process Killer");
        openItem.Click += (_, _) => openRequested();
        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => exitRequested();

        menu.Items.Add(openItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Text = "Freezed Process Killer",
            ContextMenuStrip = menu,
            Icon = LoadIcon(),
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => openRequested();
    }

    public void ShowBalloon(string title, string message, bool warning)
    {
        if (_disposed)
            return;

        _notifyIcon.ShowBalloonTip(
            4000,
            title,
            message,
            warning ? ToolTipIcon.Warning : ToolTipIcon.Info);
    }

    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            if (resource is not null)
                return new System.Drawing.Icon(resource.Stream);

            return System.Drawing.SystemIcons.Application;
        }
        catch
        {
            return System.Drawing.SystemIcons.Application;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }
}
