using System.ComponentModel;

namespace UnpackStation.Localization;

/// <summary>Binding source whose indexer returns the string for the current UI language.</summary>
public sealed class TranslationSource : INotifyPropertyChanged
{
    private TranslationSource() =>
        LanguageService.Instance.LanguageChanged += (_, _) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public static TranslationSource Instance { get; } = new();

    public string this[string key] => LanguageText.Get(key);

    public event PropertyChangedEventHandler? PropertyChanged;
}
