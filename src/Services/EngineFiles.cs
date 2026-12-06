using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace UnpackStation.Services;

/// <summary>
/// Locates the bundled extraction engines in both supported layouts:
/// portable publish (files beside the exe) and single-exe publish (resources embedded in the exe).
/// </summary>
internal static class EngineFiles
{
    internal const string SevenZipRelativePath = "engines/7z/x64/7z.dll";
    internal const string InnoExtractRelativePath = "engines/innoextract/x64/innoextract.exe";

    private static readonly string[] RequiredExternalFiles =
    {
        SevenZipRelativePath,
        InnoExtractRelativePath
    };

    private static readonly Dictionary<string, string> EmbeddedResources = new(StringComparer.Ordinal)
    {
        ["engines/7z/License.txt"] = "UnpackStation.Engines.engines.7z.License.txt",
        [SevenZipRelativePath] = "UnpackStation.Engines.engines.7z.x64.7z.dll",
        ["engines/innoextract/LICENSE.txt"] = "UnpackStation.Engines.engines.innoextract.LICENSE.txt",
        [InnoExtractRelativePath] = "UnpackStation.Engines.engines.innoextract.x64.innoextract.exe"
    };

    private static readonly object Sync = new();
    private static string? _root;

    internal static string Root
    {
        get
        {
            lock (Sync)
            {
                return _root ??= ResolveRoot();
            }
        }
    }

    internal static string GetPath(string relativePath) =>
        Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static string ResolveRoot()
    {
        // Tests may only ship 7z.dll; a single published app ships neither.
        // Either engine beside the exe identifies the portable layout.
        if (RequiredExternalFiles.Any(relative => File.Exists(
                Path.Combine(AppContext.BaseDirectory, relative.Replace('/', Path.DirectorySeparatorChar)))))
        {
            return AppContext.BaseDirectory;
        }

        return ExtractEmbedded();
    }

    private static string ExtractEmbedded()
    {
        Assembly assembly = typeof(EngineFiles).Assembly;
        Dictionary<string, byte[]> payload = new(StringComparer.Ordinal);

        foreach ((string relative, string resource) in EmbeddedResources.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            using Stream? stream = assembly.GetManifestResourceStream(resource);
            if (stream is null)
            {
                throw new FileNotFoundException(
                    "This build has no external engines and the embedded engine resource is missing.", resource);
            }

            using MemoryStream copy = new();
            stream.CopyTo(copy);
            payload[relative] = copy.ToArray();
        }

        string id = ComputeId(payload);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Path.GetTempPath();
        }

        string root = Path.Combine(localAppData, "UnpackStation", "runtime", id);
        foreach ((string relative, byte[] bytes) in payload)
        {
            EnsureFile(root, relative, bytes);
        }

        return root;
    }

    private static string ComputeId(IReadOnlyDictionary<string, byte[]> payload)
    {
        using MemoryStream buffer = new();
        foreach ((string relative, byte[] bytes) in payload.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            byte[] name = Encoding.UTF8.GetBytes(relative + "\0");
            buffer.Write(name, 0, name.Length);
            buffer.Write(bytes, 0, bytes.Length);
        }

        return Convert.ToHexString(SHA256.HashData(buffer.ToArray()))[..16].ToLowerInvariant();
    }

    private static void EnsureFile(string root, string relative, byte[] expected)
    {
        string target = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        byte[] expectedHash = SHA256.HashData(expected);

        if (File.Exists(target))
        {
            try
            {
                if (SHA256.HashData(File.ReadAllBytes(target)).AsSpan().SequenceEqual(expectedHash))
                {
                    return;
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string temp = target + ".tmp." + Environment.ProcessId;
        try
        {
            File.WriteAllBytes(temp, expected);
            File.Move(temp, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                try
                {
                    File.Delete(temp);
                }
                catch (IOException)
                {
                }
            }
        }
    }
}
