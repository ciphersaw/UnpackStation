// Package the published UnpackStation output into distributable zips.
//
// Usage (from the repository root):
//   dotnet run PackRelease.cs                              # publish-portable -> zip
//   dotnet run PackRelease.cs -- --mode single             # publish-single -> zip
//   dotnet run PackRelease.cs -- --mode all                # both zips
//   dotnet run PackRelease.cs -- --mode portable <dir> <zip>
//   dotnet run PackRelease.cs -- --mode single <dir> <zip>
//
// --mode accepts portable|single|all. --single-file and --all are aliases.
// The default publish directories are always rebuilt from source, so a zip never
// contains a stale executable; a caller-supplied directory must already exist and
// is packaged as-is.
// Uses only the .NET SDK that builds this project: no 7-Zip, no PowerShell
// script execution policy, no third-party tool and no machine-specific path.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;

string mode = "portable";
List<string> positional = new();

for (int i = 0; i < args.Length; i++)
{
    string arg = args[i];
    if (arg.Equals("--mode", StringComparison.OrdinalIgnoreCase))
    {
        if (i + 1 >= args.Length)
        {
            Console.Error.WriteLine("--mode requires a value: portable, single or all.");
            return 1;
        }

        mode = args[++i];
    }
    else if (arg.StartsWith("--mode=", StringComparison.OrdinalIgnoreCase))
    {
        mode = arg["--mode=".Length..];
    }
    else if (arg.Equals("--single-file", StringComparison.OrdinalIgnoreCase))
    {
        mode = "single";
    }
    else if (arg.Equals("--all", StringComparison.OrdinalIgnoreCase))
    {
        mode = "all";
    }
    else
    {
        positional.Add(arg);
    }
}

bool all = mode.Equals("all", StringComparison.OrdinalIgnoreCase);
bool singleFile = mode.Equals("single", StringComparison.OrdinalIgnoreCase);
bool portable = mode.Equals("portable", StringComparison.OrdinalIgnoreCase);
if (!all && !singleFile && !portable)
{
    Console.Error.WriteLine("Unknown mode '" + mode + "'. Use --mode portable, --mode single or --mode all.");
    return 1;
}

if (all && positional.Count > 0)
{
    Console.Error.WriteLine("--mode all uses default publish directories and does not accept custom paths.");
    return 1;
}

if (!all && positional.Count > 2)
{
    Console.Error.WriteLine("Too many arguments. Expected: [--mode portable|single] [publishDir] [outputZip]");
    return 1;
}

string portablePublishDir = "publish-portable";
string singlePublishDir = "publish-single";
string portableOutput = Path.Combine("dist", "UnpackStation-win-x64-portable.zip");
string singleOutput = Path.Combine("dist", "UnpackStation-win-x64-single.zip");

if (all)
{
    Console.WriteLine("Mode: all (portable + single)");
    int portableExitCode = await PackageAsync(false, portablePublishDir, portableOutput, autoPublish: true);
    if (portableExitCode != 0)
    {
        return portableExitCode;
    }

    return await PackageAsync(true, singlePublishDir, singleOutput, autoPublish: true);
}

string publishDir = positional.Count > 0
    ? positional[0]
    : singleFile ? singlePublishDir : portablePublishDir;
string output = positional.Count > 1
    ? positional[1]
    : singleFile ? singleOutput : portableOutput;

return await PackageAsync(singleFile, publishDir, output, autoPublish: positional.Count == 0);

static async Task<int> PackageAsync(bool singleFile, string publishDir, string output, bool autoPublish)
{
    RemoveLegacyArtifacts(output);
    Console.WriteLine("Mode: " + (singleFile ? "single-file exe zip" : "portable folder zip"));

    string[] required = singleFile
        ? new[] { "UnpackStation.exe" }
        : new[]
        {
            "UnpackStation.exe",
            "engines/7z/License.txt",
            "engines/7z/x64/7z.dll",
            "engines/innoextract/LICENSE.txt",
            "engines/innoextract/x64/innoextract.exe"
        };

    // The default publish directories are always rebuilt from source. Reusing an existing
    // directory would silently package a stale executable, for example one that still carries
    // the previous application icon. A caller-supplied publish directory is never auto-generated:
    // its layout is the caller's responsibility.
    if (autoPublish)
    {
        if (Directory.Exists(publishDir))
        {
            Console.WriteLine("Removing previous publish output: " + Path.GetFullPath(publishDir));
            Directory.Delete(publishDir, recursive: true);
        }

        Console.WriteLine("Publishing " + (singleFile ? "single-file" : "portable") + " build …");
        int publishExitCode = await PublishAsync(singleFile, publishDir);
        if (publishExitCode != 0)
        {
            return publishExitCode;
        }
    }
    else if (!Directory.Exists(publishDir))
    {
        Console.Error.WriteLine("Publish directory not found: " + Path.GetFullPath(publishDir));
        return 1;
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

    // MIT requires the license text to accompany distributed binaries.
    const string licenseEntry = "LICENSE";
    string licensePath = licenseEntry;
    if (!File.Exists(licensePath))
    {
        Console.Error.WriteLine("Missing repository LICENSE file: " + Path.GetFullPath(licensePath));
        return 1;
    }

    if (singleFile)
    {
        string[] extras = Directory.GetFiles(publishDir, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(publishDir, file).Replace('\\', '/'))
            .Where(relative => !relative.Equals("UnpackStation.exe", StringComparison.Ordinal))
            .ToArray();
        if (extras.Length > 0)
        {
            Console.WriteLine("Warning: single-file publish contains extra files: " + string.Join(", ", extras.Take(8)));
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
        bool licenseWritten = false;
        if (singleFile)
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
                if (entryName == licenseEntry)
                {
                    licenseWritten = true;
                }
            }
        }

        if (!licenseWritten)
        {
            archive.CreateEntryFromFile(licensePath, licenseEntry, CompressionLevel.SmallestSize);
        }
    }

    using (ZipArchive archive = ZipFile.OpenRead(output))
    {
        HashSet<string> names = new HashSet<string>(
            archive.Entries.Select(e => e.FullName.Replace('\\', '/')),
            StringComparer.Ordinal);

        foreach (string item in required.Append(licenseEntry))
        {
            if (!names.Contains(item))
            {
                Console.Error.WriteLine("Archive is missing root entry: " + item);
                return 1;
            }
        }

        if (names.Any(n =>
                n.StartsWith("publish/", StringComparison.Ordinal) ||
                n.StartsWith("publish-portable/", StringComparison.Ordinal) ||
                n.StartsWith("publish-single/", StringComparison.Ordinal)))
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

static void RemoveLegacyArtifacts(string output)
{
    foreach (string legacy in new[]
    {
        Path.Combine("dist", "UnpackStation-win-x64.zip"),
        Path.Combine("dist", "UnpackStation-win-x64.exe")
    })
    {
        if (File.Exists(legacy) &&
            !Path.GetFullPath(legacy).Equals(Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(legacy);
        }
    }
}

static async Task<int> PublishAsync(bool singleFile, string publishDir)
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

    if (singleFile)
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
