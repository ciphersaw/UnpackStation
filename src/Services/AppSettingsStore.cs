using System.IO;
using System.Text.Json;

namespace UnpackStation.Services;

/// <summary>Contents of the single settings.json file shared by every preference.</summary>
internal sealed class AppSettingsData
{
    public string? Language { get; set; }
    public string? Theme { get; set; }
    public OutputSettingsData? DefaultOutput { get; set; }
}

internal sealed class OutputSettingsData
{
    public string? Mode { get; set; }
    public string? CustomPath { get; set; }
}

/// <summary>Reads and writes the formatted settings file; each service updates only its own section.</summary>
internal static class AppSettingsStore
{
    private const string SettingsFileName = "settings.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    internal static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UnpackStation", SettingsFileName);

    /// <summary>Loads the shared settings file.</summary>
    internal static AppSettingsData Load() => LoadFrom(SettingsPath);

    /// <summary>Reads the current file, changes one section, then writes the whole formatted file back.</summary>
    internal static void Update(Action<AppSettingsData> update)
    {
        var data = Load();
        data.DefaultOutput ??= new OutputSettingsData();
        update(data);
        SaveTo(SettingsPath, data);
    }

    internal static AppSettingsData LoadFrom(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new AppSettingsData();
            }

            var data = JsonSerializer.Deserialize<AppSettingsData>(File.ReadAllText(path), Options);
            return data ?? new AppSettingsData();
        }
        catch (Exception)
        {
            return new AppSettingsData();
        }
    }

    internal static void SaveTo(string path, AppSettingsData data)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, JsonSerializer.Serialize(data, Options) + Environment.NewLine);
        }
        catch (Exception)
        {
            // Preferences are optional; never break the app when the profile is not writable.
        }
    }

}
