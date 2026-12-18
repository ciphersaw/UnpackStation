using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace UnpackStation.Tests;

/// <summary>
/// Integration tests for the release packaging script and its SHA256SUMS.txt manifest.
/// A real publish is expensive, so one class fixture packages both modes once and the
/// archive assertions share those artifacts.
/// </summary>
public class ReleasePackageTests : IClassFixture<ReleasePackageFixture>
{
    // Keep in sync with ReleaseVersion.Tag in PackRelease.cs.
    private const string Tag = "v1.0.0";

    private readonly ReleasePackageFixture _fixture;

    public ReleasePackageTests(ReleasePackageFixture fixture) => _fixture = fixture;

    [Fact]
    public void DefaultMode_PackagesBothArchives()
    {
        Assert.True(
            _fixture.ExitCode == 0,
            $"Packaging failed with exit code {_fixture.ExitCode}: {_fixture.Stdout}\n{_fixture.Stderr}");
        Assert.True(File.Exists(BundledZip), "Missing bundled archive.");
        Assert.True(File.Exists(LooseZip), "Missing loose archive.");
    }

    [Fact]
    public void BundledArchive_ContainsOnlyExecutable()
    {
        using ZipArchive zip = ZipFile.OpenRead(BundledZip);
        Assert.Contains(zip.Entries, entry => entry.FullName == "UnpackStation.exe");
        Assert.DoesNotContain(zip.Entries, entry => entry.FullName.StartsWith("engines/", StringComparison.Ordinal));
    }

    [Fact]
    public void LooseArchive_ContainsExecutableAndEngines()
    {
        using ZipArchive zip = ZipFile.OpenRead(LooseZip);
        Assert.Contains(zip.Entries, entry => entry.FullName == "UnpackStation.exe");
        Assert.Contains(zip.Entries, entry => entry.FullName == "engines/7z/License.txt");
        Assert.Contains(zip.Entries, entry => entry.FullName == "engines/innoextract/LICENSE.txt");
    }

    [Fact]
    public void Checksums_CoverBothArchives()
    {
        string manifest = Path.Combine(_fixture.Repository, "dist", "SHA256SUMS.txt");
        Assert.True(File.Exists(manifest), "Missing SHA256SUMS.txt manifest.");

        string[] lines = File.ReadAllLines(manifest);
        Assert.Contains(ExpectedChecksumLine(BundledZip), lines);
        Assert.Contains(ExpectedChecksumLine(LooseZip), lines);
    }

    [Fact]
    public async Task Verify_PassesThenDetectsTampering()
    {
        string root = CreateScriptOnlyDirectory();
        try
        {
            string archive = Path.Combine(root, "sample.zip");
            File.WriteAllText(archive, "original content");
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archive))).ToLowerInvariant();
            string manifest = Path.Combine(root, "SHA256SUMS.txt");
            File.WriteAllText(manifest, hash + "  sample.zip\n", new UTF8Encoding(false));

            (int validExitCode, _, string validStderr) = await RunPackReleaseAsync(root, "--verify", manifest);
            Assert.True(validExitCode == 0, validStderr);

            File.WriteAllText(archive, "tampered content");
            (int tamperedExitCode, _, _) = await RunPackReleaseAsync(root, "--verify", manifest);
            Assert.Equal(1, tamperedExitCode);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task UnexpectedPositionalArgument_IsRejected()
    {
        string root = CreateScriptOnlyDirectory();
        try
        {
            (int exitCode, _, string stderr) = await RunPackReleaseAsync(root, "publish-dir", "out.zip");
            Assert.Equal(1, exitCode);
            Assert.Contains("Unexpected argument", stderr);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    private string BundledZip => Path.Combine(
        _fixture.Repository, "dist", $"UnpackStation-{Tag}-win-x64-bundled.zip");

    private string LooseZip => Path.Combine(
        _fixture.Repository, "dist", $"UnpackStation-{Tag}-win-x64-loose.zip");

    private string CreateScriptOnlyDirectory()
    {
        string root = Path.Combine(
            Path.GetTempPath(), "UnpackStationPkg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.Copy(
            Path.Combine(_fixture.Repository, "PackRelease.cs"),
            Path.Combine(root, "PackRelease.cs"));
        return root;
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string ExpectedChecksumLine(string archive)
    {
        using FileStream stream = File.OpenRead(archive);
        string hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        return hash + "  " + Path.GetFileName(archive);
    }

    private static async Task<(int exitCode, string stdout, string stderr)> RunPackReleaseAsync(
        string workingDirectory, params string[] arguments)
    {
        string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("PackRelease.cs");
        start.ArgumentList.Add("--");
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdout, await stderr);
    }
}

/// <summary>
/// Runs the default packaging once from the repository root; shared by all tests in the class.
/// </summary>
public sealed class ReleasePackageFixture : IAsyncLifetime
{
    public string Repository { get; private set; } = "";
    public int ExitCode { get; private set; }
    public string Stdout { get; private set; } = "";
    public string Stderr { get; private set; } = "";

    public async Task InitializeAsync()
    {
        Repository = FindRepositoryRoot();
        string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = Repository,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("PackRelease.cs");
        start.ArgumentList.Add("--");

        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        ExitCode = process.ExitCode;
        Stdout = await stdout;
        Stderr = await stderr;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PackRelease.cs")) &&
                File.Exists(Path.Combine(directory.FullName, "src", "UnpackStation.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not locate the repository root from {AppContext.BaseDirectory}");
    }
}
