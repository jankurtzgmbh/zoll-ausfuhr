namespace ZollAusfuhr.Domain.Layouts;

/// <summary>How numbers are written in a document.</summary>
public enum DecimalSeparator
{
    /// <summary>Decimal comma, optional point for thousands: 1.234,56.</summary>
    Comma = 0,

    /// <summary>Decimal point, optional comma for thousands: 1,234.56.</summary>
    Point = 1,
}
