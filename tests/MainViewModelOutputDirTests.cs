using UnpackStation.Services;
using UnpackStation.ViewModels;
using Xunit;

namespace UnpackStation.Tests;

/// <summary>Regression tests for keeping the detected folder name when the user picks a different parent directory.</summary>
public class MainViewModelOutputDirTests : IDisposable
{
    private const string DetectedName = "SampleApp";

    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "UnpackStationOutputDir_" + Guid.NewGuid().ToString("N"));

    public MainViewModelOutputDirTests() => Directory.CreateDirectory(_root);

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

    private string CreateSource()
    {
        var source = Path.Combine(_root, DetectedName + ".exe");
        File.Copy(TestFixtures.Sample("plain.7z"), source);
        return source;
    }

    // A transient settings instance keeps these tests independent of the user's settings.json.
    private static MainViewModel CreateViewModel() => new(DefaultOutputSettings.CreateTransient());

    private static async Task WaitForProbeAsync(MainViewModel vm)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!string.Equals(vm.StatusText, "Ready to start extraction", StringComparison.Ordinal)
               && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        Assert.Equal("Ready to start extraction", vm.StatusText);
    }

    [Fact]
    public async Task SetOutputDir_AfterProbe_AppendsDetectedNameToSelectedParent()
    {
        using var vm = CreateViewModel();
        vm.SetSourceFile(CreateSource());
        await WaitForProbeAsync(vm);

        Assert.Equal(Path.Combine(_root, DetectedName), vm.OutputDir);

        var parent = Path.Combine(_root, "Program Files");
        Directory.CreateDirectory(parent);
        vm.SetOutputDir(parent);

        Assert.Equal(Path.Combine(parent, DetectedName), vm.OutputDir);
    }

    [Fact]
    public async Task SetOutputDir_ParentAlreadyEndsWithDetectedName_DoesNotAppendTwice()
    {
        using var vm = CreateViewModel();
        vm.SetSourceFile(CreateSource());
        await WaitForProbeAsync(vm);

        var target = Path.Combine(_root, DetectedName);
        vm.SetOutputDir(target);

        Assert.Equal(target, vm.OutputDir);
    }

    [Fact]
    public async Task SetOutputDir_BeforeProbeFinishes_ProbeUsesSelectedParentForDetectedName()
    {
        using var vm = CreateViewModel();
        vm.SetSourceFile(CreateSource());

        var parent = Path.Combine(_root, "Program Files");
        Directory.CreateDirectory(parent);
        vm.SetOutputDir(parent);

        await WaitForProbeAsync(vm);

        Assert.Equal(Path.Combine(parent, DetectedName), vm.OutputDir);
    }

    [Fact]
    public async Task CustomDefaultLocation_UsesCustomParentPlusDetectedName()
    {
        var settings = DefaultOutputSettings.CreateTransient();
        var custom = Path.Combine(_root, "Program Files");
        settings.Mode = DefaultOutputMode.CustomDirectory;
        settings.CustomPath = custom;
        var vm = new MainViewModel(settings);
        vm.SetSourceFile(CreateSource());

        Assert.Equal(custom, vm.OutputDir);
        await WaitForProbeAsync(vm);
        Assert.Equal(Path.Combine(custom, DetectedName), vm.OutputDir);

        var other = Path.Combine(_root, "Other");
        settings.CustomPath = other;
        Assert.Equal(Path.Combine(other, DetectedName), vm.OutputDir);

        settings.Mode = DefaultOutputMode.PackageDirectory;
        Assert.Equal(Path.Combine(_root, DetectedName), vm.OutputDir);
        vm.Dispose();
    }

    [Fact]
    public async Task CustomDefaultLocation_DoesNotOverrideAManualChoice()
    {
        var settings = DefaultOutputSettings.CreateTransient();
        settings.Mode = DefaultOutputMode.PackageDirectory;
        var vm = new MainViewModel(settings);
        vm.SetSourceFile(CreateSource());
        await WaitForProbeAsync(vm);

        var manual = Path.Combine(_root, "Manual");
        Directory.CreateDirectory(manual);
        vm.SetOutputDir(manual);

        settings.Mode = DefaultOutputMode.CustomDirectory;
        settings.CustomPath = Path.Combine(_root, "Program Files");

        Assert.Equal(Path.Combine(manual, DetectedName), vm.OutputDir);
        vm.Dispose();
    }
}
