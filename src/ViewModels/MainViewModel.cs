using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnpackStation.Localization;
using UnpackStation.Models;
using UnpackStation.Services;

namespace UnpackStation.ViewModels;

/// <summary>Main window state and commands. Depends only on Services and references no UI types.</summary>
public partial class MainViewModel : ObservableObject, IDisposable
{
    private const string EnglishWarningPrefix = "Warning: ";
    private const string RestartRequiredDetail =
        "Warning: the system indicates a restart is required to finish configuration, but the files have been extracted.";

    private static readonly Regex FileCountDetail = new(@"^(\d+) / (\d+) files$");
    private static readonly Regex FilesDetail = new(@"^(\d+) files$");
    private static readonly Regex IdentifiedFormatDetail = new(@"^Identified as a (.+) installer package$");

    private readonly StringBuilder _logBuilder = new();
    private readonly DefaultOutputSettings _outputSettings;
    private CancellationTokenSource? _cts;
    private int _lastProgressBucket = -1;
    private string _lastStatusMessage = string.Empty;
    private string _stageKey = "Stage_Ready";
    private string _statusKey = "Status_Ready";
    private object?[] _statusArgs = [];
    private string? _rawStatus;
    private long _fileSize = -1;

    // After a file is selected, the package layout is read asynchronously; generation discards stale results from a previously selected file
    private int _sourceGeneration;
    private bool _outputDirManuallySet;
    private string? _derivedLeafName;
    private Task? _inspectTask;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyPropertyChangedFor(nameof(DropZoneText))]
    private string? sourcePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DropZoneText))]
    private string fileInfoText = string.Empty;

    [ObservableProperty] private string outputDir = string.Empty;
    [ObservableProperty] private int progressValue;
    [ObservableProperty] private bool isProgressIndeterminate;
    [ObservableProperty] private string progressText = "—";

    // Structured package properties shown in the info card instead of raw log text
    [ObservableProperty] private string packageFormat = "—";
    [ObservableProperty] private string packageEngine = "—";
    [ObservableProperty] private string entryCount = "—";
    [ObservableProperty] private string installPath = "—";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarning))]
    private string warningText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditPaths), nameof(CanCancel))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(CancelCommand))]
    private bool isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenOutputCommand))]
    private bool canOpenOutput;

    public MainViewModel() : this(DefaultOutputSettings.Instance)
    {
    }

    internal MainViewModel(DefaultOutputSettings outputSettings)
    {
        _outputSettings = outputSettings;
        FileInfoText = LanguageText.Get("FileInfo_None");
        LanguageService.Instance.LanguageChanged += OnLanguageChanged;
        _outputSettings.SettingsChanged += OnDefaultOutputSettingsChanged;
    }

    /// <summary>Raised when the UI needs to show a notice, so the ViewModel does not reference MessageBox directly.</summary>
    public event Action<string>? NoticeRequested;

    /// <summary>Requests the UI to open the output directory after a successful extraction; the UI only calls Explorer and never runs any extracted program.</summary>
    public event Action<string>? OpenOutputRequested;

    /// <summary>Requests the UI to put diagnostic information on the clipboard; the ViewModel references no UI types.</summary>
    public event Action<string>? DiagnosticCopyRequested;

    /// <summary>Prompt shown before a file is selected, then the file path and size.</summary>
    public string DropZoneText => SourcePath is null
        ? LanguageText.Get("Main_DropZone_Prompt")
        : FileInfoText;

    /// <summary>Current stage label, re-evaluated whenever the UI language changes.</summary>
    public string StageText => LanguageText.Get(_stageKey);

    /// <summary>Current short status; empty while no status needs to be shown.</summary>
    public string StatusText => _rawStatus ??
        (_statusKey.Length == 0 ? string.Empty : LanguageText.Get(_statusKey, _statusArgs));

    /// <summary>The warning row is only shown when probing reported a fallback reason.</summary>
    public bool HasWarning => !string.IsNullOrWhiteSpace(WarningText);

    /// <summary>Log text, accumulated with a StringBuilder to avoid memory churn from line-by-line concatenation.</summary>
    public string LogText => _logBuilder.ToString();

    /// <summary>The most recent diagnostic information, used by the "Copy diagnostics" button.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyDiagnosticCommand))]
    private string lastDiagnostic = string.Empty;

    /// <summary>Copying is not allowed when there is no diagnostic information.</summary>
    public bool CanCopyDiagnostic => !string.IsNullOrWhiteSpace(LastDiagnostic);

    /// <summary>Paths cannot be changed during extraction.</summary>
    public bool CanEditPaths => !IsBusy;

    /// <summary>The "Cancel" button is unavailable when no task is running.</summary>
    public bool CanCancel => IsBusy;

    private bool CanStart => SourcePath is not null && !IsBusy;

    public void Dispose()
    {
        LanguageService.Instance.LanguageChanged -= OnLanguageChanged;
        _outputSettings.SettingsChanged -= OnDefaultOutputSettingsChanged;
    }

    /// <summary>Sets the source file path passed in by the UI (drag-and-drop or file dialog).</summary>
    public void SetSourceFile(string path)
    {
        if (IsBusy)
        {
            AppendLog(LanguageText.Get("Log_BusySource"));
            return;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            AppendLog(LanguageText.Get("Log_InvalidPath", ex.Message));
            NoticeRequested?.Invoke(LanguageText.Get("Notice_InvalidPath"));
            return;
        }

        var extension = Path.GetExtension(fullPath);
        if (!IsSupported(extension))
        {
            AppendLog(LanguageText.Get("Log_UnsupportedType", extension));
            NoticeRequested?.Invoke(LanguageText.Get("Notice_UnsupportedType"));
            return;
        }

        if (!File.Exists(fullPath))
        {
            AppendLog(LanguageText.Get("Log_FileNotFound", fullPath));
            NoticeRequested?.Invoke(LanguageText.Get("Notice_FileNotFound"));
            return;
        }

        SourcePath = fullPath;
        ApplyInspection(null);
        CanOpenOutput = false;
        ProgressValue = 0;
        ProgressText = "—";
        IsProgressIndeterminate = false;
        SetStage("Stage_Ready");
        SetStatus("Status_Ready");
        LastDiagnostic = string.Empty;
        _outputDirManuallySet = false;
        _derivedLeafName = null;
        _fileSize = -1;
        var generation = ++_sourceGeneration;

        try
        {
            _fileSize = new FileInfo(fullPath).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppendLog(LanguageText.Get("Log_ReadSizeFailed", ex.Message));
        }

        FileInfoText = FormatFileInfoText();
        AppendLogSection(LanguageText.Get("Log_PackageSection", Path.GetFileName(fullPath)));
        AppendLog(LanguageText.Get("Log_SelectedFile", fullPath));

        // Reset to the default directory when a new file is selected; a manually edited output directory is not kept, so behavior is predictable.
        // First provide an immediately usable fallback, then asynchronously read the package layout to decide whether to add a layer.
        try
        {
            OutputDir = _outputSettings.ResolveBaseDirectory(fullPath);
            AppendLog(LanguageText.Get("Log_InitialOutputDir", OutputDir));
            SetStatus("Status_ReadingPackage");
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            OutputDir = string.Empty;
            _inspectTask = null;
            SetStatus("Status_OutputDirManual");
            AppendLog(LanguageText.Get("Log_DefaultOutputFailed", ex.Message));
            NoticeRequested?.Invoke(LanguageText.Get("Notice_DefaultOutputFailed"));
            return;
        }

        _inspectTask = InspectDefaultOutputAsync(fullPath, generation);
    }

    /// <summary>
    /// Asynchronously reads the package's default install location / entry structure and adds a layer under the configured default parent folder when needed.
    /// If probing fails or the file has changed, always keep the current default directory; never block use because of metadata reading.
    /// </summary>
    private async Task InspectDefaultOutputAsync(string fullPath, int generation)
    {
        try
        {
            var plan = await DefaultOutputResolver.InspectAsync(fullPath, CancellationToken.None);
            if (generation != _sourceGeneration)
            {
                return;
            }

            _derivedLeafName = plan.LeafName;
            if (_outputDirManuallySet)
            {
                // The user chose a different parent folder; keep that choice but re-attach the name detected from the package.
                var updated = AppendDerivedLeaf(OutputDir);
                if (!string.Equals(updated, OutputDir, StringComparison.OrdinalIgnoreCase))
                {
                    OutputDir = updated;
                    AppendLog(LanguageText.Get("Log_AddedDerivedLeaf", OutputDir));
                }
            }
            else
            {
                // Recompute from the current setting as well, so a change made while probing is honored.
                OutputDir = AppendDerivedLeaf(_outputSettings.ResolveBaseDirectory(fullPath));
            }

            ApplyInspection(plan.Info);

            foreach (var note in plan.Notes)
            {
                AppendLog(note);
            }

            AppendLog(LanguageText.Get("Log_CurrentOutputDir", OutputDir));
            SetStatus("Status_ReadyToStart");
        }
        catch (Exception ex)
        {
            if (generation != _sourceGeneration)
            {
                return;
            }

            ApplyInspection(new PackageInspectionInfo
            {
                Decision = "Unavailable",
                Warning = ex.Message
            });
            AppendLog(LanguageText.Get("Log_ProbeFailed", ex.Message));
            SetStatus("Status_ReadyToStart");
        }
    }

    /// <summary>Sets the output directory from the UI folder dialog; the detected package directory name is kept under the newly chosen parent folder.</summary>
    public void SetOutputDir(string path)
    {
        if (IsBusy || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            OutputDir = AppendDerivedLeaf(fullPath);
            _outputDirManuallySet = true;
            AppendLog(LanguageText.Get("Log_SetOutputDir", OutputDir));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            AppendLog(LanguageText.Get("Log_InvalidOutputDir", ex.Message));
            NoticeRequested?.Invoke(LanguageText.Get("Notice_InvalidOutputDir"));
        }
    }

    /// <summary>Appends the name detected from the package to a folder chosen by the user, unless that folder already has this name.</summary>
    private string AppendDerivedLeaf(string baseDir)
    {
        var leaf = _derivedLeafName;
        if (string.IsNullOrWhiteSpace(leaf) || string.IsNullOrWhiteSpace(baseDir))
        {
            return baseDir;
        }

        var trimmed = baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(Path.GetFileName(trimmed), leaf, StringComparison.OrdinalIgnoreCase))
        {
            return baseDir;
        }

        var combined = DefaultOutputResolver.DecideOutputDir(baseDir, leaf, out var reason);
        if (string.Equals(combined, baseDir, StringComparison.OrdinalIgnoreCase))
        {
            AppendLog(LanguageText.Get("Log_CannotAddLeaf", leaf, reason));
        }
        return combined;
    }

    public void AppendLog(string message)
    {
        _logBuilder.Append('[').Append(DateTime.Now.ToString("HH:mm:ss")).Append("] ").AppendLine(message);
        OnPropertyChanged(nameof(LogText));
    }

    /// <summary>Starts a visually distinct block in the log for a newly selected package.</summary>
    private void AppendLogSection(string title)
    {
        const string rule = "============================================================";
        if (_logBuilder.Length > 0)
        {
            _logBuilder.AppendLine();
        }
        _logBuilder.AppendLine(rule);
        _logBuilder.AppendLine($"[{DateTime.Now:HH:mm:ss}] {title}");
        _logBuilder.AppendLine(rule);
        OnPropertyChanged(nameof(LogText));
    }

    /// <summary>Clears the log view; diagnostic copying is unaffected because it uses the last result.</summary>
    [RelayCommand]
    private void ClearLog()
    {
        _logBuilder.Clear();
        OnPropertyChanged(nameof(LogText));
    }

    /// <summary>Publishes the probe result to the info card; null clears it when a new file is selected.</summary>
    private void ApplyInspection(PackageInspectionInfo? info)
    {
        PackageFormat = info?.Format ?? "—";
        PackageEngine = info?.Engine ?? "—";
        EntryCount = info?.EntryCount ?? "—";
        InstallPath = info?.InstallPath ?? "—";
        WarningText = info?.Warning ?? string.Empty;
    }

    /// <summary>Starts extraction. The command is triggered by a button on the UI thread and returns to the UI thread after await.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task Start()
    {
        if (SourcePath is null || string.IsNullOrWhiteSpace(OutputDir))
        {
            NoticeRequested?.Invoke(LanguageText.Get("Notice_StartMissingPaths"));
            return;
        }

        // If probing the package layout has not finished when Start is clicked, wait for the result first to avoid extracting into an unexpected hierarchy from the fallback directory
        if (_inspectTask is { IsCompleted: false })
        {
            AppendLog(LanguageText.Get("Log_WaitingInspection"));
            await _inspectTask;
        }

        AppendLog(LanguageText.Get("Log_StartingExtraction", SourcePath));
        AppendLog(LanguageText.Get("Log_OutputTo", OutputDir));

        IsBusy = true;
        CanOpenOutput = false;
        ProgressValue = 0;
        IsProgressIndeterminate = true;
        ProgressText = "—";
        SetStage("Stage_Preparing");
        SetStatus(string.Empty);
        _lastProgressBucket = -1;
        _lastStatusMessage = string.Empty;

        using var cts = new CancellationTokenSource();
        _cts = cts;
        // Progress<T> is constructed on the UI thread, so its callback is marshaled back to the UI thread; log/progress updates never touch controls across threads
        var progress = new Progress<ExtractionProgress>(OnProgress);

        try
        {
            var extractor = ExtractorFactory.Create(SourcePath);
            var result = await extractor.ExtractAsync(SourcePath, OutputDir, progress, cts.Token);

            LastDiagnostic = ComposeDiagnostic(result.ErrorMessage, result.Diagnostic ?? string.Empty);
            IsProgressIndeterminate = false;

            if (result.Success)
            {
                ProgressValue = 100;
                ProgressText = "100%";
                SetStage("Stage_Completed");
                SetStatus("Status_FileCount", result.FileCount);
                CanOpenOutput = true;
                AppendLog(LanguageText.Get("Log_Done", result.FileCount));
                AppendLog(LanguageText.Get("Log_OutputDirectory", result.OutputDir));
                return;
            }

            ProgressValue = 0;
            ProgressText = "—";
            SetStage("Stage_Failed");
            SetStatus("Status_ExtractionFailed");
            AppendLog(LanguageText.Get("Log_Failed", result.ErrorMessage));
            if (!string.IsNullOrWhiteSpace(result.Diagnostic))
            {
                AppendLog(LanguageText.Get("Log_DiagnosticInfo", result.Diagnostic.TrimEnd()));
            }

            if (result.ErrorMessage != "Extraction canceled")
            {
                NoticeRequested?.Invoke(result.ErrorMessage ?? LanguageText.Get("Notice_ExtractionFailed"));
            }
        }
        catch (NotSupportedException ex)
        {
            ProgressText = "—";
            SetStage("Stage_Failed");
            SetStatus("Status_NotSupported");
            LastDiagnostic = ComposeDiagnostic(ex.Message, ex.ToString());
            AppendLog(LanguageText.Get("Log_CannotExtract", ex.Message));
            NoticeRequested?.Invoke(ex.Message);
        }
        catch (Exception ex)
        {
            ProgressText = "—";
            SetStage("Stage_Failed");
            SetStatus("Status_ExtractionFailed");
            LastDiagnostic = ComposeDiagnostic("Unhandled exception", ex.ToString());
            AppendLog(LanguageText.Get("Log_UnhandledException", ex.Message));
            AppendLog(LanguageText.Get("Log_DiagnosticInfo", LastDiagnostic));
            NoticeRequested?.Invoke(LanguageText.Get("Notice_ExtractionException"));
        }
        finally
        {
            _cts = null;
            IsBusy = false;
            IsProgressIndeterminate = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        if (_cts is null)
        {
            AppendLog(LanguageText.Get("Log_NoActiveTask"));
            return;
        }

        AppendLog(LanguageText.Get("Log_Canceling"));
        SetStatus("Status_Canceling");
        _cts.Cancel();
    }

    [RelayCommand(CanExecute = nameof(CanOpenOutput))]
    private void OpenOutput() => OpenOutputRequested?.Invoke(OutputDir);

    [RelayCommand(CanExecute = nameof(CanCopyDiagnostic))]
    private void CopyDiagnostic() => DiagnosticCopyRequested?.Invoke(LastDiagnostic);

    /// <summary>The copied diagnostic information should at least contain the file path, output directory, engine, and a hint about the exception / exit code.</summary>
    private string ComposeDiagnostic(string? errorMessage, string detail) =>
        $"""
        Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}
        Program: UnpackStation
        Source file: {SourcePath ?? "Not selected"}
        Output directory: {OutputDir}
        Result: {errorMessage ?? "Success"}
        Engine: Inno Setup uses innoextract 1.13.0, other exe files use 7z.dll (7-Zip 26.01 x64), msi uses msiexec /a

        {detail}
        """;

    private void OnProgress(ExtractionProgress report)
    {
        if (report.Percent < 0)
        {
            // When progress cannot be determined, the bar stays indeterminate; do not fabricate a percentage
            IsProgressIndeterminate = true;
            ProgressText = "—";
        }
        else
        {
            IsProgressIndeterminate = false;
            ProgressValue = Math.Clamp(report.Percent, 0, 100);
            ProgressText = $"{ProgressValue}%";
        }

        SetStage($"Stage_{report.Stage}");
        var detail = report.Detail;
        var message = LocalizeProgressDetail(detail);
        if (IsProgressWarning(message))
        {
            SetStatusRaw(message);
            AppendLog(message);
            return;
        }

        SetStatusRaw(message);
        if (report.Percent >= 0)
        {
            // Progress callbacks are dense; log one line every 5%, regardless of the engine's measurement unit
            var bucket = report.Percent / 5;
            if (bucket == _lastProgressBucket)
            {
                return;
            }

            _lastProgressBucket = bucket;
            AppendLog($"{StageText} · {message}");
            return;
        }

        if (string.Equals(message, _lastStatusMessage, StringComparison.Ordinal))
        {
            return;
        }

        _lastStatusMessage = message;
        AppendLog($"{StageText} · {message}");
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        FileInfoText = FormatFileInfoText();
        OnPropertyChanged(nameof(DropZoneText));
        OnPropertyChanged(nameof(StageText));
    }

    /// <summary>Applies a changed default extraction location to the current package unless the user picked an output folder manually.</summary>
    private void OnDefaultOutputSettingsChanged(object? sender, EventArgs e)
    {
        if (IsBusy || _outputDirManuallySet || SourcePath is null)
        {
            return;
        }

        try
        {
            OutputDir = AppendDerivedLeaf(_outputSettings.ResolveBaseDirectory(SourcePath));
            AppendLog(LanguageText.Get("Log_CurrentOutputDir", OutputDir));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            AppendLog(LanguageText.Get("Log_DefaultOutputFailed", ex.Message));
        }
    }

    private string FormatFileInfoText() => SourcePath is null
        ? LanguageText.Get("FileInfo_None")
        : _fileSize >= 0
            ? LanguageText.Get("FileInfo_Format", SourcePath, FormatSize(_fileSize))
            : SourcePath;

    private void SetStage(string key)
    {
        _stageKey = key;
        OnPropertyChanged(nameof(StageText));
    }

    private void SetStatus(string key, params object?[] args)
    {
        _statusKey = key;
        _statusArgs = args;
        _rawStatus = null;
        OnPropertyChanged(nameof(StatusText));
    }

    /// <summary>Progress details are complete strings from an engine; they are shown as-is after localization.</summary>
    private void SetStatusRaw(string message)
    {
        _statusKey = string.Empty;
        _statusArgs = [];
        _rawStatus = message;
        OnPropertyChanged(nameof(StatusText));
    }

    private static bool IsProgressWarning(string message) =>
        message.StartsWith(EnglishWarningPrefix, StringComparison.Ordinal) ||
        message.StartsWith(LanguageText.Get("Warning_Prefix"), StringComparison.Ordinal);

    private static string LocalizeProgressDetail(string detail)
    {
        if (string.Equals(detail, RestartRequiredDetail, StringComparison.Ordinal))
        {
            return LanguageText.Get("Progress_RestartRequired");
        }

        var match = FileCountDetail.Match(detail);
        if (match.Success)
        {
            return LanguageText.Get("Progress_FileCount", match.Groups[1].Value, match.Groups[2].Value);
        }

        match = FilesDetail.Match(detail);
        if (match.Success)
        {
            return LanguageText.Get("Progress_Files", match.Groups[1].Value);
        }

        match = IdentifiedFormatDetail.Match(detail);
        if (match.Success)
        {
            return LanguageText.Get("Progress_IdentifiedFormat", match.Groups[1].Value);
        }

        var warningPrefix = LanguageText.Get("Warning_Prefix");
        if (detail.StartsWith(EnglishWarningPrefix, StringComparison.Ordinal))
        {
            return LanguageText.Get("Progress_Warning", LocalizeProgressDetail(detail[EnglishWarningPrefix.Length..]));
        }

        if (warningPrefix.Length > 0 && detail.StartsWith(warningPrefix, StringComparison.Ordinal))
        {
            return LanguageText.Get("Progress_Warning", LocalizeProgressDetail(detail[warningPrefix.Length..]));
        }

        return detail switch
        {
            "Loading the 7-Zip engine …" => LanguageText.Get("Progress_Loading7z"),
            "Detecting the packaging format …" => LanguageText.Get("Progress_DetectingFormat"),
            "Inno Setup package with innoextract …" => LanguageText.Get("Progress_InnoExtracting"),
            "System Windows Installer administrative install …" => LanguageText.Get("Progress_MsiExtracting"),
            "Organizing the output directory …" => LanguageText.Get("Progress_Organizing"),
            "Finalizing extracted files …" => LanguageText.Get("Progress_Finalizing"),
            "Byte size unknown" => LanguageText.Get("Progress_ByteSizeUnknown"),
            _ => detail
        };
    }

    private static bool IsSupported(string extension) =>
        string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(extension, ".msi", StringComparison.OrdinalIgnoreCase);

    private static string FormatSize(long bytes) => bytes switch
    {
        >= 1024L * 1024 * 1024 => $"{bytes / 1024d / 1024 / 1024:0.##} GB",
        >= 1024L * 1024 => $"{bytes / 1024d / 1024:0.#} MB",
        >= 1024L => $"{bytes / 1024d:0.#} KB",
        _ => $"{bytes} B"
    };
}
