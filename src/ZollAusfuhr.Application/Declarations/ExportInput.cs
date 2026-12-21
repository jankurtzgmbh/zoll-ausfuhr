using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>What the user confirms before an export (specification 4, step 5); everything else comes from the invoices and the tenant.</summary>
public sealed record ExportInput
{
    /// <summary>
    /// Gets the date on which the goods are presented to customs (the time window comes from the tenant);
    /// <see langword="null"/> proposes the next working day from the current time, the tenant's cut-off time and the holidays at the goods location.
    /// </summary>
    public DateOnly? PresentationDate { get; init; }

    /// <summary>Gets a value indicating whether a given presentation date is checked (not in the past, a working day); a replay of an earlier export turns this off.</summary>
    public bool CheckPresentationDate { get; init; } = true;

    /// <summary>Gets a value indicating whether an invoice that the export log knows already is a warning; a replay recreates files of earlier exports and turns this off.</summary>
    public bool CheckExportLog { get; init; } = true;

    /// <summary>
    /// Gets the day whose customs exchange rate converts foreign currencies to euros (the month of that day counts);
    /// <see langword="null"/> takes the day of the export. The declaration is accepted by customs after the export, so a
    /// declaration made at the turn of the month can fall into the following month.
    /// </summary>
    public DateOnly? RateDay { get; init; }

    /// <summary>Gets the number of packages; <see langword="null"/> takes the sum of the packages printed on the invoices.</summary>
    public int? Packages { get; init; }

    /// <summary>Gets a value indicating whether the goods were repacked.</summary>
    public bool Repacked { get; init; }

    /// <summary>Gets the number of load carriers (pallets); they add to the gross mass unless the invoice prints it.</summary>
    public int? LoadCarriers { get; init; }

    /// <summary>
    /// Gets the freight costs in the currency of the invoice for an invoice that prints no freight line; <see langword="null"/> takes the
    /// freight printed on the invoices. They count towards the invoice value, as a printed freight line does.
    /// </summary>
    public decimal? Freight { get; init; }

    /// <summary>Gets the net masses given by hand for item rows that print none; the invoices keep a printed net mass.</summary>
    public IReadOnlyList<ItemNetMassEntry> ItemNetMasses { get; init; } = [];

    /// <summary>
    /// Gets the preference statements chosen by hand, for single invoices or (without an invoice number) for all invoices of the document, in
    /// place of the destination country's default text (specification 8). Above the value limit the statement of the registered exporter applies anyway.
    /// </summary>
    public IReadOnlyList<PreferenceStatementEntry> PreferenceStatements { get; init; } = [];

    /// <summary>
    /// Gets the packages, load carriers and freight given for single declarations of a document that the tenant declares invoice by invoice,
    /// named by the number of the invoice. For such a document the values above are refused (they would be ambiguous); these take their place.
    /// </summary>
    public IReadOnlyList<InvoiceEntry> PerInvoice { get; init; } = [];

    /// <summary>Gets the name of the goods location; <see langword="null"/> takes the tenant's default location.</summary>
    public string? GoodsLocation { get; init; }

    /// <summary>Gets an exit customs office that replaces the one configured for the destination country (for a country without settings).</summary>
    public string? ExitCustomsOffice { get; init; }

    /// <summary>
    /// Gets a value indicating whether the user accepts the warnings on purpose. Without it a document with warnings
    /// (status "prüfen") is not exported; information does not need to be accepted.
    /// </summary>
    public bool AcceptWarnings { get; init; }

    /// <summary>
    /// Gets the stamp of the review the user released (<see cref="ExportReview.Stamp"/>). The export works it out again under the reservation
    /// of the export log and writes nothing if it differs (<see cref="DeclarationExportOutcome.ReviewChanged"/>): the warnings the user
    /// accepted are those of that review and no others. <see langword="null"/> exports without a review (command line).
    /// </summary>
    public string? ReviewStamp { get; init; }

    /// <summary>
    /// Gets the reference (number of the first invoice) of the only declaration to put together; the other declarations of the
    /// document are left out. For the replay of one declaration of a document that yields several (one declaration per invoice): the
    /// packages, load carriers and freight then belong to that declaration. <see langword="null"/> puts together all of them.
    /// </summary>
    public string? OnlyDeclaration { get; init; }

    /// <summary>Gets the entries that stand in for data the invoices lack; the check of the invoices takes them into account.</summary>
    public ManualEntries Manual => new()
    {
        ExitCustomsOffice = ExitCustomsOffice,
        Packages = Packages,
        LoadCarriers = LoadCarriers,
        Freight = Freight,
        ItemNetMasses = ItemNetMasses,
        PreferenceStatements = PreferenceStatements,
        OnlyDeclaration = OnlyDeclaration,
        PerInvoice = PerInvoice,
    };

    /// <summary>
    /// Returns the input for one declaration: the packages, load carriers and freight given for its invoice take the place of the general ones.
    /// </summary>
    /// <param name="reference">The number of the first invoice of the declaration.</param>
    public ExportInput ForDeclaration(string reference)
    {
        var own = PerInvoice.FirstOrDefault(entry => string.Equals(entry.Invoice, reference, StringComparison.Ordinal));
        return own is null
            ? this
            : this with
            {
                Packages = own.Packages ?? Packages,
                LoadCarriers = own.LoadCarriers ?? LoadCarriers,
                Freight = own.Freight ?? Freight,
            };
    }

    /// <summary>Returns the goods location the declaration uses: the one named in <see cref="GoodsLocation"/>, otherwise the tenant's default.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <returns>The location, or <see langword="null"/> if there is none.</returns>
    public GoodsLocation? SelectLocation(Tenant tenant) => PartyReader.SelectLocation(tenant, this);
}
