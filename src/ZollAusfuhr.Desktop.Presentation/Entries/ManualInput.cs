using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Validation;

namespace ZollAusfuhr.Desktop.Presentation.Entries;

/// <summary>
/// What the user gave by hand for one document (plan D6): the same entries as the options of <c>declaration export</c>. The check takes them into
/// account, so a document that lacks only this data is no longer blocked; the export (D8) takes the same values.
/// </summary>
public sealed record ManualInput
{
    /// <summary>Gets the input of a document for which nothing was given.</summary>
    public static ManualInput None { get; } = new();

    /// <summary>Gets the number of packages (Colli); <see langword="null"/> takes the packages printed on the invoices.</summary>
    public int? Packages { get; init; }

    /// <summary>Gets a value indicating whether the goods were repacked.</summary>
    public bool Repacked { get; init; }

    /// <summary>Gets the number of load carriers; 0 means loose packages; <see langword="null"/> if none was given.</summary>
    public int? LoadCarriers { get; init; }

    /// <summary>Gets the freight in the currency of the invoice for an invoice that prints none.</summary>
    public decimal? Freight { get; init; }

    /// <summary>Gets the net masses of item rows that print none.</summary>
    public IReadOnlyList<ItemNetMassEntry> NetMasses { get; init; } = [];

    /// <summary>Gets the exit customs office that replaces the one configured for the destination country.</summary>
    public string? ExitCustomsOffice { get; init; }

    /// <summary>Gets the name of the goods location; <see langword="null"/> takes the tenant's default.</summary>
    public string? GoodsLocation { get; init; }

    /// <summary>
    /// Gets the packages, load carriers and freight given for single declarations of a document that the tenant declares invoice by invoice;
    /// for such a document the values above stay empty.
    /// </summary>
    public IReadOnlyList<InvoiceEntry> PerInvoice { get; init; } = [];

    /// <summary>Gets the preference statements chosen for single invoices.</summary>
    public IReadOnlyList<PreferenceStatementEntry> PreferenceStatements { get; init; } = [];

    /// <summary>Gets a value indicating whether nothing was given.</summary>
    public bool IsEmpty =>
        Packages is null && !Repacked && LoadCarriers is null && Freight is null && NetMasses.Count == 0
        && string.IsNullOrEmpty(ExitCustomsOffice) && string.IsNullOrEmpty(GoodsLocation) && PreferenceStatements.Count == 0 && PerInvoice.Count == 0;

    /// <summary>Gets the entries the check of the invoices takes into account.</summary>
    public ManualEntries ToEntries() => ToExportInput().Manual;

    /// <summary>
    /// Gets the input of the export that carries these entries; the presentation date, the warnings accepted and the rate day come from the
    /// export dialog and are not part of the entries.
    /// </summary>
    public ExportInput ToExportInput() => new()
    {
        Packages = Packages,
        Repacked = Repacked,
        LoadCarriers = LoadCarriers,
        Freight = Freight,
        ItemNetMasses = NetMasses,
        ExitCustomsOffice = string.IsNullOrEmpty(ExitCustomsOffice) ? null : ExitCustomsOffice,
        GoodsLocation = string.IsNullOrEmpty(GoodsLocation) ? null : GoodsLocation,
        PreferenceStatements = PreferenceStatements,
        PerInvoice = PerInvoice,
    };
}
