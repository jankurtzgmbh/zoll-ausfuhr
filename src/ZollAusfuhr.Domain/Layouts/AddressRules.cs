namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Finds the importer and the delivery address, printed side by side below a heading line.</summary>
public sealed record AddressRules
{
    /// <summary>Gets the pattern of the heading line above the address block.</summary>
    public string HeadingPattern { get; init; } = string.Empty;

    /// <summary>Gets the text in the heading line that marks the left edge of the delivery address column.</summary>
    public string DeliveryColumnText { get; init; } = string.Empty;

    /// <summary>
    /// Gets the pattern of the last address line with the groups <c>country</c>, <c>postalCode</c> and <c>city</c>.
    /// </summary>
    public string CountryLinePattern { get; init; } = string.Empty;

    /// <summary>Gets the maximum number of lines of one address.</summary>
    public int MaxLines { get; init; } = 8;
}
