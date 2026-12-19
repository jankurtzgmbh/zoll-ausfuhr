namespace ZollAusfuhr.Domain.Layouts;

/// <summary>
/// Declarative description of an invoice layout. A generic engine interprets it; the profile contains no code.
/// All patterns are regular expressions applied to single lines of text.
/// </summary>
/// <param name="Id">The profile name; also the file name.</param>
public sealed record LayoutProfile(LayoutProfileId Id)
{
    /// <summary>Gets the name shown to users.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Gets texts that occur in every document of this layout; used to pick the profile for a document.</summary>
    public IReadOnlyList<string> Fingerprint { get; init; } = [];

    /// <summary>Gets the pattern of the line that starts a new invoice inside a document.</summary>
    public string InvoiceStartPattern { get; init; } = string.Empty;

    /// <summary>Gets the rules for single values outside the item table.</summary>
    public IReadOnlyList<HeaderFieldRule> HeaderFields { get; init; } = [];

    /// <summary>Gets the date format of the document, e.g. <c>dd.MM.yyyy</c>.</summary>
    public string DateFormat { get; init; } = "dd.MM.yyyy";

    /// <summary>Gets how amounts and quantities are written.</summary>
    public DecimalSeparator AmountSeparator { get; init; } = DecimalSeparator.Comma;

    /// <summary>Gets how the weights in the item table are written.</summary>
    public DecimalSeparator ItemWeightSeparator { get; init; } = DecimalSeparator.Comma;

    /// <summary>
    /// Gets the currency of an amount in the item table that shows none (ISO 4217, e.g. <c>EUR</c>). Without it such an amount is
    /// unreadable: the currency is never assumed by the program, only by a profile that says so for invoices that print no currency.
    /// </summary>
    public string? DefaultCurrency { get; init; }

    /// <summary>Gets the rules for the address block.</summary>
    public AddressRules Addresses { get; init; } = new();

    /// <summary>Gets the rules for the item table.</summary>
    public ItemTableRules ItemTable { get; init; } = new();

    /// <summary>Gets the rules for the preference statement.</summary>
    public StatementRules Statement { get; init; } = new();

    /// <summary>Gets patterns of lines that are skipped everywhere (page numbers, legends).</summary>
    public IReadOnlyList<string> IgnorePatterns { get; init; } = [];
}
