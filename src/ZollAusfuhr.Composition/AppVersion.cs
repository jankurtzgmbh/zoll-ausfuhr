using System.Reflection;

namespace ZollAusfuhr.Composition;

/// <summary>The version of the application. It is set at build time from the Git tag of the release (<c>docs/release.md</c>).</summary>
public static class AppVersion
{
    /// <summary>Gets the version of the running application, e.g. <c>0.5.1</c>, <c>0.5.1-rc.1</c> or <c>0.0.0-dev</c> for a build that is not a release.</summary>
    public static string Current { get; } = FromInformationalVersion(
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>Removes the build metadata the SDK appends after <c>+</c> (the commit) from an informational version.</summary>
    /// <param name="informational">The informational version of an assembly, or <see langword="null"/>.</param>
    /// <returns>The version, or <c>0.0.0-dev</c> if there is none.</returns>
    public static string FromInformationalVersion(string? informational)
    {
        if (string.IsNullOrWhiteSpace(informational))
        {
            return "0.0.0-dev";
        }

        var plus = informational.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? informational : informational[..plus];
    }
}
