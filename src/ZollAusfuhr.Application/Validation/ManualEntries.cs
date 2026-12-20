namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Data the user gives by hand before an export. They stand in for what the invoice does not provide, so the check of the
/// invoices takes them into account: an invoice that lacks only this data is not blocked.
/// </summary>
public sealed record ManualEntries
{
    /// <summary>Gets the entries of a user who gave nothing by hand.</summary>
    public static ManualEntries None { get; } = new();

    /// <summary>Gets an exit customs office; it makes up for a destination country without one in the tenant settings.</summary>
    public string? ExitCustomsOffice { get; init; }

    /// <summary>Gets the number of packages; it makes up for packages missing on the invoice.</summary>
    public int? Packages { get; init; }

    /// <summary>
    /// Gets the number of load carriers, or <see langword="null"/> if none was given. A number makes up for the gross mass with load carriers
    /// missing on the invoice; 0 means loose packages without load carriers (e.g. parcels), so the gross mass of the goods counts.
    /// </summary>
    public int? LoadCarriers { get; init; }

    /// <summary>
    /// Gets the freight costs of the declaration in the currency of the invoice, or <see langword="null"/> if none were given. They stand in
    /// for a freight line the invoice does not print; if the invoice prints freight, the two must agree.
    /// </summary>
    public decimal? Freight { get; init; }

    /// <summary>
    /// Gets the net masses given by hand for item rows. They stand in for a net mass the invoice does not print (for example 0,00 kg on
    /// a row); if the row prints one, the two must agree.
    /// </summary>
    public IReadOnlyList<ItemNetMassEntry> ItemNetMasses { get; init; } = [];

    /// <summary>
    /// Gets the preference statements chosen by hand for single invoices (or, without an invoice number, for every invoice of the
    /// document); they replace the destination country's default text below the value limit.
    /// </summary>
    public IReadOnlyList<PreferenceStatementEntry> PreferenceStatements { get; init; } = [];

    /// <summary>
    /// Gets the number of the invoice whose declaration alone is checked, or <see langword="null"/> for the whole document. Only used
    /// if the tenant declares every invoice on its own: the replay of one declaration of a document then checks that invoice only, so
    /// that the packages and load carriers of its declaration apply and the other invoices do not block it.
    /// </summary>
    public string? OnlyDeclaration { get; init; }

    /// <summary>Gets a value indicating whether freight costs were given.</summary>
    public bool HasFreight => Freight is not null;

    /// <summary>Gets a value indicating whether an exit customs office was given.</summary>
    public bool HasExitCustomsOffice => !string.IsNullOrWhiteSpace(ExitCustomsOffice);

    /// <summary>Gets a value indicating whether a positive number of packages was given.</summary>
    public bool HasPackages => Packages is > 0;

    /// <summary>Gets a value indicating whether the number of load carriers was given, 0 (loose packages) included.</summary>
    public bool HasLoadCarriers => LoadCarriers is >= 0;
}
