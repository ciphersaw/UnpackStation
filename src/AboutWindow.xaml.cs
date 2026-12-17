using System.Windows;
using UnpackStation.Localization;

namespace UnpackStation;

/// <summary>About window with the project license and bundled engine license notices.</summary>
public partial class AboutWindow : Wpf.Ui.Controls.FluentWindow
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionTextBlock.Text = LanguageText.Get("About_Version", AppVersion.Tag);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
