using System.ComponentModel;

namespace UnpackStation.Services;

/// <summary>Application color theme preference.</summary>
public enum AppThemeMode
{
    Dark,
    Light,
    FollowSystem
}

/// <summary>Selects, persists and broadcasts the application theme for the whole application.</summary>
public sealed class ThemeService : INotifyPropertyChanged
{
    private readonly bool _persist;
    private AppThemeMode _currentMode = AppThemeMode.FollowSystem;

    private ThemeService(bool persist) => _persist = persist;

    public static ThemeService Instance { get; } = new(true);

    /// <summary>An in-memory instance for tests; it never reads or writes the user's settings file.</summary>
    internal static ThemeService CreateTransient() => new(false);

    public AppThemeMode CurrentMode
    {
        get => _currentMode;
        set => Apply(value, persist: true);
    }

    public event EventHandler? ThemeChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Applies the saved choice, or follows the system on first run.</summary>
    public void Initialize()
    {
        var saved = LoadSavedMode();
        Apply(saved ?? AppThemeMode.FollowSystem, persist: false, force: true);
    }

    private static bool IsSupported(AppThemeMode mode) =>
        mode is AppThemeMode.Dark or AppThemeMode.Light or AppThemeMode.FollowSystem;

    private void Apply(AppThemeMode mode, bool persist, bool force = false)
    {
        if (!IsSupported(mode) || (!force && _currentMode == mode))
        {
            return;
        }

        _currentMode = mode;
        if (persist && _persist)
        {
            SaveMode(mode);
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
        OnPropertyChanged(nameof(CurrentMode));
    }

    private static AppThemeMode? LoadSavedMode()
    {
        var saved = AppSettingsStore.Load().Theme;
        return Enum.TryParse<AppThemeMode>(saved, ignoreCase: true, out var mode) && IsSupported(mode)
            ? mode
            : null;
    }

    private static void SaveMode(AppThemeMode mode) =>
        AppSettingsStore.Update(data => data.Theme = mode.ToString());

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
