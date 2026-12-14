using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace UnpackStation.Localization;

/// <summary>Available UI language. Display names are intentionally written in their own language.</summary>
public sealed record LanguageOption(string Code, string DisplayName);

/// <summary>Selects, persists and broadcasts the UI language for the whole application.</summary>
public sealed class LanguageService : INotifyPropertyChanged
{
    private const string DefaultLanguage = "en-US";
    private const string ChineseLanguage = "zh-CN";

    private string _currentCode = DefaultLanguage;

    private LanguageService()
    {
        Languages = Array.AsReadOnly(new[]
        {
            new LanguageOption(DefaultLanguage, LanguageText.GetForLanguage(DefaultLanguage, "Language_English")),
            new LanguageOption(ChineseLanguage, LanguageText.GetForLanguage(ChineseLanguage, "Language_Chinese"))
        });
    }

    public static LanguageService Instance { get; } = new();

    public IReadOnlyList<LanguageOption> Languages { get; }

    public string CurrentCode
    {
        get => _currentCode;
        set
        {
            if (IsSupported(value))
            {
                SetLanguage(value);
            }
            else
            {
                OnPropertyChanged(nameof(CurrentCode));
            }
        }
    }

    public LanguageOption CurrentLanguage =>
        Languages.First(language => string.Equals(language.Code, _currentCode, StringComparison.OrdinalIgnoreCase));

    /// <summary>Neutral English until the application selects a language at startup; keeps tests and library code deterministic.</summary>
    public CultureInfo CurrentUICulture => IsInitialized
        ? CultureInfo.CurrentUICulture
        : CultureInfo.GetCultureInfo(DefaultLanguage);

    private bool IsInitialized { get; set; }

    public event EventHandler? LanguageChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Applies the saved choice, or follows the system UI culture on first run.</summary>
    public void Initialize()
    {
        var saved = LoadSavedLanguage();
        IsInitialized = true;
        Apply(saved ?? DetectSystemLanguage(), persist: false, force: true);
    }

    /// <summary>Applies a language and, by default, saves it for the next launch.</summary>
    public void SetLanguage(string languageCode, bool persist = true)
    {
        if (!IsSupported(languageCode))
        {
            return;
        }

        Apply(languageCode, persist);
    }

    private void Apply(string languageCode, bool persist, bool force = false)
    {
        if (!force && string.Equals(_currentCode, languageCode, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _currentCode = languageCode;
        var culture = CultureInfo.GetCultureInfo(languageCode);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;

        if (persist)
        {
            SaveLanguage(languageCode);
        }

        LanguageChanged?.Invoke(this, EventArgs.Empty);
        OnPropertyChanged(nameof(CurrentCode));
        OnPropertyChanged(nameof(CurrentLanguage));
    }

    private static bool IsSupported(string? languageCode) =>
        languageCode is not null &&
        (string.Equals(languageCode, DefaultLanguage, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(languageCode, ChineseLanguage, StringComparison.OrdinalIgnoreCase));

    private static string DetectSystemLanguage() =>
        CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? ChineseLanguage
            : DefaultLanguage;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UnpackStation", "language.json");

    private static string? LoadSavedLanguage()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return null;
            }

            var settings = JsonSerializer.Deserialize<LanguageSettings>(File.ReadAllText(SettingsPath));
            return IsSupported(settings?.Language) ? settings!.Language : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void SaveLanguage(string languageCode)
    {
        try
        {
            var path = SettingsPath;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, JsonSerializer.Serialize(new LanguageSettings(languageCode)));
        }
        catch (Exception)
        {
            // Language choice is a preference; never break the app when the profile is not writable.
        }
    }

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private sealed record LanguageSettings(string Language);
}
