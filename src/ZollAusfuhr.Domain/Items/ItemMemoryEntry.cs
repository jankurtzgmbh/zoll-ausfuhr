using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Items;

/// <summary>The customs data remembered for one item number of a tenant.</summary>
public sealed record ItemMemoryEntry
{
    /// <summary>Gets the item number (article number) as printed on invoices.</summary>
    public required string ItemNumber { get; init; }

    /// <summary>Gets the commodity code.</summary>
    public required HsCode HsCode { get; init; }

    /// <summary>Gets the country of origin.</summary>
    public required CountryCode Origin { get; init; }

    /// <summary>Gets the federal state of origin for German goods, or <see langword="null"/> if not remembered.</summary>
    public FederalStateCode? FederalStateOfOrigin { get; init; }

    /// <summary>Gets the date on which the data was stored or last changed.</summary>
    public required DateOnly LearnedOn { get; init; }

    /// <summary>Compares the customs data and ignores the item number and the date.</summary>
    /// <param name="other">The entry to compare with.</param>
    /// <returns><see langword="true"/> if commodity code, origin and federal state are equal.</returns>
    public bool HasSameCustomsData(ItemMemoryEntry other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return HsCode == other.HsCode && Origin == other.Origin && FederalStateOfOrigin == other.FederalStateOfOrigin;
    }
}
