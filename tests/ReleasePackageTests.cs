using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace UnpackStation.Tests;

/// <summary>
/// Integration tests for the release packaging script and its SHA256SUMS.txt manifest.
/// </summary>
public class ReleasePackageTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "UnpackStationPkg_" + Guid.NewGuid().ToString("N"));

    public ReleasePackageTests()
    {
        Directory.CreateDirectory(_root);
        string repository = FindRepositoryRoot();
        File.Copy(Path.Combine(repository, "PackRelease.cs"), Path.Combine(_root, "PackRelease.cs"));
    }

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

    [Fact]
    public async Task SingleFileArchive_PackagesExecutable()
    {
        string publish = CreatePublishDirectory("publish-single", withEngines: false);
        string archive = Path.Combine(_root, "single.zip");

        await AssertPackageSucceedsAsync("single", publish, archive);

        using ZipArchive zip = ZipFile.OpenRead(archive);
        Assert.Contains(zip.Entries, entry => entry.FullName == "UnpackStation.exe");
        AssertChecksums(archive);
    }

    [Fact]
    public async Task PortableArchive_PackagesExecutableAndEngines()
    {
        string publish = CreatePublishDirectory("publish-portable", withEngines: true);
        string archive = Path.Combine(_root, "portable.zip");

        await AssertPackageSucceedsAsync("portable", publish, archive);

        using ZipArchive zip = ZipFile.OpenRead(archive);
        Assert.Contains(zip.Entries, entry => entry.FullName == "UnpackStation.exe");
        Assert.Contains(zip.Entries, entry => entry.FullName == "engines/7z/License.txt");
        Assert.Contains(zip.Entries, entry => entry.FullName == "engines/innoextract/LICENSE.txt");
        AssertChecksums(archive);
    }

    [Fact]
    public async Task Checksums_VerifyPassesThenDetectsTampering()
    {
        string publish = CreatePublishDirectory("publish-single", withEngines: false);
        string archive = Path.Combine(_root, "single.zip");
        string manifest = Path.Combine(_root, "SHA256SUMS.txt");

        await AssertPackageSucceedsAsync("single", publish, archive);
        (int validExitCode, _, _) = await RunVerifyAsync(manifest);
        Assert.Equal(0, validExitCode);

        File.WriteAllText(archive, "tampered content");
        (int tamperedExitCode, _, _) = await RunVerifyAsync(manifest);
        Assert.Equal(1, tamperedExitCode);
    }

    private string CreatePublishDirectory(string name, bool withEngines)
    {
        string publish = Path.Combine(_root, name);
        Directory.CreateDirectory(publish);
        File.WriteAllText(Path.Combine(publish, "UnpackStation.exe"), "stub executable");

        if (!withEngines)
        {
            return publish;
        }

        foreach (string relative in new[]
        {
            "engines/7z/License.txt",
            "engines/7z/x64/7z.dll",
            "engines/innoextract/LICENSE.txt",
            "engines/innoextract/x64/innoextract.exe"
        })
        {
            string path = Path.Combine(publish, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "stub");
        }

        return publish;
    }

    private async Task AssertPackageSucceedsAsync(string mode, string publishDir, string output)
    {
        (int exitCode, string stdout, string stderr) = await RunPackReleaseAsync(
            "--mode", mode, publishDir, output);

        Assert.True(
            exitCode == 0,
            $"Packaging failed with exit code {exitCode}: {stdout}\n{stderr}");
    }

    private Task<(int exitCode, string stdout, string stderr)> RunVerifyAsync(string manifest) =>
        RunPackReleaseAsync("--verify", manifest);

    private async Task<(int exitCode, string stdout, string stderr)> RunPackReleaseAsync(
        params string[] arguments)
    {
        string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = _root,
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

    private static void AssertChecksums(string archive)
    {
        string manifest = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(archive))!, "SHA256SUMS.txt");
        Assert.True(File.Exists(manifest), "Missing SHA256SUMS.txt manifest.");

        string expectedHash = Convert.ToHexString(
            SHA256.HashData(File.ReadAllBytes(archive))).ToLowerInvariant();
        string expectedLine = expectedHash + "  " + Path.GetFileName(archive);
        Assert.Contains(expectedLine, File.ReadAllLines(manifest));
    }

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
