using System.Globalization;
using System.Resources;

namespace UnpackStation.Localization;

/// <summary>Access to UI strings from both XAML bindings and code, without referencing UI types.</summary>
public static class LanguageText
{
    private const string NeutralLanguage = "en-US";
    private static readonly ResourceManager Resources =
        new("UnpackStation.Resources.Strings", typeof(LanguageText).Assembly);

    /// <summary>Gets a string in the language currently selected for the UI.</summary>
    public static string Get(string key, params object?[] args) =>
        Get(LanguageService.Instance.CurrentUICulture, key, args);

    /// <summary>Gets a string in an explicit language. Used by tests to avoid changing process-wide culture.</summary>
    public static string GetForLanguage(string languageCode, string key, params object?[] args)
    {
        var culture = string.Equals(languageCode, NeutralLanguage, StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo(NeutralLanguage)
            : CultureInfo.GetCultureInfo(languageCode);
        return Get(culture, key, args);
    }

    private static string Get(CultureInfo culture, string key, object?[] args)
    {
        var template = Resources.GetString(key, culture) ?? key;
        return args.Length == 0 ? template : string.Format(culture, template, args);
    }
}
