// Package the published UnpackStation output into distributable zips.
//
// Usage (from the repository root):
//   dotnet run PackRelease.cs                       # both zips (default)
//   dotnet run PackRelease.cs -- --mode bundled     # bundled zip only
//   dotnet run PackRelease.cs -- --mode loose       # loose zip only
//   dotnet run PackRelease.cs -- --verify [SHA256SUMS file]
//
// --mode accepts bundled|loose|all and defaults to all. --bundled, --loose and --all
// are aliases for --mode bundled, --mode loose and --mode all.
// Publish directories are always rebuilt from source, so a zip never contains a stale
// executable. Uses only the .NET SDK that builds this project: no 7-Zip, no PowerShell
// script execution policy, no third-party tool and no machine-specific path.
// Output archives are named with the release tag (e.g. UnpackStation-v1.0.0-win-x64-bundled.zip).
// Each run writes a SHA256SUMS.txt beside the archives; --verify checks a set of
// archives against that manifest (GNU `sha256sum -c` format).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

string mode = "all";
bool verify = false;
List<string> positional = new();

for (int i = 0; i < args.Length; i++)
{
    string arg = args[i];
    if (arg.Equals("--mode", StringComparison.OrdinalIgnoreCase))
    {
        if (i + 1 >= args.Length)
        {
            Console.Error.WriteLine("--mode requires a value: bundled, loose or all.");
            return 1;
        }

        mode = args[++i];
    }
    else if (arg.StartsWith("--mode=", StringComparison.OrdinalIgnoreCase))
    {
        mode = arg["--mode=".Length..];
    }
    else if (arg.Equals("--bundled", StringComparison.OrdinalIgnoreCase))
    {
        mode = "bundled";
    }
    else if (arg.Equals("--loose", StringComparison.OrdinalIgnoreCase))
    {
        mode = "loose";
    }
    else if (arg.Equals("--all", StringComparison.OrdinalIgnoreCase))
    {
        mode = "all";
    }
    else if (arg.Equals("--verify", StringComparison.OrdinalIgnoreCase))
    {
        verify = true;
    }
    else
    {
        positional.Add(arg);
    }
}

if (verify)
{
    if (positional.Count > 1)
    {
        Console.Error.WriteLine("Too many arguments. Expected: --verify [SHA256SUMS file]");
        return 1;
    }

    string manifest = positional.Count > 0
        ? positional[0]
        : Path.Combine("dist", ReleaseVersion.ChecksumsFileName);
    return VerifyChecksums(manifest);
}

if (positional.Count > 0)
{
    Console.Error.WriteLine("Unexpected argument '" + positional[0] + "'. This script uses fixed publish directories and output paths.");
    return 1;
}

bool all = mode.Equals("all", StringComparison.OrdinalIgnoreCase);
bool bundled = mode.Equals("bundled", StringComparison.OrdinalIgnoreCase);
bool loose = mode.Equals("loose", StringComparison.OrdinalIgnoreCase);
if (!all && !bundled && !loose)
{
    Console.Error.WriteLine("Unknown mode '" + mode + "'. Use --mode bundled, --mode loose or --mode all.");
    return 1;
}

string loosePublishDir = "publish-loose";
string bundledPublishDir = "publish-bundled";
string looseOutput = Path.Combine("dist", $"UnpackStation-{ReleaseVersion.Tag}-win-x64-loose.zip");
string bundledOutput = Path.Combine("dist", $"UnpackStation-{ReleaseVersion.Tag}-win-x64-bundled.zip");

if (all)
{
    Console.WriteLine("Mode: all (bundled + loose)");
    int bundledExitCode = await PackageAsync(true, bundledPublishDir, bundledOutput);
    if (bundledExitCode != 0)
    {
        return bundledExitCode;
    }

    int looseExitCode = await PackageAsync(false, loosePublishDir, looseOutput);
    if (looseExitCode != 0)
    {
        return looseExitCode;
    }

    WriteChecksums(new[] { bundledOutput, looseOutput });
    return 0;
}

string publishDir = bundled ? bundledPublishDir : loosePublishDir;
string output = bundled ? bundledOutput : looseOutput;

int exitCode = await PackageAsync(bundled, publishDir, output);
if (exitCode != 0)
{
    return exitCode;
}

WriteChecksums(new[] { output });
return 0;

