using System.Reflection;

namespace UnpackStation;

/// <summary>
/// Central application version. The numeric value comes from the assembly metadata set by
/// &lt;Version&gt; in UnpackStation.csproj, so the UI and diagnostics can never drift from the build.
/// </summary>
internal static class AppVersion
{
    /// <summary>Release tag shown to users, e.g. "v1.0.0".</summary>
    public static string Tag => "v" + Numeric;

    /// <summary>Numeric version, e.g. "1.0.0".</summary>
    public static string Numeric
    {
        get
        {
            string informational = typeof(AppVersion).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
            int plus = informational.IndexOf('+');
            string core = plus >= 0 ? informational[..plus] : informational;
            Version parsed = Version.Parse(core);
            return $"{parsed.Major}.{parsed.Minor}.{parsed.Build}";
        }
    }
}
