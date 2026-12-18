using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Invoices;

/// <summary>A postal address as printed in an invoice address block.</summary>
public sealed record Address
{
    /// <summary>Gets the company or person name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets an optional addition (department, c/o).</summary>
    public string Addition { get; init; } = string.Empty;

    /// <summary>Gets the street and house number.</summary>
    public string Street { get; init; } = string.Empty;

    /// <summary>Gets the postal code.</summary>
    public string PostalCode { get; init; } = string.Empty;

    /// <summary>Gets the city.</summary>
    public string City { get; init; } = string.Empty;

    /// <summary>Gets the country, or <see langword="null"/> if not recognised.</summary>
    public CountryCode? Country { get; init; }
}
