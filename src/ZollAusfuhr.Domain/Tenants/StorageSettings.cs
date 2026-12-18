namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Output folders and file naming of a tenant.</summary>
public sealed record StorageSettings
{
    /// <summary>Gets the folder for declaration files; may contain <c>%DOCUMENTS%</c> and <c>%TENANT%</c>.</summary>
    public string DeclarationsFolder { get; init; } = string.Empty;

    /// <summary>Gets the folder for corrected invoices; may contain <c>%DOCUMENTS%</c> and <c>%TENANT%</c>.</summary>
    public string InvoicesFolder { get; init; } = string.Empty;

    /// <summary>Gets the file name pattern of corrected invoices; must contain <c>{InvoiceNo}</c>.</summary>
    public string InvoiceFileNamePattern { get; init; } = "{InvoiceNo}_HR";
}
