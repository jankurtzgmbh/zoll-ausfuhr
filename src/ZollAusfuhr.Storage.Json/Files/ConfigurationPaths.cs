using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Files;

/// <summary>Builds paths below the configuration root and makes sure they never leave it (threat T2).</summary>
internal sealed class ConfigurationPaths
{
    public const string GlobalFileName = "global.json";
    public const string TenantsFolderName = "tenants";
    public const string TenantFileName = "tenant.json";

    public ConfigurationPaths(string configRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configRoot);
        Root = Path.GetFullPath(configRoot);
        TenantsFolder = Path.Combine(Root, TenantsFolderName);
    }

    public string Root { get; }

    public string TenantsFolder { get; }

    public string GlobalFile => Path.Combine(Root, GlobalFileName);

    public string TenantFolder(TenantId id) => Contained(TenantsFolder, id.Value);

    public string TenantFile(TenantId id) => Path.Combine(TenantFolder(id), TenantFileName);

    /// <summary>Returns a file inside a tenant folder, or <see langword="null"/> if the name would escape it.</summary>
    public string? FileInTenantFolder(TenantId id, string relativeName)
    {
        var folder = TenantFolder(id);
        string candidate;
        try
        {
            candidate = Path.GetFullPath(Path.Combine(folder, relativeName));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        return IsInside(folder, candidate) ? candidate : null;
    }

    public static string ItemName(TenantId id) => $"{TenantsFolderName}/{id.Value}/{TenantFileName}";

    private static string Contained(string folder, string name)
    {
        var candidate = Path.GetFullPath(Path.Combine(folder, name));
        return IsInside(folder, candidate)
            ? candidate
            : throw new InvalidOperationException("A validated tenant ID must not leave the tenants folder.");
    }

    private static bool IsInside(string folder, string candidate) =>
        candidate.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
