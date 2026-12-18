using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using UnpackStation.Localization;
using UnpackStation.Services;

namespace UnpackStation;

/// <summary>Non-modal settings window, dismissed when the main window becomes active.</summary>
public partial class SettingsWindow : Wpf.Ui.Controls.FluentWindow
{
    /// <summary>True once closing has started; the owner must not call Close() again while it is being activated.</summary>
    internal bool IsClosing { get; private set; }

    public SettingsWindow() => InitializeComponent();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
        {
            return;
        }

        IsClosing = true;

        // WPF breaks the owner focus chain when a modal dialog (About) was opened
        // from this owned window and then closed: closing this window can leave the
        // main window deactivated and behind other apps. Activate the owner before
        // this window disappears so the foreground window is already correct.
        Owner?.Activate();
    }

    /// <summary>Flushes the typed path when the window is closed with Esc or the title bar button (no focus change).</summary>
    protected override void OnClosed(EventArgs e)
    {
        CustomPathBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        base.OnClosed(e);
    }

    private void BrowseCustomPath_Click(object sender, RoutedEventArgs e)
    {
        var settings = DefaultOutputSettings.Instance;
        var dialog = new OpenFolderDialog
        {
            Title = LanguageText.Get("FolderDialog_DefaultOutput_Title"),
            Multiselect = false
        };

        var current = settings.CustomBaseDirectory;
        if (current is not null && Directory.Exists(current))
        {
            dialog.InitialDirectory = current;
        }
        else if (Directory.Exists(settings.CustomPath))
        {
            dialog.InitialDirectory = settings.CustomPath;
        }

        if (dialog.ShowDialog(this) == true)
        {
            settings.CustomPath = dialog.FolderName;
        }
    }

    private void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

/// <summary>Binds a RadioButton group to an enum property; unchecking a button does not write back.</summary>
public sealed class EnumBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not null && parameter is not null &&
        string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true && parameter is not null &&
        Enum.TryParse(typeof(DefaultOutputMode), parameter.ToString(), ignoreCase: true, out var mode)
            ? mode
            : Binding.DoNothing;
}
