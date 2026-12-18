namespace ZollAusfuhr.Domain.Invoices;

/// <summary>Preference mark of an invoice item (column <c>EU</c>/<c>NU</c>); never an origin.</summary>
public enum PreferenceMark
{
    /// <summary>No mark printed.</summary>
    Unspecified = 0,

    /// <summary>Marked as preferential (<c>EU</c>).</summary>
    Preferential = 1,

    /// <summary>Marked as non-preferential (<c>NU</c>).</summary>
    NonPreferential = 2,
}
