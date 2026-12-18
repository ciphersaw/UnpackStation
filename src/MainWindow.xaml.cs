using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using UnpackStation.Localization;
using UnpackStation.Services;
using UnpackStation.ViewModels;
using Wpf.Ui.Extensions;

namespace UnpackStation;

/// <summary>Main window: only translates UI events into ViewModel calls; no business logic here.</summary>
public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly Wpf.Ui.SnackbarService _snackbar = new();
    private readonly MainViewModel _viewModel;
    private SettingsWindow? _settingsWindow;
    private DateTime _settingsDismissedAt;
    private bool _systemThemeWatcherActive;

    private MainViewModel ViewModel => _viewModel;

    public MainWindow()
    {
        ThemeService.Instance.ThemeChanged += OnThemeChanged;
        ApplyThemePreference(ThemeService.Instance.CurrentMode);
        InitializeComponent();

        _viewModel = new MainViewModel();
        Closed += (_, _) =>
        {
            if (_systemThemeWatcherActive)
            {
                Wpf.Ui.Appearance.SystemThemeWatcher.UnWatch(this);
                _systemThemeWatcherActive = false;
            }

            ThemeService.Instance.ThemeChanged -= OnThemeChanged;
            _viewModel.Dispose();
        };
        // Activating the main window dismisses the non-modal settings window.
        // SettingsWindow.OnClosing activates its owner, so this handler does not
        // need to restore focus itself and must not close a window already closing.
        Activated += (_, _) =>
        {
            if (_settingsWindow is { IsLoaded: true, IsClosing: false } window)
            {
                _settingsDismissedAt = DateTime.UtcNow;
                window.Close();
            }
        };

        _snackbar.SetSnackbarPresenter(RootSnackbarPresenter);

        _viewModel.NoticeRequested += message =>
            _snackbar.Show(LanguageText.Get("App_Title"), message, Wpf.Ui.Controls.ControlAppearance.Caution, TimeSpan.FromSeconds(6));
        _viewModel.OpenOutputRequested += path =>
        {
            try
            {
                // ShellExecute resolves extensionless paths via PATHEXT: "uniclash-setup" can be
                // mistaken for the neighbouring "uniclash-setup.exe". Open Explorer explicitly and
                // only when the directory really exists, so no extracted program is ever launched.
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                {
                    _viewModel.AppendLog(LanguageText.Get("Log_OutputMissing", path));
                    return;
                }

                var fullPath = Path.GetFullPath(path);
                var startInfo = new ProcessStartInfo("explorer.exe")
                {
                    UseShellExecute = true
                };
                startInfo.ArgumentList.Add(fullPath);
                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                _viewModel.AppendLog(LanguageText.Get("Log_OpenOutputFailed", ex.Message));
            }
        };
        _viewModel.DiagnosticCopyRequested += text =>
        {
            try
            {
                Clipboard.SetText(text);
                _viewModel.AppendLog(LanguageText.Get("Log_DiagnosticsCopied"));
            }
            catch (Exception ex)
            {
                _viewModel.AppendLog(LanguageText.Get("Log_DiagnosticsCopyFailed", ex.Message));
            }
        };
        DataContext = _viewModel;

        _viewModel.AppendLog(LanguageText.Get("Log_StartupEngines"));
        _viewModel.AppendLog(LanguageText.Get("Log_StartupSafety"));
    }

    private void OnThemeChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(
            new Action(() => ApplyThemePreference(ThemeService.Instance.CurrentMode)),
            System.Windows.Threading.DispatcherPriority.Render);

    private void ApplyThemePreference(AppThemeMode mode)
    {
        if (mode == AppThemeMode.FollowSystem)
        {
            if (!_systemThemeWatcherActive)
            {
                Wpf.Ui.Appearance.SystemThemeWatcher.Watch(
                    this, Wpf.Ui.Controls.WindowBackdropType.Mica);
                _systemThemeWatcherActive = true;

                // Watch applies the system theme only when it has no observed windows. When
                // returning from an explicit theme the window is already loaded, so refresh here.
                if (IsLoaded)
                {
                    ThemeAppearance.Apply(mode);
                }
            }

            return;
        }

        if (_systemThemeWatcherActive)
        {
            Wpf.Ui.Appearance.SystemThemeWatcher.UnWatch(this);
            _systemThemeWatcherActive = false;
        }

        ThemeAppearance.Apply(mode);
    }

    private void DropZone_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            DropZone.SetResourceReference(Border.BorderBrushProperty, "SystemAccentColorPrimaryBrush");
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void DropZone_DragOver(object sender, DragEventArgs e) => DropZone_DragEnter(sender, e);

    private void DropZone_DragLeave(object sender, DragEventArgs e)
    {
        DropZone.ClearValue(Border.BorderBrushProperty);
        e.Handled = true;
    }

    private void DropZone_Drop(object sender, DragEventArgs e)
    {
        DropZone.ClearValue(Border.BorderBrushProperty);
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
        {
            return;
        }

        // Only one installer package at a time; when several are dropped, take the first and note it in the log
        if (paths.Length > 1)
        {
            ViewModel.AppendLog(LanguageText.Get("Log_MultipleDrops", paths.Length));
        }

        ViewModel.SetSourceFile(paths[0]);
        e.Handled = true;
    }

    private void DropZone_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            ViewModel.AppendLog(LanguageText.Get("Log_BusySource"));
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = LanguageText.Get("FileDialog_Title"),
            Filter = LanguageText.Get("FileDialog_Filter"),
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
        {
            ViewModel.SetSourceFile(dialog.FileName);
        }
    }

    private void BrowseOutput_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            return;
        }

        var dialog = new OpenFolderDialog
        {
            Title = LanguageText.Get("FolderDialog_Title"),
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(ViewModel.OutputDir) && Directory.Exists(ViewModel.OutputDir))
        {
            dialog.InitialDirectory = ViewModel.OutputDir;
        }

        if (dialog.ShowDialog(this) == true)
        {
            ViewModel.SetOutputDir(dialog.FolderName);
        }
    }

    private void LogBox_TextChanged(object sender, TextChangedEventArgs e) => LogBox.ScrollToEnd();

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        // Non-modal: the main window stays usable and activating it closes the settings window.
        // Activating the main window happens before this click, so a just-dismissed window must not reopen.
        if (DateTime.UtcNow - _settingsDismissedAt < TimeSpan.FromMilliseconds(500))
        {
            return;
        }

        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow { Owner = this };
        window.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = window;
        window.Show();
    }
}
