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

    /// <summary>Gets the number of load carriers; a number above zero makes up for the gross mass with load carriers missing on the invoice.</summary>
    public int LoadCarriers { get; init; }

    /// <summary>Gets a value indicating whether an exit customs office was given.</summary>
    public bool HasExitCustomsOffice => !string.IsNullOrWhiteSpace(ExitCustomsOffice);

    /// <summary>Gets a value indicating whether a positive number of packages was given.</summary>
    public bool HasPackages => Packages is > 0;

    /// <summary>Gets a value indicating whether load carriers were given.</summary>
    public bool HasLoadCarriers => LoadCarriers > 0;
}