static async Task<int> PackageAsync(bool bundled, string publishDir, string output)
{
    Console.WriteLine("Mode: " + (bundled ? "bundled zip" : "loose zip"));

    string[] required = bundled
        ? new[] { "UnpackStation.exe" }
        : new[]
        {
            "UnpackStation.exe",
            "engines/7z/License.txt",
            "engines/7z/x64/7z.dll",
            "engines/innoextract/LICENSE.txt",
            "engines/innoextract/x64/innoextract.exe"
        };

    // Always rebuild from source: reusing an existing directory could silently package
    // a stale executable, for example one that still carries the previous application icon.
    if (Directory.Exists(publishDir))
    {
        Console.WriteLine("Removing previous publish output: " + Path.GetFullPath(publishDir));
        Directory.Delete(publishDir, recursive: true);
    }

    Console.WriteLine("Publishing " + (bundled ? "bundled" : "loose") + " build …");
    int publishExitCode = await PublishAsync(bundled, publishDir);
    if (publishExitCode != 0)
    {
        return publishExitCode;
    }

    foreach (string item in required)
    {
        string path = Path.Combine(publishDir, item.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            Console.Error.WriteLine("Incomplete publish output, missing: " + item);
            return 1;
        }
    }

    if (bundled)
    {
        string[] extras = Directory.GetFiles(publishDir, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(publishDir, file).Replace('\\', '/'))
            .Where(relative => !relative.Equals("UnpackStation.exe", StringComparison.Ordinal))
            .ToArray();
        if (extras.Length > 0)
        {
            Console.WriteLine("Warning: bundled publish contains extra files: " + string.Join(", ", extras.Take(8)));
        }
    }

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    if (File.Exists(output))
    {
        File.Delete(output);
    }

    // Write entries explicitly: ZipFile.CreateFromDirectory omits directory
    // entries, and relative names keep UnpackStation.exe at the archive root.
    using (FileStream stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
    using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create))
    {
        if (bundled)
        {
            string source = Path.Combine(publishDir, "UnpackStation.exe");
            archive.CreateEntryFromFile(source, "UnpackStation.exe", CompressionLevel.SmallestSize);
        }
        else
        {
            foreach (string dir in Directory.GetDirectories(publishDir, "*", SearchOption.AllDirectories))
            {
                string entryName = Path.GetRelativePath(publishDir, dir).Replace('\\', '/') + "/";
                archive.CreateEntry(entryName, CompressionLevel.SmallestSize);
            }
            foreach (string file in Directory.GetFiles(publishDir, "*", SearchOption.AllDirectories))
            {
                string entryName = Path.GetRelativePath(publishDir, file).Replace('\\', '/');
                archive.CreateEntryFromFile(file, entryName, CompressionLevel.SmallestSize);
            }
        }
    }

    using (ZipArchive archive = ZipFile.OpenRead(output))
    {
        HashSet<string> names = new HashSet<string>(
            archive.Entries.Select(e => e.FullName.Replace('\\', '/')),
            StringComparer.Ordinal);

        foreach (string item in required)
        {
            if (!names.Contains(item))
            {
                Console.Error.WriteLine("Archive is missing root entry: " + item);
                return 1;
            }
        }

        if (names.Any(n =>
                n.StartsWith("publish/", StringComparison.Ordinal) ||
                n.StartsWith("publish-loose/", StringComparison.Ordinal) ||
                n.StartsWith("publish-bundled/", StringComparison.Ordinal)))
        {
            Console.Error.WriteLine("Archive contains an unexpected publish directory prefix.");
            return 1;
        }

        int files = archive.Entries.Count(e => !e.FullName.EndsWith("/", StringComparison.Ordinal));
        int dirs = archive.Entries.Count(e => e.FullName.EndsWith("/", StringComparison.Ordinal));
        Console.WriteLine("Created " + Path.GetFullPath(output));
        Console.WriteLine(string.Format(
            "  {0} files, {1} folders, {2:N0} bytes",
            files, dirs, new FileInfo(output).Length));
    }

    return 0;
}

