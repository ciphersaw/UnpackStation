using System.Windows;

namespace UnpackStation;

/// <summary>About window with bundled engine license notices.</summary>
public partial class AboutWindow : Wpf.Ui.Controls.FluentWindow
{
    public AboutWindow()
    {
        InitializeComponent();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
