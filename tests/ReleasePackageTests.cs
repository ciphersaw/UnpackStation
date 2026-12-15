using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Xunit;

namespace UnpackStation.Tests;

/// <summary>
/// Integration tests for the release packaging script. Every distributed archive
/// must carry the project's license text.
/// </summary>
public class ReleasePackageTests : IDisposable
{
    private static readonly byte[] SuppliedLicense = Encoding.UTF8.GetBytes("license supplied by publisher");

    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "UnpackStationPkg_" + Guid.NewGuid().ToString("N"));

    public ReleasePackageTests()
    {
        Directory.CreateDirectory(_root);
        string repository = FindRepositoryRoot();
        File.Copy(Path.Combine(repository, "PackRelease.cs"), Path.Combine(_root, "PackRelease.cs"));
        File.Copy(Path.Combine(repository, "LICENSE"), Path.Combine(_root, "LICENSE"));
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
    public async Task SingleFileArchive_IncludesRepositoryLicense()
    {
        string publish = CreatePublishDirectory("publish-single", includeLicense: false);
        string archive = Path.Combine(_root, "single.zip");

        await AssertPackageSucceedsAsync("single", publish, archive);

        AssertLicense(archive, File.ReadAllBytes(Path.Combine(_root, "LICENSE")));
    }

    [Fact]
    public async Task PortableArchive_ReusesLicenseFromPublishDirectory()
    {
        string publish = CreatePublishDirectory("publish-portable", includeLicense: true);
        string archive = Path.Combine(_root, "portable.zip");

        await AssertPackageSucceedsAsync("portable", publish, archive);

        using ZipArchive zip = ZipFile.OpenRead(archive);
        ZipArchiveEntry[] entries = zip.Entries.Where(entry => entry.FullName == "LICENSE").ToArray();
        Assert.Single(entries);
        using Stream stream = entries[0].Open();
        using MemoryStream actual = new();
        stream.CopyTo(actual);
        Assert.Equal(SuppliedLicense, actual.ToArray());
    }

    private string CreatePublishDirectory(string name, bool includeLicense)
    {
        string publish = Path.Combine(_root, name);
        Directory.CreateDirectory(publish);
        File.WriteAllText(Path.Combine(publish, "UnpackStation.exe"), "stub executable");

        if (!includeLicense)
        {
            return publish;
        }

        foreach (string relative in new[]
        {
            "engines/7z/License.txt",
            "engines/7z/x64/7z.dll",
            "engines/innoextract/LICENSE.txt",
            "engines/innoextract/x64/innoextract.exe",
            "LICENSE"
        })
        {
            string path = Path.Combine(publish, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, relative == "LICENSE" ? Encoding.UTF8.GetString(SuppliedLicense) : "stub");
        }

        return publish;
    }

    private async Task AssertPackageSucceedsAsync(string mode, string publishDir, string output)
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
        start.ArgumentList.Add("--mode");
        start.ArgumentList.Add(mode);
        start.ArgumentList.Add(publishDir);
        start.ArgumentList.Add(output);

        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        string outputText = await stdout;
        string errorText = await stderr;

        Assert.True(
            process.ExitCode == 0,
            $"Packaging failed with exit code {process.ExitCode}: {outputText}\n{errorText}");
    }

    private static void AssertLicense(string archive, byte[] expected)
    {
        using ZipArchive zip = ZipFile.OpenRead(archive);
        ZipArchiveEntry? entry = zip.GetEntry("LICENSE");
        Assert.NotNull(entry);
        using Stream stream = entry!.Open();
        using MemoryStream actual = new();
        stream.CopyTo(actual);
        Assert.Equal(expected, actual.ToArray());
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PackRelease.cs")) &&
                File.Exists(Path.Combine(directory.FullName, "LICENSE")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not locate the repository root from {AppContext.BaseDirectory}");
    }
}
