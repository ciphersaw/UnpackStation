using System.ComponentModel;
using System.IO;

namespace UnpackStation.Services;

/// <summary>How the parent folder of the default output directory is chosen.</summary>
public enum DefaultOutputMode
{
    /// <summary>Use the directory containing the installer package; no value to fill in.</summary>
    PackageDirectory,

    /// <summary>Use a user-chosen parent folder; the detected package name is appended as a subdirectory.</summary>
    CustomDirectory
}

/// <summary>
/// Persisted preference for the default extraction location. "Follow the package directory" keeps the
/// original behavior; "Custom directory" makes every package extract into customPath\packageName.
/// The preference only sets the default: the output folder on the main window can still be changed.
/// </summary>
public sealed class DefaultOutputSettings : INotifyPropertyChanged
{
    private readonly bool _persist;
    private DefaultOutputMode _mode = DefaultOutputMode.PackageDirectory;
    private string _customPath = string.Empty;

    private DefaultOutputSettings(bool persist)
    {
        _persist = persist;
        if (persist)
        {
            Load();
        }
    }

    public static DefaultOutputSettings Instance { get; } = new(true);

    /// <summary>An in-memory instance for tests; it never reads or writes the user's settings file.</summary>
    internal static DefaultOutputSettings CreateTransient() => new(false);

    /// <summary>Raised whenever the mode or the custom path changes, so the default output directory can be recomputed.</summary>
    public event EventHandler? SettingsChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    public DefaultOutputMode Mode
    {
        get => _mode;
        set
        {
            if (value is not (DefaultOutputMode.PackageDirectory or DefaultOutputMode.CustomDirectory) || _mode == value)
            {
                return;
            }

            _mode = value;
            Persist();
            NotifyChanged();
        }
    }

    public string CustomPath
    {
        get => _customPath;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(_customPath, next, StringComparison.Ordinal))
            {
                return;
            }

            _customPath = next;
            Persist();
            NotifyChanged();
        }
    }

    public bool IsCustomMode => _mode == DefaultOutputMode.CustomDirectory;

    public bool ShowInvalidPathHint => IsCustomMode && NormalizeCustomPath(_customPath) is null;

    /// <summary>The normalized custom parent folder, or null when it cannot be used.</summary>
    public string? CustomBaseDirectory => NormalizeCustomPath(_customPath);

    /// <summary>The parent folder used for the default output directory of a newly selected package.</summary>
    public string ResolveBaseDirectory(string sourcePath) => ResolveBaseDirectory(sourcePath, _mode, _customPath);

    /// <summary>Pure decision behind <see cref="ResolveBaseDirectory(string)"/>, kept separate for testing.</summary>
    internal static string ResolveBaseDirectory(string sourcePath, DefaultOutputMode mode, string? customPath)
    {
        if (mode == DefaultOutputMode.CustomDirectory)
        {
            var custom = NormalizeCustomPath(customPath);
            if (custom is not null)
            {
                return custom;
            }
        }

        return OutputDirectoryResolver.Resolve(sourcePath);
    }

    /// <summary>Accepts absolute, well-formed directory paths only; a path occupied by a file is not usable.</summary>
    internal static string? NormalizeCustomPath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            var input = value.Trim();
            if (!Path.IsPathRooted(input))
            {
                return null;
            }

            var full = Path.GetFullPath(input);
            if (File.Exists(full))
            {
                return null;
            }

            var trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var rootLength = Path.GetPathRoot(full)?
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length ?? 0;
            // "D:\" must stay rooted; trimming it to "D:" would turn it into a relative path
            return trimmed.Length <= rootLength ? full : trimmed;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private void Load()
    {
        var output = AppSettingsStore.Load().DefaultOutput;
        if (Enum.TryParse<DefaultOutputMode>(output?.Mode, ignoreCase: true, out var mode) &&
            mode is DefaultOutputMode.PackageDirectory or DefaultOutputMode.CustomDirectory)
        {
            _mode = mode;
        }

        _customPath = output?.CustomPath ?? string.Empty;
    }

    private void Persist()
    {
        if (!_persist)
        {
            return;
        }

        AppSettingsStore.Update(data =>
        {
            data.DefaultOutput!.Mode = _mode.ToString();
            data.DefaultOutput.CustomPath = _customPath;
        });
    }

    private void NotifyChanged()
    {
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(CustomPath));
        OnPropertyChanged(nameof(IsCustomMode));
        OnPropertyChanged(nameof(ShowInvalidPathHint));
        OnPropertyChanged(nameof(CustomBaseDirectory));
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
