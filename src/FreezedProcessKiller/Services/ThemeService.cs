using System.Windows;
using Microsoft.Win32;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

public sealed class ThemeService
{
    private readonly Application _application;

    public ThemeService(Application application, AppTheme preference)
    {
        _application = application;
        Apply(preference);
    }

    public AppTheme Preference { get; private set; }
    public bool IsDark { get; private set; }

    public event EventHandler? Changed;

    public void Apply(AppTheme preference)
    {
        Preference = preference;
        IsDark = preference switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => SystemPrefersDark()
        };

        var palette = new ResourceDictionary
        {
            Source = new Uri(
                $"pack://application:,,,/FreezedProcessKiller;component/Themes/Palette.{(IsDark ? "Dark" : "Light")}.xaml",
                UriKind.Absolute)
        };

        var dictionaries = _application.Resources.MergedDictionaries;
        if (dictionaries.Count > 0)
            dictionaries[0] = palette;
        else
            dictionaries.Add(palette);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle() => Apply(IsDark ? AppTheme.Light : AppTheme.Dark);

    private static bool SystemPrefersDark()
    {
        try
        {
            var value = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",
                1);

            return value is int lightTheme && lightTheme == 0;
        }
        catch
        {
            return false;
        }
    }
}
