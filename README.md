<div align="center">

<img src="docs/assets/UnpackStation-banner.png" alt="UnpackStation" width="1200" />

**Extract Windows installers to a chosen directory without running setup.**

Portable WPF tool for Inno Setup, MSI, NSIS, CAB SFX and archives — no installation,
no admin rights, nothing extracted is ever executed.

[![release](https://img.shields.io/github/v/release/ciphersaw/UnpackStation?style=flat-square)](https://github.com/ciphersaw/UnpackStation/releases)
[![Platform: Windows x64](https://img.shields.io/badge/Platform-Windows_x64-0078D6?style=flat-square&logo=windows&logoColor=white)](#build-run-test-and-publish)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Portable](https://img.shields.io/badge/Portable-self--contained-2EA44F?style=flat-square)](#build-run-test-and-publish)
[![Engines](https://img.shields.io/badge/Engines-Inno%20Setup%20%7C%20MSI%20%7C%207z-6F42C1?style=flat-square)](#overview)
[![No execution](https://img.shields.io/badge/Installer%20execution-never-EA4C38?style=flat-square)](#overview)
[![Stars](https://img.shields.io/github/stars/ciphersaw/UnpackStation?style=flat-square&logo=github)](https://github.com/ciphersaw/UnpackStation/stargazers)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow?style=flat-square)](LICENSE)
[![GitHub](https://img.shields.io/badge/GitHub-ciphersaw%2FUnpackStation-181717?style=flat-square&logo=github&logoColor=white)](https://github.com/ciphersaw/UnpackStation)

English · [简体中文](README.zh-CN.md)

[Overview](#overview) · [Usage](#usage) · [Prerequisites](#prerequisites-the-net-10-sdk) · [Build & test](#build-run-test-and-publish) · [Tests](#tests) · [License notices](#license-notices)

</div>

---

## Overview

Supported package formats and how they are handled:

- `.exe` packages: Inno Setup installers are detected by their `Inno Setup Setup Data`
  signature and extracted with the bundled `engines/innoextract/x64/innoextract.exe`
  (1.13.0, zlib/libpng license; never runs the setup). Other exe packages dynamically load
  the bundled `engines/7z/x64/7z.dll` (7-Zip 26.01 x64) and probe NSIS / CAB SFX / generic
  SFX / 7z / zip by content. No COM registration and no installed 7-Zip are required.
- `.msi` packages: runs the system `msiexec /a` administrative install so embedded and
  external CAB files are handled correctly.
- Unsupported formats fail with a clear reason instead of guessing; InstallShield still
  reports that it is not supported.

## Usage

<p align="center">
  <img src="docs/assets/UnpackStation-main-window.png" alt="UnpackStation main window before a package is selected" width="1080" />
</p>

The screenshot above shows the main window before a package is selected. The workflow
follows the layout from top to bottom:

1. **Choose a package.** Drag an `.exe` / `.msi` onto the top drop zone, or click it to
   browse. The **Settings** button is beside the drop zone.
2. **Check the detected information.** After a file is selected, **Package details** fills
   in **Format**, **Engine**, **Entries** and **Install path** from the package.
3. **Confirm the output folder.** Review the **Output folder** field and the **Browse**
   button. The initial value is derived from the package's own install location, and it
   can still be changed for each extraction.
4. **Start extraction.** Click **Start extraction**. The status label and progress bar
   below the buttons show the current phase, starting at **Ready**. **Cancel** stops an
   active run, and **Open output** becomes available after a successful extraction.
5. **Review the log.** The **Log** pane records startup, engine and safety information;
   **Copy diagnostics** and **Clear** are at its upper right.

### Interface settings

The interface supports English and Simplified Chinese. Open the settings window from
the large gear button beside the top drop zone and use the **Language** combo box to
switch; the change takes effect immediately and is saved under the formatted
`%LOCALAPPDATA%\UnpackStation\settings.json` for the next launch. If no choice has been
saved, Chinese is selected only when the system UI culture is Chinese.
UI text (statuses, notices, About and crash reports) follows the selected language;
compatibility notes emitted by the engines and diagnostic logs keep their original
technical wording for troubleshooting. The same settings window contains the **About**
entry, which opens the existing About window.

### Default extraction location

This setting decides the parent folder used whenever a new package is selected.
Two modes are available:

- **Follow package directory**: the default; uses the folder containing the installer
  package, with nothing to fill in.
- **Custom path**: a user-chosen parent folder, e.g. `D:\Program Files`, produces
  `D:\Program Files\nodejs` for a package named `nodejs`. An empty or invalid path falls
  back to the package directory.

The choice takes effect immediately (a manually changed output folder is not overwritten)
and is saved to the same `settings.json` as the language preference. The output folder
on the main window can still be changed for each extraction.

### Extraction behavior and safety

The default output directory is derived from the package's own install location and
points to **the directory that actually contains the extracted result**. Files that
already exist in the output directory are skipped and never overwritten.

Progress uses one unified themed bar (phase label + percentage) for all
engines. Each engine keeps its natural measurement unit: Inno Setup counts staged files
against the `innoextract --list` entry count, MSI uses the `File` table row count as the
denominator, and 7z reports bytes written via the archive callback. If a denominator
cannot be read, the bar stays indeterminate instead of inventing a percentage.
Progress logs are throttled to one line every 5% regardless of the engine.

NSIS installers skip the installer's runtime plugins and temporary files
(`$PLUGINSDIR`, `$TEMP`), so only the files a real installation would produce are
extracted, with the same directory layout. Inno Setup installers use `innoextract -m`
to exclude temporary files and expose the `app\` payload directly in the chosen output
directory. The same read-only listing is used when a file is selected, so Inno Setup packages
also get an automatically derived default output directory instead of falling back to the
source file's directory.

When a package has no single top-level directory, the isolation directory name comes from
the installer's own application name: Inno Setup's AppName is read via `innoextract --info`,
and other EXE packages fall back to the PE version resource (`ProductName` / `FileDescription`).
The setup file name is only used when neither source is available.

Safety: path traversal protection (including symlinks and directory junctions),
decompression-bomb protection (aborts above 20 GB or 100,000 files), Mark of the Web
on extracted executables, standard user privileges (`asInvoker`, no elevation),
PerMonitorV2 DPI awareness and long-path support. The tool never runs anything it
extracts.

On failure, use **Copy diagnostics** at the top right of the log to get
the source path, engine, exit code / HRESULT, exceptions and warnings. Unhandled
exceptions are also written to `%LOCALAPPDATA%\UnpackStation\crash.log`.

## Prerequisites: the .NET 10 SDK

This project targets `net10.0-windows` (WPF), so the SDK is needed on the
development machine for every command in the next section. It is not needed on
the target machine: the published app is self-contained.

Check whether it is already available:

```bash
dotnet --info
```

If `dotnet` is not found, install the Windows x64 .NET 10 SDK (it includes the
Windows Desktop targeting pack required by WPF) with the official installer, or
unpack the SDK archive into a directory of your choice, for example
`%USERPROFILE%\.dotnet`. For the unpacked SDK, add that directory to the user
`PATH` so `dotnet` works from any terminal:

```powershell
$sdk = Join-Path $env:USERPROFILE '.dotnet'
$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
$parts = @($userPath -split ';' | Where-Object { $_ })
if ($parts -notcontains $sdk) {
    [Environment]::SetEnvironmentVariable('Path', (($parts + $sdk) -join ';'), 'User')
}
```

Open a **new** terminal afterwards -- a running terminal keeps the old `PATH` --
and run `dotnet --info` again. If you prefer not to change `PATH`, call the SDK
by its full path in every command below, for example
`& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project src/UnpackStation.csproj`.

## Build, run, test and publish

All commands below are run from the repository root and assume the .NET 10 SDK is
available as `dotnet` (see **Prerequisites** above). Default builds copy `engines/`
beside the exe; the single-exe release embeds the engines instead. `EngineFiles` resolves
both layouts.

### `dotnet run` -- develop and launch

```bash
dotnet run --project src/UnpackStation.csproj
```

Restores, builds the Debug configuration and starts the WPF window in one step.
Use it while changing code: it is the quickest way to see an edit on screen, and
it needs no publish step -- the SDK supplies the runtime. Add `-c Release` for
the Release configuration; press `Ctrl+C` in the terminal or close the window to
stop. The built `src/bin/Debug/net10.0-windows/UnpackStation.exe` can also be
launched directly. Because `dotnet run` rebuilds before starting, close an
already running instance first: the running process locks the exe and its dlls
and the build fails.

### `dotnet build` -- compile without starting

```bash
dotnet build UnpackStation.sln -c Debug
```

Compiles both projects of the solution and reports compile errors without
launching the app. Use it for a fast check that the whole solution still builds,
or when you only need the binaries under `src/bin/`.

### `dotnet test` -- run the test suite

```bash
dotnet test UnpackStation.sln -c Debug
```

Builds the solution and runs the xUnit suite in `tests/`. Use it after changing
extraction, MSI or path-handling code, and before committing. Test fixtures are
described under **Tests** below.

### `dotnet publish` -- produce the release

Two self-contained win-x64 releases are supported. `PackRelease.cs` publishes and
packages them into zips under `dist/`.

| Mode | Command | Artifact |
|---|---|---|
| Portable (default) | `dotnet run PackRelease.cs` | `dist/UnpackStation-v1.0.0-win-x64-portable.zip` |
| Single exe | `dotnet run PackRelease.cs -- --mode single` | `dist/UnpackStation-v1.0.0-win-x64-single.zip` |
| Both | `dotnet run PackRelease.cs -- --mode all` | both zips above |

Every packaging run writes `dist/SHA256SUMS.txt` with the SHA-256 digest of each
archive it produced, in GNU `sha256sum -c` format. Verify a download from `dist/`:

```bash
sha256sum -c SHA256SUMS.txt        # Linux / macOS / Git Bash
dotnet run PackRelease.cs -- --verify   # no external tools required
```

`--single-file` and `--all` are aliases for `--mode single` and `--mode all`. Each mode
always republishes into `publish-portable/` or `publish-single/`, deleting any previous
output first, so a zip can never contain a stale executable. A custom publish directory
must already exist and is packaged as-is. `--mode all` uses the default paths for both
layouts. To override paths in a single layout:

```bash
dotnet run PackRelease.cs -- --mode portable <publishDir> <outputZip>
dotnet run PackRelease.cs -- --mode single <publishDir> <outputZip>
```

In the portable layout, `7z.dll` and `innoextract.exe` stay under `engines/...` beside
the exe and can be replaced as their licenses allow. In the single-exe layout they are
embedded and released on first use to
`%LOCALAPPDATA%\UnpackStation\runtime\<hash>\engines\...`, verified by SHA-256 and reused
by later runs. Only x64 engines are shipped, so the project is pinned to
`<PlatformTarget>x64</PlatformTarget>`. `dist/`, `publish-portable/` and `publish-single/`
are build output and are ignored by git.

## Tests

Integration samples are generated at runtime by `tests/TestFixtures.cs`, so no binary
test fixtures are tracked in the repository. The few deliberately non-ASCII string
literals in the test suite are input data for Unicode path handling, not UI text.

## License notices

UnpackStation itself is released under the [MIT License](LICENSE).
The third-party notices below are also shown in the application's About window. This tool
does not use innounp (GPLv3), does not copy UniExtract2 code, and has no GPL/AGPL
dependencies.

### 7-Zip (LGPL)

1. **This software uses parts of 7-Zip** (`7z.dll`) through dynamic loading only.
2. **7-Zip is licensed under the GNU LGPL** (some parts carry the unRAR restriction or
   use a BSD license).
3. **7-Zip source code is available at [www.7-zip.org](https://www.7-zip.org).**

Releases ship `engines/7z/License.txt`; that file is authoritative for binary
redistribution of `7z.dll`.

### innoextract (zlib/libpng)

1. **Inno Setup packages are extracted by the bundled `innoextract` 1.13.0** through a
   child process; the setup executable is never run.
2. **innoextract is licensed under the zlib/libpng license**, a permissive license that
   is not GPL/AGPL.
3. **Source code:** [github.com/crazy-max/innoextract](https://github.com/crazy-max/innoextract),
   a fork of Daniel Scharrer's innoextract.

Releases ship `engines/innoextract/LICENSE.txt`; that file is authoritative for binary
redistribution of `innoextract.exe`.
