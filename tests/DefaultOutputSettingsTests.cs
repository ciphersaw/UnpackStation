using UnpackStation.Services;
using Xunit;

namespace UnpackStation.Tests;

/// <summary>The default-location preference: same-folder mode, custom parent folder and conservative fallbacks.</summary>
public class DefaultOutputSettingsTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "UnpackStationSettings_" + Guid.NewGuid().ToString("N"));

    public DefaultOutputSettingsTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private string Source()
    {
        var source = Path.Combine(_root, "nodejs.exe");
        File.WriteAllText(source, "placeholder");
        return source;
    }

    [Fact]
    public void PackageDirectoryMode_UsesTheInstallerDirectory()
    {
        var source = Source();

        var result = DefaultOutputSettings.ResolveBaseDirectory(source, DefaultOutputMode.PackageDirectory, @"D:\Program Files");

        Assert.Equal(_root, result);
    }

    [Fact]
    public void CustomMode_UsesTheCustomParentFolder()
    {
        var source = Source();

        var result = DefaultOutputSettings.ResolveBaseDirectory(source, DefaultOutputMode.CustomDirectory, @"D:\Program Files");

        Assert.Equal(@"D:\Program Files", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("relative\\folder")]
    [InlineData("D:\\bad\0path")]
    public void CustomMode_InvalidPath_FallsBackToTheInstallerDirectory(string? customPath)
    {
        var source = Source();

        var result = DefaultOutputSettings.ResolveBaseDirectory(source, DefaultOutputMode.CustomDirectory, customPath);

        Assert.Equal(_root, result);
    }

    [Fact]
    public void CustomMode_PathOccupiedByAFile_IsNotUsable()
    {
        var occupied = Path.Combine(_root, "occupied");
        File.WriteAllText(occupied, "not a folder");

        Assert.Null(DefaultOutputSettings.NormalizeCustomPath(occupied));
    }

    [Fact]
    public void NormalizeCustomPath_DriveRootStaysRooted()
    {
        Assert.Equal(@"D:\", DefaultOutputSettings.NormalizeCustomPath(@"D:\"));
    }

    [Fact]
    public void AppSettingsStore_KeepsAllPreferencesInOneIndentedFile()
    {
        var path = Path.Combine(_root, "settings.json");

        AppSettingsStore.SaveTo(path, new AppSettingsData
        {
            Language = "zh-CN",
            Theme = "Dark",
            DefaultOutput = new OutputSettingsData
            {
                Mode = "CustomDirectory",
                CustomPath = @"D:\Program Files"
            }
        });

        var text = File.ReadAllText(path);
        Assert.Contains("  \"language\": \"zh-CN\"", text);
        Assert.Contains("  \"theme\": \"Dark\"", text);
        Assert.Contains("  \"defaultOutput\": {", text);
        Assert.Contains("    \"mode\": \"CustomDirectory\"", text);
        Assert.Single(Directory.GetFiles(_root, "*.json"));

        var data = AppSettingsStore.LoadFrom(path);
        Assert.Equal("zh-CN", data.Language);
        Assert.Equal("Dark", data.Theme);
        Assert.Equal("CustomDirectory", data.DefaultOutput?.Mode);
        Assert.Equal(@"D:\Program Files", data.DefaultOutput?.CustomPath);
    }

    [Fact]
    public void ThemeService_TransientBroadcastsChanges()
    {
        var service = ThemeService.CreateTransient();
        var changes = 0;
        service.ThemeChanged += (_, _) => changes++;

        service.CurrentMode = AppThemeMode.Dark;
        service.CurrentMode = AppThemeMode.FollowSystem;
        service.CurrentMode = AppThemeMode.FollowSystem;

        Assert.Equal(2, changes);
        Assert.Equal(AppThemeMode.FollowSystem, service.CurrentMode);
    }

    [Fact]
    public void TransientSettings_NotifyWhenModeOrPathChanges()
    {
        var settings = DefaultOutputSettings.CreateTransient();
        var changes = 0;
        settings.SettingsChanged += (_, _) => changes++;
        var source = Source();

        settings.Mode = DefaultOutputMode.CustomDirectory;
        settings.CustomPath = @"D:\Program Files";

        Assert.Equal(2, changes);
        Assert.True(settings.IsCustomMode);
        Assert.False(settings.ShowInvalidPathHint);
        Assert.Equal(@"D:\Program Files", settings.ResolveBaseDirectory(source));

        settings.CustomPath = string.Empty;
        Assert.True(settings.ShowInvalidPathHint);
        Assert.Equal(_root, settings.ResolveBaseDirectory(source));

        settings.Mode = DefaultOutputMode.PackageDirectory;
        Assert.False(settings.ShowInvalidPathHint);
        Assert.Equal(_root, settings.ResolveBaseDirectory(source));
    }
}