static void WriteChecksums(IEnumerable<string> outputs)
{
    string[] archives = outputs.Select(Path.GetFullPath).ToArray();
    string directory = Path.GetDirectoryName(archives[0])!;
    string manifest = Path.Combine(directory, ReleaseVersion.ChecksumsFileName);

    List<string> lines = new();
    foreach (string archive in archives.OrderBy(a => a, StringComparer.Ordinal))
    {
        using FileStream stream = File.OpenRead(archive);
        string hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        lines.Add(hash + "  " + Path.GetFileName(archive));
        Console.WriteLine("SHA-256 " + hash + "  " + Path.GetFileName(archive));
    }

    // LF endings keep the manifest compatible with GNU sha256sum -c on Linux/macOS.
    File.WriteAllText(manifest, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    Console.WriteLine("Wrote " + Path.GetFullPath(manifest));
}

static int VerifyChecksums(string manifest)
{
    if (!File.Exists(manifest))
    {
        Console.Error.WriteLine("Checksums file not found: " + Path.GetFullPath(manifest));
        return 1;
    }

    string directory = Path.GetDirectoryName(Path.GetFullPath(manifest))!;
    int failures = 0;
    int checkedCount = 0;

    foreach (string rawLine in File.ReadAllLines(manifest))
    {
        string line = rawLine.Trim();
        if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
        {
            continue;
        }

        // GNU coreutils format: two spaces separate the digest from the file name.
        int separator = line.IndexOf("  ", StringComparison.Ordinal);
        if (separator != 64)
        {
            Console.Error.WriteLine("Malformed checksum line: " + line);
            failures++;
            continue;
        }

        string expected = line[..separator];
        string fileName = line[(separator + 2)..];
        string path = Path.Combine(directory, fileName);
        if (!File.Exists(path))
        {
            Console.Error.WriteLine("MISSING  " + fileName);
            failures++;
            continue;
        }

        using FileStream stream = File.OpenRead(path);
        string actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        bool ok = expected.Equals(actual, StringComparison.OrdinalIgnoreCase);
        Console.WriteLine((ok ? "OK       " : "FAILED   ") + fileName);
        checkedCount++;
        if (!ok)
        {
            failures++;
        }
    }

    Console.WriteLine($"Verified {checkedCount} file(s), {failures} failure(s).");
    return failures == 0 && checkedCount > 0 ? 0 : 1;
}

static async Task<int> PublishAsync(bool bundled, string publishDir)
{
    string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
    ProcessStartInfo startInfo = new(dotnet)
    {
        WorkingDirectory = Directory.GetCurrentDirectory(),
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };

    startInfo.ArgumentList.Add("publish");
    startInfo.ArgumentList.Add("src/UnpackStation.csproj");
    startInfo.ArgumentList.Add("-c");
    startInfo.ArgumentList.Add("Release");
    startInfo.ArgumentList.Add("-r");
    startInfo.ArgumentList.Add("win-x64");
    startInfo.ArgumentList.Add("--self-contained");
    startInfo.ArgumentList.Add("true");
    startInfo.ArgumentList.Add("-o");
    startInfo.ArgumentList.Add(publishDir);

    if (bundled)
    {
        startInfo.ArgumentList.Add("-p:PublishSingleFile=true");
        startInfo.ArgumentList.Add("-p:IncludeNativeLibrariesForSelfExtract=true");
        startInfo.ArgumentList.Add("-p:EnableCompressionInSingleFile=true");
        startInfo.ArgumentList.Add("-p:DebugType=embedded");
        startInfo.ArgumentList.Add("-p:EmbedEngines=true");
    }

    Console.WriteLine("Publishing with " + dotnet + " …");
    using Process publish = Process.Start(startInfo)
        ?? throw new InvalidOperationException("Cannot start dotnet publish.");
    Task<string> stdout = publish.StandardOutput.ReadToEndAsync();
    Task<string> stderr = publish.StandardError.ReadToEndAsync();
    await publish.WaitForExitAsync();
    int exitCode = publish.ExitCode;
    string publishOutput = await stdout;
    string publishError = await stderr;

    if (!string.IsNullOrWhiteSpace(publishOutput))
    {
        Console.WriteLine(publishOutput.Trim());
    }

    if (exitCode != 0)
    {
        Console.Error.WriteLine("dotnet publish failed with exit code " + exitCode + ".");
        if (!string.IsNullOrWhiteSpace(publishError))
        {
            Console.Error.WriteLine(publishError.Trim());
        }
    }

    return exitCode;
}

internal static class ReleaseVersion
{
    // Keep in sync with <Version> in src/UnpackStation.csproj.
    public const string Tag = "v1.0.0";
    public const string ChecksumsFileName = "SHA256SUMS.txt";
}
