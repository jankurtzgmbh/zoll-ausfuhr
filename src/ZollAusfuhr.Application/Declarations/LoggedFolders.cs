using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Decides whether a folder named in the export log may be looked at. Everybody who exports can write the log, but only administrators
/// should write the settings (threat T6): a line that names a foreign server would make every computer that shows it sign in there.
/// </summary>
internal static class LoggedFolders
{
    /// <summary>Gets whether the folder is on a drive of the computer or on a server that the settings of the tenant name today.</summary>
    /// <param name="folder">The folder as the log has it.</param>
    /// <param name="storage">The folders configured today.</param>
    /// <returns><see langword="false"/> for a server that no configured folder is on.</returns>
    public static bool MayLookIn(string folder, StorageSettings storage)
    {
        ArgumentNullException.ThrowIfNull(storage);
        return ServerOf(folder) is not { } server
            || new[] { storage.DeclarationsFolder, storage.InvoicesFolder, storage.XmlArchiveFolder }
                .Any(known => string.Equals(ServerOf(known), server, StringComparison.OrdinalIgnoreCase));
    }

    // The server of \\server\share\...; null for a drive. Device paths (\\?\, \\.\) give "?" or ".", which no usable setting has.
    private static string? ServerOf(string folder)
    {
        var path = folder.Replace('/', '\\');
        return path.StartsWith("\\\\", StringComparison.Ordinal) ? path[2..].Split('\\')[0] : null;
    }
}
