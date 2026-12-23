using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Decides whether a folder named in the export log may be looked at. Everybody who exports can write the log, but only administrators
/// should write the settings (threat T6): a line that names a foreign server would make every computer that shows it sign in there.
/// </summary>
internal static class LoggedFolders
{
    /// <summary>Gets the server that keeps a folder from being looked at.</summary>
    /// <param name="folder">The folder as the log has it.</param>
    /// <param name="storage">The folders configured today, and the servers of earlier ones.</param>
    /// <returns><see langword="null"/> for a drive of the computer or a server that the settings name; otherwise the server.</returns>
    public static string? ForeignServer(string folder, StorageSettings storage)
    {
        ArgumentNullException.ThrowIfNull(storage);
        return ServerOf(folder) is { } server && (!IsName(server) || !Servers(storage).Concat(storage.FormerServers).Contains(server, StringComparer.OrdinalIgnoreCase))
            ? server
            : null;
    }

    /// <summary>
    /// Keeps the servers that the folders were on before a change of the settings: the log still names folders there, also when only the
    /// spelling of the server changed.
    /// </summary>
    /// <param name="before">The folders before the change.</param>
    /// <param name="after">The folders after it.</param>
    /// <returns><paramref name="after"/> with its former servers.</returns>
    public static StorageSettings KeepServers(StorageSettings before, StorageSettings after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var today = Servers(after).ToList();
        return after with
        {
            FormerServers =
            [
                .. before.FormerServers.Concat(Servers(before))
                    .Where(server => !today.Contains(server, StringComparer.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase),
            ],
        };
    }

    private static IEnumerable<string> Servers(StorageSettings storage) =>
        new[] { storage.DeclarationsFolder, storage.InvoicesFolder, storage.XmlArchiveFolder }.Select(ServerOf).OfType<string>().Where(IsName);

    // Device paths (\\?\, \\.\) reach any server behind them.
    private static bool IsName(string server) => server is not ("" or "?" or ".");

    // The server of \\server\share\...; null for a drive.
    private static string? ServerOf(string folder)
    {
        var path = folder.Replace('/', '\\');
        return path.StartsWith("\\\\", StringComparison.Ordinal) ? path[2..].Split('\\')[0] : null;
    }
}
