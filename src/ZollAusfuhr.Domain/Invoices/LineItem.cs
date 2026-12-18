using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Invoices;

/// <summary>One item row of a commercial invoice.</summary>
public sealed record LineItem
{
    /// <summary>Gets the position number as printed.</summary>
    public string Position { get; init; } = string.Empty;

    /// <summary>Gets the item number (article number).</summary>
    public string ItemNumber { get; init; } = string.Empty;

    /// <summary>Gets the goods description.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the quantity, or <see langword="null"/> if not found.</summary>
    public Quantity? Quantity { get; init; }

    /// <summary>Gets the line value, or <see langword="null"/> if not found.</summary>
    public Money? Value { get; init; }

    /// <summary>Gets the net mass of the line, or <see langword="null"/> if not found.</summary>
    public Mass? NetMass { get; init; }

    /// <summary>Gets the gross mass of the line, or <see langword="null"/> if not found.</summary>
    public Mass? GrossMass { get; init; }

    /// <summary>Gets the commodity code, or <see langword="null"/> if not found.</summary>
    public HsCode? HsCode { get; init; }

    /// <summary>Gets the country of origin, or <see langword="null"/> if not found.</summary>
    public CountryCode? Origin { get; init; }

    /// <summary>Gets the federal state of origin for German goods.</summary>
    public FederalStateCode? FederalStateOfOrigin { get; init; }

    /// <summary>Gets the preference mark.</summary>
    public PreferenceMark PreferenceMark { get; init; }
}
