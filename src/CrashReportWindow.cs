using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UnpackStation.Localization;

namespace UnpackStation;

/// <summary>Report window for unhandled exceptions with copyable diagnostics.</summary>
public sealed class CrashReportWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly string _diagnostic;

    public CrashReportWindow(string message, string diagnostic)
    {
        _diagnostic = diagnostic;
        Title = LanguageText.Get("Crash_Title");
        Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/AppIcon-256.png"));
        Width = 680;
        Height = 460;
        MinWidth = 520;
        MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ExtendsContentIntoTitleBar = true;
        WindowBackdropType = Wpf.Ui.Controls.WindowBackdropType.Auto;
        SetResourceReference(BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");

        var grid = new Grid { Margin = new Thickness(16) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var titleBar = new Wpf.Ui.Controls.TitleBar { Title = Title, FontSize = 14 };
        titleBar.Icon = new Wpf.Ui.Controls.ImageIcon
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/AppIcon-256.png")),
            Margin = new Thickness(0, 0, -6, 0)
        };
        Grid.SetRow(titleBar, 0);
        grid.Children.Add(titleBar);

        var header = new Wpf.Ui.Controls.TextBlock
        {
            Text = message,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 8, 0, 12)
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var box = new Wpf.Ui.Controls.TextBox
        {
            Text = diagnostic,
            IsReadOnly = true,
            AcceptsReturn = true,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        box.SetResourceReference(TextBox.BackgroundProperty, "ControlFillColorDefaultBrush");
        box.SetResourceReference(TextBox.ForegroundProperty, "TextFillColorPrimaryBrush");
        box.SetResourceReference(TextBox.BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
        Grid.SetRow(box, 2);
        grid.Children.Add(box);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0)
        };

        var copy = new Wpf.Ui.Controls.Button
        {
            Content = LanguageText.Get("Crash_CopyButton"),
            Width = 190,
            Icon = new Wpf.Ui.Controls.SymbolIcon { Symbol = Wpf.Ui.Controls.SymbolRegular.Copy24 }
        };
        copy.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(_diagnostic);
                MessageBox.Show(this, LanguageText.Get("Crash_CopySuccess"), LanguageText.Get("App_Title"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, LanguageText.Get("Crash_CopyFailed", ex.Message), LanguageText.Get("App_Title"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };

        var close = new Wpf.Ui.Controls.Button
        {
            Content = LanguageText.Get("Crash_OKButton"),
            Width = 90,
            Margin = new Thickness(10, 0, 0, 0),
            Appearance = Wpf.Ui.Controls.ControlAppearance.Primary
        };
        close.Click += (_, _) => Close();

        buttons.Children.Add(copy);
        buttons.Children.Add(close);
        Grid.SetRow(buttons, 3);
        grid.Children.Add(buttons);

        Content = grid;
    }

    /// <summary>Builds the full text for "Copy diagnostic information": time, version, system, exception, and log location.</summary>
    internal static string BuildDiagnostic(string source, Exception ex, string logPath)
    {
        return $"""
            Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}
            Program: UnpackStation (.NET 10 / WPF x64)
            Version: {AppVersion.Tag}
            System: {Environment.OSVersion.VersionString}
            Source: {source}
            Crash log: {logPath}
            Process path: {Environment.ProcessPath ?? "Unknown"}

            {ex}
            """;
    }

    internal static string CrashLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UnpackStation", "crash.log");
}
