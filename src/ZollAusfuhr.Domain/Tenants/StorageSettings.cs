namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Output folders and file naming of a tenant.</summary>
public sealed record StorageSettings
{
    /// <summary>Gets the folder for declaration files; may contain <c>%DOCUMENTS%</c> and <c>%TENANT%</c>.</summary>
    public string DeclarationsFolder { get; init; } = string.Empty;

    /// <summary>Gets the folder for corrected invoices; may contain <c>%DOCUMENTS%</c> and <c>%TENANT%</c>.</summary>
    public string InvoicesFolder { get; init; } = string.Empty;

    /// <summary>
    /// Gets the folder for the copies of the declaration files (kept because the customs software removes its file after the import);
    /// may contain <c>%DOCUMENTS%</c> and <c>%TENANT%</c>. Empty means the folder of the corrected invoices.
    /// </summary>
    public string XmlArchiveFolder { get; init; } = string.Empty;

    /// <summary>
    /// Gets the servers that a folder of this tenant was on before (<c>server</c> of <c>\\server\share</c>). The export log names folders on
    /// them; they may still be looked at. Kept by the settings window when a folder changes, never shown there.
    /// </summary>
    public IReadOnlyList<string> FormerServers { get; init; } = [];

    /// <summary>Gets the file name pattern of corrected invoices; must contain <c>{InvoiceNo}</c>.</summary>
    public string InvoiceFileNamePattern { get; init; } = "{InvoiceNo}_HR";
}
